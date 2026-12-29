using System.Numerics;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Ping;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests.PingSimulation;

// The player's own buttons with a simulated ping: the answer to each comes a while after the press, in
// the order of the presses, and by where they stood as they pressed. What the client does itself waits
// for nothing.
public class PingPressTests
{
    private const uint Rampart = 7531, Reprisal = 7535, HeavySwing = 31, Maim = 37, FireIII = 152;
    private const ushort RampartStatus = 1191;
    private const float Frame = 1f / 60f;

    private static RotationRig Rig(JobId job, int? ping)
    {
        var rig = new RotationRig(job, 100);
        rig.Player.SimulatePing(ping is { } ms ? PingTiming.Of(ms) : null);
        rig.Wait(0.5f);
        return rig;
    }

    // What came back for each press: when, for which action, and the client's number of the press.
    private static List<(uint Action, float At, ushort Sequence)> Answers(RotationRig rig)
    {
        var seen = new List<(uint, float, ushort)>();
        ((FakeBattleChara)rig.Fake.BattleCharas.LocalPlayer).EffectReceived += e => seen.Add((e.ActionId, rig.Time, e.SourceSequence));
        return seen;
    }

    private static ulong Self(RotationRig rig) => (ulong)rig.Player.GameObjectId;

    [TestCase(null, 0f)]
    [TestCase(0, 0.058f)]
    [TestCase(76, 0.183f)]
    [TestCase(203, 0.393f)]
    [TestCase(400, 0.718f)]
    public void AnAnswerComesThatLongAfterThePress(int? ping, float after)
    {
        using var rig = Rig(JobId.Warrior, ping);
        var answers = Answers(rig);
        var pressed = rig.Time;
        rig.Press(Rampart, Self(rig), after: 1f);
        Assert.That(answers.Single(a => a.Action == Rampart).At - pressed, Is.EqualTo(after).Within(1.5f * Frame));
        Assert.That(rig.Has(RampartStatus));
    }

    [Test]
    public void TheRecastStartsAtThePress()
    {
        using var rig = Rig(JobId.Warrior, 300);
        rig.Press(Rampart, Self(rig), after: 0.1f);
        Assert.That(rig.Recast(Rampart).Total, Is.GreaterThan(0f));
        Assert.That(rig.Has(RampartStatus), Is.False);
    }

    // Pressed closer together than an answer takes: each comes with its own press's number, in order,
    // and a combo goes on.
    [Test]
    public void AnswersKeepTheOrderAndTheNumberOfTheirPresses()
    {
        using var rig = Rig(JobId.Warrior, 400);
        var answers = Answers(rig);
        rig.Press(HeavySwing, after: 0.3f);
        var first = rig.Client.LastActionSequence;
        rig.Press(Rampart, Self(rig), after: 0.3f);
        rig.Press(Reprisal, after: 1.9f);
        rig.Press(Maim, after: 1f);
        var ours = answers.Where(a => a.Action is HeavySwing or Rampart or Reprisal or Maim).ToList();
        Assert.That(ours.Select(a => (a.Action, a.Sequence)), Is.EqualTo(new[]
        {
            (HeavySwing, first), (Rampart, (ushort)(first + 1)), (Reprisal, (ushort)(first + 2)), (Maim, (ushort)(first + 3)),
        }));
        Assert.That(rig.Client.ComboAction, Is.EqualTo(Maim));
    }

    [Test]
    public void ACastIsAnsweredLaterThanItSettles()
    {
        float Lands(int? ping)
        {
            using var rig = Rig(JobId.BlackMage, ping);
            var answers = Answers(rig);
            var pressed = rig.Time;
            rig.Press(FireIII, after: 5f);
            return answers.Single(a => a.Action == FireIII).At - pressed;
        }

        Assert.That(Lands(203) - Lands(null), Is.EqualTo(0.363f).Within(2f * Frame));
    }

    // Dead before the answer: the server had refused it.
    [Test]
    public void ThePressOfSomeoneWhoDiesFirstComesToNothing()
    {
        using var rig = Rig(JobId.Warrior, 400);
        var answers = Answers(rig);
        rig.Press(Rampart, Self(rig), after: 0.1f);
        rig.Player.Die(0);
        rig.Wait(2f);
        Assert.That(answers.Select(a => a.Action), Does.Not.Contain(Rampart));
        Assert.That(rig.Has(RampartStatus), Is.False);
    }

    [Test]
    public void NothingHeldBackOutlivesTheRun()
    {
        using var rig = Rig(JobId.Warrior, 400);
        var answers = Answers(rig);
        rig.Press(Rampart, Self(rig), after: 0.1f);
        rig.Module.OnScenarioEnd();
        rig.Module.OnScenarioStart();
        rig.Wait(2f);
        Assert.That(answers.Select(a => a.Action), Does.Not.Contain(Rampart));
    }

    [Test]
    public void ABuffClickedOffGoesWithTheAnswer()
    {
        using var rig = Rig(JobId.Warrior, 203);
        rig.Press(Rampart, Self(rig), after: 2f);
        Assume.That(rig.Has(RampartStatus));
        rig.StatusOff(RampartStatus);
        var early = rig.Has(RampartStatus);
        rig.Wait(0.5f);
        Assert.That((early, rig.Has(RampartStatus)), Is.EqualTo((true, false)));
    }
}
