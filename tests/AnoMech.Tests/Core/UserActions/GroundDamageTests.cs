using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// The numbers a patch of ground shows on whoever stands in it: when they come, on whom, and until when.
public class GroundDamageTests
{
    private const uint SaltedEarth = 3639, Doton = 2270, Slipstream = 25837, Flamethrower = 7418;
    private const ushort SaltedEarthStatus = 749, DotonStatus = 501, SlipstreamStatus = 2706, FlamethrowerStatus = 1205;

    // When each number under the status's name came.
    private static List<float> Watch(RotationRig rig, ushort status)
    {
        var times = new List<float>();
        var seen = 0;
        rig.Watch(() =>
        {
            var shown = rig.Fake.Timeline.Rows.Count(r => r["kind"] == "ac" && r["id"] == "0x605" && r["p"].Split(',')[0] == $"0x{status:X}");
            for (; seen < shown; seen++) times.Add(rig.Time);
        });
        return times;
    }

    [TestCase(JobId.DarkKnight, (byte)70, SaltedEarth, SaltedEarthStatus, 0.76f, 15f)]
    [TestCase(JobId.DarkKnight, (byte)100, SaltedEarth, SaltedEarthStatus, 0.76f, 15f)]
    [TestCase(JobId.Ninja, (byte)70, Doton, DotonStatus, 1.29f, 18f)]
    [TestCase(JobId.Summoner, (byte)90, Slipstream, SlipstreamStatus, 1.02f, 15f)]
    public void APatchHitsAtOnceAndThenEveryThreeSeconds(JobId job, byte level, uint action, ushort status, float first, float lasts)
    {
        using var rig = new RotationRig(job, level);
        var times = Watch(rig, status);
        var landed = 0f;
        rig.Watch(() => landed = landed == 0f && rig.Client.LastActionSequence > 0 && !rig.Casting ? rig.Time : landed);
        var pressed = rig.Time;
        rig.Press(action, after: lasts + 8f);
        var from = action == Slipstream ? pressed + 2.5f : pressed;
        Assert.Multiple(() =>
        {
            Assert.That(times, Has.Count.InRange((int)(lasts / 3f), (int)(lasts / 3f) + 1));
            Assert.That(times[0] - from, Is.EqualTo(first).Within(0.1f));
            Assert.That(times[1] - times[0], Is.InRange(0f, 3.05f));
            Assert.That(times.Skip(2).Zip(times.Skip(1), (a, b) => a - b), Is.All.EqualTo(3f).Within(0.05f));
            Assert.That(times[^1] - from, Is.LessThanOrEqualTo(lasts + first + 0.1f));
        });
    }

    // Salted Earth stays where it was laid; Slipstream's storm where its target stood.
    [Test]
    public void OnlyAnEnemyStandingInItIsHit()
    {
        using var rig = new RotationRig(JobId.DarkKnight, 100);
        var times = Watch(rig, SaltedEarthStatus);
        rig.Press(SaltedEarth, after: 1f);
        var inside = times.Count;
        rig.Dummy.SetPosition(new Vector3(0f, 0f, 40f));
        rig.Wait(20f);
        Assert.Multiple(() =>
        {
            Assert.That(inside, Is.EqualTo(1));
            Assert.That(times, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void AnImmuneEnemyShowsNoNumber()
    {
        using var rig = new RotationRig(JobId.DarkKnight, 100);
        var times = Watch(rig, SaltedEarthStatus);
        rig.Dummy.AddStatus(775);
        rig.Press(SaltedEarth, after: 17f);
        Assert.That(times, Is.Empty);
    }

    // Every second while it burns, no more once another action ended it.
    [Test]
    public void FlamethrowerBurnsEverySecondUntilItEnds()
    {
        using var rig = new RotationRig(JobId.Machinist, 90);
        var times = Watch(rig, FlamethrowerStatus);
        rig.Press(Flamethrower, after: 4f);
        var burning = times.ToList();
        rig.Player.RemoveStatus(FlamethrowerStatus);
        rig.Wait(5f);
        Assert.Multiple(() =>
        {
            Assert.That(burning, Has.Count.EqualTo(4));
            Assert.That(burning.Skip(1).Zip(burning, (a, b) => a - b), Is.All.EqualTo(1f).Within(0.05f));
            Assert.That(times, Has.Count.EqualTo(4));
        });
    }

    // The storm that hasn't begun goes with its summoner.
    [Test]
    public void AStormIsLostIfItsSummonerDiesFirst()
    {
        using var rig = new RotationRig(JobId.Summoner, 90);
        var times = Watch(rig, SlipstreamStatus);
        rig.Press(Slipstream, after: 2.6f);
        rig.Game.Kill(rig.Player, "test");
        rig.Wait(10f);
        Assert.Multiple(() =>
        {
            Assert.That(times, Is.Empty);
            Assert.That(rig.Has(SlipstreamStatus), Is.False);
        });
    }

    // Laid and lost before its first number, it never shows one.
    [Test]
    public void APatchThatEndsBeforeItsFirstNumberShowsNone()
    {
        using var rig = new RotationRig(JobId.DarkKnight, 100);
        var times = Watch(rig, SaltedEarthStatus);
        rig.Press(SaltedEarth, after: 0.3f);
        rig.Player.RemoveStatus(SaltedEarthStatus);
        rig.Wait(10f);
        Assert.That(times, Is.Empty);
    }
}
