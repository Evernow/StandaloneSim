using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Multiplayer;
using AnoMech.Scenarios.Top.P2PartySynergy;
using static AnoMech.Scenarios.Top.TopConstants;

namespace AnoMech.Tests;

// A bot-driven peer's own player walks out of the host's arena ring in the first run and dies to
// its fence; the host resets and plays the fight again. Only the host's fence kills, but the peer's
// own client brings its player back inside, as the host does its own, so the second run neither
// starts with it outside nor kills it again.
public partial class PeerArenaRingTests
{
    private static readonly PlayerSeat Host = new(PartyRole.MeleeDpsA);
    private static readonly PlayerSeat Peer = new(PartyRole.CasterDps);

    [Test]
    public void APeerThatEndedARunOutsideTheRingStartsTheNextInsideItAndAlive()
    {
        var run = MultiplayerRun.Play(typeof(TopP2PartySynergyScenario), 0, 1, Host, [Peer], runs: 2, inputs:
        [
            (2, 1, peer => peer.Game.World.Party.Get(Peer.Role)!.SetPosition(new Vector3(0f, 0f, Geometry.ArenaRadius + 3f))),
        ]);
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.Deaths.Where(d => d.Role == Peer.Role).Select(d => d.ActionId), Is.EqualTo(new uint?[] { NegativeRun.TheEnvironment }),
            "it died once, to the fence it walked through");
        Assert.That(run.HostOutcome, Is.EqualTo(SessionStatus.Succeeded));
        var starts = FirstMoveFrom(run.Peers[0]);
        Assert.That(starts, Has.Count.EqualTo(2));
        Assert.That(starts[1].Length(), Is.LessThan(Geometry.ArenaRadius), "the second run started inside the ring");
    }

    [TestCase(20f, ExpectedResult = 20f)]
    [TestCase(float.NaN, ExpectedResult = null)]
    [TestCase(float.PositiveInfinity, ExpectedResult = null)]
    [TestCase(0f, ExpectedResult = null)]
    [TestCase(-20f, ExpectedResult = null)]
    [TestCase(1e6f, ExpectedResult = null)]
    public float? ARingOffTheWireIsTakenOnlyWhenSane(float radius) => NetGuard.ArenaRadius(radius);

    // Where the peer's own player stood at each run's first move, as its own Ai logged it.
    private static List<Vector2> FirstMoveFrom(TestClient peer)
    {
        var starts = new List<Vector2>();
        var newRun = false;
        foreach (var line in peer.Log.Lines)
        {
            if (line.Contains("Game: ") && line.Contains(" seed ")) newRun = true;
            else if (newRun && MoveFrom().Match(line) is { Success: true } move && move.Groups["role"].Value == Peer.Role.ToString())
            {
                starts.Add(new Vector2(Coordinate(move.Groups["x"].Value), Coordinate(move.Groups["z"].Value)));
                newRun = false;
            }
        }
        return starts;
    }

    private static float Coordinate(string value) => float.Parse(value, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"\[AiManager\] Move@[\d.]+: (?<role>\w+) \((?<x>-?[\d.]+),(?<z>-?[\d.]+)\) ->")]
    private static partial Regex MoveFrom();
}
