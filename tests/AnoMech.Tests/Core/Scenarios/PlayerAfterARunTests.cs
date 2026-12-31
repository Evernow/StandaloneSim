using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;

namespace AnoMech.Tests;

// Whatever a fight does to its player goes with the run, however it ends. Each fight is stopped the moment it
// first holds them each new way it has (bound, stunned, carried off, faded, their input taken), and played to
// its end once; after each, they are on screen and their buttons and feet are their own again.
public class PlayerAfterARunTests
{
    private const uint Medica = 124;
    private const float Settles = 3f, LongestFight = 900f;

    [TestCaseSource(nameof(Scenarios))]
    public void ThePlayerIsWholeAgain(Type scenario, PartyRole seat, bool leaves)
    {
        using var services = new PluginServicesState();
        using var stay = new SoloStay(scenario, seat);
        using var module = new UserActions(stay.Fake.PlayerInput);
        Natives.UserActions = module;
        module.Enable();
        var tried = new HashSet<string>();
        var problems = new List<string>();
        for (var over = false; !over;)
        {
            DebugBotControl.Enabled = true;
            stay.Start(scenario, 1);
            var fresh = new List<string>();
            var before = -1f;
            // A run's clock stands still once it is over.
            while (fresh.Count == 0 && stay.Game.Events.Elapsed is var now && now > before && now < LongestFight)
            {
                before = now;
                stay.PlayTo(now + ScenarioRun.FrameSeconds / 2);
                fresh.AddRange(Holds(stay).Where(tried.Add));
            }
            over = fresh.Count == 0;
            var at = $"{(leaves ? "left" : "stopped")} at {stay.Game.Events.Elapsed:F1} s, {(over ? "at its end" : string.Join(" and ", fresh))}";
            if (leaves) stay.Leave();
            else stay.Reset();
            // The strat walks them only while it runs.
            DebugBotControl.Enabled = false;
            for (var waited = 0f; waited < Settles; waited += ScenarioRun.FrameSeconds) stay.Frame();
            problems.AddRange(Holds(stay).Select(h => $"{at}: still {h}"));
            // Out of the zone the real server answers their buttons.
            if (!leaves && !Casts(stay)) problems.Add($"{at}: a spell doesn't come out");
        }
        TestContext.Out.WriteLine($"stopped while {(tried.Count == 0 ? "nothing held the player" : string.Join("; ", tried))}");
        Assert.That(problems, Is.Empty);
    }

    // All that keeps the player off the screen or from acting, as their client has it.
    private static IEnumerable<string> Holds(SoloStay stay)
    {
        var fake = stay.Fake;
        var player = fake.BattleCharas.Player;
        if (player is not { HasDrawObject: true, IsDrawObjectVisible: true, Opacity: 1f }) yield return "off the screen";
        foreach (var status in player.StatusSlots.Where(s => s.StatusId != 0))
            if (Natives.Data.Status(status.StatusId) is { } row && (row.LockActions || row.LockControl || row.LockMovement)) yield return $"under {row.Name} ({row.Id})";
        if (fake.PlayerConditions.StatusAffliction) yield return "held by a status";
        if (fake.PlayerConditions.ControlAffliction) yield return "out of control";
        if (fake.PlayerConditions.WalkAffliction) yield return "walked";
        if (fake.PlayerInput.MovementHeld) yield return "held in place";
        if (fake.PlayerInput.InputHeld) yield return "with their input taken";
        if (player.Loop != (1, 0)) yield return $"posed ({player.Loop.Mode})";
        if (stay.Game.Player is { Dead: true }) yield return "dead";
    }

    private static bool Casts(SoloStay stay)
    {
        var landed = 0;
        void Count(uint caster, ActionEffectData e) => landed += caster == stay.Fake.BattleCharas.Player.EntityId && e.ActionId == Medica ? 1 : 0;
        stay.Fake.BattleCharas.EffectSent += Count;
        var taken = stay.Fake.PlayerInput.ExecuteCast(Medica, (ulong)stay.Fake.BattleCharas.Player.GameObjectId);
        for (var waited = 0f; waited < Natives.Data.Action(Medica)!.CastSeconds + 1f; waited += ScenarioRun.FrameSeconds) stay.Frame();
        stay.Fake.BattleCharas.EffectSent -= Count;
        return taken && landed == 1;
    }

    private static IEnumerable<TestCaseData> Scenarios()
        => from s in ScenarioCatalog.Create().Scenarios
           from seat in new[] { PartyRole.MainTank, PartyRole.CasterDps }.Select(r => LightParty.SeatFor(r, s.Phase.Zone.SeatOrder)).Distinct()
           from leaves in new[] { false, true }
           select new TestCaseData(s.GetType(), seat, leaves).SetArgDisplayNames(s.FullName(), seat.ToString(), leaves ? "leaves" : "stops");
}
