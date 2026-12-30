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
public sealed class AssBanishment : ZelessPart<AssBanishmentRolls>
{
    public override int Lasers => WallZ.Length;
    public override int Beacons => BeaconZ.Length;

    public const float NorthStripZ = -15f;
    public const float SouthStripZ = 15f;
    public static readonly float[] WallZ = [-10f, -1f, 1f, 10f];
    public static readonly float[] BeaconZ = [-13f, -5f, 5f, 13f];
    public const float RideAt = 36.69f;
    public const float FirstWaveAt = 41.8f;
    public const float RiteAt = 45.52f;
    public const float SecondWaveAt = 49.8f;
    public const float FractureAt = 52.88f;
    private const float FractureSeconds = 5f;
    private const float JumpAt = 20.31f;
    private const float WardFrom = 34.9f;
    private const float WardUntil = 49.81f;
    // UNVERIFIED how far from a link's end a rider may stand; every ride seen was within 2.5y of one.
    public const float LinkEndRadius = 2f;
    private const float PassageSeconds = 3f;

    private readonly List<SimEventObject?> portals = [];
    // The strip each member stood in last tick: crossing a wall on foot while it is warded burns.
    private readonly Dictionary<SimCharacter, int> strips = [];
    // Until when a member just carried across a wall isn't read: another client's player shows here at
    // the new spot at once, then at the old one until their own client has made the move.
    private readonly Dictionary<SimCharacter, float> carriedUntil = [];

    protected override void Schedule()
    {
        portals.Clear();
        strips.Clear();
        carriedUntil.Clear();
        At(5f, () => Fight.InfernBrand());
        At(9.67f, RaiseWallsAndBeacons);
        At(9.9f, SpawnPortals);
        At(10.8f, () => MarkWalls(CounterParam.Unbreakable));
        At(13.17f, () => Fight.Boss?.Cast(ActionId.InfernWave, animationLock: 2.1f));
        At(17.84f, () => Fight.ArmBeacons());
        At(JumpAt, Fight.JumpToTheCentre);
        At(21.54f, () => Fight.Boss?.Cast(ActionId.Banishment, animationLock: 2.1f));
        At(24.41f, () => LightBeacons(Drawn.FirstBeacons));
        At(25.52f, GivePortals);
        At(26.2f, () => ShowArrows(ending: false));
        At(29.71f, () => Fight.Boss?.Cast(ActionId.InfernWard, animationLock: 2.1f));
        At(32.42f, () => LightBeacons(Drawn.FirstBeacons.Other));
        At(WardFrom, () => MarkWalls(CounterParam.Warded));
        At(35.53f, () => ShowArrows(ending: true));
        At(36.63f, () => ZelessFight.PlayBeat(portals, PortalBeat.ArrowsGone));
        At(RideAt, RideLinks);
        At(39.66f, () => ZelessFight.PlayBeat(portals, PortalBeat.Gone));
        At(41.64f, () => portals.ForEach(p => p?.FadeOut()));
        At(42.89f, () => portals.ForEach(p => p?.Despawn()));
        At(FirstWaveAt, () => FireBeacons(Drawn.FirstBeacons));
        At(RiteAt, CarryByOwnPortal);
        At(SecondWaveAt, () => FireBeacons(Drawn.FirstBeacons.Other));
        At(WardUntil, () => Walls.ToList().ForEach(l => l.RemoveStatus(StatusId.Counter)));
        At(49.93f, () => Walls.ToList().ForEach(l => l.PlayActionTimeline(TimelineId.LaserHide)));
        At(52.57f, () => Fight.Beacons.ToList().ForEach(b => b.PlayActionTimeline(TimelineId.BeaconHide)));
        At(FractureAt, () => Fight.FiresteelFracture());
        At(FractureAt + FractureSeconds, Fight.Aggro.LetGo);
    }

    private IEnumerable<SimEnemy> Walls => Fight.Lasers.Take(WallZ.Length);

    private void RaiseWallsAndBeacons()
    {
        var walls = Walls.ToList();
        for (var i = 0; i < walls.Count; i++)
            ZelessFight.Place(walls[i], new Placement(new Vector3(-Arena.HalfWidth, 0f, WallZ[i]), MathF.PI / 2f), TimelineId.LaserShow);
        for (var i = 0; i < Fight.Beacons.Count; i++)
            ZelessFight.Place(Fight.Beacons[i], new Placement(new Vector3(0f, 0f, BeaconZ[i]), MathF.PI), TimelineId.BeaconShow);
    }

    private void SpawnPortals()
    {
        var spots = Drawn.Portals;
        for (var i = 0; i < spots.Count; i++) portals.Add(Fight.SpawnPortal(spots[i].Position, spots[i].Facing, i));
    }

    private void MarkWalls(ushort param)
    {
        foreach (var wall in Walls) wall.AddStatus(StatusId.Counter, statusParam: param);
    }

    private IEnumerable<SimEnemy> Pair(BeaconPair pair) => Fight.Beacons.Where(b => MathF.Abs(MathF.Abs(b.Position.Z) - pair.Offset) < 0.5f);

    private void LightBeacons(BeaconPair pair)
    {
        foreach (var beacon in Pair(pair)) ZelessFight.LightBeacon(beacon);
    }

    private void FireBeacons(BeaconPair pair)
    {
        foreach (var beacon in Pair(pair).ToList()) Fight.FireBeacon(beacon);
    }

    private void GivePortals()
    {
        foreach (var member in Fight.LivingMembers())
        {
            if (member is ISimPartyMember { Role: var role } && Drawn.OwnPortals.TryGet(role, out var own))
                member.AddStatus(StatusId.PlayerPortal, 18f, statusParam: own.Param);
            member.AddStatus(StatusId.CallOfThePortal, 12f);
            member.AddStatus(StatusId.RiteOfPassage, 20f);
        }
    }

    private void ShowArrows(bool ending)
    {
        var spots = Drawn.Portals;
        for (var i = 0; i < portals.Count; i++)
        {
            var beat = ending ? spots[i].EndingBeat : spots[i].ArrowBeat;
            portals[i]?.PlayBeat(beat.State, beat.Mask);
        }
    }

    // A player on either end of a link rides to the other; anyone on neither burns.
    private void RideLinks()
    {
        foreach (var member in Fight.LivingMembers().ToList())
        {
            if (LinkRide(member.Position) is { } shift) Teleport(member, shift);
            else Fight.Boss?.CastFromHelper(Actions.Brandfire, member, at: member.Placement());
        }
    }

    private Vector3? LinkRide(Vector3 at)
    {
        foreach (var link in new[] { Drawn.NorthLink, Drawn.SouthLink })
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
        foreach (var member in Fight.LivingMembers().ToList())
            if (member is ISimPartyMember { Role: var role } && Drawn.OwnPortals.TryGet(role, out var own))
                Teleport(member, new Vector3(0f, 0f, own.Shift));
    }

    private void Teleport(SimCharacter member, Vector3 shift)
    {
        var to = member.Position + shift;
        strips[member] = StripOf(to);
        carriedUntil[member] = Clock.Now + PassageSeconds;
        member.CarryTo(to, TimelineId.PortalWarp);
        member.AddStatus(StatusId.ForbiddenPassageShort, PassageSeconds);
    }

    private static int StripOf(Vector3 p) => WallZ.Count(z => p.Z > z);

    public override void Tick()
    {
        var now = Clock.Now;
        var warded = now >= WardFrom && now < WardUntil;
        foreach (var member in Fight.LivingMembers().ToList())
        {
            if (now < carriedUntil.GetValueOrDefault(member)) continue;
            var strip = StripOf(member.Position);
            if (warded && strips.TryGetValue(member, out var was) && was != strip)
                Fight.Boss?.CastFromHelper(Actions.TrespassersPyre, member, at: member.Placement());
            strips[member] = strip;
        }
    }

    public override void RunBots(SimWorld world, ZelessClock clock, bool goesOn) => new AssBanishmentAi().Run(Drawn, world, clock);

    public AssBanishmentRound ForNetworkReplay()
        => new(BanishmentPortals.All.ToList().IndexOf(Drawn.NorthPortals), BanishmentPortals.All.ToList().IndexOf(Drawn.SouthPortals), Drawn.FirstBeacons == BeaconPair.Outer,
            Enum.GetValues<PartyRole>().Select(role => Drawn.OwnPortals.TryGet(role, out var own) ? OwnPortal.All.ToList().IndexOf(own) : -1).ToArray());

    // Null for rolls no host makes.
    public static AssBanishment? FromNetworkReplay(AssBanishmentRound? round)
    {
        if (round is null || round.NorthPortals is < 0 or >= 4 || round.SouthPortals is < 0 or >= 4 || round.OwnPortals is not { Length: 8 }) return null;
        if (round.OwnPortals.Any(i => i is < -1 or >= 4)) return null;
        var holders = Enum.GetValues<PartyRole>().Where(role => round.OwnPortals[(int)role] >= 0).ToList();
        return new AssBanishment
        {
            Drawn = new Rolls<AssBanishmentRolls>(new Dictionary<Roll, object>
            {
                [AssBanishmentRolls.NorthPortals] = BanishmentPortals.All[round.NorthPortals],
                [AssBanishmentRolls.SouthPortals] = BanishmentPortals.All[round.SouthPortals],
                [AssBanishmentRolls.FirstBeacons] = round.OuterFirst ? BeaconPair.Outer : BeaconPair.Inner,
                [AssBanishmentRolls.OwnPortals] = new Assigned<OwnPortal>(holders, holders.ToDictionary(role => role, role => OwnPortal.All[round.OwnPortals[(int)role]])),
            }),
        };
    }
}
