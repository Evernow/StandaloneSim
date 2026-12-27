using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Scenarios.Fru.P5Pandora;

// Every time here and in `landed` is the phase's.
public sealed record FruLimitBreak(float Time, PartyRole Role, int Level, bool Counted);
// Its cast bar. The tank's bot can't press while somebody else's is up.
public sealed record FruLimitBreakBar(PartyRole Role, float From, float Until);

public sealed class FruP5PandorasBoxReview(Pull pull, FruP5PandoraState state, IReadOnlyList<FruLimitBreak> landed, IReadOnlyList<FruLimitBreakBar> bars) : FruReview(pull)
{
    private const float HitsAt = 108.21f, CastFrom = 96.51f;
    // The latest the tank's bot presses, and how long before that a bar must be gone for a tank to still make it.
    private const float PressBy = 105.9f, PressTakes = 1f;
    private static readonly ushort[] Shields = [StatusId.LastBastion, StatusId.LandWaker, StatusId.DarkForce, StatusId.GunmetalSoul];

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Name("Pandora's Box", "A cast bar on the boss. It hits everybody, and only a tank's limit break with all three bars keeps the party alive."),
        Name("Polarizing Strikes", "Four pairs of lines from the boss, one southwest and one southeast each time. Four people share each one."),
        Name("Pandora", "The boss of this phase."),
    ];

    private PartyRole Tank => state.TankLimitBreaker;

    protected override void Describe()
    {
        Fact("Tank limit break", r => r == Tank ? "yours" : ShortName(Tank));
        Step("Pandora's Box", HitsAt, $"A hit on everybody. {You(Tank)} uses the tank limit break for it.", r => Shielded(r, HitsAt) ? $"{You(r)} had the limit break's shield." : $"{You(r)} had no shield.");
        Draw(new MapMark(MarkKind.Diamond, Pull.Frames.Count > 0 ? Pull.Frames[0].Time : 0f, Pull.End, Vector2.Zero, White) { Label = "Pandora" });
    }

    protected override uint? HitColor(PullHit hit) => null;

    protected override Finding? Explain(Failure f)
        => f.Is(0) ? Wall(f) : f.Is(ActionId.PandorasBox) ? NoShield(f) : null;

    private bool Shielded(PartyRole role, float time) => Shields.Any(shield => Pull.Stacks(role, shield, time) > 0);

    private Finding NoShield(Failure f)
    {
        const string deadly = "Nobody survives Pandora's Box without a tank's limit break with all three bars.";
        if (landed.FirstOrDefault(l => l.Counted && l.Time < HitsAt && !(l.Role.IsTank() && l.Level == 3 && l.Time >= CastFrom)) is { } wasted)
            return Blame(wasted.Time, [wasted.Role],
                wasted.Time < CastFrom ? $"{You(wasted.Role)} used {Their(wasted.Role)} limit break before Pandora's Box." : $"{You(wasted.Role)} used {Their(wasted.Role)} limit break, and Pandora's Box needs a tank's.",
                $"The party shares one gauge, and there wasn't enough left in it. {deadly}",
                wasted.Role != Tank ? LeaveItAlone(wasted.Role) : Press("Keep the limit break until Pandora's Box, the cast after the first Polarizing Strikes. Watch her cast bar then, and press it when the bar is a little over halfway."));
        var pressed = landed.LastOrDefault(l => l.Counted && l.Role.IsTank() && l.Time < f.Time + 3f);
        var by = pressed?.Role ?? Tank;
        if (by == Tank && Alive(by, HitsAt - 1f) && (pressed is null || pressed.Time > PressBy) && bars.FirstOrDefault(b => b.Role != by && b.From < PressBy && b.Until > PressBy - PressTakes) is { } bar)
            return Blame(bar.From, [bar.Role], $"{You(bar.Role)} started {Their(bar.Role)} limit break during Pandora's Box, so {You(by)} couldn't use the tank one in time.",
                $"Nobody else can use a limit break while one is being cast. {deadly}", LeaveItAlone(bar.Role));
        if (pressed is null)
            return !Alive(by, HitsAt - 1f) ? Follows([by], $"{You(by)} would have had the limit break for Pandora's Box.")
                : Blame(f.HitTime, [by], $"{You(by)} didn't use {Their(by)} limit break for Pandora's Box.", deadly,
                    Press("After the first Polarizing Strikes, watch her cast bar. When Pandora's Box comes up, press your limit break once the bar is a little over halfway.", by));
        var everybody = f.Victims.Count == Living(f.HitTime - 0.05f).Count;
        var ranOut = f.Victims.Any(v => Pull.Statuses.Any(s => s.Role == v && Shields.Contains(s.StatusId) && s.Stacks > 0 && s.Time <= f.HitTime));
        return ranOut
            ? Blame(f.HitTime, [by], $"{You(by)} used {Their(by)} limit break too early for Pandora's Box.",
                $"{(everybody ? "Its shield was gone again" : $"Its shield had already run out for {You(f.Victims)}")} when the hit came. {deadly}",
                Press("That was the right cast for your limit break, but wait with it until her cast bar is a little over halfway.", by))
            : Blame(f.HitTime, [by], $"{You(by)} used {Their(by)} limit break too late for Pandora's Box.",
                $"The shield takes a moment to reach people, and {(everybody ? "nobody had it" : $"{You(f.Victims)} didn't have it")} when the hit came. {deadly}",
                Press("That was the right cast for your limit break, but press it sooner, when her cast bar is a little over halfway.", by));
    }

    private Fix Press(string instead, PartyRole? by = null)
        => Do(by ?? Tank, HitsAt, instead,
            "Her cast bar is long, and the shield doesn't last as long as the bar does. Pressed at the start, it's gone again before the hit. Pressed at the very end, it doesn't reach everybody in time. The gauge has all three bars by then, as long as nobody uses it earlier.");

    private Fix LeaveItAlone(PartyRole role)
        => Do(role, HitsAt, $"Leave the limit break alone until Pandora's Box has hit. {You(Tank)} needs all of it for that.",
            "The party shares one gauge, and a tank uses all three bars of it for Pandora's Box. After that it fills up again for a melee, for her last cast.");
}
