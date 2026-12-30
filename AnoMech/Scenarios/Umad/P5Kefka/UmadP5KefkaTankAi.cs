using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using static AnoMech.Scenarios.Umad.UmadConstants;

namespace AnoMech.Scenarios.Umad.P5Kefka;

internal sealed class UmadP5KefkaTankAi(UmadP5KefkaState state, SimWorld world, Rng pacing)
{
    private const float ProvokeRecast = 30f;
    private const float InvulnerabilityRecast = 420f;
    private const float PressesUntil = 13.6f;

    private static readonly PartyRole[] Tanks = [PartyRole.MainTank, PartyRole.OffTank];

    private static readonly (float Share, float Seconds)[] Provokes = [(0f, 7.7f), (0.1f, 8.1f), (0.5f, 9.1f), (0.9f, 10f), (1f, 10.5f)];
    private static readonly (float Share, float Seconds)[] TurnsInvulnerable = [(0f, 12f), (0.5f, 12.6f), (1f, 13.4f)];

    private readonly AiManager ai = new(world);
    private readonly Dictionary<PartyRole, float> provokedAt = [], invulnerableAt = [];

    public bool Has(PartyRole role) => state.Objects.Kefka?.ShownTarget is ISimPartyMember seat && seat.Role == role;

    public void LayOut()
    {
        for (var each = 0; each < UmadP5KefkaState.OrchestraParts.Count; each++)
        {
            var orchestra = state.Orchestras[each];
            var own = pacing.Fork($"orchestra {each}");
            var (provokes, turnsInvulnerable) = (Drawn(own, Provokes), Drawn(own, TurnsInvulnerable));
            if (!state.Plays(UmadP5KefkaState.OrchestraParts[each])) continue;
            foreach (var role in Tanks)
            {
                world.Events.Add(orchestra.StartsAt + provokes, () => TakeKefka(role));
                world.Events.Add(orchestra.StartsAt + turnsInvulnerable, () => TurnInvulnerable(role, orchestra.StartsAt + PressesUntil));
            }
        }
    }

    private void TakeKefka(PartyRole role)
    {
        var now = world.Events.Elapsed;
        if (Has(role) || Shows(role, StatusId.SurpriseFlare) || provokedAt.TryGetValue(role, out var last) && now < last + ProvokeRecast) return;
        provokedAt[role] = now;
        ai.UseAction(0f, role, JobActions.Provoke, () => state.Objects.Kefka);
    }

    private void TurnInvulnerable(PartyRole role, float until)
    {
        var now = world.Events.Elapsed;
        if (invulnerableAt.TryGetValue(role, out var last) && now < last + InvulnerabilityRecast) return;
        if (Shows(role, StatusId.SurpriseHoly))
        {
            invulnerableAt[role] = now;
            ai.UseAction(0f, role, InvulnerabilityOf);
        }
        else if (now + 0.2f < until) world.Events.Add(0.2f, () => TurnInvulnerable(role, until));
    }

    private bool Shows(PartyRole role, ushort status) => world.Party.Get(role)?.ShowsStatus(status) == true;

    private static uint InvulnerabilityOf(byte classJob) => classJob switch
    {
        Jobs.Warrior => Invulnerabilities.Holmgang,
        Jobs.DarkKnight => Invulnerabilities.LivingDead,
        Jobs.Gunbreaker => Invulnerabilities.Superbolide,
        _ => Invulnerabilities.HallowedGround,
    };

    private static class Jobs
    {
        public const byte Warrior = 21, DarkKnight = 32, Gunbreaker = 37;
    }

    private static class Invulnerabilities
    {
        public const uint HallowedGround = 30, Holmgang = 43, LivingDead = 3638, Superbolide = 16152;
    }

    private static float Drawn(Rng noise, (float Share, float Seconds)[] times)
    {
        var share = noise.NextSingle();
        var next = Math.Max(1, Array.FindIndex(times, t => t.Share >= share));
        var (before, after) = (times[next - 1], times[next]);
        return float.Lerp(before.Seconds, after.Seconds, (share - before.Share) / (after.Share - before.Share));
    }
}
