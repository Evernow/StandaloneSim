using System;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;

namespace AnoMech.OfflineBoot;

// The game lists pads only through DirectInput, and reads one through XInput when DirectInput's entry
// says it is an XInput device: the Nth such entry is read as XInput slot N. While SDL has a controller,
// the game's list holds only one pad, an XInput device in slot 0 read from SDL, so it is also the game's
// pick whatever pad the settings saved. With no SDL controller the game lists and reads its own pads.
internal sealed unsafe partial class VirtualGamepad : IDisposable
{
    private const int Ok = 0;
    private const int NotImplemented = unchecked((int)0x80004001);
    private const uint NotConnected = 0x48F;
    private const uint GameControllers = 4;
    private const uint GamepadType = 0x10215;
    // Steam Input's virtual pad, which only a game Steam started has.
    private const uint SteamVirtualPad = (0x11FFu << 16) | 0x28DE;
    private const uint DeviceChange = 0x219;
    private const nint DevicesChanged = 7;

    // UNVERIFIED against game updates: the game's own "is this an XInput pad" check, found by its call.
    private const string IsXInputSignature = "E8 ?? ?? ?? ?? 84 C0 0F 84 ?? ?? ?? ?? 83 3D ?? ?? ?? ?? 04 0F 83";
    private static readonly Guid DirectInput8A = new("BF798030-483A-4DA2-AA99-5D64ED369700");

    [StructLayout(LayoutKind.Sequential, Size = 0x244)]
    private struct DeviceInstance
    {
        public uint Size;
        public Guid Instance;
        public Guid Product;
        public uint DevType;
        public fixed byte InstanceName[260];
        public fixed byte ProductName[260];
        public Guid ForceFeedbackDriver;
        public ushort UsagePage;
        public ushort Usage;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Capabilities
    {
        public uint Size;
        public uint Flags;
        public uint DevType;
        public uint Axes;
        public uint Buttons;
        public uint Povs;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XInputState
    {
        public uint Packet;
        public XInputGamepad Gamepad;
    }

    private delegate int EnumDevicesDelegate(nint self, uint type, nint callback, nint context, uint flags);
    private delegate int CreateDeviceDelegate(nint self, Guid* guid, nint* device, nint outer);
    private delegate byte IsXInputDelegate(nint pads, Guid* product);
    private delegate uint GetStateDelegate(uint slot, XInputState* state);
    private delegate uint SetStateDelegate(uint slot, ushort* vibration);

    private static VirtualGamepad? current;

    private readonly IPluginLog log;
    private readonly SdlControllers controllers;
    private readonly nint gameStart;
    private readonly nint gameEnd;
    private readonly Hook<EnumDevicesDelegate> enumDevices;
    private readonly Hook<CreateDeviceDelegate> createDevice;
    private readonly Hook<IsXInputDelegate> isXInput;
    private readonly Hook<GetStateDelegate>[] getState;
    private readonly Hook<SetStateDelegate>[] setState;
    private readonly nint device;
    private volatile bool shifted;
    private DeviceInstance listed = Describe();
    private string lastChoice = "";

    // TEMP diagnostics for the first in-game tests.
    private static readonly long[] Counts = new long[16];
    private readonly System.Threading.Timer report;
    private string lastReport = "";
    private static void Count(int what) => System.Threading.Interlocked.Increment(ref Counts[what]);

    public VirtualGamepad(IGameInteropProvider interop, ISigScanner scanner, IPluginLog log, SdlControllers controllers)
    {
        this.log = log;
        this.controllers = controllers;
        current = this;
        var game = Process.GetCurrentProcess().MainModule!;
        gameStart = game.BaseAddress;
        gameEnd = game.BaseAddress + game.ModuleMemorySize;
        device = FakeDevice();

        var vtable = DirectInputVtable();
        enumDevices = interop.HookFromAddress<EnumDevicesDelegate>(vtable[4], EnumDevices);
        createDevice = interop.HookFromAddress<CreateDeviceDelegate>(vtable[3], CreateDevice);
        // Without it the listed pad would be read as a DirectInput one, which the game drops.
        if (!scanner.TryScanText(IsXInputSignature, out var check))
            throw new InvalidOperationException("The game's XInput check wasn't found.");
        isXInput = interop.HookFromAddress<IsXInputDelegate>(check, IsXInput);

        var folder = Path.GetDirectoryName(game.FileName)!;
        var gets = new System.Collections.Generic.List<Hook<GetStateDelegate>>();
        var sets = new System.Collections.Generic.List<Hook<SetStateDelegate>>();
        // The game picks XInputXIV3 when the system has XInput 1.3 and XInputXIV9 otherwise; both are
        // covered so the choice doesn't matter. Each export is a bare jump, so the hook lands on the system
        // XInput 1.3 / 9.1.0 function behind it, for the whole process. SDL reads XInput 1.4, so its own
        // reads in the any-pad test aren't shifted.
        foreach (var wrapper in new[] { "XInputXIV3.dll", "XInputXIV9.dll" })
        {
            if (!NativeLibrary.TryLoad(Path.Combine(folder, wrapper), out var module)) continue;
            Hook<GetStateDelegate>? get = null;
            get = interop.HookFromAddress<GetStateDelegate>(NativeLibrary.GetExport(module, "XInputWrapper_GetState"),
                (slot, state) => GetState(get!, slot, state));
            Hook<SetStateDelegate>? set = null;
            set = interop.HookFromAddress<SetStateDelegate>(NativeLibrary.GetExport(module, "XInputWrapper_SetState"),
                (slot, vibration) => SetState(set!, slot, vibration));
            gets.Add(get);
            sets.Add(set);
        }
        getState = gets.ToArray();
        setState = sets.ToArray();

        enumDevices.Enable();
        createDevice.Enable();
        isXInput.Enable();
        foreach (var hook in getState) hook.Enable();
        foreach (var hook in setState) hook.Enable();
        controllers.Changed += AskForRescan;
        AskForRescan();
        log.Information($"[Pad] Hooks: EnumDevices {vtable[4]:X}, CreateDevice {vtable[3]:X}, XInput check {check:X} (game+{check - gameStart:X}), GetState {string.Join(", ", getState.Select(h => h.Address.ToString("X")))}.");
        report = new System.Threading.Timer(_ => Report(), null, 3000, 3000);
    }

    private void Report()
    {
        var c = Counts;
        var window = GameWindow();
        var foreground = GetForegroundWindow();
        var focus = window == 0 ? "no window" : foreground == window ? "window active" : $"window not active (foreground: {Describe(foreground)})";
        var text = $"{focus}; enum {c[0]} accepted {c[1]} xcheck {c[2]}/ours {c[3]} create {c[4]} info {c[5]} caps {c[6]} get0 {c[7]} get0ok {c[8]} get1+ {c[9]} unshifted {c[10]} set {c[11]} sdlInput {c[12]}";
        if (text == lastReport) return;
        lastReport = text;
        log.Information($"[Pad] Counts: {text}");
    }

    public void Dispose()
    {
        controllers.Changed -= AskForRescan;
        report.Dispose();
        enumDevices.Dispose();
        createDevice.Dispose();
        isXInput.Dispose();
        foreach (var hook in getState) hook.Dispose();
        foreach (var hook in setState) hook.Dispose();
        current = null;
    }

    private static nint[] DirectInputVtable()
    {
        var dinput = NativeLibrary.Load("dinput8.dll");
        var create = (delegate* unmanaged<nint, uint, Guid*, nint*, nint, int>)NativeLibrary.GetExport(dinput, "DirectInput8Create");
        var iid = DirectInput8A;
        nint instance;
        var hr = create(GetModuleHandleW(null), 0x800, &iid, &instance, 0);
        if (hr < 0) throw new InvalidOperationException($"DirectInput8Create failed: 0x{hr:X8}");
        var table = *(nint**)instance;
        var copy = new[] { table[0], table[1], table[2], table[3], table[4] };
        ((delegate* unmanaged<nint, uint>)table[2])(instance);
        return copy;
    }

    private int EnumDevices(nint self, uint type, nint callback, nint context, uint flags)
    {
        if (type != GameControllers || callback < gameStart || callback >= gameEnd)
            return enumDevices.OriginalDisposeSafe(self, type, callback, context, flags);

        Count(0);
        var pad = controllers.Pad;
        if (pad != null && SteamPadPresent(self, flags))
        {
            Choose("[Pad] Falling back to the game's own controller handling: Steam Input already gives the game a pad.");
            pad = null;
        }
        else if (pad == null)
            Choose("[Pad] Falling back to the game's own controller handling: SDL has no controller open.");
        shifted = pad != null;
        if (pad == null) return enumDevices.OriginalDisposeSafe(self, type, callback, context, flags);

        Choose($"[Pad] The game's only gamepad is now SDL's, reading {pad.Name}; its own pad list is hidden.");
        fixed (DeviceInstance* entry = &listed)
        {
            ((delegate* unmanaged<DeviceInstance*, nint, int>)callback)(entry, context);
            Count(1);
        }
        return Ok;
    }

    private void Choose(string choice)
    {
        if (choice == lastChoice) return;
        lastChoice = choice;
        log.Information(choice);
    }

    private bool SteamPadPresent(nint self, uint flags)
    {
        byte found = 0;
        enumDevices.OriginalDisposeSafe(self, GameControllers, (nint)(delegate* unmanaged<DeviceInstance*, nint, int>)&FindSteamPad, (nint)(&found), flags);
        return found != 0;
    }

    [UnmanagedCallersOnly]
    private static int FindSteamPad(DeviceInstance* entry, nint found)
    {
        var data1 = *(uint*)&entry->Product;
        if (data1 == SteamVirtualPad) *(byte*)found = 1;
        return 1;
    }

    private int CreateDevice(nint self, Guid* guid, nint* created, nint outer)
    {
        if (shifted && guid != null && created != null && *guid == listed.Instance)
        {
            *created = device;
            Count(4);
            return Ok;
        }
        return createDevice.OriginalDisposeSafe(self, guid, created, outer);
    }

    private byte IsXInput(nint pads, Guid* product)
    {
        Count(2);
        if (shifted && product != null && *product == listed.Product)
        {
            Count(3);
            return 1;
        }
        return isXInput.OriginalDisposeSafe(pads, product);
    }

    private uint GetState(Hook<GetStateDelegate> hook, uint slot, XInputState* state)
    {
        if (!shifted)
        {
            Count(10);
            return hook.OriginalDisposeSafe(slot, state);
        }
        if (slot == 0)
        {
            Count(7);
            if (state == null || !controllers.TryRead(out var gamepad, out var packet)) return NotConnected;
            Count(8);
            if (gamepad.Buttons != 0 || Math.Abs((int)gamepad.ThumbLX) > 8000) Count(12);
            state->Packet = packet;
            state->Gamepad = gamepad;
            return 0;
        }
        Count(9);
        return NotConnected;
    }

    private uint SetState(Hook<SetStateDelegate> hook, uint slot, ushort* vibration)
    {
        Count(11);
        if (!shifted) return hook.OriginalDisposeSafe(slot, vibration);
        if (slot == 0)
        {
            if (controllers.Pad == null) return NotConnected;
            if (vibration != null) controllers.Rumble(vibration[0], vibration[1]);
            return 0;
        }
        return NotConnected;
    }

    // One fixed identity whichever controller drives it, so switching controllers never changes the
    // game's pad. Its GUIDs match no real device's.
    private static DeviceInstance Describe()
    {
        const uint model = (0x028Eu << 16) | 0x045E;
        var entry = new DeviceInstance
        {
            Size = (uint)sizeof(DeviceInstance),
            Product = new Guid(model, 0, 0, 0, 0, (byte)'P', (byte)'I', (byte)'D', (byte)'V', (byte)'I', (byte)'D'),
            Instance = new Guid(model, 0x5344, 0x4C33, (byte)'B', (byte)'a', (byte)'k', (byte)'a', (byte)'S', (byte)'i', (byte)'m', 0),
            DevType = GamepadType,
            UsagePage = 1,
            Usage = 5,
        };
        var name = "BakaStandaloneSim gamepad"u8;
        for (var i = 0; i < name.Length; i++)
        {
            entry.InstanceName[i] = name[i];
            entry.ProductName[i] = name[i];
        }
        return entry;
    }

    // Answers only what the game asks of an XInput entry; anything else fails, which makes the game
    // drop the entry rather than read it as a DirectInput pad.
    private static nint FakeDevice()
    {
        const int slots = 32;
        var table = (nint*)NativeMemory.Alloc(slots, (nuint)sizeof(nint));
        for (var i = 0; i < slots; i++) table[i] = (nint)(delegate* unmanaged<nint, int>)&Unsupported;
        table[0] = (nint)(delegate* unmanaged<nint, Guid*, nint*, int>)&QueryInterface;
        table[1] = (nint)(delegate* unmanaged<nint, uint>)&Reference;
        table[2] = (nint)(delegate* unmanaged<nint, uint>)&Reference;
        table[3] = (nint)(delegate* unmanaged<nint, Capabilities*, int>)&GetCapabilities;
        table[15] = (nint)(delegate* unmanaged<nint, DeviceInstance*, int>)&GetDeviceInfo;
        var instance = (nint*)NativeMemory.Alloc(1, (nuint)sizeof(nint));
        *instance = (nint)table;
        return (nint)instance;
    }

    [UnmanagedCallersOnly]
    private static int Unsupported(nint self) => NotImplemented;

    [UnmanagedCallersOnly]
    private static int QueryInterface(nint self, Guid* iid, nint* result)
    {
        if (result != null) *result = self;
        return Ok;
    }

    [UnmanagedCallersOnly]
    private static uint Reference(nint self) => 1;

    [UnmanagedCallersOnly]
    private static int GetCapabilities(nint self, Capabilities* caps)
    {
        Count(6);
        if (caps == null || caps->Size < (uint)sizeof(Capabilities)) return NotImplemented;
        caps->Flags = 1;
        caps->DevType = GamepadType;
        caps->Axes = 6;
        caps->Buttons = 11;
        caps->Povs = 1;
        return Ok;
    }

    [UnmanagedCallersOnly]
    private static int GetDeviceInfo(nint self, DeviceInstance* info)
    {
        Count(5);
        var pad = current;
        if (info == null || pad == null || info->Size == 0) return NotImplemented;
        var size = Math.Min(info->Size, (uint)sizeof(DeviceInstance));
        var copy = pad.listed;
        copy.Size = info->Size;
        Unsafe.CopyBlock(info, &copy, size);
        return Ok;
    }

    // The game rebuilds its pad list only when Windows says devices changed.
    private void AskForRescan()
    {
        var window = GameWindow();
        if (window != 0) PostMessageW(window, DeviceChange, DevicesChanged, 0);
    }

    internal static nint GameWindow()
    {
        nint found = 0;
        EnumWindows(&MatchGameWindow, (nint)(&found));
        return found;
    }

    [UnmanagedCallersOnly]
    private static int MatchGameWindow(nint window, nint found)
    {
        GetWindowThreadProcessId(window, out var process);
        if (process != (uint)Environment.ProcessId) return 1;
        var name = stackalloc char[32];
        var length = GetClassNameW(window, name, 32);
        if (new string(name, 0, length) != "FFXIVGAME") return 1;
        *(nint*)found = window;
        return 0;
    }

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint GetModuleHandleW(string? name);

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    private static partial int GetWindowTextW(nint window, char* text, int length);

    private static string Describe(nint window)
    {
        if (window == 0) return "none";
        GetWindowThreadProcessId(window, out var process);
        var name = stackalloc char[64];
        var title = stackalloc char[64];
        var nameLength = GetClassNameW(window, name, 64);
        var titleLength = GetWindowTextW(window, title, 64);
        return $"{window:X} class '{new string(name, 0, nameLength)}' title '{new string(title, 0, titleLength)}' pid {process}{(process == (uint)Environment.ProcessId ? " (the game)" : "")}";
    }

    [LibraryImport("user32.dll")]
    private static partial int EnumWindows(delegate* unmanaged<nint, nint, int> callback, nint context);

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(nint window, out uint process);

    [LibraryImport("user32.dll")]
    private static partial int GetClassNameW(nint window, char* name, int length);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessageW(nint window, uint message, nint wParam, nint lParam);
}
