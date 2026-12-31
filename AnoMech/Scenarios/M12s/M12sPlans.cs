using System;
using AnoMech.Core.Game.Party;
using AnoMech.Core.UserActions;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Scenarios.M12s;

public enum MortalSlayerPlan { Roles, Priority }

// Zenith goes by the way the cones go, Static by the outer dark clone's corner alone.
public enum Replication1Plan { TrueNorth, CloneRelative, Static, Zenith, Fixed }

public enum Replication2Plan { TrueNorth, BananaCodex, Ushiko }

// Uptime: both rounds' defamations go north-east and north-west, so the melees can stay on the boss.
public enum IdyllicDreamPlan { TrueNorthUptime, TrueNorth, CaroUptime, Caro, OneAce }

// Act 1's two busters: together, both hit both tanks. One is invulnerable: the main tank.
public enum Act1BusterPlan { BothInvulnerable, OneInvulnerable, Mitigated, Apart }

// What the tanks do once the heads' lines have hit them: into the middle, where no circle comes, or out there with
// nothing getting through, the healers in the middle.
public enum HeadsPlan { RunInBothInvulnerable, RunInMainTankInvulnerable, RunInOffTankInvulnerable, RunInMitigated, StayOutInvulnerable }

// Who takes a Double Sobat: one of them, invulnerable, or both of them between them.
public enum SobatPlan { ByTheJobs, MainTank, OffTank, Both }

// How the bots play each mechanic groups have more than one way for.
public sealed record M12sPlans(MortalSlayerPlan MortalSlayer, Replication1Plan Replication1, Replication2Plan Replication2, IdyllicDreamPlan IdyllicDream)
{
    public M12sRegion Region { get; init; }
    public Act1BusterPlan Act1Busters { get; init; } = Act1BusterPlan.Mitigated;
    public HeadsPlan Heads { get; init; }
    public SobatPlan FirstSobat { get; init; } = SobatPlan.MainTank;
    public SobatPlan SecondSobat { get; init; } = SobatPlan.OffTank;
    public SobatPlan ThirdSobat { get; init; } = SobatPlan.MainTank;
    // Gunbreakers go first otherwise.
    public bool DarkKnightsGoBeforeGunbreakers { get; init; }
    // For Esoteric Finisher, after a quarter turn. The Main Tank goes to his left otherwise.
    public bool KickedTankKeepsTheirSide { get; init; }

    // From a tank's press for one to its press for the other.
    private const float FirstToThirdSobat = 410f;

    internal bool AreKnown => Enum.IsDefined(Region) && Enum.IsDefined(MortalSlayer) && Enum.IsDefined(Replication1) && Enum.IsDefined(Replication2) && Enum.IsDefined(IdyllicDream) && Enum.IsDefined(Act1Busters) && Enum.IsDefined(Heads)
        && AreKnownSobats(FirstSobat) && AreKnownSobats(SecondSobat) && AreKnownSobats(ThirdSobat);

    private static bool AreKnownSobats(SobatPlan plan) => Enum.IsDefined(plan) && plan != SobatPlan.ByTheJobs;

    // What the bots do: the region's usual way where nothing was picked, as far as both tanks' jobs allow it.
    public static M12sPlans Of(M12sSettings picked, M12sPlans usual, Func<PartyRole, JobId> jobOf)
    {
        var plans = usual with
        {
            MortalSlayer = picked.MortalSlayer ?? usual.MortalSlayer,
            Replication1 = picked.Replication1Way ?? usual.Replication1,
            Replication2 = picked.Replication2Way ?? usual.Replication2,
            IdyllicDream = picked.IdyllicDreamWay ?? usual.IdyllicDream,
            Act1Busters = picked.Act1Busters ?? usual.Act1Busters,
            Heads = HeadsOf(picked, usual),
        };
        bool IsBackBy(SobatPlan plan, float seconds) => plan == SobatPlan.Both || M12sTankHands.InvulnerabilityOf((byte)jobOf(TankOf(plan))).Recast <= seconds;
        // The one in the middle goes to whoever comes later: a paladin, with the longest wait, always does.
        int Turn(PartyRole tank) => jobOf(tank) switch { JobId.Warrior => 0, JobId.Gunbreaker => 2, JobId.DarkKnight => usual.DarkKnightsGoBeforeGunbreakers ? 1 : 3, _ => 4 };
        var takesTheSecond = Turn(MainTank) > Turn(OffTank) ? SobatPlan.MainTank : SobatPlan.OffTank;
        var first = Picked(picked.FirstSobat) ?? Other(takesTheSecond);
        var second = Picked(picked.SecondSobat) is { } wanted && (!picked.Plays(M12sPart.Replication1) || IsPossibleAfter(first, wanted)) ? wanted : first == SobatPlan.Both ? takesTheSecond : Other(first);
        var third = Picked(picked.ThirdSobat) is { } last && (!picked.Plays(M12sPart.MutatingCells) || IsPossibleAfter(second, last)) ? last : second == SobatPlan.Both ? Other(takesTheSecond) : Other(second);
        if (picked.Plays(M12sPart.Replication1) && third == first && !IsBackBy(third, FirstToThirdSobat)) third = SobatPlan.Both;
        return plans with { FirstSobat = first, SecondSobat = second, ThirdSobat = third };
    }

    // The region's way with the heads, or what's left of it after its tanks' way with Act 1.
    public static HeadsPlan HeadsOf(M12sSettings picked, M12sPlans usual)
    {
        var busters = picked.Act1Busters ?? usual.Act1Busters;
        if (picked.Heads is { } wanted && (!picked.Plays(M12sPart.Act1) || IsPossibleAfter(busters, wanted))) return wanted;
        return busters switch
        {
            Act1BusterPlan.BothInvulnerable => HeadsPlan.RunInMitigated,
            Act1BusterPlan.OneInvulnerable => HeadsPlan.RunInOffTankInvulnerable,
            _ => usual.Heads == HeadsPlan.StayOutInvulnerable ? usual.Heads : HeadsPlan.RunInBothInvulnerable,
        };
    }

    // No tank is invulnerable twice within the two minutes between the two.
    public static bool IsPossibleAfter(Act1BusterPlan before, HeadsPlan wanted) => before switch
    {
        Act1BusterPlan.BothInvulnerable => wanted == HeadsPlan.RunInMitigated,
        Act1BusterPlan.OneInvulnerable => !IsInvulnerableForTheHeads(wanted, MainTank),
        _ => true,
    };

    internal bool IsInvulnerableForAct1(PartyRole tank) => Act1Busters == Act1BusterPlan.BothInvulnerable || Act1Busters == Act1BusterPlan.OneInvulnerable && tank == MainTank;

    internal static bool IsInvulnerableForTheHeads(HeadsPlan plan, PartyRole tank) => plan switch
    {
        HeadsPlan.RunInMitigated => false,
        HeadsPlan.RunInMainTankInvulnerable => tank == MainTank,
        HeadsPlan.RunInOffTankInvulnerable => tank == OffTank,
        _ => true,
    };

    // No tank is invulnerable twice within the four minutes between two of them.
    public static bool IsPossibleAfter(SobatPlan before, SobatPlan wanted) => wanted == SobatPlan.Both || wanted != before;

    private static SobatPlan? Picked(SobatPlan? plan) => plan == SobatPlan.ByTheJobs ? null : plan;

    private static PartyRole TankOf(SobatPlan plan) => plan == SobatPlan.MainTank ? MainTank : OffTank;

    private static SobatPlan Other(SobatPlan tank) => tank == SobatPlan.MainTank ? SobatPlan.OffTank : SobatPlan.MainTank;

    // Alone: who takes it so; null when both share it.
    internal (PartyRole? Alone, PartyRole Holder) DoubleSobat(int which) => (which switch { 0 => FirstSobat, 1 => SecondSobat, _ => ThirdSobat }) switch
    {
        SobatPlan.MainTank => (MainTank, MainTank),
        SobatPlan.OffTank => (OffTank, OffTank),
        _ => (null, MainTank),
    };
}
