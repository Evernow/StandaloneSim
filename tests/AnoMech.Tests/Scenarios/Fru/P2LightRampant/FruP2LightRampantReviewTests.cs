using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P2LightRampant;

namespace AnoMech.Tests;

// The tip for a missed tower tells the walk the strat's bots make: around the middle first where they even out there,
// and as far out in the tower as they stand.
public class FruP2LightRampantReviewTests
{
    private const float EvenedOutAt = 12.3f, JustBeforeTheTowers = 18.7f;
    private const float AroundTheMiddle = 8f, OnTheOuterEdge = 17f;
    private static readonly string[] Octants = ["north", "northeast", "east", "southeast", "south", "southwest", "west", "northwest"];

    [Test]
    public void TheTowerTipIsTheWalkTheBotsMake([Range(0, 2)] int strat, [Values] PartyRole seat)
    {
        var early = new Dictionary<PartyRole, Vector2>();
        var late = new Dictionary<PartyRole, Vector2>();
        var chained = new List<PartyRole>();
        var stray = Astray.Walk(seat, 16.5f, 19.5f, home => home * 0.3f);
        var run = ScenarioRun.Execute(typeof(FruP2LightRampantScenario), strat, 1 + (int)seat, new ScenarioRunOptions
        {
            PlayerRole = seat,
            WriteArtifactsOnFailure = false,
            Overrides = o =>
            {
                var duty = ((FruP2LightRampantStateOverrides)o).Duty;
                duty[seat] = LightRampantDuty.Tether;
                duty[PerRole.All[((int)seat + 3) % 8]] = LightRampantDuty.Bait;
                duty[PerRole.All[((int)seat + 6) % 8]] = LightRampantDuty.Bait;
                chained.AddRange(PerRole.All.Where(r => r != PerRole.All[((int)seat + 3) % 8] && r != PerRole.All[((int)seat + 6) % 8]));
            },
            Takeovers = [new Takeover(15.5f, null)],
            Probe = p =>
            {
                if (p.Crossed(EvenedOutAt)) foreach (var role in chained) early[role] = Flat(p.Member(role)!.Position);
                if (p.Crossed(JustBeforeTheTowers)) foreach (var role in chained) late[role] = Flat(p.Member(role)!.Position);
                stray(p);
            },
        });
        Assert.That(run.Review?.Mistakes, Is.Not.Null.And.Not.Empty, run.ToString);
        var fix = run.Review!.Mistakes[0].Fixes.Single(f => f.Role == seat);
        var tip = Voice.Render(fix.Instead, seat, run.Review.Seats);
        TestContext.Out.WriteLine($"{tip}\n{Voice.Render(fix.Why, seat, run.Review.Seats)}");

        var evenOut = early.Values.All(at => at.Length() < AroundTheMiddle);
        var place = Octants[(int)MathF.Round(MathF.Atan2(early[seat].X, -early[seat].Y) / (MathF.Tau / 8f) + 8f) % 8];
        Assert.Multiple(() =>
        {
            Assert.That(tip, evenOut ? Does.Contain($"small diamond around the middle, three north and three south. Your place in it was {place}") : Does.Not.Contain("diamond"));
            Assert.That(tip, late.Where(m => m.Key != seat).All(m => m.Value.Length() > OnTheOuterEdge) ? Does.Contain("outer edge") : Does.Not.Contain("outer edge"));
        });
    }

    private static Vector2 Flat(Vector3 at) => new(at.X, at.Z);
}
