using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P4DarklitDragonsong.FruP4DarklitDragonsongState;

namespace AnoMech.Scenarios.Fru.P4DarklitDragonsong;

public interface IDarklitStrat
{
    // The chained four then the free four, each northwest, northeast, southeast, southwest.
    IReadOnlyList<PartyRole> Seats { get; }
    IReadOnlyList<PartyRole> SeatsAfterTheWaterSwap { get; }
    PartyRole SomberTank { get; }
    // Where everyone waits for the wings to bloom: the Akh Rhai puddles land there.
    Vector3 PuddleBait { get; }
    // Who goes where in the line for Spirit Taker, and who takes which corner without a chain.
    string LineOrder { get; }
    string FreeCorners { get; }
    Vector3? SpreadSpot(PartyRole role);
    Vector3? WaterSpot(PartyRole role);
    // Where they are as Oracle jumps at the farthest person.
    Vector3? DanceSpot(PartyRole role);
}

public sealed class FruP4DarklitDragonsongReview(Pull pull, FruP4DarklitDragonsongState state, IDarklitStrat strat) : FruReview(pull)
{
    private const float WingsBloomAt = 6.6f, PuddlesAt = 9.15f, PuddlesEndAt = 14.46f, ConesAt = 33.05f, SpiritTakerAt = 35.6f, WingAt = 40.03f, FarAt = 43.8f, NearAt = 47f, AkhMornAt = 57.75f;
    private const float CurseMinLength = 9.5f;

    protected override Vector2? Planned(PartyRole role, float time) => time switch
    {
        SpiritTakerAt => Flat(strat.SpreadSpot(role)),
        DarkWaterAt => Flat(strat.WaterSpot(role)),
        FarAt => Flat(strat.DanceSpot(role)),
        NearAt when role != strat.SomberTank => Flat(strat.DanceSpot(role)),
        _ => null,
    };

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Name("Usurper", "The boss from Shiva's phase (P2). She has the wings."),
        Name("Oracle", "The boss from the time phase (P3). She fights next to the Usurper here."),
        Name("Akh Rhai", "A puddle under every person, right as the boss's wings bloom. It keeps hitting the same place for a few seconds."),
        Name("wings bloom", "The moment the boss's wings open up. Akh Rhai lands under everyone right then.", "wings bloomed"),
        Name("Darklit Dragonsong", "A cast on both bosses. When it finishes, four people get chained in a loop and two people get Dark Water."),
        Name("chain", "A tether to two other people. It changes look before the towers go off, and from then on everyone dies if the two ends get too close.", "chained"),
        Name("light tower", "Two circles on the floor, north and south. Each needs two people when it goes off.", "tower"),
        Name("Path of Light", "Cones from the middle at the four people closest to it, right after the towers."),
        Name("Lightsteeped", "A debuff that counts the light hits you've taken. Everyone starts with three here, and the fifth one kills everyone."),
        Name("Spirit Taker", "A cast bar on Oracle. She jumps on one person at random and throws everyone close to them. Spread out."),
        Name("Hallowed Wings", "A cast bar on the Usurper. One of her wings glows, and the half of the arena on that side gets hit when it finishes.", "wing"),
        Name("Dark Water", "A debuff on two people. When it runs out, it's a stack for four. A countdown marker shows over them for the last few seconds.", "water"),
        Name("Somber Dance", "A cast bar on Oracle, for two hits. She jumps on whoever is farthest from her, then hits whoever is closest to where she landed. One tank takes both."),
        Name("Akh Morn", "A cast bar on both bosses. It's a stack on each tank that hits four times. A tank can take one alone, anyone else needs four people in it."),
        Name("Fragment of Fate", "The crystal in the north, between the waymark and the wall. If one of your attacks hits it too hard, it breaks and everyone dies.", "Fragment"),
    ];

    private static readonly string[] Corners = ["northwest", "northeast", "southeast", "southwest"];

    private int Seat(PartyRole role) => strat.SeatsAfterTheWaterSwap.ToList().IndexOf(role);
    private bool Chained(PartyRole role) => Seat(role) < 4;
    private bool IsNorth(PartyRole role) => Seat(role) % 4 < 2;
    private static string Side(bool north) => north ? "north" : "south";
    private string SafeHalf => state.EastWing ? "west" : "east";
    private string WingSide => state.EastWing ? "east" : "west";
    protected override string AkhMornSignal => "When the second Somber Dance hits";
    private static Vector2 Tower(bool north) => new(0f, north ? -8f : 8f);

    private IEnumerable<(PartyRole A, PartyRole B)> Chains => Enumerable.Range(0, 4).Select(state.ChainLink);
    private IReadOnlyList<PartyRole> ChainedTo(PartyRole role) => Chains.Where(c => c.A == role || c.B == role).Select(c => c.A == role ? c.B : c.A).ToList();

    private bool WatersShareASide => !strat.Seats.SequenceEqual(strat.SeatsAfterTheWaterSwap);
    private PartyRole SwapsWithTheFreeWater => strat.SeatsAfterTheWaterSwap[strat.Seats.ToList().IndexOf(state.FreeWater)];
    private bool Swaps(PartyRole role) => WatersShareASide && (role == state.FreeWater || role == SwapsWithTheFreeWater);
    private IReadOnlyList<PartyRole> WaterGroup(PartyRole role) => Everyone.Where(o => o != role && IsNorth(o) == IsNorth(role)).ToList();

    protected override void Describe()
    {
        Fact("You had", r => Chained(r) ? $"a chain to {You(ChainedTo(r))}" : "no chain");
        Fact("Your spot", r => Chained(r) ? $"{Side(IsNorth(r))} tower, {Corners[Seat(r) % 4]}" : $"{Corners[Seat(r) % 4]}, taking a cone");
        Fact("Dark Water", $"{You(state.TetherWater)} and {You(state.FreeWater)}");
        Fact("Water swap", WatersShareASide
            ? $"{You(state.FreeWater)} and {You(SwapsWithTheFreeWater)}, because both waters were {Side(strat.Seats.ToList().IndexOf(state.TetherWater) < 2)}" : "not needed");
        Fact("Safe half", $"{SafeHalf}, because her {WingSide} wing glowed");
        Fact("Somber Dance", You(strat.SomberTank));

        Step("Akh Rhai", PuddlesAt, "A puddle lands under everyone as the boss's wings bloom, and keeps hitting for a few seconds.", PuddleResult);
        Step("Chains", ChainsAt, "Four people are chained in a loop. They take the two towers, and the other four take the cones.",
            r => Chained(r) ? $"{You(r)} {Was(r)} chained to {You(ChainedTo(r))}." : $"{You(r)} got no chain.");
        Step("Towers", TowersAt, "Two towers, two people each.", TowerResult);
        Step("Path of Light", ConesAt, "Four cones, at the four people closest to the middle.", ConeResult);
        Step("Spirit Taker", SpiritTakerAt, "Oracle jumps on one person and throws everyone close to them. Spread out.",
            r => r == state.SpiritTakerTarget ? $"She jumped on {You(r)}, {Ground(At(r, SpiritTakerAt))}."
                : $"She jumped on {You(state.SpiritTakerTarget)}. {You(r)} {Was(r)} {Yalms(Apart(r, state.SpiritTakerTarget, SpiritTakerAt))} away.");
        Step("Water", DarkWaterAt, $"The {WingSide} half gets hit, and both Dark Waters need 4.", WaterResult);
        Step("Somber Dance 1", FarAt, $"Hits whoever is farthest from Oracle, which should be {You(strat.SomberTank)}.", r => DanceResult(r, ActionId.SomberDanceFar, FarAt));
        Step("Somber Dance 2", NearAt, $"Hits whoever is closest to Oracle, which should be {You(strat.SomberTank)}.", r => DanceResult(r, ActionId.SomberDanceNear, NearAt));
        Step("Akh Morn", AkhMornAt, "Two stacks, four hits each. A tank can take one alone, or 4 people share it.", r => AkhMornResult(r, AkhMornAt));

        DrawChains();
        DrawGroups();
        DrawLightsteeped();
        Draw(new MapMark(MarkKind.Diamond, 0f, Pull.End, Fragment, White) { Label = "Fragment" });
        for (var i = 0; i < 2; i++) Circle(24.1f, TowersAt, Tower(i == 0), TowerRadius, Yellow, "2");
        Rect(35.3f, WingAt, new Vector2(state.EastWing ? 10f : -10f, 20f), MathF.PI, 20f, 40f, Orange);
    }

    private string TowerResult(PartyRole role)
    {
        if (Pull.HitsOf(ActionId.BrightHunger).FirstOrDefault(h => h.Hits.Contains(role)) is not { } soak) return $"{You(role)} {Was(role)} in no tower, {Ground(At(role, TowersAt))}.";
        var with = soak.Hits.Where(r => r != role).ToList();
        return $"{You(role)} took the {Side(soak.Centre.Y < 0f)} tower {(with.Count > 0 ? $"with {You(with)}" : "alone")}.";
    }

    private string ConeResult(PartyRole role)
    {
        var cones = Pull.HitsOf(ActionId.PathOfLight).Count(h => h.Hits.Contains(role));
        return cones switch
        {
            0 => $"No cone hit {You(role)}.",
            1 => $"{You(role)} took a cone, {Ground(At(role, ConesAt))}.",
            _ => $"{Count(cones)} cones hit {You(role)}.",
        };
    }

    private string WaterResult(PartyRole role)
    {
        var stacks = Pull.HitsOf(ActionId.DarkWater).Where(h => h.Hits.Contains(role)).ToList();
        return stacks.Count switch
        {
            0 => $"{You(role)} {Verb(role, "weren't", "wasn't")} in a stack.",
            1 => $"{You(role)} {Was(role)} in {Their(role, stacks[0].Aimed!.Value)} stack, {Ground(At(role, DarkWaterAt))}.",
            _ => $"{You(role)} {Was(role)} in both stacks.",
        };
    }

    private string DanceResult(PartyRole role, uint actionId, float at)
        => Pull.HitsOf(actionId).FirstOrDefault() is not { Aimed: { } target } dance ? "It didn't come out."
            : target == role ? $"It hit {You(role)}."
            : $"{You(role)} {Was(role)} {Yalms(Vector2.Distance(At(role, at), dance.Caster))} from her. It hit {You(target)}.";

    // -- The map --

    private void DrawChains()
    {
        var broke = Pull.HitsOf(ActionId.RefulgentFate).Select(h => (float?)h.Time).FirstOrDefault() ?? CursesEndAt;
        foreach (var (a, b) in Chains)
        {
            Line(ChainsAt, MathF.Min(CursesAt, broke), a, b, Light);
            if (broke > CursesAt) Line(CursesAt, broke + 0.3f, a, b, Light, CurseMinLength);
        }
    }

    private void DrawGroups()
    {
        foreach (var role in Everyone)
            Circle(CursesAt, DarkWaterAt + 0.5f, role, 1.3f, IsNorth(role) ? Blue : Fire);
        foreach (var water in state.Waters) Tag(21.1f, DarkWaterAt, water, Blue, "water");
        Tag(38.4f, NearAt, strat.SomberTank, Yellow, "dance");
    }

    protected override uint? HitColor(PullHit hit) => hit.ActionId switch
    {
        ActionId.DarkWater => Blue,
        ActionId.BrightHunger or ActionId.AkhMornOracleHit or ActionId.AkhMornUsurperHit => Yellow,
        ActionId.DarklitDragonsong or ActionId.EdgeOfOblivion or ActionId.RefulgentFate or ActionId.Lightsteep => null,
        _ => Orange,
    };

    // -- What went wrong --

    protected override Finding? Explain(Failure f)
    {
        if (HitOnTheFragment(f) is { } hit) return hit.ActionId == ActionId.PathOfLight ? ConeOntoTheFragment(hit)
            : hit.ActionId is ActionId.SomberDanceFar or ActionId.SomberDanceNear ? Dance(hit)
            : hit.ActionId == ActionId.RefulgentFate ? ChainTooShort(f)
            : hit.ActionId is ActionId.AkhRhaiCast or ActionId.AkhRhai ? DroppedAPuddleOn("the Fragment of Fate", hit, "If the Fragment breaks, it's a wipe.")
            : hit.ActionId == ActionId.Lightsteep ? TowerThatWasntTheirs(f) ?? OneConeTooMany(f) : OntoTheFragment(hit, NameOfHit(hit), r => FragmentFix(r, hit));
        if (f.Is(0)) return ThrownBySpiritTaker(f, SpreadMove) ?? Wall(f);
        if (f.Hits.Count == 0) return null;
        if (f.Is(ActionId.AkhRhai)) return InAPuddle(f);
        if (f.Is(ActionId.RefulgentFate)) return ChainTooShort(f);
        if (f.Is(ActionId.BrightHunger)) return TowerShort(f, f.Hit);
        if (f.Is(ActionId.InescapableIllumination))
            return Pull.HitsOf(ActionId.BrightHunger).Where(h => h.Hits.Count < 2).Select(h => TowerShort(f, h)).FirstOrDefault(found => found is not null);
        if (f.Is(ActionId.Lightsteep)) return TowerThatWasntTheirs(f) ?? OneConeTooMany(f);
        if (f.Is(ActionId.HallowedWingsLeft, ActionId.HallowedWingsRight)) return UnderTheWing(f);
        if (f.Is(ActionId.DarkWater)) return SharedHit(f, 4, "Dark Water", WaterMove);
        if (f.Is(ActionId.SomberDanceFar, ActionId.SomberDanceNear)) return Dance(f.Hit);
        return IsAkhMorn(f) ? WrongAkhMorn(f) : null;
    }

    private static string NameOfHit(PullHit hit) => hit.ActionId switch
    {
        ActionId.DarkWater => "Dark Water",
        ActionId.SpiritTaker => "Spirit Taker",
        _ => "Akh Morn",
    };

    private Fix FragmentFix(PartyRole role, PullHit hit)
    {
        var fix = hit.ActionId switch
        {
            ActionId.DarkWater => WaterMove(role),
            ActionId.SpiritTaker => SpreadMove(role),
            _ => AkhMornFix(role, hit.Time),
        };
        return fix with { Why = $"{FragmentIsNorth} {fix.Why}" };
    }

    // -- What to do instead: one movement each, from where it starts to where it ends --

    private string Corner(PartyRole role) => Corners[Seat(role) % 4];
    private string Chain(PartyRole role) => Chained(role) ? $"You had a chain to {You(ChainedTo(role))}" : "You had no chain";

    private bool WaitInTheMiddle => strat.PuddleBait.Length() < 1.5f;
    private string WhereEveryoneWaited => WaitInTheMiddle ? "the middle" : "the group";

    private Fix OpeningMove(PartyRole role) => WaitInTheMiddle
        ? Do(role, PuddlesAt, $"Wait in the middle with everyone else until the wings bloom on the boss. Right as they bloom, move out to your own side, {Ground(SpotOf(role, PuddlesAt))}. The puddles come up where everyone was standing and keep hitting for a few seconds, so don't walk back through the middle until they stop.",
            "Akh Rhai lands wherever you are as the wings bloom. With everyone in the middle, all eight puddles land there and everywhere else stays clean.")
        : Do(role, PuddlesAt, $"Wait with everyone else {Ground(Flat(strat.PuddleBait))}, until the wings bloom on the boss. Right as they bloom, run to the middle, {Ground(SpotOf(role, PuddlesAt))}. The puddles come up where everyone was standing and keep hitting for a few seconds, so don't go back there until they stop.",
            "Akh Rhai lands wherever you are as the wings bloom. With everyone in one place off to the side, all eight puddles land there and the middle stays clean.");

    private Fix TowerMove(PartyRole role)
        => Do(role, TowersAt, $"{Chain(role)}, so you take a tower. When the light towers appear, go to the {Side(IsNorth(role))} one and stand on its {(Seat(role) % 4 is 0 or 3 ? "west" : "east")} side. Stay there until the Path of Light cones have gone off too, because they hit right after the towers.",
            "The healer with a chain goes north, together with the one person they aren't chained to. The other two go south. That way, the two people you're chained to are always in the other tower. If one of them is next to you, somebody is in the wrong one.");

    private Fix ConeMove(PartyRole role) => !Chained(role) ? Do(role, ConesAt,
            $"{Chain(role)}, so you take a cone. When the light towers appear, stand {Corner(role)} of the Usurper, a couple of steps inside her target ring, just {Side(IsNorth(role))} of the straight line between waymarks D and B. That's closer to the middle than anyone in a tower. Stay there until the cones go off.",
            $"{strat.FreeCorners}.{SwapNote(role)} The cones go to the four people closest to the middle, one in each corner, so no two of them are in line.")
        : TowerMove(role);

    private string SwapNote(PartyRole role)
        => Swaps(role) ? $" Both Dark Waters were {(IsNorth(state.TetherWater) ? "north" : "south")} this time, so {You(state.FreeWater)} and {You(SwapsWithTheFreeWater)} swapped straight across, north to south." : "";

    private Fix SpreadMove(PartyRole role)
    {
        var place = Ground(SpotOf(role, SpiritTakerAt));
        return Do(role, SpiritTakerAt, Chained(role)
                ? $"{Chain(role)}, so you were in the {Side(IsNorth(role))} tower. When the Path of Light cones go off, step sideways out of it, to the intercardinal waymark in your own corner, {place}. Stay there until Spirit Taker lands."
                : $"{Chain(role)}, so you're in the line across the middle. When the Path of Light cones go off, line up from west to east with the other three who took a cone. Your place was {place}. Stay there until Spirit Taker lands.",
            Chained(role) ? "She jumps on one person at random and throws everyone close to them, so everyone needs a place of their own: tower people on the intercardinals, cone people in a line across the middle."
                : $"She jumps on one person at random and throws everyone close to them. {strat.LineOrder}. The tower people are on the intercardinals.");
    }

    private Fix WaterMove(PartyRole role)
        => Do(role, DarkWaterAt, $"When Spirit Taker lands, look at the Usurper's wings. The {WingSide} one was glowing, so that half gets hit. Go to the {SafeHalf} half and stack for Dark Water with {You(WaterGroup(role))}, {Ground(SpotOf(role, DarkWaterAt))}. Stay there until the wing and both stacks have gone off.",
            $"You keep the side you had for the towers and cones: north stays north, and south stays south.{SwapNote(role)}{(Chained(role) ? " The two people you're chained to are in the other stack, and the chain can still kill until just after this, so don't cut through the middle." : "")}");

    private Fix DanceMove(PartyRole role, bool farthest)
    {
        const string twice = "Somber Dance is two hits. She jumps on whoever is farthest from her, then hits whoever is closest to where she landed, and only a tank lives through either.";
        if (role != strat.SomberTank)
            return Do(role, farthest ? FarAt : NearAt, $"{You(strat.SomberTank)} takes both Somber Dances at the wall. When the wing and the Dark Waters have hit, go {Ground(SpotOf(role, NearAt))}, with the group you were just stacked with. Stay there until she has hit twice.", twice);
        if (!farthest)
            return Do(role, NearAt, "You take both Somber Dances. After the first one she lands next to you. Go to her right away and stand behind her, on the wall side, until the second one hits.", twice);
        var spot = SpotOf(role, FarAt);
        var crossed = spot.X > 0f == state.EastWing;
        return Do(role, FarAt, $"You take both Somber Dances. When the wing and the Dark Waters have hit, find Oracle. {(crossed ? $"She was on the {SafeHalf} half with you, so run across to the other wall" : $"She wasn't on the {SafeHalf} half with you, so run straight out to that wall")}: {Toward(spot)}, all the way out. When she lands next to you, go stand right behind her, on the wall side, for the second one.", twice);
    }

    private float? InAPuddleAt(PartyRole role) => Pull.HitsOf(ActionId.AkhRhai).Where(h => h.Hits.Contains(role)).Select(h => (float?)h.Time).FirstOrDefault();
    private bool NeverLeft(PartyRole role) => InAPuddleAt(role) < PuddlesAt + 0.3f;

    private string PuddleResult(PartyRole role)
        => InAPuddleAt(role) is null ? $"{You(role)} moved out, {Ground(At(role, PuddlesAt))}."
            : NeverLeft(role) ? $"{You(role)} {Was(role)} still in a puddle."
            : $"{You(role)} moved out, then went back into a puddle.";

    private Finding? InAPuddle(Failure f)
    {
        var inPlace = f.Victims.Where(v => f.Hit.Covers(SpotOf(v, f.HitTime))).ToList();
        if (inPlace.Count > 0) return DroppedAPuddleOn(You(inPlace), f.Hit, "The puddles land where everyone stands at that moment.");
        if (!f.Victims.Any(NeverLeft)) return Stood(f, "$ went back into an Akh Rhai puddle.", OpeningMove, "They keep hitting the same place for a few seconds.");
        return Stood(f, by => by.All(r => Vector2.Distance(At(r, WingsBloomAt), At(r, f.HitTime)) > 0.7f) ? $"{You(by)} moved away too late, and {Was(by)} still in the Akh Rhai puddles when they hit." : $"{You(by)} didn't move away when the wings bloomed.",
            OpeningMove, "Akh Rhai lands where everyone stood as the wings bloomed.");
    }

    private Finding? DroppedAPuddleOn(string hit, PullHit puddle, string how)
    {
        var owner = Living(WingsBloomAt).MinBy(r => Vector2.Distance(At(r, WingsBloomAt), puddle.Centre));
        return Off(owner, WingsBloomAt) < OnSpot ? null
            : Blame(WingsBloomAt, [owner], LeftEarly(owner, WingsBloomAt) ? $"{You(owner)} left {WhereEveryoneWaited} before the wings bloomed, so {Their(owner)} Akh Rhai puddle landed on {hit}." : $"{You(owner)} {Was(owner)} away from {WhereEveryoneWaited} as the wings bloomed, so {Their(owner)} Akh Rhai puddle landed on {hit}.",
                how, OpeningMove(owner));
    }

    private Finding? ChainTooShort(Failure f)
    {
        var dead = Everyone.Where(r => Chained(r) && Pull.Dead(r, f.HitTime + 0.05f)).ToList();
        if (dead.Count > 0) return Follows(dead, "That broke the chains, which kills everyone.");
        var by = WhoseFault(f.HitTime, Everyone.Where(Chained), p => Chains.Any(c => Vector2.Distance(p(c.A), p(c.B)) < CurseMinLength + 0.05f));
        if (by.Count == 0) return null;
        const string how = "Once the chains change look, one that gets too short kills everyone. That lasts until just after the wing and the two Dark Waters hit.";
        // The towers put both ends of every chain on opposite sides.
        if (f.HitTime < ConesAt + 0.5f && by.All(r => At(r, f.HitTime).Y < 0f != IsNorth(r) && MathF.Abs(At(r, f.HitTime).Y) > 3f))
            return Blame(f.HitTime, by, $"{You(by)} {Was(by)} on the {Side(!IsNorth(by[0]))} side, with someone {They(by)} {Was(by)} chained to.", how, by.Select(TowerMove));
        return Blame(f.HitTime, by, LetTheChainShrink(by, Chains, f.HitTime), how, by.Select(r => f.HitTime < ConesAt + 0.5f ? TowerMove(r) : f.HitTime < SpiritTakerAt + 0.3f ? SpreadMove(r) : WaterMove(r)));
    }

    private Finding? TowerShort(Failure f, PullHit tower)
    {
        var by = WhoseFault(tower.Time, Living(tower.Time), p => Living(tower.Time).Count(r => Vector2.Distance(p(r), tower.Centre) <= TowerRadius - Edge) < 2);
        if (by.Count == 0) return DeadBy(TowersAt) is { Count: > 0 } dead ? Follows(dead, "That left a tower short.") : null;
        var north = tower.Centre.Y < 0f;
        return Blame(TowersAt, by, Paced(by, TowersAt, $"{You(by)} left the {Side(north)} tower before it went off.", $"{You(by)} {Was(by)} still on {Their(by)} way when the {Side(north)} tower went off.",
                $"{You(by)} {Verb(by, "weren't", "wasn't")} in the {Side(north)} tower.", $"{You(by)} {Verb(by, "weren't", "wasn't")} in the {Side(north)} tower when it went off."), $"Each tower needs 2 people and this one got {tower.Hits.Count}.",
            by.Select(TowerMove));
    }

    private Finding? TowerThatWasntTheirs(Failure f)
    {
        var by = WithFiveStacks(f.HitTime).Where(r => !Chained(r) && Pull.HitsOf(ActionId.BrightHunger).Any(h => h.Hits.Contains(r))).ToList();
        return by.Count == 0 ? null : Blame(TowersAt, by, $"{You(by)} soaked a tower and took a cone as well.",
            $"Each adds a stack of Lightsteeped, and everyone starts with three. {FifthStackKills}",
            by.Select(ConeMove));
    }

    private static int ConesOn(PartyRole role, PullHit cone, IReadOnlyList<PartyRole> living, Func<PartyRole, Vector2> p)
        => living.OrderBy(r => p(r).Length()).Take(4).Count(bait => cone.CoversFrom(p(bait), p(role)));

    // They're aimed at ConesAt and hit a frame or two later, enough for somebody running to cross the edge of one.
    private IReadOnlyList<PartyRole> WhoseCones(PullHit cone, IReadOnlyList<PartyRole> living, Func<Func<PartyRole, Vector2>, bool> fails)
        => WhoseFault(ConesAt, living, fails) is { Count: > 0 } by ? by : WhoseFault(cone.Time, living, fails);

    private Finding? OneConeTooMany(Failure f)
    {
        if (Pull.HitsOf(ActionId.PathOfLight).FirstOrDefault() is not { } cone) return null;
        var living = Living(ConesAt);
        int Soaked(PartyRole role) => Chained(role) ? Pull.HitsOf(ActionId.BrightHunger).Count(h => h.Hits.Contains(role)) : 0;
        var by = WhoseCones(cone, living, p => living.Any(r => Soaked(r) + ConesOn(r, cone, living, p) > 1));
        if (by.Count == 0) return DeadBy(ConesAt) is { Count: > 0 } dead ? Follows(dead, "That sent a cone to somebody it wasn't for. They got a fifth stack of Lightsteeped, and it kills everyone.") : null;
        var baits = living.OrderBy(r => At(r, ConesAt).Length()).Take(4).ToList();
        var full = WithFiveStacks(f.HitTime);
        var who = by[0];
        var after = $"{You(full)} got a fifth stack of Lightsteeped, and it kills everyone.";
        var what = Chained(who) && baits.Contains(who) ? $"{You(by)} {Was(by)} closer to the middle than someone without a chain, so a cone went to {Them(by)}."
            : !Chained(who) && !baits.Contains(who) ? $"{You(by)} {Was(by)} farther from the middle than {You(baits.Where(Chained).DefaultIfEmpty(baits[^1]))}, so {Their(by)} cone went to {Them(baits.Where(Chained).DefaultIfEmpty(baits[^1]))}."
            : $"{You(by)} stood in line with {You(full.Except(by).DefaultIfEmpty(baits.First(b => b != who)))}, so two cones hit the same people.";
        return Blame(ConesAt, by, by.All(r => LeftEarly(r, ConesAt)) ? $"{You(by)} left before the Path of Light cones went off." : what, after, by.Select(ConeMove));
    }

    private Finding? ConeOntoTheFragment(PullHit cone)
    {
        if (FragmentIn(cone) is not { } fragment) return null;
        var living = Living(ConesAt);
        var by = WhoseCones(cone, living, p => living.OrderBy(r => p(r).Length()).Take(4).Any(bait => cone.CoversFrom(p(bait), fragment)));
        if (by.Count == 0) return DeadBy(ConesAt) is { Count: > 0 } dead ? Follows(dead, "That sent a cone into the Fragment of Fate, and it's a wipe if that breaks.") : null;
        return Blame(ConesAt, by, $"{Your(by)} cone hit the Fragment of Fate.",
            "The cones come from the middle and go through whoever baits them. If the Fragment breaks, it's a wipe.",
            by.Select(r => ConeMove(r) with { Why = $"{FragmentIsNorth} {(Chained(r) ? "The cones aren't yours, so stay farther from the middle than the four without a chain." : "In your own corner, the cone goes past it.")} {ConeMove(r).Why}" }));
    }

    private Finding? UnderTheWing(Failure f)
        => Stood(f, by => by.All(r => OnTheWay(r, f.HitTime)) ? $"{You(by)} {Was(by)} still crossing the {WingSide} half when the wing hit." : $"{You(by)} {Was(by)} on the {WingSide} half when the wing hit.",
            WaterMove, $"The {WingSide} wing was the one that glowed, and it hits that whole half.");

    private Finding? Dance(PullHit hit)
    {
        var farthest = hit.ActionId == ActionId.SomberDanceFar;
        var which = farthest ? "first" : "second";
        var tank = strat.SomberTank;
        var living = Living(hit.Time);
        PartyRole Taken(Func<PartyRole, Vector2> p) => farthest ? living.MaxBy(r => Vector2.Distance(p(r), hit.Caster)) : living.MinBy(r => Vector2.Distance(p(r), hit.Caster));
        var by = WhoseFault(hit.Time, living, p => Taken(p) != tank);
        if (by.Count == 0 && !living.Contains(tank)) return Follows([tank], "That left nobody to take Somber Dance.");
        if (by.Count == 0) return DanceTooClose(hit, tank, farthest, which) ?? LandedOnTheWrongPerson(hit, tank, farthest);
        return Blame(hit.Time, by,
            by.Contains(tank) ? $"{You(by)} {Verb(by, "weren't", "wasn't")} the {(farthest ? "farthest from" : "closest to")} Oracle for the {which} Somber Dance."
                : $"{You(by)} {Was(by)} {(farthest ? "farther from" : "closer to")} Oracle than {You(tank)} for the {which} Somber Dance.",
            $"It goes to whoever is {(farthest ? "farthest from" : "closest to")} her, and only a tank lives through it. {WhatItHit(hit, tank)}",
            by.Select(r => DanceMove(r, farthest)));
    }

    private string WhatItHit(PullHit hit, PartyRole tank)
        => FragmentIn(hit) is not null ? "It hit the Fragment of Fate, and it's a wipe if that breaks." : $"It hit {You(hit.Hits.Where(r => r != tank))}.";

    private Finding? LandedOnTheWrongPerson(PullHit second, PartyRole tank, bool farthest)
        => !farthest && Pull.HitsOf(ActionId.SomberDanceFar).LastOrDefault(h => h.Time < second.Time) is { } first && first.Aimed != tank && Dance(first) is Finding.Blame blame
            ? new Finding.Blame(blame.Mistake with { How = $"{blame.Mistake.How} She landed there, and the second one goes off where she landed." }) : null;

    private Finding? DanceTooClose(PullHit hit, PartyRole tank, bool farthest, string which)
    {
        var how = $"It hits everyone within {Yalms(hit.Radius)} of whoever takes it, and only a tank lives through it. {WhatItHit(hit, tank)}";
        var others = hit.Hits.Where(r => r != tank).ToList();
        var fragment = FragmentIn(hit);
        var by = WhoseFault(hit.Time, others.Append(tank), p => others.Any(v => Vector2.Distance(p(v), p(tank)) <= hit.Radius + Edge) || fragment is not null && hit.CoversFrom(p(tank), fragment));
        if (by.Count > 0)
            return Blame(hit.Time, by, by.Contains(tank) ? $"{You(by)} took the {which} Somber Dance too close to {(fragment is not null ? "the Fragment of Fate" : You(others))}." : $"{You(by)} {Was(by)} too close to {You(tank)} for the {which} Somber Dance.", how, by.Select(r => DanceMove(r, farthest)));
        // She lands short of whoever took the first one, and the second one is taken there.
        if (farthest || Off(tank, FarAt) <= 1f) return null;
        return BlameIn("Somber Dance 1", FarAt, [tank], $"{You(tank)} took the first Somber Dance {Ground(At(tank, FarAt))}, so she landed near the {(fragment is not null ? "Fragment of Fate" : "group")}.",
            $"The second one goes off where she landed. {how}", DanceMove(tank, farthest: true));
    }
}
