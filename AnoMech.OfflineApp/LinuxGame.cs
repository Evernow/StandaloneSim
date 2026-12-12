using System.Text;

namespace AnoMech.OfflineApp;

// The game this launch started, among Linux's processes: the one carrying this launch's variable,
// which also tells it apart from a game the player has open themselves. Failing that, the one game
// that wasn't running before.
internal static class LinuxGame
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(15);

    public static HashSet<int> Running() => Games().Select(g => g.Pid).ToHashSet();

    public static int? Find(string variable, string value, IReadOnlySet<int> before)
    {
        var wanted = Encoding.UTF8.GetBytes($"{variable}={value}\0");
        var deadline = DateTime.UtcNow + Wait;
        while (true)
        {
            var games = Games().ToList();
            foreach (var (pid, folder) in games)
            {
                try
                {
                    if (File.ReadAllBytes(Path.Combine(folder, "environ")).AsSpan().IndexOf(wanted) >= 0) return pid;
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                }
            }
            if (DateTime.UtcNow >= deadline)
                return games.Select(g => g.Pid).Where(p => !before.Contains(p)).ToList() is [var only] ? only : null;
            Thread.Sleep(250);
        }
    }

    private static IEnumerable<(int Pid, string Folder)> Games()
    {
        foreach (var folder in Directory.EnumerateDirectories("/proc"))
        {
            if (!int.TryParse(Path.GetFileName(folder), out var pid)) continue;
            string name;
            try
            {
                name = File.ReadAllText(Path.Combine(folder, "comm"));
            }
            // Gone already.
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                continue;
            }
            if (name.StartsWith("ffxiv_dx11", StringComparison.OrdinalIgnoreCase)) yield return (pid, folder);
        }
    }
}
