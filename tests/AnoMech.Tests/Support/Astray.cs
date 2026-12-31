using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Fru;

namespace AnoMech.Tests;

// A person who walks the strat's way at a player's speed, and slides on Diamond Dust's ice, except from `from`
// to `until`, when they go where `astray` sends them instead. They press Arm's Length when the strat has it up, and
// provoke and cleanse when it says so.
// Needs a Takeover before `from`.
internal static class Astray
{
    private const float RunSpeed = 6f, IceSpeed = 20f;

    public static Action<ScenarioProbe> Walk(PartyRole role, float from, float until, Func<Vector2, Vector2> astray)
    {
        var press = PressesWithTheStrat(role);
        return p =>
        {
            if (p.Time < from - 1f) return;
            press(p);
            Step(p, role, from, until, astray);
        };
    }

    public static Action<ScenarioProbe> PressesWithTheStrat(PartyRole role)
    {
        var up = false;
        StratPath? heard = null;
        bool provokes = false, cleanses = false;
        return p =>
        {
            if (p.Member(role) is not { StratPath: { } path } me || !me.IsAlive()) return;
            if (heard != path) (heard = path).Pressed += action =>
            {
                provokes |= action == JobActions.Provoke;
                cleanses |= action == Esuna.ActionId;
            };
            if (provokes) Provoke(p, me);
            if (cleanses) Cleanse(p, me);
            provokes = cleanses = false;
            if (path.KnockbackImmune && !up) me.AddStatus(KnockbackImmunity.ArmsLength, KnockbackImmunity.Seconds);
            up = path.KnockbackImmune;
        };
    }

    // At the one enemy there is to provoke.
    public static void Provoke(ScenarioProbe p, SimCharacter by)
    {
        if (p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e is { IsActive: true, Targetable: true }) is { } enemy)
            JobActions.ApplyEffects(by, JobActions.Provoke, (ulong)enemy.GameObjectId, Random.Shared);
    }

    // The nearest one with something Esuna takes off.
    private static void Cleanse(ScenarioProbe p, SimCharacter by)
    {
        var who = p.World.Party.ActiveMembers().Where(m => m.IsAlive() && m.ActiveStatuses.Any(s => Natives.Data.Status(s.StatusId) is { CanDispel: true }))
            .MinBy(m => Vector3.Distance(m.Position, by.Position));
        if (who is not null) JobActions.ApplyEffects(by, Esuna.ActionId, (ulong)who.GameObjectId, Random.Shared);
    }

    private static void Step(ScenarioProbe p, PartyRole role, float from, float until, Func<Vector2, Vector2> astray)
    {
        if (p.Member(role) is not { StratPath: { } path } me) return;
        HoldsAKey(me, false);
        if (!me.IsAlive() || me.MovementLocked) return;
        var home = new Vector2(path.Position.X, path.Position.Z);
        var at = new Vector2(me.Position.X, me.Position.Z);
        var to = p.Time >= from && p.Time < until ? astray(home) : home;
        var left = to - at;
        var step = (me.HasStatus(FruConstants.StatusId.ThinIce) ? IceSpeed : RunSpeed) * ScenarioRun.FrameSeconds;
        if (left.Length() < 0.02f)
        {
            me.SetRotation(path.Rotation);
            return;
        }
        var next = left.Length() <= step ? to : at + Vector2.Normalize(left) * step;
        me.SetPosition(new Vector3(next.X, 0f, next.Y));
        me.SetRotation(MathF.Atan2(left.X, left.Y));
        HoldsAKey(me, true);
    }

    // Someone put from spot to spot isn't walking until a key is down.
    public static void HoldsAKey(SimCharacter me, bool walks)
    {
        if (me is SimPlayer) ((FakeLocalPlayerInput)Natives.PlayerInput).MovementInputActive = walks;
    }
}
