using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// What a healer put down goes off by itself, later: an action of the star's or the bell's own.
public class LeftBehindTests
{
    private const uint EarthlyStar = 7439, StellarBurst = 7440, StellarExplosion = 7441, FallMalefic = 25871;
    private const uint Liturgy = 25862, BellHeal = 25864, GlareIII = 25859;
    private const uint StarBody = 7245, BellBody = 13961;

    [TestCase(JobId.Astrologian, EarthlyStar, StellarExplosion, FallMalefic)]
    [TestCase(JobId.WhiteMage, Liturgy, BellHeal, GlareIII)]
    public void TheOwnersSpellGoesThroughAsItGoesOff(JobId job, uint placed, uint blast, uint spell)
    {
        using var rig = new RotationRig(job, 100);
        var (finished, blasts, duringTheCast) = (new List<uint>(), 0, false);
        rig.Fake.BattleCharas.EffectSent += (_, e) =>
        {
            if (e.SourceSequence != 0) finished.Add(e.ActionId);
            if (e.ActionId != blast) return;
            blasts++;
            duringTheCast = rig.Fake.BattleCharas.Player.IsCasting;
        };
        rig.Press(placed, after: 19.4f);
        rig.Press(spell, after: 3f);
        Assert.Multiple(() =>
        {
            Assert.That(blasts, Is.EqualTo(1));
            Assert.That(duringTheCast, Is.True, "the test is about a star that goes off mid-cast");
            Assert.That(rig.Fake.BattleCharas.CastsBroken, Is.Empty);
            Assert.That(finished, Does.Contain(spell));
        });
    }

    // Both play the star's own vanishing, which hides whoever plays it.
    [TestCase(5f, true)]
    [TestCase(12f, true)]
    [TestCase(22f, false)]
    public void TheAstrologianDoesNotVanishWithTheStar(float after, bool pressed)
    {
        using var rig = new RotationRig(JobId.Astrologian, 100);
        var from = new List<uint>();
        rig.Fake.BattleCharas.EffectSent += (caster, e) =>
        {
            if (e.ActionId is StellarBurst or StellarExplosion) from.Add(caster);
        };
        rig.Press(EarthlyStar, after: after);
        if (pressed) rig.Press(EarthlyStar, after: 1f);
        Assert.That(from, Has.Count.EqualTo(1).And.None.EqualTo(rig.PlayerEntityId));
    }

    // It goes with its owner, a moment later and without going off.
    [TestCase(JobId.Astrologian, EarthlyStar, StellarBurst, StellarExplosion, StarBody)]
    [TestCase(JobId.WhiteMage, Liturgy, BellHeal, BellHeal, BellBody)]
    public void ItNeverGoesOffOnceItsOwnerIsDead(JobId job, uint placed, uint small, uint big, uint body)
    {
        using var rig = new RotationRig(job, 100);
        var blasts = 0;
        rig.Fake.BattleCharas.EffectSent += (_, e) => blasts += e.ActionId == small || e.ActionId == big ? 1 : 0;
        bool Stands() => rig.Fake.BattleCharas.LiveNpcs.Any(n => n.BaseId == body);
        rig.Press(placed, after: 5f);
        var before = Stands();
        rig.Player.Die("test");
        rig.Wait(1f);
        var lingers = Stands();
        rig.Wait(1.5f);
        var after = Stands();
        rig.Wait(20f);
        Assert.That((before, lingers, after, blasts), Is.EqualTo((true, true, false, 0)));
    }

    // Already out as the run starts, it has only what is left of its time.
    [TestCase((ushort)1224, 4f, 14.1f)]
    [TestCase((ushort)1248, 6f, 6.1f)]
    public void AStarThatIsOutAtTheStartGoesOffInTime(ushort status, float left, float after)
    {
        using var rig = new RotationRig(JobId.Astrologian, 100, start: new RotationStart { Own = [new HeldStatus(status, left)] });
        var start = rig.Time;
        var at = new List<float>();
        rig.Fake.BattleCharas.EffectSent += (caster, e) =>
        {
            if (e.ActionId == StellarExplosion && caster != rig.PlayerEntityId) at.Add(rig.Time - start);
        };
        rig.Wait(25f);
        Assert.That(at, Has.Count.EqualTo(1).And.All.EqualTo(after).Within(0.15f));
    }
}
