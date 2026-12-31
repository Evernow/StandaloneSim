using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;
using AnoMech.Scenarios.Fru.P4DarklitDragonsong;

namespace AnoMech.Tests;

// The replay window tells a person where they should have been. Somebody who does exactly that walks
// the way the strat's own bot does in the same pull, and lives.
public class StratPathTests
{
    private const float Tolerance = 0.75f;
    // The local player's client slides them the moment a knockback goes out, a bot when it lands. Each then runs
    // back from where it came down.
    private const float LastsLongerThanAKnockback = 2.2f;
    // In yalms a second. A throw far across the stage makes a yalm of a step's difference before it.
    private const float Thrown = 14f, ToleranceOnceThrown = 1.25f;

    // Two seats of each strat; the explicit rest are for whoever changes a strat's movement.
    private static IEnumerable<TestCaseData> Pulls()
    {
        // One added later goes last: a scenario's place decides which seats it's checked with.
        var fights = ScenarioCatalog.Create().Scenarios.Where(s => s.GetType().GetMethod(nameof(IScenario.Review)) is not null)
            .OrderBy(s => s is FruP1FatebreakerScenario).ThenBy(s => s.Phase.Zone is not FruZone).ToList();
        foreach (var scenario in fights)
            for (var strat = 0; strat < scenario.AiStrats.Count; strat++)
                foreach (var role in PerRole.All)
                {
                    var pull = new TestCaseData(scenario.GetType(), strat, role, 10 + (int)role)
                        .SetArgDisplayNames(scenario.Name, scenario.AiStrats[strat].Name, role.ToString());
                    yield return (int)role % 4 == (fights.IndexOf(scenario) + strat) % 4 ? pull : pull.Explicit();
                }
    }

    [TestCaseSource(nameof(Pulls))]
    public void DoingWhatTheWindowSaysIsWhatTheBotDoesAndLives(Type scenario, int strat, PartyRole role, int seed)
    {
        var bot = new List<Vector3>();
        var signs = new List<Sign?>();
        var limitBreaks = new Queue<(int Frame, ulong Target, Vector3? At)>();
        void Pressed(SimPlayer player, uint action, ulong target, Vector3? at)
        {
            if (LimitBreakHandler.IsLimitBreak(action)) limitBreaks.Enqueue((bot.Count, target, at));
        }
        SimPlayer.DebugBotPressed += Pressed;
        try
        {
            var driven = ScenarioRun.Execute(scenario, strat, seed, new ScenarioRunOptions
            {
                PlayerRole = role, WriteArtifactsOnFailure = false,
                Probe = p =>
                {
                    bot.Add(p.Member(role)!.Position);
                    signs.Add(p.World.Party.SignOn(p.Member(role)!));
                },
            });
            Assert.That(driven.Passed, driven.ToString);
        }
        finally
        {
            SimPlayer.DebugBotPressed -= Pressed;
        }

        var off = new List<string>();
        var offSince = -1f;
        var wasThrown = false;
        (Vector3 At, float Time)? before = null;
        var frame = 0;
        var press = Astray.PressesWithTheStrat(role);
        var person = ScenarioRun.Execute(scenario, strat, seed, new ScenarioRunOptions
        {
            PlayerRole = role, WriteArtifactsOnFailure = false, Takeovers = [new Takeover(0f, null)],
            Probe = p =>
            {
                var i = frame++;
                press(p);
                if (limitBreaks.TryPeek(out var next) && i >= next.Frame)
                {
                    limitBreaks.Dequeue();
                    Assert.That(Natives.PlayerInput.PressLimitBreakThree(next.Target, next.At), "the limit break the strat presses");
                }
                if (i >= bot.Count || p.Member(role) is not { StratPath: { } path } me) return;
                if (signs[i] is { } sign && p.World.Party.SignOn(me) != sign) p.World.Party.Mark(sign, me);
                Astray.HoldsAKey(me, Vector3.Distance(me.Position, path.Position) > 0.01f);
                me.SetPosition(path.Position);
                me.SetRotation(path.Rotation);
                // Over the ground: the path has no height, and a throw takes the bot up.
                var apart = Vector2.Distance(new(path.Position.X, path.Position.Z), new(bot[i].X, bot[i].Z));
                wasThrown = apart > Tolerance / 2f && (wasThrown || before is { } last && Vector3.Distance(last.At, path.Position) > Thrown * (p.Time - last.Time));
                before = (path.Position, p.Time);
                if (apart <= (wasThrown ? ToleranceOnceThrown : Tolerance) || StratChoosesByWhoIsAPerson(scenario, role, p.Time)) offSince = -1f;
                else if (offSince < 0f) offSince = p.Time;
                else if (p.Time - offSince > LastsLongerThanAKnockback)
                {
                    off.Add($"from {offSince:F1}s, {apart:F1}y from the bot at {p.Time:F1}s: ({path.Position.X:F1},{path.Position.Z:F1}) and not ({bot[i].X:F1},{bot[i].Z:F1})");
                    offSince = float.MaxValue;
                }
            },
        });
        Assert.That(person.Deaths, Is.Empty, person.ToString);
        Assert.That(off, Is.Empty, () => string.Join("; ", off));
    }

    // JP blocks the first wing: whoever didn't is thrown, and the window still has them where they set Return.
    [Test]
    public void ThePathStaysPutThroughAPushOnlyThePersonTook()
    {
        const PartyRole tank = PartyRole.MainTank;
        Vector3 set = default, path = default, person = default;
        ScenarioRun.Execute(typeof(FruP4CrystallizeTimeScenario), strat: 1, seed: 1, new ScenarioRunOptions
        {
            PlayerRole = tank, WriteArtifactsOnFailure = false, StopAt = 57f, Takeovers = [new Takeover(49f, null)],
            Overrides = o => ((FruP4CrystallizeTimeStateOverrides)o).Corner = CrystallizeCorner.NW,
            Probe = p =>
            {
                if (p.Member(tank) is not { StratPath: { } strat } me) return;
                if (p.Crossed(53.6f)) set = strat.Position;
                if (p.Crossed(56.5f)) (path, person) = (strat.Position, me.Position);
            },
        });
        Assert.Multiple(() =>
        {
            Assert.That(Vector3.Distance(person, set), Is.GreaterThan(15f));
            Assert.That(Vector3.Distance(path, set), Is.LessThan(0.1f));
        });
    }

    // Somber Dance goes to a bot tank while there is one.
    private static bool StratChoosesByWhoIsAPerson(Type scenario, PartyRole role, float time)
        => scenario == typeof(FruP4DarklitDragonsongScenario) && role.IsTank() && time > 40f;
}
