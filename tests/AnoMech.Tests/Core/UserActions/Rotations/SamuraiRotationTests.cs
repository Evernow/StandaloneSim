using AnoMech.Core.EnemyActions;
using AnoMech.Core.UserActions;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Tests;

// What the server does for a Samurai's presses at each ultimate's sync level.
public class SamuraiRotationTests
{
    private const uint Hakaze = 7477, Jinpu = 7478, Shifu = 7479, Yukikaze = 7480, Gekko = 7481, Kasha = 7482;
    private const uint Fuga = 7483, Enpi = 7486, Shinten = 7490, Hagakure = 7495, Meditate = 7497, ThirdEye = 7498, MeikyoShisui = 7499;
    private const uint Higanbana = 7489, TenkaGoken = 7488, MidareSetsugekka = 7487, TendoGoken = 36965, TendoSetsugekka = 36966;
    private const uint KaeshiGoken = 16485, KaeshiSetsugekka = 16486, TendoKaeshiGoken = 36967, TendoKaeshiSetsugekka = 36968;
    private const uint Ikishoten = 16482, OgiNamikiri = 25781, KaeshiNamikiri = 25782, Tengentsu = 36962, Gyofu = 36963, TrueNorth = 7546;
    private const ushort Fugetsu = 1298, Fuka = 1299, Meikyo = 1233, Tendo = 3856, HiganbanaDot = 1228, MeditateStatus = 1231;
    private const ushort TsubameGoken = 3852, TsubameSetsugekka = 4216, TsubameTendoGoken = 4217, TsubameTendoSetsugekka = 4218;
    private const ushort OgiNamikiriReady = 2959, ZanshinReady = 3855, ThirdEyeStatus = 1232, TengentsuStatus = 3853;

    private static uint Starter(byte level) => level >= 92 ? Gyofu : Hakaze;

    // Setsu, Getsu and Ka through the three combos: 15 + 10 + 10 Kenki from the finishers, 5 a step.
    private static void ThreeSen(RotationRig rig, byte level)
    {
        rig.Press(Starter(level));
        rig.Press(Yukikaze);
        rig.Press(Starter(level));
        rig.Press(Jinpu);
        rig.Press(Gekko);
        rig.Press(Starter(level));
        rig.Press(Shifu);
        rig.Press(Kasha);
    }

    [TestCase((byte)70)]
    [TestCase((byte)80)]
    [TestCase((byte)90)]
    [TestCase((byte)100)]
    public void TheThreeCombosStoreEverySenAndTheirBuffs(byte level)
    {
        using var rig = new RotationRig(JobId.Samurai, level);
        ThreeSen(rig, level);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Samurai.SenFlags, Is.EqualTo(SenFlags.Setsu | SenFlags.Getsu | SenFlags.Ka));
            Assert.That(rig.Gauge.Samurai.Kenki, Is.EqualTo(3 * 5 + 15 + 5 + 10 + 5 + 10));
            Assert.That(rig.Status(Fugetsu)?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
            Assert.That(rig.Has(Fuka), Is.True);
        });
    }

    // Hakaze and Fuga are what the button presses below Lv92 / Lv86.
    [Test]
    public void HakazeAndFugaFillKenkiAtLevel70()
    {
        using var rig = new RotationRig(JobId.Samurai, 70);
        rig.Press(Hakaze);
        Assert.That(rig.Gauge.Samurai.Kenki, Is.EqualTo(5));
        rig.Press(Fuga);
        Assert.That(rig.Gauge.Samurai.Kenki, Is.EqualTo(10));
    }

    [TestCase((byte)80, MidareSetsugekka, TsubameSetsugekka, KaeshiSetsugekka)]
    [TestCase((byte)90, MidareSetsugekka, TsubameSetsugekka, KaeshiSetsugekka)]
    [TestCase((byte)100, MidareSetsugekka, TsubameSetsugekka, KaeshiSetsugekka)]
    public void EachIaijutsuGrantsItsOwnTsubameReadyWhichItsKaeshiSpends(byte level, uint iaijutsu, ushort ready, uint kaeshi)
    {
        using var rig = new RotationRig(JobId.Samurai, level);
        ThreeSen(rig, level);
        rig.Press(iaijutsu);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Samurai.SenFlags, Is.EqualTo(SenFlags.None));
            Assert.That(rig.Remaining(ready), Is.EqualTo(30f).Within(3f));
            Assert.That(rig.Has(TsubameGoken), ready == TsubameGoken ? Is.True : Is.False);
            Assert.That(rig.Gauge.Samurai.MeditationStacks, Is.EqualTo(1));
        });
        rig.Press(kaeshi);
        Assert.That(rig.Has(ready), Is.False);
    }

    [TestCase((byte)80)]
    [TestCase((byte)100)]
    public void TenkaGokenGrantsTheGokenReady(byte level)
    {
        using var rig = new RotationRig(JobId.Samurai, level);
        rig.Press(Starter(level));
        rig.Press(Yukikaze);
        rig.Press(Starter(level));
        rig.Press(Jinpu);
        rig.Press(Gekko);
        rig.Press(TenkaGoken);
        Assert.That(rig.Has(TsubameGoken), Is.True);
        rig.Press(KaeshiGoken);
        Assert.That(rig.Has(TsubameGoken), Is.False);
    }

    // No Tsubame-gaeshi (74) or Shoha (80) yet: no Ready status, no Meditation.
    [Test]
    public void MidareAtLevel70GrantsNoTsubameReadyNorMeditation()
    {
        using var rig = new RotationRig(JobId.Samurai, 70);
        ThreeSen(rig, 70);
        rig.Press(MidareSetsugekka);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Samurai.SenFlags, Is.EqualTo(SenFlags.None));
            Assert.That(rig.Has(TsubameGoken) || rig.Has(TsubameSetsugekka), Is.False);
            Assert.That(rig.Gauge.Samurai.MeditationStacks, Is.EqualTo(0));
        });
    }

    [TestCase((byte)70, false)]
    [TestCase((byte)80, false)]
    [TestCase((byte)90, false)]
    [TestCase((byte)100, true)]
    public void MeikyoGrantsTendoOnlyAtLevel100(byte level, bool tendo)
    {
        using var rig = new RotationRig(JobId.Samurai, level);
        rig.Press(MeikyoShisui, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Stacks(Meikyo), Is.EqualTo(3));
            Assert.That(rig.Has(Tendo), Is.EqualTo(tendo));
        });
    }

    [Test]
    public void TendoIaijutsuGrantTheirOwnReadyAndSpendTendo()
    {
        using var rig = new RotationRig(JobId.Samurai, 100);
        rig.Press(MeikyoShisui, after: 0.1f);
        rig.Press(Gekko);
        rig.Press(Kasha);
        rig.Press(Yukikaze);
        rig.Press(TendoSetsugekka);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(Tendo), Is.False);
            Assert.That(rig.Has(TsubameTendoSetsugekka), Is.True);
        });
        rig.Press(TendoKaeshiSetsugekka);
        Assert.That(rig.Has(TsubameTendoSetsugekka), Is.False);
    }

    [Test]
    public void TendoGokenGrantsItsReady()
    {
        using var rig = new RotationRig(JobId.Samurai, 100);
        rig.Press(MeikyoShisui, after: 0.1f);
        rig.Press(Gekko);
        rig.Press(Kasha);
        rig.Press(TendoGoken);
        Assert.That(rig.Has(TsubameTendoGoken), Is.True);
        rig.Press(TendoKaeshiGoken);
        Assert.That(rig.Has(TsubameTendoGoken), Is.False);
    }

    // Meikyo stands in for the combo: each finisher gives its Kenki and Sen, Gekko Fugetsu and Kasha Fuka.
    [TestCase((byte)70)]
    [TestCase((byte)80)]
    [TestCase((byte)90)]
    [TestCase((byte)100)]
    public void MeikyoFinishersOutOfComboGiveTheirSenKenkiAndBuffs(byte level)
    {
        using var rig = new RotationRig(JobId.Samurai, level);
        rig.Press(MeikyoShisui, after: 0.1f);
        rig.Press(Gekko);
        rig.Press(Kasha);
        rig.Press(Yukikaze);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Samurai.SenFlags, Is.EqualTo(SenFlags.Setsu | SenFlags.Getsu | SenFlags.Ka));
            Assert.That(rig.Gauge.Samurai.Kenki, Is.EqualTo(10 + 10 + 15));
            Assert.That(rig.Has(Fugetsu), Is.True);
            Assert.That(rig.Has(Fuka), Is.True);
            Assert.That(rig.Has(Meikyo), Is.False);
        });
    }

    [Test]
    public void MeikyoIsNotSpentByEnpiOrIaijutsu()
    {
        using var rig = new RotationRig(JobId.Samurai, 90);
        rig.Press(Hakaze);
        rig.Press(Yukikaze);
        rig.Press(MeikyoShisui, after: 0.1f);
        rig.Press(Enpi);
        rig.Press(Higanbana);
        Assert.That(rig.Stacks(Meikyo), Is.EqualTo(3));
        rig.Press(Hakaze);
        Assert.That(rig.Stacks(Meikyo), Is.EqualTo(2));
    }

    [TestCase((byte)70)]
    [TestCase((byte)100)]
    public void HiganbanaPutsItsDotOnTheTarget(byte level)
    {
        using var rig = new RotationRig(JobId.Samurai, level);
        rig.Press(Starter(level));
        rig.Press(Yukikaze);
        rig.Press(Higanbana, after: 0f);
        rig.Wait(0.1f);
        var dot = rig.DummyStatus(HiganbanaDot);
        Assert.Multiple(() =>
        {
            Assert.That(dot?.RemainingTime, Is.EqualTo(60f).Within(0.3f));
            Assert.That(dot?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
            Assert.That(rig.Gauge.Samurai.SenFlags, Is.EqualTo(SenFlags.None));
        });
    }

    [TestCase((byte)70)]
    [TestCase((byte)100)]
    public void HagakureTurnsEachSenIntoTenKenki(byte level)
    {
        using var rig = new RotationRig(JobId.Samurai, level);
        ThreeSen(rig, level);
        var kenki = rig.Gauge.Samurai.Kenki;
        rig.Press(Hagakure, after: 0.7f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Samurai.Kenki, Is.EqualTo(kenki + 30));
            Assert.That(rig.Gauge.Samurai.SenFlags, Is.EqualTo(SenFlags.None));
        });
    }

    [TestCase((byte)80, false, false)]
    [TestCase((byte)90, true, false)]
    [TestCase((byte)100, true, true)]
    public void IkishotenGrantsTheReadyStatusesItsTraitsAdd(byte level, bool ogi, bool zanshin)
    {
        using var rig = new RotationRig(JobId.Samurai, level);
        rig.Press(Ikishoten, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Samurai.Kenki, Is.EqualTo(50));
            Assert.That(rig.Has(OgiNamikiriReady), Is.EqualTo(ogi));
            Assert.That(rig.Has(ZanshinReady), Is.EqualTo(zanshin));
        });
    }

    // Kaeshi: Namikiri stays armed through an Iaijutsu and Enpi; a combo weaponskill ends it.
    [Test]
    public void OgiNamikiriArmsItsKaeshiUntilAComboWeaponskill()
    {
        using var rig = new RotationRig(JobId.Samurai, 90);
        rig.Press(Hakaze);
        rig.Press(Yukikaze);
        rig.Press(Ikishoten, after: 0.7f);
        rig.Press(OgiNamikiri);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Samurai.Kaeshi, Is.EqualTo(KaeshiAction.Namikiri));
            Assert.That(rig.Has(OgiNamikiriReady), Is.False);
            Assert.That(rig.Gauge.Samurai.MeditationStacks, Is.EqualTo(1));
        });
        rig.Press(Higanbana);
        Assert.That(rig.Gauge.Samurai.Kaeshi, Is.EqualTo(KaeshiAction.Namikiri));
        rig.Press(Enpi);
        Assert.That(rig.Gauge.Samurai.Kaeshi, Is.EqualTo(KaeshiAction.Namikiri));
        rig.Press(Hakaze);
        Assert.That(rig.Gauge.Samurai.Kaeshi, Is.EqualTo(default(KaeshiAction)));
    }

    [Test]
    public void TsubameGaeshiThrowsTheArmedKaeshiAway()
    {
        using var rig = new RotationRig(JobId.Samurai, 90);
        ThreeSen(rig, 90);
        rig.Press(Ikishoten, after: 0.7f);
        rig.Press(OgiNamikiri);
        rig.Press(MidareSetsugekka);
        Assert.That(rig.Gauge.Samurai.Kaeshi, Is.EqualTo(KaeshiAction.Namikiri));
        rig.Press(KaeshiSetsugekka);
        Assert.That(rig.Gauge.Samurai.Kaeshi, Is.EqualTo(default(KaeshiAction)));
    }

    // 1.3 s from 74 on, whatever Fuka does to the rest.
    [TestCase((byte)80)]
    [TestCase((byte)90)]
    [TestCase((byte)100)]
    public void AnIaijutsuCastsInOnePointThreeSecondsUnderFukaToo(byte level)
    {
        using var rig = new RotationRig(JobId.Samurai, level);
        rig.Player.AddStatus(Fuka, 40f);
        rig.Press(Hakaze);
        rig.Press(Yukikaze);
        var seconds = 0f;
        rig.Watch(() => seconds += rig.Casting ? 1f / 60f : 0f);
        rig.Press(Higanbana);
        Assert.That(seconds, Is.EqualTo(1.3f).Within(0.05f));
    }

    [Test]
    public void KaeshiNamikiriSpendsTheArmedKaeshi()
    {
        using var rig = new RotationRig(JobId.Samurai, 100);
        rig.Press(Ikishoten, after: 0.7f);
        rig.Press(OgiNamikiri);
        rig.Press(KaeshiNamikiri);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Samurai.Kaeshi, Is.EqualTo(default(KaeshiAction)));
            Assert.That(rig.Gauge.Samurai.MeditationStacks, Is.EqualTo(1));
        });
    }

    [TestCase((byte)70, 0)]
    [TestCase((byte)80, 3)]
    [TestCase((byte)100, 3)]
    public void MeditateFillsKenkiAndMeditationEachTickInCombat(byte level, int meditation)
    {
        using var rig = new RotationRig(JobId.Samurai, level);
        rig.Game.World.Party.SetInCombat(true);
        rig.Press(Meditate, after: 0.1f);
        Assert.That(rig.Has(MeditateStatus), Is.True);
        rig.Wait(16f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Samurai.Kenki, Is.EqualTo(50));
            Assert.That(rig.Gauge.Samurai.MeditationStacks, Is.EqualTo(meditation));
            Assert.That(rig.Has(MeditateStatus), Is.False);
        });
    }

    // Starting a cast ends it, before the cast is done.
    [Test]
    public void StartingACastEndsMeditate()
    {
        using var rig = new RotationRig(JobId.Samurai, 90);
        rig.Press(Hakaze);
        rig.Press(Yukikaze);
        rig.Press(Meditate, after: 0.7f);
        var meditating = rig.Has(MeditateStatus);
        var both = false;
        rig.Watch(() => both |= rig.Casting && rig.Has(MeditateStatus));
        rig.Press(Higanbana);
        Assert.Multiple(() =>
        {
            Assert.That(meditating, Is.True);
            Assert.That(both, Is.False);
        });
    }

    [Test]
    public void AnotherActionEndsMeditate()
    {
        using var rig = new RotationRig(JobId.Samurai, 90);
        rig.Game.World.Party.SetInCombat(true);
        // Its ticks count from the status, 0.6 s after the press.
        rig.Press(Meditate, after: 3.4f);
        Assert.That(rig.Gauge.Samurai.Kenki, Is.EqualTo(0));
        rig.Wait(0.4f);
        Assert.That(rig.Gauge.Samurai.Kenki, Is.EqualTo(10));
        rig.Press(TrueNorth, after: 0.1f);
        rig.Wait(6f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(MeditateStatus), Is.False);
            Assert.That(rig.Gauge.Samurai.Kenki, Is.EqualTo(10));
            Assert.That(rig.Gauge.Samurai.MeditationStacks, Is.EqualTo(1));
        });
    }

    [Test]
    public void MeditateOutOfCombatFillsNothing()
    {
        using var rig = new RotationRig(JobId.Samurai, 90);
        rig.Press(Meditate, after: 0.1f);
        rig.Wait(15.5f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Samurai.Kenki, Is.EqualTo(0));
            Assert.That(rig.Gauge.Samurai.MeditationStacks, Is.EqualTo(0));
        });
    }

    [Test]
    public void ThirdEyeGuardsTheNextHit()
    {
        using var rig = new RotationRig(JobId.Samurai, 70);
        rig.Press(ThirdEye, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(ThirdEyeStatus), Is.EqualTo(4f).Within(0.2f));
            Assert.That(Mitigation.Effective([ThirdEyeStatus], new DamageType(1, 7)), Is.EqualTo(0.10f).Within(1e-5f));
        });
    }

    [Test]
    public void TengentsuGuardsTheNextHit()
    {
        using var rig = new RotationRig(JobId.Samurai, 90);
        rig.Press(Tengentsu, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(TengentsuStatus), Is.EqualTo(4f).Within(0.2f));
            Assert.That(Mitigation.Effective([TengentsuStatus], new DamageType(5, 7)), Is.EqualTo(0.10f).Within(1e-5f));
        });
    }

    [Test]
    public void ShintenSpendsKenki()
    {
        using var rig = new RotationRig(JobId.Samurai, 80);
        rig.Press(Ikishoten, after: 0.7f);
        rig.Press(Shinten, after: 0.7f);
        Assert.That(rig.Gauge.Samurai.Kenki, Is.EqualTo(25));
    }
}
