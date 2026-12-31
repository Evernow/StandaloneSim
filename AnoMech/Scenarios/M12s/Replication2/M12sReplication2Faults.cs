using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.M12s.M12sConstants;
using Actions = AnoMech.Scenarios.M12s.M12sReplication2Actions;

namespace AnoMech.Scenarios.M12s;

// A mistake kills whoever made it, also where the real fight has only somebody else pay for it, or nobody. People belong
// where the strat has them at that moment: whoever is there did nothing wrong, and a spot of their own that works is fine.
internal sealed class M12sReplication2Faults
{
    private const float OnTheirSpot = 1.5f;
    private const float SlamReach = 5f, SpiteReach = 6f, ConeHalf = MathF.PI / 8f;
    private const int ForASlam = 3, ForASpite = 2;
    // Hits of the same moment.
    private const float AllHaveHit = 0.01f;

    private static readonly IReadOnlyList<EnemyAction> Ours =
    [
        Actions.FirefallSplash, Actions.ScaldingWaves, Actions.ManaBurst, Actions.HeavySlam, Actions.HemorrhagicProjection, Actions.SnakingKick, Actions.TimelessSpite,
        Actions.FirefallSplashReenacted, Actions.ScaldingWavesReenacted, Actions.ManaBurstReenacted, Actions.HeavySlamReenacted, Actions.HemorrhagicProjectionReenacted,
    ];

    private readonly M12sScript script;
    private readonly IReadOnlyList<SimCharacter> scalded;
    private readonly List<Stood> stood = [];
    private readonly List<(Vector3 Belongs, IReadOnlyList<SimCharacter> Hits)> slams = [];
    private SimCharacter? hasTheWrongTether;
    // Whoever he landed on, and how far from where they belong.
    private (SimCharacter? Who, float Off) broughtHim;
    private readonly HashSet<SimCharacter> dying = [];
    private bool isPaidFor;

    private sealed record Stood(SimCharacter Who, bool Strayed, Vector3 Belongs, bool Weak);

    public M12sReplication2Faults(M12sScript script, IReadOnlyList<SimCharacter> scalded)
    {
        (this.script, this.scalded) = (script, scalded);
        script.WhenResolved(Resolved);
    }

    private Vector3 Belongs(SimCharacter member) => script.World.Party.StratPosition(member);

    private float Off(SimCharacter member) => M12sScript.Apart(member.Position, Belongs(member));

    private bool Strayed(SimCharacter member) => Off(member) > OnTheirSpot;

    private float OffAsHeLanded(SimCharacter member) => member == broughtHim.Who ? broughtHim.Off : Off(member);

    // Together with whoever the hit kills, and not if another one already does.
    private void Pays(SimCharacter who, EnemyAction of, string why, float after = 0f) => PaysAt(script.World.Events.Elapsed + after + of.Timing.ImpactDelay, who, of, why);

    private void PaysAt(float time, SimCharacter who, EnemyAction of, string why)
    {
        isPaidFor = true;
        if (dying.Contains(who)) return;
        script.World.Events.Add(MathF.Max(0f, time - script.World.Events.Elapsed), () =>
        {
            if (who.IsAlive()) who.Die(of.ActionId, why);
        });
    }

    // -- The tethers lock --

    // Of those without their place's tether, or with another's too, whoever is farthest from where they should be getting it.
    public void TethersLock(IReadOnlyDictionary<PartyRole, IReadOnlyList<CloneAttack>> had)
    {
        var plan = M12sTetherPlan.Of(script.State.Plans.Replication2);
        hasTheWrongTether = had.Where(h => script.Rolls.UnderstudyPlaces.TryGet(h.Key, out var place) && !h.Value.SequenceEqual(plan.Of(place) is { } due ? [due] : []))
            .Select(h => script.World.Party.Get(h.Key)).OfType<SimCharacter>().Where(m => m.IsAlive() && Strayed(m)).MaxBy(Off);
    }

    // -- He lands --

    public void LandsOn(SimCharacter holder) => broughtHim = (holder, Off(holder));

    // One of the four lines went to somebody the strat keeps far away.
    public void LinesWent()
    {
        if (broughtHim.Who is not { } holder) return;
        var due = script.Alive.Where(m => m != holder).OrderBy(m => M12sScript.Apart(Belongs(m), Belongs(holder))).Take(scalded.Count).ToList();
        var missing = due.Except(scalded).ToList();
        if (missing.Count == 0 || missing.Append(holder).Concat(scalded.Except(due)).MaxBy(OffAsHeLanded) is not { } worst || OffAsHeLanded(worst) <= OnTheirSpot) return;
        if (worst == holder) Pays(worst, Actions.ScaldingWaves, "took the boss to a place that sent a line to someone else");
        else if (missing.Contains(worst)) Pays(worst, Actions.ScaldingWaves, "wasn't close enough to the boss for a line, so it went to someone else");
    }

    // The third defamation went to somebody with a tether.
    public void ThirdWent(IReadOnlyList<SimCharacter> without, float after)
    {
        var those = broughtHim.Who is { } holder ? without.Append(holder) : without;
        if (those.Where(m => m.IsAlive()).MaxBy(OffAsHeLanded) is not { } worst || OffAsHeLanded(worst) <= OnTheirSpot) return;
        Pays(worst, Actions.ManaBurst, worst == broughtHim.Who ? "took the boss to a place that sent the third defamation to someone else" : "wasn't the farthest from the boss, so the third defamation went to someone else", after);
    }

    // -- What was on somebody hits the others --

    private void Resolved(ActionResolved hit)
    {
        dying.UnionWith(hit.Killed);
        if (hit.Action == Actions.HeavySlam) Slammed(hit, Belongs(On(hit)));
        else if (hit.Action == Actions.HeavySlamReenacted) Slammed(hit, hit.Origin.Position);
        else if (hit.Action == Actions.FirefallSplash) KillsOthers(hit, On(hit), "took the boss to where someone else stood");
        else if (hit.Action == Actions.ManaBurst) KillsOthers(hit, On(hit), "took a defamation too close to someone else");
        else if (hit.Action == Actions.HemorrhagicProjection) ConeWent(hit, On(hit));
        else if (hit.Action == Actions.ScaldingWaves && broughtHim is { Who: { } holder, Off: var off } && off > Off(InLineWith(hit))) KillsOthers(hit, holder, "took the boss to where the lines went through someone else");
        else if (hit.Action == Actions.ScaldingWaves || hit.Action == Actions.ScaldingWavesReenacted) KillsOthers(hit, InLineWith(hit), "stood so that their line went through someone else");
        ComesFromEarlier(hit);
    }

    // Where nobody went wrong at the hit itself: a wrong tether and a wrong landing leave everyone else in the wrong place later on.
    private void ComesFromEarlier(ActionResolved hit)
    {
        if (hit.Killed.Any(Strayed)) isPaidFor = true;
        if (hit.Killed.Count == 0 || !Ours.Contains(hit.Action) || Enum.GetValues<PartyRole>().Any(role => script.World.Party.Get(role) is { } member && !member.IsAlive())) return;
        var lands = script.World.Events.Elapsed + hit.Action.Timing.ImpactDelay;
        script.World.Events.Add(AllHaveHit, () =>
        {
            if (isPaidFor) return;
            if (hasTheWrongTether is { } holder) PaysAt(lands, holder, hit.Action, "didn't have the tether of their place");
            else if (broughtHim is { Who: { } brought, Off: > OnTheirSpot }) PaysAt(lands, brought, hit.Action, "took the boss too far from where he should land");
        });
    }

    // Whoever it was on is right at its origin.
    private SimCharacter On(ActionResolved hit) => script.World.Party.ActiveMembers().MinBy(m => M12sScript.Apart(m.Position, hit.Origin.Position))!;

    private SimCharacter InLineWith(ActionResolved hit)
        => scalded.Where(m => m.IsAlive()).MinBy(m => MathF.Abs(MathF.IEEERemainder(hit.Origin.Face(m.Position).Rotation - hit.Origin.Rotation, MathF.Tau)))!;

    private void KillsOthers(ActionResolved hit, SimCharacter by, string why)
    {
        var off = OffAsHeLanded(by);
        if (off > OnTheirSpot && !hit.Killed.Contains(by) && hit.Killed.Any(m => Off(m) < off)) Pays(by, hit.Action, why);
    }

    // From where they belong and turned to him it would have missed whoever is where they belong.
    private void ConeWent(ActionResolved hit, SimCharacter by)
    {
        if (script.Boss is not { } boss || script.World.Party.IsDrivenHere(by)) return;
        var right = new Placement(Belongs(by), 0f).Face(boss.Position);
        if (hit.Killed.Any(m => !Strayed(m) && MathF.Abs(MathF.IEEERemainder(right.Face(m.Position).Rotation - right.Rotation, MathF.Tau)) > ConeHalf)) Pays(by, hit.Action, "turned their cone on someone else");
    }

    // -- Stacks --

    private void Slammed(ActionResolved hit, Vector3 belongs)
    {
        if (slams.Count == 0)
        {
            stood.AddRange(script.Alive.Select(m => new Stood(m, Strayed(m), Belongs(m), m.HasStatus(StatusId.MagicVulnerabilityUp))));
            var lands = script.World.Events.Elapsed + hit.Action.Timing.ImpactDelay;
            script.World.Events.Add(AllHaveHit, () =>
            {
                foreach (var stray in stood.Where(s => s.Strayed)) MissedTheirSlam(stray, hit.Action, lands);
                stood.Clear();
                slams.Clear();
            });
        }
        slams.Add((belongs, hit.Hits));
    }

    // Being in the other one only matters if theirs came up short. Someone still weak has to stay out.
    private void MissedTheirSlam(Stood stray, EnemyAction slam, float lands)
    {
        var theirs = slams.Where(s => M12sScript.Apart(s.Belongs, stray.Belongs) <= SlamReach).ToList();
        if (theirs.Count == 0 || theirs.Any(s => s.Hits.Contains(stray.Who))) return;
        if (slams.Any(s => s.Hits.Contains(stray.Who)) ? theirs.All(s => s.Hits.Count >= ForASlam) : stray.Weak) return;
        PaysAt(lands, stray.Who, slam, slam == Actions.HeavySlam ? "wasn't in their stack" : "wasn't in the stack at a player clone");
    }

    // Whom Timeless Spite goes to is up to everyone together: a stray pays for being hit or missed the wrong way, and for
    // whatever going back to their place would have spared the others.
    public void SpiteGoesOut(SimEnemy boss, bool far)
    {
        var alive = script.Alive;
        var due = Hits(Belongs).SelectMany(those => those).ToHashSet();
        var hit = Hits(m => m.Position).SelectMany(those => those).ToHashSet();
        var strays = alive.Where(Strayed).ToList();
        var payers = strays.Where(stray => due.Contains(stray) != hit.Contains(stray) || Harm(stray) < Harm(null)).ToList();
        if (payers.Count == 0 && Harm(null) > 0 && strays.MaxBy(Off) is { } worst) payers.Add(worst);
        foreach (var payer in payers) Pays(payer, Actions.TimelessSpite, hit.Contains(payer) && !due.Contains(payer) ? "was in a Timeless Spite for someone else" : "wasn't in the right place for Timeless Spite");

        List<List<SimCharacter>> Hits(Func<SimCharacter, Vector3> at) => alive.OrderBy(m => M12sScript.Apart(at(m), boss.Position) * (far ? -1f : 1f)).Take(2)
            .Select(target => alive.Where(m => M12sScript.Apart(at(m), at(target)) <= SpiteReach).ToList()).ToList();

        int Harm(SimCharacter? backInPlace)
        {
            var hits = Hits(m => m == backInPlace ? Belongs(m) : m.Position);
            return hits.Count(those => those.Count < ForASpite) + alive.Count(m => !Strayed(m) && due.Contains(m) != hits.Any(those => those.Contains(m)));
        }
    }
}
