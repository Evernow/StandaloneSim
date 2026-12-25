using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P2DiamondDust.FruP2DiamondDustScenario;

namespace AnoMech.Scenarios.Fru.P2DiamondDust;

// The light puddles as this client's screen gives them away: wherever they show, and Sinbound Holy's
// under the healer from the hit on.
internal sealed class SeenHolyPuddles(SimWorld world, float armsAfterShowing = PuddleArmsAfterShowing, float fadesAfterShowing = PuddleFadesAfterShowing)
{
    public const float Radius = 6f;

    // A foreseen puddle that hasn't shown this long after it was due never landed: its healer died.
    private const float NeverShowed = 0.6f;
    private const float SamePuddle = 5f;

    public readonly record struct Puddle(Vector3 Center, float ArmsAt, float FadesAt, float Reach = Radius);

    private readonly Dictionary<SimEventObject, Puddle> shown = [];
    private readonly List<Puddle> foreseen = [];

    public void Foresee(int wave, Vector3 healer)
        => foreseen.Add(new Puddle(healer, HolyAt(wave) + PuddleShowsAfterHoly + PuddleArmsAfterShowing, PuddleFadesAt(wave)));

    public IReadOnlyList<Puddle> Live()
    {
        var now = world.Events.Elapsed;
        foreach (var puddle in world.Children.OfType<SimEventObject>().Where(o => o.IsAlive && o.EObjRowId == EObjId.HolyPuddle && !shown.ContainsKey(o)))
        {
            var twin = foreseen.FindIndex(p => Vector3.Distance(p.Center, puddle.Position) < SamePuddle);
            var armsAt = now + armsAfterShowing;
            if (twin >= 0)
            {
                armsAt = float.Min(armsAt, foreseen[twin].ArmsAt);
                foreseen.RemoveAt(twin);
            }
            shown[puddle] = new Puddle(puddle.Position, armsAt, now + fadesAfterShowing);
        }
        foreseen.RemoveAll(p => now > p.ArmsAt - PuddleArmsAfterShowing + NeverShowed);
        return shown.Values.Concat(foreseen).Where(p => p.FadesAt > now).ToList();
    }
}
