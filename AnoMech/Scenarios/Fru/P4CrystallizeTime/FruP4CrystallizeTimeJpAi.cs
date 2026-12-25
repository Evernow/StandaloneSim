using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios.Fru.P4CrystallizeTime;

public sealed class FruP4CrystallizeTimeJpAi : FruP4CrystallizeTimeMovementAi
{
    public override string Name => "JP · Mana";
    public override string Group => "JP";

    private const float KnockbackImmunityAt = 49.6f;
    private const float MarkerRadius = 10f;

    protected override IReadOnlyList<PartyRole> WestFirst { get; } =
        [PartyRole.RegenHealer, PartyRole.MainTank, PartyRole.OffTank, PartyRole.MeleeDpsA,
         PartyRole.MeleeDpsB, PartyRole.PhysRangedDps, PartyRole.CasterDps, PartyRole.ShieldHealer];

    public override string WhoGoesWest => $"The first in the order {string.Join(", ", WestFirst.Select(Voice.ShortName))} goes west";
    public override bool HasSpiritTakerSpots => true;
    public override bool BlocksFirstWing => true;
    public override string ReturnPlace(PartyRole role) => role.IsTank() ? "on the big purple line past the intercardinal waymark, about two steps from the wall" : "just outside the small ring in the middle";
    public override string SpiritTakerOrder => "Facing the side your Return is on, MT goes to the wall ahead on the left and OT ahead on the right. R1 and R2 take the waymarks ahead of you, H1 and H2 the ones left and right, and M1 and M2 the ones behind you";

    public override void Run(FruP4CrystallizeTimeState state, SimWorld world)
    {
        base.Run(state, world);
        new AiManager(world).Kbi(KnockbackImmunityAt);
    }

    public override Vector3 RewindSpot(PartyRole role)
    {
        var (right, forward) = role switch
        {
            PartyRole.MainTank => (-11.2f, 13.9f),
            PartyRole.OffTank => (11.2f, 13.9f),
            _ => (0f, 3.5f),
        };
        return State.North ? new Vector3(right, 0, -forward) : new Vector3(-right, 0, forward);
    }

    protected override float ReturnScatter(PartyRole role) => role.IsTank() ? 0.4f : 0.6f;

    public override Vector3 AkhMornSpot(PartyRole role) => role == PartyRole.OffTank ? new Vector3(9.3f, 0, 0) : Vector3.Zero;

    protected override Vector3 SpiritTakerSpot(PartyRole role)
    {
        var relativeNorthOctant = role switch
        {
            PartyRole.MainTank => -0.7f,
            PartyRole.OffTank => 0.7f,
            PartyRole.PhysRangedDps => -1f,
            PartyRole.CasterDps => 1f,
            PartyRole.RegenHealer => -2f,
            PartyRole.ShieldHealer => 2f,
            PartyRole.MeleeDpsA => -3f,
            _ => 3f,
        };
        var radius = role.IsTank() ? 17.6f : MarkerRadius;
        var octant = relativeNorthOctant + (State.North ? 0 : 4);
        var angle = octant * MathF.PI / 4;
        return new Vector3(MathF.Sin(angle), 0, -MathF.Cos(angle)) * radius;
    }
}
