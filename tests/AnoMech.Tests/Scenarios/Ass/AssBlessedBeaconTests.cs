using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Ass;
using AnoMech.Scenarios.Ass.CrypticPortal;
using AnoMech.Scenarios.Ass.MirrorPortals;
using static AnoMech.Core.Game.Party.PartyRole;
using ActionId = AnoMech.Scenarios.Ass.AssConstants.ActionId;

namespace AnoMech.Tests;

// Blessed Beacon's two cleaves need someone in front of each target. Nobody calls it: whoever goes for one
// target leaves the other to the bot.
public class AssBlessedBeaconTests
{
    private const float RunSpeed = 6f;
    private const float PersonSetsOffAfter = 1.2f;

    private static IEnumerable<TestCaseData> Covers()
        => from part in new[] { ZelessPractice.CrypticPortal, ZelessPractice.MirrorPortals }
           from first in AssZone.Instance.SeatOrder
           from second in AssZone.Instance.SeatOrder
           where first != second
           let free = AssZone.Instance.SeatOrder.Where(role => role != first && role != second)
           from person in free
           from covers in new[] { first, second }
           select new TestCaseData(part, first, second, person, covers);

    [TestCaseSource(nameof(Covers))]
    public void TheBotTakesTheTargetThePersonLeaves(ZelessPractice part, PartyRole first, PartyRole second, PartyRole person, PartyRole covers)
    {
        var run = Play(part, first, second, person, (boss, target) => InFrontOf(boss, target(covers)));
        Assert.That(run.Passed, run.ToString);
    }

    [TestCase(ZelessPractice.CrypticPortal)]
    [TestCase(ZelessPractice.MirrorPortals)]
    public void ATargetNobodyCoversStillDies(ZelessPractice part)
    {
        var run = Play(part, MainTank, RegenHealer, PhysRangedDps, (boss, _) => new Vector2(-14f * MathF.Sign(boss.X), 0f));
        var uncovered = run.Deaths.Where(d => d.ActionId is ActionId.BlessedBeaconFirst or ActionId.BlessedBeaconSecond).Select(d => d.Role).ToList();
        Assert.That(uncovered, Does.Contain(MainTank).Or.Contain(RegenHealer), run.ToString);
    }

    private static Vector2 InFrontOf(Vector2 boss, Vector2 target)
    {
        var line = target - boss;
        return line.Length() < 4f ? boss : boss + Vector2.Normalize(line) * (line.Length() - 3f);
    }

    // The person leaves the strat as the boss lands and walks to where `goes` says, a step a frame.
    private static ScenarioRun Play(ZelessPractice part, PartyRole first, PartyRole second, PartyRole person, Func<Vector2, Func<PartyRole, Vector2>, Vector2> goes)
    {
        var (jumps, leapAt, hitsAt) = part == ZelessPractice.CrypticPortal
            ? (AssCrypticPortalRolls.Jumps, AssCrypticPortal.SecondLeapAt, AssCrypticPortal.SecondCleaveAt)
            : (AssMirrorPortalsRolls.Jumps, AssMirrorPortals.SecondLeapAt, AssMirrorPortals.SecondCleaveAt);
        var setsOff = ZelessRuns.At(part, leapAt + PersonSetsOffAfter);
        return ScenarioRun.Execute(typeof(AssZelessScenario), strat: 0, seed: 3, new ScenarioRunOptions
        {
            Start = ZelessRuns.Only(part),
            PlayerRole = person,
            Overrides = o =>
            {
                ((RollPins)o).Pin(jumps, first, JumpTarget.First);
                ((RollPins)o).Pin(jumps, second, JumpTarget.Second);
            },
            StopAt = ZelessRuns.At(part, hitsAt + 1.5f),
            WriteArtifactsOnFailure = false,
            Takeovers = [new Takeover(setsOff, null)],
            Probe = p =>
            {
                if (p.Time < setsOff || p.Member(person) is not { } me || !me.IsAlive()) return;
                var boss = p.World.Children.OfType<SimEnemy>().Single(e => e is { IsActive: true, Targetable: true });
                var left = goes(Flat(boss.Position), role => Flat(p.Member(role)!.Position)) - Flat(me.Position);
                var step = RunSpeed * ScenarioRun.FrameSeconds;
                if (left.Length() > step) left = Vector2.Normalize(left) * step;
                me.SetPosition(me.Position + new Vector3(left.X, 0f, left.Y));
            },
        });
    }

    private static Vector2 Flat(Vector3 at) => new(at.X, at.Z);
}
