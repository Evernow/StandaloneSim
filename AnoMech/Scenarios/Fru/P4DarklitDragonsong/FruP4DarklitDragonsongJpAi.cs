using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;

namespace AnoMech.Scenarios.Fru.P4DarklitDragonsong;

public sealed class FruP4DarklitDragonsongJpAi : FruP4DarklitDragonsongMovementAi
{
    private static readonly PartyRole[] DpsWestToEast = [PartyRole.MeleeDpsA, PartyRole.MeleeDpsB, PartyRole.PhysRangedDps, PartyRole.CasterDps];

    public override string Name => "JP · Mana";
    public override string Group => "JP";
    public override string LineOrder => "Tanks and healers take the outer place on their side, and DPS the inner one";
    public override string FreeCorners => "Without a chain, the healer goes northwest, the tank northeast and the two DPS south. From west to east they go in the order M1, M2, R1, R2";

    public override Vector3 PuddleBait => new(6.8f, 0f, -7.2f);

    protected override PartyRole[] SeatEveryone()
    {
        var chained = State.LineupOrder.Take(4).ToArray();
        var free = State.LineupOrder.Skip(4).ToArray();
        var freeDps = DpsWestToEast.Where(free.Contains).ToArray();
        return [.. chained, free.First(role => !role.IsTank() && !role.IsDps()), free.First(role => role.IsTank()), freeDps[1], freeDps[0]];
    }

    protected override float OpeningScatter => 1.5f;

    protected override Vector3 OpeningSpot(PartyRole role) => LineupSpot(role) * 0.3f;

    protected override Vector3 LineupSpot(PartyRole role) => role switch
    {
        PartyRole.MainTank => new Vector3(3.6f, 0f, -2f),
        PartyRole.OffTank => new Vector3(2.8f, 0f, -2.6f),
        PartyRole.RegenHealer => new Vector3(-5f, 0f, -3.1f),
        PartyRole.ShieldHealer => new Vector3(-1.9f, 0f, -3.5f),
        PartyRole.MeleeDpsA => new Vector3(-3.5f, 0f, 6.7f),
        PartyRole.MeleeDpsB => new Vector3(-1.8f, 0f, 7.1f),
        PartyRole.PhysRangedDps => new Vector3(1.9f, 0f, 7f),
        _ => new Vector3(5.9f, 0f, 6.8f),
    };

    protected override Vector3 SpiritTakerLineSpot(PartyRole role) => role.IsDps()
        ? new Vector3(West(role) ? -7f : 6.4f, 0f, 2.3f)
        : West(role) ? new Vector3(-13.4f, 0f, -2.7f) : new Vector3(12.4f, 0f, -1.8f);

    protected override Vector3 AkhMornSpot(PartyRole role) => role == PartyRole.MainTank ? new Vector3(-9.3f, 0f, 0f) : Vector3.Zero;
}
