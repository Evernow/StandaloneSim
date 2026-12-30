using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios.Fru;

// Whom a boss was on through a run and who provoked it, on the run's clock, for the replay window.
public sealed class FruTargets
{
    private readonly List<(float Time, PartyRole? On)> targets = [];
    private readonly List<(float Time, PartyRole By)> provokes = [];

    internal void Turned(float time, PartyRole? on)
    {
        if (targets.Count == 0 || targets[^1].On != on) targets.Add((time, on));
    }

    internal void Provoked(float time, PartyRole by) => provokes.Add((time, by));

    public PartyRole? On(float time) => targets.LastOrDefault(t => t.Time <= time).On;
    public float Since(float time) => targets.LastOrDefault(t => t.Time <= time).Time;
    public float? LastProvoke(PartyRole by, float after, float until)
        => provokes.Where(p => p.By == by && p.Time > after && p.Time <= until).Select(p => (float?)p.Time).LastOrDefault();
}

// Who a boss is on: the last to provoke it, and once they fall the next in line.
internal abstract class FruAggro(SimWorld world, Func<SimEnemy?> boss)
{
    public const float ProvokeTakes = 0.9f;

    private static readonly PartyRole[] InLine =
    [
        PartyRole.MainTank, PartyRole.OffTank, PartyRole.MeleeDpsA, PartyRole.MeleeDpsB,
        PartyRole.CasterDps, PartyRole.PhysRangedDps, PartyRole.RegenHealer, PartyRole.ShieldHealer,
    ];

    private bool unseen;

    public SimCharacter? Holder { get; private set; }
    public FruTargets Targets { get; } = new();

    // Whether no cast or its animation holds the boss.
    protected bool Free { get; private set; }
    protected SimEnemy? Boss => boss();

    public void HearProvokes()
    {
        if (Boss is not { } provoked) return;
        provoked.Provoked += by =>
        {
            if (by is ISimPartyMember seat) Targets.Provoked(world.Events.Elapsed, seat.Role);
            world.Events.Add(ProvokeTakes, () =>
            {
                if (by.IsAlive()) GoTo(by);
            });
        };
    }

    // Whoever is first in line, unless a run starts with him on somebody else.
    public void Engage(PartyRole? first = null)
        => GoTo(Holder ?? (first is { } role && world.Party.Get(role) is { } tank && tank.IsAlive() ? tank : Living().FirstOrDefault()));

    public void TurnWithThem() => SetFree(true);

    public void HoldStill() => SetFree(false);

    public abstract void AutoAttack();

    // The boss goes by whether it's free and whom it's on.
    protected abstract void Mind();

    public virtual void Tick()
    {
        if (Holder is { } fallen && !fallen.IsAlive()) GoTo(Living().FirstOrDefault());
        if (unseen && Boss is { PacketSpawnPending: false }) ShowTheHolder();
    }

    private void SetFree(bool free)
    {
        Free = free;
        Mind();
    }

    private void GoTo(SimCharacter? who)
    {
        Holder = who;
        Targets.Turned(world.Events.Elapsed, (who as ISimPartyMember)?.Role);
        ShowTheHolder();
        if (Free) Mind();
    }

    // A target sent before the boss's actor is there reaches nothing.
    private void ShowTheHolder()
    {
        unseen = Boss is { PacketSpawnPending: true };
        Boss?.SetTarget(Holder, follow: false);
    }

    // Most enmity first. Nobody for someone practising alone who isn't a tank.
    protected IEnumerable<SimCharacter> Living()
        => InLine.Any(role => role.IsTank() && world.Party.Get(role) is not null)
            ? InLine.Select(role => world.Party.Get(role)).OfType<SimCharacter>().Where(member => member.IsAlive()).OrderBy(member => member != Holder)
            : [];
}
