using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P4CrystallizeTime.FruP4CrystallizeTimeState;
using Route = AnoMech.Scenarios.Fru.P4CrystallizeTime.CrystallizeTimeAssignment;

namespace AnoMech.Scenarios.Fru.P4CrystallizeTime;

public interface ICrystallizeStrat
{
    Route RouteOf(PartyRole role);
    // Which of two reds with the same debuff goes west: "The first in the order ... goes west".
    string WhoGoesWest { get; }
    // False when everyone takes whatever space is free.
    bool HasSpiritTakerSpots { get; }
    // Everyone blocks the first wing's push with Arm's Length or Surecast, and heavy mitigation carries
    // whoever is in front for both wings.
    bool BlocksFirstWing { get; }
    // What on the floor shows somebody's place for Return, and who spreads where for Spirit Taker.
    string ReturnPlace(PartyRole role);
    string SpiritTakerOrder { get; }
    Vector3 RewindSpot(PartyRole role);
    Vector3 AkhMornSpot(PartyRole role);
}

public sealed class FruP4CrystallizeTimeReview(Pull pull, FruP4CrystallizeTimeState state, ICrystallizeStrat strat) : FruReview(pull)
{
    private const float WaterAt = 23.92f, SpellsAt = 25.92f, LandedAt = 27.5f, DarknessAt = 28.82f, PuddlesAt = 37f, PuddlesBy = 41.1f, SpiritTakerAt = 48.52f, RewindAt = 52.8f, AkhMornAt = 69f;
    private const float HourglassReach = 12f, PuddleRadius = 1f, PuddleShowsAfter = 0.9f, PuddleWorksAfter = 1.9f, PuddleLasts = 18.7f, StripDepth = 10f, StripEvery = 2f;
    private const int WaterNeeds = 4, DarknessNeeds = 5, WingFront = 4;
    private static readonly float[] HourglassesAt = [22.73f, 28.23f, 33.18f], CatchesAt = [25.55f, 29.93f], TidalLightsAt = [32.03f, 38.43f], WingsAt = [53.93f, 58.53f];
    private static readonly string[] HourglassTether = ["yellow", "no tether", "purple"], HourglassLook = ["with a yellow tether", "without a tether", "with a purple tether"], HourglassOrder = ["first", "second", "last"];
    private static readonly uint[] Spells = [ActionId.DarkAero, ActionId.DarkEruption, ActionId.DarkBlizzard];
    private static readonly uint[] TidalLights = [ActionId.TidalLightFirst, ActionId.TidalLightRest];

    protected override string AkhMornSignal => "When the stun ends";

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Name("red debuff", "Wyrmclaw. You have to touch a dragon head before it runs out. The head leaves a puddle where it touched you.", "Wyrmclaw", "red"),
        Name("blue debuff", "Wyrmfang. You have to step in one of the puddles the dragon heads leave before it runs out.", "Wyrmfang", "blue"),
        Name("dragon head", "Two heads that fly around the edge from north to south, one on each side. Only red may touch them. Each has to catch two people on its way.", "head"),
        Name("cleansing puddle", "What a dragon head leaves where it catches someone. One blue steps in it, and then it's gone.", "puddle"),
        Name("Dark Blizzard", "A debuff with a timer. When it runs out, it's a donut around you: people right on top of you are safe."),
        Name("Dark Water", "A debuff with a timer. When it runs out, it's a stack for four.", "water"),
        Name("Dark Aero", "A debuff with a timer. When it runs out, everyone near that person is thrown away from them, about three quarters of the way across the arena."),
        Name("Dark Eruption", "A debuff with a timer. When it runs out, it's an AoE around you. Nobody else can be near you."),
        Name("Unholy Darkness", "A debuff with a timer. When it runs out, it's a stack for five."),
        Name("hourglass", "Six of them around the arena. They burst two at a time, opposite each other, in big circles. North and south first (yellow tether), then the two without a tether, then the two with a purple tether."),
        Name("yellow tether", "Joins an hourglass to the boss. Yellow is sped up, so it bursts first. It's always the north and south ones.", "yellow"),
        Name("purple tether", "Joins an hourglass to the boss. Purple is slowed down, so it bursts last. Most people start at one of these.", "purple"),
        Name("Tidal Light", "Four strips that cross the arena one after another, starting at one edge. It comes twice, from two different sides. Ground that was just hit is safe.", "strip"),
        Name("Return", "A debuff with a timer. When it runs out, it marks the spot where you're standing. Later everyone gets stunned and pulled back there."),
        Name("Quietus", "A hit on everyone, right before your Return goes down."),
        Name("Spirit Taker", "A cast bar on Oracle. She jumps on one person at random and throws everyone close to them. Spread out."),
        Name("Hallowed Wings", "Two hits, one after the other, while everyone is stunned. Each one hits the four people in front, tank first, and throws everyone.", "wing"),
        Name("Akh Morn", "A cast bar on both bosses. It's a stack on each tank that hits four times. A tank can take one alone, anyone else needs four people in it."),
        Name("Fragment of Fate", "The crystal in the north, between the waymark and the wall. If one of your attacks hits it too hard, it breaks and everyone dies.", "Fragment"),
        Name("Oracle", "The boss from the time phase (P3). She fights next to the Usurper here."),
        Name("Usurper", "The boss from Shiva's phase (P2). She has the wings."),
    ];

    private Route RouteOf(PartyRole role) => strat.RouteOf(role);
    private PartyRole RoleOf(Route route) => Everyone.First(r => RouteOf(r) == route);
    private bool HasClaw(PartyRole role) => IsRed(state.Debuff(role));
    private static string NameOf(uint actionId) => Natives.Data.ActionName(actionId);

    private string Debuffs(PartyRole role) => state.Debuff(role) switch
    {
        CrystallizeDebuff.RedAero => "red, Dark Aero",
        CrystallizeDebuff.RedIce => "red, Dark Blizzard",
        CrystallizeDebuff.BlueEruption => "blue, Dark Eruption",
        CrystallizeDebuff.BlueIce => "blue, Dark Blizzard",
        CrystallizeDebuff.BlueDarkness => "blue, Unholy Darkness",
        _ => "blue, Dark Water",
    };

    // -- Heads and puddles --

    private static string SideName(int side) => side == 0 ? "west" : "east";
    // Later than this, a red is late for what comes after their catch.
    private const float CaughtLate = 0.7f;
    // A strip kills this long after it hits, and until then there's a walk to go by.
    private const float BeforeTheyDie = 0.9f;
    private static int SideOf(Route red) => red is Route.IceWest or Route.AeroWest ? 0 : 1;
    // Dark Blizzard's holder is caught first, as their Wyrmclaw is the short one.
    private static int CatchOf(Route red) => red is Route.IceWest or Route.IceEast ? 0 : 1;
    private IReadOnlyList<PullHit> Catches(int side) => Pull.HitsOf(ActionId.LongingOfTheLost).Where(h => h.Caster.X < 0f == (side == 0)).ToList();
    private IReadOnlyList<PartyRole> CatchersOf(int side) => side == 0 ? [RoleOf(Route.IceWest), RoleOf(Route.AeroWest)] : [RoleOf(Route.IceEast), RoleOf(Route.AeroEast)];

    private sealed record Puddle(PartyRole Catcher, Vector2 At, float Drops, float Until, PartyRole? TakenBy);

    private IReadOnlyList<Puddle>? puddles;
    private IReadOnlyList<Puddle> Puddles => puddles ??= Pull.HitsOf(ActionId.LongingOfTheLost).Where(h => h.Aimed is not null).Select(PuddleFrom).ToList();

    private Puddle PuddleFrom(PullHit burst)
    {
        var catcher = burst.Aimed!.Value;
        var gone = MathF.Min(burst.Time + PuddleLasts, Pull.End);
        // A bot turns back as soon as its puddle works, so it can be inside for no longer than the frame that took it.
        var works = burst.Time + PuddleWorksAfter;
        foreach (var time in Pull.Frames.SelectMany(f => new[] { f.Time - 0.05f, f.Time }).Where(t => t >= works && t < gone))
        {
            var taken = Everyone.Where(r => r != catcher && Alive(r, time) && Vector2.Distance(At(r, time), burst.Caster) <= PuddleRadius).ToList();
            if (taken.Count > 0) return new Puddle(catcher, burst.Caster, burst.Time + PuddleShowsAfter, time, taken[0]);
        }
        return new Puddle(catcher, burst.Caster, burst.Time + PuddleShowsAfter, gone, null);
    }

    private PartyRole PuddleComesFrom(PartyRole blue) => RoleOf(FruP4CrystallizeTimeRoutes.PuddleOf(RouteOf(blue)));

    protected override void Describe()
    {
        Fact("Your debuffs", Debuffs);
        Fact("Your job", r => HasClaw(r)
            ? $"{Nth(CatchOf(RouteOf(r)))} catch of the {SideName(SideOf(RouteOf(r)))} dragon head"
            : $"the puddle {Your(PuddleComesFrom(r))} catch leaves");
        Fact("Purple tethers", state.SlowNorthwest ? "northwest and southeast" : "northeast and southwest");
        Fact("Tidal Light", $"from the {WaveFrom(second: false)}, then the {WaveFrom(second: true)}");
        Fact("Your Return", r => Ground(Flat(strat.RewindSpot(r))));
        if (strat.BlocksFirstWing)
        {
            Fact("First wing", "blocked with Arm's Length or Surecast");
            Fact("Both wings", $"{You(InFrontForBoth)} {Verb([InFrontForBoth], "take", "takes")} them, with a 40% cooldown up");
        }
        Fact("Akh Morn", r => AkhMornWith(r) is { Count: > 0 } with ? $"with {You(with)}" : "alone");

        DescribeSpells();
        DescribeTheEnd();
        DrawHourglasses();
        DrawHeads();
        DrawTidalLight();
        DrawReturns();
    }

    private IReadOnlyList<PartyRole> AkhMornWith(PartyRole role) => Everyone.Where(o => o != role && Vector3.Distance(strat.AkhMornSpot(o), strat.AkhMornSpot(role)) < 1f).ToList();

    private void DescribeSpells()
    {
        for (var i = 0; i < 3; i++)
        {
            var wave = i;
            Step($"Hourglass {wave + 1}", HourglassesAt[wave], $"The two {HourglassLook[wave]} burst, {TrueDir(HourglassesOf(wave)[0])} and {TrueDir(HourglassesOf(wave)[1])}, in big circles.",
                r => $"{You(r)} {Was(r)} {Yalms(HourglassesOf(wave).Min(h => Vector2.Distance(h, At(r, HourglassesAt[wave]))))} from the nearest one.");
            if (wave == 0)
            {
                Step("Water", WaterAt, $"Dark Water on {You(RoleOf(Route.Water))}, a stack of {WaterNeeds}.", r => StackResult(r, ActionId.DarkWater, WaterAt));
                Step("Catch 1", CatchesAt[0], "Each dragon head catches the red with Dark Blizzard on its side.", r => CatchResult(r, 0));
                Step("Dark Aero", SpellsAt, "Dark Aero throws people, and Dark Blizzard and Dark Eruption go off at the same moment.", SpellsResult);
            }
            if (wave != 1) continue;
            Step("Darkness", DarknessAt, $"Unholy Darkness on {You(RoleOf(Route.Darkness))}, a stack of {DarknessNeeds}.", r => StackResult(r, ActionId.UnholyDarkness, DarknessAt));
            Step("Catch 2", CatchesAt[1], "The same heads catch the two reds with Dark Aero, further south.", r => CatchResult(r, 1));
            Step("Tidal Light 1", TidalLightsAt[0], $"Four strips from the {WaveFrom(second: false)}, one after another.", r => TidalResult(r, second: false));
        }
    }

    private void DescribeTheEnd()
    {
        Step("Puddles", PuddlesAt, "Each blue steps in the puddle of one catch to lose Wyrmfang.", PuddleResult);
        Step("Tidal Light 2", TidalLightsAt[1], $"Four strips from the {WaveFrom(second: true)}.", r => TidalResult(r, second: true));
        Step("Return", ReturnSavedAt, "Where everyone stands now is where they come back to for both wings.",
            r => $"{You(r)} set it {Ground(At(r, ReturnSavedAt))}{(Off(r, ReturnSavedAt) <= 1f ? "" : Ground(At(r, ReturnSavedAt)) == Ground(SpotOf(r, ReturnSavedAt)) ? $", {Yalms(Off(r, ReturnSavedAt))} from where the strat has it" : $". The strat has it {Ground(SpotOf(r, ReturnSavedAt))}")}.");
        Step("Spirit Taker", SpiritTakerAt, "She jumps on one person and throws everyone near them.", r => r == state.SpiritTakerTarget ? $"It landed on {You(r)}."
            : $"{You(r)} {Was(r)} {AwayFrom(Apart(r, state.SpiritTakerTarget, SpiritTakerAt), state.SpiritTakerTarget)}.");
        for (var i = 0; i < 2; i++)
        {
            var wing = i;
            var blocked = strat.BlocksFirstWing && wing == 0;
            Step($"Wing {wing + 1}", WingsAt[wing], $"The front {Count(WingFront)} take it, a tank first, and {(blocked ? "Arm's Length or Surecast keeps everyone where they are" : "everyone is pushed across")}.{(strat.BlocksFirstWing && wing == 1 ? " The tank who took the first one too needs a 40% cooldown up." : "")}",
                r => WingResult(r, wing) + (blocked && WingHit(0) is { } hit && hit.Hits.Contains(r) ? Blocked(r, hit.Time) ? $" {You(r)} blocked the push." : $" {You(r)} didn't block the push." : ""));
        }
        Step("Akh Morn", AkhMornAt, "Four hits on each tank: a stack of 4 or more, or a tank alone.", r => AkhMornResult(r, AkhMornAt));
    }

    private string StackResult(PartyRole role, uint actionId, float time)
        => Pull.HitsOf(actionId).FirstOrDefault(h => MathF.Abs(h.Time - time) < 0.5f)?.Hits.Contains(role) == true ? $"{You(role)} {Was(role)} in the stack." : $"{You(role)} {Was(role)} {Ground(At(role, time))}.";

    private string CatchResult(PartyRole role, int number)
    {
        for (var side = 0; side < 2; side++)
            if (Catches(side).ElementAtOrDefault(number)?.Aimed == role) return $"The {SideName(side)} head caught {You(role)}.";
        return CatchOf(RouteOf(role)) == number && HasClaw(role) ? $"No head caught {You(role)}." : $"{You(role)} {Was(role)} {Ground(At(role, CatchesAt[number]))}.";
    }

    private string SpellsResult(PartyRole role)
    {
        var hit = SpellsNow(SpellsAt).Where(h => h.Aimed != role && h.Hits.Contains(role)).Select(h => $"{Your(h.Aimed!.Value)} {NameOf(h.ActionId)}").ToList();
        return hit.Count == 0 ? $"Nobody else's hit {You(role)}." : $"{Join(hit)} hit {You(role)}.";
    }

    private string TidalResult(PartyRole role, bool second)
        => TidalStrips(second).FirstOrDefault(h => h.Hits.Contains(role)) is { } hit ? $"The {Nth(StripNumber(hit, second))} strip hit {You(role)}." : $"It missed {You(role)}.";

    private string PuddleResult(PartyRole role)
        => HasClaw(role) ? $"{You(role)} had none to take."
            : Puddles.FirstOrDefault(p => p.TakenBy == role) is { } mine ? $"{You(role)} took the {TrueDir(mine.At)} one." : $"{You(role)} didn't take one.";

    private string WingResult(PartyRole role, int wing)
    {
        if (WingHit(wing) is not { } hit) return "It didn't come out.";
        var place = Array.IndexOf(InLine(hit, r => At(r, hit.Time)).ToArray(), role);
        return place < 0 ? $"It missed {You(role)}." : $"{You(role)} {Was(role)} {Nth(place)} in line{(place < WingFront ? ", so it hit hard" : "")}.";
    }

    // -- The map --

    private static IReadOnlyList<Vector2> HourglassesOf(FruP4CrystallizeTimeState state, int wave) => state.HourglassPair(wave).Select(i => Flat(Hourglass(i))).ToList();
    private IReadOnlyList<Vector2> HourglassesOf(int wave) => HourglassesOf(state, wave);

    private void DrawHourglasses()
    {
        Draw(new MapMark(MarkKind.Diamond, 0f, Pull.End, Fragment, Yellow) { Label = "Fragment" });
        for (var wave = 0; wave < 3; wave++)
            foreach (var at in HourglassesOf(wave))
            {
                Draw(new MapMark(MarkKind.Diamond, 12f, HourglassesAt[wave] + 0.6f, at, wave == 2 ? Blue : wave == 0 ? Fire : White) { Label = HourglassTether[wave] });
                Circle(HourglassesAt[wave] - 2f, HourglassesAt[wave], at, HourglassReach, Purple);
            }
        foreach (var (route, at) in new[] { (Route.Water, WaterAt), (Route.Darkness, DarknessAt) })
            Tag(DebuffsAt, at, RoleOf(route), Yellow, "stack");
        foreach (var role in Everyone)
            foreach (var (status, color) in new[] { (StatusId.Wyrmclaw, Red), (StatusId.Wyrmfang, Blue) })
                if (Pull.Statuses.FirstOrDefault(s => s.Role == role && s.StatusId == status && s.Stacks > 0) is { } got)
                    Circle(got.Time, Pull.Statuses.FirstOrDefault(s => s.Role == role && s.StatusId == status && s.Stacks == 0 && s.Time > got.Time)?.Time ?? Pull.End, role, 1.3f, color);
    }

    private void DrawHeads()
    {
        const float frame = 0.3f;
        for (var side = 0; side < 2; side++)
        {
            var caught = Catches(side);
            var last = caught.Count > 1 ? caught[1].Time : DragonsReachSouthAt;
            for (var time = DragonsMoveAt; time < last && time < Pull.End; time += frame)
            {
                var left = 2 - caught.Count(c => c.Time <= time);
                Circle(time, time + frame, Flat(DragonPosition(side, time)), left == 2 ? DragonInitialContactRadius : DragonContactRadius, Orange, $"{left}", filled: true);
            }
        }
        foreach (var puddle in Puddles) Circle(puddle.Drops, puddle.Until, puddle.At, PuddleRadius, Blue, ShortName(puddle.Catcher), filled: true);
    }

    private void DrawTidalLight()
    {
        foreach (var second in new[] { false, true })
            for (var n = 0; n < 4; n++)
            {
                var at = TidalLightsAt[second ? 1 : 0] + StripEvery * n;
                var along = state.WaveDirection(second);
                Rect(at - 2.2f, at, Flat(state.WaveOrigin(second, n)), MathF.Atan2(along.X, along.Z), 40f, StripDepth, Light, $"{n + 1}");
            }
    }

    private void DrawReturns()
    {
        if (Pull.End < ReturnSavedAt) return;
        foreach (var role in Everyone.Where(r => Alive(r, ReturnSavedAt)))
            Draw(new MapMark(MarkKind.Diamond, ReturnSavedAt, RewindAt + 0.2f, At(role, ReturnSavedAt), White) { Label = ShortName(role) });
        Tag(SpiritTakerAt - 1.4f, SpiritTakerAt + 0.1f, state.SpiritTakerTarget, Orange, "jump");
        for (var wing = 0; wing < 2; wing++)
        {
            var from = Flat(state.WaveOrigin(wing == 1, 0));
            Arrow(WingsAt[wing] - 1.1f, WingsAt[wing] + 1.4f, from, from + Flat(state.WaveDirection(wing == 1)) * 12f, Orange);
        }
        foreach (var tank in new[] { PartyRole.MainTank, PartyRole.OffTank }) Circle(AkhMornAt - 2f, AkhMornAt + 3.5f, tank, 4f, Yellow);
    }

    protected override uint? HitColor(PullHit hit) => hit.ActionId switch
    {
        ActionId.Maelstrom => Purple,
        ActionId.DarkWater or ActionId.UnholyDarkness or ActionId.AkhMornUsurperHit or ActionId.AkhMornOracleHit => Yellow,
        ActionId.DarkBlizzard => Blue,
        ActionId.DarkAero => Green,
        ActionId.TidalLightFirst or ActionId.TidalLightRest => Light,
        ActionId.LongingOfTheLost or ActionId.SpiritTaker or ActionId.DarkEruption => Orange,
        _ => null,
    };

    // -- What went wrong --

    protected override Finding? Explain(Failure f)
    {
        if (f.StatusId is StatusId.Wyrmclaw) return ClawRanOut(f);
        if (f.StatusId is StatusId.Wyrmfang) return FangRanOut(f);
        if (f.Is(0)) return ThrownOut(f) ?? Wall(f);
        if (f.Deaths.Count == 0)
            return HitOnTheFragment(f) is not { } broke ? null : broke.ActionId switch
            {
                ActionId.LongingOfTheLost => HeadOnTheFragment(broke),
                ActionId.JoylessDragonsong => HungryHead(f),
                _ => OntoTheFragment(broke, NameOf(broke.ActionId), r => FragmentFix(r, broke)),
            };
        if (f.Hits.Count == 0) return null;
        if (IsAkhMorn(f)) return WrongAkhMorn(f);
        if (f.Is(TidalLights)) return InTidalLight(f);
        return f.ActionId switch
        {
            ActionId.Maelstrom => ByAnHourglass(f),
            ActionId.DarkWater => SharedHit(f, WaterNeeds, "Dark Water", MoveFor(f.HitTime)),
            ActionId.UnholyDarkness => WithoutTheRed(f) ?? SharedHit(f, DarknessNeeds, "Unholy Darkness", MoveFor(f.HitTime)),
            ActionId.DarkBlizzard => InAnIceRing(f),
            ActionId.DarkAero or ActionId.DarkEruption => InTwoSpells(f),
            ActionId.LongingOfTheLost => HitByAHead(f),
            ActionId.JoylessDragonsong => HungryHead(f),
            ActionId.HallowedWingsKnockback => WrongLineForAWing(f),
            _ => null,
        };
    }

    // -- What to do instead --

    // One movement each, from where it starts to where it ends.

    private string Had(PartyRole role) => $"You had the {(HasClaw(role) ? "red" : "blue")} debuff with {Debuffs(role).Split(", ")[1]}";
    private Vector2 PurpleAt(bool north) => HourglassesOf(2).MinBy(h => north ? h.Y : -h.Y);
    private string PurpleHourglass(bool north) => $"the {(north ? "north" : "south")} hourglass with a purple tether, {Toward(PurpleAt(north))}";
    private string SideMark(PartyRole role) => Toward(new Vector2(SideOf(RouteOf(role)) == 0 ? -1f : 1f, 0f));
    // The side its slow hourglass is on: in the south the one everyone starts at, in the north the one they cross to.
    private bool OnThePurpleSide(Route red) => red switch
    {
        Route.AeroWest or Route.IceEast => !state.SlowNorthwest,
        _ => state.SlowNorthwest,
    };
    private PartyRole Thrower => RoleOf(state.SlowNorthwest ? Route.AeroEast : Route.AeroWest);

    private Fix FragmentFix(PartyRole role, PullHit hit)
    {
        var fix = hit.ActionId is ActionId.SpiritTaker ? SpreadMove(role) : AkhMorn.Contains(hit.ActionId) ? AkhMornFix(role, hit.Time) : MoveFor(hit.Time)(role);
        return fix with { Why = $"{FragmentIsNorth} {fix.Why}" };
    }

    private Func<PartyRole, Fix> MoveFor(float time) => role => time switch
    {
        < WaterAt + 0.1f => StartMove(role, time),
        < SpellsAt + 1f => AeroMove(role, time),
        < DarknessAt + 0.6f => LandingMove(role, time),
        _ => LastHourglassMove(role, time),
    };

    private Fix StartMove(PartyRole role, float time)
    {
        var route = RouteOf(role);
        const string yellow = "The hourglasses straight north and south have the yellow tethers and always burst first, so nobody can be near the middle of the north or south side then. The purple ones burst last.";
        const string red = "Red with Dark Blizzard goes west or east, and red with Dark Aero goes southwest or southeast.";
        return route switch
        {
            Route.IceWest or Route.IceEast => Do(role, time, $"{Had(role)}. As soon as you see it, go straight {SideName(SideOf(route))}, a few steps past {WaymarkBy(new Vector2(SideOf(route) == 0 ? -1f : 1f, 0f))}. Let the dragon head come to you. When it has caught you, wait for your Dark Blizzard to go off, which is right after.",
                $"{red} {strat.WhoGoesWest}. {yellow}"),
            Route.AeroWest or Route.AeroEast when OnThePurpleSide(route) => Do(role, time, $"{Had(role)}. When the tethers appear on the hourglasses, go to {PurpleHourglass(north: false)}, and stand behind it, at the wall. The three blues come to the same place. When the north and south hourglasses burst, stay together until Dark Water goes off right after.",
                $"{red} {strat.WhoGoesWest}. Dark Water needs four: the three blues and the red on that side. {yellow}"),
            Route.AeroWest or Route.AeroEast => Do(role, time, $"{Had(role)}. When the tethers appear on the hourglasses, go behind the south{SideName(SideOf(route))} one, at the wall. It has no tether, and that's fine: it bursts after you've moved on. Stay there until the north and south ones have burst.",
                $"{red} {strat.WhoGoesWest}. The Dark Water stack is at the purple one on the other side this time. {yellow}"),
            Route.Eruption => Do(role, time, $"{Had(role)}. When the tethers appear on the hourglasses, go alone to {PurpleHourglass(north: true)}, and stand behind it, at the wall. Stay there while the others burst.",
                $"Blue with Dark Eruption is always alone at the north purple one. The other three blues go to the south purple one. {yellow}"),
            _ => Do(role, time, $"{Had(role)}. When the tethers appear on the hourglasses, go to {PurpleHourglass(north: false)}, and stand behind it, at the wall, with the other two blues and {You(Thrower)}. When the north and south hourglasses burst, stay together until Dark Water goes off right after.",
                $"Every blue except the one with Dark Eruption starts at the south purple one, and Dark Water needs four. {yellow}"),
        };
    }

    private Fix AeroMove(PartyRole role, float time)
    {
        var route = RouteOf(role);
        const string throws = "Dark Aero throws everyone near it straight away from whoever has it, about three quarters of the way across. A little to the side, and they land in the blast of an hourglass that hasn't burst yet.";
        return route switch
        {
            Route.IceWest or Route.IceEast => StartMove(role, time),
            Route.AeroWest or Route.AeroEast when OnThePurpleSide(route) => Do(role, time, $"{Had(role)}, and you throw the three blues across. When Dark Water goes off, step around them to the wall side, {Ground(SpotOf(role, SpellsAt))}, so they're between you and the middle. Stand still there until your Dark Aero goes off, then keep going along the wall toward {Toward(new Vector2(0f, 1f))}.", throws),
            Route.AeroWest or Route.AeroEast => Do(role, time, $"{Had(role)}, and the three blues aren't on your side. When the north and south hourglasses burst, go a few steps along the wall toward {Toward(new Vector2(0f, 1f))}, and stay there, away from everyone, until your Dark Aero goes off. Then keep going the same way.", throws),
            Route.Eruption => Do(role, time, $"{Had(role)}. Stay alone at {PurpleHourglass(north: true)}, at the wall, until your Dark Eruption goes off. The other three blues land next to you right after that, and then you stack.", "Dark Eruption hits a circle around you. It goes off at the same moment as Dark Aero, so nobody is with you yet."),
            _ => Do(role, time, $"{Had(role)}, so Dark Aero throws you across the arena. When Dark Water goes off, let {You(Thrower)} step past you to the wall, and line up a step or two in front of {Them(Thrower)}, with {PurpleHourglass(north: true)}, straight ahead of you. When you land, don't stop: run the last few steps past the waymark to the wall.", throws),
        };
    }

    private Fix LandingMove(PartyRole role, float time)
    {
        var route = RouteOf(role);
        var order = $"The two hourglasses without a tether burst second, {TrueDir(HourglassesOf(1)[0])} and {TrueDir(HourglassesOf(1)[1])} this time, right after Dark Aero has thrown people. The purple ones burst last, so the wall behind the north purple one is still safe then.";
        return route switch
        {
            Route.IceWest or Route.IceEast when OnThePurpleSide(route) => Do(role, time, $"{Had(role)}, and the north purple hourglass is on your side. When the dragon head has caught you and your Dark Blizzard has gone off, go to {PurpleHourglass(north: true)}, and stand at the wall next to it with the four blues. Stay until Unholy Darkness goes off.",
                $"Unholy Darkness needs five: the four blues and the red with Dark Blizzard on that side. {order}"),
            Route.IceWest or Route.IceEast => Do(role, time, $"{Had(role)}, and the hourglass north of you has no tether. When the dragon head has caught you and your Dark Blizzard has gone off, go out to the wall by your waymark, {SideMark(role)}. Wait there until the hourglasses without a tether burst.",
                $"The Unholy Darkness stack is on the other side this time, and it already has five. {order}"),
            Route.AeroWest or Route.AeroEast => Do(role, time, $"{Had(role)}. When your Dark Aero goes off, go along the wall toward {Toward(new Vector2(0f, 1f))}, and stop just short of it. Wait there until the two hourglasses without a tether burst.",
                $"The south hourglass has already burst, so the south wall is safe. {order}"),
            Route.Eruption => Do(role, time, $"{Had(role)}. Stay at {PurpleHourglass(north: true)}, at the wall. The other three blues land near you, and the red with Dark Blizzard on that side joins you. Stay stacked until Unholy Darkness goes off.",
                $"Unholy Darkness needs five: the four blues and the red with Dark Blizzard on that side. {order}"),
            _ => Do(role, time, $"{Had(role)}. When you land from Dark Aero, don't stop. Run past the waymark to the wall next to {PurpleHourglass(north: true)}, where {You(RoleOf(Route.Eruption))} {Was(RoleOf(Route.Eruption))} waiting. Stay stacked there until Unholy Darkness goes off.",
                $"Unholy Darkness needs five: the four blues and the red with Dark Blizzard on that side. {order}"),
        };
    }

    private Fix LastHourglassMove(PartyRole role, float time)
    {
        var last = $"The two hourglasses with a purple tether burst last, {Join(HourglassesOf(2).Select(TrueDir).ToList())} this time. Together they reach everything except the north and south walls.";
        var south = Toward(new Vector2(0f, 1f));
        var north = Toward(new Vector2(0f, -1f));
        return RouteOf(role) switch
        {
            Route.AeroWest or Route.AeroEast => Do(role, time, $"{Had(role)}. When the two hourglasses without a tether have burst, step in from the wall to the intercardinal waymark on your side, {Toward(new Vector2(SideOf(RouteOf(role)) == 0 ? -1f : 1f, 1f))}, into the dragon head's way. When it has caught you, go to {south}, near the wall, and stay there until the purple hourglasses burst.",
                $"{last} The head catches red with Dark Blizzard first and red with Dark Aero second. {strat.WhoGoesWest}."),
            Route.IceWest or Route.IceEast when !OnThePurpleSide(RouteOf(role)) => Do(role, time, $"{Had(role)}, so you were alone at the wall by {SideMark(role)}. When the two hourglasses without a tether have burst, go along the wall to {north}, next to the Fragment of Fate. Stay there until the purple hourglasses burst.", last),
            _ => Do(role, time, $"{Had(role)}, so you were in the Unholy Darkness stack. When it goes off, leave the purple hourglass right away and go along the wall to {north}, next to the Fragment of Fate. Stay there until the purple hourglasses burst.", last),
        };
    }

    private Puddle? MyPuddle(PartyRole role) => HasClaw(role) ? null : Puddles.FirstOrDefault(p => p.Catcher == PuddleComesFrom(role));

    private Fix StripMove(PartyRole role, float time, bool second, int hit)
    {
        int StripOf(Vector2 at) => (int)MathF.Floor(Depth(at, second) / StripDepth);
        // Halfway to ground that hasn't been hit, it's where they stop that counts.
        var (spot, ahead) = (SpotOf(role, time), SpotOf(role, time + BeforeTheyDie));
        if (StripOf(ahead) > hit && StripOf(ahead) != StripOf(spot)) spot = ahead;
        var (strip, where) = (StripOf(spot), Ground(spot));
        // The first two strips always go by at the wall.
        if (!second && hit == 0 && strip < 2) (strip, where) = (2, $"{Toward(new Vector2(0f, spot.Y))}, near the wall");
        var puddle = MyPuddle(role) is { } mine && !(mine.TakenBy is not null && mine.Until < time) ? $" Your puddle, {Ground(mine.At)}, is on the way: step in it once the strip there has hit." : "";
        var next = second ? $"When the second strip has hit, go set your Return." : $"The second Tidal Light comes from the {WaveFrom(second: true)} and works the same way.";
        return Do(role, time, strip < hit
            ? $"The {Nth(second ? 1 : 0)} Tidal Light came from the {WaveFrom(second)}. Wait right behind its {Nth(strip)} strip. The moment that one hits, step onto it, {where}, before the next one hits where you were.{puddle} {next}"
            : $"The {Nth(second ? 1 : 0)} Tidal Light came from the {WaveFrom(second)}. Stay {where}, until the {Nth(strip - 1 < hit ? hit : strip - 1)} strip has hit in front of you. Then step onto that ground.{puddle} {next}",
            $"The boss stands where each Tidal Light starts, before the first strip shows. Ground that was just hit is safe, so you always move toward the side it came from.{(HasClaw(role) ? "" : $" {PuddleOrder}")}");
    }

    private Finding? ByAnHourglass(Failure f)
    {
        var wave = Enumerable.Range(0, 3).MinBy(w => MathF.Abs(HourglassesAt[w] - f.HitTime));
        var burst = $"the {TrueDir(f.Hit.Centre)} hourglass";
        var how = $"It was one of the two {HourglassLook[wave]}, which burst {HourglassOrder[wave]}, and the blast reaches {HourglassReach:0} yalms.";
        if (wave == 1 && f.Victims.All(v => RouteOf(v) is Route.Ice or Route.Darkness or Route.Water && Alive(v, LandedAt)))
        {
            var crooked = f.Victims.Where(v => Off(v, LandedAt) > 2f).ToList();
            var by = crooked.Where(v => Off(v, SpellsAt) > BarelyOff).ToList();
            if (by.Count == 0 && crooked.Count > 0 && Off(Thrower, SpellsAt) > BarelyOff) by = [Thrower];
            if (by.Count > 0)
                return BlameIn("Dark Aero", SpellsAt, by, $"{You(by)} {Was(by)} out of line for Dark Aero, so it threw {(by.Contains(Thrower) ? You(f.Victims) : Them(by))} next to {burst}.", $"{how} It bursts right after you land.", by.Select(MoveFor(SpellsAt)));
            if (crooked.Count == 0)
                return Stood(f, stopped => $"{You(stopped)} landed from Dark Aero in the right place, and {(stopped.All(r => OnTheWay(r, f.HitTime)) ? $"{Was(stopped)} still too close to {burst} when it burst" : $"stopped there, too close to {burst}")}.", MoveFor(f.HitTime), how);
        }
        if (wave > 0 && f.Victims.Where(v => f.Hit.Covers(SpotOf(v, f.HitTime)) && WasCaughtLate(v, wave - 1)).ToList() is { Count: > 0 } late)
            return BlameIn($"Catch {wave}", CatchesAt[wave - 1], late, $"The dragon head caught {You(late)} late, so {You(late)} {Was(late)} still in reach of {burst} when it burst.", how, late.Select(CatchFix));
        return Stood(f, by => Paced(by, f.HitTime, $"{You(by)} left {Their(by)} place before {burst} burst.", $"{You(by)} {Was(by)} still getting away from {burst} when it burst.",
                $"{You(by)} {Was(by)} in reach of {burst} when it burst.", $"{You(by)} {Was(by)} in reach of {burst} when it burst."), MoveFor(f.HitTime), how);
    }

    private bool WasCaughtLate(PartyRole role, int number)
        => HasClaw(role) && CatchOf(RouteOf(role)) == number && Catches(SideOf(RouteOf(role))).FirstOrDefault(c => c.Aimed == role) is { } mine && mine.Time > CatchesAt[number] + CaughtLate;

    // A red goes to the stack once a head has caught them, so one it missed has no place in it yet.
    private Finding? WithoutTheRed(Failure f)
    {
        var red = RoleOf(state.SlowNorthwest ? Route.IceWest : Route.IceEast);
        if (!Alive(red, f.HitTime) || f.Hit.Hits.Contains(red) || f.Hit.Hits.Count != DarknessNeeds - 1) return null;
        var never = Catches(SideOf(RouteOf(red))).All(c => c.Aimed != red);
        if (!never && !WasCaughtLate(red, 0)) return null;
        return BlameIn("Catch 1", CatchesAt[0], [red], $"The {SideName(SideOf(RouteOf(red)))} head {(never ? "never caught" : "caught")} {You(red)}{(never ? "" : " late")}.",
            $"That left too few people for Unholy Darkness, which needs {DarknessNeeds} in a stack.", CatchFix(red));
    }

    private IReadOnlyList<PullHit> SpellsNow(float time) => Pull.HitsOf(Spells).Where(h => MathF.Abs(h.Time - time) < 0.3f && h.Aimed is not null).ToList();

    private Finding? InAnIceRing(Failure f)
    {
        if (f.Hit.Aimed is not { } holder) return null;
        var by = WhoseFault(f.HitTime, f.Victims.Append(holder), p => f.Victims.Any(v => v != holder && f.Hit.CoversFrom(p(holder), p(v))));
        if (by.Count == 0) return null;
        return Blame(f.HitTime, by, by.Contains(holder) ? $"{Your(by)} Dark Blizzard reached {You(f.Victims)}." : $"{You(by)} {Was(by)} {Yalms(Apart(by[0], holder, f.HitTime))} from {You(holder)}, in {Their(holder)} Dark Blizzard.",
            "It hits a ring around whoever has it. It's only safe right on top of them or far away.", by.Select(MoveFor(f.HitTime)));
    }

    private Finding? InTwoSpells(Failure f)
    {
        var spells = SpellsNow(f.HitTime);
        IReadOnlyList<PullHit> On(PartyRole victim, Func<PartyRole, Vector2> p) => spells.Where(s => s.CoversFrom(p(s.Aimed!.Value), p(victim))).ToList();
        var by = WhoseFault(f.HitTime, f.Victims.Concat(spells.Select(s => s.Aimed!.Value)), p => f.Victims.Any(v => On(v, p).Count > 1));
        if (by.Count == 0) return null;
        var hit = On(f.Victim, r => At(r, f.HitTime));
        var from = hit.FirstOrDefault(h => by.Contains(h.Aimed!.Value) && !f.Victims.Contains(h.Aimed!.Value));
        return Blame(f.HitTime, by,
            from is not null ? $"{Your(by)} {NameOf(from.ActionId)} hit {You(f.Victims)}."
                : hit.FirstOrDefault(h => by.Contains(h.Aimed!.Value)) is { } own && f.Victims.Except(by).Any() ? $"{Your(by)} {NameOf(own.ActionId)} hit {You(f.Victims.Except(by))} too." : $"{You(by)} stood in {Join(hit.Select(h => $"{Your(h.Aimed!.Value)} {NameOf(h.ActionId)}").ToList())}.",
            $"{Join(hit.Select(h => NameOf(h.ActionId)).Distinct().ToList())} hit {You(f.Victims)} at the same moment, and two at once kill.", by.Select(MoveFor(f.HitTime)));
    }

    private Finding? ThrownOut(Failure f)
    {
        if (Thrown(f, ActionId.DarkAero, KnockbackId.DarkAero, fromTarget: true) is { By.Count: > 0 } aero)
        {
            var holder = aero.Push.Aimed!.Value;
            return Blame(aero.Push.Time, aero.By, aero.By.Contains(holder) ? $"{Your(aero.By)} Dark Aero threw {You(f.Victims.Except(aero.By))} into the wall." : $"{You(aero.By)} stood on the wrong side of {Your(holder)} Dark Aero.",
                $"It throws everyone close to {You(holder)} straight away from {Them(holder)}. {You(f.Victims)} hit the wall.", aero.By.Select(MoveFor(aero.Push.Time)));
        }
        if (ThrownBySpiritTaker(f, SpreadMove) is { } jump) return jump;
        if (UnblockedWing(f) is { } unblocked) return unblocked;
        for (var wing = 1; wing >= 0; wing--)
            if (WingHit(wing) is { } push && Thrown(f, ActionId.HallowedWingsKnockback, KnockbackId.HallowedWings, fromTarget: false, along: Flat(state.WaveDirection(wing == 1))) is { By.Count: > 0 } thrown && thrown.Push == push)
                return ReturnMistake(push.Time, thrown.By, wing, wing == 1 && !strat.BlocksFirstWing
                        ? $"The first wing threw everyone half the arena {TrueDir(Along(0))} and the second one half the arena {TrueDir(Along(1))}. That put {You(f.Victims)} in the wall."
                        : $"The {Nth(wing)} wing threw everyone half the arena {TrueDir(Along(wing))}. That put {You(f.Victims)} in the wall.",
                    (_, w, behind) => w <= wing && behind > 0f, (_, _) => "the wings don't throw you into the wall");
        return null;
    }

    private Fix SpreadMove(PartyRole role)
    {
        var spot = SpotOf(role, SpiritTakerAt);
        const string jumps = "She jumps on one person at random and throws everyone close to them. Return pulls you back later, so you don't have to stay near it.";
        return Do(role, SpiritTakerAt, strat.HasSpiritTakerSpots
                ? $"When your Return goes down, spread for Spirit Taker. Your spot was {Ground(spot)}. Stay there until she has jumped."
                : $"When your Return goes down, spread for Spirit Taker. Find a gap with nobody near you, and not next to the Fragment of Fate either. Stay there until she has jumped.{(Everyone.Any(o => o != role && Vector2.Distance(spot, SpotOf(o, SpiritTakerAt)) < 5f) ? "" : $" The closest free place to you was {Ground(spot)}.")}",
            $"{jumps} {strat.SpiritTakerOrder}.");
    }

    private Finding? InTidalLight(Failure f)
    {
        var second = MathF.Abs(MathF.Sin(f.Hit.Area?.Source.Rotation ?? 0f)) < 0.5f;
        var strip = StripNumber(f.Hit, second);
        var should = (int)MathF.Floor(Depth(SpotOf(f.Victim, f.HitTime), second) / StripDepth);
        var which = $"the {Nth(strip)} strip of the {Nth(second ? 1 : 0)} Tidal Light";
        var step = $"Tidal Light {(second ? 2 : 1)}";
        return In(step, Stood(f, by => by.All(r => MyPuddle(r) is { } mine && !(mine.TakenBy == r && mine.Until < f.HitTime) && Vector2.Distance(At(r, f.HitTime), mine.At) <= PuddleRadius + 1.5f)
                ? $"{You(by)} went for {Their(by)} puddle before {which} had hit there."
                : strip == 0 || should == strip ? $"{You(by)} {Was(by)} in {which}." : should < strip ? $"{You(by)} crossed too late for {which}." : $"{You(by)} crossed too early for {which}.", r => StripMove(r, f.HitTime, second, strip),
            $"It comes from the {WaveFrom(second)}, and each strip is safe once it has hit.")) ?? StillAtThePuddle(f, step, which);
    }

    private Finding? StillAtThePuddle(Failure f, string step, string which)
    {
        var who = f.Victims.FirstOrDefault(r => !HasClaw(r), f.Victim);
        if (HasClaw(who)) return null;
        if (Puddles.FirstOrDefault(p => p.Catcher == PuddleComesFrom(who)) is not { } mine) return NoPuddle(f, who, $"{You(who)} {Verb(who, "were", "was")} still waiting for it in {which}.");
        if (mine.TakenBy == who && mine.Until < f.HitTime - StripEvery) return null;
        var waiting = $"{You(who)} {Verb(who, "were", "was")} still waiting for it in {which}.";
        if ((TakenByAnother(mine, who, waiting) ?? OutOfReach(mine, who, f.HitTime, waiting)) is { } finding) return finding;
        var there = Vector2.Distance(SpotOf(who, f.HitTime), mine.At) <= PuddleRadius + OnSpot;
        return BlameIn(step, f.HitTime, [who], there ? $"{You(who)} {Verb(who, "were", "was")} still at {Their(who)} puddle for {which}." : $"{You(who)} hadn't taken {Their(who)} puddle when {which} hit.", "The puddle has to be taken right after the strip before that one, so there's time to walk out.",
            TakeYours(who, mine));
    }

    private string WaveFrom(bool second) => TrueDir(Flat(state.WaveOrigin(second, 0)));
    private float Depth(Vector2 at, bool second) => Vector2.Dot(at - Flat(state.WaveOrigin(second, 0)), Flat(state.WaveDirection(second)));
    private int StripNumber(PullHit strip, bool second) => (int)MathF.Round(Depth(strip.Centre, second) / StripDepth);
    private IReadOnlyList<PullHit> TidalStrips(bool second) => Pull.HitsOf(TidalLights).Where(h => MathF.Abs(MathF.Sin(h.Area?.Source.Rotation ?? 0f)) < 0.5f == second).ToList();

    // -- Claws and fangs --

    private Fix CatchFix(PartyRole red) => MoveFor(CatchesAt[CatchOf(RouteOf(red))])(red);

    private Finding ClawRanOut(Failure f)
    {
        var who = f.Victim;
        var route = RouteOf(who);
        var (side, number) = (SideOf(route), CatchOf(route));
        var step = $"Catch {number + 1}";
        if (Catches(side).ElementAtOrDefault(number)?.Aimed is { } other && other != who && !Catches(side).Any(c => c.Aimed == who)
            && Off(other, Catches(side)[number].Time) > 1f)
            return BlameIn(step, CatchesAt[number], [other], $"The {SideName(side)} head caught {You(other)} instead of {You(who)}.", $"{Your(who)} Wyrmclaw never came off, and it kills when it runs out.",
                MoveFor(CatchesAt[number])(other) is var fix ? fix with { Instead = $"The {SideName(side)} dragon head's {Nth(number)} catch belongs to {You(who)}, so stay out of its way until then. {fix.Instead}" } : fix);
        return BlameIn(step, CatchesAt[number], [who], Catches(side).Any(c => c.Aimed == who) ? $"{You(who)} still had Wyrmclaw when it ran out." : $"The {SideName(side)} head never caught {You(who)}.",
            "Only a head's catch takes Wyrmclaw off, and it kills when it runs out.", CatchFix(who));
    }

    private Finding? FangRanOut(Failure f)
    {
        var who = f.Victim;
        var catcher = PuddleComesFrom(who);
        const string kills = "Only a head's puddle takes Wyrmfang off, and it kills when it runs out.";
        if (Puddles.FirstOrDefault(p => p.Catcher == catcher) is not { } mine) return NoPuddle(f, who, kills);
        if ((TakenByAnother(mine, who, kills) ?? OutOfReach(mine, who, PuddlesBy, kills)) is { } finding) return finding;
        return BlameIn("Puddles", PuddlesBy, [who], mine.TakenBy == who ? $"{You(who)} still had Wyrmfang when it ran out." : $"{You(who)} never stepped in {Their(who)} puddle.", kills,
            TakeYours(who, mine));
    }

    private const string PuddleOrder = "Each head leaves two puddles on its side. Dark Eruption takes the first one in the west and Dark Blizzard the second one. Unholy Darkness takes the first one in the east and Dark Water the second one.";

    private Fix TakeYours(PartyRole who, Puddle mine)
        => new(who, $"{Had(who)}, so your puddle is the {Nth(CatchOf(RouteOf(mine.Catcher)))} one in the {SideName(SideOf(RouteOf(mine.Catcher)))}, where the dragon head caught {You(mine.Catcher)}: {Ground(mine.At)} this time. As soon as the Tidal Light strip that covers it has hit, step in it, before the next strip comes. Then go to where the others are.", PuddleOrder, mine.At);

    private Finding? TakenByAnother(Puddle mine, PartyRole who, string kills)
    {
        if (mine.TakenBy is not { } other || other == who) return null;
        if (Off(other, mine.Until) <= OnSpot)
            return BlameIn("Puddles", mine.Until, [who], $"{You(who)} {Verb(who, "were", "was")} late to the {TrueDir(mine.At)} puddle, and {You(other)} walked through it.", kills,
                TakeYours(who, mine));
        return BlameIn("Puddles", mine.Until, [other], $"{You(other)} stepped in the {TrueDir(mine.At)} puddle, the one {You(who)} needed.", kills,
            Do(other, mine.Until, HasClaw(other) ? $"{Had(other)}, so you don't need a puddle. While you follow the Tidal Light strips, walk around every puddle on the way." : $"{Had(other)}, so your puddle was the {Nth(CatchOf(RouteOf(PuddleComesFrom(other))))} one in the {SideName(SideOf(RouteOf(PuddleComesFrom(other))))}, where the dragon head caught {You(PuddleComesFrom(other))}. Take that one, and walk around the others on the way.",
                HasClaw(other) ? $"Only blue needs them, and each puddle works for one person. {PuddleOrder}" : $"Each puddle works for one person. {PuddleOrder}"));
    }

    // They kept to their route and still didn't get there, so it wasn't where it should have been.
    private Finding? OutOfReach(Puddle mine, PartyRole who, float by, string kills)
    {
        var route = RouteOf(mine.Catcher);
        var caught = CatchesAt[CatchOf(route)];
        if (mine.Until < by || Off(mine.Catcher, caught) <= OnSpot || Pull.Frames.Any(f => f.Time > mine.Drops && f.Time < by && Off(who, f.Time) > OnSpot)) return null;
        return BlameIn($"Catch {CatchOf(route) + 1}", caught, [mine.Catcher], $"{You(mine.Catcher)} caught the {SideName(SideOf(route))} head {Ground(At(mine.Catcher, caught))}, {Yalms(Off(mine.Catcher, caught))} from {Their(mine.Catcher)} spot.",
            $"That moved its puddle, and {You(who)} couldn't get to it in time. {kills}", CatchFix(mine.Catcher));
    }

    private Finding NoPuddle(Failure f, PartyRole who, string how)
    {
        var catcher = PuddleComesFrom(who);
        var number = CatchOf(RouteOf(catcher));
        return Dead(catcher, f.Time) ? Follows([catcher], $"That left no puddle for {You(who)}.")
            : BlameIn($"Catch {number + 1}", CatchesAt[number], [catcher], $"No head caught {You(catcher)}, so there was no puddle for {You(who)}.", how, CatchFix(catcher));
    }

    private bool Dead(PartyRole role, float time) => Pull.Deaths.Any(d => d.Role == role && d.Time < time);

    private Finding? HitByAHead(Failure f)
    {
        if (f.Hit.Aimed is not { } touched) return null;
        var side = f.Hit.Caster.X < 0f ? 0 : 1;
        if (!f.Victims.Contains(touched))
        {
            var near = InTheBurst(f.Hit, f.Victims, touched);
            return near.Count == 0 ? null : In($"Catch {CatchNumber(f.Hit) + 1}", Blame(f.HitTime, near, BurstNear(side, near, f.Victims, touched, f.HitTime), $"It bursts {Yalms(f.Hit.Radius)} around whoever it catches, and only Wyrmclaw protects from it.", near.Select(MoveFor(f.HitTime))));
        }
        // A burst takes Wyrmclaw off everyone it reaches.
        if (HasClaw(touched) && Pull.HitsOf(ActionId.LongingOfTheLost).FirstOrDefault(h => h.Time < f.HitTime && h.Aimed != touched && h.Hits.Contains(touched)) is { Aimed: { } early } burst)
        {
            var then = $"The burst took {Your(touched)} Wyrmclaw off, so {Their(touched)} own catch killed {Them(touched)}.";
            if (Dead(early, f.HitTime)) return Follows([early], then);
            var close = InTheBurst(burst, [touched], early);
            if (close.Count > 0) return In($"Catch {CatchNumber(burst) + 1}", Blame(burst.Time, close, BurstNear(side, close, [touched], early, burst.Time), then, close.Select(MoveFor(burst.Time))));
        }
        var before = Catches(side).Where(c => c.Time < f.HitTime).ToList();
        var missed = CatchersOf(side).Take(before.Count + 1).Where(r => r != touched && !before.Any(c => c.Aimed == r) && !Dead(r, f.HitTime)).ToList();
        if (Off(touched, f.HitTime) <= 1f && missed.Count > 0)
            return In($"Catch {CatchOf(RouteOf(missed[0])) + 1}", Blame(f.HitTime, missed, $"{You(missed)} missed the {SideName(side)} head, and it caught {You(touched)}.", "Only Wyrmclaw protects from it.", missed.Select(CatchFix)));
        var again = Pull.HitsOf(ActionId.LongingOfTheLost).Any(h => h.Time < f.HitTime && h.Aimed == touched);
        return In($"Catch {before.Count + 1}", Blame(f.HitTime, [touched], again ? $"The {SideName(side)} head caught {You(touched)} again after {Their(touched)} own catch." : $"{You(touched)} touched the {SideName(side)} head without Wyrmclaw.",
            "Only Wyrmclaw protects from it, and the first catch takes it off.",
            HeadFix(touched, f.HitTime, again)));
    }

    private Fix HeadFix(PartyRole role, float time, bool again)
    {
        var fix = MoveFor(time)(role);
        return fix with
        {
            Instead = $"{(again ? "Get out of the dragon head's way right after it has caught you." : HasClaw(role) ? "The dragon head's next catch wasn't yours, so keep out of its way until it's your turn." : "Only red may touch the dragon heads, so stay out of their way until they have passed.")} {fix.Instead}",
            Why = $"The heads fly around the edge from north to south, one on each side. Each catches red with Dark Blizzard first and red with Dark Aero second. {fix.Why}",
        };
    }

    private IReadOnlyList<PartyRole> InTheBurst(PullHit burst, IReadOnlyList<PartyRole> reached, PartyRole caught)
        => WhoseFault(burst.Time, reached.Append(caught), p => reached.Any(v => Vector2.Distance(p(v), p(caught)) <= burst.Radius + Edge));

    private string BurstNear(int side, IReadOnlyList<PartyRole> by, IReadOnlyList<PartyRole> reached, PartyRole caught, float time)
        => by.Contains(caught) ? $"The {SideName(side)} head caught {You(caught)} {AwayFrom(Apart(caught, reached[0], time), reached)}."
            : $"{You(by)} {Was(by)} too close when the {SideName(side)} head caught {You(caught)}.";

    private Finding? HeadOnTheFragment(PullHit burst)
    {
        if (burst.Aimed is not { } caught || FragmentIn(burst) is not { } fragment) return null;
        var side = SideName(burst.Caster.X < 0f ? 0 : 1);
        const string wipes = "It burst over the Fragment of Fate. If the Fragment breaks, it's a wipe.";
        var by = WhoseFault(burst.Time, [caught], p => !HasClaw(caught) && p(caught) != SpotOf(caught, burst.Time) || HasClaw(caught) && burst.CoversFrom(p(caught), fragment));
        return by.Count == 0 ? null : In($"Catch {CatchNumber(burst) + 1}", Blame(burst.Time, by,
            HasClaw(caught) ? $"The {side} head caught {You(caught)} too close to the Fragment of Fate." : $"{You(caught)} touched the {side} head without Wyrmclaw.", wipes,
            HasClaw(caught) ? CatchFix(caught) : HeadFix(caught, burst.Time, again: false)));
    }

    private int CatchNumber(PullHit burst) => Math.Min(1, Catches(burst.Caster.X < 0f ? 0 : 1).Count(c => c.Time < burst.Time));

    private Finding? HungryHead(Failure f)
    {
        for (var side = 0; side < 2; side++)
        {
            var caught = Catches(side);
            if (caught.Count >= 2 || CatchersOf(side).Where(r => caught.All(c => c.Aimed != r)).Cast<PartyRole?>().LastOrDefault() is not { } missing) continue;
            var then = $"The {SideName(side)} head still hadn't caught two people when the stun ended, and that kills everyone.";
            return Dead(missing, f.Time) ? Follows([missing], then)
                : BlameIn($"Catch {CatchOf(RouteOf(missing)) + 1}", CatchesAt[CatchOf(RouteOf(missing))], [missing], $"The {SideName(side)} head never caught {You(missing)}.", then, CatchFix(missing));
        }
        return null;
    }

    // -- Wings --

    private PullHit? WingHit(int wing) => Pull.HitsOf(ActionId.HallowedWingsKnockback).FirstOrDefault(h => MathF.Abs(h.Time - WingsAt[wing]) < 1f);

    private IReadOnlyList<PartyRole> InLine(PullHit wing, Func<PartyRole, Vector2> p) => InLine(wing, p, Living(wing.Time));

    private static IReadOnlyList<PartyRole> InLine(PullHit wing, Func<PartyRole, Vector2> p, IEnumerable<PartyRole> standing)
    {
        var along = wing.Area is { } area ? new Vector2(MathF.Sin(area.Source.Rotation), MathF.Cos(area.Source.Rotation)) : Vector2.Zero;
        return standing.Where(r => wing.Covers(p(r))).OrderBy(r => Vector2.Dot(p(r) - wing.Caster, along)).ToList();
    }

    private Finding? WrongLineForAWing(Failure f)
    {
        var wing = MathF.Abs(f.HitTime - WingsAt[0]) < 1f ? 0 : 1;
        Vector2 Now(PartyRole r) => At(r, f.HitTime);
        var by = WhoseFault(f.HitTime, Everyone, p => InLine(f.Hit, p) is { Count: > 0 } line && !line[0].IsTank());
        if (by.Count > 0)
        {
            var front = InLine(f.Hit, Now)[0];
            var tank = InLine(f.Hit, r => SpotOf(r, f.HitTime)).Where(r => r.IsTank()).Cast<PartyRole?>().FirstOrDefault();
            return ReturnMistake(f.HitTime, by, wing, $"The {Nth(wing)} wing came from the {WaveFrom(wing == 1)}, and {You(front)} {Was(front)} in front{(tank is { } ahead ? $" of {You(ahead)}" : "")} for it. Only a tank lives through being the first one hit.",
                (r, w, behind) => w == wing && behind > 0f == r.IsTank(), (r, _) => r.IsTank() ? $"you're in front of {You(front)} {For(wing)}" : $"{(tank is { } first ? You(first) : "a tank")} is in front of you {For(wing)}");
        }
        if (InLine(f.Hit, Now) is { Count: > 0 } line && !line[0].IsTank() && DeadBy(f.HitTime).Where(r => r.IsTank()).ToList() is { Count: > 0 } tanks)
            return Follows(tanks, $"That left {You(line[0])} in front for the {Nth(wing)} wing, and only a tank lives through that.");
        if (wing == 0 || WingHit(0) is not { } first) return null;
        if (strat.BlocksFirstWing) return Unmitigated(f);
        IReadOnlyList<PartyRole> Front(PullHit hit, Func<PartyRole, Vector2> p) => InLine(hit, p).Take(WingFront).ToList();
        var inFrontFirst = Front(first, r => At(r, first.Time));
        by = WhoseFault(f.HitTime, Everyone, p => Front(f.Hit, p).Intersect(inFrontFirst).Any());
        // One Return decides both lines.
        if (by.Count == 0) by = WhoseFault(first.Time, Everyone, p => Front(first, p).Intersect(Front(f.Hit, r => p(r) == SpotOf(r, first.Time) ? SpotOf(r, f.HitTime) : Now(r))).Any());
        if (by.Count == 0 && DeadBy(f.HitTime).Where(d => WouldHaveSpared(d)).ToList() is { Count: > 0 } missing)
            return Follows(missing, $"That put {You(f.Victims)} in the front {Count(WingFront)} for both wings, and the second one kills.");
        if (by.Count == 0) return null;
        var lines = new[] { first, f.Hit }.Select(hit => (Was: Front(hit, r => At(r, hit.Time)), Should: Front(hit, r => SpotOf(r, hit.Time)))).Select(l => (Extra: l.Was.Except(l.Should).ToList(), Missing: l.Should.Except(l.Was).ToList())).ToList();
        var swaps = Enumerable.Range(0, 2).Where(w => lines[w].Missing.Count > 0 && lines[w].Extra.Intersect(f.Victims).Any())
            .Select(w => $"The {Nth(w)} wing came from the {WaveFrom(w == 1)}, and {You(lines[w].Missing)} should have been in front of {You(lines[w].Extra.Intersect(f.Victims))} for it. ");
        return ReturnMistake(f.HitTime, by, wing, $"{string.Concat(swaps)}{You(f.Victims)} {Was(f.Victims)} in the front {Count(WingFront)} for both wings, and the second one kills.",
            (r, w, behind) => (behind > 0f ? lines[w].Missing : lines[w].Extra).Contains(r),
            (r, w) => lines[w].Missing.Contains(r) ? $"you're in front of {You(lines[w].Extra)} {For(w)}" : $"{You(lines[w].Missing)} {Verb(lines[w].Missing, "are", "is")} in front of you {For(w)}");

        // With this one still alive and in place, nobody hit twice.
        bool WouldHaveSpared(PartyRole dead) => !InLine(f.Hit, r => r == dead ? SpotOf(r, f.HitTime) : Now(r), Living(f.HitTime).Append(dead)).Take(WingFront).Intersect(f.Victims).Any();
    }

    // The tank on the first wing's side stays in front for the second.
    private PartyRole InFrontForBoth => Everyone.Where(r => r.IsTank()).MaxBy(r => Vector2.Dot(Flat(strat.RewindSpot(r)), Flat(state.WaveOrigin(second: false, 0))));

    private static readonly ushort[] BigCooldowns = Mitigation.ByStatusId.Where(m => m.Value.Damage >= FruActions.WingsMitigation).Select(m => m.Key).ToArray();

    private Finding? Unmitigated(Failure f)
    {
        var by = f.Victims.Where(v => v.IsTank()).ToList();
        if (by.Count == 0) return null;
        var ranOut = by.All(v => Pull.Statuses.Any(s => s.Role == v && s.Stacks > 0 && s.Time < f.HitTime && BigCooldowns.Contains(s.StatusId)));
        return BlameIn("Wing 2", f.HitTime, by, ranOut ? $"{Your(by)} 40% cooldown had already run out when the second wing hit." : $"{You(by)} didn't have {Their(by)} 40% cooldown up for the second wing.",
            $"{You(by)} took both wings. The first one leaves a debuff on whoever is in front, and with it the second one kills a tank who doesn't have enough mitigation up.",
            by.Select(v => Do(v, f.HitTime, $"The first Tidal Light came from the {WaveFrom(second: false)}, the side you set Return on, so you take both wings. Once Spirit Taker has landed, press your 40% cooldown (Guardian, Damnation, Shadowed Vigil or Great Nebula) together with Arm's Length, before Return pulls you back. After that you can't press anything until both wings are over.",
                "The wings come from the same two sides as Tidal Light, in the same order, and the tank on the first one's side is in front for both. Pressed before you set Return, the cooldown can run out before the second wing.")));
    }

    private static readonly ushort[] Immunities = [KnockbackImmunity.ArmsLength, KnockbackImmunity.Surecast, KnockbackImmunity.InnerStrength];

    private bool Blocked(PartyRole role, float time) => Immunities.Any(id => Pull.Stacks(role, id, time) > 0);

    private Finding? UnblockedWing(Failure f)
    {
        if (!strat.BlocksFirstWing || WingHit(0) is not { } first || f.Time < first.Time || Natives.Data.Knockback(KnockbackId.HallowedWings) is not { } push) return null;
        var second = WingHit(1) is { } hit && hit.Time < f.Time;
        var by = f.Victims.Where(v => first.Hits.Contains(v) && !Blocked(v, first.Time)
            && !(second && (At(v, first.Time) + Flat(state.WaveDirection(second: true)) * push.Distance).Length() > ArenaRadius - 0.5f)).ToList();
        if (by.Count == 0) return null;
        var early = by.Where(v => Pull.Statuses.Any(s => s.Role == v && Immunities.Contains(s.StatusId) && s.Stacks > 0 && s.Time > ReturnSavedAt - KnockbackImmunity.Seconds && s.Time < first.Time)).ToList();
        return BlameIn("Wing 1", first.Time, by, early.Count == by.Count ? $"{Your(by)} Arm's Length or Surecast had already run out when the first wing hit." : $"{You(by)} didn't have Arm's Length or Surecast up for the first wing.",
            $"The wing pushes everyone {Yalms(push.Distance)}, half the arena, and this strat sets Return where that ends in the wall.",
            by.Select(v => Do(v, first.Time, "Press Arm's Length, or Surecast on a healer or caster, once Spirit Taker has landed, before Return pulls you back. After that you can't press anything until both wings are over.",
                "It keeps the first wing from throwing you, so only the second one does. It doesn't last long: pressed before Spirit Taker lands, it can run out before the wing.")));
    }

    private string For(int wing) => $"when the {Nth(wing)} wing comes from the {WaveFrom(wing == 1)}";
    private Vector2 Along(int wing) => Flat(state.WaveDirection(second: wing == 1));

    // Farther than this is another place, not the right one missed by a bit.
    private const float AnotherPlace = 5f;

    // Everyone is held from the rewind until both wings are over, so the spot was picked when Return was set.
    // `matters`: whether being that far behind (or, below 0, ahead) of their spot for that wing is what went wrong.
    // `so`: what standing right does.
    private Finding ReturnMistake(float hit, IReadOnlyList<PartyRole> by, int wing, string how, Func<PartyRole, int, float, bool> matters, Func<PartyRole, int, string> so)
    {
        if (!by.Any(r => Off(r, ReturnSavedAt) > BarelyOff)) return Blame(hit, by, $"{You(by)} {Was(by)} out of place for the {Nth(wing)} wing.", how, by.Select(r => ReturnFix(r)));
        var said = by.Select(Told).ToList();
        return BlameIn("Return", ReturnSavedAt, by, string.Join(" ", said.Select(t => t.What)), how, said.Select(t => t.Fix));

        (string What, Fix Fix) Told(PartyRole role)
        {
            if (Off(role, ReturnSavedAt) <= BarelyOff) return ($"{You(role)} {Was(role)} out of place for the {Nth(wing)} wing.", ReturnFix(role));
            var off = At(role, ReturnSavedAt) - SpotOf(role, ReturnSavedAt);
            var each = Enumerable.Range(0, 2).Select(w => (Wing: w, Behind: Vector2.Dot(off, Along(w)))).OrderByDescending(s => MathF.Abs(s.Behind)).ToList();
            var slips = each.Where(s => MathF.Abs(s.Behind) >= 0.1f && matters(role, s.Wing, s.Behind)).ToList();
            slips = slips.Where(s => MathF.Abs(s.Behind) > MathF.Abs(slips[0].Behind) / 3f).ToList();
            var clear = slips.Count > 0;
            if (!clear) slips = each.Take(1).ToList();
            var there = Ground(At(role, ReturnSavedAt));
            var elsewhere = Off(role, ReturnSavedAt) > AnotherPlace && there != Ground(SpotOf(role, ReturnSavedAt));
            var where = elsewhere ? $"in the wrong place, {there}" : Voice.Join(slips.Select(s => $"{Yalms(MathF.Abs(s.Behind))} too far {TrueDir(Along(s.Wing) * MathF.Sign(s.Behind))}").ToList());
            if (LeftEarly(role, ReturnSavedAt)) return ($"{You(role)} left {Their(role)} place too early, so {Their(role)} Return went down {where}.", ReturnFix(role, "You were in the right place, but you left it too soon. "));
            if (OnTheWay(role, ReturnSavedAt)) return ($"{You(role)} {Was(role)} still on {Their(role)} way, so {Their(role)} Return went down {where}.", ReturnFix(role));
            var (w, behind) = slips[0];
            var steps = MathF.Abs(behind) < 1.5f ? "a step" : MathF.Abs(behind) < 3f ? "a couple of steps" : "a few steps";
            return ($"{You(role)} set {Their(role)} Return {where}.", ReturnFix(role, elsewhere || !clear ? ""
                : $"{(Off(role, ReturnSavedAt) < 3f ? "You were almost in the right place. " : "")}Set your Return {steps} farther {TrueDir(Along(w) * -MathF.Sign(behind))}, so {so(role, w)}. "));
        }
    }

    private Fix ReturnFix(PartyRole role, string first = "")
    {
        const string untilItIsSet = "Stay until your Return timer runs out. Quietus hits everyone right before that, and that isn't it yet.";
        var go = HasClaw(role) ? "When the second strip of the second Tidal Light hits" : "Take your puddle first. When the second strip of the second Tidal Light has hit";
        if (strat.BlocksFirstWing)
        {
            var (side, tank) = (WaveFrom(second: true), role.IsTank());
            return Do(role, ReturnSavedAt, $"{first}{go}, face {side}, the side that one came from. {(tank ? $"You're a tank, so go far out to the {(role == PartyRole.MainTank ? "left" : "right")}" : $"Stack with the other five, a few steps {side} of the middle")}, {strat.ReturnPlace(role)}{(tank ? $": {Ground(Flat(strat.RewindSpot(role)))}" : "")}. {untilItIsSet}",
                $"You're stunned and pulled back here for the wings. They hit whoever is in front, and only a tank lives through that. The second one comes from the {side} and throws everyone half the arena, so from the middle or past it you hit the wall.");
        }
        var corner = Vector2.Normalize(Flat(state.WaveOrigin(second: false, 0)) + Flat(state.WaveOrigin(second: true, 0)));
        bool Left(PartyRole r) => Flat(strat.RewindSpot(r)) is var at && corner.X * at.Y - corner.Y * at.X < 0f;
        var group = Everyone.Where(r => r != role && Left(r) == Left(role));
        var inFront = Everyone.OrderBy(r => Vector2.Dot(Flat(strat.RewindSpot(r)), Along(0))).Take(WingFront).Contains(role) ? 0 : 1;
        return Do(role, ReturnSavedAt, $"{first}{go}, go to the corner that both Tidal Lights came from, {Toward(corner)}. The waymark there is a square. Facing the wall, your group, with {You(group)}, is at its {(Left(role) ? "left" : "right")} corner. Your place is {strat.ReturnPlace(role)}. {untilItIsSet}",
            $"The Tidal Lights came from the {WaveFrom(second: false)} and the {WaveFrom(second: true)}, so the corner is {TrueDir(corner)}. You're stunned and pulled back here for the wings, which come from the same two sides in the same order. Each one hits the {Count(WingFront)} people closest to its side. The first of them has to be a tank, and whoever is hit by both dies. So one group is in front for each wing, and yours is in front for the {Nth(inFront)} one, from the {WaveFrom(inFront == 1)}.");
    }
}
