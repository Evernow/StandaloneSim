using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.Game.Health;

// The bots' part of staying alive where hits take real HP: their buttons of the plan, what a tank does about a
// tankbuster, and the healers' healing, off what anyone sees: HP bars, statuses and the hits the fight is known for.
// They count on what the plan gives anyone else and never make up for a person who doesn't press theirs.
internal sealed class BotSupport
{
    private const float BleedsThrough = 0.8f;
    private const float Ahead = 10f, SameMoment = 0.4f, Unsure = 1.06f;
    // A party heal reaches its first after this long, its last by HealLands.
    private const float PartyHealFrom = 0.65f, PartyHealLands = 1.35f, HealLands = 1.7f, ThinksEvery = 0.15f;

    private readonly SimWorld world;
    private readonly FightNumbers numbers;
    private readonly List<BotHands> hands = [];
    private readonly IReadOnlyList<KnownHit> hits;
    private readonly List<Planned> planned = [];
    private readonly List<(SimCharacter Who, float Amount, float Until, SimCharacter? Around, float Radius, float GoesOff)> onTheWay = [];

    // The first of about that much.
    private void Arrived(SimCharacter who, uint amount)
    {
        var it = onTheWay.FindIndex(h => h.Who == who && amount > h.Amount * 0.6f && amount < h.Amount * 2.2f);
        if (it >= 0) onTheWay.RemoveAt(it);
    }

    // A party heal comes only to who is still in its circle.
    private float OnTheWay(SimCharacter who, float after = 0f, float by = float.MaxValue)
        => onTheWay.Where(h => h.Who == who && h.Until > after && h.Until < by && Gets(who, h.Around, h.Radius)).Sum(h => h.Amount);

    private bool Gets(SimCharacter who, SimCharacter? around, float radius) => around is null || Aura.Within(around.Placement(), radius).Contains(who);

    private readonly IScenario scenario;
    private readonly float startsAt, ahead;
    private readonly Random rng;
    private float now, thinkAt, netAt;

    // A plan's button that somebody is to press. Bot: whose hands, null for a person's.
    // HitAt: when its hit is decided. Before: how much earlier than the run began it is pressed for real.
    private sealed record Planned(MitButton Button, PartyRole Seat, BotHands? Hands, float At, float HitAt, float Before, bool Required)
    {
        public BotHands? Bot => Hands is { Plays: true } ? Hands : null;
        public int Pressed { get; set; }
        public float NextAt { get; set; }
        public bool Over { get; set; }
        public bool WalkedOutOf { get; set; }
        public float Waits { get; init; }
        public bool Protracts { get; init; }
        public float Sooner { get; init; }
        // A heal that isn't on the sheet: pressed then if it's there, and never kept for it.
        public bool IfThere { get; init; }
        public bool Extra { get; init; }
        public bool Swift { get; init; }
    }

    public BotSupport(SimWorld world, IScenario scenario, FightNumbers numbers, MitPlan? plan, Func<SimCharacter, bool> drives)
    {
        this.world = world;
        this.numbers = numbers;
        this.scenario = scenario;
        rng = new Random(world.Stream("bot-support").Next(int.MaxValue));
        (startsAt, ahead) = (scenario.StartPoints?.Start.Start ?? 0f, scenario.StartPoints?.ClockAhead ?? 0f);
        now = startsAt;
        hits = (scenario.KnownHits ?? []).Where(h => h.Share >= 0.2f && numbers.Hits.ContainsKey(h.ActionId)).OrderBy(h => h.At).ToList();
        foreach (var member in world.Party.AllMembers().Where(m => m is ISimPartyMember && drives(m))) hands.Add(new BotHands(member));
        if (world.Party.Health is { } health)
        {
            health.Taken += hit => { if (IsTank(hit.Who)) lastOn[hit.ActionId] = (hit.Who, now); };
            health.Taken += Struck;
            health.Taken += hit => hadTurn[(hit.Who, hit.ActionId)] = now;
            health.Landed += Arrived;
        }
        if (plan is not null) Plan(plan, plan.Of(scenario), scenario.KnownHits ?? []);
        foreach (var healer in hands.Where(h => Cures.ContainsKey(h.Job))) moods[healer] = MoodsOf();
    }

    // As strong as it is by then.
    private RawHit RowOf(KnownHit hit)
        => numbers.Hits[hit.ActionId] is { Grows: > 0f } row ? row.After(hits.Count(h => h.ActionId == hit.ActionId && h.At < hit.At)) : numbers.Hits[hit.ActionId];

    // One tank with an invulnerability takes the share of both.
    private float Alone(KnownHit hit) => hit.TanksOnly && RowOf(hit).Sharers is var sharers && hit.Struck < sharers ? sharers / (float)Math.Max(1, hit.Struck) : 1f;

    private IEnumerable<SimCharacter> Alive => world.Party.ActiveMembers().Where(m => m.IsAlive());
    private static bool IsTank(SimCharacter who) => who is ISimPartyMember { ClassJob: var job } && (JobId)job is JobId.Paladin or JobId.Warrior or JobId.DarkKnight or JobId.Gunbreaker;
    private static uint Hp(SimCharacter who) => who.Vitals?.Hp ?? who.Proxy?.Health ?? 0;
    private static uint Max(SimCharacter who) => who.Vitals?.Max ?? who.Proxy?.MaxHealth ?? 1;
    private static uint Shield(SimCharacter who) => who.Vitals?.Shield ?? 0;
    private int Level => FightLevel.Now;

    // ── The plan's buttons ───────────────────────────────────────────────────

    // Later than the sheet goes: whatever is ready.
    private static readonly MitLine[] Ready = [.. new[]
    {
        MitButton.Reprisal, MitButton.Feint, MitButton.Addle, MitButton.Dismantle, MitButton.TankParty, MitButton.RangedParty, MitButton.CasterParty, MitButton.SacredSoil, MitButton.Kerachole,
        MitButton.Temperance, MitButton.Illumination, MitButton.Expedient, MitButton.Holos, MitButton.Panhaima, MitButton.Collective,
    }.Select(b => new MitLine(b, default, Extra: true))];

    private static List<MitRow> ToTheEnd(IReadOnlyList<MitRow> rows, IReadOnlyList<KnownHit> known)
    {
        var on = rows.Where(r => r.Lines.Length > 0).ToList();
        if (on.Count == 0) return [.. rows];
        var last = on.Max(r => r.In(known)?.At ?? 0f);
        var later = known.Where(h => h.Struck >= 6).GroupBy(h => h.ActionId)
            .SelectMany(g => Enumerable.Range(1, g.Count()).Select(nth => new MitRow("", [g.Key], nth, Ready)).Where(r => r.In(known)?.At > last + MitRow.SameHit));
        return [.. on, .. later];
    }

    private void Plan(MitPlan plan, IReadOnlyList<MitRow> rows, IReadOnlyList<KnownHit> known)
    {
        // Nobody presses to the tenth of a second.
        var presses = MitSchedule.Of(plan, ToTheEnd(rows, known), known, MitSchedule.PartyOf(world), Level, startsAt, line => line.Early + (OnTheGround(line.Button) ? -0.7f * rng.NextSingle() : line.Button.IsHeal || line.Button == MitButton.Invulnerability ? -0.4f * rng.NextSingle() : (rng.NextSingle() - 0.5f) * 1.4f));
        FindLastHp(presses);
        foreach (var it in presses)
            if (!it.StillUp && (it.Line.Button.Reach is MitReach.Party or MitReach.Boss || IsTheirs(it)))
            {
                var later = LaterFor(it);
                // One press can be for several hits: with any of them on the sheet, so is the press.
                var lines = presses.Where(p => p.Seat == it.Seat && p.Line.Button == it.Line.Button && p.At == it.At).Select(p => p.Line).ToList();
                var extra = lines.All(l => l.Extra);
                var press = new Planned(it.Line.Button, it.Seat, hands.FirstOrDefault(h => h.Seat.Role == it.Seat), MathF.Max(startsAt + 0.3f, later ?? it.At - Sooner(it, presses)), it.HitAt, MathF.Max(0f, startsAt - it.At), lines.Any(plan.Usual))
                    { Swift = lines.Any(l => l.Swift), Extra = extra, IfThere = extra && it.Line.Button.IsHeal, Pressed = it.From, Waits = it.Waits, Sooner = later is null ? SoonerFor(it, presses) : 0f, Protracts = rng.NextSingle() < OftenProtracts };
                // All that is on the sheet; what some groups add to it, in as many runs.
                var theirs = !extra || Ready.Contains(it.Line) || it.Line.Button.Reach is not (MitReach.Party or MitReach.Boss) || rng.NextSingle() < it.Line.Clears.In(plan.Region);
                (theirs ? planned : unused).Add(press);
            }
    }

    // Left out this time, unless the hit looks like too much as it comes up.
    private readonly List<Planned> unused = [];

    private void UseWhatIsNeeded()
    {
        foreach (var it in unused.Where(u => now >= u.At).ToList())
        {
            unused.Remove(it);
            if (now < it.HitAt && Alive.Any(m => !IsTank(m) && NeedOf(m).Tight > TightFrom)) planned.Add(it);
        }
    }

    // The hits on everyone that take a good part of what they have.
    private List<KnownHit>? big;
    private List<KnownHit> Big => big ??= Alive.FirstOrDefault(m => !IsTank(m)) is { } member ? hits.Where(h => !h.TanksOnly && RowOf(h).AtMost(member, Max(member)) > Max(member) * 0.4f).ToList() : [];

    private const float JustShort = 1.5f, InTimeFor = 1.1f;

    // One that would run out just short of another of those is pressed that much later, if that is still in time for the first.
    private float? LaterFor(MitPress it)
    {
        if (it.Line.Button is not { Reach: MitReach.Party or MitReach.Boss, IsShield: false, IsHeal: false } button || button == MitButton.PassageOfArms) return null;
        var lasts = button.SecondsAt(Level);
        foreach (var hit in Big.Where(h => h.Decided > it.At + lasts - 0.5f && h.Decided < it.At + lasts + JustShort))
        {
            var at = MathF.Max(it.At, hit.Decided - lasts - 0.3f);
            if (Big.FirstOrDefault(h => h.Decided > it.At + 0.5f) is { } first && at <= MathF.Min(first.Decided, it.HitAt) - InTimeFor) return at;
        }
        return null;
    }

    // How much sooner it can go off and still be up for all it is for.
    private float SlackOf(MitPress it, IReadOnlyList<MitPress> presses)
        => Math.Clamp(it.At + it.Line.Button.SecondsAt(Level) - 1f - presses.Where(p => p.Seat == it.Seat && p.Line.Button == it.Line.Button && p.At == it.At).Max(p => p.HitAt), 0f, 2.5f);

    // Whoever has to leave the boss presses it on the way.
    private float SoonerFor(MitPress it, IReadOnlyList<MitPress> presses) => it.Line.Button.OnBoss ? SlackOf(it, presses) : 0f;

    // Some people press well ahead, most close to when everyone does.
    private float Sooner(MitPress it, IReadOnlyList<MitPress> presses)
        => it.Line.Button is { Reach: MitReach.Party, IsShield: false, IsHeal: false } button && button != MitButton.PassageOfArms && !OnTheGround(button) && it.At > startsAt + 3f ? SlackOf(it, presses) * MathF.Pow(rng.NextSingle(), 2.5f) : 0f;

    // Everyone has to be where it goes.
    private static bool OnTheGround(MitButton button) => button.Presses.Values.Any(p => p.Any(a => Natives.Data.Action(a)?.TargetArea == true));

    // A Scholar makes the shield they spread bigger first.
    private const uint Concitation = 37013, Accession = 37016;
    private const uint Adloquium = 185, Protraction = 25867;
    private const ushort Protracted = 2710;
    private const float OftenProtracts = 0.8f, TimeToProtract = 6f;

    // When a tank is left with their last HP and hit again right after: the big heals wait for it.
    private readonly List<float> lastHp = [];
    private static readonly HashSet<uint> BigHeals = [140, 3570, 189, 3552, 3614, 24296];
    private const float HitAgainWithin = 9f;

    private void FindLastHp(IEnumerable<MitPress> presses)
    {
        var tanks = hits.Where(h => h.TanksOnly).ToList();
        var left = hits.Where(h => RowOf(h).LeavesOne).Select(h => h.At).Concat(
            presses.Where(p => p.Line.Button == MitButton.Invulnerability && p.Job != JobId.Paladin)
                .Select(p => tanks.LastOrDefault(h => h.At >= p.HitAt - 0.1f && h.At < p.At + p.Line.Button.Seconds)?.At ?? 0f));
        lastHp.AddRange(left.Where(at => at > startsAt && tanks.Any(h => h.At > at + 0.5f && h.At < at + HitAgainWithin)));
    }

    // Whoever heals them was often in the middle of a spell as it hit, and small heals have come in since.
    private const float JustLeftFor = 2.6f, LeftUpTo = 0.65f;
    private bool JustLeft(SimCharacter who) => IsTank(who) && lastHp.Any(at => now >= at && now < at + JustLeftFor);

    // A hit rolled for every run is only pressed for by the tank it is on.
    private bool IsTheirs(MitPress it)
        => scenario.RolledTankHits is var rolled && !rolled.Any(r => it.Row.Actions.Contains(r.ActionId))
           || rolled.Any(r => it.Row.Actions.Contains(r.ActionId) && MathF.Abs(r.At - it.HitAt) < 1.5f && (r.Seat == it.Seat || it.Line.Button.Reach != MitReach.Self));

    private bool MayHit(SimCharacter who, KnownHit hit)
        => scenario.RolledTankHits.Any(r => r.ActionId == hit.ActionId)
            ? scenario.RolledTankHits.Any(r => r.ActionId == hit.ActionId && MathF.Abs(r.At - hit.At) < 0.7f && who is ISimPartyMember { Role: var seat } && seat == r.Seat)
            : !hit.TanksOnly || hit.Struck > 1 || hit.Share < Always || HasIt(who) || lastOn.TryGetValue(hit.ActionId, out var last) && last.Who == who && now - last.At < StaysOn;

    private bool OnNobodyElse(SimCharacter who, KnownHit hit)
        => scenario.RolledTankHits.Where(r => r.ActionId == hit.ActionId && MathF.Abs(r.At - hit.At) < 0.7f).All(r => who is ISimPartyMember { Role: var seat } && seat == r.Seat);

    // Which tank each hit was on last: a boss can swing at one it doesn't show as its target.
    private readonly Dictionary<uint, (SimCharacter Who, float At)> lastOn = [];
    private readonly Dictionary<(SimCharacter Who, uint Action), float> hadTurn = [];
    private const float OneSeries = 8f, NextTurn = 2.5f;
    private const float StaysOn = 8f;

    // The next time its own plan wants the action.
    private float WantedAt(BotHands who, uint action, bool orExtra = true)
        => planned.Where(p => p.Bot == who && p is { Over: false, IfThere: false } && (orExtra || !p.Extra) && now < p.HitAt + (p.Button.IsHeal ? HealsWithin : 0f) && p.Button.Presses[who.Job].Any(a => who.SameRecast(MitButton.AtLevel(a, Level), action))).Select(p => p.At).Concat(BigHeals.Contains(action) && !lastHp.Any(at => now >= at + 0.1f && now < at + HitAgainWithin) ? lastHp.Where(at => now < at + 0.1f) : []).DefaultIfEmpty(float.MaxValue).Min();

    // With this spell now and the next one after it, what its plan wants the same spell for still gets it.
    private bool PlanStillFits(BotHands who, uint action)
        => planned.Where(p => p.Bot == who && !p.Over && now < p.HitAt && p.Button.Presses[who.Job].Any(a => who.SameRecast(MitButton.AtLevel(a, Level), action)))
            .All(p => now + NextSpell + BotHands.GoesOffAfter(action) + StatusLands < p.HitAt);

    // Its plan wants this party shield now: after another spell it would be too late.
    private bool Due(BotHands healer, Cure cure)
        => cure.Shields && BotHands.IsGcd(cure.Action) && healer.Knows(cure.Action) && WantedAt(healer, cure.Action) is var at && at < now + NextSpell && !PlanStillFits(healer, cure.Action);

    private bool FitsBetween(BotHands healer, Cure cure)
        => cure is { First: 0, While: 0 } && Level >= cure.From && Level < cure.Below && healer.Knows(cure.Action) && PlanStillFits(healer, cure.Action);

    private bool Spare(BotHands who, uint action, bool orExtra = true) => who.Ready(action) && who.BackBy(action, WantedAt(who, action, orExtra))
        && who.GaugeLasts(action, GaugeFor(who, all: true, orExtra));

    private IEnumerable<(uint Action, float At)> GaugeFor(BotHands who, bool all = false, bool orExtra = true)
        => planned.Where(p => p.Bot == who && (all || p.Required) && (orExtra || !p.Extra) && !p.Over && p.HitAt > now && p.At < now + 90f).SelectMany(p => p.Button.Presses[who.Job].Select(a => (MitButton.AtLevel(a, Level), p.At)));

    private bool PressPlanned(BotHands who)
    {
        foreach (var it in planned.Where(p => p.Bot == who && !p.Over && (now >= p.At || CanCastEarly(who, p) || !who.Standing && now >= p.At - p.Sooner)).OrderByDescending(p => p.Required).ThenBy(p => p.At))
        {
            if (now > it.HitAt + (it.Button.IsHeal ? HealsWithin : 0f))
            {
                it.Over = true;
                continue;
            }
            // Eukrasia is for the one it was pressed for.
            if (it.Pressed == 0 && it.Button.Presses[who.Job][0] == EukrasiaAction && planned.Any(p => p != it && p.Bot == who && p.Button == it.Button && p.Pressed > 0 && !p.Over && now <= p.HitAt)) continue;
            if (HeldUpBy(who, it) is { } other)
            {
                if (now >= other.At - CatchesUp && PressNow(who, other)) return true;
            }
            else if (PressNow(who, it)) return true;
        }
        return false;
    }

    private const float CatchesUp = 1.5f;

    private bool PressNow(BotHands who, Planned it)
    {
        var presses = it.Button.Presses[who.Job];
        if (presses[it.Pressed] == EukrasiaAction && who.Body.HasStatus(EukrasiaUp)) it.Pressed++;
        var action = Known(who, presses[it.Pressed]);
        if (now < it.NextAt || action != 0 && !who.Ready(action)) return false;
        if (it.Button.OnBoss && !InReach(who.Body, action)) return false;
        // Too far from the others for it to get to them: as long as there is time, once they are near.
        if (now < it.HitAt + (it.Button.IsHeal ? HealsWithin : 0f) - BotHands.GoesOffAfter(action) - PartyHealLands - 0.3f && !it.Button.GetsToMost(world, who.Body)) return false;
        // A spell that isn't on the sheet and wouldn't make it any more.
        if (it.Extra && it.Button.IsShield && BotHands.CastTime(action) > 0f && !who.Hurried && now + BotHands.GoesOffAfter(action) > it.HitAt + 0.3f)
        {
            it.Over = true;
            return false;
        }
        if (!it.Required && (it.Extra && KeepsThePetFree(who, action) || !who.GaugeLasts(action, GaugeFor(who)))) return false;
        if (action == DeploymentTactics && !Alive.Any(m => Galvanized(m, who.Body) > 0)) return false;
        if (it.Swift) who.HurriesAt = float.MaxValue;
        if ((it.WalkedOutOf || it.Swift) && now > it.At && !who.Hurried && BotHands.CastTime(action) > 0f && who.GcdReady && who.Hurry()) return true;
        var (pressed, nextAt) = (it.Pressed, it.NextAt);
        if (it.Button == MitButton.PassageOfArms) TurnBack(who);
        if (it.Button == MitButton.Spreadlo && action == Adloquium && it.Protracts && it.HitAt - now > TimeToProtract && who.Ready(Protraction) && who.Standing && !who.Body.HasStatus(Protracted) && who.Use(Protraction, who.Body)) return true;
        if (action != 0 && !who.Use(action, TargetOf(it.Button, action, who), cut: () => (it.Pressed, it.NextAt, it.Over, it.WalkedOutOf) = (pressed, nextAt, false, true)))
        {
            // On the move with no time left to stand, or its own time has come and gone.
            if (BotHands.CastTime(action) > 0f && who.GcdReady && !who.Standing && (it.HitAt - now < BotHands.CastTime(action) + 1.2f || now > it.At + WaitsToStand) && who.Hurry()) return true;
            return false;
        }
        if (it.Before > 0f) who.UsedEarlier(action, it.Before);
        it.NextAt = now + BotHands.GoesOffAfter(action) + StatusLands + (it.Pressed == 0 ? it.Waits : 0f);
        if (++it.Pressed >= presses.Length) it.Over = true;
        return true;
    }

    // Another that takes no time and would be late for its hit after this one's cast.
    private Planned? HeldUpBy(BotHands who, Planned it)
    {
        var done = now + BotHands.CastTime(Known(who, it.Button.Presses[who.Job][it.Pressed]));
        return done <= now || now < it.NextAt ? null : planned.FirstOrDefault(p => p != it && p.Bot == who && p.Required && !p.Over && !p.Button.IsHeal && MathF.Max(p.At, p.NextAt) < done && now < p.HitAt && done > p.HitAt - LandsAfter(p)
            && Known(who, p.Button.Presses[who.Job][p.Pressed]) is var next && next != 0 && BotHands.CastTime(next) == 0f && who.Ready(next));
    }

    // The next press of a button already begun comes too soon, and too late for its hit, to fit another in.
    private bool AboutToPress(BotHands who)
        => planned.Any(p => p.Bot == who && p.Required && !p.Over && !p.Button.IsHeal && p.Pressed > 0 && p.NextAt > now && p.NextAt < now + OnePress && p.NextAt + OnePress > p.HitAt - LandsAfter(p));

    // A pet does one thing after the other: nothing that would hold up the next Consolation.
    private bool KeepsThePetFree(BotHands who, uint action)
        => PetOrders.Contains(action) && planned.Any(p => p.Bot == who && p.Button == MitButton.Consolation && p is { Over: false, Pressed: > 0 } && now < p.HitAt && p.NextAt < now + PetNeeds);

    private static readonly uint[] PetOrders = [16537, 16543];
    private const float PetNeeds = 3f;

    private static float LandsAfter(Planned it) => it.Button == MitButton.Consolation ? SeraphLands : LandsBefore;

    private const float WaitsToStand = 0.8f, OnePress = 0.75f;
    private const float LandsBefore = 1.4f, SeraphLands = 1.8f;
    private const float CastsEarly = 3.5f, HealsWithin = 6f;

    // A spell goes off in whatever moment there is to stand, once nothing else will use it up before its hit. What is pressed ahead of it is in by then.
    private bool CanCastEarly(BotHands who, Planned it)
        => now >= it.At - CastsEarly && it.Button.IsShield && (who.Standing || who.Hurried) && it.Button.Presses[who.Job].Skip(it.Pressed).Any(a => BotHands.CastTime(Known(who, a)) > 0f)
            && !hits.Any(h => h.At > now + (it.Button.Presses[who.Job].Length > it.Pressed + 1 && BotHands.CastTime(Known(who, it.Button.Presses[who.Job][it.Pressed])) == 0f ? OnePress : 0f) && h.At < it.HitAt - 0.5f && !h.TanksOnly);

    // What the button is at this level; 0: nothing, the press is left out.
    private uint Known(BotHands who, uint action) => MitButton.AtLevel(action, Level) is var it && it == Concitation && who.Body.HasStatus(InSeraphism) ? Accession : who.Knows(it) ? it : 0;

    private SimCharacter? TargetOf(MitButton button, uint action, BotHands who)
        => button == MitButton.Spreadlo ? SpreadFrom(who.Body, action) : button.OnBoss ? BossFor(who.Body, action) : button.Reach == MitReach.Partner ? Alive.FirstOrDefault(m => m != who.Body && IsTank(m)) ?? who.Body : button.Reach == MitReach.Tank ? InForIt(who.Body) : Natives.Data.Action(action)?.TargetArea == true ? InTheMiddle(who.Body) : Natives.Data.Action(action) is { CanTargetHostile: true, CanTargetSelf: false } ? Boss : who.Body;

    // A shield is spread off whoever has the most of the others in reach.
    private SimCharacter SpreadFrom(SimCharacter own, uint action)
        => (action == DeploymentTactics ? Alive.Select(m => (Who: m, Holds: Galvanized(m, own))).Where(x => x.Holds > 0).OrderByDescending(x => x.Holds).FirstOrDefault().Who : null)
            ?? Alive.OrderByDescending(m => Alive.Count(other => Vector3.Distance(m.Position, other.Position) < SpreadReach)).ThenBy(m => m != own).FirstOrDefault() ?? own;

    private static uint Galvanized(SimCharacter who, SimCharacter by)
        => who.ActiveStatuses.Where(s => s.StatusId == Galvanize && s.ShownSource == by.GameObjectId).Select(s => who.Vitals?.LeftIn(s) ?? 0u).DefaultIfEmpty(0u).Max();

    private const uint DeploymentTactics = 3585;
    private const ushort Galvanize = 297;
    private const float SpreadReach = 29f, CircleReach = 14f;

    // Where a circle on the ground goes: on whoever has the most of the others around, the nearest to the boss of those.
    private SimCharacter InTheMiddle(SimCharacter otherwise)
    {
        var middle = Boss?.Position ?? Alive.Aggregate(Vector3.Zero, (sum, m) => sum + m.Position) / Math.Max(1, Alive.Count());
        return Alive.OrderByDescending(m => Alive.Count(other => Vector3.Distance(m.Position, other.Position) < CircleReach)).ThenBy(m => Vector3.DistanceSquared(m.Position, middle)).FirstOrDefault() ?? otherwise;
    }

    private SimCharacter InForIt(SimCharacter otherwise) => Alive.FirstOrDefault(m => IsTank(m) && HasIt(m)) ?? Alive.FirstOrDefault(IsTank) ?? otherwise;

    private const uint ReprisalAction = 7535, FeintAction = 7549;

    // Near enough to the boss for it to land.
    private bool InReach(SimCharacter who, uint action)
        => BossFor(who, action) is not null;

    private static float ReachOf(uint action) => action switch { ReprisalAction => 5f, FeintAction => 10f, _ => 25f };

    // Of several they can reach, the one that casts what is coming, then the largest.
    private SimEnemy? BossFor(SimCharacter who, uint action)
        => world.Children.OfType<SimEnemy>().Where(ActionTargets.Hittable)
            .Where(b => Vector2.Distance(new(who.Position.X, who.Position.Z), new(b.Position.X, b.Position.Z)) - b.HitboxRadius <= ReachOf(action))
            .OrderByDescending(b => b.IsCasting && hits.Any(h => h.ActionId == b.Casting.ActionId && h.At > now && h.At < now + CastsFor)).ThenByDescending(b => b.Proxy?.MaxHealth ?? 0).FirstOrDefault();

    private const float CastsFor = 12f;

    private SimEnemy? Boss => RotationStarts.RunBoss.BossNow(world);

    // ── What is coming ───────────────────────────────────────────────────────

    private bool HasIt(SimCharacter who) => world.Children.OfType<SimEnemy>().Any(e => e.IsAlive() && (e.Target ?? e.ShownTarget) == who);

    // The hits that can reach them within `seconds`, after what will be up by then.
    private IEnumerable<(float In, float Amount, bool TanksOnly)> Coming(SimCharacter who, float seconds)
    {
        var (tank, everyone) = (IsTank(who), world.Party.ActiveMembers().Count());
        var (moment, most, swing, sure, only) = (float.MinValue, 0f, 0f, 0f, false);
        var turn = 0u;
        foreach (var hit in hits)
        {
            if (hit.At < now) continue;
            if (hit.At > now + seconds) break;
            // On whoever the boss is on, unless it's one tank in some runs and the other in others.
            if (hit.TanksOnly && (!tank || !MayHit(who, hit))) continue;
            if (who is ISimPartyMember { Role: var seat } && scenario.Spared(hit.ActionId, hit.At, seat)) continue;
            // Theirs may be the next one, and is none of them once they had it.
            if (hit.InTurns && (turn == hit.ActionId || hadTurn.TryGetValue((who, hit.ActionId), out var had) && hit.At - had < OneSeries)) continue;
            if (hit.InTurns) turn = hit.ActionId;
            var row = RowOf(hit);
            var raw = (float)row.AtMost(who, Max(who)) * Alone(hit);
            if (raw == 0) continue;
            var amount = raw * Through(who, hit, row.PastBossDebuffs) * Unsure;
            if (hit.At - moment > SameMoment)
            {
                if (most + swing + sure > 0f) yield return (moment - now, most + swing + sure, only);
                (moment, most, swing, sure, only) = (hit.At, 0f, 0f, 0f, hit.TanksOnly);
            }
            if (IsSwing(hit)) swing = MathF.Max(swing, amount);
            else if (hit.Share >= 1f && hit.Struck >= everyone && !hit.TanksOnly) (sure, only) = (sure + amount, false);
            else if (amount > most) (most, only) = (amount, hit.TanksOnly);
        }
        if (most + swing + sure > 0f) yield return (moment - now, most + swing + sure, only);
    }

    // A boss swings on top of whatever else lands just then, and what always hits everyone adds up; other hits of one moment are one or the other.
    private static bool IsSwing(KnownHit hit) => hit.TanksOnly && Natives.Data.Action(hit.ActionId)?.ActionCategory == AutoAttack;
    private const uint AutoAttack = 1;

    private const float Always = 0.95f;

    private float Through(SimCharacter who, KnownHit hit, bool pastBossDebuffs, params ushort[] and)
    {
        var left = hit.Decided - now;
        var on = StillUp(who, left).Concat(and).ToList();
        var boss = pastBossDebuffs ? [] : world.Children.OfType<SimEnemy>().Where(e => e.IsAlive()).SelectMany(e => StillUp(e, left)).ToList();
        foreach (var p in planned)
        {
            if (p.Button.IsHeal || hit.Decided < p.At + 0.7f || hit.Decided > p.At + p.Button.SecondsAt(Level) || !StillComes(p, hit.Decided) || world.Party.Get(p.Seat)?.IsAlive() != true) continue;
            if (!p.Button.OnBoss)
            {
                if (Reaches(p, who)) on.Add(Gives(p));
            }
            else if (!pastBossDebuffs) boss.Add(Gives(p));
        }
        var type = DamageType.Of(Natives.Data.Action(hit.ActionId));
        return Reductions.Through(on, boss, type, Level) * numbers.LetIn(who, type);
    }

    // A bot's press that can still be up by then; whoever isn't a bot is trusted with theirs. One meant for a later hit isn't counted on.
    private bool StillComes(Planned p, float by)
        => p.HitAt <= by + 0.5f && (p.Bot is not { } bot || !p.Over && p.Pressed < p.Button.Presses[bot.Job].Length && (Known(bot, p.Button.Presses[bot.Job][p.Pressed]) is not (> 0 and var action) || MathF.Max(now, bot.ReadyAt(action)) + 0.7f <= by));

    // One that runs out right then isn't counted on, nor are the wings of a paladin who will be done holding them.
    private IEnumerable<ushort> StillUp(SimCharacter who, float left)
        => who.ActiveStatuses.Where(s => (s.RemainingTime == 0f || s.RemainingTime + s.StartsIn >= left + JustInCase) && (s.StatusId != ArmsUp || Alive.Any(m => m.FindStatus(HoldsThem) is { RemainingTime: var held } && held >= left + JustInCase))).Select(s => s.StatusId);

    private const ushort ArmsUp = 1176, HoldsThem = 1175;
    private const float JustInCase = 0.3f;

    private bool Reaches(Planned p, SimCharacter who) => p.Button.Reach switch
    {
        MitReach.Self => world.Party.Get(p.Seat) == who,
        MitReach.Partner => IsTank(who) && world.Party.Get(p.Seat) != who,
        MitReach.Tank => InForIt(who) == who,
        // Only for who is behind them by then.
        _ => p.Button != MitButton.PassageOfArms,
    };

    // The status a job's button of the plan leaves.
    private ushort Gives(Planned p)
    {
        var job = (JobId)((world.Party.Get(p.Seat) as ISimPartyMember)?.ClassJob ?? 0);
        var index = p.Button.Shows.Length >= p.Button.Presses.Count ? p.Button.Presses.Keys.ToList().IndexOf(job) : 0;
        return p.Button.Shows[Math.Max(0, index)];
    }

    // When a bot's spell can still go off; a person's is trusted to come in time.
    private float SpellOf(Planned p) => p.Bot is not { } bot || p.Over ? 0f
        : p.Button.Presses[bot.Job].Skip(p.Pressed).Select(a => Known(bot, a)).Where(a => BotHands.CastTime(a) > 0f).Select(bot.GoesOffAt).DefaultIfEmpty(0f).First();

    // The shields the plan still brings before then.
    private float PlannedShields(SimCharacter who, float at)
        => planned.Where(p => !p.Button.IsHeal && StillComes(p, at) && Reaches(p, who) && at >= MathF.Max(p.At, SpellOf(p)) + 0.7f && at <= p.At + p.Button.SecondsAt(Level) && who.ActiveStatuses.All(s => s.StatusId != Gives(p))).Sum(p => Gives(p) switch
        {
            1362 => numbers.MaxHp.GetValueOrDefault(JobId.Paladin) * 0.10f,
            1457 => Max(who) * 0.15f,
            3687 => Max(who) * 0.10f,
            297 or 2609 => numbers.HealerHealing * 3.2f,
            3903 => numbers.HealerHealing * 4f,
            1917 => numbers.HealerHealing * 2.5f,
            2613 => numbers.HealerHealing * 2f,
            _ => 0f,
        });

    // How much more they need to live through all of it, and by when. Over: what even full HP wouldn't hold.
    // Tight: the share of all they can have that it takes. FirstOver: the first that full HP wouldn't hold.
    // From: healing that lands sooner is lost, to a hit that leaves them their last HP.
    private readonly record struct Need(SimCharacter Who, float Missing, float By, float Over, float OverAt, float Tight, float From, float FirstOver);

    // The last hit coming that leaves someone their last HP: by itself, or by what they have up.
    private (float In, bool PastShields)? DownToOne(SimCharacter who)
    {
        var stops = who.ActiveStatuses.Where(s => Reductions.StopsAtOne(s.StatusId)).Select(s => s.RemainingTime).DefaultIfEmpty(0f).Max();
        (float, bool)? last = null;
        foreach (var h in hits.Where(h => h.At >= now && h.At <= now + Ahead && (!h.TanksOnly || IsTank(who) && MayHit(who, h))))
        {
            var row = RowOf(h);
            if (row.LeavesOne) last = (h.At - now, row.Exact);
            else if (h.At - now < stops && row.On(who, true) * Alone(h) * Through(who, h, row.PastBossDebuffs) > Max(who)) last = (h.At - now, false);
        }
        return last;
    }

    private const float KeepsAbove = 0.04f, KeepsATankAbove = 0.08f;

    private Need NeedOf(SimCharacter who)
    {
        var down = DownToOne(who);
        var after = now + (down?.In ?? 0f);
        var has = down is { } d ? 1f + (d.PastShields ? Shield(who) : 0f) : Hp(who) + (float)Shield(who);
        var most = Max(who) + (float)Shield(who);
        var regen = PeriodicTicks.Active.Where(s => s.Heal && s.Target == who).Sum(s => (float)s.Base) / PeriodicTicks.TickSeconds;
        var bleed = who.ActiveStatuses.Where(s => numbers.Bleeds.ContainsKey(s.StatusId)).Select(s => (Each: numbers.Tick(who, s.StatusId) * MathF.Max(1, s.Stacks) * BleedsThrough, For: s.RemainingTime)).ToList();
        var (lost, missing, by, over, overAt, tight, firstOver, first) = (0f, 0f, float.MaxValue, 0f, 0f, 0f, float.MaxValue, float.MaxValue);
        IEnumerable<(float In, float Amount, bool TanksOnly)> coming = Coming(who, Ahead);
        // A drain takes its share all at once, at every tick.
        var tick = world.Party.Health?.NextTickIn ?? PeriodicTicks.TickSeconds;
        float Drained(float by) => bleed.Sum(b => MathF.Min(by, b.For) is var till && till >= tick ? b.Each * (1 + MathF.Floor((till - tick) / PeriodicTicks.TickSeconds)) : 0f);
        if (bleed.Count > 0) coming = coming.Concat(Enumerable.Range(0, 3).Select(i => (In: tick + i * PeriodicTicks.TickSeconds + 0.01f, Amount: 0f, TanksOnly: false)).Where(t => bleed.Any(b => b.For >= t.In))).OrderBy(c => c.In).ToList();
        foreach (var hit in coming)
        {
            if (hit.In <= down?.In + 0.05f) continue;
            lost += hit.Amount;
            var wants = lost + Drained(hit.In) - regen * hit.In * 0.8f - PlannedShields(who, now + hit.In) + Max(who) * (IsTank(who) ? KeepsATankAbove : KeepsAbove);
            // At full HP a heal over time adds nothing until the first hit.
            if (hit.Amount > 0f) first = MathF.Min(first, hit.In);
            var atMost = wants + regen * MathF.Min(first, hit.In) * 0.8f;
            tight = MathF.Max(tight, atMost / most);
            if (atMost > most) firstOver = MathF.Min(firstOver, hit.In);
            if (atMost - most > over) (over, overAt) = (atMost - most, hit.In);
            wants = MathF.Min(wants, most);
            // What may still land too late isn't there yet.
            var have = has + OnTheWay(who, after, now + hit.In + JustInCase);
            if (wants <= have) continue;
            by = MathF.Min(by, hit.In);
            missing = MathF.Max(missing, wants - have);
        }
        if (world.Party.Health?.StillToHeal(who) is { } owed && who.FindStatus(WalkingDead) is { RemainingTime: var left } && owed - OnTheWay(who) is > 0f and var rest)
            (missing, by) = (MathF.Max(missing, rest), MathF.Min(by, left - 0.3f));
        return new Need(who, missing, by, over, overAt, tight, down?.In ?? 0f, firstOver);
    }

    // ── Every frame ──────────────────────────────────────────────────────────

    public void Tick(float elapsed)
    {
        now = ahead + elapsed;
        onTheWay.RemoveAll(h => h.Until < now || h.GoesOff <= now && !Gets(h.Who, h.Around, h.Radius));
        // Whoever was in the circle as it went off gets it wherever they go.
        for (var i = 0; i < onTheWay.Count; i++)
            if (onTheWay[i].GoesOff <= now) onTheWay[i] = onTheWay[i] with { Around = null };
        foreach (var it in hands)
        {
            it.QuietAt = now + scenario.QuietIn;
            it.HurriesAt = planned.Where(p => p.Bot == it && p is { Swift: true, Over: false } && now < p.HitAt).Select(p => p.At).DefaultIfEmpty(float.MaxValue).Min();
            it.Tick(now);
        }
        if (now < thinkAt) return;
        thinkAt = now + ThinksEvery * (0.8f + rng.NextSingle() * 0.4f);
        UseWhatIsNeeded();
        if (now >= netAt) Net();
        foreach (var it in hands.Where(h => h.Free))
        {
            if (it.Body.ActionsLocked || AboutToPress(it) || PressPlanned(it)) continue;
            if (IsTank(it.Body))
            {
                Strike(it);
                Guard(it);
            }
            else if (Cures.ContainsKey(it.Job))
            {
                // No spell that would still be going when the sheet needs them.
                it.CastsUntil = planned.Where(p => p.Bot == it && p.Required && !p.Over && now < p.HitAt && p.Button.GetsToMost(world, it.Body)).Select(p => p.At).DefaultIfEmpty(float.MaxValue).Min();
                Heal(it);
                it.CastsUntil = float.MaxValue;
            }
            else LookAfter(it);
        }
    }

    // What a tank's own weaponskills heal: a Dark Knight brings most of it back after their last HP.
    private const ushort LivingDead = 810, WalkingDead = 811, UndeadRebirth = 3255, RawIntuition = 735, NascentFlash = 1857, Bloodwhetting = 2678;
    private static readonly Dictionary<ushort, int> StrikeHeals = new() { [LivingDead] = 1500, [WalkingDead] = 1500, [UndeadRebirth] = 1500, [RawIntuition] = 400, [NascentFlash] = 400, [Bloodwhetting] = 400 };
    private const float StrikesEvery = 2.5f;
    private readonly Dictionary<BotHands, float> struckAt = [];

    private void Strike(BotHands tank)
    {
        var heals = tank.Body.ActiveStatuses.Select(s => StrikeHeals.GetValueOrDefault(s.StatusId)).DefaultIfEmpty(0).Max();
        if (heals == 0) return;
        if (now < struckAt.GetValueOrDefault(tank) + StrikesEvery || !InReach(tank.Body, ReprisalAction)) return;
        struckAt[tank] = now;
        world.Party.Health?.Cure(tank.Body, heals);
    }

    // What one press gives is there for the next.
    private const float StatusLands = 0.75f;
    private const uint SecondWind = 7541;
    private const float SecondWindBelow = 0.45f, OwnAhead = 4f;

    // A damage dealer's own: Manaward, Riddle of Earth.
    private static readonly Dictionary<JobId, uint> Own = new() { [JobId.BlackMage] = 157, [JobId.Monk] = 7394 };

    // When they see what a hit took, and when they get to a heal of their own for it.
    private readonly Dictionary<SimCharacter, (float Seen, float Own)> struck = [];
    private const float WorthANotice = 0.2f, NoTimeToLose = 2f, OwnAfter = 1.7f, OwnSpread = 0.6f;

    private void Struck(PartyHealth.HitTaken hit)
    {
        if (hit.Who.Vitals is not { } its || (float)hit.HpBefore - hit.HpAfter < its.Max * WorthANotice || struck.TryGetValue(hit.Who, out var last) && now < last.Seen) return;
        var seen = now + 0.4f + 0.4f * rng.NextSingle();
        struck[hit.Who] = (seen, MathF.Max(seen, now + Math.Clamp(OwnAfter * MathF.Exp(Normal() * OwnSpread), 0.5f, 4.5f)));
    }

    private bool HealsItselfNow(BotHands it, Need need) => !struck.TryGetValue(it.Body, out var at) || now >= (need.Missing > 0f && need.By < NoTimeToLose ? at.Seen : at.Own);

    private void LookAfter(BotHands it)
    {
        var need = NeedOf(it.Body);
        var close = need.Missing > 0f && need.By < OwnAhead;
        if ((close || need.FirstOver < OwnAhead) && Own.TryGetValue(it.Job, out var own) && it.Ready(own) && it.Use(own, it.Body)) return;
        if ((close && Hp(it.Body) < Max(it.Body) * 0.8f || Hp(it.Body) < Max(it.Body) * SecondWindBelow) && HealsItselfNow(it, need) && it.Ready(SecondWind)) it.Use(SecondWind, it.Body);
    }

    // ── A tank and what comes at them ────────────────────────────────────────

    // Shows: what it leaves, up for Seconds. Shield: in potency. OfMax: what it adds of their max HP.
    private sealed record Guarding(uint Action, float Seconds, ushort[] Shows, int Shield = 0, int Below = 101, bool OnPartner = false, float OfMax = 0f);

    private static readonly Dictionary<JobId, Guarding[]> Guards = new()
    {
        [JobId.Warrior] =
        [
            new(25751, 4f, [2678, 2679], 400), new(3551, 6f, [735], Below: 82), new(7531, 20f, [1191]), new(36923, 15f, [3832]), new(44, 15f, [89], Below: 92),
            new(40, 10f, [87], OfMax: 0.2f), new(16464, 4f, [1858, 2679], 400, OnPartner: true),
        ],
        [JobId.Paladin] =
        [
            new(25746, 4f, [2674, 2675]), new(3542, 5f, [1856], Below: 82), new(7531, 20f, [1191]), new(36920, 15f, [3829], 1000), new(17, 15f, [74], Below: 92),
            new(22, 10f, [77]), new(7382, 4f, [1174, 2675], OnPartner: true),
        ],
        [JobId.DarkKnight] =
        [
            new(7393, 7f, [1178], OfMax: 0.25f), new(25754, 10f, [2682]), new(7531, 20f, [1191]), new(36927, 15f, [3835]), new(3636, 15f, [747], Below: 92),
            new(3634, 10f, [746]), new(7393, 7f, [1178], OnPartner: true, OfMax: 0.25f), new(25754, 10f, [2682], OnPartner: true),
        ],
        [JobId.Gunbreaker] =
        [
            new(25758, 4f, [2683, 2684]), new(16161, 7f, [1840], Below: 82), new(7531, 20f, [1191]), new(36935, 15f, [3838], OfMax: 0.2f), new(16148, 15f, [1834], Below: 92),
            new(16140, 10f, [1832]), new(25758, 4f, [2683, 2684], OnPartner: true), new(16161, 7f, [1840], Below: 82, OnPartner: true),
        ],
    };

    private const float GuardsAhead = 3.4f, LastResort = 2f, Comfortable = 0.75f;

    private void Guard(BotHands tank)
    {
        if (!Guards.TryGetValue(tank.Job, out var guards)) return;
        foreach (var who in Alive.Where(IsTank).OrderBy(m => m != tank.Body))
        {
            var mine = who == tank.Body;
            var coming = hits.Where(h => h.At >= now + 0.5f && h.At <= now + GuardsAhead && MayHit(who, h) && !RowOf(h).LeavesOne).ToList();
            if (coming.Count == 0 || who.ActiveStatuses.Any(s => Mitigation.ByStatusId.TryGetValue(s.StatusId, out var m) && m.IsInvulnerability)) continue;
            float Loses(params ushort[] and) => coming.GroupBy(h => ((int)(h.At / SameMoment), IsSwing(h))).Sum(g => g.Max(h => (float)RowOf(h).AtMost(who, Max(who)) * Alone(h) * Through(who, h, RowOf(h).PastBossDebuffs, and))) * Unsure;
            var have = Hp(who) + (float)Shield(who);
            var loses = Loses();
            if (loses <= have * Comfortable) continue;
            // What not even full HP holds, with all they have left up.
            if (mine && coming.Min(h => h.At) < now + LastResort && coming.All(h => OnNobodyElse(who, h)) && guards.Where(g => !g.OnPartner && Spare(tank, g.Action)).Select(g => Loses(g.Shows) - Max(who) * g.OfMax).Append(loses).Min() > Max(who) + (float)Shield(who)
                && MitButton.Invulnerability.Presses[tank.Job].FirstOrDefault(a => Spare(tank, a)) is var last and > 0)
            {
                tank.Use(last, tank.Body);
                return;
            }
            var ready = guards.Where(g => g.OnPartner != mine && Level < g.Below && Spare(tank, g.Action) && !g.Shows.All(who.HasStatus)).ToList();
            if (ready.Count == 0) continue;
            var worth = ready.Select(g => (Guard: g, Left: Loses(g.Shows) - g.Shield * numbers.TankHealing / 100f - Max(who) * g.OfMax)).ToList();
            var enough = worth.Where(w => w.Left <= have * Comfortable).ToList();
            var pick = enough.Count > 0 ? enough.MaxBy(w => w.Left) : worth.MinBy(w => w.Left);
            // Another's own button only for what they can't hold themselves.
            if (!mine && loses < have * 0.95f) continue;
            tank.Use(pick.Guard.Action, mine ? tank.Body : who);
            return;
        }
        if (tank.Job == JobId.Warrior && Hp(tank.Body) < Max(tank.Body) * 0.55f && HealsItselfNow(tank, NeedOf(tank.Body)) && tank.Ready(3552)) tank.Use(3552, tank.Body);
    }

    // ── Healing ──────────────────────────────────────────────────────────────

    // First: pressed ahead of it. While: only with that up. Except: not with that up. Worth: in potency, where the tables have none. OnBoss: aimed at an enemy. Aimed: goes off around whoever it is aimed at.
    private sealed record Cure(uint Action, bool Party, int From = 0, int Below = 101, bool OnlyIfLow = false, ushort Leaves = 0, bool Shields = false, int Keep = 0, bool TanksOnly = false,
        uint First = 0, ushort While = 0, ushort Except = 0, int Worth = 0, bool OnBoss = false, bool Aimed = false);

    private const uint EukrasiaAction = 24290;
    private const ushort EukrasiaUp = 2606, NeutralSect = 1892, InSeraphism = 3884;

    // In the order they are reached for.
    private static readonly Dictionary<JobId, Cure[]> Cures = new()
    {
        [JobId.WhiteMage] =
        [
            new(3571, true), new(16534, true), new(37010, true, Leaves: 3880), new(133, true, Below: 96, Leaves: 150), new(131, true, Aimed: true), new(124, true),
            new(3570, false), new(137, false, Leaves: 158, TanksOnly: true), new(16531, false, Keep: 2), new(140, false, OnlyIfLow: true), new(135, false), new(7432, false, Shields: true, Leaves: 1218),
        ],
        [JobId.Scholar] =
        [
            new(16543, true, Worth: 320), new(16537, true, Leaves: 315), new(3583, true), new(Accession, true, Leaves: 297, Shields: true, While: InSeraphism), new(37013, true, Leaves: 297, Shields: true, Except: InSeraphism), new(186, true, Below: 96, Leaves: 297, Shields: true),
            new(189, false, Keep: 1), new(7434, false, Leaves: 1220, Keep: 1), new(185, false, Leaves: 297, Shields: true), new(25867, false, Leaves: 2710),
        ],
        [JobId.Astrologian] =
        [
            new(37030, true, Leaves: 1921, Shields: true, While: NeutralSect), new(3601, true, Below: 96, Leaves: 1921, Shields: true, While: NeutralSect),
            new(16553, true, Leaves: 1879), new(37030, true, Leaves: 3894), new(3601, true, Below: 96, Leaves: 836), new(3600, true),
            new(3614, false, Keep: 2), new(16556, false, Leaves: 1889, Shields: true), new(3595, false, Leaves: 835, TanksOnly: true), new(3610, false),
        ],
        [JobId.Sage] =
        [
            new(24299, true), new(24302, true, Leaves: 2620), new(24318, true, Worth: 600, OnBoss: true), new(37034, true, Leaves: 2609, Shields: true, First: EukrasiaAction),
            new(24292, true, Below: 96, Leaves: 2609, Shields: true, First: EukrasiaAction), new(24286, true),
            new(24296, false, Keep: 1), new(24305, false, Leaves: 2612, Shields: true, TanksOnly: true), new(24303, false, Leaves: 2619, TanksOnly: true, Keep: 1),
            new(24291, false, Leaves: 2607, Shields: true, First: EukrasiaAction), new(24284, false),
        ],
    };

    private void Heal(BotHands healer)
    {
        var needs = Alive.Select(NeedOf).ToList();
        var low = needs.Where(n => n.Missing > 0f && n.From < 2.5f).OrderBy(n => MathF.Round(n.By)).ThenByDescending(n => n.Missing / Max(n.Who)).ToList();
        var over = needs.Where(n => n.Over > 0f).ToList();
        // With time for one more spell, it is for both.
        var party = low.Count >= 3 || low.Count(n => n.By < CannotWait) == 2 || low.Count > 0 && needs.Average(n => LeftAt(n.Who, PartyHealFrom)) < WorthHurrying;
        keep = needs.Count(n => n.Tight > TightFrom) >= 2 && Alive.Any(m => Coming(m, KeepsFor).Count(c => c.Amount > Max(m) * WorthShielding) >= 2);
        if (ShieldAhead(healer, over)) return;
        // Whoever full HP won't hold for: what takes no time first.
        var goingDown = low.Count(n => n.By < CannotWait);
        // Not for the hit after the one that several are about to go down to.
        if (over.Where(n => n.OverAt < SoonAfter && (goingDown < 3 || n.OverAt < low[0].By + SameMoment)).ToList() is { Count: > 0 } soon && PutUpShield(healer, soon, spells: soon.Count <= 2 && goingDown < 3)) return;
        // A tank being swung at is kept up whatever the others go through.
        if (low.FirstOrDefault(n => IsTank(n.Who) && HasIt(n.Who) && Hp(n.Who) < Max(n.Who) * TankHurt && now >= struck.GetValueOrDefault(n.Who).Seen) is { Who: not null } tank && !(tank.By < CannotWait && party && low.Count(n => n.By < CannotWait) >= 3)
            && Reach(healer, [tank], tank.By, false, spells: !party || tank.By < CannotWait)) return;
        // With nobody badly hurt: what heals over time goes on through all that is to come.
        if (needs.All(n => Hp(n.Who) > Max(n.Who) * Unhurt) && !TakesItIn(healer, hurries: true) && HealOverTimeAhead(healer)) return;
        if (TakesItIn(healer, hurries: low.Count > 0 && low[0].By < CannotWait || low.Any(n => n.By < SoonAfter && Hp(n.Who) < Max(n.Who) * BadlyHurt)))
        {
            if (over.Count > 0 && over.Min(n => n.OverAt) is > PartyHealLands and < 8f) PutUpShield(healer, over);
            return;
        }
        if ((low.Count == 0 || low[0].By > NoTimeToCast) && HealOverTimeAhead(healer)) return;
        // Nothing in between that would hold up the next spell.
        if (party && healer.GcdSoon) return;
        if (low.Count > 0)
        {
            var by = low[0].By;
            // Several about to go down come first, without a cast time where no cast would land before that.
            if (party && by < CannotWait && low.Count(n => n.By < by + 0.5f) >= 3 && (Reach(healer, low, by, true) || !healer.Hurried && healer.GcdReady && by > 1.5f && healer.Hurry())) return;
            // Someone too far off for any of the party heals is healed on their own, and so is who needs more than one gives.
            if (party && low.Any(n => n.By < CannotWait && !InAPartyHeal(healer, n.Who) && Reach(healer, [n], n.By, false))) return;
            if (party && low.Any(n => n.By < CannotWait && n.Missing > Max(n.Who) * ADeepHole && Reach(healer, [n], n.By, false, spells: false))) return;
            if (party && Reach(healer, low, by, true)) return;
            for (var i = 0; i < Math.Min(low.Count, NextInLine); i++)
                if (Reach(healer, low.Skip(i).ToList(), low[i].By, false, spells: !party)) return;
            // Too late for this hit with everyone short: for the one after it.
            if (party && TopUpParty(healer, needs)) return;
            if (party && !healer.Hurried && Reach(healer, low, by, false)) return;
            if (party && (!healer.Standing || by < TooLateToCast) && healer.GcdReady && by > 1.5f && healer.Hurry()) return;
            if (healer.Hurried && party) return;
            if (!party && (!healer.Standing || by < TooLateToCast) && healer.GcdReady && by is > 0.8f and < CannotWait && Cures[healer.Job].Any(c => !c.Party && BotHands.CastTime(c.Action) > 0f && Usable(healer, c)) && healer.Hurry()) return;
        }
        // Past what full HP holds: a shield, as late as still lands.
        if (over.Count > 0 && over.Min(n => n.OverAt) is > PartyHealLands and < 8f && PutUpShield(healer, over)) return;
        if (HealOverTimeAhead(healer)) return;
        TopUp(healer, needs);
    }

    private const int NextInLine = 3;
    private const float MuchToCome = 0.45f;

    // Several hits in a row coming: a heal over time while there is a moment to stand.
    private bool HealOverTimeAhead(BotHands healer)
    {
        if (!healer.GcdReady || !healer.Standing) return false;
        foreach (var cure in Cures[healer.Job].Where(c => c.Party && !c.Shields && c.Leaves != 0 && BotHands.IsGcd(c.Action) && Usable(healer, c)))
        {
            var reached = Within(healer, cure).ToHashSet();
            var need = Alive.Where(reached.Contains).ToList();
            if (need.Count < 3 || need.Count(m => m.HasStatus(cure.Leaves)) * 2 > need.Count) continue;
            if (need.Average(m => (Coming(m, Ahead).Sum(c => c.Amount) - Shield(m)) / Max(m)) < MuchToCome) continue;
            if (Give(healer, cure, healer.Body, reached, BotHands.CastTime(cure.Action) + HealLands)) return true;
        }
        return false;
    }

    private bool ShieldedAt(SimCharacter who, float at) => Shield(who) - Coming(who, at - 0.1f).Sum(c => c.Amount) > Max(who) * 0.06f;

    private const float NextSpell = 2.4f, ShieldsFrom = 6.5f, WorthShielding = 0.2f, ArrivesSoon = 0.5f;

    // How a healer takes each hit: when they see what it did, when they get to heal it up, and how little it may leave people before they put up a shield for it.
    private readonly record struct Mood(float At, float Notices, float Until, float LeftLow, float Before);
    private readonly Dictionary<BotHands, IReadOnlyList<Mood>> moods = [];
    private const float SeesItComing = 0.03f, SeesTheNextComing = 0.2f, InARow = 5.5f, SoonAgain = 9f, NoLater = 1.6f, UsuallyAfter = 1.6f, AfterSpread = 0.65f, BeginsBefore = 2.5f, CannotWait = 4.5f;
    // A hit may land this much before its time on the list. Nobody is quicker than it.
    private const float LandsEarly = 0.3f;
    private const float LeftLow = 0.15f, LeftLowSpread = 0.1f;

    private List<Mood> MoodsOf()
    {
        var calm = Normal() * 0.3f;
        var everyone = world.Party.ActiveMembers().Count();
        return hits.Where(h => !IsSwing(h)).Select(h => h.At).Aggregate(new List<float>(), (all, at) => { if (all.Count == 0 || at - all[^1] > SameMoment) all.Add(at); return all; })
            .Select(at =>
            {
                // One that always leaves 1 HP has a heal timed right behind it.
                var known = hits.Any(h => h.At == at && RowOf(h).LeavesOne);
                // In the middle of a quick series nobody has to see it first, and one that hits everyone each time is healed through.
                var goesOn = AlwaysComes(at, at + SameMoment, 3) && AlwaysComes(at - QuickSeries, at - SameMoment, 3);
                var through = AlwaysComes(at, at + SameMoment, everyone) && AlwaysComes(at - QuickSeries, at - SameMoment, everyone);
                var begins = !through && AlwaysComes(at, at + SameMoment, everyone) && AlwaysComes(at + SameMoment, at + QuickSeries, everyone);
                // Where they take turns the heals are ready as each lands.
                var turns = hits.Any(h => h.InTurns && h.At >= at && h.At <= at + SameMoment);
                if (turns && hits.Any(h => h.InTurns && h.At < at && h.At > at - NextTurn)) goesOn = through = true;
                // Two right after each other are known for it.
                var again = Big.Any(b => b.At > at + SameMoment && b.At < at + InARow);
                var ready = known || turns || rng.NextSingle() < (again ? SeesTheNextComing : SeesItComing);
                var notices = ready ? at + 0.15f + 0.35f * rng.NextSingle() : at + 0.55f + (again ? 0.4f : 0.7f) * rng.NextSingle();
                var until = ready ? notices : MathF.Max(notices, at + Math.Clamp(UsuallyAfter * MathF.Exp(calm + Normal() * AfterSpread), 0.4f, 5f));
                if (Big.Any(b => b.At > at + SameMoment && b.At < at + SoonAgain)) until = MathF.Min(until, MathF.Max(notices, at + NoLater));
                // For one or two it is neither waited for nor dwelt on.
                var few = !hits.Any(h => !IsSwing(h) && h.At >= at && h.At <= at + SameMoment && h.Struck >= 3);
                return new Mood(at, goesOn ? float.MinValue : notices, through ? float.MinValue : few || begins ? notices : until, Math.Clamp(LeftLow + Normal() * LeftLowSpread, 0.05f, 0.45f), few || ready ? LandsEarly : BeginsBefore);
            }).ToList();
    }

    private const float QuickSeries = 1.6f;

    // One that comes in some runs only may be there instead of the other.
    private bool AlwaysComes(float from, float to, int struck) => hits.Any(h => h.At >= from && h.At <= to && !IsSwing(h) && h.Struck >= struck && h.Share >= 1f);

    private float Normal() => MathF.Sqrt(-2f * MathF.Log(1f - rng.NextSingle())) * MathF.Cos(MathF.Tau * rng.NextSingle());

    // However little time is left, they first have to see it.
    private bool TakesItIn(BotHands healer, bool hurries)
    {
        // With the whole party low nobody waits for long.
        var low = Alive.Select(m => Hp(m) / (float)Max(m)).DefaultIfEmpty(1f).Average() < AllLow;
        return moods[healer].Any(m => hurries ? now > m.At - LandsEarly && now < m.Notices : now > m.At - m.Before && now < (low ? MathF.Min(m.Until, MathF.Max(m.At, m.Notices) + AtOnce) : m.Until));
    }

    private const float AllLow = 0.5f, AtOnce = 0.8f;

    // The next hit on them within that time that is worth a shield: it takes a good part of their HP and leaves little.
    private IEnumerable<float> WorthAShield(BotHands healer, SimCharacter who, float seconds)
    {
        var (have, lost) = (MathF.Min(Max(who), Hp(who) + OnTheWay(who)) + Shield(who), 0f);
        foreach (var hit in Coming(who, seconds))
        {
            lost += hit.Amount;
            if (hit.Amount > Max(who) * WorthShielding && have - lost < Max(who) * moods[healer].LastOrDefault(m => m.At < now + hit.In + 0.1f).LeftLow) yield return hit.In;
        }
    }

    // A shield healer has everyone shielded for each hit on the party, with the last spell that still fits.
    private bool ShieldAhead(BotHands healer, IReadOnlyList<Need> over)
    {
        if (!healer.GcdReady && !healer.GcdSoon) return false;
        foreach (var cure in Cures[healer.Job].Where(c => c.Shields && c.Party && (healer.GcdReady && Usable(healer, c) || FitsBetween(healer, c))))
        {
            var reached = Within(healer, cure).ToHashSet();
            var everyone = Alive.Where(reached.Contains).ToList();
            if (everyone.Count < 3) return false;
            // Where full HP and what they have isn't enough, one of its own still counts.
            bool Shielded(SimCharacter who, float at) => over.Any(o => o.Who == who && o.OverAt > at) ? who.HasStatus(cure.Leaves) : ShieldedAt(who, at);
            var next = everyone.Where(m => !IsTank(m)).Select(m => WorthAShield(healer, m, ShieldsFrom).DefaultIfEmpty(float.MaxValue).Min()).DefaultIfEmpty(float.MaxValue).Min();
            var takes = (healer.Hurried ? 0f : BotHands.CastTime(cure.Action)) + (cure.First != 0 && !healer.Body.HasStatus(EukrasiaUp) ? 1f : 0f) + 0.9f;
            if (healer.GcdReady && next < takes && next > 1.8f && everyone.Count(m => Shielded(m, 0.9f)) * 2 < everyone.Count && healer.Hurry()) return true;
            // Too late for this one: so that it lands right behind it, for the one after.
            if (next < takes && healer.StandsIn < ArrivesSoon && !healer.Hurried
                && everyone.Any(m => !IsTank(m) && WorthAShield(healer, m, ShieldsFrom + 3f).Any(at => at > takes + 0.3f))
                && everyone.Count(m => Shielded(m, takes)) * 3 <= everyone.Count * 2 && (WantedAt(healer, cure.Action) > now + NextSpell || PlanStillFits(healer, cure.Action)))
                return !healer.GcdReady || !healer.Standing || Press(healer, cure, healer.Body);
            if (!healer.GcdReady || !Usable(healer, cure) && !FitsBetween(healer, cure)) return false;
            if (next > ShieldsFrom || next < takes || everyone.Count(m => Shielded(m, takes)) * 3 > everyone.Count * 2 || WantedAt(healer, cure.Action) < now + next && !PlanStillFits(healer, cure.Action)) return false;
            if (BotHands.CastTime(cure.Action) > 0f && !healer.Standing && !healer.Hurried) return next < takes + 1.2f && healer.Hurry();
            return Press(healer, cure, healer.Body);
        }
        return false;
    }

    private float Amount(BotHands healer, Cure cure, SimCharacter on)
    {
        if (cure.OnlyIfLow) return Max(on);
        if (cure.Worth > 0 || Potencies.For(healer.Seat.ClassJob, cure.Action, Level) is not { } row) return cure.Worth * numbers.HealerHealing / 100f;
        var over = row.Hot;
        var shield = cure.Shields ? row.Cure * row.Barrier / 100f : 0f;
        return (row.Cure + over + shield) * numbers.HealerHealing / 100f * (float)Healing.Multiplier(healer.Body, on, cure.Action);
    }

    private IEnumerable<SimCharacter> Within(BotHands healer, Cure cure)
    {
        return Aura.Within(Around(healer, cure).Placement(), RadiusOf(cure));
    }

    private static float RadiusOf(Cure cure) => (Natives.Data.Action(cure.Action)?.EffectRange ?? 0) is var r and > 0 ? r : 20f;

    // One that goes off around whoever it is aimed at: whoever has the most of the others near who need it.
    private SimCharacter Around(BotHands healer, Cure cure)
    {
        if (!cure.Aimed || Natives.Data.Action(cure.Action) is not { EffectRange: var radius }) return healer.Body;
        return Alive.Where(m => Vector3.Distance(m.Position, healer.Body.Position) < AimsWithin)
            .MaxBy(m => (Alive.Where(other => Vector3.Distance(m.Position, other.Position) < radius).Sum(other => 1.01f - Hp(other) / (float)Max(other)), m == healer.Body)) ?? healer.Body;
    }

    private const float AimsWithin = 28f;

    // The last one that needs no cast is for between two hits that would add up.
    private bool keep;
    private const float KeepsFor = 6f;
    private bool Keeps(BotHands healer, Cure cure) => keep && BotHands.IsGcd(cure.Action) && BotHands.CastTime(cure.Action) == 0f && healer.Left(cure.Action) <= 1;

    private const float ADeepHole = 0.35f, TooLateToCast = 2.3f, Unhurt = 0.75f, BadlyHurt = 0.35f, TankHurt = 0.6f, SoonAfter = 6.5f;
    private const float Urgent = 3f, NoTimeToCast = 5.5f;

    private bool Reach(BotHands healer, IReadOnlyList<Need> low, float by, bool party, bool spells = true)
    {
        // For a party heal, when the third of them needs it: a tank is hit in between.
        var next = low[party ? Math.Min(low.Count, 3) - 1 : 0];
        by = MathF.Max(by, next.By);
        var who = low[0].Who;
        var ways = new List<(Cure Cure, SimCharacter[] On, float Lands, float Gives, bool Enough)>();
        foreach (var cure in InOrder(healer, party && by < NoTimeToCast && low.Count >= 6).OrderByDescending(c => c.OnlyIfLow && Hp(who) < Max(who) * (JustLeft(who) ? LeftUpTo : 0.05f)).Where(c => c.Party == party && (spells || !BotHands.IsGcd(c.Action)) && Usable(healer, c, by < (party ? Urgent : CannotWait)) && !(party && Keeps(healer, c) && by > Urgent)))
        {
            var cast = BotHands.CastTime(cure.Action);
            var lands = (healer.Hurried ? 0f : MathF.Max(0f, cast - 0.5f)) + (party ? PartyHealLands : 0.7f);
            if (lands > by || lands < next.From + 0.1f || cast > 0f && !healer.Standing && !healer.Hurried) continue;
            if (!party && (cure.TanksOnly && !IsTank(who) || cure.OnlyIfLow && Hp(who) > Max(who) * (JustLeft(who) ? LeftUpTo : 0.3f) || cure.Leaves != 0 && who.HasStatus(cure.Leaves))) continue;
            var on = party ? Within(healer, cure).ToArray() : [who];
            var those = party ? low.Where(n => on.Contains(n.Who)).ToList() : [low[0]];
            if (party && those.Count is var many && (many < 3 && many * 3 < low.Count * 2)) continue;
            // A shield that is there already is not added to.
            var again = cure.Leaves != 0 && those.Count(n => n.Who.HasStatus(cure.Leaves)) * 2 > those.Count;
            if (again && !(cure.Shields && by < CannotWait)) continue;
            var gives = those.Sum(n => MathF.Min(n.Missing, InBy(healer, cure, n.Who, by - lands, again)));
            ways.Add((cure, on, lands, gives, gives >= those.Sum(n => n.Missing) * 0.97f));
        }
        // The first that is enough; with no time for another, the most there is.
        foreach (var way in by < NoTimeToCast ? ways.OrderByDescending(w => w.Enough).ThenByDescending(w => w.Enough ? 0f : w.Gives) : ways.AsEnumerable())
            if (Give(healer, way.Cure, party ? Around(healer, way.Cure) : who, way.On, way.Lands)) return true;
        return false;
    }

    private bool InAPartyHeal(BotHands healer, SimCharacter who) => Cures[healer.Job].Any(c => c.Party && !c.Aimed && Usable(healer, c) && Within(healer, c).Contains(who));

    private float ShieldOf(BotHands healer, Cure cure, SimCharacter on)
        => Potencies.For(healer.Seat.ClassJob, cure.Action, Level) is { } row ? row.Cure * row.Barrier / 100f * numbers.HealerHealing / 100f * (float)Healing.Multiplier(healer.Body, on, cure.Action) : 0f;

    // What it has given that long after it lands.
    private float InBy(BotHands healer, Cure cure, SimCharacter on, float after, bool again)
    {
        if (cure.OnlyIfLow || cure.Worth > 0 || Potencies.For(healer.Seat.ClassJob, cure.Action, Level) is not { } row) return Amount(healer, cure, on) * 0.9f;
        var potency = row.Cure + row.Hot * MathF.Floor(MathF.Min(after, row.HotSeconds) / PeriodicTicks.TickSeconds) + (cure.Shields && !again ? row.Cure * row.Barrier / 100f : 0f);
        return potency * numbers.HealerHealing / 100f * (float)Healing.Multiplier(healer.Body, on, cure.Action) * 0.9f;
    }

    private bool PutUpShield(BotHands healer, IReadOnlyList<Need> over, bool spells = true)
    {
        // With everyone short, one at a time where the party's shield is up already.
        foreach (var cure in Cures[healer.Job].Where(c => c.Shields && (spells || !BotHands.IsGcd(c.Action)) && (c.Party ? over.Count >= 3 || Due(healer, c) : !BotHands.IsGcd(c.Action) || !Cures[healer.Job].Any(p => p.Party && Due(healer, p))) && (Usable(healer, c) || c.Party && FitsBetween(healer, c))).OrderByDescending(c => c.Party))
        {
            var who = (cure.Party ? over : over.Where(n => !Has(n.Who)).DefaultIfEmpty(over[0])).MaxBy(n => n.Over).Who;
            if (cure.Party ? over.Count(n => Has(n.Who)) * 2 > over.Count : Has(who)) continue;
            // Adloquium's replaces a smaller one of theirs.
            bool Has(SimCharacter on) => on.HasStatus(cure.Leaves) && !(cure.Action == Adloquium && Galvanized(on, healer.Body) * 1.3f < ShieldOf(healer, cure, on));
            var cast = BotHands.CastTime(cure.Action);
            var by = over.Min(n => n.OverAt);
            // Which tank needs it shows once their own buttons are up.
            if (!cure.Party && !BotHands.IsGcd(cure.Action) && (IsTank(who) && by > GuardsUp || IsForATankLater(healer, cure, by))) continue;
            if (cast > 0f && !healer.Hurried && (!healer.Standing || cast - 0.5f + (cure.Party ? PartyHealLands : 0.7f) > by))
            {
                if (healer.GcdReady && by < 4f && by > (cure.Party ? 1.8f : 1.5f) && healer.Hurry()) return true;
                continue;
            }
            if ((healer.Hurried ? 0f : MathF.Max(0f, cast - 0.5f)) + (cure.Party ? PartyHealLands : 0.7f) > by) continue;
            if (Press(healer, cure, cure.Party ? healer.Body : who)) return true;
        }
        return false;
    }

    private const float KeptAhead = 30f, GuardsUp = 2.4f;

    // What only comes back after a hit on the tanks that no full HP holds is kept for that one.
    private bool IsForATankLater(BotHands healer, Cure cure, float by)
        => Alive.Where(IsTank).Any(t => Coming(t, KeptAhead).Any(c => c.TanksOnly && c.In > by + SameMoment && c.Amount > Max(t) && !healer.BackBy(cure.Action, now + c.In - 1f)));

    // On their feet a spell with a cast time first, so that those without are left for the moves.
    private static IEnumerable<Cure> InOrder(BotHands healer, bool atOnce = false)
        => healer.Standing && !healer.Hurried && !atOnce ? Cures[healer.Job].OrderBy(c => BotHands.IsGcd(c.Action) && BotHands.CastTime(c.Action) == 0f && c.Party) : Cures[healer.Job];

    // With someone about to go down, what isn't on the sheet for later is used now.
    private bool Usable(BotHands healer, Cure cure, bool urgent = false) => Level >= cure.From && Level < cure.Below && healer.Left(cure.Action) > (urgent ? 0 : cure.Keep) && Spare(healer, cure.Action, orExtra: !urgent) && !KeepsThePetFree(healer, cure.Action)
        && (cure.While == 0 || healer.Body.HasStatus(cure.While)) && (cure.Except == 0 || !healer.Body.HasStatus(cure.Except)) && (cure.First != 0 || !BotHands.IsGcd(cure.Action) || !healer.Body.HasStatus(EukrasiaUp));

    private bool Press(BotHands healer, Cure cure, SimCharacter target, Action? cut = null)
    {
        if (cure.First != 0 && !healer.Body.HasStatus(EukrasiaUp)) return healer.Use(cure.First, healer.Body);
        return (cure.OnBoss ? BossFor(healer.Body, cure.Action) : target) is { } on && healer.Use(cure.Action, on, cut);
    }

    private bool Give(BotHands healer, Cure cure, SimCharacter target, IEnumerable<SimCharacter> reached, float lands)
    {
        var coming = reached.Select(who => (who, Amount(healer, cure, who) * 0.9f, now + lands, cure.Party ? target : null, RadiusOf(cure), now + lands - (cure.Party ? PartyHealLands : HealLands))).ToList();
        var onlyBegun = cure.First != 0 && !healer.Body.HasStatus(EukrasiaUp);
        if (!Press(healer, cure, target, cut: () => onTheWay.RemoveAll(coming.Contains))) return false;
        if (onlyBegun) return true;
        onTheWay.AddRange(coming);
        return true;
    }

    private const float TopsUpBelow = 0.93f, TopsUpOneBelow = 0.80f, Lasting = 0.97f;

    private const float TightFrom = 0.85f;
    private const float WorthHurrying = 0.58f;

    // Of their max, what they have as a heal pressed now would land: a spell is begun before the hit it makes up for.
    private float LeftAt(SimCharacter who, float lands)
        => (MathF.Max(0f, Hp(who) - Coming(who, lands - 0.1f).Sum(c => MathF.Max(0f, c.Amount - Shield(who)))) + OnTheWay(who)) / Max(who);

    // Nothing is about to kill anyone: the spells that cost nothing, one healer's worth at a time.
    private void TopUp(BotHands healer, IReadOnlyList<Need> needs)
    {
        if (needs.Count == 0 || TopUpParty(healer, needs)) return;
        // Not whoever the next hit leaves at their last HP whatever they have.
        var worst = needs.Where(n => n.From < 0.7f || n.Who.HasStatus(WalkingDead)).DefaultIfEmpty(needs.MinBy(n => LeftAt(n.Who, 0.7f))).MinBy(n => LeftAt(n.Who, 0.7f)).Who;
        if (LeftAt(worst, 0.7f) >= TopsUpOneBelow) return;
        foreach (var cure in Cures[healer.Job].Where(c => !c.Party && !c.OnlyIfLow && !c.Shields && (!c.TanksOnly || IsTank(worst)) && (c.Leaves == 0 || !worst.HasStatus(c.Leaves)) && Usable(healer, c)))
            if ((BotHands.CastTime(cure.Action) == 0f || healer.Standing) && Give(healer, cure, worst, [worst], 1f)) return;
    }

    private bool TopUpParty(BotHands healer, IReadOnlyList<Need> needs)
    {
        var much = needs.Average(n => LeftAt(n.Who, 1.5f + PartyHealFrom)) < WorthHurrying;
        foreach (var cure in InOrder(healer).Where(c => c.Party && !c.Shields && Usable(healer, c)).OrderByDescending(c => much ? Amount(healer, c, healer.Body) : 0f))
        {
            if (Keeps(healer, cure)) continue;
            var cast = healer.Hurried ? 0f : BotHands.CastTime(cure.Action);
            if (cast > 0f && !healer.Standing && !healer.Hurried)
            {
                if (healer.GcdReady && needs.Average(n => LeftAt(n.Who, PartyHealFrom)) < WorthHurrying && healer.Hurry()) return true;
                continue;
            }
            var reached = Within(healer, cure).ToHashSet();
            var lands = MathF.Max(0f, cast - 0.5f) + PartyHealFrom;
            var worth = needs.Where(n => reached.Contains(n.Who)).Select(n => MathF.Min(Lasting, LeftAt(n.Who, lands))).ToList();
            if (worth.Count * 2 < needs.Count || worth.Average() >= TopsUpBelow) continue;
            if (cure.Leaves != 0 && worth.Count > 0 && reached.Count(m => m.HasStatus(cure.Leaves)) * 2 > worth.Count) continue;
            if (Give(healer, cure, Around(healer, cure), reached, HealLands)) return true;
        }
        return false;
    }

    // ── What the plan leaves short ───────────────────────────────────────────

    private static readonly MitButton[] Party =
    [
        MitButton.Reprisal, MitButton.Addle, MitButton.Feint, MitButton.RangedParty, MitButton.TankParty, MitButton.SacredSoil, MitButton.Plenary,
        MitButton.Temperance, MitButton.Illumination, MitButton.Expedient,
    ];

    private bool HasPlannedNow(BotHands who) => planned.Any(p => p.Bot == who && !p.Over && p.Required && !p.Button.IsHeal && now > p.At - OnePress && now < p.HitAt);

    private const float NetAhead = 4f, TooLateToHeal = 2.4f;

    // A hit on everyone that full HP wouldn't hold, a few seconds off: one more button of whoever has one to spare.
    private void Net()
    {
        netAt = now + 0.35f;
        var close = Alive.Select(NeedOf).Where(n => n.FirstOver is > 0.8f and < NetAhead || n.Missing > 0f && n.By is > 0.8f and < TooLateToHeal).ToList();
        if (close.Count < 2) return;
        foreach (var button in Party)
            foreach (var who in hands.Where(h => h.Free && !h.Body.ActionsLocked && !HasPlannedNow(h) && button.HasIt(h.Seat.ClassJob)))
            {
                var action = button.ActionOf(who.Seat.ClassJob);
                // What only some groups add later can wait.
                if (!Spare(who, action, orExtra: false) || button.IsUp(world) || button.OnBoss && !InReach(who.Body, action)) continue;
                if (button == MitButton.PassageOfArms) TurnBack(who);
                if (who.Use(action, TargetOf(button, action, who))) return;
            }
    }

    private void TurnBack(BotHands who) => who.Body.SetRotation(AutoHeals.BackTo(who.Body, Alive.Where(m => m != who.Body).ToList()));
}
