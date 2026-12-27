using System;
using System.Numerics;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Core.UserActions.Jobs;

// Samurai's Sen (Setsu/Getsu/Ka bitfield), the Kaeshi byte, Hagakure, Meditate and Meikyo Shisui's
// stacks: the state a plain ResourceGauge or a table row can't hold. Sen count drives the Iaijutsu
// button (1→Higanbana, 2→Tenka Goken, 3→Midare Setsugekka) via GetAdjustedActionId. Since 7.0
// Tsubame-gaeshi reads the Ready statuses (the Kaeshi actions' cost), so the Kaeshi byte holds only
// Namikiri, which an Iaijutsu leaves standing and Tsubame-gaeshi doesn't.
//
// Runs after JobActionHandler, so Meikyo is still up for the press's Sen; its stack is spent here last.
internal sealed unsafe class SamuraiStateHandler : IUserActionHandler
{
    private const ushort MeikyoShisui = 1233, Meditate = 1231;
    private const uint MeditateAction = 7497, KaeshiNamikiri = 25782;
    private const int KenkiPerSen = 10, MeditateKenki = 10, MaxKenki = 100, MaxMeditation = 3;
    private const float MeditateTickSeconds = 3f;
    // Meditate's 15 s give 5 ticks (50 Kenki): 4 while it runs, the last as it runs out.
    private const int MeditateRunningTicks = 4;
    private const int MeditationLevel = 80;

    private SimStatus? meditating;
    private float meditateElapsed;
    private int meditateTicks;
    private Vector3 meditatePosition;
    private float meditateRotation;

    public void OnScenarioStart() => meditating = null;

    public void OnAction(ActionType actionType, uint actionId)
    {
        if (actionType != ActionType.Action) return;
        if (PlayerJob.Current != JobId.Samurai || Plugin.Game?.Player is not { } player) return;
        if (actionId == MeditateAction) StartMeditate(player);
        else StopMeditate(player);

        using var edit = JobGaugeEdit.Begin();
        var jgm = edit.Gauge;
        if (jgm == null) return;
        var g = &jgm->Samurai;
        var combo = Hit.Bit && (PlayerCombo.IsActiveContinuation(actionId) || player.HasStatus(MeikyoShisui));

        switch (actionId)
        {
            // Sen generators: a combo bonus, which Meikyo grants without the prerequisite.
            case 7480 when combo: g->SenFlags |= SenFlags.Setsu; break;   // Yukikaze
            case 7481 when combo: g->SenFlags |= SenFlags.Getsu; break;   // Gekko
            case 7482 when combo: g->SenFlags |= SenFlags.Ka;    break;   // Kasha
            case 7484 when combo: g->SenFlags |= SenFlags.Getsu; break;   // Mangetsu
            case 7485 when combo: g->SenFlags |= SenFlags.Ka;    break;   // Oka
            // Iaijutsu spend every Sen:
            case 7489 or 7488 or 7487 or 36965 or 36966: g->SenFlags = SenFlags.None; break;
            case 25781 when Hit.Landed: g->Kaeshi = KaeshiAction.Namikiri; break;   // Ogi Namikiri
            case 7495:   // Hagakure
                g->Kenki = (byte)Math.Min(MaxKenki, g->Kenki + KenkiPerSen * SenCount(g->SenFlags));
                g->SenFlags = SenFlags.None;
                break;
        }

        if (g->Kaeshi == KaeshiAction.Namikiri && EndsNamikiri(actionId)) g->Kaeshi = default;
        if (SpendsMeikyo(actionId)) player.RemoveStatus(MeikyoShisui, stacks: 1);
    }

    // So does starting to cast.
    public void OnCastStart(ActionType actionType, uint actionId)
    {
        if (PlayerJob.Current == JobId.Samurai && Plugin.Game?.Player is { } player) StopMeditate(player);
    }

    public void OnTick(float deltaSeconds)
    {
        if (meditating is not { } status) return;
        if (!status.IsActive || PlayerJob.Current != JobId.Samurai || Moved())
        {
            if (status.IsActive) Plugin.Game?.Player?.RemoveStatus(Meditate);
            meditating = null;
            return;
        }
        if (status.Landed) meditateElapsed += deltaSeconds;
        while (meditateTicks < MeditateRunningTicks && meditateElapsed >= MeditateTickSeconds * (meditateTicks + 1))
        {
            meditateTicks++;
            MeditateTick();
        }
    }

    private void StartMeditate(SimPlayer player)
    {
        meditating = player.FindStatus(Meditate);
        if (meditating == null) return;
        meditateElapsed = 0f;
        meditateTicks = 0;
        var self = Natives.PlayerActionState.Self;
        meditatePosition = self.Position;
        meditateRotation = self.Rotation;
        var status = meditating;
        status.RanOut = () =>
        {
            if (ReferenceEquals(meditating, status) && PlayerJob.Current == JobId.Samurai) MeditateTick();
            if (ReferenceEquals(meditating, status)) meditating = null;
        };
    }

    // Any other action ends it.
    private void StopMeditate(SimPlayer player)
    {
        if (meditating == null) return;
        meditating = null;
        player.RemoveStatus(Meditate);
    }

    // Moving, or facing another way, ends it.
    private bool Moved()
    {
        if (Natives.PlayerInput.MovementInputActive) return true;
        var self = Natives.PlayerActionState.Self;
        return self.Exists && (Vector3.DistanceSquared(self.Position, meditatePosition) > 0.0001f || MathF.Abs(self.Rotation - meditateRotation) > 0.001f);
    }

    // Kenki only in combat; Meditation also only in combat, from Lv80 (Meditate's tooltip).
    private static void MeditateTick()
    {
        if (!(Plugin.Game?.World.Party.InCombat ?? false)) return;
        using var edit = JobGaugeEdit.Begin();
        var jgm = edit.Gauge;
        if (jgm == null) return;
        var g = &jgm->Samurai;
        g->Kenki = (byte)Math.Min(MaxKenki, g->Kenki + MeditateKenki);
        if (Natives.PlayerActionState.Level >= MeditationLevel) g->MeditationStacks = (byte)Math.Min(MaxMeditation, g->MeditationStacks + 1);
    }

    private static int SenCount(SenFlags sen)
        => ((sen & SenFlags.Setsu) != 0 ? 1 : 0) + ((sen & SenFlags.Getsu) != 0 ? 1 : 0) + ((sen & SenFlags.Ka) != 0 ? 1 : 0);

    // Itself, Tsubame-gaeshi or a combo weaponskill: Enpi and Iaijutsu leave it.
    private static bool EndsNamikiri(uint actionId) => actionId is KaeshiNamikiri or 16485 or 16486 or 36967 or 36968 || SpendsMeikyo(actionId);

    // From 74 (Enhanced Iaijutsu) these cast in 1.3 s whatever the player's speed.
    private const int SwiftCastLevel = 74, SwiftCastMs = 1300;

    public int? AdjustCastTime(ActionType actionType, uint actionId)
        => actionType == ActionType.Action && PlayerJob.Current == JobId.Samurai && Natives.PlayerActionState.Level >= SwiftCastLevel
           && actionId is 7487 or 7488 or 7489 or 36965 or 36966 or 25781 or 7867 ? SwiftCastMs : null;

    // The melee combo weaponskills: not Enpi, Iaijutsu, Tsubame-gaeshi or Ogi/Kaeshi: Namikiri.
    private static bool SpendsMeikyo(uint actionId)
        => actionId is 7477 or 36963 or 7478 or 7479 or 7480 or 7481 or 7482 or 7483 or 25780 or 7484 or 7485;
}
