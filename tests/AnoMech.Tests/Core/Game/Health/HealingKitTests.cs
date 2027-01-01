using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Fru;

namespace AnoMech.Tests;

// What every job's heals and barriers come to, against their tooltips.
public class HealingKitTests
{
    public enum On { Self, Party, Bot, Dummy }

    private const uint Low = 2_000;

    // Potency: what each of them gets in all within Seconds of the last press. Presses: what goes before it in order.
    private static IEnumerable<TestCaseData> Heals()
    {
        TestCaseData Of(JobId job, string name, int potency, On on, float seconds, params uint[] presses) => new TestCaseData(job, presses, on, potency, seconds).SetArgDisplayNames(job.ToString(), name);
        yield return Of(JobId.WhiteMage, "Medica", 400, On.Party, 1.5f, 124);
        yield return Of(JobId.WhiteMage, "Cure III", 600, On.Party, 1.5f, 131);
        yield return Of(JobId.WhiteMage, "Cure II", 800, On.Bot, 1.5f, 135);
        yield return Of(JobId.WhiteMage, "Medica III", 250 + 175 * 5, On.Party, 17f, 37010);
        yield return Of(JobId.WhiteMage, "Regen", 250 * 6, On.Bot, 20f, 137);
        yield return Of(JobId.WhiteMage, "Tetragrammaton", 700, On.Bot, 1.5f, 3570);
        yield return Of(JobId.WhiteMage, "Assize", 400, On.Party, 1.5f, 3571);
        yield return Of(JobId.WhiteMage, "Afflatus Solace", 800, On.Bot, 1.5f, 16531);
        yield return Of(JobId.WhiteMage, "Afflatus Rapture", 400, On.Party, 1.5f, 16534);
        yield return Of(JobId.WhiteMage, "Afflatus Rapture after Plenary Indulgence", 600, On.Party, 1.5f, 7433, 16534);
        yield return Of(JobId.WhiteMage, "Asylum", 100 * 8, On.Party, 26f, 3569);
        yield return Of(JobId.Scholar, "Physick", 450, On.Bot, 1.5f, 190);
        yield return Of(JobId.Scholar, "Adloquium", 300, On.Bot, 1.5f, 185);
        yield return Of(JobId.Scholar, "Concitation", 200, On.Party, 1.5f, 37013);
        yield return Of(JobId.Scholar, "Lustrate", 600, On.Bot, 1.5f, 189);
        yield return Of(JobId.Scholar, "Indomitability", 400, On.Party, 1.5f, 3583);
        yield return Of(JobId.Scholar, "Excogitation", 800, On.Bot, 1.5f, 7434);
        yield return Of(JobId.Scholar, "Sacred Soil", 100 * 5, On.Party, 17f, 188);
        yield return Of(JobId.Scholar, "Seraphism", 100 * 6, On.Party, 21f, 37014);
        yield return Of(JobId.Scholar, "Concitation under Emergency Tactics", 200 + 360, On.Party, 1.5f, 3586, 37013);
        yield return Of(JobId.Astrologian, "Benefic II", 800, On.Bot, 1.5f, 3610);
        yield return Of(JobId.Astrologian, "Aspected Benefic", 250 + 250 * 5, On.Bot, 17f, 3595);
        yield return Of(JobId.Astrologian, "Helios Conjunction", 250 + 175 * 5, On.Party, 17f, 37030);
        yield return Of(JobId.Astrologian, "Celestial Opposition", 200 + 100 * 5, On.Party, 17f, 16553);
        yield return Of(JobId.Astrologian, "Celestial Intersection", 200, On.Bot, 1.5f, 16556);
        yield return Of(JobId.Astrologian, "Essential Dignity on someone nearly dead", 900, On.Bot, 1.5f, 3614);
        yield return Of(JobId.Astrologian, "Exaltation", 500, On.Bot, 10f, 25873);
        yield return Of(JobId.Astrologian, "Macrocosmos", 200, On.Party, 17f, 25874);
        yield return Of(JobId.Astrologian, "Horoscope", 200, On.Party, 12f, 16557);
        yield return Of(JobId.Sage, "Diagnosis", 450, On.Bot, 1.5f, 24284);
        yield return Of(JobId.Sage, "Diagnosis under Krasis", 540, On.Bot, 1.5f, 24317, 24284);
        yield return Of(JobId.Sage, "Prognosis", 300, On.Party, 1.5f, 24286);
        yield return Of(JobId.Sage, "Eukrasian Diagnosis", 300, On.Bot, 1.5f, 24290, 24291);
        yield return Of(JobId.Sage, "Eukrasian Prognosis II", 100, On.Party, 1.5f, 24290, 37034);
        yield return Of(JobId.Sage, "Physis II", 130 * 5, On.Party, 17f, 24302);
        yield return Of(JobId.Sage, "Kerachole", 100 * 5, On.Party, 17f, 24298);
        yield return Of(JobId.Sage, "Ixochole", 400, On.Party, 1.5f, 24299);
        yield return Of(JobId.Sage, "Druochole", 600, On.Bot, 1.5f, 24296);
        yield return Of(JobId.Sage, "Taurochole", 700, On.Bot, 1.5f, 24303);
        yield return Of(JobId.Sage, "Holos", 300, On.Party, 1.5f, 24310);
        yield return Of(JobId.Sage, "Pneuma", 600, On.Party, 1.5f, 24318);
        yield return Of(JobId.Sage, "Kardia after Dosis III", 170, On.Bot, 1.5f, 24285, 24312);
        yield return Of(JobId.Paladin, "Divine Veil", 400, On.Party, 1.5f, 3540);
        yield return Of(JobId.Paladin, "Clemency", 1000, On.Bot, 1.5f, 3541);
        yield return Of(JobId.Paladin, "Clemency's half", 500, On.Self, 1.5f, 0, 3541);
        yield return Of(JobId.Paladin, "Holy Spirit", 400, On.Self, 1.5f, 7384);
        yield return Of(JobId.Paladin, "Holy Sheltron", 250 * 4, On.Self, 14f, 25746);
        yield return Of(JobId.Warrior, "Equilibrium", 1200 + 200 * 5, On.Self, 17f, 3552);
        yield return Of(JobId.Warrior, "Shake It Off", 300 + 100 * 5, On.Party, 17f, 7388);
        yield return Of(JobId.Warrior, "a weaponskill under Bloodwhetting", 400, On.Self, 1.5f, 25751, 31);
        yield return Of(JobId.Warrior, "Storm's Path", 250, On.Self, 1.5f, 31, 37, 42);
        yield return Of(JobId.DarkKnight, "Souleater", 300, On.Self, 1.5f, 3617, 3623, 3632);
        yield return Of(JobId.DarkKnight, "Carve and Spit", 500, On.Self, 1.5f, 3643);
        yield return Of(JobId.Gunbreaker, "Aurora", 300 * 6, On.Bot, 20f, 16151);
        yield return Of(JobId.Gunbreaker, "Brutal Shell", 200, On.Self, 1.5f, 16137, 16139);
        yield return Of(JobId.Dancer, "Curing Waltz", 300, On.Party, 1.5f, 16015);
        yield return Of(JobId.Dancer, "Second Wind", 800, On.Self, 1.5f, 7541);
        yield return Of(JobId.Monk, "Riddle of Earth and Earth's Reply", 300, On.Party, 1.5f, 7394, 36944);
        yield return Of(JobId.RedMage, "Vercure", 350, On.Bot, 1.5f, 7514);
        yield return Of(JobId.Samurai, "Second Wind", 800, On.Self, 1.5f, 7541);
    }

    [TestCaseSource(nameof(Heals))]
    public void AHealIsWhatItsTooltipSays(JobId job, uint[] presses, On on, int potency, float seconds)
    {
        var all = presses.Count(p => p != 0);
        var with = Gained(job, presses, all, on, seconds, out var who);
        var without = Gained(job, [], all, on, seconds, out _);
        var per = PerPotency(job);
        Assert.That(who, Is.Not.Empty);
        foreach (var role in who)
        {
            // A crit adds about three fifths, a cure rolls three percent either way, and what ticks may get one in more.
            var got = (with[role] - (double)without[role]) / per * 100;
            Assert.That(got, Is.InRange(potency * 0.94, potency * (seconds > 5f ? 1.95 : 1.72)), $"{role}");
        }
    }

    // Aimed at someone far off, it is for whoever stands with them.
    [Test]
    public void CureIIIHealsAroundWhoeverItIsAimedAt()
    {
        const uint cureIii = 131;
        using var rig = Rig(JobId.WhiteMage, [cureIii]);
        var others = rig.Others.ToList();
        var (far, near) = (others.Take(3).ToList(), others.Skip(3).ToList());
        foreach (var it in far) it.SetPosition(rig.Player.Position + new System.Numerics.Vector3(20f, 0f, 0f));
        foreach (var it in near) it.SetPosition(rig.Player.Position);
        foreach (var it in others.Append(rig.Player)) it.Vitals!.StartAt(Low);
        rig.Frame();
        rig.Press(cureIii, (ulong)far[0].GameObjectId);
        rig.Wait(3f);
        // A barrier or a heal of someone's own may come on top.
        Assert.That(far.Min(m => m.Vitals!.Hp), Is.GreaterThan(near.Append(rig.Player).Max(m => m.Vitals!.Hp) * 1.5f), string.Join(", ", others.Append(rig.Player).Select(m => $"{((ISimPartyMember)m).Role} {m.Vitals!.Hp}")));
    }

    // The bell answers once the whole hit has landed, one person at a time: none of it goes to someone still about to be hit.
    [Test]
    public void TheBellHealsEveryoneOneByOneOnceTheHitHasLanded()
    {
        const uint liturgy = 25862;
        using var rig = Rig(JobId.WhiteMage, [liturgy]);
        foreach (var it in rig.Others) it.SetPosition(rig.Player.Position);
        rig.Press(liturgy, (ulong)rig.Player.GameObjectId, after: 2f);
        var health = rig.Game.World.Party.Health!;
        var (sinceHit, healed) = (0f, new Dictionary<SimCharacter, float>());
        // Not what everyone regains by themselves.
        health.Healed += (who, amount) => { if (amount > who.Vitals!.Max / 20) healed.TryAdd(who, sinceHit); };
        foreach (var it in rig.Others.Prepend(rig.Player).ToList()) health.Take(it, it.Vitals!.Max / 2, it.Vitals.Max / 2, 0);
        for (; sinceHit < 2f; sinceHit += 0.05f) rig.Wait(0.05f);
        Assert.That(healed, Has.Count.EqualTo(8));
        Assert.That(healed.Values.Min(), Is.GreaterThan(0.35f));
        Assert.That(healed.Values.Max() - healed.Values.Min(), Is.GreaterThan(0.7f));
    }

    // The real range is 5% either way.
    [Test]
    public void NoHitRollsLow()
    {
        using var rig = Rig(JobId.WhiteMage, []);
        var health = rig.Game.World.Party.Health!;
        var hit = AnoMech.Core.Native.Interfaces.Natives.Data.Action(FruConstants.ActionId.UltimateRelativity)!;
        foreach (var status in rig.Player.ActiveStatuses.ToList()) rig.Player.RemoveStatus(status.StatusId);
        var rolls = Enumerable.Range(0, 300).Select(_ => health.Work(rig.Player, rig.Dummy, FruConstants.ActionId.UltimateRelativity, DamageType.Of(hit), 8, 0f)!.Value).Select(w => w.Amount / (double)w.Raw).ToList();
        Assert.That(rolls.Min(), Is.InRange(1.0349, 1.037));
        Assert.That(rolls.Max(), Is.InRange(1.048, 1.05));
    }

    // Potency: a barrier as strong as that much cure. Percent: of max HP, Own: the presser's.
    private static IEnumerable<TestCaseData> Barriers()
    {
        TestCaseData Of(JobId job, string name, int potency, int percent, bool own, On on, params uint[] presses) => new TestCaseData(job, presses, on, potency, percent, own).SetArgDisplayNames(job.ToString(), name);
        yield return Of(JobId.WhiteMage, "Divine Benison", 500, 0, false, On.Bot, 7432);
        yield return Of(JobId.WhiteMage, "Divine Caress", 400, 0, false, On.Party, 16536, 37011);
        yield return Of(JobId.Scholar, "Adloquium", 540, 0, false, On.Bot, 185);
        yield return Of(JobId.Scholar, "Concitation", 360, 0, false, On.Party, 37013);
        yield return Of(JobId.Astrologian, "the Spire", 400, 0, false, On.Bot, 37025);
        yield return Of(JobId.Astrologian, "Celestial Intersection", 400, 0, false, On.Bot, 16556);
        yield return Of(JobId.Sage, "Eukrasian Diagnosis", 540, 0, false, On.Bot, 24290, 24291);
        yield return Of(JobId.Sage, "Eukrasian Prognosis II", 360, 0, false, On.Party, 24290, 37034);
        yield return Of(JobId.Sage, "Holos", 300, 0, false, On.Party, 24310);
        yield return Of(JobId.Sage, "Haima", 300, 0, false, On.Bot, 24305);
        yield return Of(JobId.Sage, "Panhaima", 200, 0, false, On.Party, 24311);
        yield return Of(JobId.Paladin, "Divine Veil", 0, 10, true, On.Party, 3540);
        yield return Of(JobId.Paladin, "Guardian", 1000, 0, false, On.Self, 36920);
        yield return Of(JobId.Warrior, "Shake It Off", 0, 15, false, On.Party, 7388);
        yield return Of(JobId.DarkKnight, "The Blackest Night", 0, 25, false, On.Bot, 7393);
        yield return Of(JobId.Gunbreaker, "Brutal Shell", 200, 0, false, On.Self, 16137, 16139);
        yield return Of(JobId.Reaper, "Arcane Crest", 0, 10, false, On.Self, 24404);
        yield return Of(JobId.Pictomancer, "Tempera Coat", 0, 20, false, On.Self, 34685);
        yield return Of(JobId.Pictomancer, "Tempera Grassa", 0, 10, false, On.Party, 34685, 34686);
    }

    [TestCaseSource(nameof(Barriers))]
    public void ABarrierHoldsWhatItsTooltipSays(JobId job, uint[] presses, On on, int potency, int percent, bool own)
    {
        using var rig = Rig(job, presses);
        var (target, who) = Aim(rig, presses, on);
        var before = who.ToDictionary(m => m, m => m.Vitals!.Shield);
        foreach (var press in presses) rig.Press(press, Hostile(press) ? null : target ?? (ulong)rig.Player.GameObjectId, after: 2f);
        foreach (var member in who)
        {
            var expected = potency > 0 ? potency * PerPotency(job) / 100.0 : (own ? rig.Player : member).Vitals!.Max * percent / 100.0;
            // Only one that came with a heal can be a critical one: its own barrier and as much again. What a fight measures is a little off the tooltip.
            Assert.That(member.Vitals!.Shield - before[member], Is.InRange(expected * 0.9, expected * (potency > 0 ? 3.3 : 1.03)), $"{((ISimPartyMember)member).Role}");
        }
    }

    private static RotationRig Rig(JobId job, uint[] presses)
    {
        var rig = new RotationRig(job, 100, party: true);
        rig.Game.World.Numbers = FruDamage.Numbers;
        rig.Game.World.Party.StartHealth(FruDamage.Numbers);
        JobActions.HoldFor(presses.Where(p => p != 0));
        return rig;
    }

    private static (ulong? Target, IReadOnlyList<SimCharacter> Who) Aim(RotationRig rig, uint[] presses, On on)
    {
        var bot = rig.Others.First(m => ((ISimPartyMember)m).Role.IsTank());
        return (on == On.Bot || presses is [0, ..] ? (ulong)bot.GameObjectId : on == On.Party ? (ulong)rig.Player.GameObjectId : null,
            on switch { On.Self => [rig.Player], On.Party => rig.Game.World.Party.ActiveMembers().ToList(), _ => [bot] });
    }

    private static float PerPotency(JobId job) => job switch
    {
        JobId.WhiteMage or JobId.Scholar or JobId.Astrologian or JobId.Sage => FruDamage.Numbers.HealerHealing,
        JobId.Paladin or JobId.Warrior or JobId.DarkKnight or JobId.Gunbreaker => FruDamage.Numbers.TankHealing,
        _ => FruDamage.Numbers.OtherHealing,
    };

    private static Dictionary<PartyRole, long> Gained(JobId job, uint[] presses, int before, On on, float seconds, out IReadOnlyList<PartyRole> who)
    {
        using var rig = Rig(job, presses);
        var slots = rig.Game.World.Party.FilledSlots().Select(s => (Role: s.role, Member: s.member)).ToList();
        var (target, reached) = Aim(rig, presses, on);
        who = reached.Select(m => ((ISimPartyMember)m).Role).ToList();
        foreach (var (_, member) in slots) 
        {
            member.Vitals!.StartAt(Low);
            member.HealthChanged();
        }
        rig.Frame();
        // Her own heals aren't what is asked about.
        rig.Game.World.Party.Pets.Despawn();
        foreach (var press in presses.Where(p => p != 0)) rig.Press(press, Hostile(press) ? null : target ?? (ulong)rig.Player.GameObjectId);
        rig.Wait(MathF.Max(0f, seconds + (before - presses.Count(p => p != 0)) * RotationRig.Gcd));
        return slots.ToDictionary(s => s.Role, s => (long)s.Member.Vitals!.Hp - Low);
    }

    private static bool Hostile(uint action) => AnoMech.Core.Native.Interfaces.Natives.Data.Action(action) is { CanTargetHostile: true, CanTargetSelf: false };
}
