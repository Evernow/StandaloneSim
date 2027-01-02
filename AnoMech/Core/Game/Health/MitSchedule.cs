using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.Game.Health;

// One line of the plan, given to someone. At: when the first of its presses goes, before the start where the hit comes too soon.
// StillUp: nothing to press, it is up from an earlier hit. Fits: its recast allows it.
public sealed record MitPress(MitRow Row, MitLine Line, PartyRole Seat, JobId Job, float At, float HitAt, bool Required, bool StillUp, bool Fits)
{
    // The first of the button's presses that is needed: Seraph has two Consolations.
    public int From { get; init; }
    // Seconds more than usual between the first press and the second.
    public float Waits { get; init; }
}

// Who of a party presses what of a plan, and when: what has to be there first, then what else everyone's recasts
// leave room for, the most common first.
public static class MitSchedule
{
    private const float SheetFirst = 1f, Rare = 0.15f, Barely = 0.3f, OwnBefore = 1.6f, AnimationGap = 0.8f, ChainGap = 1.7f;
    // Up to the hit with this much to spare, and a recast done this late is still in time.
    private const float Spare = 1.5f, RecastSlack = 2f, Latest = 1.2f, ShieldGap = 0.7f, VeilGap = 0.4f, SeraphStays = 21f, SeraphAnswers = 1.8f, SeraphEarly = 14f;
    private const float JustLate = 1.5f, InTime = 1.4f;
    // From the summon to the first order she is free for, and what a bot waits between two presses anyway.
    private const float SeraphSettles = 4f, BetweenPresses = 0.75f;
    private const uint SummonSeraph = 16545;
    private static readonly MitButton[] TakenOff = [MitButton.BigMitigation, MitButton.ExtraMitigation, MitButton.ShortMitigation];

    // Early: how long before its hit a line goes; the usual time where null.
    public static List<MitPress> Of(MitPlan plan, IReadOnlyList<MitRow> rows, IReadOnlyList<KnownHit> known, IReadOnlyList<(PartyRole Seat, JobId Job)> party, int level,
        float startsAt = 0f, Func<MitLine, float>? early = null)
    {
        var presses = new List<MitPress>();
        var offered = new HashSet<MitLine>(ReferenceEqualityComparer.Instance);
        var timed = rows.Select(r => (Row: r, At: r.In(known)?.Decided)).Where(r => r.At >= startsAt).Select(r => (r.Row, At: r.At!.Value)).ToList();
        foreach (var ahead in new[] { true, false })
            foreach (var (row, at) in timed)
            {
                var stacked = new Dictionary<PartyRole, int>();
                foreach (var line in row.Lines.Where(l => ahead ? (l.Instead || l.First) && offered.Add(l) : plan.Usual(l) && !l.First)) Give(row, line, at, stacked, required: plan.Usual(line));
            }
        foreach (var (row, at, line) in timed.SelectMany(r => r.Row.Lines.Where(l => !plan.Usual(l)).Select(l => (r.Row, r.At, Line: l)))
                     .OrderByDescending(x => Rank(x.Line)))
            Offer(row, line, at);
        foreach (var shake in presses.Where(p => p is { Job: JobId.Warrior, StillUp: false } && p.Line.Button == MitButton.TankParty).ToList()) TakesOff(shake);
        return presses;

        float Rank(MitLine line) => (line.Clears.In(plan.Region) is var share && float.IsNaN(share) ? 0f : share) + (line.Extra || line.Clears.In(plan.Region) < Rare ? 0f : SheetFirst);

        // One press that is still up for a later hit goes off for the first it is for, unless a hit more people press it for would then go without.
        void Offer(MitRow row, MitLine line, float at)
        {
            if (!offered.Add(line)) return;
            var button = line.Button;
            if (button.Reach is MitReach.Party or MitReach.Boss && !button.IsHeal && !button.IsShield)
                foreach (var (sooner, its, theirs) in timed.Where(r => r.At < at - MitRow.SameHit && r.At > at - button.SecondsAt(level) + Spare + Latest)
                             .SelectMany(r => r.Row.Lines.Where(l => l.Button == button && !plan.Usual(l) && (l.Seat is null || line.Seat is null || l.Seat == line.Seat)).Select(l => (r.Row, r.At, Line: l))).OrderBy(r => r.At).ToList())
                    if (!Robs(theirs, its, at)) Offer(sooner, theirs, its);
            Give(row, line, at, [], required: false);
        }

        bool Robs(MitLine sooner, float its, float at)
        {
            if (party.FirstOrDefault(p => Has(sooner.Button, p.Job, level)) is not { Job: not 0 and var job }) return false;
            var between = Between(job, level, MitButton.AtLevel(sooner.Button.ActionOf((byte)job), level)) - RecastSlack;
            return timed.Any(r => MathF.Abs(r.At - its) < between && MathF.Abs(r.At - at) >= between
                && r.Row.Lines.Any(l => l.Button == sooner.Button && !plan.Usual(l) && !offered.Contains(l) && Rank(l) > Rank(sooner)));
        }

        void Give(MitRow row, MitLine line, float at, Dictionary<PartyRole, int> stacked, bool required)
        {
            var button = line.Button;
            var own = button.Reach is not (MitReach.Party or MitReach.Boss);
            var holders = party.Where(p => Has(button, p.Job, level)).ToList();
            if (line.Seat is { } seat && holders.Any(p => p.Seat == seat))
                holders = own || !required ? holders.Where(p => p.Seat == seat).ToList() : holders.OrderBy(p => p.Seat != seat).ToList();
            if (holders.Count == 0) return;
            bool Lasts(MitPress p) => p.Line.Button == button && p.HitAt < at && p.At + button.SecondsAt(level) - (button.Reach == MitReach.Self ? Barely : Spare) >= at && !p.StillUp;
            var before = presses.FirstOrDefault(p => Lasts(p) && (!own || holders.Any(h => h.Seat == p.Seat)));
            // A shield is gone once hit.
            var again = before is null || button.IsShield;
            var pick = again ? holders.Cast<(PartyRole Seat, JobId Job)?>().FirstOrDefault(h => HasRoom(h!.Value.Seat, h.Value.Job, button, at, at - Early(line) - (button.Presses[h.Value.Job].Length - 1) * ChainGap)) : null;
            var waits = 0f;
            if (pick is null && button == MitButton.Consolation) (pick, waits) = SeraphSooner(holders, at);
            var second = pick is null ? holders.Where(h => Second(h.Seat, button, at)).Cast<(PartyRole Seat, JobId Job)?>().FirstOrDefault() : null;
            if (pick is null && second is null && before is not null)
            {
                presses.Add(before with { Row = row, Line = line, HitAt = at, Required = required && !button.OnlyHeals, StillUp = true });
                return;
            }
            if (pick is null && second is null && !required) return;
            var (role, job) = pick ?? second ?? holders[0];
            var ahead = Early(line);
            if (!button.IsHeal) ahead = Math.Clamp(ahead, Latest, button.SecondsAt(level) - 2f);
            // Several of one's own for the same hit go off one after the other, the last in time to count.
            // An invulnerability is often meant for two hits it only just spans: never earlier than people press it.
            if (own && button != MitButton.Invulnerability) ahead = MathF.Max(ahead, OwnBefore + AnimationGap * (stacked[role] = stacked.GetValueOrDefault(role) + 1));
            if (button.Reach == MitReach.Self && button != MitButton.Invulnerability)
            {
                var spans = at + button.SecondsAt(level) - Barely;
                var next = timed.Where(r => r.At > at + MitRow.SameHit && r.At < spans - Latest && r.Row.Lines.Any(l => l.Button == button && (l.Seat is null || l.Seat == role) && (!required || plan.Usual(l)))).Select(r => r.At).DefaultIfEmpty(0f).Max();
                if (next > 0f) ahead = MathF.Max(Latest, MathF.Min(ahead, spans - next));
            }
            if (!own && !button.IsHeal && !button.IsShield)
            {
                var lasts = button.SecondsAt(level) - Spare;
                // As late as it takes to reach the next hit it is for as well, and not on top of another's of the same.
                var next = timed.Where(r => r.At > at + MitRow.SameHit && r.At < at + lasts - Latest && r.Row.Lines.Any(l => l.Button == button && (!required || plan.Usual(l)))).Select(r => r.At).DefaultIfEmpty(0f).Max();
                var other = presses.Where(p => p.Line.Button == button && p.Seat != role && !p.StillUp && p.At < at - ahead).Select(p => p.At + button.SecondsAt(level)).DefaultIfEmpty(0f).Max();
                ahead = MathF.Max(Latest, MathF.Min(ahead, MathF.Min(next > 0f ? at + lasts - next : ahead, other > 0f ? at - other : ahead)));
                // Just too late for a hit on everyone before it: up in time for that one too, if it still lasts.
                var missed = known.Where(h => h is { TanksOnly: false, Struck: >= 4, Share: >= 0.99f } && !(h.Aside && button.Reach == MitReach.Boss) && h.At < at - MitRow.SameHit && h.Decided - (at - ahead) is > -JustLate and < InTime).Select(h => h.Decided).DefaultIfEmpty(0f).Min();
                var sooner = at - missed + InTime;
                if (missed > 0f && sooner > ahead && at - sooner + lasts >= MathF.Max(at, next) && HasRoom(role, job, button, at, at - sooner)) ahead = sooner;
            }
            // A shield goes up behind the last hit that would use it.
            if (button == MitButton.Consolation || button == MitButton.DivineCaress || button == MitButton.TankParty && job is JobId.Paladin or JobId.Warrior)
            {
                // Seraph only answers after a while.
                var (soonest, gap) = button == MitButton.Consolation ? (SeraphAnswers, VeilGap) : (Latest, ShieldGap);
                var last = known.Where(h => !h.TanksOnly && h.At < at - soonest - gap && h.At > at - ahead).Select(h => h.At).DefaultIfEmpty(float.MinValue).Max();
                ahead = MathF.Min(ahead, at - last - gap);
            }
            if (button == MitButton.Consolation && second is null) waits += SeraphSettles - BetweenPresses;
            ahead += button == MitButton.Consolation ? second is null ? BetweenPresses + waits : 0f : (button.Presses[job].Length - 1) * ChainGap + waits;
            // Not before it is back.
            var back = button.IsShield ? Others(role, job, button).Where(o => o.Press.HitAt < at).Select(o => o.Press.At + o.Between).DefaultIfEmpty(float.MinValue).Max() : float.MinValue;
            if (at - ahead < back && at - back >= Latest) ahead = at - back;
            presses.Add(new MitPress(row, line, role, job, at - ahead, at, required && !button.OnlyHeals, StillUp: false, Fits: pick is not null || second is not null) { From = second is not null ? 1 : 0, Waits = waits });
        }

        // Shake It Off takes the Warrior's own off them: it goes first and theirs right behind it. What was up for an earlier hit is gone.
        void TakesOff(MitPress shake)
        {
            var next = shake.At + AnimationGap;
            foreach (var its in presses.Where(p => p.Seat == shake.Seat && TakenOff.Contains(p.Line.Button) && p.At <= shake.At && p.HitAt > shake.At).GroupBy(p => (p.Line.Button, p.At)).OrderBy(g => g.Key.At).ToList())
            {
                var gone = its.All(p => p.StillUp);
                var late = !gone && next > its.Min(p => p.HitAt) - Latest;
                if (late)
                {
                    Move(shake, its.Key.At - AnimationGap);
                    return;
                }
                foreach (var press in its) presses[presses.IndexOf(press)] = press with { At = gone ? press.At : next, Fits = press.Fits && !gone };
                if (!gone) next += AnimationGap;
            }
        }

        void Move(MitPress press, float to)
        {
            foreach (var same in presses.Where(p => p.Seat == press.Seat && p.Line.Button == press.Line.Button && p.At == press.At).ToList()) presses[presses.IndexOf(same)] = same with { At = to };
        }

        // Seraph comes out well before the first shield she is for, where she would not be back for a later one otherwise.
        ((PartyRole Seat, JobId Job)? Pick, float Waits) SeraphSooner(List<(PartyRole Seat, JobId Job)> holders, float at)
        {
            foreach (var holder in holders)
            {
                var between = Between(holder.Job, level, SummonSeraph);
                var near = presses.Where(p => p.Seat == holder.Seat && p.Line.Button == MitButton.Consolation && p is { StillUp: false, From: 0 } && MathF.Abs(p.HitAt - at) < between).ToList();
                if (near is not [var other]) continue;
                var lack = between - MathF.Abs(other.HitAt - at);
                if (lack > SeraphEarly) continue;
                if (other.HitAt > at) return (holder, lack);
                if (presses.Any(p => p.Seat == holder.Seat && p.Line.Button == MitButton.Consolation && p.From == 1 && p.HitAt > other.HitAt && p.HitAt < at && p.At - (other.At - lack) >= SeraphStays)) continue;
                presses[presses.IndexOf(other)] = other with { At = other.At - lack, Waits = other.Waits + lack };
                return (holder, 0f);
            }
            return (null, 0f);
        }

        bool Second(PartyRole seat, MitButton button, float at)
            => button == MitButton.Consolation && presses.Where(p => p.Seat == seat && p.Line.Button == button && !p.StillUp && p.HitAt < at && at - p.At < SeraphStays).ToList() is [{ From: 0 } first]
               && !presses.Any(p => p.Seat == seat && p.Line.Button == button && p is { StillUp: false, From: 1 } && p.HitAt > at && p.At - first.At < SeraphStays);

        float Early(MitLine line) => early?.Invoke(line) ?? line.Early;

        IEnumerable<(MitPress Press, float Between)> Others(PartyRole seat, JobId job, MitButton button)
            => button.Presses[job].SelectMany(a => presses.Where(p => p.Seat == seat && !p.StillUp && p.Line.Button.Presses[p.Job].Contains(a)).Select(p => (p, Between(job, level, MitButton.AtLevel(a, level)) - RecastSlack)));

        // Between the hits, or the presses where one of them goes well before its own.
        bool HasRoom(PartyRole seat, JobId job, MitButton button, float at, float pressed)
            => Others(seat, job, button).All(o => MathF.Abs(o.Press.HitAt - at) >= o.Between || button.IsShield && MathF.Abs(o.Press.At - pressed) >= o.Between && o.Press.At < pressed == o.Press.HitAt < at);
    }

    public static IReadOnlyList<(PartyRole, JobId)> PartyOf(SimWorld world)
        => world.Party.AllMembers().OfType<ISimPartyMember>().Select(m => (m.Role, (JobId)m.ClassJob)).ToList();

    private static bool Has(MitButton button, JobId job, int level)
        => button.HasIt((byte)job) && Natives.Data.Action(MitButton.AtLevel(button.ActionOf((byte)job), level)) is { } action && action.ClassJobLevel <= level;

    // What another press unlocks comes back with that one.
    private static uint UnlockedBy(uint action) => action switch { 37011 => 16536, 37031 => 16559, _ => action };

    private static float Between(JobId job, int level, uint action) => RecastOf(job, level, UnlockedBy(action)) is var recast ? recast.Seconds / recast.Charges : 0f;

    private static readonly Dictionary<(JobId, int, uint), ShownRecast> Recasts = [];

    // Traits shorten some recasts and add charges.
    internal static ShownRecast RecastOf(JobId job, int level, uint action)
    {
        lock (Recasts)
        {
            if (Recasts.TryGetValue((job, level, action), out var known)) return known;
            var sheet = JobSheets.Of(job, level);
            known = sheet?.Attacks.Concat(sheet.Others).FirstOrDefault(r => r.Action == action) ?? default;
            var row = Natives.Data.Action(action);
            if (known.Action == 0) known = new(action, row?.RecastSeconds ?? 0f, Math.Max(1, (int)(row?.MaxCharges ?? 1)));
            return Recasts[(job, level, action)] = known;
        }
    }
}
