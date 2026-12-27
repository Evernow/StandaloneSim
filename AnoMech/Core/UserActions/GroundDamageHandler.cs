using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.UserActions;

// The damage of a patch of ground the player laid: to whoever stands in it as it appears, then with every
// beat of the server's own 3 s clock (Flamethrower: every second). Each is a number of its own under the
// status's name, apart from the DoTs' sum, and counts the player's buffs at the press.
internal sealed class GroundDamageHandler : IUserActionHandler
{
    // First: from the press to the first number. Seconds: how long after it the last may come.
    private sealed record Ground(ushort StatusId, int Potency, float Seconds, float First, float Every = PeriodicTicks.TickSeconds, bool OnTarget = false, bool Cone = false);

    private const float Radius = 5f;

    private static readonly Dictionary<uint, Ground> Grounds = new()
    {
        [3639] = new(749, 50, 15f, 0.76f),                      // Salted Earth
        [2270] = new(501, 80, 18f, 1.29f),                      // Doton
        [18880] = new(501, 80, 18f, 1.29f),                     // Doton (Ten Chi Jin)
        [25837] = new(2706, 30, 15f, 1.02f, OnTarget: true),    // Slipstream
        [7418] = new(1205, 120, 10f, 0.9f, Every: 1f, Cone: true),   // Flamethrower
    };

    private sealed record Laid(Ground Ground, uint ActionId, ulong TargetId, Placement Centre, float CritRate, float DirectHitRate, double Multiplier, float Due, float Until, bool Begun);

    private readonly List<Laid> patches = [];
    private readonly Random rng = new();
    private float now;

    public void OnScenarioStart()
    {
        patches.Clear();
        now = 0f;
    }

    public void OnSessionEnd() => patches.Clear();

    public void OnAction(ActionType actionType, uint actionId, ulong targetId)
    {
        if (actionType != ActionType.Action || !Grounds.TryGetValue(actionId, out var ground) || Plugin.Game is not { Player: { } player } game) return;
        if (ActionResult.Collecting is not { } press) return;
        var centre = player.Placement();
        if (ground.OnTarget)
        {
            if (game.World.Children.OfType<SimEnemy>().FirstOrDefault(e => (ulong)e.GameObjectId == targetId) is not { } target || !Hit.Landed) return;
            centre = target.Placement();
        }
        patches.RemoveAll(p => p.Ground.StatusId == ground.StatusId);
        var (crit, direct, multiplier) = press.AtPress;
        patches.Add(new Laid(ground, actionId, targetId, centre, crit, direct, multiplier, now + ground.First, now + ground.First + ground.Seconds, Begun: false));
    }

    public void OnTick(float deltaSeconds)
    {
        now += deltaSeconds;
        if (patches.Count == 0 || Plugin.Game?.Player is not { } player) return;
        for (var i = patches.Count - 1; i >= 0; i--)
        {
            var patch = patches[i];
            // It goes with its status: run out, ended by hand or by death.
            if (now > patch.Until || player.Dead || (patch.Begun || !patch.Ground.OnTarget) && !player.HasStatus(patch.Ground.StatusId)) patches.RemoveAt(i);
            else if (now >= patch.Due)
            {
                if (!patch.Begun && patch.Ground.OnTarget) player.AddStatus(patch.Ground.StatusId, patch.Ground.Seconds).ShownAsFrom(player);
                Strike(player, patch);
                var next = patch.Ground.Every < PeriodicTicks.TickSeconds ? patch.Due + patch.Ground.Every : NextBeat(patch.Due);
                patches[i] = patch with { Due = next, Begun = true };
            }
        }
    }

    private static float NextBeat(float after) => (MathF.Floor(after / PeriodicTicks.TickSeconds) + 1f) * PeriodicTicks.TickSeconds;

    private void Strike(SimPlayer player, Laid patch)
    {
        int level = Natives.PlayerActionState.Level;
        var job = (byte)PlayerJob.Current;
        var stats = DamageModel.StatsOf(player, job, level);
        var potency = DamageModel.Base(stats, job, level, patch.Ground.Potency, DamageModel.Kind.Direct);
        foreach (var enemy in Under(player, patch))
        {
            if (Immunity.Holds(enemy) || enemy.Proxy is not { Exists: true } proxy) continue;
            var hit = DamageModel.Roll(potency, stats, level, 0f, patch.DirectHitRate, rng.NextSingle() < patch.CritRate, false,
                patch.Multiplier * ActionResult.TakenMultiplier(enemy, player, level), rng);
            ActorControl.StatusDamage(Natives.PlayerActionState.Direct(proxy), patch.Ground.StatusId, hit.Amount, player.EntityId);
        }
    }

    private static IEnumerable<SimEnemy> Under(SimPlayer player, Laid patch)
    {
        if (patch.Ground.Cone) return ActionTargets.Hostile(player, patch.ActionId, patch.TargetId);
        return (Plugin.Game?.World.Children.OfType<SimEnemy>() ?? []).Where(ActionTargets.Hittable).Where(enemy =>
        {
            var dx = enemy.Position.X - patch.Centre.Position.X;
            var dz = enemy.Position.Z - patch.Centre.Position.Z;
            var reach = Radius + enemy.HitboxRadius;
            return dx * dx + dz * dz <= reach * reach;
        }).ToList();
    }
}
