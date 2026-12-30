using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Offline;

namespace AnoMech.Core;

// Follows whether this client draws the body of its own player and of everyone in the party: a
// report of an invisible player names one screen, and only that screen's log can tell what hid them.
// Logs each change, the whole party where a run starts, freezes and ends, and all there is to know
// about a body that stays gone.
internal sealed class BodyLog : IDisposable
{
    // The longest an animation hides a body on purpose, a rewind's, is 0.7 s.
    private const double MissingSeconds = 2;
    // One long frame alone is no body gone missing.
    private const int MissingFrames = 30;
    private const float GoneOpacity = 0.1f;
    // A model follows its character within a step; further off, the nameplate stands alone.
    private const float AstrayYalms = 5f;
    // How long a character that left the party is looked for: one that arrives late has nobody to show it.
    private const double AbandonedSeconds = 1, LookForSeconds = 30;
    private const int ChangesKept = 20, LinesPerMinute = 30;
    private const int StatusSlots = 60;

    private sealed class Body(IBattleCharaProxy chara, uint spawnedAs, double since)
    {
        public readonly IBattleCharaProxy Chara = chara;
        public readonly uint SpawnedAs = spawnedAs;
        public string Name = "";
        public BodyState? Last;
        public string? Gone;
        // Since when it is as visible as it is; before it arrived, since it was asked for.
        public double Since = since;
        // Since when it has been missing with the zone there to stand in.
        public double MissingSince;
        public int MissingFrames;
        public bool Reported;
        public readonly Queue<string> Changes = [];
        public double MinuteFrom;
        public int LinesThisMinute;
    }

    private readonly Game.Game game;
    private readonly TimeProvider time;
    private readonly Dictionary<SimCharacter, Body> members = [];
    private readonly List<(Body Body, double Left, double? Seen)> left = [];
    private Body? own;
    private bool frozen;

    public BodyLog(Game.Game game, TimeProvider? time = null)
    {
        this.game = game;
        this.time = time ?? TimeProvider.System;
        ControlTrail.Clear();
        game.RunStarted += OnRunStarted;
        game.RunEnded += OnRunEnded;
    }

    public void Dispose()
    {
        game.RunStarted -= OnRunStarted;
        game.RunEnded -= OnRunEnded;
    }

    private double Now => time.GetElapsedTime(0).TotalSeconds;

    private void OnRunStarted(RunScenarioParams p, bool local)
    {
        frozen = false;
        Follow();
        LogEveryone("Run started");
    }

    private void OnRunEnded() => LogEveryone("Run ended");

    // After the frame's own ticks.
    public void Tick()
    {
        Follow();
        var paused = game.LastRun is { Paused: true };
        if (paused && !frozen) LogEveryone("Run frozen", inDetail: true);
        frozen = paused;
    }

    private void Follow()
    {
        var party = game.World.Party;
        // In the normal game, what the player does outside a practice is nobody's business.
        if (Natives.Zone.IsActive || OfflineApp.Active)
        {
            own ??= new Body(Natives.BattleCharas.LocalPlayer, 0, Now);
            Watch(own, party.Player != null ? $"{party.PlayerRole} (this player)" : "This player");
        }
        else own = null;
        var seated = party.FilledSlots().Where(s => s.member is SimNpc).ToList();
        foreach (var (role, member) in seated)
        {
            if (member.Proxy is not { } chara) continue;
            if (!members.TryGetValue(member, out var body)) members[member] = body = new Body(chara, ((SimNpc)member).SpawnedAs, Now);
            Watch(body, $"{role}{(member is SimNetworkPuppet puppet ? puppet.BotDriven ? " (a bot elsewhere)" : " (another player)" : "")}");
        }
        foreach (var (member, body) in members)
        {
            if (seated.Exists(s => ReferenceEquals(s.member, member))) continue;
            members.Remove(member);
            left.Add((body, Now, null));
        }
        LookForAbandoned();
    }

    private void Watch(Body body, string name)
    {
        body.Name = name;
        if (!body.Chara.Exists)
        {
            if (body.Last is null) return;
            Log(body, $"no longer there; it was {(body.Gone is null ? "visible" : $"not visible ({body.Gone})")}");
            (body.Last, body.Gone, body.Since, body.Reported) = (null, null, Now, false);
            return;
        }
        var now = body.Chara.Body;
        var gone = WhyGone(body.Chara, now);
        if (body.Last is not { } was)
        {
            Log(body, $"there after {Now - body.Since:F1} s, slot {body.Chara.Slot}, 0x{body.Chara.EntityId:X}, {(gone is null ? "visible" : $"not visible yet ({gone})")}; {Look(body.Chara)}");
            (body.Since, body.MissingSince, body.MissingFrames) = (Now, Now, 0);
        }
        else if (Changed(was, now, body.Gone, gone, Now - body.Since) is { } change)
        {
            Log(body, change);
            if (body.Gone is null != gone is null) (body.Since, body.Reported) = (Now, false);
        }
        (body.Last, body.Gone) = (now, gone);
        if (gone is null || Loading) (body.MissingSince, body.MissingFrames) = (Now, 0);
        else body.MissingFrames++;
        if (body.Reported || body.MissingFrames < MissingFrames || Now - body.MissingSince < MissingSeconds) return;
        body.Reported = true;
        Report(body);
    }

    private static bool Loading => Natives.Zone is { IsActive: true, HasLoaded: false };

    // Null for a body there to be seen.
    private static string? WhyGone(IBattleCharaProxy chara, BodyState body)
    {
        if (!body.HasModel) return "it has no model";
        List<string> why = [];
        if (!body.PartsLoaded) why.Add("no part of its model is loaded");
        if (!body.Drawn) why.Add($"its model is switched off, switches 0x{body.Switches:X}");
        if (body.Opacity < GoneOpacity) why.Add($"opacity {body.Opacity:F2}");
        if (Vector3.Distance(body.ModelAt, chara.Position) is > AstrayYalms and var off) why.Add($"its model stands {off:F1} y away");
        return why.Count == 0 ? null : string.Join(", ", why);
    }

    private static string? Changed(BodyState was, BodyState now, string? wasGone, string? gone, double seconds)
    {
        List<string> changes = [];
        if (wasGone is null && gone is not null) changes.Add($"went invisible: {gone}");
        else if (wasGone is not null && gone is null) changes.Add($"visible again after {seconds:F1} s");
        else if (wasGone is not null && (was.HasModel, was.PartsLoaded, was.Drawn) != (now.HasModel, now.PartsLoaded, now.Drawn)) changes.Add($"still invisible, now {gone}");
        if (was.Switches != now.Switches) changes.Add($"switches 0x{was.Switches:X} -> 0x{now.Switches:X}");
        if (was.Warping != now.Warping) changes.Add(now.Warping ? "warp began" : "warp over");
        return changes.Count == 0 ? null : string.Join("; ", changes);
    }

    private void Log(Body body, string change)
    {
        if (body.Changes.Count == ChangesKept) body.Changes.Dequeue();
        body.Changes.Enqueue($"{DiagnosticLog.Clock():HH:mm:ss.fff} {change}");
        if (Now - body.MinuteFrom >= 60) (body.MinuteFrom, body.LinesThisMinute) = (Now, 0);
        if (++body.LinesThisMinute > LinesPerMinute) return;
        DiagnosticLog.Info($"[Body] {When}{body.Name}: {change}.{(body.LinesThisMinute == LinesPerMinute ? " Changes too often; not logged for the rest of this minute." : "")}");
    }

    private string When => game.ActiveScenario != null ? $"{game.Events.Elapsed:F2} s, " : "";

    private void Report(Body body)
    {
        DiagnosticLog.Warn($"[Body] {When}{body.Name} has had no visible body for {Now - body.Since:F1} s: {body.Gone}. {Everyone(body)}");
        DiagnosticLog.LogSnapshot($"The missing body of {body.Name}", Describe(body));
    }

    private string Describe(Body body)
    {
        var chara = body.Chara;
        var statuses = Enumerable.Range(0, StatusSlots).Select(chara.StatusAt).OfType<StatusSlot>().Where(s => s.StatusId != 0)
            .Select(s => $"{Natives.Data.StatusName(s.StatusId)} ({s.StatusId}) param {s.Param}");
        return string.Join(Environment.NewLine,
            $"0x{chara.EntityId:X} at slot {chara.Slot}, stands at {chara.Position}, {chara.Health}/{chara.MaxHealth} HP, targetable 0x{chara.TargetableStatus:X}",
            $"Drawn: {chara.DescribeDrawState()}",
            $"Seen by: {(own is null || own == body ? "" : $"{own.Chara.Position}, {own.Chara.DescribeDrawState()}")}",
            $"Animations: {chara.DescribeActionTimeline()}",
            $"Model parts: {chara.DescribeModelSlots()}",
            $"Look: {Look(chara)}",
            $"Statuses: {string.Join(", ", statuses)}",
            $"Last sent: {ControlTrail.Of(chara.EntityId)}",
            $"Last changes: {string.Join("; ", body.Changes)}");
    }

    private static string Look(IBattleCharaProxy chara)
        => chara.Appearance is not { } look ? "no look"
            : $"customize {Convert.ToHexString(look.Customize ?? [])}, weapons {Weapon(look.MainHand)} and {Weapon(look.OffHand)}, gear {string.Join(",", (look.Equipment ?? []).Select(piece => $"{piece:X}"))}";

    // In parts: whole, a feedback report takes it for a character's file id and hides it.
    private static string Weapon(ulong model) => $"{(ushort)model}-{(ushort)(model >> 16)}-{(ushort)(model >> 32)} dyes {(byte)(model >> 48)}/{(byte)(model >> 56)}";

    // The state of every body now, for a moment that a report is likely to be about. inDetail: with all
    // the client knows of each, for one that is gone in a way WhyGone doesn't know.
    public void LogEveryone(string moment, bool inDetail = false)
    {
        DiagnosticLog.Info($"[Body] {When}{moment}. {Everyone(null)}");
        if (!inDetail) return;
        var bodies = members.Values.Prepend(own).OfType<Body>().Where(b => b.Last != null).ToList();
        if (bodies.Count > 0)
            DiagnosticLog.LogSnapshot($"Every body, {moment}", string.Join(Environment.NewLine, bodies.Select(b => $"{b.Name}: {b.Chara.DescribeDrawState()}")));
    }

    private string Everyone(Body? but)
    {
        var all = members.Values.Prepend(own).OfType<Body>().Where(b => b != but).ToList();
        if (all.Count == 0) return "Nobody else is followed.";
        var bodies = all.Where(b => b.Last != null).ToList();
        var coming = all.Where(b => b.Last == null).Select(b => b.Name).ToList();
        var gone = bodies.Where(b => b.Gone != null).Select(b => $"{b.Name} for {Now - b.Since:F1} s ({b.Gone})").ToList();
        var visible = bodies.Where(b => b.Gone == null).Select(b => b.Name).ToList();
        return $"Visible: {(visible.Count > 0 ? string.Join(", ", visible) : "nobody")}. Not visible: {(gone.Count > 0 ? string.Join(", ", gone) : "nobody")}.{(coming.Count > 0 ? $" Not there: {string.Join(", ", coming)}." : "")}";
    }

    // Characters whose seat was emptied and that the client has all the same: nothing moves or shows them any more.
    private void LookForAbandoned()
    {
        for (var i = left.Count - 1; i >= 0; i--)
        {
            var (body, since, seen) = left[i];
            var there = body.SpawnedAs != 0 && body.Chara.Exists && body.Chara.EntityId == body.SpawnedAs
                        && !members.Values.Any(b => b.Chara.Slot == body.Chara.Slot);
            if (there && seen is { } from && Now - from >= AbandonedSeconds)
            {
                var gone = WhyGone(body.Chara, body.Chara.Body);
                DiagnosticLog.Warn($"[Body] {When}{body.Name}'s character is still there {Now - since:F1} s after its seat was emptied, {(gone is null ? "visible" : $"not visible ({gone})")}: nobody plays it.");
                DiagnosticLog.LogSnapshot($"The abandoned character of {body.Name}", Describe(body));
                left.RemoveAt(i);
            }
            else if (!there && Now - since > LookForSeconds) left.RemoveAt(i);
            else left[i] = (body, since, there ? seen ?? Now : null);
        }
    }
}
