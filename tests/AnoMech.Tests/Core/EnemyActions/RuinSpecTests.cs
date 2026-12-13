using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using static AnoMech.Core.EnemyActions.EnemyActionEffects;

namespace AnoMech.Tests;

// TOP's Come Ruin on one bot of a seated party, from a helper: each hit leaves Twice-come Ruin, so
// the second is a death, dealt with the hit or, with the family's Doom, when Doom runs out.
public class RuinSpecTests
{
    private const ushort TwiceComeRuin = 2534;
    private const ushort TriceComeRuin = 2530;
    private const ushort Doom = 2519;
    private const float DoomSeconds = 2.96f;
    private const uint PilePitch = 31529;
    private const uint OtherHit = 32373;
    private const uint OmegaHelper = 9020;
    private const float ImpactDelay = 0.5f;
    private const PartyRole Target = PartyRole.OffTank;

    private static readonly RuinSpec ComeRuin = new((2, TwiceComeRuin), (3, TriceComeRuin));
    private static readonly RuinSpec ComeRuinWithDoom = new((2, TwiceComeRuin), (3, TriceComeRuin)) { Doom = (Doom, DoomSeconds) };

    [Test]
    public void TheSecondHitKillsWithoutDoom()
    {
        using var party = new SeatedParty();
        var helper = Helper(party);
        helper.Cast(Hit(ComeRuin), party[Target]);
        party.RunFor(1f);
        Assert.That(party[Target].HasStatus(TwiceComeRuin), Is.True);

        helper.Cast(Hit(ComeRuin), party[Target]);
        var hitAt = party.Time;
        party.RunFor(1f);
        Assert.That(party.Deaths.Select(d => (d.Role, d.ActionId)), Is.EqualTo(new[] { (Target, (uint?)PilePitch) }));
        Assert.That(party.Deaths[0].Time, Is.EqualTo(hitAt + ImpactDelay).Within(2 * ScenarioRun.FrameSeconds));
    }

    [Test]
    public void TheSecondHitTradesTheRuinForDoomWhichKillsWhenItRunsOut()
    {
        using var party = new SeatedParty();
        var helper = Helper(party);
        helper.Cast(Hit(ComeRuinWithDoom), party[Target]);
        party.RunFor(1f);

        helper.Cast(Hit(ComeRuinWithDoom), party[Target]);
        var hitAt = party.Time;
        Assert.That(party[Target].FindStatus(Doom)?.Hidden, Is.False, "Doom lands with the hit");
        Assert.That(party[Target].HasStatus(TwiceComeRuin), Is.False);
        party.Frame();
        Assert.That(party[Target].ShowsStatus(Doom), Is.True);

        party.RunFor(DoomSeconds - 0.2f);
        Assert.That(party.Deaths, Is.Empty, "the doomed still stand until Doom runs out");
        party.RunFor(0.4f);
        Assert.That(party.Deaths.Select(d => (d.Role, d.ActionId, d.Cause)), Is.EqualTo(new[] { (Target, (uint?)PilePitch, "Pile Pitch (Doom)") }));
        Assert.That(party.Deaths[0].Time, Is.EqualTo(hitAt + DoomSeconds).Within(2 * ScenarioRun.FrameSeconds));
    }

    [Test]
    public void DoomTakenOffBeforeItRunsOutKillsNoOne()
    {
        using var party = new SeatedParty();
        var helper = Helper(party);
        helper.Cast(Hit(ComeRuinWithDoom), party[Target]);
        party.RunFor(1f);
        helper.Cast(Hit(ComeRuinWithDoom), party[Target]);
        party.RunFor(1f);

        party[Target].RemoveStatus(Doom);
        party.RunFor(DoomSeconds);
        Assert.That(party.Deaths, Is.Empty);
    }

    [Test]
    public void DoomOnSomeoneAlreadyDeadKillsNoOneAgain()
    {
        using var party = new SeatedParty();
        var helper = Helper(party);
        helper.Cast(Hit(ComeRuinWithDoom), party[Target]);
        party.RunFor(1f);
        helper.Cast(Hit(ComeRuinWithDoom), party[Target]);
        party.RunFor(1f);

        party[Target].Die(OtherHit);
        party.RunFor(DoomSeconds);
        Assert.That(party.Deaths.Select(d => (d.Role, d.ActionId)), Is.EqualTo(new[] { (Target, (uint?)OtherHit) }));
    }

    private static SimEnemy Helper(SeatedParty party)
        => party.World.SpawnEnemy(new EnemySpawnConfig(OmegaHelper, Visibility: SpawnVisibility.InvisibleHelper))
           ?? throw new InvalidOperationException("The helper didn't spawn.");

    private static EnemyAction Hit(RuinSpec ruin) => new(PilePitch)
    {
        Area = new() { CastTypeOverride = CastType.SingleTarget },
        Effects = [ApplyRuin(ruin, 2, 10.96f)],
        Timing = new() { ImpactDelay = ImpactDelay },
    };
}
