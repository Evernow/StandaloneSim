using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.M12s;
using static AnoMech.Scenarios.M12s.M12sConstants;
using static AnoMech.Tests.M12sPull;

namespace AnoMech.Tests;

// Lindwurm's end is the end of a run: the second phase is a scenario of its own.
public class M12sEndOfPhaseOneTests
{
    private const M12sPart Start = M12sPart.Slaughtershed;
    private const float Over = 417.96f;

    // From any start of it, whatever is to follow.
    [TestCase(M12sPart.FirstPhase, AfterStart.Stop)]
    [TestCase(M12sPart.MortalSlayer, AfterStart.KeepGoing)]
    [TestCase(M12sPart.Act3, AfterStart.KeepGoing)]
    [TestCase(Start, AfterStart.KeepGoing)]
    [TestCase(Start, AfterStart.Stop)]
    public void ItEndsTheRunWhereItWasFought(M12sPart start, AfterStart then)
    {
        var (held, off, second) = (false, false, false);
        var shown = ShownRun.Execute(Fight(start), Na, 1, new ScenarioRunOptions
        {
            Start = StartAt(start, then), PacketSpawnFrames = (10, 10), WriteArtifactsOnFailure = false, Configure = config => config.SuppressBgm = false, Probe = probe =>
            {
                second |= Boss(probe, BNpcBaseId.LindwurmII) is { Targetable: true } or { InEnemyList: true };
                if (probe.Time < On(Over + 12f, start)) return;
                held |= PerRole.All.Any(role => probe.Member(role)!.MovementLocked);
                off |= probe.World.IsOutsideArena(new(19f, 0f, 14f));
            },
        });
        Assert.That(shown.Run.Passed, shown.Run.ToString());
        Assert.That(shown.Run.Length, Is.EqualTo(On(Over + 21f, start)).Within(2f));
        Assert.That((held, off, second), Is.EqualTo((false, false, false)));
        Assert.That(shown.Rows.Where(r => (r["kind"] == "weather" || r["kind"].StartsWith("bgm")) && ShownRun.Time(r) > 1f), Is.Empty);
    }

    // And everyone is told, once, where the second phase is.
    [TestCase(M12sPart.Act3, AfterStart.KeepGoing, true)]
    [TestCase(Start, AfterStart.Stop, true)]
    [TestCase(M12sPart.SecondMortalSlayer, AfterStart.Stop, false)]
    public void EveryoneIsToldThatItIsFinished(M12sPart start, AfterStart then, bool isTold)
    {
        var said = new List<string>();
        var heard = false;
        ScenarioRun.Execute(Fight(start), Na, 1, new ScenarioRunOptions
        {
            Start = StartAt(start, then), WriteArtifactsOnFailure = false, Probe = probe =>
            {
                if (heard) return;
                heard = true;
                probe.World.Announced += said.Add;
            },
        });
        Assert.That(said, Has.Count.EqualTo(isTold ? 1 : 0));
        if (isTold) Assert.That(said[0], Does.Contain("Phase 1").And.Contain(new M12sP2LindwurmIIScenario().DisplayName()));
    }

    [Test]
    public void HeStaysAtHisLastHitPointAndCanNoLongerBeFought()
    {
        var (hp, targetable, listed, listedAfter, dead) = (0f, true, false, true, true);
        ScenarioRun.Execute(Fight(Start), Na, 1, Options(Over + 20f) with
        {
            Probe = probe =>
            {
                if (Boss(probe, BNpcBaseId.Lindwurm) is not { } he) return;
                if (!probe.Crossed(On(Over + 10.3f, Start)))
                {
                    if (probe.Crossed(On(Over + 19f, Start))) listedAfter = he.InEnemyList;
                    return;
                }
                (hp, targetable, listed, dead) = (he.HpFraction, he.Targetable, he.InEnemyList, he.Dead);
            },
        });
        Assert.That(hp, Is.GreaterThan(0f).And.LessThan(0.00001f));
        Assert.That((targetable, dead, listed, listedAfter), Is.EqualTo((false, false, true, false)));
    }

    // The packet of a line names no speaker in recordings, neither of the two.
    [TestCase(Start, Over + 20f, 3)]
    [TestCase(M12sPart.Replication1, 20f, 1)]
    public void TheirLinesNameNobody(M12sPart start, float until, int atLeast)
    {
        var shown = ShownRun.Execute(Fight(start), Na, 1, new ScenarioRunOptions { Start = StartAt(start), StopAt = On(until, start), WriteArtifactsOnFailure = false });
        var speakers = shown.Of("director").Where(r => r["id"] == $"0x{DirectorId.BattleTalk:X}").Select(r => r["p"].Split(',')[4]).ToList();
        Assert.That(speakers, Has.Count.AtLeast(atLeast).And.All.EqualTo("0xE0000000"));
    }

    // The model is the dragon heads', which is a ball of light only in that state.
    [Test]
    public void TheHeartIsABallAndNotAHead()
    {
        var shown = ShownRun.Execute(Fight(Start), Na, 1, Options(Over + 1f));
        var heart = shown.Of("spawn").Single(r => r["id"] == $"{BNpcBaseId.Heart}");
        Assert.That(heart["detail"], Does.Contain("model_state=0x6").And.Contains("level=1 "));
        Assert.That(shown.Rows.Where(r => r["actor"] == heart["actor"] && r["kind"] == "ac").Select(r => r["id"]), Has.None.AnyOf("0x0", "0x4"), "it doesn't fight");
    }

    private static ScenarioRunOptions Options(float until) => new() { Start = StartAt(Start), StopAt = On(until, Start), PacketSpawnFrames = (10, 10), WriteArtifactsOnFailure = false };

    private static SimEnemy? Boss(ScenarioProbe probe, uint baseId) => probe.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.IsActive && e.BNpcBaseId == baseId);
}
