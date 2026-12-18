using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;

namespace AnoMech.Tests;

// The host holds every player's statuses on its characters, as the server does: what a peer's own
// press puts on the boss or a party member shows on every client, the presser's own included, naming
// the presser; each target ticks once every 3 s on every client, all its DoTs (HoTs) summed and named
// by whoever applied the status in its highest slot; and a status a peer ends itself ends everywhere.
// Each client presses through its own real UserActions module.
public class PeerStatusTests
{
    private const uint Stormbite = 7407, Dia = 16532, Regen = 137;
    private const ushort StormbiteStatus = 1201, DiaStatus = 1871, RegenStatus = 158, NascentGlint = 1858;
    private const string HotTick = "0x604", DotTick = "0x605";
    private const PartyRole Bard = PartyRole.PhysRangedDps, Healer = PartyRole.RegenHealer, Caster = PartyRole.CasterDps;
    // Ticks from Settled on are the combined ones; Look is when every client's lists are read.
    private const double Settled = 7, Look = 9, End = 19;
    private const float TickGap = 3f, GapTolerance = 0.1f;

    private sealed record Tick(double At, uint Source, uint TopSource);

    // What one client showed: the ticks on the boss and on the caster's seat, and their statuses at
    // Look by id and the client's own entity id of their applier.
    private sealed class Seen
    {
        public readonly List<Tick> DotTicks = [], HotTicks = [];
        public readonly Dictionary<string, int> Cursor = [];
        public HashSet<(ushort, uint)> Boss = [], CasterSeat = [];
        public uint HealerId, BardId;
    }

    [Test]
    public void EveryClientShowsAPeersStatusesAndOneTickPerTargetEveryThreeSeconds()
    {
        var scenario = ScenarioCatalog.Create().Scenarios.First(s => s.SupportsMultiplayer).GetType();
        var seen = new[] { new Seen(), new Seen(), new Seen() };
        uint? boss = null;
        SimEnemy? BossOn(TestClient c) => c.Game.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.IsActive && e.BNpcBaseId == boss);
        int IndexOf(TestClient c) => c.IsHost ? 0 : c.Seat == Healer ? 1 : 2;

        void Press(TestClient c, uint actionId, ulong target) => c.Fake.PlayerInput.Execute(actionId, target);
        var inputs = new List<(double At, int Client, Action<TestClient> Input)>
        {
            (2, 0, c => Press(c, Stormbite, (ulong)BossOn(c)!.GameObjectId)),
            (3, 1, c => Press(c, Dia, (ulong)BossOn(c)!.GameObjectId)),
            (5.5, 1, c => Press(c, Regen, (ulong)c.Game.World.Party.Get(Caster)!.GameObjectId)),
        };
        for (var i = 0; i < 3; i++)
        {
            var index = i;
            inputs.Add((Look, index, c =>
            {
                var s = seen[index];
                s.HealerId = c.Game.World.Party.Get(Healer)!.EntityId;
                s.BardId = c.Game.World.Party.Get(Bard)!.EntityId;
                s.Boss = Shown(c, BossOn(c)!.EntityId);
                s.CasterSeat = Shown(c, c.Game.World.Party.Get(Caster)!.EntityId);
            }));
        }

        var run = MultiplayerRun.Play(scenario, 0, 1, new PlayerSeat(Bard, BotControlled: false),
            [new PlayerSeat(Healer, BotControlled: false), new PlayerSeat(Caster, BotControlled: false)], immortal: true, timeout: End,
            inputs: inputs, configure: InstallUserActions, beforeFrame: c =>
            {
                if (c.Game.ActiveScenario is null) return;
                if (c.IsHost) boss ??= c.Game.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.IsActive && e.SpawnConfig.EnemyList != EnemyListMode.Never)?.BNpcBaseId;
                var s = seen[IndexOf(c)];
                if (BossOn(c) is { } enemy) Collect(c, s, enemy.EntityId, DotTick, s.DotTicks);
                if (c.Game.World.Party.Get(Caster) is { } caster) Collect(c, s, caster.EntityId, HotTick, s.HotTicks);
            });
        Assert.That(run.Failure, Is.Null.Or.Contains("the fight to end"));

        var settled = run.StartedAt + Settled;
        Assert.Multiple(() =>
        {
            foreach (var (s, who) in seen.Zip(new[] { "the host", "the healer's client", "the caster's client" }))
            {
                Assert.That(s.Boss, Does.Contain((DiaStatus, s.HealerId)), $"{who}: the healer's Dia on the boss, from the healer");
                Assert.That(s.Boss, Does.Contain((StormbiteStatus, s.BardId)), $"{who}: the bard's Stormbite on the boss, from the bard");
                Assert.That(s.CasterSeat, Does.Contain((RegenStatus, s.HealerId)), $"{who}: the healer's Regen on the caster, from the healer");
                foreach (var (ticks, what) in new[] { (s.DotTicks, "DoT"), (s.HotTicks, "HoT") })
                {
                    var late = ticks.Where(t => t.At >= settled).ToList();
                    Assert.That(late, Has.Count.GreaterThanOrEqualTo(3), $"{who}: {what} ticks after both landed");
                    Assert.That(late.Zip(late.Skip(1), (a, b) => b.At - a.At), Has.All.EqualTo(TickGap).Within(GapTolerance),
                        $"{who}: one {what} tick per target every 3 s");
                    Assert.That(late.Select(t => t.Source), Is.EqualTo(late.Select(t => t.TopSource)),
                        $"{who}: each {what} tick names the applier of the status in its target's highest slot");
                }
            }
        });
    }

    [Test]
    public void AStatusAPeerEndsItselfEndsOnEveryClient()
    {
        var scenario = ScenarioCatalog.Create().Scenarios.First(s => s.SupportsMultiplayer).GetType();
        var before = new bool[3];
        var after = new bool[3];
        var sent = false;
        bool Shows(TestClient c) => Shown(c, c.Game.World.Party.Get(Healer)!.EntityId).Any(s => s.Item1 == NascentGlint);
        var inputs = new List<(double At, int Client, Action<TestClient> Input)>
        {
            (2, 0, c => c.Game.World.Party.Get(Healer)!.AddStatus(NascentGlint, 20f)),
            (4.5, 1, c => sent = c.Fake.PlayerInput.StatusOff(NascentGlint)),
        };
        for (var i = 0; i < 3; i++)
        {
            var index = i;
            inputs.Add((4, index, c => before[index] = Shows(c)));
            inputs.Add((7, index, c => after[index] = Shows(c)));
        }
        var run = MultiplayerRun.Play(scenario, 0, 1, new PlayerSeat(PartyRole.MainTank, BotControlled: false),
            [new PlayerSeat(Healer, BotControlled: false), new PlayerSeat(Caster, BotControlled: false)], immortal: true, timeout: 9,
            inputs: inputs, configure: InstallUserActions);
        Assert.That(run.Failure, Is.Null.Or.Contains("the fight to end"));
        Assert.Multiple(() =>
        {
            Assert.That(before, Is.All.True, "every client showed the healer's Nascent Glint");
            Assert.That(sent, Is.True, "the healer's client asked to end it");
            Assert.That(after, Is.All.False, "no client shows it once the healer ended it");
        });
    }

    // Each client's own module, as the plugin installs it; the host resolves its players' actions,
    // and the peers follow it.
    private static void InstallUserActions(TestClient client) => client.Do(() =>
    {
        var module = new UserActions(Natives.PlayerInput);
        Natives.UserActions = module;
        if (client.IsHost) module.Enable();
    });

    // What the client shows on the character: each status by id and its applier's entity id there.
    private static HashSet<(ushort, uint)> Shown(TestClient c, uint entityId)
        => c.Fake.BattleCharas.Find(entityId)?.Statuses.Keys.Select(k => (k.StatusId, k.Source)).ToHashSet() ?? [];

    // The ticks the client was sent on the character since the last look, with the applier its own
    // status list then shows in the highest occupied slot.
    private static void Collect(TestClient c, Seen s, uint entityId, string category, List<Tick> ticks)
    {
        var rows = c.Fake.Timeline.Rows;
        var from = s.Cursor.GetValueOrDefault(category);
        s.Cursor[category] = rows.Count;
        var actor = entityId.ToString("X8");
        var top = c.Fake.BattleCharas.Find(entityId)?.StatusSlots.LastOrDefault(slot => slot.StatusId != 0) ?? default;
        for (var i = from; i < rows.Count; i++)
        {
            var row = rows[i];
            // The local player's own is ac_self.
            if (row["kind"] is not ("ac" or "ac_self") || row["id"] != category || row["actor"] != actor) continue;
            var args = row["p"].Split(',');
            ticks.Add(new Tick(double.Parse(row["t"], System.Globalization.CultureInfo.InvariantCulture),
                FakeCharacter.StatusSource(Convert.ToUInt32(args[2], 16)), FakeCharacter.StatusSource(top.SourceEntityId)));
        }
    }
}
