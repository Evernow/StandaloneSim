using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// How much more a buff makes the player's own number show, against the same press without it.
public class DamageBuffTests
{
    private const byte DamageType = 0x03;
    private const int Strength = 1, Dexterity = 2, Intelligence = 4, WeaponDamage = 12, MagicDamage = 13, CriticalHit = 27, DirectHit = 22, Determination = 44;

    // The middle of what `action` shows on the dummy, critical hits left out: a number is within 5% of it.
    private static double Shown(JobId job, byte level, uint action, Action<RotationRig>? before, int presses = 60)
    {
        var amounts = new List<double>();
        for (var i = 0; amounts.Count < presses && i < presses * 3; i++)
        {
            using var rig = new RotationRig(job, level, framesPerSecond: 20f);
            foreach (var (attribute, value) in new[] { (Strength, 3000), (Dexterity, 3000), (Intelligence, 3000), (WeaponDamage, 120), (MagicDamage, 120), (Determination, 440), (CriticalHit, 420), (DirectHit, 420) })
                rig.Client.Attributes[attribute] = value;
            before?.Invoke(rig);
            ActionEffectData? seen = null;
            ((FakeBattleChara)rig.Fake.BattleCharas.LocalPlayer).EffectReceived += e => seen = e.ActionId == action ? e : seen;
            rig.Press(action, after: 0.2f);
            var hit = seen?.Targets?.SelectMany(t => t.Effects ?? []).FirstOrDefault(e => e.Type == DamageType) ?? default;
            if (hit.Type != DamageType || (hit.Param0 & 0x60) != 0) continue;
            amounts.Add((hit.Param4 & 0x40) != 0 ? hit.Param3 << 16 | hit.Value : hit.Value);
        }
        return (amounts.Min() + amounts.Max()) / 2;
    }

    private static Action<RotationRig> Holding(ushort status) => rig => { rig.Player.AddStatus(status, 60f); rig.Frame(); };

    // The finish by its steps: 2 and 5% for one and two, 1, 2, 3 and 5% for one to four.
    [TestCase(15997u, 1, 16191u, 1.02)]
    [TestCase(15997u, 2, 16192u, 1.05)]
    [TestCase(15998u, 1, 16193u, 1.01)]
    [TestCase(15998u, 2, 16194u, 1.02)]
    [TestCase(15998u, 3, 16195u, 1.03)]
    [TestCase(15998u, 4, 16196u, 1.05)]
    public void ADanceFinishIsWorthItsSteps(uint dance, int steps, uint finish, double more)
    {
        const uint cascade = 15989;
        void Danced(RotationRig rig)
        {
            rig.Press(dance, after: 1f);
            for (var i = 0; i < steps; i++)
            {
                var gauge = rig.Gauge;
                rig.Press(15998u + gauge.Dancer.DanceSteps[i], after: 0.5f);
            }
            rig.Press(finish, after: 1f);
        }
        Assert.That(Shown(JobId.Dancer, 90, cascade, Danced) / Shown(JobId.Dancer, 90, cascade, null), Is.EqualTo(more).Within(0.008));
    }

    private const uint FireIII = 152, BlizzardIII = 154, FireIV = 3577, BlizzardIV = 3576, Xenoglossy = 16507, Fire = 141, Scathe = 156;

    // Astral Fire 40/60/80% on fire and Umbral Ice -10/20/30%, times Enochian's by level, on everything.
    [TestCase((byte)70, FireIII, FireIII, 1.8 * 1.10)]
    [TestCase((byte)80, FireIII, FireIII, 1.8 * 1.15)]
    [TestCase((byte)90, FireIII, FireIII, 1.8 * 1.22)]
    [TestCase((byte)100, FireIII, FireIII, 1.8 * 1.27)]
    [TestCase((byte)100, FireIII, BlizzardIII, 0.7 * 1.27)]
    [TestCase((byte)100, BlizzardIII, FireIII, 0.7 * 1.27)]
    [TestCase((byte)100, BlizzardIII, BlizzardIII, 1.27)]
    [TestCase((byte)100, FireIII, Scathe, 1.27)]
    [TestCase((byte)70, BlizzardIII, Scathe, 1.10)]
    public void TheElementAndEnochianShowInTheNumber(byte level, uint first, uint then, double more)
        => Assert.That(Shown(JobId.BlackMage, level, then, rig => rig.Press(first, after: 4f)) / Shown(JobId.BlackMage, level, then, null), Is.EqualTo(more).Within(more * 0.012));

    // Kassatsu's 30% is for ninjutsu, Embolden's 10% for the Red Mage's own magic.
    [TestCase(JobId.Ninja, (ushort)497, 2265u, 1.30)]
    [TestCase(JobId.Ninja, (ushort)497, 2240u, 1.0)]
    [TestCase(JobId.RedMage, (ushort)1239, 7524u, 1.10)]
    [TestCase(JobId.RedMage, (ushort)1239, 7517u, 1.0)]
    [TestCase(JobId.RedMage, (ushort)1297, 7517u, 1.05)]
    public void ABuffCountsOnlyForWhatItNames(JobId job, ushort status, uint action, double more)
        => Assert.That(Shown(job, 80, action, Holding(status)) / Shown(job, 80, action, null), Is.EqualTo(more).Within(0.012));

    // A debuff does nothing for the hit that puts it on, and all it should for the next.
    [TestCase(JobId.Reaper, (byte)90, 24378u, 1.10)]    // Shadow of Death
    [TestCase(JobId.Ninja, (byte)80, 2258u, 1.10)]      // Trick Attack
    [TestCase(JobId.Ninja, (byte)100, 36958u, 1.10)]    // Kunai's Bane
    public void ADebuffCountsFromTheNextHit(JobId job, byte level, uint action, double more)
        => Assert.That(Shown(job, level, action, rig => rig.Press(action, after: 1f)) / Shown(job, level, action, null), Is.EqualTo(more).Within(0.012));
}
