using System.Linq;
using AnoMech.Core.SimObjects;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P5Pandora;

// Where Pandora turns, whom she swings at and where her wings go. She turns on the spot and never walks after anyone.
internal sealed class FruP5PandoraAggro(SimWorld world, FruP5PandoraObjects objects) : FruAggro(world, () => objects.Pandora)
{
    public override void AutoAttack()
    {
        foreach (var victim in Living().Take(2)) Boss?.CastFromHelper(Actions.PandoraAutoAttack, victim);
    }

    protected override void Mind() => Boss?.KeepFacing(Free ? Holder : null);
}
