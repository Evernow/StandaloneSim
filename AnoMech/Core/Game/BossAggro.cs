using System;
using System.Collections.Generic;
using System.Linq;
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
}

// Who a boss is on: the last to provoke it, and once they fall the next in line. It turns on the spot and
// never walks after anyone.
internal sealed class BossAggro(SimWorld world, Func<SimEnemy?> boss)
{
    // From the press until the boss turns.
    public const float ProvokeTakes = 0.9f;

    private static readonly PartyRole[] InLine =
    [
        PartyRole.MainTank, PartyRole.OffTank, PartyRole.MeleeDpsA, PartyRole.MeleeDpsB,
        PartyRole.CasterDps, PartyRole.PhysRangedDps, PartyRole.RegenHealer, PartyRole.ShieldHealer,
    ];

    private bool turns;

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

    public void Engage(PartyRole first) => GoTo(Holder ?? (world.Party.Get(first) is { } tank && tank.IsAlive() ? tank : Living().FirstOrDefault()));

    // Whenever no cast or its animation holds it.
    public void TurnWithThem()
    {
        turns = true;
        boss()?.KeepFacing(Holder);
    }

    public void HoldStill()
    {
        turns = false;
        boss()?.KeepFacing(null);
    }

    public IReadOnlyList<SimCharacter> Top(int count) => Living().Take(count).ToList();

    public void Tick()
    {
        if (Holder is { } fallen && !fallen.IsAlive()) GoTo(Living().FirstOrDefault());
    }

    private void GoTo(SimCharacter? who)
    {
        Holder = who;
        Record.Turned(world.Events.Elapsed, (who as ISimPartyMember)?.Role);
        boss()?.SetTarget(who, follow: false);
        if (turns) boss()?.KeepFacing(who);
    }

    // Most enmity first. Nobody for someone practising alone who isn't a tank.
    private IEnumerable<SimCharacter> Living()
        => InLine.Any(role => role.IsTank() && world.Party.Get(role) is not null)
            ? InLine.Select(role => world.Party.Get(role)).OfType<SimCharacter>().Where(member => member.IsAlive()).OrderBy(member => member != Holder)
            : [];
}
