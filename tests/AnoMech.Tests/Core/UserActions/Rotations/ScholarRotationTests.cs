using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

public class ScholarRotationTests
{
    private const uint BioII = 17865, Biolysis = 16540, ChainStratagem = 7436, BanefulImpaction = 37012, Aetherflow = 166, EnergyDrain = 167;
    private const uint Resurrection = 173, Recitation = 16542, Indomitability = 3583, Excogitation = 7434, Succor = 186, Adloquium = 185;
    private const uint Concitation = 37013, EmergencyTactics = 3586, Seraphism = 37014, Dissipation = 3587, SummonSeraph = 16545;
    private const uint Consolation = 16546, WhisperingDawn = 16537, FeyIllumination = 16538, Aetherpact = 7437, DissolveUnion = 7869;
    private const uint DeploymentTactics = 3585, Protraction = 25867, Expedient = 25868, SummonEos = 17215;
    private const ushort ChainStratagemStatus = 1221, ImpactImminent = 3882, BanefulStatus = 3883, RecitationStatus = 1896;
    private const ushort Galvanize = 297, Catalyze = 1918, EmergencyTacticsStatus = 792, SeraphismStatus = 3884, SeraphismAura = 3885;
    private const ushort PvpSeraphism = 4327, DissipationStatus = 791, FeyUnion = 1223;

    private static void FillAetherflowGauge(RotationRig rig, int energyDrains)
    {
        rig.Game.World.Party.SetInCombat(true);
        rig.Press(Aetherflow, after: 0.7f);
        for (var i = 0; i < energyDrains; i++) rig.Press(EnergyDrain, after: 1.1f);
    }

    [TestCase((byte)70, BioII, (ushort)189)]
    [TestCase((byte)80, Biolysis, (ushort)1895)]
    [TestCase((byte)90, Biolysis, (ushort)1895)]
    [TestCase((byte)100, Biolysis, (ushort)1895)]
    public void TheDotLandsOnTheEnemyFromThePlayer(byte level, uint dot, ushort status)
    {
        using var rig = new RotationRig(JobId.Scholar, level);
        rig.Press(dot, after: 0.1f);
        var shown = rig.DummyStatus(status);
        Assert.Multiple(() =>
        {
            Assert.That(shown?.RemainingTime, Is.EqualTo(30f).Within(0.2f));
            Assert.That(shown?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
        });
    }

    [TestCase((byte)70, false)]
    [TestCase((byte)80, false)]
    [TestCase((byte)90, false)]
    [TestCase((byte)100, true)]
    public void ChainStratagemDebuffsTheEnemyAndGrantsImpactImminentFromLevel92(byte level, bool imminent)
    {
        using var rig = new RotationRig(JobId.Scholar, level);
        rig.Press(ChainStratagem, after: 0.1f);
        var shown = rig.DummyStatus(ChainStratagemStatus);
        Assert.Multiple(() =>
        {
            Assert.That(shown?.RemainingTime, Is.EqualTo(20f).Within(0.2f));
            Assert.That(shown?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
            Assert.That(rig.Has(ImpactImminent), Is.EqualTo(imminent));
        });
    }

    [Test]
    public void BanefulImpactionSpendsImpactImminentOnItsDot()
    {
        using var rig = new RotationRig(JobId.Scholar, 100);
        rig.Press(ChainStratagem, after: 0.7f);
        rig.Press(BanefulImpaction, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(ImpactImminent), Is.False);
            Assert.That(rig.DummyStatus(BanefulStatus)?.RemainingTime, Is.EqualTo(15f).Within(0.2f));
        });
    }

    [Test]
    public void AetherflowFillsTheStacksAndRestoresMp()
    {
        using var rig = new RotationRig(JobId.Scholar, 70);
        rig.Press(Resurrection, target: (ulong)rig.Player.GameObjectId, after: 0f);
        var spent = rig.Mana;
        rig.Press(Aetherflow, after: 0f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Scholar.Aetherflow, Is.EqualTo(3));
            Assert.That(rig.Mana, Is.EqualTo(spent + 2000));
        });
    }

    [TestCase(Indomitability)]
    [TestCase(Excogitation)]
    public void RecitationSparesTheAetherflowStack(uint action)
    {
        using var rig = new RotationRig(JobId.Scholar, 90);
        rig.Press(Aetherflow, after: 0.7f);
        rig.Press(Recitation, after: 0.7f);
        rig.Press(action, target: (ulong)rig.Player.GameObjectId, after: 0.7f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Scholar.Aetherflow, Is.EqualTo(3));
            Assert.That(rig.Has(RecitationStatus), Is.False);
        });
    }

    // Succor is Recitation's spell until Concitation replaces it at 96 (TEA at 80, DSR and TOP at 90).
    [TestCase((byte)80, Succor)]
    [TestCase((byte)90, Succor)]
    [TestCase((byte)100, Concitation)]
    public void RecitationMakesThePartyBarrierFree(byte level, uint barrier)
    {
        using var rig = new RotationRig(JobId.Scholar, level);
        rig.Press(Recitation, after: 0.7f);
        rig.Press(barrier, after: 0f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Mana, Is.EqualTo(10000));
            Assert.That(rig.Has(RecitationStatus), Is.False);
        });
    }

    [Test]
    public void SuccorShieldsTheParty()
    {
        using var rig = new RotationRig(JobId.Scholar, 90, party: true);
        rig.Press(Succor);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(Galvanize), Is.GreaterThan(28f));
            Assert.That(rig.Others.All(m => HealerView.ShowsFrom(rig, m, Galvanize)), Is.True);
            Assert.That(rig.Mana, Is.EqualTo(10000 - 900));
        });
    }

    [Test]
    public void AdloquiumUnderRecitationAlsoGrantsCatalyze()
    {
        using var rig = new RotationRig(JobId.Scholar, 90, party: true);
        var other = rig.Others.First();
        rig.Press(Recitation, after: 0.7f);
        rig.Press(Adloquium, target: (ulong)other.GameObjectId);
        Assert.Multiple(() =>
        {
            Assert.That(HealerView.ShowsFrom(rig, other, Galvanize), Is.True);
            Assert.That(HealerView.ShowsFrom(rig, other, Catalyze), Is.True);
        });
    }

    [Test]
    public void EmergencyTacticsTurnsTheNextBarrierIntoHealing()
    {
        using var rig = new RotationRig(JobId.Scholar, 90, party: true);
        rig.Press(EmergencyTactics, after: 0.1f);
        var tactics = rig.Remaining(EmergencyTacticsStatus);
        rig.Press(Succor);
        Assert.Multiple(() =>
        {
            Assert.That(tactics, Is.EqualTo(15f).Within(0.2f));
            Assert.That(rig.Has(EmergencyTacticsStatus), Is.False);
            Assert.That(rig.Has(Galvanize), Is.False);
            Assert.That(rig.Others.Any(m => HealerView.Shown(m, Galvanize) != null), Is.False);
        });
    }

    [Test]
    public void SeraphismResetsEmergencyTacticsAndShowsItsAura()
    {
        using var rig = new RotationRig(JobId.Scholar, 100, party: true);
        rig.Game.World.Party.SetInCombat(true);
        rig.Press(EmergencyTactics, after: 0.7f);
        var before = rig.Recast(EmergencyTactics);
        rig.Press(Seraphism, after: 0.5f);
        Assert.Multiple(() =>
        {
            Assert.That(before.Total, Is.GreaterThan(0f));
            Assert.That(rig.Recast(EmergencyTactics).Total, Is.EqualTo(0f));
            Assert.That(rig.Has(SeraphismStatus), Is.True);
            Assert.That(rig.Has(PvpSeraphism), Is.False);
            Assert.That(rig.Others.All(m => HealerView.ShowsFrom(rig, m, SeraphismAura)), Is.True);
        });
    }

    [Test]
    public void DissipationSendsTheFairyAwayForThirtySeconds()
    {
        using var rig = new RotationRig(JobId.Scholar, 90);
        rig.Game.World.Party.SetInCombat(true);
        var before = rig.Verdict(WhisperingDawn);
        rig.Press(Dissipation, after: 0.5f);
        var dismissed = rig.Gauge.Scholar.DismissedFairy;
        var away = rig.Verdict(WhisperingDawn);
        var buddyAway = rig.PetBuddy;
        // Eos returns about 30.5 s after the press.
        rig.Wait(30.5f);
        Assert.Multiple(() =>
        {
            Assert.That(before, Is.EqualTo(0u));
            Assert.That((int)dismissed, Is.GreaterThan(0));
            Assert.That(rig.Gauge.Scholar.Aetherflow, Is.EqualTo(3));
            Assert.That(away, Is.EqualTo(FakePlayerActionState.PetRefusal));
            Assert.That(buddyAway, Is.Null);
            Assert.That((int)rig.Gauge.Scholar.DismissedFairy, Is.EqualTo(0));
            Assert.That(rig.Verdict(WhisperingDawn), Is.EqualTo(0u));
        });
    }

    [Test]
    public void DissipationShowsItsStatus()
    {
        using var rig = new RotationRig(JobId.Scholar, 70);
        rig.Game.World.Party.SetInCombat(true);
        rig.Press(Dissipation, after: 0.1f);
        Assert.That(rig.Remaining(DissipationStatus), Is.EqualTo(30f).Within(0.2f));
    }

    [TestCase((byte)70)]
    [TestCase((byte)100)]
    public void TheFaerieGaugeFillsFromAetherflowActionsInCombat(byte level)
    {
        using var rig = new RotationRig(JobId.Scholar, level);
        FillAetherflowGauge(rig, 2);
        Assert.That(rig.Gauge.Scholar.FairyGauge, Is.EqualTo(20));
    }

    [Test]
    public void TheFaerieGaugeStaysOutOfCombatAndWhileTheFairyIsAway()
    {
        using var rig = new RotationRig(JobId.Scholar, 90);
        rig.Press(Aetherflow, after: 0.7f);
        rig.Press(EnergyDrain, after: 1.1f);
        var outOfCombat = rig.Gauge.Scholar.FairyGauge;
        rig.Game.World.Party.SetInCombat(true);
        rig.Press(Dissipation, after: 0.7f);
        rig.Press(EnergyDrain, after: 1.1f);
        Assert.Multiple(() =>
        {
            Assert.That(outOfCombat, Is.EqualTo(0));
            Assert.That(rig.Gauge.Scholar.FairyGauge, Is.EqualTo(0));
        });
    }

    [Test]
    public void SummonSeraphRunsItsTimerAndOpensConsolation()
    {
        using var rig = new RotationRig(JobId.Scholar, 80, party: true);
        var consolationBefore = rig.Verdict(Consolation);
        rig.Press(SummonSeraph, after: 1f);
        var timer = rig.Gauge.Scholar.SeraphTimer;
        var consolation = rig.Verdict(Consolation);
        rig.Press(Consolation, after: 0.5f);
        var barrier = rig.Others.All(m => HealerView.ShowsFrom(rig, m, 3098));
        rig.Wait(21f);
        Assert.Multiple(() =>
        {
            Assert.That(consolationBefore, Is.EqualTo(FakePlayerActionState.PetRefusal));
            Assert.That(timer, Is.InRange(20800, 21200));
            Assert.That(consolation, Is.EqualTo(0u));
            Assert.That(barrier, Is.True);
            Assert.That(rig.Gauge.Scholar.SeraphTimer, Is.EqualTo(0));
            Assert.That(rig.Verdict(Consolation), Is.EqualTo(FakePlayerActionState.PetRefusal));
        });
    }

    [Test]
    public void WhisperingDawnBecomesAngelsWhisperUnderSeraph()
    {
        using var rig = new RotationRig(JobId.Scholar, 90, party: true);
        rig.Press(WhisperingDawn, after: 0.5f);
        var dawn = rig.Others.All(m => HealerView.ShowsFrom(rig, m, 315));
        rig.Press(SummonSeraph, after: 0.7f);
        rig.Press(FeyIllumination, after: 0.5f);
        Assert.Multiple(() =>
        {
            Assert.That(dawn, Is.True);
            Assert.That(rig.Has(315), Is.True);
            Assert.That(rig.Others.All(m => HealerView.ShowsFrom(rig, m, 1875)), Is.True);
            Assert.That(rig.Has(317), Is.False);
        });
    }

    [Test]
    public void AetherpactSpendsTheGaugeAndBecomesDissolveUnion()
    {
        using var rig = new RotationRig(JobId.Scholar, 90, party: true);
        var other = rig.Others.First();
        FillAetherflowGauge(rig, 3);
        rig.Press(Aetherpact, target: (ulong)other.GameObjectId, after: 0.5f);
        var spent = rig.Gauge.Scholar.FairyGauge;
        // From the fairy: Wrath's Aetherpact check reads Fey Union's source as PetBuddy's object.
        var union = HealerView.Shown(other, FeyUnion)?.SourceEntityId == rig.PetBuddy?.EntityId;
        rig.Wait(3f);
        var drained = rig.Gauge.Scholar.FairyGauge;
        var dissolve = rig.Verdict(DissolveUnion);
        rig.Press(Aetherpact, after: 0.5f);
        Assert.Multiple(() =>
        {
            Assert.That(spent, Is.EqualTo(20));
            Assert.That(union, Is.True);
            Assert.That(drained, Is.EqualTo(10));
            Assert.That(dissolve, Is.EqualTo(0u));
            Assert.That(HealerView.Shown(other, FeyUnion), Is.Null);
            Assert.That(rig.Gauge.Scholar.FairyGauge, Is.EqualTo(10));
        });
    }

    [Test]
    public void DeploymentTacticsSpreadsTheTargetsGalvanize()
    {
        using var rig = new RotationRig(JobId.Scholar, 90, party: true);
        var other = rig.Others.First();
        rig.Press(Adloquium, target: (ulong)other.GameObjectId);
        var left = other.FindStatus(Galvanize)?.RemainingTime ?? 0f;
        rig.Press(DeploymentTactics, target: (ulong)other.GameObjectId, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(Galvanize), Is.EqualTo(left).Within(0.3f));
            Assert.That(rig.Others.All(m => HealerView.ShowsFrom(rig, m, Galvanize)), Is.True);
        });
    }

    [Test]
    public void ProtractionAndExpedientLandTheirStatuses()
    {
        using var rig = new RotationRig(JobId.Scholar, 90, party: true);
        var other = rig.Others.First();
        rig.Press(Protraction, target: (ulong)other.GameObjectId, after: 0.7f);
        rig.Press(Expedient, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(HealerView.ShowsFrom(rig, other, 2710), Is.True);
            Assert.That(rig.Remaining(2712), Is.EqualTo(10f).Within(0.2f));
            Assert.That(rig.Remaining(2711), Is.EqualTo(20f).Within(0.2f));
            Assert.That(rig.Others.All(m => HealerView.ShowsFrom(rig, m, 2711)), Is.True);
        });
    }

    [Test]
    public void ExcogitationLandsOnItsTarget()
    {
        using var rig = new RotationRig(JobId.Scholar, 70, party: true);
        var other = rig.Others.First();
        rig.Press(Aetherflow, after: 0.7f);
        rig.Press(Excogitation, target: (ulong)other.GameObjectId, after: 0.1f);
        Assert.That(HealerView.Shown(other, 1220)?.RemainingTime, Is.EqualTo(45f).Within(0.2f));
    }
}
