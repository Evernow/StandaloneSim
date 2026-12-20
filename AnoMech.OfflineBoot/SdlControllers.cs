using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Dalamud.Plugin.Services;

namespace AnoMech.OfflineBoot;

[StructLayout(LayoutKind.Sequential)]
internal struct XInputGamepad
{
    public ushort Buttons;
    public byte LeftTrigger;
    public byte RightTrigger;
    public short ThumbLX;
    public short ThumbLY;
    public short ThumbRX;
    public short ThumbRY;
}

internal sealed record SdlPad(ushort Vendor, ushort Product, string Name, string Serial);

// SDL reads every controller, Valve's included: those only reach a game through Steam Input, which never
// applies to a game Steam didn't start. The game is shown one pad, driven by whichever controller was
// pressed last.
internal sealed unsafe class SdlControllers : IDisposable
{
    private const uint InitGamepad = 0x2000;
    private const int HintOverride = 2;
    private static readonly TimeSpan ScanInterval = TimeSpan.FromMilliseconds(500);

    private readonly IPluginLog log;
    private readonly string library;
    private readonly Thread thread;
    private readonly object gate = new();
    private volatile bool stopping;
    private SdlPad? pad;
    private XInputGamepad state;
    private uint packet;
    private (ushort Low, ushort High)? rumble;

    private delegate* unmanaged<byte*, byte*, int, byte> setHintWithPriority;
    private delegate* unmanaged<uint, byte> init;
    private delegate* unmanaged<void> quit;
    private delegate* unmanaged<byte*> getError;
    private delegate* unmanaged<byte, void> setJoystickEventsEnabled;
    private delegate* unmanaged<byte, void> setGamepadEventsEnabled;
    private delegate* unmanaged<void> updateGamepads;
    private delegate* unmanaged<int*, uint*> getGamepads;
    private delegate* unmanaged<void*, void> free;
    private delegate* unmanaged<uint, ushort> getVendorForId;
    private delegate* unmanaged<uint, ushort> getProductForId;
    private delegate* unmanaged<uint, byte*> getNameForId;
    private delegate* unmanaged<uint, nint> openGamepad;
    private delegate* unmanaged<nint, byte*> getSerial;
    private delegate* unmanaged<nint, byte> gamepadConnected;
    private delegate* unmanaged<nint, int, byte> getButton;
    private delegate* unmanaged<nint, int, short> getAxis;
    private delegate* unmanaged<nint, ushort, ushort, uint, byte> rumbleGamepad;
    private delegate* unmanaged<nint, void> closeGamepad;
    private delegate* unmanaged<nint, byte*> getPath;
    private delegate* unmanaged<nint, int> getType;
    private delegate* unmanaged<int, int, void> setLogPriority;
    private delegate* unmanaged<delegate* unmanaged<nint, int, int, byte*, void>, nint, void> setLogOutput;

    private static IPluginLog? sdlLog;
    private static readonly TimeSpan StateReportInterval = TimeSpan.FromSeconds(3);

    // Raised on the SDL thread when SDL goes from no controllers to some, or back.
    public event Action? Changed;

    public SdlControllers(IPluginLog log, string library)
    {
        this.log = log;
        this.library = library;
        thread = new Thread(Run) { IsBackground = true, Name = "BakaStandaloneSim controllers" };
        thread.Start();
    }

    // The controller driving the game, or null when SDL has none and the game reads its own.
    public SdlPad? Pad
    {
        get { lock (gate) return pad; }
    }

    public bool TryRead(out XInputGamepad current, out uint number)
    {
        lock (gate)
        {
            current = state;
            number = packet;
            return pad != null;
        }
    }

    public void Rumble(ushort low, ushort high)
    {
        lock (gate) rumble = (low, high);
    }

    public void Dispose()
    {
        stopping = true;
        thread.Join(TimeSpan.FromSeconds(2));
    }

    private void Run()
    {
        WineHidBus.SdlThread = true;
        try
        {
            if (!Load()) return;
            // SDL's own input messages say which backend found each pad and why one was dropped.
            sdlLog = log;
            setLogOutput(&ForwardSdlLog, 0);
            setLogPriority(7, 3);
            Hints();
            if (init(InitGamepad) == 0)
            {
                log.Warning($"[Pad] Falling back to the game's own controller handling: SDL couldn't start ({Text(getError())}).");
                return;
            }
            setJoystickEventsEnabled(0);
            setGamepadEventsEnabled(0);
            log.Information("[Pad] SDL is watching for controllers.");
            Loop();
        }
        catch (Exception e)
        {
            log.Error(e, "[Pad] Falling back to the game's own controller handling: the SDL controller thread stopped.");
            if (Pad != null) Publish(null);
        }
    }

    private void Loop()
    {
        var open = new List<(uint Id, nint Handle, SdlPad Pad)>();
        var heard = new HashSet<uint>();
        var active = 0;
        var nextScan = DateTime.MinValue;
        var nextStateReport = DateTime.MinValue;
        var reported = new Dictionary<uint, XInputGamepad>();
        try
        {
            while (!stopping)
            {
                updateGamepads();
                for (var i = open.Count - 1; i >= 0; i--)
                {
                    if (gamepadConnected(open[i].Handle) != 0) continue;
                    log.Information($"[Pad] {open[i].Pad.Name} disconnected.");
                    closeGamepad(open[i].Handle);
                    open.RemoveAt(i);
                    active = 0;
                    if (open.Count == 0)
                    {
                        log.Information("[Pad] No controllers left; the game reads its own until one connects.");
                        Publish(null);
                    }
                    else Switch(open[0].Pad);
                }
                if (DateTime.UtcNow >= nextScan)
                {
                    nextScan = DateTime.UtcNow + ScanInterval;
                    var hadNone = open.Count == 0;
                    OpenNew(open);
                    if (hadNone && open.Count > 0) Publish(open[0].Pad);
                }
                if (open.Count > 0)
                {
                    var states = new XInputGamepad[open.Count];
                    for (var i = 0; i < open.Count; i++) states[i] = Read(open[i].Handle);
                    if (active >= open.Count) active = 0;
                    for (var i = 0; i < open.Count; i++)
                    {
                        if (!Pressed(states[i])) continue;
                        if (heard.Add(open[i].Id))
                            log.Information($"[Pad] SDL reads input from {open[i].Pad.Name} #{open[i].Id} (buttons {states[i].Buttons:X4}, left stick X {states[i].ThumbLX}).");
                        if (i != active && !Pressed(states[active]))
                        {
                            active = i;
                            Switch(open[i].Pad);
                        }
                    }
                    Store(open[active].Handle, states[active]);
                    if (DateTime.UtcNow >= nextStateReport)
                    {
                        nextStateReport = DateTime.UtcNow + StateReportInterval;
                        for (var i = 0; i < open.Count; i++)
                        {
                            var st = states[i];
                            if (reported.TryGetValue(open[i].Id, out var last) && last.Equals(st)) continue;
                            reported[open[i].Id] = st;
                            log.Information($"[Pad] State of #{open[i].Id}{(i == active ? " (driving the game)" : "")}: buttons {st.Buttons:X4}, left {st.ThumbLX},{st.ThumbLY}, right {st.ThumbRX},{st.ThumbRY}, triggers {st.LeftTrigger},{st.RightTrigger}.");
                        }
                    }
                }
                Thread.Sleep(4);
            }
        }
        finally
        {
            // Closing hands the controller back its own mouse and keyboard mode.
            foreach (var pad in open) closeGamepad(pad.Handle);
            quit();
        }
    }

    private static bool Pressed(XInputGamepad state) =>
        state.Buttons != 0 || state.LeftTrigger > 64 || state.RightTrigger > 64 ||
        Math.Abs((int)state.ThumbLX) > 8000 || Math.Abs((int)state.ThumbLY) > 8000 ||
        Math.Abs((int)state.ThumbRX) > 8000 || Math.Abs((int)state.ThumbRY) > 8000;

    private void OpenNew(List<(uint Id, nint Handle, SdlPad Pad)> open)
    {
        int count;
        var ids = getGamepads(&count);
        if (ids == null) return;
        try
        {
            for (var i = 0; i < count; i++)
            {
                var id = ids[i];
                if (open.Exists(p => p.Id == id)) continue;
                var vendor = getVendorForId(id);
                var opened = openGamepad(id);
                if (opened == 0)
                {
                    log.Warning($"[Pad] Couldn't open {Text(getNameForId(id))}: {Text(getError())}");
                    continue;
                }
                var found = new SdlPad(vendor, getProductForId(id), Text(getNameForId(id)), Text(getSerial(opened)));
                log.Information($"[Pad] Opened {found.Name} #{id} ({found.Vendor:X4}:{found.Product:X4}), type {getType(opened)}, path {Text(getPath(opened))}.");
                open.Add((id, opened, found));
            }
        }
        finally
        {
            free(ids);
        }
    }

    private XInputGamepad Read(nint open)
    {
        var read = new XInputGamepad
        {
            ThumbLX = getAxis(open, 0),
            ThumbLY = (short)~getAxis(open, 1),
            ThumbRX = getAxis(open, 2),
            ThumbRY = (short)~getAxis(open, 3),
            LeftTrigger = (byte)(Math.Max((short)0, getAxis(open, 4)) >> 7),
            RightTrigger = (byte)(Math.Max((short)0, getAxis(open, 5)) >> 7),
        };
        // SDL button numbers to XInput bits.
        ReadOnlySpan<(int Button, ushort Bit)> map =
        [
            (0, 0x1000), (1, 0x2000), (2, 0x4000), (3, 0x8000), (4, 0x0020), (6, 0x0010), (7, 0x0040),
            (8, 0x0080), (9, 0x0100), (10, 0x0200), (11, 0x0001), (12, 0x0002), (13, 0x0004), (14, 0x0008),
        ];
        foreach (var (button, bit) in map)
            if (getButton(open, button) != 0) read.Buttons |= bit;
        return read;
    }

    private void Store(nint open, XInputGamepad read)
    {
        (ushort Low, ushort High)? wanted;
        lock (gate)
        {
            if (!state.Equals(read)) packet++;
            state = read;
            wanted = rumble;
            rumble = null;
        }
        if (wanted is var (low, high)) rumbleGamepad(open, low, high, 0);
    }

    private void Switch(SdlPad next)
    {
        lock (gate) pad = next;
        log.Information($"[Pad] The game now reads {next.Name}.");
    }

    private void Publish(SdlPad? found)
    {
        lock (gate)
        {
            pad = found;
            state = default;
            packet++;
        }
        Changed?.Invoke();
    }

    private void Hints()
    {
        Hint("SDL_HIDAPI_LIBUSB", "0");
        // Xbox pads are read through XInput, as on Windows. Under Wine, SDL's raw Xbox drivers take the
        // pad's HID device for a raw USB one, misread every report and see no input at all.
        foreach (var driver in new[] { "XBOX", "XBOX_360", "XBOX_360_WIRELESS", "XBOX_ONE", "GIP" })
            Hint($"SDL_JOYSTICK_HIDAPI_{driver}", "0");
        Hint("SDL_HIDAPI_ENUMERATE_ONLY_CONTROLLERS", "1");
        Hint("SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS", "1");
        // SDL would otherwise install SIGINT/SIGTERM handlers in the game.
        Hint("SDL_NO_SIGNAL_HANDLERS", "1");
        Hint("SDL_AUTO_UPDATE_JOYSTICKS", "0");
    }

    private void Hint(string name, string value)
    {
        var n = Encoding.UTF8.GetBytes(name + "\0");
        var v = Encoding.UTF8.GetBytes(value + "\0");
        fixed (byte* np = n, vp = v) setHintWithPriority(np, vp, HintOverride);
    }

    private bool Load()
    {
        nint handle;
        try
        {
            handle = NativeLibrary.Load(library);
        }
        catch (Exception e)
        {
            log.Warning($"[Pad] Falling back to the game's own controller handling: SDL couldn't be loaded ({e.Message}).");
            return false;
        }
        nint Get(string name) => NativeLibrary.GetExport(handle, name);
        setHintWithPriority = (delegate* unmanaged<byte*, byte*, int, byte>)Get("SDL_SetHintWithPriority");
        init = (delegate* unmanaged<uint, byte>)Get("SDL_Init");
        quit = (delegate* unmanaged<void>)Get("SDL_Quit");
        getError = (delegate* unmanaged<byte*>)Get("SDL_GetError");
        setJoystickEventsEnabled = (delegate* unmanaged<byte, void>)Get("SDL_SetJoystickEventsEnabled");
        setGamepadEventsEnabled = (delegate* unmanaged<byte, void>)Get("SDL_SetGamepadEventsEnabled");
        updateGamepads = (delegate* unmanaged<void>)Get("SDL_UpdateGamepads");
        getGamepads = (delegate* unmanaged<int*, uint*>)Get("SDL_GetGamepads");
        free = (delegate* unmanaged<void*, void>)Get("SDL_free");
        getVendorForId = (delegate* unmanaged<uint, ushort>)Get("SDL_GetGamepadVendorForID");
        getProductForId = (delegate* unmanaged<uint, ushort>)Get("SDL_GetGamepadProductForID");
        getNameForId = (delegate* unmanaged<uint, byte*>)Get("SDL_GetGamepadNameForID");
        openGamepad = (delegate* unmanaged<uint, nint>)Get("SDL_OpenGamepad");
        getSerial = (delegate* unmanaged<nint, byte*>)Get("SDL_GetGamepadSerial");
        gamepadConnected = (delegate* unmanaged<nint, byte>)Get("SDL_GamepadConnected");
        getButton = (delegate* unmanaged<nint, int, byte>)Get("SDL_GetGamepadButton");
        getAxis = (delegate* unmanaged<nint, int, short>)Get("SDL_GetGamepadAxis");
        rumbleGamepad = (delegate* unmanaged<nint, ushort, ushort, uint, byte>)Get("SDL_RumbleGamepad");
        closeGamepad = (delegate* unmanaged<nint, void>)Get("SDL_CloseGamepad");
        getPath = (delegate* unmanaged<nint, byte*>)Get("SDL_GetGamepadPath");
        getType = (delegate* unmanaged<nint, int>)Get("SDL_GetGamepadType");
        setLogPriority = (delegate* unmanaged<int, int, void>)Get("SDL_SetLogPriority");
        setLogOutput = (delegate* unmanaged<delegate* unmanaged<nint, int, int, byte*, void>, nint, void>)Get("SDL_SetLogOutputFunction");
        return true;
    }

    [UnmanagedCallersOnly]
    private static void ForwardSdlLog(nint user, int category, int priority, byte* message)
    {
        try
        {
            sdlLog?.Information($"[Pad] SDL ({category}/{priority}): {Text(message)}");
        }
        catch
        {
        }
    }

    private static string Text(byte* text) => text == null ? "" : Marshal.PtrToStringUTF8((nint)text) ?? "";
}
