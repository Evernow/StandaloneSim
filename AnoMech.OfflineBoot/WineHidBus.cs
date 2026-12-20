using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;

namespace AnoMech.OfflineBoot;

// SDL learns which USB interface a HID device is from its parent's hardware and compatible ids. Older
// Wine has no CM_Get_Parent and keeps those ids where CM_Get_DevNode_PropertyW doesn't look, so every
// Valve device comes back as interface -1, and SDL turns the 2015 Steam Controller and the 2026 dongles
// away. The HID device stands in as its own parent and is answered from its device id, which already
// carries the interface; only for Valve devices, and only where Wine has no answer of its own.
// SDL's own list of HID devices also gets Wine's XInput stand-ins for Valve controllers marked the way
// SDL looks for (WineXInputPaths).
internal sealed unsafe partial class WineHidBus : IDisposable
{
    // Set on SDL's thread: the game's and Wine's own device lists are left as Wine gives them.
    [ThreadStatic] public static bool SdlThread;
    private static readonly Guid HidInterface = new("4d1e55b2-f16f-11cf-88cb-001111000030");

    private const uint Success = 0;
    private const uint BufferSmall = 0x1A;
    private const uint TypeString = 0x12;
    private const uint TypeStringList = 0x2012;
    private static readonly Guid DeviceFmtid = new("a45c254e-df1c-4efd-8020-67d146a850e0");
    private static readonly Guid InstanceFmtid = new("78c34fc8-104a-4aca-9ea4-524d52996e57");
    private const uint HardwareIdsPid = 3;
    private const uint CompatibleIdsPid = 4;
    private const uint InstanceIdPid = 256;

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey
    {
        public Guid Fmtid;
        public uint Pid;
    }

    private delegate uint GetPropertyDelegate(uint node, PropertyKey* key, uint* type, byte* buffer, uint* length, uint flags);
    private delegate uint GetParentDelegate(uint* parent, uint node, uint flags);
    private delegate uint GetInterfaceListDelegate(Guid* interfaceClass, char* device, char* buffer, uint length, uint flags);

    private readonly Hook<GetPropertyDelegate>? hook;
    private readonly Hook<GetParentDelegate>? parentHook;
    private readonly Hook<GetInterfaceListDelegate>? listHook;
    private readonly IPluginLog log = null!;
    private readonly HashSet<string> marked = new(StringComparer.OrdinalIgnoreCase);

    public WineHidBus(IGameInteropProvider interop, IPluginLog log)
    {
        if (!WineCheck.Running) return;
        this.log = log;
        var cfgmgr = NativeLibrary.Load("cfgmgr32.dll");
        if (NativeLibrary.TryGetExport(cfgmgr, "CM_Get_Device_Interface_ListW", out var list))
        {
            listHook = interop.HookFromAddress<GetInterfaceListDelegate>(list, ListDetour);
            listHook.Enable();
            log.Information("[Pad] Leaving Wine's XInput stand-ins for Valve controllers to SDL's XInput reader.");
        }
        if (!NativeLibrary.TryGetExport(cfgmgr, "CM_Get_DevNode_PropertyW", out var property)) return;
        if (!NativeLibrary.TryGetExport(cfgmgr, "CM_Get_Parent", out var parent)) return;
        hook = interop.HookFromAddress<GetPropertyDelegate>(property, Detour);
        parentHook = interop.HookFromAddress<GetParentDelegate>(parent, ParentDetour);
        hook.Enable();
        parentHook.Enable();
        log.Information("[Pad] Filling in USB interface ids for Valve devices under Wine.");
    }

    public void Dispose()
    {
        listHook?.Dispose();
        parentHook?.Dispose();
        hook?.Dispose();
    }

    private uint ListDetour(Guid* interfaceClass, char* device, char* buffer, uint length, uint flags)
    {
        var result = listHook!.OriginalDisposeSafe(interfaceClass, device, buffer, length, flags);
        if (result != Success || !SdlThread || buffer == null || interfaceClass == null || *interfaceClass != HidInterface) return result;
        WineXInputPaths.Mark(new Span<char>(buffer, (int)length), path =>
        {
            lock (marked)
                if (marked.Add(path)) log.Information($"[Pad] {path} is Wine's XInput stand-in for a Valve controller; SDL reads it through XInput.");
        });
        return result;
    }

    private uint ParentDetour(uint* parent, uint node, uint flags)
    {
        var result = parentHook!.OriginalDisposeSafe(parent, node, flags);
        if (result == Success || parent == null) return result;
        var id = DeviceId(node);
        if (id == null || !id.Contains("VID_28DE", StringComparison.OrdinalIgnoreCase)) return result;
        *parent = node;
        return Success;
    }

    private uint Detour(uint node, PropertyKey* key, uint* type, byte* buffer, uint* length, uint flags)
    {
        var result = hook!.OriginalDisposeSafe(node, key, type, buffer, length, flags);
        if (result == Success || result == BufferSmall || key == null || type == null || length == null) return result;
        var value = Answer(node, *key, out var answerType);
        if (value == null) return result;
        *type = answerType;
        if (buffer == null || *length < value.Length)
        {
            *length = (uint)value.Length;
            return BufferSmall;
        }
        value.CopyTo(new Span<byte>(buffer, value.Length));
        *length = (uint)value.Length;
        return Success;
    }

    private static byte[]? Answer(uint node, PropertyKey key, out uint type)
    {
        type = 0;
        var id = DeviceId(node);
        if (id == null || !id.Contains("VID_28DE", StringComparison.OrdinalIgnoreCase)) return null;
        if (key.Fmtid == InstanceFmtid && key.Pid == InstanceIdPid)
        {
            type = TypeString;
            return Encoding.Unicode.GetBytes(id + "\0");
        }
        if (key.Fmtid != DeviceFmtid) return null;
        if (key.Pid == HardwareIdsPid)
        {
            var parts = id.Split('\\');
            if (parts.Length < 2) return null;
            type = TypeStringList;
            return Encoding.Unicode.GetBytes($"{parts[0]}\\{parts[1]}\0\0");
        }
        if (key.Pid == CompatibleIdsPid)
        {
            // Wine gives a Bluetooth device no interface number.
            var bus = id.Contains("&MI_", StringComparison.OrdinalIgnoreCase) ? "USB\\Class_03" : "BTHLEDEVICE\\Class_03";
            type = TypeStringList;
            return Encoding.Unicode.GetBytes(bus + "\0\0");
        }
        return null;
    }

    private static string? DeviceId(uint node)
    {
        var text = stackalloc char[512];
        return CM_Get_Device_IDW(node, text, 512, 0) == Success ? new string(text) : null;
    }

    [LibraryImport("cfgmgr32.dll")]
    private static partial uint CM_Get_Device_IDW(uint node, char* buffer, uint length, uint flags);
}
