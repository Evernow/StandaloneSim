using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using AnoMech.Multiplayer;
using static AnoMech.Scenarios.Ass.AssConstants;
using Actions = AnoMech.Scenarios.Ass.AssActions;

namespace AnoMech.Scenarios.Ass.Banishment;

// The third Infern Brand: laser walls split the room into strips, everyone rides a portal across a wall
// and is carried back by their own, and the beacons' Infern Wave cones go off on either side of the rides.
public sealed class AssBanishmentScenario : IScenario<AssBanishmentRolls>, IMultiplayerReplayable
{
    public string Name => "Banishment";
    public IPhase Phase => AssZone.Zeless;
    public FightMoment? Moment { get; } = new(AssZone.Opening, 0, 134.3f, 134, new(ActionId.InfernBrand, 5));
    public float BgmSecondsAtStart => 132.35f;
    public bool SupportsMultiplayer => true;

    public IReadOnlyList<IScenarioAi> AiStrats => [new AssBanishmentAi()];

    public const float NorthStripZ = -15f;
    public const float SouthStripZ = 15f;
    public static readonly float[] WallZ = [-10f, -1f, 1f, 10f];
    public static readonly float[] BeaconZ = [-13f, -5f, 5f, 13f];
    public const float RideAt = 36.69f;
    public const float FirstWaveAt = 41.8f;
    public const float RiteAt = 45.52f;
    public const float SecondWaveAt = 49.8f;
    private const float WardFrom = 34.9f;
    private const float WardUntil = 49.81f;
    // UNVERIFIED how far from a link's end a rider may stand; every ride seen was within 2.5y of one.
    public const float LinkEndRadius = 2f;
    private const float PassageSeconds = 3f;

    private SimWorld world = null!;
    private Rolls<AssBanishmentRolls> rolls = null!;
    private Rolls<AssBanishmentRolls>? lastRolls;
    private ZelessFight fight = null!;
    private readonly List<SimEventObject?> portals = [];
    // The strip each member stood in last tick: crossing a wall on foot while it is warded burns.
    private readonly Dictionary<SimCharacter, int> strips = [];
    // Until when a member just carried across a wall isn't read: another client's player shows here at
    // the new spot at once, then at the old one until their own client has made the move.
    private readonly Dictionary<SimCharacter, float> carriedUntil = [];

    public void Run(SimWorld worldParam, Rolls<AssBanishmentRolls> rollsParam, int? selectedAi)
    {
        world = worldParam;
        rolls = rollsParam;
        lastRolls = rolls;
        fight = null!;
        portals.Clear();
        strips.Clear();
        carriedUntil.Clear();
        if (selectedAi is { } idx && idx < AiStrats.Count)
            ((IScenarioAi<Rolls<AssBanishmentRolls>>)AiStrats[idx]).Run(rolls, world);

        world.Events.Add(0f, () => fight = ZelessFight.Spawn(world, new Placement(Vector3.Zero, MathF.PI), lasers: WallZ.Length, beacons: BeaconZ.Length));
        world.Events.Add(5f, () => fight.InfernBrand());
        world.Events.Add(9.67f, RaiseWallsAndBeacons);
        world.Events.Add(9.9f, SpawnPortals);
        world.Events.Add(10.8f, () => MarkWalls(CounterParam.Unbreakable));
        world.Events.Add(13.17f, () => fight.Boss?.Cast(ActionId.InfernWave, animationLock: 2.1f));
        world.Events.Add(17.84f, () => fight.ArmBeacons());
        world.Events.Add(21.54f, () => fight.Boss?.Cast(ActionId.Banishment, animationLock: 2.1f));
        world.Events.Add(24.41f, () => LightBeacons(rolls.FirstBeacons));
        world.Events.Add(25.52f, GivePortals);
        world.Events.Add(26.2f, () => ShowArrows(ending: false));
        world.Events.Add(29.71f, () => fight.Boss?.Cast(ActionId.InfernWard, animationLock: 2.1f));
        world.Events.Add(32.42f, () => LightBeacons(rolls.FirstBeacons.Other));
        world.Events.Add(WardFrom, () => MarkWalls(CounterParam.Warded));
        world.Events.Add(35.53f, () => ShowArrows(ending: true));
        world.Events.Add(36.63f, () => ZelessFight.PlayBeat(portals, PortalBeat.ArrowsGone));
        world.Events.Add(RideAt, RideLinks);
        world.Events.Add(39.66f, () => ZelessFight.PlayBeat(portals, PortalBeat.Gone));
        world.Events.Add(41.64f, () => portals.ForEach(p => p?.FadeOut()));
        world.Events.Add(FirstWaveAt, () => FireBeacons(rolls.FirstBeacons));
        world.Events.Add(RiteAt, CarryByOwnPortal);
        world.Events.Add(SecondWaveAt, () => FireBeacons(rolls.FirstBeacons.Other));
        world.Events.Add(WardUntil, () => fight.Lasers.ToList().ForEach(l => l.RemoveStatus(StatusId.Counter)));
        world.Events.Add(49.93f, () => fight.Lasers.ToList().ForEach(l => l.PlayActionTimeline(TimelineId.LaserHide)));
        world.Events.Add(52.57f, () => fight.Beacons.ToList().ForEach(b => b.PlayActionTimeline(TimelineId.BeaconHide)));
        world.Events.Add(52.88f, () => fight.FiresteelFracture());
    }

    private void RaiseWallsAndBeacons()
    {
        for (var i = 0; i < fight.Lasers.Count; i++)
            ZelessFight.Place(fight.Lasers[i], new Placement(new Vector3(-Arena.HalfWidth, 0f, WallZ[i]), MathF.PI / 2f), TimelineId.LaserShow);
        for (var i = 0; i < fight.Beacons.Count; i++)
            ZelessFight.Place(fight.Beacons[i], new Placement(new Vector3(0f, 0f, BeaconZ[i]), MathF.PI), TimelineId.BeaconShow);
    }

    private void SpawnPortals()
    {
        var spots = rolls.Portals;
        for (var i = 0; i < spots.Count; i++) portals.Add(fight.SpawnPortal(spots[i].Position, spots[i].Facing, i));
    }

    private void MarkWalls(ushort param)
    {
        foreach (var laser in fight.Lasers) laser.AddStatus(StatusId.Counter, statusParam: param);
    }

    private IEnumerable<SimEnemy> Pair(BeaconPair pair) => fight.Beacons.Where(b => MathF.Abs(MathF.Abs(b.Position.Z) - pair.Offset) < 0.5f);

    private void LightBeacons(BeaconPair pair)
    {
        foreach (var beacon in Pair(pair)) ZelessFight.LightBeacon(beacon);
    }

    private void FireBeacons(BeaconPair pair)
    {
        foreach (var beacon in Pair(pair).ToList()) fight.FireBeacon(beacon);
    }

    private void GivePortals()
    {
        foreach (var member in fight.LivingMembers())
        {
            if (member is ISimPartyMember { Role: var role } && rolls.OwnPortals.TryGet(role, out var own))
                member.AddStatus(StatusId.PlayerPortal, 18f, statusParam: own.Param);
            member.AddStatus(StatusId.CallOfThePortal, 12f);
            member.AddStatus(StatusId.RiteOfPassage, 20f);
        }
    }

    private void ShowArrows(bool ending)
    {
        var spots = rolls.Portals;
        for (var i = 0; i < portals.Count; i++)
        {
            var beat = ending ? spots[i].EndingBeat : spots[i].ArrowBeat;
            portals[i]?.PlayBeat(beat.State, beat.Mask);
        }
    }

    // A player on either end of a link rides to the other; anyone on neither burns.
    private void RideLinks()
    {
        foreach (var member in fight.LivingMembers().ToList())
        {
            if (LinkRide(member.Position) is { } shift) Teleport(member, shift);
            else fight.Boss?.CastFromHelper(Actions.Brandfire, member, at: member.Placement());
        }
    }

    private Vector3? LinkRide(Vector3 at)
    {
        foreach (var link in new[] { rolls.NorthLink, rolls.SouthLink })
        {
            var across = link.Destination - link.Position;
            if (Flat(at, link.Position) <= LinkEndRadius) return across;
            if (Flat(at, link.Destination) <= LinkEndRadius) return -across;
        }
        return null;
    }

    private static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));

    private void CarryByOwnPortal()
    {
        foreach (var member in fight.LivingMembers().ToList())
            if (member is ISimPartyMember { Role: var role } && rolls.OwnPortals.TryGet(role, out var own))
                Teleport(member, new Vector3(0f, 0f, own.Shift));
    }

    private void Teleport(SimCharacter member, Vector3 shift)
    {
        var to = member.Position + shift;
        strips[member] = StripOf(to);
        carriedUntil[member] = world.Events.Elapsed + PassageSeconds;
        member.CarryTo(to, TimelineId.PortalWarp);
        member.AddStatus(StatusId.ForbiddenPassageShort, PassageSeconds);
    }

    private static int StripOf(Vector3 p) => WallZ.Count(z => p.Z > z);

    private void BurnTrespassers(float elapsed)
    {
        var warded = elapsed >= WardFrom && elapsed < WardUntil;
        foreach (var member in fight.LivingMembers().ToList())
        {
            if (elapsed < carriedUntil.GetValueOrDefault(member)) continue;
            var strip = StripOf(member.Position);
            if (warded && strips.TryGetValue(member, out var was) && was != strip)
                fight.Boss?.CastFromHelper(Actions.TrespassersPyre, member, at: member.Placement());
            strips[member] = strip;
        }
    }

    public void Tick(float delta, float elapsed)
    {
        if (fight is null) return;
        BurnTrespassers(elapsed);
    }

    public MpMessage? BuildReplayStateMessage()
        => lastRolls is { } r
            ? new AssBanishmentAiReplayStateMessage(
                BanishmentPortals.All.ToList().IndexOf(r.NorthPortals), BanishmentPortals.All.ToList().IndexOf(r.SouthPortals), r.FirstBeacons == BeaconPair.Outer,
                Enum.GetValues<PartyRole>().Select(role => r.OwnPortals.TryGet(role, out var own) ? OwnPortal.All.ToList().IndexOf(own) : -1).ToArray())
            : null;

    public object? StartReplay(MpMessage message, int aiIndex, PartyRole myRole, SimWorld replayWorld)
    {
        if (message is not AssBanishmentAiReplayStateMessage msg || aiIndex < 0 || aiIndex >= AiStrats.Count) return null;
        if (msg.NorthPortals is < 0 or >= 4 || msg.SouthPortals is < 0 or >= 4 || msg.OwnPortals is not { Length: 8 }) return null;
        if (msg.OwnPortals.Any(i => i is < -1 or >= 4)) return null;
        var holders = Enum.GetValues<PartyRole>().Where(role => msg.OwnPortals[(int)role] >= 0).ToList();
        var shadow = new Rolls<AssBanishmentRolls>(new Dictionary<Roll, object>
        {
            [AssBanishmentRolls.NorthPortals] = BanishmentPortals.All[msg.NorthPortals],
            [AssBanishmentRolls.SouthPortals] = BanishmentPortals.All[msg.SouthPortals],
            [AssBanishmentRolls.FirstBeacons] = msg.OuterFirst ? BeaconPair.Outer : BeaconPair.Inner,
            [AssBanishmentRolls.OwnPortals] = new Assigned<OwnPortal>(holders, holders.ToDictionary(role => role, role => OwnPortal.All[msg.OwnPortals[(int)role]])),
        });
        ((IScenarioAi<Rolls<AssBanishmentRolls>>)AiStrats[aiIndex]).Run(shadow, replayWorld);
        return shadow;
    }
}
