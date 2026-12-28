using System.Numerics;
using AnoMech.Core;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P5Pandora;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Tests.PandoraPart;

namespace AnoMech.Tests;

// Pandora is on whoever provoked her last. She turns to them whenever nothing holds her, her first wing goes to
// whoever has her as the cast for it starts, and her second to whoever has her as it goes off.
// The phase's own times, and in a run from Paradise Regained: the wings' cast from 8.3, the wings at 15.7 and 19.4.
public class FruP5PandoraTanksTests
{
    private const float WingsCastAt = 8.3f, FirstWingAt = 15.7f, SecondWingAt = 19.4f;
    private const float SecondWingHasHit = 21f, TheTowersAreOver = 23.9f, StrikesCastAt = 30.35f;

    // From the first Paradise Regained to the second.
    private const float NextRound = 154.72f - 37.4f;

    private static readonly PartyRole[] Tanks = [MainTank, OffTank];
    private static IEnumerable<int> Strats => Enumerable.Range(0, 3);
    private static PartyRole Other(PartyRole tank) => tank == MainTank ? OffTank : MainTank;

    private sealed class Seen
    {
        public ScenarioRun Run { get; set; } = null!;
        public float ClockStartsAt { get; init; }
        public List<(float Time, PartyRole? On, float Facing, Dictionary<PartyRole, Vector3> At)> Frames { get; } = [];
        public Dictionary<uint, List<PartyRole>> HitBy { get; } = [];

        public void Look(ScenarioProbe p)
        {
            if (Pandora(p) is not { } her) return;
            Frames.Add((p.Time - ClockStartsAt, (her.ShownTarget as ISimPartyMember)?.Role, her.Rotation,
                PerRole.All.Where(r => p.Member(r) is not null).ToDictionary(r => r, r => p.Member(r)!.Position)));
        }

        public (float Time, PartyRole? On, float Facing, Dictionary<PartyRole, Vector3> At) Frame(float time) => Frames.First(f => f.Time >= time);
        public PartyRole? On(float time) => Frame(time).On;

        public float DegreesOff(PartyRole role, float time)
        {
            var (_, _, facing, at) = Frame(time);
            return DegreesBetween(facing, at[role]);
        }

        // She takes a moment to catch up with somebody running past her.
        public float DegreesBehind(PartyRole role, float time) => Enumerable.Range(0, 5).Min(i => DegreesBetween(Frame(time).Facing, Frame(time - 0.1f * i).At[role]));

        private static float DegreesBetween(float facing, Vector3 at) => MathF.Abs(MathUtil.NormalizeRotation(facing - MathF.Atan2(at.X, at.Z))) * 180f / MathF.PI;

        // Every change of whom she's on, as her target shows it.
        public List<(float Time, PartyRole? To)> Changes()
            => Frames.Zip(Frames.Skip(1)).Where(f => f.First.On is not null && f.First.On != f.Second.On).Select(f => (f.Second.Time, f.Second.On)).ToList();
    }

    private static SimEnemy? Pandora(ScenarioProbe p) => p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.Pandora);

    private static Action<ScenarioProbe> Provokes(PartyRole role, params float[] times) => p =>
    {
        if (times.Any(p.Crossed) && p.Member(role) is { } tank) Astray.Provoke(p, tank);
    };

    // `person`: who sits at the keyboard and presses nothing by themselves.
    private static Seen Play(int strat, int seed, P5Practice start, PartyRole? person = null, Action<ScenarioProbe>? does = null, float? stopAt = null, AfterStart then = AfterStart.Stop,
        Action<FruP5PandoraStateOverrides>? pin = null)
    {
        var seen = new Seen { ClockStartsAt = start <= P5Practice.FulgentBladeOne ? Opens : 0f };
        seen.Run = ScenarioRun.Execute(typeof(FruP5PandoraScenario), strat, seed, new ScenarioRunOptions
        {
            WriteArtifactsOnFailure = false, PlayerRole = person ?? RegenHealer, StopAt = seen.ClockStartsAt + stopAt,
            Takeovers = person is null ? [] : [new Takeover(0f, null)],
            Overrides = From(start, then, pin),
            Probe = p =>
            {
                seen.Look(p);
                does?.Invoke(p);
            },
        });
        return seen;
    }

    // Goes where the strat has them, as a person who knows the movement would.
    private static Action<ScenarioProbe> Walks(PartyRole role) => WalksAs(role, role);

    private static Action<ScenarioProbe> WalksAs(PartyRole role, PartyRole other) => p =>
    {
        if (p.Member(other) is not { StratPath: { } path } || p.Member(role) is not { } me || !me.IsAlive()) return;
        me.SetPosition(path.Position);
        me.SetRotation(path.Rotation);
    };

    private static Action<ScenarioProbe> Both(params Action<ScenarioProbe>[] all) => p =>
    {
        foreach (var one in all) one(p);
    };

    [Test]
    public void TheOffTankProvokesInTheWingsCastAndTheMainTankTakesHerBack([ValueSource(nameof(Strats))] int strat, [Range(1, 6)] int seed)
    {
        var pull = Play(strat, seed, P5Practice.WholePhase);
        Assert.That(pull.Run.Passed, pull.Run.ToString);
        var changes = pull.Changes();
        Assert.That(changes.Select(c => c.To), Is.EqualTo(new PartyRole?[] { OffTank, MainTank, OffTank, MainTank }), string.Join(", ", changes));
        Assert.Multiple(() =>
        {
            foreach (var (round, startsAt) in new[] { (0, 37.4f), (1, 154.72f) })
            {
                Assert.That(changes[2 * round].Time, Is.InRange(startsAt + WingsCastAt + 1f, startsAt + SecondWingAt - 0.5f), "the off tank gets her");
                Assert.That(changes[2 * round + 1].Time, Is.InRange(startsAt + SecondWingAt + 1.5f, startsAt + SecondWingAt + 35f), "the main tank takes her back");
            }
        });
    }

    [Test]
    public void NoTwoPullsHaveTheProvokeAtTheSameMoment()
    {
        var at = Enumerable.Range(1, 12).Select(seed => Play(0, seed, P5Practice.ParadiseRegainedOne, stopAt: SecondWingAt).Changes().First(c => c.To == OffTank).Time - WingsCastAt).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(at.Distinct().Count(), Is.EqualTo(at.Count));
            Assert.That(at.Max() - at.Min(), Is.GreaterThan(1.5f), string.Join(", ", at));
            Assert.That(at.Average(), Is.InRange(2.5f, 6.5f), string.Join(", ", at));
        });
    }

    [Test]
    public void AnOffTankWhoDoesNotProvokeCostsTheMainTankTheirLife([ValueSource(nameof(Strats))] int strat, [Values] bool darkFirst)
    {
        var pull = Play(strat, 3, P5Practice.ParadiseRegainedOne, OffTank, Walks(OffTank), pin: o => o.ParadiseRegained1.DarkFirst = darkFirst);
        Assert.Multiple(() =>
        {
            Assert.That(pull.On(SecondWingAt), Is.EqualTo(MainTank));
            Assert.That(pull.Run.Deaths.FirstOrDefault(d => d.Role == MainTank)?.ActionId, Is.EqualTo(darkFirst ? ActionId.WingsCleaveLight : ActionId.WingsCleaveDark), pull.Run.ToString);
        });
    }

    [Test]
    public void AProvokeInTheCastIsInTimeAndOneAsTheSecondWingComesIsNot([ValueSource(nameof(Strats))] int strat, [Values(8.4f, 12f, 18.3f, 18.8f)] float at)
    {
        var pull = Play(strat, 4, P5Practice.ParadiseRegainedOne, OffTank, Both(Walks(OffTank), Provokes(OffTank, at)), stopAt: TheTowersAreOver);
        if (at < 18.5f) Assert.That(pull.Run.Passed, pull.Run.ToString);
        else Assert.That(pull.Run.Deaths.Select(d => d.Role), Does.Contain(MainTank), pull.Run.ToString);
    }

    [Test]
    public void TheMainTankWhoProvokesBackBeforeTheSecondWingTakesBoth([ValueSource(nameof(Strats))] int strat)
    {
        var pull = Play(strat, 5, P5Practice.ParadiseRegainedOne, MainTank, Both(Walks(MainTank), Provokes(MainTank, 18.4f)), stopAt: TheTowersAreOver);
        Assert.That(pull.Run.Deaths.Select(d => d.Role), Does.Contain(MainTank), pull.Run.ToString);
    }

    // Seen in real clears where nobody took her back after the first round. Only people do it, and only if both do.
    [Test]
    public void TwoTanksWhoTradePlacesLiveThroughIt([ValueSource(nameof(Strats))] int strat, [Values] bool darkFirst)
    {
        var pull = Play(strat, 6, P5Practice.ParadiseRegainedOne, OffTank, Both(WalksAs(OffTank, MainTank), WalksAs(MainTank, OffTank), Provokes(OffTank, 7.1f), Provokes(MainTank, 12f)),
            stopAt: TheTowersAreOver, pin: o => o.ParadiseRegained1.DarkFirst = darkFirst);
        Assert.That(pull.Run.Passed, pull.Run.ToString);
        Assert.Multiple(() =>
        {
            Assert.That(pull.DegreesOff(OffTank, FirstWingAt), Is.LessThan(5f));
            Assert.That(pull.On(SecondWingAt), Is.EqualTo(MainTank));
            Assert.That(pull.DegreesOff(MainTank, SecondWingAt + 0.05f), Is.LessThan(5f));
        });
    }

    private static Seen IntoTheNextRound(int strat, bool darkFirst, params float[] takesHerBackAt)
        => Play(strat, 9, P5Practice.ParadiseRegainedOne, MainTank, Both(Walks(MainTank), Provokes(MainTank, takesHerBackAt)), stopAt: NextRound + TheTowersAreOver, then: AfterStart.KeepGoing,
            pin: o => (o.ParadiseRegained2.DarkFirst, o.OffTankLimitBreaks) = (darkFirst, true));

    [Test]
    public void AMainTankWhoNeverTakesHerBackCostsThePartyTheNextWings([ValueSource(nameof(Strats))] int strat, [Values] bool darkFirst)
    {
        var pull = IntoTheNextRound(strat, darkFirst);
        var deaths = pull.Run.Deaths;
        Assert.That(deaths, Is.Not.Empty, pull.Run.ToString);
        Assert.Multiple(() =>
        {
            Assert.That(pull.On(NextRound + FirstWingAt), Is.EqualTo(OffTank));
            Assert.That(deaths[0].ActionId, Is.EqualTo(darkFirst ? ActionId.WingsCleaveDark : ActionId.WingsCleaveLight), pull.Run.ToString);
            Assert.That(deaths.Count(d => !d.Role.IsTank() && d.Time < NextRound + FirstWingAt + 1f), Is.GreaterThanOrEqualTo(4), pull.Run.ToString);
            Assert.That(deaths[^1].Role, Is.EqualTo(OffTank), "the second one goes there too");
        });
    }

    [Test]
    public void AMainTankWhoTakesHerBackBeforeTheNextWingsHasThemAsUsual([ValueSource(nameof(Strats))] int strat, [Values] bool darkFirst, [Values(23f, 70f, NextRound + 7.2f)] float at)
    {
        var pull = IntoTheNextRound(strat, darkFirst, at);
        Assert.That(pull.Run.Passed, pull.Run.ToString);
        Assert.That(pull.DegreesOff(MainTank, NextRound + FirstWingAt), Is.LessThan(5f));
    }

    [Test]
    public void SheTurnsToTheirNewTankAboutASecondAfterTheProvoke()
    {
        const float at = 13f;
        var pull = Play(0, 7, P5Practice.FulgentBladeOne, OffTank, Both(p => p.Member(OffTank)?.SetPosition(new Vector3(8f, 0f, 0f)), Provokes(OffTank, Opens + at)), stopAt: 16f);
        Assert.Multiple(() =>
        {
            Assert.That(pull.On(at + 0.6f), Is.EqualTo(MainTank));
            Assert.That(pull.On(at + 1.1f), Is.EqualTo(OffTank));
            Assert.That(pull.DegreesOff(OffTank, at + 1.3f), Is.LessThan(5f));
        });
    }

    [Test]
    public void WhenHerTankDiesSheTurnsToTheOther()
    {
        var pull = Play(0, 7, P5Practice.FulgentBladeOne, MainTank, p =>
        {
            if (p.Crossed(Opens + 12f)) p.Member(MainTank)?.Die(SimCharacterDeathExtensions.Environment, "test");
        }, stopAt: 14f);
        Assert.Multiple(() =>
        {
            Assert.That(pull.On(12.2f), Is.EqualTo(OffTank));
            Assert.That(pull.DegreesBehind(OffTank, 12.8f), Is.LessThan(10f));
        });
    }

    [Test]
    public void AMainTankBotTakesHerBackFromAnOffTankWhoTookHerForNothing([ValueSource(nameof(Strats))] int strat)
    {
        var pull = Play(strat, 8, P5Practice.FulgentBladeOne, OffTank, Both(Walks(OffTank), Provokes(OffTank, Opens + 11f)), stopAt: 20f);
        Assert.Multiple(() =>
        {
            Assert.That(pull.On(12.1f), Is.EqualTo(OffTank));
            Assert.That(pull.On(17f), Is.EqualTo(MainTank));
        });
    }

    [Test]
    public void NobodyTakesHerForAMainTankWhoNeverDoes([ValueSource(nameof(Strats))] int strat)
    {
        var pull = Play(strat, 9, P5Practice.ParadiseRegainedOne, MainTank, Walks(MainTank));
        Assert.That(pull.Run.Passed, pull.Run.ToString);
        Assert.That(pull.On(StrikesCastAt + 20f), Is.EqualTo(OffTank));
    }

    [Test]
    public void SheKeepsStillThroughACast([ValueSource(nameof(Strats))] int strat, [Range(1, 3)] int seed)
    {
        var pull = Play(strat, seed, P5Practice.WholePhase);
        Assert.Multiple(() =>
        {
            foreach (var (from, to) in new[] { (28f, 37.7f), (39.5f, 52.5f), (68f, 90.4f), (97f, 114.5f), (142f, 150.9f), (157f, 169.8f), (180.5f, 202.4f), (206f, 214f), (232f, 241.5f), (247f, 255f) })
                Assert.That(pull.Frames.Where(f => f.Time >= from && f.Time <= to).Select(f => f.Facing).Distinct().Count(), Is.EqualTo(1), $"from {from} to {to}");
        });
    }

    [Test]
    public void BetweenCastsSheLooksAtWhoeverHasHer([ValueSource(nameof(Strats))] int strat, [Range(1, 3)] int seed, [Values(12f, 20f, 26f, 38.5f, 62f, 95f, 126f, 135f, 151.8f, 179.5f, 216f, 226f, 244f)] float time)
    {
        var pull = Play(strat, seed, P5Practice.WholePhase, stopAt: time + 1f);
        Assert.That(pull.On(time), Is.Not.Null);
        Assert.That(pull.DegreesBehind(pull.On(time)!.Value, time), Is.LessThan(10f));
    }

    // Light is on her left. Real parties stand behind her wherever the tank has left her facing.
    [Test]
    public void ThePartyTakesTheLinesBehindHerWhereverSheWasTurned([ValueSource(nameof(Strats))] int strat, [Values] PartyRole tank, [Values(90f, -90f, 45f, 0f, 160f)] float facing)
    {
        if (!tank.IsTank()) return;
        var way = facing * MathF.PI / 180f;
        var stands = new Vector3(MathF.Sin(way), 0f, MathF.Cos(way)) * 6f;
        void Turns(ScenarioProbe p)
        {
            if (p.Time is > TheTowersAreOver and < StrikesCastAt + 0.6f) p.Member(tank)!.SetPosition(stands);
            else Walks(tank)(p);
        }
        var pull = Play(strat, 11, P5Practice.ParadiseRegainedOne, tank, Both(Turns, Provokes(tank, tank == OffTank ? WingsCastAt + 2f : 24f), Provokes(tank, tank == OffTank ? 29.2f : 60f)));
        Assert.That(pull.Run.Passed, pull.Run.ToString);
        var party = PerRole.All.Aggregate(Vector3.Zero, (sum, r) => sum + pull.Frame(LinesAt(0)).At[r]);
        Assert.That(MathF.Cos(MathF.Atan2(party.X, party.Z) - way), Is.LessThan(MathF.Cos(155f * MathF.PI / 180f)), $"the party is at {party / 8f}");
    }

    [Test]
    public void ATankPractisingAloneHasHerFromEitherSeat([ValueSource(nameof(Tanks))] PartyRole tank)
    {
        var seen = new Seen { ClockStartsAt = Opens };
        ScenarioRun.Execute(typeof(FruP5PandoraScenario), 0, 1, new ScenarioRunOptions
        {
            WriteArtifactsOnFailure = false, PlayerRole = tank, PlayerAlone = true, Solo = true, StopAt = Opens + 20f, Overrides = From(P5Practice.FulgentBladeOne),
            Probe = Both(seen.Look, p => p.Member(tank)?.SetPosition(new Vector3(5f, 0f, 5f))),
        });
        Assert.Multiple(() =>
        {
            Assert.That(seen.On(12f), Is.EqualTo(tank));
            Assert.That(seen.DegreesOff(tank, 12f), Is.LessThan(5f));
        });
    }

    [Test]
    public void HerAutoAttacksGoToTheTwoOnTopOfHerList([ValueSource(nameof(Tanks))] PartyRole dead)
    {
        var hit = new HashSet<PartyRole>();
        ScenarioRun.Execute(typeof(FruP5PandoraScenario), 0, 1, new ScenarioRunOptions
        {
            WriteArtifactsOnFailure = false, StopAt = Opens + 16f, Overrides = From(P5Practice.FulgentBladeOne),
            Probe = p =>
            {
                if (p.Crossed(Opens + 12.5f)) p.Member(dead)?.Die(SimCharacterDeathExtensions.Environment, "test");
                if (p.Crossed(Opens + 15.9f)) foreach (var role in p.World.SimEvents.Recorder?.Pull.Hits.Where(h => h.ActionId == ActionId.PandoraAutoAttack && h.Time > Opens + 14f).SelectMany(h => h.Hits) ?? []) hit.Add(role);
            },
        });
        Assert.That(hit, Is.EquivalentTo(new[] { Other(dead), MeleeDpsA }));
    }

    // The marker beside her name in the enemy list: full for whoever has her.
    [Test]
    public void TheEnemyListSaysWhetherYouHaveHer([ValueSource(nameof(Tanks))] PartyRole you)
    {
        var shown = new List<(float Time, byte Enmity)>();
        Play(0, 12, P5Practice.ParadiseRegainedOne, you, Both(Walks(you), Provokes(OffTank, 11f), p =>
        {
            if (Pandora(p) is { } her && ((FakeHaterList)Natives.HaterList).Shown.FirstOrDefault(h => h.EntityId == her.EntityId) is { EntityId: not 0 } hater) shown.Add((p.Time, hater.Enmity));
        }), stopAt: SecondWingAt);
        byte At(float time) => shown.First(s => s.Time >= time).Enmity;
        Assert.Multiple(() =>
        {
            Assert.That(At(10.5f), you == MainTank ? Is.EqualTo(100) : Is.LessThan(100));
            Assert.That(At(18f), you == OffTank ? Is.EqualTo(100) : Is.LessThan(100));
        });
    }

    // Swinging round her side is what gets them there: real tanks who have her skip the last gap.
    [Test]
    public void TheMainTankIsBackNorthSoonAfterTheLastLines([ValueSource(nameof(Strats))] int strat)
    {
        const float lastEcho = 90.7f;
        var north = Enumerable.Range(1, 12).Select(seed => Play(strat, seed, P5Practice.WholePhase, stopAt: 97f))
            .Select(pull => pull.Frames.First(f => f.Time > lastEcho - 1f && MathF.Atan2(MathF.Abs(f.At[MainTank].X), -f.At[MainTank].Z) < 0.8f).Time - lastEcho).Order().ToList();
        Assert.That(north[north.Count / 2], Is.InRange(0.3f, 2f), string.Join(", ", north));
    }

    [Test]
    public void AfterAkhMornSomeMainTanksStayAtHerSideAndSomeGoNorth([ValueSource(nameof(Strats))] int strat)
    {
        var off = Enumerable.Range(1, 16).Select(seed => Play(strat, seed, P5Practice.WholePhase, stopAt: 43f)).Select(pull => MathF.Abs(MathUtil.NormalizeRotation(pull.Frame(42f).Facing - MathF.PI)) * 180f / MathF.PI).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(off.Count(o => o < 20f), Is.GreaterThanOrEqualTo(3), string.Join(", ", off));
            Assert.That(off.Count(o => o > 30f), Is.GreaterThanOrEqualTo(3), string.Join(", ", off));
        });
    }

    // The replay window: whose press it was, and what it says to do instead.

    private static void Explained(Seen pull, PartyRole by, string what, string instead)
    {
        Assert.That(pull.Run.Review?.Mistakes, Is.Not.Null.And.Not.Empty, pull.Run.ToString);
        var mistake = pull.Run.Review!.Mistakes[0];
        var told = Voice.Render($"{mistake.What} {mistake.How}", by, pull.Run.Review.Seats);
        var tip = Voice.Render(mistake.Fixes.Single(f => f.Role == by).Instead, by, pull.Run.Review.Seats);
        TestContext.Out.WriteLine($"{told}{Environment.NewLine}  {tip}{Environment.NewLine}  {Voice.Render(mistake.Fixes.Single(f => f.Role == by).Why, by, pull.Run.Review.Seats)}");
        Assert.Multiple(() =>
        {
            Assert.That(mistake.By, Is.EqualTo(new[] { by }));
            Assert.That(told, Does.StartWith(what));
            Assert.That(tip, Does.Contain(instead));
            Assert.That(pull.Run.Review.Mistakes, Has.Count.EqualTo(1), string.Join(" / ", pull.Run.Review.Mistakes.Select(m => $"{m.What} {m.How}")));
            Assert.That(pull.Run.FirstReviewProblem(), Is.Null);
        });
    }

    [Test]
    public void AMissingProvokeIsTheOffTanks([ValueSource(nameof(Strats))] int strat, [Values] bool darkFirst)
        => Explained(Play(strat, 3, P5Practice.ParadiseRegainedOne, OffTank, Walks(OffTank), pin: o => o.ParadiseRegained1.DarkFirst = darkFirst),
            OffTank, "You didn't provoke her for the second wing.", "When you see the cast bar for Wings Dark and Light, provoke her.");

    [Test]
    public void ALateProvokeIsTheOffTanks([ValueSource(nameof(Strats))] int strat, [Values] bool darkFirst)
        => Explained(Play(strat, 4, P5Practice.ParadiseRegainedOne, OffTank, Both(Walks(OffTank), Provokes(OffTank, 18.9f)), pin: o => o.ParadiseRegained1.DarkFirst = darkFirst),
            OffTank, "You provoked her too late for the second wing.", "do it sooner");

    [Test]
    public void ProvokingBackTooSoonIsTheMainTanks([ValueSource(nameof(Strats))] int strat, [Values] bool darkFirst)
        => Explained(Play(strat, 5, P5Practice.ParadiseRegainedOne, MainTank, Both(Walks(MainTank), Provokes(MainTank, 18.4f)), pin: o => o.ParadiseRegained1.DarkFirst = darkFirst),
            MainTank, "You provoked her back before the second wing.", "only once the second wing has hit");

    [Test]
    public void AProvokeBeforeTheCastIsTheOffTanks([ValueSource(nameof(Strats))] int strat, [Values] bool darkFirst)
        => Explained(Play(strat, 6, P5Practice.ParadiseRegainedOne, OffTank, Both(Walks(OffTank), Provokes(OffTank, 7.1f)), pin: o => o.ParadiseRegained1.DarkFirst = darkFirst),
            OffTank, "You provoked her before Wings Dark and Light had started.", "until you see the cast bar for Wings Dark and Light");

    [Test]
    public void NotTakingHerBackIsTheMainTanks([ValueSource(nameof(Strats))] int strat, [Values] bool darkFirst)
        => Explained(IntoTheNextRound(strat, darkFirst), MainTank, "You hadn't provoked her back when Wings Dark and Light started.", "Once the second wing has hit in the first Paradise Regained, provoke her back from");

    [Test]
    public void TakingHerBackTooLateIsTheMainTanks([ValueSource(nameof(Strats))] int strat, [Values] bool darkFirst, [Values(-0.5f, 1f)] float afterTheCastStarts)
        => Explained(IntoTheNextRound(strat, darkFirst, NextRound + WingsCastAt + afterTheCastStarts), MainTank, "You provoked her back too late for the first wing.", "do it sooner");
}
