using System.Linq;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Core.UserActions.Jobs;

// Machinist's gauge timers — what a ResourceGauge can't hold — written as retail writes them.
// Hypercharge sets the Overheat bit and its 10s timer, counted down here and cleared when the timer
// runs out or the Overheated stacks are spent. A summon spends the whole Battery Gauge into
// LastSummonBatteryPower and starts the robot's bit and timer (Rook 9s, Queen 12s), cleared when it runs
// out or Overdrive sends the robot off. The robot itself is a real pet (PartyPets), whose row in the
// client's own PetInfo opens the client's own gate for Overdrive.
// Detonator ends Wildfire on the enemy, and moving ends
// Flamethrower. Heat, Battery and the statuses otherwise come from the JobActions data table.
internal sealed unsafe class MachinistStateHandler : IUserActionHandler
{
    private const uint Hypercharge = 17209, RookAutoturret = 2864, AutomatonQueen = 16501;
    private const uint RookOverdrive = 7415, QueenOverdrive = 16502, Detonator = 16766;
    private const ushort Overheated = 2688, EnemyWildfire = 861, Flamethrower = 1205;
    private const byte OverheatBit = 1, RobotBit = 2;
    private const float OverheatSeconds = 10f, RookSeconds = 9f, QueenSeconds = 12f;

    private float overheatLeft, robotLeft;

    public void OnScenarioStart() => overheatLeft = robotLeft = 0f;

    public void OnAction(ActionType actionType, uint actionId)
    {
        if (actionType != ActionType.Action || PlayerJob.Current != JobId.Machinist) return;
        if (actionId == Detonator) EndWildfire();

        using var edit = JobGaugeEdit.Begin();
        var jgm = edit.Gauge;
        if (jgm == null) return;
        var g = &jgm->Machinist;
        switch (actionId)
        {
            case Hypercharge:
                overheatLeft = OverheatSeconds;
                g->TimerActive |= OverheatBit;
                g->OverheatTimeRemaining = (short)(OverheatSeconds * 1000f);
                break;
            case RookAutoturret or AutomatonQueen:
                robotLeft = actionId == AutomatonQueen ? QueenSeconds : RookSeconds;
                g->LastSummonBatteryPower = g->Battery;
                g->Battery = 0;
                g->TimerActive |= RobotBit;
                g->SummonTimeRemaining = (short)(robotLeft * 1000f);
                break;
            case RookOverdrive or QueenOverdrive: EndRobot(g); break;
        }
    }

    public void OnTick(float deltaSeconds)
    {
        if (PlayerJob.Current != JobId.Machinist || Plugin.Game?.Player is not { } player) return;
        JobActions.EndPelotonInCombat();
        if (player.HasStatus(Flamethrower) && Natives.PlayerInput.MovementInputActive) player.RemoveStatus(Flamethrower);

        var peek = JobGaugeEdit.Peek();
        if (peek == null || (peek->Machinist.TimerActive & (OverheatBit | RobotBit)) == 0) return;
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge == null) return;
        var g = &edit.Gauge->Machinist;
        if ((g->TimerActive & OverheatBit) != 0)
        {
            overheatLeft -= deltaSeconds;
            // UNVERIFIED: that spending the fifth stack early ends the gauge's Overheat too.
            if (overheatLeft <= 0f || !player.HasStatus(Overheated))
            {
                overheatLeft = 0f;
                g->TimerActive &= unchecked((byte)~OverheatBit);
                g->OverheatTimeRemaining = 0;
            }
            else g->OverheatTimeRemaining = (short)(overheatLeft * 1000f);
        }
        if ((g->TimerActive & RobotBit) != 0)
        {
            robotLeft -= deltaSeconds;
            if (robotLeft <= 0f) EndRobot(g);
            else g->SummonTimeRemaining = (short)(robotLeft * 1000f);
        }
    }

    private void EndRobot(MachinistGauge* g)
    {
        robotLeft = 0f;
        g->TimerActive &= unchecked((byte)~RobotBit);
        g->SummonTimeRemaining = 0;
    }

    private static void EndWildfire()
    {
        if (Plugin.Game is not { } game) return;
        foreach (var enemy in game.World.Children.OfType<SimEnemy>())
            if (enemy.HasStatus(EnemyWildfire)) enemy.RemoveStatus(EnemyWildfire);
    }
}
