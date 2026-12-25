using AnoMech.Core.Game.Party;

namespace AnoMech.Scenarios.Fru.P3Apocalypse;

public sealed class FruP3ApocalypseAi : FruP3ApocalypseMovementAi
{
    public override string Name => "NA priority / static spreads / OT bait";
    public override string Group => "NA";
    public override string WhichLine => "Tanks and healers take the end of it that's north, northwest, west or southwest, and DPS the other one, even after a Dark Water swap. Tanks and melee stand halfway out, healers and ranged at the wall. Looking out from the middle, MT, M1, H1 and R1 take the right one of the two places and the others the left one.";
    public override string SpreadRule => "Tanks and melee stay near the middle, on the intercardinals. Healers and ranged go out past the west and east waymarks. If you swapped for Dark Water, you stay swapped and take the place of the person you swapped with. You only go back to your own group when she has landed.";

    protected override float TankHealerOpeningOctant => 6f;
    protected override float TankHealerSafeLineOctant => (State.Clockwise ? new[] { 7f, 0f, 5f, 6f } : new[] { 5f, 6f, 7f, 0f })[State.Rotation];

    protected override Place OpeningPlace(PartyRole role) => PlaceOfSeat(role);
    protected override Place StackPlace(PartyRole role) => PlaceOfSeat(PlaceOf(role));
    protected override Place SafeLinePlace(PartyRole role) => PlaceOfSeat(role);

    private static Place PlaceOfSeat(PartyRole seat) => new((int)seat < 4, (int)seat % 4 < 2, (int)seat % 2 == 0);
}
