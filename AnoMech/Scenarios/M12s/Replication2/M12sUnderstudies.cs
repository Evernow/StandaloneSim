using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

// The players' copies and the tethers they take over from each other; Idyllic Dream has both too.
// A copy, in order: Arrives, Appears, TiesTo, LetsGo, Changes, LooksLike; then Fades, Returns, Glows and IsDone as
// often as wanted, and Leaves.
// Tethers: From for each clone, Lock, then HolderOf and LetGo. Bots: On and InTheWay.
internal sealed class M12sUnderstudy(SimWorld world, Direction place)
{
    private const float Away = 14f, FadesAfter = 0.09f, Forever = 9999f;
    private const ushort Glow = 0x442;

    // Nobody's yet.
    private static readonly NpcAppearance Faceless = new(
        Equipment: [0, 0x2240D, 0, 0, 0, 0, 0, 0, 0, 0],
        Customize: [1, 0, 1, 50, 1, 1, 1, 1, 0x11, 0x36, 4, 0, 0, 1, 0, 0x36, 0x82, 0, 0, 0, 0, 0x4B, 0, 0x32, 0, 1]);

    private SimEnemy? faceless;
    private SimTether? tether;

    public Direction Place => place;
    // The faceless one until LooksLike.
    public SimEnemy? Body { get; private set; }

    // That far out in the direction, facing the centre.
    public static Placement At(Direction place, float away = Away) => new Placement(place.Apply(new Vector3(0f, 0f, -away)), 0f).Face(Vector3.Zero);

    // Out of sight at first.
    public void Arrives() => Body = faceless = Spawn(Faceless, SpawnVisibility.HiddenUntilShown, modelState: 6);

    public void Appears() => Body?.PlayActionTimeline(TimelineId.CloneReturns);

    public void TiesTo(SimCharacter? player)
    {
        if (Body is not null && player.IsAlive()) tether = world.Tether(Body, player, TetherId.Locked);
    }

    public void LetsGo() => tether?.Despawn();

    public void Changes() => faceless?.PlayActionTimeline(TimelineId.UnderstudyChanges);

    public void LooksLike(SimCharacter? player) => Body = Spawn(player?.FullAppearance ?? Faceless, SpawnVisibility.Visible, modelState: 0);

    public void Fades() => Body?.PlayActionTimeline(TimelineId.UnderstudyFades);

    public void Returns() => Body?.PlayActionTimeline(TimelineId.UnderstudyReturns);

    // About to do over again what its player did.
    public void Glows() => Body?.AddStatus(StatusId.Reenacting, Forever, Glow);

    public void IsDone()
    {
        Body?.RemoveStatus(StatusId.Reenacting);
        world.Events.Add(FadesAfter, Fades);
    }

    public void Leaves()
    {
        faceless?.Despawn();
        Body?.Despawn();
    }

    private SimEnemy? Spawn(NpcAppearance looks, SpawnVisibility visibility, byte modelState) => world.SpawnEnemy(new EnemySpawnConfig(
        BNpcBaseId: BNpcBaseId.Understudy,
        NameId: BNpcNameId.Understudy,
        Level: Level,
        EnemyList: EnemyListMode.Never,
        Visibility: visibility,
        Placement: At(place),
        DisplayFlags: visibility == SpawnVisibility.HiddenUntilShown ? 0x6000A : null,
        Engaged: false,
        LayoutId: LayoutId.Understudy,
        Appearance: looks,
        ModelState: modelState));
}

internal sealed class M12sPassedTethers(SimWorld world)
{
    // To each side of the line, and how long it stays with someone at least: two people running side by side don't toss it back and forth.
    private const float Reach = 1f, Stays = 0.12f;

    private readonly Dictionary<SimEnemy, SimTether> tethers = [];
    private readonly Dictionary<SimEnemy, SimCharacter> holders = [];

    // Whoever steps in its way has it from then on.
    public void From(SimEnemy? source, ushort tetherId, SimCharacter? first)
    {
        if (source is not null && first is { } holder && holder.IsAlive()) tethers[source] = world.Tether(source, new Passed(world, holder), tetherId);
    }

    // Stays with whoever has it.
    public void Lock()
    {
        foreach (var (source, tether) in tethers.ToList())
        {
            if (tether is not { IsActive: true, B: { } holder }) continue;
            holders[source] = holder;
            tether.Despawn();
            tethers[source] = world.Tether(source, holder, TetherId.Locked);
        }
    }

    // At the lock, whether they are still alive or not; null when nobody had it.
    public SimCharacter? HolderOf(SimEnemy? source) => source is null ? null : holders.GetValueOrDefault(source);

    public void LetGo(SimEnemy? source)
    {
        if (source is not null && tethers.Remove(source, out var tether)) tether.Despawn();
    }

    // Every tether from an enemy to a player there is to see, on every client.
    public static IReadOnlyList<(SimEnemy From, SimCharacter To, ushort Id)> On(SimWorld world) => world.Children.OfType<SimTether>()
        .Where(t => t is { IsActive: true, A: SimEnemy, B: ISimPartyMember })
        .Select(t => ((SimEnemy)t.A!, t.B!, t.TetherId)).ToList();

    // On the line that far from where it comes from, or halfway to who has it when they are closer than twice that.
    public static Vector3 InTheWay(Vector3 source, Vector3 holder, float away)
    {
        var line = new Vector3(holder.X - source.X, 0f, holder.Z - source.Z);
        var length = line.Length();
        return length < 0.01f ? source with { Y = 0f } : source with { Y = 0f } + line * (MathF.Min(away, length / 2f) / length);
    }

    private sealed class Passed(SimWorld world, SimCharacter first) : DynamicEnd
    {
        private readonly PassableEnd whoever = End.Passable(first, Reach, nearerAnchor: true);
        private float since = float.MinValue;

        public override SimCharacter? Resolve(SimCharacter? self, SimCharacter? other, TetherContext ctx)
        {
            if (self.IsAlive() && world.Events.Elapsed - since < Stays) return self;
            var next = whoever.Resolve(self, other, ctx);
            if (self is not null && next != self) since = world.Events.Elapsed;
            return next;
        }
    }
}
