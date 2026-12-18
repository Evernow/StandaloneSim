using AnoMech.Core.Game.Party;
using AnoMech.Scenarios.Umad.P3BlackHole;

namespace AnoMech.Tests;

// A peer Scholar's Eos is spawned by the host for every client: named the peer's own on its client
// alone (257 mine), with its row in that client's PetInfo (260) and nobody else's.
public class MultiplayerPetTests
{
    private sealed record Seen(byte PetRow, uint? BuddyOwner, uint OwnPlayer, Dictionary<uint, uint> MemberPets, List<uint> PetOwners, List<bool> PetsDrawn);

    [Test]
    public void APeerScholarsEosIsItsOwnOnItsClientAlone()
    {
        var seen = new Seen?[3];
        Action<TestClient> Look(int index) => client =>
        {
            var fake = client.Fake.BattleCharas;
            seen[index] = new Seen(fake.Buddy.PetRow, fake.PetBuddyObject?.OwnerId, fake.Player.EntityId,
                fake.Buddy.MemberPets.Where(m => m.Value is not (0 or 0xE0000000)).ToDictionary(),
                fake.Buddy.MemberPets.Values.Where(p => p is not (0 or 0xE0000000)).Select(p => fake.Find(p)?.OwnerId ?? 0).ToList(),
                fake.Buddy.MemberPets.Values.Where(p => p is not (0 or 0xE0000000)).Select(p => fake.Find(p)?.IsDrawObjectVisible ?? false).ToList());
        };
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, new PlayerSeat(PartyRole.MeleeDpsA),
            [new PlayerSeat(PartyRole.ShieldHealer), new PlayerSeat(PartyRole.CasterDps)], immortal: true, timeout: 12,
            inputs: [(8, 0, Look(0)), (8, 1, Look(1)), (8, 2, Look(2))]);
        Assert.That(run.Failure, Is.Null.Or.Contains("the fight to end"));
        var (host, scholar, other) = (seen[0]!, seen[1]!, seen[2]!);
        Assert.Multiple(() =>
        {
            Assert.That(scholar.PetRow, Is.EqualTo(6));
            Assert.That(scholar.BuddyOwner, Is.EqualTo(scholar.OwnPlayer));
            Assert.That(scholar.MemberPets.Keys, Is.EqualTo(new[] { scholar.OwnPlayer }));
            Assert.That(other.PetRow, Is.EqualTo(0));
            Assert.That(other.BuddyOwner, Is.Null);
            Assert.That(other.MemberPets, Has.Count.EqualTo(1));
            Assert.That(other.PetOwners, Is.EqualTo(other.MemberPets.Keys.ToList()));
            Assert.That(host.PetRow, Is.EqualTo(0));
            Assert.That(host.BuddyOwner, Is.Null);
            Assert.That(host.MemberPets, Has.Count.EqualTo(1));
            Assert.That(host.PetOwners, Is.EqualTo(host.MemberPets.Keys.ToList()));
            // The walk-in faded in on every client.
            Assert.That(new[] { host, scholar, other }.SelectMany(s => s.PetsDrawn), Is.EqualTo(new[] { true, true, true }));
        });
    }

    // Retail's walk-in comes with its owner's zone-in: every client shows the peer Scholar's Eos a
    // fade-in after its party is seated there, well before the run starts.
    [Test]
    public void AWalkInPetIsDrawnOnEveryClientWithItsOwnersZoneIn()
    {
        ISessionNetwork? net = null;
        var seated = new Dictionary<string, double>();
        var drawn = new Dictionary<string, double>();
        var started = new Dictionary<string, double>();
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, new PlayerSeat(PartyRole.MeleeDpsA),
            [new PlayerSeat(PartyRole.ShieldHealer), new PlayerSeat(PartyRole.CasterDps)], immortal: true, timeout: 4,
            network: n => net = n,
            beforeFrame: client =>
            {
                var now = net!.Now;
                if (!client.Game.World.Map.IsInInstance || client.Game.World.Party.Get(PartyRole.ShieldHealer) is not { } scholar) return;
                seated.TryAdd(client.Name, now);
                if (client.Game.ActiveScenario != null) started.TryAdd(client.Name, now);
                var fake = client.Fake.BattleCharas;
                if (fake.Buddy.MemberPets.TryGetValue(scholar.EntityId, out var pet) && fake.Find(pet) is { IsDrawObjectVisible: true })
                    drawn.TryAdd(client.Name, now);
            });
        Assert.That(run.Failure, Is.Null.Or.Contains("the fight to end"));
        var clients = run.Peers.Prepend(run.Host).Select(c => c.Name).ToList();
        foreach (var name in clients)
            TestContext.Out.WriteLine($"{name}: seated {seated.GetValueOrDefault(name):F2}, drawn {drawn.GetValueOrDefault(name):F2}, started {started.GetValueOrDefault(name):F2}");
        Assert.Multiple(() =>
        {
            foreach (var name in clients)
            {
                Assert.That(drawn.ContainsKey(name), $"{name} never drew the Eos");
                if (!drawn.ContainsKey(name)) continue;
                Assert.That(drawn[name] - seated[name], Is.LessThanOrEqualTo(WalkInFadeIn), $"{name}: drawn {drawn[name] - seated[name]:F2}s after its seating");
                Assert.That(drawn[name], Is.LessThan(started[name]), $"{name}: drawn after its run started");
            }
        });
    }

    // Retail's FadeIn after the zone-in, and a frame or two of the client building the spawn.
    private const double WalkInFadeIn = 1.2;
}
