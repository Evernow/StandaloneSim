using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// Black Mage at the ultimate sync levels: the 7.2+ elemental gauge (no element timer, EnochianTimer as the
// Polyglot countdown), Thunderhead and the Paradox marker on aspect changes, hearts, Astral Soul, the MP the
// gauge moves, the Thunder DoTs and Ley Lines' circle.
public class BlackMageRotationTests
{
    private const uint Fire = 141, Blizzard = 142, FireIII = 152, BlizzardIII = 154, FireIV = 3577, BlizzardIV = 3576;
    private const uint HighFireII = 25794, Flare = 162, Despair = 16505, FlareStar = 36989, Paradox = 25797;
    private const uint UmbralSoul = 16506, Transpose = 149, Manafont = 158, Amplifier = 25796, Foul = 7422;
    private const uint ThunderIII = 153, HighThunder = 36986, LeyLines = 3573, Manaward = 157;
    private const uint Triplecast = 7421, Swiftcast = 7561, LucidDreaming = 7562;
    private const ushort Firestarter = 165, Thunderhead = 3870, ThunderIIIDot = 163, HighThunderDot = 3871;
    private const ushort LeyLinesStatus = 737, CircleOfPower = 738, ManawardStatus = 168, TriplecastStatus = 1211, SwiftcastStatus = 167;

    private static uint SheetMp(uint id) => Natives.Data.Action(id) is { PrimaryCostType: 3 } row ? row.PrimaryCostValue * 100u : 0u;

    [TestCase((byte)70)]
    [TestCase((byte)100)]
    public void AstralFireAndThunderheadLastUntilReplaced(byte level)
    {
        using var rig = new RotationRig(JobId.BlackMage, level);
        rig.Press(FireIII);
        rig.Wait(40f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.BlackMage.ElementStance, Is.EqualTo(3));
            Assert.That(rig.Has(Thunderhead), Is.True);
            Assert.That(rig.Status(Thunderhead)?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
        });
    }

    [Test]
    public void AFireSpellCastInAstralFireGrantsNoThunderhead()
    {
        using var rig = new RotationRig(JobId.BlackMage, 90);
        rig.Press(FireIII);
        rig.Press(ThunderIII);
        rig.Press(FireIII);
        Assert.That(rig.Has(Thunderhead), Is.False);
    }

    [Test]
    public void HighFireIIOutOfUmbralIceGrantsThunderhead()
    {
        using var rig = new RotationRig(JobId.BlackMage, 90);
        rig.Press(BlizzardIII);
        rig.Press(ThunderIII);
        rig.Press(HighFireII);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.BlackMage.ElementStance, Is.EqualTo(3));
            Assert.That(rig.Has(Thunderhead), Is.True);
        });
    }

    [TestCase((byte)70, ThunderIII, ThunderIIIDot, 27f)]
    [TestCase((byte)80, ThunderIII, ThunderIIIDot, 27f)]
    [TestCase((byte)90, ThunderIII, ThunderIIIDot, 27f)]
    [TestCase((byte)100, HighThunder, HighThunderDot, 30f)]
    public void ThunderLeavesThePlayersDotOnTheTarget(byte level, uint thunder, ushort dot, float seconds)
    {
        using var rig = new RotationRig(JobId.BlackMage, level);
        rig.Press(FireIII);
        rig.Press(thunder, after: 0.1f);
        var status = rig.DummyStatus(dot);
        Assert.Multiple(() =>
        {
            Assert.That(status?.RemainingTime, Is.EqualTo(seconds).Within(0.2f));
            Assert.That(status?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
            Assert.That(rig.Has(Thunderhead), Is.False);
        });
    }

    [Test]
    public void ANewThunderReplacesThePlayersOldOne()
    {
        using var rig = new RotationRig(JobId.BlackMage, 100);
        rig.Press(FireIII);
        rig.Press(ThunderIII);
        rig.Press(BlizzardIII);
        rig.Press(HighThunder);
        Assert.Multiple(() =>
        {
            Assert.That(rig.DummyStatus(HighThunderDot), Is.Not.Null);
            Assert.That(rig.DummyStatus(ThunderIIIDot), Is.Null);
        });
    }

    [TestCase((byte)70, 1)]
    [TestCase((byte)80, 2)]
    [TestCase((byte)90, 2)]
    [TestCase((byte)100, 3)]
    public void PolyglotFillsEveryThirtySecondsOfEnochianUpToTheLevelsCap(byte level, int cap)
    {
        using var rig = new RotationRig(JobId.BlackMage, level);
        rig.Press(FireIII, after: 0f);
        rig.Wait(10f);
        var timer = rig.Gauge.BlackMage.EnochianTimer;
        rig.Wait(100f);
        Assert.Multiple(() =>
        {
            // The element comes half a second before the cast bar ends.
            Assert.That(timer, Is.EqualTo(19500).Within(100));
            Assert.That(rig.Gauge.BlackMage.PolyglotStacks, Is.EqualTo(cap));
        });
    }

    [Test]
    public void NoPolyglotWithoutAnElement()
    {
        using var rig = new RotationRig(JobId.BlackMage, 100);
        rig.Wait(65f);
        Assert.That(rig.Gauge.BlackMage.PolyglotStacks, Is.EqualTo(0));
    }

    [TestCase((byte)90, 2)]
    [TestCase((byte)100, 3)]
    public void AmplifierStopsAtThePolyglotCap(byte level, int cap)
    {
        using var rig = new RotationRig(JobId.BlackMage, level);
        rig.Press(FireIII);
        for (var i = 0; i < 3; i++) rig.Press(Amplifier, after: 0.6f);
        Assert.That(rig.Gauge.BlackMage.PolyglotStacks, Is.EqualTo(cap));
    }

    [TestCase((byte)80, false)]
    [TestCase((byte)90, true)]
    [TestCase((byte)100, true)]
    public void LeavingAstralFireIIIArmsParadoxFromLevel90(byte level, bool armed)
    {
        using var rig = new RotationRig(JobId.BlackMage, level);
        rig.Press(FireIII);
        rig.Press(BlizzardIII);
        Assert.That(rig.Gauge.BlackMage.ParadoxActive, Is.EqualTo(armed));
    }

    // Reaching Umbral Ice III with 3 hearts arms nothing; swapping out of it does.
    [Test]
    public void ParadoxArmsOnTheSwapOutOfAFullUmbralIce()
    {
        using var rig = new RotationRig(JobId.BlackMage, 90);
        rig.Press(BlizzardIII);
        rig.Press(BlizzardIV);
        var armedInIce = rig.Gauge.BlackMage.ParadoxActive;
        rig.Press(FireIII);
        Assert.Multiple(() =>
        {
            Assert.That(armedInIce, Is.False);
            Assert.That(rig.Gauge.BlackMage.ParadoxActive, Is.True);
        });
    }

    [Test]
    public void ParadoxInAstralFireGrantsAFirestarterThatNeverExpires()
    {
        using var rig = new RotationRig(JobId.BlackMage, 90);
        rig.Press(BlizzardIII);
        rig.Press(BlizzardIV);
        rig.Press(FireIII);
        rig.Press(Paradox);
        rig.Wait(40f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.BlackMage.ParadoxActive, Is.False);
            Assert.That(rig.Has(Firestarter), Is.True);
        });
    }

    [Test]
    public void ParadoxInUmbralIceGrantsNoFirestarter()
    {
        using var rig = new RotationRig(JobId.BlackMage, 90);
        rig.Press(FireIII);
        rig.Press(BlizzardIII);
        rig.Press(Paradox);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.BlackMage.ParadoxActive, Is.False);
            Assert.That(rig.Has(Firestarter), Is.False);
            Assert.That(rig.Gauge.BlackMage.ElementStance, Is.EqualTo(-3));
        });
    }

    [TestCase((byte)80, false)]
    [TestCase((byte)90, true)]
    public void ManafontRefillsMpAndArmsParadoxFromLevel90(byte level, bool armed)
    {
        using var rig = new RotationRig(JobId.BlackMage, level);
        rig.Press(FireIII);
        var spent = rig.Mana;
        rig.Press(Manafont, after: 0.6f);
        Assert.Multiple(() =>
        {
            Assert.That(spent, Is.LessThan(10000));
            Assert.That(rig.Mana, Is.EqualTo(10000));
            Assert.That(rig.Gauge.BlackMage.UmbralHearts, Is.EqualTo(3));
            Assert.That(rig.Gauge.BlackMage.ParadoxActive, Is.EqualTo(armed));
        });
    }

    [Test]
    public void FireIVAndAstralFireFireIIISpendAHeartEach()
    {
        using var rig = new RotationRig(JobId.BlackMage, 90);
        rig.Press(BlizzardIII);
        rig.Press(BlizzardIV);
        rig.Press(FireIII);
        var afterSwap = rig.Gauge.BlackMage.UmbralHearts;
        rig.Press(FireIV);
        var afterFireIV = rig.Gauge.BlackMage.UmbralHearts;
        rig.Press(FireIII);
        Assert.Multiple(() =>
        {
            Assert.That(afterSwap, Is.EqualTo(3));
            Assert.That(afterFireIV, Is.EqualTo(2));
            Assert.That(rig.Gauge.BlackMage.UmbralHearts, Is.EqualTo(1));
        });
    }

    [Test]
    public void AstralSoulEndsWithAstralFire()
    {
        using var rig = new RotationRig(JobId.BlackMage, 100);
        rig.Press(FireIII);
        rig.Press(FireIV);
        rig.Press(FireIV);
        var built = rig.Gauge.BlackMage.AstralSoulStacks;
        rig.Press(BlizzardIII);
        Assert.Multiple(() =>
        {
            Assert.That(built, Is.EqualTo(2));
            Assert.That(rig.Gauge.BlackMage.AstralSoulStacks, Is.EqualTo(0));
        });
    }

    [Test]
    public void FlareFillsThreeAstralSoulAndFlareStarSpendsThemAll()
    {
        using var rig = new RotationRig(JobId.BlackMage, 100);
        rig.Press(FireIII);
        rig.Press(Flare);
        rig.Press(Manafont, after: 0.6f);
        rig.Press(Flare);
        var full = rig.Gauge.BlackMage.AstralSoulStacks;
        rig.Press(FlareStar);
        Assert.Multiple(() =>
        {
            Assert.That(full, Is.EqualTo(6));
            Assert.That(rig.Gauge.BlackMage.AstralSoulStacks, Is.EqualTo(0));
        });
    }

    [Test]
    public void AnIceSpellRestoresByTheIceItWasCastIn()
    {
        using var rig = new RotationRig(JobId.BlackMage, 100);
        rig.Client.Cost = id => id == FireIII ? 8000u : 0u;
        rig.Press(FireIII);
        rig.Press(BlizzardIII);
        var outOfFire = rig.Mana;
        rig.Press(BlizzardIV);
        Assert.Multiple(() =>
        {
            Assert.That(outOfFire, Is.EqualTo(2000), "nothing out of Astral Fire");
            Assert.That(rig.Mana, Is.EqualTo(10000));
        });
    }

    [TestCase((byte)70)]
    [TestCase((byte)100)]
    public void UmbralSoulInCombatAddsAStackAHeartAndItsMp(byte level)
    {
        using var rig = new RotationRig(JobId.BlackMage, level);
        rig.Game.World.Party.SetInCombat(true);
        rig.Client.Cost = id => id == FireIII ? 4000u : SheetMp(id);
        rig.Press(FireIII);
        rig.Press(FireIII);
        rig.Press(Transpose, after: 0.6f);
        var before = rig.Mana;
        rig.Press(UmbralSoul, after: 0.05f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.BlackMage.ElementStance, Is.EqualTo(-2));
            Assert.That(rig.Gauge.BlackMage.UmbralHearts, Is.EqualTo(1));
            Assert.That(rig.Mana, Is.EqualTo(before + 2500), "the first stack's, not the one it leaves");
        });
    }

    [Test]
    public void UmbralSoulOutOfCombatFillsTheStanceTheHeartsAndTheMp()
    {
        using var rig = new RotationRig(JobId.BlackMage, 90);
        rig.Press(FireIII);
        rig.Press(Transpose, after: 0.6f);
        rig.Press(UmbralSoul);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.BlackMage.ElementStance, Is.EqualTo(-3));
            Assert.That(rig.Gauge.BlackMage.UmbralHearts, Is.EqualTo(3));
            Assert.That(rig.Mana, Is.EqualTo(10000));
        });
    }

    [Test]
    public void AstralFireStopsAllMpRegenLucidDreamingIncluded()
    {
        using var rig = new RotationRig(JobId.BlackMage, 100);
        rig.Game.World.Party.SetInCombat(true);
        rig.Press(FireIII);
        rig.Press(LucidDreaming, after: 0.6f);
        var spent = rig.Mana;
        rig.Wait(9f);
        Assert.Multiple(() =>
        {
            Assert.That(spent, Is.LessThan(10000));
            Assert.That(rig.Mana, Is.EqualTo(spent));
        });
    }

    [Test]
    public void FlareWithHeartsKeeps34PercentOfTheMpAndDespairTakesItAll()
    {
        using var rig = new RotationRig(JobId.BlackMage, 90);
        rig.Press(BlizzardIII);
        rig.Press(BlizzardIV);
        rig.Press(FireIII);
        var before = (int)rig.Mana;
        rig.Press(Flare);
        var afterFlare = (int)rig.Mana;
        var hearts = rig.Gauge.BlackMage.UmbralHearts;
        rig.Press(Despair);
        Assert.Multiple(() =>
        {
            Assert.That(afterFlare, Is.EqualTo(before * 34 / 100).Within(1));
            Assert.That(hearts, Is.EqualTo(0));
            Assert.That(rig.Mana, Is.EqualTo(0));
        });
    }

    // "Grants Astral Fire or removes Umbral Ice", and the reverse for Blizzard.
    [Test]
    public void FireInUmbralIceAndBlizzardInAstralFireEndTheElement()
    {
        using var rig = new RotationRig(JobId.BlackMage, 90);
        rig.Press(BlizzardIII);
        rig.Press(Fire);
        var afterFire = rig.Gauge.BlackMage.ElementStance;
        rig.Press(FireIII);
        rig.Press(Blizzard);
        Assert.Multiple(() =>
        {
            Assert.That(afterFire, Is.EqualTo(0));
            Assert.That(rig.Gauge.BlackMage.ElementStance, Is.EqualTo(0));
            Assert.That(rig.Gauge.BlackMage.EnochianActive, Is.False);
        });
    }

    [Test]
    public void LeyLinesGivesCircleOfPowerWhileStandingInIt()
    {
        using var rig = new RotationRig(JobId.BlackMage, 90);
        rig.Press(LeyLines, after: 0.4f);
        Assert.That(rig.Has(CircleOfPower), Is.False, "half a second after the press");
        rig.Wait(0.2f);
        var inCircle = rig.Has(CircleOfPower);
        rig.Wait(20f);
        Assert.Multiple(() =>
        {
            Assert.That(inCircle, Is.True);
            Assert.That(rig.Has(LeyLinesStatus), Is.False);
            Assert.That(rig.Has(CircleOfPower), Is.False);
        });
    }

    [Test]
    public void LeyLinesDrawsItsCircleWhereItWasLaid([Values(70, 80, 90, 100)] int level)
    {
        using var rig = new RotationRig(JobId.BlackMage, (byte)level);
        var at = rig.Player.Position;
        rig.Press(LeyLines, after: 0.6f);
        var early = rig.Circles.Count();
        rig.Player.SetPosition(new Placement(at + new Vector3(8f, 0f, 0f), 0f));
        rig.Wait(0.2f);
        var drawn = rig.Circles.Select(c => (c.AreaId, c.Radius, c.Placement.Position)).ToList();
        rig.Wait(19f);
        var lasting = rig.Circles.Count();
        rig.Wait(1.5f);
        Assert.Multiple(() =>
        {
            Assert.That(early, Is.EqualTo(0));
            Assert.That(drawn, Is.EqualTo(new[] { (0x179u, 3f, at) }));
            Assert.That(lasting, Is.EqualTo(1));
            Assert.That(rig.Circles, Is.Empty);
        });
    }

    // In real play the old circle stays drawn too, until Ley Lines ends.
    [Test]
    public void RetraceDrawsTheCircleAtTheNewPlace()
    {
        using var rig = new RotationRig(JobId.BlackMage, 100);
        var laid = rig.Player.Position;
        rig.Press(LeyLines, after: 5f);
        var there = rig.Player.Position + new Vector3(8f, 0f, 0f);
        rig.Player.SetPosition(new Placement(there, 0f));
        rig.Wait(0.1f);
        var left = rig.Has(CircleOfPower);
        rig.Press(36988, after: 1f);
        var moved = rig.Has(CircleOfPower);
        var drawn = rig.Circles.Select(c => c.Placement.Position).ToList();
        rig.Wait(15f);
        Assert.Multiple(() =>
        {
            Assert.That(left, Is.False);
            Assert.That(moved, Is.True);
            Assert.That(drawn, Is.EquivalentTo(new[] { laid, there }));
            Assert.That(rig.Circles, Is.Empty);
        });
    }

    [Test]
    public void AnotherRunStartsWithNoCircle()
    {
        using var rig = new RotationRig(JobId.BlackMage, 90);
        rig.Press(LeyLines, after: 2f);
        Assume.That(rig.Circles.Count(), Is.EqualTo(1));
        rig.Module.OnScenarioStart();
        Assert.That(rig.Circles, Is.Empty);
    }

    [Test]
    public void ManawardShowsItsBarrier()
    {
        using var rig = new RotationRig(JobId.BlackMage, 90);
        rig.Press(Manaward, after: 0.1f);
        Assert.That(rig.Remaining(ManawardStatus), Is.EqualTo(20f).Within(0.2f));
    }

    [TestCase((byte)90, 2)]
    [TestCase((byte)100, 3)]
    public void DespairSpendsTriplecastOnlyWhileItHasACast(byte level, int left)
    {
        using var rig = new RotationRig(JobId.BlackMage, level);
        rig.Press(FireIII);
        rig.Press(Triplecast, after: 0.6f);
        rig.Press(Despair);
        Assert.That(rig.Stacks(TriplecastStatus), Is.EqualTo(left));
    }

    [Test]
    public void SwiftcastGoesBeforeTriplecast()
    {
        using var rig = new RotationRig(JobId.BlackMage, 100);
        rig.Press(Triplecast, after: 1f);
        rig.Press(Swiftcast, after: 0.7f);
        rig.Press(FireIII);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(SwiftcastStatus), Is.False);
            Assert.That(rig.Stacks(TriplecastStatus), Is.EqualTo(3));
        });
    }

    [TestCase((byte)70, false)]
    [TestCase((byte)80, true)]
    public void FoulSpendsSwiftcastOnlyBelowEnhancedFoul(byte level, bool kept)
    {
        using var rig = new RotationRig(JobId.BlackMage, level);
        rig.Press(FireIII);
        rig.Press(Swiftcast, after: 0.6f);
        rig.Press(Foul);
        Assert.That(rig.Has(SwiftcastStatus), Is.EqualTo(kept));
    }

    // The Balance's level 100 opener, from a Fire III precast: the gauge and the procs it walks through.
    [Test]
    public void TheLevel100OpenerWalksTheGauge()
    {
        using var rig = new RotationRig(JobId.BlackMage, 100);
        rig.Game.World.Party.SetInCombat(true);
        rig.Press(FireIII);
        rig.Press(HighThunder);
        rig.Press(FireIV);
        rig.Press(FireIV);
        rig.Press(FireIV);
        rig.Press(FireIV);
        rig.Press(Manafont, after: 0.6f);
        var afterManafont = (rig.Gauge.BlackMage.ParadoxActive, rig.Has(Thunderhead), (int)rig.Gauge.BlackMage.UmbralHearts);
        rig.Press(FireIV);
        rig.Press(FireIV);
        rig.Press(FlareStar);
        rig.Press(Paradox);
        var firestarter = rig.Has(Firestarter);
        rig.Press(Despair);
        rig.Press(Transpose, after: 0.6f);
        Assert.Multiple(() =>
        {
            Assert.That(afterManafont, Is.EqualTo((true, true, 3)));
            Assert.That(firestarter, Is.True);
            Assert.That(rig.Gauge.BlackMage.ElementStance, Is.EqualTo(-1));
            Assert.That(rig.Gauge.BlackMage.ParadoxActive, Is.True);
            Assert.That(rig.Gauge.BlackMage.AstralSoulStacks, Is.EqualTo(0));
            Assert.That(rig.DummyStatus(HighThunderDot)?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
        });
    }
}
