using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Ass;
using static AnoMech.Core.Game.Party.PartyRole;
using ActionId = AnoMech.Scenarios.Ass.AssConstants.ActionId;

namespace AnoMech.Tests;

// The whole of Zeless Gah on one clock, and each later start as the whole fight is by then.
public class AssZelessFightTests
{
    private const float OnTime = 0.1f;
    // What a run starts with is still on its way there.
    private const float Settled = 8f;

    // Every cast bar of the boss, seconds after the pull.
    private static readonly (float At, uint Action)[] Bars =
    [
        (10.3f, ActionId.ShowOfStrength),
        (23.5f, ActionId.InfernBrand), (30.65f, ActionId.CrypticPortal), (40.81f, ActionId.FiresteelStrike), (50.55f, ActionId.BlessedBeacon), (63.19f, ActionId.FiresteelFracture),
        (76.47f, ActionId.InfernBrand), (83.6f, ActionId.CrypticFlames), (101.1f, ActionId.CastShadow), (116.21f, ActionId.FiresteelFracture), (125.53f, ActionId.ShowOfStrength),
        (138.8f, ActionId.InfernBrand), (146.97f, ActionId.InfernWave), (155.34f, ActionId.Banishment), (163.51f, ActionId.InfernWard), (186.68f, ActionId.FiresteelFracture),
        (200.12f, ActionId.InfernBrand), (207.27f, ActionId.CrypticPortal), (217.44f, ActionId.FiresteelStrike), (227.17f, ActionId.BlessedBeacon), (239.77f, ActionId.ShowOfStrength),
        (252.98f, ActionId.InfernBrand), (261.16f, ActionId.InfernWave), (269.34f, ActionId.CrypticFlames), (289.5f, ActionId.PureFire), (301.07f, ActionId.CastShadow), (313.19f, ActionId.FiresteelFracture),
    ];

    private static readonly Lazy<ShownRun> WholeFight = new(() => Show(new StartPick(0, AfterStart.Stop)));

    [Test]
    public void TheWholeFightPlaysFromThePullToTheKill()
    {
        var bars = BarsOf(WholeFight.Value);
        Assert.Multiple(() =>
        {
            Assert.That(WholeFight.Value.Run.Passed, WholeFight.Value.Run.ToString);
            Assert.That(bars.Select(b => b.Action), Is.EqualTo(Bars.Select(b => b.Action)));
            foreach (var (shownAt, real) in bars.Zip(Bars)) Assert.That(shownAt.At, Is.EqualTo(real.At).Within(OnTime), $"{real.Action}");
        });
    }

    [Test]
    public void ALaterStartGoesOnAsTheWholeFightDoes([ValueSource(typeof(ZelessRuns), nameof(ZelessRuns.Parts))] ZelessPractice part)
    {
        var start = AssZelessSettings.Of(part).Start;
        var bars = BarsOf(Show(new StartPick((int)part, AfterStart.KeepGoing)));
        var rest = Bars.Where(b => b.At > start).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(bars.Select(b => b.Action), Is.EqualTo(rest.Select(b => b.Action)));
            foreach (var (shownAt, real) in bars.Zip(rest)) Assert.That(start + shownAt.At, Is.EqualTo(real.At).Within(OnTime), $"{real.Action}");
            Assert.That(bars[0].At, Is.GreaterThan(1.5f), "the first cast, before every client has the boss");
        });
    }

    // Nobody but the tank is swung at, about every three seconds, except while the boss casts or holds the centre.
    [Test]
    public void TheBossSwingsAtTheTankBetweenItsCasts()
    {
        var shown = WholeFight.Value;
        var swings = shown.Of("ability", ActionId.AutoAttack).ToList();
        var times = swings.Select(ShownRun.Time).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(swings.SelectMany(ShownRun.Hits).Select(shown.SeatOf).Distinct(), Is.EqualTo(new PartyRole?[] { MainTank }));
            Assert.That(times[0], Is.EqualTo(3.2f).Within(0.5f), "the first");
            Assert.That(times.Zip(times.Skip(1), (a, b) => b - a), Is.All.GreaterThan(3f));
            Assert.That(times.Count(t => t < 23.5f), Is.InRange(5, 6), "before the first Infern Brand");
            Assert.That(times.Where(t => t is > 98.8f and < 105.8f or > 154.2f and < 191.5f or > 298.7f and < 305.7f), Is.Empty, "from its jump to the centre on");
        });
    }

    [TestCase(ZelessPractice.CrypticFlames, 29.63f)]
    [TestCase(ZelessPractice.Banishment, 21.54f)]
    [TestCase(ZelessPractice.FinalBrand, 53.09f)]
    public void TheBossJumpsToTheCentreWhereverItWasTaken(ZelessPractice part, float castAt)
    {
        var at = ZelessRuns.At(part, castAt);
        Vector3? where = null;
        var facing = 0f;
        ScenarioRun.Execute(typeof(AssZelessScenario), 0, 1, new ScenarioRunOptions
        {
            Start = ZelessRuns.Only(part),
            PlayerRole = MainTank,
            GodMode = true,
            WriteArtifactsOnFailure = false,
            Takeovers = [new Takeover(at - 9f, new Vector2(13f, 17f))],
            StopAt = at + 1f,
            Probe = p =>
            {
                if (!p.Crossed(at)) return;
                (where, facing) = (Boss(p)!.Position, Boss(p)!.Rotation);
            },
        });
        Assert.That(where, Is.Not.Null);
        Assert.That(where!.Value.Length(), Is.LessThan(0.1f), $"at {where}");
        Assert.That(MathF.Cos(facing), Is.LessThan(-0.99f), "facing north");
    }

    // It comes after a tank who walks off, and stops in reach of them, but not from the leaps on.
    [Test]
    public void TheBossFollowsItsTank()
    {
        const float walksOff = 13f, leaps = 45.9f;
        var (followed, faced, stayed) = (float.NaN, false, true);
        Vector3? landed = null;
        ScenarioRun.Execute(typeof(AssZelessScenario), 0, 1, new ScenarioRunOptions
        {
            Start = ZelessRuns.Only(ZelessPractice.CrypticPortal),
            PlayerRole = MainTank,
            GodMode = true,
            WriteArtifactsOnFailure = false,
            Takeovers = [new Takeover(walksOff, new Vector2(12f, 18f)), new Takeover(leaps + 3f, new Vector2(-14f, -19f))],
            StopAt = 57f,
            Probe = p =>
            {
                if (Boss(p) is not { } boss || p.Member(MainTank) is not { } tank) return;
                if (p.Crossed(walksOff + 7f))
                {
                    followed = Vector3.Distance(boss.Position, tank.Position);
                    var line = Vector3.Normalize(tank.Position - boss.Position);
                    faced = line.X * MathF.Sin(boss.Rotation) + line.Z * MathF.Cos(boss.Rotation) > 0.99f;
                }
                if (p.Crossed(leaps + 4f)) landed = boss.Position;
                if (p.Time > leaps + 4f && landed is { } spot) stayed &= Vector3.Distance(spot, boss.Position) < 0.1f;
            },
        });
        Assert.Multiple(() =>
        {
            Assert.That(followed, Is.InRange(6f, 10f), "how far it is from a tank who walked off");
            Assert.That(faced, "facing them");
            Assert.That(landed, Is.Not.Null);
            Assert.That(stayed, "it stays where it landed until both cleaves are out");
        });
    }

    // The tank brings it back to the middle, where the next Infern Brand's mechanics need it.
    [TestCase(76.47f)]
    [TestCase(252.98f)]
    public void TheBossIsBackInTheMiddleForTheNextInfernBrand(float brandAt)
    {
        foreach (var seed in new[] { 1, 2, 3 })
        {
            var from = float.NaN;
            var start = brandAt > 200f ? ZelessPractice.MirrorPortals : ZelessPractice.CrypticPortal;
            var run = ScenarioRun.Execute(typeof(AssZelessScenario), 0, seed, new ScenarioRunOptions
            {
                Start = new StartPick((int)start, AfterStart.KeepGoing),
                StopAt = brandAt - AssZelessSettings.Of(start).Start + 1f,
                Probe = p => { if (p.Crossed(brandAt - AssZelessSettings.Of(start).Start)) from = Boss(p)!.Position.Length(); },
            });
            Assert.That(run.Passed, run.ToString);
            Assert.That(from, Is.LessThan(3f), $"seed {seed}");
        }
    }

    // A tank who falls leaves the boss to somebody else.
    [Test]
    public void TheBossTurnsOnSomeoneElseOnceTheTankIsDown()
    {
        var shown = ShownRun.Execute(typeof(AssZelessScenario), 0, 1, new ScenarioRunOptions
        {
            Start = new StartPick(0, AfterStart.Stop),
            PlayerRole = MainTank,
            WriteArtifactsOnFailure = false,
            Takeovers = [new Takeover(5f, new Vector2(0f, 30f))],
            StopAt = 22f,
        });
        var after = shown.Of("ability", ActionId.AutoAttack).Where(row => ShownRun.Time(row) > Settled).SelectMany(ShownRun.Hits).Select(shown.SeatOf).Distinct().ToList();
        Assert.That(after, Is.EqualTo(new PartyRole?[] { MeleeDpsA }));
    }

    // Whatever the settings offer, at the mechanic's own start, and one of each in the whole fight.
    [Test]
    public void EverySettingPlays([ValueSource(typeof(ZelessRuns), nameof(ZelessRuns.Parts))] ZelessPractice part)
    {
        var (played, failed) = (0, new List<string>());
        foreach (var roll in ZelessParts.AllRolls.Where(roll => roll.Label is not null && ZelessParts.PartOf(roll) == part))
        foreach (var (option, label) in roll.Options.Zip(roll.OptionLabels).Where(o => Offered(roll, o.First)))
        foreach (var start in option == roll.Options[0] ? new[] { ZelessRuns.Only(part), new StartPick(0, AfterStart.Stop) } : [ZelessRuns.Only(part)])
        {
            var run = ScenarioRun.Execute(typeof(AssZelessScenario), 0, ++played, new ScenarioRunOptions
            {
                Start = start,
                PlayerRole = AssZone.Instance.SeatOrder[played / 2 % 4],
                Overrides = o => ((RollPins)o).SetUiPin(roll, option),
                WriteArtifactsOnFailure = false,
            });
            if (!run.Passed) failed.Add($"{roll.Label}: {label}, {(start.Picked == 0 ? "whole fight" : "its own start")}: {run}");
        }
        Assert.That(played, Is.Positive);
        Assert.That(failed, Is.Empty, () => string.Join(Environment.NewLine, failed));
    }

    private static bool Offered(Roll roll, object option)
    {
        var pins = new RollPins();
        pins.SetUiPin(roll, option);
        return Roll.CanDraw(ZelessParts.AllRolls, pins, MainTank, AssZone.Instance.SeatOrder);
    }

    // The host's start is everybody's, and a second run of it is like the first.
    [Test]
    public void GuestsAreShownTheStartTheHostPicked([ValueSource(typeof(ZelessRuns), nameof(ZelessRuns.Parts))] ZelessPractice part)
    {
        var run = MultiplayerRun.Play(typeof(AssZelessScenario), 0, 2, new PlayerSeat(MainTank), [new PlayerSeat(PhysRangedDps), new PlayerSeat(RegenHealer)],
            runs: 2, start: ZelessRuns.Only(part));
        var start = AssZelessSettings.Of(part).Start;
        var next = Bars.Where(b => b.At > start && b.Action == ActionId.InfernBrand).Skip(1).Select(b => b.At).FirstOrDefault(float.MaxValue);
        var expected = Bars.Where(b => b.At > start && b.At < next).Select(b => b.Action).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(run.Failure, Is.Null);
            Assert.That(run.Deaths, Is.Empty);
            foreach (var client in run.Peers.Prepend(run.Host))
            {
                var bars = client.Fake.Timeline.Rows.Where(row => row["kind"] == "cast" && row["actor_name"].Contains("Zeless")).Select(row => uint.Parse(row["id"])).ToList();
                Assert.That(bars, Is.EqualTo(expected.Concat(expected)), client.Name);
            }
        });
    }

    private static readonly ConnectionProfile FreezingGame = TestRelay.Perfect with { PeerHitchEvery = 1.5, PeerHitchMin = 0.25, PeerHitchMax = 0.25 };

    // A game that freezes as its player walks up to a laser leaves them short of the beam.
    [Test]
    public void GuestsWhoseGameFreezesStillReachTheirLasers(
        [Values(ZelessPractice.CrypticFlames, ZelessPractice.FinalBrand)] ZelessPractice part, [Range(1, 5)] int seed)
    {
        var run = MultiplayerRun.Play(typeof(AssZelessScenario), 0, seed, new PlayerSeat(MeleeDpsA), [new PlayerSeat(MainTank), new PlayerSeat(PhysRangedDps), new PlayerSeat(RegenHealer)],
            peerLink: FreezingGame, start: ZelessRuns.Only(part));
        Assert.Multiple(() =>
        {
            Assert.That(run.Failure, Is.Null);
            Assert.That(run.Deaths, Is.Empty);
        });
    }

    private static ShownRun Show(StartPick start) => ShownRun.Execute(typeof(AssZelessScenario), strat: 0, seed: 1, new ScenarioRunOptions { Start = start });

    private static SimEnemy? Boss(ScenarioProbe p) => p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e is { IsActive: true, Targetable: true });

    private static List<(float At, uint Action)> BarsOf(ShownRun shown)
    {
        var boss = shown.Of("spawn").First(row => row["actor_name"].Contains("Zeless"))["actor"];
        return shown.Of("cast").Where(row => row["actor"] == boss).Select(row => (ShownRun.Time(row), uint.Parse(row["id"]))).ToList();
    }
}
