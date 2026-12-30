using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;

namespace AnoMech.Tests;

// An attack pressed with nobody targeted: the client targets the nearest enemy itself, and the attack does
// to it what it does to one the player had targeted.
public class UntargetedPressTests
{
    private const uint Biolysis = 16540, BroilIv = 25865, ChainStratagem = 7436;
    private const ushort BiolysisStatus = 1895, ChainStratagemStatus = 1221;
    private const ulong Nobody = 0xE0000000;

    private static IEnumerable<TestCaseData> EveryFight()
        => ScenarioCatalog.Create().Scenarios.Select(s => new TestCaseData(s.GetType()).SetArgDisplayNames(s.FullName()));

    private static IEnumerable<JobId> Jobs() => Enum.GetValues<JobId>().Where(j => j >= JobId.Paladin && j is not (JobId.Arcanist or JobId.Rogue or JobId.BlueMage));

    [TestCaseSource(nameof(EveryFight))]
    public void TheFirstDotAndTheFirstSpellLand(Type scenario)
    {
        using var pull = new Pull(scenario, JobId.Scholar);
        if (!pull.WaitForAnEnemy()) Assert.Ignore("nobody to target in this one");
        pull.TargetNobody();
        pull.Press(Biolysis, Nobody);
        pull.Play(1f);
        var enemy = pull.Targeted!;
        Assert.That(enemy.StatusSlots.Any(s => s.StatusId == BiolysisStatus), "the dot is on the enemy the client targeted");
        if (!pull.WaitForAnEnemy()) return;
        pull.TargetNobody();
        pull.Press(BroilIv, Nobody);
        pull.Play(2f);
        Assert.That(pull.Hits.Where(h => h.Action == BroilIv).Select(h => h.Target), Is.EqualTo(new[] { pull.Targeted!.EntityId }), "whom the spell hit");
    }

    [TestCaseSource(nameof(Jobs))]
    public void EveryAttackDoesWhatItDoesWithATarget(JobId job)
    {
        var aimed = PressEverything(job, targeted: true);
        var unaimed = PressEverything(job, targeted: false);
        Assert.That(aimed.Select(h => h.Action).Distinct().Count(), Is.GreaterThan(5), "attacks that hit");
        Assert.That(unaimed, Is.EqualTo(aimed));
    }

    private static List<Hit> PressEverything(JobId job, bool targeted)
    {
        using var pull = new Pull(typeof(FruP4CrystallizeTimeScenario), job);
        Assert.That(pull.WaitForAnEnemy());
        foreach (var id in DataminingGameData.JobActionIds((uint)job, 100).Where(id => Natives.Data.Action(id) is { CanTargetHostile: true, CanTargetSelf: false, TargetArea: false }))
        {
            pull.TargetNobody();
            pull.Press(id, targeted ? (ulong)pull.Nearest()!.GameObjectId : Nobody);
            pull.Play(0.5f);
        }
        return pull.Hits;
    }

    [Test]
    public void WhatAGuestsFirstPressPutsOnTheEnemyIsOnEveryScreen()
    {
        var shown = new Dictionary<PartyRole, bool>();
        static bool Shows(TestClient c) => c.Fake.BattleCharas.LiveNpcs.Any(n => n.StatusSlots.Any(s => s.StatusId == ChainStratagemStatus));
        var inputs = new List<(double At, int Client, Action<TestClient> Input)>
        {
            (2, 1, c =>
            {
                c.Fake.BattleCharas.Player.TargetId = Id(Nobody);
                Assert.That(Shows(c), Is.False, "before it");
                c.Fake.PlayerInput.Execute(ChainStratagem, Nobody);
            }),
        };
        for (var i = 0; i < 3; i++)
            inputs.Add((4, i, c => shown[c.Seat] = Shows(c)));
        var run = MultiplayerRun.Play(typeof(FruP4CrystallizeTimeScenario), 0, 1, new PlayerSeat(PartyRole.MainTank, BotControlled: false),
            [new(PartyRole.ShieldHealer, BotControlled: false), new(PartyRole.PhysRangedDps, BotControlled: false)], immortal: true, stopAt: 6f,
            inputs: inputs, configure: c => c.Do(() =>
            {
                if (c.Seat == PartyRole.ShieldHealer) c.Fake.BattleCharas.Player.ClassJob = (byte)JobId.Scholar;
                c.Fake.PlayerActionState.HasJobGauge = true;
                var module = new UserActions(Natives.PlayerInput);
                Natives.UserActions = module;
                module.Enable();
            }));
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.InputsLeft, Is.Zero);
        Assert.That(shown, Is.EquivalentTo(new Dictionary<PartyRole, bool>
            { [PartyRole.MainTank] = true, [PartyRole.ShieldHealer] = true, [PartyRole.PhysRangedDps] = true }));
    }

    private static FFXIVClientStructs.FFXIV.Client.Game.Object.GameObjectId Id(ulong id) => new() { ObjectId = (uint)id, Type = 0 };

    private sealed record Hit(uint Action, uint Target, ushort Gives);

    // A pull with bots in the other seats and the player's presses going through the real module.
    private sealed class Pull : IDisposable
    {
        private const float LongestWait = 90f;
        private readonly PluginServicesState services = new();
        private readonly FakeGame fake = FakeGame.Install();
        private readonly Game game;
        private readonly UserActions module;

        public List<Hit> Hits { get; } = [];

        public Pull(Type scenarioType, JobId job)
        {
            fake.BattleCharas.Player.ClassJob = (byte)job;
            fake.BattleCharas.Player.MaxMana = fake.BattleCharas.Player.Mana = 10000;
            fake.PlayerActionState.HasJobGauge = true;
            Game? running = null;
            DalamudServices.Install(nameof(Plugin.Log), TraceLog.Create(() => running?.World.Events.Elapsed ?? 0f));
            DalamudServices.Install(nameof(Plugin.Config), new Configuration());
            PerRole.ForceSeats = true;
            game = running = new Game { GodMode = true };
            DalamudServices.Install(nameof(Plugin.Game), game);
            Natives.UserActions = module = new UserActions(fake.PlayerInput);
            module.Enable();
            ((FakeBattleChara)fake.BattleCharas.LocalPlayer).EffectReceived += effect => Hits.AddRange((effect.Targets ?? [])
                .Where(t => t.Id != fake.BattleCharas.Player.GameObjectId)
                // What it gives the player themself can be a matter of luck.
                .SelectMany(t => (t.Effects ?? []).Where(e => !e.AtSource).Select(e => new Hit(effect.ActionId, t.Id.ObjectId, e.GivesStatus ? e.Value : (ushort)0))).Distinct());
            var scenario = game.Catalog.Scenarios.Single(s => s.GetType() == scenarioType);
            game.ZoneIn(scenario.Phase.Zone, SessionMode.Local);
            var seat = LightParty.SeatFor(PartyRole.ShieldHealer, scenario.Phase.Zone.SeatOrder);
            game.StartScenario(new RunScenarioParams(scenario, new LocalPartyProvider { RoleOverride = seat }, 0, 0, 1));
        }

        public FakeCharacter? Targeted => fake.BattleCharas.LiveNpcs.FirstOrDefault(n => n.GameObjectId == fake.BattleCharas.Player.TargetId);

        public FakeCharacter? Nearest() => fake.BattleCharas.LiveNpcs.Where(n => n.SubKind == 5 && (n.TargetableStatus & 3) == 3)
            .MinBy(n => Vector3.Distance(n.Position, fake.BattleCharas.Player.Position));

        public void TargetNobody() => fake.BattleCharas.Player.TargetId = Id(Nobody);

        public bool WaitForAnEnemy()
        {
            for (var waited = 0f; Nearest() is null; waited += ScenarioRun.FrameSeconds)
            {
                if (waited > LongestWait) return false;
                Play(ScenarioRun.FrameSeconds);
            }
            return true;
        }

        public void Press(uint actionId, ulong targetId)
        {
            if (Natives.Data.Action(actionId)!.CastSeconds <= 0f)
            {
                fake.PlayerInput.Execute(actionId, targetId);
                return;
            }
            var player = fake.BattleCharas.Player;
            Assert.That(fake.PlayerInput.ExecuteCast(actionId, targetId), "the client takes the press");
            player.CurrentCastTime = player.TotalCastTime - 0.1f;
        }

        public void Play(float seconds)
        {
            for (var t = 0f; t < seconds; t += ScenarioRun.FrameSeconds)
                fake.Frame(ScenarioRun.FrameSeconds, dt => { Natives.Tick(dt); game.Tick(dt); });
        }

        public void Dispose()
        {
            PerRole.ForceSeats = false;
            module.Dispose();
            game.Dispose();
            services.Dispose();
        }
    }
}
