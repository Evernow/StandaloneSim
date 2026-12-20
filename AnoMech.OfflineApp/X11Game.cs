using System.Runtime.InteropServices;
using Avalonia;

namespace AnoMech.OfflineApp;

// The game's window on Linux, an X11 window Wine makes. Inside a Flatpak the game has a second pid,
// its sandbox's, and Wine names the window by that one.
internal sealed class X11Game : IDisposable
{
    private const string Library = "libX11.so.6";
    private const int ClientMessage = 33;
    private const long SubstructureNotify = 1L << 19, SubstructureRedirect = 1L << 20;
    private const long FromApplication = 1;

    private readonly nint display;
    private readonly ulong root, clientList, windowPid, windowState, hidden, activeWindow;
    private readonly HashSet<long> pids;

    public ulong Window { get; private set; }

    private X11Game(nint display, HashSet<long> pids)
    {
        this.display = display;
        this.pids = pids;
        root = XDefaultRootWindow(display);
        clientList = XInternAtom(display, "_NET_CLIENT_LIST", false);
        windowPid = XInternAtom(display, "_NET_WM_PID", false);
        windowState = XInternAtom(display, "_NET_WM_STATE", false);
        hidden = XInternAtom(display, "_NET_WM_STATE_HIDDEN", false);
        activeWindow = XInternAtom(display, "_NET_ACTIVE_WINDOW", false);
    }

    public static X11Game? For(int pid)
    {
        nint display;
        try
        {
            display = XOpenDisplay(0);
        }
        catch (DllNotFoundException)
        {
            return null;
        }
        return display == 0 ? null : new X11Game(display, Pids(pid));
    }

    // Its pid in every namespace it's in.
    private static HashSet<long> Pids(int pid)
    {
        var pids = new HashSet<long> { pid };
        try
        {
            foreach (var line in File.ReadLines($"/proc/{pid}/status"))
                if (line.StartsWith("NSpid:", StringComparison.Ordinal))
                    foreach (var part in line["NSpid:".Length..].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
                        if (long.TryParse(part, out var inner)) pids.Add(inner);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
        return pids;
    }

    // Wine also makes small windows for the game's dialogs; the game's own is the largest.
    public bool Find()
    {
        var best = 0L;
        foreach (var window in Property(root, clientList))
        {
            if (Property(window, windowPid) is not [var pid, ..] || !pids.Contains((long)pid)) continue;
            var area = Area(window);
            if ((long)area.Width * area.Height <= best) continue;
            best = (long)area.Width * area.Height;
            Window = window;
        }
        return best > 0;
    }

    public PixelRect Area() => Area(Window);

    public bool Minimized => Property(Window, windowState).Contains(hidden);

    // Any of the game's windows, its dialogs included.
    public bool InFront => Property(root, activeWindow) is [var active, ..] && active != 0
                           && Property(active, windowPid) is [var pid, ..] && pids.Contains((long)pid);

    // Kept above the game, and only the game, by the window manager.
    public void Cover(nint window)
    {
        XSetTransientForHint(display, (ulong)window, Window);
        XFlush(display);
    }

    public void Activate()
    {
        var message = new ClientMessageEvent
        {
            Type = ClientMessage,
            Window = Window,
            MessageType = activeWindow,
            Format = 32,
            Data0 = FromApplication,
        };
        XSendEvent(display, root, false, SubstructureNotify | SubstructureRedirect, ref message);
        XFlush(display);
    }

    private PixelRect Area(ulong window)
    {
        if (XGetGeometry(display, window, out _, out _, out _, out var width, out var height, out _, out _) == 0
            || !XTranslateCoordinates(display, window, root, 0, 0, out var x, out var y, out _))
            return default;
        return new PixelRect(x, y, (int)width, (int)height);
    }

    // A 32-bit property comes back as one C long per item.
    private ulong[] Property(ulong window, ulong property)
    {
        if (XGetWindowProperty(display, window, property, 0, 4096, false, 0, out _, out var format, out var count, out _, out var data) != 0)
            return [];
        try
        {
            if (format != 32 || data == 0) return [];
            var items = new ulong[count];
            for (var i = 0; i < items.Length; i++) items[i] = (ulong)Marshal.ReadInt64(data, i * sizeof(long));
            return items;
        }
        finally
        {
            if (data != 0) XFree(data);
        }
    }

    public void Dispose() => XCloseDisplay(display);

    [StructLayout(LayoutKind.Sequential)]
    private struct ClientMessageEvent
    {
        public int Type;
        public ulong Serial;
        public int SendEvent;
        public nint Display;
        public ulong Window;
        public ulong MessageType;
        public int Format;
        public long Data0, Data1, Data2, Data3, Data4;
        // The XEvent union is 24 longs.
        private readonly long padding0, padding1, padding2, padding3, padding4, padding5, padding6, padding7, padding8, padding9, padding10, padding11;
    }

    [DllImport(Library)]
    private static extern nint XOpenDisplay(nint name);

    [DllImport(Library)]
    private static extern int XCloseDisplay(nint display);

    [DllImport(Library)]
    private static extern ulong XDefaultRootWindow(nint display);

    [DllImport(Library)]
    private static extern ulong XInternAtom(nint display, string name, bool onlyIfExists);

    [DllImport(Library)]
    private static extern int XGetWindowProperty(nint display, ulong window, ulong property, long offset, long length, bool delete,
                                                 ulong type, out ulong actualType, out int actualFormat, out ulong count,
                                                 out ulong bytesAfter, out nint data);

    [DllImport(Library)]
    private static extern int XFree(nint data);

    [DllImport(Library)]
    private static extern int XGetGeometry(nint display, ulong drawable, out ulong root, out int x, out int y, out uint width,
                                           out uint height, out uint border, out uint depth);

    [DllImport(Library)]
    private static extern bool XTranslateCoordinates(nint display, ulong source, ulong destination, int x, int y,
                                                     out int destinationX, out int destinationY, out ulong child);

    [DllImport(Library)]
    private static extern int XSetTransientForHint(nint display, ulong window, ulong owner);

    [DllImport(Library)]
    private static extern int XSendEvent(nint display, ulong window, bool propagate, long mask, ref ClientMessageEvent message);

    [DllImport(Library)]
    private static extern int XFlush(nint display);
}
