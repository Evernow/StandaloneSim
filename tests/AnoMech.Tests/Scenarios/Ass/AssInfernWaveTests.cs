using System.Globalization;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios.Ass.Banishment;
using AnoMech.Scenarios.Ass.FinalBrand;
using ActionId = AnoMech.Scenarios.Ass.AssConstants.ActionId;
using BNpcBaseId = AnoMech.Scenarios.Ass.AssConstants.BNpcBaseId;

namespace AnoMech.Tests;

// Infern Wave as each client is shown it, the host's and a joined player's: a cone comes out of the
// actor its effect plays on, so that has to stand on a pole, and each pole's two cones point at the two
// players nearest it.
public class AssInfernWaveTests
{
    private const float OnThePole = 0.1f;
    // How far a baiter's own copy may stand from the middle of the cone: another client's player is
    // drawn a few frames behind.
    private const float OnTheAxis = 1f;

    // Four poles, two players each.
    private const int Cones = 8;

    private static IEnumerable<TestCaseData> Runs()
        => from scenario in new[] { typeof(AssBanishmentScenario), typeof(AssFinalBrandScenario) }
           from seed in new[] { 1, 2 }
           select new TestCaseData(scenario, seed);

    [TestCaseSource(nameof(Runs))]
    public void EachPoleFiresAtItsTwoNearestPlayersOnEveryClient(Type scenario, int seed)
    {
        var shown = new Dictionary<string, List<Cone>>();
        var read = new Dictionary<string, int>();
        var run = MultiplayerRun.Play(scenario, 0, seed, new PlayerSeat(PartyRole.MainTank), [new PlayerSeat(PartyRole.PhysRangedDps)],
            beforeFrame: client =>
            {
                var rows = client.Fake.Timeline.Rows;
                foreach (var row in rows.Skip(read.GetValueOrDefault(client.Name)))
                    if (row["kind"] == "ability" && row["id"] == ActionId.InfernWaveCone.ToString(CultureInfo.InvariantCulture))
                        (shown.TryGetValue(client.Name, out var list) ? list : shown[client.Name] = []).Add(Read(client, row));
                read[client.Name] = rows.Count;
            });
        Assert.That(run.Failure, Is.Null);
        Assert.Multiple(() =>
        {
            foreach (var client in run.Peers.Prepend(run.Host))
            {
                var seen = shown.GetValueOrDefault(client.Name) ?? [];
                Assert.That(seen, Has.Count.EqualTo(Cones), $"{client.Name}: cones shown");
                foreach (var cone in seen)
                {
                    Assert.That(cone.FromPole, Is.LessThan(OnThePole), $"{client.Name}: the cone at {cone.At:F2} comes out of {cone.From}, off the poles by");
                    Assert.That(cone.OffAxis, Is.LessThan(OnTheAxis), $"{client.Name}: the cone at {cone.At:F2} misses {cone.Baiter}, one of its pole's two nearest, by");
                }
                Assert.That(seen.GroupBy(c => (c.Pole, Wave: MathF.Round(c.At))).Select(g => g.Select(c => c.Baiter).Distinct().Count()),
                    Is.All.EqualTo(2), $"{client.Name}: players each pole fired at");
            }
        });
    }

    private sealed record Cone(float At, string From, uint Pole, float FromPole, PartyRole Baiter, float OffAxis);

    private static Cone Read(TestClient client, Dictionary<string, string> row)
    {
        var fake = client.Fake.BattleCharas;
        var source = fake.Find(uint.Parse(row["target"], NumberStyles.HexNumber))!;
        var caster = fake.Find(uint.Parse(row["actor"], NumberStyles.HexNumber))!;
        var pole = fake.LiveNpcs.Where(n => n.BaseId == BNpcBaseId.Beacon).MinBy(n => Flat(n.Position, caster.Position))!;
        var rotation = ShownRun.Number(row, "rot");
        var axis = new Vector2(MathF.Sin(rotation), MathF.Cos(rotation));
        var baiters = Enum.GetValues<PartyRole>()
            .Select(role => (Role: role, Actor: client.Game.World.Party.Get(role) is { } m ? fake.Find(m.EntityId) : null))
            .Where(m => m.Actor != null)
            .OrderBy(m => Flat(m.Actor!.Position, pole.Position)).Take(2)
            .Select(m => (m.Role, Off: OffAxis(m.Actor!.Position, pole.Position, axis)));
        var (baiter, off) = baiters.MinBy(b => b.Off);
        return new Cone(ShownRun.Time(row), source.Name, pole.EntityId, Flat(source.Position, pole.Position), baiter, off);
    }

    private static float OffAxis(Vector3 at, Vector3 from, Vector2 axis)
    {
        var to = new Vector2(at.X - from.X, at.Z - from.Z);
        return Vector2.Dot(to, axis) <= 0f ? to.Length() : MathF.Abs(to.X * axis.Y - to.Y * axis.X);
    }

    private static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new(a.X, a.Z), new(b.X, b.Z));
}
