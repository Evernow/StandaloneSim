using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.Game;

// Whom a boss was on and who provoked it, on the run's clock.
public sealed class AggroRecord
{
    private readonly List<(float Time, PartyRole? On)> targets = [];
    private readonly List<(float Time, PartyRole By)> provokes = [];

    internal void Turned(float time, PartyRole? on)
    {
        if (targets.Count == 0 || targets[^1].On != on) targets.Add((time, on));
    }

    internal void Provoked(float time, PartyRole by) => provokes.Add((time, by));

    public PartyRole? On(float time) => targets.LastOrDefault(t => t.Time <= time).On;
    public float? LastProvoke(PartyRole by, float after, float until)
        => provokes.Where(p => p.By == by && p.Time > after && p.Time <= until).Select(p => (float?)p.Time).LastOrDefault();

    // Whether the last time it came to them was then, and by their own Provoke.
    public bool Took(PartyRole who, float after, float until)
        => targets.LastOrDefault(t => t.On == who && t.Time <= until) is { On: not null } came && came.Time > after
            && provokes.Any(p => p.By == who && MathF.Abs(came.Time - p.Time - BossAggro.ProvokeTakes) < 0.1f);
}

// Who a boss is on: the last to provoke it, and once they fall the next in line. It turns on the spot, or with
// `walks` goes after them once they are `Leash` past touching hitboxes, up to `Reach` past them.
internal sealed class BossAggro(SimWorld world, Func<SimEnemy?> boss, (float Speed, float Reach, float Leash)? walks = null)
{
    // From the press until the boss turns.
    public const float ProvokeTakes = 0.9f;

    private static readonly PartyRole[] InLine =
    [
        PartyRole.MainTank, PartyRole.OffTank, PartyRole.MeleeDpsA, PartyRole.MeleeDpsB,
        PartyRole.CasterDps, PartyRole.PhysRangedDps, PartyRole.RegenHealer, PartyRole.ShieldHealer,
    ];

    // How far short of its reach it may stop.
    private const float ReachSlack = 0.1f;

    private bool turns, stays, goesAfter;

    public SimCharacter? Holder { get; private set; }
    public AggroRecord Record { get; } = new();

    public void HearProvokes()
    {
        if (boss() is not { } enemy) return;
        enemy.Provoked += by =>
        {
            if (by is ISimPartyMember seat) Record.Provoked(world.Events.Elapsed, seat.Role);
            world.Events.Add(ProvokeTakes, () =>
            {
                if (by.IsAlive()) GoTo(by);
            });
        };
    }

    // Whoever has it can also hand it to the other tank with Shirk alone.
    public void HearShirks()
    {
        if (boss() is not { } enemy) return;
        enemy.Shirked += (by, onto) => world.Events.Add(ProvokeTakes, () =>
        {
            if (by == Holder && onto is ISimPartyMember seat && seat.Role.IsTank() && onto.IsAlive()) GoTo(onto);
        });
    }

    public void Engage(PartyRole first) => GoTo(Holder ?? (world.Party.Get(first) is { } tank && tank.IsAlive() ? tank : Living().FirstOrDefault()));

    // Whenever no cast or its animation holds it.
    public void TurnWithThem()
    {
        (turns, stays) = (true, false);
        Mind(Holder);
    }

    // The same, but it never goes after them.
    public void TurnOnTheSpot()
    {
        (turns, stays) = (true, true);
        Mind(Holder);
    }

    public void HoldStill()
    {
        turns = false;
        Mind(null);
    }

    public IReadOnlyList<SimCharacter> Top(int count) => Living().Take(count).ToList();

    public void Tick()
    {
        if (Holder is { } fallen && !fallen.IsAlive()) GoTo(Living().FirstOrDefault());
        if (turns && GoesAfter(Holder) != goesAfter) Mind(Holder);
    }

    private void GoTo(SimCharacter? who)
    {
        Holder = who;
        Record.Turned(world.Events.Elapsed, (who as ISimPartyMember)?.Role);
        boss()?.SetTarget(who, follow: false);
        if (turns) Mind(who);
    }

    private void Mind(SimCharacter? who)
    {
        goesAfter = GoesAfter(who);
        if (walks is { } way) boss()?.Follow(goesAfter ? who : null, way.Speed, way.Reach);
        boss()?.KeepFacing(who);
    }

    private bool GoesAfter(SimCharacter? who)
    {
        if (stays || walks is not { } way || who is null || boss() is not { } enemy) return false;
        var past = Vector2.Distance(new(who.Position.X, who.Position.Z), new(enemy.Position.X, enemy.Position.Z)) - who.HitboxRadius - enemy.HitboxRadius;
        return past > (goesAfter ? way.Reach + ReachSlack : way.Leash);
    }

    // Most enmity first. Nobody for someone practising alone who isn't a tank.
    private IEnumerable<SimCharacter> Living()
        => InLine.Any(role => role.IsTank() && world.Party.Get(role) is not null)
            ? InLine.Select(role => world.Party.Get(role)).OfType<SimCharacter>().Where(member => member.IsAlive()).OrderBy(member => member != Holder)
            : [];
}
