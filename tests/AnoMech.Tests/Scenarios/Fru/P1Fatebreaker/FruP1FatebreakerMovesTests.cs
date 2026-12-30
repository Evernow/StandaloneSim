using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Tests;

// Where the Fatebreaker goes, when he turns and when he stands still, as his model shows it. Times are the phase's own:
// seconds from the first Cyclonic Break's cast.
public class FruP1FatebreakerMovesTests
{
    // In the game's own coordinates.
    private static readonly Vector2 Middle = new(100f);

    private readonly record struct Seen(float Time, Vector2 At, float Facing);

    // His own hitbox, theirs, and what he closes to.
    private const float InReach = 7.5f;

    private static float On(float time, P1Practice start) => time + FruP1FatebreakerState.FirstCastAfterPull - FruP1FatebreakerSettings.Of(start).Start;

    private static FakeCharacter? Model(SimCharacter? who) => who is null ? null : ((FakeBattleCharas)Natives.BattleCharas).Find(who.EntityId);
    private static SimEnemy? Boss(ScenarioProbe p) => p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.Fatebreaker);
    private static Vector2 Flat(Vector3 at) => new(at.X, at.Z);
    private static Vector2 Shown(FakeCharacter model) => Flat(model.Position) - Middle;
    private static float Degrees(float radians) => radians * 180f / MathF.PI;
    private static float Between(float a, float b) => MathF.Abs(MathF.IEEERemainder(a - b, 360f));

    // The tank walks from place to place at a run; nobody dies of it.
    private static List<Seen> WithTheTankAt(P1Practice start, float until, Func<float, Vector2> tank, int seed = 1)
    {
        var seen = new List<Seen>();
        WalkedModel? model = null;
        ScenarioRun.Execute(typeof(FruP1FatebreakerScenario), 0, seed, new ScenarioRunOptions
        {
            PlayerRole = MainTank, GodMode = true, WriteArtifactsOnFailure = false, PacketSpawnFrames = (10, 10), StopAt = On(until, start),
            Start = new StartPick((int)start, AfterStart.Stop), Takeovers = [new Takeover(0f, null)],
            Probe = p =>
            {
                var time = p.Time - On(0f, start);
                var me = p.Member(MainTank)!;
                var way = tank(time) - Flat(me.Position);
                var step = MathF.Min(way.Length(), 6f * ScenarioRun.FrameSeconds);
                if (step > 0.001f && !Natives.PlayerInput.MovementHeld) me.SetPosition(me.Position + new Vector3(way.X, 0f, way.Y) / way.Length() * step);
                if (Boss(p) is not { PacketSpawnPending: false } him) return;
                model ??= new WalkedModel((FakeBattleCharas)Natives.BattleCharas, him.EntityId);
                model.Frame(ScenarioRun.FrameSeconds);
                seen.Add(new Seen(time, model.At - Middle, Degrees(model.Facing)));
            },
        });
        return seen;
    }

    // He leaps to the middle and keeps facing the way he leapt, so the tank who leaves him south of it has him face north.
    [TestCase(0f, 8.1f, 180f)]
    [TestCase(0f, 7.8f, 180f)]
    [TestCase(0f, 7f, 0f)]
    [TestCase(9f, 0f, null)]
    [TestCase(-9f, 0f, null)]
    public void HeFacesTheWayHeLeapt(float x, float z, float? faces)
    {
        var seen = WithTheTankAt(P1Practice.CyclonicBreak, 23.4f, _ => new(x, z));
        // Before the other tank takes him.
        var stopped = seen.Last(s => s.Time < 11f);
        var from = seen.Last(s => s.Time < 21f).At;
        Assert.Multiple(() =>
        {
            Assert.That(Vector2.Distance(stopped.At, new(x, z)), Is.InRange(InReach - (x == 0f ? 0.1f : 1f), InReach + 0.1f), "stops as soon as he can reach them");
            Assert.That(Between(stopped.Facing, Degrees(MathF.Atan2(x - stopped.At.X, z - stopped.At.Y))), Is.LessThan(3f), "facing them");
            foreach (var after in seen.Where(s => s.Time > 22.3f))
            {
                Assert.That(after.At.Length(), Is.LessThan(0.1f), $"in the middle at {after.Time:F1}");
                Assert.That(Between(after.Facing, faces ?? Degrees(MathF.Atan2(-from.X, -from.Y))), Is.LessThan(4f), $"faces {after.Facing:F0} at {after.Time:F1}");
            }
        });
    }

    [TestCase(7.3f, 0f)]
    [TestCase(9f, 1.5f)]
    public void HeWalksOnlyAfterATankHeCannotReach(float away, float walks)
    {
        var seen = WithTheTankAt(P1Practice.FallOfFaith, 85f, _ => new(0f, -away));
        Assert.That(seen[^1].At.Length(), Is.EqualTo(walks).Within(0.1f));
    }

    private static readonly (float From, float To)[] Turns =
        [(-7.1f, 0f), (11.97f, 21.1f), (23.6f, 23.7f), (81.4f, 85.4f), (95.2f, 95.4f), (100.4f, 109.5f), (116.7f, 125.5f), (128f, 128.1f), (138.6f, 143.8f)];
    private static readonly (float From, float To)[] Walks =
        [(-7.1f, 0f), (19.36f, 22f), (81.4f, 85.4f), (98.3f, 98.5f), (107f, 109.5f), (116.7f, 118f), (126.3f, 126.5f), (138.6f, 143.8f)];

    // With the tank circling him the whole time. How far a turn lags behind is a packet's wait.
    [Test]
    public void HeStandsStillThroughHisCasts()
    {
        const float lag = 0.4f;
        List<string> wrong = [];
        // Whoever he is on by then may be the other tank, who stands still.
        bool turned = false, tracked = false;
        for (var seed = 1; seed <= 3; seed++)
        {
            var seen = WithTheTankAt(P1Practice.WholePhase, 150f, time =>
            {
                var (sin, cos) = MathF.SinCos(time * 0.55f);
                return new Vector2(sin, cos) * 8.5f;
            }, seed);
            foreach (var (a, b) in seen.Zip(seen.Skip(1)))
            {
                if (a.Time is > 27f and < 73f) continue;
                var turns = Between(a.Facing, b.Facing) > 0.5f;
                if (turns && !Turns.Any(t => b.Time >= t.From && b.Time <= t.To + lag)) wrong.Add($"turns at {b.Time:F1}");
                if (Vector2.Distance(a.At, b.At) > 0.01f && !Walks.Any(t => b.Time >= t.From && b.Time <= t.To + lag)) wrong.Add($"walks at {b.Time:F1}");
                turned |= turns && b.Time is > 101f and < 107f;
                tracked |= turns && b.Time is > 13f and < 16.9f;
            }
        }
        Assert.That(wrong.Distinct(), Is.Empty);
        Assert.That(turned, "turns with the tank once Fall of Faith's first is done");
        Assert.That(tracked, "turns with the tank through Powder Mark Trail");
    }

    // Him or an image of his, wherever the six stood when they went up: he comes down right in front of them and stays there.
    [Test]
    public void EveryChargeEndsInFrontOfItsTarget([Values(0, 1, 2)] int strat, [Values(1, 2, 3)] int seed)
    {
        (float Hits, bool Himself)[] charges = [(71.47f, false), (98.66f, true), (101.69f, false), (104.21f, false), (106.71f, false)];
        List<string> wrong = [];
        Dictionary<SimCharacter, float> upSince = [];
        var checkedAt = 0;
        ScenarioRun.Execute(typeof(FruP1FatebreakerScenario), strat, seed, new ScenarioRunOptions
        {
            WriteArtifactsOnFailure = false, PacketSpawnFrames = (10, 10), StopAt = On(110f, P1Practice.WholePhase),
            Probe = p =>
            {
                foreach (var member in p.World.Party.ActiveMembers())
                {
                    if (!member.HasStatus(StatusId.FloatingFetters)) upSince.Remove(member);
                    else upSince.TryAdd(member, p.Time - On(0f, P1Practice.WholePhase));
                }
                foreach (var (hits, himself) in charges)
                    foreach (var later in new[] { 0f, 0.5f })
                    {
                        if (!p.Crossed(On(hits + later, P1Practice.WholePhase))) continue;
                        var from = p.World.Children.OfType<SimEnemy>().Where(e => e.IsActive && e.BNpcBaseId == (himself ? BNpcBaseId.Fatebreaker : BNpcBaseId.FatebreakersImage)).Select(Model).OfType<FakeCharacter>()
                            .Select(m => (At: Shown(m), m.Rotation)).ToList();
                        // The next one is up by then too.
                        var charged = upSince.Where(up => hits - up.Value is > 2.5f and < 3.5f).Select(up => up.Key).ToList();
                        if (charged.Count == 0) wrong.Add($"nobody is up at {hits + later:F1}");
                        foreach (var target in charged)
                        {
                            checkedAt++;
                            if (!from.Any(f => MathF.Abs(Vector2.Distance(f.At, Flat(target.Position)) - 5.5f) < 0.15f && Between(Degrees(f.Rotation), Degrees(MathF.Atan2(target.Position.X - f.At.X, target.Position.Z - f.At.Y))) < 3f))
                                wrong.Add($"{((ISimPartyMember)target).Role} at {hits + later:F1}: {string.Join(", ", from.Select(f => $"{Vector2.Distance(f.At, Flat(target.Position)):F1}"))}");
                        }
                    }
            },
        });
        Assert.That(wrong, Is.Empty);
        Assert.That(checkedAt, Is.EqualTo(12));
    }

    // The bots' tank leaves him a little south of the middle, as most do.
    [Test]
    public void TheBotTankHasHimFaceNorthAfterTheLeap([Values(0, 1, 2)] int strat)
    {
        var south = 0;
        const int runs = 12;
        for (var seed = 1; seed <= runs; seed++)
        {
            var (before, after) = (Vector2.Zero, 0f);
            ScenarioRun.Execute(typeof(FruP1FatebreakerScenario), strat, seed, new ScenarioRunOptions
            {
                WriteArtifactsOnFailure = false, PacketSpawnFrames = (10, 10), StopAt = On(23f, P1Practice.WholePhase),
                Probe = p =>
                {
                    if (p.Crossed(On(20.9f, P1Practice.WholePhase))) before = Shown(Model(Boss(p))!);
                    if (p.Crossed(On(22.6f, P1Practice.WholePhase))) after = Degrees(Model(Boss(p))!.Rotation);
                },
            });
            TestContext.Out.WriteLine($"{seed}: from {before.X:F2}, {before.Y:F2}, faces {after:F0}");
            Assert.That(before.Length(), Is.LessThan(1f));
            if (Between(after, 180f) < 60f) south++;
        }
        Assert.That(south, Is.GreaterThanOrEqualTo(runs - 1));
    }

    [Test]
    public void HisDefeatChangesNothingAroundThem()
    {
        IReadOnlyList<(float At, IReadOnlyDictionary<string, string> Look)> looks = [];
        float? died = null;
        ScenarioRun.Execute(typeof(FruP1FatebreakerScenario), 0, 1, new ScenarioRunOptions
        {
            WriteArtifactsOnFailure = false, Start = new StartPick((int)P1Practice.LastTowers, AfterStart.Stop), Finished = game => looks = [.. game.Arena.History],
            Probe = p =>
            {
                if (Boss(p) is { Dead: true }) died ??= ((FakeBattleCharas)Natives.BattleCharas).Timeline.Clock();
            },
        });
        Assert.That(died, Is.Not.Null);
        Assert.That(looks.Where(l => l.At >= died - 0.1f), Is.Empty);
    }
}
