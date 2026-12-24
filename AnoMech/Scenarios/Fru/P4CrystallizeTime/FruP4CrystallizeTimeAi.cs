using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P4CrystallizeTime.FruP4CrystallizeTimeRoutes;
using static AnoMech.Scenarios.Fru.P4CrystallizeTime.FruP4CrystallizeTimeState;

namespace AnoMech.Scenarios.Fru.P4CrystallizeTime;

public enum CrystallizeTimeAssignment { AeroWest, IceWest, Eruption, Ice, Darkness, Water, AeroEast, IceEast }

public sealed class FruP4CrystallizeTimeAi(bool lpdu = false) : IScenarioAi<FruP4CrystallizeTimeState>, ICrystallizeStrat
{
    public string Name => lpdu ? "LPDU 4-4 Akh Morn" : "NA priority / 7-1 Akh Morn (MT solo)";
    public string Group => lpdu ? "EU" : "NA";

    private const float RunSpeed = 6f;
    private const float ReferenceScale = 10f / 23.74f;
    private const float SpreadClearance = 6f;
    private const float FragmentClearance = 9f;
    private const float AeroKnockbackEndsAt = 27.45f;
    private const float StopCleansingAt = 41.1f;
    private const float ArrivalMargin = 0.25f;

    private static readonly PartyRole[] Priority =
        [PartyRole.ShieldHealer, PartyRole.RegenHealer, PartyRole.OffTank, PartyRole.MainTank,
         PartyRole.MeleeDpsA, PartyRole.MeleeDpsB, PartyRole.PhysRangedDps, PartyRole.CasterDps];

    private static readonly Vector3[] SpreadCandidates = CreateSpreadCandidates();

    private FruP4CrystallizeTimeState state = null!;
    private SimWorld world = null!;
    private readonly Dictionary<PartyRole, CrystallizeTimeAssignment> assignments = new();
    private readonly Dictionary<PartyRole, CrystallizeTimeAssignment> puddleTargets = new();
    private readonly Dictionary<PartyRole, Vector3> spreadSpots = new();
    private readonly Dictionary<PartyRole, Vector3> spreadSpotsForPlayers = new();
    private readonly HashSet<PartyRole> knockedByAero = [];
    private readonly HashSet<PartyRole> holdingClaw = [];
    private readonly HashSet<PartyRole> holdingFang = [];
    private readonly Dictionary<PartyRole, int> moveOrders = new();

    public void Run(FruP4CrystallizeTimeState stateParam, SimWorld worldParam)
    {
        state = stateParam;
        world = worldParam;
        puddleTargets.Clear();
        ForgetSpreadSpots();
        knockedByAero.Clear();
        holdingClaw.Clear();
        holdingFang.Clear();
        moveOrders.Clear();
        AssignSidesByPriority();

        world.Events.Add(15.5f, () => FollowRoute(state.SlowNorthwest ? PRE_HG_1_NW : PRE_HG_1_NE, arriveBy: 22.7f));
        world.Events.Add(23.3f, () => FollowRoute(state.SlowNorthwest ? POST_HG_1_NW : POST_HG_1_NE, arriveBy: 25.9f));
        world.Events.Add(25.9f, RememberWhoAeroKnocksBack);
        world.Events.Add(26f, () => FollowRoute(PUDDLE_DODGE));
        world.Events.Add(26.7f, () => FollowRoute(state.SlowNorthwest ? POST_KB_NW : POST_KB_NE, arriveBy: 28.2f));
        world.Events.Add(28.5f, () => FollowRoute(state.SlowNorthwest ? POST_HG_2_NW : POST_HG_2_NE, arriveBy: 28.8f));
        world.Events.Add(29.8f, () => FollowRoute(state.East ? POST_UD_E : POST_UD_W, arriveBy: 31.5f));
        world.Events.Add(31.5f, () => FollowRoute(state.East ? POST_EARLY_SOAK_E : POST_EARLY_SOAK_W, arriveBy: 32f));
        world.Events.Add(33.6f, () => FollowRoute(state.East ? POST_HG_3_E : POST_HG_3_W, arriveBy: 34.1f));
        world.Events.Add(34.6f, () => FollowRoute(state.East ? POST_EXA_2_E : POST_EXA_2_W, arriveBy: 36.1f));
        world.Events.Add(36.5f, () => FollowRoute(state.Corner switch
        {
            CrystallizeCorner.NW => POST_EXA_3_NW,
            CrystallizeCorner.NE => POST_EXA_3_NE,
            CrystallizeCorner.SE => POST_EXA_3_SE,
            _ => POST_EXA_3_SW,
        }, arriveBy: 38.1f));
        world.Events.Add(38.9f, () => FollowRoute(state.Corner switch
        {
            CrystallizeCorner.NW => POST_EXA_4_NW,
            CrystallizeCorner.NE => POST_EXA_4_NE,
            CrystallizeCorner.SE => POST_EXA_4_SE,
            _ => POST_EXA_4_SW,
        }, arriveBy: 40.5f));
        world.Events.Add(StopCleansingAt, () => MoveEveryone(RewindSpot, arriveBy: 42.5f));
        world.Events.Add(SpiritTakerSpreadAt, ForgetSpreadSpots);
        world.Events.Add(61.7f, () => MoveEveryone(AkhMornSpot, arriveBy: 68.9f));
    }

    public void Tick(FruP4CrystallizeTimeState stateParam, SimWorld worldParam, float delta)
    {
        foreach (var member in world.Party.ActiveMembers().ToList())
        {
            var role = ((ISimPartyMember)member).Role;
            ReactToClawCaught(member, role);
            ReactToFangCleansed(member, role);
        }
        ChasePuddles();
        if (Elapsed >= SpiritTakerSpreadAt && Elapsed < 48.5f) SpreadAwayFromPlayersForSpiritTaker();
    }

    private void AssignSidesByPriority()
    {
        assignments.Clear();
        foreach (var role in Enum.GetValues<PartyRole>())
            assignments[role] = state.Debuff(role) switch
            {
                CrystallizeDebuff.RedAero => IsWestOfPair(role) ? CrystallizeTimeAssignment.AeroWest : CrystallizeTimeAssignment.AeroEast,
                CrystallizeDebuff.RedIce => IsWestOfPair(role) ? CrystallizeTimeAssignment.IceWest : CrystallizeTimeAssignment.IceEast,
                CrystallizeDebuff.BlueEruption => CrystallizeTimeAssignment.Eruption,
                CrystallizeDebuff.BlueIce => CrystallizeTimeAssignment.Ice,
                CrystallizeDebuff.BlueDarkness => CrystallizeTimeAssignment.Darkness,
                _ => CrystallizeTimeAssignment.Water,
            };
    }

    public CrystallizeTimeAssignment RouteOf(PartyRole role) => assignments[role];
    public string WhoGoesWest => $"The first in the order {string.Join(", ", Priority.Select(Voice.ShortName))} goes west";
    public bool HasSpiritTakerSpots => false;
    public bool BlocksFirstWing => false;
    public string ReturnPlace(PartyRole role) => (lpdu, role.IsTank()) switch
    {
        (true, true) => "past that corner, in the center of the round pattern on the outer part of the floor",
        (true, false) => "past that corner, on the edge of the round pattern on the outer part of the floor, with your tank in front of you in its center",
        (false, true) => "a couple of steps past that corner, toward the wall",
        _ => "right at that corner, with your tank a couple of steps farther out",
    };
    public string SpiritTakerOrder => "There are no set spots for this in this strat, so everyone takes whatever space is free";
    public Vector3 AkhMornSpot(PartyRole role) => lpdu ? LightPartyAkhMornSpot(role) : SoloMainTankAkhMornSpot(role);

    private bool IsWestOfPair(PartyRole role) => Priority.First(r => state.Debuff(r) == state.Debuff(role)) == role;

    private PartyRole RoleOf(CrystallizeTimeAssignment assignment) => assignments.First(a => a.Value == assignment).Key;

    private float Elapsed => world.Events.Elapsed;

    private float SpiritTakerSpreadAt => lpdu ? 45.1f : 45.9f;

    private IEnumerable<SimCharacter> Bots() => world.Party.ActiveMembers().Where(world.Party.IsBotDriven).ToList();

    private void FollowRoute(IReadOnlyDictionary<CrystallizeTimeAssignment, CrystallizeTimeDestination> route, float? arriveBy = null)
    {
        foreach (var (assignment, destination) in route)
        {
            var role = RoleOf(assignment);
            puddleTargets.Remove(role);
            if (world.Party.Get(role) is not { } member || !member.IsAlive()) continue;
            if (destination.Puddle is { } source)
            {
                CancelPendingMove(role);
                puddleTargets[role] = source;
            }
            else
            {
                var leaveNoSoonerThan = knockedByAero.Contains(role) ? AeroKnockbackEndsAt : 0f;
                MoveLeavingAsLateAsPossible(member, role, destination.Position, arriveBy, leaveNoSoonerThan);
            }
        }
    }

    private void MoveEveryone(Func<PartyRole, Vector3> spot, float arriveBy)
    {
        puddleTargets.Clear();
        foreach (var member in world.Party.ActiveMembers().ToList())
        {
            var role = ((ISimPartyMember)member).Role;
            MoveLeavingAsLateAsPossible(member, role, spot(role), arriveBy);
        }
    }

    private void MoveLeavingAsLateAsPossible(SimCharacter member, PartyRole role, Vector3 destination, float? arriveBy, float leaveNoSoonerThan = 0f)
    {
        var from = world.Party.StratPosition(member);
        var walk = Vector2.Distance(new Vector2(from.X, from.Z), new Vector2(destination.X, destination.Z)) / RunSpeed;
        var leaveAt = MathF.Max(leaveNoSoonerThan, arriveBy is { } deadline ? deadline - ArrivalMargin - walk : 0f);
        var order = CancelPendingMove(role);
        if (leaveAt <= Elapsed)
        {
            member.MoveTo(destination, RunSpeed);
            return;
        }
        world.Events.Add(leaveAt - Elapsed, () =>
        {
            if (moveOrders[role] == order && member.IsAlive()) member.MoveTo(destination, RunSpeed);
        });
    }

    private void MoveNow(SimCharacter member, PartyRole role, Vector3 destination)
    {
        CancelPendingMove(role);
        member.MoveTo(destination, RunSpeed);
    }

    private int CancelPendingMove(PartyRole role) => moveOrders[role] = moveOrders.GetValueOrDefault(role) + 1;

    private void RememberWhoAeroKnocksBack()
    {
        var aeros = state.Holders(CrystallizeDebuff.RedAero).Select(world.Party.Get).OfType<SimCharacter>().ToList();
        foreach (var member in world.Party.ActiveMembers())
            if (member is ISimPartyMember slot && aeros.Any(a => a != member && Vector3.Distance(a.Position, world.Party.StratPosition(member)) <= 15f))
                knockedByAero.Add(slot.Role);
    }

    private void ReactToClawCaught(SimCharacter member, PartyRole role)
    {
        var holds = member.HasStatus(StatusId.Wyrmclaw);
        if (holds) { holdingClaw.Add(role); return; }
        if (!holdingClaw.Remove(role) || state.Debuff(role) != CrystallizeDebuff.RedAero) return;
        var escape = state.East ? POST_EARLY_SOAK_E : POST_EARLY_SOAK_W;
        MoveNow(member, role, escape[assignments[role]].Position);
    }

    private void ReactToFangCleansed(SimCharacter member, PartyRole role)
    {
        var holds = member.HasStatus(StatusId.Wyrmfang);
        if (holds) { holdingFang.Add(role); return; }
        if (!holdingFang.Remove(role) || Elapsed >= StopCleansingAt) return;
        puddleTargets.Remove(role);
        if (AfterCleanse.TryGetValue(assignments[role], out var next)) MoveNow(member, role, next.Position);
    }

    private IReadOnlyDictionary<CrystallizeTimeAssignment, CrystallizeTimeDestination> AfterCleanse => state.Corner switch
    {
        CrystallizeCorner.NW => POST_SOAK_TARGET_NW,
        CrystallizeCorner.NE => POST_SOAK_TARGET_NE,
        CrystallizeCorner.SE => POST_SOAK_TARGET_SE,
        _ => POST_SOAK_TARGET_SW,
    };

    private void ChasePuddles()
    {
        foreach (var (role, source) in puddleTargets)
            if (world.Party.Get(role) is { } member && member.IsAlive()
                && state.DragonPuddles.TryGetValue(RoleOf(source), out var puddle))
                member.MoveTo(puddle, RunSpeed);
    }

    public Vector3 RewindSpot(PartyRole role)
    {
        var groupOne = role is PartyRole.MainTank or PartyRole.RegenHealer or PartyRole.MeleeDpsA or PartyRole.PhysRangedDps;
        var tank = role.IsTank();
        var leadEast = state.Corner is CrystallizeCorner.NW or CrystallizeCorner.SE ? groupOne : !groupOne;
        var (front, back) = lpdu ? tank ? (13.6f, 8.9f) : (11.7f, 7.3f)
            : tank ? (22.7f * ReferenceScale, 18.2f * ReferenceScale) : (20.5f * ReferenceScale, 15.4f * ReferenceScale);
        var north = (state.North ? 1 : -1) * (leadEast ? back : front);
        var east = (state.East ? 1 : -1) * (leadEast ? front : back);
        return new Vector3(east, 0, -north);
    }

    private static Vector3 SoloMainTankAkhMornSpot(PartyRole role) => role == PartyRole.MainTank ? new Vector3(-9.3f, 0, 0) : Vector3.Zero;

    private static Vector3 LightPartyAkhMornSpot(PartyRole role)
        => role is PartyRole.MainTank or PartyRole.RegenHealer or PartyRole.MeleeDpsA or PartyRole.PhysRangedDps
            ? new Vector3(-4.5f, 0, 0)
            : new Vector3(4.5f, 0, 0);

    private static Vector3[] CreateSpreadCandidates()
    {
        var spots = new List<Vector3>();
        for (var x = -18; x <= 18; x += 6)
            for (var z = -18; z <= 18; z += 6)
            {
                var spot = new Vector3(x, 0, z);
                if (spot.Length() <= 18.5f && Vector3.Distance(spot, FragmentPosition) >= FragmentClearance) spots.Add(spot);
            }
        return spots.ToArray();
    }

    private void ForgetSpreadSpots()
    {
        spreadSpots.Clear();
        spreadSpotsForPlayers.Clear();
    }

    private void SpreadAwayFromPlayersForSpiritTaker()
    {
        var players = world.Party.ActiveMembers().Where(m => !world.Party.IsBotDriven(m)).ToList();
        foreach (var bot in Bots().OrderBy(b => ((ISimPartyMember)b).Role))
        {
            var role = ((ISimPartyMember)bot).Role;
            bool Clear(Vector3 spot) =>
                players.All(p => Vector3.Distance(spot, p.Position) >= SpreadClearance)
                && spreadSpots.All(s => s.Key == role || Vector3.Distance(spot, s.Value) >= SpreadClearance);
            if (spreadSpots.TryGetValue(role, out var current) && Clear(current)) continue;
            var spot = SpreadCandidates.Where(Clear).OrderBy(c => Vector3.DistanceSquared(bot.Position, c)).Cast<Vector3?>().FirstOrDefault();
            if (spot is not { } chosen) continue;
            spreadSpots[role] = chosen;
            bot.MoveTo(chosen, RunSpeed);
        }
        foreach (var player in players) SpreadIntoTheSpaceTheBotsLeft(player, players);
    }

    private void SpreadIntoTheSpaceTheBotsLeft(SimCharacter player, List<SimCharacter> players)
    {
        var role = ((ISimPartyMember)player).Role;
        bool Clear(Vector3 spot) =>
            spreadSpots.Values.All(s => Vector3.Distance(spot, s) >= SpreadClearance)
            && players.All(p => p == player || Vector3.Distance(spot, p.Position) >= SpreadClearance);
        if (spreadSpotsForPlayers.TryGetValue(role, out var current) && Clear(current)) return;
        var from = world.Party.StratPosition(player);
        var spot = SpreadCandidates.Where(Clear).OrderBy(c => Vector3.DistanceSquared(from, c)).Cast<Vector3?>().FirstOrDefault();
        if (spot is not { } chosen) return;
        spreadSpotsForPlayers[role] = chosen;
        player.MoveTo(chosen, RunSpeed);
    }
}
