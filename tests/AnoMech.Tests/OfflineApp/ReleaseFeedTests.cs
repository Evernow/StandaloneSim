using System.Text.Json;
using AnoMech.OfflineApp;

namespace AnoMech.Tests;

// What the launcher's update prompt offers and lists from GitHub's release feed.
public class ReleaseFeedTests
{
    private const string Asset = "BakaStandaloneSim.exe";
    private const string LinuxAsset = "BakaStandaloneSim-x86_64.AppImage";

    private static string Release(string tag, string? body, bool asset = true, bool prerelease = false, bool draft = false) =>
        JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["tag_name"] = tag,
            ["draft"] = draft,
            ["prerelease"] = prerelease,
            ["body"] = body,
            ["assets"] = asset
                ? new object[]
                {
                    new Dictionary<string, object?> { ["name"] = LinuxAsset + ".zsync", ["browser_download_url"] = $"https://example.com/{tag}/zsync", ["size"] = 3 },
                    new Dictionary<string, object?> { ["name"] = LinuxAsset, ["browser_download_url"] = $"https://example.com/{tag}/app", ["size"] = 2 },
                    new Dictionary<string, object?> { ["name"] = Asset, ["browser_download_url"] = $"https://example.com/{tag}/exe", ["size"] = 1, ["digest"] = "sha256:ab" },
                }
                : Array.Empty<object>(),
        });

    private static UpdateOffer? Offer(string current, params string[] releases)
    {
        var json = releases.Length == 1 ? releases[0] : $"[{string.Join(",", releases)}]";
        using var doc = JsonDocument.Parse(json);
        return ReleaseFeed.Offer(ReleaseFeed.Read(doc.RootElement, Asset), Version.Parse(current));
    }

    [Test]
    public void TheCommitTitlesAreTheListedChanges()
    {
        var offer = Offer("0.0.3.0", Release("v0.0.4", "- Fix offline GCD timing\n- Add Linux support\n"));
        Assert.That(offer!.Since.Single().Changes, Is.EqualTo(new[] { "Fix offline GCD timing", "Add Linux support" }));
    }

    [Test]
    public void BackendCommitsAreLeftOut()
    {
        var offer = Offer("0.0.3.0", Release("v0.0.4", "- Backend: Split the CI tests\n- Fix offline GCD timing\n- backend: tidy the relay\n"));
        Assert.That(offer!.Since.Single().Changes, Is.EqualTo(new[] { "Fix offline GCD timing" }));
    }

    [Test]
    public void GitHubsGeneratedNotesListOnlyTheChanges()
    {
        const string notes = "## What's Changed\r\n* Add rolls by @someone in https://github.com/o/r/pull/5\r\n\r\n"
                             + "## New Contributors\r\n* @someone made their first contribution in https://github.com/o/r/pull/5\r\n\r\n"
                             + "**Full Changelog**: https://github.com/o/r/compare/v0.0.3...v0.0.4";
        Assert.That(ReleaseFeed.Changes(notes), Is.EqualTo(new[] { "Add rolls" }));
        Assert.That(ReleaseFeed.Changes("**Full Changelog**: https://github.com/o/r/compare/v0.0.3...v0.0.4"), Is.Empty);
    }

    [Test]
    public void LinksAndMarkupShowAsPlainText()
    {
        Assert.That(ReleaseFeed.Changes("- Fix [the bar](https://example.com) in **TEA** for `UWU` (#12)\n1. Second\n- Second\nhttps://example.com"),
            Is.EqualTo(new[] { "Fix the bar in TEA for UWU", "Second" }));
    }

    [Test]
    public void AReleaseWithoutNotesListsNothing()
    {
        Assert.That(Offer("0.0.3.0", Release("v0.0.4", null))!.Since.Single().Changes, Is.Empty);
        Assert.That(ReleaseFeed.Changes(""), Is.Empty);
    }

    [Test]
    public void SkippedReleasesAreListedNewestFirst()
    {
        var offer = Offer("0.0.2.0",
            Release("v0.0.7", "- Draft", draft: true),
            Release("v0.0.6", "- Beta", prerelease: true),
            Release("v0.0.3", "- Third"),
            Release("v0.0.5", "- Fifth"),
            Release("v0.0.4", "- Fourth"),
            Release("v0.0.2", "- Mine"),
            Release("v0.0.1", "- First"));
        Assert.That(offer!.Newest.Version, Is.EqualTo(new Version(0, 0, 5, 0)));
        Assert.That(offer.Newest.Asset!.Download.ToString(), Is.EqualTo("https://example.com/v0.0.5/exe"));
        Assert.That(offer.Since.Select(r => r.Changes.Single()), Is.EqualTo(new[] { "Fifth", "Fourth", "Third" }));
    }

    // A release still building, or without this platform's file, isn't offered or listed.
    [Test]
    public void AReleaseWithoutThisPlatformsFileIsLeftOut()
    {
        var offer = Offer("0.0.3.0", Release("v0.0.5", "- Fifth", asset: false), Release("v0.0.4", "- Fourth"));
        Assert.That(offer!.Newest.Version, Is.EqualTo(new Version(0, 0, 4, 0)));
        Assert.That(offer.Since.Select(r => r.Changes.Single()), Is.EqualTo(new[] { "Fourth" }));
    }

    [Test]
    public void AnUpToDateLauncherIsOfferedNothing()
    {
        Assert.That(Offer("0.0.4.0", Release("v0.0.4", "- Fourth"), Release("v0.0.3", "- Third")), Is.Null);
        Assert.That(Offer("0.0.5.0", Release("v0.0.4", "- Fourth"), Release("v0.0.3", "- Third")), Is.Null);
        Assert.That(Offer("0.0.3.0", Release("v0.0.4", "- Fourth", asset: false)), Is.Null);
        Assert.That(Offer("0.0.3.0", "[]"), Is.Null);
    }

    // The .zsync is for AppImageUpdate; the app itself downloads the whole AppImage.
    [Test]
    public void TheLinuxUpdateIsTheAppImageNotItsZsync()
    {
        using var doc = JsonDocument.Parse(Release("v0.0.4", "- Fourth"));
        var release = ReleaseFeed.Read(doc.RootElement, LinuxAsset).Single();
        Assert.That(release.Asset!.Download.ToString(), Is.EqualTo("https://example.com/v0.0.4/app"));
    }

    // A test feed may serve one release rather than the list.
    [Test]
    public void ASingleReleaseFeedIsStillOffered()
    {
        var offer = Offer("0.0.3.0", Release("v0.0.4", "- Fourth"));
        Assert.That(offer!.Newest.Version, Is.EqualTo(new Version(0, 0, 4, 0)));
        Assert.That(offer.Newest.Asset!.Digest, Is.EqualTo("sha256:ab"));
    }
}
