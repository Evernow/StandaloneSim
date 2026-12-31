using System.Numerics;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.M12s;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Tests.M12sPull;

namespace AnoMech.Tests;

// As the coil goes up in Act 2, which also takes everyone to the middle, and as the cells are thrown in Act 3.
public class M12sBindTests
{
    private const float WalkSpeed = 6f, Stands = 0.05f;
    private static readonly Vector2 Outward = new(1f, 0f);

    private static readonly object[] Binds =
    [
        new object[] { M12sPart.Act2, 125.66f, 127.7f, 130.66f },
        new object[] { M12sPart.Act3, 206.93f, 206.95f, 209.93f },
    ];

    private sealed class Walker(M12sPart part, float from, float settled, float to)
    {
        private Vector3? held;
        public float Strayed { get; private set; }
        public float Went { get; private set; }
        public bool CouldAct { get; private set; } = true;

        // Never lets go of the key.
        public void Frame(float time, SimCharacter me, ILocalPlayerInput input)
        {
            if (time < On(from, part) - 0.05f) return;
            input.Steer(Outward, WalkSpeed);
            if (time < On(settled, part)) return;
            held ??= me.Position;
            var gone = Vector3.Distance(me.Position, held.Value);
            if (time < On(to, part) - 0.05f) (Strayed, CouldAct) = (MathF.Max(Strayed, gone), CouldAct && !me.ActionsLocked);
            else if (time < On(to, part) + 0.45f) Went = gone;
        }

        public void Check() => Assert.Multiple(() =>
        {
            Assert.That(held, Is.Not.Null);
            Assert.That(Strayed, Is.LessThan(Stands), "yalms walked while bound");
            Assert.That(CouldAct, "actions while bound");
            Assert.That(Went, Is.InRange(1.5f, 3.5f), "yalms walked in the half second after");
        });
    }

    [TestCaseSource(nameof(Binds))]
    public void NoKeyMovesYouWhileYouAreBound(M12sPart part, float from, float settled, float to)
    {
        var walker = new Walker(part, from, settled, to);
        ScenarioRun.Execute(Fight(part), Na, 1, new ScenarioRunOptions
        {
            Start = StartAt(part), PlayerRole = MeleeDpsA, StopAt = On(to, part) + 0.5f, Takeovers = [new Takeover(On(from, part) - 0.1f, null)], WriteArtifactsOnFailure = false, PacketSpawnFrames = (10, 10),
            Probe = p => walker.Frame(p.Time, p.Member(MeleeDpsA)!, Natives.PlayerInput),
        });
        walker.Check();
    }

    [TestCaseSource(nameof(Binds))]
    public void NorAGuestOnTheirOwnClient(M12sPart part, float from, float settled, float to)
    {
        var walker = new Walker(part, from, settled, to);
        var run = MultiplayerRun.Play(Fight(part), Na, 1, new PlayerSeat(MainTank), [new PlayerSeat(MeleeDpsA, BotControlled: false)], immortal: true, stopAt: On(to, part) + 0.5f, beforeFrame: client =>
        {
            HostPicks(client, part);
            if (!client.IsHost && client.Game.ActiveScenario is not null && client.Game.World.Party.Player is { } me) walker.Frame(client.Game.World.Events.Elapsed, me, client.Fake.PlayerInput);
        });
        Assert.That(run.Failure, Is.Null);
        walker.Check();
    }
}
