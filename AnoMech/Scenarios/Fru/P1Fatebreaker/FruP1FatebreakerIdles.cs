using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game.Party;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// Where a seat stands around him while nothing's happening; x east, y south.
internal sealed record FruP1FatebreakerIdle(Vector2 AfterTheCones, Vector2 AfterTheTurn, Vector2 AfterFallOfFaith);

internal static class FruP1FatebreakerIdles
{
    public static readonly IReadOnlyDictionary<PartyRole, FruP1FatebreakerIdle> Na = new Dictionary<PartyRole, FruP1FatebreakerIdle>
    {
        [MainTank] = new(new(0f, -5.9f), new(-0.1f, -2.6f), new(-0.1f, -4.6f)),
        [OffTank] = new(new(2.2f, -4.7f), new(0.1f, 3.2f), new(0f, -4.5f)),
        [RegenHealer] = new(new(-6.4f, 1.4f), new(-0.8f, 4.3f), new(-0.2f, 4.2f)),
        [ShieldHealer] = new(new(0.2f, 5.7f), new(1f, 4.3f), new(0f, 4.5f)),
        [MeleeDpsA] = new(new(-4.4f, 4.1f), new(-1.9f, 4.1f), new(-0.8f, 4f)),
        [MeleeDpsB] = new(new(3.5f, 4.7f), new(1.8f, 4.1f), new(0.5f, 4.1f)),
        [PhysRangedDps] = new(new(-6f, -4.7f), new(-0.6f, 4.6f), new(-0.2f, 4.9f)),
        [CasterDps] = new(new(7.3f, -0.6f), new(1.8f, 4.7f), new(0.2f, 4.5f)),
    };

    public static readonly IReadOnlyDictionary<PartyRole, FruP1FatebreakerIdle> Eu = new Dictionary<PartyRole, FruP1FatebreakerIdle>
    {
        [MainTank] = new(new(0f, -6f), new(-3.9f, -2.1f), new(0f, -4.9f)),
        [OffTank] = new(new(0.1f, -5.6f), new(0f, -3.2f), new(0f, -5.2f)),
        [RegenHealer] = new(new(-6.7f, 1.2f), new(-4.6f, -1.6f), new(-0.2f, 3.8f)),
        [ShieldHealer] = new(new(0.4f, 5.8f), new(-4.9f, -1.4f), new(-0.1f, 4.3f)),
        [MeleeDpsA] = new(new(-4.3f, 4f), new(-3.2f, 2f), new(-0.6f, 3.8f)),
        [MeleeDpsB] = new(new(3.5f, 4.5f), new(-2.3f, 3.4f), new(-0.1f, 3.9f)),
        [PhysRangedDps] = new(new(-7f, -4.9f), new(-4.8f, 3f), new(-0.1f, 4.8f)),
        [CasterDps] = new(new(7.7f, -0.5f), new(-4.5f, 5.1f), new(0f, 4.7f)),
    };

    public static readonly IReadOnlyDictionary<PartyRole, FruP1FatebreakerIdle> Jp = new Dictionary<PartyRole, FruP1FatebreakerIdle>
    {
        [MainTank] = new(new(0f, -5.9f), new(-0.8f, 2.2f), new(-0.1f, -3.6f)),
        [OffTank] = new(new(0f, -4.8f), new(-0.1f, -2.2f), new(0f, -4.4f)),
        [RegenHealer] = new(new(-6.4f, 0.6f), new(-0.7f, 3.4f), new(-0.2f, 3.8f)),
        [ShieldHealer] = new(new(4.8f, 1.4f), new(-0.7f, 4f), new(-0.1f, 4.2f)),
        [MeleeDpsA] = new(new(-4.2f, 4.1f), new(0f, 3.9f), new(-0.1f, 3.9f)),
        [MeleeDpsB] = new(new(3.4f, 4.7f), new(0.8f, 4.1f), new(0.1f, 4f)),
        [PhysRangedDps] = new(new(-6.7f, -5f), new(0.2f, 4.5f), new(0f, 4.5f)),
        [CasterDps] = new(new(6.2f, 0.6f), new(0.7f, 4.7f), new(0f, 4.6f)),
    };

    // With the towers to the east.
    public static Vector2 AfterTheTowers(PartyRole role) => role switch
    {
        MainTank => new(-2.6f, -3.7f),
        OffTank => new(-2.6f, -0.5f),
        RegenHealer => new(2.4f, 0f),
        ShieldHealer => new(1.5f, 4.1f),
        MeleeDpsA => new(1.8f, 1f),
        MeleeDpsB => new(1.6f, 1.9f),
        PhysRangedDps => new(3.3f, -3.1f),
        _ => new(5.2f, -1.5f),
    };
}
