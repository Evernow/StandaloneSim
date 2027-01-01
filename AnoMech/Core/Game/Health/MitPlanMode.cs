using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Core.Game.Health;

public enum MitPlanMode
{
    // Nobody's HP moves; hits kill by mistakes alone.
    Off,
    // Hits take real HP: whatever keeps everyone alive is right.
    Flexible,
    // And everything the sheet needs has to be up.
    Strict,
}

// The bots and the party's numbers go by the fight's level, whatever the player's own is.
internal static class FightLevel
{
    public static int Now => Plugin.Game?.World is { Numbers: not null, FightLevel: > 0 and var level } ? level : Natives.PlayerActionState.Level;
}

public static class MitPlanModes
{
    // A guest goes by its host's. Off while nobody's own presses count.
    public static MitPlanMode Current => Natives.UserActions.Enabled ? Plugin.Multiplayer?.HostMitPlanMode ?? Plugin.Config.MitPlanMode : MitPlanMode.Off;
}
