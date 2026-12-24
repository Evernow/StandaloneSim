using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P3UltimateRelativity.FruP3UltimateRelativityState;

namespace AnoMech.Scenarios.Fru.P3UltimateRelativity;

public interface IRelativityStrat
{
    // The hourglass the strat calls north.
    int NorthClock { get; }
    // "New north is the hourglass ..."
    string WhichIsNorth { get; }
    int HourglassClock(PartyRole role);
    // Completes "southwest is yours because ...".
    string WhyHourglass(PartyRole role);
    Vector3? FireSpot(PartyRole role, int wave);
    Vector3? BaitSpot(PartyRole role, int wave);
}

public sealed class FruP3UltimateRelativityReview(Pull pull, FruP3UltimateRelativityState state, IRelativityStrat strat) : FruReview(pull)
{
    private const float LastShot = 9;
    private static readonly uint[] Reentry = [ActionId.DarkEruption, ActionId.DarkWater];

    protected override string NorthName => "New north";

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Name("new north", $"The direction everyone counts from in this mechanic. It changes every time. {strat.WhichIsNorth}.", "New north"),
        Name("Dark Fire", "A debuff with a timer. When it runs out, it's a big AoE around you, so you take it away from everyone. There's a short, a medium and a long one.", "short fire", "medium fire", "long fire", "fire"),
        Name("Dark Blizzard", "A debuff with a timer. When it runs out, it's a donut around you: people right on top of you are safe. One person has it in place of a fire.", "ice"),
        Name("Unholy Darkness", "A stack in the middle, on one person. It goes off together with each set of fires."),
        Name("Return", "A debuff with a timer. When it runs out, it marks the spot where you're standing. At the end, everyone gets pulled back to their spot.", "rewind"),
        Name("hourglass", "Eight of them, one on every waymark. Each fires a laser at the closest person, then keeps firing as it turns."),
        Name("yellow tether", "Joins an hourglass to the boss. Yellow is sped up, so it fires first."),
        Name("purple tether", "Joins an hourglass to the boss. Purple is slowed down, so it fires last. The ones with no tether fire second."),
        Name("arrow", "Shows over an hourglass right before it fires. It tells you which way its laser will turn."),
        Name("Dark Eruption", "A debuff that goes off after you get pulled back. It's an AoE around you, so nobody else's Return can be close to yours.", "eruption"),
        Name("Dark Water", "A debuff that goes off after you get pulled back. It's a stack.", "water"),
        Name("Shadoweye", "A debuff that goes off after you get pulled back. It's a gaze from you: anyone facing you gets hit.", "eye"),
        Name("Shell Crusher", "A cast bar on the boss. It's one stack for all eight."),
    ];
    protected override float North => (strat.NorthClock + state.North) % 8 * MathF.Tau / 8f;

    private int ClockOf(PartyRole role) => strat.HourglassClock(role);
    private int LaserWave(PartyRole role) => Wave(ClockOf(role));
    private PartyRole Baiter(int clock) => Everyone.First(r => ClockOf(r) == clock);
    private string HourglassDir(int clock) => Dir(state.Hourglass(clock));
    private string Mine(PartyRole role) => Toward(Flat(state.Hourglass(ClockOf(role))));
    private static string Set(int wave) => wave switch { 0 => "first", 1 => "second", _ => "last" };
    private static string FireLength(int wave) => wave switch { 0 => "short", 1 => "medium", _ => "long" };
    private static string Turning(bool clockwise) => clockwise ? "clockwise" : "counterclockwise";
    private float SetReturnAt(PartyRole role) => ReturnAt(state.EarlyReturn(role));

    protected override Vector2? Planned(PartyRole role, float time)
    {
        for (var wave = 0; wave < 3; wave++)
        {
            if (time == FireAt(wave)) return Flat(strat.FireSpot(role, wave));
            if (time == LaserHitAt(wave, 0) || wave < 2 && time == ReturnAt(earlyReturn: wave == 0)) return Flat(strat.BaitSpot(role, wave));
        }
        return null;
    }

    private string FinalDebuff(PartyRole role) => state.Shadoweye(role) ? "Shadoweye" : state.DarkWater(role) ? "Dark Water" : "Dark Eruption";

    protected override void Describe()
    {
        Fact("New north", WaymarkBy(Flat(state.Hourglass(strat.NorthClock))));
        Fact("You had", r => $"{(r == state.IceHolder ? "Dark Blizzard" : $"{FireLength(FireWave(state.Debuff(r)))} fire")}, {FinalDebuff(r)}, {(state.EarlyReturn(r) ? "early" : "late")} Return");
        Fact("Your hourglass", r => $"{Mine(r)}, {Set(LaserWave(r))} lasers, turning {Turning(state.Clockwise(ClockOf(r)))}");

        for (var wave = 0; wave < 3; wave++)
        {
            var w = wave;
            Step($"Fire {w + 1}", FireAt(w), w == 1 ? "Medium fires out. Dark Blizzard and the stack in the middle." : $"{(w == 0 ? "Short" : "Long")} fires out. Everyone else stacks in the middle.", r => FireResult(r, w));
            Step($"Lasers {w + 1}", LaserHitAt(w, 0), w switch
            {
                0 => "First lasers. Short and medium fires set their Return.",
                1 => "Second lasers. Long fires set their Return.",
                _ => "Last lasers.",
            }, r => BaitResult(r, w));
        }
        Step("Rewind", FinalAt, "Everyone is back on their Return: Dark Eruption, Dark Water and Shadoweye.", r => $"{You(r)} {Was(r)} {Ground(At(r, FinalAt))} for {FinalDebuff(r)}.");
        Step("Shell Crusher", 59.2f, "One stack, and it needs all 8.",
            r => Pull.HitsOf(ActionId.ShellCrusher).FirstOrDefault() is { } hit && !hit.Hits.Contains(r) ? $"{You(r)} {Verb(r, "weren't", "wasn't")} in the stack." : $"{You(r)} {Was(r)} in the stack.");

        DrawHourglasses();
        DrawDebuffs();
    }

    private string FireResult(PartyRole role, int wave)
    {
        if (role == state.IceHolder && wave == 1) return $"{You(role)} had Dark Blizzard go off {Ground(At(role, FireAt(wave)))}.";
        if (state.HasFire(role, wave))
        {
            var others = Pull.HitsOf(ActionId.DarkFire).Where(h => h.Aimed == role).SelectMany(h => h.Hits).Where(r => r != role).ToList();
            var where = Ground(At(role, FireAt(wave)));
            return others.Count == 0 ? $"{You(role)} took {Their(role)} fire {where} with nobody else in it." : $"{You(role)} took {Their(role)} fire {where}, and it hit {You(others)} too.";
        }
        var stack = StackAt(wave);
        return stack?.Hits.Contains(role) == true ? $"{You(role)} {Was(role)} in the middle stack." : $"{You(role)} {Verb(role, "weren't", "wasn't")} in the middle stack.";
    }

    private PullHit? StackAt(int wave) => Pull.HitsOf(ActionId.UnholyDarkness).FirstOrDefault(h => MathF.Abs(h.Time - FireAt(wave)) < 0.5f);

    private string BaitResult(PartyRole role, int wave)
    {
        var sets = wave < 2 && MathF.Abs(SetReturnAt(role) - ReturnAt(wave == 0)) < 0.1f ? $" {They(role)} set {Their(role)} Return {Ground(At(role, SetReturnAt(role)))}." : "";
        if (LaserWave(role) != wave) return $"{You(role)} waited {Ground(At(role, LaserHitAt(wave, 0)))}.{sets}";
        return $"{You(role)} baited the {HourglassDir(ClockOf(role))} laser from its {(StoodClockwiseSide(role, wave) ? "right" : "left")}.{sets}";
    }

    // As the middle sees the hourglass.
    private bool StoodClockwiseSide(PartyRole role, int wave) => Side(At(role, LaserHitAt(wave, 0)), ClockOf(role)) > 0f;

    private float Side(Vector2 at, int clock)
    {
        var out_ = Flat(state.Direction(clock));
        return Vector2.Dot(at - Flat(state.Hourglass(clock)), new Vector2(-out_.Y, out_.X));
    }

    private void DrawHourglasses()
    {
        uint[] waveColors = [Yellow, White, 0xB57AE0];
        for (var clock = 0; clock < 8; clock++)
        {
            var wave = Wave(clock);
            var at = Flat(state.Hourglass(clock));
            Circle(AssignAt + 0.1f, LaserHitAt(wave, LaserShots - 1) + 0.6f, at, 1.1f, waveColors[wave], (wave + 1).ToString());
            Draw(new MapMark(MarkKind.Turn, FireAt(wave), LaserHitAt(wave, LaserShots - 1), at, waveColors[wave])
                { Size = 2.1f, Angle = MathF.Atan2(at.X, at.Y), Width = state.Clockwise(clock) ? 1.6f : -1.6f });
        }
    }

    private void DrawDebuffs()
    {
        for (var wave = 0; wave < 3; wave++)
        {
            foreach (var role in Everyone.Where(r => state.HasFire(r, wave))) Tag(FireAt(wave) - 5f, FireAt(wave), role, Fire, "fire");
            Tag(FireAt(wave) - 5f, FireAt(wave), state.Darkness(wave), Yellow, "stack");
        }
        Tag(FireAt(1) - 5f, FireAt(1), state.IceHolder, Blue, "ice");
        Ring(FireAt(1) - 3f, FireAt(1), state.IceHolder, 3f, 12f, Blue);
        foreach (var role in Everyone.Where(r => Pull.Seats[(int)r] is not null && Alive(r, SetReturnAt(r))))
            Draw(new MapMark(MarkKind.Diamond, SetReturnAt(role), FinalAt + 0.6f, At(role, SetReturnAt(role)), state.Shadoweye(role) ? Grey : state.DarkWater(role) ? Blue : Purple)
                { Label = ShortName(role) });
        foreach (var role in Everyone)
            Tag(StunAt - 5f, FinalAt, role, state.Shadoweye(role) ? Grey : state.DarkWater(role) ? Blue : Purple, state.Shadoweye(role) ? "eye" : state.DarkWater(role) ? "water" : "eruption");
    }

    protected override uint? HitColor(PullHit hit) => hit.ActionId switch
    {
        ActionId.UltimateRelativity or ActionId.Shadoweye => null,
        ActionId.UnholyDarkness or ActionId.ShellCrusher => Yellow,
        ActionId.DarkFire => Fire,
        ActionId.DarkBlizzard or ActionId.DarkWater => Blue,
        ActionId.DarkEruption => Purple,
        _ => Orange,
    };

    // -- What went wrong --

    protected override Finding? Explain(Failure f)
    {
        if (f.Is(0)) return Wall(f);
        if (f.Hits.Count == 0) return null;
        if (f.Is(ActionId.DarkFire)) return TwoFires(f) ?? OthersFire(f) ?? WeakFromBefore(f);
        if (f.Is(ActionId.DarkBlizzard)) return InTheIce(f);
        if (f.Is(ActionId.UnholyDarkness)) return FireOnTheStack(f) ?? ShortStack(f);
        if (f.Is(ActionId.SinboundMeltdownFirst)) return TwoLasers(f) ?? LaserOnTheWrongPerson(f);
        if (f.Is(ActionId.SinboundMeltdownRest)) return WrongSide(f) ?? WalkedIntoTheSweep(f) ?? NobodyBaited(f);
        if (f.Is(Reentry)) return ReturnsTooClose(f) ?? ReturnOutOfTheWater(f) ?? MovedAfterTheRewind(f);
        if (f.Is(ActionId.Shadoweye)) return LookedAtTheEye(f);
        if (f.Is(ActionId.ShellCrusher)) return ShellCrusherShort(f);
        return null;
    }

    // -- What to do instead: one movement each, from where it starts to where it ends --

    private string WhyMine(PartyRole role)
        => $"{strat.WhichIsNorth}. That was {WaymarkBy(Flat(state.Hourglass(strat.NorthClock)))} this time, and the directions here count from it. {HourglassDir(ClockOf(role))} was yours because {strat.WhyHourglass(role)}.";

    private string YourDebuff(PartyRole role) => role == state.IceHolder ? "Dark Blizzard" : $"{FireLength(FireWave(state.Debuff(role)))} fire";

    private string BackToTheMiddle(PartyRole role, int laserWave)
        => $"When the {Set(laserWave)} lasers go off, {(LaserWave(role) == laserWave ? "leave your hourglass right away, the opposite way from its arrow, and go to the middle" : "go back to the middle")}";

    private Fix FireMove(PartyRole role, int wave)
    {
        if (state.HasFire(role, wave))
            return Do(role, FireAt(wave), $"You had {YourDebuff(role)}, and that goes off {(wave == 0 ? "first" : wave == 1 ? "second" : "last")}. {(wave == 0 ? "As soon as you know which hourglass is yours, go" : wave == 1 ? "When your Return goes down and the first lasers go off, go" : "When the second lasers go off, go")} straight out past {(wave == 0 ? "it" : "your hourglass")}, {Mine(role)}, and stop about halfway between it and the wall. Everyone else stacks in the middle, and standing at the hourglass isn't far enough from them. Wait there until your fire goes off.", WhyMine(role));
        var spot = SpotOf(role, FireAt(wave));
        var later = role == state.IceHolder ? wave == 1 ? ", and that goes off together with the medium fires, so stand right in the middle of the group: everyone on top of you is safe" : ", and that isn't one of these fires"
            : FireWave(state.Debuff(role)) < wave ? ", and that had already gone off" : ", and that goes off later";
        return Do(role, FireAt(wave), $"You had {YourDebuff(role)}{later}. {(spot.Length() > 5.5f ? $"Wait {Ground(spot)}" : wave == 0 ? "Stand in the middle with everyone else who has no short fire" : BackToTheMiddle(role, wave - 1))}, and stay there until the {Set(wave)} fires go off.",
            $"Whoever's fire goes off takes it out past their own hourglass. Everyone else stacks in the middle, because Unholy Darkness goes off at the same moment and needs five people.");
    }

    private Fix LaserMove(PartyRole role)
    {
        var (wave, clockwise) = (LaserWave(role), state.Clockwise(ClockOf(role)));
        return Do(role, LaserHitAt(wave, 0), $"You had {YourDebuff(role)}, so the {Set(wave)} lasers were yours. When the {Set(wave)} fires go off, go to your own hourglass, {Mine(role)}, and look at the arrow over it. It turned {Turning(clockwise)}, so stand right beside the hourglass, on its {(clockwise ? "left" : "right")} as you look at it from the middle. Once it has shot at you, leave right away, the opposite way from the arrow.",
            $"With the arrow clockwise you stand on the left, with counterclockwise on the right. That way the laser starts next to the group and turns away from it. It goes at whoever is closest, so nobody else can be near that hourglass. {WhyMine(role)}");
    }

    private Fix ReturnMove(PartyRole role)
    {
        var fires = state.EarlyReturn(role) ? "first" : "second";
        var spot = SpotOf(role, SetReturnAt(role));
        var place = spot.Length() < 2.5f ? "stand in the middle" : state.DarkEruption(role) ? $"go stand right in front of your own hourglass, {Mine(role)}, on the side toward the middle" : $"go stand {Ground(spot)}";
        return Do(role, SetReturnAt(role), $"You had {FinalDebuff(role)}. When the {fires} fires go off, {place}, and don't move until the timer on your Return runs out. That's the spot you get pulled back to at the end.",
            state.DarkEruption(role) ? $"Dark Eruption hits a circle around you after you're pulled back, so your Return needs a direction of its own, with nobody else's near it. {WhyMine(role)}"
                : state.DarkWater(role) ? "Dark Water is a stack after everyone is pulled back. The three with a long fire have their Return in the middle too, and they're the other three in it."
                : "After everyone is pulled back, Dark Water is a stack for four in the middle. It's on the medium fire DPS, and everyone with a long fire is in it.");
    }

    // For somebody who was in the way of lasers that weren't theirs.
    private Fix WaitMove(PartyRole role, float time)
    {
        var wave = Enumerable.Range(0, 3).MinBy(w => MathF.Abs(LaserHitAt(w, 0) - time));
        if (LaserWave(role) == wave) return LaserMove(role);
        if (wave < 2 && MathF.Abs(SetReturnAt(role) - ReturnAt(wave == 0)) < 0.1f) return ReturnMove(role);
        return Do(role, time, $"You had {YourDebuff(role)}, so the {Set(wave)} lasers weren't yours. When the {Set(wave)} fires go off, wait {Ground(SpotOf(role, LaserHitAt(wave, 0)))}, and stay there until those lasers have gone off.",
            "Each hourglass shoots at whoever is closest to it. Long fires take the first ones, short fires the second and medium fires the last, so everyone else keeps away from them.");
    }

    private Fix SweepMove(PartyRole role, int wave)
    {
        var next = wave < 2 ? FireMove(role, wave + 1) : FaceOutMove(role);
        return next with { Instead = $"The lasers keep turning after the first shot, so look which way each arrow points and never cross in front of one. {next.Instead}" };
    }

    private Fix FaceOutMove(PartyRole role) => Do(role, StunAt,
        $"{BackToTheMiddle(role, 2)}. Then turn to face straight out, toward your own hourglass, {Mine(role)}. Everyone does the same, so nobody looks at anybody. After that, don't touch anything: you get stunned, and you keep facing that way when you're pulled back to your Return.",
        "Everyone with a long fire has Shadoweye, and it kills anyone who's looking at them. You can't turn during the stun, so it's decided before it.");

    // -- Which mistake it was --

    private int WaveOf(PullHit hit) => Enumerable.Range(0, 3).MinBy(w => MathF.Abs(FireAt(w) - hit.Time));
    private IReadOnlyList<PullHit> FiresAt(float time) => Pull.HitsOf(ActionId.DarkFire).Where(h => MathF.Abs(h.Time - time) < 0.2f).ToList();

    private Finding? TwoFires(Failure f)
    {
        var (by, owners) = Overlap(f, f.HitTime, FiresAt(f.HitTime));
        if (by.Count == 0) return null;
        var wave = WaveOf(f.Hit);
        var together = owners.Count == 2 && Apart(owners[0], owners[1], f.HitTime) < 5f;
        return Blame(f.HitTime, by,
            together ? $"{You(owners)} both took {Their(owners)} fire {Place(At(owners[0], f.HitTime))}." : $"{You(by)} {Was(by)} too close to {You(owners.Except(by).DefaultIfEmpty(f.Victim))} for the {Set(wave)} fires.",
            $"Two Dark Fires hit {You(f.Victims)}, and the second one kills.", by.Select(r => FireMove(r, wave)));
    }

    private string LateWithTheFire(IReadOnlyList<PartyRole> by, int wave)
        => by.All(r => OnTheWay(r, FireAt(wave))) ? $"{You(by)} {Was(by)} still running out when {Their(by)} fire went off." : $"{You(by)} had {FireLength(wave)} fire and stayed too close to the middle.";

    private Finding? FireOnTheStack(Failure f)
    {
        var fires = FiresAt(f.HitTime).Where(h => h.Hits.Contains(f.Victim) && h.Aimed is not null).ToList();
        if (fires.Count == 0 || StackAt(WaveOf(f.Hit)) is not { Aimed: { } holder } stack) return null;
        var wave = WaveOf(f.Hit);
        var by = WhoseFault(f.HitTime, fires.Select(h => h.Aimed!.Value).Append(f.Victim).Append(holder),
            p => Vector2.Distance(p(f.Victim), p(holder)) <= stack.Radius + Edge && fires.Any(h => Vector2.Distance(p(h.Aimed!.Value), p(f.Victim)) <= h.Radius + Edge));
        if (by.Count == 0) return null;
        var withFire = by.Where(r => state.HasFire(r, wave)).ToList();
        return Blame(f.HitTime, by,
            withFire.Count == by.Count ? LateWithTheFire(by, wave) : withFire.Count > 0 ? $"{You(by)} {Was(by)} too close to each other for the {Set(wave)} fires." : $"{You(by)} stood too close to {Your(fires[0].Aimed!.Value)} fire.",
            $"Dark Fire hit {You(fires.SelectMany(h => h.Hits).Distinct().Where(stack.Hits.Contains))}, and anyone hit by the fire dies to the stack.",
            by.Select(r => FireMove(r, wave)));
    }

    // Killed by one fire on top of the stack, rather than by the stack on top of the fire.
    private Finding? OthersFire(Failure f)
    {
        if (f.Hit.Aimed is not { } owner || f.Victims.Contains(owner)) return null;
        var wave = WaveOf(f.Hit);
        var by = WhoseFault(f.HitTime, f.Victims.Append(owner), p => f.Victims.Any(v => Vector2.Distance(p(v), p(owner)) <= f.Hit.Radius + Edge));
        return by.Count == 0 ? null : Blame(f.HitTime, by, $"{You(by)} {Was(by)} too close to {You(by.Contains(owner) ? f.Victims : [owner])} for the {Set(wave)} fires.",
            $"Dark Fire reaches {Yalms(f.Hit.Radius)} around whoever has it, and it hit {You(f.Victims)} on top of the stack.", by.Select(r => FireMove(r, wave)));
    }

    private Finding? ShortStack(Failure f)
    {
        var wave = WaveOf(f.Hit);
        if (f.Hit.Aimed is not { } holder) return null;
        var (by, dead) = Short(f.Hit, holder, 5);
        if (by.Count == 0) return dead.Count > 0 ? Follows(dead, $"That left too few people for the stack at the {Set(wave)} fires, which needs 5.") : null;
        return Blame(f.HitTime, by, Paced(by, f.HitTime, $"{You(by)} left the middle before the {Set(wave)} fires went off.", $"{You(by)} {Was(by)} still on {Their(by)} way to the middle when the {Set(wave)} fires went off.",
                $"{You(by)} {Verb(by, "weren't", "wasn't")} in the middle for the {Set(wave)} fires.", $"{You(by)} {Verb(by, "weren't", "wasn't")} in the middle when the {Set(wave)} fires went off."),
            $"Unholy Darkness goes off there at the same moment. It needs 5 people and got {f.Hit.Hits.Count}.", by.Select(r => FireMove(r, wave)));
    }

    private Finding? InTheIce(Failure f)
    {
        var holder = f.Hit.Aimed ?? state.IceHolder;
        var by = WhoseFault(f.HitTime, f.Victims.Append(holder), p => f.Victims.Any(v => Vector2.Distance(p(v), p(holder)) is > 3f and <= 12f));
        if (by.Count == 0) return null;
        const string ring = "Dark Blizzard hits a ring around whoever has it. It's only safe right on top of them or far away.";
        return by.Contains(holder)
            ? Blame(f.HitTime, by, $"{You(by)} {Was(by)} off the middle with Dark Blizzard.", $"{ring} It hit {You(f.Victims)}.", by.Select(r => FireMove(r, 1)))
            : Blame(f.HitTime, by, $"{You(by)} {Was(by)} {Yalms(Apart(by[0], holder, f.HitTime))} from {You(holder)} when Dark Blizzard went off.", ring, by.Select(r => FireMove(r, 1)));
    }

    private int ClockAt(PullHit laser) => Enumerable.Range(0, 8).MinBy(c => Vector2.Distance(Flat(state.Hourglass(c)), laser.Centre));
    private static PartyRole Nearest(IEnumerable<PartyRole> who, Func<PartyRole, Vector2> at, Vector2 to) => who.MinBy(r => Vector2.Distance(at(r), to));

    private Finding? TwoLasers(Failure f)
    {
        var lasers = Pull.HitsOf(ActionId.SinboundMeltdownFirst).Where(h => MathF.Abs(h.Time - f.HitTime) < 0.1f && h.Hits.Contains(f.Victim)).ToList();
        var living = Living(f.HitTime);
        var by = WhoseFault(f.HitTime, living, p => lasers.Count(l => l.CoversFrom(p(Nearest(living, p, Flat(state.Hourglass(ClockAt(l))))), p(f.Victim))) > 1);
        if (by.Count == 0) return null;
        var baiter = LaserWave(by[0]) == Wave(ClockAt(f.Hit));
        return Blame(f.HitTime, by, baiter ? $"{You(by)} took {Their(by)} laser from the wrong spot, and it went through {You(f.Victims)}." : $"{You(by)} {Was(by)} in the way of two lasers.",
            $"Two lasers hit {You(f.Victims)} at once, and the second one kills.", by.Select(r => WaitMove(r, f.HitTime)));
    }

    private Finding? LaserOnTheWrongPerson(Failure f)
        => LaserOnTheWrongPerson(f, f.Hit, "The laser kills anyone who was just hit by a fire or another laser.") ?? WeakFromBefore(f);

    // Fires and lasers leave whoever they hit weak to both, so the mistake is the one they shouldn't have been in.
    private Finding? WeakFromBefore(Failure f)
    {
        var who = f.Victim;
        return Pull.HitsOf(ActionId.SinboundMeltdownFirst, ActionId.DarkFire).Where(h => h.Time < f.HitTime - 1f && f.HitTime - h.Time < 12.5f && h.Aimed != who && h.Hits.Contains(who)).Reverse().Select(h =>
        {
            var after = $"It left {You(who)} weak to {(f.Is(ActionId.DarkFire) ? $"{Their(who)} own fire" : "the laser")}, which came next.";
            if (h.ActionId != ActionId.DarkFire) return LaserOnTheWrongPerson(f, h, after);
            if (h.Aimed is not { } owner) return null;
            var by = WhoseFault(h.Time, [who, owner], p => Vector2.Distance(p(who), p(owner)) <= h.Radius + Edge);
            return by.Count == 0 ? null : Blame(h.Time, by, $"{You(by)} {Was(by)} too close to {You(by.Contains(owner) ? who : owner)} for the {Set(WaveOf(h))} fires.",
                $"Dark Fire reaches {Yalms(h.Radius)} around whoever has it. {after}", by.Select(r => FireMove(r, WaveOf(h))));
        }).FirstOrDefault(found => found is not null);
    }

    private Finding? LaserOnTheWrongPerson(Failure f, PullHit laser, string after)
    {
        var clock = ClockAt(laser);
        var baiter = Baiter(clock);
        var living = Living(laser.Time);
        var by = WhoseFault(laser.Time, living, p => laser.CoversFrom(p(Nearest(living, p, Flat(state.Hourglass(clock)))), p(f.Victim)));
        if (by.Count == 0)
            return !living.Contains(baiter) ? Follows([baiter], $"That left nobody to take the {HourglassDir(clock)} laser.") : null;
        var others = by.Where(r => r != baiter).ToList();
        if (Nearest(living, r => At(r, laser.Time), Flat(state.Hourglass(clock))) == baiter)
            return by.Contains(baiter)
                ? Blame(laser.Time, by, $"{You(baiter)} took {Their(baiter)} laser from the wrong spot, {(others.Count > 0 ? $"and {You(others)} stood in its way" : $"and it went through {You(f.Victims)}")}.", after, by.Select(r => WaitMove(r, laser.Time)))
                : Blame(laser.Time, by, $"{You(by)} stood in the way of {Your(baiter)} laser.", after, by.Select(r => WaitMove(r, laser.Time)));
        return by.Contains(baiter)
            ? Blame(laser.Time, by, $"{You(baiter)} {(OnTheWay(baiter, laser.Time) ? $"{Was(baiter)} still on {Their(baiter)} way to the {HourglassDir(clock)} hourglass when its laser went off" : $"{Verb(baiter, "weren't", "wasn't")} close enough to the {HourglassDir(clock)} hourglass to take its laser")}{(others.Count > 0 ? $", and {You(others)} {Was(others)} in its way" : "")}.", $"It hit {You(f.Victims)} instead. {after}", by.Select(r => WaitMove(r, laser.Time)))
            : Blame(laser.Time, by, $"{You(by)} {Was(by)} closer to the {HourglassDir(clock)} hourglass than {You(baiter)}, so its laser went to {Them(by)}.", after, by.Select(r => WaitMove(r, laser.Time)));
    }

    // The sweep starts where the bait stood, so whoever it hits seconds later was decided then.
    private Finding? WrongSide(Failure f)
    {
        var clock = ClockAt(f.Hit);
        var wave = Wave(clock);
        var baitedAt = LaserHitAt(wave, 0);
        var shot = Math.Max(1, Enumerable.Range(1, LaserShots - 1).MinBy(s => MathF.Abs(LaserHitAt(wave, s) - f.HitTime)));
        var hourglass = Flat(state.Hourglass(clock));
        var turned = (state.Clockwise(clock) ? 1 : -1) * shot * MathF.PI / 12f;
        var living = Living(baitedAt);
        var by = WhoseFault(baitedAt, living, p =>
        {
            var aim = Vector2.Transform(p(Nearest(living, p, hourglass)) - hourglass, Matrix3x2.CreateRotation(turned));
            return f.Victims.Any(v => f.Hit.CoversFrom(hourglass + aim, At(v, f.HitTime)));
        });
        if (by.Count == 0) return null;
        var who = by[0];
        var clockwise = state.Clockwise(clock);
        if (ClockOf(who) != clock)
            return BlameIn($"Lasers {wave + 1}", baitedAt, by, $"{You(by)} {Was(by)} closer to the {HourglassDir(clock)} hourglass than {You(Baiter(clock))} and took its laser.",
                $"It swept through the arena and hit {You(f.Victims)}.", by.Select(r => WaitMove(r, baitedAt)));
        var baited = Nearest(living, r => At(r, baitedAt), hourglass);
        if (baited != who)
            return BlameIn($"Lasers {wave + 1}", baitedAt, by, OnTheWay(who, baitedAt) ? $"{You(by)} {Was(by)} still on {Their(by)} way to the {HourglassDir(clock)} hourglass when its laser went off." : $"{You(by)} {Verb(by, "weren't", "wasn't")} close enough to the {HourglassDir(clock)} hourglass to take its laser.",
                $"{You(baited)} took it instead, and it swept into {You(f.Victims)}.", by.Select(LaserMove));
        var wrongSide = Side(At(who, baitedAt), clock) > 0f == clockwise;
        return BlameIn($"Lasers {wave + 1}", baitedAt, by,
            wrongSide ? $"{You(by)} took {Their(by)} laser on the wrong side of the hourglass." : $"{You(by)} took {Their(by)} laser from the wrong spot.",
            wrongSide ? $"{Their(by)} hourglass turned {Turning(clockwise)} and {They(by)} stood on its {(clockwise ? "right" : "left")}, so the laser swept through the middle instead of out of the arena."
                : $"The sweep started from there and hit {You(f.Victims)}.", by.Select(LaserMove));
    }

    private Finding? NobodyBaited(Failure f)
    {
        var clock = ClockAt(f.Hit);
        return Living(LaserHitAt(Wave(clock), 0)).Contains(Baiter(clock)) ? null : Follows([Baiter(clock)], $"That left nobody to take the {HourglassDir(clock)} laser.");
    }

    private Finding? WalkedIntoTheSweep(Failure f)
    {
        var clock = ClockAt(f.Hit);
        return Stood(f, $"$ walked into the {HourglassDir(clock)} laser while it was turning.", r => SweepMove(r, Wave(clock)), $"It was turning {Turning(state.Clockwise(clock))}, and a laser keeps going for a while after its first shot.");
    }

    private IReadOnlyList<PullHit> ReturnHits(float time) => Pull.HitsOf(Reentry).Where(h => MathF.Abs(h.Time - time) < 0.3f).ToList();
    private Vector2 SetAt(PartyRole role) => At(role, SetReturnAt(role));
    private Vector2 ShouldSetAt(PartyRole role) => SpotOf(role, SetReturnAt(role));
    private string ReturnStep(PartyRole role) => state.EarlyReturn(role) ? "Lasers 1" : "Lasers 2";

    private Finding? ReturnsTooClose(Failure f)
    {
        var (by, owners) = Overlap(f, f.HitTime, ReturnHits(f.HitTime), SetAt, ShouldSetAt);
        if (by.Count == 0) return null;
        var who = by[0];
        var other = owners.Append(f.Victim).Except(by).DefaultIfEmpty(owners.LastOrDefault(o => o != who)).First();
        var setAt = SetReturnAt(who);
        var eruptions = owners.All(state.DarkEruption);
        foreach (var owner in owners.Where(o => MathF.Abs(SetReturnAt(o) - setAt) < 0.1f || o == other))
        {
            Circle(setAt - 2f, setAt + 2f, SetAt(owner), 6f, Purple);
            Circle(StunAt, FinalAt, SetAt(owner), 6f, Purple);
        }
        return BlameIn(ReturnStep(who), setAt, by,
            by.Count > 1 && !owners.Except(by).Any() ? $"{You(by)} set {Their(by)} Returns too close to each other." : $"{You(by)} set {Their(by)} Return too close to {You(other)}.",
            $"{Their(who, other)} Returns were {(Vector2.Distance(SetAt(who), SetAt(other)) is var apart and >= 0.5f ? $"{Yalms(apart)} apart" : "in the same place")}. After everyone was pulled back, "
                + (eruptions ? $"{Their(who, other)} Dark Eruptions overlapped and killed {You(f.Victims)}." : $"{You(f.Victims)} {Was(f.Victims)} in two circles at once."),
            by.Select(ReturnMove));
    }

    private Finding? ReturnOutOfTheWater(Failure f)
    {
        var water = ReturnHits(f.HitTime).FirstOrDefault(h => h.ActionId == ActionId.DarkWater);
        if (water is not { Aimed: { } holder } || water.Hits.Count >= 4) return null;
        var (by, dead) = Short(water, holder, 4, water.Time, SetAt, ShouldSetAt);
        if (by.Count == 0) return dead.Count > 0 ? Follows(dead, "That left too few people for Dark Water, which needs 4.") : null;
        var who = by[0];
        return BlameIn(ReturnStep(who), SetReturnAt(who), by,
            who == holder ? $"{You(by)} had Dark Water and set {Their(by)} Return away from the middle." : $"{You(by)} set {Their(by)} Return away from the middle, where the Dark Water stack is.",
            $"After everyone was pulled back, Dark Water needed 4 people and got {water.Hits.Count}.", by.Select(ReturnMove));
    }

    // Nobody can walk between the rewind and the hits, but a lagging player's spot can still move.
    private Finding? MovedAfterTheRewind(Failure f)
    {
        var by = Overlap(f, f.HitTime, ReturnHits(f.HitTime)).By;
        if (by.Count == 0) by = Everyone.Where(r => Alive(r, f.HitTime) && Vector2.Distance(At(r, f.HitTime), SetAt(r)) > 2f).ToList();
        return by.Count == 0 ? null : Blame(f.HitTime, by, $"{You(by)} {Verb(by, "weren't", "wasn't")} on {Their(by)} Return for {FinalDebuff(by[0])}.",
            f.Hit.ActionId == ActionId.DarkWater ? $"It needs 4 people and got {f.Hit.Hits.Count}." : $"{You(f.Victims)} {Was(f.Victims)} hit by Dark Eruption, which reaches {Yalms(f.Hit.Radius)} around whoever has it.",
            by.Select(r => new Fix(r, "When you're pulled back to your Return, don't touch anything until the stun ends.", "The last debuffs go off right there, before anyone can move.", SetAt(r))));
    }

    private Finding LookedAtTheEye(Failure f)
    {
        var eyes = Pull.HitsOf(ActionId.Shadoweye).Where(h => h.Killed.Contains(f.Victim) && h.Aimed is not null).Select(h => h.Aimed!.Value).Distinct().ToList();
        // Facing the right way, so it's where somebody rewound to.
        if (f.Victims.Select(v => Pull.At(v, f.HitTime)).All(s => MathF.Cos(s.Facing - s.SpotFacing) > 0.8f)
            && WhoseFault(r => At(r, f.HitTime), ShouldSetAt, eyes.Concat(f.Victims), p => f.Victims.Any(v => eyes.Any(e => Sees(p(v), Pull.At(v, f.HitTime).Facing, p(e))))) is { Count: > 0 } by)
            return BlameIn(ReturnStep(by[0]), SetReturnAt(by[0]), by, $"{You(by)} set {Their(by)} Return in the wrong place, {Ground(SetAt(by[0]))}.",
                $"After everyone was pulled back, that left {You(f.Victims)} facing {You(eyes)}, who had Shadoweye.", by.Select(ReturnMove));
        return BlameIn("Rewind", StunAt, f.Victims, $"{You(f.Victims)} {Was(f.Victims)} facing the wrong way when the stun hit.",
            $"After everyone was pulled back, that left {Them(f.Victims)} looking at {You(eyes)}, who had Shadoweye.", f.Victims.Select(FaceOutMove));
    }

    private static bool Sees(Vector2 from, float facing, Vector2 at) => new Placement(new Vector3(from.X, 0f, from.Y), facing).IsLookingAt(new Vector3(at.X, 0f, at.Y));

    private Finding? ShellCrusherShort(Failure f)
    {
        if (f.Hit.Aimed is not { } holder) return null;
        var (by, dead) = Short(f.Hit, holder, 8);
        if (dead.Count > 0) return Follows(dead, $"That left {8 - dead.Count} people for Shell Crusher, which needs 8.");
        // Something else held them up on the way.
        if (by.Count == 0) by = Living(f.HitTime).Except(f.Hit.Hits).ToList();
        if (by.Count == 0) return null;
        return Blame(f.HitTime, by, $"{You(by)} {(by.All(r => OnTheWay(r, f.HitTime)) ? $"{Was(by)} still on {Their(by)} way to the stack when Shell Crusher went off" : $"{Verb(by, "weren't", "wasn't")} in the stack for Shell Crusher")}.", $"It needs all 8 and got {f.Hit.Hits.Count}.",
            by.Select(r => Do(r, f.HitTime, "The moment the stun ends, run straight to the boss in the middle and stack with everyone. Her Shell Crusher cast bar is already up by then, so there's no time to look around first.", "It's one stack for all eight, and one person missing is enough to kill people.")));
    }
}
