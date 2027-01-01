namespace AnoMech.Core.SimObjects;

// When true, the orders a strat gives the local SimPlayer (MoveTo, Follow, Intercept, TurnTo) drive
// the real local character as movement input, the way they walk a bot; otherwise PlayerMotion drops
// them. The seam a spectated run (ScenarioSession) and MultiplayerManager's debug-bot-controlled mode
// flip through.
// A plain static flag is enough since there is ever only one local SimPlayer.
internal static class DebugBotControl
{
    public static bool Enabled { get; set; }
    // Only walked: whoever sits there presses their own buttons.
    public static bool WalksOnly { get; set; }
}
