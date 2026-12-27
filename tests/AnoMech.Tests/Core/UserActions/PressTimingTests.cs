using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// When things happen after a press: how fast the job acts, when a cast lands or is cut, when a buff runs
// out and what its gauge timer reads, the same at every frame rate.
public class PressTimingTests
{
    private const uint FireIII = 152, FireIV = 3577;

    // The percent of the usual recast the client is told, from traits alone and with the job's speed effect.
    [TestCase(JobId.Monk, (byte)70, 85)]
    [TestCase(JobId.Monk, (byte)80, 80)]
    [TestCase(JobId.Monk, (byte)90, 80)]
    [TestCase(JobId.Monk, (byte)100, 80)]
    [TestCase(JobId.Ninja, (byte)70, 85)]
    [TestCase(JobId.Ninja, (byte)100, 85)]
    [TestCase(JobId.Samurai, (byte)70, 100)]
    [TestCase(JobId.Warrior, (byte)100, 100)]
    public void AJobActsAtItsTraitsSpeed(JobId job, byte level, int percent)
    {
        using var rig = new RotationRig(job, level);
        rig.Frame();
        Assert.That(rig.Client.Haste, Is.EqualTo(percent));
    }

    [TestCase(JobId.Samurai, (byte)70, (ushort)1299, 90)]
    [TestCase(JobId.Samurai, (byte)80, (ushort)1299, 87)]
    [TestCase(JobId.Samurai, (byte)100, (ushort)1299, 87)]
    [TestCase(JobId.Viper, (byte)70, (ushort)3669, 85)]
    [TestCase(JobId.Viper, (byte)100, (ushort)3669, 85)]
    [TestCase(JobId.WhiteMage, (byte)70, (ushort)157, 80)]
    [TestCase(JobId.WhiteMage, (byte)100, (ushort)157, 80)]
    public void ASpeedBuffHurriesThePlayerWhileItLasts(JobId job, byte level, ushort buff, int percent)
    {
        using var rig = new RotationRig(job, level);
        rig.Player.AddStatus(buff, 10f);
        rig.Frame();
        rig.Frame();
        var during = rig.Client.Haste;
        rig.Wait(10.5f);
        Assert.Multiple(() =>
        {
            Assert.That(during, Is.EqualTo(percent));
            Assert.That(rig.Client.Haste, Is.EqualTo(100));
        });
    }

    [Test]
    public void ArmysPaeonHurriesTheBardWithEachRepertoire()
    {
        using var rig = new RotationRig(JobId.Bard, 100);
        rig.Game.World.Party.SetInCombat(true);
        rig.Press(116, after: 0.5f);
        var speeds = new List<int>();
        for (var i = 0; i < 4000 && speeds.Count < 5; i++)
        {
            if (speeds.Count == 0 || speeds[^1] != rig.Client.Haste) speeds.Add(rig.Client.Haste);
            rig.Frame();
        }
        Assert.That(speeds, Is.EqualTo(new[] { 100, 96, 92, 88, 84 }));
    }

    // Leaving the simulation gives the client back the speed it had.
    [Test]
    public void TheSpeedIsHandedBackWithTheSession()
    {
        using var rig = new RotationRig(JobId.Monk, 100);
        rig.Frame();
        rig.Module.OnSessionEnd();
        Assert.That(rig.Client.Haste, Is.EqualTo(100));
    }

    // However long a cut cast still counts, one that runs on lands at the same moment.
    [TestCase(0.5f)]
    [TestCase(2.5f)]
    [TestCase(5f)]
    public void TheSlidecastSettingDoesNotMakeACastLandSooner(float window)
    {
        using var rig = new RotationRig(JobId.BlackMage, 100);
        Plugin.Config.CastInterruptThreshold = window;
        var landed = 0f;
        rig.Watch(() => landed = landed == 0f && rig.Gauge.BlackMage.ElementStance == 3 ? rig.Time : landed);
        var start = rig.Time;
        rig.Press(FireIII, after: 4f);
        Assert.That(landed - start, Is.EqualTo(Natives.Data.Action(FireIII)!.CastSeconds - 0.5f).Within(0.1f));
    }

    // The end of a run is a second with nothing left to come; the player's own hits don't put it off.
    [TestCase((byte)70)]
    [TestCase((byte)80)]
    [TestCase((byte)90)]
    [TestCase((byte)100)]
    public void KeepingUpTheAttackDoesNotPutOffTheEndOfTheRun(byte level)
    {
        const uint demolish = 66;
        using var rig = new RotationRig(JobId.Monk, level);
        float quiet = 0f, longest = 0f;
        rig.Watch(() => longest = MathF.Max(longest, quiet = rig.Game.Events.IsEmpty ? quiet + 1f / 60f : 0f));
        for (var i = 0; i < 4; i++)
        {
            longest = quiet = 0f;
            rig.Press(demolish, after: 2f);
            Assert.That(longest, Is.GreaterThan(1f), $"press {i + 1}");
        }
    }

    // The server settles a cast half a second before its bar ends: the element is there for the next press.
    [Test]
    public void ACastLandsHalfASecondBeforeItsBarEnds()
    {
        using var rig = new RotationRig(JobId.BlackMage, 90);
        var cast = Natives.Data.Action(FireIII)!.CastSeconds;
        var start = rig.Time;
        float? landed = null, ended = null;
        rig.Watch(() =>
        {
            if (landed is null && rig.Gauge.BlackMage.ElementStance == 3) landed = rig.Time - start;
            if (ended is null && rig.Time - start > 0.2f && !rig.Casting) ended = rig.Time - start;
        });
        rig.Press(FireIII);
        Assert.Multiple(() =>
        {
            Assert.That(landed, Is.EqualTo(cast - 0.5f).Within(0.05f));
            Assert.That(ended, Is.EqualTo(cast).Within(0.05f), "the bar still runs out");
        });
    }

    [TestCase(false, false)]
    [TestCase(true, true)]
    public void ACastIsCutWithinASecondOfItsTargetGoing(bool targetGoes, bool cut)
    {
        using var rig = new RotationRig(JobId.BlackMage, 90);
        var start = rig.Time;
        rig.Watch(() => { if (targetGoes && rig.Time - start > 0.5f && rig.Dummy.Targetable) rig.Dummy.SetTargetable(false); });
        rig.Press(FireIII);
        Assert.That(rig.Gauge.BlackMage.ElementStance, Is.EqualTo(cut ? 0 : 3));
    }

    // Each buff lasts its full time from when the action lands, not from the press.
    [TestCase(JobId.Gunbreaker, (byte)100, 16138u, (ushort)1831, 20.6f)]      // No Mercy
    [TestCase(JobId.Paladin, (byte)100, 20u, (ushort)76, 20.6f)]              // Fight or Flight
    [TestCase(JobId.Dancer, (byte)100, 16011u, (ushort)1825, 20.0f)]          // Devilment
    [TestCase(JobId.Dragoon, (byte)100, 85u, (ushort)1864, 20.6f)]            // Lance Charge
    [TestCase(JobId.Reaper, (byte)100, 24405u, (ushort)2599, 20.7f)]          // Arcane Circle
    [TestCase(JobId.Machinist, (byte)100, 17209u, (ushort)2688, 10.0f)]       // Hypercharge
    [TestCase(JobId.WhiteMage, (byte)100, 7561u, (ushort)167, 10.1f)]         // Swiftcast
    [TestCase(JobId.Pictomancer, (byte)100, 34674u, (ushort)3680, 31.0f)]     // Striking Muse: Hammer Time
    [TestCase(JobId.Pictomancer, (byte)100, 34685u, (ushort)3686, 10.0f)]     // Tempera Coat
    [TestCase(JobId.Pictomancer, (byte)100, 34684u, (ushort)3684, 5.5f)]      // Smudge
    [TestCase(JobId.DarkKnight, (byte)100, 7390u, (ushort)3836, 16.0f)]       // Delirium: Enhanced Delirium
    [TestCase(JobId.Gunbreaker, (byte)100, 16150u, (ushort)1844, 11.1f)]      // Wicked Talon: Ready to Gouge
    [TestCase(JobId.Dragoon, (byte)70, 92u, (ushort)1243, 15.45f)]            // Jump: Dive Ready
    [TestCase(JobId.Dragoon, (byte)100, 96u, (ushort)3845, 30.8f)]            // Dragonfire Dive: Dragon's Flight
    public void ABuffRunsOutItsTimeAfterItLands(JobId job, byte level, uint action, ushort buff, float seconds)
    {
        using var rig = new RotationRig(job, level);
        var start = rig.Time;
        rig.Press(action, after: 0f);
        rig.Frame();
        while (rig.Has(buff) && rig.Time - start < 40f) rig.Frame();
        Assert.That(rig.Time - start, Is.EqualTo(seconds).Within(0.15f));
    }

    // The client counts these down by itself: the time they take, whatever the frame rate.
    [TestCase(30f)]
    [TestCase(60f)]
    [TestCase(144f)]
    public void AGaugeTimerRunsOnceNotTwice(float framesPerSecond)
    {
        Assert.Multiple(() =>
        {
            Assert.That(Lasts(JobId.Dragoon, 100, 3555, framesPerSecond, g => g.Dragoon.LotdTimer > 0 || g.Dragoon.LotdState != 0), Is.EqualTo(20f).Within(0.2f), "Life of the Dragon");
            Assert.That(Lasts(JobId.Summoner, 100, 7427, framesPerSecond, g => g.Summoner.SummonTimer > 0), Is.EqualTo(15f).Within(0.2f), "a trance");
            Assert.That(Lasts(JobId.Summoner, 100, 25838, framesPerSecond, g => g.Summoner.AttunementTimer > 0), Is.EqualTo(30f).Within(0.2f), "an attunement");
            Assert.That(Lasts(JobId.DarkKnight, 100, 16467, framesPerSecond, g => g.DarkKnight.DarksideTimer > 0), Is.EqualTo(30f).Within(0.2f), "Darkside");
            Assert.That(Lasts(JobId.Viper, 100, 34626, framesPerSecond, g => g.Viper.ReawakenedTimer > 0), Is.EqualTo(30f).Within(0.2f), "Reawaken");
        });
    }

    private static float Lasts(JobId job, byte level, uint action, float framesPerSecond, Func<FFXIVClientStructs.FFXIV.Client.Game.JobGaugeManager, bool> on)
    {
        using var rig = new RotationRig(job, level, framesPerSecond: framesPerSecond);
        rig.Press(action, after: 0f);
        rig.Frame();
        Assert.That(on(rig.Gauge), Is.True, $"{action} starts it");
        var start = rig.Time;
        while (on(rig.Gauge) && rig.Time - start < 60f) rig.Frame();
        return rig.Time - start;
    }
}
