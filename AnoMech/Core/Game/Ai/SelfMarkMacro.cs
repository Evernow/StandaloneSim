using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.Game.Ai;

// One numbered sign, and what its holder does, a line per step, as the settings panel words it.
public sealed record SelfMark(Sign Sign, IReadOnlyList<string> Takes);

// The numbered signs one self-mark macro hands out, lowest first: "/mk attack <me>" takes Attack 1,
// or the lowest number nobody holds yet.
public sealed record SelfMarkFamily(string Holders, string Command, IReadOnlyList<SelfMark> Marks);

// A strat whose players mark themselves with a macro once their debuffs show. The settings panel
// lists what its bots expect; null for a strat that marks nobody.
public interface ISelfMarkingStrat
{
    SelfMarkMacro? SelfMarks { get; }
}

// Everyone presses the macro of the debuff they got, in no set order, so a family's numbers go in
// the order its holders pressed. A bot presses its own and a person theirs; both go by the signs on
// the client's marker table, so a sign somebody took, or placed wrong, counts as it stands.
public sealed class SelfMarkMacro(params SelfMarkFamily[] families)
{
    private const float FirstPressEarliest = 1f;
    private const float FirstPressLatest = 2f;
    private const float GapBetweenPressesShortest = 0.3f;
    private const float GapBetweenPressesLongest = 1f;

    public IReadOnlyList<SelfMarkFamily> Families => families;

    // `lastCall`: when whoever still has no sign is given the next free one of their family. A bot
    // whose sign was taken presses again then; a person's sign stays, the wrong one too.
    public void PressAll(SimWorld world, float debuffsShowIn, float lastCall, Func<PartyRole, SelfMarkFamily?> familyOf, string stream)
    {
        var reactions = world.Stream(stream);
        var pressIn = debuffsShowIn + Between(reactions, FirstPressEarliest, FirstPressLatest);
        var order = reactions.Shuffle(Enum.GetValues<PartyRole>());
        foreach (var role in order)
        {
            world.Events.Add(pressIn, () =>
            {
                if (world.Party.Get(role) is { } member && world.Party.IsBotDriven(member)) Press(world, member, familyOf(role));
            });
            pressIn += Between(reactions, GapBetweenPressesShortest, GapBetweenPressesLongest);
        }
        world.Events.Add(lastCall, () =>
        {
            foreach (var role in order)
                if (world.Party.Get(role) is { } member && (world.Party.IsBotDriven(member) || world.Party.SignOn(member) is null))
                    Press(world, member, familyOf(role));
        });
    }

    // Who the party list shows with the family's `number` (1-based); null for nobody.
    public static PartyRole? HolderOf(SimWorld world, SelfMarkFamily family, int number)
        => (world.Party.MarkedWith(family.Marks[number - 1].Sign) as ISimPartyMember)?.Role;

    private static void Press(SimWorld world, SimCharacter member, SelfMarkFamily? family)
    {
        if (family is null || !member.IsAlive() || family.Marks.Any(m => world.Party.SignOn(member) == m.Sign)) return;
        if (family.Marks.FirstOrDefault(m => world.Party.IsSignFree(m.Sign)) is { } next) world.Party.Mark(next.Sign, member);
    }

    private static float Between(Rng rng, float shortest, float longest) => shortest + rng.NextSingle() * (longest - shortest);
}
