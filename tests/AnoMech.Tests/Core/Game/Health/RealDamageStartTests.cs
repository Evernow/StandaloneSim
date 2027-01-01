using AnoMech.Core.Game;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using AnoMech.Scenarios.Fru.P2LightRampant;
using AnoMech.Scenarios.Fru.P3UltimateRelativity;
using AnoMech.Scenarios.Fru.P5Pandora;

namespace AnoMech.Tests;

// Who has HP that hits take, and who presses for them, however a run is started or watched.
public class RealDamageStartTests
{
    // The game takes some frames to put a bot there.
    [Test]
    public void BotsWhoComeAsARunStartsHaveTheFightsHpToo()
    {
        using var table = new SpectateTests.Table(typeof(FruP5PandoraScenario), 0, seat: PartyRole.MeleeDpsA, mit: MitPlanMode.Flexible);
        table.Fake.BattleCharas.PacketSpawnFrames = (5, 5);
        table.Game.StartScenario(table.Params(spectate: false, PartyRole.MeleeDpsB));
        table.Play(1f);
        table.Game.Reset();
        table.Play(1f);
        table.Game.StartScenario(table.Params(spectate: false, PartyRole.MeleeDpsA));
        table.Play(1f);
        var shown = table.Game.World.Party.FilledSlots().ToDictionary(s => s.role, s => (Job: (JobId)((ISimPartyMember)s.member).ClassJob, Max: table.Fake.BattleCharas.Find(s.member.EntityId)?.MaxHealth));
        Assert.That(shown, Has.Count.EqualTo(8));
        foreach (var (role, (job, max)) in shown) Assert.That(max, Is.EqualTo(FruDamage.Numbers.MaxHp[job]), $"{role}");
    }

    [Test]
    public void WhoStartsWatchingInTheMiddleHasTheirButtonsPressed([Values(PartyRole.ShieldHealer, PartyRole.MainTank)] PartyRole seat)
    {
        using var table = new SpectateTests.Table(typeof(FruP3UltimateRelativityScenario), 0, seat: seat, mit: MitPlanMode.Strict);
        table.Start(spectate: false);
        table.Play(1f);
        table.Game.Spectate(true);
        table.UntilOver();
        Assert.That(table.Game.LastRun!.Issues, Is.Empty);
        Assert.That(table.Game.Status, Is.EqualTo(SessionStatus.Succeeded));
    }

    [Test]
    public void BotsPlayAtTheFightsLevelWhateverThePlayersIs()
    {
        using var table = new SpectateTests.Table(typeof(FruP2LightRampantScenario), 0, mit: MitPlanMode.Flexible, level: 90);
        var highest = 0;
        void See(BotHands who, uint action) => highest = Math.Max(highest, who.Body is SimPlayer ? 0 : Natives.Data.Action(action)?.ClassJobLevel ?? 0);
        BotHands.Pressed += See;
        try
        {
            table.Start(spectate: true);
            table.UntilOver();
        }
        finally { BotHands.Pressed -= See; }
        Assert.That(highest, Is.GreaterThan(90));
        Assert.That(table.Game.LastRun!.Issues, Is.Empty);
    }

    // The party had its usual buttons up for the hit that left it.
    [Test]
    public void ABleedFromBeforeTheStartIsAsMuchAsUsual()
    {
        var (before, first) = (0u, 0u);
        ScenarioRun.Execute(typeof(FruP1FatebreakerScenario), 0, 1, new ScenarioRunOptions
        {
            UserActionsEnabled = true, StopAt = 6f, WriteArtifactsOnFailure = false, Configure = c => c.MitPlanMode = MitPlanMode.Flexible, Start = new StartPick(3, default),
            Probe = p =>
            {
                var hp = p.Member(PartyRole.MeleeDpsA)?.Vitals?.Hp ?? 0;
                if (first == 0 && hp < before) first = before - hp;
                before = hp;
            },
        });
        Assert.That(first / 85_400f, Is.InRange(0.65f, 0.8f));
    }
}
