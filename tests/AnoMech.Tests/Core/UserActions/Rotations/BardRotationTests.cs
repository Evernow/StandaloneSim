using System.Numerics;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Tests;

// The bard's server side at each ultimate sync level: procs, the Song Gauge and its Repertoire, the
// codas, the party's songs and buffs.
public class BardRotationTests
{
    private const uint HeavyShot = 97, BurstShot = 16495, QuickNock = 106, RefulgentArrow = 7409, Shadowbite = 16494;
    private const uint CausticBite = 7406, Stormbite = 7407, IronJaws = 3560, Barrage = 107;
    private const uint ApexArrow = 16496, BlastArrow = 25784, RadiantFinale = 25785, EmpyrealArrow = 3558, PitchPerfect = 7404;
    private const uint MagesBallad = 114, ArmysPaeon = 116, WanderersMinuet = 3559, HeartbreakShot = 36975;
    private const uint BattleVoice = 118, Troubadour = 7405, NaturesMinne = 7408, WardensPaean = 3561, Peloton = 7557;
    private const ushort HawksEye = 3861, BarrageStatus = 128, ResonantArrowReady = 3862, BlastArrowReady = 2692;
    private const ushort RadiantFinaleSelf = 2722, RadiantFinaleParty = 2964, RadiantEncoreReady = 3863;
    private const ushort Minuet = 2216, Ballad = 2217, Paeon = 2218, ArmysMuse = 1932, ArmysEthos = 1933;
    private const ushort CausticBiteDot = 1200, BattleVoiceStatus = 141, TroubadourStatus = 1934, NaturesMinneStatus = 1202;
    private const ushort Throttle = 700;
    private const ushort WardensBarrier = 866, PelotonStatus = 1199;
    private const SongFlags Codas = SongFlags.MagesBalladCoda | SongFlags.ArmysPaeonCoda | SongFlags.WanderersMinuetCoda;

    // Presses until the status shows, up to `tries` times; how many presses it took (0 = never).
    private static int PressUntil(RotationRig rig, uint actionId, ushort statusId, int tries = 60)
    {
        for (var i = 1; i <= tries; i++)
        {
            rig.Press(actionId);
            if (rig.Has(statusId)) return i;
        }
        return 0;
    }

    private static SongFlags Song(RotationRig rig) => rig.Gauge.Bard.SongFlags;

    [TestCase((byte)70, HeavyShot)]
    [TestCase((byte)70, QuickNock)]
    [TestCase((byte)80, BurstShot)]
    [TestCase((byte)90, 25783u)]
    public void FillerShotsProcHawksEye(byte level, uint actionId)
    {
        using var rig = new RotationRig(JobId.Bard, level);
        Assert.That(PressUntil(rig, actionId, HawksEye), Is.GreaterThan(0));
        Assert.That(rig.Remaining(HawksEye), Is.EqualTo(30f).Within(0.2f));
    }

    [TestCase(CausticBite)]
    [TestCase(Stormbite)]
    [TestCase(IronJaws)]
    public void BitesGrantNoHawksEyeBeforeLevel76(uint actionId)
    {
        using var rig = new RotationRig(JobId.Bard, 70);
        Assert.That(PressUntil(rig, actionId, HawksEye, tries: 40), Is.EqualTo(0));
    }

    [TestCase(CausticBite)]
    [TestCase(IronJaws)]
    public void BitesProcHawksEyeFromLevel76(uint actionId)
    {
        using var rig = new RotationRig(JobId.Bard, 80);
        rig.Press(CausticBite);
        Assert.That(PressUntil(rig, actionId, HawksEye), Is.GreaterThan(0));
    }

    [TestCase((byte)70)]
    [TestCase((byte)100)]
    public void BitesPutThePlayersDotOnTheTargetAndIronJawsRenewsIt(byte level)
    {
        using var rig = new RotationRig(JobId.Bard, level);
        rig.Press(CausticBite);
        rig.Wait(10f);
        rig.Press(IronJaws, after: 0.1f);
        var dot = rig.DummyStatus(CausticBiteDot);
        Assert.Multiple(() =>
        {
            Assert.That(dot?.RemainingTime, Is.EqualTo(45f).Within(0.2f));
            Assert.That(dot?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
        });
    }

    // A renewed DoT ticks for what the bard has at the renewal: twice the crits, or a damage buff, show at once.
    [TestCase((byte)70)]
    [TestCase((byte)100)]
    public void IronJawsRenewsTheDotsWithTheBuffsItIsPressedUnder(byte level)
    {
        double Mean(bool buffed)
        {
            var sum = 0.0;
            const int runs = 12;
            for (var k = 0; k < runs; k++)
            {
                using var rig = new RotationRig(JobId.Bard, level);
                rig.Press(CausticBite, after: 1f);
                rig.Press(Stormbite, after: 1f);
                if (buffed)
                {
                    // Big enough to stand out of the spread of single ticks.
                    foreach (ushort buff in new ushort[] { 125, 1831, 76, 2677 }) rig.Player.AddStatus(buff, 5f);
                    rig.Frame();
                }
                rig.Press(IronJaws, after: 6f);
                var from = rig.Fake.Timeline.Rows.Count;
                rig.Wait(24f);
                sum += rig.Fake.Timeline.Rows.Skip(from).Where(r => r["kind"] == "ac" && r["id"] == "0x605")
                    .Average(r => (double)Convert.ToUInt32(r["p"].Split(',')[1][2..], 16));
            }
            return sum / runs;
        }
        Assert.That(Mean(true) / Mean(false), Is.EqualTo(1.15 * 1.2 * 1.25 * 1.1).Within(0.2));
    }

    [TestCase((byte)70, false)]
    [TestCase((byte)90, false)]
    [TestCase((byte)100, true)]
    public void BarrageGrantsBarrageAndResonantArrowReadyFromLevel96(byte level, bool resonant)
    {
        using var rig = new RotationRig(JobId.Bard, level);
        rig.Press(Barrage, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(BarrageStatus), Is.EqualTo(10f).Within(0.2f));
            Assert.That(rig.Has(1407), Is.False);
            Assert.That(rig.Has(ResonantArrowReady), Is.EqualTo(resonant));
        });
    }

    [TestCase(RefulgentArrow)]
    [TestCase(Shadowbite)]
    public void AShotSpendsBarrageBeforeHawksEye(uint shot)
    {
        using var rig = new RotationRig(JobId.Bard, 90);
        rig.Player.AddStatus(HawksEye, 30f);
        rig.Press(Barrage, after: 0.1f);
        rig.Press(shot);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(BarrageStatus), Is.False);
            Assert.That(rig.Has(HawksEye), Is.True);
        });
        rig.Press(shot);
        Assert.That(rig.Has(HawksEye), Is.False);
    }

    // Twenty Empyreal Arrows in the Minuet fill Soul Voice to 100 for certain.
    private static void FillSoulVoice(RotationRig rig)
    {
        rig.Press(WanderersMinuet, after: 0.1f);
        for (var i = 0; i < 20; i++) rig.Press(EmpyrealArrow, after: 0.1f);
    }

    [TestCase((byte)80, false)]
    [TestCase((byte)90, true)]
    [TestCase((byte)100, true)]
    public void ApexArrowSpendsAllSoulVoiceAndGrantsBlastArrowReadyFromLevel86(byte level, bool blast)
    {
        using var rig = new RotationRig(JobId.Bard, level);
        FillSoulVoice(rig);
        Assert.That(rig.Gauge.Bard.SoulVoice, Is.EqualTo(100));
        rig.Press(ApexArrow, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Bard.SoulVoice, Is.EqualTo(0));
            Assert.That(rig.Has(BlastArrowReady), Is.EqualTo(blast));
        });
        if (!blast) return;
        rig.Press(BlastArrow);
        Assert.That(rig.Has(BlastArrowReady), Is.False);
    }

    [Test]
    public void ApexArrowBelow80SoulVoiceGrantsNoBlastArrowReady()
    {
        using var rig = new RotationRig(JobId.Bard, 100);
        rig.Press(WanderersMinuet, after: 0.1f);
        for (var i = 0; i < 10; i++) rig.Press(EmpyrealArrow, after: 0.1f);
        rig.Press(PitchPerfect, after: 0.1f);
        var soulVoice = rig.Gauge.Bard.SoulVoice;
        rig.Press(ApexArrow, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(soulVoice, Is.InRange(50, 75));
            Assert.That(rig.Gauge.Bard.SoulVoice, Is.EqualTo(0));
            Assert.That(rig.Has(BlastArrowReady), Is.False);
        });
    }

    [TestCase((byte)70, 0)]
    [TestCase((byte)80, 5)]
    public void EmpyrealArrowGivesTheSongsRepertoireAndSoulVoiceFromLevel80(byte level, int soulVoice)
    {
        using var rig = new RotationRig(JobId.Bard, level);
        rig.Press(WanderersMinuet, after: 0.1f);
        rig.Press(EmpyrealArrow, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Bard.Repertoire, Is.EqualTo(1));
            Assert.That(rig.Gauge.Bard.SoulVoice, Is.EqualTo(soulVoice));
        });
    }

    [TestCase((byte)70)]
    [TestCase((byte)100)]
    public void TheSongTimerCountsDown(byte level)
    {
        using var rig = new RotationRig(JobId.Bard, level);
        rig.Press(WanderersMinuet, after: 10f);
        Assert.That(rig.Gauge.Bard.SongTimer, Is.EqualTo(35000).Within(50));
    }

    // The gauge's second timer: what is left to the song's next three-second mark.
    [Test]
    public void TheGaugeTellsTheTimeToTheNextRepertoire()
    {
        using var rig = new RotationRig(JobId.Bard, 90);
        rig.Press(WanderersMinuet, after: 7f);
        var gauge = rig.Client.Gauge;
        int left;
        unsafe { left = *(ushort*)(gauge.Values + 2); }
        Assert.That(left, Is.EqualTo(2000).Within(50));
    }

    // No DoT on anything: the song still procs (80% every 3s; none in 18s is 1 in 15,000).
    [Test]
    public void TheMinuetGrantsRepertoireWithNoDotsUp()
    {
        using var rig = new RotationRig(JobId.Bard, 90);
        rig.Press(WanderersMinuet, after: 18.5f);
        Assert.That(rig.Gauge.Bard.Repertoire, Is.GreaterThan(0));
    }

    [Test]
    public void NoRepertoireBeforeTheFirstThreeSecondMark()
    {
        using var rig = new RotationRig(JobId.Bard, 90);
        rig.Press(WanderersMinuet, after: 2.9f);
        Assert.That(rig.Gauge.Bard.Repertoire, Is.EqualTo(0));
    }

    // The first jump in the group's recast while the Ballad plays is its Repertoire: half a charge (none
    // in 15s is 1 in 3,000).
    [Test]
    public void TheBalladsRepertoireCutsTheBloodletterGroupBySevenAndAHalfSeconds()
    {
        using var rig = new RotationRig(JobId.Bard, 100);
        rig.Press(HeartbreakShot, after: 0.1f);
        rig.Press(HeartbreakShot, after: 0.1f);
        rig.Press(HeartbreakShot, after: 0.1f);
        rig.Press(MagesBallad, after: 0f);
        float? jump = null;
        var before = rig.Recast(HeartbreakShot).Elapsed;
        for (var frame = 0; frame < 60 * 15 && jump == null; frame++)
        {
            rig.Frame();
            var now = rig.Recast(HeartbreakShot).Elapsed;
            if (now - before > 0.5f) jump = now - before - 1f / 60f;
            before = now;
        }
        Assert.That(jump, Is.EqualTo(7.5f).Within(0.02f));
    }

    [Test]
    public void TheSongReachesThePartyAndItsBuffOutlivesTheTimer()
    {
        using var rig = new RotationRig(JobId.Bard, 90, party: true);
        rig.Press(WanderersMinuet, after: 1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(Minuet), Is.True);
            Assert.That(rig.Others.Select(m => m.Proxy?.FindStatus(Minuet)?.SourceEntityId), Has.All.EqualTo(rig.PlayerEntityId));
            Assert.That(Song(rig) & (SongFlags)3, Is.EqualTo(SongFlags.WanderersMinuet));
        });
        rig.Wait(44.2f);
        Assert.Multiple(() =>
        {
            // Five seconds at a time, the last at the 45 s mark or just before.
            Assert.That(rig.Has(Minuet), Is.True);
            Assert.That(Song(rig) & (SongFlags)3, Is.EqualTo(SongFlags.None));
            Assert.That(Song(rig) & SongFlags.WanderersMinuetLastPlayed, Is.EqualTo(SongFlags.WanderersMinuetLastPlayed));
            Assert.That(rig.Gauge.Bard.SongTimer, Is.EqualTo(0));
            Assert.That(rig.Gauge.Bard.Repertoire, Is.EqualTo(0));
        });
        rig.Wait(5.5f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(Minuet), Is.False);
            Assert.That(rig.Others.Any(m => m.HasStatus(Minuet)), Is.False);
        });
    }

    // Whoever comes into reach while the song plays gets it with the next renewal.
    [Test]
    public void TheSongReachesALatecomer()
    {
        using var rig = new RotationRig(JobId.Bard, 90, party: true);
        var late = rig.Others.First();
        late.SetPosition(new Vector3(0f, 0f, 90f));
        rig.Frame();
        rig.Press(WanderersMinuet, after: 1f);
        var before = late.HasStatus(Minuet);
        late.SetPosition(new Vector3(0f, 0f, 5f));
        rig.Wait(3f);
        Assert.Multiple(() =>
        {
            Assert.That(before, Is.False);
            Assert.That(late.HasStatus(Minuet), Is.True);
        });
    }

    [Test]
    public void ANewSongEndsTheOneBeforeOnEveryone()
    {
        using var rig = new RotationRig(JobId.Bard, 90, party: true);
        rig.Press(WanderersMinuet, after: 1f);
        rig.Press(MagesBallad, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Game.World.Party.ActiveMembers().Any(m => m.HasStatus(Minuet)), Is.False);
            Assert.That(rig.Game.World.Party.ActiveMembers().All(m => m.HasStatus(Ballad)), Is.True);
            Assert.That(Song(rig) & (SongFlags)15, Is.EqualTo(SongFlags.MagesBallad | SongFlags.MagesBalladLastPlayed));
        });
    }

    [TestCase((byte)80, SongFlags.None)]
    [TestCase((byte)90, Codas)]
    public void SongsGrantTheirCodasFromLevel90(byte level, SongFlags codas)
    {
        using var rig = new RotationRig(JobId.Bard, level);
        rig.Press(MagesBallad, after: 0.1f);
        rig.Press(ArmysPaeon, after: 0.1f);
        rig.Press(WanderersMinuet, after: 0.1f);
        Assert.That(Song(rig) & Codas, Is.EqualTo(codas));
    }

    [TestCase((byte)90, false)]
    [TestCase((byte)100, true)]
    public void RadiantFinaleSpendsTheCodasAndBuffsTheParty(byte level, bool encore)
    {
        using var rig = new RotationRig(JobId.Bard, level, party: true);
        rig.Press(MagesBallad, after: 0.1f);
        rig.Press(WanderersMinuet, after: 0.1f);
        rig.Press(RadiantFinale, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(Song(rig) & Codas, Is.EqualTo(SongFlags.None));
            Assert.That(Song(rig) & (SongFlags)3, Is.EqualTo(SongFlags.WanderersMinuet));
            Assert.That(rig.Gauge.Bard.RadiantFinaleCoda, Is.EqualTo(2));
            Assert.That(rig.Remaining(RadiantFinaleSelf), Is.EqualTo(20f).Within(0.2f));
            Assert.That(rig.Remaining(RadiantFinaleParty), Is.EqualTo(20f).Within(0.2f));
            Assert.That(rig.Others.Select(m => m.Proxy?.FindStatus(RadiantFinaleParty)?.SourceEntityId), Has.All.EqualTo(rig.PlayerEntityId));
            Assert.That(rig.Has(RadiantEncoreReady), Is.EqualTo(encore));
        });
    }

    // An Empyreal Arrow late in the Paeon makes sure it ends with a stack.
    [TestCase((byte)70, false)]
    [TestCase((byte)90, true)]
    public void ThePaeonRunningOutWithRepertoireGrantsArmysEthosFromLevel78(byte level, bool ethos)
    {
        using var rig = new RotationRig(JobId.Bard, level);
        rig.Press(ArmysPaeon, after: 43f);
        rig.Press(EmpyrealArrow, after: 3f);
        Assert.That(rig.Has(ArmysEthos), Is.EqualTo(ethos));
        if (!ethos) return;
        Assert.That(rig.Remaining(ArmysEthos), Is.EqualTo(30f).Within(1.5f));
        rig.Press(WanderersMinuet, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(ArmysEthos), Is.False);
            Assert.That(rig.Remaining(ArmysMuse), Is.EqualTo(10f).Within(0.2f));
        });
    }

    [TestCase((byte)70, false)]
    [TestCase((byte)100, true)]
    public void LeavingThePaeonWithRepertoireGrantsArmysMuse(byte level, bool muse)
    {
        using var rig = new RotationRig(JobId.Bard, level);
        rig.Press(ArmysPaeon, after: 0.1f);
        rig.Press(EmpyrealArrow, after: 0.1f);
        rig.Press(MagesBallad, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(ArmysMuse), Is.EqualTo(muse));
            Assert.That(rig.Has(ArmysEthos), Is.False);
        });
    }

    [TestCase(BattleVoice, BattleVoiceStatus, 20f)]
    [TestCase(Troubadour, TroubadourStatus, 15f)]
    [TestCase(NaturesMinne, NaturesMinneStatus, 15f)]
    public void PartyBuffsReachThePartyFromThePlayer(uint actionId, ushort statusId, float seconds)
    {
        using var rig = new RotationRig(JobId.Bard, 90, party: true);
        rig.Press(actionId, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(statusId), Is.EqualTo(seconds).Within(0.2f));
            Assert.That(rig.Others.Select(m => m.Proxy?.FindStatus(statusId)?.SourceEntityId), Has.All.EqualTo(rig.PlayerEntityId));
        });
    }

    [Test]
    public void TheWardensPaeanShieldsATargetWithNothingToCleanse()
    {
        using var rig = new RotationRig(JobId.Bard, 90);
        rig.Press(WardensPaean, target: (ulong)rig.Player.GameObjectId, after: 0.1f);
        Assert.That(rig.Remaining(WardensBarrier), Is.EqualTo(30f).Within(0.2f));
    }

    // The Paean lifts an ailment six tenths after the press, whoever has it.
    [TestCase(true)]
    [TestCase(false)]
    public void TheWardensPaeanCleansesAsItLands(bool oneself)
    {
        using var rig = new RotationRig(JobId.Bard, 80, party: true);
        var target = oneself ? rig.Player : rig.Others.First();
        target.AddStatus(Throttle, 30f);
        rig.Press(WardensPaean, target: (ulong)target.GameObjectId, after: 0.5f);
        var before = target.HasStatus(Throttle);
        rig.Wait(0.2f);
        Assert.Multiple(() =>
        {
            Assert.That(before, Is.True);
            Assert.That(target.HasStatus(Throttle), Is.False);
        });
    }

    [Test]
    public void TheSongEndsWithTheBardsDeath()
    {
        using var rig = new RotationRig(JobId.Bard, 100, party: true);
        rig.Press(MagesBallad, after: 5f);
        var singing = Song(rig) & (SongFlags)3;
        rig.Player.Die("test");
        rig.Wait(0.2f);
        Assert.Multiple(() =>
        {
            Assert.That(singing, Is.EqualTo(SongFlags.MagesBallad));
            Assert.That(Song(rig) & (SongFlags)3, Is.EqualTo((SongFlags)0));
            Assert.That(rig.Gauge.Bard.SongTimer, Is.EqualTo(0));
        });
    }

    [Test]
    public void PelotonSpeedsThePartyUntilBattle()
    {
        using var rig = new RotationRig(JobId.Bard, 90, party: true);
        rig.Press(Peloton, after: 0.1f);
        Assert.That(rig.Game.World.Party.ActiveMembers().All(m => m.HasStatus(PelotonStatus)), Is.True);
        rig.Game.World.Party.SetInCombat(true);
        rig.Wait(0.1f);
        Assert.That(rig.Game.World.Party.ActiveMembers().Any(m => m.HasStatus(PelotonStatus)), Is.False);
        rig.Press(Peloton, after: 0.1f);
        Assert.That(rig.Has(PelotonStatus), Is.False);
    }
}
