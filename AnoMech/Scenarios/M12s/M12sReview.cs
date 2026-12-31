using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Scenarios.Rolls;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

// What the parts' reviews have to go by. `Zero`: where the phase's clock starts on the run's.
public sealed record M12sPlayed(M12sState State, M12sStrat Strat, M12sPart Part, AggroRecord Targets, float Zero)
{
    internal M12sRegion Region => Strat.Region;
    public Rolls<M12sRolls> Rolls => State.Rolls;
    public PartyRole? On(float time) => Targets.On(time + Zero);
    public float? LastProvoke(PartyRole by, float after, float until) => Targets.LastProvoke(by, after + Zero, until + Zero) - Zero;
}

// What more than one of the parts has. Every time is the phase's.
public abstract partial class M12sReview(Pull pull, M12sPlayed played) : MechanicReview(pull)
{
    protected const float Soon = 0.6f;

    protected static readonly ReviewName Lindwurm = Name("Lindwurm", "The boss of the first phase. He stays at the north edge, except in Act 2.");
    protected static readonly ReviewName LindwurmII = Name("Lindwurm II", "The boss of the second phase. He walks after whoever has him.");
    protected static readonly ReviewName DoubleSobatName = Name("Double Sobat", "A kick at the tank who has him, then a second one that covers half the stage, then a tank buster on each of the two with the most enmity.");

    protected M12sPlayed Played => played;
    protected M12sState State => played.State;
    protected Rolls<M12sRolls> Rolls => played.State.Rolls;
    protected bool InTheSecondPhase => M12sSettings.IsInTheSecondPhase(played.Part);

    protected override float ArenaRadius => InTheSecondPhase ? Geometry.StageRadius : Geometry.FloorHalfWidth;
    protected override Vector2? FloorHalf => InTheSecondPhase ? null : new Vector2(Geometry.FloorHalfWidth, Geometry.FloorHalfDepth);

    public override PullReview Build(string scenario, string strat, IReadOnlyList<ReviewWaymark> placed)
    {
        marks = placed.Select(w => (new Vector2(w.X, w.Z), $"waymark {MarkName(w.Slot)}")).ToList();
        return base.Build(scenario, strat, placed);
    }

    private IReadOnlyList<(Vector2 At, string Name)> marks = [];
    private const float OnAMark = 1.8f, NextToAMark = 5f, AtAnEdge = 3f, InACorner = 5f;

    // The first phase's floor has corners and its waymarks aren't on a circle.
    protected override string Ground(Vector2 at)
    {
        if (InTheSecondPhase) return base.Ground(at);
        var (east, south) = (Geometry.FloorHalfWidth - MathF.Abs(at.X), Geometry.FloorHalfDepth - MathF.Abs(at.Y));
        var (side, end) = (at.X < 0f ? "west" : "east", at.Y < 0f ? "north" : "south");
        var near = marks.OrderBy(m => Vector2.Distance(m.At, at)).FirstOrDefault();
        var away = near.Name is null ? float.MaxValue : Vector2.Distance(near.At, at);
        if (away < OnAMark) return $"on {near.Name}";
        if (east < InACorner && south < InACorner) return $"in the {end}{side} corner";
        if (at.Length() < 1.5f) return "in the middle";
        if (Between(at) is { } two) return two;
        if (away < NextToAMark) return $"{(away < 3f ? "right" : "a few steps")} {Way(at - near.At)} of {near.Name}";
        if (south < AtAnEdge) return $"at the {end} edge, {(MathF.Abs(at.X) < 2f ? "in the middle" : $"on the {side} side")}";
        if (east < AtAnEdge) return $"at the {side} edge, {(MathF.Abs(at.Y) < 2f ? "in the middle" : $"in the {end}ern half")}";
        return at.Length() < 5.5f ? $"a few steps {Way(at)} of the middle" : $"{Way(at)} of the middle, about halfway to the edge";
    }

    private string? Between(Vector2 at)
    {
        foreach (var (a, first) in marks)
            foreach (var (b, last) in marks.Where(m => string.CompareOrdinal(first, m.Name) < 0))
            {
                var way = b - a;
                if (way.Length() is < 6f or > 18f) continue;
                var along = Vector2.Dot(at - a, way) / way.LengthSquared();
                if (along is > 0.35f and < 0.65f && Vector2.Distance(at, a + way * along) < 1.5f) return $"halfway between {first} and {last}";
            }
        return null;
    }

    private static string Way(Vector2 to) => TrueDir(to);

    // On along the strat's walk from where they died, or where the pull ended.
    protected override Vector2? Planned(PartyRole role, float time)
    {
        var since = MathF.Min(Pull.End, Pull.Deaths.FirstOrDefault(d => d.Role == role)?.Time ?? Pull.End);
        if (since > time) return null;
        var from = Pull.At(role, since).Spot;
        return played.Strat.GoesOnTo(role, new Vector3(from.X, 0f, from.Y), since + played.Zero, time + played.Zero) is { } there ? Flat(there) : null;
    }

    protected static Vector2 Flat(Vector3 at) => new(at.X, at.Z);
    // Where he walks after a tank, the pull knows his place from his auto-attacks.
    protected void DrawHimByHisSwings(float from, float until)
    {
        var swings = Pull.HitsOf(ActionId.LindwurmIIAutoAttack).Where(h => h.Time > from && h.Time < until).ToList();
        for (var i = 0; i < swings.Count; i++)
            Draw(new MapMark(MarkKind.Diamond, i == 0 ? from : swings[i].Time, i + 1 < swings.Count ? swings[i + 1].Time : until, swings[i].Caster, White) { Label = "Lindwurm II" });
    }
    protected static PartyRole OtherTank(PartyRole tank) => tank == PartyRole.MainTank ? PartyRole.OffTank : PartyRole.MainTank;
    protected bool Has(PartyRole role, ushort statusId, float time) => Pull.Stacks(role, statusId, time) > 0;
    protected IReadOnlyList<PullHit> Around(float time, params uint[] actions) => Pull.HitsOf(actions).Where(h => MathF.Abs(h.Time - time) < Soon).ToList();

    protected sealed override Finding? Explain(Failure f)
    {
        if (f.Is(ActionId.LindwurmAutoAttack, ActionId.LindwurmIIAutoAttack)) return ExplainSwing(f) ?? NoTankHadHim(f);
        if (f.Is(0) && Fell(f) is { } fell) return fell;
        return Kicked(f) ?? ExplainPart(f);
    }

    // A part's own deaths.
    protected abstract Finding? ExplainPart(Failure f);

    // His auto-attacks, where the part has something of its own to say about them.
    protected virtual Finding? ExplainSwing(Failure f) => null;

    // Off the edge, or for a part with other ways down whatever it says.
    protected virtual Finding? Fell(Failure f) => OverTheEdge(f);

    protected Finding OverTheEdge(Failure f)
        => Blame(f.Time, f.Victims, $"{You(f.Victims)} walked off the edge.", "There's no wall here, and whoever goes over the edge dies.",
            f.Victims.Select(v => Do(v, f.Time, "Stay a step away from the edge the whole time, also when your place is out there.", "The floor has no wall around it in this fight. When you have to be at the edge, line up with a waymark or a line on the floor instead of the edge itself.")));

    // Splattershed on someone a chain has burst on.
    protected Finding StillWeak(Failure f, string rule, Func<PartyRole, Fix> move)
        => Blame(f.HitTime, f.Victims, $"{You(f.Victims)} still had Magic Vulnerability Up when Splattershed hit.", "It hits everyone, and nobody lives through it with that on them. It came from a chain that broke too late.",
            f.Victims.Select(v => move(v) with { Why = $"{rule} Splattershed hits everyone after that, and there's nothing to do for it but have no Magic Vulnerability Up left and some mitigation on." }));

    // Each of the first one's heads goes after its own target, so one tank fewer is enough.
    private Finding? NoTankHadHim(Failure f)
    {
        if (f.Victims.Any(v => v.IsTank())) return null;
        var dead = DeadBy(f.HitTime).Where(r => r.IsTank()).ToList();
        return Follows(dead, InTheSecondPhase || dead.Count > 1 ? $"With no tank left, he went after {You(f.Victims)}." : $"With only one tank left, his other head went after {You(f.Victims)}.");
    }
}
