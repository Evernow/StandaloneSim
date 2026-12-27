using System;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Map;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P5Pandora;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P5ParadiseRegained.FruP5ParadiseRegainedState;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P5ParadiseRegained;

// The towers with Pandora's wings, then Polarizing Strikes.
internal sealed class FruP5ParadiseRegained(SimWorld world, FruP5ParadiseRegainedState state, FruP5PandoraObjects objects)
{
    private SimEnemy? Pandora => objects.Pandora;
    private readonly MapEffectTower?[] towers = new MapEffectTower?[3];
    private SimTether? wingTether;
    // Per round: where the light and the dark line point, from the center.
    private readonly (float Light, float Dark)?[] lineAims = new (float, float)?[4];

    public void ScheduleTheTowers()
    {
        if (!state.Second)
        {
            At(1.16f, () => objects.Talk(world, 0x23));
            At(7.27f, () => objects.Talk(world, 0x27, RyneBattleTalk));
            At(12.4f, () => objects.Talk(world, 0x28, GaiaBattleTalk));
        }
        At(1.3f, () => Pandora?.Cast(ActionId.ParadiseRegained, animationLock: 3.1f));
        At(TowerShowAt(0), () => ShowTower(0));
        At(8.3f, () =>
        {
            Pandora?.KeepFacing(null);
            Pandora?.SetModelState(4);
            TetherWingBait(0);
            Pandora?.Cast(state.DarkFirst ? ActionId.WingsDarkThenLight : ActionId.WingsLightThenDark, animationLock: 0.2f);
        });
        At(TowerShowAt(1), () => ShowTower(1));
        At(12.4f, TargetWingBait);
        At(TowerShowAt(2), () => ShowTower(2));
        At(15.5f, () => FaceTank(PartyRole.MainTank));
        At(TowerHitAt(0), () => { ResolveTower(0); WingCleave(0); });
        At(16.5f, () => WingBuster(0));
        At(17f, () => TetherWingBait(1));
        At(TowerHitAt(1), () => ResolveTower(1));
        At(19.4f, () => { FaceTank(PartyRole.OffTank); WingCleave(1); });
        At(20.2f, () => { WingBuster(1); Pandora?.SetModelState(0); });
        At(20.7f, () => wingTether?.Despawn());
        At(TowerHitAt(2), () => ResolveTower(2));
        At(23.1f, () =>
        {
            Pandora?.SetRotation(MathF.PI);
            Pandora?.SetTarget(world.Party.Get(PartyRole.MainTank), follow: false);
        });
    }

    public void ScheduleTheStrikes()
    {
        At(state.StrikesCastAt, () => Pandora?.Cast(ActionId.PolarizingStrikes, animationLock: 2.1f));
        for (var round = 0; round < 4; round++)
        {
            var r = round;
            At(state.LinesAt(r) - 0.1f, () => AimLines(r));
            At(state.LinesAt(r), () => CastLines(r));
            if (r < 3) At(state.PathsCastAt(r), () => Pandora?.Cast(ActionId.PolarizingPaths, animationLock: 2.1f));
            At(state.EchoAt(r), () => Echo(r));
        }
        if (!state.Second) At(49.45f, () => objects.Talk(world, 0x29, GaiaBattleTalk));
    }

    private void At(float time, Action action, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        => world.Events.Add(state.StartsAt + time, action, file, line);

    public void Tick()
    {
        foreach (var tower in towers) tower?.Tick(world.Party);
    }

    private void ShowTower(int tower)
    {
        var slot = state.TowerSlot(tower);
        world.Map.AddEffect(MapEffect.TowerShow, slot);
        world.Map.AddEffect(MapEffect.TowerBase, (byte)(slot - MapEffect.ParadiseFirstTower + MapEffect.ParadiseFirstTowerBase));
        towers[tower] = new MapEffectTower(world.Map, slot, state.TowerPosition(tower), TowerRadius, MapEffect.TowerOccupied[..2], MapEffect.DarklitTowerEmpty);
    }

    private void FaceTank(PartyRole role)
    {
        if (world.Party.Get(role) is not { } tank || !tank.IsAlive()) return;
        Pandora?.Face(tank);
    }

    private void ResolveTower(int tower)
    {
        towers[tower] = null;
        world.Map.AddEffect(MapEffect.TowerHide, state.TowerSlot(tower));
        Pandora?.CastFromHelper(Actions.ParadiseTowerExplosion, at: new Placement(state.TowerPosition(tower), 0f).Face(Vector3.Zero));
    }

    // The buster goes to whoever the tether holds: the nearest player for dark, the farthest for light.
    private void TetherWingBait(int wing)
    {
        wingTether?.Despawn();
        wingTether = state.IsDark(wing)
            ? world.Tether(Pandora, End.ClosestPlayer(), TetherId.WingsDark)
            : world.Tether(Pandora, End.FarthestPlayer(), TetherId.WingsLight);
    }

    private void TargetWingBait()
    {
        if (wingTether?.B is { } bait) Pandora?.SetTarget(bait, follow: false);
    }

    private void WingCleave(int wing) => Pandora?.Cast(state.IsDark(wing) ? Actions.WingsCleaveDark : Actions.WingsCleaveLight);

    private void WingBuster(int wing)
    {
        if (wingTether?.B is not { } bait) return;
        Pandora?.CastFromHelper(state.IsDark(wing) ? Actions.WingsBusterDark : Actions.WingsBusterLight, bait,
            at: new Placement(Vector3.Zero, MathF.PI));
    }

    private void AimLines(int round)
    {
        if (Pandora is not { } boss) return;
        var nearest = world.Party.ActiveMembers().OrderBy(m => Vector3.DistanceSquared(m.Position, boss.Position)).Take(2).ToList();
        if (nearest.Count < 2) return;
        var right = new Vector3(MathF.Cos(boss.Rotation), 0f, -MathF.Sin(boss.Rotation));
        var (light, dark) = Vector3.Dot(nearest[0].Position - nearest[1].Position, right) > 0f
            ? (nearest[0], nearest[1])
            : (nearest[1], nearest[0]);
        lineAims[round] = (FromCenter(light), FromCenter(dark));
    }

    private static float FromCenter(SimCharacter bait) => new Placement(Vector3.Zero, 0f).Face(bait.Position).Rotation;

    private void CastLines(int round)
    {
        if (lineAims[round] is not { } aim) return;
        Pandora?.CastFromHelper(Actions.CruelPathOfLight, at: new Placement(Vector3.Zero, aim.Light));
        Pandora?.CastFromHelper(Actions.CruelPathOfDarkness, at: new Placement(Vector3.Zero, aim.Dark));
    }

    // The echo repeats each line where it went, still turned to its bait.
    private void Echo(int round)
    {
        if (lineAims[round] is not { } aim) return;
        Pandora?.CastFromHelper(Actions.CruelPathOfLightEcho, at: new Placement(Vector3.Zero, aim.Light));
        Pandora?.CastFromHelper(Actions.CruelPathOfDarknessEcho, at: new Placement(Vector3.Zero, aim.Dark));
    }
}
