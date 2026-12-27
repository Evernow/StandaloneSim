using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;
using Actions = AnoMech.Scenarios.Fru.FruActions;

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

    public void SwingAtTanks() => Pandora?.Cast(ActionId.PandoraAttack, animationLock: 0.2f);

    // The hitting helpers stand on Pandora, facing her way.
    public void AutoAttackTanks(SimParty party)
    {
        if (party.Get(PartyRole.MainTank) is { } mainTank) Pandora?.CastFromHelper(Actions.PandoraAutoAttack, mainTank);
        if (party.Get(PartyRole.OffTank) is { } offTank) Pandora?.CastFromHelper(Actions.PandoraAutoAttack, offTank);
    }
}
