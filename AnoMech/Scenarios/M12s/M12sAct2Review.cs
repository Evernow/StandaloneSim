using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

public sealed class M12sAct2Review(Pull pull, M12sPlayed played) : M12sReview(pull, played)
{
    private const float PulledIn = 125.75f, FreeAgain = 130.66f, CircleHitsAfter = 3f, ConstrictorAt = 165.4f, SplattershedAt = 178.03f;
    private const float CircleRadius = 5f, BurstRadius = 4f, TowerRadius = 3f, CoilFrom = 9f, CoilTo = 13f, HalfTheGap = 15f;
    private const float AtTheWall = 8.1f, InTheTower = 7f, Outside = 14.1f, BreaksAfter = 20.7f, KillsAfter = 5.45f;
    private const float StepsOff = 0.7f, UsuallyBreaks = 3f, TowerAfterBreak = 1.2f, TowerTakes = 3f, EmptyAfter = 1.46f, OutOfReach = 12f, WayBack = 1.3f, Chained = 0.03f;
    private static readonly string[] Places = ["First", "Second", "Third", "Fourth"];
    private static readonly uint[] Towers = [ActionId.RoilingMassAlpha, ActionId.RoilingMassBeta];

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Name("Lindwurm", "The boss of the first phase. He stays at the north edge, except in Act 2."),
        Name("Phagocyte Spotlight", "Four circles on the floor, one after the other. Each leaves a blob behind."),
        Name("blob", "The lump each of the four circles leaves on the floor. Later a tower comes up around each one, in the same order.", "blobs"),
        Name("Bonds of Flesh", "The debuff with your letter and your timer. When it runs out, it chains you to the one other person with the same number."),
        Name("Alpha", "The letter of four of you. Alpha runs out of the coil to break the chain, and takes a tower at a blob."),
        Name("Beta", "The letter of the other four. Beta stays inside the coil to break the chain, and takes a tower that another Beta's chain left.", "Betas"),
        Name("First in Line", "Your number. The pairs go in this order, one after the other.", "Second in Line", "Third in Line", "Fourth in Line"),
        Name("chain", "The line between the two of a pair once their Bonds of Flesh have run out. It breaks when they get far enough apart, and then it bursts on both of them.", "chains"),
        Name("coil", "Lindwurm himself, lying in a ring around the middle. He turns again and again, and touching him while he turns kills."),
        Name("gap", "The only way out of the coil, between his head and his tail. Every time he turns, it moves a quarter counterclockwise."),
        Name("Magic Vulnerability Up", "A debuff from your own chain when it breaks. While you have it, a tower kills you, and so does Splattershed."),
        Name("Poison Resistance Down", "A debuff from every tower. While you have it, a second tower kills you."),
        Name("Constrictor", "The end of the coil: he pulls it tight and kills everyone still inside."),
        Name("Splattershed", "A hit on everyone, at the end of Act 2 and of Curtain Call."),
    ];

    public override PullReview Build(string scenario, string strat, IReadOnlyList<ReviewWaymark> placed)
    {
        waymarks = placed;
        return base.Build(scenario, strat, placed);
    }

    private IReadOnlyList<ReviewWaymark> waymarks = [];

    // -- Who has what --

    private int NumberOf(PartyRole role) => Rolls.InLine(role);
    private bool IsAlpha(PartyRole role) => Rolls.Alphas.Contains(role);
    private PartyRole End(int number, bool alpha) => Rolls.InLine(number, alpha);
    private PartyRole PartnerOf(PartyRole role) => End(NumberOf(role), !IsAlpha(role));
    private static string Letter(bool alpha) => alpha ? "Alpha" : "Beta";
    private static string InLine(int number) => $"{Places[number - 1]} in Line";
    // Of both kinds, the one with that number goes to the pair two on, and the other way round.
    private int TowerOf(PartyRole role) => M12sCoil.SoakedBy(NumberOf(role));
    private PartyRole SoakerOf(int tower, bool blob) => End(M12sCoil.SoakedBy(tower), blob);

    // -- Where --

    private Vector2 GapAfter(int turn) => Flat(M12sCoil.Gap(Rolls, turn).Apply(new Vector3(0f, 0f, -1f)));
    private Vector2 GapOf(int number) => GapAfter(M12sCoil.LeavesByTurn(number));
    private Vector2 Blob(int number) => Flat(M12sCoil.Blob(Rolls, number));
    private Vector2 TowerPlace(PartyRole role) => IsAlpha(role) ? Blob(TowerOf(role)) : -GapOf(TowerOf(role)) * AtTheWall;
    private string BlobPlace(int number) => number <= 2 ? $"just {Dir(Blob(number))} of the middle" : $"in the {Toward(Blob(number))}";
    private bool RunsPastTheNextExit(int number) => Turned(GapOf(number), Blob(number + 2)) < -MathF.PI / 2f;

    // Where a chain breaks outside, by the waymark in that gap.
    private string PastTheMark(Vector2 gap)
        => waymarks.Where(w => Vector2.Dot(new Vector2(w.X, w.Z), gap) is var ahead && ahead > AtTheWall && Vector2.Distance(new Vector2(w.X, w.Z), gap * ahead) < 2f).Cast<ReviewWaymark?>().FirstOrDefault() is { } mark
            ? $"{(Outside - new Vector2(mark.X, mark.Z).Length() is var past && past > 3f ? "a few steps past" : past > 1f ? "just past" : "at")} waymark {MarkName(mark.Slot)}" : "a step past the coil";

    // -- When --

    private IEnumerable<PullHit> Bursts(int number)
        => Pull.HitsOf(ActionId.DramaticLysisChain).Where(h => h.Time > M12sCoil.ChainedAt(number) + 1f && h.Time < M12sCoil.ChainedAt(number) + 6.2f);
    private float? BrokeAt(int number) => Bursts(number).FirstOrDefault()?.Time;
    private float Breaks(int number) => BrokeAt(number) ?? M12sCoil.ChainedAt(number) + UsuallyBreaks;
    private IEnumerable<(PullHit Hit, int Number, bool Blob)> TowerHits => Pull.HitsOf(Towers).Where(h => h.Aimed is null).Select(h => h.ActionId == ActionId.RoilingMassAlpha
        ? (h, M12sCoil.Places.OrderBy(n => Vector2.Distance(Blob(n), h.Caster)).First(), true)
        : (h, M12sCoil.Places.LastOrDefault(n => h.Time > M12sCoil.ChainedAt(n) + 5.5f, 1), false));
    private float GoesOff(int number, bool blob) => blob ? M12sCoil.BlobTowerAt(number) + TowerTakes : Breaks(number) + TowerAfterBreak + TowerTakes;

    private enum Leg { Circles, Middle, Chain, Tower, LastWay, Outside }

    private Leg LegOf(PartyRole role, float time)
    {
        var (number, alpha, tower) = (NumberOf(role), IsAlpha(role), TowerOf(role));
        if (time < PulledIn) return Leg.Circles;
        var tied = M12sCoil.ChainedAt(number);
        if (time >= tied && time <= (BrokeAt(number) ?? tied + KillsAfter) + 0.3f) return Leg.Chain;
        var isBeforeTheTower = !alpha ? time < Breaks(tower) : number > 2 ? time < FreeAgain : time < tied;
        var isPastTheTower = time > GoesOff(tower, alpha) + 0.3f;
        if (!isBeforeTheTower && !isPastTheTower) return Leg.Tower;
        return isPastTheTower && time > tied ? alpha ? Leg.Outside : Leg.LastWay : Leg.Middle;
    }

    protected override Vector2? Planned(PartyRole role, float time) => LegOf(role, time) switch
    {
        Leg.Chain when time < M12sCoil.ChainedAt(NumberOf(role)) + StepsOff => Vector2.Zero,
        Leg.Chain => IsAlpha(role) ? GapOf(NumberOf(role)) * Outside : -GapOf(NumberOf(role)) * AtTheWall,
        Leg.Tower => IsAlpha(role) ? TowerPlace(role) : Vector2.Normalize(TowerPlace(role)) * InTheTower,
        Leg.Outside => NumberOf(role) <= 2 ? TowerPlace(role) : GapOf(NumberOf(role)) * Outside,
        Leg.LastWay when time > M12sCoil.TurnAt(M12sCoil.LastTurn) + M12sCoil.Opens => GapAfter(M12sCoil.LastTurn) * Outside,
        _ => Vector2.Zero,
    };

    // -- What it was --

    protected override void Describe()
    {
        Fact("Your debuffs", r => $"{Letter(IsAlpha(r))}, {InLine(NumberOf(r))}");
        Fact("Your chain", r => IsAlpha(r) ? $"with {You(PartnerOf(r))}, out through the gap in the {Dir(GapOf(NumberOf(r)))}" : $"with {You(PartnerOf(r))}, inside the coil in the {Dir(-GapOf(NumberOf(r)))}");
        Fact("Your tower", r => IsAlpha(r) ? $"at the {Nth(TowerOf(r) - 1)} blob, {BlobPlace(TowerOf(r))}" : $"where {Your(End(TowerOf(r), false))} chain breaks, in the {Dir(-GapOf(TowerOf(r)))}");

        Step("Circles", M12sCoil.SpotlightAt(1) + CircleHitsAfter, $"Phagocyte Spotlight. In order: {string.Join(", ", M12sCoil.Places.Select(BlobPlace))}.", r =>
            M12sCoil.Places.Where(n => Around(M12sCoil.SpotlightAt(n) + CircleHitsAfter, ActionId.PhagocyteSpotlightAct2).Any(h => h.Hits.Contains(r) && Vector2.Distance(h.Caster, Blob(n)) < 1f)).ToList() is { Count: > 0 } hit
                ? $"The {Nth(hit[0] - 1)} one hit {You(r)}." : $"None of them hit {You(r)}.");
        Step("Cruel Coil", PulledIn, $"He pulls everyone into the middle and lies down around them. The first gap was {Dir(GapAfter(0))}.", r => $"{You(r)} {Was(r)} pulled in from {Ground(At(r, PulledIn))}.");
        foreach (var number in M12sCoil.Places)
        {
            Step($"Chain {number}", M12sCoil.ChainedAt(number) + UsuallyBreaks, $"{You(End(number, true))} out through the gap in the {Dir(GapOf(number))}, {You(End(number, false))} inside, in the {Dir(-GapOf(number))}.", r => ChainResult(r, number));
            Step($"Towers {number}", M12sCoil.BlobTowerAt(number) + TowerTakes, $"The {Nth(number - 1)} blob's for {You(SoakerOf(number, true))}, and the one {Your(End(number, false))} chain left for {You(SoakerOf(number, false))}.", r => TowerResult(r, number));
        }
        Step("Constrictor", ConstrictorAt, "He pulls the coil tight. Everyone has to be out.", r => At(r, ConstrictorAt).Length() < CoilTo ? $"{You(r)} {Was(r)} still inside." : $"{You(r)} {Was(r)} out.");
        Step("Splattershed", SplattershedAt, "It hits everyone.", r => $"{You(r)} {Was(r)} {Ground(At(r, SplattershedAt))}.");

        DrawBlobs();
        DrawChains();
        DrawCoil();
        foreach (var (status, alpha) in new[] { (StatusId.BondsOfFleshAlpha, true), (StatusId.BondsOfFleshBeta, false), (StatusId.UnbreakableFleshAlpha, true), (StatusId.UnbreakableFleshBeta, false) })
            foreach (var role in Everyone.Where(r => IsAlpha(r) == alpha))
                TagHeld(role, status, alpha ? Red : Yellow, $"{(alpha ? "α" : "β")}{NumberOf(role)}");
        TagWhileHeld(StatusId.MagicVulnerabilityUp, Purple, _ => "vuln");
        TagWhileHeld(StatusId.PoisonResistanceDown, Green, _ => "had one");
    }

    private string ChainResult(PartyRole role, int number)
    {
        if (NumberOf(role) != number) return $"Not {Your(role)} chain. {You(role)} {Was(role)} {Ground(At(role, Breaks(number)))}.";
        return BrokeAt(number) is { } broke ? $"It broke with {You(role)} {Ground(At(role, broke))}."
            : Pull.End < M12sCoil.ChainedAt(number) + KillsAfter ? $"It hadn't broken yet. {You(role)} {Was(role)} {Ground(At(role, Pull.End))}." : $"It didn't break. {You(role)} {Was(role)} {Ground(At(role, M12sCoil.ChainedAt(number) + KillsAfter))}.";
    }

    private string TowerResult(PartyRole role, int number)
    {
        foreach (var blob in new[] { true, false })
            if (TowerHits.FirstOrDefault(t => t.Number == number && t.Blob == blob && t.Hit.Hits.Contains(role)).Hit is not null)
                return SoakerOf(number, blob) == role ? $"{You(role)} took {Their(role)} tower." : $"{You(role)} {Was(role)} in {Your(SoakerOf(number, blob))} tower.";
        return TowerOf(role) == number ? $"{You(role)} {Verb(role, "weren't", "wasn't")} in {Their(role)} tower." : $"{You(role)} had none of these.";
    }

    private void TagHeld(PartyRole role, ushort status, uint color, string label)
    {
        var changes = Pull.Statuses.Where(s => s.Role == role && s.StatusId == status).ToList();
        for (var i = 0; i < changes.Count; i++)
            if (changes[i].Stacks > 0) Tag(changes[i].Time, i + 1 < changes.Count ? changes[i + 1].Time : Pull.End + 1f, role, color, label);
    }

    private void DrawBlobs()
    {
        foreach (var number in M12sCoil.Places)
        {
            var (shows, tower) = (M12sCoil.SpotlightAt(number), M12sCoil.BlobTowerAt(number));
            Circle(shows, shows + CircleHitsAfter, Blob(number), CircleRadius, Orange, $"{number}");
            Circle(shows + CircleHitsAfter, tower, Blob(number), 1f, Red, $"{number}", filled: true);
            Circle(tower, tower + TowerTakes, Blob(number), TowerRadius, Red, $"α{M12sCoil.SoakedBy(number)}");
        }
    }

    private void DrawChains()
    {
        foreach (var number in M12sCoil.Places)
        {
            var (from, alpha, beta) = (M12sCoil.ChainedAt(number), End(number, true), End(number, false));
            if (from > Pull.End) return;
            Line(from, BrokeAt(number) ?? MathF.Min(Pull.End, from + KillsAfter), alpha, beta, Green, Length(number), null);
            foreach (var hit in TowerHits.Where(t => !t.Blob && t.Number == number).Select(t => t.Hit).Take(1))
                Circle(hit.Time - TowerTakes - TowerAfterBreak, hit.Time, hit.Caster, TowerRadius, Yellow, $"β{M12sCoil.SoakedBy(number)}");
        }
    }

    private void DrawCoil()
    {
        for (var turn = 0; turn <= M12sCoil.LastTurn; turn++)
        {
            var from = turn == 0 ? PulledIn : M12sCoil.TurnAt(turn) + M12sCoil.Opens;
            var until = turn < M12sCoil.LastTurn ? M12sCoil.TurnAt(turn + 1) + M12sCoil.Shuts : M12sCoil.Gone;
            if (turn > 0) Ring(M12sCoil.TurnAt(turn) + M12sCoil.Shuts, from, Vector2.Zero, CoilFrom, CoilTo, Red, filled: true);
            foreach (var mark in Coil(turn)) Draw(mark with { From = from, Until = until });
        }
    }

    // As he lies there after a turn, his gap open.
    private IEnumerable<MapMark> Coil(int turn)
    {
        const int legs = 18;
        var (start, each) = (float.DegreesToRadians(HalfTheGap), (MathF.Tau - 2f * float.DegreesToRadians(HalfTheGap)) / legs);
        Vector2 On(float away, int leg) => TurnedBy(GapAfter(turn) * away, start + each * leg);
        for (var leg = 0; leg < legs; leg++)
            foreach (var away in new[] { CoilFrom, CoilTo })
                yield return new MapMark(MarkKind.Line, 0f, 0f, On(away, leg), Grey) { To = On(away, leg + 1) };
        foreach (var end in new[] { 0, legs })
            yield return new MapMark(MarkKind.Line, 0f, 0f, On(CoilFrom, end), Grey) { To = On(CoilTo, end) };
    }

    protected override uint? HitColor(PullHit hit) => hit.ActionId switch
    {
        ActionId.PhagocyteSpotlightAct2 or ActionId.DramaticLysisChain => Orange,
        ActionId.ConstrictorHits => Red,
        ActionId.RoilingMassAlpha => Red,
        ActionId.RoilingMassBeta => Yellow,
        _ => null,
    };

    // -- What went wrong --

    protected override Finding? ExplainPart(Failure f) => f.ActionId switch
    {
        ActionId.PhagocyteSpotlightAct2 => InACircle(f),
        ActionId.SkinsplitterRing => TouchedHim(f),
        ActionId.DramaticLysisChainRing => ChainHeld(f),
        ActionId.DramaticLysisChain => BesideAChain(f),
        ActionId.RoilingMassAlpha or ActionId.RoilingMassBeta => f.Hit.Aimed is null ? InATower(f) : LeftToSomebodyElse(f),
        ActionId.UnmitigatedExplosionTower => TowerLeftEmpty(f),
        ActionId.ConstrictorHits => Stood(f, "$ # still inside the coil when he pulled it tight.", LeaveMove, "Constrictor kills everyone who is still in there."),
        ActionId.SplattershedHits => StillWeak(f, ChainRule, r => ChainMove(r, SlipOf(r, Breaks(NumberOf(r))))),
        _ => null,
    };

    // Out with their chain, and on over the north or south edge.
    protected override Finding? Fell(Failure f)
    {
        var (role, number) = (f.Victim, NumberOf(f.Victim));
        return f.Victims.Count == 1 && IsAlpha(role) && f.Time > M12sCoil.ChainedAt(number) && f.Time < Breaks(number) + 1.5f && MathF.Abs(GapOf(number).Y) > 0.5f && Vector2.Dot(At(role, f.Time), GapOf(number)) > CoilTo && MathF.Abs(At(role, f.Time).X) < CoilFrom
            ? BlameIn($"Chain {number}", f.Time, [role], $"{You(role)} ran off the edge with {Their(role)} chain.", "There's no wall here, and whoever goes over the edge dies.", ChainMove(role, ChainSlip.OverTheEdge)) : base.Fell(f);
    }

    private Finding? InACircle(Failure f)
    {
        var number = M12sCoil.Places.OrderBy(n => Vector2.Distance(Blob(n), f.Hit.Caster)).First();
        return Stood(f, $"$ # in the {Nth(number - 1)} Phagocyte Spotlight, {BlobPlace(number)}.", r => CircleMove(r, number), "One of those circles is enough to kill.");
    }

    private Finding? TouchedHim(Failure f)
    {
        var turn = M12sCoil.TurnsBy(f.HitTime);
        bool IsIn(PartyRole role, int gap) => IsInTheGap(role, gap, f.HitTime);
        bool MeantOut(PartyRole role) => SpotOf(role, f.HitTime).Length() > CoilTo;
        bool IsNearerTheMiddle(PartyRole role) => At(role, f.HitTime).Length() <= (CoilFrom + CoilTo) / 2f;
        return Stood(f, by => by.All(MeantOut) && by.All(r => IsIn(r, turn - 1)) ? $"{You(by)} {Was(by)} still in the gap when he turned again."
                : by.All(r => LegOf(r, f.HitTime) == Leg.Chain && IsAlpha(r) && IsIn(r, turn)) ? $"{You(by)} ran for the gap before it had opened."
                : by.All(r => MeantOut(r) && !IsNearerTheMiddle(r)) ? $"{You(by)} stood too close to the outside of the coil when he turned."
                : by.All(r => !MeantOut(r) && IsNearerTheMiddle(r)) ? $"{You(by)} stood too close to the inside of the coil when he turned."
                : $"{You(by)} touched him while he turned.",
            r => CoilMove(r, f.HitTime), "While he turns there's no gap, and he kills everyone he touches.") ?? OnTheWayToATowerOutside(f);
    }

    // It comes up wherever its Beta was, and someone has to go and get it there.
    private Finding? OnTheWayToATowerOutside(Failure f)
    {
        if (f.Victims.Count > 1 || IsAlpha(f.Victim)) return null;
        var (beta, number) = (End(TowerOf(f.Victim), false), TowerOf(f.Victim));
        var left = BrokeAt(number) ?? M12sCoil.ChainedAt(number) + KillsAfter;
        if (f.HitTime < left || f.HitTime > left + 8f || At(beta, left).Length() < CoilTo - 0.5f) return null;
        var then = $"The tower {Your(beta)} chain left came up outside the coil, and {You(f.Victim)} ran into him on the way there.";
        return Alive(beta, f.HitTime) ? BlameIn($"Chain {number}", left, [beta], $"{You(beta)} went out of the coil with {Their(beta)} chain, and Beta has to stay in.", then, ChainMove(beta, ChainSlip.WentOut)) : Follows([beta], then);
    }

    private bool IsInTheGap(PartyRole role, int turn, float time)
        => Vector2.Dot(At(role, time), GapAfter(turn)) is var ahead && ahead > 0f && Vector2.Distance(At(role, time), GapAfter(turn) * ahead) < 3.5f;

    private float Length(int number) => Apart(End(number, true), End(number, false), M12sCoil.ChainedAt(number) + Chained) + BreaksAfter;

    private Finding? ChainHeld(Failure f)
    {
        var number = NumberOf(f.Victim);
        var (alpha, beta, tied) = (End(number, true), End(number, false), M12sCoil.ChainedAt(number) + Chained);
        PartyRole[] pair = [alpha, beta];
        const string how = "It has to be stretched about 20 yalms farther than it was when it appeared. If it's still there a moment after his next turn, it kills.";
        var by = WhoseFault(f.HitTime, pair, p => Vector2.Distance(p(alpha), p(beta)) <= Length(number));
        if (by.Count == 0 && WhoseFault(tied, pair, p => Vector2.Distance(p(alpha), p(beta)) + BreaksAfter >= Outside + AtTheWall - 0.3f) is { Count: > 0 } apart)
            return BlameIn($"Chain {number}", tied, apart, $"{You(apart)} {Verb(apart, "weren't", "wasn't")} in the middle when the chain appeared.", $"The farther apart {You(pair)} are at that moment, the farther {They(pair)} have to run, and this time there wasn't enough room for it. {how}", apart.Select(TogetherMove));
        if (by.Count == 0 && HeldUpByALateTower(number) is { } late) return late;
        if (by.Count == 0) by = f.Victims.Where(v => pair.Contains(v) && IsShortOfTheirPlace(v, f.HitTime)).ToList();
        if (by.Count == 0) return null;
        var what = by.Count > 1 ? $"{You(by)} didn't break {Their(by)} chain in time." : SlipOf(by[0], f.HitTime) switch
        {
            ChainSlip.StayedIn => $"{You(by)} didn't get out of the coil with {Their(by)} chain.",
            ChainSlip.StoppedShort => $"{You(by)} didn't run far enough out with {Their(by)} chain.",
            ChainSlip.WentOut => $"{You(by)} went out of the coil with {Their(by)} chain, and Beta has to stay in.",
            _ => $"{You(by)} {Verb(by, "weren't", "wasn't")} at the inside of the coil across from the gap, so the chain didn't break.",
        };
        return BlameIn($"Chain {number}", f.HitTime, by, what, how, by.Select(r => ChainMove(r, SlipOf(r, f.HitTime))));
    }

    private bool IsShortOfTheirPlace(PartyRole role, float time)
        => Vector2.Dot(At(role, time), IsAlpha(role) ? GapOf(NumberOf(role)) : -GapOf(NumberOf(role))) < (IsAlpha(role) ? 12.6f : 6.5f);

    private Finding? HeldUpByALateTower(int number)
    {
        var (before, beta) = (number - 2, End(number, false));
        if (before < 1 || BrokeAt(before) is null || GoesOff(before, false) < M12sCoil.ChainedAt(number) - WayBack || At(beta, M12sCoil.ChainedAt(number)).Length() < 1.5f) return null;
        PartyRole[] pair = [End(before, true), End(before, false)];
        var usual = M12sCoil.ChainedAt(before) + UsuallyBreaks + 0.5f;
        var by = WhoseFault(usual, pair, p => Vector2.Distance(p(pair[0]), p(pair[1])) <= Length(before));
        return by.Count == 0 ? null : BlameIn($"Chain {before}", usual, by, $"{You(by)} broke {Their(by)} chain too late.",
            $"The tower it leaves is late then too, and {You(beta)} {Was(beta)} still in it when {Their(beta)} own chain appeared. From there {You(beta)} couldn't get far enough away from {You(End(number, true))} any more.", by.Select(r => ChainMove(r, SlipOf(r, usual))));
    }

    private ChainSlip SlipOf(PartyRole role, float time)
        => At(role, time).Length() is var away && IsAlpha(role) ? away < CoilFrom + 0.5f ? ChainSlip.StayedIn : ChainSlip.StoppedShort : away > CoilTo - 0.5f ? ChainSlip.WentOut : ChainSlip.NotAcross;

    private Finding? BesideAChain(Failure f)
    {
        var number = M12sCoil.Places.FirstOrDefault(n => Bursts(n).Contains(f.Hit));
        if (number == 0) return null;
        var owner = new[] { true, false }.Select(alpha => End(number, alpha)).OrderBy(r => Vector2.Distance(At(r, f.HitTime), f.Hit.Caster)).First();
        var others = f.Hit.Hits.Where(r => r != owner).ToList();
        var by = WhoseFault(f.HitTime, [owner, .. others], p => others.Any(o => Vector2.Distance(p(o), p(owner)) <= BurstRadius + Edge));
        if (by.Count == 0) return null;
        var how = $"A chain that breaks bursts on both ends, and each burst reaches {Yalms(BurstRadius)}. It may hit nobody but the two who had the chain.";
        if (by.Contains(owner)) return BlameIn($"Chain {number}", f.HitTime, [owner], $"{You(owner)} broke the chain too close to {You(others)}.", how, ChainMove(owner, IsAlpha(owner) ? ChainSlip.StoppedShort : MathF.Abs(Vector2.Dot(At(owner, f.HitTime), GapAfter(NumberOf(owner)))) > 2f ? ChainSlip.Sideways : ChainSlip.TooNear));
        var ranInto = by.Where(r => IsAlpha(r) && NumberOf(r) <= 2 && NumberOf(r) == number - 1 && At(r, f.HitTime).Length() > CoilTo - 0.5f).ToList();
        return BlameIn($"Chain {number}", f.HitTime, by, ranInto.Count == by.Count ? $"{You(by)} {Was(by)} right where {You(owner)} came out when that chain broke." : $"{You(by)} {Was(by)} too close to {You(owner)} when that chain broke.", how,
            by.Select(r => ranInto.Contains(r) ? RoundMove(r) : AwayMove(r, owner, f.HitTime)));
    }

    // -- Towers --

    private string TowerName(int number, bool blob) => blob ? $"the {Nth(number - 1)} blob's tower" : $"the tower {Your(End(number, false))} chain left";

    private Finding? InATower(Failure f)
    {
        var (hit, number, blob) = TowerHits.First(t => t.Hit == f.Hit);
        var weak = f.Victims.Where(v => Has(v, StatusId.MagicVulnerabilityUp, f.HitTime)).ToList();
        if (weak.Count > 0) return StoodInOne(hit, number, blob, weak, f.HitTime);
        // Their own, after one that wasn't: that one is where it went wrong.
        var victim = f.Victim;
        var first = TowerHits.LastOrDefault(t => t.Hit.Time < f.HitTime - 0.2f && t.Hit.Hits.Contains(victim));
        return SoakerOf(number, blob) == victim && first.Hit is not null ? StoodInOne(first.Hit, first.Number, first.Blob, [victim], f.HitTime) ?? (first.Blob && !blob ? InTwoAtOnce(number, first.Number, victim) : null) : StoodInOne(hit, number, blob, f.Victims, f.HitTime);
    }

    // A beta broke their chain so close to a blob that whoever takes the tower they left is in the blob's too.
    private Finding? InTwoAtOnce(int number, int blob, PartyRole soaker)
    {
        var beta = End(number, false);
        if (BrokeAt(number) is not { } broke || Off(beta, broke) <= BarelyOff) return null;
        var then = $"The tower that chain left came up right beside the {Nth(blob - 1)} blob's, so {You(soaker)} {Was(soaker)} in both at once, and one is all anybody can take.";
        return Alive(beta, broke + 1f) ? BlameIn($"Chain {number}", broke, [beta], $"{You(beta)} broke the chain too close to the {Nth(blob - 1)} blob.", then, ChainMove(beta, ChainSlip.Sideways)) : Follows([beta], then);
    }

    private Finding? StoodInOne(PullHit hit, int number, bool blob, IReadOnlyList<PartyRole> who, float died)
    {
        var by = who.Where(v => Vector2.Distance(SpotOf(v, hit.Time), hit.Caster) > TowerRadius && Off(v, hit.Time) > BarelyOff).ToList();
        if (by.Count == 0) return LeftWeakByABurst(hit, who) ?? (blob ? null : TowerInTheWay(number, who));
        var (soaker, own) = (SoakerOf(number, blob), !blob && by.All(r => NumberOf(r) == number));
        var weak = by.All(r => Has(r, StatusId.MagicVulnerabilityUp, hit.Time));
        var step = $"Towers {number}";
        if (own) return BlameIn(step, hit.Time, by, $"{You(by)} stayed where {Their(by)} own chain broke, and that's where its tower comes up.", $"{You(by)} still had Magic Vulnerability Up from the chain, and nobody lives through a tower with that.", by.Select(BackInMove));
        return BlameIn(step, hit.Time, by, $"{You(by)} {Was(by)} in {TowerName(number, blob)}, and that one was {Your(soaker)}.",
            weak ? $"{You(by)} still had Magic Vulnerability Up from {Their(by)} own chain, and nobody lives through a tower with that."
                : died > hit.Time + 0.5f ? $"Every tower leaves Poison Resistance Down, and with that on, {Their(by)} own tower killed {Them(by)}." : $"{You(by)} still had Poison Resistance Down from an earlier tower, and with that on, the next one kills.",
            by.Select(r => OnlyOwnMove(r, soaker, hit.Time)));
    }

    // Right where they belong, but someone else's chain had burst on them.
    private Finding? LeftWeakByABurst(PullHit tower, IReadOnlyList<PartyRole> who)
    {
        foreach (var number in M12sCoil.Places)
            foreach (var burst in Bursts(number).Where(b => b.Time < tower.Time && b.Time > tower.Time - 9f && who.All(b.Hits.Contains) && !who.Any(w => NumberOf(w) == number)))
            {
                var owner = burst.Hits.Where(r => NumberOf(r) == number).OrderBy(r => Vector2.Distance(At(r, burst.Time), burst.Caster)).FirstOrDefault();
                if (NumberOf(owner) == number) return Follows([owner], $"The burst left {You(who)} with Magic Vulnerability Up, and nobody lives through a tower with that.");
            }
        return null;
    }

    private Finding? LeftToSomebodyElse(Failure f)
    {
        if (TowerHits.LastOrDefault(t => MathF.Abs(t.Hit.Time - f.HitTime) < 0.3f && SoakerOf(t.Number, t.Blob) == f.Victim) is not { Hit: { } hit } tower) return null;
        var (role, name) = (f.Victim, TowerName(tower.Number, tower.Blob));
        return BlameIn($"Towers {tower.Number}", hit.Time, [role], $"{You(role)} {Verb(role, "weren't", "wasn't")} in {name}, and {You(hit.Hits)} {Was(hit.Hits)} in it instead.",
            "Every tower is for one person. Whoever takes someone else's has Poison Resistance Down from it, and then their own tower kills them.",
            [TowerMove(role, hit.Time, "Go into your own tower, also when someone else is in it."), .. hit.Hits.Select(r => OnlyOwnMove(r, role, hit.Time))]);
    }

    // It comes up wherever its Beta was, also on people who are where they belong.
    private Finding? TowerInTheWay(int number, IReadOnlyList<PartyRole> hit)
    {
        var beta = End(number, false);
        if (BrokeAt(number) is not { } broke || Off(beta, broke) <= BarelyOff) return null;
        return BlameIn($"Chain {number}", broke, [beta], $"{You(beta)} {Was(beta)} too close to the middle when {Their(beta)} chain broke.", $"The tower comes up right where Beta is at that moment. It reached {You(hit)} there, and that's one tower too many for {Them(hit)}.", ChainMove(beta, ChainSlip.TooNear));
    }

    private Finding? TowerLeftEmpty(Failure f)
    {
        var (tower, number, blob) = TowerHits.LastOrDefault(t => t.Hit.Hits.Count == 0 && f.HitTime - t.Hit.Time is > EmptyAfter - 0.4f and < EmptyAfter + 0.8f && Vector2.Distance(t.Hit.Caster, f.Hit.Caster) < 0.3f);
        if (tower is null) return null;
        var (soaker, name) = (SoakerOf(number, blob), TowerName(number, blob));
        var others = f.Victims.Where(v => v != soaker).ToList();
        if (!Alive(soaker, tower.Time)) return Follows([soaker], $"That left nobody for {name}, and an empty tower kills everyone who still has Magic Vulnerability Up from a chain: {You(others)}.");
        if (!blob && tower.Caster.Length() > OutOfReach && End(number, false) is var left && Breaks(number) is var then)
            return BlameIn($"Chain {number}", then, [left], $"{You(left)} broke the chain outside the coil.", $"Its tower comes up right where Beta is at that moment, and out there {You(soaker)} couldn't get to it. An empty tower kills everyone who still has Magic Vulnerability Up from a chain.", ChainMove(left, ChainSlip.WentOut));
        if (WhoseFault(tower.Time, [soaker], p => Vector2.Distance(p(soaker), tower.Caster) > TowerRadius).Count == 0)
            return blob ? null : BrokeAt(number) is { } broke && End(number, false) is var beta && Off(beta, broke) > BarelyOff
                ? BlameIn($"Chain {number}", broke, [beta], $"{You(beta)} broke the chain where {You(soaker)} couldn't get to the tower.", "The tower comes up right where Beta is at that moment, and an empty one kills whoever should have been in it and everyone who still has Magic Vulnerability Up.", ChainMove(beta, At(beta, broke).Length() > CoilFrom ? ChainSlip.WentOut : ChainSlip.NotAcross)) : null;
        var instead = TowerHits.FirstOrDefault(t => t.Hit != tower && MathF.Abs(t.Hit.Time - tower.Time) < 2f && t.Hit.Hits.Contains(soaker));
        return BlameIn($"Towers {number}", tower.Time, [soaker], instead.Hit is not null ? $"{You(soaker)} {Was(soaker)} in {TowerName(instead.Number, instead.Blob)}, and {Their(soaker)} own was {name}."
                : Paced([soaker], tower.Time, $"{You(soaker)} left {name} before it had gone off.", $"{You(soaker)} {Was(soaker)} still on {Their(soaker)} way to {name} when it went off.", $"{You(soaker)} {Verb(soaker, "weren't", "wasn't")} in {name}.", ""),
            $"An empty tower kills whoever should have been in it{(others.Count > 0 ? $", and everyone who still has Magic Vulnerability Up from a chain. This time that was {You(others)}" : "")}.", TowerMove(soaker, tower.Time, instead.Hit is not null ? "Go into your own tower instead." : LeftEarly(soaker, tower.Time) ? "Stay in it until it has gone off." : !blob ? "Go in as soon as the chain before it has burst." : number > 2 ? "Go straight to your blob once your own chain has burst." : "Go to your blob earlier."));
    }

    // -- What to do instead --

    private const string TurnsRule = "He turns a quarter counterclockwise every time, and the gap goes with his head: from A to D to C to B and round again. So you always know where the next one opens.";
    private const string ChainRule = "The pairs go in the order of their numbers, one each time he turns. Both wait in the middle, because the chain only counts how far you get from each other after it has appeared. Alpha always goes out through the gap, Beta always to the inside of the coil straight across from it. " + TurnsRule;
    private const string TowersRule = "There are four towers at the blobs and four where the chains of the Betas broke. Alpha takes the blobs, Beta takes the other four. Third and Fourth in Line take the first and the second one, First and Second in Line the third and the fourth. That way nobody has to go into a tower with Magic Vulnerability Up from their own chain, and everybody takes exactly one.";
    private const string CirclesRule = "The first two circles are always right beside the middle, straight across from each other. The third and the fourth are always out near the corners. The third is on the same half as the first, north or south, and the fourth on the same half as the second. Later a tower comes up at each of them, in the same order, so remember yours: Third in Line with Alpha takes the first, Fourth the second, First the third and Second the fourth.";
    private const string CoilRule = "Each time he turns, the gap shuts, everything in the ring he lies in is deadly for a moment, and then the gap opens again where his head stops. So the time to go through is right after a turn. " + TurnsRule;
    private const string LeaveRule = "He turns seven times, and Constrictor comes after the seventh. The last gap always opens right where the Beta with Fourth in Line broke their chain, and the one before it where Third in Line did. " + SplattershedRule;
    private const string SplattershedRule = "Splattershed hits everyone after that, and there's nothing to do for it but have some mitigation on.";

    private string Partner(PartyRole role) => You(PartnerOf(role));
    private string OwnDebuffs(PartyRole role) => $"You had {Letter(IsAlpha(role))} and {InLine(NumberOf(role))}";
    private IEnumerable<MapMark> Tower(Vector2 at, uint color) => [new MapMark(MarkKind.Circle, 0f, 0f, at, color) { Size = TowerRadius, Filled = true }];
    private static IEnumerable<MapMark> Burst(Vector2 at) => [new MapMark(MarkKind.Circle, 0f, 0f, at, Orange) { Size = BurstRadius, Filled = true }];

    private string RunApart(PartyRole role)
    {
        var gap = GapOf(NumberOf(role));
        return IsAlpha(role)
            ? $"The gap opens where his head stops, and for you that was {Toward(gap)}. Run straight out through it and don't stop until the chain breaks, {PastTheMark(gap)}. {Partner(role)} stays inside and runs the other way."
            : $"The gap opens where his head stops, {Toward(gap)}. {Partner(role)} runs out there, and you run the other way, {Toward(-gap)}, right up to the inside of the coil without touching him. Stay there until the chain breaks.";
    }

    private string AfterTheChain(PartyRole role) => IsAlpha(role) ? "" : " Then get away from there, back to the middle: its tower comes up right where you stood.";

    private enum ChainSlip { StayedIn, StoppedShort, OverTheEdge, NotAcross, WentOut, TooNear, Sideways }

    private Fix ChainMove(PartyRole role, ChainSlip slip)
    {
        var (number, at) = (NumberOf(role), IsAlpha(role) ? GapOf(NumberOf(role)) * Outside : -GapOf(NumberOf(role)) * AtTheWall);
        return Do(role, M12sCoil.ChainedAt(number) + UsuallyBreaks, $"{FirstOfAll(role, slip)} {ChainTurn(role)} Be in the middle, right on top of {Partner(role)}, before your Bonds of Flesh run out. When they do, the chain appears, and he turns at the same moment. {RunApart(role)}{AfterTheChain(role)}", ChainRule)
            with { Pictures = [ChainAppears(role), WholeFloor("Run apart", $"{(IsAlpha(role) ? "Out through the gap" : "To the inside, across from the gap")} until it breaks.", at, Coil(number + 1), StepFrom(Vector2.Zero, at), [new MapMark(MarkKind.Arrow, 0f, 0f, Vector2.Zero, Grey) { To = -at / at.Length() * (IsAlpha(role) ? AtTheWall : Outside) }])] };
    }

    private string FirstOfAll(PartyRole role, ChainSlip slip) => slip switch
    {
        ChainSlip.StayedIn => $"Go out through the gap as soon as it opens, because Alpha breaks the chain from outside.",
        ChainSlip.StoppedShort => $"Keep running once you're out, until the chain breaks: {PastTheMark(GapOf(NumberOf(role)))}.",
        ChainSlip.OverTheEdge => "Stop as soon as the chain has broken: in the north and the south the edge is only a step or two behind that.",
        ChainSlip.WentOut => "Stay inside the coil with your chain, because Beta breaks it from in there.",
        ChainSlip.Sideways => $"Go straight to the inside of the coil, {Toward(-GapOf(NumberOf(role)))}, and not off to the side of it.",
        ChainSlip.TooNear => $"Get right up to the inside of the coil, {Toward(-GapOf(NumberOf(role)))}, before the chain breaks.",
        _ => $"Go all the way to the inside of the coil, {Toward(-GapOf(NumberOf(role)))}.",
    };

    private string ChainTurn(PartyRole role) => $"{OwnDebuffs(role)}, so {(NumberOf(role) == 1 ? "yours was the first chain" : $"your chain came after {Your(End(NumberOf(role) - 1, true))}")}.";

    private Picture ChainAppears(PartyRole role) => WholeFloor("Wait for the chain", $"You and {Partner(role)} in the middle. The next gap opens {Dir(GapOf(NumberOf(role)))}.", Vector2.Zero, Coil(NumberOf(role)));

    private Fix TogetherMove(PartyRole role)
        => Do(role, M12sCoil.ChainedAt(NumberOf(role)), $"Get back to the middle before your Bonds of Flesh run out, right on top of {Partner(role)}. {ChainTurn(role)} When the chain appears, he turns at the same moment. {RunApart(role)}{AfterTheChain(role)}", ChainRule)
            with { Pictures = [ChainAppears(role)] };

    private Fix BackInMove(PartyRole role)
        => Do(role, Breaks(NumberOf(role)) + TowerAfterBreak + TowerTakes, $"The moment your chain has burst, go back to the middle. Its tower comes up right where you stood, and {You(SoakerOf(NumberOf(role), false))} takes it. You're only there to break the chain. {(NumberOf(role) <= 2 ? $"Your own tower comes later, where {Your(End(TowerOf(role), false))} chain breaks." : "You've already had your own tower.")}", TowersRule);

    private string BlobTower(PartyRole role)
    {
        var tower = TowerOf(role);
        return tower <= 2
            ? $"Your tower was at the {Nth(tower - 1)} blob, {BlobPlace(tower)}. It's inside the coil, so as soon as you can move again after he has pulled everyone in, go and stand on it. The tower comes up around it {(tower == 1 ? $"after {Your(End(1, true))} chain" : $"after {Your(End(2, true))} chain")}. Stay until it has gone off, then go back to the middle, because your own chain is next."
            : $"Your tower was at the {Nth(tower - 1)} blob, {BlobPlace(tower)}. When your chain has burst you're outside the coil, so walk around it to that blob. {PastTheExit(role)}Stand on it and stay until its tower has gone off.";
    }

    private string PastTheExit(PartyRole role)
        => !RunsPastTheNextExit(NumberOf(role)) ? "The short way doesn't go past any gap. "
            : $"The short way goes past the next gap, {Toward(GapOf(NumberOf(role) + 1))}, where {You(End(NumberOf(role) + 1, true))} comes out and bursts. Sprint past it right after your own chain, or wait before it until that chain has burst. ";

    private string ChainTower(PartyRole role)
    {
        var tower = TowerOf(role);
        return $"Your tower was the one {Your(End(tower, false))} chain left. It comes up right where they stood: at the inside of the coil, {Toward(-GapOf(tower))}, across from the gap. Wait in the middle until that chain has burst, then go in. Stay until it has gone off"
            + (tower <= 2 ? ", then go back to the middle, because your own chain is next." : ". That's your last job, and you leave by the next gap.");
    }

    private Fix TowerMove(PartyRole role, float when, string firstOfAll)
    {
        var (tower, alpha) = (TowerOf(role), IsAlpha(role));
        var goes = GoesOff(tower, alpha);
        return Do(role, goes, $"{firstOfAll} {OwnDebuffs(role)}. {(alpha ? BlobTower(role) : ChainTower(role))}", TowersRule)
            with { Pictures = [WholeFloor("Your tower", $"You were at the X.", TowerPlace(role), Coil(M12sCoil.TurnsBy(goes)), Tower(TowerPlace(role), alpha ? Red : Yellow), [BigX(At(role, when))])] };
    }

    private Fix OnlyOwnMove(PartyRole role, PartyRole whose, float when)
        => TowerMove(role, when, $"Leave that tower to {You(whose)} and take only your own.");

    private Fix RoundMove(PartyRole role)
    {
        var (next, blob) = (GapOf(NumberOf(role) + 1), Blob(TowerOf(role)));
        var other = End(NumberOf(role) + 1, true);
        var ends = blob - Vector2.Normalize(blob);
        var turn = Turned(GapOf(NumberOf(role)), blob);
        IEnumerable<MapMark> around = Enumerable.Range(0, 8).Select(i => new MapMark(i < 7 ? MarkKind.Line : MarkKind.Arrow, 0f, 0f, Way(i), Green) { To = Way(i + 1) });
        Vector2 Way(int leg) => leg == 8 ? ends : TurnedBy(GapOf(NumberOf(role)) * Outside, turn * leg / 8f);
        return Do(role, Breaks(NumberOf(role) + 1), $"Don't be anywhere near the next gap when {You(other)} comes out of it. Your chain has burst, and your tower was at the {Nth(TowerOf(role) - 1)} blob, {BlobPlace(TowerOf(role))}. {(RunsPastTheNextExit(NumberOf(role)) ? $"The short way there is counterclockwise around the coil, and it goes past the next gap, {Toward(next)}. You can sprint past it right after your own chain, before {You(other)} gets there. Or you stop well before it and only go on when that chain has burst too. Both are fine, and the tower comes late enough." : turn > 0f ? $"Go there clockwise around the coil. The next gap opens on the other side, {Toward(next)}, so you never have to go past it." : $"Go there counterclockwise around the coil, and stop at the blob. The next gap opens only after it, {Toward(next)}.")}",
                $"The next pair always comes out a quarter counterclockwise from where you did. {TowersRule}")
            with { Pictures = [WholeFloor("Past the next gap", $"{You(other)} bursts in the orange circle.", ends, Coil(NumberOf(role) + 2), Burst(next * Outside), around)] };
    }

    // Where they had to be instead of beside someone's chain.
    private Fix AwayMove(PartyRole role, PartyRole owner, float time) => LegOf(role, time) switch
    {
        Leg.Chain => ChainMove(role, SlipOf(role, time)),
        Leg.Tower => OnlyAfterMove(role, owner, time),
        Leg.LastWay => LeaveMove(role),
        Leg.Outside => Do(role, time, $"You were done, so stay outside the coil and keep away from the gap, {Toward(GapOf(NumberOf(owner)))}, until {Your(owner)} chain has burst.", ChainRule),
        _ => MiddleMove(role, owner, time),
    };

    private Fix OnlyAfterMove(PartyRole role, PartyRole owner, float when)
        => TowerMove(role, when, $"Keep away from {You(owner)} until that chain has burst.");

    private Fix MiddleMove(PartyRole role, PartyRole owner, float time)
        => Do(role, time, $"{WaitInTheMiddle(role, time)}. {You(owner)} breaks the chain {(IsAlpha(owner) ? "outside the coil" : "at the inside of the coil")}, {Toward(IsAlpha(owner) ? GapOf(NumberOf(owner)) : -GapOf(NumberOf(owner)))}, and in the middle you're far enough from both ends. {ThenYours(role, time)}", ChainRule);

    // What the wait is for.
    private string WaitInTheMiddle(PartyRole role, float time)
        => time < M12sCoil.ChainedAt(NumberOf(role)) ? "Wait in the middle until it's your turn" : "Wait in the middle until it's time for your tower";

    private string ThenYours(PartyRole role, float time)
        => time < M12sCoil.ChainedAt(NumberOf(role)) ? $"{OwnDebuffs(role)}: your turn comes when your Bonds of Flesh run out, and you want to be right on top of {Partner(role)} then."
            : $"{OwnDebuffs(role)}: your tower comes up where {Your(End(TowerOf(role), false))} chain breaks, and you go in when that one has burst.";

    private Fix CircleMove(PartyRole role, int number)
    {
        var (first, second) = (Blob(1), Blob(2));
        var beside = new Vector2(first.Y, -first.X);
        return Do(role, M12sCoil.SpotlightAt(number) + CircleHitsAfter, number <= 2
            ? $"Everyone waits in the middle for these. The first two come up right beside it, {Dir(first)} and {Dir(second)}. As soon as you see the first one, take a step or two {Dir(beside)} or {Dir(-beside)}: neither of them reaches you there. Then come back to the middle and stay, because he pulls everyone in next."
            : $"Stay in the middle with the others until all four are down. The {Nth(number - 1)} one comes up far out, {Toward(Blob(number))}. Only the first two are close to the middle, {Dir(first)} and {Dir(second)}, and for those a step or two {Dir(beside)} or {Dir(-beside)} is enough.", CirclesRule)
            with { Pictures = [WholeFloor("All four circles", "You were at the X. The numbers are the order they come in.", number <= 2 ? Vector2.Normalize(beside) * 2.5f : Vector2.Zero,
                M12sCoil.Places.Select(n => new MapMark(MarkKind.Circle, 0f, 0f, Blob(n), Orange) { Size = CircleRadius, Filled = true, Label = $"{n}" }), [BigX(At(role, M12sCoil.SpotlightAt(number) + CircleHitsAfter))])] };
    }

    private Fix CoilMove(PartyRole role, float time)
    {
        var turn = M12sCoil.TurnsBy(time);
        var (number, alpha) = (NumberOf(role), IsAlpha(role));
        var instead = LegOf(role, time) switch
        {
            Leg.Chain when alpha => $"Go through the gap right after he has turned, and don't stop in it. {OwnDebuffs(role)}. When your Bonds of Flesh run out he's just turning, so wait that moment in the middle until his head stops. {RunApart(role)}",
            Leg.Chain => $"Stop one step before you touch him. {OwnDebuffs(role)}. When your Bonds of Flesh run out, {char.ToLowerInvariant(RunApart(role)[0])}{RunApart(role)[1..]}{AfterTheChain(role)}",
            Leg.Tower => $"{(alpha && IsInTheGap(role, turn - 1, time) ? "Get out of the gap and a step away from him before he turns again." : "Keep a step between you and him every time he turns.")} {(alpha ? BlobTower(role) : ChainTower(role))}",
            Leg.LastWay => LeaveWords(role),
            Leg.Outside => $"You were done and outside, so all you have to do is stay a few steps away from him. {(number <= 2 ? $"The easiest place is where your tower was, {BlobPlace(TowerOf(role))}." : $"You came out {Toward(GapOf(number))}, and you can stay there, on the outside of the waymark.")}",
            _ => $"{WaitInTheMiddle(role, time)}, well away from him. {ThenYours(role, time)}",
        };
        return Do(role, time, instead, CoilRule) with { Pictures = [WholeFloor("He turns", "You were at the X. The red ring is deadly while he does.", SpotOf(role, time), [new MapMark(MarkKind.Ring, 0f, 0f, Vector2.Zero, Red) { Size = CoilTo, Inner = CoilFrom, Filled = true }], [BigX(At(role, time))])] };
    }

    private string LeaveWords(PartyRole role)
        => $"When your last job is done, go to the side where the next gap opens and wait a step away from him. The last one opened {Toward(GapAfter(M12sCoil.LastTurn))}, right where {Your(End(4, false))} chain had broken, and the one before it {Toward(GapAfter(M12sCoil.LastTurn - 1))}. As soon as his head stops there, walk straight out and keep a few steps away from him.";

    private Fix LeaveMove(PartyRole role)
        => Do(role, ConstrictorAt, IsAlpha(role) ? $"Stay outside once you've come out with your chain. {OwnDebuffs(role)}: you go out through the gap {Toward(GapOf(NumberOf(role)))}, and nothing brings you back in." : LeaveWords(role), LeaveRule)
            with { Pictures = [WholeFloor("The last way out", "You were at the X.", GapAfter(M12sCoil.LastTurn) * Outside, Coil(M12sCoil.LastTurn), [BigX(At(role, ConstrictorAt))])] };
}
