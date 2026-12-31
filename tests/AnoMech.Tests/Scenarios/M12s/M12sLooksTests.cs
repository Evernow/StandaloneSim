using System.Globalization;
using System.Text.RegularExpressions;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using AnoMech.Scenarios.M12s;
using static AnoMech.Scenarios.M12s.M12sConstants;
using static AnoMech.Tests.M12sPull;

namespace AnoMech.Tests;

public class M12sLooksTests
{
    private const string Weapon = "0x0", Combat = "0x4", Parts = "0x31";
    private const int LeftArm = 0x04, RightArm = 0x08, DragonArms = 0x03, Rest = 0xF0;

    [TestCase(M12sPart.FirstPhase, LeftArm | RightArm | Rest)]
    [TestCase(M12sPart.MortalSlayer, LeftArm | RightArm | Rest)]
    [TestCase(M12sPart.Act1, LeftArm | RightArm | Rest)]
    [TestCase(M12sPart.Act2, LeftArm | RightArm | Rest)]
    [TestCase(M12sPart.Act3, Rest)]
    [TestCase(M12sPart.CurtainCall, DragonArms | Rest)]
    [TestCase(M12sPart.SecondMortalSlayer, Rest)]
    [TestCase(M12sPart.Slaughtershed, LeftArm | RightArm | Rest)]
    public void LindwurmStartsWithTheArmsHeHasByThen(M12sPart start, int arms)
        => Assert.That(PartsShown(Play(start, M12sSettings.Of(start).Start + 3f))[0], Is.EqualTo(arms));

    [Test]
    public void HeKeepsBothArmsUntilOneTurnsIntoADragon()
    {
        Assert.That(PartsShown(Play(M12sPart.MortalSlayer, 50f)), Is.EqualTo(new[] { LeftArm | RightArm | Rest }));
        Assert.That(PartsShown(Play(M12sPart.Act1, 60f)), Is.EqualTo(new[] { LeftArm | RightArm | Rest, RightArm | 0x01 | Rest }));
    }

    // From the recordings.
    private static readonly (float At, byte Light)[] Lights =
        [(-60f, 105), (260.38f, 106), (281.71f, 107), (300.35f, 106), (326.03f, 107), (354.85f, 106), (385.43f, 107), (421.46f, 106), (436.76f, 107), (444.27f, 106), (462.81f, 105)];

    [TestCase(M12sPart.SecondPhase)]
    [TestCase(M12sPart.MutatingCells)]
    [TestCase(M12sPart.IdyllicDream)]
    [TestCase(M12sPart.IdyllicTowers)]
    [TestCase(M12sPart.ArcadianHell)]
    public void TheLightChangesWithEveryVision(M12sPart start)
    {
        var seen = Play(start, 470f, AfterStart.KeepGoing).Of("weather").Select(row => (At: MathF.Max(ShownRun.Time(row), 0f), Light: byte.Parse(row["id"], CultureInfo.InvariantCulture))).ToList();
        var expected = Lights.Where(l => On(l.At, start) > 0f).Prepend(Lights.Last(l => On(l.At, start) <= 0f)).ToList();
        Assert.That(seen.Select(s => s.Light), Is.EqualTo(expected.Select(l => l.Light)));
        foreach (var ((at, light), (real, _)) in seen.Zip(expected).Skip(1)) Assert.That(at, Is.EqualTo(On(real, start)).Within(0.1f), $"{light} at {real}");
    }

    [Test]
    public void OnlyTheBossesStandReadyToFight()
    {
        var came = new List<(uint Kind, HashSet<string> Ready)>();
        foreach (var (phase, until) in new[] { (M12sPart.FirstPhase, 436f), (M12sPart.SecondPhase, 535f) })
        {
            var there = new Dictionary<string, HashSet<string>>();
            foreach (var row in Play(phase, until).Rows) See(row, there);
        }

        void See(Dictionary<string, string> row, Dictionary<string, HashSet<string>> there)
        {
            if (row["kind"] == "spawn") came.Add((uint.Parse(row["id"], CultureInfo.InvariantCulture), there[row["actor"]] = []));
            else if (row["kind"] == "ac" && row["id"] is Weapon or Combat && row["p"].StartsWith("0x1") && there.TryGetValue(row["actor"], out var ready)) ready.Add(row["id"]);
        }

        Assert.Multiple(() =>
        {
            foreach (var kind in typeof(BNpcBaseId).GetFields())
            {
                var those = came.Where(enemy => enemy.Kind == (uint)kind.GetRawConstantValue()!).ToList();
                Assert.That(those, Is.Not.Empty, $"no {kind.Name} came");
                var isBoss = kind.Name is nameof(BNpcBaseId.Lindwurm) or nameof(BNpcBaseId.LindwurmII) or nameof(BNpcBaseId.AutoAttacker);
                Assert.That(those.Count(enemy => enemy.Ready.Count == (isBoss ? 2 : 0)), Is.EqualTo(those.Count), kind.Name);
            }
        });
    }

    [TestCase(M12sPart.Replication1, 12.25f)]
    [TestCase(M12sPart.MutatingCells, 168.08f)]
    [TestCase(M12sPart.IdyllicDream, 251.02f)]
    public void HeLandsTheWayHeLeaptAndOnlyThenTurnsNorth(M12sPart start, float leaps)
    {
        var shown = Play(start, leaps + 3.2f).Rows;
        var he = shown.Last(row => row["kind"] == "spawn" && row["id"] == $"{BNpcBaseId.LindwurmII}")["actor"];
        var leapt = LooksAt(leaps + 0.85f);
        Assert.That(FromNorth(leapt), Is.GreaterThan(20f));
        Assert.That(LooksAt(leaps + 1.1f), Is.EqualTo(leapt).Within(0.01f));
        Assert.That(LooksAt(leaps + 2f), Is.EqualTo(leapt).Within(0.01f));
        Assert.That(FromNorth(LooksAt(leaps + 2.8f)), Is.LessThan(1f));

        float LooksAt(float time) => ShownRun.Number(shown.Last(row => row["actor"] == he && row["kind"] is "set_pos" or "move" && ShownRun.Time(row) <= On(time, start)), "rot");
        static float FromNorth(float rotation) => float.RadiansToDegrees(MathF.Abs(MathF.IEEERemainder(rotation - MathF.PI, MathF.Tau)));
    }

    private static ShownRun Play(M12sPart start, float until, AfterStart then = AfterStart.Stop) => ShownRun.Execute(Fight(start), Na, 1, new ScenarioRunOptions
    {
        Start = StartAt(start, then), StopAt = On(until, start),
    });

    // One after the other, as his model shows them.
    private static int[] PartsShown(ShownRun shown)
    {
        var spawn = shown.Of("spawn", BNpcBaseId.Lindwurm).Single();
        var later = shown.Of("ac").Where(row => row["actor"] == spawn["actor"] && row["id"] == Parts).Select(row => Hex(row["p"].Split(',')[0]));
        return [Regex.Match(spawn["detail"], @"mode_attr=(0x\w+)") is { Success: true } at ? Hex(at.Groups[1].Value) : 0, .. later];
    }

    private static int Hex(string number) => int.Parse(number[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
}
