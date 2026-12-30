using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

public sealed class FruP1FatebreakerJpAi : FruP1FatebreakerMovementAi
{
    private static readonly PartyRole[] Line = [RegenHealer, ShieldHealer, MainTank, OffTank, MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps];

    public override string Name => "JP";
    public override string Group => "JP";

    internal override float Clock(PartyRole role) => role switch
    {
        OffTank => South,
        ShieldHealer => East,
        _ => FruP1FatebreakerAi.WesternClock(role),
    };

    protected override bool SpreadsClockwise(PartyRole role) => true;
    protected override float CyclonicBreakOutByWave(PartyRole role, bool pairs, int wave) => (role, pairs) switch
    {
        (OffTank, false) => Each(wave, 6.2f, 11.6f, 6.3f, 6.2f),
        (ShieldHealer, true) => 9f,
        (CasterDps, true) => 9.7f,
        (RegenHealer or ShieldHealer or PhysRangedDps or CasterDps, false) => 0.9f * base.CyclonicBreakOutByWave(role, pairs, wave),
        _ => base.CyclonicBreakOutByWave(role, pairs, wave),
    };

    protected override float SecondCyclonicBreakOutByWave(PartyRole role, bool pairs, int wave) => role switch
    {
        MainTank => pairs ? Each(wave, 9f, 10f, 12.5f, 13.8f) : Each(wave, 9.1f, 9.3f, 12.7f, 14.1f),
        OffTank => pairs ? Each(wave, 9.4f, 9.7f, 12f, 13.9f) : Each(wave, 10.3f, 13.7f, 13.2f, 14.2f),
        RegenHealer => pairs ? Each(wave, 6.3f, 7.5f, 8.8f, 11.2f) : Each(wave, 8.7f, 13f, 12.1f, 12.9f),
        ShieldHealer => pairs ? Each(wave, 7.3f, 8.9f, 10.6f, 12.3f) : Each(wave, 10.2f, 13.5f, 12.6f, 13f),
        MeleeDpsA => pairs ? Each(wave, 7.6f, 7.9f, 11f, 12.9f) : Each(wave, 8.7f, 9.1f, 11f, 12.8f),
        MeleeDpsB => pairs ? Each(wave, 8.6f, 9.4f, 11.5f, 12.8f) : Each(wave, 8.6f, 9.7f, 12.3f, 13.3f),
        PhysRangedDps => pairs ? Each(wave, 9.6f, 9.9f, 12.1f, 13.4f) : Each(wave, 12f, 14.8f, 13.9f, 14.2f),
        _ => pairs ? Each(wave, 9.3f, 9.6f, 11.2f, 12.7f) : Each(wave, 10.3f, 13.9f, 12.6f, 13.2f),
    };

    internal override Direction SkyImage(PartyRole role) => role switch
    {
        ShieldHealer => Direction.E,
        CasterDps => Direction.S,
        _ => FruP1FatebreakerAi.WesternSkyImage(role),
    };

    internal override bool TanksOutsideInTheSky => true;
    protected override bool StartsTheTurnNorth(PartyRole role) => role is MainTank or RegenHealer or PhysRangedDps or CasterDps;
    internal override IReadOnlyList<PartyRole> NorthInBoundOfFaith(IReadOnlyList<PartyRole> tethered) => FruP1FatebreakerAi.SupportsNorth(tethered);
    private protected override IReadOnlyDictionary<PartyRole, FruP1FatebreakerIdle> Idles => FruP1FatebreakerIdles.Jp;
    internal override PartyRole[] FaithLine => Line;
    internal override bool FaithRunsNorthToSouth => false;
    protected override bool EarlierGoesNorthForLightning => true;
    internal override string TowersRule => "H1 always takes the north one, H2 the middle one and R2 the south one. M1, M2 and R1 fill what's left from north to south, in that order.";
    internal override int TowerFor(PartyRole role, TowerSizes sizes) => FruP1FatebreakerAi.FilledFromTheNorth(role, sizes, [RegenHealer, ShieldHealer, CasterDps], [MeleeDpsA, MeleeDpsB, PhysRangedDps]);
    protected override (float Waiting, float Thrown) TanksApartAtTheLastLine => (2.6f, 3.8f);
    protected override Vector2 ForTheSecondBurnMark(PartyRole tank) => tank == MainTank ? new(9f, -6f) : new(14.4f, 6.6f);
}
