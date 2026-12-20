using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Tests;

// The client builds a human model (ModelChara Type 1) from the spawn's customize bytes; given none, it
// draws a bare default body in its place.
internal static class DefaultBody
{
    private const byte HumanModelType = 1;

    // The NPCs this client draws that way now.
    public static IEnumerable<FakeCharacter> Drawn(FakeBattleCharas fake)
        => fake.LiveNpcs.Where(npc => npc.IsDrawObjectVisible && Shows(npc));

    public static bool Shows(FakeCharacter npc)
    {
        if (Natives.Data.ModelChara(npc.ModelCharaId) is not { Type: HumanModelType }) return false;
        // Byte 0 is the race.
        return npc.Appearance?.Customize is not { Length: > 0 } customize || customize[0] == 0;
    }
}
