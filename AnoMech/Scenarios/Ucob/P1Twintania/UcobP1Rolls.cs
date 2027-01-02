using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios.Rolls;

namespace AnoMech.Scenarios.Ucob.P1Twintania;

// When Twintania crosses 74% and 44%: the times her loop gives way to the next one, each with its
// weight.
public sealed record P1Pace(float SeventyFour, float FortyFour) : IRollValue
{
    public string Label => $"74% at {SeventyFour:0.0}s, 44% at {FortyFour:0.0}s";

    public static readonly IReadOnlyList<(P1Pace Pace, int Weight)> All =
    [
        (new(20.3f, 61.9f), 62),
        (new(20.3f, 65.0f), 150),
        (new(20.3f, 66.2f), 33),
        (new(20.3f, 67.4f), 25),
        (new(26.8f, 62.3f), 288),
        (new(26.8f, 63.1f), 203),
        (new(26.8f, 63.9f), 512),
        (new(26.8f, 68.4f), 8709),
        (new(26.8f, 71.5f), 5835),
        (new(26.8f, 72.8f), 434),
        (new(26.8f, 73.8f), 229),
        (new(26.8f, 74.8f), 110),
        (new(26.8f, 75.8f), 62),
        (new(26.8f, 78.7f), 37),
        (new(30.0f, 71.5f), 718),
        (new(30.0f, 74.7f), 718),
        (new(30.0f, 76.0f), 99),
        (new(30.0f, 77.1f), 59),
        (new(30.0f, 78.0f), 39),
        (new(30.0f, 79.0f), 26),
        (new(38.2f, 75.3f), 22),
        (new(38.2f, 79.8f), 179),
        (new(38.2f, 82.9f), 58),
        (new(41.1f, 76.5f), 60),
        (new(41.1f, 82.6f), 36),
    ];

    // The likeliest pace.
    public static P1Pace Typical => All.MaxBy(p => p.Weight).Pace;
}

public sealed class UcobP1Rolls : RollsDefinition<UcobP1Rolls>
{
    public const int MaxFireballs = 6;
    public const int MaxGenerates = 8;
    public const int MaxTwisters = 6;

    public static readonly Choice<P1Pace> Pace =
        Roll.OneOf([.. P1Pace.All.Select(p => p.Pace)]).Ui("Pace").Weighted(pace => P1Pace.All.First(p => p.Pace == pace).Weight);

    // Index into NonTanks, one per Fireball in fight order.
    public static readonly Repeated<int> Fireballs = Roll.Repeat(MaxFireballs, Roll.OneOf(0, 1, 2, 3, 4, 5));

    // Index into DpsOrders, one per Generate: its targets are the first DPS seats in that order.
    public static readonly Repeated<int> Generates = Roll.Repeat(MaxGenerates, Roll.OneOf([.. Enumerable.Range(0, 24)]));

    // Index into TwisterPicks, one per Twister: the four seats a twister rises under.
    public static readonly Repeated<int> Twisters = Roll.Repeat(MaxTwisters, Roll.OneOf([.. Enumerable.Range(0, 70)]));

    public static readonly IReadOnlyList<PartyRole> NonTanks =
        [PartyRole.RegenHealer, PartyRole.ShieldHealer, PartyRole.MeleeDpsA, PartyRole.MeleeDpsB, PartyRole.PhysRangedDps, PartyRole.CasterDps];

    private static readonly PartyRole[] Dps = [PartyRole.MeleeDpsA, PartyRole.MeleeDpsB, PartyRole.PhysRangedDps, PartyRole.CasterDps];

    public static readonly IReadOnlyList<IReadOnlyList<PartyRole>> DpsOrders = [.. Permutations(Dps)];

    public static readonly IReadOnlyList<IReadOnlyList<PartyRole>> TwisterPicks =
        [.. Combinations(Enumerable.Range(0, 8).Select(i => (PartyRole)i).ToList(), 4)];

    private static IEnumerable<IReadOnlyList<PartyRole>> Permutations(IReadOnlyList<PartyRole> items)
        => items.Count == 1 ? [items] : items.SelectMany(first => Permutations(items.Where(i => i != first).ToList()).Select(rest => (IReadOnlyList<PartyRole>)[first, .. rest]));

    private static IEnumerable<IReadOnlyList<PartyRole>> Combinations(IReadOnlyList<PartyRole> items, int k)
        => k == 0 ? [[]] : items.Count < k ? [] :
            Combinations(items.Skip(1).ToList(), k - 1).Select(rest => (IReadOnlyList<PartyRole>)[items[0], .. rest])
                .Concat(Combinations(items.Skip(1).ToList(), k));
}

public static class UcobP1RollsExtensions
{
    extension(Rolls<UcobP1Rolls> rolls)
    {
        public P1Pace Pace => rolls.Get(UcobP1Rolls.Pace);

        public PartyRole FireballTarget(int n) => UcobP1Rolls.NonTanks[rolls.Get(UcobP1Rolls.Fireballs)[n % UcobP1Rolls.MaxFireballs]];

        // The DPS seats a Generate marks; never the third healer's seat.
        public IReadOnlyList<PartyRole> GenerateTargets(int n, int count, PartyRole? thirdHealer)
            => UcobP1Rolls.DpsOrders[rolls.Get(UcobP1Rolls.Generates)[n % UcobP1Rolls.MaxGenerates]].Where(r => r != thirdHealer).Take(count).ToList();

        public IReadOnlyList<PartyRole> TwisterTargets(int n) => UcobP1Rolls.TwisterPicks[rolls.Get(UcobP1Rolls.Twisters)[n % UcobP1Rolls.MaxTwisters]];
    }
}
