using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

// The fight's clock, for the scripts of its mechanics. Every time counts from the first cast of the
// phase: The Fixer in the first, Arcadia Aflame in the second.
internal sealed class M12sScript(SimWorld world, M12sState state, BossAggro aggro, Rng rng)
{
    private const float LeapSeconds = 0.9f, TurnsNorthAfter = 2.1f;
    private const uint NoSpeaker = 0xE0000000;

    private M12sPart part;

    public SimWorld World => world;
    public M12sState State => state;
    public M12sObjects Objects => state.Objects;
    public Rolls<M12sRolls> Rolls => state.Rolls;
    public BossAggro Aggro => aggro;
    // For what depends on where people stand or is only for looks. Anything else is a roll.
    public Rng Rng => rng;
    public SimEnemy? Boss => state.Boss;

    public void Begin(M12sPart next) => part = next;

    // At a moment of the phase, unless the run doesn't play that part or starts later.
    public void At(float time, Action action, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        if (state.Plays(part) && state.OnTheRunClock(time) is >= 0f and var at) world.Events.Add(at, action, file, line);
    }

    // The same for a part other than the script's own.
    public void At(M12sPart of, float time, Action action, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        if (state.Plays(of) && state.OnTheRunClock(time) is >= 0f and var at) world.Events.Add(at, action, file, line);
    }

    // Every frame between the two moments, told the phase's time.
    public void While(float from, float to, Action<float> act)
    {
        void Next()
        {
            var now = state.PhaseTime(world.Events.Elapsed);
            if (now > to) return;
            act(now);
            world.Events.Add(0.001f, Next);
        }
        At(from, Next);
    }

    // The boss's cast. It stays as it stands until the animation is over.
    public void BossCastsAt(float time, EnemyAction action, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        => At(time, () => Boss?.Cast(action), file, line);

    private readonly List<Action<ActionResolved>> listeners = [];

    // Told of every hit from then on, whoever's it is.
    public void WhenResolved(Action<ActionResolved> listener) => listeners.Add(listener);

    internal void Resolve(ActionResolved resolved) => listeners.ForEach(listener => listener(resolved));

    // Back to the middle, facing north, and there until the next cast or two are over.
    public void BossTakesTheMiddleAt(float time, float letsGoAt, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        At(time, () =>
        {
            aggro.HoldStill();
            Boss?.Face(Vector3.Zero);
            Boss?.Cast(ActionId.Reposition, Vector3.Zero, animationLock: 2.1f);
        }, file, line);
        At(time + LeapSeconds, () => Boss?.SetPosition(Vector3.Zero), file, line);
        At(time + TurnsNorthAfter, () => Boss?.TurnTo(MathF.PI), file, line);
        At(letsGoAt, aggro.TurnWithThem, file, line);
    }

    // A helper's cast from anywhere.
    public void Helper(EnemyAction action, Placement from, CastTarget target = default) => Boss?.CastFromHelper(action, target, from);

    public IReadOnlyList<SimCharacter> Alive => world.Party.ActiveMembers().Where(m => m.IsAlive()).ToList();

    public void TalkAt(float time, uint line, [CallerFilePath] string file = "", [CallerLineNumber] int lineNumber = 0) => At(time, () => Talk(line), file, lineNumber);

    public void Talk(uint line) => world.Map.DirectorUpdate(M12sConstants.DirectorId.BattleTalk, line, 2U, M12sConstants.DirectorId.BattleTalkSheet, NoSpeaker);

    // From when a clone comes or goes to when the enemy list shows it.
    private const float ListedAfter = 2.03f, SplitListedAfter = 6.93f;

    public void Lists(SimEnemy? enemy, bool isThere, float after = ListedAfter) => world.Events.Add(after, () => enemy?.SetVisibleInEnemyList(isThere));

    public void Comes(SimEnemy? enemy, ushort timeline) => Turns(enemy, timeline, isThere: true);
    public void Goes(SimEnemy? enemy, ushort timeline) => Turns(enemy, timeline, isThere: false);

    private void Turns(SimEnemy? enemy, ushort timeline, bool isThere)
    {
        enemy?.PlayActionTimeline(timeline);
        Lists(enemy, isThere);
    }

    // What they split into comes onto the list in any order.
    public void ListsTheSplit(IEnumerable<SimEnemy?> from, IEnumerable<SimEnemy?> into)
    {
        foreach (var enemy in from) Lists(enemy, isThere: false, SplitListedAfter);
        foreach (var enemy in rng.Shuffle(into)) Lists(enemy, isThere: true, SplitListedAfter);
    }

    // What changes the look of the floor, and what of it is there to stand on.
    public void FloorAt(float time, uint mapEffect, uint standsOn, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) => At(time, () =>
    {
        world.Map.AddEffect(mapEffect, M12sConstants.MapEffect.Floor);
        world.Map.DirectorUpdate(M12sConstants.DirectorId.Floor, standsOn);
    }, file, line);

    // Nobody takes a step from when it shows until it runs out, whatever throws them about meanwhile.
    public static void Bind(SimCharacter who, float seconds) => who.AddStatus(M12sConstants.StatusId.Bind, seconds).HoldingInPlace();

    // Dies of that action once it lands, whatever it does to them otherwise.
    public void Pays(SimCharacter who, EnemyAction action, string why) => world.Events.Add(action.Timing.ImpactDelay, () =>
    {
        if (who.IsAlive()) who.Die(action.ActionId, why);
    });

    public static float Apart(Vector3 a, Vector3 b) => Vector2.Distance(new(a.X, a.Z), new(b.X, b.Z));
    public static float Apart(SimCharacter a, SimCharacter b) => Apart(a.Position, b.Position);
}
