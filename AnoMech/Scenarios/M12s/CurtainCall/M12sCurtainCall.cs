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
using Actions = AnoMech.Scenarios.M12s.M12sCurtainCallActions;

namespace AnoMech.Scenarios.M12s;

// The chains once more, and Splattershed: four rot until Ravenous Reach goes over them, the other four burst out of
// its way, then each of the ones is chained to one of the others.
internal sealed class M12sCurtainCall
{
    public const float FloorIsWhole = 257.9f, ChainsForm = 262.59f, BurstsHit = 270.45f;
    private const float ChainsLast = 18f, FirstPulse = 262.68f, PulseEvery = 1.066f;
    private const int HarmlessPulses = 5;
    private const float BreaksAfter = 24.5f, ChainTold = 0.09f, FallenHoldIt = 0.2f;
    private const ushort ShapeReachingOut = 0x444;
    private const byte ReachingOut = 4;
    private const float PuddleSize = 5f, BesideTheirLane = 3f, SecondChainKillsFor = 8.96f;
    private const string Fell = "fell into a hole in the floor";
    private const string PuddleInTheWay = "left their puddle where someone else had to go", ChainOnSomebody = "broke their chain beside someone else";

    public static readonly float[] Spotlights = [243.65f, 245.64f, 247.61f, 249.6f, 251.58f];

    private static readonly Placement ReachStands = new(new Vector3(10f, 0f, -15f), 0f);

    private readonly M12sScript script;
    private readonly bool reachesEast;
    private readonly List<SimCharacter> cleansed = [];
    private readonly List<Chain> chains = [];
    private readonly List<(PartyRole Of, Vector3 At, bool IsAstray, float Dropped)> puddles = [];
    private readonly List<(SimCharacter Hit, PartyRole By, float At)> besideSomebody = [];
    private M12sStands? asTheyBurst;
    private IReadOnlyList<SimEventObject> vessels = [];

    // The side Ravenous Reach goes over is the other one than in Act 1.
    private M12sCurtainCall(M12sScript script) => (this.script, reachesEast) = (script, M12sCurtainCallPlaces.ReachesEast(script.Rolls));

    public static void Schedule(M12sScript script) => new M12sCurtainCall(script).Schedule();

    private SimEnemy? ReachingHead => script.Objects.Parts?.Heads.FirstOrDefault();
    private Placement ReachesFrom => M12sCurtainCallPlaces.ReachesFrom(script.Rolls);

    private void Schedule()
    {
        if (script.State.Part == M12sPart.CurtainCall) SetTheFloorUp();
        script.WhenResolved(MixedUp);
        script.WhenResolved(InSomebodysPuddle);
        script.WhenResolved(BesideAChain);

        script.BossCastsAt(239.65f, Actions.CurtainCall);
        script.At(243.56f, () => Everyone(member => member.AddStatus(StatusId.BondsOfFleshAlpha, 19f)));
        foreach (var at in Spotlights) script.At(at, DropPuddles);
        script.At(243.78f, () => EachSeat((member, role) =>
        {
            if (script.Rolls.Rotting.Contains(role)) member.AddStatus(StatusId.RottingFlesh, 16f);
            else member.AddStatus(StatusId.BurstingGrotesquerie, 14f);
        }));
        Reach();
        WholeAgain();
        Chains();
        Burst();
        M12sSplattershed.Schedule(script, 274.11f, afterCurtainCall: true);
    }

    // As Act 3 left it.
    private void SetTheFloorUp()
    {
        const float begins = 230.85f;
        var cardinalsStayed = script.Rolls.CardinalsStay;
        M12sAct3.PartsArriveFor(script);
        script.FloorAt(begins, cardinalsStayed ? MapEffect.HolesAtTheCorners : MapEffect.HolesAtTheCardinals,
            cardinalsStayed ? DirectorId.HolesAtTheCorners : DirectorId.HolesAtTheCardinals);
        // By then the host has heard where each guest was put.
        script.At(begins + 2f, () => script.World.EnforceArenaBoundary(M12sPlatforms.WithHoles(cardinalsStayed), Fell));
    }

    // -- The puddles --

    private void DropPuddles()
    {
        var (stands, now) = (new M12sStands(script.World), script.World.Events.Elapsed);
        EachSeat((member, role) =>
        {
            puddles.Add((role, member.Position, stands.IsAstray(role), now));
            script.Helper(Actions.PhagocyteSpotlight, member.Placement());
        });
    }

    // Of one that isn't where the strat has them all, unless another one got them there too.
    private void InSomebodysPuddle(ActionResolved resolved)
    {
        if (resolved.Action != Actions.PhagocyteSpotlight || resolved.Killed.Count == 0) return;
        var first = puddles.Where(puddle => script.World.Events.Elapsed - puddle.Dropped < 4f).Min(puddle => puddle.Dropped);
        var together = puddles.Where(puddle => puddle.Dropped == first).ToList();
        var theirs = together.MinBy(puddle => M12sScript.Apart(puddle.At, resolved.Origin.Position));
        if (theirs.IsAstray && resolved.Killed.Any(member => member is ISimPartyMember seat && seat.Role != theirs.Of && !together.Any(other => !other.IsAstray && M12sScript.Apart(other.At, member.Position) <= PuddleSize)))
            M12sStands.Pays(script, theirs.Of, resolved.Action, PuddleInTheWay);
    }

    // -- Ravenous Reach --

    private void Reach()
    {
        script.BossCastsAt(245.79f, Actions.RavenousReach);
        script.At(246.77f, () =>
        {
            script.Boss?.AddStatus(StatusId.LindwurmsShape, statusParam: ShapeReachingOut);
            ReachingHead?.SetPosition(ReachStands);
        });
        script.At(246.86f, () =>
        {
            ReachingHead?.Cast(reachesEast ? Actions.HeadReachesEast : Actions.HeadReachesWest);
            script.Helper(Actions.RavenousReachHits, ReachesFrom);
        });
        script.At(249.27f, () => script.Boss?.ActorControl.SetModelState(ReachingOut));
        script.At(249.35f, () => ReachingHead?.ActorControl.SetModelState((byte)(reachesEast ? 4 : 5)));
        script.BossCastsAt(256.92f, Actions.RavenousReachLetsGo);
        script.At(256.92f, () => ReachingHead?.Cast(reachesEast ? Actions.HeadBitesEast : Actions.HeadBitesWest));
        script.At(257.59f, () => Everyone(member => member.AttachLockonVfx(LockonId.CellShedding)));
        script.At(257.68f, () =>
        {
            script.Boss?.RemoveStatus(StatusId.LindwurmsShape);
            script.Boss?.ActorControl.SetModelState(0);
        });
        script.At(257.77f, () => Everyone(member => member.RemoveStatus(StatusId.BurstingGrotesquerie)));
        script.At(257.86f, () => asTheyBurst = new M12sStands(script.World));
        script.At(257.86f, () => EachSeat((member, role) =>
        {
            if (!script.Rolls.Rotting.Contains(role)) script.Helper(Actions.DramaticLysis, member.Placement(), member);
        }));
        script.At(259.7f, () =>
        {
            foreach (var member in script.Alive.Where(member => member.HasStatus(StatusId.RottingFlesh)))
                script.World.Events.Add(0.16f, () => script.Helper(Actions.CellDeath, member.Placement(), member));
        });
    }

    // Who the cone went over, and later who stood too close to one of the other four: one circle of each kind can be
    // lived through, so it's the one of the two farther from their place who pays for it.
    private void MixedUp(ActionResolved resolved)
    {
        if (resolved.Action == Actions.RavenousReachHits)
        {
            cleansed.AddRange(resolved.Hits.Where(member => member.HasStatus(StatusId.RottingFlesh)));
            script.World.Events.Add(0.41f, () => cleansed.ForEach(member => member.RemoveStatus(StatusId.RottingFlesh)));
            script.World.Events.Add(0.45f, () =>
            {
                foreach (var member in cleansed.Where(member => member.IsAlive())) script.Helper(Actions.CellShedding, member.Placement(), member);
            });
        }
        if (resolved.Action != Actions.DramaticLysis) return;
        foreach (var rotting in resolved.Hits.Where(cleansed.Contains))
        {
            var bursting = resolved.Hits.Where(member => !cleansed.Contains(member)).MinBy(member => M12sScript.Apart(member, rotting));
            var tooClose = bursting is not null && FromTheirPlace(bursting) > FromTheirPlace(rotting) ? bursting : rotting;
            script.World.Events.Add(Actions.DramaticLysis.Timing.ImpactDelay, () => tooClose.Die(ActionId.DramaticLysisSpread, "the ones rotting and the ones bursting stood within 6 yalms"));
        }
    }

    private float FromTheirPlace(SimCharacter member) => member is ISimPartyMember seat && asTheyBurst is { } stands && stands.Roles.Contains(seat.Role) ? stands.FromTheirPlace(seat.Role) : 0f;

    private void WholeAgain()
    {
        script.FloorAt(FloorIsWhole, script.Rolls.CardinalsStay ? MapEffect.CornersClose : MapEffect.CardinalsClose, DirectorId.WholeFloor);
        script.At(FloorIsWhole, () => script.World.EnforceArenaBoundary(M12sFloors.Floor));
    }

    // -- The chains --

    private sealed class Chain(SimCharacter one, SimCharacter other)
    {
        public (SimCharacter Who, Vector3 From)[] Ends { get; } = [(one, one.Position), (other, other.Position)];
        public float Length { get; } = M12sScript.Apart(one, other) + BreaksAfter;
        public float? BothFellAt { get; set; }
        public SimTether? Tether { get; init; }
        public IEnumerable<SimCharacter> Alive => Ends.Select(end => end.Who).Where(who => who.IsAlive());
    }

    private void Chains()
    {
        script.At(ChainsForm, () => EachSeat((member, _) => member.AddStatus(StatusId.UnbreakableFleshAlpha, ChainsLast)));
        script.At(ChainsForm, () =>
        {
            foreach (var role in Enum.GetValues<PartyRole>())
                if (script.Rolls.ChainPartner(role) is var partner && role < partner && script.World.Party.Get(role) is { } one && script.World.Party.Get(partner) is { } other)
                    chains.Add(new Chain(one, other) { Tether = one.IsAlive() && other.IsAlive() ? script.World.Tether(one, other, TetherId.Flesh, ChainsLast) : null });
        });
        script.While(ChainsForm + 0.001f, ChainsForm + ChainsLast, _ =>
        {
            foreach (var chain in chains.Where(IsOver).ToList()) Break(chain);
        });
        for (var pulse = 0; pulse < 17; pulse++)
        {
            var reaches = pulse >= HarmlessPulses;
            script.At(FirstPulse + pulse * PulseEvery, () => Pulse(reaches));
        }
        script.At(263.95f, () => script.Boss?.ActorControl.SetModeAttributeFlags(0xF6));
        script.At(264.15f, () =>
        {
            script.Objects.Parts?.Despawn();
            script.Objects.Parts = null;
        });
        script.At(ChainsForm + ChainsLast, () =>
        {
            foreach (var chain in chains.ToList()) Break(chain);
        });
    }

    // Whoever is left when the other end falls keeps it, however far they go.
    private bool IsOver(Chain chain)
    {
        var alive = chain.Alive.Count();
        if (alive == 0) chain.BothFellAt ??= script.World.Events.Elapsed;
        return alive == 2 ? M12sScript.Apart(chain.Ends[0].Who, chain.Ends[1].Who) > chain.Length : chain.BothFellAt + FallenHoldIt <= script.World.Events.Elapsed;
    }

    private void Break(Chain chain)
    {
        chains.Remove(chain);
        chain.Tether?.Despawn();
        foreach (var end in chain.Alive) end.RemoveStatus(StatusId.UnbreakableFleshAlpha);
        script.World.Events.Add(ChainTold, () =>
        {
            foreach (var end in chain.Alive) script.Helper(Actions.ChainBreaks, end.Placement(), end);
        });
    }

    // Whoever breaks one out of their lane onto somebody in theirs pays along with them, once it kills.
    private void BesideAChain(ActionResolved resolved)
    {
        if (resolved.Action != Actions.ChainBreaks || script.Alive.Count == 0) return;
        var now = script.World.Events.Elapsed;
        var breaks = Seats(script.Alive).MinBy(seat => M12sScript.Apart(seat.Member.Position, resolved.Origin.Position)).Role;
        if (M12sCurtainCallPlaces.FromTheirLane(breaks, resolved.Origin.Position) > BesideTheirLane)
            foreach (var (member, role) in Seats(resolved.Hits))
                if (role != breaks && M12sCurtainCallPlaces.FromTheirLane(role, member.Position) <= BesideTheirLane) besideSomebody.Add((member, breaks, now));
        foreach (var (hit, by, at) in besideSomebody)
            if (resolved.Killed.Contains(hit) && now - at < SecondChainKillsFor) M12sStands.Pays(script, by, resolved.Action, ChainOnSomebody);
    }

    private static IEnumerable<(SimCharacter Member, PartyRole Role)> Seats(IEnumerable<SimCharacter> members)
        => members.Where(member => member is ISimPartyMember).Select(member => (member, ((ISimPartyMember)member).Role));

    // It's on whoever didn't run their half of it, or on both.
    private void Pulse(bool reaches)
    {
        if (chains.Count == 0) return;
        var middle = new Placement(Vector3.Zero, MathF.PI);
        if (!reaches || !chains.Any(chain => chain.Alive.Any()))
        {
            script.Helper(Actions.ChainPulses, middle);
            return;
        }
        foreach (var chain in chains)
        {
            var late = chain.Ends.Where(end => M12sScript.Apart(end.Who.Position, end.From) < BreaksAfter / 2f - 1f).Select(end => end.Who).ToList();
            foreach (var end in chain.Alive.ToList())
                script.Helper(chain.Alive.Count() == 2 && (late.Count == 0 || late.Contains(end)) ? Actions.ChainKills : Actions.ChainHits, middle, end);
        }
    }

    // -- The vessels in the floor --

    private void Burst()
    {
        script.At(246f, () => vessels = M12sCurtainCallPlaces.Vessels(script.Rolls)
            .Select(vessel => M12sObjects.SpawnBurstingVessel(script.World, vessel.At, vessel.LayoutId, vessel.Index)).OfType<SimEventObject>().ToList());
        script.At(259.85f, () => Beat(0x10, 0x20));
        script.At(267.86f, () => Beat(0x1, 0x2));
        script.At(267.95f, () =>
        {
            foreach (var vessel in M12sCurtainCallPlaces.Vessels(script.Rolls)) script.Helper(Actions.Burst, new Placement(vessel.At, 0f));
        });
        script.At(BurstsHit, () => Beat(0x4, 0x8));
        script.At(271.8f, () =>
        {
            foreach (var vessel in vessels) vessel.Despawn();
        });
    }

    private void Beat(uint state, uint mask)
    {
        foreach (var vessel in vessels) vessel.PlayBeat(state, mask);
    }

    private void Everyone(Action<SimCharacter> act)
    {
        foreach (var member in script.Alive) act(member);
    }

    private void EachSeat(Action<SimCharacter, PartyRole> act) => Everyone(member =>
    {
        if (member is ISimPartyMember seat) act(member, seat.Role);
    });
}

// Where the puddles go, where Ravenous Reach comes from, what bursts after it and which way everyone pulls their chain. The bots go by it too.
internal static class M12sCurtainCallPlaces
{
    private const float ReachesFromBeside = 10f;

    private static readonly IReadOnlyList<(Vector3 At, uint LayoutId, uint Index)> InTheMiddleRow =
    [
        (new(-15f, 0f, 0f), LayoutId.WestVessel, 0x41), (Vector3.Zero, LayoutId.MiddleVessel, 0x42), (new(15f, 0f, 0f), LayoutId.EastVessel, 0x43),
    ];

    // Over the east side from the west, or over the west side from the east.
    public static bool ReachesEast(Rolls<M12sRolls> rolls) => rolls.RavenousReachSafe == Direction.E;

    public static Placement ReachesFrom(Rolls<M12sRolls> rolls)
        => ReachesEast(rolls) ? new(new Vector3(-ReachesFromBeside, 0f, 0f), MathF.PI / 2f) : new(new Vector3(ReachesFromBeside, 0f, 0f), -MathF.PI / 2f);

    public static IReadOnlyList<(Vector3 At, uint LayoutId, uint Index)> Vessels(Rolls<M12sRolls> rolls) => rolls.SecondBurstsLeave == Direction.NW
        ? [.. InTheMiddleRow, (new(-9f, 0f, 13f), LayoutId.SouthwestVessel, 0x44), (new(10f, 0f, -13f), LayoutId.NortheastVessel, 0x40)]
        : [.. InTheMiddleRow, (new(9f, 0f, 13f), LayoutId.SoutheastVessel, 0x44), (new(-9f, 0f, -13f), LayoutId.NorthwestVessel, 0x40)];

    // The five puddles, one after another.
    public static IReadOnlyList<Vector3> Puddles(bool cardinalsStayed, bool jp) => (cardinalsStayed, jp) switch
    {
        (true, false) => [new(-8.5f, 0f, -13.2f), new(-2.5f, 0f, -13.1f), new(4.6f, 0f, -12.7f), new(6.4f, 0f, -6.2f), new(0f, 0f, -2f)],
        (true, true) => [new(-8.7f, 0f, -13.3f), new(-2.8f, 0f, -13.2f), new(3.7f, 0f, -13f), new(7.9f, 0f, -8.2f), new(3.1f, 0f, -2.3f)],
        (false, false) => [new(-6.6f, 0f, -4.1f), new(-6.9f, 0f, -10.4f), new(-12.5f, 0f, -13f), new(-14.6f, 0f, -7.5f), new(-7.2f, 0f, -4.5f)],
        _ => [new(-18.5f, 0f, -13.4f), new(-11.9f, 0f, -13.3f), new(-6.4f, 0f, -10.7f), new(-6f, 0f, -3.8f), new(0.4f, 0f, -1.4f)],
    };

    public static Vector3 PullsTo(PartyRole role)
    {
        var side = RoleGroup.Supports.Contains(role) ? -1f : 1f;
        return NumberOf(role) switch { 1 => new(side * 15f, 0f, -12.9f), 2 => new(side * 17f, 0f, -4.6f), 3 => new(side * 17.2f, 0f, 4.5f), _ => new(side * 15.4f, 0f, 13f) };
    }

    public static float FromTheirLane(PartyRole role, Vector3 at)
    {
        var (lane, there) = (new Vector2(PullsTo(role).X, PullsTo(role).Z), new Vector2(at.X, at.Z));
        return (there - lane * Math.Clamp(Vector2.Dot(there, lane) / lane.LengthSquared(), 0f, 1f)).Length();
    }

    // From the north on either side.
    public static int NumberOf(PartyRole role) => role switch
    {
        PartyRole.MainTank or PartyRole.MeleeDpsA => 1,
        PartyRole.OffTank or PartyRole.MeleeDpsB => 2,
        PartyRole.RegenHealer or PartyRole.PhysRangedDps => 3,
        _ => 4,
    };
}
