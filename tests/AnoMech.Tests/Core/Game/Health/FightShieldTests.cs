using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// Every shield is worth what the fight says it is there, on each role.
public class FightShieldTests
{
    public enum Worth { Flat, Heal }

    private sealed record Barrier(JobId Job, string Name, ushort Status, Worth Worth, bool Party, params uint[] Presses);

    private static readonly Barrier[] Barriers =
    [
        new(JobId.WhiteMage, "Divine Benison", 1218, Worth.Flat, false, 7432),
        new(JobId.WhiteMage, "Divine Caress", 3903, Worth.Flat, true, 16536, 37011),
        new(JobId.Scholar, "Adloquium", 297, Worth.Heal, false, 185),
        new(JobId.Scholar, "Succor", 297, Worth.Heal, true, 186),
        new(JobId.Astrologian, "the Spire", 3892, Worth.Flat, false, 37025),
        new(JobId.Astrologian, "Celestial Intersection", 1889, Worth.Heal, false, 16556),
        new(JobId.Astrologian, "Neutral Sect", 1921, Worth.Heal, true, 16559, 3601),
        new(JobId.Sage, "Eukrasian Diagnosis", 2607, Worth.Heal, false, 24290, 24291),
        new(JobId.Sage, "Eukrasian Prognosis", 2609, Worth.Heal, true, 24290, 24292),
        new(JobId.Sage, "Holos", 3365, Worth.Heal, true, 24310),
        new(JobId.Sage, "Haima", 2612, Worth.Flat, false, 24305),
        new(JobId.Sage, "Panhaima", 2613, Worth.Flat, true, 24311),
        new(JobId.Paladin, "Divine Veil", 1362, Worth.Flat, true, 3540),
        new(JobId.Warrior, "Shake It Off", 1457, Worth.Flat, true, 7388),
        new(JobId.DarkKnight, "The Blackest Night", 1178, Worth.Flat, false, 7393),
        new(JobId.Pictomancer, "Tempera Grassa", 3687, Worth.Flat, true, 34685, 34686),
    ];

    private static IEnumerable<(IScenario Scenario, int Level)> Fights()
        => MitPlanTests.Scenarios().DistinctBy(s => s.Phase.Zone.Numbers).Select(s => (s, CommonStarts.LevelOf(s)));

    private static uint[] At(Barrier its, int level) => its.Presses.Select(p => MitButton.AtLevel(p, level)).ToArray();

    private static IEnumerable<TestCaseData> EveryShield()
    {
        using var state = new PluginServicesState();
        FakeGame.Install();
        foreach (var (scenario, level) in Fights())
            foreach (var its in Barriers.Where(b => At(b, level).All(p => p != 0 && Natives.Data.Action(p)?.ClassJobLevel <= level)))
                yield return new TestCaseData(scenario.GetType(), level, its.Name).SetArgDisplayNames(scenario.GetType().Name, its.Name);
    }

    [TestCaseSource(nameof(EveryShield))]
    public void AShieldHoldsWhatTheFightSays(Type type, int level, string name)
    {
        var its = Barriers.Single(b => b.Name == name);
        var numbers = Fights().Single(f => f.Scenario.GetType() == type).Scenario.Phase.Zone.Numbers!;
        var presses = At(its, level);
        Assert.That(numbers.ShieldOf(presses[^1], its.Status), Is.Not.Null, $"{name} has no number in this fight");
        foreach (var (job, held) in Given(numbers, level, its, presses))
        {
            var ratio = held / (numbers.ShieldOf(presses[^1], its.Status)!.Value.Of(job) * numbers.MaxHp[job]);
            // A heal varies a little, one that crits is worth more, and some leave a second shield then.
            var right = its.Worth == Worth.Flat ? ratio is > 0.99f and < 1.01f : new[] { 1f, numbers.CritHeal, 2 * numbers.CritHeal }.Any(t => ratio > t * 0.96f && ratio < t * 1.05f);
            Assert.That(right, $"on a {job}: {held:F0}, {ratio:F2} times what the fight says");
        }
    }

    // A duty where shields are worth half.
    [Test]
    public void AFightCanMakeShieldsWeaker([Values("Divine Benison", "Panhaima", "Divine Veil", "Shake It Off", "The Blackest Night")] string name)
    {
        var (scenario, level) = Fights().First(f => f.Level == 100);
        var its = Barriers.Single(b => b.Name == name);
        var whole = scenario.Phase.Zone.Numbers!;
        var half = whole with { Shields = whole.Shields.ToDictionary(s => s.Key, s => new ShieldShare(s.Value.Tanks / 2, s.Value.Healers / 2, s.Value.Physical / 2, s.Value.Casters / 2)) };
        var (before, after) = (Given(whole, level, its, At(its, level)), Given(half, level, its, At(its, level)));
        foreach (var (job, held) in after) Assert.That(held, Is.EqualTo(before[job] / 2).Within(2).Percent, $"{job}");
    }

    private static Dictionary<JobId, float> Given(FightNumbers numbers, int level, Barrier its, uint[] presses)
    {
        var got = new Dictionary<JobId, float>();
        foreach (var role in its.Party ? [PartyRole.MainTank] : new[] { PartyRole.MainTank, PartyRole.ShieldHealer, PartyRole.MeleeDpsB, PartyRole.CasterDps })
        {
            using var rig = new RotationRig(its.Job, (byte)level, party: true);
            (rig.Game.World.Numbers, rig.Game.World.FightLevel) = (numbers, level);
            rig.Game.World.Party.StartHealth(numbers);
            JobActions.HoldFor(presses);
            var members = rig.Game.World.Party.FilledSlots().Where(s => s.member != rig.Player).Select(s => (s.role, s.member)).ToList();
            var target = its.Party ? (SimCharacter)rig.Player : members.Where(m => m.role == role).Select(m => (SimCharacter)m.member).DefaultIfEmpty(rig.Player).First();
            foreach (var press in presses) rig.Press(press, (ulong)target.GameObjectId, after: 2f);
            foreach (var who in its.Party ? rig.Game.World.Party.ActiveMembers() : [target]) got[(JobId)((ISimPartyMember)who).ClassJob] = who.Vitals!.Shield;
        }
        return got;
    }
}
