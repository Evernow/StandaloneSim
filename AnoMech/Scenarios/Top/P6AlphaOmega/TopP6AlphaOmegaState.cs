using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Top.P6AlphaOmega.TopP6AlphaOmegaStateOverrides;

namespace AnoMech.Scenarios.Top.P6AlphaOmega;

// Exasquares: InFirst fires the centre cross first and the outer pinwheel 2s later; otherwise the
// pinwheel leads.
public sealed record ArrowPattern(bool InFirst);

// The four exaflares of an Unlimited Wave Cannon start 1s apart at radius 24, the first at
// StartOctant (0 = N, clockwise), each next one 45 degrees further in Turn's direction.
public sealed record ExaflareSweep(int StartOctant, int Turn)
{
    public int Octant(int index) => ((StartOctant + Turn * index) % 8 + 8) % 8;
}

// A seat's LB3, owed at At: pressed once the gauge is full and no other limit break is being cast,
// looking again every RetryEvery for up to Patience, and held if its user would still be locked
// into it at DoneBy.
public sealed record LimitBreakDuty(float At, PartyRole Role, LimitBreakKind Kind, float DoneBy = float.MaxValue)
{
    public const float RetryEvery = 0.25f;
    public const float Patience = 12f;
}

// The live actors the AI reads.
public sealed class TopP6AlphaOmegaScenarioObjects
{
    public SimEnemy? AlphaOmega { get; set; }
}

public sealed class TopP6AlphaOmegaState
{
    // Cosmo Meteor's puddles drop where everyone stands at 177.66; a melee still locked into its
    // LB3 12y out past this can't reach the huddle in time and drops one on the party.
    private const float MeleeLimitBreakDoneBy = 175.5f;

    // The gauge's third bar before Cosmo Dive 2 completes anywhere from 4s before the stack lands
    // to 4s after it; until then it waits a tick short of full, where a press is an LB2.
    private const float ThirdBarEarliest = 154.57f;
    private const float ThirdBarLatest = 162.57f;

    // How late each seat starts each of the strat's staggered moves, as a share of its spread.
    public const int ReactionMoments = 7;
    private const int Seats = 8;

    public TopP6AlphaOmegaScenarioObjects Objects { get; } = new();
    public P6Practice Practice { get; }
    public bool KeepsGoing { get; }
    public IReadOnlyList<ArrowPattern> Arrows { get; }
    public IReadOnlyList<ExaflareSweep> Exaflares { get; }
    // The first four Wave Cannon proteans target these; the other four go 2s later.
    public IReadOnlyList<IReadOnlyList<PartyRole>> ProteanFirstWave { get; }
    public IReadOnlyList<PartyRole> WildChargeTargets { get; }
    // Cosmo Meteor spreads: the first four of each round go 1s before the rest.
    public IReadOnlyList<IReadOnlyList<PartyRole>> SpreadFirstWave { get; }
    public IReadOnlyList<PartyRole> FlareTargets { get; }
    public PartyRole StackTarget { get; }
    // Which of the six the busters leave takes each Cosmo Dive's stack.
    public IReadOnlyList<int> CosmoDiveStackPicks { get; }
    public float ThirdBarReadyAt { get; }
    public IReadOnlyList<float> Reactions { get; }

    // The cutscene call-outs: a seat's own pick, else the fight-wide one or the NAUR guide's.
    public PartyRole CosmoMemoryTank { get; }
    public PartyRole LeftDiveTank { get; }
    public PartyRole MagicNumber1Healer { get; }
    public PartyRole MeteorMiddleHealer { get; }
    public PartyRole FirstMelee { get; }
    public PartyRole? EnrageMelee { get; }
    // The tank at the head of each Wave Cannon's line, under an invuln.
    public IReadOnlyList<PartyRole> WaveCannonInvulns { get; }
    public IReadOnlyList<LimitBreakDuty> LimitBreakDuties { get; }

    public PartyRole MagicNumber1Tank => Other(CosmoMemoryTank);
    public PartyRole MagicNumber2Tank => CosmoMemoryTank;
    public PartyRole RightDiveTank => Other(LeftDiveTank);
    public PartyRole MagicNumber2Healer => OtherHealer(MagicNumber1Healer);
    public PartyRole SecondMelee => PairOf(FirstMelee);

    public float Reaction(int moment, PartyRole role) => Reactions[moment * Seats + (int)role];

    public TopP6AlphaOmegaState(Rng rng, SimParty party, TopP6AlphaOmegaStateOverrides overrides)
    {
        Practice = overrides.Practice;
        KeepsGoing = overrides.Then == AfterStart.KeepGoing;
        bool[] arrows = [rng.NextBool(), rng.NextBool()];
        Arrows = [new(overrides.FirstArrowInFirst ?? arrows[0]), new(overrides.SecondArrowInFirst ?? arrows[1])];
        Exaflares = Rounds(i => Pinned(overrides.Exaflares[i], new ExaflareSweep(rng.NextInt(8), rng.NextSign())));
        ProteanFirstWave = Rounds(i => Pinned(overrides.ProteanFirstWave[i], Pick(rng, 4)));
        WildChargeTargets = Rounds(i => Pinned(overrides.WildChargeTargets[i], rng.NextRole()));
        SpreadFirstWave = Rounds(i => Pinned(overrides.SpreadFirstWave[i], Pick(rng, 4)));
        FlareTargets = Pinned(overrides.FlareTargets, Pick(rng, 3));
        StackTarget = Pinned(overrides.StackTarget, rng.NextObj(PerRole.All.Except(FlareTargets).ToArray()));
        CosmoDiveStackPicks = [rng.NextInt(6), rng.NextInt(6)];
        ThirdBarReadyAt = Pinned(overrides.ThirdBarReadyAt, rng.NextSingle(ThirdBarEarliest, ThirdBarLatest));
        Reactions = Enumerable.Range(0, ReactionMoments * Seats).Select(_ => rng.NextSingle()).ToArray();

        var me = party.PlayerRole;
        CosmoMemoryTank = overrides.OffTankLimitBreaksFirst ? PartyRole.OffTank : PartyRole.MainTank;
        LeftDiveTank = Owner(Forced(overrides.CosmoDiveSide, me, Tanks), s => s == DiveSide.Left, PartyRole.MainTank);
        MeteorMiddleHealer = overrides.ShieldHealerGoesMiddle ? PartyRole.ShieldHealer : PartyRole.RegenHealer;
        MagicNumber1Healer = overrides.ShieldHealerLimitBreaksFirst ? PartyRole.ShieldHealer : PartyRole.RegenHealer;
        var meleeDuty = Forced(overrides.MeleeDuty, me, Melees);
        FirstMelee = Owner(meleeDuty, IsFirst, overrides.MeleeDpsBLimitBreaksFirst ? PartyRole.MeleeDpsB : PartyRole.MeleeDpsA);
        EnrageMelee = meleeDuty.Count == 0 ? FirstMelee : EnrageOwner(meleeDuty);
        WaveCannonInvulns = overrides.MainTankInvulnsFirstWaveCannon
            ? [PartyRole.MainTank, PartyRole.OffTank]
            : [PartyRole.OffTank, PartyRole.MainTank];
        LimitBreakDuties = Duties();
    }

    // A peer's shadow of the host's roll: only what the AI reads, nothing rolled.
    private TopP6AlphaOmegaState(P6Practice practice, bool keepsGoing, ArrowPattern[] arrows, ExaflareSweep[] exaflares, PartyRole[] flareTargets,
        PartyRole leftDiveTank, PartyRole meteorMiddleHealer, PartyRole firstWaveCannonInvuln, PartyRole cosmoMemoryTank,
        PartyRole magicNumber1Healer, PartyRole firstMelee, PartyRole? enrageMelee, float[] reactions)
    {
        Practice = practice;
        KeepsGoing = keepsGoing;
        Arrows = arrows;
        Exaflares = exaflares;
        ProteanFirstWave = [[], []];
        WildChargeTargets = [];
        SpreadFirstWave = [[], []];
        FlareTargets = flareTargets;
        CosmoDiveStackPicks = [];
        Reactions = reactions;
        CosmoMemoryTank = cosmoMemoryTank;
        LeftDiveTank = leftDiveTank;
        MeteorMiddleHealer = meteorMiddleHealer;
        MagicNumber1Healer = magicNumber1Healer;
        FirstMelee = firstMelee;
        EnrageMelee = enrageMelee;
        WaveCannonInvulns = [firstWaveCannonInvuln, Other(firstWaveCannonInvuln)];
        LimitBreakDuties = Duties();
    }

    public static TopP6AlphaOmegaState? FromNetworkReplay(P6Practice practice, bool keepsGoing, bool[]? arrowsInFirst, int[]? exaflareStarts, int[]? exaflareTurns,
        PartyRole[]? flareTargets, PartyRole leftDiveTank, PartyRole meteorMiddleHealer, PartyRole firstWaveCannonInvuln,
        PartyRole cosmoMemoryTank, PartyRole magicNumber1Healer, PartyRole firstMelee, PartyRole? enrageMelee, float[]? reactions)
    {
        if (!Enum.IsDefined(practice)
            || arrowsInFirst is not { Length: 2 }
            || exaflareStarts is not { Length: 2 } || exaflareStarts.Any(o => o is < 0 or > 7)
            || exaflareTurns is not { Length: 2 } || exaflareTurns.Any(d => d is not (1 or -1))
            || flareTargets is not { Length: 3 } || flareTargets.Distinct().Count() != 3 || !flareTargets.All(Enum.IsDefined)
            || !Tanks.Contains(leftDiveTank) || !Healers.Contains(meteorMiddleHealer) || !Tanks.Contains(firstWaveCannonInvuln)
            || !Tanks.Contains(cosmoMemoryTank) || !Healers.Contains(magicNumber1Healer) || !Melees.Contains(firstMelee)
            || enrageMelee is { } enrage && !Melees.Contains(enrage)
            || reactions is not { Length: ReactionMoments * Seats } || reactions.Any(r => !float.IsFinite(r) || r is < 0f or > 1f))
            return null;
        return new(practice, keepsGoing, arrowsInFirst.Select(inFirst => new ArrowPattern(inFirst)).ToArray(),
            exaflareStarts.Zip(exaflareTurns, (start, turn) => new ExaflareSweep(start, turn)).ToArray(), flareTargets,
            leftDiveTank, meteorMiddleHealer, firstWaveCannonInvuln, cosmoMemoryTank, magicNumber1Healer, firstMelee, enrageMelee, reactions);
    }

    private IReadOnlyList<LimitBreakDuty> Duties()
    {
        List<LimitBreakDuty> duties =
        [
            new(8.73f, CosmoMemoryTank, LimitBreakKind.Tank),
            new(156.38f, FirstMelee, LimitBreakKind.Melee, MeleeLimitBreakDoneBy),
            new(165.74f, SecondMelee, LimitBreakKind.Melee, MeleeLimitBreakDoneBy),
            new(180.65f, PartyRole.CasterDps, LimitBreakKind.Caster),
            new(190.00f, PartyRole.PhysRangedDps, LimitBreakKind.PhysRanged),
            new(209.28f, MagicNumber1Tank, LimitBreakKind.Tank),
            new(215.42f, MagicNumber1Healer, LimitBreakKind.Healer),
            new(225.09f, MagicNumber2Tank, LimitBreakKind.Tank),
            new(231.20f, MagicNumber2Healer, LimitBreakKind.Healer),
        ];
        if (EnrageMelee is { } melee) duties.Add(new(253.12f, melee, LimitBreakKind.Melee));
        return duties;
    }

    private static T Pinned<T>(T? pin, T rolled) where T : class => pin ?? rolled;

    private static T Pinned<T>(T? pin, T rolled) where T : struct => pin ?? rolled;

    private static IReadOnlyList<T> Rounds<T>(Func<int, T> roll) => [roll(0), roll(1)];

    private static IReadOnlyList<PartyRole> Pick(Rng rng, int count) => rng.Shuffle(PerRole.All.ToArray()).Take(count).ToList();

    private static List<(PartyRole Role, T Value)> Forced<T>(PerRoleSetting<T> setting, PartyRole me, PartyRole[] seats) where T : struct
        => setting.Resolve(me).Where(s => seats.Contains(s.Role)).Select(s => (s.Role, s.Value)).ToList();

    // A duty the seats named goes to its claimant; one a single named seat turned down goes to the
    // other of the pair; otherwise the guide's pick stands.
    private static PartyRole Owner<T>(List<(PartyRole Role, T Value)> forced, Func<T, bool> claims, PartyRole guide)
    {
        foreach (var (role, value) in forced)
            if (claims(value)) return role;
        return forced.Count == 1 ? PairOf(forced[0].Role) : guide;
    }

    private static PartyRole? EnrageOwner(List<(PartyRole Role, MeleeLimitBreaks Value)> forced)
    {
        foreach (var (role, value) in forced)
            if (HasEnrage(value)) return role;
        return forced.Count == 1 ? PairOf(forced[0].Role) : null;
    }

    private static PartyRole PairOf(PartyRole role) => role switch
    {
        PartyRole.MainTank => PartyRole.OffTank,
        PartyRole.OffTank => PartyRole.MainTank,
        PartyRole.RegenHealer => PartyRole.ShieldHealer,
        PartyRole.ShieldHealer => PartyRole.RegenHealer,
        PartyRole.MeleeDpsA => PartyRole.MeleeDpsB,
        _ => PartyRole.MeleeDpsA,
    };

    private static PartyRole Other(PartyRole tank) => tank == PartyRole.MainTank ? PartyRole.OffTank : PartyRole.MainTank;

    private static PartyRole OtherHealer(PartyRole healer) => healer == PartyRole.RegenHealer ? PartyRole.ShieldHealer : PartyRole.RegenHealer;
}
