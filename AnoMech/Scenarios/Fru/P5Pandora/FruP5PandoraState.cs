using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios.Fru.P5FulgentBlade;
using AnoMech.Scenarios.Fru.P5ParadiseRegained;

namespace AnoMech.Scenarios.Fru.P5Pandora;

// Every round of the phase is rolled anew, those this run doesn't reach too.
public sealed class FruP5PandoraState
{
    public static readonly IReadOnlyList<P5Practice> FulgentBladeParts = [P5Practice.FulgentBladeOne, P5Practice.FulgentBladeTwo, P5Practice.FulgentBladeThree];
    public static readonly IReadOnlyList<P5Practice> ParadiseRegainedParts = [P5Practice.ParadiseRegainedOne, P5Practice.ParadiseRegainedTwo];
    public static readonly IReadOnlyList<P5Practice> PolarizingStrikesParts = [P5Practice.PolarizingStrikesOne, P5Practice.PolarizingStrikesTwo];

    public P5Practice Practice { get; }
    public bool KeepsGoing { get; }
    public IReadOnlyList<FruP5FulgentBladeState> FulgentBlades { get; }
    public IReadOnlyList<FruP5ParadiseRegainedState> ParadisesRegained { get; }
    public PartyRole TankLimitBreaker { get; }
    public PartyRole MeleeLimitBreaker { get; }
    // Seeds when each bot goes and presses, and where around its spot it ends up.
    public int BotPacing { get; }
    public FruP5PandoraObjects Objects { get; } = new();

    public FruP5PandoraState(Rng rng, FruP5PandoraStateOverrides overrides)
    {
        Practice = overrides.Practice;
        KeepsGoing = overrides.Then == AfterStart.KeepGoing;
        FulgentBlades = FulgentBladeParts.Select((part, round) => new FruP5FulgentBladeState(RngFor(part), overrides.FulgentBlade(round))).ToList();
        ParadisesRegained = ParadiseRegainedParts.Select((part, round) => new FruP5ParadiseRegainedState(RngFor(part), overrides.ParadiseRegained(round))).ToList();
        TankLimitBreaker = overrides.OffTankLimitBreaks ? PartyRole.OffTank : PartyRole.MainTank;
        MeleeLimitBreaker = overrides.MeleeDpsBLimitBreaks ? PartyRole.MeleeDpsB : PartyRole.MeleeDpsA;
        BotPacing = rng.Fork("fru-p5-pandora-bot-pacing").Seed;
        PlaceTheRounds();

        Rng RngFor(P5Practice part) => part == First ? rng : rng.Fork(part.ToString());
    }

    // A peer's shadow of the host's roll (see IMultiplayerReplayable): only what the Ai reads.
    private FruP5PandoraState(P5Practice practice, bool keepsGoing, IReadOnlyList<FruP5FulgentBladeState> fulgentBlades, IReadOnlyList<FruP5ParadiseRegainedState> paradisesRegained,
        PartyRole tankLimitBreaker, PartyRole meleeLimitBreaker, int botPacing)
    {
        Practice = practice;
        KeepsGoing = keepsGoing;
        FulgentBlades = fulgentBlades;
        ParadisesRegained = paradisesRegained;
        TankLimitBreaker = tankLimitBreaker;
        MeleeLimitBreaker = meleeLimitBreaker;
        BotPacing = botPacing;
        PlaceTheRounds();
    }

    public static FruP5PandoraState? FromNetworkReplay(P5Practice practice, bool keepsGoing, IReadOnlyList<FruP5FulgentBladeState?> fulgentBlades, IReadOnlyList<FruP5ParadiseRegainedState?> paradisesRegained,
        PartyRole tankLimitBreaker, PartyRole meleeLimitBreaker, int botPacing)
    {
        if (!Enum.IsDefined(practice) || fulgentBlades.Count != FulgentBladeParts.Count || paradisesRegained.Count != ParadiseRegainedParts.Count
            || fulgentBlades.Contains(null) || paradisesRegained.Contains(null)
            || !tankLimitBreaker.IsTank() || meleeLimitBreaker is not (PartyRole.MeleeDpsA or PartyRole.MeleeDpsB))
            return null;
        return new(practice, keepsGoing, fulgentBlades.Select(s => s!).ToList(), paradisesRegained.Select(s => s!).ToList(), tankLimitBreaker, meleeLimitBreaker, botPacing);
    }

    // The part the run opens with.
    public P5Practice First => Practice == P5Practice.WholePhase ? P5Practice.FulgentBladeOne : Practice;

    public bool OpensThePhase => First == P5Practice.FulgentBladeOne;

    public bool Plays(P5Practice part) => FruP5PandoraPractice.Plays(Practice, KeepsGoing, part);

    // A moment of the phase on the run's own clock, which starts where the run does.
    public float OnTheRunClock(float time) => time - FruP5PandoraPractice.Of(Practice).PhaseTime;

    private void PlaceTheRounds()
    {
        for (var round = 0; round < FulgentBlades.Count; round++) FulgentBlades[round].StartsAt = OnTheRunClock(MathF.Max(0f, FruP5PandoraPractice.Of(FulgentBladeParts[round]).PhaseTime));
        for (var round = 0; round < ParadisesRegained.Count; round++)
        {
            ParadisesRegained[round].StartsAt = OnTheRunClock(FruP5PandoraPractice.Of(ParadiseRegainedParts[round]).PhaseTime);
            ParadisesRegained[round].PartyIsThere = ParadiseRegainedParts[round] != First;
            ParadisesRegained[round].Second = round == 1;
        }
    }
}
