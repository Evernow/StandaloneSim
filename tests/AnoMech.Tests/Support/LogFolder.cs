using System.Formats.Tar;
using System.IO.Compression;
using System.Reflection;
using AnoMech.Core;
using AnoMech.Feedback;
using Dalamud.Plugin;

namespace AnoMech.Tests;

// The plugin's own log on disk, as in the standalone app, by a clock the test sets.
internal sealed class LogFolder : IDisposable
{
    private readonly PluginServicesState services = new();

    public string Root { get; } = Directory.CreateTempSubdirectory("anomech-logs-").FullName;
    public string Logs => Path.Combine(Root, "logs");
    // Null for the PC's own clock.
    public DateTime? Now { get; set; }

    public LogFolder()
    {
        Directory.CreateDirectory(Logs);
        var installed = DispatchProxy.Create<IDalamudPluginInterface, InstalledPlugin>();
        ((InstalledPlugin)(object)installed).Dll = new FileInfo(Path.Combine(Directory.CreateDirectory(Path.Combine(Root, "plugin")).FullName, "AnoMech.dll"));
        DalamudServices.Install(nameof(Plugin.PluginInterface), installed);
        DiagnosticLog.Shutdown();
        DiagnosticLog.Clock = () => Now ?? DateTime.Now;
        DiagnosticLog.Initialize();
        DiagnosticLog.BeginOffline();
    }

    public LogSources Sources => new(DiagnosticLog.LogDirectory, [], false, null, new LogMask([]));

    public void LogAt(DateTime time, string line)
    {
        Now = time;
        DiagnosticLog.Info(line);
        DiagnosticLog.Flush();
    }

    public static Dictionary<string, string> Unpack(Stream packed)
    {
        using var tar = new TarReader(new BrotliStream(packed, CompressionMode.Decompress, leaveOpen: true));
        var files = new Dictionary<string, string>();
        while (tar.GetNextEntry() is { } entry)
            files.Add(entry.Name, entry.DataStream is { } text ? new StreamReader(text).ReadToEnd().ReplaceLineEndings("\n") : "");
        return files;
    }

    // Every session in it, oldest first.
    public static string Sessions(Dictionary<string, string> packed)
        => string.Concat(packed.Where(file => file.Key.StartsWith(RecentLogs.SessionsFolder)).Select(file => file.Value));

    public static Dictionary<string, string> Unzip(string file)
    {
        using var zip = ZipFile.OpenRead(file);
        return zip.Entries.ToDictionary(entry => entry.FullName, entry => new StreamReader(entry.Open()).ReadToEnd().ReplaceLineEndings("\n"));
    }

    public void Dispose()
    {
        DiagnosticLog.EndOffline();
        DiagnosticLog.Shutdown();
        DiagnosticLog.Clock = () => DateTime.Now;
        services.Dispose();
        Directory.Delete(Root, true);
    }

    public class InstalledPlugin : DalamudStandIns.Interface
    {
        public FileInfo Dll { get; set; } = null!;

        protected override object? Invoke(MethodInfo? method, object?[]? args)
            => method?.Name == $"get_{nameof(IDalamudPluginInterface.AssemblyLocation)}" ? Dll
                : method?.Name == $"get_{nameof(IDalamudPluginInterface.ConfigDirectory)}" ? Dll.Directory
                : base.Invoke(method, args);
    }
}
