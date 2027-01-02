using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios.Ucob;

public static class UcobBossChase
{
    public static void Chase(this SimEnemy boss)
    {
        if (boss.Target is { } tank) boss.Follow(tank, UcobConstants.BossRunSpeed, reach: 0f, UcobConstants.BossSetsOffPast);
    }
}
