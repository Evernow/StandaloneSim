using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Scenarios.Fru.P5Pandora;

public sealed class FruP5PandoraObjects
{
    private const uint BattleTalkUpdate = 0x80000027;
    private const uint NoActor = 0xE0000000;

    public SimEnemy? Pandora { get; set; }

    // One of the phase's lines, said by whoever `speaker` names or by Pandora herself.
    public void Talk(SimWorld world, uint line, uint? speaker = null)
    {
        if (speaker is { } name) world.Map.DirectorUpdate(BattleTalkUpdate, line, 0x2U, name, NoActor);
        else if (Pandora is { } boss) world.Map.DirectorUpdate(BattleTalkUpdate, line, 0x2U, BNpcNameId.Pandora, boss.EntityId);
    }

    public void Swing() => Pandora?.Cast(ActionId.PandoraAttack, animationLock: 0.2f);
}
