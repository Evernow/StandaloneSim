using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P5Pandora;

// What the replay window needs to know of it, on the run's clock.
public sealed class FruP5PandoraTargets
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

// Who Pandora is on: the last to provoke her, and once they fall the next in line. Where she turns, whom she
// swings at and where her wings go all come from here. She turns on the spot and never walks after anyone.
internal sealed class FruP5PandoraAggro(SimWorld world, FruP5PandoraObjects objects)
{
    public const float ProvokeTakes = 0.9f;

    private static readonly PartyRole[] InLine =
    [
        PartyRole.MainTank, PartyRole.OffTank, PartyRole.MeleeDpsA, PartyRole.MeleeDpsB,
        PartyRole.CasterDps, PartyRole.PhysRangedDps, PartyRole.RegenHealer, PartyRole.ShieldHealer,
    ];

    private bool turns;

    public SimCharacter? Holder { get; private set; }
    public FruP5PandoraTargets Targets { get; } = new();

    private SimEnemy? Pandora => objects.Pandora;

    public void HearProvokes()
    {
        if (Pandora is not { } pandora) return;
        pandora.Provoked += by =>
        {
            if (by is ISimPartyMember seat) Targets.Provoked(world.Events.Elapsed, seat.Role);
            world.Events.Add(ProvokeTakes, () =>
            {
                if (by.IsAlive()) GoTo(by);
            });
        };
    }

    public void Engage() => GoTo(Holder ?? Living().FirstOrDefault());

    // Whenever no cast or its animation holds her.
    public void TurnWithThem()
    {
        turns = true;
        Pandora?.KeepFacing(Holder);
    }

    public void HoldStill()
    {
        turns = false;
        Pandora?.KeepFacing(null);
    }

    public void AutoAttack()
    {
        foreach (var victim in Living().Take(2)) Pandora?.CastFromHelper(Actions.PandoraAutoAttack, victim);
    }

    public void Tick()
    {
        if (Holder is { } fallen && !fallen.IsAlive()) GoTo(Living().FirstOrDefault());
    }

    private void GoTo(SimCharacter? who)
    {
        Holder = who;
        Targets.Turned(world.Events.Elapsed, (who as ISimPartyMember)?.Role);
        Pandora?.SetTarget(who, follow: false);
        if (turns) Pandora?.KeepFacing(who);
    }

    // Most enmity first. Nobody for someone practising alone who isn't a tank.
    private IEnumerable<SimCharacter> Living()
        => InLine.Any(role => role.IsTank() && world.Party.Get(role) is not null)
            ? InLine.Select(role => world.Party.Get(role)).OfType<SimCharacter>().Where(member => member.IsAlive()).OrderBy(member => member != Holder)
            : [];
}
