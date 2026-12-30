using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace AnoMech.Feedback;

// Takes out of a line what it says about the PC rather than the game: the Windows account, the
// character's file id, internet addresses, other windows' titles, and whatever `own` names.
// Character names stay.
internal sealed partial class LogMask
{
    private const string Hidden = "(hidden)";

    private readonly Regex userFolder;
    private readonly string[] own;

    // own: too short to be found safely in other words, and it's skipped.
    public LogMask(string[] accountNames, params string?[] own)
    {
        var names = string.Concat(accountNames.Where(name => name.Length > 0).Select(name => Regex.Escape(name) + "|"));
        userFolder = new Regex($@"([\\/](?:users|home)[\\/]+)(?:{names}[^\\/\s""'<>|:;,)]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
        this.own = [.. own.OfType<string>().Where(word => word.Length >= 6).Distinct().OrderByDescending(word => word.Length)];
    }

    public string Of(string line)
    {
        line = userFolder.Replace(line, "$1" + Hidden);
        line = MountedDisk().Replace(line, "$1" + Hidden);
        line = WindowTitle().Replace(line, "$1" + Hidden);
        line = CharacterId().Replace(line, "$1" + Hidden);
        line = Address().Replace(line, Hidden);
        foreach (var word in own) line = line.Replace(word, Hidden, StringComparison.OrdinalIgnoreCase);
        return line;
    }

    // Linux names the folder of another disk after the user, and Wine shows it on Z:.
    [GeneratedRegex(@"((?:\bZ:|(?<![\w:)\\/.]))[\\/]+(?:run[\\/]+)?media[\\/]+)[^\\/\s""'<>|:;,)]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MountedDisk();

    // As the app's controller handling logged the window in front until v0.0.13.
    [GeneratedRegex(@"(\(foreground: \w+ class '[^']*' title ').*(?=' pid \d+)", RegexOptions.CultureInvariant)]
    private static partial Regex WindowTitle();

    // Bare, too, as offline mode names a character. The build's checksum is as long.
    [GeneratedRegex(@"(\bFFXIV_CHR|(?<!\bbuild=)\b)[0-9A-F]{16}\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CharacterId();

    // Only with its port, as errors show it: bare, it reads like a version number.
    [GeneratedRegex(@"(?:\b\d{1,3}(?:\.\d{1,3}){3}|\[[0-9A-F]*:[0-9A-F:.]*(?:%\w+)?\]):\d{1,5}\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Address();
}
