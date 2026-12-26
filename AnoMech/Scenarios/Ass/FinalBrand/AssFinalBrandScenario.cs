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
public sealed class AssFinalBrandScenario : IScenario<AssFinalBrandRolls>, IMultiplayerReplayable
{
    public string Name => "Final Brand";
    public IPhase Phase => AssZone.Zeless;
    public FightMoment? Moment { get; } = new(AssZone.Opening, 0, 248.7f, 248, new(ActionId.InfernBrand, 5));
    public float BgmSecondsAtStart => 246.61f;
    public bool SupportsMultiplayer => true;

    public IReadOnlyList<IScenarioAi> AiStrats => [new AssFinalBrandAi()];

    public const float BrandsAt = 21.28f;
    public const float FlamesAt = 32.28f;
    public const float PuddlesAt = 45.27f;
    public const float CastShadowAt = 53.09f;
    public static readonly float[] LightAt = [19.45f, 29.44f, 39.5f, 49.47f];
    public static readonly float[] WaveAt = [33.53f, 43.52f, 53.53f, 63.54f];
    // The slowest real kill: Firesteel Fracture lands and the boss goes down just before Show of Strength.
    public const float KilledAt = 74.2f;
    public const float FractureAt = 65.21f;
    private const float BrandSeconds = 11f;
    private const float FlameSeconds = 37f;

    private SimWorld world = null!;
    private Rolls<AssFinalBrandRolls> rolls = null!;
    private Rolls<AssFinalBrandRolls>? lastRolls;
    private ZelessFight fight = null!;
    private InfernLasers? lasers;

    public void Run(SimWorld worldParam, Rolls<AssFinalBrandRolls> rollsParam, int? selectedAi)
    {
        world = worldParam;
        rolls = rollsParam;
        lastRolls = rolls;
        lasers = null;
        if (selectedAi is { } idx && idx < AiStrats.Count)
            ((IScenarioAi<Rolls<AssFinalBrandRolls>>)AiStrats[idx]).Run(rolls, world);

        world.Events.Add(0f, SpawnFight);
        world.Events.Add(5f, () => fight.InfernBrand());
        world.Events.Add(9.81f, RaiseLasersAndBeacons);
        world.Events.Add(13.18f, () => fight.Boss?.Cast(ActionId.InfernWave, animationLock: 2.1f));
        world.Events.Add(17.95f, () => fight.ArmBeacons());
        for (var k = 0; k < 4; k++)
        {
            var side = rolls.FiringOrder[k];
            world.Events.Add(LightAt[k], () => ZelessFight.LightBeacon(Beacon(side)));
            world.Events.Add(WaveAt[k], () => fight.FireBeacon(Beacon(side)));
        }
        world.Events.Add(BrandsAt, () =>
        {
            lasers?.Number();
            lasers?.Brand(BrandHolders(), BrandSeconds);
        });
        world.Events.Add(21.36f, () => fight.Boss?.Cast(ActionId.CrypticFlames, animationLock: 2.1f));
        world.Events.Add(FlamesAt, () => lasers?.Ignite(FlameSeconds));
        world.Events.Add(41.52f, () => fight.Boss?.Cast(ActionId.PureFire, animationLock: 2.1f));
        world.Events.Add(PuddlesAt, DropPuddles);
        world.Events.Add(CastShadowAt, () => fight.CastShadow(rolls.Fans));
        world.Events.Add(FractureAt, () => fight.FiresteelFracture());
        world.Events.Add(KilledAt, Kill);
        world.Events.Add(KilledAt + 0.29f, () => fight.Lasers.Concat(fight.Beacons).ToList().ForEach(prop => prop.Despawn()));
    }

    private void SpawnFight()
    {
        fight = ZelessFight.Spawn(world, new Placement(Vector3.Zero, MathF.PI), lasers: 8, beacons: BeaconSide.All.Count);
        lasers = new InfernLasers(world, fight, rolls.Lasers);
    }

    private SimEnemy Beacon(BeaconSide side) => fight.Beacons[BeaconSide.All.ToList().IndexOf(side)];

    private void RaiseLasersAndBeacons()
    {
        lasers?.Show();
        foreach (var side in BeaconSide.All) ZelessFight.Place(Beacon(side), new Placement(side.Beacon, 0f), TimelineId.BeaconShow);
    }

    private IEnumerable<(SimCharacter Member, int Number)> BrandHolders()
        => BrandNumber.All.SelectMany(brand => rolls.Brands.Holders(brand)
            .Select(role => world.Party.Get(role))
            .OfType<SimCharacter>()
            .Select(member => (member, brand.Number)));

    private void DropPuddles()
    {
        foreach (var member in fight.LivingMembers().ToList())
            fight.Boss?.CastFromHelper(Actions.PureFirePuddle, at: new Placement(member.Position, 0f));
    }

    private void Kill()
    {
        lasers?.Stop();
        if (fight.Boss is { } boss)
        {
            boss.SetHpFraction(0f);
            boss.Defeat();
        }
        world.Map.AddEffect(0x00020001, 2);
    }

    public void Tick(float delta, float elapsed) => lasers?.Tick();

    public void OnStatusLost(StatusLost lost) => lasers?.OnStatusLost(lost);

    public MpMessage? BuildReplayStateMessage()
    {
        if (lastRolls is not { } r) return null;
        var brands = Enum.GetValues<PartyRole>()
            .Select(role => r.Brands.TryGet(role, out var brand) ? brand.Number : 0).ToArray();
        return new AssFinalBrandAiReplayStateMessage(BeaconSide.All.ToList().IndexOf(r.FirstBeacon), r.Third == ThirdBeacon.Clockwise,
            CastShadowFans.All.ToList().IndexOf(r.Fans), brands);
    }

    public object? StartReplay(MpMessage message, int aiIndex, PartyRole myRole, SimWorld replayWorld)
    {
        if (message is not AssFinalBrandAiReplayStateMessage msg || aiIndex < 0 || aiIndex >= AiStrats.Count) return null;
        if (msg.First < 0 || msg.First >= BeaconSide.All.Count || msg.Fans < 0 || msg.Fans >= CastShadowFans.All.Count) return null;
        var roles = Enum.GetValues<PartyRole>();
        if (msg.Brands is not { } numbers || numbers.Length != roles.Length || numbers.Any(n => n is < 0 or > 4)) return null;
        var held = roles.Zip(numbers).Where(pair => pair.Second > 0).ToList();
        if (held.Select(pair => pair.Second).Distinct().Count() != held.Count) return null;
        var shadow = new Rolls<AssFinalBrandRolls>(new Dictionary<Roll, object>
        {
            [AssFinalBrandRolls.First] = BeaconSide.All[msg.First],
            [AssFinalBrandRolls.Third] = msg.ThirdClockwise ? ThirdBeacon.Clockwise : ThirdBeacon.CounterClockwise,
            [AssFinalBrandRolls.Fans] = CastShadowFans.All[msg.Fans],
            [AssFinalBrandRolls.Brands] = new Assigned<BrandNumber>(held.Select(pair => pair.First).ToList(),
                held.ToDictionary(pair => pair.First, pair => BrandNumber.All[pair.Second - 1])),
        });
        ((IScenarioAi<Rolls<AssFinalBrandRolls>>)AiStrats[aiIndex]).Run(shadow, replayWorld);
        return shadow;
    }
}
