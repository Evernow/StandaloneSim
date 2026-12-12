using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using Dalamud.Hooking;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace AnoMech.OfflineBoot;

// The game asks every input device for its name as it starts, on its main thread. A device that
// never answers holds each of its interfaces for the driver's 5 seconds, and cancelling doesn't
// shorten that, so the request is left behind instead.
public sealed unsafe partial class Plugin : IDalamudPlugin
{
    // Devices that answer do so within a few milliseconds.
    private static readonly TimeSpan AnswerLimit = TimeSpan.FromMilliseconds(250);
    private const uint ShareReadWrite = 3;

    private delegate byte GetProductStringDelegate(nint device, byte* buffer, uint length);

    private readonly IPluginLog log;
    private readonly Hook<GetProductStringDelegate> hook;
    // One device shows up as several interfaces, and a silent one is silent on all of them.
    private readonly HashSet<(ushort Vendor, ushort Product)> silent = [];

    private readonly DlssSkip? dlss;
    private readonly TitleMusicMute? titleMusic;
    private readonly StartupDialogHide? startupDialog;

    public Plugin(IGameInteropProvider interop, IPluginLog log)
    {
        this.log = log;
        using (var progress = AnoMech.Offline.LoadingProgress.Open()) progress?.Reach(AnoMech.Offline.LoadingStep.StartingGame);
        var userFolder = Environment.GetEnvironmentVariable("ANOMECH_OFFLINE_APP");
        if (!string.IsNullOrEmpty(userFolder))
        {
            startupDialog = new StartupDialogHide(log);
            dlss = new DlssSkip(interop, log, userFolder);
            titleMusic = new TitleMusicMute(interop);
        }
        NativeLibrary.Load("hid.dll");
        hook = interop.HookFromSymbol<GetProductStringDelegate>("hid.dll", "HidD_GetProductString", Detour);
        hook.Enable();
    }

    public void Dispose()
    {
        startupDialog?.Dispose();
        dlss?.Dispose();
        titleMusic?.Dispose();
        hook.Dispose();
    }

    private byte Detour(nint device, byte* buffer, uint length)
    {
        if (buffer == null || length == 0) return hook.Original(device, buffer, length);
        // Answered by Windows itself, without asking the device.
        var attributes = new Attributes { Size = sizeof(Attributes) };
        var known = HidD_GetAttributes(device, &attributes) != 0;
        var model = (attributes.Vendor, attributes.Product);
        if (known)
        {
            lock (silent)
                if (silent.Contains(model)) return 0;
        }
        // A second open: a request left waiting on the caller's own would block its next one.
        var second = ReOpenFile(device, 0, ShareReadWrite, 0);
        if (second == -1) return hook.Original(device, buffer, length);

        var answer = new byte[length];
        byte answered = 0;
        var done = new ManualResetEventSlim();
        new Thread(() =>
        {
            fixed (byte* own = answer) answered = hook.Original(second, own, length);
            CloseHandle(second);
            done.Set();
        }) { IsBackground = true }.Start();

        if (!done.Wait(AnswerLimit))
        {
            if (known)
            {
                lock (silent) silent.Add(model);
            }
            log.Warning($"[Offline] Input device {attributes.Vendor:X4}:{attributes.Product:X4} didn't give its name within {AnswerLimit.TotalMilliseconds:0} ms; going on without it.");
            return 0;
        }
        if (answered != 0) answer.CopyTo(new Span<byte>(buffer, (int)length));
        return answered;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Attributes
    {
        public int Size;
        public ushort Vendor;
        public ushort Product;
        public ushort Version;
    }

    [LibraryImport("hid.dll")]
    private static partial byte HidD_GetAttributes(nint device, Attributes* attributes);

    [LibraryImport("kernel32.dll")]
    private static partial nint ReOpenFile(nint file, uint access, uint share, uint flags);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);
}
