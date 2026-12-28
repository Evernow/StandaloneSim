using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.SimObjects.Pets;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Core.UserActions.Jobs;

// Machinist's gauge timers — what a ResourceGauge can't hold — written as retail writes them.
// Hypercharge sets the Overheat bit and its 10s timer; the bit goes with the last Overheated stack, the
// timer runs on. As the robot comes out it takes the whole Battery Gauge into LastSummonBatteryPower and
// starts its bit and timer (Rook 9s, Queen 12s); the bit goes when the robot has
// done its last attack, and the timer runs on whatever an Overdrive does. The robot itself is a real pet (PartyPets), whose row in the client's own PetInfo
// opens the client's own gate for Overdrive.
// Wildfire counts the machinist's own weaponskills as they land on its enemy, up to six, and pays them
// out when it ends or by Detonator. Moving ends Flamethrower. Heat, Battery and the statuses otherwise come from the JobActions data table.
internal sealed unsafe class MachinistStateHandler : IUserActionHandler
{
    private const uint Hypercharge = 17209, RookAutoturret = 2864, AutomatonQueen = 16501;
    private const uint Wildfire = 2878, Detonator = 16766;
    private const ushort Overheated = 2688, EnemyWildfire = 861, OwnWildfire = 1946, Flamethrower = 1205;
    private const byte OverheatBit = 1, RobotBit = 2;
    private const float OverheatSeconds = 10f, RookSeconds = 9f, QueenSeconds = 12f;

    // From the press: when the robot takes the Battery Gauge, and how long its bit stays.
    private const float RookDue = 0.65f, QueenDue = 0.45f, RookOut = 10.7f, QueenOut = 20.5f, QueenOutWithoutCollider = 15.5f;
    private const int QueenLevel = 80, CrownedColliderLevel = 86;

    private float overheatLeft, robotDue, robotLeft, robotOut;
    private bool queen, robotSeen;

    public void OnScenarioStart()
    {
        overheatLeft = robotDue = robotLeft = robotOut = 0f;
        fire = null;
        hits.Clear();
    }

    public void OnRotationStart()
    {
        if (PlayerJob.Current != JobId.Machinist) return;
        var g = JobGaugeEdit.Snapshot().Machinist;
        overheatLeft = g.OverheatTimeRemaining / 1000f;
        robotLeft = g.SummonTimeRemaining / 1000f;
        if (robotLeft <= 0f) return;
        queen = Natives.PlayerActionState.Level >= QueenLevel;
        robotSeen = false;
        robotOut = robotLeft + (!queen ? RookOut - RookDue - RookSeconds
            : (Natives.PlayerActionState.Level >= CrownedColliderLevel ? QueenOut : QueenOutWithoutCollider) - QueenDue - QueenSeconds);
    }

    public void OnAction(ActionType actionType, uint actionId)
    {
        if (actionType != ActionType.Action || PlayerJob.Current != JobId.Machinist || Plugin.Game is not { Player: { } player } game) return;
        if (actionId == Detonator) game.World.PressEvents.Add(DetonateDelay, () => GoOff(player));
        else if (actionId == Wildfire) Ignite(game, player);
        else CountForWildfire(actionId);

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
                queen = actionId == AutomatonQueen;
                robotDue = queen ? QueenDue : RookDue;
                robotOut = !queen ? RookOut : Natives.PlayerActionState.Level >= CrownedColliderLevel ? QueenOut : QueenOutWithoutCollider;
                robotSeen = false;
                break;
        }
    }

    public void OnTick(float deltaSeconds)
    {
        if (PlayerJob.Current != JobId.Machinist || Plugin.Game?.Player is not { } player) return;
        hits.Tick(deltaSeconds);
        JobActions.EndPelotonInCombat();
        if (player.HasStatus(Flamethrower) && Natives.PlayerInput.MovementInputActive) player.RemoveStatus(Flamethrower);

        var peek = JobGaugeEdit.Peek();
        if (peek == null || overheatLeft <= 0f && robotDue <= 0f && robotLeft <= 0f && (peek->Machinist.TimerActive & (OverheatBit | RobotBit)) == 0) return;
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge == null) return;
        var g = &edit.Gauge->Machinist;
        overheatLeft = MathF.Max(overheatLeft - deltaSeconds, 0f);
        g->OverheatTimeRemaining = (short)(overheatLeft * 1000f);
        if (overheatLeft <= 0f || !player.HasStatus(Overheated)) g->TimerActive &= unchecked((byte)~OverheatBit);

        robotOut -= deltaSeconds;
        if (robotDue > 0f && (robotDue -= deltaSeconds) <= 0f)
        {
            robotLeft = queen ? QueenSeconds : RookSeconds;
            g->LastSummonBatteryPower = g->Battery;
            g->Battery = 0;
            g->TimerActive |= RobotBit;
        }
        else robotLeft = MathF.Max(robotLeft - deltaSeconds, 0f);
        g->SummonTimeRemaining = (short)(robotLeft * 1000f);
        var there = Natives.PlayerActionState.PetRow == PetIdentities.Of(queen ? PetKind.Queen : PetKind.Rook).Row;
        robotSeen |= there;
        if (robotDue <= 0f && (robotOut <= 0f || robotSeen && !there)) g->TimerActive &= unchecked((byte)~RobotBit);
    }

    // The Wildfire burning now: its enemy, and what buffs made of it as it went on.
    private sealed record Fire(SimEnemy Enemy, SimStatus Status, double Multiplier);

    private Fire? fire;
    private readonly LandingHits hits = new();
    private static readonly Random rng = new();

    private const int MostHits = 6, PotencyPerHit = 240, PotencyPerHitBelow78 = 100;
    private const float DetonateDelay = 0.6f;
    // Seconds from the press to the hit; one that lands after the fire has ended doesn't count.
    private const float UsualLanding = 0.8f;
    private static readonly Dictionary<uint, float> LandsAfter = new()
    {
        [2872] = 0.62f, [2870] = 0.74f, [36978] = 0.84f, [36982] = 1.02f, [25788] = 1.08f, [36981] = 1.09f, [16497] = 1.11f, [16498] = 1.12f, [16500] = 1.17f,
    };

    private void Ignite(Game.Game game, SimPlayer player)
    {
        if (ActionResult.Collecting is not { } press) return;
        if (game.World.Children.OfType<SimEnemy>().FirstOrDefault(press.Struck) is not { } enemy || enemy.FindStatus(EnemyWildfire) is not { } status) return;
        enemy.ChangeStatusParam(status, 0);
        fire = new Fire(enemy, status, press.MultiplierOn(enemy));
        status.RanOut = () => GoOff(player);
    }

    // A Wildfire already on the enemy as the run starts.
    public void BurnOn(SimEnemy enemy, SimStatus status)
    {
        if (status.StatusId != EnemyWildfire || Plugin.Game?.Player is not { } player) return;
        fire = new Fire(enemy, status, 1.0);
        status.RanOut = () => GoOff(player);
    }

    private void CountForWildfire(uint actionId)
    {
        if (fire is not { } burning || Natives.Data.Action(actionId)?.ActionCategory != Weaponskill || ActionResult.Collecting?.Struck(burning.Enemy) != true) return;
        hits.Add(LandsAfter.GetValueOrDefault(actionId, UsualLanding), () =>
        {
            if (ReferenceEquals(fire, burning)) burning.Enemy.ChangeStatusParam(burning.Status, (ushort)Math.Min(burning.Status.StatusParam + 1, MostHits));
        });
    }

    private const uint Weaponskill = 3;

    // It never crits: a number of its own on the enemy, as a tick shows.
    private void GoOff(SimPlayer player)
    {
        if (fire is not { } burnt) return;
        fire = null;
        int struck = burnt.Status.StatusParam, level = Natives.PlayerActionState.Level;
        burnt.Status.Despawn();
        player.RemoveStatus(OwnWildfire);
        if (struck == 0 || burnt.Enemy.Proxy is not { Exists: true } proxy) return;
        var stats = DamageModel.StatsOf(player, (byte)JobId.Machinist, level);
        var potency = struck * (level >= 78 ? PotencyPerHit : PotencyPerHitBelow78);
        var hit = DamageModel.Roll(DamageModel.Base(stats, (byte)JobId.Machinist, level, potency, DamageModel.Kind.Direct), stats, level, 0f, 0f, false, false,
            burnt.Multiplier, rng);
        ActorControl.StatusDamage(Natives.PlayerActionState.Direct(proxy), EnemyWildfire, hit.Amount, player.EntityId);
    }
}
