using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.M12s.M12sConstants;
using Actions = AnoMech.Scenarios.M12s.M12sReplication1Actions;

namespace AnoMech.Scenarios.M12s;

// Two sets of clones, a kick between them and one after.
internal sealed class M12sReplication1
{
    // From a set's casts: the cones' own, the slam, and the magic.
    private const float ConesCast = 0.04f, Slams = 3.2f, Magic = 4.3f;
    private const float FirstSet = 25.98f, SecondSet = 47.43f;
    private const float FirstJumps = 43.3f, SecondJumps = 44.33f;
    // From a jump: when the clone is there, and when it turns back south.
    private const float JumpLands = 0.88f, JumpTurnsBack = 2.3f, SlamLands = 0.39f;

    private sealed class Clone(CloneElement element, SimEnemy? enemy)
    {
        public CloneElement Element { get; } = element;
        public SimEnemy? Enemy { get; } = enemy;
    }

    private readonly M12sScript script;
    private readonly Dictionary<Direction, Clone> first = [];
    private readonly Dictionary<Direction, SimEnemy?> silhouettes = [];
    private readonly List<(M12sCopy Copy, Clone Clone)> copies = [];
    private readonly List<SimEnemy?> wurms = [];

    private M12sReplication1(M12sScript script) => this.script = script;

    public static void Schedule(M12sScript script) => new M12sReplication1(script).Schedule();

    private void Schedule()
    {
        script.At(-10f, Spawn);
        script.BossTakesTheMiddleAt(12.25f, letsGoAt: 20.65f);
        script.BossCastsAt(14.55f, Actions.Replication);
        script.At(17.56f, () => wurms[0]?.SetPosition(new Placement(new Vector3(0f, 0.2f, 0f), MathF.PI)));
        script.At(17.65f, () => wurms[0]?.PlayActionTimeline(TimelineId.WurmComesOut));
        script.At(20.72f, () =>
        {
            foreach (var (side, wurm) in Direction.Cardinal.Zip(wurms))
            {
                wurm?.SetPosition(new Placement(M12sCloneSets.FirstPlace(side), 0f));
                first[side].Enemy?.SetPosition(new Placement(M12sCloneSets.FirstPlace(side), 0f));
            }
        });
        script.At(20.77f, () => wurms.ForEach(wurm => wurm?.PlayActionTimeline(TimelineId.WurmArrives)));
        script.At(22.88f, () => wurms.ForEach(wurm => wurm?.PlayActionTimeline(TimelineId.WurmTurnsIntoClone)));
        script.At(23.9f, () =>
        {
            foreach (var side in ListOrder) script.Comes(first[side].Enemy, TimelineId.CloneAppears);
        });
        Attack(FirstSet, () => first.Values);
        PunishWhoeverIsMissing();

        script.At(29.84f, Kick);
        script.At(37.95f, script.Aggro.TurnWithThem);
        script.At(36.21f, Split);
        script.TalkAt(39.65f, 0x16);
        Jump(FirstJumps, wings: false);
        Jump(SecondJumps, wings: true);
        Attack(SecondSet, () => copies.Select(c => c.Clone));

        script.At(54.45f, () => EachCopy(element => element != CloneElement.Fire, clone => script.Goes(clone.Enemy, TimelineId.CloneGoes)));
        script.At(54.75f, () => EachCopy(element => element == CloneElement.Fire, clone => script.Goes(clone.Enemy, TimelineId.CloneGoes)));
        M12sDoubleSobat.Schedule(script, which: 0, at: 54.02f);
        // Long faded.
        script.At(M12sPart.Replication2, 73.7f, () =>
        {
            foreach (var actor in wurms.Concat(silhouettes.Values).Concat(first.Values.Concat(copies.Select(c => c.Clone)).Select(c => c.Enemy))) actor?.Despawn();
        });
    }

    // Their letters in the enemy list go by the one, their rows by the other.
    private static readonly Direction[] SpawnOrder = [Direction.W, Direction.S, Direction.E, Direction.N], ListOrder = [Direction.N, Direction.W, Direction.S, Direction.E];

    // All of them out of sight in the middle, until each has something to do.
    private void Spawn()
    {
        foreach (var copy in M12sCloneSets.Copies(script.Rolls).OrderBy(c => Array.IndexOf(SpawnOrder, c.Of)).ThenBy(c => c.OnItsLeft))
            copies.Add((copy, new Clone(copy.Element, SpawnOne(BNpcBaseId.Lindschrat, BNpcNameId.Lindschrat, LayoutId.Lindschrat))));
        foreach (var side in SpawnOrder) first[side] = new Clone(M12sCloneSets.ElementOf(script.Rolls, side), SpawnOne(BNpcBaseId.Lindschrat, BNpcNameId.Lindschrat, LayoutId.Lindschrat));
        foreach (var side in Direction.Cardinal)
        {
            silhouettes[side] = SpawnOne(BNpcBaseId.Silhouette, BNpcNameId.Lindschrat, LayoutId.Silhouette);
            wurms.Add(SpawnOne(BNpcBaseId.Luzzelwurm, BNpcNameId.Luzzelwurm, LayoutId.Luzzelwurm));
        }
    }

    private SimEnemy? SpawnOne(uint baseId, uint nameId, uint layoutId) => script.World.SpawnEnemy(new EnemySpawnConfig(
        BNpcBaseId: baseId,
        NameId: nameId,
        Level: Level,
        EnemyList: baseId == BNpcBaseId.Lindschrat ? EnemyListMode.InTurn : EnemyListMode.Never,
        Visibility: SpawnVisibility.HiddenUntilShown,
        InitialModeAttributeFlags: baseId == BNpcBaseId.Lindschrat ? (byte)0x10 : null,
        Engaged: false,
        LayoutId: layoutId));

    // -- What a set does --

    private void Attack(float at, Func<IEnumerable<Clone>> clones)
    {
        script.At(at, () => Each(_ => true, clone => clone.Enemy?.Cast(clone.Element switch
        {
            CloneElement.Fire => Actions.TopTierSlamCast,
            CloneElement.Dark => Actions.MightyMagicCast,
            _ => script.Rolls.WingedScourges == Direction.N ? Actions.WingedScourgeNorthSouth : Actions.WingedScourgeEastWest,
        })));
        script.At(at + ConesCast, () => Each(element => element == CloneElement.Wings, clone =>
        {
            if (clone.Enemy is not { } enemy) return;
            var along = script.Rolls.WingedScourges == Direction.N ? 0f : MathF.PI / 2f;
            script.Helper(Actions.WingedScourge, new Placement(enemy.Position, along));
            script.Helper(Actions.WingedScourge, new Placement(enemy.Position, along + MathF.PI));
        }));
        script.At(at + Slams, () => Each(element => element == CloneElement.Fire, Slam));
        script.At(at + Magic, () => Each(element => element == CloneElement.Dark, clone =>
        {
            if (clone.Enemy is not { } enemy) return;
            foreach (var victim in Nearest(enemy, 2)) script.Helper(Actions.MightyMagic, enemy.Placement(), victim);
        }));

        void Each(Func<CloneElement, bool> which, Action<Clone> act)
        {
            foreach (var clone in clones().Where(c => which(c.Element)).ToList()) act(clone);
        }
    }

    // It comes down on whoever it hits, and stays there.
    private void Slam(Clone clone)
    {
        if (clone.Enemy is not { } enemy || Nearest(enemy, 1) is not [var victim]) return;
        var lands = enemy.Placement().Face(victim.Position) with { Position = victim.Position };
        enemy.Cast(Actions.TopTierSlam, victim);
        script.World.Events.Add(SlamLands, () => enemy.SetPosition(lands));
    }

    private IReadOnlyList<SimCharacter> Nearest(SimEnemy enemy, int count) => script.Alive.OrderBy(m => M12sScript.Apart(m, enemy)).Take(count).ToList();

    // -- Whoever isn't where the others need them --

    private const float Astray = 3f;

    // Of the first set's dark.
    private readonly HashSet<PartyRole> tookDark = [];
    private readonly List<ActionResolved> landed = [];

    // The real fight leaves it to those they let down. Whatever else they stood in by then comes first.
    private void PunishWhoeverIsMissing()
    {
        var isFirst = true;
        Dictionary<PartyRole, (uint ActionId, string Why)> missed = [];
        script.At(FirstJumps, () => isFirst = false);
        foreach (var set in new[] { FirstSet, SecondSet })
            script.At(set + Magic + Actions.MightyMagic.Timing.ImpactDelay + 0.1f, () =>
            {
                foreach (var (role, (actionId, why)) in missed)
                    if (script.World.Party.Get(role) is { } member && member.IsAlive()) member.Die(actionId, why);
                missed.Clear();
            });
        script.WhenResolved(resolved =>
        {
            if (resolved.Action != Actions.TopTierSlam && resolved.Action != Actions.MightyMagic) return;
            landed.Add(resolved);
            if (landed.Count > 1) return;
            var stood = PerRole.All.Where(role => script.World.Party.Get(role) is { } member && (member.IsAlive() || resolved.Killed.Contains(member))).ToDictionary(role => role, role => script.World.Party.Get(role)!.Position);
            script.World.Events.Add(resolved.Action.Timing.ImpactDelay, () =>
            {
                var hits = landed.ToList();
                landed.Clear();
                var (missing, why) = (isFirst, resolved.Action == Actions.TopTierSlam) switch
                {
                    (true, true) => (LeftSomebodyAlone(hits, stood), "left their partner alone in a slam for two"),
                    (true, false) => (LedDarkAstray(hits, stood), "wasn't in their corner, and dark hit the wrong people"),
                    (false, true) => (MissedTheirSlam(hits, stood), "wasn't at their fire clone"),
                    (false, false) => (MissedTheirCircle(hits, stood), "wasn't at their dark clone"),
                };
                foreach (var role in missing) missed.TryAdd(role, (resolved.Action.ActionId, why));
            });
        });
    }

    private static HashSet<PartyRole> RolesHit(IEnumerable<ActionResolved> hits) => hits.SelectMany(h => h.Hits).OfType<ISimPartyMember>().Select(m => m.Role).ToHashSet();

    private bool IsAstray(PartyRole role, Vector3 stood, bool first)
        => (first ? [M12sCloneSets.FirstPlace(script.State.Plans.Replication1, role)] : M12sCloneSets.SecondPlaces(script.State.Plans.Replication1, script.Rolls, role, tookDark.Contains(role))).All(place => M12sScript.Apart(stood, place) > Astray);

    private IReadOnlyList<PartyRole> LeftSomebodyAlone(IReadOnlyList<ActionResolved> hits, IReadOnlyDictionary<PartyRole, Vector3> stood)
    {
        if (RolesHit(hits).ToList() is not [var alone]) return [];
        var plan = script.State.Plans.Replication1;
        return stood.Keys.Where(role => M12sScript.Apart(M12sCloneSets.FirstPlace(plan, role), M12sCloneSets.FirstPlace(plan, alone)) < 5f && IsAstray(role, stood[role], first: true)).ToList();
    }

    // Two of the four at the edge and two of those in the middle have to come out of it with dark, or the second set can't work out.
    private IReadOnlyList<PartyRole> LedDarkAstray(IReadOnlyList<ActionResolved> hits, IReadOnlyDictionary<PartyRole, Vector3> stood)
    {
        tookDark.UnionWith(RolesHit(hits));
        var dark = M12sCloneSets.FirstPlace(M12sCloneSets.Across(script.Rolls.TopTierSlam));
        return stood.Keys.Where(role => tookDark.Count(other => M12sCloneSets.IsInner(other) == M12sCloneSets.IsInner(role)) != 2 && IsAstray(role, stood[role], first: true)
            && tookDark.Contains(role) != Vector3.Dot(M12sCloneSets.FirstPlace(script.State.Plans.Replication1, role), dark) > 0f).ToList();
    }

    private IReadOnlyList<PartyRole> MissedTheirSlam(IReadOnlyList<ActionResolved> hits, IReadOnlyDictionary<PartyRole, Vector3> stood)
    {
        if (hits.All(h => h.Hits.Count == 2) && RolesHit(hits).SetEquals(stood.Keys.Where(tookDark.Contains))) return [];
        return stood.Keys.Where(role => tookDark.Contains(role) && IsAstray(role, stood[role], first: false)
            && !hits.Any(h => h.Caster == CopyFor(role).Clone.Enemy && RolesHit([h]).Contains(role))).ToList();
    }

    private IReadOnlyList<PartyRole> MissedTheirCircle(IReadOnlyList<ActionResolved> hits, IReadOnlyDictionary<PartyRole, Vector3> stood)
    {
        if (hits.All(h => h.Hits.Count == 1) && RolesHit(hits).SetEquals(stood.Keys.Where(role => !tookDark.Contains(role)))) return [];
        return stood.Keys.Where(role => !tookDark.Contains(role) && IsAstray(role, stood[role], first: false)
            && !(stood.OrderBy(s => M12sScript.Apart(s.Value, CopyFor(role).Copy.Place)).Take(2).Any(s => s.Key == role)
                && hits.MinBy(h => M12sScript.Apart(h.Origin.Position, stood[role]))!.Hits.Count == 1)).ToList();
    }

    private (M12sCopy Copy, Clone Clone) CopyFor(PartyRole role)
        => copies.First(c => c.Copy.Element == (tookDark.Contains(role) ? CloneElement.Fire : CloneElement.Dark) && c.Copy.Outer != M12sCloneSets.IsInner(role));

    // -- Between the sets --

    // At anyone but whoever he is on, and he stays that way.
    private void Kick()
    {
        script.Aggro.HoldStill();
        if (script.Boss is not { } boss) return;
        var victim = script.Rolls.SnakingKick(second: false).Select(role => script.World.Party.Get(role))
            .FirstOrDefault(member => member is not null && member.IsAlive() && member != script.Aggro.Holder);
        if (victim is not null) boss.TurnTo(boss.Placement().Face(victim.Position).Rotation);
        boss.Cast(Actions.SnakingKick);
    }

    // Each clone leaves a silhouette where it stands, the slam's where that one came down, and two come out to its sides.
    private void Split()
    {
        foreach (var (side, clone) in first)
        {
            if (clone.Enemy is not { } enemy) continue;
            silhouettes[side]?.SetPosition(enemy.Placement());
            silhouettes[side]?.PlayActionTimeline(TimelineId.CloneSplits);
            enemy.PlayActionTimeline(TimelineId.CloneSplits);
            foreach (var (copy, itself) in copies.Where(c => c.Copy.Of == side))
            {
                itself.Enemy?.SetPosition(enemy.Placement().MoveRight(copy.OnItsLeft ? -M12sCloneSets.ComesOutAside : M12sCloneSets.ComesOutAside));
                itself.Enemy?.PlayActionTimeline(TimelineId.CopyComesOut);
            }
        }
        script.ListsTheSplit(first.Values.Select(c => c.Enemy), copies.Select(c => c.Clone.Enemy));
    }

    private void Jump(float at, bool wings)
    {
        script.At(at, () => EachCopyWithItsPlace((enemy, place) =>
        {
            enemy.Face(place);
            enemy.Cast(ActionId.Reposition, place, animationLock: 2.1f);
        }));
        script.At(at + JumpLands, () => EachCopyWithItsPlace((enemy, place) => enemy.SetPosition(enemy.Placement().Face(place) with { Position = place })));
        script.At(at + JumpTurnsBack, () => EachCopyWithItsPlace((enemy, _) => enemy.TurnTo(0f)));

        void EachCopyWithItsPlace(Action<SimEnemy, Vector3> act)
        {
            foreach (var (copy, clone) in copies.Where(c => c.Copy.Element == CloneElement.Wings == wings))
                if (clone.Enemy is { } enemy) act(enemy, copy.Place);
        }
    }

    private void EachCopy(Func<CloneElement, bool> which, Action<Clone> act)
    {
        foreach (var (_, clone) in copies.Where(c => which(c.Copy.Element))) act(clone);
    }
}

public enum CloneElement { Fire, Dark, Wings }

// One of the two a clone splits into, and the corner it jumps to.
public sealed record M12sCopy(Direction Of, bool OnItsLeft, CloneElement Element, Direction Corner, bool Outer)
{
    public Vector3 Place => Corner.Apply(new Vector3(0f, 0f, -(Outer ? M12sCloneSets.OuterCorner : M12sCloneSets.InnerCorner)));
}

// Where the clones stand, the first time and the second. The bots go by it too.
internal static class M12sCloneSets
{
    public const float ComesOutAside = 5f, OuterCorner = 14f, InnerCorner = 7.07f;
    private const float FirstAway = 14f;

    // Eighths of a turn clockwise.
    public static Direction Turned(Direction from, int eighths) => Direction.All[(from.Index() + eighths + 8) % 8];
    public static Direction Across(Direction from) => Turned(from, 4);

    public static bool IsInner(PartyRole role) => role.IsTank() || role.IsMelee();

    public static Vector3 FirstPlace(Direction side) => side.Apply(new Vector3(0f, 0f, -FirstAway));

    public static CloneElement ElementOf(Rolls<M12sRolls> rolls, Direction side)
        => side == rolls.TopTierSlam ? CloneElement.Fire : side == Across(rolls.TopTierSlam) ? CloneElement.Dark : CloneElement.Wings;

    // The corner the outer dark clone jumps to; the inner fire one stands before it, and the other two across.
    public static Direction OuterDark(Rolls<M12sRolls> rolls) => Copies(rolls).Single(c => c is { Element: CloneElement.Dark, Outer: true }).Corner;

    public static IReadOnlyList<M12sCopy> Copies(Rolls<M12sRolls> rolls)
    {
        // The north clone's outer copy stays in the north half, the south one's in the south; the other two take the other diagonal.
        var north = rolls.NorthAndSouthSplit;
        var east = (north == Direction.NE, rolls.EastSplitsNorth) switch
        {
            (true, true) => Direction.NW,
            (true, false) => Direction.SE,
            (false, true) => Direction.NE,
            _ => Direction.SW,
        };
        return
        [
            .. Pair(Direction.N, north, outerIsOnItsLeft: north == Direction.NE),
            .. Pair(Direction.S, Across(north), outerIsOnItsLeft: north == Direction.NE),
            // Always the left one to the south half.
            .. Pair(Direction.E, east, outerIsOnItsLeft: east == Direction.SE || east == Direction.SW),
            // The left one goes to the northwest, or else is the outer one.
            .. Pair(Direction.W, Across(east), outerIsOnItsLeft: north == Direction.NW || Across(east) == Direction.NW),
        ];

        M12sCopy[] Pair(Direction of, Direction outer, bool outerIsOnItsLeft) =>
        [
            new(of, outerIsOnItsLeft, ElementOf(rolls, of), outer, Outer: true),
            new(of, !outerIsOnItsLeft, ElementOf(rolls, of), Across(outer), Outer: false),
        ];
    }

    // -- Where each strat has everybody --

    public static Vector3 FirstPlace(Replication1Plan plan, PartyRole role)
    {
        var (x, z) = plan switch
        {
            Replication1Plan.Static or Replication1Plan.Zenith => role switch
            {
                PartyRole.MainTank => (-5.5f, -5.6f),
                PartyRole.OffTank => (-5.5f, -5.4f),
                PartyRole.RegenHealer => (-9.1f, 7.1f),
                PartyRole.ShieldHealer => (-7.2f, 9.1f),
                PartyRole.MeleeDpsA => (5.6f, 5.6f),
                PartyRole.MeleeDpsB => (5.4f, 5.5f),
                PartyRole.PhysRangedDps => (9.2f, -7.2f),
                _ => (7.2f, -9.1f),
            },
            Replication1Plan.Fixed => role switch
            {
                PartyRole.MainTank => (-5.8f, -6.4f),
                PartyRole.OffTank => (6f, 6.2f),
                PartyRole.RegenHealer => (-9.2f, 7.1f),
                PartyRole.ShieldHealer => (9.2f, -7.1f),
                PartyRole.MeleeDpsA => (-5.9f, -5.8f),
                PartyRole.MeleeDpsB => (6.3f, 6f),
                PartyRole.PhysRangedDps => (-7.1f, 9.3f),
                _ => (7.1f, -9.2f),
            },
            _ => role switch
            {
                PartyRole.MainTank => (5.7f, -4.1f),
                PartyRole.OffTank => (-5.9f, 3.9f),
                PartyRole.RegenHealer => (-4.7f, -6.7f),
                PartyRole.ShieldHealer => (4.5f, 6.8f),
                PartyRole.MeleeDpsA => (4.1f, -5.8f),
                PartyRole.MeleeDpsB => (-4f, 6.2f),
                PartyRole.PhysRangedDps => (-6.8f, -4.6f),
                _ => (6.9f, 4.6f),
            },
        };
        return new Vector3(x, 0f, z);
    }

    // Their own first, then the one across, for whoever finds it taken.
    public static IReadOnlyList<Vector3> SecondPlaces(Replication1Plan plan, Rolls<M12sRolls> rolls, PartyRole role, bool tookDark)
    {
        var (dark, inner) = (OuterDark(rolls), IsInner(role));
        if (plan == Replication1Plan.Zenith) return ByTheCones(rolls, dark, role, tookDark);
        if (tookDark && inner) return [Off(dark, plan is Replication1Plan.Static or Replication1Plan.Fixed ? 2.05f : 1.5f)];
        var clone = tookDark != inner ? Across(dark) : dark;
        var (left, right) = (Turned(clone, -1), Turned(clone, 1));
        Direction[] sides = (tookDark ? FireIsOnTheLeft(plan, clone) : DarkIsOnTheLeft(plan, role, clone)) ? [left, right] : [right, left];
        return sides.Select(side => inner ? Inner(plan, side, dark) : Outer(rolls, side)).ToList();
    }

    private static Vector3 Off(Direction side, float away, float toTheRight = 0f) => side.Apply(new Vector3(toTheRight, 0f, -away));

    // Beside the clones, where none of the cones come. For dark the first of a pair stands at the edge, or under him.
    private static IReadOnlyList<Vector3> ByTheCones(Rolls<M12sRolls> rolls, Direction outerDark, PartyRole role, bool tookDark)
    {
        var inner = IsInner(role);
        if (tookDark) return [Placed(inner ? (6.8f, -0.7f) : (-8.2f, 16f))];
        var (first, second) = inner ? (Placed((-1.2f, 0.2f)), Placed((-7.7f, 0.3f))) : (Placed((9.8f, -16.2f)), Placed((3.6f, -14.7f)));
        return role.IsFirstOfItsPair() ? [first, second] : [second, first];

        // From where it is with the outer dark clone in the northeast and the cones going east and west.
        Vector3 Placed((float X, float Z) spot)
        {
            var quarters = (outerDark.Index() - 1) / 2;
            var (x, z) = rolls.WingedScourges == Direction.E == (quarters % 2 == 0) ? spot : (-spot.Z, -spot.X);
            for (var i = 0; i < quarters; i++) (x, z) = (-z, x);
            return new Vector3(x, 0f, z);
        }
    }

    private static readonly Direction[] SupportsLook = [Direction.N, Direction.E, Direction.S, Direction.W], DpsLook = [Direction.W, Direction.S, Direction.E, Direction.N];

    private static bool FirstFoundIsOnTheLeft(Direction clone, Direction[] looks) => Array.IndexOf(looks, Turned(clone, -1)) < Array.IndexOf(looks, Turned(clone, 1));

    private static bool FireIsOnTheLeft(Replication1Plan plan, Direction clone) => plan switch
    {
        Replication1Plan.TrueNorth => FirstFoundIsOnTheLeft(clone, SupportsLook),
        Replication1Plan.Static => false,
        _ => true,
    };

    private static bool DarkIsOnTheLeft(Replication1Plan plan, PartyRole role, Direction clone) => plan switch
    {
        Replication1Plan.TrueNorth => FirstFoundIsOnTheLeft(clone, RoleGroup.Dps.Contains(role) ? DpsLook : SupportsLook),
        Replication1Plan.Static => IsInner(role) != role.IsFirstOfItsPair(),
        _ => !RoleGroup.Dps.Contains(role),
    };

    private static Vector3 Outer(Rolls<M12sRolls> rolls, Direction side)
    {
        if (side.Index() % 4 != rolls.WingedScourges.Index() % 4) return Off(side, 13.7f);
        var farClone = Turned(side, 3);
        var hasWings = Copies(rolls).Any(c => c.Corner == farClone && c.Element == CloneElement.Wings);
        return Off(side, 13.7f, hasWings ? -0.33f : 0.33f);
    }

    private static Vector3 Inner(Replication1Plan plan, Direction side, Direction outerDark)
    {
        var (away, aside) = plan switch { Replication1Plan.Static => (6.75f, 2.2f), Replication1Plan.Fixed => (6.9f, 1.3f), _ => (7.1f, 1.1f) };
        return Off(side, away, side == Turned(outerDark, -3) ? aside : -aside);
    }
}
