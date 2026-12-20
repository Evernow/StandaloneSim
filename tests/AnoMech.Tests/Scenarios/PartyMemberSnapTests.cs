using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;

namespace AnoMech.Tests;

// Retail moves a player across the arena with a packet the client animates: a warp, a jump, a
// slide, a push or a knockback. A bare position snap pops them there between two frames, and
// whoever it moved can't tell what happened. In every strat of every scenario, no living party
// member is drawn further in one frame than the fastest of those moves takes them.
public class PartyMemberSnapTests
{
    // The fastest knockback in the catalog draws about 1.6 y in a frame.
    private const float MostInOneFrame = 3f;

    [Test]
    public void NoMechanicPopsAPartyMemberToANewSpot()
    {
        var pops = new List<string>();
        ScenarioCensus.EveryStrat((_, _) => { }, run =>
        {
            var drawnAt = new Dictionary<PartyRole, Vector3>();
            return probe =>
            {
                foreach (var role in PerRole.All)
                {
                    if (probe.Member(role) is not { } member || !member.IsAlive()
                        || ((FakeBattleCharas)Natives.BattleCharas).Find(member.EntityId) is not { } drawn)
                    {
                        drawnAt.Remove(role);
                        continue;
                    }
                    var now = new Vector3(drawn.Position.X, 0f, drawn.Position.Z);
                    if (drawnAt.TryGetValue(role, out var was) && Vector3.Distance(now, was) > MostInOneFrame)
                        pops.Add($"{run}: {role} drawn {Vector3.Distance(now, was):F1} y further at t={probe.Time:F2}");
                    drawnAt[role] = now;
                }
            };
        });

        Assert.That(pops, Is.Empty, () => string.Join(Environment.NewLine, pops));
    }
}
