using System.Collections.Generic;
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
// the one-proc-per-press spend of the Silken / Flourishing procs, Improvisation's Rising Rhythm, the Esprit
// the party earns the dancer and the dance partner kept from run to run.
// Feathers, the dancer's own Esprit, and the statuses stay in the JobActions data table.
internal sealed unsafe class DancerStateHandler : IUserActionHandler
{
    private const uint StandardStep = 15997, TechnicalStep = 15998, Emboite = 15999, Pirouette = 16002;
    private const uint ReverseCascade = 15991, Fountainfall = 15992, RisingWindmill = 15995, Bloodshower = 15996;
    private const uint Improvisation = 16014, ClosedPositionAction = 16006, Ending = 18073;
    private const ushort StandardStepStatus = 1818, TechnicalStepStatus = 1819;
    private const ushort SilkenSymmetry = 2693, SilkenFlow = 2694, FlourishingSymmetry = 3017, FlourishingFlow = 3018;
    private const ushort ImprovisationStatus = 1827, RisingRhythm = 2696;
    private const float FirstRhythmSeconds = 3.6f, RhythmSeconds = 3f, RhythmLasts = 30f;
    // Over 9,338 weaponskills and spells of party members under a dancer's Esprit, all jobs together.
    private const float PartyEspritChance = 0.175f, MemberGcd = 2.5f;
    private const int PartyEsprit = 10, EspritLevel = 76;
    private const int StepOffset = 15998;

    private readonly System.Random rng = new();
    private float rhythmIn;
    private readonly LastingBond partner = new(JobActions.ClosedPosition, JobActions.DancePartner);
    private readonly Dictionary<SimCharacter, float> nextGcd = [];

    public void OnScenarioStart()
    {
        rhythmIn = 0f;
        nextGcd.Clear();
        if (PlayerJob.Current != JobId.Dancer) partner.End();
        else if (Plugin.Game?.Player is { } player) partner.Restore(player);
    }

    // Mid-dance: as many steps danced, the rest rolled anew.
    public void OnRotationStart()
    {
        if (PlayerJob.Current != JobId.Dancer || Plugin.Game?.Player is not { } player) return;
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge == null) return;
        var danced = edit.Gauge->Dancer.StepIndex;
        ClearDance(edit.Gauge);
        if ((player.HasStatus(TechnicalStepStatus) ? 4 : player.HasStatus(StandardStepStatus) ? 2 : 0) is not (> 0 and var steps)) return;
        SeedDance(edit.Gauge, steps);
        edit.Gauge->Dancer.StepIndex = (byte)System.Math.Min((int)danced, steps);
    }

    public void OnAction(ActionType actionType, uint actionId, ulong targetId)
    {
        if (actionType != ActionType.Action || PlayerJob.Current != JobId.Dancer || Plugin.Game?.Player is not { } player) return;
        switch (actionId)
        {
            case ReverseCascade or RisingWindmill: SpendProc(player, SilkenSymmetry, FlourishingSymmetry); break;
            case Fountainfall or Bloodshower: SpendProc(player, SilkenFlow, FlourishingFlow); break;
            case Improvisation: rhythmIn = FirstRhythmSeconds; break;
            case ClosedPositionAction: partner.Name(targetId); break;
            case Ending: partner.End(); break;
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
        TickPartyEsprit(player, deltaSeconds);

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
        player.AddStatus(RisingRhythm, RhythmLasts, 1).ShownAsFrom(player);
    }

    // Each weaponskill or spell of a member under this dancer's Esprit may earn some. The bots press nothing,
    // so everyone is taken to press one a GCD while there is an enemy to hit.
    private void TickPartyEsprit(SimPlayer player, float deltaSeconds)
    {
        if (Natives.PlayerActionState.Level < EspritLevel || Plugin.Game?.World is not { Party.InCombat: true } world) return;
        if (!world.Children.OfType<SimEnemy>().Any(e => ActionTargets.Hittable(e) && !Immunity.Holds(e))) return;
        var earned = 0;
        foreach (var member in world.Party.ActiveMembers())
        {
            if (ReferenceEquals(member, player) || !member.IsAlive()) continue;
            var left = nextGcd.GetValueOrDefault(member, rng.NextSingle() * MemberGcd) - deltaSeconds;
            if (left <= 0f)
            {
                left += MemberGcd;
                if ((HoldsMine(member, JobActions.StandardEsprit) || HoldsMine(member, JobActions.TechnicalEsprit)) && rng.NextSingle() < PartyEspritChance) earned += PartyEsprit;
            }
            nextGcd[member] = left;
        }
        if (earned == 0) return;
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge != null) edit.Gauge->Dancer.Esprit = (byte)System.Math.Min(edit.Gauge->Dancer.Esprit + earned, 100);

        bool HoldsMine(SimCharacter member, ushort status) => member.FindStatus(status) is { } esprit && esprit.ShownSource == player.GameObjectId;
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
