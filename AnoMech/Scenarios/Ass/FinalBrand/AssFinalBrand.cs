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

namespace AnoMech.Scenarios.Ass.FinalBrand;

// The fifth Infern Brand: the beacons fire one at a time around the second Cryptic Flames, with Pure
// Fire's puddles and Cast Shadow in between, up to the boss's death at the slowest real kill.
public sealed class AssFinalBrand : ZelessPart<AssFinalBrandRolls>
{
    public override int Lasers => 8;
    public override int Beacons => BeaconSide.All.Count;

    public const float BrandsAt = 21.28f;
    public const float FlamesAt = 32.28f;
    public const float PuddlesAt = 45.27f;
    public const float JumpAt = 50.64f;
    public const float CastShadowAt = 53.09f;
    public static readonly float[] LightAt = [19.45f, 29.44f, 39.5f, 49.47f];
    public static readonly float[] WaveAt = [33.53f, 43.52f, 53.53f, 63.54f];
    // The slowest real kill: Firesteel Fracture lands and the boss goes down just before Show of Strength.
    public const float KilledAt = 74.2f;
    public const float FractureAt = 65.21f;
    private const float BrandSeconds = 11f;
    private const float FlameSeconds = 37f;

    private InfernLasers? lasers;

    protected override void Schedule()
    {
        lasers = null;
        At(0f, () => lasers = new InfernLasers(World, Fight, Drawn.Lasers));
        At(5f, () => Fight.InfernBrand());
        At(9.81f, RaiseLasersAndBeacons);
        At(13.18f, () => Fight.Boss?.Cast(ActionId.InfernWave, animationLock: 2.1f));
        At(17.95f, () => Fight.ArmBeacons());
        for (var k = 0; k < 4; k++)
        {
            var side = Drawn.FiringOrder[k];
            At(LightAt[k], () => ZelessFight.LightBeacon(Beacon(side)));
            At(WaveAt[k], () => Fight.FireBeacon(Beacon(side)));
        }
        At(BrandsAt, () =>
        {
            lasers?.Number();
            lasers?.Brand(BrandHolders(), BrandSeconds);
        });
        At(21.36f, () => Fight.Boss?.Cast(ActionId.CrypticFlames, animationLock: 2.1f));
        At(FlamesAt, () => lasers?.Ignite(FlameSeconds));
        At(41.52f, () => Fight.Boss?.Cast(ActionId.PureFire, animationLock: 2.1f));
        At(PuddlesAt, DropPuddles);
        At(JumpAt, Fight.JumpToTheCentre);
        At(CastShadowAt, () => Fight.CastShadow(Drawn.Fans));
        At(CastShadowAt + ZelessFight.CastShadowSeconds, Fight.Aggro.LetGo);
        At(FractureAt, () => Fight.FiresteelFracture());
        At(KilledAt, Kill);
        At(KilledAt + 0.29f, () => Fight.Lasers.Concat(Fight.Beacons).ToList().ForEach(prop => prop.Despawn()));
    }

    private SimEnemy Beacon(BeaconSide side) => Fight.Beacons[BeaconSide.All.ToList().IndexOf(side)];

    private void RaiseLasersAndBeacons()
    {
        lasers?.Show();
        foreach (var side in BeaconSide.All) ZelessFight.Place(Beacon(side), new Placement(side.Beacon, 0f), TimelineId.BeaconShow);
    }

    private IEnumerable<(SimCharacter Member, int Number)> BrandHolders()
        => BrandNumber.All.SelectMany(brand => Drawn.Brands.Holders(brand)
            .Select(role => World.Party.Get(role))
            .OfType<SimCharacter>()
            .Select(member => (member, brand.Number)));

    private void DropPuddles()
    {
        foreach (var member in Fight.LivingMembers().ToList())
            Fight.Boss?.CastFromHelper(Actions.PureFirePuddle, at: new Placement(member.Position, 0f));
    }

    private void Kill()
    {
        lasers?.Stop();
        if (Fight.Boss is { } boss)
        {
            boss.SetHpFraction(0f);
            boss.Defeat();
        }
        World.Map.AddEffect(MapEffectSlot.FireWallOut, MapEffectSlot.FireWall);
    }

    public override void Tick() => lasers?.Tick();

    public override void OnStatusLost(StatusLost lost) => lasers?.OnStatusLost(lost);

    public override void RunBots(SimWorld world, ZelessClock clock, bool goesOn) => new AssFinalBrandAi().Run(Drawn, world, clock);

    public AssFinalBrandRound ForNetworkReplay()
        => new(BeaconSide.All.ToList().IndexOf(Drawn.FirstBeacon), Drawn.Third == ThirdBeacon.Clockwise, CastShadowFans.All.ToList().IndexOf(Drawn.Fans),
            BrandNumber.ForNetworkReplay(Drawn.Brands));

    // Null for rolls no host makes.
    public static AssFinalBrand? FromNetworkReplay(AssFinalBrandRound? round)
    {
        if (round is null || round.First < 0 || round.First >= BeaconSide.All.Count || round.Fans < 0 || round.Fans >= CastShadowFans.All.Count) return null;
        if (BrandNumber.FromNetworkReplay(round.Brands) is not { } brands) return null;
        return new AssFinalBrand
        {
            Drawn = new Rolls<AssFinalBrandRolls>(new Dictionary<Roll, object>
            {
                [AssFinalBrandRolls.First] = BeaconSide.All[round.First],
                [AssFinalBrandRolls.Third] = round.ThirdClockwise ? ThirdBeacon.Clockwise : ThirdBeacon.CounterClockwise,
                [AssFinalBrandRolls.Fans] = CastShadowFans.All[round.Fans],
                [AssFinalBrandRolls.Brands] = brands,
            }),
        };
    }
}
