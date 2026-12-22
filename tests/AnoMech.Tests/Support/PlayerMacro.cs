using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;

namespace AnoMech.Tests;

// A player's own "/mk" on their client: the sign goes straight into its marker table, off whoever
// held it, without the sim's doing.
internal static class PlayerMacro
{
    // What "/mk attack <me>" would give now: the lowest of the numbered signs nobody holds.
    public static Sign? NextFree(params Sign[] numbered)
        => numbered.Where(s => Natives.Markings.SignTarget(s) == 0).Select(s => (Sign?)s).FirstOrDefault();

    public static void Press(SimCharacter me, Sign sign) => ((FakeMarkings)Natives.Markings).PlayerSign(sign, me.EntityId);
}
