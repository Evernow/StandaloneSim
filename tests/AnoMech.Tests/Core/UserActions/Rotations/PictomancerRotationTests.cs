using AnoMech.Core.SimObjects;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// Pictomancer at the sync levels (70 to 100): the level-gated Starry Muse, Subtractive
// Palette and Smudge effects, Hyperphantasia / Inspiration / Rainbow Bright inside the landscape, the
// creature cycle, the party barriers and Tempera's refunds, and the spells' MP.
public class PictomancerRotationTests
{
    private const uint FireInRed = 34650, WaterInBlue = 34652, ThunderInMagenta = 34655, HammerStamp = 34678, RainbowDrip = 34688;
    private const uint SubtractivePalette = 34683, StarryMuse = 34675, Smudge = 34684, Swiftcast = 7561;
    private const uint PomMotif = 34664, WingMotif = 34665, PomMuse = 34670, WingedMuse = 34671;
    private const uint TemperaCoat = 34685, TemperaGrassa = 34686;
    private const ushort SubtractivePaletteStatus = 3674, SubtractiveSpectrum = 3690, MonochromeTones = 3691;
    private const ushort StarryMuseStatus = 3685, Hyperphantasia = 3688, Inspiration = 3689, Starstruck = 3681;
    private const ushort RainbowBright = 3679, MooglePortrait = 4103, SmudgeStatus = 3684, SwiftcastStatus = 167;
    private const ushort TemperaCoatStatus = 3686, TemperaGrassaStatus = 3687;

    [TestCase((byte)80, false, false)]
    [TestCase((byte)90, true, false)]
    [TestCase((byte)100, true, true)]
    public void StarryMuseGrantsHyperphantasiaFrom82AndStarstruckFrom100(byte level, bool hyperphantasia, bool starstruck)
    {
        using var rig = new RotationRig(JobId.Pictomancer, level);
        rig.Press(StarryMuse, after: 0.6f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Stacks(Hyperphantasia), Is.EqualTo(hyperphantasia ? 5 : 0));
            Assert.That(rig.Has(Inspiration), Is.EqualTo(hyperphantasia));
            Assert.That(rig.Has(Starstruck), Is.EqualTo(starstruck));
            Assert.That(rig.Has(SubtractiveSpectrum), Is.True);
        });
    }

    [Test]
    public void StarryMuseReachesTheParty()
    {
        using var rig = new RotationRig(JobId.Pictomancer, 100, party: true);
        rig.Press(StarryMuse, after: 0.6f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(StarryMuseStatus), Is.True);
            Assert.That(rig.Others.Count(), Is.EqualTo(7));
            Assert.That(rig.Others.Select(m => m.FindStatus(StarryMuseStatus)?.ShownSource), Is.All.EqualTo(rig.Player.GameObjectId));
        });
    }

    // Every pull starts with the creature, the weapon and the landscape painted.
    [Test]
    public void ThePullStartsWithAllThreeCanvasesPainted([Values(70, 80, 90, 100)] int level)
    {
        using var rig = new RotationRig(JobId.Pictomancer, (byte)level);
        Assert.That((int)rig.Gauge.Pictomancer.CanvasFlags, Is.EqualTo(0x31));
    }

    // Its edge is where Inspiration ends.
    [TestCase((byte)90)]
    [TestCase((byte)100)]
    public void StarryMuseDrawsItsLandscapeUntilTheLastHyperphantasiaIsSpent(byte level)
    {
        using var rig = new RotationRig(JobId.Pictomancer, level);
        var at = rig.Player.Position;
        rig.Press(StarryMuse, after: 0.7f);
        var early = rig.Circles.Count();
        rig.Wait(0.2f);
        var drawn = rig.Circles.Select(c => (c.AreaId, c.Radius, c.Placement.Position)).ToList();
        for (var i = 0; i < 4; i++) rig.Press(FireInRed);
        var lasting = rig.Circles.Count();
        rig.Press(FireInRed);
        Assert.Multiple(() =>
        {
            Assert.That(early, Is.EqualTo(0));
            Assert.That(drawn, Is.EqualTo(new[] { (0x6DFu, 8f, at) }));
            Assert.That(lasting, Is.EqualTo(1));
            Assert.That(rig.Circles, Is.Empty);
        });
    }

    [Test]
    public void OnlyTheHueSpellsSpendHyperphantasia()
    {
        using var rig = new RotationRig(JobId.Pictomancer, 100);
        rig.Press(StarryMuse, after: 0.6f);
        rig.Press(HammerStamp);
        var afterHammer = rig.Stacks(Hyperphantasia);
        rig.Press(FireInRed);
        Assert.Multiple(() =>
        {
            Assert.That(afterHammer, Is.EqualTo(5));
            Assert.That(rig.Stacks(Hyperphantasia), Is.EqualTo(4));
        });
    }

    [TestCase((byte)90, false)]
    [TestCase((byte)100, true)]
    public void SpendingTheLastHyperphantasiaGrantsRainbowBrightFrom92(byte level, bool rainbow)
    {
        using var rig = new RotationRig(JobId.Pictomancer, level);
        rig.Press(StarryMuse, after: 0.6f);
        for (var i = 0; i < 5; i++) rig.Press(FireInRed);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(Hyperphantasia), Is.False);
            Assert.That(rig.Has(Inspiration), Is.False);
            Assert.That(rig.Has(RainbowBright), Is.EqualTo(rainbow));
        });
    }

    [Test]
    public void RainbowDripUnderRainbowBrightLeavesSwiftcast()
    {
        using var rig = new RotationRig(JobId.Pictomancer, 100);
        rig.Press(StarryMuse, after: 0.6f);
        for (var i = 0; i < 5; i++) rig.Press(FireInRed);
        rig.Press(Swiftcast, after: 0.6f);
        rig.Press(RainbowDrip);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(SwiftcastStatus), Is.True);
            Assert.That(rig.Has(RainbowBright), Is.False);
            Assert.That(rig.Gauge.Pictomancer.Paint, Is.EqualTo(1));
        });
    }

    [Test]
    public void SubtractivePaletteIsFreeUnderSubtractiveSpectrum()
    {
        using var rig = new RotationRig(JobId.Pictomancer, 100);
        rig.Press(WaterInBlue);
        rig.Press(WaterInBlue);
        rig.Press(StarryMuse, after: 0.6f);
        rig.Press(SubtractivePalette, after: 0.6f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Pictomancer.PalleteGauge, Is.EqualTo(50));
            Assert.That(rig.Stacks(SubtractivePaletteStatus), Is.EqualTo(3));
            Assert.That(rig.Has(SubtractiveSpectrum), Is.False);
        });
    }

    [TestCase((byte)80, false)]
    [TestCase((byte)90, true)]
    public void SubtractivePaletteGrantsMonochromeTonesFrom90(byte level, bool tones)
    {
        using var rig = new RotationRig(JobId.Pictomancer, level);
        rig.Press(WaterInBlue);
        rig.Press(WaterInBlue);
        rig.Press(SubtractivePalette, after: 0.6f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Pictomancer.PalleteGauge, Is.EqualTo(0));
            Assert.That(rig.Has(MonochromeTones), Is.EqualTo(tones));
        });
    }

    // Below 96 the creature cycle is Pom, Wing: the depictions go once the moogle is painted.
    [TestCase((byte)90, 0x10)]
    [TestCase((byte)100, 0x13)]
    public void WingedMusePaintsTheMoogleOnTheGaugeOnly(byte level, int creatures)
    {
        using var rig = new RotationRig(JobId.Pictomancer, level);
        rig.Press(PomMotif);
        rig.Press(PomMuse, after: 0.6f);
        rig.Press(WingMotif);
        rig.Press(WingedMuse, after: 0.6f);
        Assert.Multiple(() =>
        {
            Assert.That((int)rig.Gauge.Pictomancer.CreatureFlags, Is.EqualTo(creatures));
            Assert.That((int)rig.Gauge.Pictomancer.CanvasFlags, Is.EqualTo(0x30), "the other two canvases stay");
            Assert.That(rig.Has(MooglePortrait), Is.False);
        });
    }

    [TestCase((byte)80, false)]
    [TestCase((byte)90, true)]
    public void SmudgeSpeedsThePlayerUpFrom84(byte level, bool speed)
    {
        using var rig = new RotationRig(JobId.Pictomancer, level);
        rig.Press(Smudge, after: 0.1f);
        Assert.That(rig.Remaining(SmudgeStatus), Is.EqualTo(speed ? 5f : 0f).Within(0.2f));
    }

    [Test]
    public void TemperaGrassaTradesTheCoatForAPartyBarrier()
    {
        using var rig = new RotationRig(JobId.Pictomancer, 90, party: true);
        rig.Press(TemperaCoat, after: 0.6f);
        rig.Press(TemperaGrassa, after: 0.6f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(TemperaCoatStatus), Is.False);
            Assert.That(rig.Has(TemperaGrassaStatus), Is.True);
            Assert.That(rig.Others.All(m => m.HasStatus(TemperaGrassaStatus)), Is.True);
            Assert.That(rig.Recast(TemperaCoat).Elapsed, Is.EqualTo(1.2f).Within(0.1f));
        });
    }

    [Test]
    public void ATemperaCoatUsedUpGivesBackSixtySecondsOfItsRecast()
    {
        using var rig = new RotationRig(JobId.Pictomancer, 90);
        rig.Press(TemperaCoat, after: 0.6f);
        Mitigation.SpendShields(rig.Player);
        rig.Wait(0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(TemperaCoatStatus), Is.False);
            Assert.That(rig.Recast(TemperaCoat).Elapsed, Is.EqualTo(60.7f).Within(0.1f));
        });
    }

    [Test]
    public void ATemperaGrassaUsedUpGivesBackThirtySeconds()
    {
        using var rig = new RotationRig(JobId.Pictomancer, 90);
        rig.Press(TemperaCoat, after: 0.6f);
        rig.Press(TemperaGrassa, after: 0.6f);
        Mitigation.SpendShields(rig.Player);
        rig.Wait(0.1f);
        Assert.That(rig.Recast(TemperaCoat).Elapsed, Is.EqualTo(31.3f).Within(0.1f));
    }

    [Test]
    public void ATemperaCoatThatRunsOutGivesNothingBack()
    {
        using var rig = new RotationRig(JobId.Pictomancer, 90);
        rig.Press(TemperaCoat, after: 11f);
        Assert.That(rig.Recast(TemperaCoat).Elapsed, Is.EqualTo(11f).Within(0.1f));
    }

    // Their MP is sheet cost type 92/96, not plain MP.
    [Test]
    public void TheHueSpellsSpendTheirMp()
    {
        using var rig = new RotationRig(JobId.Pictomancer, 100);
        rig.Client.Cost = id => Natives.Data.Action(id) is { PrimaryCostType: 92 or 96 } row ? row.PrimaryCostValue * 100u : 0u;
        rig.Press(FireInRed, after: 0f);
        Assert.That(rig.Mana, Is.EqualTo(10000 - 300));
    }

    // Enhanced Artistry (80) is what makes them paint; a PCT synced to 70 builds none.
    [TestCase((byte)70, 0)]
    [TestCase((byte)80, 2)]
    [TestCase((byte)100, 2)]
    public void WaterAndThunderPaintFromLevel80(byte level, int paint)
    {
        using var rig = new RotationRig(JobId.Pictomancer, level);
        rig.Press(WaterInBlue);
        rig.Press(ThunderInMagenta);
        Assert.Multiple(() =>
        {
            Assert.That((int)rig.Gauge.Pictomancer.Paint, Is.EqualTo(paint));
            Assert.That((int)rig.Gauge.Pictomancer.PalleteGauge, Is.EqualTo(25));
        });
    }

    // Its heal on the party comes a moment after the hit.
    [Test]
    public void StarPrismHealsTheParty()
    {
        const uint starPrism = 34681, starPrismHeal = 34682;
        using var rig = new RotationRig(JobId.Pictomancer, 100, party: true);
        rig.Player.AddStatus(Starstruck, 20f);
        var healed = new HashSet<ulong>();
        ((FakeBattleChara)rig.Fake.BattleCharas.LocalPlayer).EffectReceived += e =>
        {
            if (e.ActionId == starPrismHeal) healed.UnionWith((e.Targets ?? []).Where(t => (t.Effects ?? []).Any(x => x.Type == 0x04 && x.Value > 0)).Select(t => (ulong)t.Id));
        };
        rig.Press(starPrism, after: 1f);
        var early = healed.Count;
        rig.Wait(0.5f);
        Assert.Multiple(() =>
        {
            Assert.That(early, Is.EqualTo(0));
            Assert.That(healed, Has.Count.EqualTo(8));
        });
    }

    // Rainbow Bright's time is its own thirty seconds, whichever spell brings it.
    [Test]
    public void RainbowBrightLastsThirtySeconds()
    {
        using var rig = new RotationRig(JobId.Pictomancer, 100);
        rig.Press(StarryMuse, after: 0.6f);
        for (var i = 0; i < 4; i++) rig.Press(FireInRed);
        float? from = null, until = null;
        rig.Watch(() =>
        {
            if (from is null && rig.Has(RainbowBright)) from = rig.Time;
            if (from is not null && until is null && !rig.Has(RainbowBright)) until = rig.Time;
        });
        rig.Press(FireInRed, after: 35f);
        Assert.That(until - from, Is.EqualTo(30f).Within(0.1f));
    }
}
