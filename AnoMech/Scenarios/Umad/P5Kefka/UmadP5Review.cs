using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.Umad.UmadConstants;

namespace AnoMech.Scenarios.Umad.P5Kefka;

// Fell Forces come between all the other mechanics, so more than one review explains them.
public abstract class UmadP5Review(Pull pull) : UmadReview(pull)
{
    private const int TanksInOne = 2, HealersInOne = 2, DpsInOne = 4;
    protected const float TankStackReach = 3f, StackReach = 5f;

    private static readonly uint[] AllThree = [ActionId.FellForcesTanks, ActionId.FellForcesHealers, ActionId.FellForcesDps];

    protected static readonly ReviewName KefkaName = Name("Kefka", "The boss of this phase.");
    protected static readonly ReviewName FellForcesName = Name("Fell Forces",
        "Three stacks at once, one on a tank, one on a healer and one on a DPS. They have no cast bar: they come with every swing of Kefka's arm.");

    protected static Vector2 SwingSpot(PartyRole role) => Flat(UmadP5KefkaAi.SwingSpot(role));

    private static bool IsHealer(PartyRole role) => role is PartyRole.RegenHealer or PartyRole.ShieldHealer;

    protected static string Group(PartyRole role) => role.IsTank() ? "tanks" : IsHealer(role) ? "healers" : "DPS";

    protected static bool IsFellForces(PullHit hit) => AllThree.Contains(hit.ActionId);

    protected void DrawKefka() => Draw(new MapMark(MarkKind.Diamond, Pull.Frames.Count > 0 ? Pull.Frames[0].Time : 0f, Pull.End, Vector2.Zero, White) { Label = "Kefka" });

    protected void SwingStep(string name, float hits, string what)
        => Step(name, hits, what, r => Pull.HitsOf(AllThree).Where(h => MathF.Abs(h.Time - hits) < 0.4f && h.Hits.Contains(r)).ToList() is { Count: > 0 } mine
            ? $"{You(r)} {Was(r)} in {(mine.Count > 1 ? "more than one stack" : $"the {StackName(mine[0])} stack")}." : $"{You(r)} {Was(r)} in no stack, {Place(At(r, hits))}.");

    private static string StackName(PullHit hit) => hit.ActionId switch { ActionId.FellForcesTanks => "tank", ActionId.FellForcesHealers => "healer", _ => "DPS" };

    protected Finding? FellForces(Failure f, Func<PartyRole, Fix> fix)
    {
        if (!f.Is(AllThree)) return null;
        if (f.Is(ActionId.FellForcesTanks) && f.Hit.Aimed is { } holder)
        {
            if (!holder.IsTank()) return Follows(DeadBy(f.HitTime), $"With both tanks gone, Fell Forces went to {You(holder)}.");
            var others = f.Victims.Where(v => !v.IsTank()).ToList();
            if (others.Count > 0)
            {
                var by = WhoseFault(f.HitTime, others.Append(holder), p => others.Any(v => Vector2.Distance(p(v), p(holder)) <= f.Hit.Radius + Edge));
                if (by.Count > 0)
                    return Blame(f.HitTime, by, by.Contains(holder) ? $"{You(by)} brought the tanks' stack of Fell Forces onto {You(others.Except(by).ToList())}." : $"{You(by)} {Was(by)} in the tanks' stack of Fell Forces.",
                        "That one hits like a tank buster, and only tanks live through it.", by.Select(fix));
            }
        }
        var needs = f.Hit.ActionId switch { ActionId.FellForcesTanks => TanksInOne, ActionId.FellForcesHealers => HealersInOne, _ => DpsInOne };
        var found = SharedHit(f, needs, "Fell Forces", fix, AllThree.Except([f.Hit.ActionId!]).ToArray());
        return found is Finding.Follows { Dead: var dead } ? Follows(dead, $"After that the {Group(f.Hit.Aimed!.Value)} were too few for their stack of Fell Forces.") : found;
    }

    protected string WhereTheyStack(PartyRole role) => role.IsTank() ? $"with the other tank {Ground(SwingSpot(role))}"
        : IsHealer(role) ? $"with the other healer {Ground(SwingSpot(role))}" : $"with the other three DPS {Ground(SwingSpot(role))}";

    protected string HowFellForcesGo => $"Watch his arm, not his cast bar: Fell Forces have none. Every swing lands three stacks together, one on a tank, one on a healer and one on a DPS, so each role stacks up with its own. The tanks stand {Toward(SwingSpot(PartyRole.MainTank))}, the healers {Toward(SwingSpot(PartyRole.RegenHealer))} and the DPS {Toward(SwingSpot(PartyRole.CasterDps))}. The spots are just what everyone agrees on. What matters is that the three groups are full and stand apart, because whoever is in two stacks at once dies.";

    protected Picture SwingPicture(PartyRole role, float hits)
        => WholeFloor("Fell Forces", "One stack for each role.", SwingSpot(role),
            [.. new[] { PartyRole.MainTank, PartyRole.RegenHealer, PartyRole.CasterDps }.Select(r => new MapMark(MarkKind.Circle, 0f, 0f, SwingSpot(r), Yellow) { Size = r.IsTank() ? TankStackReach : StackReach, Label = Group(r), Filled = true })],
            [BigX(At(role, hits))]);
}
