using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Native.Interfaces;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P2LightRampant.FruP2LightRampantState;

namespace AnoMech.Scenarios.Fru.P2LightRampant;

public interface ILightRampantStrat
{
    // Completes "the northeast tower was yours because ...".
    string WhyTower(PartyRole role);
    bool StacksNorth(PartyRole role);
    // Who stands where as the chains go on.
    string LineupRule { get; }
    // Where the six with chains even out before they go on to the towers; null where they go straight from the lineup.
    Vector3? DiamondSpot(PartyRole role) => null;
    Vector3? TowerSpot(PartyRole role);
    // How one of the two with hammers walks their five puddles, and which of the two goes which way.
    string HammerPath(PartyRole role);
    string WhichHammerPath { get; }
    Vector3? StackSpot(PartyRole role);
    Vector3? OrbSpot(PartyRole role, bool first);
    Vector3? BanishSpot(PartyRole role);
    Vector3? ClockSpot(PartyRole role);
}

// `loop`: the chained six in the order the chains went on, each linked to the next.
public sealed class FruP2LightRampantReview(Pull pull, FruP2LightRampantState state, ILightRampantStrat strat, IReadOnlyList<PartyRole> loop) : FruReview(pull)
{
    private const string MiddleTowerRule = "The four with 2 stacks go in and the four with 3 stay out. It gives one stack, and House of Light at the end gives everyone one more, so with 3 it would lead to your fifth.";
    private const float LineupAt = 8.75f, FirstOrbsAt = 27.15f, SecondOrbsAt = 30.13f, MiddleTowerAt = 33.8f, BanishAt = 37.1f, HouseAt = 45.95f;
    private const float CurseMinLength = 25f, OrbReach = 11f;
    private const float PuddleShows = 0.95f, PuddleArms = 2.45f, PuddleFades = 10.65f;
    private const float RunsThatFarInTwoFrames = 0.2f;
    private const int MiddleTowerNeeds = 4;

    protected override Vector2? Planned(PartyRole role, float time) => time switch
    {
        PowerfulLightAt => Flat(strat.StackSpot(role)),
        FirstOrbsAt => Flat(strat.OrbSpot(role, first: true)),
        SecondOrbsAt => Flat(strat.OrbSpot(role, first: false)),
        BanishAt => Flat(strat.BanishSpot(role)),
        HouseAt => Flat(strat.ClockSpot(role)),
        _ => null,
    };

    private bool Baits(PartyRole role) => state.BaitsHammer(role);
    private Vector2 TowerOf(PartyRole role) => Flat(Tower(state.Index(role)));
    private string TowerDir(PartyRole role) => TrueDir(Flat(Tower(state.Index(role))));
    private IEnumerable<(PartyRole A, PartyRole B)> Chains => loop.Select((role, i) => (role, loop[(i + 1) % loop.Count]));
    private IReadOnlyList<PartyRole> ChainedTo(PartyRole role) => Chains.Where(c => c.A == role || c.B == role).Select(c => c.A == role ? c.B : c.A).ToList();
    private IReadOnlyList<PartyRole> PowerfulLightOn => loop.Count < 2 ? [] : [loop[state.WeightSlot % loop.Count], loop[(state.WeightSlot + 1) % loop.Count]];
    private bool NorthStack(PartyRole role) => strat.StacksNorth(role);
    private int StacksBeforeTheMiddle(PartyRole role) => Pull.Stacks(role, StatusId.Lightsteeped, MiddleTowerAt - 0.1f);
    private bool TakesTheMiddle(PartyRole role) => StacksBeforeTheMiddle(role) == 2;
    private string OrbDirs(bool first) => Join(state.Orbs(first).Select(o => TrueDir(Flat(o))).ToList());

    private IReadOnlyList<PartyRole> PartnersFor(PartyRole role) => Everyone.Where(o => o != role && strat.BanishSpot(o) is { } at && strat.BanishSpot(role) is { } mine && Vector3.Distance(at, mine) < 3f).ToList();

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Name("Light Rampant", "A cast bar on the boss. When it finishes, six people get chained in a loop and the other two get hammer markers."),
        Name("chain", "A tether to two other people. It changes look right before the towers go off, and from then on everyone dies if the two ends get too close."),
        Name("Luminous Hammer", "A marker on two people. It hits each of them five times in a row and leaves a puddle each time, so they keep moving and drop the puddles out of the way.", "hammer"),
        Name("Lightsteeped", "A debuff that counts the light hits you've taken. The fifth one kills everyone."),
        Name("light tower", "A circle on the floor that one person has to stand in when it goes off. Standing in it gives you one stack of Lightsteeped.", "tower"),
        Name("middle tower", "A tower in the middle that needs exactly the four people who have 2 stacks of Lightsteeped."),
        Name("Powerful Light", "A stack for four. It's on two people, one in each group. They get a bright ball of light over their head, and it goes off when their Weight of Light debuff runs out."),
        Name("Weight of Light", "A debuff on the two people with a bright ball of light over their head. When it runs out, their stack goes off."),
        Name("orb", "Balls of light where the six towers were. They come out three at a time and burst in big circles, in the order they came out."),
        Name("Banish III", "A cast bar on the boss. It's either a stack for two or a spread. Balls of light circle over her head: one means stack for two, four means spread.", "Banish"),
        Name("House of Light", "A cast bar on the boss. When it finishes, a cone goes from the middle at every person."),
    ];

    protected override void Describe()
    {
        Fact("Hammers", You(state.HammerBaiters));
        Fact("Your tower", r => Baits(r) ? "none, you have the hammers" : TowerDir(r));
        Fact("Lightsteeped at the start", r => state.InitialStacks(r).ToString());
        Fact("Powerful Light", PowerfulLightOn.Count == 0 ? "nobody" : You(PowerfulLightOn));
        Fact("Orbs", $"{OrbDirs(first: true)} first");
        Fact("Banish", r => state.Pairs ? $"pairs, with {You(PartnersFor(r))}" : "spread");

        Step("Lineup", LineupAt, "Chains link each person without a hammer to the nearest one who isn't linked yet.",
            r => Baits(r) ? $"{You(r)} got the hammers." : $"{You(r)} got chained to {You(ChainedTo(r))}.");
        Step("Hammers", HammerAt(0), "Five hits on the two people with hammers. Each one leaves a puddle.",
            r => Baits(r) ? $"{You(r)} dropped the first puddle {Ground(At(r, HammerAt(0)))}." : $"{You(r)} {Was(r)} {Ground(At(r, HammerAt(0)))}.");
        Step("Towers", TowerAt, "Six towers, one person each. Everyone without a hammer has one.", TowerResult);
        Step("Powerful Light", PowerfulLightAt, "Two stacks for four, north and south.", StackResult);
        Step("Orbs 1", FirstOrbsAt, $"The {OrbDirs(first: true)} orbs burst, a big circle around each.", r => OrbResult(r, first: true, FirstOrbsAt));
        Step("Orbs 2", SecondOrbsAt, $"The {OrbDirs(first: false)} orbs burst.", r => OrbResult(r, first: false, SecondOrbsAt));
        Step("Middle tower", MiddleTowerAt, "It needs the four people who have 2 stacks of Lightsteeped.",
            r => $"{You(r)} had {StacksBeforeTheMiddle(r)} stacks and {(MiddleTower?.Hits.Contains(r) == true ? "went in" : "stayed out")}.");
        Step("Banish", BanishAt, state.Pairs ? "Pairs: one of each two people is hit, and it needs both of them." : "Spread: a circle on everyone.", BanishResult);
        Step("House of Light", HouseAt, "A cone at everyone, from the middle.", r => ConesThatHit(r) switch
        {
            0 => $"No cone hit {You(r)}.",
            1 => $"Only {Their(r)} own cone hit {Them(r)}.",
            var n => $"{Count(n)} cones hit {You(r)}.",
        });

        DrawChains();
        DrawTowersAndOrbs();
        DrawPuddles();
        DrawLightsteeped();
        foreach (var role in PowerfulLightOn) Tag(LineupAt, PowerfulLightAt, role, Yellow, "stack");
        foreach (var role in Everyone) Circle(TowerAt, PowerfulLightAt + 0.5f, role, 1.3f, NorthStack(role) ? Blue : Fire);
    }

    private PullHit? MiddleTower => Pull.HitsOf(ActionId.BrightHunger).FirstOrDefault(h => h.Time > PowerfulLightAt);
    private int ConesThatHit(PartyRole role) => Pull.HitsOf(ActionId.HouseOfLight).Count(h => h.Hits.Contains(role));
    private Vector2 NearestOrb(Vector2 at, bool first) => state.Orbs(first).Select(Flat).MinBy(o => Vector2.Distance(o, at));

    private string OrbResult(PartyRole role, bool first, float time)
        => NearestOrb(At(role, time), first) is var orb && Vector2.Distance(orb, At(role, time)) <= OrbReach ? $"{You(role)} {Was(role)} in the {TrueDir(orb)} one's burst." : $"{You(role)} {Was(role)} clear of them, {Ground(At(role, time))}.";

    private string TowerResult(PartyRole role)
        => Pull.HitsOf(ActionId.BrightHunger).FirstOrDefault(h => h.Time < PowerfulLightAt && h.Hits.Contains(role)) is { } soak ? $"{You(role)} took the {TrueDir(soak.Centre)} tower."
            : Baits(role) ? $"{You(role)} {Was(role)} still dropping puddles." : $"{You(role)} {Was(role)} in no tower.";

    private string StackResult(PartyRole role)
    {
        var stacks = Pull.HitsOf(ActionId.PowerfulLight).Where(h => h.Hits.Contains(role)).ToList();
        return stacks.Count switch
        {
            0 => $"{You(role)} {Verb(role, "weren't", "wasn't")} in a stack.",
            1 => $"{You(role)} {Was(role)} in the {(stacks[0].Centre.Y < 0f ? "north" : "south")} stack.",
            _ => $"{You(role)} {Was(role)} in both stacks.",
        };
    }

    private string BanishResult(PartyRole role)
    {
        var hits = Pull.HitsOf(ActionId.BanishPairs, ActionId.BanishSpread).Where(h => h.Hits.Contains(role)).ToList();
        if (hits.Count == 0) return $"It didn't hit {You(role)}.";
        if (hits.Count > 1) return $"{You(role)} {Was(role)} hit {(hits.Count == 2 ? "twice" : $"{Count(hits.Count)} times")}.";
        var with = hits[0].Hits.Where(r => r != role).ToList();
        return with.Count == 0 ? $"{You(role)} took it alone." : $"{You(role)} took it with {You(with)}.";
    }

    // -- The map --

    private void DrawChains()
    {
        var broke = Pull.HitsOf(ActionId.RefulgentFate).Select(h => (float?)h.Time).FirstOrDefault() ?? CursesEndAt;
        foreach (var (a, b) in Chains)
        {
            Line(LineupAt, MathF.Min(CursesAt, broke), a, b, Light);
            if (broke > CursesAt) Line(CursesAt, broke + 0.3f, a, b, Light, CurseMinLength);
        }
    }

    private void DrawTowersAndOrbs()
    {
        for (var i = 0; i < 6; i++) Circle(11f, TowerAt, Flat(Tower(i)), TowerRadius, Yellow, ShortName(state.Slot(i)));
        Circle(25.7f, MiddleTowerAt, Vector2.Zero, TowerRadius, Yellow, "4");
        foreach (var (first, from, at) in new[] { (true, 22.4f, FirstOrbsAt), (false, FirstOrbsAt, SecondOrbsAt) })
            foreach (var orb in state.Orbs(first)) Circle(from, at, Flat(orb), OrbReach, Orange, first ? "1" : "2");
    }

    private IReadOnlyList<HolyPuddle> Puddles => HolyPuddles(Pull.HitsOf(ActionId.LuminousHammer), PuddleShows, PuddleArms, PuddleFades, RunsThatFarInTwoFrames);

    private void DrawPuddles()
    {
        foreach (var puddle in Puddles) Circle(puddle.Shows, puddle.Fades, puddle.At, HolyPuddle.Radius, Light);
    }

    protected override uint? HitColor(PullHit hit) => hit.ActionId switch
    {
        ActionId.PowerfulLight or ActionId.BrightHunger => Yellow,
        ActionId.LuminousHammer or ActionId.BanishPairs or ActionId.BanishSpread => Light,
        ActionId.LightRampant or ActionId.RefulgentFate or ActionId.InescapableIllumination or ActionId.Lightsteep => null,
        _ => Orange,
    };

    // -- What went wrong --

    protected override Finding? Explain(Failure f)
    {
        if (f.StatusId == StatusId.Bleeding) return Bled(f, Puddles, "Luminous Hammer", PuddleFix, HammerMove);
        if (f.Is(0)) return Wall(f);
        if (f.Hits.Count == 0) return null;
        if (f.Is(ActionId.LuminousHammer)) return TwoOnOne(f, "Luminous Hammer", r => HammerMove(r, f.HitTime));
        if (f.Is(ActionId.InescapableIllumination)) return TowerNobodyTook() ?? MiddleTowerShort();
        if (f.Is(ActionId.BrightHunger)) return MiddleTowerShort();
        if (f.Is(ActionId.RefulgentFate)) return ChainTooShort(f);
        if (f.Is(ActionId.Lightsteep)) return StackThatWasntTheirs(f);
        if (f.Is(ActionId.PowerfulLight)) return SharedHit(f, 4, "Powerful Light", r => StackMove(r, f.HitTime, LeftEarly(r, f.HitTime) ? Slip.LeftEarly : StoodStill(r, f.HitTime) ? Slip.StayedInOne : Slip.NotThere));
        if (f.Is(ActionId.Burst)) return NextToAnOrb(f);
        if (f.Is(ActionId.BanishPairs)) return WithoutTheirPartner(f) ?? SharedHit(f, 2, "Banish", BanishMove);
        if (f.Is(ActionId.BanishSpread)) return TwoOnOne(f, "Banish", BanishMove);
        return f.Is(ActionId.HouseOfLight) ? ConesOverlap(f, "House of Light", HouseMove) : null;
    }

    // -- What to do instead: one movement each, from where it starts to where it ends --

    private string Side(PartyRole role) => NorthStack(role) ? "north" : "south";
    private string WhyTower(PartyRole role) => Baits(role) ? "The two with hammers take no tower. The other six take one each." : $"The {TowerDir(role)} tower was yours because {strat.WhyTower(role)}.";

    // "MT north, OT and R2 northeast"
    private string Places(float time) => string.Join(", ", Everyone.GroupBy(r => TrueDir(SpotOf(r, time))).Select(g => $"{string.Join(" and ", g.Select(ShortName))} {g.Key}"));

    private Fix LineupMove(PartyRole role) => Do(role, LineupAt,
        $"When she starts casting Light Rampant, stand in your place around her, {Ground(SpotOf(role, LineupAt))}. {You(Beside(role, r => SpotOf(r, LineupAt)))} are on either side of you. Don't move until the chains appear: each one goes to the nearest person who isn't chained yet, so the order around her is what counts.", strat.LineupRule);

    private Fix TowerMove(PartyRole role)
    {
        var tower = TowerOf(role);
        var toIt = $"{(Toward(tower) is var place && place.StartsWith("between") ? $"the {TrueDir(tower)} one, {place}" : $"the {TrueDir(tower)} one, by {WaymarkBy(tower)}")}";
        var diamond = DiamondOf(role);
        var route = Turn(diamond ?? SpotOf(role, LineupAt), tower) > MathF.PI / 4f ? ", crossing the others on the way" : "";
        var start = diamond is { } mine
            ? $"When the chains appear, the six of you with one make a small diamond around the middle, three north and three south. Your place in it was {(Toward(mine).StartsWith("between") ? $"{TrueDir(mine)}, " : "")}{Ground(mine)}. {You(Beside(role, r => DiamondOf(r)))} are on either side of you. Once all six are in place, go to your tower: {toIt}{route}."
            : $"As soon as the six towers appear, go straight to {toIt}{route}.";
        var stand = strat.TowerSpot(role) is { } spot && Flat(spot).Length() > tower.Length() + 1f ? "Stand on its outer edge, by the wall," : "Stand in the middle of it or a little closer to the wall";
        return Do(role, TowerAt,
            $"You had a chain, so you had a tower too. {start} {stand} until it goes off. The people you're chained to are across the arena, so every step toward the middle makes your chain shorter.", WhyTower(role));
    }

    private Vector2? DiamondOf(PartyRole role) => strat.DiamondSpot(role) is { } spot ? Flat(spot) : null;
    private static float Turn(Vector2 from, Vector2 to) => MathF.Acos(Math.Clamp(Vector2.Dot(Vector2.Normalize(from), Vector2.Normalize(to)), -1f, 1f));

    private Fix HammerMove(PartyRole role, float time)
    {
        if (!Baits(role)) return time < TowerAt ? TowerMove(role) : StackMove(role, time);
        var drop = Enumerable.Range(0, HammerWaves).MinBy(w => MathF.Abs(HammerAt(w) - time));
        return Do(role, time, $"You had the hammers, five hits in a row. {strat.HammerPath(role)} The {Nth(drop)} one goes {Ground(SpotOf(role, HammerAt(drop)))}.",
            $"A puddle only shows up a moment after its hit, right where you were, so if you stop to look for it you're standing in it. {strat.WhichHammerPath}");
    }

    private enum Slip { NotThere, LeftEarly, CutAcross, WrongWay, PastTheStack, IntoAPuddle, StayedInOne, InBothStacks }

    private Fix StackMove(PartyRole role, float time, Slip slip = Slip.NotThere)
    {
        NoteKind(role, slip);
        var (group, place) = (You(StackGroup(role)), Ground(SpotOf(role, PowerfulLightAt)));
        var signal = Baits(role) ? "your fifth hammer hit lands" : "your tower goes off";
        var run = $"As soon as {signal}, run along the wall to the {Side(role)} stack, {place}. Stay there with {group} until Powerful Light goes off.";
        return Do(role, PowerfulLightAt, slip switch
            {
                Slip.LeftEarly => $"You were in the right stack, so just stay in it until Powerful Light goes off: the {Side(role)} one, {place}, with {group}. It goes off when the Weight of Light timer on the two people with a ball of light over their head runs out.",
                Slip.CutAcross => $"Keep to the wall on the way to your stack, and never cut through the middle. {run}",
                Slip.WrongWay => $"Go the other way around the wall: {(Turned(TowerSpotOf(role), SpotOf(role, PowerfulLightAt)) > 0f ? "clockwise from your tower, not counterclockwise" : "counterclockwise from your tower, not clockwise")}. {run}",
                Slip.PastTheStack => $"Stop at your own stack, and don't run on to the other one. {run}",
                Slip.StayedInOne => $"Don't stand still where a hammer hits, because its puddle comes up right there. {run}",
                Slip.IntoAPuddle => $"Go around the hammer puddles on the way to your stack. They stay on the floor until after the orbs. {run}",
                Slip.InBothStacks => $"Stand in one stack only. Yours was the {Side(role)} one, {place}, with {group}. Run there along the wall as soon as {signal}, and stay until Powerful Light goes off.",
                _ => $"{run} Go around the hammer puddles on the way{(Baits(role) ? "" : ", and never cut through the middle")}.",
            },
            $"{(Baits(role) ? "You have no chain and no tower, so you go to the stack closest to your last puddle." : "Your two chains stay on after the towers, and until the stacks are over, one that gets too short kills everyone. Both people you're chained to go to the other stack, so " + (slip is Slip.WrongWay or Slip.PastTheStack ? "your chains only stay long on your own stack's side. Run the other way, or too far, and you meet one of them." : "along the wall your chains stay long, and through the middle they don't."))} "
            + $"Then comes Powerful Light, which is two stacks of four. It's on two people, one in each group: they have a ball of light over their head, and it goes off when their Weight of Light timer runs out. {(NorthStack(role) ? "The north, northwest and northeast towers stack north" : "The south, southwest and southeast towers stack south")}, together with whoever drops their last puddle there.")
            with { Pictures = [.. StackPictures(role, time, slip)] };
    }

    private IReadOnlyList<PartyRole> StackGroup(PartyRole role) => Everyone.Where(o => o != role && NorthStack(o) == NorthStack(role)).ToList();

    private Fix OrbMove(PartyRole role, bool first)
    {
        var (early, late) = (TrueDir(NearestOrb(SpotOf(role, SecondOrbsAt), first: true)), TrueDir(NearestOrb(SpotOf(role, FirstOrbsAt), first: false)));
        return Do(role, first ? FirstOrbsAt : SecondOrbsAt,
            $"Your group had two orbs near it, {early} and {late}, and the {late} one came out second. So when Powerful Light goes off, wait right next to the {late} one. When the first three orbs burst, step over to where the {early} one was and a little toward the middle, and wait there until the other three burst.",
            "The orbs burst in the order they came out, so watch which three come out first. Their circles are big: halfway between the two you're in both.");
    }

    private Fix MiddleTowerMove(PartyRole role)
    {
        var stacks = StacksBeforeTheMiddle(role);
        return Do(role, MiddleTowerAt, stacks == 2
            ? "Look at your Lightsteeped stacks while you wait for the orbs. You had 2, so you're one of the four for the middle tower. When the second set of orbs bursts, go straight into it from where you are, and stay until it goes off."
            : $"Look at your Lightsteeped stacks while you wait for the orbs. You had {stacks}, so the middle tower wasn't for you. When the second set of orbs bursts, wait outside it, {Toward(SpotOf(role, MiddleTowerAt))}, until it goes off.", MiddleTowerRule);
    }

    private Fix BanishMove(PartyRole role) => Do(role, BanishAt, "While she casts Banish III, count the balls of light circling over her head. " + (state.Pairs
            ? $"There was one, which means a stack for two. {GoesToBanish(role)} to {You(PartnersFor(role))} and stack, {Ground(SpotOf(role, BanishAt))}."
            : $"There were four, which means spread. {GoesToBanish(role)} to your own direction, {Ground(SpotOf(role, BanishAt))}, with nobody near you."),
        $"The cast bar says the same thing both times, so only the balls tell you. {(state.Pairs ? "The pairs" : "The directions")} are {Places(BanishAt)}.");

    private string GoesToBanish(PartyRole role) => TakesTheMiddle(role) ? "When the middle tower goes off, go straight" : "You stay out of the middle tower, so once you've counted them, go around it";

    private Fix HouseMove(PartyRole role) => Do(role, HouseAt,
        $"When Banish goes off, go to your own direction, {Ground(SpotOf(role, HouseAt))}. Stay there alone until House of Light's cast bar finishes.",
        $"There's a cone from the middle at every person, so two people in the same direction hit each other however far apart they are. The directions are {Places(HouseAt)}.");

    private Vector2 TowerSpotOf(PartyRole role) => Flat(strat.TowerSpot(role)) ?? TowerOf(role);

    // On the way from the tower with a chain that got too short: farther in than around, or around on the wrong side.
    private Slip Strayed(PartyRole role, float time)
    {
        var (tower, at) = (TowerSpotOf(role), At(role, time));
        var around = Turned(tower, at);
        return tower.Length() - at.Length() > MathF.Abs(around) * at.Length() ? Slip.CutAcross : around * Turned(tower, SpotOf(role, PowerfulLightAt)) < 0f ? Slip.WrongWay : Slip.PastTheStack;
    }

    private bool StoodStill(PartyRole role, float time) => Puddles.Any(p => p.Covers(At(role, time), time) && StayedIn(p, role, time));

    private Fix PuddleFix(PartyRole role, float time)
    {
        if (Baits(role) && time < TowerAt + 3.5f) return HammerMove(role, time);
        if (time >= TowerAt && time < PowerfulLightAt)
            return StackMove(role, time, StoodStill(role, time) ? Slip.StayedInOne : Slip.IntoAPuddle) with { Where = SpotOf(role, time) };
        var next = time < TowerAt ? TowerMove(role) : time < FirstOrbsAt ? OrbMove(role, first: true) : time < SecondOrbsAt ? OrbMove(role, first: false) : BanishMove(role);
        return next with { Instead = $"Go around the hammer puddles. They stay on the floor until after the orbs. {next.Instead}", Where = SpotOf(role, time) };
    }

    // -- The pictures --

    private IEnumerable<Picture> StackPictures(PartyRole role, float time, Slip slip)
    {
        var you = slip switch { Slip.CutAcross => "You cut through at the X.", Slip.StayedInOne => "You stayed at the X.", _ => "You were at the X." };
        var onTheWay = slip is Slip.CutAcross or Slip.WrongWay or Slip.PastTheStack or Slip.IntoAPuddle or Slip.StayedInOne;
        var (from, stack, x) = (Baits(role) ? SpotOf(role, HammerAt(HammerWaves - 1)) : TowerSpotOf(role), SpotOf(role, PowerfulLightAt), BigX(At(role, time)));
        var leaves = Baits(role) ? HammerAt(HammerWaves - 1) : TowerAt;
        yield return WholeFloor(Baits(role) ? "Your fifth hammer hit" : "Your tower goes off", Baits(role) ? "That was your last one." : "Your chains stay on.", from, ChainsTo(role, TowerOf), PuddlesAt(leaves));
        yield return WholeFloor("Run along the wall", onTheWay ? you : $"To the {Side(role)} stack.", stack, PuddlesAt(slip is Slip.IntoAPuddle or Slip.StayedInOne ? time : leaves + 1.5f), WalkAround(from, stack), onTheWay ? [x] : []);
        yield return WholeFloor("Powerful Light", onTheWay ? "Four people in each stack." : you, stack, ChainsTo(role, r => SpotOf(r, PowerfulLightAt)),
            [new MapMark(MarkKind.Circle, 0f, 0f, stack, Yellow) { Size = 4f }, new MapMark(MarkKind.Circle, 0f, 0f, -stack, Yellow) { Size = 4f }], onTheWay ? [] : [x]);
    }

    private IEnumerable<MapMark> ChainsTo(PartyRole role, Func<PartyRole, Vector2> at)
        => Baits(role) ? [] : ChainedTo(role).SelectMany(o => (MapMark[])[new(MarkKind.Line, 0f, 0f, at(role), Light) { To = at(o) }, new(MarkKind.Circle, 0f, 0f, at(o), White) { Size = 0.9f, Label = ShortName(o) }]);

    private IEnumerable<MapMark> PuddlesAt(float time) => Puddles.Where(p => p.Shows <= time && time <= p.Fades).Select(p => Shown(p, Light));

    // -- Which mistake it was --

    private Finding? TowerNobodyTook()
    {
        if (Pull.HitsOf(ActionId.BrightHunger).FirstOrDefault(h => h.Time < PowerfulLightAt && h.Hits.Count == 0) is not { } tower) return null;
        var living = Living(tower.Time);
        var by = WhoseFault(tower.Time, living, p => living.All(r => Vector2.Distance(p(r), tower.Centre) > TowerRadius - Edge));
        var where = TrueDir(tower.Centre);
        if (by.Count == 0) return DeadBy(TowerAt) is { Count: > 0 } dead ? Follows(dead, $"That left nobody for the {where} tower.") : null;
        var other = Pull.HitsOf(ActionId.BrightHunger).FirstOrDefault(h => h.Time < PowerfulLightAt && by.All(h.Hits.Contains));
        return Blame(TowerAt, by, other is not null ? $"{You(by)} stood in the {TrueDir(other.Centre)} tower, and {Their(by)}s was the {where} one."
                : Paced(by, TowerAt, $"{You(by)} left the {where} tower before it went off.", $"{You(by)} {Was(by)} still on {Their(by)} way to the {where} tower when it went off.",
                    $"The {where} tower was {Their(by)}s and nobody was in it.", $"The {where} tower was {Their(by)}s and nobody was in it."),
            "An empty tower kills everyone.", by.Select(TowerMove));
    }

    private Finding? MiddleTowerShort()
    {
        if (MiddleTower is not { } tower || tower.Hits.Count >= MiddleTowerNeeds) return null;
        var living = Living(MiddleTowerAt);
        var by = WhoseFault(tower.Time, living, p => living.Count(r => p(r).Length() <= TowerRadius - Edge) < MiddleTowerNeeds);
        if (by.Count == 0 && DeadBy(MiddleTowerAt) is { Count: > 0 } dead) return Follows(dead, "That left too few people for the middle tower, which needs 4.");
        if (by.Count == 0 && Everyone.Where(TookATowerWithTheHammers).ToList() is { Count: > 0 } extra)
            return Blame(TowerAt, extra, $"{You(extra)} had the hammers and took a tower as well.",
                $"That's a stack of Lightsteeped more than planned, so only {Count(tower.Hits.Count)} people had the 2 that send them into the middle tower, which needs 4.", extra.Select(r => HammerMove(r, TowerAt)));
        // God mode: everyone lived through a mistake that left somebody a stack off.
        if (by.Count == 0) return Pull.Deaths.FirstOrDefault(d => d.Time < MiddleTowerAt) is { } early
            ? Follows([early.Role], $"After that only {Count(tower.Hits.Count)} people had the 2 stacks that send them into the middle tower, which needs 4.") : null;
        return Blame(tower.Time, by, Paced(by, tower.Time, $"{You(by)} left the middle tower before it went off.", $"{You(by)} {Was(by)} still on {Their(by)} way to the middle tower when it went off.",
                $"{You(by)} had 2 stacks of Lightsteeped and stayed out of the middle tower.", $"{You(by)} had 2 stacks of Lightsteeped and {Verb(by, "weren't", "wasn't")} in the middle tower when it went off."),
            $"It needs 4 people and got {tower.Hits.Count}.", by.Select(MiddleTowerMove));
    }

    private Finding? ChainTooShort(Failure f)
    {
        var dead = loop.Where(r => Pull.Dead(r, f.HitTime + 0.05f)).ToList();
        if (dead.Count > 0) return Follows(dead, "That broke the chains, which kills everyone.");
        if (WrongLineup() is { } lineup) return lineup;
        var by = WhoseFault(f.HitTime, loop, p => Chains.Any(c => Vector2.Distance(p(c.A), p(c.B)) < CurseMinLength + 0.05f));
        if (by.Count == 0) return null;
        var atTheTower = f.HitTime < TowerAt + 0.2f;
        var how = Strayed(by[0], f.HitTime);
        var other = ChainedTo(by[0]).MinBy(o => Apart(by[0], o, f.HitTime));
        var around = !atTheTower && how != Slip.CutAcross && !by.Contains(other);
        return Blame(f.HitTime, by, atTheTower ? LetTheChainShrink(by, Chains, f.HitTime) : how switch
            {
                Slip.WrongWay => $"{You(by)} ran the wrong way along the wall after {Their(by)} tower.",
                Slip.PastTheStack => $"{You(by)} ran past {Their(by)} stack along the wall.",
                _ => $"{You(by)} cut through the middle on the way to {Their(by)} stack.",
            },
            $"{You(by)} {Was(by)} {Ground(At(by[0], f.HitTime))}{(around ? $", and that's too close to {You(other)}, at the other end of {Their(by)} chain" : "")}. Once the chains change look, one shorter than {CurseMinLength:0} yalms kills everyone, and it stays that way until after Powerful Light.",
            by.Select(r => atTheTower ? TowerMove(r) : StackMove(r, f.HitTime, Strayed(r, f.HitTime))));
    }

    // Each chain goes to the nearest person not yet in the loop, so it's decided by who stood where.
    private List<PartyRole> LoopFrom(Func<PartyRole, Vector2> at)
    {
        var left = Living(LineupAt).Where(r => !Baits(r)).ToList();
        var made = new List<PartyRole>();
        var from = at(state.ChainStartsBeside);
        while (left.Count > 0)
        {
            var nearest = left.MinBy(r => Vector2.Distance(at(r), from));
            made.Add(nearest);
            left.Remove(nearest);
            from = at(nearest);
        }
        return made;
    }

    private static HashSet<(PartyRole, PartyRole)> Links(IReadOnlyList<PartyRole> made)
        => made.Select((r, i) => (r, Next: made[(i + 1) % made.Count])).Select(l => l.r < l.Next ? (l.r, l.Next) : (l.Next, l.r)).ToHashSet();

    private Finding? WrongLineup()
    {
        var meant = Links(LoopFrom(r => SpotOf(r, LineupAt)));
        var by = WhoseFault(LineupAt, Everyone, p => !Links(LoopFrom(p)).SetEquals(meant));
        if (by.Count == 0) return null;
        var who = by[0];
        var got = Baits(who) ? [] : ChainedTo(who).Where(o => !meant.Contains(who < o ? (who, o) : (o, who))).ToList();
        return Blame(LineupAt, by, $"{You(by)} lined up in the wrong place for the chains.",
            $"{(got.Count > 0 ? $"That chained {You(who)} to {You(got)}." : "That changed who got chained to whom.")} The towers only work with the planned order, so a chain ended up too short and killed everyone.", by.Select(LineupMove));
    }

    // The two next to `role` going around the middle, among those who have a place there.
    private IReadOnlyList<PartyRole> Beside(PartyRole role, Func<PartyRole, Vector2?> at)
    {
        static float Bearing(Vector2 at) => MathF.Atan2(at.X, -at.Y);
        var around = Everyone.Where(r => at(r) is not null).OrderBy(r => Bearing(at(r)!.Value)).ToList();
        var mine = around.IndexOf(role);
        return [around[(mine + around.Count - 1) % around.Count], around[(mine + 1) % around.Count]];
    }

    private bool TookATowerWithTheHammers(PartyRole role) => Baits(role) && Pull.HitsOf(ActionId.BrightHunger).Any(h => h.Time < PowerfulLightAt && h.Hits.Contains(role));

    private Finding? StackThatWasntTheirs(Failure f)
    {
        var full = WithFiveStacks(f.HitTime);
        foreach (var role in full)
        {
            if (TookATowerWithTheHammers(role))
                return Blame(TowerAt, [role], $"{You(role)} had the hammers and took a tower as well.", StacksOf(role), HammerMove(role, TowerAt));
            if (Pull.HitsOf(ActionId.PowerfulLight).Count(h => h.Hits.Contains(role)) > 1)
                return Blame(PowerfulLightAt, [role], $"{You(role)} stood in both Powerful Light stacks.", StacksOf(role), StackMove(role, PowerfulLightAt, Slip.InBothStacks));
            if (MiddleTower?.Hits.Contains(role) == true && StacksBeforeTheMiddle(role) > 2)
                return Blame(MiddleTowerAt, [role], $"{You(role)} had {StacksBeforeTheMiddle(role)} stacks of Lightsteeped and went into the middle tower.", StacksOf(role), MiddleTowerMove(role));
        }
        return full.Count == 0 ? null : Blame(f.HitTime, [], $"{You(full)} got a fifth stack of Lightsteeped.", StacksOf(full[0]), full.Select(r => Do(r, f.HitTime,
            $"Count your stacks as you go. You {(Baits(r) ? "had the hammers, so you take no tower" : "had a chain, so you take one tower")}. After that it's one Powerful Light stack, the middle tower only if you have 2 stacks when the second set of orbs bursts, and House of Light.", "Done that way, everyone ends on four.")));
    }

    private string StacksOf(PartyRole role)
    {
        var from = new List<string>();
        if (state.InitialStacks(role) is > 0 and var start) from.Add($"{start} at the start");
        foreach (var hit in Pull.HitsOf(ActionId.BrightHunger, ActionId.PowerfulLight, ActionId.HouseOfLight).Where(h => h.Hits.Contains(role)))
            from.Add(hit.ActionId switch { ActionId.PowerfulLight => "1 from Powerful Light", ActionId.HouseOfLight => "1 from House of Light", _ => hit.Time < PowerfulLightAt ? "1 from a tower" : "1 from the middle tower" });
        return $"{Your(role)} stacks: {Join(from)}. {FifthStackKills}";
    }

    private Finding? NextToAnOrb(Failure f)
    {
        var first = f.HitTime < (FirstOrbsAt + SecondOrbsAt) / 2f;
        var orb = TrueDir(f.Hit.Centre);
        return Stood(f, by => first
                ? Paced(by, FirstOrbsAt, $"{You(by)} stepped over to the {orb} orb before it had burst.", $"{You(by)} {Was(by)} still too close to the {orb} orb when it burst.",
                    $"{You(by)} waited next to the {orb} orb, which burst first.", $"{You(by)} {Was(by)} too close to the {orb} orb when it burst.")
                : Paced(by, SecondOrbsAt, $"{You(by)} went back toward the {orb} orb before it had burst.", $"{You(by)} {Was(by)} still on {Their(by)} way over when the {orb} orb burst.",
                    $"{You(by)} stayed next to the {orb} orb after the first set burst.", $"{You(by)} {Was(by)} too close to the {orb} orb when it burst."),
            r => OrbMove(r, first), $"Each orb hits a big circle, {OrbReach:0} yalms. The {OrbDirs(first: true)} ones burst first.");
    }

    private Finding? WithoutTheirPartner(Failure f)
    {
        if (f.Hit.Aimed is not { } holder || f.Hit.Hits.Count > 1) return null;
        var by = Short(f.Hit, holder, 2).By;
        if (by.Count == 0) return null;
        var with = by.Contains(holder) ? PartnersFor(holder) : [holder];
        return Blame(f.HitTime, by, $"{You(by)} {Verb(by, "weren't", "wasn't")} with {You(with)} for Banish.", $"It was a stack for two. The hit on {You(holder)} needs 2 people and {They(holder)} took it alone.", by.Select(BanishMove));
    }
}
