namespace AnoMech.Core.Scenarios;

// Where in the real fight a run starts. The player's own plugins follow a fight from its pull, which
// a run never shows them (see PlayerPlugins.FightFollower).
// Phase, counted from 0, and SecondsIntoPhase are BossMod's: its phases end where the fight's do.
// Cue is a cast that starts Cue.At seconds into every run; it lines the plugins up exactly, so
// SecondsIntoPhase only has to tell it from the phase's other casts of that action.
public sealed record FightMoment(FightOpening Opening, int Phase, float SecondsIntoPhase, float SecondsSincePull, CastCue? Cue = null)
{
    public static FightMoment Pull(FightOpening opening) => new(opening, 0, 0f, 0f);

    public bool IsPull => Phase == 0 && SecondsIntoPhase == 0f;

    // The same mechanic picked up `seconds` in.
    public FightMoment After(float seconds) => this with
    {
        SecondsIntoPhase = SecondsIntoPhase + seconds,
        SecondsSincePull = SecondsSincePull + seconds,
        Cue = Cue is { } cue ? cue with { At = cue.At - seconds } : null,
    };

    // The run spawns the boss the fight was pulled with, or it's still standing from then.
    public bool FirstBossIsHere => Phase == 0 || Opening.FirstBossStays;
}

// FirstBoss: the BNpcBase the fight is pulled with, long gone in a later phase unless FirstBossStays.
// SplatoonPhase: what Splatoon counts the fight as from its second phase on.
// ArenaChanges: the MapEffects, as retail sends them, that had already changed the arena before any of
// the fight's runs start. BossMod's modules change their own arena on them.
public sealed record FightOpening(uint FirstBoss, bool FirstBossStays = false, int SplatoonPhase = 1, params ArenaChange[] ArenaChanges);

public readonly record struct ArenaChange(byte Slot, uint State);

public readonly record struct CastCue(uint ActionId, float At);
