using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using static AnoMech.Scenarios.Fru.P2LightRampant.FruP2LightRampantState;

namespace AnoMech.Scenarios.Fru.P2LightRampant;

public sealed class FruP2LightRampantJpAi : FruP2LightRampantMovementAi, IFruP2LightRampantChainRing
{
    public override string Name => "JP · Mana";
    public override string Group => "JP";

    public IReadOnlyList<PartyRole> ClockwiseRing { get; } =
    [
        PartyRole.RegenHealer, PartyRole.ShieldHealer, PartyRole.MainTank, PartyRole.OffTank,
        PartyRole.CasterDps, PartyRole.PhysRangedDps, PartyRole.MeleeDpsB, PartyRole.MeleeDpsA,
    ];

    private const float RingRadius = 8f;

    private static readonly Vector3[] TrailClockwiseFromNortheast =
        [new(2.5f, 0, -2.6f), new(4.1f, 0, -4.2f), new(6f, 0, -5.9f), new(8f, 0, -6.2f), new(9.6f, 0, -2.3f), new(9.6f, 0, 0.3f), new(8f, 0, 3.9f), new(6.9f, 0, 6.2f), new(5.3f, 0, 9.9f)];

    protected override void LineUp(AiManager ai) => ai.Move(3f, () => ByRole(RingAroundTheBoss), arrivalTime: 8.75f);

    protected override (float From, float To) LeavesForTheTower => (10.2f, 12.2f);
    protected override (float From, float To) LeavesForTheMiddle => (29.8f, 31f);
    protected override (Vector3 PastTheEarlyOne, Vector3 BesideIt) InPastTheLateOrbs => (new(2.7f, 0, -13.8f), new(11.2f, 0, -10.3f));
    protected override (float From, float To) LeavesForTheFirstPuddle => (9.8f, 11.5f);

    protected override Vector3[] PuddleTrail(PartyRole role) => Array.ConvertAll(TrailClockwiseFromNortheast, spot => spot * (State.Index(role) == 6 ? -1f : 1f));

    public override string WhyTower(PartyRole role)
        => $"the towers go in the order northwest, south, northeast, southwest, north, southeast to the six with chains, counted clockwise from H1: "
           + string.Join(", ", Enumerable.Range(0, 6).Select(State.Slot).Select(Voice.ShortName));

    public override string LineupRule => $"Everyone stands in a ring around her. Clockwise from H1 it's {string.Join(", ", ClockwiseRing.Select(Voice.ShortName))}.";

    public override string HammerPath(PartyRole role)
        => $"Start right next to the middle, on its {(State.Index(role) == 6 ? "southwest" : "northeast")} side, and wait there for the first hit. From then on keep walking and don't stop: straight out to the {(State.Index(role) == 6 ? "southwest" : "northeast")} waymark, dropping the second puddle on the way there, then clockwise for the last three. The towers go off right after your third one.";

    public override string WhichHammerPath => $"Of the two with hammers, whoever comes first in {string.Join(", ", PuddlePriority.Select(Voice.ShortName))} takes the southwest side.";

    private static Vector3? RingAroundTheBoss(PartyRole role) => At(45f * (role switch
    {
        PartyRole.MainTank => 0.5f,
        PartyRole.OffTank => 1.5f,
        PartyRole.CasterDps => 2.5f,
        PartyRole.PhysRangedDps => 3.5f,
        PartyRole.MeleeDpsB => 4.5f,
        PartyRole.MeleeDpsA => 5.5f,
        PartyRole.RegenHealer => 6.5f,
        _ => 7.5f,
    }), RingRadius);

    protected override int PairOctant(PartyRole role) => role switch
    {
        PartyRole.MainTank or PartyRole.PhysRangedDps => 7,
        PartyRole.ShieldHealer or PartyRole.CasterDps => 1,
        PartyRole.OffTank or PartyRole.MeleeDpsB => 3,
        _ => 5,
    };

    protected override int ClockOctant(PartyRole role) => role switch
    {
        PartyRole.MainTank => 0,
        PartyRole.CasterDps => 1,
        PartyRole.ShieldHealer => 2,
        PartyRole.MeleeDpsB => 3,
        PartyRole.OffTank => 4,
        PartyRole.MeleeDpsA => 5,
        PartyRole.RegenHealer => 6,
        _ => 7,
    };
}
