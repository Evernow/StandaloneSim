using System.Linq;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Core.UserActions.Jobs;

// Dancer's dance-step minigame — the 4-slot step sequence + progress index that a scalar gauge
// can't hold. Standard Step draws 2 different steps, Technical Step all 4 in a random order; only the
// step in DanceSteps[StepIndex] advances it; a finish, or the Step status running out, clears it. Also
// the one-proc-per-press spend of the Silken / Flourishing procs and Improvisation's Rising Rhythm.
// Feathers, Esprit, and the statuses stay in the JobActions data table.
internal sealed unsafe class DancerStateHandler : IUserActionHandler
{
    private const uint StandardStep = 15997, TechnicalStep = 15998, Emboite = 15999, Pirouette = 16002;
    private const uint ReverseCascade = 15991, Fountainfall = 15992, RisingWindmill = 15995, Bloodshower = 15996;
    private const uint Improvisation = 16014;
    private const ushort StandardStepStatus = 1818, TechnicalStepStatus = 1819;
    private const ushort SilkenSymmetry = 2693, SilkenFlow = 2694, FlourishingSymmetry = 3017, FlourishingFlow = 3018;
    private const ushort ImprovisationStatus = 1827, RisingRhythm = 2696;
    private const float RhythmSeconds = 3f;
    private const int StepOffset = 15998;

    private readonly System.Random rng = new();
    private float rhythmIn;

    public void OnScenarioStart() => rhythmIn = 0f;

    public void OnAction(ActionType actionType, uint actionId)
    {
        if (actionType != ActionType.Action || PlayerJob.Current != JobId.Dancer || Plugin.Game?.Player is not { } player) return;
        switch (actionId)
        {
            // UNVERIFIED: which of the two goes first; Flourishing is spent before Silken.
            case ReverseCascade or RisingWindmill: SpendProc(player, FlourishingSymmetry, SilkenSymmetry); break;
            case Fountainfall or Bloodshower: SpendProc(player, FlourishingFlow, SilkenFlow); break;
            case Improvisation: rhythmIn = RhythmSeconds; break;
        }

        using var edit = JobGaugeEdit.Begin();
        var jgm = edit.Gauge;
        if (jgm == null) return;
        switch (actionId)
        {
            case StandardStep: SeedDance(jgm, 2); break;
            case TechnicalStep: SeedDance(jgm, 4); break;
            case >= Emboite and <= Pirouette:
                var g = &jgm->Dancer;
                if (g->StepIndex < 4 && g->DanceSteps[g->StepIndex] == actionId - StepOffset) g->StepIndex++;
                break;
            // Standard / Technical Finish, and the forms they resolve to by steps danced:
            case 16003 or 16004 or >= 16191 and <= 16196: ClearDance(jgm); break;
        }
    }

    public void OnTick(float deltaSeconds)
    {
        if (PlayerJob.Current != JobId.Dancer || Plugin.Game?.Player is not { } player) return;
        JobActions.EndPelotonInCombat();
        TickImprovisation(player, deltaSeconds);

        var peek = JobGaugeEdit.Peek();
        if (peek == null || peek->Dancer.DanceSteps[0] == (byte)DanceStep.Finish) return;
        if (player.HasStatus(StandardStepStatus) || player.HasStatus(TechnicalStepStatus)) return;
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge != null) ClearDance(edit.Gauge);
    }

    private static void SpendProc(SimPlayer player, ushort first, ushort second)
        => player.RemoveStatus(player.HasStatus(first) ? first : second);

    // A stack every 3s while dancing, up to 4; moving ends the dance, and Rising Rhythm ends with it.
    private void TickImprovisation(SimPlayer player, float deltaSeconds)
    {
        if (!player.HasStatus(ImprovisationStatus))
        {
            if (player.HasStatus(RisingRhythm)) player.RemoveStatus(RisingRhythm);
            return;
        }
        if (Natives.PlayerInput.MovementInputActive)
        {
            player.RemoveStatus(ImprovisationStatus);
            player.RemoveStatus(RisingRhythm);
            return;
        }
        rhythmIn -= deltaSeconds;
        if (rhythmIn > 0f) return;
        rhythmIn += RhythmSeconds;
        if (player.FindStatus(ImprovisationStatus) is { } dance)
            player.AddStatus(RisingRhythm, dance.RemainingTime, 1).ShownAsFrom(player);
    }

    // Fill the first `count` slots with different steps (Emboite..Pirouette) in a random order, the rest
    // with Finish(0); reset progress. Generated `DanceSteps` is an [UnscopedRef] Span<byte>, so its
    // indexer returns a writable ref into the gauge memory.
    private void SeedDance(JobGaugeManager* jgm, int count)
    {
        var steps = Enumerable.Range((int)DanceStep.Emboite, 4).OrderBy(_ => rng.Next()).ToArray();
        for (var i = 0; i < 4; i++)
            jgm->Dancer.DanceSteps[i] = i < count ? (byte)steps[i] : (byte)DanceStep.Finish;
        jgm->Dancer.StepIndex = 0;
    }

    private static void ClearDance(JobGaugeManager* jgm)
    {
        for (var i = 0; i < 4; i++) jgm->Dancer.DanceSteps[i] = (byte)DanceStep.Finish;
        jgm->Dancer.StepIndex = 0;
    }
}
