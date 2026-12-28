using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Umad.P3BlackHole;
using FFXIVClientStructs.FFXIV.Client.Game;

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

    private const uint SeraphPress = 16545, SeraphBody = 10487, EosBody = 1008;

    // A guest whose rotation starts with a pet out has it on every client for what is left of its time. The
    // other guest's job has no such pet, and nobody sees one of theirs.
    [Test]
    public void AGuestsPetThatIsOutAtTheStartIsOutForEveryone()
    {
        const float age = 12f, seraphStays = 22f;
        var seen = new Dictionary<(double At, int Client), List<(uint Owner, uint Body)>>();
        Action<TestClient> Look(double at, int index) => client => seen[(at, index)] =
            client.Fake.BattleCharas.LiveNpcs.Where(n => n.IsDrawObjectVisible && n.BaseId is SeraphBody or EosBody).Select(n => (n.OwnerId, n.BaseId)).ToList();
        Action<TestClient> Out(uint press) => _ => Plugin.Multiplayer.ReportPetOut(new PetOut(press, age), 0);
        double[] looks = [5, 2 + seraphStays - age + 4];
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, new PlayerSeat(PartyRole.MeleeDpsA),
            [new PlayerSeat(PartyRole.ShieldHealer), new PlayerSeat(PartyRole.CasterDps)], immortal: true, timeout: 18,
            inputs: [(2, 1, Out(SeraphPress)), (2, 2, Out(SeraphPress)), .. from at in looks from client in Enumerable.Range(0, 3) select (at, client, Look(at, client))]);
        Assert.That(run.Failure, Is.Null.Or.Contains("the fight to end"));
        Assert.Multiple(() =>
        {
            for (var client = 0; client < 3; client++)
            {
                Assert.That(seen[(looks[0], client)].Select(p => p.Body), Is.EqualTo(new[] { SeraphBody }), $"client {client}, while she is out");
                Assert.That(seen[(looks[1], client)].Select(p => p.Body), Is.EqualTo(new[] { EosBody }), $"client {client}, after her time");
            }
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

    private const uint LivingShadow = 16472, EsteemBase = 10489;

    // A peer Dark Knight's Living Shadow is drawn on every client in its own looks, never the bare
    // default body a client builds a human model as without them.
    [Test]
    public void APeerDarkKnightsShadowIsDrawnInItsLooksOnEveryClient()
    {
        var seen = new Dictionary<string, (bool Drawn, List<string> DefaultBodies)>();
        Action<TestClient> Look = client =>
        {
            var fake = client.Fake.BattleCharas;
            seen[client.Name] = (fake.LiveNpcs.Any(n => n.BaseId == EsteemBase && n.IsDrawObjectVisible),
                DefaultBody.Drawn(fake).Select(n => $"{n.Name} (ModelChara {n.ModelCharaId})").ToList());
        };
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, new PlayerSeat(PartyRole.MeleeDpsA),
            [new PlayerSeat(PartyRole.OffTank), new PlayerSeat(PartyRole.CasterDps)], immortal: true, timeout: 8,
            configure: client => { if (client.Seat == PartyRole.OffTank) client.Fake.BattleCharas.Player.ClassJob = (byte)JobId.DarkKnight; },
            inputs: [(3, 1, PressLivingShadow), (6, 0, Look), (6, 1, Look), (6, 2, Look)]);
        Assert.That(run.Failure, Is.Null.Or.Contains("the fight to end"));
        Assert.That(run.InputsLeft, Is.Zero, "the inputs the fight ended before");
        Assert.Multiple(() =>
        {
            foreach (var (name, (drawn, defaultBodies)) in seen)
            {
                Assert.That(drawn, $"{name} draws the shadow");
                Assert.That(defaultBodies, Is.Empty, $"{name} draws these in the default body");
            }
        });
    }

    private static void PressLivingShadow(TestClient client)
    {
        var boss = client.Game.World.Children.OfType<SimEnemy>().First(e => e.IsActive);
        client.Fake.UserActions.Act(new PlayerAction(PlayerActionStep.Resolved, ActionType.Action, LivingShadow, (ulong)boss.GameObjectId));
    }
}
