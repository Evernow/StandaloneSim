using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Ucob;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

public class UcobAggroTests
{
    private const float FightsFor = 3f;

    private static IEnumerable<Type> Phases()
        => ScenarioCatalog.Create().Scenarios.Where(s => s.SettingsOverrides is UcobTankPicks).Select(s => s.GetType());

    private static FakeHaterList Haters => (FakeHaterList)Natives.HaterList;

    // The seat at the top of the party list's bars for the boss the player has targeted, and the one its enemy list says has it.
    private static (PartyRole? Party, PartyRole? List) Shown(ScenarioProbe p, SimEnemy boss)
    {
        PartyRole? Of(uint id) => p.World.Party.AllMembers().OfType<ISimPartyMember>().FirstOrDefault(m => ((SimCharacter)m).EntityId == id)?.Role;
        return (Haters.PartyBars.Count == 0 ? null : Of(Haters.PartyBars[0].EntityId), Of(Haters.Shown.FirstOrDefault(h => h.EntityId == boss.EntityId).HeldBy));
    }

    [TestCaseSource(nameof(Phases))]
    public void ThePartyListShowsWhichTankHasTheBossAndAProvokeSwapsThem(Type phase)
    {
        float? engaged = null;
        PartyRole? holder = null;
        (PartyRole?, PartyRole?) before = default, after = default;
        ScenarioRun.Execute(phase, 0, 1, new ScenarioRunOptions
        {
            WriteArtifactsOnFailure = false, PlayerRole = RegenHealer, StopAt = 60f,
            Probe = p =>
            {
                if (p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e is { IsActive: true, Targetable: true }) is not { } boss) return;
                Haters.Target(boss.EntityId);
                engaged ??= ((boss.Target as ISimPartyMember)?.Role is MainTank or OffTank) ? p.Time : null;
                if (engaged is not { } from) return;
                if (holder is null && p.Time >= from + FightsFor)
                {
                    holder = ((ISimPartyMember)boss.Target!).Role;
                    before = Shown(p, boss);
                    Astray.Provoke(p, p.Member(holder == MainTank ? OffTank : MainTank)!);
                }
                else if (after == default && p.Time >= from + FightsFor + 1.5f) after = Shown(p, boss);
            },
        });
        PartyRole? other = holder == MainTank ? OffTank : MainTank;
        Assert.Multiple(() =>
        {
            Assert.That(holder, Is.Not.Null, "a tank had it");
            Assert.That(before, Is.EqualTo((holder, holder)));
            Assert.That(after, Is.EqualTo((other, other)));
        });
    }
}
