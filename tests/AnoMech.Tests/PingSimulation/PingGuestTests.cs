using System.Globalization;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Ping;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Top.P3HelloWorld;

namespace AnoMech.Tests.PingSimulation;

// A guest with a simulated ping of their own: judged by what their screen showed them, whatever
// their connection to the host adds, and their buttons count for the host as the ping says.
public class PingGuestTests
{
    private const PartyRole Host = PartyRole.OffTank, Guest = PartyRole.MainTank;
    private const uint StorageViolation = 31492, OmegaHelper = 9020, Rampart = 7531;
    private const ushort RampartStatus = 1191;
    private const float Bar = 2f, CastAt = 1f, ShowsAt = Bar + CastSpec.ActionEffectOffset;
    private const double Tolerance = 0.075;
    private static readonly Vector3 Centre = new(12f, 0f, 12f);
    private static readonly Vector3 Inside = Centre + new Vector3(2.6f, 0f, 0f), Outside = Centre + new Vector3(3.4f, 0f, 0f);

    private static readonly EnemyAction Hit = new(StorageViolation)
    {
        Cast = new() { CastSecondsOverride = Bar },
        Area = new() { CastTypeOverride = CastType.Circle },
        Effects = [EnemyActionEffects.Damage(Severity.Lethal)],
        Timing = new() { ImpactDelay = 0.1f },
    };

    private static ConnectionProfile Link(double oneWay) => TestRelay.Perfect with { Name = $"{oneWay * 1000:F0} ms each way", UploadLatency = oneWay, DownloadLatency = oneWay };

    private sealed class Pull
    {
        public ISessionNetwork Network = null!;
        public double CastShown = double.NaN;
        public double HitShown = double.NaN;
        public double Pressed = double.NaN;
        public double Counted = double.NaN;
        public bool GuestDied;
        public string? Failure;
        // As the host keeps it for the replay window.
        public PullRecorder? Recorder;
    }

    // leaves: seconds after the guest's own screen showed the cast begin.
    private static Pull Play(int? ping, double oneWay, double leaves = 100, double? presses = null)
    {
        var pull = new Pull();
        SimEnemy? helper = null;
        var run = MultiplayerRun.Play(typeof(TopP3HelloWorldScenario), 0, 1, new PlayerSeat(Host), [new PlayerSeat(Guest, BotControlled: false)],
            peerLink: Link(oneWay), stopAt: 4.5f, network: n => pull.Network = n, lobby: 7,
            inputs:
            [
                // A guest's game takes a few frames to show an enemy.
                (CastAt - 0.5, 0, c => helper = c.Game.World.SpawnEnemy(new EnemySpawnConfig(OmegaHelper, Visibility: SpawnVisibility.InvisibleHelper, Placement: new Placement(Centre, 0f)))),
                (CastAt, 0, _ => helper!.Cast(Hit)),
            ],
            configure: c => c.Do(() =>
            {
                c.Fake.PlayerActionState.HasJobGauge = true;
                Natives.UserActions = new UserActions(Natives.PlayerInput);
                Natives.UserActions.Enable();
            }),
            beforeFrame: c =>
            {
                if (c.Game.ActiveScenario is null || c.Game.Player is not { } player) return;
                if (c.IsHost)
                {
                    if (pull.Recorder is null) c.Game.World.SimEvents.Recorder = pull.Recorder = new PullRecorder(c.Game.World);
                    pull.Recorder.Tick(godMode: false);
                    if (double.IsNaN(pull.Counted) && c.Game.World.Party.Get(Guest)?.FindProtection(RampartStatus) is not null) pull.Counted = pull.Network.Now;
                    return;
                }
                if (ping is { } ms && player.Ping is null) player.SimulatePing(PingTiming.Of(ms), here: false);
                double Shown(string kind) => c.Fake.Timeline.Rows.FirstOrDefault(r => r["kind"] == kind && r["id"] == $"{StorageViolation}") is { } row
                    ? double.Parse(row["t"], CultureInfo.InvariantCulture) : double.NaN;
                if (double.IsNaN(pull.CastShown)) pull.CastShown = Shown("cast");
                if (double.IsNaN(pull.HitShown)) pull.HitShown = Shown("ability");
                if (player.Dead) return;
                c.Fake.BattleCharas.Player.Position = c.Game.World.Coordinates.ToGlobal(pull.Network.Now - pull.CastShown >= leaves ? Outside : Inside);
                if (presses is { } at && double.IsNaN(pull.Pressed) && pull.Network.Now - pull.CastShown >= at)
                {
                    pull.Pressed = pull.Network.Now;
                    c.Fake.PlayerInput.Execute(Rampart, (ulong)player.GameObjectId);
                }
            });
        pull.Failure = run.Failure;
        pull.GuestDied = run.Deaths.Any(d => d.Role == Guest);
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.Deaths.Where(d => d.Role != Guest), Is.Empty);
        return pull;
    }

    // Link slower than the ping too: the hit waits for the guest's word.
    [TestCase(76, 0.0)]
    [TestCase(76, 0.04)]
    [TestCase(76, 0.12)]
    [TestCase(0, 0.05)]
    [TestCase(203, 0.04)]
    [TestCase(300, 0.12)]
    public void TheirDeadlineIsTheirPingsOnTheirOwnScreen(int ping, double oneWay)
    {
        var deadline = ShowsAt - PingTiming.Of(ping).LookBack;
        Assert.Multiple(() =>
        {
            Assert.That(Play(ping, oneWay, deadline - Tolerance).GuestDied, Is.False, "just in time");
            Assert.That(Play(ping, oneWay, deadline + Tolerance).GuestDied, Is.True, "just too late");
        });
    }

    // The replay window sets the server's copy beside what the guest saw then, which reaches the host later.
    [TestCase(76, 0.04)]
    [TestCase(300, 0.12)]
    public void WhereTheySawThemselvesIsAsOfTheHitOnTheirScreen(int ping, double oneWay)
    {
        var spot = Play(ping, oneWay, ShowsAt - 0.1).Recorder!.Pull.Hits.Single(h => h.ActionId == StorageViolation).Judged.Single(j => j.Role == Guest);
        Assert.Multiple(() =>
        {
            Assert.That(Vector2.Distance(spot.At, new Vector2(Inside.X, Inside.Z)), Is.LessThan(0.05f), "for the server");
            Assert.That(Vector2.Distance(spot.OnScreen, new Vector2(Outside.X, Outside.Z)), Is.LessThan(0.05f), "on their screen");
        });
    }

    // Without the setting: at the host's bar end, by whatever has arrived.
    [TestCase(0.04)]
    [TestCase(0.12)]
    public void AGuestWithoutPingIsJudgedAsEver(double oneWay)
    {
        var deadline = Bar - 2 * oneWay - 0.03;
        Assert.Multiple(() =>
        {
            Assert.That(Play(null, oneWay, deadline - Tolerance).GuestDied, Is.False, "just in time");
            Assert.That(Play(null, oneWay, deadline + Tolerance).GuestDied, Is.True, "just too late");
        });
    }

    // Over a link faster than their ping, the hit comes when it always did.
    [TestCase(76, 0.04, 0.0)]
    [TestCase(203, 0.12, 0.0)]
    [TestCase(76, 0.12, 0.12)]
    public void TheHitWaitsOnlyForASlowerLink(int ping, double oneWay, double waits)
    {
        var pull = Play(ping, oneWay);
        Assert.That(pull.HitShown - pull.CastShown, Is.EqualTo(ShowsAt + waits).Within(0.06));
    }

    // A press counts for the host that long after it on the guest's own screen, landing time included.
    [TestCase(76, 0.0)]
    [TestCase(76, 0.04)]
    [TestCase(203, 0.04)]
    [TestCase(76, 0.12)]
    public void TheirMitigationCountsAsLateAsTheirPingSays(int ping, double oneWay)
    {
        var pull = Play(ping, oneWay, leaves: 0, presses: 0.5);
        // The guest's screen runs a trip behind the host.
        Assert.That(pull.Counted + oneWay - pull.Pressed, Is.EqualTo(PingTiming.Of(ping).PressToEffect + Landing.Delay(Rampart, RampartStatus)).Within(0.06));
    }

    // The server walks a confused player: from the next frame the host has a guest where they are, however
    // long their ping, and before they can answer (stall: seconds nothing of theirs gets through as it
    // begins). Once it is over they fall behind again from there, not from before it.
    [TestCase(0)]
    [TestCase(0.3)]
    public void AConfusedGuestCountsWhereTheyAre(double stall)
    {
        const float from = 3f, to = 4f;
        ISessionNetwork network = null!;
        var behind = new List<(float Time, float Yalms)>();
        var run = MultiplayerRun.Play(typeof(TopP3HelloWorldScenario), 0, 1, new PlayerSeat(Host), [new PlayerSeat(Guest, BotControlled: false)],
            peerLink: Link(0.04), stopAt: 6f, lobby: 7, network: n => network = n,
            inputs: [(from - 0.05, 0, _ => { if (stall > 0) network.Schedule(1, network.Now, new UploadsStall(stall)); }), (from, 0, c => c.Game.World.Party.Get(Guest)!.ActorControl.SetConfused(true)), (to, 0, c => c.Game.World.Party.Get(Guest)!.ActorControl.SetConfused(false))],
            beforeFrame: c =>
            {
                if (c.Game.ActiveScenario is null || c.Game.Player is not { } player) return;
                if (c.IsHost)
                {
                    if (c.Game.World.Party.Get(Guest) is { Ping: not null } guest)
                        behind.Add((c.Game.World.Events.Elapsed, Vector3.Distance(guest.Position, guest.Live.Position)));
                    return;
                }
                if (player.Ping is null) player.SimulatePing(PingTiming.Of(300), here: false);
                var turn = c.Game.World.Events.Elapsed / 2f;
                c.Fake.BattleCharas.Player.Position = c.Game.World.Coordinates.ToGlobal(new Vector3(12f * MathF.Sin(turn), 0f, 12f * MathF.Cos(turn)));
            });
        Assert.That(run.Failure, Is.Null);
        Assert.Multiple(() =>
        {
            Assert.That(Most(2f, from), Is.GreaterThan(1.5f), "before");
            Assert.That(Most(from + 1.5f / 60f, to), Is.LessThan(0.3f), "while confused");
            Assert.That(Most(to, to + 0.1f), Is.LessThan(1f), "just after");
            Assert.That(Most(to + 0.7f, 6f), Is.GreaterThan(1.5f), "well after");
        });

        float Most(float since, float until) => behind.Where(b => b.Time > since && b.Time < until).Max(b => b.Yalms);
    }

    // The debuff they cleanse off somebody else goes as late as their ping says too.
    [TestCase(76, 0.0)]
    [TestCase(203, 0.04)]
    [TestCase(76, 0.12)]
    public void TheirEsunaTakesAsLongAsTheirPingSays(int ping, double oneWay)
    {
        const uint esuna = 7568;
        const ushort throttle = 700;
        double pressed = double.NaN, gone = double.NaN;
        ISessionNetwork network = null!;
        var run = MultiplayerRun.Play(typeof(TopP3HelloWorldScenario), 0, 1, new PlayerSeat(Host), [new PlayerSeat(PartyRole.RegenHealer, BotControlled: false)],
            peerLink: Link(oneWay), stopAt: 6f, network: n => network = n, lobby: 7,
            inputs:
            [
                (1, 0, c => c.Game.Player!.AddStatus(throttle, 30f)),
                (2, 1, c =>
                {
                    pressed = network.Now;
                    c.Fake.PlayerInput.Execute(esuna, (ulong)c.Game.World.Party.Get(Host)!.GameObjectId);
                }),
            ],
            configure: c => c.Do(() =>
            {
                c.Fake.PlayerActionState.HasJobGauge = true;
                Natives.UserActions = new UserActions(Natives.PlayerInput);
                Natives.UserActions.Enable();
            }),
            beforeFrame: c =>
            {
                if (c.Game.ActiveScenario is null || c.Game.Player is not { } player) return;
                if (!c.IsHost && player.Ping is null) player.SimulatePing(PingTiming.Of(ping), here: false);
                if (c.IsHost && !double.IsNaN(pressed) && double.IsNaN(gone) && !player.HasStatus(throttle)) gone = network.Now;
            });
        Assert.That(run.Failure, Is.Null);
        Assert.That(gone + oneWay - pressed, Is.EqualTo(PingTiming.Of(ping).PressToEffect + DispelEffect.Esuna).Within(0.06));
    }
}
