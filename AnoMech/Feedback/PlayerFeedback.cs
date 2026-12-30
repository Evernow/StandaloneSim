using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AnoMech.Core;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.UserActions;
using AnoMech.Multiplayer;
using AnoMech.Offline;

namespace AnoMech.Feedback;

// What goes along with a player's words: what they were running and playing, and where their logs
// are. KeepIn: the folder for what can't be sent. Gathered on the frame, at the click.
internal sealed record PlayerFeedback(Dictionary<string, string> Details, LogSources Logs, string KeepIn)
{
    // The operator of the relay picks who gets the mail by this.
    public const string PluginName = "StandaloneSim";

    public static PlayerFeedback Gather(ScenarioSelection? selection)
        => new(DetailsOf(selection), FindLogs(), Path.Combine((AppFolder ?? Plugin.PluginInterface.ConfigDirectory).FullName, "unsent-feedback"));

    // The app keeps its logs beside the plugin it wrote out; null in the normal game.
    private static DirectoryInfo? AppFolder => OfflineApp.Active ? Plugin.PluginInterface.AssemblyLocation.Directory?.Parent : null;

    private static Dictionary<string, string> DetailsOf(ScenarioSelection? selection)
    {
        var details = new Dictionary<string, string>
        {
            ["Build"] = PluginBuildInfo.Checksum,
            ["Played in"] = OfflineApp.Active ? "the standalone app" : Plugin.Game.World.Map.IsInInstance ? "the normal game, in the sim" : "the normal game",
            ["System"] = HostSystem.Describe(),
        };
        var mp = Plugin.Multiplayer;
        if (Plugin.Game.LastRun is { } run)
        {
            details["Scenario"] = $"{run.Scenario.Phase.Zone.Name}: {run.Name}{(run.Ended ? " (over)" : "")}";
            details["Outcome"] = Outcome(run);
            if (mp.StratOf(run) is { } strat) details["Strat"] = StratName(strat.Group, strat.Name);
            details["Settings"] = run.InWords;
        }
        else if (selection is { } picked)
        {
            details["Scenario"] = $"{picked.Scenario.Phase.Zone.Name}: {picked.Scenario.NameWithStart(picked.Scenario.DisplayName())} (picked, not played yet)";
            if (picked.StratAi is { } strat) details["Strat"] = StratName(strat.Group, strat.Name);
        }
        if (Plugin.Game.World.Party.Player != null) details["Role"] = $"{Plugin.Game.World.Party.PlayerRole}";
        if (Natives.BattleCharas.LocalPlayer is { Exists: true, ClassJob: var job }) details["Job"] = Enum.IsDefined((JobId)job) ? $"{(JobId)job}" : $"{job}";
        details["God mode"] = Plugin.Game.GodMode ? "on" : "off";
        details["Resolve your own actions"] = Natives.UserActions.Enabled ? "on" : "off";
        details["Simulated ping"] = Plugin.Ping?.Timing is { Ms: var ms } ? $"{ms} ms" : "off";
        details["Multiplayer"] = mp.SessionCode is not { } room ? "no"
            : $"{(mp.IsHost ? "host" : "guest")} of room {room}, {mp.Session.Names.Count} players{(mp.MyClaimedRole is { } seat ? $", as {seat}" : "")}{(mp.IsReconnecting ? ", reconnecting" : "")}";
        details["Relay"] = Plugin.Config.UseCustomRelay ? "their own" : "the default one";
        return details;
    }

    private static string StratName(string? group, string name) => group is null ? name : $"{name} ({group})";

    private static string Outcome(ScenarioSession run)
        => run.Issues.Count == 0 ? run.StatusInWords : $"{run.StatusInWords}: {string.Join("; ", run.Issues.Take(5).Select(issue => $"{issue.Description} at {issue.Time:0.0} s"))}";

    private static LogSources FindLogs()
    {
        var config = Plugin.Config;
        var userFolder = Path.GetFileName(Path.TrimEndingDirectorySeparator(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)));
        var mask = new LogMask([Environment.UserName, userFolder],
            [config.RelayAccessToken, config.PeerSecret, .. OwnRelayHosts(config)]);
        if (AppFolder is { } app)
        {
            var folder = Path.Combine(app.FullName, "logs");
            return new LogSources(DiagnosticLog.LogDirectory, [Path.Combine(folder, "dalamud.old.log"), Path.Combine(folder, "dalamud.log")], false, folder, mask);
        }
        // The normal game's are the launcher's, where other plugins' lines are nobody's business.
        // XIVLauncher.Core keeps them one folder further in than XIVLauncher.
        var launcher = Plugin.PluginInterface.ConfigDirectory.Parent?.Parent?.FullName;
        string[] logs = launcher is null ? [] : [.. new[] { launcher, Path.Combine(launcher, "logs") }
            .SelectMany(folder => new[] { "dalamud.old.log", "dalamud.log" }.Select(name => Path.Combine(folder, name))).Where(File.Exists)];
        return new LogSources(DiagnosticLog.LogDirectory, logs, true, null, mask);
    }

    // The addresses of a server the player runs or was given; the default one's are public.
    private static IEnumerable<string?> OwnRelayHosts(Configuration config)
    {
        var own = new List<string> { config.RelayServerUrl };
        if (Configuration.OriginOf(config.RelayGroupOrigin) != Configuration.OriginOf(DefaultRelay.Url))
            own.AddRange([config.HostRelayUrl, .. RelayGroups.Current?.Members.Select(member => member.Url) ?? []]);
        return own.Select(url => Uri.TryCreate(Configuration.OriginOf(url), UriKind.Absolute, out var uri) ? uri.Host : null).Where(host => host != DefaultRelay.Address);
    }
}
