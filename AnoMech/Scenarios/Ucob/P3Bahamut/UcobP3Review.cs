using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.Ucob.UcobConstants;
using static AnoMech.Scenarios.Ucob.UcobSpots;
using static AnoMech.Scenarios.Ucob.P3Bahamut.P3Timeline;

namespace AnoMech.Scenarios.Ucob.P3Bahamut;

public sealed class UcobP3Review(Pull pull, UcobP3State state, P3Plan plan) : UcobReview(pull, plan.Region, -state.Origin)
{
    private const float InALink = 3f, SteppedOff = 1.5f, WentBack = 2.5f;
    private static readonly uint[] DragonLines = [ActionId.CauterizeFire, ActionId.CauterizeIce, ActionId.CauterizeThunder, ActionId.CauterizeTail, ActionId.CauterizeFang];
    private static readonly uint[] DiveHits = [ActionId.MegaflareDive, ActionId.LunarDive, ActionId.TwistingDive];

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Name("Bahamut Prime", "The boss of this phase. He leaves for each of his six trios and comes back in the middle after most of them."),
        Twintania, Nael, OrbName, HatchName, GenerateName, HypersensitivityName,
        Name("neurolink", "One of the glowing circles Twintania left on the floor in the first phase. Standing in one protects you from her orbs and from Aetheric Profusion.", "Neurolink"),
        Name("twister", "A small whirlwind that appears where a player just stood. It's hard to see, and touching it kills.", "Twister"),
        Name("Seventh Umbral Era", "Bahamut Prime lands in the middle. It kills anyone close to him and throws everyone else straight away from the middle."),
        Name("Calamitous Flame", "Three hits on the whole party, one after the other. It doesn't matter where you stand."),
        Name("Calamitous Blaze", "A hit that kills everyone. Only a tank's limit break 3 saves the party, and only away from the middle."),
        Name("Flare Breath", "A tank buster in a wide cone in front of him, without a cast bar. Anyone in it who isn't a tank dies."),
        Name("Flatten", "A tank buster with a cast bar, on whoever has him when the bar starts."),
        Name("Gigaflare", "A hit on the whole party while he comes back. It doesn't matter where you stand."),
        Name("dive", "A dragon or a boss flies straight across the arena. Everyone in its path dies.", "dives", "Megaflare Dive", "Lunar Dive", "Twisting Dive", "Cauterize"),
        Name("circles", "Circles on the floor under four random players. They explode a moment after they appear, and everyone still inside dies."),
        Name("Megaflare explosion", "A small explosion around each of four players. They have no marker. Anyone else inside one dies.", "Megaflare explosions"),
        Name("Megaflare stack", "A stack marker on several players. All of them have to be in it, or whoever is there dies."),
        Name("Megaflare", "What most of Bahamut Prime's hits are called: the explosions, the circles, the stack and the towers."),
        Name("Earth Shaker", "A marker over your head. A wide cone goes from Bahamut Prime at you, and leaves burning ground where you stood.", "Earth Shakers"),
        Name("Tempest Wing", "A tether from Bahamut Prime to a player. Whoever holds it takes a tank buster, and then an explosion goes off around them. Stepping into the line takes the tether over."),
        Name("Liquid Hell", "A pool of fire where a random player stands. The hit itself is harmless, but the pool kills once it burns."),
        Name("Hypernova", "A pool where a random player stands. The hit itself is harmless, but the pool kills anyone who stays in it."),
        Name("Thermionic Beam", "A stack without a marker, on one random player. It needs six people."),
        Name("tower", "A circle that needs one person inside when it goes off. If one is empty, the whole party dies.", "towers"),
        Name("Meteor Stream", "A small explosion on one player, without a marker. Anyone else inside it dies."),
        Name("Raven Dive", "Nael jumps on one random player. Anyone else close to them dies. She stays where she lands."),
        Name("Lunar Dynamo", "A ring around Nael. Only right next to her is safe."),
        Name("Aetheric Profusion", "Twintania's cast bar. Everyone outside a neurolink dies."),
        Name("Heavensfall", "Nael's cast bar. It kills anyone in the very middle and throws everyone else straight away from it."),
        Name("slices", "Thermionic Burst. Slices of the floor light up in pairs, one across from the other. Each pair explodes shortly after, and the next pair is one step farther around.", "slice", "Thermionic Burst"),
        Name("Fireball", "Twintania's stack marker on one player who isn't a tank. It needs six people."),
        Name("Quickmarch Trio", "The first trio: all three dive next to each other, then Earth Shakers, a stack and tethers."),
        Name("Blackfire Trio", "The second trio: everyone runs to Nael together, then four towers and a stack."),
        Name("Fellruin Trio", "The third trio: Nael's quote, tethers, and then into the neurolinks."),
        Name("Heavensfall Trio", "The fourth trio: eight towers, and everyone is thrown into theirs."),
        Name("Tenstrike Trio", "The fifth trio: orbs for six players, then two rounds of Earth Shakers."),
        Name("Grand Octet", "The last one: eight dives, one after the other, then towers and a stack."),
    ];

    private static int TrioAt(float phaseTime) => Array.FindLastIndex([.. Trios], at => at <= phaseTime);
    private float InTrio(float pullTime) => InPhase(pullTime) - Trios[Math.Max(0, TrioAt(InPhase(pullTime)))];
    private PartyRole Holder(float pullTime) => state.Tanks.Holder(InPhase(pullTime));
    private string Spot(PartyRole role, float phaseTime) => Ground(SpotOf(role, On(phaseTime)));
    private static string Toward(float bearing) => TrueDir(Polar(bearing, 10f));
    private PartyRole Presses => state.LimitBreakTank;

    private static (int Index, bool Left) SideOf(PartyRole role, IReadOnlyList<PartyRole> left, IReadOnlyList<PartyRole> right)
        => left.ToList().IndexOf(role) is >= 0 and var i ? (i, true) : (right.ToList().IndexOf(role), false);

    // -- The pull --

    protected override void Describe()
    {
        void S(string name, float at, string what, Func<PartyRole, string>? result = null)
        {
            if (state.Plays(at)) Step(name, On(at), what, result ?? (r => $"{You(r)} {Was(r)} {Ground(At(r, On(at)))}."));
        }
        string Hit(PartyRole r, float at, uint action, string yes, string no) => Around(On(at), action).Any(h => h.Hits.Contains(r)) ? yes : no;
        void Tags(float from, float until, IEnumerable<PartyRole> roles, uint color, string label)
        {
            if (!state.Plays(from)) return;
            foreach (var role in roles) Tag(On(from), On(until), role, color, label);
        }
        void Breaths(int from, int count, string after)
        {
            for (var i = from; i < from + count; i++) S(count > 1 ? $"Flare Breath {i - from + 1} {after}" : $"Flare Breath {after}", FlareBreaths[i] + 0.9f, "A cone at the tank who has him, without a cast bar.");
        }

        S("Seventh Umbral Era", SeventhUmbralEra, "He lands in the middle and throws everyone to the wall.");
        S("Calamitous Blaze", CalamitousBlaze, "It kills everyone without a tank's limit break 3.", r => $"The limit break {(LimitBreakUp(On(CalamitousBlaze)) ? "was" : "wasn't")} up, and {You(r)} {Was(r)} {Ground(At(r, On(CalamitousBlaze)))}.");
        Breaths(0, 1, "at the start");

        var t = Quickmarch;
        if (state.Plays(t + Qm.Dives)) Fact("Quickmarch Trio", $"from the {Toward(state.QuickmarchBahamut.Bearing)}, stack on {You(state.QuickmarchStack)}, Earth Shakers on {You(state.QuickmarchShakers)}");
        S("Three dives", t + Qm.Dives + LandsAfterCast, "All three fly across next to each other.");
        S("Megaflare explosions", t + Qm.Spread, "One around each of four players, without a marker.");
        S("Megaflare stack", t + Qm.Stack, "All three with the marker have to be in it.", r => Hit(r, t + Qm.Stack, ActionId.MegaflareStack, $"{You(r)} {Was(r)} in it.", $"{You(r)} {Verb(r, "weren't", "wasn't")} in it."));
        S("Earth Shakers", t + Qm.Shakers, "Three cones from him, one at each marked player.");
        S("Tempest Wing", t + Qm.TempestWing, "It hits whoever holds a tether, and then it explodes around them.", r => Hit(r, t + Qm.TempestWing, ActionId.TempestWing, $"{You(r)} had a tether.", $"{You(r)} had none."));
        Tags(t + Qm.StackMarks, t + Qm.Stack, state.QuickmarchStack, Yellow, "stack");
        Tags(t + Qm.ShakerMarks, t + Qm.Shakers, state.QuickmarchShakers, Orange, "cone");
        Breaths(1, 1, "after Quickmarch");

        t = Blackfire;
        if (state.Plays(t + Bf.Dive)) Fact("Blackfire Trio", $"Nael in the {Toward(state.BlackfireNael.Bearing)}, stack on {You(state.BlackfireStack)}");
        S("Dive through the middle", t + Bf.Dive + LandsAfterCast, "Bahamut Prime flies at where the marked player stood.");
        S("Thermionic Beam", t + Bf.Beam, "A stack on one random player, and it needs six.", r => Hit(r, t + Bf.Beam, ActionId.ThermionicBeam, $"{You(r)} {Was(r)} in it.", $"{You(r)} {Verb(r, "weren't", "wasn't")} in it."));
        S("Last Liquid Hell", t + Bf.LiquidHells[^1], "The fifth pool. After this one the group splits to both sides of Nael.");
        S("Four towers and a stack", t + Bf.Towers + TowerLandsAfterCast, "One person for each tower, the other four in the stack.", r => $"{You(r)} had {(state.BlackfireStack.Contains(r) ? "the stack" : "a tower")}, {Ground(At(r, On(t + Bf.Towers + TowerLandsAfterCast)))}.");
        Tags(t + Bf.StackMarks, t + Bf.Stack, state.BlackfireStack, Yellow, "stack");
        Breaths(2, 3, "after Blackfire");

        t = Fellruin;
        if (state.Plays(t + Fr.Quote)) Fact("Fellruin Trio", $"{(state.FellruinQuote.SpreadFirst ? "spread (“from on high”), then in" : "in (“hallowed moon”), then spread")}");
        S("Nael's first move", t + Fr.FirstMove, state.FellruinQuote.SpreadFirst ? "Spread for Raven Dive." : "In for Lunar Dynamo.");
        S("Nael's second move", t + Fr.SecondMove, state.FellruinQuote.SpreadFirst ? "In for Lunar Dynamo, where she is now." : "Spread for Raven Dive.");
        S("Aetheric Profusion", t + Fr.Profusion + ProfusionLandsAfterCast, "Everyone outside a neurolink dies.");
        S("Meteor Stream in Fellruin", t + Fr.MeteorStream, "It hits four players at once, without a marker.");
        Breaths(5, 1, "before Flatten in Fellruin");
        Breaths(6, 1, "after Flatten in Fellruin");

        t = Heavensfall;
        if (state.Plays(t + Hf.Dives)) Fact("Heavensfall Trio", $"Nael in the {Toward(state.HeavensfallNael.Bearing)}, Bahamut Prime in the {Toward(state.HeavensfallBahamut.Bearing)}, Twintania in the {Toward(state.HeavensfallTwintania.Bearing)}");
        S("Two dives", t + Hf.Dives + LandsAfterCast, "Bahamut Prime and Twintania fly across, through the middle.");
        S("Heavensfall", t + Hf.Heavensfall, "It throws everyone straight away from the middle.");
        S("Eight towers", t + Hf.Towers + TowerLandsAfterCast, "One person for each of them.");
        S("First slices", t + Hf.Bursts[0] + Hf.BurstLandsAfterCast, "From here on a new pair explodes again and again, one step farther each time.");
        S("Fireball", t + Hf.Fireball, "A stack in the middle that needs six.", r => Hit(r, t + Hf.Fireball, ActionId.Fireball, $"{You(r)} {Was(r)} in it.", $"{You(r)} {Verb(r, "weren't", "wasn't")} in it."));
        Breaths(7, 3, "after Heavensfall");

        t = Tenstrike;
        if (state.Plays(t + Ts.GenerateMarks[0])) Fact("Tenstrike Trio", $"orbs on {You(state.TenstrikeHatches)}, first Earth Shakers on {You(state.TenstrikeShakers(0))}");
        S("First orbs", t + Ts.Generates[0], "Three orbs, one for each neurolink.", r => $"{You(r)} {(state.TenstrikeHatches.Contains(r) ? "had" : "didn't have")} a marker, {Ground(At(r, On(t + Ts.Generates[0])))}.");
        S("Second orbs", t + SecondOrbs, "The same three are marked, but three others have to take these.");
        for (var set = 0; set < 2; set++)
        {
            var marked = state.TenstrikeShakers(set);
            S($"{(set == 0 ? "First" : "Second")} Earth Shakers", t + Ts.Shakers[set], "Four cones from the middle, one at each marked player.", r => $"{You(r)} {(marked.Contains(r) ? "had" : "didn't have")} a marker, {Ground(At(r, On(Tenstrike + Ts.Shakers[marked == state.TenstrikeShakers(0) ? 0 : 1])))}.");
            Tags(t + Ts.ShakerMarks[set], t + Ts.Shakers[set], marked, Orange, "cone");
        }
        Tags(t + Ts.GenerateMarks[0], t + SecondOrbs, state.TenstrikeHatches, Yellow, "orb");
        Breaths(10, 1, "after Tenstrike");

        t = GrandOctet;
        if (state.Plays(t + Go.LunarMark)) Fact("Grand Octet", $"Bahamut Prime in the {Toward(state.OctetBahamut.Bearing)}, so {Around()}");
        S("Nael's dive", t + Go.LunarDive + LandsAfterCast, "Across the arena, through where the marked player stood.");
        for (var i = 0; i < Go.Cauterizes.Length; i++) S($"Dragon {i + 1}", t + Go.Cauterizes[i], $"The {Nth(i)} dragon aims at its marked player, {You(state.OctetDragonMark(i))}.");
        S("Bahamut Prime's dive", t + Go.MegaflareDive + LandsAfterCast, "Along the wall, where the marked player stood.");
        S("Towers and stack", t + Go.Stack, "Four towers and a stack in the middle.", r => $"{You(r)} had {(state.OctetStack.Contains(r) ? "the stack" : "a tower")}, {Ground(At(r, On(GrandOctet + Go.Stack)))}.");
        S("Twintania's dive", t + Go.TwistingDive + LandsAfterCast, $"She aims at the last player without a mark, {You(state.OctetTwistingMark)}.");
        Tags(t + Go.StackMarks, t + Go.Stack, state.OctetStack, Yellow, "stack");

        foreach (var link in plan.Links) Circle(0f, float.MaxValue, link, 2f, Blue, "neurolink");
        foreach (var tower in Pull.HitsOf(ActionId.MegaflareTower)) Circle(tower.Time - TowerLandsAfterCast, tower.Time, tower.Centre, tower.Radius, Yellow, "tower");
        foreach (var pool in Pull.HitsOf(ActionId.LiquidHell, ActionId.Hypernova)) Circle(pool.Time, pool.Time + 12f, pool.Centre, pool.ActionId == ActionId.Hypernova ? UcobPuddle.Hypernova.Reach : UcobPuddle.LiquidHell.Reach, pool.ActionId == ActionId.Hypernova ? Purple : Orange);
        foreach (var (name, swings) in new[] { ("Bahamut Prime", new[] { ActionId.AutoAttack, ActionId.FlareBreath, ActionId.Flatten, ActionId.EarthShakerCone, ActionId.TempestWing }), ("Nael", [ActionId.LunarDynamo, ActionId.RavenDive, ActionId.ThermionicBeam]) })
        {
            var seen = Pull.HitsOf(swings).ToList();
            for (var i = 0; i < seen.Count; i++) Boss(seen[i].Time - 1f, i + 1 < seen.Count ? MathF.Min(seen[i + 1].Time - 1f, seen[i].Time + 6f) : seen[i].Time + 6f, seen[i].Caster, name);
        }
    }

    private const float SecondOrbs = 17.5f;
    private string Around() => state.OctetDirection > 0 ? "clockwise" : "counterclockwise";

    // -- What went wrong --

    protected override Finding? ExplainPhase(Failure f)
    {
        var trio = TrioAt(InPhase(f.HitTime));
        var at = InTrio(f.HitTime);
        if (f.Is(0)) return ThrownTooFar(f);
        if (f.Is(ActionId.SeventhUmbralEra))
            return Blame(f.HitTime, f.Victims, $"{You(f.Victims)} {Was(f.Victims)} too close to the middle when Bahamut Prime landed.", "Seventh Umbral Era hits harder the closer you are to him, and within about 6 yalms it kills.", f.Victims.Select(BeforeHeLands));
        if (f.Is(ActionId.CalamitousBlaze)) return InTheBlaze(f);
        if (f.Is(ActionId.FlareBreath)) return InFrontOfHim(f);
        if (f.Is(ActionId.Flatten, ActionId.AutoAttack)) return OnTheWrongOne(f);
        if (f.Is(ActionId.TwisterBurst)) return InATwister(f, trio);
        if (f.Is(ActionId.MegaflareStrike)) return TowerLeftEmpty(f, trio);
        if (f.Is(ActionId.MegaflarePuddle)) return InACircle(f, trio);
        if (f.Is(ActionId.EarthShakerCone)) return Burned(f) ? OnBurningGround(f, trio) : InACone(f, trio);
        if (f.Is(ActionId.TempestWing)) return WithATether(f, trio);
        if (f.Is(ActionId.TempestWingSplash)) return NextToATether(f, trio);
        if (trio == 5) return InTheOctet(f);
        if (f.Is(ActionId.MegaflareStack)) return StackTooSmall(f, trio == 0 ? state.QuickmarchStack : state.BlackfireStack, r => trio == 0 ? StackOrCone(r) : BlackfireEnd(r));
        if (f.Is(ActionId.MegaflareSpread)) return Splashed(f, "a Megaflare explosion", StaysApart);
        if (f.Is(DiveHits)) return trio == 0 ? InTheThreeDives(f) : InAMarkedDive(f, trio == 1 ? state.BlackfireDive : f.Is(ActionId.MegaflareDive) ? state.HeavensfallMegaflareDive : state.HeavensfallTwistingDive,
            Trios[trio] + (trio == 1 ? Bf.DiveMark : Hf.DiveMarks), trio == 1 ? RunsToNael : AtTheWallForHeavensfall);
        if (f.Is(ActionId.LiquidHell)) return InAPool(f, "Liquid Hell");
        if (f.Is(ActionId.Hypernova)) return trio == 1 ? InAPool(f, "Hypernova") : InOwnHypernova(f);
        if (f.Is(ActionId.ThermionicBeam)) return Beam(f, RunsToNael);
        if (f.Is(ActionId.RavenDive)) return Splashed(f, "Raven Dive", r => Quote(r, f.HitTime));
        if (f.Is(ActionId.LunarDynamo)) return TooFarFromNael(f);
        if (f.Is(ActionId.AethericProfusion))
        {
            var by = f.Victims;
            return Blame(f.HitTime, by, Paced(by, f.HitTime, $"{You(by)} left {Their(by)} neurolink before Aetheric Profusion had hit.", $"{You(by)} didn't make it into {Their(by)} neurolink before Aetheric Profusion.", $"{You(by)} {Was(by)} outside of the neurolink for Aetheric Profusion.", $"{You(by)} {Was(by)} outside of the neurolink for Aetheric Profusion."),
                "Twintania's bar for it is already running while you do Nael's second move, and everyone outside of one dies.", by.Select(IntoALink));
        }
        if (f.Is(ActionId.MeteorStream)) return Splashed(f, "Meteor Stream", trio == 2 ? SpreadsAgain : r => at < SecondOrbs ? Orbs(r) : OutOfTheWay(r));
        if (f.Is(ActionId.Heavensfall))
            return Blame(f.HitTime, f.Victims, $"{You(f.Victims)} {Was(f.Victims)} too close to the middle for Heavensfall.", "The closer you are to the middle, the harder it hits, and within about 3 yalms it kills.", f.Victims.Select(TheThrow));
        if (f.Is(ActionId.ThermionicBurst)) return InASlice(f);
        if (f.Is(ActionId.Fireball)) return SharedHit(f, 6, "the Fireball", InTheMiddle);
        if (f.Is(ActionId.Hatch, ActionId.DeepHatch)) return AnOrb(f, at);
        return null;
    }

    // Seats the strat has in one of the neurolinks by then.
    private IReadOnlyList<PartyRole> InLinksAt(float pullTime) => Everyone.Where(r => plan.Links.Any(l => Vector2.Distance(l, SpotOf(r, pullTime)) < InALink)).ToList();
    private string LinkAt(PartyRole role, float pullTime) => $"the neurolink on {Mark(plan.Links.MinBy(l => Vector2.Distance(l, SpotOf(role, pullTime))))}";

    private Finding? ThrownTooFar(Failure f)
    {
        if (Pull.HitsOf(ActionId.SeventhUmbralEra, ActionId.Heavensfall).LastOrDefault(h => h.Time < f.Time && f.Time - h.Time < 2.5f) is not { } push) return null;
        var era = push.ActionId == ActionId.SeventhUmbralEra;
        return Blame(push.Time, f.Victims, $"{You(f.Victims)} {Was(f.Victims)} too far from the middle when {(era ? "Seventh Umbral Era" : "Heavensfall")} threw everyone.", "It throws everyone the same distance, straight away from the middle, and touching the edge of the arena kills.", f.Victims.Select(r => era ? BeforeHeLands(r) : TheThrow(r)));
    }

    private Finding? InTheBlaze(Failure f)
    {
        var pressed = Pull.Statuses.Where(s => LimitBreaks.Contains(s.StatusId) && s.Stacks > 0 && s.Time < f.HitTime && s.Time > f.HitTime - 25f).Select(s => (float?)s.Time).FirstOrDefault();
        if (LimitBreakUp(f.HitTime))
        {
            var near = f.Victims.Where(v => Off(v, f.HitTime) > OnSpot).ToList();
            return near.Count == 0 ? null : Blame(f.HitTime, near, $"{You(near)} went back in before Calamitous Blaze had hit.", "Within about 7 yalms of the middle it kills, even with the limit break up.", near.Select(r =>
                Do(r, f.HitTime, $"After the knockback, stay at the wall where you landed, {Ground(SpotOf(r, f.HitTime))}, and count the hits. The first three are Calamitous Flame. Go in when the fourth one has hit.", "The fourth hit is Calamitous Blaze, the biggest of them. It comes a bit later than the three before it, so it's easy to think it's already over.")));
        }
        if (!Alive(Presses, f.HitTime)) return Follows([Presses], "Nobody was left to use the tank limit break for Calamitous Blaze.");
        return Blame(f.HitTime, [Presses], pressed is null ? $"{You(Presses)} didn't use {Their(Presses)} limit break for Calamitous Blaze." : $"{Your(Presses)} limit break ran out before Calamitous Blaze.", "Nobody survives Calamitous Blaze without a tank's limit break 3.",
            Do(Presses, f.HitTime, $"{(pressed is null ? "The limit break was yours here." : "Using it was right, it was only too early.")} Press it as soon as Seventh Umbral Era has thrown everyone to the wall.", "After the knockback he hits everyone three times with Calamitous Flame, and then comes Calamitous Blaze. If you press it while he's still coming down, it can be gone again by then. Who takes it is set in the menu."));
    }

    private Finding? InFrontOfHim(Failure f)
    {
        var others = f.Victims.Where(v => !v.IsTank()).ToList();
        if (others.Count == 0) return Untraded(f) ?? TooLittleUp(f, "Flare Breath", hasBar: false, her: "him");
        if (f.Hit.Aimed is not { } tank) return null;
        if (!tank.IsTank()) return OnTheWrongOne(f);
        if (Untraded(f, tank) is { } kept) return kept;
        var by = WhoseFault(f.HitTime, others.Append(tank), p => others.Any(v => f.Hit.CoversFrom(p(tank), p(v))));
        if (by.Count == 0) by = Strayed(others.Append(tank), f.HitTime);
        if (by.Count == 0) return null;
        const string how = "It's a wide cone in front of him that goes all the way to the wall, and only tanks survive it.";
        return by.Contains(tank)
            ? Blame(f.HitTime, [tank], $"{You(tank)} had Bahamut Prime turned toward {You(others)} for Flare Breath.", how,
                Do(tank, f.HitTime, $"You had him, so go to your side of him, {Ground(SpotOf(tank, f.HitTime))}, and stay there. Go around the party on your way, never through it.", "He always looks at the tank who has him, and Flare Breath has no cast bar. It comes right after he can be attacked again, so he has to look away from the party from the first moment on."))
            : Blame(f.HitTime, by, $"{You(by)} {Was(by)} in front of Bahamut Prime for Flare Breath.", how, by.Select(r =>
                Do(r, f.HitTime, $"When he comes back, go to the other side of him from the tank who has him: {Ground(SpotOf(r, f.HitTime))}.", $"Flare Breath has no cast bar. There's one at the start, one after Quickmarch, three in a row after Blackfire and after Heavensfall, one before and one after Flatten in Fellruin, and one after Flatten in Tenstrike. So never walk between him and the wall on his tank's side.")));
    }

    private Finding? OnTheWrongOne(Failure f)
    {
        if (f.Victims.Any(v => !v.IsTank()))
            return DeadBy(f.HitTime).Where(r => r.IsTank()).ToList() is { Count: > 0 } gone ? Follows(gone, $"With no tank on him, Bahamut Prime went after {You(f.Victims)}.") : null;
        return f.Is(ActionId.Flatten) ? Untraded(f) ?? TooLittleUp(f, "Flatten", her: "him") : null;
    }

    // Everyone in it has the marker, and it goes off once for each group of them.
    private Finding? StackTooSmall(Failure f, IReadOnlyList<PartyRole> marked, Func<PartyRole, Fix> fix)
    {
        var dead = marked.Where(r => !Alive(r, f.HitTime)).ToList();
        if (dead.Count > 0) return Follows(dead, $"That left too few people for the Megaflare stack, which needs {marked.Count} in a stack.");
        var largest = Around(f.HitTime, ActionId.MegaflareStack).MaxBy(h => h.Hits.Count)!.Hits.Count;
        var alone = marked.Where(r => Around(f.HitTime, ActionId.MegaflareStack).Where(h => h.Hits.Contains(r)).All(h => h.Hits.Count < largest || largest == 1)).ToList();
        var by = alone.Where(r => Off(r, f.HitTime) > OnSpot).ToList() is { Count: > 0 } off ? off : alone.Count > 0 ? alone : marked.Where(r => Off(r, f.HitTime) > OnSpot).ToList();
        return by.Count == 0 ? null : Blame(f.HitTime, by,
            by.All(r => LeftEarly(r, f.HitTime)) ? $"{You(by)} left the Megaflare stack before it went off."
                : by.All(r => OnTheWay(r, f.HitTime)) ? $"{You(by)} {Was(by)} still on {Their(by)} way when the Megaflare stack went off."
                : $"{You(by)} had a stack marker and {Verb(by, "weren't", "wasn't")} in the Megaflare stack.",
            $"It needs all {Count(marked.Count)} who have the marker, and it got {largest}.", by.Select(fix));
    }

    private static readonly string[] TrioNames = ["Quickmarch Trio", "Blackfire Trio", "Fellruin Trio", "Heavensfall Trio", "Tenstrike Trio", "Grand Octet"];

    // Only worth a word once it has cost a tank their life.
    private Finding? Untraded(Failure f, PartyRole? looksAt = null)
    {
        var (had, meant) = (looksAt ?? f.Victim, Holder(f.HitTime));
        if (had == meant || !Alive(meant, f.HitTime)) return null;
        var trio = Math.Max(0, TrioAt(InPhase(f.HitTime)));
        return Blame(f.HitTime, [meant], $"{You(meant)} hadn't taken Bahamut Prime from {You(had)} before the {TrioNames[trio]}.", looksAt is not null ? $"So he was still turned toward {You(had)}, and Flare Breath hit {You(f.Victims.Where(v => !v.IsTank()).ToList())}." : $"So {You(had)} had to take {(f.Is(ActionId.Flatten) ? "Flatten" : "Flare Breath")} again, and {Their(had)} cooldowns weren't ready.",
            Do(meant, f.HitTime, $"When his cast bar for the {TrioNames[trio]} shows up, Provoke him while it's still running.", "He disappears when that bar is full, and he comes back on whoever had him last. Once he's gone it's too late to take him. The swap is only there so that each tank's cooldowns are ready again, and who has him when is set in the menu."));
    }

    // -- Twisters, circles, cones and tethers --

    private float DiveLands(int trio) => trio switch { 0 => Quickmarch + Qm.Dives, 3 => Heavensfall + Hf.Dives, _ => GrandOctet + Go.TwistingDive } + LandsAfterCast;

    private Finding InATwister(Failure f, int trio)
    {
        var (who, at, locked) = (f.Victim, f.Hit.Caster, On(DiveLands(trio)) + UcobField.TwistersLockAfterDive);
        var mine = Vector2.Distance(At(who, locked), at) < 1.5f;
        var went = mine && Enumerable.Range(0, 40).Select(i => locked + i * 0.2f).Where(t => t < f.HitTime).Any(t => Vector2.Distance(At(who, t), at) > WentBack);
        var walked = Vector2.Distance(At(who, locked - 1f), At(who, locked)) > SteppedOff;
        var after = trio == 5 ? "When Twintania has flown past" : "When they've flown past";
        var place = trio == 5 ? state.OctetStack.Contains(who) ? $"take a few steps out of the stack, each of the four another way" : $"take a few steps out of your tower toward the wall"
            : trio == 3 ? $"take a few steps along the wall toward your tower" : "take a few steps off your spot";
        Fix Tip(string first) => Do(who, locked, $"{first}{after}, {place}. Then stop{(trio == 5 ? " and don't move until the last twister is gone" : " there and look for the twisters before you go on")}.",
            "Twintania's dive leaves a twister where four of the eight stood right then. You can't know whose, and you only see them a moment later. So everyone steps off their spot, each one where nobody else was standing.");
        return went ? Blame(f.HitTime, [who], $"{You(who)} went back into {Their(who)} own twister, {Ground(at)}.", "Whoever touches one dies.", Tip("Stepping off was right, but go around the place you came from. "))
            : mine ? Blame(locked, [who], walked ? $"{You(who)} stopped right where a twister came up." : $"{You(who)} stood still after the dive.", $"A twister came up right under {Them(who)}.", Tip(""))
            : Blame(f.HitTime, [who], $"{You(who)} walked into somebody else's twister, {Ground(at)}.", "Whoever touches one dies.", Tip(""));
    }

    private Finding? InACircle(Failure f, int trio)
        => Stood(f, by => by.All(r => Vector2.Distance(At(r, f.HitTime - 2.5f), f.Hit.Centre) < f.Hit.Radius) ? $"{You(by)} didn't get out of the circle on the floor." : $"{You(by)} walked into one of the circles on the floor.",
            r => trio == 0 ? Do(r, f.HitTime, $"The circles show up first, and right after them come the Megaflare explosions. As soon as those have gone off, run out of your circle and in to {Ground(SpotOf(r, f.HitTime))}.", "The circles are under any four of you, and they need longer than the explosions. So there's time to wait for the explosions first and still get out, if you go right away.")
                : Do(r, f.HitTime, $"When the towers and the circles show up, go in right away, on the line between the middle and your tower: {Ground(SpotOf(r, f.HitTime))}. That also takes you out of your circle.", "The circles are under four of you where you waited at the wall. Everyone has to go in for Heavensfall anyway, so going at once solves both."),
            "It explodes a moment after it appears, and it kills everyone still in it.");

    private Finding OnBurningGround(Failure f, int trio)
        => Blame(f.Time, f.Victims, $"{You(f.Victims)} walked onto the burning ground of an Earth Shaker.", "It stays where a marked player stood, about 4 yalms around, and it kills.", f.Victims.Select(r => trio == 0 ? AfterTheCones(r) : Shakers(r, f.Time)));

    private Finding? InACone(Failure f, int trio)
    {
        var cones = Pull.HitsOf(ActionId.EarthShakerCone).Where(h => MathF.Abs(h.Time - f.HitTime) < 0.4f && h.Aimed is not null).ToList();
        Fix Tip(PartyRole r) => trio == 0 ? StackOrCone(r) : Shakers(r, f.HitTime);
        var by = WhoseFault(f.HitTime, cones.Select(c => c.Aimed!.Value).Concat(f.Victims), p => f.Victims.Any(v => cones.Any(c => c.Aimed != v && c.CoversFrom(p(c.Aimed!.Value), p(v)))));
        if (by.Count == 0 && !f.Victims.All(v => Has(v, StatusId.EarthShaken, f.HitTime - 0.1f))) by = Strayed(cones.Select(c => c.Aimed!.Value).Concat(f.Victims), f.HitTime);
        const string how = "Each cone is a quarter of a circle, from Bahamut Prime at the marked player. Anyone else in it dies, and a tank survives one of them at most.";
        if (by.Count == 0)
            return f.Victims.All(v => Has(v, StatusId.EarthShaken, f.HitTime - 0.1f)) ? Blame(f.HitTime, f.Victims, $"{You(f.Victims)} {Was(f.Victims)} in a second Earth Shaker.", "Whoever was in one of the first cones dies in any other.", f.Victims.Select(Tip)) : null;
        var marked = by.Where(r => cones.Any(c => c.Aimed == r)).ToList();
        var hit = f.Victims.Except(by).ToList();
        return Blame(f.HitTime, by, marked.Count == by.Count && hit.Count > 0 ? $"{You(by)} took {Their(by)} Earth Shaker in the wrong direction and hit {You(hit)}." : marked.Count > 0 && hit.Count == 0 && by.Count > 1 ? $"{You(by)} {Was(by)} in each other's Earth Shaker." : $"{You(by)} stood in somebody else's Earth Shaker.", how, by.Select(Tip));
    }

    private IReadOnlyList<PartyRole> Tethered(int trio) => trio == 0 ? state.QuickmarchTethers : state.FellruinTethers;

    private const float FarFromTheTether = 3f;

    private Finding? WithATether(Failure f, int trio)
    {
        var held = Pull.HitsOf(ActionId.TempestWing).Where(h => MathF.Abs(h.Time - f.HitTime) < 0.4f).SelectMany(h => h.Hits).ToHashSet();
        var took = f.Victims.Where(v => !v.IsTank() && !Tethered(trio).Contains(v)).ToList();
        var away = new[] { PartyRole.MainTank, PartyRole.OffTank }.Any(t => !held.Contains(t) && Alive(t, f.HitTime) && Off(t, f.HitTime) > FarFromTheTether);
        if (took.Count > 0 && !away)
            return Blame(f.HitTime, took, $"{You(took)} walked through a Tempest Wing line and had the tether then.", "Whoever is in the line has it, and only a tank survives the hit.", took.Select(r => Do(r, f.HitTime, $"As soon as the tethers show up, keep out of the space between Bahamut Prime and the two tanks. Your place was {Ground(SpotOf(r, f.HitTime))}.", "The tether jumps to anyone who steps into the line. The tanks are close to him on purpose, so that the lines are short and the rest of you have room behind them.")));
        var free = new[] { PartyRole.MainTank, PartyRole.OffTank }.Where(t => !held.Contains(t)).ToList();
        if (free.Count == 0) return null;
        var alive = free.Where(t => Alive(t, f.HitTime)).ToList();
        if (alive.Count == 0) return Follows(free, $"Nobody was left to take the Tempest Wing tether from {You(f.Victims)}.");
        return Blame(f.HitTime, alive, $"{You(alive)} didn't take the Tempest Wing tether from {You(f.Victims)}.", "Only a tank survives it, so each tank has to take one of the two.", alive.Select(t => Tether(t, trio)));
    }

    private Finding? NextToATether(Failure f, int trio)
    {
        var tanks = new[] { PartyRole.MainTank, PartyRole.OffTank }.Where(t => Alive(t, f.HitTime - 0.1f)).ToList();
        if (tanks.Count == 0) return null;
        var tank = tanks.MinBy(t => Vector2.Distance(At(t, f.HitTime), f.Hit.Centre));
        var by = WhoseFault(f.HitTime, f.Victims.Append(tank), p => f.Victims.Any(v => v != tank && Vector2.Distance(p(v), p(tank)) <= f.Hit.Radius + Edge));
        if (by.Count == 0) by = Strayed(f.Victims.Append(tank), f.HitTime);
        if (by.Count == 0) return null;
        return Blame(f.HitTime, by, by.Contains(tank) ? $"{You(tank)} took {Their(tank)} Tempest Wing explosion to {You(f.Victims.Except(by).ToList() is { Count: > 0 } rest ? rest : f.Victims)}." : $"{You(by)} {Was(by)} next to {You(tank)} when Tempest Wing exploded.", $"It goes off around each tank who took a tether, {Yalms(f.Hit.Radius)} around, and it kills everyone else in there.",
            by.Select(r => trio == 0 ? AfterTheCones(r) : IntoALink(r)));
    }

    // -- Quickmarch --

    private Finding? InTheThreeDives(Failure f)
        => Stood(f, by => Paced(by, f.HitTime, $"{You(by)} left the wall before the three had flown past.", $"{You(by)} didn't get to {Their(by)} place at the wall before the three dives.", $"{You(by)} stood in the way of the three dives.", $"{You(by)} {Was(by)} in the way of the three dives."), r =>
        {
            var (index, left) = SideOf(r, plan.QuickmarchLeft, plan.QuickmarchRight);
            return Do(r, f.HitTime, $"When the three show up at the wall again, look which way Bahamut Prime is. Here he was {Toward(state.QuickmarchBahamut.Bearing)}. Run out to the wall on the {(left ? "left" : "right")}, as you look at him. You're the {Nth(index)} one there, counted from them: {Ground(SpotOf(r, f.HitTime))}.",
                $"Your side is always the same. From the three outward, it's {Seats(plan.QuickmarchLeft)} on the left and {Seats(plan.QuickmarchRight)} on the right. The first one stands just outside of the dives, and the others follow along the wall. So be in the middle before they come, because from there every side is equally far.");
        }, "They fly straight across next to each other, so most of the arena is in their way.");

    private Fix StaysApart(PartyRole role)
    {
        var at = On(Quickmarch + Qm.Spread);
        return Do(role, at, $"After the dives you step off your spot and wait on your side: {Ground(SpotOf(role, at))}. Stay there until the Megaflare explosions have gone off around four of you. Only then run in.",
            "All the healers and some of the DPS get an explosion, and none of them has a marker. They come right after the circles on the floor. So you can't tell who has one, and nobody should be near anybody until they've gone off.");
    }

    private string FromTheirSide => $"All directions count from the side the three came from, which was {Toward(state.QuickmarchBahamut.Bearing)} here. Call that side north: {ByRegion("H1 takes the northwest, H2 the northeast and the DPS the southeast. The stack is in the southwest", "the three healers have all the cones, H1 in the north, H2 in the west and H3 in the south. The stack is in the east", "H1 takes the west, H2 the east and the DPS the north. The stack is in the south")}.";

    private Fix StackOrCone(PartyRole role)
    {
        var at = On(Quickmarch + Qm.Shakers - 0.2f);
        if (role.IsTank())
            return Do(role, at, $"While you take a tether, wait close to Bahamut Prime, where at most one of the cones reaches: {Ground(SpotOf(role, at))}.", $"A tank survives one Earth Shaker but not two. {FromTheirSide}");
        return Do(role, at, state.QuickmarchShakers.Contains(role) ? $"You had the Earth Shaker marker. Run to your own direction, {Ground(SpotOf(role, at))}, and stand still there until the cones have hit."
            : $"You had {(state.QuickmarchStack.Contains(role) ? "the stack marker" : "no marker")}. Go to where the stack is, {Ground(UcobSpots.Turned(plan.QuickmarchStack, state.QuickmarchBahamut.Bearing))}, and stay there until the cones have hit as well.", $"{FromTheirSide} That's the only way all of it fits, and the stack is also the safe place from the cones.");
    }

    private Fix Tether(PartyRole tank, int trio)
    {
        var at = On(trio == 0 ? Quickmarch + Qm.TempestWing : Fellruin + Fr.TempestWing);
        return trio == 0
            ? Do(tank, at, "Right after the Earth Shaker markers, two players get a tether from Bahamut Prime. Step into the line that's closer to you, about 4 yalms from him, and it's yours. Then stay between him and that player until it has hit.", "Each tank takes one, and the other tank takes the other. Close to him, both lines are only a few steps from you. Farther out you'd be in the way of the cones.")
            : Do(tank, at, $"The tethers show up just as Nael's first move hits. Step into one of the lines, right in front of the player who has it, and still do her second move. Then take it to your own neurolink, {LinkAt(tank, at)}.", "Each tank takes one, and the other tank takes the other. The line goes from Bahamut Prime to the player. When everyone is in at Nael, standing on his side of her is enough. When everyone is spread, stay a few yalms from that player because of Raven Dive.");
    }

    private Fix AfterTheCones(PartyRole role)
    {
        var at = On(Quickmarch + Qm.TempestSplash);
        return Do(role, at, $"When the cones have hit, go to {(role.IsTank() ? "your own side of him" : "where the stack was")}: {Ground(SpotOf(role, at))}. Go around the burning ground.", "Tempest Wing explodes around each of the two tanks a moment after it hits. So the party is on one side of him, the tank who has him on the opposite side, and the other tank a quarter turn away from both. The ground burns where the marked players stood.");
    }

    // -- Blackfire --

    private Fix RunsToNael(PartyRole role)
    {
        var at = On(Blackfire + Bf.Beam);
        return Do(role, at, $"Until the first Liquid Hell lands on somebody, wait in the middle with everyone. Then run straight to Nael with the whole group, {Toward(state.BlackfireNael.Bearing)} here, and stop right in front of her. Stay in the group until the fifth one has landed.",
            "Twintania throws five of them at random players, and the Thermionic Beam comes between the third and the fourth. It needs six people, so nobody leaves the group before the fifth. Bahamut Prime dives through where his marked player stood at the start, and from the middle that goes through the middle.");
    }

    private Finding? InAMarkedDive(Failure f, PartyRole mark, float marked, Func<PartyRole, Fix> fix)
    {
        var aimed = On(marked);
        Vector2 Where(PartyRole r) => At(r, r == mark ? aimed : f.HitTime);
        Vector2 Own(PartyRole r) => SpotOf(r, r == mark ? aimed : f.HitTime);
        var by = WhoseFault(Where, Own, f.Victims.Where(v => v != mark).Append(mark), p => f.Victims.Any(v => v != mark && f.Hit.CoversFrom(p(mark), p(v))));
        if (by.Count == 0) by = f.Victims.Where(v => Off(v, f.HitTime) > OnSpot).ToList();
        if (by.Count == 0) return null;
        var others = f.Victims.Except(by).ToList();
        if (by.Contains(mark) && others.Count > 0)
            return Blame(aimed, [mark], $"{You(mark)} {Was(mark)} in the wrong place when {Their(mark)} dive marker appeared.", $"The dive goes straight through where the marked player {Was(mark)} at that moment, and it went through {You(others)}.", fix(mark));
        return Blame(f.HitTime, by, by.All(r => OnTheWay(r, f.HitTime)) ? $"{You(by)} {Was(by)} still on {Their(by)} way when the dive came." : $"{You(by)} {Was(by)} in the way of the dive.", "It goes straight across the arena, and everyone in its path dies.", by.Select(fix));
    }

    private Finding InAPool(Failure f, string pool)
    {
        var nova = pool == "Hypernova";
        var still = f.Victims.All(r => Vector2.Distance(At(r, f.Time - 1f), At(r, f.Time)) < 1.5f);
        return Blame(f.Time, f.Victims, still ? $"{You(f.Victims)} stood too long in a {pool} pool." : $"{You(f.Victims)} ran into a {pool} pool.", "The hit itself does nothing, but the pool it leaves starts to burn a moment later, and then it kills.", f.Victims.Select(r => !nova && InTrio(f.Time) < Bf.StackMarks ? RunsToNael(r) : BlackfireEnd(r)));
    }

    private Fix BlackfireEnd(PartyRole role)
    {
        var stack = state.BlackfireStack.Contains(role);
        var left = plan.BlackfireLeft.Contains(role);
        var at = On(Blackfire + Bf.Stack);
        if (stack)
            return Do(role, at, $"You had the stack marker. Run around the pools to the side across from Nael and stay there with the other three until it has hit.", $"Look from Nael through the middle, and stop a little less than halfway to the wall on the far side. All four markers have to be there. The other four have the towers.");
        var unmarked = (left ? plan.BlackfireLeft : plan.BlackfireRight).Where(r => !state.BlackfireStack.Contains(r)).ToList();
        var near = unmarked.IndexOf(role) == 0;
        return Do(role, at, $"You had no marker, so a tower was yours: the {(near ? "near" : "far")} one on the {(left ? "left" : "right")}, as you face Nael, {Ground(SpotOf(role, at))}. Wait at the wall behind it until the second Hypernova has dropped. Then step in, and stay until the tower has gone off.",
            $"On each side of Nael two of you have no marker, and the first one in the order takes the near tower. The order is {Seats(plan.BlackfireLeft)} on the left and {Seats(plan.BlackfireRight)} on the right. Hypernova drops on random players, and waiting inside puts a pool into the tower. If one covers part of it, stand in the part that's free.");
    }

    // -- Towers --

    private Finding? TowerLeftEmpty(Failure f, int trio)
    {
        var empty = Pull.HitsOf(ActionId.MegaflareTower).Where(h => MathF.Abs(h.Time - f.HitTime) < 2f && h.Hits.Count == 0).ToList();
        if (empty.Count == 0) return null;
        var (time, centre) = (empty[0].Time, empty[0].Centre);
        if (trio == 3 && DeadBy(time) is { Count: > 0 } dead) return Follows(dead, "There are eight towers for eight players, so one of them had nobody in it, and that kills everyone.");
        var owner = Everyone.MinBy(r => Vector2.Distance(SpotOf(r, time), centre));
        var breaks = trio == 5 && Alive(Presses, time);
        if (!Alive(owner, time) && !breaks) return Follows([owner], "Their tower then had nobody in it, and that kills everyone.");
        Fix Tip(PartyRole r) => trio == 1 ? BlackfireEnd(r) : trio == 3 ? CountsTowers(r) : OctetEnd(r);
        var inAnother = Pull.HitsOf(ActionId.MegaflareTower).Any(h => MathF.Abs(h.Time - time) < 1f && h.Hits.Contains(owner));
        var slip = $"{You(owner)} {(inAnother ? $"{Was(owner)} in somebody else's tower" : LeftEarly(owner, time) ? $"left {Their(owner)} tower before it went off" : OnTheWay(owner, time) ? $"{Was(owner)} still on {Their(owner)} way to {Their(owner)} tower" : $"{Verb(owner, "weren't", "wasn't")} in {Their(owner)} tower")}";
        if (!breaks) return Blame(time, [owner], $"{slip}.", $"It was the one {Ground(centre)}, and a tower with nobody in it kills the whole party.", Tip(owner));
        if (!Alive(owner, time) || owner == Presses) return Blame(time, [Presses], $"{You(Presses)} didn't use {Their(Presses)} limit break for the towers.", $"The tower {Ground(centre)} had nobody in it, and only the limit break saves the party then.", OctetBreak());
        return Blame(time, [Presses, owner], $"{You(Presses)} didn't use {Their(Presses)} limit break, and {slip}.", $"The tower {Ground(centre)} had nobody in it, and only the limit break saves the party then.", OctetBreak(), Tip(owner));
    }

    // -- Fellruin --

    private Finding? TooFarFromNael(Failure f)
    {
        var second = state.FellruinQuote.SpreadFirst;
        return Stood(f, by => second && by.All(r => Vector2.Distance(At(r, f.HitTime), state.FellruinNael.Spot) < 7f) ? $"{You(by)} went to where Nael had been before her Raven Dive." : second && by.All(r => OnTheWay(r, f.HitTime)) ? $"{You(by)} {Was(by)} too slow to get to Nael after her Raven Dive."
            : Paced(by, f.HitTime, $"{You(by)} left Nael before Lunar Dynamo had hit.", $"{You(by)} {Was(by)} still on {Their(by)} way in when Lunar Dynamo hit.", $"{You(by)} {Was(by)} too far from Nael for Lunar Dynamo.", $"{You(by)} {Was(by)} too far from Nael for Lunar Dynamo."),
            r => Quote(r, f.HitTime), "Only right next to her is safe from it.");
    }

    private Fix Quote(PartyRole role, float pullTime)
    {
        var spreadFirst = state.FellruinQuote.SpreadFirst;
        var spread = $"your own spot, {Spot(role, Fellruin + (spreadFirst ? Fr.FirstMove : Fr.SecondMove))}";
        return Do(role, pullTime, spreadFirst ? $"The quote started with “from on high”, so the spread comes first. Go to {spread}. When Raven Dive has hit, run right up to Nael, to where she is now, and stand on her."
                : $"The quote started with “hallowed moon”, so in comes first. Run right up to Nael and stand on her. When Lunar Dynamo has hit, go out to {spread}.",
            $"The first words are the first move. {(spreadFirst ? "After Raven Dive she stays next to the player she jumped on, so look where she is before you run. " : "")}For the spread, everyone has their own place around the neurolink the party stands in later, which is {(plan.FellruinLinkIsNaels ? "the one under Nael" : "the one across from Bahamut Prime")}. Raven Dive kills anyone within about 3 yalms of the player it's on.");
    }

    private Fix IntoALink(PartyRole role)
    {
        var at = On(Fellruin + Fr.Profusion + ProfusionLandsAfterCast);
        return Do(role, at, $"When Nael's second move has hit, run into {LinkAt(role, at)}{(role.IsTank() ? " alone, with your tether" : " with the rest of the party")}. Stand right in the middle of it, and stay until the tethers have exploded too.",
            $"The six without a tether share {(plan.FellruinLinkIsNaels ? "the neurolink under Nael" : "the neurolink across from Bahamut Prime")}, and each tank takes one of the other two. Looking from the party's neurolink to the middle, MT has the left one and OT the right one. A tank with a tether never goes into the party's, because of the explosion around them.");
    }

    private Fix SpreadsAgain(PartyRole role)
    {
        var at = On(Fellruin + Fr.MeteorStream);
        return Do(role, at, $"As soon as the tethers have exploded, leave the neurolink and go to your own place: {Ground(SpotOf(role, at))}.", "Meteor Stream hits four of you right after that, without a marker. Anyone can have it but the tank who has Bahamut Prime. So everyone goes out on the same side they had for the spread before: the tanks toward Bahamut Prime, the healers near the neurolink, the ranged behind it and the melee toward the middle.");
    }

    // -- Heavensfall --

    private string HeavensfallOrder => $"From Nael outward it's {Seats(plan.HeavensfallLeft)} on the left and {Seats(plan.HeavensfallRight)} on the right, as you look at her from the middle.";

    private Fix AtTheWallForHeavensfall(PartyRole role)
    {
        var at = On(Heavensfall + Hf.Dives + LandsAfterCast);
        var (index, left) = SideOf(role, plan.HeavensfallLeft, plan.HeavensfallRight);
        return Do(role, at, $"Wait in the middle until the two dive markers are out. Then run to your place at the wall on the {(left ? "left" : "right")}: {Ground(SpotOf(role, at))}. You're the {Nth(index)} one from Nael. Stay there until they've flown past.",
            $"Only Bahamut Prime and Twintania dive, both through the middle, and Nael doesn't. So right beside her and straight across from her is safe, and so is the wall about a quarter of the way around. {HeavensfallOrder}{(plan.HeavensfallSidesStay ? " When she's at the end of the three, everyone stays on their own half of the wall, and the two sides never cross." : "")}");
    }

    private Fix CountsTowers(PartyRole role)
    {
        var at = On(Heavensfall + Hf.Towers + TowerLandsAfterCast);
        var (index, left) = SideOf(role, plan.HeavensfallLeft, plan.HeavensfallRight);
        return Do(role, at, $"When the eight towers show up, look at Nael and count {(left ? "counterclockwise" : "clockwise")} from her. Yours was the {Nth(index)} one{(left ? ", and a tower right under her doesn't count" : ", and a tower right under her is the first")}: {Ground(SpotOf(role, at))}. Go in toward the middle on its line, let Heavensfall throw you, and take the last steps into it.",
            $"The right side counts clockwise and takes the one under her, the left side counts the other way. {HeavensfallOrder} Stop a little less than halfway out, and you land right at the edge of your tower.")
            with { Pictures = [WholeFloor("Your tower", "The cross is where you wait for the throw.", SpotOf(role, at), [X(SpotOf(role, On(Heavensfall + Hf.Heavensfall - 0.3f)))])] };
    }

    private Fix TheThrow(PartyRole role)
    {
        var at = On(Heavensfall + Hf.Heavensfall - 0.3f);
        return Do(role, at, $"When you know your tower, go in toward the middle on its line, and stop a little less than halfway out: {Ground(SpotOf(role, at))}. Stand still there until Heavensfall has thrown you.", "It throws everyone the same distance, straight away from the middle. From there you land on the near edge of your tower. Arm's Length and Surecast don't stop it.");
    }

    private Finding? InASlice(Failure f)
        => Stood(f, by => by.All(r => OnTheWay(r, f.HitTime)) ? $"{You(by)} went over into a slice before it had exploded." : by.All(r => LeftEarly(r, f.HitTime)) ? $"{You(by)} went ahead of the slices." : $"{You(by)} stood in one of the slices.", r =>
        {
            var at = On(Heavensfall + Hf.Bursts[0] + Hf.BurstLandsAfterCast + 0.5f);
            return Do(r, f.HitTime, $"When the first two slices light up, stand right beside the nearer one. As soon as it has exploded, step to the middle of it: {Ground(SpotOf(r, at))}. Stay on that line, and move in slowly toward the middle of the arena.", "Each new pair is one step farther around than the pair before. So the middle of the first two stays safe for all the rest of it, and you never have to follow them around.");
        }, "They light up two at a time, one across from the other, and they kill when they explode.");

    private Finding InOwnHypernova(Failure f)
        => Blame(f.Time, f.Victims, f.Victims.All(r => Vector2.Distance(At(r, f.Time - 1f), At(r, f.Time)) < 1.5f) ? $"{You(f.Victims)} stood too long in a Hypernova pool." : $"{You(f.Victims)} walked into a Hypernova pool.", "It drops where one of you stands, and a moment later it burns.",
            f.Victims.Select(r => Do(r, f.Time, $"After the first slices, keep moving in slowly on your line, and never stop where a pool has just dropped. At that moment your place was {Ground(SpotOf(r, f.Time))}.", HypernovaWhy)));

    private const string HypernovaWhy = "Hypernova drops on three of you while you're on the way in. Everyone comes in slowly, so that the pools end up away from the middle, where the Fireball stack is going to be.";

    private Fix InTheMiddle(PartyRole role)
    {
        var at = On(Heavensfall + Hf.Fireball);
        var pool = Pull.HitsOf(ActionId.Hypernova).LastOrDefault(h => h.Time < at && at - h.Time < 10f && h.Centre.Length() < 7f);
        return Do(role, at, "When the last slices explode, one player gets the Fireball marker. Go to the very middle right then, and stay there until it has hit.", $"It needs six people. Bahamut Prime comes back right there at the same time, so stand under him. {(pool is { Aimed: { } dropped } ? $"This time {Your(dropped)} Hypernova was in the way, because it dropped close to the middle. So come in slowly, and only go all the way in when the third one has dropped." : "Going in slowly before that keeps the Hypernova pools out of the middle.")}");
    }

    // -- Tenstrike --

    private Finding? AnOrb(Failure f, float at)
    {
        var second = at > SecondOrbs - 2.4f;
        var takers = second ? InLinksAt(f.HitTime) is { Count: > 0 } there ? there.Except(state.TenstrikeHatches).ToList() : [] : state.TenstrikeHatches;
        return WentOff(f, takers, r => LinkAt(r, f.HitTime), Orbs, Orbs);
    }

    private Fix Orbs(PartyRole role)
    {
        var (first, second) = (Tenstrike + Ts.GenerateMarks[0] + 1.5f, Tenstrike + SecondOrbs);
        const string why = "Twintania marks three players twice. An orb that bursts on somebody outside a neurolink kills the whole party, and so does a second one on the same person. So the marked three take the first orbs, and three others take the second ones.";
        if (state.TenstrikeHatches.Contains(role))
            return Do(role, On(first), $"The Generate marker was yours, so go into {LinkAt(role, On(first))} and wait there for the orb. When it has burst on you, run straight out to the wall behind that neurolink and stay there.", $"{why} The second one still flies at you. Straight behind the neurolink, it has to come through it, and somebody else takes it there.");
        if (InLinksAt(On(second)).Contains(role))
            return Do(role, On(second), $"You had no marker, and the second orb in {LinkAt(role, On(second))} was yours. Wait beside it near the wall, {Spot(role, first + 3f)}. When the second orbs leave Twintania, step in and stay until yours has burst on you.", $"{why} {ByRegion("Whoever already had their Meteor Stream goes in. The bots count the DPS first, then the healers, then the tanks", "Of the five without a marker, the DPS go in first, then the healers, then the tanks", "Whoever of the five without a marker is nearest to a free neurolink goes in, and jumps to show it")}.");
        return Do(role, On(second), $"You had no marker, and three others took the second orbs. Stay near the wall, away from the neurolinks.", $"{why} Everyone also gets one Meteor Stream during this, which kills anybody close to them.");
    }

    private Fix OutOfTheWay(PartyRole role) => Do(role, On(Tenstrike + Ts.MeteorStreams[^1]), $"Until the last Meteor Stream has hit, stay at your own place, {Spot(role, Tenstrike + Ts.MeteorStreams[^1] - 0.2f)}, and only then go in with the others.", "There are eight of them in Tenstrike, one on each of you, without a marker. They start with the first orbs and go on a little longer than the second ones.");

    private Fix Shakers(PartyRole role, float pullTime)
    {
        var set = InTrio(pullTime) < Ts.ShakerMarks[1] + 1f ? 0 : 1;
        var at = On(Tenstrike + Ts.Shakers[set] - 0.2f);
        var marked = state.TenstrikeShakers(set).Contains(role);
        var order = plan.Clockwise.Where(state.TenstrikeShakers(set).Contains).ToList();
        return Do(role, at, marked ? $"{(set == 0 ? "You were one of the first four with an Earth Shaker" : "You had the second Earth Shaker, so go as soon as the first cones have hit")}. Take it to {Ground(SpotOf(role, at))}{(set == 1 ? ", closer in than the burning ground," : "")} and stand still until the cones have hit."
                : $"{(set == 0 ? "You had no marker in the first round, so wait" : "You had your Earth Shaker in the first round, so go back in right after it and stay")} with the others {(Vector2.Distance(SpotOf(role, at), Vector2.Zero) < 2f ? "in the middle" : $"on the safe side, {Ground(SpotOf(role, at))}")}, until the cones have hit.",
            $"The four directions are fixed, and so is the safe side between them, {TrueDir(set == 0 ? plan.FirstShakersWait : plan.SecondShakersWait)}. The marked players take them clockwise from north in the order {Seats(plan.Clockwise)}. This time that was {You(order)}. Whoever was in a first cone dies in a second one, tanks too.");
    }

    // -- Grand Octet --

    private Finding? InTheOctet(Failure f)
    {
        if (f.Is(ActionId.LunarDive)) return InAMarkedDive(f, state.OctetLunarMark, GrandOctet + Go.LunarMark, AcrossFromHim);
        if (f.Is(DragonLines))
        {
            var dive = Enumerable.Range(0, Go.Cauterizes.Length).MinBy(i => MathF.Abs(On(GrandOctet + Go.Cauterizes[i] + LandsAfterCast) - f.HitTime));
            return InAMarkedDive(f, state.OctetDragonMark(dive), GrandOctet + Go.Cauterizes[dive], RunsAround);
        }
        if (f.Is(ActionId.MegaflareDive)) return InAMarkedDive(f, state.OctetMegaflareMark, GrandOctet + Go.MegaflareMark, TurnsIn);
        var late = f.Is(ActionId.TwistingDive) ? InAMarkedDive(f, state.OctetTwistingMark, GrandOctet + Go.TwistingMark, OctetEnd)
            : f.Is(ActionId.MegaflareStack) ? StackTooSmall(f, state.OctetStack, OctetEnd) : null;
        if (!f.Is(ActionId.TwistingDive, ActionId.MegaflareStack) || LimitBreakUp(f.HitTime) || !Alive(Presses, f.HitTime)) return late;
        return late is Finding.Blame { Mistake: var slip } && !slip.By.Contains(Presses)
            ? late : Blame(On(GrandOctet + Go.Towers + 2f), [Presses], $"{You(Presses)} didn't use {Their(Presses)} limit break for the end of Grand Octet.", $"With it up, everyone survives {(f.Is(ActionId.MegaflareStack) ? "a stack with too few in it" : "Twintania's dive")}.", OctetBreak());
    }

    private Fix OctetBreak() => Do(Presses, On(GrandOctet + Go.Towers + 1f), "When the four towers appear, press the limit break right away. It was yours.", "It covers all of the end: the towers, the stack in the middle and Twintania's dive. It doesn't help against the twisters after that. Who takes it is set in the menu.");

    private string Opposite => $"Bahamut Prime was {Toward(state.OctetBahamut.Bearing)}, so the way was {Around()}. On a cardinal, run counterclockwise. On an intercardinal, run clockwise. The dives go around the same way, starting with the dragon next to him.";

    private Fix AcrossFromHim(PartyRole role)
    {
        var at = On(GrandOctet + Go.LunarDive + LandsAfterCast);
        return Do(role, at, $"As soon as the first two have their marker, run to the wall across from Bahamut Prime with everyone: {Ground(SpotOf(role, at))}. Don't go earlier, or Nael aims there.", $"Nael dives through where her marked player stood when the marker appeared, which is the middle if everyone waits there. If she's exactly across from him, stop one spot farther, in the direction you're about to run. {Opposite}");
    }

    private Fix RunsAround(PartyRole role)
        => Do(role, On(GrandOctet + Go.Cauterizes[0]), $"When Nael's cast bar is almost full, run {Around()} along the wall, in one group with everyone. Don't stop for your own marker, and keep going until you've passed Bahamut Prime.", $"A dragon aims at its marked player when its cast starts, and everyone else in the line dies. In one group, each of them goes through where you all just were. {Opposite}");

    private Fix TurnsIn(PartyRole role)
    {
        var at = On(GrandOctet + Go.MegaflareDive + LandsAfterCast);
        return Do(role, at, $"When you've run past Bahamut Prime and his marker appears on somebody, turn in from the wall, about halfway to the middle: {Ground(SpotOf(role, at))}.", "His dive goes along the wall, where the marked player stood when the marker appeared. Inside of that you're safe from it. The last dragon is still flying then, so don't go all the way to the middle yet.");
    }

    private Fix OctetEnd(PartyRole role)
    {
        var at = On(GrandOctet + Go.Stack);
        var bait = role == state.OctetTwistingMark ? $"You were the last one without a marker, so Twintania's was yours. Run from the middle to the wall alone, just counterclockwise of her, which is her left as you face her: {Spot(role, GrandOctet + Go.TwistingMark)}. When the marker appears, come back in. Then " : "";
        var order = $"clockwise from north, in the order {Seats(plan.Clockwise)}";
        return state.OctetStack.Contains(role)
            ? Do(role, at, $"{(bait.Length > 0 ? $"{bait}go" : "You had the stack marker, so go")} to the very middle, and stay there with the other three until it has hit.", "Twintania dives through where the last player stood when the marker appeared. From beside her at the wall, that line misses the middle and the towers. The four without a stack marker take the towers.")
            : Do(role, at, $"{(bait.Length > 0 ? $"{bait}take" : "You had no stack marker, so take")} your tower, {Ground(SpotOf(role, at))}, and be in it before Twintania dives.", $"The four without a stack marker take the towers {order}. Whoever had to go out for Twintania takes the one nearest to there, and the others count without it.");
    }

    // -- The start --

    private Fix BeforeHeLands(PartyRole role)
    {
        var at = On(SeventhUmbralEra - 0.3f);
        return Do(role, at, $"When Nael is gone and the music changes, everyone stands on one spot off the middle: {Ground(SpotOf(role, at))}. Stay there until Seventh Umbral Era has thrown you.", "He lands right in the middle, without a cast bar. You're thrown straight away from it. A little less than halfway out, it doesn't kill you, and it doesn't throw you into the edge either.");
    }
}
