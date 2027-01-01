using System.Collections.Generic;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Party;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

// Which tank this run's rolls and plans give a hit to that isn't always the same one's, on the clock of the whole run.
internal static class M12sRolledTankHits
{
    private static readonly PartyRole[] Tanks = [MainTank, OffTank];
    private static readonly float[] DoubleSobats = [70.87f, 247.15f, 481.51f];
    private static readonly MitButton[] Cooldowns = [MitButton.BigMitigation, MitButton.Rampart, MitButton.ExtraMitigation, MitButton.ShortMitigation];
    private static readonly MitButton[] BackForTheSecondSlayer = [MitButton.Rampart, MitButton.ExtraMitigation, MitButton.ShortMitigation];
    private const float OrbLandsAfter = 0.5f, BloodyBurst = 201.16f, SplitScourge = 229.07f;

    public static List<TankHit> Of(M12sState state)
    {
        var hits = new List<TankHit>();
        if (!state.IsInTheSecondPhase)
        {
            foreach (var second in new[] { false, true })
            {
                var orbs = new M12sOrbPlan(state.Rolls.Orbs(second), state.Plans.MortalSlayer, state.Plans.Region);
                foreach (var tank in Tanks)
                    hits.Add(new(ActionId.MortalSlayerTank, M12sState.TheFixerAfterPull + M12sMortalSlayer.Hits[orbs.Of(tank).Pair] + (second ? M12sMortalSlayer.SecondAfter : 0f) + OrbLandsAfter, tank));
            }
            foreach (var tank in Tanks)
                hits.Add(new(ActionId.SplitScourge, SplitScourge, tank, M12sPlans.IsInvulnerableForTheHeads(state.Plans.Heads, tank) ? null : BackForTheSecondSlayer));
            return hits;
        }
        for (var which = 0; which < DoubleSobats.Length; which++)
            foreach (var tank in Tanks)
                if ((state.Plans.DoubleSobat(which).Alone ?? tank) == tank) hits.Add(new(state.Rolls.DoubleSobat(which).FirstKick, DoubleSobats[which], tank, state.Plans.DoubleSobat(which).Alone is null ? Cooldowns : null));
        hits.Add(new(ActionId.BloodyBurst, BloodyBurst, state.Rolls.Mutation(MainTank) == Mutation.Beta ? MainTank : OffTank));
        return hits;
    }
}
