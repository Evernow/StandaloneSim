using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Umad.P3BlackHole;

namespace AnoMech.Tests;

// A forced run the host's sim makes on a peer's seat (SimCharacter.Walk, Memory Loss's) is made by
// that peer's own client: its debug bot runs its own player, and a human gets the condition their
// client runs or holds them by, for as long as the status that raises it.
public class PeerForcedMoveTests
{
    private const double At = 5;
    private const float Distance = 10f;
    private const float Speed = 6.5f;
    private const ushort MemoryLoss = 1626;
    private static readonly PlayerSeat Host = new(PartyRole.MeleeDpsA);
    private static readonly PlayerSeat Peer = new(PartyRole.CasterDps);

    [Test]
    public void APeersBotRunsItsOwnPlayer()
    {
        var heading = 0f;
        var positions = new List<Vector3>();
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, [Peer], immortal: true, inputs:
        [
            (At, 0, host =>
            {
                var seat = host.Game.World.Party.Get(Peer.Role)!;
                heading = MathF.Atan2(-seat.Position.X, -seat.Position.Z);
                seat.Walk(heading, Distance, Speed);
            }),
            (At + 0.5, 1, peer => positions.Add(peer.Game.World.Party.Get(Peer.Role)!.Position)),
            (At + 1, 1, peer => positions.Add(peer.Game.World.Party.Get(Peer.Role)!.Position)),
        ]);
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.InputsLeft, Is.Zero);

        var ran = new Vector2(positions[1].X - positions[0].X, positions[1].Z - positions[0].Z);
        Assert.That(Vector2.Dot(ran, new Vector2(MathF.Sin(heading), MathF.Cos(heading))), Is.EqualTo(0.5f * Speed).Within(0.25f));
        Assert.That(Vector2.Dot(ran, new Vector2(MathF.Cos(heading), -MathF.Sin(heading))), Is.EqualTo(0f).Within(0.05f));
    }

    [Test]
    public void AHumanPeerUnderMemoryLossGetsTheConditionTheirClientRunsThemBy()
    {
        var walking = new List<bool>();
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, [Peer with { BotControlled = false }], immortal: true, inputs:
        [
            (At, 0, host => host.Game.World.Party.Get(Peer.Role)!.AddStatus(MemoryLoss, 2f)),
            (At + 1, 1, peer => walking.Add(peer.Fake.PlayerConditions.WalkAffliction)),
            (At + 3, 1, peer => walking.Add(peer.Fake.PlayerConditions.WalkAffliction)),
        ]);
        Assert.That(run.Failure, Is.Null);
        Assert.That(walking, Is.EqualTo(new[] { true, false }));
    }

    [Test]
    public void AHumanPeerInFloatingFettersIsHeldByTheirOwnClient()
    {
        var held = new List<bool>();
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, [Peer with { BotControlled = false }], immortal: true, inputs:
        [
            (At, 0, host => host.Game.World.Party.Get(Peer.Role)!.AddStatus(FruConstants.StatusId.FloatingFetters, 2f)),
            (At + 1, 1, peer => held.Add(peer.Fake.PlayerInput.MovementHeld)),
            (At + 3, 1, peer => held.Add(peer.Fake.PlayerInput.MovementHeld)),
        ]);
        Assert.That(run.Failure, Is.Null);
        Assert.That(held, Is.EqualTo(new[] { true, false }));
    }

    [Test]
    public void ThatConditionEndsWithTheRun()
    {
        var walking = new List<bool>();
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, [Peer with { BotControlled = false }], immortal: true, inputs:
        [
            (At, 0, host => host.Game.World.Party.Get(Peer.Role)!.AddStatus(MemoryLoss, 15f)),
            (At + 1, 1, peer => walking.Add(peer.Fake.PlayerConditions.WalkAffliction)),
            (At + 2, 0, host => host.Game.Reset()),
            (At + 3, 1, peer => walking.Add(peer.Fake.PlayerConditions.WalkAffliction)),
        ]);
        Assert.That(run.Failure, Is.Null);
        Assert.That(walking, Is.EqualTo(new[] { true, false }));
    }
}
