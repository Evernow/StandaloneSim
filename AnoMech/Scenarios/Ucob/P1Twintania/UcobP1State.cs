using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios.Rolls;

namespace AnoMech.Scenarios.Ucob.P1Twintania;

// One run's timeline, shared by the scenario and the strats.
public sealed class UcobP1State
{
    public Rolls<UcobP1Rolls> Rolls { get; }
    public P1Pace Pace { get; }
    public IReadOnlyList<P1Step> Steps { get; }
    public PartyRole? ThirdHealer { get; }
    public UcobTanks Tanks { get; }
    public PartyRole FireballHealer => Tanks.Duty ?? P1Timeline.FireballHealer.Usual;

    public UcobP1State(Rolls<UcobP1Rolls> rolls, PartyRole? thirdHealer, UcobTanks tanks)
    {
        Rolls = rolls;
        Pace = rolls.Pace;
        ThirdHealer = thirdHealer;
        Tanks = tanks;
        Steps = P1Timeline.Build(Pace);
    }

    // Scenario time of a fight time.
    public float At(float fightTime) => fightTime + P1Timeline.OpeningLead;

    private IReadOnlyList<P1Step> DeathSentencesLandedBy(float fightTime) => [.. Steps.Where(s => s.Kind == P1Kind.DeathSentence && s.At + P1Timeline.DeathSentenceLandsAfterCast < fightTime)];

    public PartyRole HolderAt(float fightTime) => DeathSentencesLandedBy(fightTime).Count % 2 == 0 ? Tanks.Holder(fightTime) : UcobTanks.Other(Tanks.Holder(fightTime));

    public PartyRole FireballTarget(P1Step fireball) => Rolls.FireballTarget(fireball.Index);

    public IReadOnlyList<PartyRole> GenerateTargets(P1Step generate) => Rolls.GenerateTargets(generate.Index, generate.Count, ThirdHealer);

    public IReadOnlyList<PartyRole> TwisterTargets(P1Step twister) => Rolls.TwisterTargets(twister.Index);

    // The last Death Sentence to land before `fightTime`, if its Slashing Resistance Down still runs.
    public (PartyRole Tank, float Left)? VulnerableAt(float fightTime)
    {
        var landed = DeathSentencesLandedBy(fightTime);
        if (landed.Count == 0) return null;
        var lands = landed[^1].At + P1Timeline.DeathSentenceLandsAfterCast;
        var left = P1Timeline.SlashingResistanceDownSeconds - (fightTime - lands);
        return left > 0f ? (UcobTanks.Other(HolderAt(fightTime)), left) : null;
    }
}
