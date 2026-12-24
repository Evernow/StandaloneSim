using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Core.Game.Review;

// Sentences that read right for whoever is looking: a review's text names seats by token, and Render
// turns those into "you" for the viewer and "Melee 1 (Dragoon)" for everyone else. Several seats in
// one token read as a list.
public static partial class Voice
{
    public static string You(params IEnumerable<PartyRole> who) => $"{{{Ids(who)}}}";
    public static string Your(params IEnumerable<PartyRole> who) => $"{{{Ids(who)}:'s}}";
    public static string They(params IEnumerable<PartyRole> who) => $"{{{Ids(who)}:they}}";
    public static string Them(params IEnumerable<PartyRole> who) => $"{{{Ids(who)}:them}}";
    public static string Their(params IEnumerable<PartyRole> who) => $"{{{Ids(who)}:their}}";

    // Agrees with You or They: "you were", "Melee 1 was". They takes the first form for everyone.
    public static string Verb(IEnumerable<PartyRole> who, string plural, string singular) => $"{{{Ids(who)}|{plural}|{singular}}}";
    public static string Verb(PartyRole who, string plural, string singular) => Verb([who], plural, singular);
    public static string Was(params IEnumerable<PartyRole> who) => Verb(who, "were", "was");

    private static string Ids(IEnumerable<PartyRole> who) => string.Join(",", who.Select(r => (int)r));

    public static string Render(string template, PartyRole viewer, IReadOnlyList<PullSeat?> seats)
        => SentenceStart().Replace(Token().Replace(template, m => Fill(m, viewer, seats)), m => m.Value.ToUpperInvariant());

    private static string Fill(Match token, PartyRole viewer, IReadOnlyList<PullSeat?> seats)
    {
        var who = token.Groups["who"].Value.Split(',').Select(id => (PartyRole)int.Parse(id)).ToList();
        var you = who.Contains(viewer);
        if (token.Groups["plural"].Success) return token.Groups[you || who.Count > 1 ? "plural" : "singular"].Value;
        return token.Groups["form"].Value switch
        {
            "'s" => you ? Join([.. Others(who, viewer, seats), "your"]) : Join(Others(who, viewer, seats)) + "'s",
            "they" => you ? "you" : "they",
            "them" => you ? "you" : "them",
            "their" => you ? "your" : "their",
            _ => Join(you ? ["you", .. Others(who, viewer, seats)] : Others(who, viewer, seats)),
        };
    }

    // Past this many, a list is a count.
    private const int NamesAtMost = 4;

    private static List<string> Others(List<PartyRole> who, PartyRole viewer, IReadOnlyList<PullSeat?> seats)
        => who.Count(r => r != viewer) is > NamesAtMost and var others ? [who.Contains(viewer) ? $"{others} others" : $"{others} people"]
            : who.Where(r => r != viewer).Select(r => (r is PartyRole.MainTank or PartyRole.OffTank ? "the " : "") + Name(r, seats)).ToList();

    public static string Join(IReadOnlyList<string> names) => names.Count switch
    {
        0 => "nobody",
        1 => names[0],
        _ => $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]}",
    };

    public static string Name(PartyRole role, IReadOnlyList<PullSeat?> seats)
        => seats[(int)role]?.Name is { Length: > 0 } name ? $"{RoleName(role)} ({name})" : RoleName(role);

    public static string RoleName(PartyRole role) => role switch
    {
        PartyRole.MainTank => "Main Tank",
        PartyRole.OffTank => "Off Tank",
        PartyRole.RegenHealer => "Healer 1",
        PartyRole.ShieldHealer => "Healer 2",
        PartyRole.MeleeDpsA => "Melee 1",
        PartyRole.MeleeDpsB => "Melee 2",
        PartyRole.PhysRangedDps => "Ranged 1",
        _ => "Ranged 2",
    };

    // Clockwise from north.
    public static IReadOnlyList<string> Octants { get; } = ["north", "northeast", "east", "southeast", "south", "southwest", "west", "northwest"];

    // "Attack 1"
    public static string SignName(Sign sign) => TrailingNumber().Replace(sign.ToString(), " $0");

    public static string ShortName(PartyRole role) => role switch
    {
        PartyRole.MainTank => "MT",
        PartyRole.OffTank => "OT",
        PartyRole.RegenHealer => "H1",
        PartyRole.ShieldHealer => "H2",
        PartyRole.MeleeDpsA => "M1",
        PartyRole.MeleeDpsB => "M2",
        PartyRole.PhysRangedDps => "R1",
        _ => "R2",
    };

    [GeneratedRegex(@"\d+$")]
    private static partial Regex TrailingNumber();

    [GeneratedRegex(@"\{(?<who>[0-7](,[0-7])*)(:(?<form>'s|they|them|their)|\|(?<plural>[^|}]*)\|(?<singular>[^}]*))?\}")]
    private static partial Regex Token();

    [GeneratedRegex(@"(?<=^|[.?!] )\p{Ll}")]
    private static partial Regex SentenceStart();
}
