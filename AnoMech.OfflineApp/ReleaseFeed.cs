using System.Text.Json;
using System.Text.RegularExpressions;

namespace AnoMech.OfflineApp;

internal sealed record ReleaseAsset(Uri Download, long Size, string? Digest);

// Asset is null when the release has no build for this platform.
internal sealed record PublishedRelease(Version Version, IReadOnlyList<string> Changes, ReleaseAsset? Asset);

// Newest is the release to install; Since is every release after the player's own up to it, newest first.
internal sealed record UpdateOffer(PublishedRelease Newest, IReadOnlyList<PublishedRelease> Since);

// GitHub's release feed and the change lists the update prompt shows from it.
internal static partial class ReleaseFeed
{
    // GitHub's release list, or a single release (a test feed may serve one).
    public static List<PublishedRelease> Read(JsonElement root, string assetName)
    {
        var releases = new List<PublishedRelease>();
        foreach (var release in root.ValueKind == JsonValueKind.Array ? root.EnumerateArray().ToList() : [root])
        {
            if (Flag(release, "draft") || Flag(release, "prerelease")) continue;
            if (!Version.TryParse(release.GetProperty("tag_name").GetString()?.TrimStart('v'), out var version)) continue;
            ReleaseAsset? asset = null;
            foreach (var file in release.GetProperty("assets").EnumerateArray())
            {
                if (file.GetProperty("name").GetString() != assetName) continue;
                var digest = file.TryGetProperty("digest", out var d) && d.ValueKind == JsonValueKind.String ? d.GetString() : null;
                asset = new ReleaseAsset(new Uri(file.GetProperty("browser_download_url").GetString()!), file.GetProperty("size").GetInt64(), digest);
                break;
            }
            var body = release.TryGetProperty("body", out var b) && b.ValueKind == JsonValueKind.String ? b.GetString() : null;
            releases.Add(new PublishedRelease(Normalized(version), Changes(body), asset));
        }
        return releases;
    }

    public static UpdateOffer? Offer(IEnumerable<PublishedRelease> releases, Version current)
    {
        var all = releases.OrderByDescending(r => r.Version).ToList();
        var newest = all.FirstOrDefault(r => r.Asset != null);
        if (newest == null || newest.Version <= current) return null;
        return new UpdateOffer(newest, all.Where(r => r.Version > current && r.Version <= newest.Version).ToList());
    }

    // A release's notes as plain lines: list markers, links and markup gone, and the parts of GitHub's
    // generated notes that aren't changes (headings, contributors, the compare link) left out, as are
    // the "Backend:" commits a player wouldn't notice.
    public static List<string> Changes(string? body)
    {
        var changes = new List<string>();
        foreach (var raw in (body ?? "").Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#') || line.StartsWith("<!--") || line.Contains("Full Changelog")
                || line.Contains("made their first contribution")) continue;
            line = ListMarker().Replace(line, "");
            if (line.StartsWith("Backend:", StringComparison.OrdinalIgnoreCase)) continue;
            line = Link().Replace(line, "$1");
            line = PullRequestCredit().Replace(line, "");
            line = PullRequestNumber().Replace(line, "");
            line = line.Replace("**", "").Replace("__", "").Replace("`", "").Trim();
            if (line.Length == 0 || BareUrl().IsMatch(line) || changes.Contains(line)) continue;
            changes.Add(line);
        }
        return changes;
    }

    public static Version Normalized(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0), Math.Max(v.Revision, 0));

    public static string Show(Version v) => v.Revision > 0 ? v.ToString(4) : v.ToString(3);

    private static bool Flag(JsonElement release, string name) =>
        release.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    [GeneratedRegex(@"^(?:[-*+]|\d+\.)\s+")]
    private static partial Regex ListMarker();

    [GeneratedRegex(@"\[([^\]]*)\]\([^)]*\)")]
    private static partial Regex Link();

    // "… by @someone in https://github.com/…/pull/12", as generated notes end each line.
    [GeneratedRegex(@"\s+by @\S+ in https?://\S+$")]
    private static partial Regex PullRequestCredit();

    [GeneratedRegex(@"\s*\(#\d+\)$")]
    private static partial Regex PullRequestNumber();

    [GeneratedRegex(@"^https?://\S+$")]
    private static partial Regex BareUrl();
}
