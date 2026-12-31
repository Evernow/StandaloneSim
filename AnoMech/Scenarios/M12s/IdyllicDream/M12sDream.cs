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

namespace AnoMech.Scenarios.M12s;

// What the two halves of Idyllic Dream share. Places are counted clockwise from north, as in Direction.All: those of
// the eight Lindschrats and those of the players' copies, which a Lindschrat each stands in front of.
internal sealed class M12sDream
{
    public SimEnemy?[] Ring { get; } = new SimEnemy?[8];
    public M12sUnderstudy?[] Copies { get; } = new M12sUnderstudy?[8];

    // The three of the first Replication: with cones to its sides, with cones ahead and behind, and the one that kicks.
    public SimEnemy? Sideways { get; set; }
    public SimEnemy? Straight { get; set; }
    public SimEnemy? Kicker { get; set; }

    // Whom each of the eight is after, once it is settled.
    public PartyRole?[] After { get; } = new PartyRole?[8];

    // Whoever Arcadian Arcanum hit.
    public HashSet<PartyRole> Lit { get; } = [];

    public List<SimEventObject> Meteors { get; } = [];

    // Thrown by a wind meteor and not back on the ground yet.
    public HashSet<SimCharacter> InTheAir { get; } = [];

    // What this client's own bots saw of the last two, before what shows it was gone again.
    public PartyRole?[] SeenAfter { get; } = new PartyRole?[8];
    public HashSet<PartyRole> SeenLit { get; } = [];

    public static bool IsCardinal(int place) => place % 2 == 0;

    // A shared slam; the others burst.
    public static bool Slams(Rolls<M12sRolls> rolls, int place) => IsCardinal(place) == rolls.CardinalsHoldStacks;

    // The place of someone's copy.
    public static int? CopyOf(Rolls<M12sRolls> rolls, PartyRole role) => rolls.DreamPlaces.TryGet(role, out var place) ? place.Index() : null;

    public static IEnumerable<int> Reenacting(Rolls<M12sRolls> rolls, bool second) => Enumerable.Range(0, 8).Where(place => IsCardinal(place) == (rolls.CardinalUnderstudiesFirst != second));

    // Its player's Lindschrat's kind; null for one whose player never had any.
    public bool? CopySlams(Rolls<M12sRolls> rolls, int place, PartyRole?[] after)
        => Array.IndexOf(after, rolls.DreamPlaces.Holder(Direction.All[place])) is >= 0 and var tied ? Slams(rolls, tied) : null;

    public static Placement InTheRing(int place, bool looksOut = false)
    {
        var at = M12sUnderstudy.At(Direction.All[place], RingRadius);
        return looksOut ? at with { Rotation = at.Rotation + MathF.PI } : at;
    }

    public const float RingRadius = 10f, KickerStands = 4.5f, ConesStand = 12f;
    private const float FindsNobody = 4.05f;

    public static Vector3 SidewaysStands(Rolls<M12sRolls> rolls) => new(0f, 0f, rolls.SidewaysClone == Direction.N ? -ConesStand : ConesStand);
    public static Vector3 StraightStands(Rolls<M12sRolls> rolls) => -SidewaysStands(rolls);

    // Where the three stand, all looking south; still out of sight.
    public IReadOnlyList<Placement> PutTheThree(Rolls<M12sRolls> rolls)
    {
        Placement[] places = [new(SidewaysStands(rolls), 0f), new(new Vector3(0f, 0f, KickerStands), 0f), new(StraightStands(rolls), 0f)];
        foreach (var (clone, at) in new[] { Sideways, Kicker, Straight }.Zip(places)) clone?.SetPosition(at);
        return places;
    }

    public static SimEnemy? Lindschrat(SimWorld world) => Hidden(world, BNpcBaseId.Lindschrat, BNpcNameId.Lindschrat, LayoutId.Lindschrat, EnemyListMode.InTurn);
    public static SimEnemy? Luzzelwurm(SimWorld world) => Hidden(world, BNpcBaseId.Luzzelwurm, BNpcNameId.Luzzelwurm, LayoutId.Luzzelwurm);

    // Out of sight on the middle until it is shown.
    public static SimEnemy? Hidden(SimWorld world, uint baseId, uint nameId, uint layoutId, EnemyListMode list = EnemyListMode.Never) => world.SpawnEnemy(new EnemySpawnConfig(
        BNpcBaseId: baseId,
        NameId: nameId,
        Level: Level,
        EnemyList: list,
        Visibility: SpawnVisibility.HiddenUntilShown,
        // Without the dragon round the shoulders: that's the boss's alone.
        InitialModeAttributeFlags: baseId == BNpcBaseId.Lindschrat ? (byte)0x10 : null,
        Engaged: false,
        LayoutId: layoutId));

    public void SpawnLindschrats(SimWorld world, Rolls<M12sRolls> rolls)
    {
        for (var place = 0; place < 8; place++) Ring[place] = Lindschrat(world);
        // The one the tear takes last.
        var (stays, kicks, swallowed) = (Lindschrat(world), Lindschrat(world), Lindschrat(world));
        (Sideways, Kicker, Straight) = rolls.TearTakesSideways ? (swallowed, kicks, stays) : (stays, kicks, swallowed);
        TheThree = new[] { stays, kicks, swallowed }.OfType<SimEnemy>().ToList();
    }

    public static void Vision(M12sScript script, float at, uint look) => script.At(at, () => Vision(script.World, look));

    // The light changes along with it.
    public static void Vision(SimWorld world, uint look)
    {
        world.Map.AddEffect(look, MapEffect.Vision);
        if (LightUnder(look) is { } light) world.Map.SetWeather(light, LightFades);
    }

    private const float LightFades = 1f;

    private static byte? LightUnder(uint look) => look switch
    {
        MapEffect.VisionBegins or MapEffect.VisionCleared => WeatherId.Dreaming,
        MapEffect.VisionShows => WeatherId.InAVision,
        MapEffect.VisionOver => WeatherId.LindwurmII,
        _ => null,
    };

    public static void Each<T>(IEnumerable<T> these, Action<T> act)
    {
        foreach (var each in these.ToList()) act(each);
    }

    public const string InNeitherStack = "wasn't in either of the two stacks";

    // Told of those that came down together, and where everyone alive stood then. One that finds nobody goes off anyway.
    public static void WhenTheyHaveLanded(M12sScript script, EnemyAction slam, Action<IReadOnlyList<ActionResolved>, IReadOnlyDictionary<SimCharacter, Vector3>> judge)
    {
        List<ActionResolved> together = [];
        script.WhenResolved(resolved =>
        {
            if (resolved.Action != slam) return;
            if (resolved.Hits.Count == 0)
            {
                script.World.Events.Add(FindsNobody, () => script.Helper(M12sIdyllicDreamActions.UnmitigatedImpact, resolved.Origin));
                return;
            }
            together.Add(resolved);
            if (together.Count > 1) return;
            var stood = script.Alive.ToDictionary(member => member, member => member.Position);
            // Whatever else they stood in comes first.
            script.World.Events.Add(slam.Timing.ImpactDelay + 0.5f, () =>
            {
                judge(together.ToList(), stood);
                together.Clear();
            });
        });
    }

    // In the enemy list's order.
    public IReadOnlyList<SimEnemy> TheThree { get; private set; } = [];
    public IEnumerable<SimEnemy> TheEight => Ring.OfType<SimEnemy>();

    public void EachCopy(Action<M12sUnderstudy> act)
    {
        foreach (var copy in Copies.OfType<M12sUnderstudy>()) act(copy);
    }

    public void Clear()
    {
        foreach (var enemy in TheEight.Concat(TheThree)) enemy.Despawn();
        EachCopy(copy => copy.Leaves());
        Array.Clear(Ring);
        Array.Clear(Copies);
        (Sideways, Straight, Kicker, TheThree) = (null, null, null, []);
    }
}
