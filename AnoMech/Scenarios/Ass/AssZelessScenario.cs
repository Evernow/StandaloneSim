using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using AnoMech.Multiplayer;
using static AnoMech.Scenarios.Ass.AssConstants;

namespace AnoMech.Scenarios.Ass;

// Zeless Gah from the pull to the kill: five Infern Brands, with Show of Strength before the first and
// after the second and fourth.
public sealed class AssZelessScenario : IScenario, IMultiplayerReplayable
{
    private const float FirstShowOfStrengthAt = 10.3f, SecondShowOfStrengthAt = 125.53f;
    private const float RoomSealsAt = 16.03f;
    // The track starts this long after the pull.
    private const float MusicAfterPull = 1.5f;

    private static readonly Placement AtThePull = new(new Vector3(0f, 0f, -10f), 0f);
    private static readonly Placement InTheCentre = new(Vector3.Zero, MathF.PI);

    public string Name => "Zeless Gah";
    public IPhase Phase => AssZone.Zeless;
    public FightMoment? Moment => FromThePull
        ? FightMoment.Pull(AssZone.Pull)
        : FightMoment.Pull(AssZone.Sealed).After(Picked.Start) with { Cue = OpeningCast };
    public IReadOnlyDictionary<byte, ushort>? ArenaAtStart => FromThePull ? null : AssZone.SealedArena;
    public float BgmSecondsAtStart => Picked.Start - MusicAfterPull;
    public bool SupportsMultiplayer => true;

    public IReadOnlyList<IScenarioAi> AiStrats => [new AssZelessAi()];
    public IReadOnlyList<KnownHit> KnownHits => AssHits.Zeless;

    private readonly AssZelessSettings settings = new();
    public IStartPoints? StartPoints => settings;
    public object SettingsOverrides => settings;

    public IReadOnlyList<Roll> Rolls => ZelessParts.AllRolls;
    public RollPins Pins => ScenarioPins.Of(this);
    public bool ShowsRoll(Roll roll) => AssZelessSettings.Plays(settings.Practice, settings.KeepsGoing, ZelessParts.PartOf(roll));
    public string? PartOf(Roll roll) => AssZelessSettings.Of(ZelessParts.PartOf(roll)).Label;

    private ZelessPracticeEntry Picked => AssZelessSettings.Of(settings.Practice);
    private bool FromThePull => Picked.Start == 0f;

    private CastCue OpeningCast => settings.Practice == ZelessPractice.Banishment
        ? new(ActionId.ShowOfStrength, SecondShowOfStrengthAt - Picked.Start)
        : new(ActionId.InfernBrand, ZelessClock.BrandAt);

    private ZelessFight fight = null!;
    // Polled by the multiplayer host; null until Run has rolled them.
    internal ZelessParts? Parts { get; private set; }

    public void Run(SimWorld world, int? selectedAi)
    {
        var parts = Parts = new ZelessParts(settings.Practice, settings.KeepsGoing);
        foreach (var part in parts.InOrder) part.Draw(world.Rng, Pins, world.Party.PlayerRole, Phase.Zone.SeatOrder);
        if (selectedAi is { } idx && idx < AiStrats.Count) ((IScenarioAi<ZelessParts>)AiStrats[idx]).Run(parts, world);

        fight = new ZelessFight(world);
        world.Events.Add(0f, () => fight.Spawn(parts.FromThePull ? AtThePull : InTheCentre, parts.InOrder.Max(part => part.Lasers), parts.InOrder.Max(part => part.Beacons)));
        world.Events.Add(0f, fight.Aggro.Engage);
        if (parts.FromThePull)
        {
            world.Events.Add(parts.OnTheRunClock(FirstShowOfStrengthAt), fight.ShowOfStrength);
            world.Events.Add(parts.OnTheRunClock(RoomSealsAt), () => world.Map.AddEffect(MapEffectSlot.FireWallUp, MapEffectSlot.FireWall));
        }
        if (parts.Practice == ZelessPractice.Banishment) world.Events.Add(parts.OnTheRunClock(SecondShowOfStrengthAt), fight.ShowOfStrength);
        foreach (var (part, clock, _) in parts.Clocked(world)) part.Schedule(world, fight, clock);
    }

    public void Tick(float delta, float elapsed)
    {
        fight.Aggro.Tick(delta);
        foreach (var part in Parts!.InOrder) part.Tick();
    }

    public void OnStatusLost(StatusLost lost)
    {
        foreach (var part in Parts?.InOrder ?? []) part.OnStatusLost(lost);
    }

    public MpMessage? BuildReplayStateMessage() => Parts?.ForNetworkReplay();

    public object? StartReplay(MpMessage message, int aiIndex, PartyRole myRole, SimWorld world)
    {
        if (message is not AssZelessAiReplayStateMessage sent || aiIndex < 0 || aiIndex >= AiStrats.Count) return null;
        if (ZelessParts.FromNetworkReplay(sent) is not { } parts) return null;
        ((IScenarioAi<ZelessParts>)AiStrats[aiIndex]).Run(parts, world);
        return parts;
    }
}
