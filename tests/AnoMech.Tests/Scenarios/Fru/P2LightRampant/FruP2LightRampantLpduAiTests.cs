using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P2LightRampant;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

// LPDU: when the two hammer baiters are a support and a DPS, the support baits from the north;
// when both are on one side, the western one does. Both walk their puddles clockwise, so each ends
// on the far side and joins that side's Powerful Light stack.
public class FruP2LightRampantLpduAiTests
{
    private const float FirstPuddleSnapshot = 15.55f;
    private const float JustBeforePowerfulLight = 24.95f;
    private const float InTheStack = 3f;
    private const float OffCentre = 4f;
    private static readonly Vector2 NorthEastStack = new(4.58f, -18.24f);

    private static readonly int Lpdu = new FruP2LightRampantScenario().AiStrats
        .Select((ai, index) => (ai, index))
        .Single(s => s.ai.Name == "LPDU")
        .index;

    [TestCase(RegenHealer, PhysRangedDps)]
    [TestCase(OffTank, MeleeDpsB)]
    [TestCase(MainTank, OffTank)]
    [TestCase(CasterDps, MeleeDpsA)]
    public void NorthStarterBaitsFromTheNorthAndStacksSouthWest(PartyRole northStarter, PartyRole southStarter)
    {
        var at = new Dictionary<(PartyRole, float), Vector2>();
        var run = ScenarioRun.Execute(typeof(FruP2LightRampantScenario), Lpdu, 1, new ScenarioRunOptions
        {
            PlayerRole = ShieldHealer,
            Overrides = o =>
            {
                var overrides = (FruP2LightRampantStateOverrides)o;
                foreach (var role in PerRole.All)
                    overrides.Duty[role] = role == northStarter || role == southStarter ? LightRampantDuty.Bait : LightRampantDuty.Tether;
            },
            Probe = p =>
            {
                foreach (var time in new[] { FirstPuddleSnapshot, JustBeforePowerfulLight })
                    if (p.Crossed(time))
                        foreach (var role in new[] { northStarter, southStarter })
                            at[(role, time)] = Flat(p.Member(role)!.Position);
            },
        });
        Assert.That(run.Passed, Is.True, run.ToString);
        Assert.Multiple(() =>
        {
            Assert.That(at[(northStarter, FirstPuddleSnapshot)].Y, Is.LessThan(-OffCentre), $"{northStarter} drops its first puddle north");
            Assert.That(at[(southStarter, FirstPuddleSnapshot)].Y, Is.GreaterThan(OffCentre), $"{southStarter} drops its first puddle south");
            Assert.That(Vector2.Distance(at[(northStarter, JustBeforePowerfulLight)], -NorthEastStack), Is.LessThan(InTheStack),
                $"{northStarter} stacks south-west");
            Assert.That(Vector2.Distance(at[(southStarter, JustBeforePowerfulLight)], NorthEastStack), Is.LessThan(InTheStack),
                $"{southStarter} stacks north-east");
        });
    }

    private static Vector2 Flat(Vector3 v) => new(v.X, v.Z);
}
