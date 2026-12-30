using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Scenarios.Umad.P5Forsaken;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.Umad.UmadConstants;

namespace AnoMech.Scenarios.Umad.P5Kefka;

// Counted: the gauge had enough for it.
public sealed record UmadLimitBreak(float Time, PartyRole Role, int Level, bool Counted);

// The enrage, on the phase's clock.
public sealed class UmadP5ForsakenNullReview(Pull pull, float phaseStartsAt, PartyRole melee, IReadOnlyList<UmadLimitBreak> landed, IReadOnlyList<BrokenFloor> broke) : UmadP5BrokenFloorReview(pull, phaseStartsAt, broke)
{
    private static readonly float CastAt = UmadP5ForsakenNull.StartsAt + UmadP5ForsakenNull.CastAt;

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Name("Forsaken Null", "Kefka's last cast. The party has to beat him before it's over, and a DPS limit break with all three bars is part of that."),
        Name("Forsaken", "The mechanic before this one. Its puddles broke eight of the nine parts of the floor."),
        KefkaName,
    ];

    private UmadLimitBreak? Finisher => landed.FirstOrDefault(l => l is { Counted: true, Level: 3 } && l.Role.IsDps());

    protected override void Describe()
    {
        DrawKefka();
        DrawHoles();
        Fact("Limit break", r => r == melee ? "yours" : ShortName(melee));
        Step("Forsaken Null", CastAt, $"His last cast. {You(melee)} uses the limit break, and the party beats him before the cast is over.",
            r => landed.LastOrDefault(l => l.Role == r) is { } used ? $"{You(r)} used the limit break{(used.Level < 3 ? $" with only {Count(used.Level)} bar{(used.Level == 1 ? "" : "s")}" : "")}." : r == melee ? $"{You(r)} didn't use the limit break." : $"{You(r)} {Was(r)} {Place(At(r, CastAt))}.");
    }

    protected override Finding? Explain(Failure f)
    {
        if (f.Is(0)) return Fell(f, (role, _, _) => StayOnTheFloor(role, f.Time));
        return f.Is(ActionId.ForsakenNull) ? StillStanding(f) : null;
    }

    private Fix StayOnTheFloor(PartyRole role, float time)
        => Do(role, time, "Stay where you are after the last set. The floor there is safe, and you reach Kefka from it.",
            "By now eight parts of the floor are gone, and only one edge and the narrow strips between the holes are left. Nothing else lands during Forsaken Null, so nobody has to move any more.")
            with { Pictures = [WholeFloor("What is left", "Grey is gone.", SpotOf(role, time), HolesBy(time), [BigX(At(role, time))])] };

    private Finding StillStanding(Failure f)
    {
        const string how = "Kefka was still standing when Forsaken Null ended, and that kills everyone.";
        if (Finisher is { } late)
            return Blame(late.Time, [late.Role], $"{You(late.Role)} used the limit break too late.", how, Press(late.Role, "Use it sooner. As soon as you see the cast bar for Forsaken Null, you have all the time you need for it."));
        if (landed.FirstOrDefault(l => l.Counted) is { } wasted)
            return Blame(wasted.Time, [wasted.Role], wasted.Role.IsDps() ? $"{You(wasted.Role)} used the limit break before it was full." : $"{You(wasted.Role)} used the limit break, and beating Kefka takes a DPS one.",
                $"The party shares one gauge, and it doesn't fill up again before the end. {how}",
                wasted.Role == melee ? Press(melee, "Keep it until all three bars are full.") : Do(wasted.Role, CastAt, $"Leave the limit break alone in this phase. {You(melee)} needs all three bars of it for Forsaken Null.", WhyTheGauge));
        if (!Alive(melee, f.Time - 0.5f) && DeadBy(f.Time - 0.5f) is { Count: > 0 } dead) return Follows(dead, "Then nobody used the limit break on Kefka.");
        return Blame(CastAt, [melee], $"{You(melee)} didn't use the limit break on Kefka.", how, Press(melee, "Use your limit break on Kefka when you see the cast bar for Forsaken Null."));
    }

    private Fix Press(PartyRole role, string first)
        => Do(role, CastAt, $"{first} Stand still for it, on the place where the last stack was, and target Kefka.", WhyTheGauge);

    private const string WhyTheGauge = "The gauge fills up on its own over the whole phase, and all three bars are there before Forsaken Null begins, as long as nobody uses any of it. Nothing else in the phase needs a limit break, so it's for the end, where a DPS one takes a big piece off Kefka.";
}
