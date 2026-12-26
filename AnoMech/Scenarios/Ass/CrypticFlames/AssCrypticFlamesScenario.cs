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

namespace AnoMech.Scenarios.Ass.CrypticFlames;

// The second Infern Brand: each player breaks one laser on each wall in their Brand's turn, around two
// sets of mirrors and Cast Shadow's fans.
public sealed class AssCrypticFlamesScenario : IScenario<AssCrypticFlamesRolls>, IMultiplayerReplayable
{
    public string Name => "Cryptic Flames";
    public IPhase Phase => AssZone.Zeless;
    public FightMoment? Moment { get; } = new(AssZone.Opening, 0, 71.8f, 71, new(ActionId.InfernBrand, 5));
    public float BgmSecondsAtStart => 69.86f;
    public bool SupportsMultiplayer => true;

    public IReadOnlyList<IScenarioAi> AiStrats => [new AssCrypticFlamesAi()];

    public const float BrandsAt = 12.04f;
    public const float FlamesAt = 23.05f;
    public const float CastShadowAt = 29.63f;
    public const float FirstMirrorsAt = 33.8f;
    public const float SecondMirrorsAt = 45.82f;
    private const float BrandSeconds = 11f;
    private const float FlameSeconds = 22f;

    private SimWorld world = null!;
    private Rolls<AssCrypticFlamesRolls> rolls = null!;
    private Rolls<AssCrypticFlamesRolls>? lastRolls;
    private ZelessFight fight = null!;
    private InfernLasers? lasers;
    private readonly List<SimEnemy?> firstFonts = [];
    private readonly List<SimEnemy?> secondFonts = [];

    public void Run(SimWorld worldParam, Rolls<AssCrypticFlamesRolls> rollsParam, int? selectedAi)
    {
        world = worldParam;
        rolls = rollsParam;
        lastRolls = rolls;
        lasers = null;
        firstFonts.Clear();
        secondFonts.Clear();
        if (selectedAi is { } idx && idx < AiStrats.Count)
            ((IScenarioAi<Rolls<AssCrypticFlamesRolls>>)AiStrats[idx]).Run(rolls, world);

        world.Events.Add(0f, SpawnFight);
        world.Events.Add(5f, () => fight.InfernBrand());
        world.Events.Add(9.72f, () => lasers?.Show());
        world.Events.Add(11.85f, () => firstFonts.AddRange(SpawnMirrors(rolls.FirstSet)));
        world.Events.Add(11.98f, () => lasers?.Number());
        world.Events.Add(BrandsAt, () => lasers?.Brand(BrandHolders(), BrandSeconds));
        world.Events.Add(12.13f, () => fight.Boss?.Cast(ActionId.CrypticFlames, animationLock: 2.1f));
        world.Events.Add(FlamesAt, () => lasers?.Ignite(FlameSeconds));
        world.Events.Add(23.85f, () => secondFonts.AddRange(SpawnMirrors(rolls.SecondSet)));
        world.Events.Add(CastShadowAt, () => fight.CastShadow(rolls.Fans));
        world.Events.Add(33.7f, () => ZelessFight.Activate(firstFonts));
        world.Events.Add(FirstMirrorsAt, () => ZelessFight.FireMirrors(firstFonts));
        world.Events.Add(34.77f, () => firstFonts.ForEach(font => font?.FadeOut()));
        world.Events.Add(44.74f, () => fight.FiresteelFracture());
        world.Events.Add(45.74f, () => ZelessFight.Activate(secondFonts));
        world.Events.Add(SecondMirrorsAt, () => ZelessFight.FireMirrors(secondFonts));
        world.Events.Add(46.54f, () => lasers?.HideAll());
        world.Events.Add(46.91f, () => secondFonts.ForEach(font => font?.FadeOut()));
        world.Events.Add(54.06f, () => fight.ShowOfStrength());
    }

    private void SpawnFight()
    {
        fight = ZelessFight.Spawn(world, new Placement(Vector3.Zero, MathF.PI), lasers: 8);
        lasers = new InfernLasers(world, fight, rolls.Lasers);
    }

    private IEnumerable<SimEnemy?> SpawnMirrors(IReadOnlyList<Mirror> mirrors)
        => mirrors.Select(mirror => fight.SpawnArcaneFont(mirror.Position, mirror.Facing)).ToList();

    private IEnumerable<(SimCharacter Member, int Number)> BrandHolders()
        => BrandNumber.All.SelectMany(brand => rolls.Brands.Holders(brand)
            .Select(role => world.Party.Get(role))
            .OfType<SimCharacter>()
            .Select(member => (member, brand.Number)));

    public void Tick(float delta, float elapsed) => lasers?.Tick();

    public void OnStatusLost(StatusLost lost) => lasers?.OnStatusLost(lost);

    public MpMessage? BuildReplayStateMessage()
    {
        if (lastRolls is not { } r) return null;
        var brands = Enum.GetValues<PartyRole>()
            .Select(role => r.Brands.TryGet(role, out var brand) ? brand.Number : 0).ToArray();
        return new AssCrypticFlamesAiReplayStateMessage(LaserOrder.All.ToList().IndexOf(r.Order), WestMirrors.All.ToList().IndexOf(r.West),
            NorthMirrors.All.ToList().IndexOf(r.North), r.First.West, CastShadowFans.All.ToList().IndexOf(r.Fans), brands);
    }

    public object? StartReplay(MpMessage message, int aiIndex, PartyRole myRole, SimWorld replayWorld)
    {
        if (message is not AssCrypticFlamesAiReplayStateMessage msg || aiIndex < 0 || aiIndex >= AiStrats.Count) return null;
        if (msg.Order < 0 || msg.Order >= LaserOrder.All.Count || msg.West < 0 || msg.West >= WestMirrors.All.Count) return null;
        if (msg.North < 0 || msg.North >= NorthMirrors.All.Count || msg.Fans < 0 || msg.Fans >= CastShadowFans.All.Count) return null;
        var roles = Enum.GetValues<PartyRole>();
        if (msg.Brands is not { } numbers || numbers.Length != roles.Length || numbers.Any(n => n is < 0 or > 4)) return null;
        var held = roles.Zip(numbers).Where(pair => pair.Second > 0).ToList();
        if (held.Select(pair => pair.Second).Distinct().Count() != held.Count) return null;
        var shadow = new Rolls<AssCrypticFlamesRolls>(new Dictionary<Roll, object>
        {
            [AssCrypticFlamesRolls.Order] = LaserOrder.All[msg.Order],
            [AssCrypticFlamesRolls.West] = WestMirrors.All[msg.West],
            [AssCrypticFlamesRolls.North] = NorthMirrors.All[msg.North],
            [AssCrypticFlamesRolls.First] = msg.FirstWest ? FirstMirrors.WestWall : FirstMirrors.NorthWall,
            [AssCrypticFlamesRolls.Fans] = CastShadowFans.All[msg.Fans],
            [AssCrypticFlamesRolls.Brands] = new Assigned<BrandNumber>(held.Select(pair => pair.First).ToList(),
                held.ToDictionary(pair => pair.First, pair => BrandNumber.All[pair.Second - 1])),
        });
        ((IScenarioAi<Rolls<AssCrypticFlamesRolls>>)AiStrats[aiIndex]).Run(shadow, replayWorld);
        return shadow;
    }
}
