using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Umad.P5Kefka;
using static AnoMech.Scenarios.Umad.UmadConstants;

namespace AnoMech.Scenarios.Umad.P5Celestriad;

// All 9 towers (3 each of Fire/Ice/Lightning) spawn once and stay until
// a few seconds after the last set; each of the 3 sets lights up 4 of them (2 single-element towers plus a doubled
// element's 2). Each party member is permanently debuffed with an element (two each) or left
// "free" (two more). A debuffed player's actual soak target cycles through all 3 elements across
// the 3 sets (UmadP5CelestriadState.ElementForSet), never their debuff element until the final
// set, so nobody soaks the same element twice. Free players always fill the doubled element's
// second active tower. Sets 0 and 2 (the 1st and 3rd soaks) each get a single Catastrophic
// Choice cast while their towers are lit. A set's towers go off about 0.6s after that cast
// lands, and the Choice's Quake or Tornado 0.2-0.3s after the towers.
internal sealed class UmadP5Celestriad(SimWorld world, UmadP5CelestriadState state, UmadP5KefkaObjects objects)
{
    // Aligned with state.AllTowers: active-tower selections use those indices.
    private readonly List<SimEventObject?> towers = [];

    private SimEnemy? Kefka => objects.Kefka;

    // goesOn: into the next mechanic.
    public void Schedule(bool goesOn)
    {
        At(0.93f, () => objects.Talk(world, 0x27));
        At(1.0f, () => Kefka?.Cast(ActionId.Celestriad, animationLock: 3.1f));
        At(6.1f, ApplyDebuffs);
        At(6.22f, SpawnAllTowers);
        At(9.05f, () => LightTowers(0));
        At(10.17f, () => LaunchChoice(0));
        At(15.06f, () => SpendTowers(0));
        At(15.06f, () => ResolveTowers(0));
        At(15.06f, () => LightTowers(1));
        At(15.26f, () => ResolveChoice(0));
        At(21.01f, () => SpendTowers(1));
        At(21.01f, () => LightTowers(2));
        At(21.11f, () => ResolveTowers(1));
        At(22.30f, () => LaunchChoice(2));
        At(27.10f, () => SpendTowers(2));
        At(27.10f, () => ResolveTowers(2));
        At(27.39f, () => ResolveChoice(2));
        if (!goesOn) return;
        At(30.31f, () => towers.ForEach(tower => tower?.PlayExit(EObjState.CelestriadTowerExit)));
        At(31.59f, () => towers.ForEach(tower => tower?.Despawn()));
    }

    private void At(float time, Action action, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        => world.Events.Add(state.StartsAt + time, action, file, line);

    // UNVERIFIED delay: no pull leaves a Celestriad tower unsoaked.
    public static void PunishEmptyTowers(SimWorld world, ActionResolved resolved)
    {
        Towers.ResolveTower(world, resolved, ActionId.CelestriadFireIII, UmadActions.StardustFireIII, minSoakers: 1);
        Towers.ResolveTower(world, resolved, ActionId.CelestriadBlizzardIII, UmadActions.StardustBlizzardIII, minSoakers: 1);
        Towers.ResolveTower(world, resolved, ActionId.CelestriadThunderIII, UmadActions.StardustThunderIII, minSoakers: 1);
    }

    // Silent: no cast or animation on the player when the initial debuff lands, just the status.
    private void ApplyDebuffs()
    {
        foreach (var (role, element) in state.PlayerDebuffElement)
        {
            if (element is not { } e) continue;
            world.Party.Get(role)?.AddStatus(e.VulnUpStatusId, 20f);
        }
    }

    private void LaunchChoice(int set)
    {
        if (state.AeroVariant[set] is not { } choice) return;
        Kefka?.Cast(choice.CastActionId, animationLock: 3.8f);
    }

    private void ResolveChoice(int set)
    {
        if (state.AeroVariant[set] is { } choice)
            Kefka?.CastFromHelper(choice.Resolution, at: new Placement(Vector3.Zero, MathF.PI));
    }

    private void SpawnAllTowers()
    {
        foreach (var tower in state.AllTowers)
        {
            towers.Add(world.SpawnEventObject(new EventObjectSpawnConfig
            {
                EObjId = tower.Element.TowerEObjId,
                LayoutId = EObjId.CelestriadTowerLayoutIds[tower.RingIndex],
                EventId = EObjId.PropEventId,
                TargetableStatus = 5,
                Arg2 = EObjId.CelestriadTowerArg2 + ((uint)tower.RingIndex << 16),
                Placement = new Placement(tower.Position, MathF.Atan2(-tower.Position.X, -tower.Position.Z)),
                TimelineState = EObjState.CelestriadTowerDormant,
            }));
        }
    }

    private void LightTowers(int set)
    {
        foreach (var towerIndex in state.SetActiveTowers[set])
            towers[towerIndex]?.PlayBeat(EObjState.CelestriadTowerLit, EObjState.CelestriadTowerLitMask);
    }

    private void SpendTowers(int set)
    {
        foreach (var towerIndex in state.SetActiveTowers[set])
            towers[towerIndex]?.PlayBeat(EObjState.CelestriadTowerSpent, EObjState.CelestriadTowerSpentMask);
    }

    private void ResolveTowers(int set)
    {
        foreach (var towerIndex in state.SetActiveTowers[set])
        {
            var tower = state.AllTowers[towerIndex];
            Kefka?.CastFromHelper(tower.Element.Tower, at: new Placement(tower.Position, 0f));
        }
    }
}
