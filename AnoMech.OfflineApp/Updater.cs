using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

namespace AnoMech.OfflineApp;

// Each launch asks GitHub for the newest release and offers to put it in place of this exe. A release
// is the exe alone; the player's settings and logs live in the app folder and survive an update.
internal static class Updater
{
    private const string Repository = "Evernow/StandaloneSim";
    public static readonly string AssetName = OperatingSystem.IsWindows() ? AppFolder.Name + ".exe" : AppFolder.Name + "-x86_64.AppImage";
    // Another release feed, for trying an update without publishing one.
    private const string FeedVariable = "BAKASTANDALONESIM_UPDATE_FEED";
    public const string UpdatedArgument = "--updated";
    private const string ReplacedSuffix = ".old";
    private static readonly TimeSpan LookupTimeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan DownloadTimeout = TimeSpan.FromMinutes(10);
    // Builds that aren't releases carry this version and never replace themselves.
    private static readonly Version Unreleased = new(0, 0, 0, 0);

    public static Version Current { get; } = Normalized(typeof(Updater).Assembly.GetName().Version ?? Unreleased);

    // Whatever the player named it. On Linux, the AppImage the app runs from, which its runtime names;
    // the app itself runs from a read-only copy mounted out of it.
    private static string Exe => OperatingSystem.IsWindows() ? Environment.ProcessPath! : Environment.GetEnvironmentVariable("APPIMAGE")!;

    private static string Replaced => Exe + ReplacedSuffix;

    // True when a newer launcher was installed and started; this one should exit.
    public static bool Offer(string title, bool justUpdated)
    {
        // Off Windows only an AppImage can be replaced.
        if (string.IsNullOrEmpty(Exe)) return false;
        RemoveReplaced(justUpdated);
        if (Current == Unreleased) return false;

        var offer = Gui.Wait(Lookup);
        if (offer == null) return false;
        var release = offer.Newest;
        var asset = release.Asset!;

        if (!Dialogs.AskUpdate(title, $"{AppFolder.Name} {Show(release.Version)} is available. You have {Show(Current)}.\n\nUpdate now?", offer, Current))
            return false;

        var staging = Path.Combine(AppFolder.Root, "update");
        try
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true);
            Directory.CreateDirectory(staging);
            var download = Path.Combine(staging, AssetName);
            if (!UpdateWindow.Run(title, $"Downloading {AppFolder.Name} {Show(release.Version)}…", (progress, cancel) => Download(asset, download, progress, cancel)))
                return false;
            Install(download);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or HttpRequestException
                                      or OperationCanceledException or UpdateException)
        {
            Dialogs.Warning(title, $"The update couldn't be installed: {e.Message}\n\n{AppFolder.Name} {Show(Current)} will start instead.");
            return false;
        }
        finally
        {
            try
            {
                if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
        }

        Process.Start(new ProcessStartInfo(Exe) { UseShellExecute = false, ArgumentList = { UpdatedArgument } });
        return true;
    }

    private static UpdateOffer? Lookup()
    {
        try
        {
            using var client = Client(LookupTimeout);
            // The whole list, for the changes of any release the player skipped.
            var feed = Environment.GetEnvironmentVariable(FeedVariable) ?? $"https://api.github.com/repos/{Repository}/releases?per_page=30";
            using var response = client.GetAsync(feed).GetAwaiter().GetResult();
            // No release published yet.
            if (response.StatusCode == HttpStatusCode.NotFound) return null;
            response.EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(response.Content.ReadAsStream());
            return ReleaseFeed.Offer(ReleaseFeed.Read(json.RootElement, AssetName), Current);
        }
        // Offline, rate-limited or an unexpected answer: this launch goes on without updating.
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException
                                      or InvalidOperationException or UriFormatException or FormatException)
        {
            return null;
        }
    }

    private static async Task Download(ReleaseAsset asset, string path, IProgress<double> progress, CancellationToken cancel)
    {
        using var client = Client(DownloadTimeout);
        using var response = await client.GetAsync(asset.Download, HttpCompletionOption.ResponseHeadersRead, cancel);
        response.EnsureSuccessStatusCode();
        await using (var input = await response.Content.ReadAsStreamAsync(cancel))
        await using (var output = File.Create(path))
        {
            var buffer = new byte[81920];
            long done = 0;
            int read;
            while ((read = await input.ReadAsync(buffer, cancel)) > 0)
            {
                await output.WriteAsync(buffer.AsMemory(0, read), cancel);
                done += read;
                progress.Report((double)done / asset.Size);
            }
        }

        if (new FileInfo(path).Length != asset.Size) throw new UpdateException("the download was incomplete.");
        if (asset.Digest is { } digest && digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
        {
            await using var file = File.OpenRead(path);
            var hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(file, cancel));
            if (!hash.Equals(digest["sha256:".Length..], StringComparison.OrdinalIgnoreCase))
                throw new UpdateException("the download doesn't match the release.");
        }
    }

    // A running exe can be renamed but not overwritten, so this one moves aside and the next launch
    // removes it. The new one is copied in beside it first, so the swap itself is two renames.
    private static void Install(string download)
    {
        var incoming = Exe + ".new";
        File.Copy(download, incoming, overwrite: true);
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(incoming, File.GetUnixFileMode(Exe));
        try
        {
            File.Move(Exe, Replaced, overwrite: true);
            try
            {
                File.Move(incoming, Exe);
            }
            catch
            {
                File.Move(Replaced, Exe);
                throw;
            }
        }
        finally
        {
            if (File.Exists(incoming)) File.Delete(incoming);
        }
    }

    // The previous exe may still be closing when the new one starts.
    private static void RemoveReplaced(bool justUpdated)
    {
        var deadline = DateTime.UtcNow + (justUpdated ? TimeSpan.FromSeconds(5) : TimeSpan.Zero);
        while (File.Exists(Replaced))
        {
            try
            {
                File.Delete(Replaced);
                return;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                if (DateTime.UtcNow >= deadline) return;
                Thread.Sleep(200);
            }
        }
    }
    private static HttpClient Client(TimeSpan timeout)
    {
        var client = new HttpClient { Timeout = timeout };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue(AppFolder.Name, Show(Current)));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }

    private static Version Normalized(Version v) => ReleaseFeed.Normalized(v);

    private static string Show(Version v) => ReleaseFeed.Show(v);
}

internal sealed class UpdateException(string message) : Exception(message);
