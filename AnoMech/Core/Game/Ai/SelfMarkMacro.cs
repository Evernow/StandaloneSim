using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.Game.Ai;

// One job of a sign's holder, up to `Until` on the run's clock. GivesTo: whose turn it is after.
public sealed record SelfMarkJob(string What, float Until, string? How = null, Sign? GivesTo = null);

// One numbered sign, and its holder's jobs in order.
public sealed record SelfMark(Sign Sign, IReadOnlyList<SelfMarkJob> Jobs);

// A debuff that tells its holder which macro is theirs. Seconds: the time it is given for, where one
// debuff comes in several lengths.
public sealed record SelfMarkDebuff(ushort StatusId, float? Seconds = null);

// The numbered signs one self-mark macro hands out, lowest first: the word "attack" takes Attack 1,
// or the lowest number nobody holds yet. Dps: only for DPS, or only for the others. At: no debuff tells
// whose it is, but standing here once the macros are pressed.
public sealed record SelfMarkFamily(string Holders, string Word, IReadOnlyList<SelfMarkDebuff> Debuffs, IReadOnlyList<SelfMark> Marks, bool? Dps = null, Vector3? At = null);

// Tether: the color of the tether that tells those signs' spots.
public sealed record SelfMarkNote(IReadOnlyList<Sign> Signs, string Text, Vector3? Tether = null);

// How the settings panel shows what the signs are for.
public abstract record SelfMarkPicture;

// Who holds each hit: a set's tethers in the order they are counted, each with its holder hit by hit.
public sealed record SelfMarkHits(string CountedFrom, string Opening, IReadOnlyList<SelfMarkNote> OpeningNotes, IReadOnlyList<SelfMarkSet> Sets) : SelfMarkPicture;
public sealed record SelfMarkSet(string Name, IReadOnlyList<IReadOnlyList<Sign>> Tethers, string? LastNote = null);

// Which way each sign goes, in eighths of a turn clockwise from `North`.
public sealed record SelfMarkSpots(string North, IReadOnlyDictionary<Sign, int> Clocks, IReadOnlyList<SelfMarkNote> Notes) : SelfMarkPicture;

// What the strat wants of a player now: the macro of the debuff they got, or of where they stand,
// pressed, or the job of the sign they hold.
public sealed record SelfMarkPrompt(SelfMarkFamily? Press = null, SelfMarkDebuff? Debuff = null, SelfMark? Mark = null, SelfMarkJob? Job = null);

// A strat whose players mark themselves with a macro once their debuffs show. The settings panel
// lists what its bots expect; null for a strat that marks nobody.
public interface ISelfMarkingStrat
{
    SelfMarkMacro? SelfMarks { get; }
}

// Everyone presses the macro of the debuff they got, in no set order, so a family's numbers go in
// the order its holders pressed. A bot presses its own and a person theirs; both go by the signs on
// the client's marker table, so a sign somebody took, or placed wrong, counts as it stands.
// `lastCall`: when whoever still has no sign is given the next free one of their family. Where macros
// go by place, `debuffsShowAt` is when everyone is at theirs.
public sealed class SelfMarkMacro(float debuffsShowAt, float lastCall, SelfMarkPicture picture, params SelfMarkFamily[] families)
{
    private const float FirstPressEarliest = 1f;
    private const float FirstPressLatest = 2f;
    private const float GapBetweenPressesShortest = 0.3f;
    private const float GapBetweenPressesLongest = 1f;
    // How far a debuff's time on screen may be off the time it was given for.
    private const float DebuffSecondsTolerance = 3f;
    private const float StandsWithin = 6f;

    public IReadOnlyList<SelfMarkFamily> Families => families;
    public SelfMarkPicture Picture => picture;
    public bool GoesByPlace => families.Any(f => f.At is not null);

    public SelfMark? Mark(Sign sign) => families.SelectMany(f => f.Marks).FirstOrDefault(m => m.Sign == sign);

    // At the last call a bot whose sign was taken presses again; a person's sign stays, the wrong one
    // too. Returns the order everyone presses in: `pressOrder`, or the one rolled here.
    public IReadOnlyList<PartyRole> PressAll(SimWorld world, Func<PartyRole, SelfMarkFamily?> familyOf, string stream, IReadOnlyList<PartyRole>? pressOrder = null)
    {
        var reactions = world.Stream(stream);
        var pressIn = debuffsShowAt + Between(reactions, FirstPressEarliest, FirstPressLatest);
        var rolled = reactions.Shuffle(Enum.GetValues<PartyRole>());
        var order = pressOrder ?? rolled;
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
        return order;
    }

    // Read off this client's own screen, so a guest is told the same as the host. Null while there is
    // nothing to do: no debuff yet, or the sign's last job done.
    public SelfMarkPrompt? PromptFor(SimCharacter me, PartyRole role, Sign? sign, float elapsed)
    {
        if (!me.IsAlive()) return null;
        if (sign is { } held && Mark(held) is { } mark)
            return mark.Jobs.FirstOrDefault(j => elapsed < j.Until) is { } job ? new SelfMarkPrompt(Mark: mark, Job: job) : null;
        foreach (var family in families.Where(f => (f.Dps ?? role.IsDps()) == role.IsDps() && elapsed < f.Marks.Max(m => m.Jobs[^1].Until)))
            if (family.Debuffs.FirstOrDefault(d => Shows(me, d, elapsed)) is { } debuff)
                return new SelfMarkPrompt(family, debuff);
        return elapsed >= debuffsShowAt && elapsed < lastCall && families.Where(f => f.At is not null).MinBy(f => Apart(f, me)) is { } nearest && Apart(nearest, me) < StandsWithin
            ? new SelfMarkPrompt(nearest)
            : null;
    }

    private static float Apart(SelfMarkFamily family, SimCharacter me) => Vector2.Distance(new(me.Position.X, me.Position.Z), new(family.At!.Value.X, family.At.Value.Z));

    private bool Shows(SimCharacter me, SelfMarkDebuff debuff, float elapsed)
        => me.ShownStatus(debuff.StatusId) is { } shown
           && (debuff.Seconds is not { } given || MathF.Abs(MathF.Abs(shown.RemainingTime) + elapsed - debuffsShowAt - given) < DebuffSecondsTolerance);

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
