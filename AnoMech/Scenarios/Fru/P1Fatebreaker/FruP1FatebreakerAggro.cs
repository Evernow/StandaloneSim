using System.Linq;
using AnoMech.Core.SimObjects;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// He walks after whoever he's on and swings at them alone.
internal sealed class FruP1FatebreakerAggro(SimWorld world, FruP1FatebreakerObjects objects) : FruAggro(world, () => objects.Fatebreaker)
{
    public const float WalkSpeed = 9f;
    private const float Reach = 2f;

    private bool onlyTurns;

    public override void AutoAttack()
    {
        if (Living().FirstOrDefault() is { } victim) Boss?.Cast(Actions.FatebreakerAutoAttack, victim);
    }

    // Turns with whoever he's on from where he stands, even through his own cast.
    public void OnlyTurn()
    {
        HoldStill();
        onlyTurns = true;
    }

    public override void Tick()
    {
        base.Tick();
        if (onlyTurns && Holder.IsAlive()) Boss?.Face(Holder);
    }

    protected override void Mind()
    {
        onlyTurns = false;
        Boss?.Follow(Free ? Holder : null, WalkSpeed, Reach);
    }
}
