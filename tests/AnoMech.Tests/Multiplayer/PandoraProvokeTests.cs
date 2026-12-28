using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P5Pandora;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Tests;

// The tank swap on Pandora's wings with everyone on a client of their own. The wings come 15.7 and 19.4 s in,
// and their cast at 8.3.
public class PandoraProvokeTests
{
    private const float WingsCastAt = 8.3f, TowersAreOverAt = 24f;

    private static SimEnemy? Pandora(TestClient client) => client.Game.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.Pandora);

    private sealed record Look(PartyRole Seat, double Time, PartyRole? On, byte Enmity, IReadOnlyList<PartyHate> Bars, PartyRole? FirstBar);

    private static (MultiplayerRun Run, List<Look> Seen) Play(int strat, PlayerSeat host, IReadOnlyList<PlayerSeat> guests, double oneWay, Action<TestClient, float>? does = null, int runs = 1)
    {
        var seen = new List<Look>();
        var link = TestRelay.Perfect with { Name = $"{oneWay * 2000:F0} ms ping", UploadLatency = oneWay, DownloadLatency = oneWay, DownloadJitter = oneWay * 0.25 };
        var run = MultiplayerRun.Play(typeof(FruP5PandoraScenario), strat, 1, host, guests, peerLink: link, stopAt: TowersAreOverAt, runs: runs, beforeFrame: client =>
        {
            if (client.IsHost && client.Game.Catalog.Scenarios.OfType<FruP5PandoraScenario>().Single() is { StartPoints.Picked: 0 } pandora)
            {
                pandora.StartPoints!.Picked = (int)P5Practice.ParadiseRegainedOne;
                client.Multiplayer.PublishScenarioSettings(pandora);
            }
            if (client.Game.ActiveScenario is null || Pandora(client) is not { } her) return;
            var time = client.Game.World.Events.Elapsed;
            client.Fake.Haters.Target(her.EntityId);
            var bars = client.Fake.Haters.PartyBars;
            var listed = client.Fake.Haters.Shown.FirstOrDefault(h => h.EntityId == her.EntityId);
            if (listed.EntityId != 0) seen.Add(new Look(client.Seat, time, (her.ShownTarget as ISimPartyMember)?.Role, listed.Enmity, bars,
                (client.Game.World.Party.AllMembers().FirstOrDefault(m => bars.Count > 0 && m.EntityId == bars[0].EntityId) as ISimPartyMember)?.Role));
            does?.Invoke(client, time);
        });
        Assert.That(run.Failure, Is.Null);
        return (run, seen);
    }

    private static string Deaths(MultiplayerRun run) => string.Join(", ", run.Deaths.Select(d => $"{d.Role}: {d.Cause} at {d.Time:F1}s"));

    [Test]
    public void EachClientsBotTankSwapsAndEveryoneSeesIt([Range(0, 2)] int strat, [Values(0.0, 0.125)] double oneWay, [Values(MeleeDpsA, MainTank, OffTank)] PartyRole host)
    {
        var (run, seen) = Play(strat, new PlayerSeat(host), PerRole.All.Where(r => r != host).Select(r => new PlayerSeat(r)).ToList(), oneWay);
        Assert.That(run.Deaths, Is.Empty, () => Deaths(run));
        Assert.Multiple(() =>
        {
            foreach (var mine in seen.GroupBy(s => s.Seat))
            {
                var had = mine.Where(s => s.Time > 3f && s.Time < TowersAreOverAt - 3f && s.On is not null).Select(s => s.On!.Value).ToList();
                Assert.That(had.Where((on, i) => i == 0 || had[i - 1] != on), Is.EqualTo(new[] { MainTank, OffTank }), $"whom {mine.Key} sees her on");
                // The list comes once a second.
                Assert.That(mine.Last(s => s.Time < WingsCastAt).Enmity == 100, Is.EqualTo(mine.Key == MainTank), $"{mine.Key}'s list before");
                Assert.That(mine.Last(s => s.Time < 19.5f).Enmity == 100, Is.EqualTo(mine.Key == OffTank), $"{mine.Key}'s list by the second wing");

                var barred = mine.Where(s => s.Time > 3f && s.Time < TowersAreOverAt - 3f && s.Bars.Count > 0).ToList();
                Assert.That(barred.Where((s, i) => i == 0 || barred[i - 1].FirstBar != s.FirstBar).Select(s => s.FirstBar), Is.EqualTo(new PartyRole?[] { MainTank, OffTank }), $"who tops {mine.Key}'s party list");
                Assert.That(barred.All(s => s.Bars.Count == 8 && s.Bars[0].Enmity == 100 && s.Bars[1].Enmity is > 80 and < 100 && s.Bars.Skip(2).All(b => b.Enmity is > 0 and < 15)), $"{mine.Key}'s bars");
            }
        });
    }

    // Nothing of who had her, or of anybody's Provoke, is left from the run before.
    [Test]
    public void TheSwapIsTheSameAfterARestart([Range(0, 2)] int strat)
    {
        var (run, seen) = Play(strat, new PlayerSeat(MeleeDpsA), [new PlayerSeat(MainTank), new PlayerSeat(OffTank)], 0.05, runs: 2);
        Assert.That(run.Deaths, Is.Empty, () => Deaths(run));
        var had = seen.Where(s => s.Seat == OffTank && s.Time > 3f && s.Time < TowersAreOverAt - 3f && s.On is not null).Select(s => s.On!.Value).ToList();
        Assert.That(had.Where((on, i) => i == 0 || had[i - 1] != on), Is.EqualTo(new[] { MainTank, OffTank, MainTank, OffTank }));
    }

    [Test]
    public void AGuestsOwnProvokeIsWhatSavesTheMainTank([Range(0, 2)] int strat, [Values] bool presses)
    {
        var pressed = false;
        // Only the host works out where the strat has a person's seat.
        TestClient? host = null;
        var (run, _) = Play(strat, new PlayerSeat(MainTank), [new PlayerSeat(OffTank, BotControlled: false)], 0.1, (client, time) =>
        {
            if (client.IsHost) host = client;
            if (client.Seat != OffTank || client.Game.World.Party.Player is not { } me || !me.IsAlive() || host?.Game.World.Party.Get(OffTank)?.StratPath is not { } path) return;
            me.SetPosition(path.Position);
            if (!presses || pressed || time < 12f) return;
            pressed = true;
            JobActions.ApplyEffects(me, JobActions.Provoke, (ulong)Pandora(client)!.GameObjectId, Random.Shared);
        });
        if (presses) Assert.That(run.Deaths, Is.Empty, () => Deaths(run));
        else Assert.That(run.Deaths.Select(d => d.Role), Does.Contain(MainTank), () => Deaths(run));
    }
}
