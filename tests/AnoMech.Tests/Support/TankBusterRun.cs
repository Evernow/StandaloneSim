using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

// Which client holds which seat: the host one, each peer one. A seat a client holds is a human's
// or its debug bot's; every other seat is one of the host's bots.
internal sealed record TankLayout(string Name, PartyRole HostSeat, IReadOnlyList<PartyRole> PeerSeats)
{
    public static readonly TankLayout HostMtPeerOt = new("host MT + peer OT", MainTank, [OffTank]);
    public static readonly TankLayout HostOtPeerMt = new("host OT + peer MT", OffTank, [MainTank]);
    public static readonly TankLayout PeersHoldTanks = new("host M1 + peers MT, OT", MeleeDpsA, [MainTank, OffTank]);

    public static readonly TankLayout[] All = [HostMtPeerOt, HostOtPeerMt, PeersHoldTanks];

    // Each with a seat no tank sits in, for a human whose hits only the party's mitigation covers:
    // a tank on the host, on a peer for another peer or the host, or both tanks the host's bots.
    public static readonly TankLayout[] WithBystanders =
    [
        new("host MT + peers OT, H1", MainTank, [OffTank, RegenHealer]),
        new("host OT + peers MT, H1", OffTank, [MainTank, RegenHealer]),
        PeersHoldTanks,
        new("host M1 + peer H1", MeleeDpsA, [RegenHealer]),
    ];

    // A four-player duty's one tank, on the host or a peer, beside its healer.
    public static readonly TankLayout[] Light =
    [
        new("host MT + peer H1", MainTank, [RegenHealer]),
        new("host H1 + peer MT", RegenHealer, [MainTank]),
    ];

    public static readonly PartyRole[] Tanks = [MainTank, OffTank];

    public IEnumerable<PartyRole> Seats => PeerSeats.Prepend(HostSeat);

    public IEnumerable<PartyRole> NonTankSeats => Seats.Where(seat => !Tanks.Contains(seat));

    // 0 is the host, then the peers in order, as MultiplayerRun numbers its clients.
    public int ClientOf(PartyRole seat) => seat == HostSeat ? 0 : 1 + PeerSeats.ToList().IndexOf(seat);

    public string Who(PartyRole seat) => seat == HostSeat ? "host" : PeerSeats.Count > 1 ? $"peer {ClientOf(seat)}" : "peer";
}

// A hit the host judged on mitigation: whether the seat counted as a human's, what its own copy of
// the seat had up, and the statuses that made it.
internal sealed record MitigationCheck(float Time, PartyRole Seat, uint ActionId, DamageType Kind, float Required, bool Judged,
    float Effective, IReadOnlyList<ushort> Statuses)
{
    public override string ToString()
        => $"{Natives.Data.ActionName(ActionId)} ({ActionId}) on {Seat} at {Time:F2}s: needs {Required:P0} {Kind}, "
           + $"{(Judged ? "judged" : "a bot's, not judged")} with {Effective:P1} [{string.Join(",", Statuses.Where(Mitigation.ByStatusId.ContainsKey))}]";
}

// One session of the tank-buster matrix and everything the host judged in it. Every client plays
// with user actions and tank mitigation on, the plugin's defaults.
internal sealed class TankBusterRun
{
    // A good home line: a peer's report reaches the host a little after its press, never late or lost.
    private static readonly ConnectionProfile PeerLink = TestRelay.Perfect with
    {
        Name = "40 ms each way", UploadLatency = 0.04, DownloadLatency = 0.04,
    };

    public required MultiplayerRun Run { get; init; }
    public required IReadOnlyList<MitigationCheck> Checks { get; init; }
    public IReadOnlyDictionary<PartyRole, StratWalk> Walks { get; init; } = new Dictionary<PartyRole, StratWalk>();
    // The host's run clock when the party's gauge first held three bars; null if it never did.
    public float? LimitBreakReadyAt { get; init; }
    // Presses the player's client refused: dead, stunned, or the module off.
    public IReadOnlyList<string> Refused { get; init; } = [];
    // The party's limit break bars on the host, each time they changed, on its run clock.
    public IReadOnlyList<(float Time, int Bars)> HostGauge { get; init; } = [];
    // Whether a human's gauge holds a limit break 3 at `time`. A mechanic's LB3, which the humans
    // replay, spends it until the reference's gauge is full again; the debug bots' own mitigation
    // LB3 doesn't, as a human tank presses that one in their place.
    public bool LimitBreakReady(float time)
    {
        if (LimitBreakReadyAt is not { } ready || time < ready) return false;
        var spent = Walks.Values.SelectMany(w => w.Presses)
            .Where(p => p.Clock <= time && LimitBreakHandler.IsLimitBreak(p.ActionId)).Select(p => (float?)p.Clock).Max();
        if (spent is not { } at) return true;
        var drop = HostGauge.Select((g, i) => (g, i)).FirstOrDefault(e => e.g.Time >= at && e.g.Bars < 3);
        return drop.g.Time > 0f && HostGauge.Skip(drop.i + 1).Any(g => g.Time <= time && g.Bars >= 3);
    }

    // Every seat its client holds played by that client's debug bot, recording each one's walk and
    // the presses its strat had it make. `jobs`: the ones they're on, where the strat goes by them.
    public static TankBusterRun Reference(Type scenarioType, int strat, int seed, TankLayout layout, IReadOnlyDictionary<PartyRole, JobId>? jobs = null)
    {
        var walks = layout.Seats.ToDictionary(seat => seat, _ => new StratWalk());
        float? limitBreakReadyAt = null;
        var gauge = new List<(float Time, int Bars)>();
        TestClient? framing = null;
        void Pressed(SimPlayer _, uint actionId, ulong targetId, System.Numerics.Vector3? location)
        {
            if (framing is { } client && walks.TryGetValue(client.Seat, out var walk)) walk.RecordPress(client, actionId, targetId, location);
        }

        SimPlayer.DebugBotPressed += Pressed;
        try
        {
            var run = Play(scenarioType, strat, seed, layout, humans: new Dictionary<PartyRole, JobId>(), bystanders: [], inputs: [], out var checks,
                client =>
                {
                    framing = client;
                    if (client.IsHost && limitBreakReadyAt is null && client.Game.ActiveScenario is not null
                        && client.Game.World.Party.LimitBreak.FilledBars >= 3)
                        limitBreakReadyAt = client.Game.Events.Elapsed;
                    RecordGauge(client, gauge);
                    if (walks.TryGetValue(client.Seat, out var walk)) walk.Record(client);
                }, jobs);
            return new TankBusterRun { Run = run, Checks = checks, Walks = walks, LimitBreakReadyAt = limitBreakReadyAt, HostGauge = gauge };
        }
        finally
        {
            SimPlayer.DebugBotPressed -= Pressed;
        }
    }

    // `humans` are played by people on the jobs given, walking the reference's walks, making its
    // strat's presses and pressing `presses`, `bystanders` by people who walk theirs and make only
    // the strat's presses; every other seat a client holds is its debug bot.
    public static TankBusterRun Humans(Type scenarioType, int strat, int seed, TankLayout layout, IReadOnlyDictionary<PartyRole, JobId> humans,
        IReadOnlyList<PartyRole> bystanders, TankBusterRun reference, IReadOnlyList<PressPlan.Press> presses)
    {
        var refused = new List<string>();
        var gauge = new List<(float Time, int Bars)>();
        var nextPress = new Dictionary<PartyRole, int>();
        var inputs = presses.Select(p => (At: (double)p.At, Client: layout.ClientOf(p.Seat),
            Input: (Action<TestClient>)(client => Press(client, p.Button, refused)))).ToList();
        var run = Play(scenarioType, strat, seed, layout, humans, bystanders, inputs, out var checks,
            client =>
            {
                if (humans.ContainsKey(client.Seat) || bystanders.Contains(client.Seat))
                {
                    var walk = reference.Walks[client.Seat];
                    walk.Replay(client);
                    nextPress[client.Seat] = walk.ReplayPresses(client, nextPress.GetValueOrDefault(client.Seat));
                }
                RecordGauge(client, gauge);
            });
        return new TankBusterRun { Run = run, Checks = checks, Refused = refused, HostGauge = gauge };
    }

    private static void RecordGauge(TestClient client, List<(float Time, int Bars)> gauge)
    {
        if (client.IsHost && client.Game.ActiveScenario is not null
            && (gauge.Count == 0 || gauge[^1].Bars != client.Game.World.Party.LimitBreak.FilledBars))
            gauge.Add((client.Game.Events.Elapsed, client.Game.World.Party.LimitBreak.FilledBars));
    }

    private static MultiplayerRun Play(Type scenarioType, int strat, int seed, TankLayout layout, IReadOnlyDictionary<PartyRole, JobId> humans,
        IReadOnlyList<PartyRole> bystanders, IReadOnlyList<(double At, int Client, Action<TestClient> Input)> inputs, out List<MitigationCheck> checks,
        Action<TestClient> beforeFrame, IReadOnlyDictionary<PartyRole, JobId>? jobs = null)
    {
        var seen = new List<MitigationCheck>();
        void Seen(MitigationNeed need)
        {
            if (Plugin.Multiplayer is not { IsHost: true } || need.Target is not ISimPartyMember member) return;
            var statuses = need.Target.ActiveStatusSnapshot.Select(s => s.StatusId).ToList();
            seen.Add(new MitigationCheck(Plugin.Game.World.Events.Elapsed, member.Role, need.ActionId, need.Type, need.Required,
                need.Judged, Mitigation.Effective(statuses, need.Type), statuses));
        }

        PlayerSeat Seat(PartyRole role) => new(role, BotControlled: !humans.ContainsKey(role) && !bystanders.Contains(role));
        DamageCheck.NeedsMitigation += Seen;
        try
        {
            var run = MultiplayerRun.Play(scenarioType, strat, seed, Seat(layout.HostSeat), layout.PeerSeats.Select(Seat).ToList(),
                peerLink: PeerLink, inputs: inputs, beforeFrame: beforeFrame,
                configure: client =>
                {
                    client.Fake.UserActions.Enabled = true;
                    if ((jobs ?? humans).TryGetValue(client.Seat, out var job)) client.Fake.BattleCharas.Player.ClassJob = (byte)job;
                });
            checks = seen;
            return run;
        }
        finally
        {
            DamageCheck.NeedsMitigation -= Seen;
        }
    }

    // The player's own press, as their client takes it (FakeLocalPlayerInput).
    private static void Press(TestClient client, TankButton button, List<string> refused)
    {
        var player = client.Game.Player;
        var target = button.AimsAtAnother
            ? client.Game.World.Party.ActiveMembers().FirstOrDefault(m => !ReferenceEquals(m, player))
            : player;
        if (player is not { Dead: false, ActionsLocked: false } || target is null || !Natives.UserActions.Enabled
            || !client.Fake.PlayerInput.Press(button.ActionId, (ulong)target.GameObjectId))
            refused.Add($"{client.Name} ({client.Seat}) couldn't press {button} at {client.Game.Events.Elapsed:F2}s");
    }
}
