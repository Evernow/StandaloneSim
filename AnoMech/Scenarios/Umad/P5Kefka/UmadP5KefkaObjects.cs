using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Umad.UmadConstants;

namespace AnoMech.Scenarios.Umad.P5Kefka;

public sealed class UmadP5KefkaObjects
{
    private const uint BattleTalkUpdate = 0x80000027;

    public SimEnemy? Kefka { get; set; }

    // Whom Maddening Orchestra left Surprise Holy on, until the swings they take alone are over.
    public SimCharacter? HadSurpriseHoly { get; set; }

    // The battle talk names its speaker by entity id.
    public void Talk(SimWorld world, uint line)
    {
        if (Kefka is { } boss) world.Map.DirectorUpdate(BattleTalkUpdate, line, 0x2U, BNpcNameId.Kefka, boss.EntityId);
    }
}
