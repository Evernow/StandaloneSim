using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Umad.P5Celestriad;
using AnoMech.Scenarios.Umad.P5Exaflares;
using AnoMech.Scenarios.Umad.P5Flood;
using AnoMech.Scenarios.Umad.P5Forsaken;
using AnoMech.Scenarios.Umad.P5Orchestra;

namespace AnoMech.Scenarios.Umad.P5Kefka;

// Every mechanic of the phase is rolled anew, those this run doesn't reach too.
public sealed class UmadP5KefkaState
{
    public static readonly IReadOnlyList<UmadP5Part> OrchestraParts = [UmadP5Part.OrchestraOne, UmadP5Part.OrchestraTwo];

    public UmadP5Part Practice { get; }
    public bool KeepsGoing { get; }
    public UmadP5FloodState Flood { get; }
    public IReadOnlyList<UmadP5OrchestraState> Orchestras { get; }
    public UmadP5CelestriadState Celestriad { get; }
    public UmadP5ExaflaresState Exaflares { get; }
    public UmadP5ForsakenState Forsaken { get; }
    public PartyRole LimitBreaker { get; }
    // Seeds when each bot goes and presses, and where around its spot it ends up.
    public int BotPacing { get; }
    public UmadP5KefkaObjects Objects { get; } = new();

    public UmadP5KefkaState(Rng rng, SimParty party, UmadP5KefkaStateOverrides overrides)
    {
        Practice = overrides.Practice;
        KeepsGoing = overrides.Then == AfterStart.KeepGoing;
        Flood = new UmadP5FloodState(RngFor(UmadP5Part.Flood), overrides.Flood);
        Orchestras = OrchestraParts.Select((part, round) => new UmadP5OrchestraState(RngFor(part), party.PlayerRole, overrides.Orchestra(round))).ToList();
        Celestriad = new UmadP5CelestriadState(RngFor(UmadP5Part.Celestriad), party, overrides.Celestriad);
        Exaflares = new UmadP5ExaflaresState(RngFor(UmadP5Part.Exaflares), overrides.Exaflares);
        Forsaken = new UmadP5ForsakenState(RngFor(UmadP5Part.Forsaken), overrides.Forsaken);
        LimitBreaker = overrides.MeleeDpsBLimitBreaks ? PartyRole.MeleeDpsB : PartyRole.MeleeDpsA;
        BotPacing = rng.Fork("umad-p5-kefka-bot-pacing").Seed;
        PlaceTheParts();

        Rng RngFor(UmadP5Part part) => part == First ? rng : rng.Fork(part.ToString());
    }

    // A peer's shadow of the host's roll (see IMultiplayerReplayable): only what the Ai reads.
    private UmadP5KefkaState(UmadP5Part practice, bool keepsGoing, UmadP5FloodState flood, IReadOnlyList<UmadP5OrchestraState> orchestras, UmadP5CelestriadState celestriad,
        UmadP5ExaflaresState exaflares, UmadP5ForsakenState forsaken, PartyRole limitBreaker, int botPacing)
    {
        (Practice, KeepsGoing, Flood, Orchestras, Celestriad) = (practice, keepsGoing, flood, orchestras, celestriad);
        (Exaflares, Forsaken, LimitBreaker, BotPacing) = (exaflares, forsaken, limitBreaker, botPacing);
        PlaceTheParts();
    }

    public static UmadP5KefkaState? FromNetworkReplay(UmadP5Part practice, bool keepsGoing, UmadP5FloodState? flood, IReadOnlyList<UmadP5OrchestraState?> orchestras,
        UmadP5CelestriadState? celestriad, UmadP5ExaflaresState? exaflares, UmadP5ForsakenState forsaken, PartyRole limitBreaker, int botPacing)
    {
        if (!Enum.IsDefined(practice) || flood is null || celestriad is null || exaflares is null || orchestras.Count != OrchestraParts.Count || orchestras.Contains(null)
            || limitBreaker is not (PartyRole.MeleeDpsA or PartyRole.MeleeDpsB))
            return null;
        return new(practice, keepsGoing, flood, orchestras.Select(o => o!).ToList(), celestriad, exaflares, forsaken, limitBreaker, botPacing);
    }

    // The part the run opens with.
    public UmadP5Part First => Practice == UmadP5Part.WholePhase ? UmadP5Part.UltimaRepeater : Practice;

    public bool OpensThePhase => First == UmadP5Part.UltimaRepeater;

    public bool Plays(UmadP5Part part) => UmadP5KefkaPractice.Plays(Practice, KeepsGoing, part);

    // Plays it, having come from the part before.
    public bool ComesTo(UmadP5Part part) => Plays(part) && part != First;

    // A moment of the phase on the run's own clock, which starts where the run does.
    public float OnTheRunClock(float time) => time - UmadP5KefkaPractice.Of(Practice).PhaseTime;

    public float StartOf(UmadP5Part part) => OnTheRunClock(UmadP5KefkaPractice.Of(part).PhaseTime);

    // The tanks trade Kefka in each Maddening Orchestra.
    public PartyRole TankAtTheStart => First is UmadP5Part.Celestriad or UmadP5Part.Exaflares or UmadP5Part.OrchestraTwo ? PartyRole.OffTank : PartyRole.MainTank;

    private void PlaceTheParts()
    {
        Flood.StartsAt = StartOf(UmadP5Part.Flood);
        for (var round = 0; round < Orchestras.Count; round++)
        {
            Orchestras[round].StartsAt = StartOf(OrchestraParts[round]);
            Orchestras[round].FlareTank = round == 0 ? PartyRole.MainTank : PartyRole.OffTank;
        }
        Celestriad.StartsAt = StartOf(UmadP5Part.Celestriad);
        Exaflares.StartsAt = StartOf(UmadP5Part.Exaflares);
        Forsaken.StartsAt = StartOf(UmadP5Part.Forsaken);
    }
}
