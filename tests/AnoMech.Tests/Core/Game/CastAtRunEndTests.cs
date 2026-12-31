using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P3Apocalypse;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Tests;

// The player is casting as the run ends, however it ends: the bar goes with the run, nothing of the
// cast lands after it, and the next run starts as if it had never been pressed. One that had landed
// only loses the rest of its bar.
public class CastAtRunEndTests
{
    public enum End { Stop, Retry, Leave, StopAfterWipe, RetryAfterWipe }

    // How far the cast is as the run ends: pressed the frame before, half way, or landed with its bar
    // still running out.
    public enum Moment { Pressed, Half, Landed }

    private const uint Medica = 124, FireThree = 152, Meteor = 205, PulseOfLife = 208, Teleport = 5, Return = 6;
    private static readonly Type OneFight = typeof(FruP3ApocalypseScenario);
    private const float PressAt = 1f;
    // Less than the half second the server settles a cast ahead of its bar.
    private const float LandedWithLeft = 0.25f;

    private static IEnumerable<TestCaseData> EveryFight()
        => from scenario in ScenarioCatalog.Create().Scenarios
           from end in new[] { End.Stop, End.Retry, End.Leave }
           select new TestCaseData(scenario.GetType(), end).SetArgDisplayNames(scenario.FullName(), end.ToString());

    [TestCaseSource(nameof(EveryFight))]
    public void ACastEndsWithTheRun(Type scenarioType, End end) => Check(scenarioType, end, Moment.Half, JobId.WhiteMage, Medica);

    [Test]
    public void ACastEndsWithTheRunHoweverFarItIs([Values] End end, [Values] Moment moment,
        [Values(Medica, FireThree, Meteor, PulseOfLife, Teleport, Return)] uint action)
    {
        Check(OneFight, end, moment, action is FireThree or Meteor ? JobId.BlackMage : JobId.WhiteMage, action);
        // The client refuses both in combat, which a run is. Pressed anyway, they land and fade the player out.
        if (action is Teleport or Return) Assert.That(PlayerTrouble.Take(), Is.All.Contains("hides whoever plays it"));
    }

    // A limit break works with the module off too.
    [Test]
    public void ALimitBreakEndsWithTheRunWithTheActionsOff([Values] End end, [Values] Moment moment, [Values(Meteor, PulseOfLife)] uint action)
        => Check(OneFight, end, moment, action is Meteor ? JobId.BlackMage : JobId.WhiteMage, action, actions: false);

    // The slidecast window is the player's to widen: a cast inside it hasn't landed for that.
    [Test]
    public void AWideSlidecastWindowLandsNothingAfterTheRun([Values] End end)
        => Check(OneFight, end, Moment.Half, JobId.WhiteMage, Medica, slidecast: 1.5f);

    [Test]
    public void ACastBegunBetweenRunsEndsAsTheNextOneStarts([Values(Medica, Meteor)] uint action)
    {
        using var stay = new Stay(OneFight, action is Meteor ? JobId.BlackMage : JobId.WhiteMage);
        stay.Start();
        stay.PlayTo(PressAt);
        stay.End(End.Stop);
        stay.Press(action);
        stay.Wait(stay.BarSeconds(action) / 2);
        Assert.That(stay.Casting, Is.True, "between runs the player casts as they like");
        stay.Start();
        CheckNextRun(stay, action, landed: 0);
    }

    // Offline, the inn answers presses as a run does.
    [Test]
    public void ACastBegunBetweenRunsEndsOnTheWayToTheInn([Values(Medica, Meteor)] uint action, [Values(0.5f, 3f)] float slidecast)
    {
        using var stay = new Stay(OneFight, action is Meteor ? JobId.BlackMage : JobId.WhiteMage, slidecast: slidecast);
        stay.Start();
        stay.PlayTo(PressAt);
        stay.End(End.Stop);
        stay.Press(action);
        stay.Wait(stay.BarSeconds(action) / 2);
        stay.End(End.Leave);
        stay.StandInTheOfflineInn();
        Assert.That(stay.Casting, Is.False, "the bar, back in the inn");
        Assert.That(stay.StartRefusal, Is.Null.Or.Not.StartsWith("casting"), "why the inn won't start the next run");
        stay.Wait(stay.BarSeconds(action) + 1f);
        Assert.That(stay.Landed(action), Is.Zero, "landings in the inn");
    }

    private static void Check(Type scenarioType, End end, Moment moment, JobId job, uint action, bool actions = true, float? slidecast = null)
    {
        using var stay = new Stay(scenarioType, job, actions, slidecast);
        stay.Start();
        stay.PlayTo(PressAt);
        if (end is End.StopAfterWipe or End.RetryAfterWipe) stay.Wipe();
        stay.Press(action);
        var bar = stay.BarSeconds(action);
        stay.Wait(moment switch { Moment.Pressed => 0f, Moment.Half => bar / 2, _ => bar - LandedWithLeft });
        Assert.That(stay.Casting, Is.True, "the bar is up as the run ends");
        var landed = stay.Landed(action);
        Assert.That(landed, Is.EqualTo(moment == Moment.Landed ? 1 : 0), "landings before the end");

        stay.End(end);
        Assert.That(stay.Casting, Is.False, "the bar, once the run is over");
        if (end is End.Leave)
            Assert.That(stay.StartRefusal, Is.Null.Or.Not.StartsWith("casting"), "why the inn won't start the next run");
        if (end is not (End.Retry or End.RetryAfterWipe))
        {
            stay.Wait(bar + 1f);
            Assert.That(stay.Landed(action), Is.EqualTo(landed), "landings after the end");
            Assert.That(stay.Mana, Is.EqualTo(stay.MaxMana), "MP after the end");
            stay.Start();
        }
        CheckNextRun(stay, action, landed);
    }

    // The run is up: no bar from before it, and the same press again goes through and lands once, in its own time.
    private static void CheckNextRun(Stay stay, uint action, int landed)
    {
        Assert.That(stay.Casting, Is.False, "the bar as the next run starts");
        Assert.That(stay.Refused(action), Is.False, "the same button in the next run");
        stay.Press(action);
        var bar = stay.BarSeconds(action);
        stay.Wait(bar - 0.7f);
        Assert.That(stay.Landed(action), Is.EqualTo(landed), "landings before the next run's own cast is due");
        stay.Wait(1f);
        Assert.That(stay.Landed(action), Is.EqualTo(landed + 1), "landings once it is");
    }

    // The offline app's or the game's own client, its player alone at the keyboard with bots in the
    // other seats and the real UserActions answering their presses.
    private sealed class Stay : IDisposable
    {
        private const float FrameSeconds = 1f / 60f;

        private readonly FakeGame fake;
        private readonly Game game;
        private readonly UserActions module;
        private readonly RunScenarioParams run;
        private float clock;

        public Stay(Type scenarioType, JobId job, bool actions = true, float? slidecast = null)
        {
            fake = FakeGame.Install();
            fake.Timeline.Clock = () => clock;
            fake.Zone.GatesOnInput = true;
            DalamudServices.Install(nameof(Plugin.Log), TraceLog.Create(() => clock));
            var config = new Configuration();
            if (slidecast is { } window) config.CastInterruptThreshold = window;
            DalamudServices.Install(nameof(Plugin.Config), config);
            var player = fake.BattleCharas.Player;
            player.ClassJob = (byte)job;
            player.MaxMana = player.Mana = 10000;
            module = new UserActions(fake.PlayerInput);
            if (actions) module.Enable();
            Natives.UserActions = module;
            PerRole.ForceSeats = true;
            game = new Game { GodMode = true };
            DalamudServices.Install(nameof(Plugin.Game), game);
            var scenario = game.Catalog.Scenarios.Single(s => s.GetType() == scenarioType);
            var wanted = job == JobId.BlackMage ? PartyRole.CasterDps : PartyRole.RegenHealer;
            run = new RunScenarioParams(scenario, new LocalPartyProvider { RoleOverride = LightParty.SeatFor(wanted, scenario.Phase.Zone.SeatOrder) }, 0, 0, 1);
        }

        private FakeCharacter Player => fake.BattleCharas.Player;
        public bool Casting => Player.IsCasting;
        public uint Mana => Player.Mana;
        public uint MaxMana => Player.MaxMana;
        public string? StartRefusal => Natives.Zone.StartBlockedReason(out _);
        public float BarSeconds(uint action) => Natives.Data.Action(action)!.CastSeconds;

        public void Start()
        {
            // What a start waits out by itself.
            for (var waited = 0f; waited < 5f && StartRefusal != null; waited += FrameSeconds) Frame();
            string? refusal = null;
            game.EnterAndStart(run, SessionMode.Local, r => refusal = r);
            Frame();
            for (var waited = 0f; waited < 10f && game.ActiveScenario == null && refusal == null; waited += FrameSeconds) Frame();
            Assert.That(refusal, Is.Null);
            Assert.That(game.ActiveScenario, Is.Not.Null, "the run came up");
        }

        public void PlayTo(float seconds)
        {
            while (game.Events.Elapsed < seconds) Frame();
        }

        public void Wipe()
        {
            game.GodMode = false;
            game.World.Party.ActiveMembers().First(m => !ReferenceEquals(m, game.Player)).Die(SimCharacterDeathExtensions.Environment, "walked into the wall");
            game.GodMode = true;
            for (var waited = 0f; waited < 10f && !game.Paused; waited += FrameSeconds) Frame();
            Assert.That(game.Status, Is.EqualTo(SessionStatus.Frozen));
        }

        // As the player's button for it does; a retry ends one run and starts the next in one go.
        public void End(End end)
        {
            var retry = end is CastAtRunEndTests.End.Retry or CastAtRunEndTests.End.RetryAfterWipe;
            if (retry) game.EnterAndStart(run, SessionMode.Local);
            else if (end is CastAtRunEndTests.End.Leave) game.Leave();
            else game.Reset();
            Frame();
            Assert.That(game.ActiveScenario, retry ? Is.Not.Null : Is.Null);
            if (retry) Assert.That(game.Events.Elapsed, Is.LessThan(PressAt), "the next run's clock");
        }

        // As OfflineInnActions does.
        public void StandInTheOfflineInn()
        {
            game.World.SeatParty(new LocalPartyProvider { Solo = true }.Roster(Player.ClassJob));
            module.OutsideSim = true;
        }

        // At the player itself, or on the ground under it.
        public void Press(uint action)
        {
            Vector3? ground = Natives.Data.Action(action)!.TargetArea ? Player.Position : null;
            var target = Natives.Data.Action(action)!.CanTargetHostile ? 0xE0000000 : (ulong)Player.GameObjectId;
            Assert.That(fake.PlayerInput.ExecuteCast(action, target, ground), Is.True, "the client takes the press");
        }

        public bool Refused(uint action) => fake.PlayerInput.AdjustActionStatus?.Invoke(ActionType.Action, action, true, 0) is > 0;

        // A limit break's landing empties the client's gauge, any other shows as its ActionEffect.
        public int Landed(uint action)
        {
            var limitBreak = LimitBreakHandler.IsLimitBreak(action);
            return fake.Timeline.Rows.Count(r => r["actor"] == Player.EntityId.ToString("X8")
                && (limitBreak ? r["kind"].StartsWith("ac") && r["id"] == "0x48" : r["kind"] == "ability" && r["id"] == action.ToString()));
        }

        public void Wait(float seconds)
        {
            for (var until = clock + seconds; clock < until - FrameSeconds / 2;) Frame();
        }

        private void Frame()
        {
            clock += FrameSeconds;
            fake.Frame(FrameSeconds, dt =>
            {
                Natives.Tick(dt);
                game.Tick(dt);
            });
        }

        public void Dispose()
        {
            PerRole.ForceSeats = false;
            module.Dispose();
            game.Dispose();
        }
    }
}
