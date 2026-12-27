using AnoMech.Core.Game.Party;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Umad.P3BlackHole;

namespace AnoMech.Tests;

// A peer's own mitigation as the host counts it. A peer tank presses Thrill of Battle, then Shake
// It Off, whose dispel takes Thrill off again: the host's copy of the tank and the tank's own
// screen gain it with the press and lose it with the dispel. Only the sender's own mitigation goes:
// another peer's report of the same dispel, or one naming anything else, takes nothing off.
public class MitigationReportTests
{
    private const uint ThrillOfBattleAction = 40, ShakeItOffAction = 7388;
    private const ushort ThrillOfBattle = 87;
    private static readonly PlayerSeat Host = new(PartyRole.MeleeDpsA);
    private static readonly PlayerSeat[] Peers = [new(PartyRole.MainTank, BotControlled: false), new(PartyRole.CasterDps)];
    private const int Tank = 1, Caster = 2;

    [Test]
    public void ADispelByAPeersOwnPressReachesTheHost()
    {
        var seen = new List<string>();
        void Look(TestClient client, string when)
        {
            if (client.IsHost)
            {
                var copy = client.Game.World.Party.Get(PartyRole.MainTank)!;
                seen.Add($"{when}: host's copy {(copy.HasStatus(ThrillOfBattle) ? "has" : "lacks")} Thrill, {(copy.HasStatus(JobActions.SprintStatus) ? "has" : "lacks")} Sprint");
            }
            else seen.Add($"{when}: tank's screen {(client.Fake.BattleCharas.Player.Statuses.Keys.Any(k => k.StatusId == ThrillOfBattle) ? "shows" : "lacks")} Thrill");
        }

        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, Peers, immortal: true, inputs:
        [
            (2, Tank, tank => Press(tank, ThrillOfBattleAction)),
            (3, 0, host => Look(host, "pressed")),
            (3.5, Tank, tank => Look(tank, "pressed")),
            (4, Tank, tank => Press(tank, ShakeItOffAction)),
            (5, 0, host => Look(host, "dispelled")),
            (5.5, Tank, tank => Look(tank, "dispelled")),
            (6, Tank, tank =>
            {
                Press(tank, ThrillOfBattleAction);
                tank.Game.Player!.AddStatus(JobActions.SprintStatus, 10f, JobActions.SprintSpeed);
                HostReport.RoleStatus([tank.Game.Player!.Role], JobActions.SprintStatus, 10f, JobActions.SprintSpeed);
            }),
            (7, Tank, tank => tank.Multiplayer.ReportClearedOwnStatuses([JobActions.SprintStatus])),
            (7, Caster, caster => caster.Multiplayer.ReportClearedOwnStatuses([ThrillOfBattle])),
            (8, 0, host => Look(host, "misreported")),
        ]);
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.InputsLeft, Is.Zero, "the fight ended before the presses");
        Assert.That(seen, Is.EqualTo(new[]
        {
            "pressed: host's copy has Thrill, lacks Sprint",
            "pressed: tank's screen shows Thrill",
            "dispelled: host's copy lacks Thrill, lacks Sprint",
            "dispelled: tank's screen lacks Thrill",
            "misreported: host's copy has Thrill, has Sprint",
        }));
    }

    // The host's copy ends Damnation with Shake It Off, and keeps a guest's Rampart as long as the guest's own
    // run would: its 20 s from when the press lands.
    [Test]
    public void AGuestsMitigationEndsOnTheHostWhenItWouldAtHome()
    {
        const uint damnationAction = 36923, rampartAction = 7531;
        const ushort damnation = 3832, rampart = 1191;
        var seen = new List<string>();
        void Look(TestClient host, string when)
        {
            var copy = host.Game.World.Party.Get(PartyRole.MainTank)!;
            seen.Add($"{when}: {(copy.HasStatus(damnation) ? "Damnation" : "-")} {(copy.HasStatus(rampart) ? "Rampart" : "-")}");
        }

        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, Peers, immortal: true, inputs:
        [
            (2, Tank, tank => { Press(tank, damnationAction); Press(tank, rampartAction); }),
            (4, 0, host => Look(host, "pressed")),
            (5, Tank, tank => Press(tank, ShakeItOffAction)),
            (7, 0, host => Look(host, "shaken off")),
            (22.35, 0, host => Look(host, "about to land its last hit")),
            (23.5, 0, host => Look(host, "over")),
        ]);
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.InputsLeft, Is.Zero, "the fight ended before the presses");
        Assert.That(seen, Is.EqualTo(new[] { "pressed: Damnation Rampart", "shaken off: - Rampart", "about to land its last hit: - Rampart", "over: - -" }));
    }

    // What the player's own client resolves of a press (JobActionHandler), the gauge cost aside.
    private static void Press(TestClient client, uint actionId)
    {
        var player = client.Game.Player!;
        using var result = ActionResult.Begin(player, actionId, (ulong)player.GameObjectId);
        JobActions.ClearStatuses(player, actionId);
        JobActions.ApplyEffects(player, actionId, (ulong)player.GameObjectId, new Random(0));
    }
}
