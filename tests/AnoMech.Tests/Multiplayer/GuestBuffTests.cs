using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;
using AnoMech.Scenarios.Top.P5Sigma;

namespace AnoMech.Tests;

// What a guest's buttons give themselves and the party is on every player's screen, as it is when the
// host presses them: with the same time left, and gone when it's gone, in a live pull and in one that
// stands still after a death.
public class GuestBuffTests
{
    private const PartyRole Host = PartyRole.OffTank, Watcher = PartyRole.ShieldHealer;
    private const double FirstPress = 1, Gap = 0.5, FreezeSeconds = 6, Tail = 62, Fps = 30;
    // A press crosses to the host and from there to the others.
    private const double ArrivesWithin = 0.4, OwnWithin = 0.1;
    private const float TimeTolerance = 0.5f;
    private static readonly ConnectionProfile Link = TestRelay.Perfect with { UploadLatency = 0.04, DownloadLatency = 0.04, HostFps = Fps, PeerFps = Fps };

    private static IEnumerable<JobId> Jobs() => Enum.GetValues<JobId>().Where(j => j >= JobId.Paladin && j is not (JobId.Arcanist or JobId.Rogue or JobId.BlueMage));

    private readonly record struct Held(PartyRole On, ushort StatusId)
    {
        public override string ToString() => $"{Natives.Data.StatusName(StatusId)} ({StatusId}) on {On}";
    }

    private readonly record struct Shown(ushort Param, float Left, bool FromPresser, int Times);

    [TestCaseSource(nameof(Jobs))]
    public void EveryButtonsBuffsAreOnEveryScreen(JobId job)
    {
        var screens = PressEverything(job, byHost: false);
        TestContext.Out.WriteLine($"{screens.Given.Count} buffs: {string.Join("; ", screens.Given.Order())}");
        foreach (var problem in screens.Problems) TestContext.Out.WriteLine(problem);
        Assert.That(screens.Given, Has.Count.GreaterThan(2), "buffs the job's buttons gave");
        Assert.That(screens.Problems, Is.Empty);
        screens.EveryoneIsToldTheSame();
    }

    [Test]
    public void WhatTheHostsButtonsGiveIsToldOnEveryScreen([Values(JobId.Dragoon, JobId.Dancer, JobId.Bard, JobId.Scholar, JobId.Warrior)] JobId job)
        => PressEverything(job, byHost: true).EveryoneIsToldTheSame();

    // Each of the job's buttons in a live pull, then again in one that stands still.
    private static Screens PressEverything(JobId job, bool byHost)
    {
        var seat = SeatOf(job);
        var presser = byHost ? 0 : 1;
        List<uint> actions = [];
        using (new PluginServicesState())
        {
            FakeGame.Install();
            actions.AddRange(DataminingGameData.JobActionIds((uint)job, 100));
        }
        var frozenFrom = FirstPress + actions.Count * Gap + FreezeSeconds;
        var inputs = new List<(double At, int Client, Action<TestClient> Input)>
        {
            (frozenFrom - FreezeSeconds, 0, c =>
            {
                c.Game.GodMode = false;
                c.Game.Kill((ISimPartyMember)c.Game.World.Party.Get(PartyRole.MeleeDpsB)!, "test");
                c.Game.GodMode = true;
            }),
        };
        for (var i = 0; i < actions.Count; i++)
            foreach (var from in new[] { FirstPress, frozenFrom })
            {
                var id = actions[i];
                inputs.Add((from + i * Gap, presser, c => Press(c, id)));
            }
        var end = frozenFrom + actions.Count * Gap + Tail;

        var screens = new Screens(seat);
        var run = MultiplayerRun.Play(typeof(FruP4CrystallizeTimeScenario), 0, 1, new PlayerSeat(byHost ? seat : Host, BotControlled: false),
            [new PlayerSeat(byHost ? Host : seat, BotControlled: false), new PlayerSeat(Watcher, BotControlled: false)], Link, Link, immortal: true,
            inputs: inputs, after: end - frozenFrom + FreezeSeconds, configure: c =>
            {
                PlayAs(c, c.Seat == seat ? job : null);
                screens.Listen(c);
            }, beforeFrame: screens.Look);
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.InputsLeft, Is.Zero);
        return screens;
    }

    private const ushort BattleLitany = 786, TechnicalFinish = 1822;

    // Two guests' party buffs up at once are on all eight bars of every screen, once each. Every player is
    // told once that theirs ended, and the presser once that they gained it.
    [Test]
    public void TwoGuestsPartyBuffsAreOnEveryBarOnce()
    {
        const PartyRole dragoon = PartyRole.MeleeDpsA, dancer = PartyRole.PhysRangedDps;
        const double seconds = 20;
        ISessionNetwork network = null!;
        var pressed = double.NaN;
        var bars = new List<(PartyRole Client, double At, ushort Status, int Seats, int Slots)>();
        var told = new Dictionary<(PartyRole Client, ushort Status), int>();
        var listening = new HashSet<PartyRole>();
        var lands = new Dictionary<ushort, double> { [BattleLitany] = Landing.Delay(3557, BattleLitany), [TechnicalFinish] = 0 };
        ushort[] buffs = [BattleLitany, TechnicalFinish];
        void Look(TestClient client)
        {
            if (client.Game.ActiveScenario is null || client.Game.Player is null) return;
            StandNearTheMiddle(client, dragoon);
            if (listening.Add(client.Seat))
                ((FakeBattleChara)client.Fake.BattleCharas.LocalPlayer).EffectReceived += effect =>
                {
                    // 0x0E: the target gains it; 0x0F: the presser, in an enemy's list.
                    foreach (var id in (effect.Targets ?? []).SelectMany(t => (t.Effects ?? []).Where(e => buffs.Contains(e.Value)
                                 && (e.Type == 0x0F || e.Type == 0x0E && t.Id == client.Fake.BattleCharas.Player.GameObjectId))).Select(e => e.Value))
                        told[(client.Seat, id)] = told.GetValueOrDefault((client.Seat, id)) + 1;
                };
            var shown = client.Game.World.Party.FilledSlots().SelectMany(s => client.Fake.BattleCharas.Find(s.member.EntityId) is { } character
                ? character.StatusSlots.Where(status => buffs.Contains(status.StatusId)).Select(status => (s.role, status.StatusId)) : []).ToList();
            foreach (var buff in buffs)
                bars.Add((client.Seat, network.Now - pressed, buff, shown.Where(s => s.StatusId == buff).Distinct().Count(), shown.Count(s => s.StatusId == buff)));
        }
        var texts = new Dictionary<PartyRole, List<string>>();
        var run = MultiplayerRun.Play(typeof(FruP4CrystallizeTimeScenario), 0, 1, new PlayerSeat(Host, BotControlled: false),
            [new PlayerSeat(dragoon, BotControlled: false), new PlayerSeat(dancer, BotControlled: false)], Link, Link, immortal: true, stopAt: 26f,
            inputs: [(2, 1, c => { pressed = network.Now; Press(c, 3557); }), (2, 2, c => Press(c, 16196))], network: n => network = n,
            configure: c => PlayAs(c, c.Seat switch { dragoon => JobId.Dragoon, dancer => JobId.Dancer, _ => null }),
            beforeFrame: c =>
            {
                Look(c);
                if (c.Game.ActiveScenario is not null)
                    texts[c.Seat] = c.Fake.Timeline.RunRows.Where(r => r["kind"] == "ac_self" && r["id"] is "0x14" or "0x15").Select(r => $"{r["id"]} {r["p"].Split(',')[0]}").ToList();
            });
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.InputsLeft, Is.Zero);
        Assert.Multiple(() =>
        {
            foreach (var bar in bars)
            {
                if (bar.At > lands[bar.Status] + ArrivesWithin && bar.At < seconds - ArrivesWithin) Assert.That((bar.Seats, bar.Slots), Is.EqualTo((8, 8)), $"{bar.Client}'s screen, {Natives.Data.StatusName(bar.Status)} at {bar.At:F2} s");
                if (bar.At > seconds + 2 * ArrivesWithin) Assert.That(bar.Slots, Is.Zero, $"{bar.Client}'s screen, {Natives.Data.StatusName(bar.Status)} at {bar.At:F2} s");
            }
            foreach (var client in new[] { Host, dragoon, dancer })
                foreach (var buff in buffs)
                    Assert.That(texts[client].Count(e => e == $"0x15 0x{buff:X}"), Is.EqualTo(1), $"{client} told that {buff} ended");
            foreach (var (client, buff) in new[] { (dragoon, BattleLitany), (dancer, TechnicalFinish) })
                Assert.That(told.GetValueOrDefault((client, buff)) + texts[client].Count(e => e == $"0x14 0x{buff:X}"), Is.EqualTo(1), $"{client} told of gaining {buff}");
        });
    }

    public readonly record struct PartyBuff(JobId Job, uint Action, double? More, bool Both = false);

    private static readonly PartyBuff[] PartyBuffs =
    [
        new(JobId.Dancer, 16196, 1.05), new(JobId.Dancer, 16196, 1.05, Both: true),    // Technical Finish
        new(JobId.Dancer, 16193, 1.01), new(JobId.Dancer, 16195, 1.03),                // with one step, with three
        new(JobId.Ninja, 36957, 1.05), new(JobId.Ninja, 36957, 1.05, Both: true),      // Dokumori, on the boss
        new(JobId.Dragoon, 3557, null),                                                // Battle Litany
        new(JobId.Scholar, 7436, null),                                                // Chain Stratagem, on the boss
    ];

    // A buff of a guest's is in the numbers the host and the other guest see on their own hits. With
    // their gear's critical hit rate at none, one that raises it shows as critical hits. Both: the other
    // guest plays the same job and pressed theirs just before, which counts once. Crystallize Time's guests
    // hold all the statuses the host shows (MirrorsHostStatuses); most fights' don't.
    [Test]
    public void AGuestsBuffCountsInTheOthersNumbers([Values(typeof(FruP4CrystallizeTimeScenario), typeof(TopP5SigmaScenario))] Type fight,
        [ValueSource(nameof(PartyBuffs))] PartyBuff pressed)
    {
        var (job, buff, more, both) = pressed;
        // Enough that a 10% critical hit rate always shows.
        const int presses = 130;
        const double gap = 0.07, buffAt = 1 + presses * gap + 0.5, second = buffAt + 1;
        const uint shieldLob = 24, ruinII = 17870, cascade = 15989, throwingDagger = 2247;
        var watchers = both ? job : JobId.Scholar;
        var watchersHit = watchers switch { JobId.Dancer => cascade, JobId.Ninja => throwingDagger, _ => ruinII };
        var seat = SeatOf(job);
        var hits = new Dictionary<PartyRole, List<(uint Amount, bool Critical)>> { [Host] = [], [Watcher] = [] };
        var inputs = new List<(double At, int Client, Action<TestClient> Input)> { (buffAt, 1, c => Press(c, buff)) };
        if (both) inputs.Add((buffAt - 0.3, 2, c => Press(c, buff)));
        for (var i = 0; i < presses; i++)
            foreach (var from in new[] { 1, second })
            {
                inputs.Add((from + i * gap, 0, c => Press(c, shieldLob)));
                inputs.Add((from + i * gap, 2, c => Press(c, watchersHit)));
            }
        var listening = new HashSet<PartyRole>();
        var run = MultiplayerRun.Play(fight, 0, 1, new PlayerSeat(Host, BotControlled: false),
            [new PlayerSeat(seat, BotControlled: false), new PlayerSeat(Watcher, BotControlled: false)], Link, Link, immortal: true, inputs: inputs, stopAt: (float)(second + presses * gap + 0.5),
            configure: c =>
            {
                PlayAs(c, c.Seat == seat ? job : c.IsHost ? JobId.Paladin : watchers);
                StartFresh(c, fight);
                foreach (var (attribute, value) in Gear) c.Fake.PlayerActionState.Attributes[attribute] = value;
            },
            beforeFrame: client =>
            {
                if (client.Game.ActiveScenario is null) return;
                StandNearTheMiddle(client, seat);
                if (!hits.TryGetValue(client.Seat, out var seen) || !listening.Add(client.Seat)) return;
                ((FakeBattleChara)client.Fake.BattleCharas.LocalPlayer).EffectReceived += effect =>
                {
                    if (effect.ActionId != (client.IsHost ? shieldLob : watchersHit)) return;
                    foreach (var hit in (effect.Targets ?? []).SelectMany(t => t.Effects ?? []).Where(e => e.IsDamage))
                        seen.Add(((uint)((hit.Param4 & 0x40) != 0 ? hit.Param3 << 16 | hit.Value : hit.Value), (hit.Param0 & 0x20) != 0));
                };
            });
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.InputsLeft, Is.Zero);
        Assert.Multiple(() =>
        {
            foreach (var (client, seen) in hits)
            {
                Assert.That(seen, Has.Count.EqualTo(presses * 2), $"{client}'s hits");
                var (before, after) = (seen.Take(presses).ToList(), seen.Skip(presses).ToList());
                Assert.That(before.Any(h => h.Critical), Is.False, $"{client}'s critical hits before the buff");
                if (more is { } times) Assert.That(Middle(after) / Middle(before), Is.EqualTo(times).Within(0.01), $"{client}'s hits with the buff against those before");
                else Assert.That(after.Any(h => h.Critical), $"{client}'s critical hits with the buff");
            }
        });

        // A number is within 5% of what it'd be without its roll.
        static double Middle(List<(uint Amount, bool Critical)> numbers) => (numbers.Min(n => n.Amount) + numbers.Max(n => n.Amount)) / 2.0;
    }

    // No buffs but the ones the test presses: nobody starts in the middle of a rotation, and the bots hold theirs.
    private static void StartFresh(TestClient client, Type fight) => client.Do(() =>
    {
        Plugin.Config.BotsUsePartyBuffs = false;
        RotationPicks.Set(client.Game.Catalog.Scenarios.Single(s => s.GetType() == fight), (JobId)client.Fake.BattleCharas.Player.ClassJob, new RotationPick { Card = RotationCard.Fresh });
    });

    // Strength, Dexterity, Mind, weapon and magic damage, tenacity, direct hit, critical hit, determination: neither
    // a critical nor a direct hit of their own.
    private static readonly (int Attribute, int Value)[] Gear = [(1, 3000), (2, 3000), (5, 3000), (12, 120), (13, 120), (19, 420), (22, 0), (27, -700), (44, 440)];

    private static void StandNearTheMiddle(TestClient client, PartyRole presser)
        => client.Fake.BattleCharas.Player.Position = client.Game.World.Coordinates.ToGlobal(client.Seat == Host ? new Vector3(1f, 0f, 0f)
            : client.Seat == presser ? new Vector3(0f, 0f, 1f) : new Vector3(-1f, 0f, 0f));

    // The presser's own sim against what every client shows, frame by frame.
    private sealed class Screens(PartyRole presser)
    {
        // Starting: its time runs only as the press lands (StartsIn). Mitigation is told with that wait added.
        private Dictionary<Held, (ushort Param, float Left, bool Starting)> held = [];
        private readonly Dictionary<(PartyRole Client, string Problem), double> wrongFor = [];
        public readonly SortedSet<string> Problems = [];
        public readonly HashSet<string> Given = [];
        // How often each client showed the text of a gain over whom.
        private readonly Dictionary<PartyRole, Dictionary<string, int>> told = [];
        // How often the presser's own actions named each mitigation it gave.
        private readonly Dictionary<string, int> mitigation = [];

        public void EveryoneIsToldTheSame()
        {
            var own = told[presser];
            Assert.That(own, Has.Count.GreaterThan(2), "gains the presser was told of");
            Assert.That(mitigation.Where(m => own.GetValueOrDefault(m.Key) != m.Value).Select(m => $"{m.Key}: {own.GetValueOrDefault(m.Key)} times for {m.Value} presses"), Is.Empty, "the presser's screen");
            Assert.Multiple(() =>
            {
                foreach (var (client, seen) in told)
                    Assert.That(own.Keys.Union(seen.Keys).Where(k => own.GetValueOrDefault(k) != seen.GetValueOrDefault(k))
                        .Select(k => $"{k}: {seen.GetValueOrDefault(k)} times, {own.GetValueOrDefault(k)} on the presser's"), Is.Empty, $"{client}'s screen");
            });
        }

        public void Listen(TestClient client)
        {
            var seen = told[client.Seat] = [];
            string Gain(uint who, ushort statusId)
            {
                var over = client.Game.World.Party.FilledSlots().Where(s => s.member.EntityId == who).Select(s => s.role.ToString()).FirstOrDefault("an enemy");
                return $"{Natives.Data.StatusName(statusId)} ({statusId}) over {over}";
            }
            client.Fake.BattleCharas.GainTold += (who, statusId) => seen[Gain(who, statusId)] = seen.GetValueOrDefault(Gain(who, statusId)) + 1;
            if (client.Seat != presser || client.Fake.BattleCharas.LocalPlayer is not FakeBattleChara own) return;
            own.EffectReceived += effect =>
            {
                foreach (var target in effect.Targets ?? [])
                    foreach (var entry in (target.Effects ?? []).Where(e => e.GivesStatus && HostReport.IsReported(e.Value)))
                    {
                        var gain = Gain(entry.AtSource ? own.EntityId : target.Id.ObjectId, entry.Value);
                        mitigation[gain] = mitigation.GetValueOrDefault(gain) + 1;
                    }
            };
        }

        public void Look(TestClient client)
        {
            if (client.Game.ActiveScenario is null) return;
            StandNearTheMiddle(client, presser);
            if (client.Seat == presser)
            {
                held = client.Game.World.Party.FilledSlots().SelectMany(s => s.member.ActiveStatuses.Where(status => status.Slot >= 0 && !status.Hidden)
                    .Select(status => (new Held(s.role, status.StatusId), (status.StatusParam, HostReport.IsReported(status.StatusId) ? status.RemainingTime + status.StartsIn : status.RemainingTime, status.StartsIn > 0f)))).ToDictionary(s => s.Item1, s => s.Item2);
                foreach (var (what, _) in held) Given.Add(what.ToString());
            }

            var shown = ShownOn(client, presser);
            var wrong = new List<(Held What, string Problem)>();
            // Its time stands still until it lands, and on anyone but the presser it may show only then.
            foreach (var (what, (param, left, starting)) in held)
            {
                if (left is > 0f and < (float)ArrivesWithin || starting && what.On != presser) continue;
                if (!shown.TryGetValue(what, out var there)) wrong.Add((what, $"{what} doesn't show"));
                else if (there.Param != param) wrong.Add((what, $"{what} shows its count or kind as {there.Param}, not {param}"));
                else if (MathF.Abs(there.Left - left) > TimeTolerance) wrong.Add((what, $"{what} shows the wrong time left"));
                if (there.Times > 1) wrong.Add((what, $"{what} shows twice"));
            }
            foreach (var (what, there) in shown)
                if (there.FromPresser && !held.ContainsKey(what)) wrong.Add((what, $"{what} still shows after it ended"));

            foreach (var over in wrongFor.Keys.Where(k => k.Client == client.Seat && wrong.All(w => w.Problem != k.Problem)).ToList()) wrongFor.Remove(over);
            foreach (var (what, problem) in wrong)
                if ((wrongFor[(client.Seat, problem)] = wrongFor.GetValueOrDefault((client.Seat, problem)) + 1 / Fps) > (Own(client, what) ? OwnWithin : ArrivesWithin))
                    Problems.Add($"{(client.IsHost ? "the host's screen" : client.Seat == presser ? "the presser's own screen" : "the other guest's screen")}: {problem}");
        }

        // Mitigation shows on its presser once the host has it too, as before.
        private bool Own(TestClient client, Held what) => client.Seat == presser && what.On == presser && !HostReport.IsReported(what.StatusId);
    }

    private static Dictionary<Held, Shown> ShownOn(TestClient client, PartyRole presser)
    {
        var from = client.Game.World.Party.Get(presser)?.EntityId;
        return client.Game.World.Party.FilledSlots().SelectMany(s => client.Fake.BattleCharas.Find(s.member.EntityId) is { } character
                ? character.StatusSlots.Select((status, slot) => (On: s.role, status, Age: character.StatusAges[slot])).Where(e => e.status.StatusId != 0)
                : [])
            .GroupBy(e => new Held(e.On, e.status.StatusId))
            .ToDictionary(g => g.Key, g => new Shown(g.First().status.Param,
                g.First().status.RemainingTime > 0f ? MathF.Max(g.First().status.RemainingTime - g.First().Age, 0f) : -g.First().status.RemainingTime,
                g.Any(e => e.status.SourceEntityId == from), g.Count()));
    }

    private static void Press(TestClient client, uint actionId)
    {
        if (client.Game.Player is not { Dead: false } player) return;
        var action = Natives.Data.Action(actionId);
        var target = action is { CanTargetParty: true, CanTargetSelf: false } ? client.Game.World.Party.Get(Watcher)
            : action is { CanTargetSelf: false } ? client.Game.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.IsActive && e.SpawnConfig.EnemyList != EnemyListMode.Never)
            : null;
        client.Fake.PlayerInput.Execute(actionId, (ulong)(target ?? player).GameObjectId);
    }

    private static void PlayAs(TestClient client, JobId? job) => client.Do(() =>
    {
        if (job is { } played) client.Fake.BattleCharas.Player.ClassJob = (byte)played;
        client.Fake.PlayerActionState.HasJobGauge = true;
        var module = new UserActions(Natives.PlayerInput);
        Natives.UserActions = module;
        module.Enable();
    });

    private static PartyRole SeatOf(JobId job) => job switch
    {
        JobId.Paladin or JobId.Warrior or JobId.DarkKnight or JobId.Gunbreaker => PartyRole.MainTank,
        JobId.WhiteMage or JobId.Scholar or JobId.Astrologian or JobId.Sage => PartyRole.RegenHealer,
        JobId.Bard or JobId.Machinist or JobId.Dancer => PartyRole.PhysRangedDps,
        JobId.BlackMage or JobId.Summoner or JobId.RedMage or JobId.Pictomancer => PartyRole.CasterDps,
        _ => PartyRole.MeleeDpsA,
    };
}
