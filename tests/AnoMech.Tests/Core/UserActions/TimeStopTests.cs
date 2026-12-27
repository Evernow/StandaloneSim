using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// Temporal Stasis: while time stands still so do the player's recasts and the timers of the job gauge, as the
// client shows them, and both go on from there afterwards.
public class TimeStopTests
{
    private const ushort TemporalDisplacement = 1119;
    private const uint Rampart = 7531, SecondWind = 7541, Swiftcast = 7561;
    private const byte Level = 80;

    private static readonly (JobId Job, uint RoleAction)[] Jobs =
    [
        (JobId.Paladin, Rampart), (JobId.Warrior, Rampart), (JobId.DarkKnight, Rampart), (JobId.Gunbreaker, Rampart),
        (JobId.WhiteMage, Swiftcast), (JobId.Scholar, Swiftcast), (JobId.Astrologian, Swiftcast), (JobId.Sage, Swiftcast),
        (JobId.Monk, SecondWind), (JobId.Dragoon, SecondWind), (JobId.Ninja, SecondWind), (JobId.Samurai, SecondWind),
        (JobId.Reaper, SecondWind), (JobId.Viper, SecondWind), (JobId.Bard, SecondWind), (JobId.Machinist, SecondWind),
        (JobId.Dancer, SecondWind), (JobId.BlackMage, Swiftcast), (JobId.Summoner, Swiftcast), (JobId.RedMage, Swiftcast),
        (JobId.Pictomancer, Swiftcast),
    ];

    private static IEnumerable<TestCaseData> EveryJob()
    {
        foreach (var (job, action) in Jobs) yield return new TestCaseData(job, action);
    }

    private static void Stop(RotationRig rig, float seconds) => rig.Player.AddStatus(TemporalDisplacement, seconds).HoldingOtherTimers();

    [TestCaseSource(nameof(EveryJob))]
    public void ARecastStandsStillWithTime(JobId job, uint action)
    {
        using var rig = new RotationRig(job, Level);
        rig.Press(action, target: (ulong)rig.Player.GameObjectId, after: 2f);
        var before = rig.Recast(action).Elapsed;
        Stop(rig, 9f);
        rig.Wait(8.5f);
        var during = rig.Recast(action).Elapsed;
        rig.Wait(3.5f);
        Assert.Multiple(() =>
        {
            Assert.That(before, Is.EqualTo(2f).Within(0.1f));
            Assert.That(during, Is.EqualTo(before).Within(0.1f));
            Assert.That(rig.Recast(action).Elapsed, Is.EqualTo(before + 3f).Within(0.15f));
        });
    }

    private const uint EdgeOfShadow = 16470, MagesBallad = 114, SummonSeraph = 16545, Druochole = 24296, SummonBahamut = 7427;

    [TestCase(JobId.DarkKnight, EdgeOfShadow)]
    [TestCase(JobId.Bard, MagesBallad)]
    [TestCase(JobId.Scholar, SummonSeraph)]
    [TestCase(JobId.Sage, Druochole)]
    [TestCase(JobId.Summoner, SummonBahamut)]
    public void TheGaugesTimersStandStillWithTime(JobId job, uint action)
    {
        using var rig = new RotationRig(job, Level);
        rig.Press(action, target: job is JobId.Sage ? (ulong)rig.Player.GameObjectId : null, after: 2f);
        var running = !Same(Shown(rig), After(rig, 0.5f));
        Stop(rig, 9f);
        rig.Frame();
        var before = Shown(rig);
        var during = After(rig, 8f);
        rig.Wait(2f);
        Assert.Multiple(() =>
        {
            Assert.That(running, Is.True, "a timer runs to begin with");
            Assert.That(during, Is.EqualTo(before));
            Assert.That(Shown(rig), Is.Not.EqualTo(before), "and runs again afterwards");
        });
    }

    private static bool Same(byte[] a, byte[] b) => a.AsSpan().SequenceEqual(b);

    private static byte[] After(RotationRig rig, float seconds)
    {
        rig.Wait(seconds);
        return Shown(rig);
    }

    private static byte[] Shown(RotationRig rig)
    {
        var gauge = rig.Gauge;
        return MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref gauge, 1)).ToArray();
    }

    // The combo's time is the client's and MP comes on the server's tick: neither waits.
    [Test]
    public void ManaComesBackWhileTimeStandsStill()
    {
        using var rig = new RotationRig(JobId.WhiteMage, Level);
        HealerView.SetMana(rig, 5000);
        Stop(rig, 9f);
        rig.Wait(8f);
        Assert.That(rig.Mana, Is.GreaterThan(5000u));
    }
}
