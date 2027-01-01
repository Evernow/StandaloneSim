using System;
using System.Collections.Generic;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.Game.Health;

// One hit before anyone's mitigation, on each of the `Sharers` it is meant to be shared by.
// PastBossDebuffs: what the party puts on the boss doesn't weaken it.
// VulnBy: a status that makes it VulnTimes as strong on whoever holds it.
// Rest: what it does to everyone it reaches besides the one it is aimed at, or those in front of a charge.
// Exact: takes that many HP whatever the mitigation and shields. LeavesOne: never the last one.
// AtOnce: how many of them go off together, each able to reach everyone.
// Grows: how much of the first one's each further one in the run adds.
public sealed record RawHit(uint Others, uint Tanks, int Sharers = 1, bool PastBossDebuffs = false, ushort VulnBy = 0, float VulnTimes = 1f, uint RestOthers = 0, uint RestTanks = 0, bool Exact = false, bool LeavesOne = false, float Grows = 0f, int AtOnce = 1)
{
    public RawHit After(int times) => Grows == 0f || times == 0 ? this : this with { Others = Grown(Others, times), Tanks = Grown(Tanks, times), RestOthers = Grown(RestOthers, times), RestTanks = Grown(RestTanks, times) };

    private uint Grown(uint first, int times) => (uint)(first * (1 + Grows * times));

    public double On(SimCharacter target, bool aimedAt)
    {
        var tank = DamageCheck.IsTank(target);
        var raw = aimedAt || RestOthers == 0 ? tank ? Tanks : Others : tank ? RestTanks : RestOthers;
        return raw * (VulnBy != 0 && target.HasStatus(VulnBy) ? VulnTimes : 1.0);
    }

    // The most it may do to someone of that much HP. What would kill anyone but a tank is aimed at one.
    public double AtMost(SimCharacter who, uint max)
        => (DamageCheck.IsTank(who) || Others < max ? Math.Max(On(who, true), RestOthers == 0 ? 0 : On(who, false)) : On(who, false)) + (AtOnce - 1) * On(who, false);
}

// What a shield holds without a crit, as a share of the max HP of whoever gets it.
public readonly record struct ShieldShare(float Tanks, float Healers, float Physical, float Casters)
{
    public float Of(JobId job) => job switch
    {
        JobId.Paladin or JobId.Warrior or JobId.DarkKnight or JobId.Gunbreaker => Tanks,
        JobId.WhiteMage or JobId.Scholar or JobId.Astrologian or JobId.Sage => Healers,
        JobId.BlackMage or JobId.Summoner or JobId.RedMage or JobId.Pictomancer => Casters,
        _ => Physical,
    };
}

// How much of a hit each armour lets in, against the middle of everyone but the tanks, who have raw numbers of their own.
// Maiming: Dragoon and Reaper. Cloth: casters and healers. Light: everyone else.
public readonly record struct Armour(float Maiming, float Light, float Cloth)
{
    public float Of(JobId job) => job switch
    {
        JobId.Paladin or JobId.Warrior or JobId.DarkKnight or JobId.Gunbreaker => 1f,
        JobId.Dragoon or JobId.Reaper => Maiming,
        JobId.WhiteMage or JobId.Scholar or JobId.Astrologian or JobId.Sage
            or JobId.BlackMage or JobId.Summoner or JobId.RedMage or JobId.Pictomancer => Cloth,
        _ => Light,
    };
}

// What a fight does to a party and what a party there is made of, at the level it's synced to.
public sealed record FightNumbers
{
    public required IReadOnlyDictionary<uint, RawHit> Hits { get; init; }

    // By the status that ticks: raw, every 3 s.
    public IReadOnlyDictionary<ushort, RawHit> Bleeds { get; init; } = new Dictionary<ushort, RawHit>();

    public required IReadOnlyDictionary<JobId, uint> MaxHp { get; init; }

    public required Armour Magic { get; init; }
    public required Armour Physical { get; init; }

    public float LetIn(SimCharacter who, DamageType type) => type.IsMagic ? Magic.Of(JobOf(who)) : type.IsPhysical ? Physical.Of(JobOf(who)) : 1f;

    private static JobId JobOf(SimCharacter who) => (JobId)((who as ISimPartyMember)?.ClassJob ?? 0);

    // Each tick of a bleed. Armour doesn't help against one that takes as much from a tank as from anyone.
    public float Tick(SimCharacter who, ushort statusId)
    {
        var row = Bleeds[statusId];
        return DamageCheck.IsTank(who) ? row.Tanks : row.Others * (row.Tanks < row.Others ? Magic.Of(JobOf(who)) : 1f);
    }

    // By the action that gives it and the status that holds it; action 0: whatever gives it.
    public required IReadOnlyDictionary<(uint Action, ushort Status), ShieldShare> Shields { get; init; }

    public ShieldShare? ShieldOf(uint action, ushort status)
        => Shields.TryGetValue((action, status), out var its) || Shields.TryGetValue((0, status), out its) ? its : null;

    // How much more a heal that crits gives.
    public float CritHeal { get; init; } = 1.6f;

    // HP a potency of 100 heals, without a crit.
    public required float HealerHealing { get; init; }
    public required float TankHealing { get; init; }
    public required float OtherHealing { get; init; }
}
