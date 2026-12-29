using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Ping;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Fru.P3UltimateRelativity;

namespace AnoMech.Tests.PingSimulation;

// What the replay window says and shows of a hit a simulated ping decided.
public class PingReviewTests
{
    private const uint StorageViolation = 31492;
    private const ushort Rampart = 1191;
    private const PartyRole Me = PartyRole.MeleeDpsA, Other = PartyRole.RegenHealer;
    private const string Reason = "Somebody stood in it.";
    private static readonly Vector2 In = new(2f, 0f), Out = new(4f, 0f);

    [SetUp]
    public void Install() => FakeGame.Install();

    // One circle of 3 y at the middle that kills whoever is in `victims`.
    private sealed class OneCircle(Pull pull, PartyRole? blamed) : MechanicReview(pull)
    {
        protected override IReadOnlyList<ReviewName> Names => [];
        protected override void Describe() { }
        protected override Finding? Explain(Failure failure) => blamed is { } role ? Blame(failure.HitTime, [role], Reason, "It killed them.") : null;
    }

    private static PullReview Review(PartyRole[] victims, PartyRole? blamed, params JudgedSpot[] judged)
    {
        var pull = new Pull();
        var area = new AoeQuery(StorageViolation, new Placement(Vector3.Zero, 0f), size: 3f, castTypeOverride: CastType.Circle);
        for (var time = 0f; time < 8f; time += 0.1f)
            pull.Frames.Add(new PullFrame(time, Enum.GetValues<PartyRole>().Select(r => (SeatFrame?)new SeatFrame(judged.FirstOrDefault(j => j.Role == r)?.OnScreen ?? Out, 0f, true, Out, 0f)).ToArray()));
        pull.Hits.Add(new PullHit(5f, StorageViolation, area, null, Vector2.Zero, victims, victims, []) { Judged = judged });
        pull.Deaths.AddRange(victims.Select(v => new PullDeath(5.5f, v, "Storage Violation", StorageViolation, null)));
        return new OneCircle(pull, blamed).Build("Test", "Test", []);
    }

    private static JudgedSpot Judged(PartyRole role, Vector2 server, Vector2 screen, params ushort[] pending)
        => new(role, server, 0f, Out, 0f, 5.3f, screen, pending);

    private static string Said(PullReview review, PartyRole viewer) => string.Join(" ", review.Mistakes.Select(m => Voice.Render($"{m.What} {m.How}", viewer, new PullSeat?[8])));

    [Test]
    public void OutOfItOnTheirOwnScreenIsNobodysMistake()
    {
        var review = Review([Me], blamed: Me, Judged(Me, In, Out));
        Assert.Multiple(() =>
        {
            Assert.That(Said(review, Me), Is.EqualTo("On your own screen, you were out of it. The server still had you inside. You died to Storage Violation."));
            Assert.That(Said(review, Other), Is.EqualTo("On Melee 1's own screen, they were out of it. The server still had them inside. Melee 1 died to Storage Violation."));
            Assert.That(review.Mistakes.Single().By, Is.Empty);
            Assert.That(new ReviewView(review, Me).Instead(review.Mistakes.Single()).Single().Instead, Does.StartWith("You got out, just a little too late."));
            Assert.That(review.Mistakes.Single().Fixes.Single().Where.At, Is.EqualTo(Out), "where they belonged");
        });
    }

    [Test]
    public void TheMapShowsWhereTheServerHadThem()
    {
        var ring = Review([Me], blamed: null, Judged(Me, In, Out)).Marks.Single(m => m.Label == "Server: M1");
        Assert.Multiple(() =>
        {
            Assert.That(ring.At.At, Is.EqualTo(In));
            Assert.That(ring.From, Is.LessThan(5f));
            Assert.That(ring.Until, Is.GreaterThan(5.3f));
        });
    }

    // The ping decided nothing: not a word of it.
    [Test]
    public void AHitThatWouldHaveLandedAnywayIsExplainedAsEver()
    {
        var review = Review([Me], blamed: Me, Judged(Me, In, In));
        Assert.That(Said(review, Me), Is.EqualTo($"{Reason} It killed them."));
        Assert.That(review.Marks.Where(m => m.Label?.StartsWith("Server") == true), Is.Empty);
    }

    // Somebody without a simulated ping died to it as well.
    [Test]
    public void WhoeverElseDiedToItIsStillExplained()
        => Assert.That(Said(Review([Me, Other], blamed: Other, Judged(Me, In, Out)), Me),
            Is.EqualTo($"{Reason} It killed them. On your own screen, you were out of it. The server still had you inside."));

    [Test]
    public void AMitigationPressedTooLateForTheirPingIsNamed()
        => Assert.That(Said(Review([Me], blamed: Me, Judged(Me, In, In, Rampart)), Me),
            Is.EqualTo($"{Reason} It killed them. Your {Natives.Data.StatusName(Rampart)} was up on your screen, but the server wasn't counting it yet."));

    // A review looks up who held what at a hit: a status counts there from when the server has it.
    [Test]
    public void AProtectionIsRecordedAsItLandsAndNotAsItsPressed()
    {
        using var party = new SeatedParty();
        var player = party.Game.Player!;
        player.SimulatePing(PingTiming.Of(203));
        var recorder = new PullRecorder(party.World);
        party.World.SimEvents.Recorder = recorder;
        party.RunFor(0.5f);
        var pressed = party.World.Events.Elapsed;
        // As a button's effect adds it (ActionEffect).
        player.AddStatus(Rampart, 20f).StartIn(Landing.Delay(7531, Rampart));
        for (var i = 0; i < 90; i++)
        {
            party.RunFor(ScenarioRun.FrameSeconds);
            recorder.Tick(godMode: false);
        }
        var up = recorder.Pull.Statuses.Single(s => s.Role == SeatedParty.PlayerRole && s.StatusId == Rampart);
        Assert.That(up.Time - pressed, Is.EqualTo(Landing.Delay(7531, Rampart)).Within(0.04));
    }

    // Walking the strat on a slow connection, whoever is caught too late is told what the server saw, and
    // the map says the same.
    [Test]
    public void APullLostToPingSaysSo()
    {
        var run = ScenarioRun.Execute(typeof(FruP3UltimateRelativityScenario), 0, 1, new ScenarioRunOptions
        {
            PlayerRole = Me, WriteArtifactsOnFailure = false,
            Probe = p =>
            {
                if (p.World.Party.Player is { Ping: null } player && p.Game.ActiveScenario is not null) player.SimulatePing(PingTiming.Of(300));
            },
        });
        Assert.That(run.Review, Is.Not.Null, run.ToString);
        var review = run.Review!;
        var mistake = review.Mistakes.FirstOrDefault(m => Voice.Render($"{m.What} {m.How}", Me, new PullSeat?[8]).Contains("The server still had you"));
        Assert.That(mistake, Is.Not.Null, string.Join("\n", review.Mistakes.Select(m => Voice.Render($"{m.What} {m.How}", Me, new PullSeat?[8]))));
        Assert.That(review.Marks.Any(m => m.Label == "Server: M1" && m.From <= mistake!.Time + 0.5f && m.Until >= mistake.Time - 0.5f), "a ring on the map");
    }
}
