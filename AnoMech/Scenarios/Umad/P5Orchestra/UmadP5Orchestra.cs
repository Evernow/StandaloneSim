using System;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Umad.P5Kefka;
using static AnoMech.Scenarios.Umad.UmadConstants;

namespace AnoMech.Scenarios.Umad.P5Orchestra;

// Three hits on everybody: a Flare on each tank and a Holy on three others, then one Flare the tanks
// share and a Holy on the three nearest to Kefka, then the two marks he left on the top two in aggro.
internal sealed class UmadP5Orchestra(SimWorld world, UmadP5OrchestraState state, UmadP5KefkaObjects objects, BossAggro aggro)
{
    public const float CastAt = 1.51f;
    public const float FirstHitAt = 7.38f;
    public const float MarksAt = 8.01f;
    public const float SecondHitAt = 10.55f;
    public const float MarksGoOffAt = 14.11f;
    private const float PoseAt = 9.66f;
    private const float MarkSeconds = 6f;
    private const int SecondHolies = 3;

    private SimEnemy? Kefka => objects.Kefka;

    public void Schedule()
    {
        At(CastAt, () => Kefka?.Cast(ActionId.MaddeningOrchestra, animationLock: 3.1f));
        At(FirstHitAt, FirstHit);
        At(MarksAt, MarkTheTopTwo);
        At(PoseAt, () => Kefka?.Cast(ActionId.MaddeningOrchestraPose, animationLock: 3.1f));
        At(SecondHitAt, SecondHit);
    }

    private void At(float time, Action action, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        => world.Events.Add(state.StartsAt + time, action, file, line);

    private void FirstHit()
    {
        foreach (var (role, tank) in world.Party.FilledSlots())
            if (role.IsTank() && tank.IsAlive()) Hit(UmadActions.Flare, tank);
        foreach (var target in state.HolyOrder.Select(role => world.Party.Get(role)).OfType<SimCharacter>().Where(m => m.IsAlive()).Take(UmadP5OrchestraState.FirstHolies))
            Hit(UmadActions.Holy, target);
    }

    private void MarkTheTopTwo()
    {
        var top = aggro.Top(2);
        if (top.Count > 0) top[0].AddStatus(StatusId.SurpriseFlare, MarkSeconds);
        if (top.Count > 1) top[1].AddStatus(StatusId.SurpriseHoly, MarkSeconds);
        objects.HadSurpriseHoly = top.ElementAtOrDefault(1);
        world.Events.Add(MarksGoOffAt - MarksAt, () =>
        {
            if (top.Count > 0 && top[0].IsAlive()) Hit(UmadActions.FlareDiffusion, top[0]);
            if (top.Count > 1 && top[1].IsAlive()) Hit(UmadActions.ChaoticHoly, top[1]);
        });
    }

    private void SecondHit()
    {
        var nearest = world.Party.ActiveMembers().Where(m => m.IsAlive()).OrderBy(m => m.Position.LengthSquared()).Take(SecondHolies).ToList();
        if (aggro.Top(1) is [var first]) Hit(UmadActions.ChaoticFlare, first);
        foreach (var target in nearest) Hit(UmadActions.Holy, target);
    }

    private void Hit(EnemyAction action, SimCharacter target)
        => Kefka?.CastFromHelper(action, target, at: new Placement(Vector3.Zero, MathF.PI));
}
