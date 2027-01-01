using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.Game.Ai;

// Drives slot-ordered party movement from a scenario's position functions.
// Owns jitter, run speed, and event scheduling. Position functions return an
// AiMove whose entries are scenario-local XZ coords — same space MoveTo
// consumes, so AiManager forwards them as-is. Eye-spawn flip and slot
// reordering are handled inside the AiMove before it reaches here.
public sealed class AiManager
{
    // Measured in-game.
    public const float RunSpeed = 6.5f;
    public const float SprintSpeed = 8.3f;
    private const float DefaultJitter = 0.3f;
    // Move's deadline math leaves zero margin, and a move needing speed within a hair of RunSpeed
    // arrives short. Only ever makes arrival earlier.
    private const float MoveDeadlineSafetyMargin = 0.25f;

    private readonly SimWorld world;

    public AiManager(SimWorld world)
    {
        this.world = world;
    }

    /// <summary>Schedule bots movement</summary> 
    /// <param name="arrivalTime">If not empty, this is expected arrival time for bots. They will sprint if there is not enough time to walk, and they will leave as late as possible otherwise</param>
    /// <param name="sprint">Ignored if arrivalTime is set. Sprint towards target instead of walking</param>
    /// <param name="facing">Rotation the bots turn to on arrival</param>
    public void Move(float time, Func<IAiMove> positions, float jitter = DefaultJitter, float? arrivalTime = null, bool sprint = false,
        float? facing = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        world.Events.Add(time, () => Make(time, positions(), jitter, arrivalTime, sprint, facing, file, line), file, line);
    }

    // A Move reacting to a change the server makes, made once this client shows it (`shown`). Where
    // this client's own sim makes the change (a host, single player) it has by `time`; a multiplayer
    // peer is shown it about a round trip later, and waits for it up to `maxWait`.
    public void MoveOnceShown(float time, Func<bool> shown, Func<IAiMove> positions, float jitter = DefaultJitter,
        float? arrivalTime = null, bool sprint = false, float? facing = null, float maxWait = DefaultShowWait,
        [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        void Try(float waited)
        {
            if (waited < maxWait && !Natives.BattleCharas.SpawnsOwnNpcs && !shown())
            {
                world.Events.Add(ShowPoll, () => Try(waited + ShowPoll), file, line);
                return;
            }
            Make(time, positions(), jitter, arrivalTime - waited, sprint, facing, file, line);
        }
        world.Events.Add(time, () => Try(0f), file, line);
    }

    private const float DefaultShowWait = 1f;
    private const float ShowPoll = 0.05f;

    private void Make(float time, IAiMove move, float jitter, float? arrivalTime, bool sprint, float? facing, string file, int line)
    {
        for (int i = 0; i < 8; i++)
        {
            if (move[i] is not { } local) continue;
            var member = world.Party.Get(i);
            if (member == null || !member.IsAlive()) continue;
            var target = Jitter(new Vector3(local.X, 0f, local.Y), jitter);
            var partyMember = member as ISimPartyMember;
            var role = partyMember?.Role.ToString() ?? $"slot{i}";
            var from = world.Party.StratPosition(member);
            var dist = Vector2.Distance(new Vector2(from.X, from.Z), new Vector2(target.X, target.Z));
            var (sprinting, delay) = arrivalTime is { } arrival
                ? PlanArrival(dist, arrival - time - MoveDeadlineSafetyMargin)
                : (sprint, 0f);
            var speed = sprinting ? SprintSpeed : RunSpeed;

            if (sprinting) partyMember?.UseAction(JobActions.Sprint);
            // `for`: the spot before the jitter, which each client rolls on its own stream.
            AnoMech.Core.DiagnosticLog.Info($"[AiManager] Move@{time:F1}: {role} ({member.Position.X:F1},{member.Position.Z:F1}) -> ({target.X:F1},{target.Z:F1}) for ({local.X:F2},{local.Y:F2}) {dist:F1}y{(sprinting ? " sprinting" : "")}{(delay > 0f ? $", leaving in {delay:F2}s" : "")}.");
            if (delay > 0f) world.Events.Add(delay, () => member.MoveTo(target, speed, facing), file, line);
            else member.MoveTo(target, speed, facing);
        }
    }

    // Walk, leaving as late as still arrives in time; sprint now if walking can't make it.
    private static (bool Sprint, float Delay) PlanArrival(float dist, float available)
    {
        var slack = available - dist / RunSpeed;
        return slack >= 0f ? (false, slack) : (true, 0f);
    }

    // `target` is read when the press happens and a null one skips it; no `target` presses on
    // themselves.
    public void UseAction(float time, PartyRole role, uint actionId, Func<SimCharacter?>? target = null,
        [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        => UseAction(time, role, _ => actionId, target, file, line);

    // The action picked from the member's job, e.g. Arm's Length or Surecast.
    public void UseAction(float time, PartyRole role, Func<byte, uint> actionForJob, Func<SimCharacter?>? target = null,
        [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        => world.Events.Add(time, () => Press(role, actionForJob, target), file, line);

    // A UseAction reacting to a change the server makes, pressed once this client shows it, as
    // MoveOnceShown waits.
    public void UseActionOnceShown(float time, PartyRole role, uint actionId, Func<bool> shown, Func<SimCharacter?>? target = null,
        float maxWait = DefaultShowWait, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        void Try(float waited)
        {
            if (waited < maxWait && !Natives.BattleCharas.SpawnsOwnNpcs && !shown())
            {
                world.Events.Add(ShowPoll, () => Try(waited + ShowPoll), file, line);
                return;
            }
            Press(role, _ => actionId, target);
        }
        world.Events.Add(time, () => Try(0f), file, line);
    }

    private void Press(PartyRole role, Func<byte, uint> actionForJob, Func<SimCharacter?>? target)
    {
        if (world.Party.Get(role) is not ISimPartyMember member || member is SimPlayer && DebugBotControl.WalksOnly) return;
        var at = target?.Invoke();
        if (target is not null && at is null) return;
        Press(member, actionForJob(member.ClassJob), at);
    }

    private static void Press(ISimPartyMember member, uint actionId, SimCharacter? target = null)
    {
        (member as SimCharacter)?.StratPath?.Press(actionId);
        member.UseAction(actionId, target);
    }

    // Arm's Length or Surecast, whichever each one's job has. No roles = the whole party.
    public void Kbi(float time, IReadOnlyCollection<PartyRole>? roles = null, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        world.Events.Add(time, () =>
        {
            foreach (var role in roles ?? Enum.GetValues<PartyRole>())
                if (world.Party.Get(role) is ISimPartyMember member)
                    Press(member, Natives.Data.CanUse(member.ClassJob, JobActions.ArmsLength) ? JobActions.ArmsLength : JobActions.Surecast);
        }, file, line);
    }

    // A human in the seat provokes for themselves. The enemy is looked up when it fires: adds
    // spawn mid-run.
    public void Provoke(float time, PartyRole role, Func<SimEnemy?> enemy, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        world.Events.Add(time, () =>
        {
            if (world.Party.Get(role) is ISimPartyMember member && enemy() is { } target)
                member.UseAction(JobActions.Provoke, target);
        }, file, line);
    }

    public void Automarker(float time, Func<Dictionary<PartyRole, Sign>> mapping, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        world.Events.Add(time, () =>
        {
            world.Party.ClearMarks();
            var marks = mapping();
            AnoMech.Core.DiagnosticLog.Info($"[AiManager] Automarker@{time:F1}: [{string.Join(", ", marks.Select(kv => $"{kv.Key}={kv.Value}"))}].");
            foreach (var (role, sign) in marks)
                if (world.Party.Get(role) is { } member && member.IsAlive())
                    world.Party.Mark(sign, member);
        }, file, line);
    }

    private Vector3 Jitter(Vector3 target, float radius)
    {
        var rng = world.Stream("ai-jitter");
        var theta = rng.NextDouble() * 2.0 * Math.PI;
        var r = radius * MathF.Sqrt((float)rng.NextDouble());
        return new Vector3(
            target.X + r * MathF.Cos((float)theta),
            target.Y,
            target.Z + r * MathF.Sin((float)theta));
    }
}
