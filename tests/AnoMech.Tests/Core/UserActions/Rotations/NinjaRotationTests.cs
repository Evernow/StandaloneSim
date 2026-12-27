using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// Ninja at the ultimate sync levels: the mudra and Ten Chi Jin params the plugins decode, a broken mudra,
// the trait gates (Goka / Hyosho, Raiju Ready, Shukiho, Meisui), Raiju Ready's end, Bunshin's shadow, Hide,
// Doton, Shukuchi's reset and the target debuffs.
public class NinjaRotationTests
{
    private const uint SpinningEdge = 2240, GustSlash = 2242, AeolianEdge = 2255, ArmorCrush = 3563, ThrowingDagger = 2247;
    private const uint Ten = 2259, Chi = 2261, Jin = 2263, Ninjutsu = 2260, Kassatsu = 2264, TenChiJin = 7403;
    private const uint FumaShuriken = 2265, Katon = 2266, Raiton = 2267, Hyoton = 2268, Huton = 2269, Doton = 2270, Suiton = 2271;
    private const uint RabbitMedium = 2272, GokaMekkyaku = 16491, HyoshoRanryu = 16492, TenMudra = 18805, ChiMudra = 18806;
    private const uint ForkedRaiju = 25777, PhantomKamaitachi = 25774, Bunshin = 16493, Meisui = 16489, Dokumori = 36957;
    private const uint TrickAttack = 2258, KunaisBane = 36958, Hide = 2245, ShadeShift = 2241, Shukuchi = 2262, Sprint = 3;
    private const ushort Mudra = 496, KassatsuStatus = 497, TenChiJinStatus = 1186, RaijuReady = 2690, BunshinStatus = 1954, MeisuiStatus = 2689;
    private const ushort ShadowWalker = 3848, Hidden = 614, DotonStatus = 501, ShadeShiftStatus = 488;
    private const ushort TrickAttackStatus = 3254, KunaisBaneStatus = 3906, DokumoriStatus = 3849, PhantomKamaitachiReady = 2723;

    private const uint DeathBlossom = 2254, HakkeMujinsatsu = 16488, HollowNozuchi = 25776;

    private static int Ninki(RotationRig rig) => rig.Gauge.Ninja.Ninki;

    // The ids the client was told it executed, from the replayed action effects.
    private static List<uint> Executed(RotationRig rig)
    {
        var ids = new List<uint>();
        ((FakeBattleChara)rig.Fake.BattleCharas.LocalPlayer).EffectReceived += e => ids.Add(e.ActionId);
        return ids;
    }

    // What the client, and a plugin asking it, makes of the button now: its own replacement, then the module's.
    private static uint Shown(RotationRig rig, uint id)
    {
        var native = rig.Client.AdjustedActionId(id);
        return Natives.PlayerInput.AdjustActionId?.Invoke(native) ?? native;
    }

    // Two bits a sign in press order (Ten 1, Chi 2, Jin 3), as the client decodes Mudra's param; later
    // signs keep the first's 6 s.
    [Test]
    public void EachMudraShowsTheSignsSoFarInMudrasParam()
    {
        using var rig = new RotationRig(JobId.Ninja, 100);
        var shown = new List<int>();
        var left = new List<float>();
        foreach (var sign in new[] { Ten, Chi, Jin })
        {
            rig.Press(sign, after: 0f);
            rig.Frame();
            shown.Add(rig.Stacks(Mudra));
            left.Add(rig.Remaining(Mudra));
            rig.Wait(0.5f);
        }
        rig.Press(Ninjutsu, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(shown, Is.EqualTo(new[] { 1, 1 | 2 << 2, 1 | 2 << 2 | 3 << 4 }));
            Assert.That(left, Is.EqualTo(new[] { 6f, 5.5f, 5f }).Within(0.1f));
            Assert.That(rig.Has(Mudra), Is.False);
            Assert.That(rig.Remaining(ShadowWalker), Is.EqualTo(20f).Within(0.2f));
        });
    }

    // Every order of one to three signs: the client's Ninjutsu, decoded from Mudra's param, is the
    // tooltip's jutsu (the last sign the element, the count the tier, any sign twice Rabbit Medium).
    private static IEnumerable<TestCaseData> SignOrders()
    {
        var signs = new[] { Ten, Chi, Jin };
        IEnumerable<uint[]> Orders(int length) => length == 0 ? [[]] : Orders(length - 1).SelectMany(o => signs.Select(s => o.Append(s).ToArray()));
        foreach (var order in Enumerable.Range(1, 3).SelectMany(Orders))
        {
            var last = order[^1];
            var jutsu = order.Distinct().Count() != order.Length ? RabbitMedium : order.Length switch
            {
                1 => FumaShuriken,
                2 => last == Ten ? Katon : last == Chi ? Raiton : Hyoton,
                _ => last == Ten ? Huton : last == Chi ? Doton : Suiton,
            };
            yield return new TestCaseData(order, jutsu).SetName($"NinjutsuAfter({string.Join(",", order.Select(SignName))}) is {jutsu}");
        }
    }

    private static string SignName(uint sign) => sign == Ten ? "Ten" : sign == Chi ? "Chi" : "Jin";

    [TestCaseSource(nameof(SignOrders))]
    public void TheClientsNinjutsuIsTheJutsuTheSignsMake(uint[] order, uint jutsu)
    {
        using var rig = new RotationRig(JobId.Ninja, 100);
        var executed = Executed(rig);
        foreach (var sign in order) rig.Press(sign, after: 0.5f);
        var button = Shown(rig, Ninjutsu);
        rig.Press(Ninjutsu, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(button, Is.EqualTo(jutsu));
            Assert.That(executed.Last(), Is.EqualTo(jutsu));
            Assert.That(rig.Has(Mudra), Is.False);
        });
    }

    // The client's own forms: a sign under Mudra or Kassatsu is its mudra form, Ninjutsu itself without Mudra.
    [Test]
    public void TheSignButtonsAreTheirMudraFormsWhileMudraOrKassatsuIsUp()
    {
        using var rig = new RotationRig(JobId.Ninja, 100);
        var before = (Ten: Shown(rig, Ten), Ninjutsu: Shown(rig, Ninjutsu));
        rig.Press(Ten, after: 0.5f);
        var signing = (Chi: Shown(rig, Chi), Ninjutsu: Shown(rig, Ninjutsu));
        rig.Press(Ninjutsu);
        rig.Press(Kassatsu, after: 0.1f);
        var kassatsu = (Ten: Shown(rig, Ten), Ninjutsu: Shown(rig, Ninjutsu));
        Assert.Multiple(() =>
        {
            Assert.That(before, Is.EqualTo((Ten, Ninjutsu)));
            Assert.That(signing, Is.EqualTo((ChiMudra, FumaShuriken)));
            Assert.That(rig.Has(KassatsuStatus), Is.True);
            Assert.That(kassatsu, Is.EqualTo((TenMudra, Ninjutsu)));
        });
    }

    [Test]
    public void TenChiJinShowsTheJutsuSpentInItsParam()
    {
        using var rig = new RotationRig(JobId.Ninja, 100);
        var executed = Executed(rig);
        rig.Press(TenChiJin, after: 0.1f);
        rig.Press(Ten, after: 1f);
        var afterOne = rig.Stacks(TenChiJinStatus);
        rig.Press(Chi, after: 1f);
        var afterTwo = rig.Stacks(TenChiJinStatus);
        rig.Press(Jin, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(executed.Skip(1), Is.EqualTo(new uint[] { 18873, 18877, 18881 }));
            Assert.That(afterOne, Is.EqualTo(1));
            Assert.That(afterTwo, Is.EqualTo(1 | 2 << 2));
            Assert.That(rig.Has(TenChiJinStatus), Is.False);
            Assert.That(rig.Has(ShadowWalker), Is.True);
            Assert.That(rig.Stacks(RaijuReady), Is.EqualTo(1));
        });
    }

    // "Executing one of these actions will convert the remaining mudra": a spent mudra is its plain self again,
    // so a plugin reading Ten / Chi / Jin for the next step form never finds the spent one still a jutsu.
    [TestCase(Ten, Chi, 18878u, 18881u)]
    [TestCase(Jin, Ten, 18877u, 18880u)]
    public void TenChiJinLeavesASpentMudraUnconverted(uint first, uint second, uint thirdAfterOne, uint lastAfterTwo)
    {
        using var rig = new RotationRig(JobId.Ninja, 100);
        rig.Press(TenChiJin, after: 0.1f);
        uint Shown(uint id) => NinjaRotationTests.Shown(rig, id);
        uint third = new[] { Ten, Chi, Jin }.Single(m => m != first && m != second);
        rig.Press(first, after: 1f);
        var afterOne = (Spent: Shown(first), Second: Shown(second), Third: Shown(third));
        rig.Press(second, after: 1f);
        var afterTwo = (First: Shown(first), Second: Shown(second), Third: Shown(third));
        // The spent button as the client now sends it: the plain mudra.
        rig.Press(first, after: 0.1f);
        var signs = rig.Stacks(TenChiJinStatus);
        var mudra = rig.Has(Mudra);
        Assert.Multiple(() =>
        {
            Assert.That(afterOne.Spent, Is.EqualTo(first));
            Assert.That(afterOne.Third, Is.EqualTo(thirdAfterOne));
            Assert.That(afterTwo.First, Is.EqualTo(first));
            Assert.That(afterTwo.Second, Is.EqualTo(second));
            Assert.That(afterTwo.Third, Is.EqualTo(lastAfterTwo));
            // A spent mudra pressed again signs nothing.
            Assert.That(mudra, Is.False);
            Assert.That(signs, Is.EqualTo(Sign(first) | Sign(second) << 2));
        });
    }

    private static int Sign(uint mudra) => mudra switch { Ten => 1, Chi => 2, _ => 3 };

    // "If any other action is used before the mudra are combined and the ninjutsu executed, Ninjutsu will fail."
    // Retail shows the failed sequence as 255, on a fresh 5 s.
    [Test]
    public void AnotherActionBetweenMudrasMakesNinjutsuFail()
    {
        using var rig = new RotationRig(JobId.Ninja, 90);
        var executed = Executed(rig);
        rig.Press(Ten, after: 0.5f);
        rig.Press(ShadeShift, after: 0f);
        rig.Frame();
        var broken = rig.Stacks(Mudra);
        var left = rig.Remaining(Mudra);
        rig.Wait(0.5f);
        rig.Press(Chi, after: 0.5f);
        var button = Shown(rig, Ninjutsu);
        rig.Press(Ninjutsu, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(broken, Is.EqualTo(255));
            Assert.That(left, Is.EqualTo(5f).Within(0.1f));
            Assert.That(button, Is.EqualTo(RabbitMedium));
            Assert.That(executed.Last(), Is.EqualTo(RabbitMedium));
            Assert.That(rig.Has(RaijuReady), Is.False);
        });
    }

    // Enhanced Kassatsu (76). Kassatsu leaves Mudra's param as it is: the client reads Kassatsu itself.
    [TestCase((byte)70, Chi, Ten, Katon)]
    [TestCase((byte)80, Chi, Ten, GokaMekkyaku)]
    [TestCase((byte)90, Jin, Ten, GokaMekkyaku)]
    [TestCase((byte)70, Ten, Jin, Hyoton)]
    [TestCase((byte)100, Chi, Jin, HyoshoRanryu)]
    public void KassatsuUpgradesKatonAndHyotonFromLevel76(byte level, uint first, uint second, uint jutsu)
    {
        using var rig = new RotationRig(JobId.Ninja, level);
        var executed = Executed(rig);
        rig.Press(Kassatsu, after: 0.1f);
        rig.Press(first, after: 0.5f);
        rig.Press(second, after: 0.5f);
        var param = rig.Stacks(Mudra);
        rig.Press(Ninjutsu, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(executed.Skip(1).First(), Is.EqualTo(first == Ten ? TenMudra : first == Chi ? ChiMudra : 18807u));
            Assert.That(param, Is.EqualTo(Sign(first) | Sign(second) << 2));
            Assert.That(executed.Last(), Is.EqualTo(jutsu));
            Assert.That(rig.Has(KassatsuStatus), Is.False);
        });
    }

    // Enhanced Raiton (90).
    [TestCase((byte)70, 0)]
    [TestCase((byte)80, 0)]
    [TestCase((byte)90, 1)]
    [TestCase((byte)100, 1)]
    public void RaitonGrantsRaijuReadyFromLevel90(byte level, int stacks)
    {
        using var rig = new RotationRig(JobId.Ninja, level);
        rig.Press(Ten, after: 0.5f);
        rig.Press(Chi, after: 0.5f);
        rig.Press(Ninjutsu, after: 0.1f);
        Assert.That(rig.Stacks(RaijuReady), Is.EqualTo(stacks));
    }

    // "Effect of Raiju Ready ends upon execution of any melee weaponskill."
    [Test]
    public void RaijuReadyOutlastsRangedWeaponskillsButNotAMeleeOne()
    {
        using var rig = new RotationRig(JobId.Ninja, 100);
        for (var k = 0; k < 2; k++)
        {
            rig.Press(Ten, after: 0.5f);
            rig.Press(Chi, after: 0.5f);
            rig.Press(Ninjutsu);
        }
        rig.Press(ThrowingDagger);
        rig.Press(Bunshin, after: 0f);
        rig.Press(PhantomKamaitachi);
        var afterRanged = rig.Stacks(RaijuReady);
        rig.Press(ForkedRaiju);
        var afterRaiju = rig.Stacks(RaijuReady);
        rig.Press(SpinningEdge);
        Assert.Multiple(() =>
        {
            Assert.That(afterRanged, Is.EqualTo(2));
            Assert.That(afterRaiju, Is.EqualTo(1));
            Assert.That(rig.Has(RaijuReady), Is.False);
        });
    }

    // Shukiho: 5, 10 from 78, 15 from 84 for completing the combo with Aeolian Edge or Armor Crush.
    [TestCase((byte)70, 15)]
    [TestCase((byte)80, 20)]
    [TestCase((byte)90, 25)]
    public void TheComboFinisherNinkiFollowsShukiho(byte level, int ninki)
    {
        using var rig = new RotationRig(JobId.Ninja, level);
        rig.Press(SpinningEdge);
        rig.Press(GustSlash);
        rig.Press(ArmorCrush);
        var armorCrush = Ninki(rig);
        rig.Press(SpinningEdge);
        rig.Press(GustSlash);
        rig.Press(AeolianEdge);
        Assert.Multiple(() =>
        {
            Assert.That(armorCrush, Is.EqualTo(ninki));
            Assert.That(Ninki(rig), Is.EqualTo(2 * ninki));
            Assert.That(rig.Gauge.Ninja.Kazematoi, Is.EqualTo(1));
        });
    }

    // Enhanced Meisui (88).
    [TestCase((byte)80, false)]
    [TestCase((byte)90, true)]
    public void MeisuiGrantsItsBuffFromLevel88(byte level, bool buff)
    {
        using var rig = new RotationRig(JobId.Ninja, level);
        rig.Press(Ten, after: 0.5f);
        rig.Press(Chi, after: 0.5f);
        rig.Press(Jin, after: 0.5f);
        rig.Press(Ninjutsu);
        rig.Press(Meisui, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(Ninki(rig), Is.EqualTo(50));
            Assert.That(rig.Has(ShadowWalker), Is.False);
            Assert.That(rig.Has(MeisuiStatus), Is.EqualTo(buff));
        });
    }

    // "Ninki Gauge increases by 5 each time your shadow lands an attack", one stack each weaponskill;
    // Phantom Kamaitachi is the shadow's own attack.
    [Test]
    public void EachWeaponskillUnderBunshinSpendsAStackForFiveNinki()
    {
        using var rig = new RotationRig(JobId.Ninja, 90);
        rig.Press(Dokumori, after: 0f);
        rig.Press(Ten, after: 0.5f);
        rig.Press(Chi, after: 0.5f);
        rig.Press(Jin, after: 0.5f);
        rig.Press(Ninjutsu);
        rig.Press(Meisui, after: 0f);
        rig.Press(Bunshin, after: 0f);
        var start = Ninki(rig);
        rig.Press(SpinningEdge);
        var afterOne = Ninki(rig);
        rig.Press(PhantomKamaitachi);
        Assert.Multiple(() =>
        {
            Assert.That(start, Is.EqualTo(40 + 50 - 50));
            Assert.That(afterOne, Is.EqualTo(start + 5 + 5));
            Assert.That(Ninki(rig), Is.EqualTo(afterOne + 10));
            Assert.That(rig.Stacks(BunshinStatus), Is.EqualTo(4));
            Assert.That(rig.Has(PhantomKamaitachiReady), Is.False);
        });
    }

    // A sign that repeats fails the sequence as it stands: what comes after changes neither it nor its time.
    [Test]
    public void NothingFollowsARepeatedSign()
    {
        using var rig = new RotationRig(JobId.Ninja, 100);
        rig.Press(Ten, after: 0.5f);
        rig.Press(Ten, after: 0.5f);
        var repeated = rig.Stacks(Mudra);
        rig.Press(Chi, after: 0.5f);
        rig.Press(ShadeShift, after: 0.5f);
        Assert.Multiple(() =>
        {
            Assert.That(repeated, Is.EqualTo(1 | 1 << 2));
            Assert.That(rig.Stacks(Mudra), Is.EqualTo(repeated));
            Assert.That(Shown(rig, Ninjutsu), Is.EqualTo(RabbitMedium));
        });
    }

    // From 86 Katon's kin and Hakke Mujinsatsu in combo call Hollow Nozuchi up from the Doton on the ground.
    [TestCase((byte)80, true, false)]
    [TestCase((byte)90, true, true)]
    [TestCase((byte)100, true, true)]
    [TestCase((byte)100, false, false)]
    public void HollowNozuchiFollowsAGroupAttackOverDoton(byte level, bool doton, bool follows)
    {
        using var rig = new RotationRig(JobId.Ninja, level);
        if (doton)
        {
            rig.Press(Ten, after: 0.5f);
            rig.Press(Jin, after: 0.5f);
            rig.Press(Chi, after: 0.5f);
            rig.Press(Ninjutsu);
        }
        var executed = Executed(rig);
        rig.Press(DeathBlossom);
        rig.Press(HakkeMujinsatsu, after: 1f);
        Assert.That(executed.Count(id => id == HollowNozuchi), Is.EqualTo(follows ? 1 : 0));
    }

    // Hide: Hidden until another action than Sprint, both mudra charges back (30), Doton ended (45).
    [TestCase((byte)70)]
    [TestCase((byte)100)]
    public void HideRestoresTheMudrasAndEndsDoton(byte level)
    {
        using var rig = new RotationRig(JobId.Ninja, level);
        rig.Press(Ten, after: 0.5f);
        rig.Press(Jin, after: 0.5f);
        rig.Press(Chi, after: 0.5f);
        rig.Press(Ninjutsu);
        var doton = rig.Remaining(DotonStatus);
        var mudraRecast = rig.Recast(Ten).Total;
        rig.Press(Hide, after: 0.1f);
        var hidden = rig.Status(Hidden);
        var mudraAfter = rig.Recast(Ten).Total;
        var dotonAfter = rig.Has(DotonStatus);
        rig.Press(Sprint, after: 0.1f);
        var hiddenAfterSprint = rig.Has(Hidden);
        rig.Press(Ten, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(doton, Is.EqualTo(18f).Within(0.2f));
            Assert.That(mudraRecast, Is.GreaterThan(0f));
            Assert.That(hidden?.Param, Is.GreaterThan(0));
            Assert.That(hidden?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
            Assert.That(mudraAfter, Is.EqualTo(0f));
            Assert.That(dotonAfter, Is.False);
            Assert.That(hiddenAfterSprint, Is.True);
            Assert.That(rig.Has(Hidden), Is.False);
        });
    }

    // Enhanced Shukuchi (64): Katon, Raiton and Hyoton reset its recast.
    [TestCase((byte)70)]
    [TestCase((byte)90)]
    public void RaitonResetsShukuchi(byte level)
    {
        using var rig = new RotationRig(JobId.Ninja, level);
        rig.Press(Shukuchi, after: 0f);
        var running = rig.Recast(Shukuchi).Total;
        rig.Press(Ten, after: 0.5f);
        rig.Press(Chi, after: 0.5f);
        rig.Press(Ninjutsu, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(running, Is.GreaterThan(0f));
            Assert.That(rig.Recast(Shukuchi).Total, Is.EqualTo(0f));
        });
    }

    [TestCase((byte)90, TrickAttack, TrickAttackStatus)]
    [TestCase((byte)100, KunaisBane, KunaisBaneStatus)]
    public void TheTrickWindowDebuffIsThePlayersOnTheTarget(byte level, uint action, ushort debuff)
    {
        using var rig = new RotationRig(JobId.Ninja, level);
        rig.Press(Ten, after: 0.5f);
        rig.Press(Chi, after: 0.5f);
        rig.Press(Jin, after: 0.5f);
        rig.Press(Ninjutsu);
        rig.Press(action, after: 0.1f);
        var status = rig.DummyStatus(debuff);
        Assert.Multiple(() =>
        {
            Assert.That(status?.RemainingTime, Is.EqualTo(15f).Within(0.2f));
            Assert.That(status?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
            Assert.That(rig.Has(ShadowWalker), Is.False);
        });
    }

    [Test]
    public void DokumoriDebuffsItsTarget()
    {
        using var rig = new RotationRig(JobId.Ninja, 100);
        rig.Press(Dokumori, after: 0.1f);
        var status = rig.DummyStatus(DokumoriStatus);
        Assert.Multiple(() =>
        {
            Assert.That(status?.RemainingTime, Is.EqualTo(20f).Within(0.2f));
            Assert.That(status?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
            Assert.That(Ninki(rig), Is.EqualTo(40));
        });
    }

    [Test]
    public void ShadeShiftShieldsForTwentySeconds()
    {
        using var rig = new RotationRig(JobId.Ninja, 70);
        rig.Press(ShadeShift, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(ShadeShiftStatus), Is.EqualTo(20f).Within(0.2f));
            // A 20% max-HP shield survives a hit of 1.2x max HP.
            Assert.That(Mitigation.Effective([ShadeShiftStatus], new AnoMech.Core.EnemyActions.DamageType(1, 7)), Is.EqualTo(1f - 1f / 1.2f).Within(1e-5f));
        });
    }

    // An enemy that can't be damaged fills nothing, the shadow's hit no more than the player's.
    [Test]
    public void PhantomKamaitachiOnAnImmuneEnemyGivesNoNinki()
    {
        using var rig = new RotationRig(JobId.Ninja, 100);
        rig.Press(Bunshin, after: 1f);
        rig.Dummy.AddStatus(775);
        var before = Ninki(rig);
        rig.Press(PhantomKamaitachi);
        Assert.That(Ninki(rig), Is.EqualTo(before));
    }
}
