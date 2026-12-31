using System.Numerics;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.M12s;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.M12s.M12sConstants;
using static AnoMech.Tests.M12sPull;

namespace AnoMech.Tests;

public class M12sArcadianHellTests
{
    private const M12sPart Start = M12sPart.ArcadianHell;

    [Test]
    public void EveryoneLives([Values(Na, Eu, Jp)] int strat) => Clears(strat, Start, 546f);

    [Test]
    public void EveryoneLivesFromIdyllicDreamToTheEnd([Values(Na, Eu, Jp)] int strat)
    {
        var run = Play(M12sPart.IdyllicDream, strat, AfterStart.KeepGoing, _ => { }, 546f);
        Assert.That(run.Passed, run.ToString);
    }

    [Test]
    public void FourThenEightThenSixteenCastIt()
    {
        var casting = new Dictionary<int, List<Vector3>> { [500] = [], [516] = [], [534] = [] };
        Play(Start, Na, AfterStart.Stop, p =>
        {
            foreach (var (at, those) in casting)
                if (p.Crossed(On(at, Start))) those.AddRange(p.World.Children.OfType<SimEnemy>().Where(e => e.BNpcBaseId == BNpcBaseId.Lindschrat && e.IsCasting).Select(e => e.Position));
        }, 535f);
        Assert.That(casting.Values.Select(c => c.Count), Is.EqualTo(new[] { 4, 8, 16 }));
        Assert.That(casting[500].Select(c => M12sScript.Apart(c, Vector3.Zero)), Has.All.EqualTo(10f).Within(0.01f));
        Assert.That(casting[534].Distinct().Count(), Is.EqualTo(16));
    }

    [Test]
    public void HeSwingsOnceMoreBeforeTheFirstOne()
    {
        var shown = ShownRun.Execute(Fight(Start), Na, 5, new ScenarioRunOptions { Start = StartAt(Start), StopAt = On(500f, Start), PacketSpawnFrames = (10, 10), WriteArtifactsOnFailure = false });
        var swings = shown.Of("ability", ActionId.LindwurmIIAutoAttack).Select(r => ShownRun.Time(r) - On(0f, Start)).Where(at => at > 480f);
        Assert.That(swings, Is.EqualTo(new[] { 482.92f, 490.99f, 493.95f, 496.98f }).Within(0.1f));
    }

    // Seconds after his cast by which a quarter of the tanks are: 2 in Japan, 3.4 elsewhere, 1 either way for what few pulls draw.
    [TestCase(Na, 2.8f, 4.4f)]
    [TestCase(Eu, 2.8f, 4.4f)]
    [TestCase(Jp, 1f, 2.6f)]
    public void TheTankGoesInvulnerableAsEarlyAsTheRegionsDo(int strat, float earliest, float latest)
    {
        ushort[] any = [StatusId.HallowedGround, StatusId.Holmgang, StatusId.LivingDead, StatusId.Superbolide];
        var after = new List<float>();
        for (var seed = 1; seed <= 24; seed++)
        {
            float? at = null;
            var run = ScenarioRun.Execute(Fight(Start), strat, Seed(seed), new ScenarioRunOptions
            {
                Start = StartAt(Start), StopAt = On(M12sArcadianHell.SobatAt + 6f, Start), WriteArtifactsOnFailure = false,
                Probe = p => at ??= any.Any(p.Member(MainTank)!.HasStatus) ? p.Time - On(M12sArcadianHell.SobatAt, Start) : null,
            });
            Assert.That(run.Passed, run.ToString());
            after.Add(at ?? throw new AssertionException($"seed {seed}: never"));
        }
        after.Sort();
        Assert.That(after[6], Is.InRange(earliest, latest), string.Join(' ', after.Select(a => $"{a:F1}")));
    }

    [Test]
    public void HeIsHeldInTheMiddleFacingNorth()
    {
        var seen = new List<(float Away, float Facing)>();
        Play(Start, Eu, AfterStart.Stop, p =>
        {
            foreach (var at in new[] { 485.5f, 499f, 515f, 533f })
                if (p.Crossed(On(at, Start)) && p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.LindwurmII) is { } boss)
                    seen.Add((M12sScript.Apart(boss.Position, Vector3.Zero), MathF.Abs(MathF.IEEERemainder(boss.Rotation, MathF.Tau))));
        }, 534f);
        Assert.That(seen, Has.Count.EqualTo(4));
        Assert.That(seen.Select(s => s.Away), Has.All.LessThan(0.01f));
        Assert.That(seen.Select(s => s.Facing), Has.All.GreaterThan(2.7f));
    }

    [Test]
    public void TheWurmComesOutTheWayHeFaces([Values(Na, Eu, Jp)] int strat)
    {
        var seen = new List<(float His, float Its)>();
        Play(Start, strat, AfterStart.Stop, p =>
        {
            if (!p.Crossed(On(491.05f, Start))) return;
            var enemies = p.World.Children.OfType<SimEnemy>().ToList();
            seen.Add((enemies.Single(e => e.BNpcBaseId == BNpcBaseId.LindwurmII).Rotation, enemies.First(e => e.BNpcBaseId == BNpcBaseId.Luzzelwurm).Rotation));
        }, 492f);
        Assert.That(seen, Has.Count.EqualTo(1));
        Assert.That(MathF.IEEERemainder(seen[0].His - seen[0].Its, MathF.Tau), Is.Zero.Within(0.02f), $"{seen[0]}");
    }

    // The glow of each of the eight as it splits: where it is and how many degrees from south it faces, east being 90.
    [Test]
    public void TheEightSplitTheWayTheirTwoFace()
    {
        var seen = new List<string>();
        Play(Start, Na, AfterStart.Stop, p =>
        {
            if (p.Crossed(On(525.6f, Start)))
                seen.AddRange(p.World.Children.OfType<SimEnemy>().Where(e => e.BNpcBaseId == BNpcBaseId.Silhouette).Select(e => $"{MathF.Round(e.Position.X)},{MathF.Round(e.Position.Z)} {MathF.Round(float.RadiansToDegrees(MathF.IEEERemainder(e.Rotation, MathF.Tau))) + 0f}"));
        }, 526f);
        Assert.That(seen, Is.EquivalentTo(new[] { "10,5 -90", "10,-5 0", "-10,-5 90", "-10,5 0", "5,-10 0", "-5,-10 90", "-5,10 0", "5,10 -90" }));
    }

    [Test]
    public void TheLindschratsGoWithHim()
    {
        var left = -1;
        Play(Start, Jp, AfterStart.Stop, p =>
        {
            if (p.Crossed(On(543.5f, Start))) left = p.World.Children.OfType<SimEnemy>().Count(e => e.BNpcBaseId == BNpcBaseId.Lindschrat);
        }, 544f);
        Assert.That(left, Is.Zero);
    }

    private static ScenarioRun Play(M12sPart start, int strat, AfterStart then, Action<ScenarioProbe> probe, float until) => ScenarioRun.Execute(Fight(start), strat, 5, new ScenarioRunOptions
    {
        Start = StartAt(start, then), StopAt = On(until, start), PacketSpawnFrames = (10, 10), Probe = probe, WriteArtifactsOnFailure = false,
    });
}
