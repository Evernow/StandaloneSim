using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Scenarios.Ucob.P5Exaflares;

namespace AnoMech.Scenarios.Ucob.P5Golden;

// One run's draws, shared by the scenario and the strats.
public sealed class UcobP5State
{
    public P5Start Start { get; }
    public Rolls<UcobP5Rolls> Rolls { get; }
    public float Origin { get; }
    public bool KeepsGoing { get; }
    public float EndsAt { get; }
    public UcobTanks Tanks { get; }

    // Each on its own clock: P5Timeline.SetStarts.
    public IReadOnlyList<UcobP5ExaflaresState> ExaflareSets { get; }

    public UcobP5State(P5Start start, bool keepsGoing, Rolls<UcobP5Rolls> rolls, UcobTanks tanks)
    {
        Start = start;
        Rolls = rolls;
        Tanks = tanks;
        Origin = P5Timeline.OriginOf(start);
        KeepsGoing = keepsGoing;
        EndsAt = P5Timeline.EndOf(start, keepsGoing);
        var toward = rolls.Get(UcobP5Rolls.FirstToward).Index();
        var sets = new List<UcobP5ExaflaresState>();
        for (var set = 0; set < P5Timeline.Exaflares.Length; set++)
        {
            if (set > 0) toward = (toward + rolls.Get(UcobP5Rolls.Turns[set - 1])) % 8;
            sets.Add(UcobP5ExaflaresState.Of(Direction.All[toward], UcobP5ExaflaresState.LaneOrders[rolls.Get(UcobP5Rolls.LaneSets[set])]));
        }
        ExaflareSets = sets;
    }

    public float At(float fightTime) => fightTime - Origin;

    // Whether a fight time is part of the run.
    public bool Plays(float fightTime) => At(fightTime) >= 0f && fightTime < EndsAt;

    // Morn Afah falls on anyone but the tank holding him.
    public IReadOnlyList<PartyRole> MornAfahOrder(int index) => Rolls.Get(UcobP5Rolls.MornAfahs[index]);

    // The enrage's, from the tank holding him down.
    public IReadOnlyList<PartyRole> EnrageOrder(PartyRole holder)
        => [holder, .. Rolls.Get(UcobP5Rolls.Enmity).Where(role => role != holder).OrderBy(role => !UcobTanks.IsTank(role))];
}
