using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Scenarios.M12s;

namespace AnoMech.Tests;

public class M12sRollsTests
{
    private const int Pulls = 6000;

    private static readonly (string Name, int Outcomes, Func<Rolls<M12sRolls>, object?> Of)[] Drawn =
    [
        One(M12sRolls.FirstOrbs, 20), One(M12sRolls.SecondOrbs, 20), One(M12sRolls.Bursting, 2), One(M12sRolls.RavenousReachSafe, 2), One(M12sRolls.BurstsLeave, 2), One(M12sRolls.MarkedHealer, 2),
        One(M12sRolls.CruelCoilFrom, 4), One(M12sRolls.FirstBlob, 4), One(M12sRolls.Alphas, 2), One(M12sRolls.CardinalsStay, 2), One(M12sRolls.Rotting, 2), One(M12sRolls.SecondBurstsLeave, 2),
        One(M12sRolls.WingedScourges, 2), One(M12sRolls.TopTierSlam, 4), One(M12sRolls.NorthAndSouthSplit, 2), One(M12sRolls.EastSplitsNorth, 2), One(M12sRolls.Netherwrath, 2),
        One(M12sRolls.CloseSpheresAt, 2), One(M12sRolls.CloseKinds, 2), One(M12sRolls.CloseSpheresLean, 2), One(M12sRolls.Netherworld, 2),
        One(M12sRolls.CardinalUnderstudiesFirst, 2), One(M12sRolls.SidewaysClone, 2), One(M12sRolls.CardinalsHoldStacks, 2), One(M12sRolls.ArcadianArcanumOn, 2), One(M12sRolls.DarkIsOutsideWest, 2),
        One(M12sRolls.TearTakesSideways, 2), One(M12sRolls.KickPlatform, 2),
        ("Double Sobat 1", 4, r => r.DoubleSobat(0)), ("Double Sobat 2", 4, r => r.DoubleSobat(1)), ("Double Sobat 3", 4, r => r.DoubleSobat(2)),
        ("Main tank's place in Replication 2", 8, r => Held(r.Get(M12sRolls.UnderstudyPlaces))), ("Main tank's place in Idyllic Dream", 8, r => Held(r.Get(M12sRolls.DreamPlaces))),
        ("Main tank's mutation", 2, r => Held(r.Get(M12sRolls.Mutations))), ("Main tank's arrow", 4, r => Held(r.Get(M12sRolls.Arrows))),
    ];

    private static (string, int, Func<Rolls<M12sRolls>, object?>) One<T>(Roll<T> roll, int outcomes) where T : notnull => (roll.Label ?? typeof(T).Name, outcomes, r => r.Get(roll));

    private static object? Held<T>(Assigned<T> cards) where T : notnull => cards.TryGet(PartyRole.MainTank, out var card) ? card : null;

    [Test]
    public void EachIsEvenAndNoneGivesAwayAnother()
    {
        var pulls = Enumerable.Range(0, Pulls).Select(n => M12sRolls.Draw(new Rng(M12sPull.Seed(n)), new RollPins(), PartyRole.MainTank)).Select(rolls => Drawn.Select(d => d.Of(rolls)).ToArray()).ToList();
        var off = new List<string>();
        for (var a = 0; a < Drawn.Length; a++)
        {
            Judge(Drawn[a].Name, pulls.GroupBy(p => p[a]).Select(g => g.Count()).ToList(), Drawn[a].Outcomes);
            for (var b = 0; b < a; b++) Judge($"{Drawn[a].Name} with {Drawn[b].Name}", pulls.GroupBy(p => (p[a], p[b])).Select(g => g.Count()).ToList(), Drawn[a].Outcomes * Drawn[b].Outcomes);
        }
        Assert.That(off, Is.Empty, () => string.Join(Environment.NewLine, off));

        void Judge(string what, List<int> counts, int outcomes)
        {
            var share = 1.0 / outcomes;
            var slack = 5 * Math.Sqrt(Pulls * share * (1 - share));
            if (counts.Count != outcomes || counts.Any(n => Math.Abs(n - Pulls * share) > slack)) off.Add($"{what}: {string.Join(", ", counts)} of {Pulls}, {outcomes} outcomes");
        }
    }
}
