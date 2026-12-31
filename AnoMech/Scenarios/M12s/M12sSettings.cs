using System.Collections.Generic;
using AnoMech.Core.Scenarios;

namespace AnoMech.Scenarios.M12s;

public enum M12sPart
{
    FirstPhase,
    MortalSlayer,
    Act1,
    Act2,
    Act3,
    CurtainCall,
    SecondMortalSlayer,
    Slaughtershed,
    SecondPhase,
    Replication1,
    Replication2,
    MutatingCells,
    IdyllicDream,
    IdyllicTowers,
    ArcadianHell,
}

// Start: seconds since its phase's pull, the second one's being from the checkpoint.
public sealed record M12sStart(M12sPart Part, string Label, float Start, string Covers) : StartPoint(Label, Start, Covers);

public sealed class M12sSettings : IStartPoints
{
    private static readonly M12sStart[] Entries =
    [
        new(M12sPart.FirstPhase, "Whole phase", 0f, "The pull to Lindwurm's defeat."),
        new(M12sPart.MortalSlayer, "Mortal Slayer", 0f, "The pull, The Fixer and the first orbs."),
        new(M12sPart.Act1, "Act 1", 63f, "Grotesquerie: Act 1, up to the bursts."),
        new(M12sPart.Act2, "Act 2", 105f, "Grotesquerie: Act 2 with its chains and towers, then Splattershed."),
        new(M12sPart.Act3, "Act 3", 194f, "Grotesquerie: Act 3 with its platforms and both heads."),
        new(M12sPart.CurtainCall, "Curtain Call", 241f, "Grotesquerie: Curtain Call, then Splattershed."),
        new(M12sPart.SecondMortalSlayer, "Mortal Slayer 2", 292f, "The second set of orbs."),
        new(M12sPart.Slaughtershed, "Slaughtershed", 328f, "All three Slaughtersheds, then the end of the first phase."),
        new(M12sPart.SecondPhase, "Whole phase", 0f, "The pull from the checkpoint to Lindwurm II's defeat."),
        new(M12sPart.Replication1, "Replication 1", 0f, "The pull from the checkpoint and Replication 1."),
        new(M12sPart.Replication2, "Replication 2", 78f, "Staging, Replication 2 and its Reenactment."),
        new(M12sPart.MutatingCells, "Mutating Cells", 173.5f, "Mutating Cells, Blood Mana and Netherworld."),
        new(M12sPart.IdyllicDream, "Idyllic Dream", 256f, "Idyllic Dream up to the split stage."),
        new(M12sPart.IdyllicTowers, "Idyllic Dream towers", 388.6f, "The towers, then the rest of Idyllic Dream."),
        new(M12sPart.ArcadianHell, "Arcadian Hell", 466.3f, "The last Double Sobat and the raidwides up to the enrage."),
    ];

    private static readonly M12sStart[] FirstPhases = Entries[..(int)M12sPart.SecondPhase], SecondPhases = Entries[(int)M12sPart.SecondPhase..];

    public M12sPart Part { get; set; }
    public AfterStart Then { get; set; }

    // How the bots play it; null is what the picked strat's groups do.
    public MortalSlayerPlan? MortalSlayer { get; set; }
    public Act1BusterPlan? Act1Busters { get; set; }
    public HeadsPlan? Heads { get; set; }
    public Replication1Plan? Replication1Way { get; set; }
    public Replication2Plan? Replication2Way { get; set; }
    public IdyllicDreamPlan? IdyllicDreamWay { get; set; }
    public SobatPlan? FirstSobat { get; set; }
    public SobatPlan? SecondSobat { get; set; }
    public SobatPlan? ThirdSobat { get; set; }

    // Those of the phase it is set to.
    IReadOnlyList<StartPoint> IStartPoints.All => IsInTheSecondPhase(Part) ? SecondPhases : FirstPhases;
    int IStartPoints.Picked { get => Part - WholePhaseOf(Part); set => Part = WholePhaseOf(Part) + value; }

    internal bool KeepsGoing => Then == AfterStart.KeepGoing;

    internal bool Plays(M12sPart part) => Plays(Part, KeepsGoing, part);

    public static M12sStart Of(M12sPart part) => Entries[(int)part];

    public static bool Plays(M12sPart picked, bool keepsGoing, M12sPart part)
        => part == picked || IsInTheSecondPhase(part) == IsInTheSecondPhase(picked) && part > picked && (keepsGoing || picked == WholePhaseOf(picked));

    public static bool IsInTheSecondPhase(M12sPart part) => part >= M12sPart.SecondPhase;

    private static M12sPart WholePhaseOf(M12sPart part) => IsInTheSecondPhase(part) ? M12sPart.SecondPhase : M12sPart.FirstPhase;
}
