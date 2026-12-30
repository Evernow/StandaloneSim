using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

// The param of a status that lifts its holder is how far, in hundredths of a yalm: without it the client leaves them on the floor.
public class HangingInTheAirTests
{
    // Status sheet, ParamEffect.
    private const byte HeightOffTheGround = 12;

    private static IEnumerable<TestCaseData> Scenarios()
        => ScenarioCatalog.Create().Scenarios.Where(s => s.AiStrats.Count > 0).Select(s => new TestCaseData(s.GetType()).SetName($"WhoeverIsLiftedHangsAboveTheGround({s.FullName()})"));

    private static IEnumerable<StatusSlot> Lifts(FakeCharacter who) => who.StatusSlots.Where(s => s.StatusId != 0 && Natives.Data.Status(s.StatusId)?.ParamEffect == HeightOffTheGround);

    [TestCaseSource(nameof(Scenarios))]
    public void WhoeverIsLiftedHangsAboveTheGround(Type scenario)
    {
        var onTheFloor = new HashSet<string>();
        var run = ScenarioRun.Execute(scenario, 0, 1, new ScenarioRunOptions
        {
            WriteArtifactsOnFailure = false,
            Probe = p =>
            {
                var actors = (FakeBattleCharas)Natives.BattleCharas;
                foreach (var who in actors.LiveNpcs.Concat(p.World.Party.ActiveMembers().Select(m => actors.Find(m.EntityId)).OfType<FakeCharacter>()))
                    foreach (var lift in Lifts(who).Where(s => s.Param == 0)) onTheFloor.Add($"{who.Name}: {Natives.Data.Status(lift.StatusId)!.Name} ({lift.StatusId}) at {p.Time:F1} s");
            },
        });
        Assert.Multiple(() =>
        {
            Assert.That(run.Failure, Is.Null);
            Assert.That(onTheFloor, Is.Empty);
        });
    }

    // Bound of Faith's two and Fall of Faith's four, on the host's screen and on the guest's.
    [Test]
    public void EveryoneFetteredHangsTwoYalmsUpOnEveryScreen()
    {
        var lifted = new Dictionary<bool, HashSet<(uint, int Height)>> { [true] = [], [false] = [] };
        var run = MultiplayerRun.Play(typeof(FruP1FatebreakerScenario), 0, 1, new(MainTank), [new(RegenHealer)], immortal: true, beforeFrame: client =>
        {
            foreach (var member in client.Game.World.Party.ActiveMembers())
                if (client.Fake.BattleCharas.Find(member.EntityId) is { } who)
                    foreach (var lift in Lifts(who)) lifted[client.IsHost].Add((lift.StatusId, lift.Param));
        });
        Assert.Multiple(() =>
        {
            Assert.That(run.Failure, Is.Null);
            foreach (var client in new[] { true, false }) Assert.That(lifted[client], Is.EqualTo(new[] { (2304u, 200) }), client ? "host" : "guest");
        });
    }
}
