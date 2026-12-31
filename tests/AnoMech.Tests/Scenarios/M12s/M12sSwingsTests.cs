using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.M12s;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.M12s.M12sConstants;
using static AnoMech.Tests.M12sPull;

namespace AnoMech.Tests;

// The bosses' auto-attacks.
public class M12sSwingsTests
{
    // The real one keeps facing the way he does all through these, with an auto-attack or two in each.
    [TestCase(M12sPart.Replication2, 119.4f, 120.9f)]
    [TestCase(M12sPart.Replication2, 131.1f, 132.9f)]
    [TestCase(M12sPart.MutatingCells, 226f, 228.9f)]
    [TestCase(M12sPart.IdyllicDream, 321f, 326.9f)]
    [TestCase(M12sPart.IdyllicDream, 330f, 335.5f)]
    [TestCase(M12sPart.IdyllicDream, 350f, 355.9f)]
    [TestCase(M12sPart.IdyllicTowers, 424.5f, 428.95f)]
    [TestCase(M12sPart.IdyllicTowers, 432.5f, 436.4f)]
    [TestCase(M12sPart.ArcadianHell, 459.5f, 463.5f)]
    public void HittingHisTankDoesntTurnHim(M12sPart start, float from, float to)
    {
        var turned = new List<string>();
        for (var seed = 1; seed <= 4; seed++)
        {
            float? faced = null;
            Play(start, Na, seed, to, p =>
            {
                if (p.Time < On(from, start) || p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.LindwurmII) is not { } boss) return;
                faced ??= boss.Rotation;
                if (MathF.Abs(MathF.IEEERemainder(boss.Rotation - faced.Value, MathF.Tau)) > 0.05f && turned.Count < 5) turned.Add($"pull {seed}, {p.Time - On(0f, start):F2}: {faced:F2} to {boss.Rotation:F2}");
            });
        }
        Assert.That(turned, Is.Empty);
    }

    // The next part's bots are on their way by then, but where it isn't played he's still hitting his tanks.
    [TestCase(M12sPart.Act1, 100.28f)]
    [TestCase(M12sPart.Act2, 188.71f)]
    [TestCase(M12sPart.Replication1, 69.61f)]
    [TestCase(M12sPart.Replication2, 170.15f)]
    [TestCase(M12sPart.IdyllicDream, 378.1f)]
    public void HeKeepsHittingThemUntilTheEndOfAPartPlayedAlone(M12sPart part, float swings)
    {
        var shown = ShownRun.Execute(Fight(part), Na, Seed(1), new ScenarioRunOptions
        {
            Start = StartAt(part), PacketSpawnFrames = (10, 10), WriteArtifactsOnFailure = false,
        });
        var last = shown.Of("ability", M12sSettings.IsInTheSecondPhase(part) ? ActionId.LindwurmIIAutoAttack : ActionId.LindwurmAutoAttack).Select(r => ShownRun.Time(r) - On(0f, part));
        Assert.That(last, Has.Some.EqualTo(swings).Within(0.05f));
    }

    // With no tank left he goes for M1: they live through one, and die to the next one 3 seconds later.
    [TestCase(M12sPart.IdyllicDream, 268.9f, 272.9f)]
    [TestCase(M12sPart.ArcadianHell, 490.5f, 494.7f)]
    public void TheSecondInARowKillsSomeoneWhoIsntATank(M12sPart part, float tanksDie, float dies)
    {
        var run = WithoutTheir(part, tanksDie, dies + 0.6f, MainTank, OffTank);
        Assert.That(run.Deaths.Skip(2).Select(d => (d.Role, d.ActionId)), Is.EqualTo(new[] { (MeleeDpsA, (uint?)ActionId.LindwurmIIAutoAttack) }), run.ToString);
        Assert.That(run.Deaths[^1].Time, Is.EqualTo(On(dies, part)).Within(0.2f));
    }

    [Test]
    public void ATankTakesAllOfThem()
        => Assert.That(WithoutTheir(M12sPart.IdyllicDream, 268.9f, 273.5f, MainTank).Deaths.Select(d => d.Role), Is.EqualTo(new[] { MainTank }));

    // Lindwurm's second head has nobody but M1 once a tank is down.
    [Test]
    public void AHeadWithoutATankKillsToo()
    {
        var run = WithoutTheir(M12sPart.MortalSlayer, 6.9f, 11f, OffTank);
        Assert.That(run.Deaths.Skip(1).Select(d => (d.Role, d.ActionId)), Is.EqualTo(new[] { (MeleeDpsA, (uint?)ActionId.LindwurmAutoAttack) }), run.ToString);
    }

    private static ScenarioRun WithoutTheir(M12sPart start, float at, float until, params PartyRole[] tanks) => Play(start, Na, 1, until, p =>
    {
        if (!p.Crossed(On(at, start))) return;
        foreach (var tank in tanks) p.Member(tank)!.Die(NegativeRun.TheEnvironment);
    });

    private static ScenarioRun Play(M12sPart start, int strat, int seed, float until, Action<ScenarioProbe> probe) => ScenarioRun.Execute(Fight(start), strat, Seed(seed), new ScenarioRunOptions
    {
        Start = StartAt(start), StopAt = On(until, start), Probe = probe, PacketSpawnFrames = (10, 10), WriteArtifactsOnFailure = false,
    });
}
