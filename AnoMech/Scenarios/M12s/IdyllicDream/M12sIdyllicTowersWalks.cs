using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru;
using static AnoMech.Scenarios.M12s.M12sConstants;
using Towers = AnoMech.Scenarios.M12s.M12sIdyllicTowers;

namespace AnoMech.Scenarios.M12s;

internal sealed class M12sIdyllicTowersWalks : M12sDreamWalks
{
    private const uint EsunaId = 7568;
    private const float StoneIsOver = 394.25f, StoneReaches = 4.8f, HotBloodedIsOver = 394.2f;

    private static readonly (float Share, float Seconds)[]
        FirstCleanse = [(0f, 389.8f), (0.25f, 390.3f), (0.5f, 390.8f), (0.75f, 391.7f), (1f, 392.5f)],
        SecondCleanse = [(0f, 391.2f), (0.25f, 392.3f), (0.5f, 393.2f), (0.75f, 394.3f), (1f, 395.6f)];
    private const float NeverTogether = 0.4f, LooksAgainAfter = 1.4f, GlobalCooldown = 2.4f, LastChance = 396.2f;

    private readonly HashSet<PartyRole> stepsSouth = [], goesBehind = [];
    private AiManager ai = null!;

    public override void Prepare(Rng pace)
    {
        ai = new AiManager(World);
        var together = pace.NextSingle();
        foreach (var role in Enum.GetValues<PartyRole>())
        {
            if (together < 0.4f ? together < 0.1f : pace.NextSingle() < 0.25f) stepsSouth.Add(role);
            if (pace.NextSingle() < 0.08f) goesBehind.Add(role);
        }
        var (first, second, starts) = (Drawn(pace, FirstCleanse), Drawn(pace, SecondCleanse), pace.NextSingle() < 0.5f ? PartyRole.RegenHealer : PartyRole.ShieldHealer);
        TakeTurnsCleansing(first, second, starts);
    }

    private PartyRole WhoStarts(PartyRole unlessTheOtherIsDoomed)
        => !IsUp(unlessTheOtherIsDoomed) || IsDoomed(unlessTheOtherIsDoomed.Partner()) && !IsDoomed(unlessTheOtherIsDoomed) ? unlessTheOtherIsDoomed.Partner() : unlessTheOtherIsDoomed;

    private void TakeTurnsCleansing(float first, float second, PartyRole starts)
    {
        second = MathF.Max(second, first + NeverTogether);
        At(first, () => Cleanse(starts = WhoStarts(starts)));
        At(second, () => Cleanse(starts.Partner()));
        At(MathF.Min(MathF.Max(second + LooksAgainAfter, first + GlobalCooldown), LastChance), () => Cleanse(starts));
        At(MathF.Min(second + GlobalCooldown, LastChance), () => Cleanse(starts.Partner()));
        At(LastChance, () => Cleanse(starts));
        At(LastChance, () => Cleanse(starts.Partner()));
    }

    private bool IsUp(PartyRole role) => Seat(role) is { } member && member.IsAlive();

    private bool IsDoomed(PartyRole role) => IsUp(role) && Seat(role)!.ShowsStatus(StatusId.Doom);

    private readonly Dictionary<PartyRole, float> readyAt = [];
    private readonly HashSet<bool> seenDoomed = [];

    public static PartyRole TakesTheDoomOff(bool isWest) => isWest ? PartyRole.RegenHealer : PartyRole.ShieldHealer;

    // One each: the one on their own platform, or the other one if somebody else was faster there. Both, once alone.
    private void Cleanse(PartyRole healer)
    {
        if (Now < readyAt.GetValueOrDefault(healer) - 0.05f) return;
        ai.UseAction(0f, healer, EsunaId, () =>
        {
            var takesTheOther = !IsUp(healer.Partner()) || seenDoomed.Contains(IsWest(healer)) && !readyAt.ContainsKey(healer);
            var doomed = Doomed(IsWest(healer)) ?? (takesTheOther ? Doomed(!IsWest(healer)) : null);
            if (doomed is not null) readyAt[healer] = Now + GlobalCooldown;
            return doomed;
        });
    }

    private SimCharacter? Doomed(bool west) => World.Party.ActiveMembers().FirstOrDefault(m => m.IsAlive() && m.ShowsStatus(StatusId.Doom) && m.Position.X < 0f == west);

    public override void Tick()
    {
        if (Now is > Towers.SplitsAt and < Towers.SoakedAt) SeeLight(World, Dream);
        if (Now is < Towers.SoakedAt or > LastChance) return;
        foreach (var isWest in new[] { true, false })
            if (Doomed(isWest) is not null) seenDoomed.Add(isWest);
    }

    public static void SeeLight(SimWorld world, M12sDream dream)
    {
        foreach (var member in world.Party.ActiveMembers())
            if (member is ISimPartyMember seat && member.ShowsStatus(StatusId.LightResistanceDown)) dream.SeenLit.Add(seat.Role);
    }

    public override void LayOut(SeatWalk walk, PartyRole role, Rng pace)
    {
        Soak(walk, role);
        Baits(walk, role, pace);
        if (FightsClose(role))
        {
            walk.Leave(421.8f, 423f, () => Vector3.Normalize(WithinReach(role, second: false)) * 7.4f, 0.7f, notBefore: 421.5f);
            Reenact(walk, role, second: false, 425f, 426.4f, 424.5f, 428.8f);
        }
        else Reenact(walk, role, second: false, 421.8f, 424f, 421.5f, 428.8f);
        SecondPreview(walk, role);
        Reenact(walk, role, second: true, 444.6f, 445.9f, Towers.IsWholeForGoodAt + 0.1f, 450f);
        BesideTheTear(walk, role);
    }

    public static int Own(PartyRole role) => role switch
    {
        PartyRole.MainTank => 4,
        PartyRole.MeleeDpsA => 5,
        PartyRole.RegenHealer => 6,
        PartyRole.PhysRangedDps => 7,
        PartyRole.MeleeDpsB => 2,
        PartyRole.OffTank => 3,
        PartyRole.CasterDps => 0,
        _ => 1,
    };

    public static bool IsInner(int tower) => tower is >= 2 and <= 5;

    private static int Across(int tower) => tower ^ 1;

    private static PartyRole OwnerOf(int tower) => Enum.GetValues<PartyRole>().Single(role => Own(role) == tower);

    private Meteor MeteorAt(int tower) => M12sSplitStage.MeteorAt(tower, Rolls.DarkIsOutsideWest);

    private bool IsLit(PartyRole role) => Dream.SeenLit.Count > 0 ? Dream.SeenLit.Contains(role) : Rolls.ArcadianArcanumOn.Contains(role);

    private int Planned(PartyRole role) => TowerFor(role, IsLit, Rolls.DarkIsOutsideWest);

    public static int TowerFor(PartyRole role, Func<PartyRole, bool> isLit, bool darkIsOutsideWest)
    {
        var own = Own(role);
        var other = OwnerOf(Across(own));
        bool TakesLight(int tower) => M12sSplitStage.MeteorAt(tower, darkIsOutsideWest) is Meteor.Earth or Meteor.Fire;
        return isLit(role) && !isLit(other) && !TakesLight(own) || isLit(other) && !isLit(role) && !TakesLight(Across(own)) ? Across(own) : own;
    }

    private int TowerOf(PartyRole role)
    {
        var planned = Planned(role);
        var other = OwnerOf(Across(planned)) == role ? OwnerOf(planned) : OwnerOf(Across(planned));
        if (IsLit(role) != IsLit(other)) return planned;
        if (Now < 384f || Seat(other) is not { } partner || !partner.IsAlive()) return taken.GetValueOrDefault(role, planned);
        var (here, there) = (M12sScript.Apart(partner.Position, M12sSplitStage.Towers[planned]), M12sScript.Apart(partner.Position, M12sSplitStage.Towers[Across(planned)]));
        return Now > Towers.SoakedAt ? taken.GetValueOrDefault(role, planned) : taken[role] = here < 5f && here < there - 1f ? Across(planned) : planned;
    }

    private readonly Dictionary<PartyRole, int> taken = [];

    private void Soak(SeatWalk walk, PartyRole role)
    {
        var side = SideOf(role);
        walk.Leave(376.8f, 378.3f, () =>
        {
            var tower = TowerOf(role);
            var south = MathF.Sign(M12sSplitStage.Towers[tower].Z);
            return IsInner(tower) ? Spot(side * 7.7f, south * 2.5f) : Spot(side * 15.5f, south * 3f);
        }, 0.7f, inPlaceBy: 384.8f, notBefore: 376.6f);
        walk.Leave(385.9f, 387.2f, () =>
        {
            var tower = TowerOf(role);
            var (inward, z) = InItsTower(MeteorAt(tower), IsInner(tower));
            return M12sSplitStage.Towers[tower] + Spot(-side * inward, z);
        }, 0.15f, inPlaceBy: 388.2f, notBefore: 385.8f);
        walk.Rest(388.75f);
    }

    private static (float Inward, float Z) InItsTower(Meteor meteor, bool inner) => (meteor, inner) switch
    {
        (Meteor.Dark, true) => (0.5f, 1.8f),
        (Meteor.Dark, false) => (-0.7f, 1.5f),
        (Meteor.Earth, true) => (0.7f, 0f),
        (Meteor.Earth, false) => (0f, 0f),
        (Meteor.Fire, true) => (0.9f, 0.2f),
        (Meteor.Fire, false) => (0.2f, 0.2f),
        (_, true) => (1.9f, 0.3f),
        _ => (2.3f, 0.2f),
    };

    private Meteor Took(PartyRole role) => MeteorAt(TowerOf(role));

    private Vector3 Bait(PartyRole role)
    {
        var tower = TowerOf(role);
        var (meteor, inner) = (MeteorAt(tower), IsInner(tower));
        var (x, z) = Plan switch
        {
            IdyllicDreamPlan.TrueNorth => meteor switch { Meteor.Wind => (9.4f, 0f), Meteor.Dark => (-7.1f, -6f), _ => inner ? (-10.4f, -4.6f) : (-13.7f, 8.8f) },
            IdyllicDreamPlan.Caro => meteor switch { Meteor.Wind => (8.5f, -7.3f), Meteor.Dark => (-8.7f, 0f), Meteor.Earth => (-10.8f, 0f), _ => (-8.9f, 7.4f) },
            _ => meteor switch { Meteor.Wind => (6.5f, 3.1f), Meteor.Dark => (-9.3f, 6f), _ => inner ? (-9.3f, 7.5f) : (-13.2f, -8.5f) },
        };
        return Spot(IsWest(role) ? x : -x, z);
    }

    private bool IsByTheStone(Vector3 at) => Enumerable.Range(0, M12sSplitStage.Towers.Count).Any(tower => MeteorAt(tower) == Meteor.Earth && M12sScript.Apart(at, M12sSplitStage.Towers[tower]) < StoneReaches);

    private void Baits(SeatWalk walk, PartyRole role, Rng pace)
    {
        var side = SideOf(role);
        var scatter = Plan == IdyllicDreamPlan.Caro ? 0.3f : 0.5f;
        var (setsOff, after, landed) = (pace.NextSingle(), pace.NextSingle(394.3f, 395.2f), pace.NextSingle(391.7f, 393f));
        var rests = SeatWalk.Somewhere(pace, 0.7f);
        walk.Leave(389.3f, 389.3f, () =>
        {
            var here = PositionOf(role) ?? default;
            var goes = Bait(role);
            switch (Took(role))
            {
                case Meteor.Wind:
                    return Now < (IsByTheStone(goes) ? after : landed) ? here : goes;
                case Meteor.Fire:
                    return Now < float.Lerp(HotBloodedIsOver, 395.8f, setsOff) ? here : goes;
                case Meteor.Dark:
                    if (Now < float.Lerp(389.8f, 391.6f, setsOff)) return here;
                    return IsByTheStone(goes) && Now < after ? BesideHim(side, rests) : goes;
                default:
                    if (Now < float.Lerp(389.35f, 390.6f, setsOff)) return here;
                    return IsByTheStone(goes) && Now < StoneIsOver || Plan == IdyllicDreamPlan.TrueNorth && Now < after ? Spot(side * (IsInner(TowerOf(role)) ? 9.5f : 13.2f), 1.2f) + rests : goes;
            }
        }, scatter: 0f);
        walk.Leave(400.1f, 402.4f, () => Spot((Took(role) == Meteor.Wind ? -side : side) * AtHisEdge(role), 0.4f), 0.9f, notBefore: 399.7f);
    }

    private static float AtHisEdge(PartyRole role) => role.IsHealer() ? 8.2f : role.IsTank() || role.IsMelee() ? 8.7f : 9.1f;

    private static Vector3 BesideHim(float side, Vector3 rests) => Spot(side * 6.9f, 1f) + rests;

    private void Reenact(SeatWalk walk, PartyRole role, bool second, float from, float to, float notBefore, float inPlaceBy)
        => walk.Leave(from, to, () => WithinReach(role, second), 0.8f, inPlaceBy: inPlaceBy, notBefore: notBefore);

    private Vector3 WithinReach(PartyRole role, bool second) => StackOf(Rolls, Dream, Plan, role, second, Dream.SeenAfter);

    public static Vector3 StackOf(Rolls<M12sRolls> rolls, M12sDream dream, IdyllicDreamPlan plan, PartyRole role, bool second, PartyRole?[] after)
    {
        var cardinal = rolls.CardinalUnderstudiesFirst != second;
        var (copy, spot) = (plan, cardinal) switch
        {
            (IdyllicDreamPlan.TrueNorth, true) => role.IsTank() ? (2, Spot(15.1f, -1.4f)) : (0, Spot(2.5f, -14.9f)),
            (IdyllicDreamPlan.TrueNorth, false) => role.IsTank() ? (3, Spot(12f, 8.9f)) : (1, Spot(11.9f, -10.2f)),
            (IdyllicDreamPlan.Caro, true) => IsWest(role) ? (6, Spot(-16.6f, 0f)) : (2, Spot(16.4f, 0f)),
            (IdyllicDreamPlan.Caro, false) => IsWest(role) ? (5, Spot(-11.6f, 11.6f)) : (1, Spot(11.8f, -11.8f)),
            (_, true) => IsWest(role) ? (0, Spot(-1.1f, -16.5f)) : (6, Spot(-16.4f, 0f)),
            _ => IsWest(role) ? (7, Spot(-11.9f, -10.7f)) : (5, Spot(-12f, 10.5f)),
        };
        if (Slams(copy) != false) return spot;
        var instead = M12sDream.Reenacting(rolls, second).Where(place => Slams(place) == true).OrderBy(place => M12sScript.Apart(Towards(place, 14f), spot)).Select(place => (int?)place).FirstOrDefault();
        return instead is { } other ? Towards(other, 16f) : spot;

        bool? Slams(int at) => after.Any(tied => tied is not null) ? dream.CopySlams(rolls, at, after) : M12sDreamPlans.TakesASlam(plan, at);
    }

    private static bool FightsClose(PartyRole role) => role.IsTank() || role.IsMelee();

    private float SafeSide => Rolls.KickPlatform == Direction.W ? 1f : -1f;

    private void SecondPreview(SeatWalk walk, PartyRole role)
    {
        walk.Leave(FightsClose(role) ? 430.05f : 430.4f, FightsClose(role) ? 430.5f : 431.3f, () => Spot(SafeSide * 7f, 0f), 0.8f, inPlaceBy: 435.9f, notBefore: 430.05f);
        if (Rolls.TearTakesSideways)
        {
            walk.Leave(435.9f, 438f, () => Spot(SafeSide * 7.5f, 0f), 0.6f, notBefore: 435.9f);
            return;
        }
        var south = stepsSouth.Contains(role) ? 1f : -1f;
        walk.Leave(435.8f, 437.2f, () => FightsClose(role) ? Spot(SafeSide * 11.6f, south * 5.3f) : Spot(SafeSide * 13.3f, south * 5f), 0.5f, inPlaceBy: 439.3f);
        walk.Leave(440.5f, 442f, () => Spot(SafeSide * 7.2f, 0f), 0.8f, notBefore: 440.35f);
    }

    private void BesideTheTear(SeatWalk walk, PartyRole role)
    {
        walk.Leave(FightsClose(role) ? 451.1f : 451.5f, FightsClose(role) ? 451.6f : 452.4f, () =>
        {
            if (!Rolls.TearTakesSideways) return Plan switch
            {
                IdyllicDreamPlan.TrueNorth => Spot(5.8f, -7f),
                IdyllicDreamPlan.Caro => Spot(SideOf(role) * 6.8f, -6.7f),
                _ => Spot(-6.5f, -6.4f),
            };
            if (goesBehind.Contains(role) && wasNorth.Contains(role)) return Spot(0.2f, -13.4f);
            return Spot(0f, Plan == IdyllicDreamPlan.TrueNorth ? -1.9f : 0.4f);
        }, 0.7f, inPlaceBy: 455.1f, notBefore: 451.1f);
        At(451f, () =>
        {
            if (PositionOf(role) is { Z: < -9f }) wasNorth.Add(role);
        });
    }

    private readonly HashSet<PartyRole> wasNorth = [];
}
