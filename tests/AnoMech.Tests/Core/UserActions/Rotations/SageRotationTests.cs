using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Fru;

namespace AnoMech.Tests;

public class SageRotationTests
{
    private const uint Eukrasia = 24290, EukrasianDosis = 24293, EukrasianDosisII = 24308, EukrasianDosisIII = 24314, EukrasianDyskrasia = 37032;
    private const uint EukrasianDiagnosis = 24291, EukrasianPrognosis = 24292, EukrasianPrognosisII = 37034, Kardia = 24285, Soteria = 24294;
    private const uint Dosis = 24283, DosisIII = 24312, Diagnosis = 24284, Zoe = 24300, Druochole = 24296, Egeiro = 24287, Kerachole = 24298;
    private const uint Taurochole = 24303, PhysisII = 24302, Philosophia = 37035, Pepsis = 24301, Haima = 24305, Panhaima = 24311;
    private const uint Holos = 24310, Krasis = 24317, Pneuma = 24318, PneumaHeal = 27524, Toxikon = 24304, ToxikonII = 24316;
    private const ushort KardiaStatus = 2604, Kardion = 2605, SoteriaStatus = 2610, ZoeStatus = 2611, Kerakeia = 2938, Autophysis = 2621;
    private const ushort EukrasianDiagnosisStatus = 2607, EukrasianPrognosisStatus = 2609, Eudaimonia = 3899;

    [TestCase((byte)70, EukrasianDosis, (ushort)2614)]
    [TestCase((byte)80, EukrasianDosisII, (ushort)2615)]
    [TestCase((byte)90, EukrasianDosisIII, (ushort)2616)]
    [TestCase((byte)100, EukrasianDosisIII, (ushort)2616)]
    public void TheEukrasianDotLandsFromThePlayerAndSpendsItsMp(byte level, uint dot, ushort status)
    {
        using var rig = new RotationRig(JobId.Sage, level);
        rig.Press(Eukrasia, after: 0.1f);
        rig.Press(dot, after: 0.1f);
        var shown = rig.DummyStatus(status);
        Assert.Multiple(() =>
        {
            Assert.That(shown?.RemainingTime, Is.EqualTo(30f).Within(0.2f));
            Assert.That(shown?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
            Assert.That(rig.Mana, Is.EqualTo(10000 - 400));
            Assert.That(rig.Gauge.Sage.Eukrasia, Is.EqualTo(0));
        });
    }

    [Test]
    public void EukrasianDyskrasiaReplacesEukrasianDosisIII()
    {
        using var rig = new RotationRig(JobId.Sage, 100);
        rig.Press(Eukrasia, after: 0.1f);
        rig.Press(EukrasianDosisIII);
        rig.Press(Eukrasia, after: 0.1f);
        rig.Press(EukrasianDyskrasia, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.DummyStatus(3897)?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
            Assert.That(rig.DummyStatus(2616), Is.Null);
        });
    }

    [Test]
    public void EukrasianDiagnosisShieldsItsTargetForItsMp()
    {
        using var rig = new RotationRig(JobId.Sage, 90, party: true);
        var other = rig.Others.First();
        rig.Press(Eukrasia, after: 0.1f);
        rig.Press(EukrasianDiagnosis, target: (ulong)other.GameObjectId, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(HealerView.Shown(other, EukrasianDiagnosisStatus)?.RemainingTime, Is.EqualTo(30f).Within(0.2f));
            Assert.That(HealerView.ShowsFrom(rig, other, EukrasianDiagnosisStatus), Is.True);
            Assert.That(rig.Mana, Is.EqualTo(10000 - 800));
        });
    }

    [TestCase((byte)90, EukrasianPrognosis)]
    [TestCase((byte)100, EukrasianPrognosisII)]
    public void EukrasianPrognosisShieldsTheParty(byte level, uint prognosis)
    {
        using var rig = new RotationRig(JobId.Sage, level, party: true);
        rig.Press(Eukrasia, after: 0.1f);
        rig.Press(prognosis, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(EukrasianPrognosisStatus), Is.True);
            Assert.That(rig.Others.All(m => HealerView.ShowsFrom(rig, m, EukrasianPrognosisStatus)), Is.True);
        });
    }

    [Test]
    public void PepsisEndsTheBarriersTheSageGranted()
    {
        using var rig = new RotationRig(JobId.Sage, 70, party: true);
        rig.Press(Eukrasia, after: 0.1f);
        rig.Press(EukrasianPrognosis);
        rig.Press(Pepsis, after: 0.5f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(EukrasianPrognosisStatus), Is.False);
            Assert.That(rig.Others.Any(m => HealerView.Shown(m, EukrasianPrognosisStatus) != null), Is.False);
        });
    }

    [Test]
    public void KardionStaysOnOneMemberAtATime()
    {
        using var rig = new RotationRig(JobId.Sage, 70, party: true);
        var first = rig.Others.First();
        var second = rig.Others.Skip(1).First();
        rig.Press(Kardia, target: (ulong)first.GameObjectId, after: 0.5f);
        var onFirst = HealerView.ShowsFrom(rig, first, Kardion);
        rig.Press(Kardia, target: (ulong)second.GameObjectId, after: 5.5f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(KardiaStatus), Is.True);
            Assert.That(onFirst, Is.True);
            Assert.That(HealerView.Shown(first, Kardion), Is.Null);
            Assert.That(HealerView.ShowsFrom(rig, second, Kardion), Is.True);
        });
    }

    // The barrier of a member's own Eukrasian Diagnosis keeps the party's off them.
    [Test]
    public void EukrasianPrognosisSkipsWhoeverHoldsEukrasianDiagnosis()
    {
        using var rig = new RotationRig(JobId.Sage, 90, party: true);
        var other = rig.Others.First();
        rig.Press(Eukrasia, after: 0.1f);
        rig.Press(EukrasianDiagnosis, target: (ulong)other.GameObjectId);
        rig.Press(Eukrasia, after: 0.1f);
        rig.Press(EukrasianPrognosis, after: 0.5f);
        Assert.Multiple(() =>
        {
            Assert.That(HealerView.Shown(other, EukrasianDiagnosisStatus), Is.Not.Null);
            Assert.That(HealerView.Shown(other, EukrasianPrognosisStatus), Is.Null);
            Assert.That(rig.Others.Skip(1).All(m => HealerView.ShowsFrom(rig, m, EukrasianPrognosisStatus)), Is.True);
        });
    }

    // The Eukrasian Dosis heals the Kardion too; an attack that does nothing doesn't.
    [TestCase((byte)70, EukrasianDosis, false, 3)]
    [TestCase((byte)80, EukrasianDosisII, false, 3)]
    [TestCase((byte)100, EukrasianDosisIII, false, 3)]
    [TestCase((byte)100, EukrasianDyskrasia, false, 3)]
    [TestCase((byte)100, DosisIII, true, 4)]
    public void WhatHealsTheKardionSpendsSoteria(byte level, uint spell, bool immune, int left)
    {
        using var rig = new RotationRig(JobId.Sage, level);
        rig.Press(Kardia, target: (ulong)rig.Player.GameObjectId, after: 0.7f);
        rig.Press(Soteria, after: 0.7f);
        if (immune) rig.Dummy.AddStatus(775);
        if (spell != DosisIII) rig.Press(Eukrasia, after: 1f);
        rig.Press(spell, after: 1f);
        Assert.That(rig.Stacks(SoteriaStatus), Is.EqualTo(left));
    }

    [Test]
    public void PneumaHealsTheParty()
    {
        using var rig = new RotationRig(JobId.Sage, 90);
        var heals = HealerView.Healed(rig, PneumaHeal);
        rig.Press(Pneuma, after: 3f);
        Assert.That(heals, Has.Count.EqualTo(1).And.All.GreaterThan(0u));
    }

    [TestCase((byte)70)]
    [TestCase((byte)80)]
    [TestCase((byte)90)]
    [TestCase((byte)100)]
    public void AdderstingIsFullAtThePull(byte level)
    {
        using var rig = new RotationRig(JobId.Sage, level);
        Assert.That(rig.Gauge.Sage.Addersting, Is.EqualTo(3));
    }

    [Test]
    public void EachKardiaHealSpendsASoteriaStack()
    {
        using var rig = new RotationRig(JobId.Sage, 90);
        rig.Press(Soteria, after: 0.7f);
        rig.Press(DosisIII);
        var withoutKardia = rig.Stacks(SoteriaStatus);
        rig.Press(Kardia, target: (ulong)rig.Player.GameObjectId, after: 0.7f);
        rig.Press(DosisIII);
        Assert.Multiple(() =>
        {
            Assert.That(withoutKardia, Is.EqualTo(4));
            Assert.That(rig.Stacks(SoteriaStatus), Is.EqualTo(3));
        });
    }

    [Test]
    public void ZoeWaitsForTheNextHealingSpell()
    {
        using var rig = new RotationRig(JobId.Sage, 70);
        rig.Press(Zoe, after: 0.7f);
        rig.Press(Dosis);
        var afterDosis = rig.Has(ZoeStatus);
        rig.Press(Diagnosis, target: (ulong)rig.Player.GameObjectId);
        Assert.Multiple(() =>
        {
            Assert.That(afterDosis, Is.True);
            Assert.That(rig.Has(ZoeStatus), Is.False);
        });
    }

    [Test]
    public void AnAddersgallSpenderRestoresSevenPercentMp()
    {
        using var rig = new RotationRig(JobId.Sage, 90);
        rig.Press(Egeiro, target: (ulong)rig.Player.GameObjectId, after: 0f);
        var spent = rig.Mana;
        rig.Press(Druochole, target: (ulong)rig.Player.GameObjectId, after: 0f);
        Assert.That(rig.Mana, Is.EqualTo(spent + 700));
    }

    [TestCase((byte)70, false)]
    [TestCase((byte)80, true)]
    public void KeracholeAddsKerakeiaFromLevel78(byte level, bool regen)
    {
        using var rig = new RotationRig(JobId.Sage, level, party: true);
        rig.Press(Kerachole, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Others.All(m => HealerView.ShowsFrom(rig, m, 2618)), Is.True);
            Assert.That(rig.Has(Kerakeia), Is.EqualTo(regen));
        });
    }

    [Test]
    public void TaurocholeTakesKeracholesPlace()
    {
        using var rig = new RotationRig(JobId.Sage, 90);
        rig.Press(Kerachole, after: 0.7f);
        rig.Press(Taurochole, target: (ulong)rig.Player.GameObjectId, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(2619), Is.True);
            Assert.That(rig.Has(2618), Is.False);
        });
    }

    [TestCase((byte)90, 10f)]
    [TestCase((byte)100, 15f)]
    public void AutophysisLastsLongerFromLevel98(byte level, float seconds)
    {
        using var rig = new RotationRig(JobId.Sage, level, party: true);
        rig.Press(PhysisII, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(Autophysis), Is.EqualTo(seconds).Within(0.2f));
            Assert.That(rig.Others.All(m => HealerView.ShowsFrom(rig, m, 2620)), Is.True);
        });
    }

    [Test]
    public void PhilosophiaGrantsEudaimoniaToTheParty()
    {
        using var rig = new RotationRig(JobId.Sage, 100, party: true);
        rig.Press(Philosophia, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(3898), Is.True);
            Assert.That(rig.Others.All(m => HealerView.ShowsFrom(rig, m, Eudaimonia)), Is.True);
        });
    }

    [Test]
    public void TheBarrierStacksLandWithTheirCounts()
    {
        using var rig = new RotationRig(JobId.Sage, 90, party: true);
        var other = rig.Others.First();
        rig.Press(Haima, target: (ulong)other.GameObjectId, after: 0.7f);
        rig.Press(Panhaima, after: 0.7f);
        rig.Press(Holos, after: 0.7f);
        rig.Press(Krasis, target: (ulong)other.GameObjectId, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(HealerView.Shown(other, 2642)?.Param, Is.EqualTo(5));
            Assert.That(HealerView.ShowsFrom(rig, other, 2612), Is.True);
            Assert.That(rig.Stacks(2643), Is.EqualTo(5));
            Assert.That(rig.Others.All(m => HealerView.ShowsFrom(rig, m, 2613)), Is.True);
            Assert.That(rig.Others.All(m => HealerView.ShowsFrom(rig, m, 3003) && HealerView.ShowsFrom(rig, m, 3365)), Is.True);
            Assert.That(HealerView.ShowsFrom(rig, other, 2622), Is.True);
        });
    }

    // Neither the Kardion's death nor a new pull ends it.
    [Test]
    public void KardiaStaysThroughADeathAndIntoTheNextPull()
    {
        using var rig = new RotationRig(JobId.Sage, 90, party: true);
        var kardion = rig.Others.First();
        rig.Press(Kardia, target: (ulong)kardion.GameObjectId, after: 0.7f);
        kardion.Die(SimCharacterDeathExtensions.Environment, "test");
        rig.Wait(1f);
        var afterDeath = kardion.HasStatus(Kardion) && rig.Has(KardiaStatus);
        rig.Game.World.Party.EndRun();
        rig.Game.World.SeatParty(new LocalPartyProvider().Roster((uint)JobId.Sage));
        rig.Module.OnScenarioStart();
        rig.Wait(0.5f);
        Assert.Multiple(() =>
        {
            Assert.That(afterDeath, Is.True);
            Assert.That(rig.Has(KardiaStatus), Is.True);
            Assert.That(rig.Others.First().HasStatus(Kardion), Is.True);
        });
    }

    // Addersgall fills out of combat (trait 370), so the pull starts full: RSR's and Wrath's
    // overcap dumps read 3 on retail.
    [TestCase((byte)70)]
    [TestCase((byte)80)]
    [TestCase((byte)90)]
    [TestCase((byte)100)]
    public void AddersgallIsFullAtThePull(byte level)
    {
        using var rig = new RotationRig(JobId.Sage, level);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Sage.Addersgall, Is.EqualTo(3));
            Assert.That(rig.Gauge.Sage.AddersgallTimer, Is.EqualTo(0));
        });
    }

    // A run with `left` of its three Addersting.
    private static RotationRig WithAddersting(byte level, int left)
    {
        var rig = new RotationRig(JobId.Sage, level, party: true);
        for (var i = 3; i > left; i--) rig.Press(level >= 82 ? ToxikonII : Toxikon);
        Assume.That(rig.Gauge.Sage.Addersting, Is.EqualTo(left));
        return rig;
    }

    private static void Shield(RotationRig rig, uint spell, SimCharacter who)
    {
        rig.Press(Eukrasia, after: 0.1f);
        rig.Press(spell, target: (ulong)who.GameObjectId, after: 1f);
    }

    [Test]
    public void AHitThatUsesUpEukrasianDiagnosisGivesAddersting([Values(70, 80, 90, 100)] int level, [Values] bool onTheSage)
    {
        using var rig = WithAddersting((byte)level, 1);
        var holder = onTheSage ? rig.Player : rig.Others.First();
        Shield(rig, EukrasianDiagnosis, holder);
        rig.Strike([holder]);
        var given = rig.Gauge.Sage.Addersting;
        var shown = HealerView.Shown(holder, EukrasianDiagnosisStatus);
        rig.Strike([holder]);
        Assert.Multiple(() =>
        {
            Assert.That(given, Is.EqualTo(2));
            Assert.That(shown, Is.Null);
            Assert.That(rig.Gauge.Sage.Addersting, Is.EqualTo(2), "a hit on nobody's barrier");
        });
    }

    // Where hits do real damage a barrier holds till it is used up.
    [Test]
    public void ASmallHitLeavesTheRestOfABarrier()
    {
        using var rig = new RotationRig(JobId.Sage, 100, party: true);
        rig.Game.World.Numbers = FruDamage.Numbers;
        rig.Game.World.Party.StartHealth(FruDamage.Numbers);
        rig.Press(ToxikonII, after: 3f);
        var given = rig.Gauge.Sage.Addersting;
        var holder = rig.Others.First();
        Shield(rig, EukrasianDiagnosis, holder);
        var full = holder.Vitals!.Shield;
        rig.Game.World.Party.Health!.Take(holder, full / 4, full / 4, 0);
        Natives.UserActions.OnPartyHit(holder);
        rig.Wait(0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(holder.Vitals.Shield, Is.InRange(full * 0.7, full * 0.8));
            Assert.That(HealerView.Shown(holder, EukrasianDiagnosisStatus), Is.Not.Null);
            Assert.That(rig.Gauge.Sage.Addersting, Is.EqualTo(given));
        });
        rig.Game.World.Party.Health.Take(holder, full, full, 0);
        rig.Wait(0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(HealerView.Shown(holder, EukrasianDiagnosisStatus), Is.Null);
            Assert.That(rig.Gauge.Sage.Addersting, Is.EqualTo(given + 1));
        });
    }

    [TestCase((byte)70, EukrasianPrognosis)]
    [TestCase((byte)80, EukrasianPrognosis)]
    [TestCase((byte)90, EukrasianPrognosis)]
    [TestCase((byte)100, EukrasianPrognosisII)]
    public void OfEukrasianPrognosisOnlyTheSagesOwnBarrierGivesAddersting(byte level, uint prognosis)
    {
        using var rig = WithAddersting(level, 0);
        Shield(rig, prognosis, rig.Player);
        rig.Strike(rig.Others);
        var fromOthers = rig.Gauge.Sage.Addersting;
        var left = rig.Others.Count(m => HealerView.Shown(m, EukrasianPrognosisStatus) is not null);
        rig.Strike([rig.Player]);
        Assert.Multiple(() =>
        {
            Assert.That(fromOthers, Is.EqualTo(0));
            Assert.That(left, Is.EqualTo(0));
            Assert.That(rig.Gauge.Sage.Addersting, Is.EqualTo(1));
            Assert.That(rig.Has(EukrasianPrognosisStatus), Is.False);
        });
    }

    [Test]
    public void ABarrierThatEndsUnusedGivesNoAddersting([Values("time", "Pepsis", "no damage", "Hallowed Ground", "death")] string end)
    {
        using var rig = WithAddersting(90, 1);
        var holder = rig.Others.First();
        Shield(rig, EukrasianDiagnosis, holder);
        switch (end)
        {
            case "time": rig.Wait(30f); break;
            case "Pepsis": rig.Press(Pepsis, target: (ulong)rig.Player.GameObjectId); break;
            case "no damage": rig.Strike([holder], Severity.Harmless); break;
            case "Hallowed Ground":
                holder.AddStatus(82, 10f);
                rig.Strike([holder]);
                break;
            case "death": rig.Strike([holder], Severity.Lethal); break;
        }
        var stays = end is "no damage" or "Hallowed Ground";
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Sage.Addersting, Is.EqualTo(1));
            Assert.That(HealerView.Shown(holder, EukrasianDiagnosisStatus) is not null, Is.EqualTo(stays));
        });
    }

    [Test]
    public void AUsedUpBarrierGivesNoFourthAddersting()
    {
        using var rig = WithAddersting(100, 3);
        Shield(rig, EukrasianDiagnosis, rig.Player);
        rig.Strike([rig.Player]);
        Assert.That(rig.Gauge.Sage.Addersting, Is.EqualTo(3));
    }

    // It goes after Eukrasian Diagnosis's own, with the next hit.
    [Test]
    public void DifferentialDiagnosisGoesSecondAndGivesNothing()
    {
        const ushort differential = 2608;
        using var rig = WithAddersting(100, 0);
        var holder = rig.Others.First();
        for (var tries = 0; tries < 200 && HealerView.Shown(holder, differential) is null; tries++) Shield(rig, EukrasianDiagnosis, holder);
        rig.Strike([holder]);
        var afterOne = (rig.Gauge.Sage.Addersting, HealerView.Shown(holder, differential) is not null);
        rig.Strike([holder]);
        Assert.Multiple(() =>
        {
            Assert.That(afterOne, Is.EqualTo((1, true)));
            Assert.That(rig.Gauge.Sage.Addersting, Is.EqualTo(1));
            Assert.That(HealerView.Shown(holder, differential), Is.Null);
        });
    }

    [Test]
    public void ASpentAddersgallComesBackTwentySecondsLater()
    {
        using var rig = new RotationRig(JobId.Sage, 90);
        rig.Press(Druochole, target: (ulong)rig.Player.GameObjectId, after: 10f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Sage.Addersgall, Is.EqualTo(2));
            Assert.That(rig.Gauge.Sage.AddersgallTimer, Is.EqualTo(10000).Within(100));
        });
        rig.Wait(10.1f);
        Assert.That(rig.Gauge.Sage.Addersgall, Is.EqualTo(3));
    }

    // Taurochole on a member ends Kerachole there, but not Kerakeia: its heals go on.
    [Test]
    public void KerakeiaHealsOnAfterTaurocholeTakesKeracholesPlace()
    {
        using var rig = new RotationRig(JobId.Sage, 90);
        rig.Press(Kerachole, after: 1f);
        rig.Press(Taurochole, target: (ulong)rig.Player.GameObjectId, after: 0.1f);
        var before = HealerView.Regens(rig);
        rig.Wait(9f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(Kerakeia), Is.True);
            Assert.That(HealerView.Regens(rig) - before, Is.EqualTo(3));
        });
    }
}
