namespace AnoMech.Multiplayer;

// The server multiplayer uses unless the player picks their own in Settings. Dialed as wss://
// outright: it serves TLS, so the unencrypted fallback a bare address gets could only downgrade it.
public static class DefaultRelay
{
    public const string Address = "sim.everscloset.com";
    public const string Url = "wss://" + Address;
    public const string Location = "US East (Virginia)";

    // Where feedback goes, whichever server the player uses. The variable is for trying it on a relay of one's own.
    internal static string FeedbackUrl => System.Environment.GetEnvironmentVariable("ANOMECH_FEEDBACK_RELAY") is { Length: > 0 } other ? other : Url;
}
