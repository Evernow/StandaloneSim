using System.Runtime.InteropServices;

namespace AnoMech.OfflineApp;

// The loading screen's window as the X server has it, over a connection of its own: Avalonia's may hold
// requests it hasn't sent.
internal sealed class X11Cover : ICover
{
    private const string Library = "libX11.so.6";

    private readonly nint display;
    private readonly ulong window;

    private X11Cover(nint display, ulong window)
    {
        this.display = display;
        this.window = window;
    }

    public static X11Cover? For(nint window)
    {
        try
        {
            var display = XOpenDisplay(0);
            return display == 0 ? null : new X11Cover(display, (ulong)window);
        }
        catch (DllNotFoundException)
        {
            return null;
        }
    }

    // A window that no longer exists only fails the call: Avalonia's error handler, the process's one, ignores it.
    public bool Exists => XGetGeometry(display, window, out _, out _, out _, out _, out _, out _, out _) != 0;

    public void Remove()
    {
        XDestroyWindow(display, window);
        XSync(display, false);
    }

    public void Dispose() => XCloseDisplay(display);

    [DllImport(Library)]
    private static extern nint XOpenDisplay(nint name);

    [DllImport(Library)]
    private static extern int XCloseDisplay(nint display);

    [DllImport(Library)]
    private static extern int XGetGeometry(nint display, ulong drawable, out ulong root, out int x, out int y, out uint width,
                                           out uint height, out uint border, out uint depth);

    [DllImport(Library)]
    private static extern int XDestroyWindow(nint display, ulong window);

    [DllImport(Library)]
    private static extern int XSync(nint display, bool discard);
}
