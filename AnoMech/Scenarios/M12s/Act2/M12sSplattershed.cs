using AnoMech.Core.EnemyActions;
using AnoMech.Core.SimObjects;
using static AnoMech.Core.EnemyActions.EnemyActionEffects;
using static AnoMech.Scenarios.M12s.M12sActions;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

// Lindwurm's other raidwide, after Constrictor and after Curtain Call. His arms come up behind it; after Act 2 they
// go again with nothing done.
internal static class M12sSplattershed
{
    private const byte Rears = 7, ArmsRise = 0xF0;

    private static readonly EnemyAction AfterAct2 = Shows(ActionId.SplattershedAct2, 4.1f);
    private static readonly EnemyAction AfterCurtainCall = Shows(ActionId.SplattershedCurtainCall, 4.1f);
    private static readonly EnemyAction ArmsAfterAct2 = Shows(ActionId.ArmsSnakesWestFirst, 9.1f);
    private static readonly EnemyAction ArmsAfterCurtainCall = Shows(ActionId.ArmsFistsWestFirst, 9.1f);

    private static readonly EnemyAction Hits = new(ActionId.SplattershedHits)
    {
        Cast = new() { AnimationLock = 0.6f },
        Effects = [Damage(VulnerableTo(StatusId.MagicVulnerabilityUp))],
        Timing = new() { ImpactDelay = 0.31f },
    };

    // at: when its bar begins.
    public static void Schedule(M12sScript script, float at, bool afterCurtainCall)
    {
        script.BossCastsAt(at, afterCurtainCall ? AfterCurtainCall : AfterAct2);
        script.At(at + 5.46f, () =>
        {
            if (script.Boss is { } boss) script.Helper(Hits, boss.Placement());
        });
        script.At(at + 5.47f, () => script.Boss?.ActorControl.SetModelState(Rears));
        script.At(at + 7.04f, () => script.Boss?.ActorControl.SetModeAttributeFlags(ArmsRise));
        script.BossCastsAt(at + 7.13f, afterCurtainCall ? ArmsAfterCurtainCall : ArmsAfterAct2);
        script.At(at + 9.03f, () => script.Boss?.ActorControl.SetModelState(0));
        var (goesOnIn, sunk) = afterCurtainCall ? (M12sPart.SecondMortalSlayer, (byte)0xFC) : (M12sPart.Act3, (byte)0xF3);
        script.At(at + 16.17f, Sink);
        if (script.State.Part == goesOnIn) script.At(goesOnIn, at + 16.17f, Sink);

        void Sink() => script.Boss?.ActorControl.SetModeAttributeFlags(sunk);
    }
}
