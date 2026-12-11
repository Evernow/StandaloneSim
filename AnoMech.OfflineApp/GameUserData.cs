namespace AnoMech.OfflineApp;

// The offline game's own settings folder, refreshed from the real one at each launch. The real folder
// is only ever read: settings, saved appearances and each character's config, never the chat logs.
internal static class GameUserData
{
    private const string CharacterPrefix = "FFXIV_CHR";

    public static void Copy(string from, string to)
    {
        if (!Directory.Exists(from)) throw new LaunchException($"There are no game settings at {from}. Log in once so the game saves them.");
        var source = Path.TrimEndingDirectorySeparator(Path.GetFullPath(from));
        var target = Path.TrimEndingDirectorySeparator(Path.GetFullPath(to));
        if (Within(source, target) || Within(target, source))
            throw new LaunchException($"{AppFolder.Name}'s folder can't be inside the game's settings folder.");

        Directory.CreateDirectory(target);
        var characters = new DirectoryInfo(source).GetDirectories(CharacterPrefix + "*");
        foreach (var stale in Directory.GetDirectories(target))
            if (!characters.Any(c => c.Name.Equals(Path.GetFileName(stale), StringComparison.OrdinalIgnoreCase)))
                Directory.Delete(stale, recursive: true);

        CopyFiles(source, target, ".cfg", ".dat");
        foreach (var character in characters)
        {
            var copy = Directory.CreateDirectory(Path.Combine(target, character.Name));
            CopyFiles(character.FullName, copy.FullName, ".dat");
            // Offline mode lists characters by when they were last played.
            copy.LastWriteTimeUtc = character.LastWriteTimeUtc;
        }
    }

    private static bool Within(string path, string folder)
        => path.Equals(folder, StringComparison.OrdinalIgnoreCase)
           || path.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    // A copy with the original's size and time is left as it is; the offline game's own writes never
    // reach these, since its file guard refuses them.
    private static void CopyFiles(string from, string to, params string[] extensions)
    {
        var wanted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in new DirectoryInfo(from).GetFiles())
        {
            if (!extensions.Contains(file.Extension, StringComparer.OrdinalIgnoreCase)) continue;
            wanted.Add(file.Name);
            var path = Path.Combine(to, file.Name);
            var existing = new FileInfo(path);
            if (existing.Exists && existing.Length == file.Length && existing.LastWriteTimeUtc == file.LastWriteTimeUtc) continue;
            // The normal game may be running and writing these.
            using (var input = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var output = File.Create(path))
                input.CopyTo(output);
            File.SetLastWriteTimeUtc(path, file.LastWriteTimeUtc);
        }
        foreach (var stale in new DirectoryInfo(to).GetFiles())
            if (!wanted.Contains(stale.Name)) stale.Delete();
    }
}
