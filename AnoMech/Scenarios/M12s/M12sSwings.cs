using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Core.EnemyActions.EnemyActionEffects;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

// The bosses' auto-attacks: each of Lindwurm's heads has its own target, Lindwurm II goes for whoever has it.
internal static class M12sSwings
{
    private static readonly float[] First =
    [
        -7.12f, -4.09f, -1.07f, 6.99f, 10.02f, 13.05f, 45.46f, 48.49f, 100.28f, 103.31f, 106.34f, 112.4f, 115.43f, 118.46f, 121.49f,
        172.44f, 188.71f, 191.74f, 233.53f, 236.56f, 320.56f, 323.6f, 413.41f, 416.47f,
    ];

    private static readonly float[] Second =
    [
        -7.13f, -4.1f, -1.07f, 7f, 10.03f, 13.06f, 19.12f, 22.14f, 25.18f, 28.21f, 36.27f, 39.3f, 42.33f, 45.36f, 48.39f, 51.42f, 69.61f, 72.64f, 75.64f,
        81.71f, 84.74f, 87.78f, 90.81f, 96.87f, 99.9f, 102.93f, 105.97f, 109f, 117.75f, 120.78f, 123.82f, 131.88f, 134.91f,
        151.97f, 155f, 158.02f, 161.06f, 164.09f, 167.12f, 170.15f, 182.55f, 185.58f, 188.61f, 196.58f, 199.61f, 202.65f, 208.7f, 211.73f, 219.79f, 227.87f,
        245.89f, 248.92f, 251.95f, 260.02f, 266.07f, 269.1f, 272.14f, 275.17f, 282.22f, 288.29f, 291.32f, 294.36f, 301.41f, 307.48f, 310.51f, 313.54f, 316.57f, 319.6f,
        326.65f, 334.72f, 340.77f, 346.84f, 353.88f, 356.91f, 359.94f, 362.97f, 366f, 369.03f, 372.05f, 375.06f, 378.1f, 385.14f,
        388.18f, 391.16f, 394.19f, 397.26f, 400.28f, 403.31f, 409.37f, 412.39f, 415.42f, 422.48f, 428.54f, 435.58f, 438.6f, 445.65f, 448.68f, 451.7f, 454.72f, 462.77f,
        470.82f, 473.85f, 476.87f, 479.89f, 482.92f, 490.99f, 493.95f, 496.98f, 505.04f, 508.07f, 511.09f, 514.12f, 522.14f, 525.07f, 528.1f, 531.13f,
    ];

    // A part's bots set out before the one before it is over. Until then he still swings where only that one is played.
    private static float LastOfTheOneBefore(M12sPart part) => part switch
    {
        M12sPart.Act2 => 100.28f,
        M12sPart.Act3 => 191.74f,
        M12sPart.Replication2 => 69.61f,
        M12sPart.MutatingCells => 170.15f,
        M12sPart.IdyllicTowers => 378.1f,
        _ => float.MinValue,
    };

    private static readonly EnemyAction LindwurmSwings = Swing(ActionId.LindwurmAutoAttack, lands: 0.49f), LindwurmSwingsAgain = Again(LindwurmSwings, "that head");
    private static readonly EnemyAction LindwurmIISwings = Swing(ActionId.LindwurmIIAutoAttack, lands: 0.76f), LindwurmIISwingsAgain = Again(LindwurmIISwings, "the boss");

    // Anyone lives through one, but only a tank through another before they're healed.
    private const float HealedIn = 6.5f;

    private static EnemyAction Swing(uint actionId, float lands) => new(actionId)
    {
        Cast = new() { AnimationLock = 0.1f, FaceTarget = false, LeavesEarlierLock = true },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = lands },
    };

    private static EnemyAction Again(EnemyAction swing, string whose) => swing with
    {
        Effects = [Damage(Severity.Lethal)],
        DeathExplanation = $"hit by two auto-attacks in a row, because no tank had {whose}",
    };

    public static void Schedule(M12sScript script)
    {
        var secondPhase = script.State.IsInTheSecondPhase;
        var before = new Dictionary<SimEnemy, (SimCharacter Victim, float At)>();
        foreach (var time in secondPhase ? Second : First) script.At(PartOf(time), time, secondPhase ? Alone : BothHeads);

        M12sPart PartOf(float time)
        {
            var part = M12sTimes.At(secondPhase, time);
            return time <= LastOfTheOneBefore(part) && script.State.Plays(part - 1) ? part - 1 : part;
        }

        void Alone()
        {
            if (script.Aggro.Top(1) is [var holder, ..] && script.Boss is { } boss) Hit(boss, holder, LindwurmIISwings, LindwurmIISwingsAgain);
        }

        void BothHeads()
        {
            foreach (var (head, victim) in script.Objects.Heads.Zip(script.Aggro.Top(2))) Hit(head, victim, LindwurmSwings, LindwurmSwingsAgain);
        }

        void Hit(SimEnemy attacker, SimCharacter victim, EnemyAction swing, EnemyAction again)
        {
            var now = script.World.Events.Elapsed;
            var isAgain = before.TryGetValue(attacker, out var last) && last.Victim == victim && now - last.At < HealedIn;
            before[attacker] = (victim, now);
            attacker.Cast(isAgain && !DamageCheck.IsTank(victim) && HasLostATank(script) ? again : swing, victim);
        }
    }

    // A party that came with one tank or none can't do better.
    private static bool HasLostATank(M12sScript script)
        => new[] { PartyRole.MainTank, PartyRole.OffTank }.Any(role => script.World.Party.Get(role) is { } tank && !tank.IsAlive());
}
