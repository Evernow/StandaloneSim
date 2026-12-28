using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Core.UserActions.Jobs;

// Monk's Masterful Blitz gauge: the window the third Beast Chakra opens, the Nadi the finishers move, and
// the chakra party members under the monk's Meditative Brotherhood open for it. The form weaponskills'
// own effects (forms, Fury, Beast Chakra, chakra from crits) are JobActions' Monk table.
internal sealed unsafe class MonkStateHandler : IUserActionHandler
{
    private const ushort BlitzWindowMs = 20000;
    // A party member lands a GCD each base recast; each opens a chakra 20% of the time (Brotherhood tooltip).
    private const float PartyGcdSeconds = 2.5f;
    private const float PartyChakraChance = 0.2f;

    internal static readonly LandingHits Hits = new();

    private readonly Random rng = new();
    private readonly Dictionary<SimCharacter, float> nextPartyGcd = [];

    public void OnAction(ActionType actionType, uint actionId)
    {
        if (actionType != ActionType.Action) return;
        if (PlayerJob.Current != JobId.Monk) return;
        using var edit = JobGaugeEdit.Begin();
        var jgm = edit.Gauge;
        if (jgm == null) return;
        var g = &jgm->Monk;

        switch (actionId)
        {
            // Masterful Blitz base + the finishers it resolves to, at every level (Elixir Field / Burst,
            // Celestial Revolution, Flint Strike / Rising Phoenix, Tornado Kick / Phantom Rush).
            case 25764 or 3545 or 36948 or 25765 or 25882 or 25768 or 3543 or 25769: ReleaseBlitz(g); break;
        }
        if (g->BeastChakra3 == BeastChakraType.None) blitzLeft = 0f;
        else if (blitzLeft <= 0f)
        {
            blitzLeft = BlitzWindowMs / 1000f;
            g->BlitzTimeRemaining = BlitzWindowMs;
        }
    }

    // The client counts the gauge's timer down itself.
    private float blitzLeft;

    public void OnScenarioStart()
    {
        nextPartyGcd.Clear();
        blitzLeft = 0f;
        Hits.Clear();
        // Form Shift before the pull.
        if (PlayerJob.Current == JobId.Monk && Plugin.Game?.Player is { } player) player.AddStatus(JobActions.MnkFormlessFist, 30f).ShownAsFrom(player);
    }

    public void OnRotationStart()
    {
        if (PlayerJob.Current == JobId.Monk) blitzLeft = JobGaugeEdit.Snapshot().Monk.BlitzTimeRemaining / 1000f;
    }

    public void OnTick(float deltaSeconds)
    {
        if (PlayerJob.Current != JobId.Monk) return;
        Hits.Tick(deltaSeconds);
        TickBlitzWindow(deltaSeconds);
        TickPartyBrotherhood(deltaSeconds);
        CloseExtraChakra();
    }

    // Chakra past the five go with Brotherhood.
    private static void CloseExtraChakra()
    {
        if (JobActions.MnkChakra.Now <= JobActions.MnkChakra.MaxNow) return;
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge != null) JobActions.MnkChakra.Add(edit.Gauge, 0);
    }

    // Beast Chakra are lost at the end of the window, or with Perfect Balance when it leaves fewer than three.
    private void TickBlitzWindow(float deltaSeconds)
    {
        if (blitzLeft > 0f && (blitzLeft -= deltaSeconds) > 0f) return;
        blitzLeft = 0f;
        var peek = JobGaugeEdit.Peek();
        if (peek == null || peek->Monk.BeastChakra1 == BeastChakraType.None && peek->Monk.BlitzTimeRemaining == 0) return;
        if (peek->Monk.BeastChakra3 == BeastChakraType.None && Plugin.Game?.Player?.HasStatus(JobActions.MnkPerfectBalance) == true) return;
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge == null) return;
        var g = &edit.Gauge->Monk;
        g->BlitzTimeRemaining = 0;
        g->BeastChakra1 = g->BeastChakra2 = g->BeastChakra3 = BeastChakraType.None;
    }

    private void TickPartyBrotherhood(float deltaSeconds)
    {
        if (Plugin.Game is not { Player: { } player } game) return;
        var under = game.World.Party.ActiveMembers()
            .Where(m => !ReferenceEquals(m, player) && m.IsAlive() && m.HasStatus(JobActions.MnkMeditativeBrotherhood))
            .ToList();
        foreach (var gone in nextPartyGcd.Keys.Except(under).ToList()) nextPartyGcd.Remove(gone);
        var opened = 0;
        foreach (var member in under)
        {
            var left = nextPartyGcd.TryGetValue(member, out var next) ? next : rng.NextSingle() * PartyGcdSeconds;
            left -= deltaSeconds;
            while (left <= 0f)
            {
                left += PartyGcdSeconds;
                if (rng.NextSingle() < PartyChakraChance) opened++;
            }
            nextPartyGcd[member] = left;
        }
        JobActions.MnkOpenChakra(opened);
    }

    // The Nadi opened is set by the three chakra types (Masterful Blitz tooltip): all-same -> Elixir Burst
    // (Lunar); all-distinct -> Rising Phoenix (Solar); two types -> Celestial Revolution (Lunar, or Solar if
    // Lunar is already open). With both Nadi already open it is Phantom Rush, which spends them.
    private static void ReleaseBlitz(MonkGauge* g)
    {
        var nadi = g->Nadi;
        if (nadi.HasFlag(NadiFlags.Lunar) && nadi.HasFlag(NadiFlags.Solar))
            g->Nadi = default;
        else
        {
            var distinct = DistinctChakra(g);
            if (distinct <= 1) g->Nadi |= NadiFlags.Lunar;
            else if (distinct >= 3) g->Nadi |= NadiFlags.Solar;
            else g->Nadi |= nadi.HasFlag(NadiFlags.Lunar) ? NadiFlags.Solar : NadiFlags.Lunar;
        }

        g->BeastChakra1 = g->BeastChakra2 = g->BeastChakra3 = BeastChakraType.None;
        g->BlitzTimeRemaining = 0;
    }

    private static int DistinctChakra(MonkGauge* g)
    {
        var a = g->BeastChakra1; var b = g->BeastChakra2; var c = g->BeastChakra3;
        var n = 0;
        if (a != BeastChakraType.None) n++;
        if (b != BeastChakraType.None && b != a) n++;
        if (c != BeastChakraType.None && c != a && c != b) n++;
        return n;
    }
}
