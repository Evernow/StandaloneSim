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
    // LPDU lines up R1 M1 MT H1 H2 OT M2 R2 from the north, so with M1, OT and R monitoring, R is M1,
    // M1 is M2 and OT is M3, and MT H1 H2 M2 C are N1-N5. Omega's monitor firing west: M1 takes the
    // NE waymark cleaving east onto N2 and N3 there, M2 the NW one cleaving north onto M1 and N1,
    // M3 the SW one cleaving south onto N4 and N5, and Omega's takes M2 and M3.
    [Test]
    public void LpduLightPfMonitorsHitEveryoneOnce()
    {
        const int lpdu = 2;
        var at = new Dictionary<PartyRole, Vector2>();
        var run = ScenarioRun.Execute(typeof(TopP3MonitorsScenario), lpdu, seed: 1, new ScenarioRunOptions
        {
            PlayerRole = CasterDps,
            StopAt = 27f,
            Overrides = o =>
            {
                var overrides = (TopP3MonitorsStateOverrides)o;
                Pin(overrides);
                overrides.BossSide = MonitorCleave.Left;
            },
            Probe = p =>
            {
                if (!p.Crossed(20f)) return;
                foreach (var role in PerRole.All)
                    if (p.Member(role) is { } member) at[role] = new Vector2(member.Position.X, member.Position.Z);
            },
        });
        Assert.That(run.Passed, Is.True, run.ToString);
        Assert.Multiple(() =>
        {
            Assert.That(at[PhysRangedDps] is { X: > 5, Y: < -8 }, Is.True, $"R (M1) at {at[PhysRangedDps]} should be on the NE waymark");
            Assert.That(at[MeleeDpsA] is { X: < -5, Y: < -5 }, Is.True, $"M1 (M2) at {at[MeleeDpsA]} should be on the NW waymark");
            Assert.That(at[OffTank] is { X: < -5, Y: > 5 }, Is.True, $"OT (M3) at {at[OffTank]} should be on the SW waymark");
            Assert.That(at[MainTank] is { X: > 0, Y: < -12 }, Is.True, $"MT (N1) at {at[MainTank]} should be north, east of Omega");
            Assert.That(at[RegenHealer] is { X: > 9, Y: < 0 }, Is.True, $"RH (N2) at {at[RegenHealer]} should be east");
            Assert.That(at[ShieldHealer] is { X: > 9, Y: > 0 }, Is.True, $"SH (N3) at {at[ShieldHealer]} should be east");
            Assert.That(at[MeleeDpsB] is { X: > 2, Y: > 6 and < 14 }, Is.True, $"M2 (N4) at {at[MeleeDpsB]} should be south-east near Omega");
            Assert.That(at[CasterDps] is { X: > 0, Y: > 14 }, Is.True, $"C (N5) at {at[CasterDps]} should be at the south wall");
        });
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
