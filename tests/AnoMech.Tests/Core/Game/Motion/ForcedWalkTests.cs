using System.Globalization;
using System.Numerics;
using AnoMech.Core.Game.Geometry;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;

namespace AnoMech.Tests;

// A forced run (SimCharacter.Walk, Memory Loss's) of 6.5y at 6.5y/s in a seated party, from where
// the runner stands: a bot along its facing, toward the ring's centre, the player along a fixed
// heading.
public class ForcedWalkTests
{
    private const float Speed = 6.5f;
    private const float Distance = 6.5f;
    private const float Step = Speed * ScenarioRun.FrameSeconds;
    private const PartyRole Bot = PartyRole.OffTank;
    private const uint AnyHit = 32373;

    [Test]
    public void ABotRunsStraightThroughWhatIsInTheWayAtItsSpeed()
    {
        using var party = new SeatedParty();
        party.World.Obstacles.Add(new CircleObstacle(Vector2.Zero, 1f));
        var bot = party[Bot];
        var (from, heading) = (bot.Position, bot.Rotation);
        bot.Walk(heading, Distance, Speed);

        party.RunFor(0.5f);
        Assert.That(Along(bot, from, heading), Is.EqualTo(0.5f * Speed).Within(Step));
        Assert.That(Across(bot, from, heading), Is.EqualTo(0f).Within(0.01f));
        party.RunFor(1f);
        Assert.That(Along(bot, from, heading), Is.EqualTo(Distance).Within(0.01f));
        Assert.That(bot.Rotation, Is.EqualTo(heading).Within(1e-4f));
    }

    // ActorMoves with no flag, at the run's speed, as a running bot's own client reports them: a
    // slide would carry the knockback flag.
    [Test]
    public void ABotsRunShowsAsItsOwnMovesNotASlide()
    {
        using var party = new SeatedParty();
        var bot = party[Bot];
        var startedAt = party.Time;
        bot.Walk(bot.Rotation, Distance, Speed);
        party.RunFor(1.5f);

        var actor = bot.EntityId.ToString("X8");
        var moves = party.Fake.Timeline.Rows
            .Where(r => r["kind"] == "move" && r["actor"] == actor && float.Parse(r["t"], CultureInfo.InvariantCulture) >= startedAt)
            .Select(r => r["detail"]).ToList();
        Assert.That(moves, Is.Not.Empty);
        Assert.That(moves, Is.All.EqualTo($"flags=None speed={SimTimeline.F(Speed)}"));
    }

    [Test]
    public void AnOrderWaitsOutTheRun()
    {
        using var party = new SeatedParty();
        var bot = party[Bot];
        var (from, heading) = (bot.Position, bot.Rotation);
        bot.Walk(heading, Distance, Speed);
        party.RunFor(0.3f);

        bot.MoveTo(from);
        party.RunFor(0.3f);
        Assert.That(Along(bot, from, heading), Is.EqualTo(0.6f * Speed).Within(Step));
        Assert.That(Across(bot, from, heading), Is.EqualTo(0f).Within(0.01f));
        party.RunFor(2.5f);
        Assert.That(Vector3.Distance(bot.Position, from), Is.LessThan(0.01f), "the order once the run is over");
    }

    [Test]
    public void ARunEndsWithItsRunnersDeath()
    {
        using var party = new SeatedParty();
        var bot = party[Bot];
        bot.Walk(bot.Rotation, Distance, Speed);
        party.RunFor(0.4f);

        bot.Die(AnyHit);
        party.Frame();
        var fell = bot.Position;
        party.RunFor(1f);
        Assert.That(Vector3.Distance(bot.Position, fell), Is.LessThan(0.01f));
    }

    [Test]
    public void TheDebugBotSteersThePlayersRun()
    {
        using var party = new SeatedParty();
        var player = party[SeatedParty.PlayerRole];
        var (from, heading) = (player.Position, 0.7f);
        player.Walk(heading, Distance, Speed);

        party.RunFor(0.5f);
        Assert.That(Along(player, from, heading), Is.EqualTo(0.5f * Speed).Within(2 * Step));
        Assert.That(Across(player, from, heading), Is.EqualTo(0f).Within(0.01f));
        party.RunFor(1f);
        Assert.That(Along(player, from, heading), Is.EqualTo(Distance).Within(2 * Step));
        Assert.That(party.Fake.PlayerInput.SteerDirection, Is.Null, "let go once the run is over");
    }

    // The client runs a human under the status's condition; the sim never takes the wheel.
    [Test]
    public void AHumanPlayersRunIsLeftToTheirClient()
    {
        using var party = new SeatedParty();
        DebugBotControl.Enabled = false;
        var player = party[SeatedParty.PlayerRole];
        var from = player.Position;
        player.Walk(0.7f, Distance, Speed);

        party.RunFor(0.5f);
        Assert.That(party.Fake.PlayerInput.SteerDirection, Is.Null);
        Assert.That(Vector3.Distance(player.Position, from), Is.LessThan(0.01f));
    }

    private static float Along(SimCharacter member, Vector3 from, float heading)
        => Vector2.Dot(Offset(member, from), new Vector2(MathF.Sin(heading), MathF.Cos(heading)));

    private static float Across(SimCharacter member, Vector3 from, float heading)
        => Vector2.Dot(Offset(member, from), new Vector2(MathF.Cos(heading), -MathF.Sin(heading)));

    private static Vector2 Offset(SimCharacter member, Vector3 from) => new(member.Position.X - from.X, member.Position.Z - from.Z);
}
