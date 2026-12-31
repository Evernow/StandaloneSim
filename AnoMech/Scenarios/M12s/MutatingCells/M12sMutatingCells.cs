using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.M12s.M12sConstants;
using Actions = AnoMech.Scenarios.M12s.M12sMutatingCellsActions;

namespace AnoMech.Scenarios.M12s;

// A hole and the four spheres that go into it.
public sealed class M12sHole(Vector3 at)
{
    public Vector3 At { get; } = at;
    public SimEnemy? Hole { get; set; }
    public List<M12sSphere> Spheres { get; } = [];
}

public sealed class M12sSphere(SphereKind kind, Vector3 place, bool close)
{
    public SphereKind Kind { get; } = kind;
    // Where it flies out to.
    public Vector3 Place { get; } = place;
    public bool Close { get; } = close;
    public SimEnemy? Orb { get; set; }
    // When it goes into its hole: later once somebody has touched it.
    public float SwallowedAt { get; set; } = M12sMutatingCells.Swallows(close, touched: false);
    public float TouchableFrom { get; set; } = M12sMutatingCells.Touchable;
    public bool Touched { get; set; }
}

// Mutation alpha and beta: alphas mustn't be hurt while they have theirs, betas must. Four spheres go into each of
// two holes, and what a hole swallowed together comes back out of it together.
internal sealed class M12sMutatingCells
{
    internal const float Touchable = 190.42f;
    private const float Drifts = 190.56f, DriftSpeed = 2f, StopsFor = 3f, TouchDistance = 1.5f;
    private const float FirstRoundEnds = 192.04f, SecondRoundEnds = 222.06f;
    private const float FirstEruption = 208.51f, SecondEruption = 213.59f, WailingWave = 219.2f;
    private const byte HoleAtRest = 1;
    private const float FirstRound = 17f, SecondRound = 28f, Between = 2f, SecondRoundBegins = 194.05f;
    private const int EnoughForTheWave = 3;

    public static float Swallows(bool close, bool touched) => (close ? 193.24f : 196.27f) + (touched ? StopsFor : 0f);

    private readonly M12sScript script;
    private readonly HashSet<PartyRole> hurt = [], swungAt = [], missedTheWave = [];

    private M12sMutatingCells(M12sScript script) => this.script = script;

    public static void Schedule(M12sScript script) => new M12sMutatingCells(script).Schedule();

    private void Schedule()
    {
        script.WhenResolved(resolved =>
        {
            foreach (var seat in resolved.Hits.OfType<ISimPartyMember>()) (resolved.Action.ActionId == ActionId.LindwurmIIAutoAttack ? swungAt : hurt).Add(seat.Role);
            // Anyone else dies of not being hurt, but he has been swung at.
            if (resolved.Action.ActionId == ActionId.WailingWave && resolved.Hits.Count >= EnoughForTheWave)
                missedTheWave.UnionWith(letters.Where(l => l.Key.IsTank() && l.Value == Mutation.Beta && !resolved.Hits.OfType<ISimPartyMember>().Any(s => s.Role == l.Key)).Select(l => l.Key));
        });

        script.BossTakesTheMiddleAt(168.08f, letsGoAt: 182.4f);
        script.BossCastsAt(170.3f, Actions.MutatingCells);
        script.At(170.72f, SpawnSpheres);
        script.At(174.58f, () =>
        {
            foreach (var member in script.Alive) script.Helper(Actions.MutatingCellsPlaces, member.Placement(), member);
        });
        script.At(175.07f, () => Mutate(FirstRound, turned: false));
        script.TalkAt(176.35f, 0x1C);
        script.BossCastsAt(176.49f, Actions.BloodMana);
        script.At(180.72f, () => EachHole(hole => hole.Hole?.SetPosition(hole.At)));
        script.At(180.76f, () => EachHole(hole => hole.Hole?.PlayActionTimeline(TimelineId.HoleAppears)));
        script.At(182.81f, () => EachInTheList(hole => hole.Hole?.SetVisibleInEnemyList(true)));
        script.At(182.86f, () => EachHole(hole => hole.Hole?.Cast(Actions.HoleSwallows)));
        script.At(183.3f, SpheresComeOut);
        script.At(183.35f, () => EachSphere((_, sphere) => sphere.Orb?.Cast(Actions.SphereFliesOut, sphere.Place)));
        script.At(183.8f, () => EachSphere((_, sphere) => sphere.Orb?.SetPosition(sphere.Place)));
        script.At(184.38f, () => EachInTheList((_, sphere) => sphere.Orb?.SetVisibleInEnemyList(true)));
        script.TalkAt(185.58f, 0x1D);
        script.At(Drifts, () => EachSphere((hole, sphere) =>
        {
            if (!sphere.Touched) sphere.Orb?.MoveTo(hole.At, DriftSpeed);
        }));
        script.While(Touchable, 208f, Touch);
        foreach (var at in new[] { Swallows(true, false), Swallows(true, true), Swallows(false, false), Swallows(false, true) }) script.At(at, () => Swallow(at));

        script.At(FirstRoundEnds, () => Settle(StatusId.MutatingCells, Between));
        script.At(SecondRoundBegins, () => Mutate(SecondRound, turned: true));
        script.BossCastsAt(203.74f, Actions.BloodWakening);
        foreach (var at in new[] { FirstEruption, SecondEruption })
        {
            script.At(at - 0.49f, () => EachHole(hole => hole.Hole?.Cast(Actions.HolePulses)));
            script.At(at, () => EachHole(hole => Erupt(hole, first: at == FirstEruption)));
        }
        script.At(212.93f, script.Aggro.HoldStill);
        script.BossCastsAt(212.93f, script.Rolls.Netherworld == Reach.Near ? Actions.NetherworldNear : Actions.NetherworldFar);
        script.At(218.15f, () => EachHole(hole => script.Goes(hole.Hole, TimelineId.HoleVanishes)));
        script.At(WailingWave, Wave);
        script.BossCastsAt(221.07f, M12sArcadiaAflame.Action);
        script.At(SecondRoundEnds, () => Settle(null, 0f));
        script.At(229.05f, script.Aggro.TurnWithThem);
        M12sDoubleSobat.Schedule(script, which: 1, at: 230.3f);
        script.At(M12sPart.IdyllicDream, 254.14f, () => EachHole(hole =>
        {
            hole.Hole?.Despawn();
            foreach (var sphere in hole.Spheres) sphere.Orb?.Despawn();
        }));
    }

    // -- The letters --

    private Mutation LetterOf(PartyRole role, bool turned) => (script.Rolls.Mutation(role) == Mutation.Alpha) != turned ? Mutation.Alpha : Mutation.Beta;

    // A letter outlives a fall, so what matters is who has one when it runs out.
    private readonly Dictionary<PartyRole, Mutation> letters = [];

    private void Mutate(float seconds, bool turned)
    {
        hurt.Clear();
        swungAt.Clear();
        missedTheWave.Clear();
        if (!turned || letters.Count == 0) foreach (var seat in script.Alive.OfType<ISimPartyMember>()) letters[seat.Role] = Mutation.Alpha;
        foreach (var role in letters.Keys.ToList())
        {
            letters[role] = LetterOf(role, turned);
            if (script.World.Party.Get(role) is { } member && member.IsAlive())
                member.AddStatus(letters[role] == Mutation.Alpha ? StatusId.MutationAlpha : StatusId.MutationBeta, seconds);
        }
    }

    private void Settle(ushort? next, float seconds)
    {
        foreach (var (role, letter) in letters)
        {
            if (script.World.Party.Get(role) is not { } member || !member.IsAlive()) continue;
            member.RemoveStatus(letter == Mutation.Alpha ? StatusId.MutationAlpha : StatusId.MutationBeta);
            if (next is { } status) member.AddStatus(status, seconds);
        }
        var explosions = letters.Keys.Select(role => (role, ExplosionOf(role, script.World.Events.Elapsed - (next is null ? SecondRound + Between : FirstRound)))).ToList();
        script.World.Events.Add(0.09f, () =>
        {
            foreach (var (role, explosion) in explosions)
                if (script.World.Party.Get(role) is { } member && member.IsAlive()) script.Helper(explosion, member.Placement(), member);
        });
    }

    private EnemyAction ExplosionOf(PartyRole role, float since)
    {
        var wasHurt = hurt.Contains(role) || swungAt.Contains(role);
        if (letters[role] == Mutation.Alpha) return !wasHurt ? Actions.DramaticLysis : WasLeftHim(role, since) && !hurt.Contains(role) ? Actions.WasLeftTheBoss : Actions.HurtAsAlpha;
        if (!wasHurt) return Actions.NotHurtAsBeta;
        if (missedTheWave.Contains(role)) return Actions.MissedTheWave;
        return role.IsTank() && WasLeftHim(M12sTankHands.Other(role), since) ? Actions.LetAlphaKeepHim : Actions.DramaticLysis;
    }

    // Swung at with alpha, and he never asked for it.
    private bool WasLeftHim(PartyRole tank, float since)
        => tank.IsTank() && letters.TryGetValue(tank, out var letter) && letter == Mutation.Alpha && swungAt.Contains(tank) && !script.Aggro.Record.Took(tank, since, script.World.Events.Elapsed);

    // -- The spheres --

    private IReadOnlyList<M12sHole> Holes => script.Objects.Holes;

    private void SpawnSpheres()
    {
        script.Objects.Holes = M12sSpheres.Lay(script.Rolls);
        EachInTheList(hole => hole.Hole = script.Objects.SpawnSphere(script.World, BNpcBaseId.BlackHole, LayoutId.BlackHole, HoleAtRest));
        EachInTheList((_, sphere) => sphere.Orb = sphere.Kind switch
        {
            SphereKind.Water => script.Objects.SpawnSphere(script.World, BNpcBaseId.WaterSphere, LayoutId.WaterSphere),
            SphereKind.Wind => script.Objects.SpawnSphere(script.World, BNpcBaseId.WindSphere, LayoutId.WindSphere),
            SphereKind.Thunder => script.Objects.SpawnSphere(script.World, BNpcBaseId.ThunderSphere, LayoutId.ThunderSphere),
            _ => script.Objects.SpawnSphere(script.World, BNpcBaseId.FireSphere, LayoutId.FireSphere),
        });
    }

    private void SpheresComeOut()
    {
        EachHole(hole => hole.Hole?.SetAnimationState(0, 0));
        EachSphere((hole, sphere) => sphere.Orb?.SetPosition(new Placement(hole.At, FacingItsHole(hole, sphere))));
    }

    // From where it's going to be, already while it's still in there.
    private static float FacingItsHole(M12sHole hole, M12sSphere sphere) => new Placement(sphere.Place, 0f).Face(hole.At).Rotation;

    private void Touch(float now) => EachSphere((hole, sphere) =>
    {
        if (now < sphere.TouchableFrom || sphere.SwallowedAt <= now || sphere.Orb is not { } orb) return;
        if (script.Alive.Where(m => M12sScript.Apart(m, orb) <= TouchDistance).MinBy(m => M12sScript.Apart(m, orb)) is not { } toucher) return;
        sphere.TouchableFrom = now + StopsFor;
        script.Helper(now < SecondRoundBegins ? Actions.BloodyBurst : Actions.StrayBurst, toucher.Placement(), toucher);
        if (sphere.Touched) return;
        (sphere.Touched, sphere.SwallowedAt) = (true, Swallows(sphere.Close, touched: true));
        orb.StopMoving();
        script.World.Events.Add(StopsFor, () => orb.MoveTo(hole.At, DriftSpeed));
    });

    private void Swallow(float at) => EachHole(hole =>
    {
        var going = hole.Spheres.Where(s => MathF.Abs(s.SwallowedAt - at) < 0.01f).ToList();
        if (going.Count == 0) return;
        foreach (var sphere in going)
        {
            sphere.Orb?.StopMoving();
            sphere.Orb?.Cast(Actions.SphereGoesIn, hole.Hole is { } into ? into : hole.At);
            script.Lists(sphere.Orb, isThere: false);
        }
        script.World.Events.Add(0.8f, () => hole.Hole?.Cast(Actions.HoleSwallows));
        script.World.Events.Add(1.25f, () => hole.Hole?.SetAnimationState(0, HoleAtRest));
    });

    // The first time what it swallowed first, and the rest after that.
    private void Erupt(M12sHole hole, bool first)
    {
        var earliest = hole.Spheres.Min(s => s.SwallowedAt);
        foreach (var sphere in hole.Spheres.Where(s => s.SwallowedAt - earliest < 0.01f == first))
            foreach (var (action, facing) in Actions.Eruptions(sphere.Kind)) script.Helper(action, new Placement(hole.At, facing));
    }

    // -- Netherworld --

    private void Wave()
    {
        if (script.Boss is not { } boss) return;
        var byDistance = script.Alive.OrderBy(m => M12sScript.Apart(m, boss)).ToList();
        if ((script.Rolls.Netherworld == Reach.Near ? byDistance.FirstOrDefault() : byDistance.LastOrDefault()) is { } target) script.Helper(Actions.WailingWave, target.Placement(), target);
    }

    private void EachHole(Action<M12sHole> act)
    {
        foreach (var hole in Holes) act(hole);
    }

    private void EachSphere(Action<M12sHole, M12sSphere> act) => EachHole(hole => hole.Spheres.ForEach(sphere => act(hole, sphere)));

    // As they spawn and as the enemy list has them: the east one first, and of the spheres kind by kind.
    private void EachInTheList(Action<M12sHole> act)
    {
        foreach (var hole in Holes.OrderByDescending(h => h.At.X)) act(hole);
    }

    private void EachInTheList(Action<M12sHole, M12sSphere> act)
    {
        foreach (var kind in Enum.GetValues<SphereKind>())
            EachInTheList(hole => hole.Spheres.Where(s => s.Kind == kind).ToList().ForEach(sphere => act(hole, sphere)));
    }
}

// Where the spheres fly out to. The bots go by it too.
internal static class M12sSpheres
{
    private const float HoleAt = 10f, Far = 12f, FarOff = 25f, Close = 6f, CloseOff = 35f;

    // The one with two spheres close to it, then the other.
    public static IReadOnlyList<M12sHole> Lay(Rolls<M12sRolls> rolls)
    {
        var side = rolls.CloseSpheresAt == Direction.W ? -1f : 1f;
        var (close, far) = (new M12sHole(new Vector3(side * HoleAt, 0f, 0f)), new M12sHole(new Vector3(-side * HoleAt, 0f, 0f)));
        var lean = rolls.CloseSpheresLean == Direction.NW ? -1f : 1f;
        var kinds = rolls.CloseKinds;
        Add(close, kinds.North, lean, -1f, isClose: true);
        Add(close, kinds.South, -lean, 1f, isClose: true);
        Add(close, NorthOfTheOthers(kinds), -lean, -1f, isClose: false);
        Add(close, SouthOfTheOthers(kinds), lean, 1f, isClose: false);
        Add(far, SphereKind.Thunder, -1f, -1f, isClose: false);
        Add(far, SphereKind.Fire, 1f, -1f, isClose: false);
        Add(far, SphereKind.Wind, -1f, 1f, isClose: false);
        Add(far, SphereKind.Water, 1f, 1f, isClose: false);
        return [close, far];
    }

    private static SphereKind NorthOfTheOthers(CloseSpheres close) => close == CloseSpheres.WaterAndThunder ? SphereKind.Wind : SphereKind.Thunder;
    private static SphereKind SouthOfTheOthers(CloseSpheres close) => close == CloseSpheres.WaterAndThunder ? SphereKind.Fire : SphereKind.Water;

    private static void Add(M12sHole hole, SphereKind kind, float east, float south, bool isClose)
    {
        var (sin, cos) = MathF.SinCos(float.DegreesToRadians(isClose ? CloseOff : FarOff));
        var away = isClose ? Close : Far;
        hole.Spheres.Add(new M12sSphere(kind, hole.At + new Vector3(east * sin * away, 0f, south * cos * away), isClose));
    }
}
