using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Scenarios.Fru.P5Pandora;

// Each keeps to their own wing: nobody covers for a tank who left her on the wrong one.
internal sealed class FruP5PandoraTankAi(FruP5PandoraState state, SimWorld world, Rng pacing)
{
    private const float WingsCastAt = 8.35f;
    private const float WingsAreOverAt = 19.5f;
    private const float ProvokeRecast = 30f;

    private static readonly PartyRole[] Tanks = [PartyRole.MainTank, PartyRole.OffTank];

    private static readonly (float Share, float Seconds)[] ProvokesInTheCast =
        [(0f, 0.6f), (0.05f, 1.1f), (0.1f, 1.5f), (0.25f, 2.05f), (0.5f, 2.85f), (0.75f, 4.7f), (0.9f, 7.1f), (0.95f, 8.1f), (1f, 9.1f)];

    private static readonly (float Share, float Seconds)[][] TakesHerBackAfter =
    [
        [(0f, 1.2f), (0.05f, 1.7f), (0.1f, 2.1f), (0.2f, 3.5f), (0.3f, 4.5f), (0.4f, 6f), (0.5f, 8.2f), (0.6f, 11.5f), (0.7f, 14.1f), (0.8f, 30.7f), (1f, 32.5f)],
        [(0f, 1.5f), (0.05f, 2.1f), (0.1f, 2.5f), (0.2f, 3.2f), (0.3f, 4.1f), (0.4f, 4.8f), (0.5f, 5.8f), (0.6f, 7.6f), (0.7f, 11f), (0.8f, 23.9f), (1f, 27.5f)],
    ];

    private readonly AiManager ai = new(world);
    private readonly Dictionary<PartyRole, Rng> noise = Tanks.ToDictionary(role => role, role => pacing.Fork(role.ToString()));
    private readonly Dictionary<PartyRole, float> provokedAt = [];
    private bool wingsAreComing;
    private float? takesHerBackAt;

    public bool Has(PartyRole role) => state.Objects.Pandora?.ShownTarget is ISimPartyMember seat && seat.Role == role;

    public void LayOut()
    {
        for (var each = 0; each < FruP5PandoraState.ParadiseRegainedParts.Count; each++)
        {
            var round = each;
            var provokes = Drawn(noise[PartyRole.OffTank], ProvokesInTheCast);
            var takesHerBack = Drawn(noise[PartyRole.MainTank], TakesHerBackAfter[round]);
            if (!state.Plays(FruP5PandoraState.ParadiseRegainedParts[round])) continue;
            var startsAt = state.ParadisesRegained[round].StartsAt;
            world.Events.Add(startsAt + WingsCastAt, () =>
            {
                wingsAreComing = true;
                world.Events.Add(provokes, () => Provoke(PartyRole.OffTank));
            });
            world.Events.Add(startsAt + WingsAreOverAt, () =>
            {
                wingsAreComing = false;
                takesHerBackAt = world.Events.Elapsed + takesHerBack;
            });
        }
    }

    public void Tick()
    {
        if (wingsAreComing) return;
        if (!Has(PartyRole.OffTank))
        {
            takesHerBackAt = null;
            return;
        }
        takesHerBackAt ??= world.Events.Elapsed + noise[PartyRole.MainTank].NextSingle(1.2f, 3.5f);
        if (world.Events.Elapsed >= takesHerBackAt) Provoke(PartyRole.MainTank);
    }

    private void Provoke(PartyRole role)
    {
        if (Has(role)) return;
        var now = world.Events.Elapsed;
        if (provokedAt.TryGetValue(role, out var last) && now < last + ProvokeRecast)
        {
            if (wingsAreComing) world.Events.Add(last + ProvokeRecast - now, () => Provoke(role));
            return;
        }
        provokedAt[role] = now;
        ai.UseAction(0f, role, JobActions.Provoke, () => state.Objects.Pandora);
    }

    private static float Drawn(Rng noise, (float Share, float Seconds)[] times)
    {
        var share = noise.NextSingle();
        var next = Math.Max(1, Array.FindIndex(times, t => t.Share >= share));
        var (before, after) = (times[next - 1], times[next]);
        return float.Lerp(before.Seconds, after.Seconds, (share - before.Share) / (after.Share - before.Share));
    }
}
