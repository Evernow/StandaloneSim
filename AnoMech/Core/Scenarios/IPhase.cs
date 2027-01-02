using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Numerics;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Map;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.Scenarios;

// A weather + bgm bundle grouping sibling scenarios (e.g. TOP P5's Delta/Sigma/Omega).
// Weather is the initial weather; a scenario may still change it live via world.SetWeather.
public interface IPhase
{
    string Name { get; }
    // One boss of a dungeon: the menu lists its scenarios under this label, by their own names.
    string? Title => null;
    IZone Zone { get; }
    byte? Weather => null;
    ushort Bgm => 0;

    // Null where the zone's own row (TerritoryType.Resident) already holds the fight.
    AttackList? Attacks => null;

    // What its hits do. Its own where the same attack is stronger than in the zone's other phases.
    FightNumbers? Numbers => Zone.Numbers;

    // Scenario-local: where a player who fell off the floor is put back, on each client by itself.
    Vector3 SafeGround => Vector3.Zero;

    // The same once parts of the floor have gone. `told`: what the duty's director was last told of a category, null
    // for nothing since the run began.
    Vector3 SafeGroundOn(Func<uint, uint?> told) => SafeGround;

    // Where there is floor right after the start, for a run that begins on less than the whole of it. Whoever stands
    // elsewhere is put on SafeGround, on each client by itself.
    IArenaShape? StartsOn => null;

    // Slot -> resting state where the phase's start differs from DutyInitData.MapEffectSnapshot,
    // aggregated from the replay's single MapEffect packets between the snapshot and the phase
    // start.
    IReadOnlyDictionary<byte, ushort> ArenaMapEffectOverrides => ImmutableDictionary<byte, ushort>.Empty;

    // Optional phase-wide setup, between zone and scenario Run. Default no-op.
    void Run(SimWorld world) { }
}

// The Resident row of the attacks a phase uses, told to the duty's director by the server ahead of the phase. The client
// loads their animations, effects and sounds from it; one it wasn't told of loads as it's first used, and can show late.
public sealed record AttackList(ushort ResidentRow, uint Category = AttackList.BesideTheZones)
{
    public const uint BesideTheZones = 0x8000001E;
    public const uint InPlaceOfTheZones = 0x8000000E;
}

// Default phase. Pass Init to attach custom phase-wide setup.
public sealed class Phase : IPhase
{
    private readonly Action<SimWorld>? init;
    private readonly Func<Func<uint, uint?>, Vector3>? safeGroundOn;
    private readonly FightNumbers? numbers;

    public Phase(IZone zone, string name, byte? weather, ushort bgm, Action<SimWorld>? init = null,
        IReadOnlyDictionary<byte, ushort>? arenaMapEffectOverrides = null, string? title = null, Vector3 safeGround = default,
        Func<Func<uint, uint?>, Vector3>? safeGroundOn = null, IArenaShape? startsOn = null, AttackList? attacks = null, FightNumbers? numbers = null)
    {
        Zone = zone;
        Name = name;
        Title = title;
        Weather = weather;
        Bgm = bgm;
        ArenaMapEffectOverrides = arenaMapEffectOverrides ?? ImmutableDictionary<byte, ushort>.Empty;
        SafeGround = safeGround;
        StartsOn = startsOn;
        Attacks = attacks;
        this.numbers = numbers;
        this.safeGroundOn = safeGroundOn;
        this.init = init;
    }

    public IZone Zone { get; }
    public string Name { get; }
    public string? Title { get; }
    public byte? Weather { get; }
    public ushort Bgm { get; }
    public Vector3 SafeGround { get; }
    public IArenaShape? StartsOn { get; }
    public AttackList? Attacks { get; }
    public FightNumbers? Numbers => numbers ?? Zone.Numbers;
    public Vector3 SafeGroundOn(Func<uint, uint?> told) => safeGroundOn?.Invoke(told) ?? SafeGround;
    public IReadOnlyDictionary<byte, ushort> ArenaMapEffectOverrides { get; }

    public void Run(SimWorld world) => init?.Invoke(world);
}
