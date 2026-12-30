using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

public sealed class FruP1FatebreakerAi : FruP1FatebreakerMovementAi
{
    private static readonly PartyRole[] Line = [PhysRangedDps, RegenHealer, MeleeDpsA, MainTank, OffTank, MeleeDpsB, ShieldHealer, CasterDps];

    public override string Name => "NAUR";
    public override string Group => "NA";

    internal override float Clock(PartyRole role) => WesternClock(role);
    internal override Direction SkyImage(PartyRole role) => WesternSkyImage(role);
    internal override bool TanksOutsideInTheSky => false;
    protected override bool StartsTheTurnNorth(PartyRole role) => role is not (ShieldHealer or MeleeDpsA or MeleeDpsB);
    internal override IReadOnlyList<PartyRole> NorthInBoundOfFaith(IReadOnlyList<PartyRole> tethered) => SupportsNorth(tethered);
    private protected override IReadOnlyDictionary<PartyRole, FruP1FatebreakerIdle> Idles => FruP1FatebreakerIdles.Na;
    internal override PartyRole[] FaithLine => Line;
    internal override bool FaithRunsNorthToSouth => false;
    internal override string TowersRule => "H1 always takes the north one, R2 the middle one and H2 the south one. M1, M2 and R1 fill what's left from north to south, in that order.";
    internal override int TowerFor(PartyRole role, TowerSizes sizes) => FilledFromTheNorth(role, sizes, [RegenHealer, CasterDps, ShieldHealer], [MeleeDpsA, MeleeDpsB, PhysRangedDps]);
    internal override P1Trail FirstTrailAsUsual => P1Trail.InvulnerableAndKeepsHim;

    internal static float WesternClock(PartyRole role) => role switch
    {
        MainTank => North,
        OffTank => East,
        ShieldHealer => South,
        RegenHealer => West,
        CasterDps => 45f,
        MeleeDpsB => 135f,
        MeleeDpsA => 225f,
        _ => 315f,
    };

    internal static Direction WesternSkyImage(PartyRole role) => role switch
    {
        MainTank => Direction.N,
        OffTank => Direction.NE,
        CasterDps => Direction.E,
        MeleeDpsB => Direction.SE,
        ShieldHealer => Direction.S,
        MeleeDpsA => Direction.SW,
        RegenHealer => Direction.W,
        _ => Direction.NW,
    };

    internal static IReadOnlyList<PartyRole> SupportsNorth(IReadOnlyList<PartyRole> tethered)
    {
        PartyRole[] supports = [OffTank, MainTank, ShieldHealer, RegenHealer], dps = [MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps];
        if (tethered.All(supports.Contains)) return [.. supports.Where(r => r != supports.First(tethered.Contains)), MeleeDpsA];
        if (tethered.All(dps.Contains)) return [.. supports.Where(r => r != MainTank), dps.First(tethered.Contains)];
        return supports;
    }

    internal static int FilledFromTheNorth(PartyRole role, TowerSizes sizes, PartyRole[] fixedSpots, PartyRole[] fill)
    {
        for (var tower = 0; tower < fixedSpots.Length; tower++)
            if (fixedSpots[tower] == role) return tower;
        var place = Array.IndexOf(fill, role);
        for (var tower = 0; tower < fixedSpots.Length; tower++)
            if ((place -= sizes[tower] - 1) < 0) return tower;
        return fixedSpots.Length - 1;
    }
}
