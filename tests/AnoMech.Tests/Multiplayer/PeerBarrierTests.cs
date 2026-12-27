using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Core.UserActions.Jobs;
using AnoMech.Scenarios.Umad.P3BlackHole;

namespace AnoMech.Tests;

// A peer Sage's own barriers, which the host never hears of: the host's enemies use them up on the Sage's
// own client, on the Sage and on a bot, and each gives Addersting there, unless the hit kills its holder.
public class PeerBarrierTests
{
    private const uint EukrasianDiagnosisAction = 24291, Attack = 31587;
    private const ushort EukrasianDiagnosis = 2607;
    private const PartyRole Sage = PartyRole.ShieldHealer, Bot = PartyRole.MainTank;

    [TestCase(false, "hit: 2, bare, bare")]
    [TestCase(true, "hit: 0, bare, bare")]
    public void AnEnemysHitUsesUpAPeersOwnBarriers(bool lethal, string after)
    {
        var seen = new List<string>();
        var handler = new SageStateHandler();
        void Look(TestClient sage, string when) => seen.Add($"{when}: {JobGaugeEdit.Snapshot().Sage.Addersting}, "
            + string.Join(", ", new[] { Sage, Bot }.Select(r => sage.Game.World.Party.Get(r)!.HasStatus(EukrasianDiagnosis) ? "shielded" : "bare")));

        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, new PlayerSeat(PartyRole.MeleeDpsA), [new PlayerSeat(Sage, BotControlled: false)],
            immortal: !lethal, beforeFrame: c => { if (!c.IsHost && c.Game.ActiveScenario is not null) handler.OnTick(1f / 60f); }, inputs:
            [
                (1, 1, sage =>
                {
                    sage.Fake.BattleCharas.Player.ClassJob = (byte)JobId.Sage;
                    sage.Fake.PlayerActionState.HasJobGauge = true;
                    sage.Fake.PlayerActionState.SendGauge(new() { ClassJobId = (byte)JobId.Sage });
                    sage.Fake.UserActions.PartyHit += handler.OnPartyHit;
                    foreach (var role in new[] { Sage, Bot })
                        JobActions.ApplyEffects(sage.Game.Player!, EukrasianDiagnosisAction, (ulong)sage.Game.World.Party.Get(role)!.GameObjectId, new Random(0));
                    Look(sage, "shielded");
                }),
                (1.5, 0, host =>
                {
                    var enemy = host.Game.World.Children.OfType<SimEnemy>().First(e => e.IsActive);
                    foreach (var role in new[] { Sage, Bot })
                        enemy.Cast(new EnemyAction(Attack)
                        {
                            Cast = new() { CastSecondsOverride = 0f },
                            Area = new() { CastTypeOverride = CastType.SingleTarget },
                            Effects = [EnemyActionEffects.Damage(lethal ? Severity.Lethal : null)],
                            Timing = new() { ImpactDelay = 0.2f },
                        }, host.Game.World.Party.Get(role));
                }),
                (2.5, 1, sage => Look(sage, "hit")),
            ]);
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.InputsLeft, Is.Zero, "the fight ended before the inputs");
        Assert.That(seen, Is.EqualTo(new[] { "shielded: 0, shielded, shielded", after }));
    }
}
