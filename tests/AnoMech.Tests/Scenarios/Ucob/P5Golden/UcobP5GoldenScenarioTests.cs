using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Ucob;
using AnoMech.Scenarios.Ucob.P5Exaflares;
using AnoMech.Scenarios.Ucob.P5Golden;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Ucob.UcobConstants;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

// NAUR. Times count from the first Morn Afah's cast, as P5Timeline's do.
//
//    0 Morn Afah, lands 5.97.  8.15 Akh Morn on both tanks at (0,-5), hits from 12.12, the party at (0,4).
//   39.65 Akh Morn on MT alone.  189 the last Morn Afah.  197.15 the enrage, landing 207.19 on MT,
//   209.38 on OT, then the party by its order of enmity.
public class UcobP5GoldenScenarioTests
{
    private static readonly PartyRole[] Straight = [MainTank, OffTank, RegenHealer, ShieldHealer, MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps];

    // `first` at the front of the order, everyone else behind them.
    private static List<PartyRole> Front(params PartyRole[] first) => [.. first, .. Straight.Except(first)];

    private static StartPick Pick(P5Start start, AfterStart then = AfterStart.KeepGoing) => new((int)start + 1, then);

    private static float At(float fightTime, P5Start start = P5Start.MornAfah1) => fightTime - P5Timeline.OriginOf(start);

    private static SimEnemy? Bahamut(ScenarioProbe probe) => probe.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.BahamutPrime);

    [Test]
    public void EveryStartPlaysUnderTheGoldenSky([Values] P5Start start)
    {
        var run = ScenarioRun.Execute(typeof(UcobP5GoldenScenario), 0, Random.Shared.Next(), new ScenarioRunOptions { Start = Pick(start), StopAt = 3f });
        Assert.That(run.Passed, run.ToString);
        var weather = ((FakeBattleCharas)Natives.BattleCharas).Timeline.Rows.Where(r => r["kind"] == "weather").Select(r => r["id"]).Distinct();
        Assert.That(weather, Is.EqualTo(new[] { "32" }));
    }

    // From the third he is back on his tank within a second; after the second and fourth it takes him three.
    [TestCase(1, 3f)]
    [TestCase(2, 0.95f)]
    [TestCase(3, 3f)]
    public void BahamutsFirstAttackAfterAMornAfahComesOnTime(int mornAfah, float after)
    {
        var shown = ShownRun.Execute(typeof(UcobP5GoldenScenario), strat: 0, seed: 1);
        var lands = At(P5Timeline.MornAfahs[mornAfah] + P5Timeline.MornAfahLandsAfterCast);
        var next = shown.Of("ability", ActionId.AutoAttack).Select(ShownRun.Time).First(t => t > lands - 0.2f);
        Assert.That(next - lands, Is.EqualTo(after).Within(0.4f));
    }

    // Real players turn straight back in one Exaflares dodge of seven. A bot that runs for the far end
    // of its lane as each row lights up does in one of four.
    [Test]
    public void NobodyKeepsRunningOutAndStraightBackInExaflares()
    {
        const int pulls = 40, looks = 12;
        const float look = 0.1f;
        var turns = 0;
        for (var seed = 0; seed < pulls; seed++)
        {
            var spots = new List<Vector2[]>();
            var next = At(P5Timeline.Exaflares[1], P5Start.Exaflares2);
            var run = ScenarioRun.Execute(typeof(UcobP5GoldenScenario), seed % 3, seed, new ScenarioRunOptions
            {
                Start = Pick(P5Start.Exaflares2),
                StopAt = next + 19.5f,
                Probe = p =>
                {
                    if (p.Time < next) return;
                    next += look;
                    spots.Add([.. Enum.GetValues<PartyRole>().Select(role => p.Member(role) is { } member ? new Vector2(member.Position.X, member.Position.Z) : default)]);
                },
            });
            Assert.That(run.Deaths, Is.Empty, run.ToString);
            for (var i = 2 * looks; i < spots.Count; i++)
                for (var slot = 0; slot < 8; slot++)
                {
                    var (there, back) = (spots[i - looks][slot] - spots[i - 2 * looks][slot], spots[i][slot] - spots[i - looks][slot]);
                    if (there.Length() > 2.5f && back.Length() > 2.5f && Vector2.Dot(Vector2.Normalize(there), Vector2.Normalize(back)) < -0.8f) turns++;
                }
        }
        var perDodge = turns / (pulls * 8f * looks);
        TestContext.Out.WriteLine($"{perDodge:F3} a dodge");
        Assert.That(perDodge, Is.LessThan(0.2f));
    }

    [Test]
    public void AMornAfahOneShortKillsTheStack()
    {
        Negative<UcobP5GoldenScenario>(CasterDps)
            .Overrides<RollPins>(o => o.Pin(UcobP5Rolls.FirstMornAfah, Front(RegenHealer)))
            .TeleportAt(At(4f), to: new(12f, 0f))
            .ShouldKill(ActionId.MornAfah, AllBut(CasterDps))
            .WindowSays("stand right under him");
    }

    [Test]
    public void AnAkhMornMeantForBothTanksKillsOneAlone()
    {
        Negative<UcobP5GoldenScenario>(OffTank)
            .TeleportAt(At(11f), to: new(0f, 5f))
            .ShouldKill(ActionId.AkhMorn, MainTank)
            .WindowSays("Both tanks had to share this one");
    }

    [Test]
    public void AnyoneElseInAkhMornDies()
    {
        Negative<UcobP5GoldenScenario>(MeleeDpsA)
            .TeleportAt(At(11f), to: new(1.5f, -5f))
            .ShouldKill(ActionId.AkhMorn, MeleeDpsA)
            .WindowSays("You were in front of Bahamut for Akh Morn.");
    }

    [Test]
    public void AnAkhMornTakenAloneNeedsAnInvulnerability()
    {
        Negative<UcobP5GoldenScenario>(MainTank)
            .WithMitigationChecks()
            .FreezeAt(At(P5Timeline.AkhMorns[1] + 3.5f))
            .ShouldKill(ActionId.AkhMorn, MainTank)
            .WindowSays("You took Akh Morn alone without going invulnerable.");
    }

    [Test]
    public void StandingWithTheEnragesTargetKills()
    {
        Negative<UcobP5GoldenScenario>(CasterDps).From(Pick(P5Start.Enrage))
            .Overrides<RollPins>(o => o.Pin(UcobP5Rolls.Enmity, Front(RegenHealer, CasterDps)))
            .FreezeAt(At(P5Timeline.Enrage + 11f, P5Start.Enrage))
            .At(At(P5Timeline.Enrage + 11f, P5Start.Enrage), p => p.Member(CasterDps)!.SetPosition(p.Member(RegenHealer)!.Position))
            .ShouldKill(ActionId.MornAfahEnrageAgain, CasterDps)
            .WindowSays("for the enrage.");
    }

    // Straight down the enmity, tanks first, and he falls with two players left.
    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    public void TheEnrageTakesThePartyByEnmityUntilBahamutFalls(int strat)
    {
        var down = new List<PartyRole>();
        var fell = -1;
        var run = ScenarioRun.Execute(typeof(UcobP5GoldenScenario), strat, 7919, new ScenarioRunOptions
        {
            Start = Pick(P5Start.Enrage),
            Overrides = o => ((RollPins)o).Pin(UcobP5Rolls.Enmity, Front(CasterDps, RegenHealer, PhysRangedDps)),
            Probe = p =>
            {
                down.AddRange(Straight.Where(role => !down.Contains(role) && p.Member(role) is { } member && !member.IsAlive()));
                if (fell < 0 && Bahamut(p) is { Dead: true }) fell = down.Count;
            },
        });
        Assert.That(run.Passed, run.ToString);
        Assert.That(down.Take(5), Is.EqualTo(new[] { OffTank, MainTank, CasterDps, RegenHealer, PhysRangedDps }));
        Assert.That((fell, down.Count), Is.EqualTo((6, 6)));
    }

    // Each set from another side than the last, and never the two outermost lanes first.
    [Test]
    public void ExaflaresTurnEverySetAndNeverOpenOnBothRims()
    {
        for (var seed = 0; seed < 300; seed++)
        {
            var sets = new UcobP5State(P5Start.MornAfah1, true, UcobP5Rolls.Draw(new Rng(seed), new RollPins(), MainTank), new UcobTanks(P5Timeline.Tanks, P5Plan.Naur.Tanks)).ExaflareSets;
            Assert.That(sets.Zip(sets.Skip(1)).Any(pair => pair.First.Direction == pair.Second.Direction), Is.False, $"seed {seed}");
            Assert.That(sets.Any(set => MathF.Abs(set.LaneOrder[0]) == 20f && MathF.Abs(set.LaneOrder[1]) == 20f), Is.False, $"seed {seed}");
        }
    }

    [Test]
    public void TheExaflarePracticeNeverOpensOnBothRims()
    {
        for (var seed = 0; seed < 300; seed++)
        {
            var order = new UcobP5ExaflaresState(new Rng(seed), new UcobP5ExaflaresStateOverrides()).LaneOrder;
            Assert.That(MathF.Abs(order[0]) == 20f && MathF.Abs(order[1]) == 20f, Is.False, $"seed {seed}");
        }
    }

    // The first Exaflares leave M2 across the arena from where the party waits out the second Akh Morn.
    [TestCase(1, 882804222)]
    [TestCase(2, 1981296981)]
    public void EveryoneIsBehindHimForTheSecondAkhMorn(int strat, int seed)
    {
        var run = ScenarioRun.Execute(typeof(UcobP5GoldenScenario), strat, seed);
        Assert.That(run.Passed, Is.True, run.ToString);
    }

    // One the host picked before changing an earlier one to the same tank.
    // With him facing them, his next swing or Akh Morn goes through everyone.
    [Test]
    public void HeNeverFacesThePartyBetweenMornAfahAndWhatComesNext([Values(0, 1, 2)] int strat)
    {
        var facing = new List<string>();
        ScenarioRun.Execute(typeof(UcobP5GoldenScenario), strat, 2, new ScenarioRunOptions
        {
            Probe = p =>
            {
                foreach (var mornAfah in P5Timeline.MornAfahs.SkipLast(1))
                {
                    if (!p.Crossed(mornAfah + P5Timeline.MornAfahLandsAfterCast + 4.5f - P5Timeline.OriginOf(P5Start.MornAfah1))) continue;
                    var bahamut = p.World.Children.OfType<SimEnemy>().Single(e => e.BNpcBaseId == BNpcBaseId.BahamutPrime && e.IsActive);
                    var ahead = new Vector2(MathF.Sin(bahamut.Rotation), MathF.Cos(bahamut.Rotation));
                    var inFront = Enum.GetValues<PartyRole>().Where(r => !r.IsTank() && Vector2.Dot(Vector2.Normalize(new Vector2(p.Member(r)!.Position.X - bahamut.Position.X, p.Member(r)!.Position.Z - bahamut.Position.Z)), ahead) > 0f).ToList();
                    if (inFront.Count > 0) facing.Add($"{mornAfah}: {string.Join(", ", inFront)}");
                }
            },
        });
        Assert.That(facing, Is.Empty);
    }

    [Test]
    public void NoTankIsAskedToBeInvulnerableTwice()
    {
        foreach (var strat in P5Plan.All)
            foreach (var picks in from a in Enum.GetValues<TankWay>() from b in Enum.GetValues<TankWay>() from c in Enum.GetValues<TankWay>() from d in Enum.GetValues<TankWay>() select new[] { a, b, c, d })
                foreach (var start in Enum.GetValues<P5Start>())
                {
                    var picked = new UcobSettings();
                    for (var i = 0; i < picks.Length; i++) picked[i] = picks[i];
                    var run = P5Timeline.Run(start, true);
                    var alone = UcobTanks.Of(picked, P5Timeline.Tanks, strat.Tanks, run).Ways.Where((way, i) => way != TankWay.Together && P5Timeline.Tanks[i].IsPlayedIn(run)).ToList();
                    Assert.That(alone, Is.Unique, $"{strat.Name} from {start}, {string.Join("-", picks)}");
                }
    }

    // A host can send anything.
    [Test]
    public void OnlyWaysThePhaseHasAreTakenFromTheHost()
    {
        Assert.That(UcobTanks.FromWire(P5Timeline.Tanks, [2, 0, 2, 1])?.Ways, Is.EqualTo(new[] { TankWay.Together, TankWay.MainTank, TankWay.Together, TankWay.OffTank }));
        foreach (int[]? sent in new int[]?[] { null, [], [2, 0, 2], [2, 0, 2, 1, 0], [2, 0, 2, 3], [-1, 0, 2, 1] }) Assert.That(UcobTanks.FromWire(P5Timeline.Tanks, sent), Is.Null);
        Assert.That(UcobTanks.FromWire([new TankStretch("Either")], [2]), Is.Null);
    }
}
