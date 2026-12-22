using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Umad.P3BlackHole;
using static AnoMech.Core.Game.Party.PartyRole;
using Umad = AnoMech.Scenarios.Umad.UmadConstants;

namespace AnoMech.Tests;

// Who the Decisive Battle leaves on each boss. NA and LPDU send MT, H1 and the melees to Chaos; JP
// sends OT, H2 and the melees, so its MT holds Exdeath.
public class UmadP3BlackHoleBossSidesTests
{
    private const int Dsa = 0, Sda = 1, Lpdu = 2, Jp = 3;

    [TestCase(Dsa, MainTank, RegenHealer)]
    [TestCase(Sda, MainTank, RegenHealer)]
    [TestCase(Lpdu, MainTank, RegenHealer)]
    [TestCase(Jp, OffTank, ShieldHealer)]
    public void EachBossKeepsToItsOwnFour(int strat, PartyRole chaosTank, PartyRole chaosHealer)
    {
        var shown = ShownRun.Execute(typeof(UmadP3BlackHoleScenario), strat, Random.Shared.Next());
        var exdeathTank = chaosTank == MainTank ? OffTank : MainTank;
        PartyRole[] chaosSide = [chaosTank, chaosHealer, MeleeDpsA, MeleeDpsB];

        Assert.That(shown.Run.Passed, Is.True, shown.Run.ToString);
        Assert.Multiple(() =>
        {
            Assert.That(Wearers(shown, Umad.StatusId.EpicHero), Is.EquivalentTo(chaosSide), "Epic Hero");
            Assert.That(Wearers(shown, Umad.StatusId.FatedHero), Is.EquivalentTo(PerRole.All.Except(chaosSide)), "Fated Hero");
            Assert.That(HitBy(shown, Umad.ActionId.AutoAttack1, until: 160f), Is.EqualTo(new[] { chaosTank }), "Chaos's auto-attacks");
            Assert.That(HitBy(shown, Umad.ActionId.AutoAttack2, until: 150f), Is.EqualTo(new[] { exdeathTank }), "Exdeath's auto-attacks");
        });
    }

    // A tank who walks off to the wall takes their own boss along and leaves the other one.
    [Test]
    public void ATankPullsTheirOwnBoss([Values(Dsa, Jp)] int strat, [Values(MainTank, OffTank)] PartyRole tank)
    {
        var wall = new Vector2(0f, -15f);
        float chaos = 0f, exdeath = 0f;
        ScenarioRun.Execute(typeof(UmadP3BlackHoleScenario), strat, seed: 1, new ScenarioRunOptions
        {
            PlayerRole = tank,
            StopAt = 13f,
            Takeovers = [new Takeover(7.5f, wall)],
            Probe = p =>
            {
                if (p.Crossed(12.5f)) (chaos, exdeath) = (Away(p, Umad.BNpcBaseId.ChaosP3), Away(p, Umad.BNpcBaseId.Exdeath));
            },
        });

        var holdsChaos = tank == (strat == Jp ? OffTank : MainTank);
        var (own, other) = holdsChaos ? (chaos, exdeath) : (exdeath, chaos);
        Assert.That(own, Is.LessThan(other - 5f), $"Chaos ends {chaos:F1} y from {tank}, Exdeath {exdeath:F1} y");

        float Away(ScenarioProbe p, uint boss)
        {
            var at = p.World.Children.OfType<SimEnemy>().Single(e => e.IsActive && e.BNpcBaseId == boss).Position;
            return Vector2.Distance(new Vector2(at.X, at.Z), wall);
        }
    }

    // Each Damning Edict and Thunder III stops its boss, which then turns back to the tank it had.
    [Test]
    public void EachBossTurnsBackToItsTankAfterItsCast([Values(Dsa, Sda, Lpdu, Jp)] int strat)
    {
        (float From, float To)[] stretches = [(53f, 72.5f), (88.5f, 113f)];
        var faced = stretches.SelectMany(s => new[] { Umad.BNpcBaseId.ChaosP3, Umad.BNpcBaseId.Exdeath }, (s, boss) => (s, boss)).ToDictionary(k => k, _ => new List<PartyRole>());
        foreach (var seed in Enumerable.Range(1, 5))
            ScenarioRun.Execute(typeof(UmadP3BlackHoleScenario), strat, seed, new ScenarioRunOptions
            {
                StopAt = 113f,
                Probe = p =>
                {
                    var (mainTank, offTank) = (p.Member(MainTank)!.Position, p.Member(OffTank)!.Position);
                    if (Vector3.Distance(mainTank, offTank) < 8f) return;
                    foreach (var ((stretch, boss), tanks) in faced)
                    {
                        if (p.Time < stretch.From || p.Time > stretch.To) continue;
                        var enemy = p.World.Children.OfType<SimEnemy>().Single(e => e.IsActive && e.BNpcBaseId == boss);
                        tanks.Add(Off(enemy, mainTank) < Off(enemy, offTank) ? MainTank : OffTank);
                    }
                },
            });

        var (chaosTank, exdeathTank) = strat == Jp ? (OffTank, MainTank) : (MainTank, OffTank);
        Assert.Multiple(() =>
        {
            foreach (var ((stretch, boss), tanks) in faced)
            {
                var own = boss == Umad.BNpcBaseId.ChaosP3 ? chaosTank : exdeathTank;
                Assert.That(tanks, Has.Count.GreaterThan(300), $"frames with the tanks apart, {stretch.From}-{stretch.To}s");
                Assert.That(tanks.Count(t => t == own) / (float)tanks.Count, Is.GreaterThan(0.95f),
                    $"{(boss == Umad.BNpcBaseId.ChaosP3 ? "Chaos" : "Exdeath")} facing {own}, {stretch.From}-{stretch.To}s");
            }
        });

        static float Off(SimEnemy boss, Vector3 tank)
        {
            var facing = new Vector2(MathF.Sin(boss.Rotation), MathF.Cos(boss.Rotation));
            var toTank = Vector2.Normalize(new Vector2(tank.X - boss.Position.X, tank.Z - boss.Position.Z));
            return 1f - Vector2.Dot(facing, toTank);
        }
    }

    // Implosion goes off from where Chaos's tank parks it, 45 degrees round from Kefka.
    [Test]
    public void ChaossTankParksItForImplosion([Values(Dsa, Jp)] int strat, [Range(0, 7)] int kefka)
    {
        var spot = Direction.All[kefka].Rotate(1).Apply(new Vector3(0f, 0f, -5f));
        float mainTank = 0f, offTank = 0f;
        var run = ScenarioRun.Execute(typeof(UmadP3BlackHoleScenario), strat, seed: 1, new ScenarioRunOptions
        {
            StopAt = 122f,
            Overrides = o =>
            {
                var overrides = (UmadP3BlackHoleStateOverrides)o;
                UmadP3BlackHoleScenarioTests.Pin(overrides);
                overrides.KefkaPositions[3] = Direction.All[kefka];
            },
            Probe = p =>
            {
                if (p.Crossed(113.3f)) (mainTank, offTank) = (Away(p, MainTank), Away(p, OffTank));
            },
        });

        Assert.That(run.Passed, Is.True, run.ToString);
        var (chaosTank, exdeathTank) = strat == Jp ? (offTank, mainTank) : (mainTank, offTank);
        Assert.That(chaosTank, Is.LessThan(1f), "Chaos's tank at the spot");
        Assert.That(exdeathTank, Is.GreaterThan(3f), "Exdeath's tank elsewhere");

        float Away(ScenarioProbe p, PartyRole role) => Vector3.Distance(p.Member(role)!.Position with { Y = 0f }, spot);
    }

    // Third in Line holds the last tethers before Implosion, and still goes to park Chaos after them.
    [Test]
    public void JpsChaosTankParksItWhicheverLineTheyHad([Values(1, 2, 3)] int line)
    {
        Assert.Multiple(() =>
        {
            foreach (var seed in Enumerable.Range(1, 12))
            {
                UmadP3BlackHoleState? state = null;
                Vector3 tank = default;
                var run = ScenarioRun.Execute(typeof(UmadP3BlackHoleScenario), Jp, seed, new ScenarioRunOptions
                {
                    StopAt = 122f,
                    Overrides = o => ((UmadP3BlackHoleStateOverrides)o).LineNumber[OffTank] = line,
                    Probe = p =>
                    {
                        if (!p.Crossed(113.3f)) return;
                        state = p.Game.Catalog.Scenarios.OfType<UmadP3BlackHoleScenario>().Single().LastState;
                        tank = p.Member(OffTank)!.Position with { Y = 0f };
                    },
                });
                Assert.That(run.Passed, Is.True, run.ToString);
                var spot = state!.KefkaPosition[3].Rotate(1).Apply(new Vector3(0f, 0f, -5f));
                Assert.That(Vector3.Distance(tank, spot), Is.LessThan(1f), $"seed {seed}: the tank from the parking spot");
            }
        });
    }

    private static PartyRole?[] Wearers(ShownRun shown, ushort status)
        => shown.Of("status_gain", status).Select(r => shown.SeatOf(r["actor"])).Distinct().ToArray();

    private static PartyRole?[] HitBy(ShownRun shown, uint action, float until)
        => shown.Of("ability", action).Where(r => ShownRun.Time(r) < until).SelectMany(ShownRun.Hits).Select(shown.SeatOf).Distinct().ToArray();
}
