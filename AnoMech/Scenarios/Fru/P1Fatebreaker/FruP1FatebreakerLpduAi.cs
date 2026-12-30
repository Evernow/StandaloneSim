using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

public sealed class FruP1FatebreakerLpduAi : FruP1FatebreakerMovementAi
{
    private static readonly PartyRole[] FirstParty = [MainTank, RegenHealer, MeleeDpsA, PhysRangedDps];
    private static readonly PartyRole[] SecondParty = [OffTank, ShieldHealer, MeleeDpsB, CasterDps];
    private static readonly PartyRole[] Line = [RegenHealer, ShieldHealer, MainTank, OffTank, MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps];
    private static readonly PartyRole[] TowerHomes = [MeleeDpsA, PhysRangedDps, MeleeDpsB];

    public override string Name => "LPDU";
    public override string Group => "EU";

    internal override float Clock(PartyRole role) => FruP1FatebreakerAi.WesternClock(role);
    internal override Direction SkyImage(PartyRole role) => FruP1FatebreakerAi.WesternSkyImage(role);
    internal override bool TanksOutsideInTheSky => true;
    protected override bool StartsTheTurnNorth(PartyRole role) => FirstParty.Contains(role);
    private protected override IReadOnlyDictionary<PartyRole, FruP1FatebreakerIdle> Idles => FruP1FatebreakerIdles.Eu;
    internal override PartyRole[] FaithLine => Line;
    internal override bool FaithRunsNorthToSouth => true;
    internal override bool SharesTheSecondMark => true;
    protected override (float Waiting, float Thrown) TanksApartAtTheLastLine => (0.2f, 3.2f);

    internal override IReadOnlyList<PartyRole> NorthInBoundOfFaith(IReadOnlyList<PartyRole> tethered)
    {
        if (tethered.All(FirstParty.Contains)) return [.. FirstParty.Where(r => r != Leaves(tethered, MainTank)), OffTank];
        if (tethered.All(SecondParty.Contains)) return [.. FirstParty.Where(r => r != MainTank), Leaves(tethered, OffTank)];
        return FirstParty;
    }

    private static PartyRole Leaves(IReadOnlyList<PartyRole> tethered, PartyRole tank)
        => tethered.Contains(tank) ? tank : tethered.OrderBy(r => r switch { MeleeDpsA or MeleeDpsB => 0, PhysRangedDps or CasterDps => 1, _ => 2 }).First();

    internal override string TowersRule => "H1 always takes the north one, R2 the middle one and H2 the south one. M1 starts north, R1 in the middle and M2 south, and whoever's tower only needs one goes to the one that needs more.";
    internal override int TowerFor(PartyRole role, TowerSizes sizes)
    {
        if (role is RegenHealer) return 0;
        if (role is CasterDps) return 1;
        if (role is ShieldHealer) return 2;
        var home = Array.IndexOf(TowerHomes, role);
        if (sizes[home] > 1) return home;
        return Enumerable.Range(0, 3).First(tower => sizes[tower] > 2);
    }
}
