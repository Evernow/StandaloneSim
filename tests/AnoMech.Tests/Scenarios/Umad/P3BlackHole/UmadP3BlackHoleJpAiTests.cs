using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Umad.P3BlackHole;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

// JP's first set: Attack 1 holds the first tether on its counter-clockwise side, then takes the hole
// counter-clockwise of it while Attack 2 takes the one opposite, wherever Kefka stands. Over every
// place he and the first hole can be.
public class UmadP3BlackHoleJpAiTests
{
    private const int Jp = 3;
    private const float FirstShot = 32.2f, SecondShot = 39.25f, AfterTheFirstSet = 39.35f, AfterTheSecondSet = 76f;

    private static readonly Direction[] Holes = [Direction.N, Direction.E, Direction.S, Direction.W];

    [Test]
    public void TheFirstSetGoesByTheFirstHoleNotByKefka([ValueSource(nameof(Holes))] Direction hole)
    {
        Assert.Multiple(() =>
        {
            foreach (var kefka in Direction.All)
            {
                var (first, second) = (new List<Held>(), new List<Held>());
                var run = Play(hole, kefka, MainTank, stopAt: 41f, p =>
                {
                    if (p.Crossed(FirstShot)) first.AddRange(Tethers(p));
                    if (p.Crossed(SecondShot)) second.AddRange(Tethers(p));
                });
                var layout = $"first hole {hole.Name()}, Kefka {kefka.Name()}";
                Assert.That(run.Passed, Is.True, () => $"{layout}: {run}");
                Assert.That(first.Select(h => (h.Hole.Name(), h.Sign, h.Side)), Is.EqualTo(new[] { (hole.Name(), (Sign?)Sign.Attack1, -1) }), $"{layout}: the first tether");
                Assert.That(second.Select(h => (h.Hole.Name(), h.Sign, h.Side)), Is.EquivalentTo(new[]
                {
                    (hole.Rotate(-2).Name(), (Sign?)Sign.Attack1, 1), (hole.Flip().Name(), (Sign?)Sign.Attack2, 1),
                }), $"{layout}: the second pair");
            }
        });
    }

    // A player who marks themselves and plays that rule, the rest bots: nobody dies through the second set.
    [Test]
    public void APlayerPlaysTheFirstSetByTheJpRule([Values(Sign.Attack1, Sign.Attack2)] Sign sign, [ValueSource(nameof(Holes))] Direction hole)
    {
        Assert.Multiple(() =>
        {
            foreach (var kefka in Direction.All)
            {
                var player = new JpPlayer(sign, hole);
                var run = Play(hole, kefka, MeleeDpsA, AfterTheSecondSet, player.Frame, new Takeover(8.4f, null));
                Assert.That(player.Marked, Is.EqualTo(sign), "the player's own press");
                Assert.That(run.Passed, Is.True, () => $"{sign}, first hole {hole.Name()}, Kefka {kefka.Name()}: {run}");
            }
        });
    }

    private sealed class JpPlayer(Sign sign, Direction firstHole)
    {
        public Sign? Marked { get; private set; }

        public void Frame(ScenarioProbe p)
        {
            var me = p.Member(MeleeDpsA)!;
            if (Marked is null && p.Time > 8.6f && PlayerMacro.NextFree(Sign.Attack1, Sign.Attack2, Sign.Attack3) == sign)
            {
                PlayerMacro.Press(me, sign);
                Marked = sign;
            }
            var hole = p.Time switch
            {
                > 26.3f and < 32.3f when sign == Sign.Attack1 => firstHole,
                > 32.5f and < AfterTheFirstSet => sign == Sign.Attack1 ? firstHole.Rotate(-2) : firstHole.Flip(),
                _ => null,
            };
            if (p.Crossed(AfterTheFirstSet)) DebugBotControl.Enabled = true;
            if (p.Time >= AfterTheFirstSet) return;
            if (hole is null)
            {
                me.SetPosition(p.Member(MeleeDpsB)!.Position);
                return;
            }
            if (Tethers(p).FirstOrDefault(t => t.Hole.Name() == hole.Name()) is not { } tether) return;
            // Into the line near the hole until it takes, then round to hold it.
            var side = ReferenceEquals(hole, firstHole) ? -1 : 1;
            me.SetPosition(tether.Tether.B == me
                ? Step(me.Position, hole.RotateRad(side * MathF.PI / 3f).Apply(new Vector3(0, 0, -11f)))
                : Vector3.Lerp(tether.Tether.A!.Position, tether.Tether.B!.Position, 0.3f));
        }

        private static Vector3 Step(Vector3 from, Vector3 to)
            => Vector3.Distance(from, to) < 0.1f ? to : from + Vector3.Normalize(to - from) * 0.1f;
    }

    // Side: 1 with the holder clockwise of the hole, -1 counter-clockwise.
    private sealed record Held(SimTether Tether, Direction Hole, Sign? Sign, int Side);

    private static List<Held> Tethers(ScenarioProbe p)
        => p.World.Children.OfType<SimTether>()
            .Where(t => t is { IsActive: true, TetherId: AnoMech.Scenarios.Umad.UmadConstants.TetherId.GrabbyTether, A: not null, B: not null })
            .Select(t =>
            {
                var (a, b) = (t.A!.Position, t.B!.Position);
                return new Held(t, Direction.Snap(a), p.World.Party.SignOn(t.B), MathF.Sign(a.X * b.Z - a.Z * b.X));
            }).ToList();

    // `hole`: where the first tether comes from.
    private static ScenarioRun Play(Direction hole, Direction kefka, PartyRole role, float stopAt, Action<ScenarioProbe> probe, params Takeover[] takeovers)
        => ScenarioRun.Execute(typeof(UmadP3BlackHoleScenario), Jp, seed: 1, new ScenarioRunOptions
        {
            PlayerRole = role,
            StopAt = stopAt,
            Probe = probe,
            Takeovers = takeovers,
            Overrides = o =>
            {
                var overrides = (UmadP3BlackHoleStateOverrides)o;
                UmadP3BlackHoleScenarioTests.Pin(overrides);
                overrides.KefkaPositions[0] = kefka;
                overrides.BlackHoleDirections[0] = hole.Rotate(2);
            },
        });
}
