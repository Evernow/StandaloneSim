using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Umad.P1TeleTrouncing;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

// LPDU's Mystery Magic, where its slides put everyone, over all four pairs of real lines and whichever
// role was teleported. (1, false) and (0, true) are the two pairs the slides draw; the other two are
// their mirror images across the north-south line.
public class UmadP1TeleTrouncingLpduAiTests
{
    private const int Lpdu = 1;
    private const float FireAt = 42.1f;
    private const float FireRadius = 5f;

    private static readonly (int Offset, bool Flipped)[] LinePairs = [(1, false), (0, true), (0, false), (1, true)];

    private static IEnumerable<TestCaseData> Variants()
        => from lines in LinePairs from dpsTeleported in new[] { true, false } select new TestCaseData(lines.Offset, lines.Flipped, dpsTeleported);

    // Both stacks beside the boss on its safe strip, DPS at the north end and supports at the south.
    [TestCaseSource(nameof(Variants))]
    public void BothStacksStandBesideTheBossOnItsSafeStrip(int offset, bool flipped, bool dpsTeleported)
    {
        var (dps, supports) = StackSlide(offset, flipped);
        var (run, spots) = Play(offset, flipped, dpsTeleported, stack: true);
        Assert.That(run.Passed, Is.True, run.ToString);
        Assert.Multiple(() =>
        {
            foreach (var role in PerRole.All)
                Assert.That(Vector2.Distance(spots[role], role.IsDps() ? dps : supports), Is.LessThan(3f), $"{role} at {spots[role]}");
        });
    }

    private static (Vector2 Dps, Vector2 Supports) StackSlide(int offset, bool flipped) => (offset, flipped) switch
    {
        (1, false) => (new(2.8f, -5.3f), new(-5.3f, 4.2f)),
        (0, true) => (new(-5.5f, -3.1f), new(2.5f, 8.3f)),
        (0, false) => (new(5.5f, -3.1f), new(-2.5f, 8.3f)),
        _ => (new(-2.8f, -5.3f), new(5.3f, 4.2f)),
    };

    // M1 NW, M2 NE, MT SW, OT SE close to the boss, except whoever's corner a line hits: under the
    // boss. Healers and ranged far out, on the side they slept or landed on, nobody in another's fire.
    [TestCaseSource(nameof(Variants))]
    public void TheSpreadKeepsItsCornersAndItsWallSides(int offset, bool flipped, bool dpsTeleported)
    {
        var (run, spots) = Play(offset, flipped, dpsTeleported, stack: false);
        Assert.That(run.Passed, Is.True, run.ToString);
        var underTheBoss = (offset, flipped) switch { (1, false) => OffTank, (0, true) => MeleeDpsB, (0, false) => MeleeDpsA, _ => MainTank };
        Assert.Multiple(() =>
        {
            foreach (var (role, corner) in Corners)
                Assert.That(Vector2.Distance(spots[role], role == underTheBoss ? Vector2.Zero : corner), Is.LessThan(2.5f), $"{role} at {spots[role]}");
            foreach (var role in new[] { RegenHealer, ShieldHealer, PhysRangedDps, CasterDps })
            {
                Assert.That(spots[role].Length(), Is.GreaterThan(15f), $"{role} at {spots[role]}");
                Assert.That(Bearing(spots[role], WallSide(role, role.IsDps() == dpsTeleported)), Is.LessThan(50f), $"{role} at {spots[role]}");
            }
            foreach (var role in PerRole.All)
                foreach (var other in PerRole.All.Where(o => o > role))
                    Assert.That(Vector2.Distance(spots[role], spots[other]), Is.GreaterThan(FireRadius), $"{role} and {other}");
        });
    }

    private static readonly (PartyRole Role, Vector2 Corner)[] Corners =
        [(MeleeDpsA, new(-5.5f, -5.5f)), (MeleeDpsB, new(5.5f, -5.5f)), (MainTank, new(-5.5f, 5.5f)), (OffTank, new(5.5f, 5.5f))];

    // A teleported player ends one cardinal clockwise of where they slept or stood.
    private static Vector2 WallSide(PartyRole role, bool teleported)
    {
        Vector2 slept = role switch { PhysRangedDps => new(0, -1), ShieldHealer => new(1, 0), RegenHealer => new(0, 1), _ => new(-1, 0) };
        return teleported ? new(-slept.Y, slept.X) : slept;
    }

    private static float Bearing(Vector2 at, Vector2 from) => MathF.Acos(Vector2.Dot(Vector2.Normalize(at), from)) * 180f / MathF.PI;

    private static readonly Dictionary<PartyRole, Vector2> DpsTeleportedSlide = new()
    {
        [RegenHealer] = new(-0.8f, 18.7f), [ShieldHealer] = new(18.8f, -2.4f), [MeleeDpsA] = new(-5.4f, -5.6f), [MeleeDpsB] = new(4.4f, -6.2f),
        [MainTank] = new(-5.5f, 4.2f), [OffTank] = new(-0.6f, -0.5f), [PhysRangedDps] = new(16.7f, 7.8f), [CasterDps] = new(5.4f, -17.2f),
    };

    private static readonly Dictionary<PartyRole, Vector2> SupportsTeleportedSlide = new()
    {
        [RegenHealer] = new(-13.3f, 12.5f), [ShieldHealer] = new(0.4f, 18.3f), [MeleeDpsA] = new(-5.2f, -5.5f), [MeleeDpsB] = new(4.5f, -6.2f),
        [MainTank] = new(-5.6f, 4.7f), [OffTank] = new(-0.2f, -0.2f), [PhysRangedDps] = new(4.4f, -16.6f), [CasterDps] = new(-17.5f, 6.9f),
    };

    // A player on the slide's own spot for their role, the rest bots: nobody is hit.
    [Test]
    public void APlayerOnTheSlidesSpreadSpotLives([Values(true, false)] bool dpsTeleported,
        [Values(MainTank, OffTank, RegenHealer, ShieldHealer, MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps)] PartyRole role)
    {
        var at = (dpsTeleported ? DpsTeleportedSlide : SupportsTeleportedSlide)[role];
        var (run, _) = Play(1, false, dpsTeleported, stack: false, new Takeover(40f, at, 0f), role);
        Assert.That(run.Passed, Is.True, run.ToString);
    }

    [Test]
    public void APlayerOnTheSlidesStackSpotLives([ValueSource(nameof(LinePairs))] (int Offset, bool Flipped) lines, [Values(OffTank, MeleeDpsB)] PartyRole role)
    {
        var (dps, supports) = StackSlide(lines.Offset, lines.Flipped);
        var (run, _) = Play(lines.Offset, lines.Flipped, dpsTeleported: false, stack: true, new Takeover(40f, role.IsDps() ? dps : supports, 0f), role);
        Assert.That(run.Passed, Is.True, run.ToString);
    }

    private static (ScenarioRun Run, Dictionary<PartyRole, Vector2> Spots) Play(int offset, bool flipped, bool dpsTeleported, bool stack,
        Takeover? player = null, PartyRole role = MainTank)
    {
        var spots = new Dictionary<PartyRole, Vector2>();
        var run = ScenarioRun.Execute(typeof(UmadP1TeleTrouncingScenario), Lpdu, seed: 1, new ScenarioRunOptions
        {
            PlayerRole = role,
            Takeovers = player is null ? [] : [player],
            Overrides = o =>
            {
                var overrides = (UmadP1TeleTrouncingStateOverrides)o;
                overrides.ThunderRealOffset = offset;
                overrides.ThunderOrientationFlipped = flipped;
                overrides.DpsGetsConfused = dpsTeleported;
                overrides.FireIsStack = stack;
                overrides.GazeInverted = false;
            },
            Probe = p =>
            {
                if (p.Crossed(FireAt))
                    foreach (var r in PerRole.All) spots[r] = new Vector2(p.Member(r)!.Position.X, p.Member(r)!.Position.Z);
            },
        });
        return (run, spots);
    }
}
