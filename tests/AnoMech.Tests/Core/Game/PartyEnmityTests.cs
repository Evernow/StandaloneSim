using AnoMech.Core;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P5Pandora;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Tests.PandoraPart;

namespace AnoMech.Tests;

// The party list's enmity bars. The client shows them for the enemy the player has targeted, off the last packet
// about it, and empties them itself for a new target.
public class PartyEnmityTests
{
    private const float ProvokedAt = 4f;

    private static SimEnemy? Pandora(ScenarioProbe p) => p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.Pandora);

    // `targets`: the enemy the player has targeted at this moment.
    private static List<(float Time, List<(PartyRole Role, byte Enmity)> Bars)> Play(Func<ScenarioProbe, uint> targets, Action<ScenarioProbe>? does = null, bool showsIt = true)
    {
        var seen = new List<(float, List<(PartyRole, byte)>)>();
        ScenarioRun.Execute(typeof(FruP5PandoraScenario), 0, 1, new ScenarioRunOptions
        {
            WriteArtifactsOnFailure = false, PlayerRole = RegenHealer, StopAt = 8f, Overrides = From(P5Practice.ParadiseRegainedOne),
            Probe = p =>
            {
                if (!showsIt && Pandora(p) is { } her) her.ShowsWhoHasIt = false;
                does?.Invoke(p);
                seen.Add((p.Time, Haters.PartyBars.Select(b => (((ISimPartyMember)p.World.Party.AllMembers().Single(m => m.EntityId == b.EntityId)).Role, b.Enmity)).ToList()));
                Haters.Target(targets(p));
            },
        });
        return seen;
    }

    private static FakeHaterList Haters => (FakeHaterList)Natives.HaterList;

    private static uint Her(ScenarioProbe p) => Pandora(p)?.EntityId ?? 0;

    [Test]
    public void WhoeverHasTheTargetTopsTheListAndAProvokeSwapsTheTanks()
    {
        var seen = Play(Her, p => { if (p.Crossed(ProvokedAt)) Astray.Provoke(p, p.Member(OffTank)!); });
        List<(PartyRole Role, byte Enmity)> At(float time) => seen.First(s => s.Time >= time).Bars;
        Assert.Multiple(() =>
        {
            Assert.That(At(3.9f).Select(b => b.Role), Is.EqualTo(new[] { MainTank, OffTank, MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps, RegenHealer, ShieldHealer }));
            Assert.That(At(ProvokedAt + 1.2f).Select(b => b.Role).Take(2), Is.EqualTo(new[] { OffTank, MainTank }));
            foreach (var time in new[] { 3.9f, ProvokedAt + 1.2f })
            {
                var shares = At(time).Select(b => (int)b.Enmity).ToList();
                Assert.That(shares[0], Is.EqualTo(100));
                Assert.That(shares[1], Is.InRange(86, 96), "a real off-tank's");
                Assert.That(shares.Skip(2), Is.All.InRange(5, 11), "a real party's");
            }
        });
    }

    [Test]
    public void OnlyTheEnemyThePlayerHasTargetedShowsIt()
    {
        var seen = Play(p => p.Time is > 2f and < 5f ? Her(p) : 0);
        Assert.Multiple(() =>
        {
            Assert.That(seen.Where(s => s.Time < 2f).Select(s => s.Bars), Is.All.Empty);
            Assert.That(seen.Where(s => s.Time is > 2.2f and < 5f).Select(s => s.Bars.Count), Is.All.EqualTo(8));
            Assert.That(seen.Where(s => s.Time > 5.2f).Select(s => s.Bars), Is.All.Empty);
        });
    }

    [Test]
    public void AnEnemyThatDoesNotShowWhoHasItHasNone()
        => Assert.That(Play(Her, showsIt: false).Select(s => s.Bars), Is.All.Empty);

    [Test]
    public void TheDeadHaveNone()
    {
        var seen = Play(Her, p => { if (p.Crossed(4f)) p.Game.Kill((ISimPartyMember)p.Member(MeleeDpsA)!, "test"); });
        Assert.That(seen.First(s => s.Time >= 4.5f).Bars.Single(b => b.Role == MeleeDpsA).Enmity, Is.Zero);
        Assert.That(seen.First(s => s.Time >= 4.5f).Bars[^1].Role, Is.EqualTo(MeleeDpsA));
    }

    // The next enemy can get this one's id, which the client takes for the same target.
    [Test]
    public void NoneIsLeftOnceSheIsGone()
    {
        var seen = Play(Her, p => { if (p.Crossed(4f)) Pandora(p)!.ShowsWhoHasIt = false; });
        Assert.That(seen.First(s => s.Time >= 3.9f).Bars, Is.Not.Empty);
        Assert.That(seen.Where(s => s.Time > 4.2f).Select(s => s.Bars), Is.All.Empty);
    }
}
