using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.M12s;
using static AnoMech.Scenarios.M12s.M12sConstants;
using static AnoMech.Tests.M12sPull;

namespace AnoMech.Tests;

// The rows of the enemy list below his own, all through the second phase: who joins them when, under which letter
// and in which row, and when it is gone again. What it says is from recordings of the real fight.
public class M12sEnemyListTests
{
    // Each time something joins or leaves: every row, by its letter and by what and where it is.
    private static IReadOnlyList<(float At, string[] Rows)> Watch(M12sPart start, float until, int seed = 1, Action<RollPins>? pin = null, Func<SimEnemy, string>? named = null)
    {
        var seen = new List<(float At, string[] Rows)>();
        var had = new List<uint>();
        var run = ScenarioRun.Execute(Fight(start), Na, Seed(seed), new ScenarioRunOptions
        {
            Start = StartAt(start), StopAt = On(until, start), Overrides = o => pin?.Invoke((RollPins)o), WriteArtifactsOnFailure = false, PacketSpawnFrames = (10, 10),
            Probe = p =>
            {
                var list = (FakeHaterList)Natives.HaterList;
                if (list.Shown.Count > 0) Assert.That(list.BoxOf(list.Shown[0].EntityId), Is.EqualTo('A'), "he is at the top");
                var now = list.Shown.Skip(1).Select(h => h.EntityId).ToList();
                if (now.SequenceEqual(had)) return;
                had = now;
                var enemies = p.World.Children.OfType<SimEnemy>().ToDictionary(e => e.EntityId);
                seen.Add((p.Time - On(0f, start), now.Select(id => $"{list.BoxOf(id)} {(named ?? Place)(enemies[id])}").ToArray()));
            },
        });
        Assert.That(run.Passed, run.ToString());
        return seen;
    }

    private static string Place(SimEnemy enemy) => $"{MathF.Round(enemy.Position.X) + 0f},{MathF.Round(enemy.Position.Z) + 0f}";

    private static void Shows(IReadOnlyList<(float At, string[] Rows)> seen, params (float At, string Rows)[] expected) => Assert.Multiple(() =>
    {
        Assert.That(seen.Select(s => string.Join(" | ", s.Rows)), Is.EqualTo(expected.Select(e => e.Rows)));
        Assert.That(seen.Select(s => s.At), Is.EqualTo(expected.Select(e => e.At)).Within(0.06f));
    });

    [Test]
    public void ReplicationOnesClones()
    {
        var orders = new HashSet<string>();
        for (var seed = 1; seed <= 3; seed++)
        {
            var seen = Watch(M12sPart.Replication1, 60f, seed);
            Shows(seen.Take(1).ToList(), (25.93f, "M 0,-14 | J -14,0 | K 0,14 | L 14,0"));
            Assert.That(seen.Select(s => s.At), Is.EqualTo(new[] { 25.93f, 43.14f, 56.48f, 56.78f }).Within(0.06f));
            Assert.That(seen.Select(s => s.Rows.Length), Is.EqualTo(new[] { 4, 8, 2, 0 }));
            Assert.That(Letters(seen[1].Rows).Order(), Is.EqualTo("BCDEFGHI"));
            orders.Add(Letters(seen[1].Rows));
        }
        Assert.That(orders, Has.Count.GreaterThan(1), "the eight come in any order");

        static string Letters(string[] rows) => string.Concat(rows.Select(r => r[0]));
    }

    [Test]
    public void ReplicationTwosClones() => Shows(
        Watch(M12sPart.Replication2, 140f, pin: o => o.Pin(M12sRolls.CloneRing, [CloneAttack.Slam, CloneAttack.Burst, CloneAttack.Projection, CloneAttack.Projection, CloneAttack.Burst, CloneAttack.Slam]), named: Seat()),
        (103.43f, "G 0,-10 | B -9,-5 | C -9,5 | D 0,10 | E 9,5 | F 9,-5"),
        (123.36f, "G 0,-10 | B -9,-5 | D 0,10 | E 9,5"),
        (130.18f, "G 0,-10 | B -9,-5"),
        (131.13f, ""));

    [Test]
    public void MutatingCellsHolesAndSpheres()
    {
        for (var seed = 1; seed <= 3; seed++)
        {
            var seen = Watch(M12sPart.MutatingCells, 225f, seed, named: enemy => $"{Kind(enemy.BNpcBaseId)} {(enemy.Position.X > 0f ? "E" : "W")}");
            Shows(seen.Take(2).ToList(), (182.81f, "B hole E | C hole W"), (184.38f, "B hole E | C hole W | D water E | E water W | F wind E | G wind W | H thunder E | I thunder W | J fire E | K fire W"));
            Assert.That(seen.Skip(2).Select(s => s.At), Is.EqualTo(new[] { 195.27f, 198.3f, 201.3f, 220.18f }).Within(0.06f));
            Assert.That(seen.Skip(2).Select(s => s.Rows.Length), Is.EqualTo(new[] { 8, 4, 2, 0 }), "each sphere until it is in its hole");
            Assert.That(seen[4].Rows, Is.EqualTo(seen[0].Rows));
        }

        static string Kind(uint baseId) => baseId switch
        {
            BNpcBaseId.BlackHole => "hole",
            BNpcBaseId.WaterSphere => "water",
            BNpcBaseId.WindSphere => "wind",
            BNpcBaseId.ThunderSphere => "thunder",
            _ => "fire",
        };
    }

    [TestCase(true, true, "J 0,12 | K 0,4 | L 0,-12")]
    [TestCase(true, false, "J 0,-12 | K 0,4 | L 0,12")]
    [TestCase(false, true, "J 0,-12 | K 0,4 | L 0,12")]
    public void IdyllicDreamsClones(bool sidewaysIsNorth, bool tearTakesSideways, string three) => Shows(
        Watch(M12sPart.IdyllicDream, 384f, pin: Dream(sidewaysIsNorth, tearTakesSideways), named: Seat()),
        (294.95f, three),
        (302.4f, ""),
        (313.55f, "B 0,-10 | F 0,10"),
        (314.57f, "B 0,-10 | F 0,10 | C 7,-7 | G -7,7"),
        (315.55f, "B 0,-10 | F 0,10 | C 7,-7 | G -7,7 | D 10,0 | H -10,0"),
        (316.58f, "B 0,-10 | F 0,10 | C 7,-7 | G -7,7 | D 10,0 | H -10,0 | E 7,7 | I -7,-7"),
        (328.08f, three),
        (356.92f, "B 0,-10 | C 7,-7 | D 10,0 | E 7,7 | F 0,10 | G -7,7 | H -10,0 | I -7,-7"),
        (366.15f, "C 7,-7 | D 10,0 | E 7,7 | G -7,7 | H -10,0 | I -7,-7"),
        (371.19f, "D 10,0 | E 7,7 | H -10,0 | I -7,-7"),
        (376.18f, "E 7,7 | I -7,-7"),
        (381.16f, ""));

    // The one the tear takes has the last of the three letters. Its tears have their own.
    [Test]
    public void IdyllicDreamsClonesAndTears([Values] bool tearTakesSideways)
    {
        var (stays, swallowed) = tearTakesSideways ? ("0,12", "0,-12") : ("0,-12", "0,12");
        Shows(Watch(M12sPart.IdyllicTowers, 462f, pin: o =>
            {
                Dream(true, tearTakesSideways)(o);
                o.Pin(M12sRolls.KickPlatform, Direction.W);
            }),
            (387.49f, $"J {stays} | K 0,4 | L {swallowed}"),
            (410.2f, $"J {stays} | K 0,4 | L {swallowed} | M 14,0"),
            (412.73f, $"J {stays} | K 0,4 | M 14,0"),
            (414.1f, $"J {stays} | K 0,4"),
            (423.51f, ""),
            (438.84f, "J 14,0 | K -14,0"),
            (444.05f, ""),
            (448.52f, "N 0,-15"),
            (451.37f, "N 0,-15 | L 0,-8"),
            (452.76f, "L 0,-8"),
            (459.6f, ""));
    }

    [Test]
    public void ArcadianHellsClones()
    {
        var orders = new HashSet<string>();
        for (var seed = 1; seed <= 3; seed++)
        {
            var seen = Watch(M12sPart.ArcadianHell, 535f, seed);
            Shows(seen.Take(1).ToList(), (499.39f, "V 10,0 | W -10,0 | X 0,-10 | Y 0,10"));
            Assert.That(seen.Skip(1).Select(s => s.At), Is.EqualTo(new[] { 514.57f, 532.42f }).Within(0.06f));
            Assert.That(seen[1].Rows.Order(), Is.EqualTo(new[] { "B 10,5", "C 10,-5", "D -10,-5", "E -10,5", "F 5,-10", "G -5,-10", "H -5,10", "I 5,10" }));
            Assert.That(seen[2].Rows.Select(r => r[0]).Order(), Is.EqualTo("JKLMNOPQRSTUVWXY"));
            orders.Add(string.Join(' ', seen[1].Rows));
        }
        Assert.That(orders, Has.Count.GreaterThan(1), "the eight come in any order");
    }

    // Where each was when it joined.
    private static Func<SimEnemy, string> Seat()
    {
        var seats = new Dictionary<uint, string>();
        return enemy => seats.TryGetValue(enemy.EntityId, out var at) ? at : seats[enemy.EntityId] = Place(enemy);
    }

    private static Action<RollPins> Dream(bool sidewaysIsNorth, bool tearTakesSideways) => o =>
    {
        o.Pin(M12sRolls.SidewaysClone, sidewaysIsNorth ? Direction.N : Direction.S);
        o.Pin(M12sRolls.TearTakesSideways, tearTakesSideways);
    };
}
