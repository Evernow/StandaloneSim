using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.M12s;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Tests.M12sPull;

namespace AnoMech.Tests;

// How every client shows whoever a mechanic throws through the air: its own player, the others and the bots all fly up
// and come down where they land, and nothing drags a copy along the ground meanwhile. Whoever lands beside the platforms
// lies in the same place for everybody. In M12S, whose wind meteors throw M1 and C here.
public class LaunchedPlayerTests
{
    private static readonly PartyRole[] Thrown = [MeleeDpsA, CasterDps];
    private static readonly PartyRole[] Clockwise = [MainTank, OffTank, RegenHealer, ShieldHealer, MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps];

    private static readonly ConnectionProfile LongLine = TestRelay.Perfect with
    {
        Name = "250 ms ping", UploadLatency = 0.125, DownloadLatency = 0.125, DownloadJitter = 0.03,
    };

    private static IEnumerable<TestCaseData> Cases() =>
        from host in new[] { MeleeDpsA, OffTank }
        from link in new[] { TestRelay.Perfect, LongLine }
        select new TestCaseData(host, link).SetArgDisplayNames(host == MeleeDpsA ? "the host and a guest are thrown" : "a bot and a guest are thrown", link.Name);

    [TestCaseSource(nameof(Cases))]
    public void EveryClientShowsThemFly(PartyRole host, ConnectionProfile link)
    {
        var seen = Watch(host, link, On(393.5f, M12sPart.IdyllicTowers), fall: false);
        foreach (var ((viewer, seat), way) in seen)
        {
            var who = $"{viewer}'s view of {seat}";
            Assert.That(way.Max(w => w.At.Y), Is.InRange(18f, 22f), who);
            var up = way.Where(w => w.At.Y > 0.5f).ToList();
            Assert.That(up[^1].Time - up[0].Time, Is.EqualTo(2.4f).Within(0.15f), $"{who}: in the air");
            Assert.That(Vector3.Distance(up[0].At, up[^1].At), Is.GreaterThan(20f), $"{who}: how far");
            Assert.That(Vector3.Distance(up[^1].At, LandedAt(seat)), Is.LessThan(0.5f), $"{who}: where they land");
        }

        Vector3 LandedAt(PartyRole seat) => seen[(seat == CasterDps ? "Peer1" : "Host", seat)].Last(w => w.At.Y > 0.5f).At;
    }

    [Test]
    public void EveryClientShowsTheirBodiesInTheEast()
    {
        var seen = Watch(MeleeDpsA, LongLine, On(395f, M12sPart.IdyllicTowers), fall: true);
        foreach (var ((viewer, seat), way) in seen) Assert.That(Vector3.Distance(way[^1].At, new Vector3(14f, 0f, 0f)), Is.LessThan(0.1f), $"{viewer}'s view of {seat}");
    }

    // Where each client had the two, from the throw on.
    private static Dictionary<(string Viewer, PartyRole Seat), List<(float Time, Vector3 At)>> Watch(PartyRole host, ConnectionProfile link, float until, bool fall)
    {
        var seen = new Dictionary<(string, PartyRole), List<(float, Vector3)>>();
        var (thrownAt, steppedOut) = (On(389f, M12sPart.IdyllicTowers), new HashSet<PartyRole>());
        var run = MultiplayerRun.Play(typeof(M12sP2LindwurmIIScenario), Na, 1, new PlayerSeat(host, BotControlled: !fall), [new PlayerSeat(CasterDps, BotControlled: !fall), new PlayerSeat(MainTank)], peerLink: link, stopAt: until,
            start: StartAt(M12sPart.IdyllicTowers),
            configure: client =>
            {
                if (client.IsHost) client.Do(() => Pin(client.Game.Catalog.Scenarios.Single(s => s is M12sP2LindwurmIIScenario).Pins!));
            },
            beforeFrame: client =>
            {
                if (client.Game.ActiveScenario is null) return;
                var now = client.Game.Events.Elapsed;
                // Someone who only walks into the tower, too far to its south.
                if (fall && Thrown.Contains(client.Seat) && now > thrownAt - 1.5f && steppedOut.Add(client.Seat))
                    client.Fake.BattleCharas.Player.Teleport(new Vector3(100f, 0f, 100f) + (client.Seat == CasterDps ? M12sSplitStage.Towers[0] : M12sSplitStage.Towers[4]) + new Vector3(0f, 0f, 2.5f), 0f);
                if (now < thrownAt) return;
                foreach (var seat in Thrown)
                    if (client.Game.World.Party.Get(seat)?.Proxy is { } shown)
                    {
                        if (!seen.TryGetValue((client.Name, seat), out var way)) seen[(client.Name, seat)] = way = [];
                        way.Add((now, shown.Position - new Vector3(100f, 0f, 100f)));
                    }
            });
        Assert.That(run.Failure, Is.Null);
        Assert.That(seen, Has.Count.EqualTo(6));
        return seen;
    }

    private static void Pin(RollPins o)
    {
        for (var i = 0; i < 8; i++) o.Pin(M12sRolls.DreamPlaces, Clockwise[i], Direction.All[i]);
        o.Pin(M12sRolls.ArcadianArcanumOn, RoleGroup.Supports);
        o.Pin(M12sRolls.DarkIsOutsideWest, true);
    }
}
