namespace AnoMech.OfflineApp;

// Everything the app keeps lives here rather than beside the exe, so the exe can sit anywhere,
// Downloads included, and leave nothing next to itself.
internal static class AppFolder
{
    public const string Name = "BakaStandaloneSim";

    public static string Root { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Name);

    // The plugins travel inside the exe; the game loads them from disk, so each launch writes out
    // whatever differs from the copies already here. Returns the folder holding them.
    public static string Plugins(string root, string name)
    {
        var prefix = name + "/";
        var assembly = typeof(AppFolder).Assembly;
        var folder = Directory.CreateDirectory(Path.Combine(root, name)).FullName;
        var wanted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var resource in assembly.GetManifestResourceNames())
        {
            if (!resource.StartsWith(prefix, StringComparison.Ordinal)) continue;
            var file = resource[prefix.Length..];
            wanted.Add(file);
            using var stream = assembly.GetManifestResourceStream(resource)!;
            var bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            var path = Path.Combine(folder, file);
            if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes)) continue;
            File.WriteAllBytes(path, bytes);
        }
        foreach (var stale in Directory.GetFiles(folder))
            if (!wanted.Contains(Path.GetFileName(stale))) File.Delete(stale);
        return folder;
    }
}
