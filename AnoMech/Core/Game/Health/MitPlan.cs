using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.Game.Health;

// A hit of a scenario as it always comes: when it lands, on the clock of its whole run, and on how many. Lead: how
// long before that it is decided what it does to them. InTurns: one of a quick series that everyone takes once.
// Aside: from somebody else than the boss the party is on, so what weakens that one is no use for it.
public sealed record KnownHit(float At, uint ActionId, int Struck, float Lead = 0f, bool TanksOnly = false, float Share = 1f, bool InTurns = false, bool Aside = false)
{
    public float Decided => At - Lead;
}

// A tank's hit as this run has it. Instead: what they press where the sheet has them invulnerable for it and this run doesn't.
// Also: what they press for it on top of the sheet, which has it on somebody else or taken in another way.
// First: what it needs goes ahead of anything they would want the same button for.
public readonly record struct TankHit(uint ActionId, float At, PartyRole Seat, IReadOnlyList<MitButton>? Instead = null, IReadOnlyList<MitButton>? Also = null, bool First = false, IReadOnlyList<MitButton>? Only = null);

// How many clears of each region, that have someone for it, have it up on that hit. Nan: nobody counted.
public readonly record struct Clears(float Na, float Eu, float Jp)
{
    public float In(MitRegion region) => region switch { MitRegion.Na => Na, MitRegion.Eu => Eu, _ => Jp };
}

public enum MitRegion { Na, Eu, Jp }

// Seat: whose it is where two could. Early: how long before the hit is decided they press it. Extra: not on the sheet, and
// what many groups press there all the same. Instead: in place of the sheet's invulnerability, ahead of anything it is wanted for later.
// First: the sheet's own line, ahead in the same way. Swift: cast on the run, with Swiftcast kept for it.
public sealed record MitLine(MitButton Button, Clears Clears, PartyRole? Seat = null, float Early = 3f, bool Extra = false, bool Instead = false, bool First = false, bool Swift = false);

// One hit of the plan: the Nth of any of these actions in the scenario's whole run.
public sealed record MitRow(string Hit, uint[] Actions, int Nth, params MitLine[] Lines)
{
    // "Thunder III 1, second" in the middle of a sentence: the second of Thunder III 1.
    public string InWords => Hit.LastIndexOf(", ", System.StringComparison.Ordinal) is > 0 and var comma && Hit[(comma + 2)..] is var which
        && (which.StartsWith("first") || which.StartsWith("second")) && !which.EndsWith(" two") ? $"the {which} of {Hit[..comma]}" : Hit;

    public KnownHit? In(IReadOnlyList<KnownHit> known)
    {
        var last = float.MinValue;
        var nth = 0;
        foreach (var hit in known.Where(h => Actions.Contains(h.ActionId)).OrderBy(h => h.At))
        {
            if (hit.At - last > SameHit && ++nth == Nth) return hit;
            last = hit.At;
        }
        return null;
    }

    // Hits closer than this are one to be ready for.
    public const float SameHit = 1.3f;
}

// A mit sheet as groups of a region play it. Rows: by the scenario's own name.
public sealed record MitPlan(MitRegion Region, string Name, string Link, IReadOnlyDictionary<string, IReadOnlyList<MitRow>> Rows)
{
    // Fewer groups than this have it there: it helps, and nobody has to.
    public const float RequiredFrom = 0.70f;

    // As it is saved and sent.
    public string Id { get; } = $"{Region} {Name}";

    public IReadOnlyList<MitRow> Of(string scenario) => Rows.GetValueOrDefault(scenario) ?? [];

    private const float SameTime = 1.5f, SameRound = 20f;

    // As this run has the tanks: what the one hit presses for themself goes with the hit, an invulnerability only where they use one.
    public IReadOnlyList<MitRow> Of(IScenario scenario) => Of(scenario.Name, scenario.RolledTankHits, scenario.KnownHits);

    public IReadOnlyList<MitRow> Of(string scenario, IReadOnlyList<TankHit> rolled, IReadOnlyList<KnownHit>? known)
    {
        var rows = Of(scenario);
        if (rolled.Count == 0 || known is null) return rows;
        return rows.Select(row => row.In(known) is { } hit && rolled.Where(r => row.Actions.Contains(r.ActionId) && System.MathF.Abs(r.At - hit.At) < SameRound).ToList() is { Count: > 0 } takers
            ? WithMore(row with { Lines = row.Lines.SelectMany(l => InThisRun(l, row, hit.At, takers)).ToArray() }, takers.Where(t => System.MathF.Abs(t.At - hit.At) < SameTime)) : row).ToList();
    }

    private static MitRow WithMore(MitRow row, IEnumerable<TankHit> takers)
    {
        var more = takers.Where(t => t.Also is not null).SelectMany(t => t.Also!.Select(b => (Button: b, t.Seat))).Distinct().Where(m => !row.Lines.Any(l => l.Button == m.Button && l.Seat == m.Seat))
            .Select(m => new MitLine(m.Button, new(float.NaN, float.NaN, float.NaN), m.Seat, Instead: true)).ToArray();
        return more.Length == 0 ? row : row with { Lines = [.. row.Lines, .. more] };
    }

    private static IEnumerable<MitLine> InThisRun(MitLine line, MitRow row, float at, List<TankHit> takers)
    {
        if (line.Button.Reach != MitReach.Self || line.Seat is not { } was || !was.IsTank()) return [line];
        var own = takers.Where(t => t.Seat == was).ToList();
        if (own.Count == 0)
        {
            own = takers.Where(t => System.MathF.Abs(t.At - at) < SameTime && !row.Lines.Any(o => o.Button == line.Button && o.Seat == t.Seat)).Take(1).ToList();
            if (own.Count == 0) return [];
        }
        if (own[0].Only is { } only && line.Button != MitButton.Invulnerability && !only.Contains(line.Button)) return [];
        if (own[0].Instead is not { } instead || line.Button != MitButton.Invulnerability) return [line with { Seat = own[0].Seat, First = own[0].First }];
        return instead.Where(b => !row.Lines.Any(l => l.Button == b && l.Seat == own[0].Seat)).Select(b => new MitLine(b, new(float.NaN, float.NaN, float.NaN), own[0].Seat, Instead: true));
    }

    // Most groups have it there.
    public bool Usual(MitLine line) => !line.Extra && !line.Instead && !line.Button.IsHeal && line.Clears.In(Region) >= RequiredFrom;

    // How people heal is up to them.
    public bool Requires(MitLine line) => Usual(line) && !line.Button.OnlyHeals;
}

public static class MitPlans
{
    public static MitRegion RegionOf(IScenarioAi? strat) => strat?.Group switch { "EU" => MitRegion.Eu, "JP" => MitRegion.Jp, _ => MitRegion.Na };

    // That region's first.
    public static List<MitPlan> For(IZone zone, MitRegion region) => zone.MitPlans.OrderBy(p => p.Region != region).ToList();

    // The one picked for that zone and region, else the one most groups there use.
    public static MitPlan? Chosen(IZone zone, MitRegion region)
    {
        var picked = Plugin.Multiplayer?.HostMitSheet ?? Plugin.Config.MitSheets.GetValueOrDefault(Key(zone, region));
        MitPlan? first = null;
        foreach (var plan in zone.MitPlans)
        {
            if (plan.Id == picked) return plan;
            if (first is null || first.Region != region && plan.Region == region) first = plan;
        }
        return first;
    }

    public static string Key(IZone zone, MitRegion region) => $"{zone.GetType().Name}:{region}";
}
