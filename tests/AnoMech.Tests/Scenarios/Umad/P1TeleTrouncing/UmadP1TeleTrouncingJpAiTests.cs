using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Umad.P1TeleTrouncing;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

// The JP strat's own spots around its small boxes, 1 NW, 2 NE, 3 SE, 4 SW, over every pair of real
// lines and whichever role is Confused.
public class UmadP1TeleTrouncingJpAiTests
{
    private const int Jp = 2;

    private static IEnumerable<TestCaseData> Variants()
        => from offset in new[] { 0, 1 } from flipped in new[] { false, true } from dpsConfused in new[] { true, false } select new TestCaseData(offset, flipped, dpsConfused);

    // Supports west of the boss and DPS east, each holder on the outside.
    [Test]
    public void ConfettiStacksSupportsWestAndDpsEast([Values(MainTank, ShieldHealer)] PartyRole support, [Values(MeleeDpsB, PhysRangedDps)] PartyRole dps)
    {
        var (run, spots) = Play(22.7f, o => (o.ConfettiStackSupport, o.ConfettiStackDps) = (support, dps));
        Assert.That(run.Passed, Is.True, run.ToString);
        Assert.Multiple(() =>
        {
            foreach (var role in PerRole.All)
            {
                Assert.That(MathF.Abs(spots[role].Y), Is.LessThan(1.5f), $"{role} at {spots[role]}");
                Assert.That(role.IsDps() ? spots[role].X : -spots[role].X, Is.InRange(3f, 9f), $"{role} at {spots[role]}");
            }
            foreach (var role in PerRole.All.Except([support, dps]))
                Assert.That(MathF.Abs(spots[role].X), Is.LessThan(MathF.Abs(spots[role.IsDps() ? dps : support].X) - 2f), $"{role} inside the holder");
        });
    }

    [TestCase(OffTank, -3.8f)]
    [TestCase(CasterDps, 3.8f)]
    public void APlayerInTheirOwnConfettiStackLives(PartyRole player, float x)
    {
        var (run, _) = Play(22.7f, o => (o.ConfettiStackSupport, o.ConfettiStackDps) = (MainTank, MeleeDpsB), stopAt: 25f, player, new Takeover(20f, new(x, 0f), 0f));
        Assert.That(run.Passed, Is.True, run.ToString);
    }

    // Tanks and melee inside on the diagonals, healers and ranged behind them on the box's number, and
    // the four Confused ride all sixteen arrows from there.
    [Test]
    public void SleepersAndConfusedWaitOnEitherSideOfTheirBoxesInnerArrow([Values(true, false)] bool dpsConfused, [Range(1, 4)] int seed)
    {
        var (run, spots) = Play(28.35f, o => o.DpsGetsConfused = dpsConfused, seed: seed);
        Assert.That(run.Passed, Is.True, run.ToString);
        const float inside = 4f, number = 9.2f;
        (PartyRole Role, Vector2 At)[] expected =
        [
            (MainTank, new(-inside, -inside)), (PhysRangedDps, new(-number, -number)), (OffTank, new(inside, -inside)), (CasterDps, new(number, -number)),
            (MeleeDpsA, new(-inside, inside)), (RegenHealer, new(-number, number)), (MeleeDpsB, new(inside, inside)), (ShieldHealer, new(number, number)),
        ];
        Assert.Multiple(() =>
        {
            foreach (var (role, at) in expected)
                Assert.That(Vector2.Distance(spots[role], at), Is.LessThan(1.2f), $"{role} at {spots[role]}");
        });
    }

    // Melee near 1 (M1), 2 (M2), 3 (OT), 4 (MT); H1 south, H2 east, R1 west, R2 north at the wall,
    // each a step off its spot where a line needs it.
    [TestCaseSource(nameof(Variants))]
    public void TheSpreadPutsTanksSouthAndMeleeNorth(int offset, bool flipped, bool dpsConfused)
    {
        var (run, spots) = Play(42.1f, o => Mystery(o, offset, flipped, dpsConfused, stack: false));
        Assert.That(run.Passed, Is.True, run.ToString);
        (PartyRole Role, Vector2 At)[] near = [(MeleeDpsA, new(-7.7f, -6.9f)), (MeleeDpsB, new(6.9f, -7.3f)), (OffTank, new(6.9f, 7f)), (MainTank, new(-7.7f, 7.2f))];
        (PartyRole Role, Vector2 At)[] wall = [(RegenHealer, new(0, 18.5f)), (ShieldHealer, new(18.6f, 0)), (PhysRangedDps, new(-18.7f, 0)), (CasterDps, new(0, -18.6f))];
        Assert.Multiple(() =>
        {
            foreach (var (role, at) in near) Assert.That(Vector2.Distance(spots[role], at), Is.LessThan(3f), $"{role} at {spots[role]}");
            foreach (var (role, at) in wall) Assert.That(Vector2.Distance(spots[role], at), Is.LessThan(7f), $"{role} at {spots[role]}");
        });
    }

    // DPS by 1, supports between the boss and 3.
    [TestCaseSource(nameof(Variants))]
    public void TheStacksGoToOneAndThree(int offset, bool flipped, bool dpsConfused)
    {
        var (run, spots) = Play(42.1f, o => Mystery(o, offset, flipped, dpsConfused, stack: true));
        Assert.That(run.Passed, Is.True, run.ToString);
        Assert.Multiple(() =>
        {
            foreach (var role in PerRole.All)
            {
                var towardsThree = role.IsDps() ? -spots[role] : spots[role];
                Assert.That(MathF.Min(towardsThree.X, towardsThree.Y), Is.GreaterThan(3f), $"{role} at {spots[role]}");
                Assert.That(towardsThree.Length(), Is.LessThan(13.5f), $"{role} at {spots[role]}");
            }
        });
    }

    private static void Mystery(UmadP1TeleTrouncingStateOverrides o, int offset, bool flipped, bool dpsConfused, bool stack)
        => (o.ThunderRealOffset, o.ThunderOrientationFlipped, o.DpsGetsConfused, o.FireIsStack) = (offset, flipped, dpsConfused, stack);

    private static (ScenarioRun Run, Dictionary<PartyRole, Vector2> Spots) Play(float at, Action<UmadP1TeleTrouncingStateOverrides> pin,
        float? stopAt = null, PartyRole role = MainTank, Takeover? player = null, int seed = 1)
    {
        var spots = new Dictionary<PartyRole, Vector2>();
        var run = ScenarioRun.Execute(typeof(UmadP1TeleTrouncingScenario), Jp, seed, new ScenarioRunOptions
        {
            PlayerRole = role,
            StopAt = stopAt,
            Takeovers = player is null ? [] : [player],
            Overrides = o => pin((UmadP1TeleTrouncingStateOverrides)o),
            Probe = p =>
            {
                if (p.Crossed(at))
                    foreach (var r in PerRole.All) spots[r] = new Vector2(p.Member(r)!.Position.X, p.Member(r)!.Position.Z);
            },
        });
        return (run, spots);
    }
}
