using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.Game.Ai;

// The numbered signs one self-mark macro hands out, lowest first: "/mk attack <me>" takes Attack 1,
// or the lowest number nobody holds yet.
public sealed record SelfMarkFamily(string Holders, IReadOnlyList<Sign> Signs);

// A strat whose players mark themselves with a macro once their debuffs show. The settings panel
// lists what its bots expect; null for a strat that marks nobody.
public interface ISelfMarkingStrat
{
    SelfMarkMacro? SelfMarks { get; }
}

// Everyone presses their self-mark macro in no set order, so a family's numbers go in the order its
// holders pressed. Each press and each read go by the signs the party list shows.
public sealed class SelfMarkMacro(params SelfMarkFamily[] families)
{
    private const float FirstPressEarliest = 1f;
    private const float FirstPressLatest = 2f;
    private const float GapBetweenPressesShortest = 0.3f;
    private const float GapBetweenPressesLongest = 1f;

    public IReadOnlyList<SelfMarkFamily> Families => families;

    // Every seat presses, the player's included: the sim places the player's mark on their turn.
    // Returns the press order for the run's state to carry: a replay passes the host's back in, so
    // every client hands out the same numbers.
    public IReadOnlyList<PartyRole> PressAll(SimWorld world, float debuffsShowIn, Func<PartyRole, SelfMarkFamily?> familyOf, string stream,
        IReadOnlyList<PartyRole>? hostOrder)
    {
        var reactions = world.Stream(stream);
        var pressIn = debuffsShowIn + Between(reactions, FirstPressEarliest, FirstPressLatest);
        var rolled = reactions.Shuffle(Enum.GetValues<PartyRole>());
        var order = hostOrder ?? rolled;
        foreach (var role in order)
        {
            world.Events.Add(pressIn, () => Press(world, role, familyOf(role)));
            pressIn += Between(reactions, GapBetweenPressesShortest, GapBetweenPressesLongest);
        }
        return order;
    }

    public static bool IsWholeParty(IReadOnlyList<PartyRole>? order)
        => order is { Count: 8 } && order.All(Enum.IsDefined) && order.Distinct().Count() == 8;

    // 1-based; null while the role's seat shows none of the family's signs.
    public static int? Number(SimWorld world, PartyRole role, SelfMarkFamily family)
    {
        if (world.Party.Get(role) is not { } member || world.Party.SignOn(member) is not { } sign) return null;
        var index = family.Signs.ToList().IndexOf(sign);
        return index < 0 ? null : index + 1;
    }

    private static void Press(SimWorld world, PartyRole role, SelfMarkFamily? family)
    {
        if (family is null || world.Party.Get(role) is not { } member || !member.IsAlive()) return;
        foreach (var sign in family.Signs)
            if (world.Party.MarkedWith(sign) is null)
            {
                world.Party.Mark(sign, member);
                return;
            }
    }

    private static float Between(Rng rng, float shortest, float longest) => shortest + rng.NextSingle() * (longest - shortest);
}
