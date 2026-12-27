using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Tests;

// Return decides who the two wings hit: the four closest to each one's side. Here the first comes from the
// west and the second from the north, so in NA group 1 is in front first and group 2 second.
public class FruP4CrystallizeTimeWingTests
{
    private const int Na = 0, Jp = 1, Lpdu = 2;

    // Everyone in `returns` stands there while their Return goes down; the others play it right.
    private static ScenarioRun Returns(int strat, params (PartyRole Role, float X, float Z)[] returns) => Play(strat, null, returns);

    private static ScenarioRun Play(int strat, Action<ScenarioProbe>? also, params (PartyRole Role, float X, float Z)[] returns)
    {
        var run = ScenarioRun.Execute(typeof(FruP4CrystallizeTimeScenario), strat, 1, new ScenarioRunOptions
        {
            PlayerRole = OffTank,
            StopAt = 62f,
            WriteArtifactsOnFailure = false,
            Overrides = o =>
            {
                var picks = (FruP4CrystallizeTimeStateOverrides)o;
                picks.Corner = CrystallizeCorner.NW;
                picks.SpiritTakerTarget = PhysRangedDps;
            },
            Probe = p =>
            {
                also?.Invoke(p);
                if (p.Time is < 42.5f or > 45f) return;
                foreach (var (role, x, z) in returns) p.Member(role)!.SetPosition(new Vector3(x, 0f, z));
            },
        });
        Assert.That(run.Failure, Is.Null, run.ToString);
        if (run.Review is { } review)
            foreach (var viewer in returns.Select(r => r.Role))
                TestContext.Out.WriteLine($"{viewer}:{Environment.NewLine}{string.Join(Environment.NewLine, review.Mistakes.SelectMany(m => new[] { m.What, m.How }.Concat(m.Fixes.Where(f => f.Role == viewer).SelectMany(f => new[] { f.Instead, f.Why }))).Select(t => $"  {Voice.Render(t, viewer, review.Seats)}"))}");
        return run;
    }

    private static Mistake Only(ScenarioRun run, params PartyRole[] by)
    {
        Assert.That(run.Review?.Mistakes, Has.Count.EqualTo(1), run.ToString);
        Assert.That(run.FirstReviewProblem(), Is.Null);
        Assert.That(run.Review!.Mistakes[0].By, Is.EquivalentTo(by));
        return run.Review.Mistakes[0];
    }

    private static string Read(ScenarioRun run, PartyRole viewer, string text) => Voice.Render(text, viewer, new PullSeat?[8]);
    private static string Tip(ScenarioRun run, PartyRole role) => Read(run, role, run.Review!.Mistakes[0].Fixes.Single(f => f.Role == role).Instead);

    // The Off Tank in a real pull, 1.1 yalms from the strat's spot, mostly toward the north.
    private static readonly (PartyRole, float, float) OffTankABitNorth = (OffTank, -7f, -10.4f);

    [Test]
    public void AReturnAYalmOffTheHarmlessWayKillsNobody()
        => Assert.That(Returns(Na, OffTankABitNorth, (MainTank, -11.2f, -7.1f)).Deaths, Is.Empty);

    [Test]
    public void OnlyWhoeverWasTooFarBackIsBlamedForSomeoneHitByBothWings()
    {
        var run = Returns(Na, OffTankABitNorth, (MeleeDpsA, -5.6f, -6.4f));
        Assert.That(run.Deaths.Select(d => d.Role), Is.EqualTo(new[] { OffTank }));
        var mistake = Only(run, MeleeDpsA);
        Assert.That(Read(run, OffTank, mistake.What), Does.Match(@"^Melee 1 set their Return [23](\.\d)? yalms too far east\.$"));
        Assert.That(Read(run, OffTank, mistake.How), Is.EqualTo("The first wing came from the west, and Melee 1 should have been in front of you for it. You were in the front four for both wings, and the second one kills."));
        Assert.That(Tip(run, MeleeDpsA), Does.StartWith("You were almost in the right place. Set your Return a couple of steps farther west, so you're in front of the Off Tank when the first wing comes from the west."));
    }

    [TestCase(Na, -9f, -9.4f, -6f, -6.4f)]
    [TestCase(Lpdu, -12.2f, -13.6f, -7f, -7.3f)]
    public void TwoPeopleAreEachToldHowFarAndWhichWay(int strat, float tankX, float tankZ, float meleeX, float meleeZ)
    {
        var run = Returns(strat, (OffTank, tankX, tankZ), (MeleeDpsA, meleeX, meleeZ));
        var mistake = Only(run, OffTank, MeleeDpsA);
        var said = System.Text.RegularExpressions.Regex.Match(Read(run, OffTank, mistake.What), @"^You set your Return ([\d.]+) yalms? too far west\. Melee 1 set their Return ([\d.]+) yalms? too far east\.$");
        Assert.That(said.Success, Is.True, mistake.What);
        Assert.That(said.Groups[1].Value, Is.Not.EqualTo(said.Groups[2].Value));
        Assert.That(Tip(run, OffTank), Does.Contain("farther east, so Melee 1 is in front of you when the first wing comes from the west."));
        Assert.That(Tip(run, MeleeDpsA), Does.Contain("farther west, so you're in front of the Off Tank when the first wing comes from the west."));
    }

    [TestCase(Na, -11.5f, -6.4f)]
    [TestCase(Lpdu, -15.5f, -7.3f)]
    public void ADpsAheadOfTheTankIsToldSo(int strat, float x, float z)
    {
        var run = Returns(strat, (MeleeDpsA, x, z));
        Assert.That(run.Deaths.Select(d => d.Role), Does.Contain(MeleeDpsA));
        var mistake = Only(run, MeleeDpsA);
        Assert.That(Read(run, MeleeDpsA, mistake.What), Does.Match(@"^You set your Return [\d.]+ yalms too far west\.$"));
        Assert.That(Read(run, MeleeDpsA, mistake.How), Is.EqualTo("The first wing came from the west, and you were in front of the Main Tank for it. Only a tank lives through being the first one hit."));
        Assert.That(Tip(run, MeleeDpsA), Does.Contain("farther east, so the Main Tank is in front of you when the first wing comes from the west."));
    }

    // The second wing goes by how far north everyone is.
    [Test]
    public void ATankBehindTheOthersForTheSecondWingIsToldSo()
    {
        var run = Returns(Na, (OffTank, -7.4f, -7.4f));
        var mistake = Only(run, OffTank);
        Assert.That(Read(run, OffTank, mistake.What), Does.Match(@"^You set your Return [\d.]+ yalms too far south\.$"));
        Assert.That(Read(run, OffTank, mistake.How), Does.StartWith("The second wing came from the north, and ").And.Contains(" in front of you for it."));
        Assert.That(Tip(run, OffTank), Does.Contain("farther north, so you're in front of ").And.Contain(" when the second wing comes from the north."));
    }

    // It's the second wing that does it, but the first one's way that they were off.
    [Test]
    public void AReturnThatEndsInTheWallIsToldWhichWay()
    {
        var run = Returns(Na, (MeleeDpsB, -2.9f, -8.6f));
        var mistake = Only(run, MeleeDpsB);
        Assert.That(Read(run, MeleeDpsB, mistake.What), Does.Match(@"^You set your Return [\d.]+ yalms too far east\.$"));
        Assert.That(Read(run, MeleeDpsB, mistake.How), Is.EqualTo("The first wing threw everyone half the arena east and the second one half the arena south. That put you in the wall."));
        Assert.That(Tip(run, MeleeDpsB), Does.Contain("farther west, so the wings don't throw you into the wall."));
    }

    [Test]
    public void JpADpsAheadOfTheTanksIsToldSo()
    {
        var run = Returns(Jp, (MeleeDpsA, 0f, -15f));
        var mistake = run.Review!.Mistakes[0];
        Assert.That(run.FirstReviewProblem(), Is.Null);
        Assert.That(mistake.By, Is.EqualTo(new[] { MeleeDpsA }));
        Assert.That(Read(run, MeleeDpsA, mistake.How), Does.Contain("you were in front of the ").And.Contain("Only a tank lives through being the first one hit."));
    }

    // Melee 2 dies between the wings, so the second one reaches the Main Tank too.
    [Test]
    public void NobodyElseIsBlamedForTheGapADeadPersonLeaves()
    {
        var run = Play(Na, p => { if (p.Crossed(56f)) p.Member(MeleeDpsB)!.Die(SimCharacterDeathExtensions.Environment, "test"); });
        Assert.That(run.Deaths.Select(d => d.Role), Is.EqualTo(new[] { MeleeDpsB, MainTank }));
        Assert.That(run.Review!.Mistakes.SelectMany(m => m.By), Has.None.EqualTo(MainTank));
        Assert.That(run.Review.Mistakes.Select(m => Read(run, MainTank, m.How)), Has.Some.Contains("That put you in the front four for both wings"));
    }

    // Everyone's own client brings them back, but the wings go by where Return put them, not by how soon the host hears of it.
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(1, 2)]
    public void AConnectionThatStallsDuringTheTripBackCostsNobodyTheirPlace(params int[] stalled)
    {
        var clock = 0f;
        var run = Session(host => clock = host.Elapsed, relay =>
        {
            foreach (var peer in stalled) relay.StallAfterSending(peer, _ => clock is > 52.5f and < 54f, seconds: 1.6);
        });
        Assert.That(run.Relay.TriggersPending, Is.Zero);
        Assert.That(run.Deaths, Is.Empty);
    }

    [Test]
    public void HalfASecondOfPingCostsNobodyTheirPlace()
        => Assert.That(Session(link: TestRelay.Perfect with { UploadLatency = 0.25, DownloadLatency = 0.25 }).Deaths, Is.Empty);

    // For the first moment everyone stands where they were.
    [Test]
    public void TheOthersStillSeeTheTripBack()
    {
        Vector3? early = null, back = null;
        Session(onMelee: melee =>
        {
            if (melee.Elapsed > 53f) early ??= melee.Party.Get(OffTank)!.Position;
            if (melee.Elapsed > 53.85f) back ??= melee.Party.Get(OffTank)!.Position;
        });
        Assert.That(Vector3.Distance(early!.Value, back!.Value), Is.GreaterThan(3f));
    }

    private static MultiplayerRun Session(Action<Seen>? onHost = null, Action<TestRelay>? interrupt = null, Action<Seen>? onMelee = null, ConnectionProfile? link = null)
    {
        var run = MultiplayerRun.Play(typeof(FruP4CrystallizeTimeScenario), Na, 1, new PlayerSeat(MainTank), [new PlayerSeat(OffTank), new PlayerSeat(MeleeDpsA)],
            peerLink: link, interrupt: interrupt, stopAt: 62f, beforeFrame: client =>
            {
                if (client.Game.ActiveScenario is null || client.Game.World is not { } world) return;
                var seen = new Seen(world.Events.Elapsed, world.Party);
                if (client.IsHost) onHost?.Invoke(seen);
                else if (client.Seat == MeleeDpsA && world.Party.Get(OffTank) is not null) onMelee?.Invoke(seen);
            });
        Assert.That(run.Failure, Is.Null);
        return run;
    }

    private readonly record struct Seen(float Elapsed, SimParty Party);
}
