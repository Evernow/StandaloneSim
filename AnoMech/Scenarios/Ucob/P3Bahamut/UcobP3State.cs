using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Scenarios.Ucob.P2Nael;
using static AnoMech.Scenarios.Ucob.UcobSpots;

namespace AnoMech.Scenarios.Ucob.P3Bahamut;

// Where a boss hovers for a trio: degrees clockwise from north, and arena coordinates.
public readonly record struct P3Perch(float Bearing, float Radius)
{
    public Vector2 Spot => Polar(Bearing, Radius);
}

public sealed record P3Dragon(DragonKind Kind, P3Perch Perch);

// One run's draws, shared by the scenario and the strats.
public sealed class UcobP3State
{
    public const float RimPerch = 24f;
    private const float QuickmarchPerch = 22f;
    private const float QuickmarchAbreast = 10f;
    private const float FellruinPerch = 10f;

    public P3Start Start { get; }
    public Rolls<UcobP3Rolls> Rolls { get; }
    public float Origin { get; }
    public bool KeepsGoing { get; }
    public float EndsAt { get; }
    public PartyRole? ThirdHealer { get; }
    public UcobTanks Tanks { get; }
    public PartyRole LimitBreakTank => Tanks.Duty ?? P3Timeline.LimitBreakTank.Usual;

    public UcobP3State(P3Start start, bool keepsGoing, Rolls<UcobP3Rolls> rolls, PartyRole? thirdHealer, UcobTanks tanks)
    {
        Start = start;
        Rolls = rolls;
        ThirdHealer = thirdHealer;
        Tanks = tanks;
        Origin = P3Timeline.OriginOf(start);
        KeepsGoing = keepsGoing;
        EndsAt = P3Timeline.EndOf(start, keepsGoing);
        var octet = UcobP3Rolls.Triples[rolls.Get(UcobP3Rolls.OctetFrom)];
        OctetBahamut = Rim(octet[0]);
        OctetNael = Rim(octet[1]);
        OctetTwintania = Rim(octet[2]);
        OctetDirection = octet[0] % 2 == 0 ? -1 : 1;
        var kinds = UcobP3Rolls.DragonOrders[rolls.Get(UcobP3Rolls.OctetDragons)];
        var free = Enumerable.Range(1, 7).Select(step => ((octet[0] + step * OctetDirection) % 8 + 8) % 8).Where(spot => !octet.Contains(spot)).ToList();
        OctetDragons = [.. free.Select((spot, i) => new P3Dragon((DragonKind)kinds[i], Rim(spot)))];
        var places = UcobP3Rolls.Orders[rolls.Get(UcobP3Rolls.FellruinPlaces)];
        FellruinBahamut = new P3Perch(60f + 120f * places[0], FellruinPerch);
        FellruinNael = new P3Perch(60f + 120f * places[1], FellruinPerch);
        FellruinTwintania = new P3Perch(60f + 120f * places[2], FellruinPerch);
        var line = UcobP3Rolls.Orders[rolls.Get(UcobP3Rolls.HeavensfallPlaces)];
        HeavensfallMiddle = 45f * rolls.Get(UcobP3Rolls.HeavensfallFrom);
        HeavensfallBahamut = new P3Perch(HeavensfallMiddle + 45f * (line[0] - 1), RimPerch);
        HeavensfallNael = new P3Perch(HeavensfallMiddle + 45f * (line[1] - 1), RimPerch);
        HeavensfallTwintania = new P3Perch(HeavensfallMiddle + 45f * (line[2] - 1), RimPerch);
    }

    public float At(float fightTime) => fightTime - Origin;

    // Whether a fight time is part of the run.
    public bool Plays(float fightTime) => At(fightTime) >= 0f && fightTime < EndsAt;

    private static P3Perch Rim(int spot) => new(45f * spot, RimPerch);

    public bool IsHealer(PartyRole role) => role is PartyRole.RegenHealer or PartyRole.ShieldHealer || role == ThirdHealer;

    public bool IsDps(PartyRole role) => !UcobTanks.IsTank(role) && !IsHealer(role);

    private IReadOnlyList<PartyRole> Order(Shuffled<PartyRole> roll) => Rolls.Get(roll);

    private IReadOnlyList<PartyRole> Front(Shuffled<PartyRole> roll, int count) => [.. Order(roll).Take(count)];

    // The stack every trio but the first marks: a tank, a healer and two DPS.
    private IReadOnlyList<PartyRole> OneOfEach(Shuffled<PartyRole> roll)
        => [Order(roll).First(UcobTanks.IsTank), Order(roll).First(IsHealer), .. Order(roll).Where(IsDps).Take(2)];

    // -- Quickmarch: the three abreast, diving side by side.

    public P3Perch QuickmarchBahamut => new(45f * Rolls.Get(UcobP3Rolls.QuickmarchFrom), QuickmarchPerch);
    public Vector2 QuickmarchNael => QuickmarchBahamut.Spot + Polar(QuickmarchBahamut.Bearing + 90f, QuickmarchAbreast);
    public Vector2 QuickmarchTwintania => QuickmarchBahamut.Spot + Polar(QuickmarchBahamut.Bearing - 90f, QuickmarchAbreast);
    public IReadOnlyList<PartyRole> QuickmarchTwisters => Front(UcobP3Rolls.QuickmarchTwisters, 4);
    public IReadOnlyList<PartyRole> QuickmarchStack => [.. Order(UcobP3Rolls.QuickmarchStack).Where(IsDps).Take(3)];
    // Every healer, and the DPS the stack left out.
    public IReadOnlyList<PartyRole> QuickmarchShakers => [.. Order(UcobP3Rolls.QuickmarchStack).Where(r => IsHealer(r) || IsDps(r) && !QuickmarchStack.Contains(r))];
    public IReadOnlyList<PartyRole> QuickmarchSpread
        => [.. Order(UcobP3Rolls.QuickmarchSpread).Where(IsHealer).Concat(Order(UcobP3Rolls.QuickmarchSpread).Where(IsDps)).Take(4)];
    public IReadOnlyList<PartyRole> QuickmarchPuddles => Front(UcobP3Rolls.QuickmarchPuddles, 4);
    public IReadOnlyList<PartyRole> QuickmarchTethers => Front(UcobP3Rolls.QuickmarchTethers, 2);

    // -- Blackfire

    public P3Perch BlackfireNael => Rim(Rolls.Get(UcobP3Rolls.BlackfireFrom));
    public P3Perch BlackfireBahamut => new(BlackfireNael.Bearing + 225f, RimPerch);
    public P3Perch BlackfireTwintania => new(BlackfireNael.Bearing + 90f, RimPerch);
    public PartyRole BlackfireDive => Order(UcobP3Rolls.BlackfireDive)[0];
    public PartyRole BlackfireBeam => Order(UcobP3Rolls.BlackfireBeam)[0];
    public IReadOnlyList<PartyRole> BlackfireLiquidHells => Front(UcobP3Rolls.BlackfireLiquidHells, P3Timeline.Bf.LiquidHells.Length);
    public IReadOnlyList<PartyRole> BlackfireHypernovas => Front(UcobP3Rolls.BlackfireHypernovas, P3Timeline.Bf.Hypernovas.Length);
    public IReadOnlyList<PartyRole> BlackfireStack => OneOfEach(UcobP3Rolls.BlackfireStack);
    // Clockwise from Nael.
    public IReadOnlyList<Vector2> BlackfireTowers => [.. new[] { 45f, 135f, 225f, 315f }.Select(d => Polar(BlackfireNael.Bearing + d, 14f))];

    // -- Fellruin

    public P3Perch FellruinBahamut { get; }
    public P3Perch FellruinNael { get; }
    public P3Perch FellruinTwintania { get; }
    public P3Quote FellruinQuote => Rolls.Get(UcobP3Rolls.FellruinQuote);
    public PartyRole FellruinRavenDive => Order(UcobP3Rolls.FellruinRavenDive)[0];
    public IReadOnlyList<PartyRole> FellruinTethers => Front(UcobP3Rolls.FellruinTethers, 2);
    // Anyone but the tank Bahamut is on.
    public IReadOnlyList<PartyRole> FellruinMeteors(PartyRole holder) => [.. Order(UcobP3Rolls.FellruinMeteors).Where(r => r != holder).Take(4)];

    // -- Heavensfall

    public float HeavensfallMiddle { get; }
    public P3Perch HeavensfallBahamut { get; }
    public P3Perch HeavensfallNael { get; }
    public P3Perch HeavensfallTwintania { get; }
    public PartyRole HeavensfallMegaflareDive => Order(UcobP3Rolls.HeavensfallDives)[0];
    public PartyRole HeavensfallTwistingDive => Order(UcobP3Rolls.HeavensfallDives)[1];
    public IReadOnlyList<PartyRole> HeavensfallTwisters => Front(UcobP3Rolls.HeavensfallTwisters, 4);
    public IReadOnlyList<PartyRole> HeavensfallPuddles => Front(UcobP3Rolls.HeavensfallPuddles, 4);
    public IReadOnlyList<PartyRole> HeavensfallHypernovas => Front(UcobP3Rolls.HeavensfallHypernovas, P3Timeline.Hf.Hypernovas.Length);
    public PartyRole HeavensfallFireball => Order(UcobP3Rolls.HeavensfallFireball).First(r => !UcobTanks.IsTank(r));
    // Clockwise from Nael, hers first if she has one.
    public IReadOnlyList<P3Perch> HeavensfallTowers
        => [.. UcobP3Rolls.TowerSets[Rolls.Get(UcobP3Rolls.HeavensfallTowers)].Select(i => 22.5f * i)
            .OrderBy(b => (MathF.Round(b - HeavensfallNael.Bearing) % 360f + 360f) % 360f).Select(b => new P3Perch(b, TowerRadius))];
    private const float TowerRadius = 22f;
    // The line each pair of slices lies on.
    public float HeavensfallBurst(int pair)
        => 22.5f * (Rolls.Get(UcobP3Rolls.HeavensfallBursts) + (Rolls.Get(UcobP3Rolls.HeavensfallClockwise) ? pair : -pair));

    // -- Tenstrike

    public IReadOnlyList<PartyRole> TenstrikeHatches => Front(UcobP3Rolls.TenstrikeHatches, 3);
    // One each: the DPS, then the healers, then the tanks.
    public IReadOnlyList<PartyRole> TenstrikeMeteors
        => [.. Order(UcobP3Rolls.TenstrikeMeteors).OrderBy(r => IsDps(r) ? 0 : IsHealer(r) ? 1 : 2)];
    public IReadOnlyList<PartyRole> TenstrikeShakers(int set) => [.. Order(UcobP3Rolls.TenstrikeShakers).Skip(4 * set).Take(4)];

    // -- Grand Octet

    public P3Perch OctetBahamut { get; }
    public P3Perch OctetNael { get; }
    public P3Perch OctetTwintania { get; }
    // 1: the dives go clockwise from Bahamut, who is on an intercardinal; -1 the other way.
    public int OctetDirection { get; }
    // In the order they dive.
    public IReadOnlyList<P3Dragon> OctetDragons { get; }
    public PartyRole OctetLunarMark => Order(UcobP3Rolls.OctetMarks)[0];
    public PartyRole OctetDragonMark(int dive) => Order(UcobP3Rolls.OctetMarks)[1 + dive];
    public PartyRole OctetMegaflareMark => Order(UcobP3Rolls.OctetMarks)[6];
    public PartyRole OctetTwistingMark => Order(UcobP3Rolls.OctetMarks)[7];
    public IReadOnlyList<Vector2> OctetTowers => [.. UcobP3Rolls.Fours[Rolls.Get(UcobP3Rolls.OctetTowers)].Select(i => Polar(45f * i, 11f))];
    public IReadOnlyList<PartyRole> OctetStack => OneOfEach(UcobP3Rolls.OctetStack);
    public IReadOnlyList<PartyRole> OctetTwisters => Front(UcobP3Rolls.OctetTwisters, 4);
}
