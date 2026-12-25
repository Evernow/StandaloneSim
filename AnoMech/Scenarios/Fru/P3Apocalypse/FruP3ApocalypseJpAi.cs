using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;

namespace AnoMech.Scenarios.Fru.P3Apocalypse;

public sealed class FruP3ApocalypseJpAi : FruP3ApocalypseMovementAi
{
    public override string Name => "JP · Mana";
    public override string Group => "JP";
    public override string WhichLine => $"The tank and healer group goes one step back from the first explosion between west and northeast, and the DPS group from the one across. In each group the first two in {string.Join(", ", ZOrder.Select(Voice.ShortName))} stand halfway out and the other two at the wall. Looking out from the middle, whoever comes first of each two takes the right one of their two places.";
    public override string SpreadRule => $"In each group the first two in {string.Join(", ", ZOrder.Select(Voice.ShortName))} go near the middle and the other two well past the waymarks. If you swapped for Dark Water, you stay swapped.";

    private static readonly PartyRole[] ZOrder =
    [
        PartyRole.MeleeDpsA, PartyRole.MeleeDpsB, PartyRole.MainTank, PartyRole.OffTank,
        PartyRole.PhysRangedDps, PartyRole.RegenHealer, PartyRole.CasterDps, PartyRole.ShieldHealer,
    ];

    private const float NorthNorthwest = 7.5f;

    protected override float TankHealerOpeningOctant => NorthNorthwest;
    protected override float TankHealerSafeLineOctant => TankHealerLight + AgainstTheLights;

    private int TankHealerLight => State.Rotation <= 1 ? State.Rotation : State.Rotation + 4;

    protected override Place OpeningPlace(PartyRole role) => InTheirGroupsZ(role, afterSwaps: false);
    protected override Place StackPlace(PartyRole role) => InTheirGroupsZ(role, afterSwaps: true);
    protected override Place SafeLinePlace(PartyRole role) => InTheirGroupsZ(role, afterSwaps: true);

    private Place InTheirGroupsZ(PartyRole role, bool afterSwaps)
    {
        var group = TankHealerGroup(role, afterSwaps);
        var rank = ZOrder.Where(r => TankHealerGroup(r, afterSwaps) == group).ToList().IndexOf(role);
        return new Place(group, rank < 2, rank % 2 == 0);
    }
}
