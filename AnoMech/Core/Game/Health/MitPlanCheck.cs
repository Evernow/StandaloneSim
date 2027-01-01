using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.Game.Health;

// Strict: what the sheet needs has to be up as its hit is decided, whoever pressed it, or nobody lives.
internal sealed class MitPlanCheck
{
    private readonly SimWorld world;
    private readonly List<(MitRow Row, float At, List<(MitButton Button, PartyRole? Whose)> Needs)> rows = [];
    private readonly float startsAt, ahead;
    private readonly HashSet<MitRow> judged = [];
    // Whom each row hits, gathered over the frame it is decided in.
    private readonly Dictionary<MitRow, HashSet<SimCharacter>> struck = [];
    // When each shield the plan needs would run out by itself: one that a hit has used up counts till then.
    private readonly Dictionary<(MitButton Button, SimCharacter? On), float> shieldEnds = [];
    private readonly List<MitButton> shields = [];
    // For how long someone could have put it up in time, from near enough to the others.
    private readonly Dictionary<(MitRow Row, MitButton Button), float> within = [];
    private float last;

    // Before everyone dies of it.
    public event System.Action<uint, string, IReadOnlyList<MitButton>>? Failed;

    public MitPlanCheck(SimWorld world, IScenario scenario, MitPlan plan)
    {
        this.world = world;
        (startsAt, ahead) = (scenario.StartPoints?.Start.Start ?? 0f, scenario.StartPoints?.ClockAhead ?? 0f);
        if (world.Party.Health is not { } health || scenario.KnownHits is not { } known) return;
        // What nobody here has, or can have back in time, isn't asked for.
        foreach (var row in MitSchedule.Of(plan, plan.Of(scenario), known, MitSchedule.PartyOf(world), FightLevel.Now, startsAt).Where(p => p.Required && p.Fits && p.HitAt - startsAt >= Settle).GroupBy(p => p.Row))
            rows.Add((row.Key, row.First().HitAt, row.Select(p => (p.Line.Button, Whose: p.Line.Button.Reach == MitReach.Self ? p.Seat : (PartyRole?)null)).Distinct().ToList()));
        shields.AddRange(rows.SelectMany(r => r.Needs).Select(n => n.Button).Where(b => b.IsUsedUp).Distinct());
        health.Decided += OnDecided;
    }

    public void Tick()
    {
        // Every frame: one put up just before a hit is gone with it.
        foreach (var shield in shields)
            if (IsOnOne(shield))
                foreach (var who in world.Party.ActiveMembers())
                {
                    if (shield.LeftOn(who) is > 0f and var left) shieldEnds[(shield, who)] = world.Events.Elapsed + left;
                }
            else if (shield.IsUp(world)) shieldEnds[(shield, null)] = world.Events.Elapsed + shield.Left(world);
        var now = ahead + world.Events.Elapsed;
        var since = now - last;
        last = now;
        foreach (var (row, at, needs) in rows)
            foreach (var (button, whose) in needs)
                if (whose is null && now > at - button.SecondsAt(FightLevel.Now) && now < at - InTimeFrom
                    && world.Party.ActiveMembers().Any(m => m is ISimPartyMember its && button.HasIt(its.ClassJob) && (!m.IsAlive() || !m.ActionsLocked && button.GetsToMost(world, m))))
                    within[(row, button)] = within.GetValueOrDefault((row, button)) + since;
    }

    private bool InTime(MitButton button, IReadOnlyCollection<SimCharacter> struck)
        => button.IsUp(world, struck) || button.IsUsedUp && (IsOnOne(button) ? struck.Any(who => StillCounts(button, who)) : StillCounts(button, null));

    private bool StillCounts(MitButton button, SimCharacter? on) => shieldEnds.TryGetValue((button, on), out var ends) && world.Events.Elapsed < ends;

    private static bool IsOnOne(MitButton button) => button.Reach is MitReach.Self or MitReach.Partner or MitReach.Tank;

    // Nobody is asked for anything on a hit this soon after a start.
    private const float Settle = 4f;
    // A party shield takes its cast and the time it goes around.
    private const float InTimeFrom = 3f;
    // Less than this is no time to do it in.
    private const float TimeEnough = 2.5f;

    private bool CouldReach(MitRow row, float at, MitButton button)
        => within.GetValueOrDefault((row, button)) >= System.MathF.Min(TimeEnough, (System.MathF.Min(button.SecondsAt(FightLevel.Now), at - startsAt) - InTimeFrom) / 2f);
    // A hit this far off the time it always comes at is another one.
    private const float Late = 1.6f;

    private void OnDecided(SimCharacter target, uint actionId)
    {
        var now = ahead + world.Events.Elapsed;
        var (row, at, needs) = rows.Where(r => r.Row.Actions.Contains(actionId)).OrderBy(r => System.MathF.Abs(r.At - now)).FirstOrDefault();
        if (row is null || System.MathF.Abs(at - now) > Late) return;
        if (!judged.Add(row))
        {
            if (struck.TryGetValue(row, out var so)) so.Add(target);
            return;
        }
        struck[row] = [target];
        // Everyone it hits is known by the end of the frame.
        world.Events.Add(0f, () =>
        {
            struck.Remove(row, out var all);
            Judge(row, at, needs, all!, actionId);
        });
    }

    private void Judge(MitRow row, float at, List<(MitButton Button, PartyRole? Whose)> needs, IReadOnlyCollection<SimCharacter> struck, uint actionId)
    {
        // A tank's own is for a hit on them, whatever the other tank has up, and no use on one that can't hurt them.
        var missing = needs.Where(n => n.Whose is null || struck.Any(s => s is ISimPartyMember member && member.Role == n.Whose && (n.Button == MitButton.Invulnerability || !MitButton.Invulnerability.IsUp(world, [s])))).Where(n => (n.Whose is not null || CouldReach(row, at, n.Button)) && !InTime(n.Button, n.Whose is { } owner && world.Party.Get(owner) is { } own ? [own] : struck)).ToList();
        if (missing.Count == 0) return;
        var why = $"{string.Join(", ", missing.Select(n => n.Button.NameFor(n.Whose is { } seat && world.Party.Get(seat) is ISimPartyMember { ClassJob: var job } ? job : (byte)0, FightLevel.Now)).Distinct())} not up for {row.Hit}";
        DiagnosticLog.Info($"[Health] The sheet needs {why}.");
        Failed?.Invoke(actionId, row.InWords, missing.Select(n => n.Button).Distinct().ToList());
        foreach (var who in world.Party.ActiveMembers().Where(m => m.IsAlive()).ToList()) who.Die(actionId, why);
    }
}
