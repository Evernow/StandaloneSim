using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using AnoMech.Scenarios.M12s;
using static AnoMech.Core.Game.Party.PartyRole;
using BNpcBaseId = AnoMech.Scenarios.M12s.M12sConstants.BNpcBaseId;
using StatusId = AnoMech.Scenarios.M12s.M12sConstants.StatusId;

namespace AnoMech.Tests;

// Everyone on a client of their own, a quarter of a second away: each guest's bot plays its seat by what its own
// client shows, in every region's strats.
public class M12sTogetherTests
{
    private static readonly PartyRole[] Hosts = [MeleeDpsA, MainTank, ShieldHealer];

    private static readonly ConnectionProfile FarAway = TestRelay.Perfect with { Name = "250 ms ping", UploadLatency = 0.125, DownloadLatency = 0.125, DownloadJitter = 0.03 };

    private static MultiplayerRun Play(M12sPart part, int strat, PartyRole host, int seed = 1, int runs = 1, Action<M12sSettings>? pick = null, Action<TestClient>? watch = null)
    {
        var guests = PerRole.All.Where(r => r != host).Select(r => new PlayerSeat(r)).ToList();
        var run = MultiplayerRun.Play(M12sPull.Fight(part), strat, seed, new PlayerSeat(host), guests, peerLink: FarAway, runs: runs, beforeFrame: client =>
        {
            M12sPull.HostPicks(client, part, pick);
            watch?.Invoke(client);
        });
        Assert.That(run.Failure, Is.Null);
        return run;
    }

    private static string Deaths(MultiplayerRun run) => string.Join(", ", run.Deaths.Select(d => $"{d.Role}: {d.Cause} at {d.Time:F1}s"));

    private static IEnumerable<M12sPart> Parts => Enum.GetValues<M12sPart>().Where(part => part is not (M12sPart.FirstPhase or M12sPart.SecondPhase));

    private static IEnumerable<TestCaseData> EveryStart() =>
        from part in Parts
        from strat in Enumerable.Range(0, 3)
        select new TestCaseData(part, strat).SetArgDisplayNames(part.ToString(), new[] { "NA", "EU", "JP" }[strat]);

    [TestCaseSource(nameof(EveryStart))]
    public void EverySeatOnItsOwnClientLives(M12sPart part, int strat)
    {
        var run = Play(part, strat, Hosts[((int)part + strat) % Hosts.Length]);
        Assert.That(run.Deaths, Is.Empty, () => Deaths(run));
    }

    [Test]
    public void SoDoTheyAfterARestart([ValueSource(nameof(Parts))] M12sPart part)
    {
        var strat = (int)part % 3;
        var run = Play(part, strat, Hosts[((int)part + strat + 1) % Hosts.Length], seed: 2, runs: 2);
        Assert.That(run.Deaths, Is.Empty, () => Deaths(run));
    }

    // The next pull finds the host where a hole is with one floor and a guest where one is with the other.
    [Test]
    public void NobodyStartsCurtainCallOverAHole([Values(1, 2, 3, 4)] int seed)
    {
        var over = new Dictionary<PartyRole, Vector3> { [MeleeDpsA] = new(15f, 0f, 0f), [CasterDps] = new(15f, 0f, 10f) };
        var began = new List<(PartyRole Who, Vector3 At)>();
        var run = Play(M12sPart.CurtainCall, 0, MeleeDpsA, seed, runs: 2, watch: client =>
        {
            if (!over.TryGetValue(client.Seat, out var hole) || client.Game.World.Party.Player is not { } player) return;
            if (client.Game.ActiveScenario is null) player.SetPosition(hole);
            else if (client.Game.World.Events.Elapsed is > 0f and < 0.1f) began.Add((client.Seat, player.Position));
        });
        Assert.That(run.Deaths, Is.Empty, () => Deaths(run));
        Assert.That(began.Select(b => b.Who).Distinct().Count(), Is.EqualTo(2));
        Assert.That(began.Where(b => M12sFloors.BesideAnyHole.IsOutside(b.At)), Is.Empty);
    }

    // What the host picked for the bots is what each guest's window says, with nothing of the guest's own.
    [Test]
    public void EveryGuestHasTheHostsPicks()
    {
        var seen = new Dictionary<PartyRole, string>();
        static string All(M12sSettings s) => $"{s.Part} {s.MortalSlayer} {s.Act1Busters} {s.Heads} {s.Replication1Way} {s.Replication2Way} {s.IdyllicDreamWay} {s.FirstSobat} {s.SecondSobat} {s.ThirdSobat}";
        Play(M12sPart.MutatingCells, 1, MeleeDpsA, pick: s =>
        {
            (s.MortalSlayer, s.Act1Busters, s.Heads) = (MortalSlayerPlan.Roles, Act1BusterPlan.OneInvulnerable, HeadsPlan.RunInOffTankInvulnerable);
            (s.Replication1Way, s.Replication2Way, s.IdyllicDreamWay) = (Replication1Plan.CloneRelative, Replication2Plan.Ushiko, IdyllicDreamPlan.OneAce);
            (s.FirstSobat, s.SecondSobat, s.ThirdSobat) = (SobatPlan.OffTank, SobatPlan.MainTank, SobatPlan.Both);
        }, watch: client =>
        {
            if (client.Game.ActiveScenario is M12sScenario { StartPoints: M12sSettings mine }) seen[client.Seat] = All(mine);
        });
        Assert.That(seen, Has.Count.EqualTo(8));
        Assert.That(seen.Values.Distinct(), Is.EqualTo(new[] { "MutatingCells Roles OneInvulnerable RunInOffTankInvulnerable CloneRelative Ushiko OneAce OffTank MainTank Both" }));
    }

    // Act 1's head is a part of him with a body of its own, and Mortal Slayer's orbs hang from him, on his own copy on every client.
    [TestCase(M12sPart.Act1, BNpcBaseId.Head)]
    [TestCase(M12sPart.MortalSlayer, BNpcBaseId.PurpleOrb)]
    [TestCase(M12sPart.MortalSlayer, BNpcBaseId.GreenOrb)]
    public void WhatBelongsToHimIsHisOnEveryClient(M12sPart part, uint kind)
    {
        var his = new Dictionary<PartyRole, HashSet<bool>>();
        Play(part, 0, MeleeDpsA, watch: client =>
        {
            var actors = client.Fake.BattleCharas.LiveNpcs.ToList();
            if (actors.FirstOrDefault(a => a.BaseId == BNpcBaseId.Lindwurm) is not { } him) return;
            foreach (var one in actors.Where(a => a.BaseId == kind))
                (his.TryGetValue(client.Seat, out var seen) ? seen : his[client.Seat] = []).Add(kind == BNpcBaseId.Head
                    ? (one.SubKind, one.ObjectType) == ((byte)11, him.EntityId)
                    : one.StatusSlots.Any(s => s.StatusId == StatusId.HangsBehindLindwurm && s.SourceEntityId == him.EntityId));
        });
        Assert.That(his, Has.Count.EqualTo(8));
        Assert.That(his.Values.SelectMany(seen => seen), Has.All.True);
    }
}
