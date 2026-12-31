using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.M12s.M12sConstants;
using Actions = AnoMech.Scenarios.M12s.M12sAct1Actions;

namespace AnoMech.Scenarios.M12s;

// Statuses, spotlights, Ravenous Reach and the bursts.
internal sealed class M12sAct1
{
    public static readonly float[] Spotlights = [65.96f, 67.97f, 69.95f, 71.93f];
    public const float HeadShows = 66.97f, Explodes = 77.94f, VesselsShow = 80f, Marked = 82.03f, LastHits = 87.15f;

    private const float GivesStatuses = 60.88f, StatusesLast = 17f, HeadStrikes = 77.09f, BurstsBegin = 84.1f, HeadLeaves = 100.57f;
    private const float PuddleRadius = 5f;
    private const ushort FacesFront = 0x40C, HeadIsOut = 0x444;

    private static readonly Vector3[] LeavesNortheast = [new(-11.58f, 0f, -10.81f), new(7.02f, 0f, -7.81f), new(12.5f, 0f, 5.69f), new(-5.98f, 0f, 8.53f), new(-17.66f, 0f, 13.53f)];
    private static readonly Vector3[] LeavesNorthwest = [new(-10.07f, 0f, 0.13f), new(-4.07f, 0f, -8.64f), new(12.58f, 0f, -11.37f), new(-9.33f, 0f, 12.13f), new(9.18f, 0f, 9.63f)];

    private readonly M12sScript script;
    private readonly M12sAct1Places places;
    private readonly List<SimEventObject?> vessels = [];
    private readonly List<(SimCharacter Whose, Vector3 At, int Nth)> puddles = [];
    private SimEnemy? head;
    private SimCharacter? stacksOn;
    private IReadOnlyList<SimCharacter> tanks = [];
    private bool tanksTraded;

    private M12sAct1(M12sScript script) => (this.script, places) = (script, new M12sAct1Places(script.Rolls, script.State.Plans.Region));

    public static void Schedule(M12sScript script) => new M12sAct1(script).Schedule();

    private void Schedule()
    {
        script.WhenResolved(WhoseMistake);
        script.At(45.85f, SpawnHead);
        script.BossCastsAt(50.63f, Actions.LeadsIn);
        // For a run that starts here.
        script.At(53.5f, SpawnHead);
        script.TalkAt(56.65f, 1);
        script.At(56.65f, () => script.Boss?.SetModeAttributeFlags(0xF9));
        script.BossCastsAt(56.74f, Actions.Grotesquerie);
        script.At(GivesStatuses, GiveStatuses);
        script.TalkAt(63.82f, 8);
        script.TalkAt(73.88f, 2);
        foreach (var (at, nth) in Spotlights.Select((at, nth) => (at, nth))) script.At(at, () => Spotlight(nth));
        script.At(66.1f, SpawnVessels);
        Reach();
        script.At(Explodes, Explode);
        script.At(VesselsShow, () => Vessels(0x10, 0x20));
        script.At(Marked, Mark);
        script.WhenResolved(AfterABuster);
        script.At(84.02f, () => Vessels(0x1, 0x2));
        script.At(BurstsBegin, () =>
        {
            foreach (var at in Bursts) script.Helper(Actions.Burst, new Placement(at, 0f));
        });
        script.At(84.11f, () => script.Boss?.SetModeAttributeFlags(0xFC));
        script.At(86.59f, () =>
        {
            Vessels(0x4, 0x8);
            // Whoever came first may have taken the other one's place.
            tanksTraded = tanks.Sum(tank => FromTheirs(tank, traded: true)) < tanks.Sum(tank => FromTheirs(tank, traded: false));
        });
        script.At(LastHits, LastHit);
        script.At(87.7f, () => vessels.ForEach(vessel => vessel?.Despawn()));
    }

    private bool NortheastIsFree => script.Rolls.BurstsLeave == Direction.NE;
    private IReadOnlyList<Vector3> Bursts => BurstsAt(NortheastIsFree);
    public static IReadOnlyList<Vector3> BurstsAt(bool northeastIsFree) => northeastIsFree ? LeavesNortheast : LeavesNorthwest;

    // -- The statuses --

    private void GiveStatuses()
    {
        foreach (var member in script.Alive)
        {
            if (RoleOf(member) is not { } role) continue;
            if (script.Rolls.Bursting.Contains(role)) member.AddStatus(StatusId.BurstingGrotesquerie, StatusesLast);
            if (script.Rolls.Shared == role) member.AddStatus(StatusId.SharedGrotesquerie, StatusesLast);
            member.AddStatus(StatusId.DirectedGrotesquerie, StatusesLast);
            member.AddStatus(StatusId.DirectionShown, 9999f, (ushort)(FacesFront + (int)script.Rolls.ConeFacing(role)));
        }
    }

    private void Explode()
    {
        var alive = script.Alive;
        foreach (var member in alive.Where(m => RoleOf(m) is { } role && places.Spreads(role))) script.Helper(Actions.Bursting, member.Placement(), member);
        foreach (var member in alive.Where(m => RoleOf(m) == script.Rolls.Shared)) script.Helper(Actions.Shared, member.Placement(), member);
        foreach (var member in alive)
            if (RoleOf(member) is { } role)
                script.Boss?.CastFromHelper(Actions.Directed, at: new Placement(member.Position, member.Rotation + TurnOf(script.Rolls.ConeFacing(role))), originator: member);
        foreach (var member in alive) member.RemoveStatus(StatusId.DirectionShown);
    }

    private static PartyRole? RoleOf(SimCharacter member) => (member as ISimPartyMember)?.Role;

    public static float TurnOf(Facing facing) => facing switch
    {
        Facing.Right => -MathF.PI / 2f,
        Facing.Back => MathF.PI,
        Facing.Left => MathF.PI / 2f,
        _ => 0f,
    };

    // -- Ravenous Reach --

    private void Reach()
    {
        var fromTheWest = script.Rolls.RavenousReachSafe == Direction.W;
        script.BossCastsAt(65.96f, Actions.RavenousReach);
        script.At(66.94f, () => script.Boss?.AddStatus(StatusId.LindwurmsShape, 0f, HeadIsOut));
        script.At(HeadShows, () => head?.SetPosition(new Placement(new Vector3(10f, 0f, -15f), 0f)));
        script.At(67.03f, () => head?.Cast(fromTheWest ? Actions.HeadComesFromTheWest : Actions.HeadComesFromTheEast));
        script.At(67.03f, () => script.Helper(Actions.RavenousReachCone, new Placement(new Vector3(fromTheWest ? -10f : 10f, 0f, 0f), fromTheWest ? MathF.PI / 2f : -MathF.PI / 2f)));
        script.At(69.43f, () => script.Boss?.SetModelState(4));
        script.At(69.52f, () => head?.SetModelState(fromTheWest ? (byte)4 : (byte)5));
        script.BossCastsAt(HeadStrikes, Actions.RavenousReachEnds);
        script.At(77.1f, () => head?.Cast(fromTheWest ? Actions.HeadBitesFromTheWest : Actions.HeadBitesFromTheEast));
        script.At(77.84f, () => script.Boss?.RemoveStatus(StatusId.LindwurmsShape));
        script.At(77.89f, () => script.Boss?.SetModelState(0));
        script.At(HeadLeaves, () => head?.Despawn());
    }

    private void SpawnHead() => head ??= M12sLindwurmsParts.SpawnOne(script.World, script.Boss, BNpcBaseId.Head, LayoutId.Head);

    // -- The bursts --

    private void SpawnVessels()
    {
        var layoutIds = NortheastIsFree ? LayoutId.BurstingLeavesNortheast : LayoutId.BurstingLeavesNorthwest;
        for (var i = 0; i < layoutIds.Length; i++)
            vessels.Add(M12sObjects.SpawnBurstingVessel(script.World, Bursts[i], layoutIds[i], 0x40u + (uint)i));
    }

    private void Vessels(uint state, uint bitmask) => vessels.ForEach(vessel => vessel?.PlayBeat(state, bitmask));

    private void Mark()
    {
        var healers = script.Alive.Where(m => RoleOf(m)?.IsHealer() == true).ToList();
        stacksOn = healers.FirstOrDefault(m => RoleOf(m) == script.Rolls.MarkedHealer) ?? healers.FirstOrDefault() ?? script.Alive.FirstOrDefault(m => RoleOf(m)?.IsTank() == false);
        stacksOn?.AttachLockonVfx(LockonId.Stack);
        tanks = script.Aggro.Top(2);
        foreach (var tank in tanks) tank.AttachLockonVfx(LockonId.Spread);
    }

    // One of the tanks went to the other's place, or left the one they were to share.
    private void AfterABuster(ActionResolved resolved)
    {
        if (resolved.Action.ActionId != ActionId.VisceralBurst) return;
        var (hit, areApart) = (resolved.Hits.Count(DamageCheck.IsTank), M12sAct1Walks.AreApart(script.State));
        var both = tanks.Where(tank => tank.IsAlive() && DamageCheck.IsTank(tank)).ToList();
        if (both.Count < 2 || hit == 0 || hit > 1 != areApart) return;
        var astray = both.MaxBy(tank => FromTheirs(tank, tanksTraded))!;
        if (areApart) script.Pays(astray, resolved.Action, "stood in the other tank's circle");
        // Whatever else they did comes first.
        else DiesToo(astray, resolved.Action, "wasn't with the other tank", 2f * AfterTheRest);
    }

    private float FromTheirs(SimCharacter tank, bool traded) => M12sScript.Apart(tank.Position, M12sAct1Walks.Buster(script.State, north: (RoleOf(tank) == PartyRole.MainTank) != traded));

    private void LastHit()
    {
        if (stacksOn is { } healer && healer.IsAlive()) script.Helper(Actions.LastStack, healer.Placement(), healer);
        foreach (var tank in tanks.Where(tank => tank.IsAlive())) script.Helper(Actions.VisceralBurst(script.State.Plans), tank.Placement(), tank);
    }

    // -- Whose mistake it was --

    // The fight lets whoever kills others or leaves them short live. Here they die too, going by where the strat has everybody,
    // once whatever else hit them in that moment has.
    private const float AfterTheRest = 0.15f;

    private void WhoseMistake(ActionResolved resolved)
    {
        var (alive, at) = (script.Alive, resolved.Origin.Position);
        // Each of these goes off right where its owner stands.
        var owner = alive.MinBy(m => M12sScript.Apart(m.Position, at));
        if (resolved.Action == Actions.Spotlight) InAPuddle(resolved);
        else if (owner is null || RoleOf(owner) is not { } role) return;
        else if (resolved.Action == Actions.Bursting && resolved.Hits.Any(hit => !Spreads(hit)) && !places.IsInPlace(role, at)) DiesToo(owner, resolved.Action, "their own explosion reached the stack");
        else if (resolved.Action == Actions.Shared) Strays(resolved, owner, alive.Where(m => !Spreads(m)), isLast: false);
        else if (resolved.Action == Actions.Directed && resolved.Hits.Count > 0 && !(places.IsInPlace(role, at) && places.GoesTheRightWay(role, at, resolved.Origin.Rotation))) DiesToo(owner, resolved.Action, "their own cone hit someone");
        else if (resolved.Action == Actions.LastStack) Strays(resolved, owner, alive.Where(m => !IsTank(m)), isLast: true);
        else if (resolved.Action.ActionId == ActionId.VisceralBurst && resolved.Hits.Any(hit => hit != owner && !IsTank(hit)) && places.IsOnTheirSide(at)) DiesToo(owner, resolved.Action, "brought their tank buster to the others");
    }

    private bool Spreads(SimCharacter member) => RoleOf(member) is { } role && places.Spreads(role);
    private static bool IsTank(SimCharacter member) => RoleOf(member)?.IsTank() == true;

    private void DiesToo(SimCharacter who, EnemyAction action, string mistake, float after = AfterTheRest) => script.World.Events.Add(action.Timing.ImpactDelay + after, () =>
    {
        if (who.IsAlive()) who.Die(action.ActionId, mistake);
    });

    private void Strays(ActionResolved stack, SimCharacter holder, IEnumerable<SimCharacter> belong, bool isLast)
    {
        foreach (var stray in belong.Except(stack.Hits).Where(m => !places.WasLeft(m.Position, holder.Position, isLast)).ToList()) DiesToo(stray, stack.Action, "wasn't in the stack");
    }

    private void Spotlight(int nth)
    {
        foreach (var member in script.Alive)
        {
            puddles.Add((member, member.Position, nth));
            script.Helper(Actions.Spotlight, member.Placement());
        }
    }

    // A puddle left away from the group's. Whoever stood in one of the group's too would have died without it.
    private void InAPuddle(ActionResolved resolved)
    {
        foreach (var (whose, _, nth) in puddles.Where(p => M12sScript.Apart(p.At, resolved.Origin.Position) < 0.01f && !places.IsAtTheBait(p.Nth, p.At)))
        {
            var groups = puddles.Where(p => p.Nth == nth && places.IsAtTheBait(nth, p.At)).ToList();
            if (resolved.Hits.Any(hit => hit != whose && groups.TrueForAll(p => M12sScript.Apart(p.At, hit.Position) > PuddleRadius))) DiesToo(whose, resolved.Action, "their puddle was in the others' way");
        }
    }
}
