using AnoMech.Core.UserActions;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Tests;

// Monk at the ultimate sync levels: chakra from crits and Brotherhood, the Brotherhood cap, forms and
// Perfect Balance, the Blitz window, Six-sided Star, Meditation, and the party buffs.
public class MonkRotationTests
{
    private const uint Bootshine = 53, TrueStrike = 54, SnapPunch = 56, TwinSnakes = 61, Demolish = 66, DragonKick = 74;
    private const uint LeapingOpo = 36945, RisingRaptor = 36946, PouncingCoeurl = 36947;
    private const uint PerfectBalance = 69, FormShift = 4262, Brotherhood = 7396, Mantra = 65, RiddleOfEarth = 7394;
    private const uint SixSidedStar = 16476, ForbiddenChakra = 3547, ForbiddenMeditation = 36942, EnlightenedMeditation = 36943;
    private const uint ElixirBurst = 36948, RisingPhoenix = 25768, WindsReply = 36949, FiresReply = 36950;
    private const ushort OpoForm = 107, RaptorForm = 108, CoeurlForm = 109, PerfectBalanceStatus = 110, FormlessFist = 2513;
    private const ushort BrotherhoodStatus = 1185, MeditativeBrotherhood = 1182, MantraStatus = 102;
    private const ushort RiddleOfEarthStatus = 1179, EarthsRumination = 3841, SixSidedStarStatus = 2514;

    private static int Chakra(RotationRig rig) => rig.Gauge.Monk.Chakra;

    private static int Fury(RotationRig rig, int shift) => (rig.Gauge.Monk.BeastChakraStacks >> shift) & 3;

    // The chakra one press opened.
    private static int Opened(RotationRig rig, uint actionId, float lands = 0.1f)
    {
        var before = Chakra(rig);
        rig.Press(actionId, after: lands);
        return Chakra(rig) - before;
    }

    // A monk without what the pull starts with.
    private static RotationRig Bare(byte level, bool party = false)
    {
        var rig = new RotationRig(JobId.Monk, level, party);
        rig.StatusOff(FormlessFist);
        rig.Press(ForbiddenChakra, after: 0.1f);
        Assume.That((Chakra(rig), rig.Has(FormlessFist)), Is.EqualTo((0, false)));
        return rig;
    }

    [Test]
    public void ThePullStartsWithFormlessFistAndFiveChakra([Values(70, 80, 90, 100)] int level)
    {
        using var rig = new RotationRig(JobId.Monk, (byte)level);
        var (chakra, formless) = (Chakra(rig), rig.Remaining(FormlessFist));
        rig.Press(DragonKick, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(chakra, Is.EqualTo(5));
            Assert.That(formless, Is.EqualTo(30f).Within(0.2f));
            Assert.That(rig.Has(FormlessFist), Is.False);
            Assert.That(Fury(rig, 0), Is.EqualTo(1), "Dragon Kick had its form bonus");
        });
    }

    // The Opo-opo Form Bonus guarantees the crit, and from 74 every crit opens a chakra.
    [TestCase((byte)80, Bootshine)]
    [TestCase((byte)90, Bootshine)]
    [TestCase((byte)100, LeapingOpo)]
    public void AnOpoFormBootshineAlwaysOpensAChakra(byte level, uint bootshine)
    {
        using var rig = new RotationRig(JobId.Monk, level);
        for (var k = 0; k < 6; k++)
        {
            rig.Press(PouncingCoeurlAt(level), after: 0.1f);   // → opo-opo form
            if (Chakra(rig) >= 5) rig.Press(ForbiddenChakra, after: 0.1f);
            Assert.That(Opened(rig, bootshine), Is.EqualTo(1), $"press {k}");
        }
    }

    private static uint PouncingCoeurlAt(byte level) => level >= 92 ? PouncingCoeurl : SnapPunch;

    // Deep Meditation at 70: a crit opens a chakra 80% of the time.
    [Test]
    public void AtLevel70AGuaranteedCritOpensAChakraFourTimesInFive()
    {
        using var rig = Bare(70);
        int samples = 0, opened = 0;
        while (samples < 300)
        {
            rig.Press(SnapPunch, after: 0.05f);
            if (Chakra(rig) >= 5) rig.Press(ForbiddenChakra, after: 0.05f);
            opened += Opened(rig, Bootshine);
            samples++;
        }
        Assert.That(opened / (float)samples, Is.InRange(0.68f, 0.92f));
    }

    // A weaponskill without the bonus crits, and opens a chakra, only some of the time.
    [Test]
    public void ARolledCritOpensAChakraSomeOfTheTime()
    {
        using var rig = Bare(100);
        int opened = 0;
        const int samples = 300;
        for (var k = 0; k < samples; k++)
        {
            if (Chakra(rig) >= 5) rig.Press(ForbiddenChakra, after: 0.05f);
            opened += Opened(rig, TwinSnakes);
        }
        Assert.That(opened / (float)samples, Is.InRange(0.1f, 0.45f));
    }

    // Enhanced Brotherhood: from 88 every weaponskill under the monk's own Meditative Brotherhood opens one,
    // and Brotherhood lets the gauge hold ten.
    [TestCase((byte)90)]
    [TestCase((byte)100)]
    public void UnderBrotherhoodEveryWeaponskillOpensAChakraUpToTen(byte level)
    {
        using var rig = Bare(level);
        rig.Press(Brotherhood, after: 0f);
        var opened = new List<int>();
        for (var k = 0; k < 4; k++)
        {
            opened.Add(Opened(rig, DragonKick, lands: 1.7f));
            opened.Add(Opened(rig, TwinSnakes, lands: 1.7f));
            opened.Add(Opened(rig, Demolish, lands: 1.7f));
        }
        Assert.Multiple(() =>
        {
            Assert.That(opened.Take(5), Has.All.GreaterThanOrEqualTo(1));
            Assert.That(Chakra(rig), Is.EqualTo(10));
        });
    }

    // Below 88 the monk's own Meditative Brotherhood opens one a fifth of the time; Six-sided Star's crits
    // count for nothing, so all it opens is Brotherhood's.
    [Test]
    public void AtLevel80BrotherhoodOpensAChakraAFifthOfTheTime()
    {
        using var rig = Bare(80);
        int opened = 0;
        const int samples = 400;
        for (var k = 0; k < samples; k++)
        {
            rig.Press(Brotherhood, after: 0f);
            rig.Press(SixSidedStar, after: 1f);
            opened += Chakra(rig);
        }
        Assert.That(opened / (float)samples, Is.InRange(0.12f, 0.28f));
    }

    [Test]
    public void AtLevel90SixSidedStarUnderBrotherhoodLeavesOneChakra()
    {
        using var rig = Bare(90);
        rig.Press(ForbiddenMeditation, after: 0f);
        rig.Press(Brotherhood, after: 0f);
        rig.Press(SixSidedStar, after: 1f);
        Assert.That(Chakra(rig), Is.EqualTo(1));
    }

    [TestCase((byte)80)]
    [TestCase((byte)100)]
    public void SixSidedStarClosesEveryChakraAndSpeedsTheMonk(byte level)
    {
        using var rig = Bare(level);
        rig.Press(EnlightenedMeditation, after: 0f);
        Assume.That(Chakra(rig), Is.EqualTo(5));
        rig.Press(SixSidedStar, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(Chakra(rig), Is.EqualTo(0));
            Assert.That(rig.Remaining(SixSidedStarStatus), Is.EqualTo(5f).Within(0.2f));
            Assert.That(rig.Status(SixSidedStarStatus)?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
        });
    }

    // Opens all five chakra when used outside of combat; one in combat.
    [Test]
    public void MeditationOpensAllFiveOutOfCombatAndOneInCombat()
    {
        using var rig = Bare(70);
        rig.Press(ForbiddenMeditation, after: 0f);
        var outOfCombat = Chakra(rig);
        rig.Press(ForbiddenChakra, after: 0f);
        rig.Game.World.Party.SetInCombat(true);
        rig.Press(ForbiddenMeditation, after: 0f);
        Assert.Multiple(() =>
        {
            Assert.That(outOfCombat, Is.EqualTo(5));
            Assert.That(Chakra(rig), Is.EqualTo(1));
        });
    }

    // Out of combat it fills up under Brotherhood too, five at a press.
    [Test]
    public void MeditationOutOfCombatFillsBrotherhoodsExtraChakra()
    {
        using var rig = Bare(100);
        rig.Press(Brotherhood, after: 0.7f);
        rig.Press(ForbiddenMeditation, after: 0.1f);
        rig.Press(ForbiddenMeditation, after: 0.1f);
        Assert.That(Chakra(rig), Is.EqualTo(10));
    }

    // Brotherhood's own chakra comes with the hit, not with the press: Demolish takes 1.6 s to land.
    [Test]
    public void BrotherhoodsChakraComesAsTheHitLands()
    {
        using var rig = Bare(90);
        rig.Press(Brotherhood, after: 0.7f);
        rig.Player.AddStatus(CoeurlForm, 30f);
        for (var tries = 0; tries < 200; tries++)
        {
            var before = Chakra(rig);
            rig.Press(Demolish, after: 1f);
            // A crit opens its own at the press; look for one without.
            if (Chakra(rig) != before)
            {
                rig.Press(ForbiddenChakra, after: 1f);
                continue;
            }
            rig.Wait(1f);
            Assert.That(Chakra(rig), Is.EqualTo(before + 1));
            return;
        }
        Assert.Fail("every press crit");
    }

    // Perfect Balance keeps Formless Fist off.
    [TestCase(FormShift)]
    [TestCase(FiresReply)]
    public void PerfectBalanceKeepsFormlessFistOff(uint action)
    {
        using var rig = new RotationRig(JobId.Monk, 100);
        rig.Press(PerfectBalance, after: 0.7f);
        rig.Press(action, after: 0.7f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(FormlessFist), Is.False);
            Assert.That(rig.Stacks(PerfectBalanceStatus), Is.EqualTo(3));
        });
    }

    // Each party member under the monk's Meditative Brotherhood opens a chakra a fifth of their GCDs.
    [Test]
    public void BrotherhoodReachesThePartyWhoseHitsOpenChakra()
    {
        using var rig = Bare(100, party: true);
        rig.Press(Brotherhood, after: 0.1f);
        var others = rig.Others.ToList();
        Assert.Multiple(() =>
        {
            Assert.That(others, Has.Count.EqualTo(7));
            foreach (var member in others)
            {
                Assert.That(member.Proxy?.FindStatus(BrotherhoodStatus)?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
                Assert.That(member.Proxy?.FindStatus(MeditativeBrotherhood)?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
            }
        });
        // ~42 party GCDs in 15s, a fifth of them opening one: none at all is a 1-in-10,000 run.
        rig.Wait(15f);
        Assert.That(Chakra(rig), Is.GreaterThan(0));
    }

    [Test]
    public void ChakraPastFiveGoesWithBrotherhood()
    {
        using var rig = Bare(100);
        rig.Press(Brotherhood, after: 0f);
        for (var k = 0; k < 7; k++) rig.Press(Bootshine, after: 0.7f);
        var held = Chakra(rig);
        rig.Wait(21f);
        Assert.Multiple(() =>
        {
            Assert.That(held, Is.GreaterThan(5));
            Assert.That(rig.Has(BrotherhoodStatus), Is.False);
            Assert.That(Chakra(rig), Is.EqualTo(5));
        });
    }

    [Test]
    public void MantraReachesTheParty()
    {
        using var rig = new RotationRig(JobId.Monk, 70, party: true);
        rig.Press(Mantra, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(MantraStatus), Is.EqualTo(15f).Within(0.2f));
            Assert.That(rig.Others.Select(m => m.Proxy?.FindStatus(MantraStatus)?.SourceEntityId), Has.All.EqualTo(rig.PlayerEntityId));
        });
    }

    // "Opo-opo Form Bonus: Grants a stack of Opo-opo's Fury".
    [Test]
    public void DragonKickGrantsFuryOnlyWithTheOpoFormBonus()
    {
        using var rig = new RotationRig(JobId.Monk, 90);
        rig.Press(TrueStrike);   // → coeurl form
        rig.Press(DragonKick);
        var outOfForm = Fury(rig, 0);
        rig.Press(Demolish);     // → opo-opo form
        rig.Press(DragonKick);
        var inForm = Fury(rig, 0);
        rig.Press(Bootshine);
        Assert.Multiple(() =>
        {
            Assert.That(outOfForm, Is.EqualTo(0));
            Assert.That(inForm, Is.EqualTo(1));
            Assert.That(Fury(rig, 0), Is.EqualTo(0));
        });
    }

    [TestCase((byte)70)]
    [TestCase((byte)100)]
    public void TheFormsCycleAndFormlessFistIsSpentByAFormWeaponskill(byte level)
    {
        using var rig = Bare(level);
        rig.Press(FormShift);
        var formless = rig.Remaining(FormlessFist);
        rig.Press(DragonKick);
        var raptor = rig.Has(RaptorForm);
        var formlessAfter = rig.Has(FormlessFist);
        rig.Press(TwinSnakes);
        var coeurl = rig.Has(CoeurlForm) && !rig.Has(RaptorForm);
        rig.Press(Demolish);
        Assert.Multiple(() =>
        {
            Assert.That(formless, Is.EqualTo(30f).Within(0.2f));
            Assert.That(raptor && !formlessAfter, Is.True);
            Assert.That(coeurl, Is.True);
            Assert.That(rig.Remaining(OpoForm), Is.EqualTo(30f).Within(0.2f));
            Assert.That(Fury(rig, 0), Is.EqualTo(1));
            Assert.That(Fury(rig, 2), Is.EqualTo(1));
            Assert.That(Fury(rig, 4), Is.EqualTo(2));
        });
    }

    // Six-sided Star and the Replies are no form weaponskills: they leave the form and Perfect Balance alone.
    [Test]
    public void SixSidedStarKeepsTheFormAndPerfectBalance()
    {
        using var rig = new RotationRig(JobId.Monk, 100);
        rig.Press(Demolish);
        rig.Press(SixSidedStar);
        var form = rig.Has(OpoForm);
        rig.Game.World.Party.SetInCombat(true);
        rig.Press(PerfectBalance, after: 0f);
        rig.Press(SixSidedStar);
        rig.Press(WindsReply);
        Assert.Multiple(() =>
        {
            Assert.That(form, Is.True);
            Assert.That(rig.Stacks(PerfectBalanceStatus), Is.EqualTo(3));
        });
    }

    // Under Perfect Balance a form weaponskill opens the Beast Chakra of the form it changes to and changes
    // no form.
    [TestCase((byte)70)]
    [TestCase((byte)90)]
    public void PerfectBalanceOpensBeastChakraAndHoldsNoForm(byte level)
    {
        using var rig = new RotationRig(JobId.Monk, level);
        rig.Game.World.Party.SetInCombat(true);
        rig.Press(Bootshine);    // → raptor form
        rig.Press(PerfectBalance, after: 0f);
        rig.Press(Demolish);
        var stacks = rig.Stacks(PerfectBalanceStatus);
        var formHeld = rig.Has(OpoForm) || rig.Has(RaptorForm) || rig.Has(CoeurlForm);
        rig.Press(TrueStrike);
        rig.Press(Bootshine);
        var gauge = rig.Gauge.Monk;
        Assert.Multiple(() =>
        {
            Assert.That(stacks, Is.EqualTo(2));
            Assert.That(formHeld, Is.False);
            Assert.That(rig.Has(PerfectBalanceStatus), Is.False);
            Assert.That(rig.Has(OpoForm) || rig.Has(RaptorForm) || rig.Has(CoeurlForm), Is.False);
            Assert.That(new[] { gauge.BeastChakra1, gauge.BeastChakra2, gauge.BeastChakra3 },
                Is.EqualTo(new[] { BeastChakraType.Coeurl, BeastChakraType.Raptor, BeastChakraType.OpoOpo }));
            // The window opens with the third.
            Assert.That(gauge.BlitzTimeRemaining, Is.EqualTo(20000 - 2500).Within(100));
        });
    }

    [Test]
    public void PerfectBalanceThatRunsOutBeforeTheThirdBeastChakraClosesTheOthers()
    {
        using var rig = new RotationRig(JobId.Monk, 90);
        rig.Game.World.Party.SetInCombat(true);
        rig.Press(PerfectBalance, after: 0f);
        rig.Press(Bootshine);
        var during = rig.Gauge.Monk.BeastChakra1;
        rig.Wait(19f);
        var gauge = rig.Gauge.Monk;
        Assert.Multiple(() =>
        {
            Assert.That(during, Is.EqualTo(BeastChakraType.OpoOpo));
            Assert.That(gauge.BeastChakra1, Is.EqualTo(BeastChakraType.None));
            Assert.That(gauge.BlitzTimeRemaining, Is.EqualTo(0));
        });
    }

    // The level-100 opener's Blitz half: Dragon Kick, Perfect Balance, three opo GCDs, Elixir Burst; then
    // Riddle of Fire's Fire's Reply hands Formless Fist back.
    [Test]
    public void Level100OpenerOpensLunarThenSolar()
    {
        using var rig = new RotationRig(JobId.Monk, 100);
        rig.Press(FormShift);
        rig.Game.World.Party.SetInCombat(true);
        rig.Press(DragonKick);
        rig.Press(PerfectBalance, after: 0f);
        rig.Press(LeapingOpo);
        rig.Press(DragonKick);
        rig.Press(LeapingOpo);
        rig.Press(ElixirBurst);
        var lunar = rig.Gauge.Monk.Nadi;
        var formless = rig.Has(FormlessFist);
        rig.Press(LeapingOpo);
        rig.Press(PerfectBalance, after: 0f);
        rig.Press(TwinSnakes);
        rig.Press(Demolish);
        rig.Press(LeapingOpo);
        rig.Press(RisingPhoenix);
        var gauge = rig.Gauge.Monk;
        Assert.Multiple(() =>
        {
            Assert.That(lunar, Is.EqualTo(NadiFlags.Lunar));
            Assert.That(formless, Is.True);
            Assert.That(gauge.Nadi, Is.EqualTo(NadiFlags.Lunar | NadiFlags.Solar));
            Assert.That(gauge.BeastChakra1, Is.EqualTo(BeastChakraType.None));
            Assert.That(rig.Has(FormlessFist), Is.True);
        });
    }

    // The forms, Perfect Balance and Formless Fist share one exclusion group (Status sheet 31): one shows.
    [Test]
    public void FiresReplyGrantsFormlessFistInPlaceOfTheForm()
    {
        using var rig = Bare(100);
        rig.Press(Bootshine);
        rig.Press(FiresReply);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(FormlessFist), Is.EqualTo(30f).Within(0.2f));
            Assert.That(rig.Has(RaptorForm), Is.False);
        });
    }

    [Test]
    public void RiddleOfEarthCutsDamageTakenForTenSeconds()
    {
        using var rig = new RotationRig(JobId.Monk, 70);
        rig.Press(RiddleOfEarth, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(RiddleOfEarthStatus), Is.EqualTo(10f).Within(0.2f));
            Assert.That(rig.Remaining(EarthsRumination), Is.EqualTo(30f).Within(0.2f));
            // A hit 1.25x the monk's max HP is survived: 20% off.
            Assert.That(Mitigation.Effective([RiddleOfEarthStatus], new AnoMech.Core.EnemyActions.DamageType(1, 7)), Is.EqualTo(0.20f).Within(1e-5f));
        });
    }
}
