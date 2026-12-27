using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;

namespace AnoMech.Tests;

// Some seconds after the first death the fight stands still until somebody restarts it. The players don't:
// whatever their buttons give still shows and runs out as ever.
public class FrozenRunTests
{
    private const ushort Debuff = 2454, FlourishingSymmetry = 3017, FlourishingFlow = 3018, ThreefoldFanDance = 1820, FourfoldFanDance = 2699, FinishingMoveReady = 3868;
    private const ushort DiveReady = 1243, NastrondReady = 3844, LanceChargeStatus = 1864, SprintStatus = 50;
    private const uint Sprint = 3, LanceCharge = 85, Geirskogul = 3555, HighJump = 16478, Flourish = 16013;
    private const float FreezeSeconds = 5f, Tolerance = 0.5f, ShownWithin = 0.1f;
    private static readonly ushort[] Procs = [FlourishingSymmetry, FlourishingFlow, ThreefoldFanDance, FourfoldFanDance, FinishingMoveReady];

    private static IEnumerable<JobId> Jobs() => Enum.GetValues<JobId>().Where(j => j >= JobId.Paladin && j is not (JobId.Arcanist or JobId.Rogue or JobId.BlueMage));

    [TestCaseSource(nameof(Jobs))]
    public void WhatEveryButtonGivesShowsAndRunsOut(JobId job)
    {
        using var stay = new Stay(job);
        stay.Freeze();
        var before = stay.Shown().Select(s => (s.Who, s.StatusId)).ToHashSet();
        var given = new HashSet<ushort>();
        var unshownFor = new Dictionary<(string Who, ushort StatusId), float>();
        var problems = new HashSet<string>();
        void Look()
        {
            var shown = stay.Shown().Where(s => !before.Contains((s.Who, s.StatusId))).ToList();
            foreach (var (who, id, left) in shown)
            {
                given.Add(id);
                if (left < -Tolerance) problems.Add($"{Natives.Data.StatusName(id)} ({id}) stayed on {who} past its time");
            }
            var unshown = stay.Held().Except(shown.Select(s => (s.Who, s.StatusId))).Except(before).ToHashSet();
            foreach (var gone in unshownFor.Keys.Except(unshown).ToList()) unshownFor.Remove(gone);
            foreach (var held in unshown)
                if ((unshownFor[held] = unshownFor.GetValueOrDefault(held) + ScenarioRun.FrameSeconds) > ShownWithin)
                    problems.Add($"{Natives.Data.StatusName(held.StatusId)} ({held.StatusId}) never showed on {held.Who}");
        }

        foreach (var id in DataminingGameData.JobActionIds((uint)job, 100).Append(Sprint))
        {
            stay.Press(id);
            stay.Play(0.8f, Look);
        }
        stay.Play(65f, Look);
        Assert.That(stay.Game.Paused);
        Assert.That(given, Has.Count.GreaterThan(2), "buffs the job's buttons gave");
        Assert.That(problems, Is.Empty);
    }

    [Test]
    public void TheFightsOwnDebuffsStayAndTheirTimersNeverGoBackUp()
    {
        using var stay = new Stay(JobId.Dancer);
        stay.Game.Player!.AddStatus(Debuff, 12f);
        stay.Freeze();
        var left = 12f - FreezeSeconds;
        for (var i = 0; i < 10; i++)
        {
            stay.Press(i % 2 == 0 ? Flourish : Sprint);
            stay.Play(2f);
            left = MathF.Max(left - 2f, 0f);
            var shown = stay.Shown().Where(s => s.StatusId == Debuff).ToList();
            Assert.That(shown, Has.Count.EqualTo(1), $"{(i + 1) * 2} s into the freeze");
            Assert.That(MathF.Max(shown[0].Left, 0f), Is.EqualTo(left).Within(Tolerance), $"{(i + 1) * 2} s into the freeze");
        }
    }

    [Test]
    public void APlayerABotWalksStopsWhereTheyAre()
    {
        using var stay = new Stay(JobId.Dancer);
        DebugBotControl.Enabled = true;
        stay.Game.World.Fail("test", freeze: true);
        stay.Play(FreezeSeconds - 0.5f);
        var from = stay.Game.Player!.Position;
        stay.Game.Player.MoveTo(from + new Vector3(0f, 0f, 60f), AiManager.RunSpeed);
        stay.Play(0.6f);
        Assert.That(stay.Game.Paused);
        var at = stay.Game.Player.Position;
        Assert.That(Vector3.Distance(from, at), Is.GreaterThan(1f), "they were walking as it froze");
        stay.Play(3f);
        Assert.That(Vector3.Distance(at, stay.Game.Player.Position), Is.LessThan(0.2f));
    }

    [Test]
    public void AGuestsButtonsWorkAndWhatTheyShareEndsOnEveryScreen()
    {
        const int Dragoon = 1, Dancer = 2;
        const double Dies = 3, Pressed = Dies + FreezeSeconds + 2;
        var seen = new List<(double At, PartyRole Client, Dictionary<ushort, float> Own, bool Sprints)>();
        var frozen = new HashSet<PartyRole>();
        ulong Boss(TestClient c) => (ulong)c.Game.World.Children.OfType<SimEnemy>().First(e => e.IsActive && e.SpawnConfig.EnemyList != EnemyListMode.Never).GameObjectId;
        Action<TestClient> Press(uint action) => c =>
        {
            if (c.Game.Paused) frozen.Add(c.Seat);
            c.Fake.PlayerInput.Execute(action, Natives.Data.Action(action) is { CanTargetSelf: true } ? (ulong)c.Game.Player!.GameObjectId : Boss(c));
        };
        var inputs = new List<(double At, int Client, Action<TestClient> Input)>
        {
            (Dies, 0, c => c.Game.Kill((ISimPartyMember)c.Game.World.Party.Get(PartyRole.OffTank)!, "test")),
            (Pressed, Dancer, Press(Flourish)), (Pressed, Dragoon, Press(LanceCharge)),
            (Pressed + 0.8, Dragoon, Press(HighJump)), (Pressed + 1.6, Dragoon, Press(Geirskogul)), (Pressed + 1.6, Dancer, Press(Sprint)),
        };
        for (var at = Pressed + 2.5; at < Pressed + 34; at += 0.5)
            for (var client = 0; client < 3; client++)
            {
                var now = at - Pressed;
                inputs.Add((at, client, c => seen.Add((now, c.Seat,
                    c.Fake.BattleCharas.Player.StatusSlots.Where(s => s.StatusId != 0).GroupBy(s => s.StatusId).ToDictionary(g => g.Key, g => g.First().RemainingTime),
                    c.Fake.BattleCharas.Find(c.Game.World.Party.Get(PartyRole.PhysRangedDps)!.EntityId)?.StatusSlots.Any(s => s.StatusId == SprintStatus) == true))));
            }

        var run = MultiplayerRun.Play(typeof(FruP4CrystallizeTimeScenario), 0, 1, new PlayerSeat(PartyRole.MainTank, BotControlled: false),
            [new(PartyRole.MeleeDpsA, BotControlled: false), new(PartyRole.PhysRangedDps, BotControlled: false)],
            inputs: inputs.OrderBy(i => i.At), runs: 2, between: 40, stopAt: 60, configure: c => c.Do(() =>
            {
                c.Fake.BattleCharas.Player.ClassJob = (byte)(c.Seat switch { PartyRole.MeleeDpsA => JobId.Dragoon, PartyRole.PhysRangedDps => JobId.Dancer, _ => JobId.Paladin });
                c.Fake.PlayerActionState.HasJobGauge = true;
                var module = new UserActions(Natives.PlayerInput);
                Natives.UserActions = module;
                module.Enable();
            }));
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.InputsLeft, Is.Zero);
        Assert.That(frozen, Is.EquivalentTo(new[] { PartyRole.MeleeDpsA, PartyRole.PhysRangedDps }), "the fight stood still for both as they pressed");
        void Lasts(PartyRole who, ushort status, double from, double seconds)
        {
            foreach (var (at, client, own, _) in seen.Where(s => s.Client == who && Math.Abs(s.At - from - seconds) > 1))
                Assert.That(own.ContainsKey(status), Is.EqualTo(at < from + seconds), $"{who}'s {Natives.Data.StatusName(status)} {at:F1} s after the first press");
        }
        Assert.Multiple(() =>
        {
            foreach (var proc in Procs) Lasts(PartyRole.PhysRangedDps, proc, 0, 30);
            Lasts(PartyRole.MeleeDpsA, LanceChargeStatus, 0, 20);
            Lasts(PartyRole.MeleeDpsA, DiveReady, 0.8, 15);
            Lasts(PartyRole.MeleeDpsA, NastrondReady, 1.6, 20);
            foreach (var (at, client, _, sprints) in seen.Where(s => Math.Abs(s.At - 11.6) > 1))
                Assert.That(sprints, Is.EqualTo(at < 11.6), $"the dancer's Sprint on {client}'s screen {at:F1} s after the first press");
        });
    }

    // The player with a party of bots in a real fight, pressing through the real module.
    private sealed class Stay : IDisposable
    {
        private readonly PluginServicesState services = new();
        private readonly UserActions module;

        public FakeGame Fake { get; }
        public Game Game { get; }

        public Stay(JobId job)
        {
            Fake = FakeGame.Install();
            Fake.BattleCharas.Player.ClassJob = (byte)job;
            Fake.PlayerActionState.HasJobGauge = true;
            Game? game = null;
            DalamudServices.Install(nameof(Plugin.Log), TraceLog.Create(() => game?.World.Events.Elapsed ?? 0f));
            DalamudServices.Install(nameof(Plugin.Config), new Configuration());
            DebugBotControl.Enabled = false;
            PerRole.ForceSeats = true;
            Game = game = new Game { GodMode = true };
            DalamudServices.Install(nameof(Plugin.Game), game);
            Natives.UserActions = module = new UserActions(Fake.PlayerInput);
            module.Enable();
            var scenario = game.Catalog.Scenarios.Single(s => s is FruP4CrystallizeTimeScenario);
            game.ZoneIn(scenario.Phase.Zone, SessionMode.Local);
            game.StartScenario(RunController.Params(new ScenarioSelection(scenario, 0, 0, 1, PartyRole.PhysRangedDps), solo: false)!);
            Play(1f);
        }

        public void Freeze()
        {
            Game.World.Fail("test", freeze: true);
            Play(FreezeSeconds + 0.1f);
            Assert.That(Game.Paused);
        }

        public void Press(uint actionId)
            => Fake.PlayerInput.Execute(actionId, (ulong)(Natives.Data.Action(actionId) is { CanTargetSelf: false } ? Boss : Game.Player!).GameObjectId);

        private SimCharacter Boss => Game.World.Children.OfType<SimEnemy>().First(e => e.IsActive && e.SpawnConfig.EnemyList != EnemyListMode.Never);

        private IEnumerable<(string Who, SimCharacter Character)> Everyone()
            => Game.World.Party.FilledSlots().Select(s => (s.role.ToString(), s.member)).Append(("the boss", Boss));

        // What the client shows on everyone, with the time it has left there.
        public List<(string Who, ushort StatusId, float Left)> Shown()
            => Everyone().SelectMany(e => Fake.BattleCharas.Find(e.Character.EntityId) is { } c
                ? c.StatusSlots.Select((s, slot) => (e.Who, s.StatusId, Left: s.RemainingTime > 0f ? s.RemainingTime - c.StatusAges[slot] : 0f)).Where(s => s.StatusId != 0)
                : []).ToList();

        public IEnumerable<(string Who, ushort StatusId)> Held()
            => Everyone().SelectMany(e => e.Character.ActiveStatuses.Where(s => s.Slot >= 0 && !s.Hidden).Select(s => (e.Who, s.StatusId)));

        public void Play(float seconds, Action? each = null)
        {
            for (var t = 0f; t < seconds; t += ScenarioRun.FrameSeconds)
            {
                Fake.Frame(ScenarioRun.FrameSeconds, dt => { Natives.Tick(dt); Game.Tick(dt); });
                each?.Invoke();
            }
        }

        public void Dispose()
        {
            PerRole.ForceSeats = false;
            DebugBotControl.Enabled = false;
            module.Dispose();
            Game.Dispose();
            services.Dispose();
        }
    }
}
