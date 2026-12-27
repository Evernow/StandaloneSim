using System.Globalization;
using System.Reflection;

namespace AnoMech.OfflineApp;

// What the launcher itself did on this start and the one before, beside the game's own logs.
internal static class LauncherLog
{
    private static readonly Lock Gate = new();
    private static string? file;

    public static void Start(string folder)
    {
        try
        {
            var path = Path.Combine(Directory.CreateDirectory(folder).FullName, "launcher.log");
            if (File.Exists(path)) File.Move(path, Path.ChangeExtension(path, ".old.log"), true);
            file = path;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return;
        }
        Write($"{AppFolder.Name} {Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion} on {System.Runtime.InteropServices.RuntimeInformation.OSDescription}");
        if (OperatingSystem.IsWindows()) return;
        Write($"Session: {Variable("XDG_SESSION_TYPE")}, desktop: {Variable("XDG_CURRENT_DESKTOP")}, "
            + $"X11 display: {Variable("DISPLAY")}, Wayland display: {Variable("WAYLAND_DISPLAY")}");
    }

    public static void Write(string line)
    {
        if (file == null) return;
        var text = $"{DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)} {line}{Environment.NewLine}";
        lock (Gate)
        {
            try
            {
                File.AppendAllText(file, text);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private static string Variable(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : "none";
}
