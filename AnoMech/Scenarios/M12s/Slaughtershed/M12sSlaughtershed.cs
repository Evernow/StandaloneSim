using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.M12s.M12sConstants;
using Actions = AnoMech.Scenarios.M12s.M12sSlaughtershedActions;

namespace AnoMech.Scenarios.M12s;

// Who has the four spreads and who the stack. The dead one's go to somebody alive, a tank being the last to get the stack.
internal sealed record SlaughtershedMarks(IReadOnlyList<PartyRole> Spread, PartyRole? Stack)
{
    public static readonly SlaughtershedMarks None = new([], null);

    public static SlaughtershedMarks Among(Rolls<M12sRolls> rolls, int round, IReadOnlyCollection<PartyRole> alive)
    {
        if (alive.Count == 0) return None;
        var spreads = rolls.SlaughtershedSpread(round);
        PartyRole[] stackFirst = [rolls.SlaughtershedStack(round), .. alive.OrderBy(role => role.IsTank()).ThenBy(role => spreads.Contains(role))];
        var stack = stackFirst.First(alive.Contains);
        return new(alive.Where(role => role != stack).OrderBy(role => !spreads.Contains(role)).ThenBy(role => role.IsTank()).Take(4).ToList(), stack);
    }
}

// Three times five vessels that burst, a spread or stack for everyone, and an arm on either side one after the other. Then
// Refreshing Overkill, which nobody lives through unless he is down to his last hit point by its end, or The Fixer once
// more for a party that is far behind, which nobody lives through at all.
internal static class M12sSlaughtershed
{
    public static readonly IReadOnlyList<float> Rounds = [326.71f, 355.62f, 384.52f];
    public const float Overkill = 417.96f, OverkillEnds = Overkill + 10.2f, IsOver = Overkill + 18.38f;

    // With this much HP left he ends it with The Fixer instead of Refreshing Overkill. UNVERIFIED where exactly: at 14.85% he doesn't, at 15.95% he does.
    private const float TooFarBehind = 0.15f;

    // From a round's cast.
    public const float Marks = 7.04f, Hits = 14.16f, Bursts = 14.62f, FirstArm = 19.76f, SecondArm = 24.33f;

    private const float StackReach = 6f;

    // Those of every round, then the one either in the west or in the east.
    private static readonly (Vector3 At, uint LayoutId, uint Index)[] Vessels =
    [
        (new(0.8f, 0f, -8f), LayoutId.VesselNorth, 0x40), (new(18.5f, 0f, 6.16f), LayoutId.VesselEast, 0x41),
        (new(2.5f, 0f, 6.4f), LayoutId.VesselSouth, 0x42), (new(-13.5f, 0f, 5.9f), LayoutId.VesselWest, 0x43),
    ];
    private static readonly (Vector3 At, uint LayoutId, uint Index) ExtraEast = (new(10.75f, 0f, -3.5f), LayoutId.VesselExtraEast, 0x44);
    private static readonly (Vector3 At, uint LayoutId, uint Index) ExtraWest = (new(-10.75f, 0f, -3.5f), LayoutId.VesselExtraWest, 0x44);

    private static readonly Placement UnderHim = new(new Vector3(0f, 0f, -15f), 0f);

    // His HP stays at one point until Refreshing Overkill is over.
    public static bool IsBeaten(M12sScript script) => script.Boss is { HpFraction: < 0.0004f };

    public static void Schedule(M12sScript script)
    {
        if (script.State.Part == M12sPart.Slaughtershed) script.At(M12sMortalSlayer.StanceEnds + M12sMortalSlayer.SecondAfter, () => script.Boss?.SetModelState(0));
        for (var round = 0; round < Rounds.Count; round++) Round(script, round, Rounds[round]);
        script.TalkAt(Rounds[1] + 16.15f, 0x0A);
        script.TalkAt(Rounds[2] + 16.15f, 0x0B);

        script.At(M12sHealth.LindwurmIsBeaten, () => script.Boss?.SetHpFraction(M12sHealth.LastHitPoint));
        var refreshes = true;
        script.At(Overkill, () =>
        {
            refreshes = script.Boss is not { HpFraction: >= TooFarBehind };
            script.Boss?.Cast(refreshes ? Actions.RefreshingOverkill : Actions.TheFixer);
        });
        AsHeRefreshes(1.43f, () => script.Talk(0x0D));
        AsHeRefreshes(10.15f, () => script.Boss?.SetTargetable(false));
        AsHeRefreshes(OverkillEnds - Overkill, () => script.Boss?.Cast(IsBeaten(script) ? Actions.Survived : Actions.Enrage));
        AsHeRefreshes(18.26f, () => script.Talk(0x10));
        AsHeRefreshes(IsOver - Overkill, () => script.Boss?.SetVisibleInEnemyList(false));

        void AsHeRefreshes(float after, Action act) => script.At(Overkill + after, () =>
        {
            if (refreshes) act();
        });
    }

    private static void Round(M12sScript script, int round, float at)
    {
        var arms = script.Rolls.SlaughtershedArms(round);
        var hadFists = round == 0 || script.Rolls.SlaughtershedArms(round - 1).FistsFirst;
        (Vector3 At, uint LayoutId, uint Index)[] places = [.. Vessels, script.Rolls.SlaughtershedOrb(round) == Direction.W ? ExtraWest : ExtraEast];
        List<SimEventObject> vessels = [];
        var marks = SlaughtershedMarks.None;

        script.BossCastsAt(at, hadFists ? Actions.WithFists : Actions.WithSnakes);
        script.At(at + 0.08f, () => vessels.AddRange(places.Select(place => M12sObjects.SpawnBurstingVessel(script.World, place.At, place.LayoutId, place.Index)).OfType<SimEventObject>()));
        script.At(at + 5.48f, () =>
        {
            script.Boss?.SetModelState(7);
            script.Helper(Actions.Slaughtershed, UnderHim);
        });
        script.At(at + 6.02f, () => vessels.ForEach(vessel => vessel.PlayBeat(0x10, 0x20)));
        script.At(at + Marks, () =>
        {
            marks = SlaughtershedMarks.Among(script.Rolls, round, script.Alive.OfType<ISimPartyMember>().Select(member => member.Role).ToList());
            foreach (var role in marks.Spread) script.World.Party.Get(role)?.AttachLockonVfx(LockonId.SlaughtershedSpread);
            if (marks.Stack is { } holder) script.World.Party.Get(holder)?.AttachLockonVfx(LockonId.SlaughtershedStack);
            script.Boss?.SetModeAttributeFlags(0xF0);
        });
        script.BossCastsAt(at + 7.13f, Actions.Tell(arms));
        script.At(at + 8.96f, () => script.Boss?.SetModelState(0));

        script.At(at + 12.03f, () => vessels.ForEach(vessel => vessel.PlayBeat(1, 2)));
        script.At(at + 12.12f, () =>
        {
            foreach (var place in places) script.Helper(Actions.Burst, new Placement(place.At, 0f), place.At);
        });
        script.At(at + Hits, () =>
        {
            foreach (var role in marks.Spread) HitsOn(Actions.Spread, role);
            if (marks.Stack is { } holder) HitsOn(Actions.Stack, holder);
        });
        script.WhenResolved(resolved =>
        {
            if (resolved.Action != Actions.Stack || marks.Stack is null) return;
            var missing = MissingFromTheStack(script, marks, resolved.Hits, script.Rolls.SlaughtershedOrb(round) == Direction.W);
            marks = SlaughtershedMarks.None;
            // A burst comes first.
            script.World.Events.Add(Bursts - Hits + Actions.Burst.Timing.ImpactDelay + 0.1f, () => missing.Where(who => who.IsAlive()).ToList().ForEach(who => who.Die(ActionId.SlaughtershedStack, "wasn't in the stack")));
        });
        script.At(at + Bursts, () => vessels.ForEach(vessel => vessel.PlayBeat(4, 8)));
        script.At(at + 16f, () => vessels.ForEach(vessel => vessel.Despawn()));

        script.At(at + 16.15f, () => script.Boss?.SetModeAttributeFlags(arms.FistsFirst ? (byte)0xFC : (byte)0xF3));
        Arm(at + FirstArm, arms.WestFirst);
        Arm(at + SecondArm, !arms.WestFirst);

        void HitsOn(Core.EnemyActions.EnemyAction action, PartyRole role)
        {
            if (script.World.Party.Get(role) is { } member && member.IsAlive()) script.Helper(action, member.Placement(), member);
        }

        void Arm(float time, bool west)
        {
            var side = west ? -1f : 1f;
            script.BossCastsAt(time, Actions.Arm(arms.FistsFirst, west));
            script.At(time, () =>
            {
                if (arms.FistsFirst) script.Helper(Actions.RaptorKnuckles, new Placement(Fist(west), 0f));
                else script.Helper(Actions.SerpentineScourge, new Placement(new Vector3(10f * side, 0f, -15f), 0f));
            });
        }
    }

    // Three live through it, so nothing else tells the fourth. Whoever waits in its corner isn't the one who ran off.
    private static List<SimCharacter> MissingFromTheStack(M12sScript script, SlaughtershedMarks marks, IReadOnlyList<SimCharacter> hits, bool west)
        => script.Alive.Where(who => who is ISimPartyMember member && !marks.Spread.Contains(member.Role) && !hits.Contains(who) && M12sScript.Apart(who.Position, StackCorner(west)) > StackReach).ToList();

    private static Vector3 StackCorner(bool west) => new(west ? -18.65f : 18.65f, 0f, -13.75f);

    public static Vector3 Fist(bool west) => new(west ? -18f : 18f, 0f, -11f);
}
