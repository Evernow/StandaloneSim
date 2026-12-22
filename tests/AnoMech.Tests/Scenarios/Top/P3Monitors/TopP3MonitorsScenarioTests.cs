using System.Globalization;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Top.P3Monitors;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Top.TopConstants;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

// Omega's monitor fires right (east); M1, OT and R hold monitors firing right, left and right of
// their own facing. At 20.07 the eight spreads land on this layout:
//
//   Omega (0,0) faces north and takes M1 (9.6,-8.5) and OT (9.6,8.5), the two east of it.
//   M1 faces west, cleaving north: RH (-1.4,-18.3) and C (-8,-12).
//   OT faces west, cleaving south: R (-9.9,11.6) and SH (-1.7,18.3).
//   R faces south, cleaving west: MT (-16.5,-4.2) and M2 (-16.8,5).
//
// A spread on someone already hit kills at its result, 20.71. A run pauses 5s after its first death.
public class TopP3MonitorsScenarioTests
{
    // LPDU's line from the north, and its spots with Omega's monitor firing west, mirrored when it fires
    // east: the monitors in line order take the NE, NW and SW waymarks, the other five N1 to N5.
    private static readonly PartyRole[] LpduLine =
        [RegenHealer, ShieldHealer, MainTank, OffTank, MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps];
    private static readonly Vector2[] LpduMonitorSpots = [new(9.9f, -12.2f), new(-9.8f, -8.4f), new(-9.9f, 9f)];
    private static readonly Vector2[] LpduOtherSpots = [new(1.9f, -16.5f), new(13.3f, -4.5f), new(13.5f, 4.8f), new(6f, 10.9f), new(2.1f, 17.9f)];
    // Closer than any two of them stand to each other's middle.
    private const float LpduSpotReach = 3.9f;

    [Test]
    public void LpduLineSendsEveryMonitorTripleToItsSpots([Values(MonitorCleave.Left, MonitorCleave.Right)] MonitorCleave omega)
    {
        const int lpdu = 2;
        var wrong = new List<string>();
        for (var a = 0; a < 6; a++)
        for (var b = a + 1; b < 7; b++)
        for (var c = b + 1; c < 8; c++)
        {
            PartyRole[] monitors = [LpduLine[a], LpduLine[b], LpduLine[c]];
            var at = new Dictionary<PartyRole, Vector2>();
            var run = ScenarioRun.Execute(typeof(TopP3MonitorsScenario), lpdu, seed: 1, new ScenarioRunOptions
            {
                PlayerRole = CasterDps,
                StopAt = 22f,
                WriteArtifactsOnFailure = false,
                Overrides = o =>
                {
                    var overrides = (TopP3MonitorsStateOverrides)o;
                    overrides.BossSide = omega;
                    overrides.Monitors = monitors;
                },
                Probe = p =>
                {
                    if (!p.Crossed(20f)) return;
                    foreach (var role in PerRole.All)
                        if (p.Member(role) is { } member) at[role] = new Vector2(member.Position.X, member.Position.Z);
                },
            });
            if (!run.Passed) wrong.Add($"{string.Join(" ", monitors)}: {run}");
            var others = LpduLine.Except(monitors).ToArray();
            foreach (var (role, spot) in monitors.Zip(LpduMonitorSpots).Concat(others.Zip(LpduOtherSpots)))
            {
                var expected = omega == MonitorCleave.Left ? spot : spot with { X = -spot.X };
                if (Vector2.Distance(at[role], expected) > LpduSpotReach)
                    wrong.Add($"{string.Join(" ", monitors)} monitoring: {role} at {at[role]}, expected {expected}");
            }
        }
        Assert.That(wrong, Is.Empty);
    }

    private static readonly Vector2 OutsideArena = new(0, 20.5f);

    private static void Pin(TopP3MonitorsStateOverrides o)
    {
        o.BossSide = MonitorCleave.Right;
        o.Monitors = [MeleeDpsA, OffTank, PhysRangedDps];
        o.MonitorSides = [MonitorCleave.Right, MonitorCleave.Left, MonitorCleave.Right];
    }

    private static NegativeRun<TopP3MonitorsScenario> Monitors(PartyRole player, Action<TopP3MonitorsStateOverrides>? tweak = null)
        => Negative<TopP3MonitorsScenario>(player)
            .Overrides<TopP3MonitorsStateOverrides>(o =>
            {
                Pin(o);
                tweak?.Invoke(o);
            });

    [Test]
    public void DiesWalkingIntoWall()
        => Monitors(RegenHealer)
            .TeleportAt(5f, to: OutsideArena)
            .ShouldKill(TheEnvironment, RegenHealer);

    // 2.8y from RH, and still north of M1.
    [Test]
    public void OverlappingMonitorTargetsKillEachOther()
        => Monitors(CasterDps)
            .TeleportAt(19.5f, to: new(-3, -16))
            .ShouldKill(ActionId.OversampledWaveCannonAoe, RegenHealer, CasterDps);

    // 4.6y from R, and still south of OT.
    [Test]
    public void StandingBesideAnotherTargetKillsBoth()
        => Monitors(ShieldHealer)
            .TeleportAt(19.5f, to: new(-6, 14))
            .ShouldKill(ActionId.OversampledWaveCannonAoe, PhysRangedDps, ShieldHealer);

    // Omega takes all three east of it, and R's monitor, with only MT left west of it, takes one
    // more from the other side: someone another monitor already took.
    [Test]
    public void StrayOnOmegasSideKillsSomeone()
        => Monitors(MeleeDpsB)
            .TeleportAt(19.5f, to: new(16, 0))
            .ShouldKillSomeone(ActionId.OversampledWaveCannonAoe);

    // Facing east, M1 cleaves south, where everyone is already another monitor's target.
    [Test]
    public void MonitorFacingTheWrongWayKillsSomeone()
        => Monitors(MeleeDpsA)
            .TeleportAt(19.5f, to: new(9.5f, -8.4f), facing: MathF.PI / 2)
            .ShouldKillSomeone(ActionId.OversampledWaveCannonAoe);

    // Mirrored: Omega fires west, at M1 (-9.6,-8.5), OT (-9.6,8.5) and MT, who left (16.5,-4.2).
    [Test]
    public void StrayOnOmegasLeftSideKillsSomeone()
        => Monitors(MainTank, o => o.BossSide = MonitorCleave.Left)
            .TeleportAt(19.5f, to: new(-16, 0))
            .ShouldKillSomeone(ActionId.OversampledWaveCannonAoe);

    // OT leaves for the west: with only M1 east of it, Omega's monitor takes someone from the other
    // side as well, so all eight spreads still go out.
    [Test]
    public void OmegasMonitorTopsUpToTwoFromTheOtherSide()
    {
        var spreads = 0;
        var run = ScenarioRun.Execute(typeof(TopP3MonitorsScenario), 0, Random.Shared.Next(), new ScenarioRunOptions
        {
            PlayerRole = OffTank,
            StopAt = 20.5f,
            WriteArtifactsOnFailure = false,
            Overrides = o => Pin((TopP3MonitorsStateOverrides)o),
            Takeovers = [new Takeover(19.5f, new Vector2(-4f, 0f))],
            Finished = fake => spreads = fake.Timeline.RunRows.Count(r =>
                r["kind"] == "ability" && r["id"] == ActionId.OversampledWaveCannonAoe.ToString(CultureInfo.InvariantCulture)),
        });

        Assert.That(run.Passed, run.ToString);
        Assert.That(spreads, Is.EqualTo(8));
    }

    // Every seat on the strat, from the conga on, until Omega follows its tank north onto
    // whoever stands there.
    [Test]
    public void BotsNeverStepIntoOmegasHitbox([Values(0, 1)] int strat, [Values(1, 2, 3)] int run)
    {
        var seed = Random.Shared.Next();
        var deepest = float.MaxValue;
        var result = ScenarioRun.Execute(typeof(TopP3MonitorsScenario), strat, seed, new ScenarioRunOptions
        {
            Probe = p =>
            {
                if (p.Time < 6f || p.Time > 23f || Omega(p) is not { } omega) return;
                foreach (var role in PerRole.All)
                    if (p.Member(role) is { } member && member.IsAlive())
                        deepest = MathF.Min(deepest, Vector2.Distance(Flat(member.Position), Flat(omega.Position)) - omega.HitboxRadius);
            },
        });
        Assert.That(result.Passed, result.ToString);
        TestContext.Out.WriteLine($"Closest to the hitbox: {deepest:F2}y outside (seed {seed}).");
        Assert.That(deepest, Is.GreaterThanOrEqualTo(0f).And.LessThan(float.MaxValue), $"how far a seat got inside the hitbox (seed {seed})");
    }

    // It tracks its tank, holds north through its monitor's bar and release, then turns back.
    [Test]
    public void OmegaFiresItsMonitorFacingNorth()
    {
        float[] at = [5f, 19.8f, 20.05f, 23.5f];
        var facing = new Dictionary<float, (float Omega, float ToTank)>();
        var result = ScenarioRun.Execute(typeof(TopP3MonitorsScenario), 0, Random.Shared.Next(), new ScenarioRunOptions
        {
            Overrides = o => Pin((TopP3MonitorsStateOverrides)o),
            Probe = p =>
            {
                foreach (var t in at)
                    if (p.Crossed(t) && Omega(p) is { } omega && p.Member(MainTank) is { } tank)
                        facing[t] = (omega.Rotation, MathF.Atan2(tank.Position.X - omega.Position.X, tank.Position.Z - omega.Position.Z));
            },
        });
        Assert.That(result.Passed, result.ToString);
        Assert.That(facing.Keys, Is.EquivalentTo(at));
        Assert.That(Turn(facing[5f].Omega, facing[5f].ToTank), Is.LessThan(0.05f), "facing its tank in the conga");
        Assert.That(Turn(facing[19.8f].Omega, MathF.PI), Is.LessThan(0.01f), "facing north at the bar's end");
        Assert.That(Turn(facing[20.05f].Omega, MathF.PI), Is.LessThan(0.01f), "facing north after the release");
        Assert.That(Turn(facing[23.5f].Omega, facing[23.5f].ToTank), Is.LessThan(0.1f), "back on its tank");
    }

    private static SimEnemy? Omega(ScenarioProbe p)
        => p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.OmegaFinal);

    private static Vector2 Flat(Vector3 position) => new(position.X, position.Z);

    private static float Turn(float from, float to) => MathF.Abs(MathF.IEEERemainder(to - from, MathF.Tau));
}
