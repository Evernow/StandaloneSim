namespace AnoMech.Offline;

// Behind the arrival fade the game reads the character's settings slots, two frames per slot, and
// only then swaps in the HUD: about 3 s at 60 fps. Uncapped while the screen is black, about 1 s.
internal static class OfflineFrameCap
{
    private const string Option = "Fps";
    private const uint Unlimited = 0;

    private static uint? saved;

    public static bool Lifted => saved != null;

    public static void Lift()
    {
        if (saved != null || !Plugin.GameConfig.System.TryGetUInt(Option, out var cap) || cap == Unlimited) return;
        saved = cap;
        Plugin.GameConfig.System.Set(Option, Unlimited);
    }

    public static void Restore()
    {
        if (saved is not { } cap) return;
        saved = null;
        Plugin.GameConfig.System.Set(Option, cap);
    }
}
