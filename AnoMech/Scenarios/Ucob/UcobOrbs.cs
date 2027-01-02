using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Ucob.P1Twintania;
using static AnoMech.Scenarios.Ucob.UcobConstants;
using Actions = AnoMech.Scenarios.Ucob.UcobActions;

namespace AnoMech.Scenarios.Ucob;

// The orbs Generate leaves: each chases whoever it marked and hatches on the first player it touches,
// marked or not. One that hatches on somebody the neurolinks don't protect, or meets nobody in time,
// takes the whole party with it.
internal sealed class UcobOrbs(SimWorld world, Func<SimEnemy?> voice)
{
    public const float ShowsAfterCast = 0.2f;
    public const float LeavesAfterCast = P1Timeline.GenerateResolvesAfterCast + P1Timeline.OrbSetsOffAfterResolve;
    private const float DeepHatchAfterHatch = 0.49f;
    private const float FadesAfterHatch = 10.7f;
    private const float OrbHitbox = 1f;
    private const float PlayerHitbox = 0.5f;

    private readonly List<Orb> orbs = [];

    private sealed class Orb(SimEnemy body, SimCharacter target)
    {
        public SimEnemy Body { get; } = body;
        public SimCharacter Target { get; } = target;
        public bool Moving { get; set; }
        public bool Spent { get; set; }
        public float FadesAt { get; set; } = float.MaxValue;
        public Action Unmet { get; set; } = () => { };
    }

    // Shows at `at` now, ShowsAfterCast into its Generate.
    public void Spawn(Placement at, SimCharacter target)
    {
        if (world.SpawnEnemy(new EnemySpawnConfig(
                BNpcBaseId: BNpcBaseId.Oviform,
                NameId: BNpcNameId.Oviform,
                Level: Level,
                Targetable: false,
                EnemyList: EnemyListMode.Never,
                Visibility: SpawnVisibility.Visible,
                Placement: at,
                LayoutId: BNpcLayoutId.Oviform)) is not { } body) return;
        var orb = new Orb(body, target);
        orbs.Add(orb);
        world.Events.Add(LeavesAfterCast - ShowsAfterCast, () =>
        {
            if (orb.Spent) return;
            orb.Moving = true;
            body.HomeIn(target, P1Timeline.OrbSpeed);
        });
        orb.Unmet = () =>
        {
            Stop(orb);
            DeepHatch(orb);
        };
        world.Events.Add(P1Timeline.GenerateResolvesAfterCast + P1Timeline.OrbBurstsUnmetAfterResolve - ShowsAfterCast, orb.Unmet);
    }

    public void Tick()
    {
        // Here and not among the run's events, so a hatched orb doesn't hold off the run's end.
        foreach (var orb in orbs.Where(o => o.FadesAt <= world.Events.Elapsed))
        {
            orb.FadesAt = float.MaxValue;
            orb.Body.FadeOut();
        }
        foreach (var orb in orbs.Where(o => o.Moving && !o.Spent).ToList())
        {
            var reach = (orb.Body.HitboxRadius > 0f ? orb.Body.HitboxRadius : OrbHitbox) + PlayerHitbox;
            if (world.Party.ActiveMembers().Where(m => m.IsAlive()).MinBy(m => Distance(m.Position, orb.Body.Position)) is not { } touched
                || Distance(touched.Position, orb.Body.Position) > reach) continue;
            // Read before the Hatch lands: it leaves Mana Hypersensitivity itself.
            var contained = touched.HasStatus(StatusId.Neurolink) && !touched.HasStatus(StatusId.ManaHypersensitivity);
            Stop(orb);
            orb.Body.Cast(Actions.Hatch);
            if (!contained) world.Events.Add(DeepHatchAfterHatch, () => DeepHatch(orb));
        }
    }

    public void FadeUnhatched()
    {
        foreach (var orb in orbs.Where(o => !o.Spent))
        {
            orb.Spent = true;
            world.Events.Remove(orb.Unmet);
            orb.Body.FadeOut();
        }
    }

    private void Stop(Orb orb)
    {
        orb.Spent = true;
        orb.Body.HomeIn(null, 0f);
        orb.FadesAt = world.Events.Elapsed + FadesAfterHatch;
        world.Events.Remove(orb.Unmet);
    }

    private void DeepHatch(Orb orb) => voice()?.CastFromHelper(Actions.DeepHatch, at: orb.Body.Placement());

    private static float Distance(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();
}
