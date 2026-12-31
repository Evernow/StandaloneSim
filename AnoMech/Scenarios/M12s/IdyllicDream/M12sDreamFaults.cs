using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using Actions = AnoMech.Scenarios.M12s.M12sIdyllicDreamActions;

namespace AnoMech.Scenarios.M12s;

// The real hits let some of those live whose mistake it was, and fall on people who stood right. Whoever it was dies as
// well here, by the places of the plan that's picked. Two who swapped have done nothing wrong.
internal sealed class M12sDreamFaults
{
    private const float SlamReach = 5f, BurstReach = 20f, LightReach = 6f, AfterTheImpact = 0.1f;

    private readonly M12sScript script;
    private bool sawThePlatforms;

    private M12sDreamFaults(M12sScript script)
    {
        this.script = script;
        M12sDream.WhenTheyHaveLanded(script, Actions.HeavySlam, JudgeSlams);
        script.WhenResolved(resolved =>
        {
            if (resolved.Action == Actions.ManaBurst && RoleAt(resolved.Caster) is { } holder)
                JudgeCircle(resolved, holder, BurstReach, role => PlacesOf(role) is var own && Tether(role) % 4 == Tether(holder) % 4 ? own.Burst : own.Waits, "had a defamation too close to the others");
            if (resolved.Action != Actions.ArcadianArcanum) return;
            if (!sawThePlatforms) JudgePlatforms();
            sawThePlatforms = true;
            if (resolved.Hits is [ISimPartyMember lit, ..]) JudgeCircle(resolved, lit.Role, LightReach, RingOf, "had Arcadian Arcanum too close to someone else");
        });
    }

    public static void Watch(M12sScript script) => _ = new M12sDreamFaults(script);

    private M12sDream Dream => script.Objects.Dream;
    private PartyRole? RoleAt(SimCharacter lindschrat) => Array.IndexOf(Dream.Ring, lindschrat) is >= 0 and var place ? Dream.After[place] : null;
    private int Tether(PartyRole role) => Array.IndexOf(Dream.After, role);
    private bool IsEast(PartyRole role) => Tether(role) < 4;
    private SimCharacter? Seat(PartyRole role) => script.World.Party.Get(role);

    private (Vector3 Stack, Vector3 Burst, Vector3 Waits) PlacesOf(PartyRole role) => M12sDreamPlans.PlacesOf(script.State.Plans.IdyllicDream, IsEast(role), Math.Clamp(Seat(role)?.Position.Z ?? 0f, 0f, 6f));
    private static Vector3 RingOf(PartyRole role) => M12sSplitStage.Towers[M12sIdyllicTowersWalks.Own(role)];

    private void Dies(SimCharacter? member, EnemyAction of, string why)
    {
        if (member?.IsAlive() == true) member.Die(of.ActionId, why);
    }

    private void JudgeSlams(IReadOnlyList<ActionResolved> slams, IReadOnlyDictionary<SimCharacter, Vector3> stood)
    {
        var seats = stood.Keys.Where(m => m is ISimPartyMember seat && Tether(seat.Role) >= 0).ToDictionary(m => ((ISimPartyMember)m).Role);
        foreach (var stray in stood.Keys.Except(seats.Values).Where(m => !slams.Any(s => s.Hits.Contains(m)))) Dies(stray, Actions.HeavySlam, M12sDream.InNeitherStack);
        foreach (var own in slams)
        {
            // Whoever's holder is dead has no stack to be in.
            if (RoleAt(own.Caster) is not { } on || !seats.TryGetValue(on, out var holder)) continue;
            var other = slams.FirstOrDefault(s => s != own);
            var othersAreAllThere = seats.Where(s => IsEast(s.Key) != IsEast(on)).All(s => other?.Hits.Contains(s.Value) == true);
            var tookItAway = false;
            foreach (var (role, member) in seats.Where(s => IsEast(s.Key) == IsEast(on) && !own.Hits.Contains(s.Value)))
            {
                var (off, isInTheOther) = (Off(member, IsEast(role)), other?.Hits.Contains(member) == true);
                if (!isInTheOther && off <= SlamReach && off < Off(holder, IsEast(on))) tookItAway = true;
                else if (!isInTheOther) Dies(member, Actions.HeavySlam, M12sDream.InNeitherStack);
                // Filling in for somebody is fine.
                else if (othersAreAllThere || off > SlamReach && Off(member, !IsEast(role)) > SlamReach) Dies(member, Actions.HeavySlam, "was in the other group's stack");
            }
            if (tookItAway) Dies(holder, Actions.HeavySlam, "took the stack away from their group");
        }

        float Off(SimCharacter member, bool east) => M12sScript.Apart(stood[member], M12sDreamPlans.PlacesOf(script.State.Plans.IdyllicDream, east, Math.Clamp(stood[member].Z, 0f, 6f)).Stack);
    }

    // One that hits somebody it wouldn't have hit from where it belongs, and who was closer to their own place.
    private void JudgeCircle(ActionResolved circle, PartyRole on, float reach, Func<PartyRole, Vector3> placeOf, string why)
    {
        if (Seat(on) is not { } holder) return;
        var (place, off) = (placeOf(on), M12sScript.Apart(holder.Position, placeOf(on)));
        if (circle.Hits.Any(hit => hit != holder && hit is ISimPartyMember seat && M12sScript.Apart(hit.Position, place) > reach && M12sScript.Apart(hit.Position, placeOf(seat.Role)) < off))
            script.World.Events.Add(circle.Action.Timing.ImpactDelay + AfterTheImpact, () => Dies(holder, circle.Action, why));
    }

    private void JudgePlatforms()
    {
        var astray = script.Alive.Where(m => m is ISimPartyMember seat && m.Position.X < 0f != seat.Role.IsFirstOfItsPair()).ToList();
        if (astray.Count == 0 || astray.Select(m => m.Position.X < 0f).Distinct().Count() > 1) return;
        script.World.Events.Add(Actions.ArcadianArcanum.Timing.ImpactDelay + AfterTheImpact, () => astray.ForEach(m => Dies(m, Actions.ArcadianArcanum, "was on the other light party's platform")));
    }
}
