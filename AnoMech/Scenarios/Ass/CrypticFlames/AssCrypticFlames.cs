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
public sealed class AssCrypticFlames : ZelessPart<AssCrypticFlamesRolls>
{
    public override int Lasers => 8;

    public const float BrandsAt = 12.04f;
    public const float FlamesAt = 23.05f;
    public const float JumpAt = 27.31f;
    public const float CastShadowAt = 29.63f;
    public const float FirstMirrorsAt = 33.8f;
    public const float FractureAt = 44.74f;
    public const float SecondMirrorsAt = 45.82f;
    public const float ShowOfStrengthAt = 54.06f;
    private const float BrandSeconds = 11f;
    private const float FlameSeconds = 22f;

    private InfernLasers? lasers;
    private readonly List<SimEnemy?> firstFonts = [];
    private readonly List<SimEnemy?> secondFonts = [];

    protected override void Schedule()
    {
        lasers = null;
        firstFonts.Clear();
        secondFonts.Clear();
        At(0f, () => lasers = new InfernLasers(World, Fight, Drawn.Lasers));
        At(5f, () => Fight.InfernBrand());
        At(9.72f, () => lasers?.Show());
        At(11.85f, () => firstFonts.AddRange(SpawnMirrors(Drawn.FirstSet)));
        At(11.98f, () => lasers?.Number());
        At(BrandsAt, () => lasers?.Brand(BrandHolders(), BrandSeconds));
        At(12.13f, () => Fight.Boss?.Cast(ActionId.CrypticFlames, animationLock: 2.1f));
        At(FlamesAt, () => lasers?.Ignite(FlameSeconds));
        At(23.85f, () => secondFonts.AddRange(SpawnMirrors(Drawn.SecondSet)));
        At(JumpAt, Fight.JumpToTheCentre);
        At(CastShadowAt, () => Fight.CastShadow(Drawn.Fans));
        At(CastShadowAt + ZelessFight.CastShadowSeconds, Fight.Aggro.LetGo);
        At(33.7f, () => ZelessFight.Activate(firstFonts));
        At(FirstMirrorsAt, () => ZelessFight.FireMirrors(firstFonts));
        At(34.77f, () => firstFonts.ForEach(font => font?.FadeOut()));
        At(FractureAt, () => Fight.FiresteelFracture());
        At(45.74f, () => ZelessFight.Activate(secondFonts));
        At(SecondMirrorsAt, () => ZelessFight.FireMirrors(secondFonts));
        At(46.54f, () => lasers?.HideAll());
        At(46.54f, () => lasers?.Stop());
        At(46.91f, () => secondFonts.ForEach(font => font?.FadeOut()));
        At(ShowOfStrengthAt, () => Fight.ShowOfStrength());
    }

    private IEnumerable<SimEnemy?> SpawnMirrors(IReadOnlyList<Mirror> mirrors)
        => mirrors.Select(mirror => Fight.SpawnArcaneFont(mirror.Position, mirror.Facing)).ToList();

    private IEnumerable<(SimCharacter Member, int Number)> BrandHolders()
        => BrandNumber.All.SelectMany(brand => Drawn.Brands.Holders(brand)
            .Select(role => World.Party.Get(role))
            .OfType<SimCharacter>()
            .Select(member => (member, brand.Number)));

    public override void Tick() => lasers?.Tick();

    public override void OnStatusLost(StatusLost lost) => lasers?.OnStatusLost(lost);

    public override void RunBots(SimWorld world, ZelessClock clock, bool goesOn) => new AssCrypticFlamesAi().Run(Drawn, world, clock);

    public AssCrypticFlamesRound ForNetworkReplay()
        => new(LaserOrder.All.ToList().IndexOf(Drawn.Order), WestMirrors.All.ToList().IndexOf(Drawn.West), NorthMirrors.All.ToList().IndexOf(Drawn.North),
            Drawn.First.West, CastShadowFans.All.ToList().IndexOf(Drawn.Fans), BrandNumber.ForNetworkReplay(Drawn.Brands));

    // Null for rolls no host makes.
    public static AssCrypticFlames? FromNetworkReplay(AssCrypticFlamesRound? round)
    {
        if (round is null || round.Order < 0 || round.Order >= LaserOrder.All.Count || round.West < 0 || round.West >= WestMirrors.All.Count) return null;
        if (round.North < 0 || round.North >= NorthMirrors.All.Count || round.Fans < 0 || round.Fans >= CastShadowFans.All.Count) return null;
        if (BrandNumber.FromNetworkReplay(round.Brands) is not { } brands) return null;
        return new AssCrypticFlames
        {
            Drawn = new Rolls<AssCrypticFlamesRolls>(new Dictionary<Roll, object>
            {
                [AssCrypticFlamesRolls.Order] = LaserOrder.All[round.Order],
                [AssCrypticFlamesRolls.West] = WestMirrors.All[round.West],
                [AssCrypticFlamesRolls.North] = NorthMirrors.All[round.North],
                [AssCrypticFlamesRolls.First] = round.FirstWest ? FirstMirrors.WestWall : FirstMirrors.NorthWall,
                [AssCrypticFlamesRolls.Fans] = CastShadowFans.All[round.Fans],
                [AssCrypticFlamesRolls.Brands] = brands,
            }),
        };
    }
}
