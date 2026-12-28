using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Core.UserActions.Jobs;

// Viper's oGCD follow-ups and their windows — the non-scalar part of the gauge a ResourceGauge can't
// hold — written as retail writes them. SerpentComboState holds a follow-up kind above its low two
// bits and the presses left in them: CS's SerpentCombo for Serpent's Tail, and kinds past its names
// for the Twinfang/Twinblood follow-ups. DreadCombo opens Vicewinder's coils and Vicepit's dens, whatever
// those hit (the second one closes the window, as do 30 s and any dual-wield weaponskill) and, past CS's
// names, steps through Reawaken's Generations. The
// gauges, the melee GCD combo and the other statuses stay in the JobActions data table.
internal sealed unsafe class ViperStateHandler : IUserActionHandler
{
    private const int CoilTwins = 7, DenTwins = 8, UncoiledTwins = 9;
    private const int TwinPresses = 2, TailPresses = 1;
    private const int ReawakenedStep = 7, WeaponskillCategory = 3;
    private const ushort Reawakened = 3670;
    // Trait levels: Viper's Bite, Viper's Thresh, Uncoiled Fangs, Serpent's Legacy.
    private const int BiteLevel = 75, ThreshLevel = 80, UncoiledLevel = 92, LegacyLevel = 100;
    // The Generations and Ouroboros are usable only while the gauge's Reawakened timer runs; the client
    // counts it down itself once set.
    private const ushort ReawakenedMs = 30000;

    private const ushort HuntersVenom = 3657, SwiftskinsVenom = 3658, FellhuntersVenom = 3659, FellskinsVenom = 3660;
    private const ushort PoisedForTwinfang = 3665, PoisedForTwinblood = 3666;
    private const float VenomSeconds = 30f, PoisedSeconds = 60f;

    private const float WindowSeconds = 30f;
    private float windowLeft;

    public void OnScenarioStart() => windowLeft = 0f;

    // The gauge doesn't say how long the coils have been open.
    public void OnRotationStart()
    {
        if (PlayerJob.Current == JobId.Viper && (int)JobGaugeEdit.Snapshot().Viper.DreadCombo is > 0 and < ReawakenedStep) windowLeft = WindowSeconds;
    }

    public void OnAction(ActionType actionType, uint actionId)
    {
        if (actionType != ActionType.Action) return;
        if (PlayerJob.Current != JobId.Viper || Plugin.Game?.Player is not { } player) return;
        using var edit = JobGaugeEdit.Begin();
        var jgm = edit.Gauge;
        if (jgm == null) return;
        var g = &jgm->Viper;

        // One follow-up slot: each weaponskill replaces what an unused Serpent's Tail / Twinfang /
        // Twinblood still offered, with its own or none (RSR: Writhing Snap "overwrites" them).
        if (Natives.Data.Action(actionId)?.ActionCategory == WeaponskillCategory) g->SerpentComboState = 0;
        if (actionId is >= 34606 and <= 34619) CloseWindow(g);   // the dual-wield combos

        switch (actionId)
        {
            // Melee finishers arm Serpent's Tail:
            case 34610 or 34611 or 34612 or 34613: SetFollowUps(g, (int)SerpentCombo.DeathRattle, TailPresses); break;
            case 34618 or 34619: SetFollowUps(g, (int)SerpentCombo.LastLash, TailPresses); break;
            // Reawaken steps through the Generations, each arming its Legacy:
            case 34626: g->DreadCombo = (DreadCombo)ReawakenedStep; g->ReawakenedTimer = ReawakenedMs; break;   // Reawaken
            case 34631: g->ReawakenedTimer = 0; break;   // Ouroboros
            case 34627: Generation(g, player, SerpentCombo.FirstLegacy, 8); break;
            case 34628: Generation(g, player, SerpentCombo.SecondLegacy, 9); break;
            case 34629: Generation(g, player, SerpentCombo.ThirdLegacy, 10); break;
            case 34630: Generation(g, player, SerpentCombo.FourthLegacy, 0); break;
            case 34634 or 34635 or 34640 or 34641 or 34642 or 34643: SpendPress(g); break;   // Serpent's Tail follow-ups

            // Vicewinder / Vicepit open both coils / dens once each; each leaves two follow-ups:
            case 34620: Open(g, DreadCombo.Dreadwinder); break;    // Vicewinder
            case 34623: Open(g, DreadCombo.PitOfDread); break;     // Vicepit
            case 34621: Window(g, DreadCombo.HuntersCoil, DreadCombo.SwiftskinsCoil, CoilTwins, BiteLevel); break;   // Hunter's Coil
            case 34622: Window(g, DreadCombo.SwiftskinsCoil, DreadCombo.HuntersCoil, CoilTwins, BiteLevel); break;   // Swiftskin's Coil
            case 34624: Window(g, DreadCombo.HuntersDen, DreadCombo.SwiftskinsDen, DenTwins, ThreshLevel); break;      // Hunter's Den
            case 34625: Window(g, DreadCombo.SwiftskinsDen, DreadCombo.HuntersDen, DenTwins, ThreshLevel); break;      // Swiftskin's Den
            case 34633: FollowUpsFrom(g, UncoiledLevel, UncoiledTwins, TwinPresses); break;   // Uncoiled Fury

            case 34636: Twin(g, player, HuntersVenom, SwiftskinsVenom, VenomSeconds); break;          // Twinfang Bite
            case 34637: Twin(g, player, SwiftskinsVenom, HuntersVenom, VenomSeconds); break;          // Twinblood Bite
            case 34638: Twin(g, player, FellhuntersVenom, FellskinsVenom, VenomSeconds); break;       // Twinfang Thresh
            case 34639: Twin(g, player, FellskinsVenom, FellhuntersVenom, VenomSeconds); break;       // Twinblood Thresh
            case 34644: Twin(g, player, PoisedForTwinfang, PoisedForTwinblood, PoisedSeconds); break; // Uncoiled Twinfang
            case 34645: Twin(g, player, PoisedForTwinblood, PoisedForTwinfang, PoisedSeconds); break; // Uncoiled Twinblood
        }
    }

    // The coils' and dens' window ran out, or Reawakened.
    public void OnTick(float deltaSeconds)
    {
        if (PlayerJob.Current != JobId.Viper || Plugin.Game?.Player is not { } player) return;
        if (windowLeft > 0f && (windowLeft -= deltaSeconds) <= 0f)
        {
            using var closing = JobGaugeEdit.Begin();
            if (closing.Gauge != null) CloseWindow(&closing.Gauge->Viper);
        }
        if (player.HasStatus(Reawakened)) return;
        var peek = JobGaugeEdit.Peek();
        if (peek == null || peek->Viper.ReawakenedTimer == 0 && peek->Viper.AnguineTribute == 0 && (int)peek->Viper.DreadCombo < ReawakenedStep) return;
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge != null) EndReawakened(&edit.Gauge->Viper, player);
    }

    private static int Level => Natives.PlayerActionState.Level;

    // Where Reawaken stands: 7 to 10, the next Generation's.
    internal static int Step => (int)JobGaugeEdit.Snapshot().Viper.DreadCombo;

    private static void EndReawakened(ViperGauge* g, SimPlayer player)
    {
        g->ReawakenedTimer = 0;
        g->AnguineTribute = 0;
        if ((int)g->DreadCombo >= ReawakenedStep) g->DreadCombo = 0;
        player.RemoveStatus(Reawakened);
    }

    // Only a hit that does damage arms one.
    private static void SetFollowUps(ViperGauge* g, int kind, int presses)
        => g->SerpentComboState = Hit.Bit ? (byte)((kind << 2) | presses) : (byte)0;

    // Follow-ups a trait unlocks; before it the press leaves none.
    private static void FollowUpsFrom(ViperGauge* g, int level, int kind, int presses)
    {
        if (Level >= level) SetFollowUps(g, kind, presses);
        else g->SerpentComboState = 0;
    }

    private static void SpendPress(ViperGauge* g)
    {
        var left = (g->SerpentComboState & 3) - 1;
        g->SerpentComboState = left > 0 ? (byte)((g->SerpentComboState & ~3) | left) : (byte)0;
    }

    // Each names the next one, in whatever order they come; the one that spends the last tribute ends Reawakened.
    private static void Generation(ViperGauge* g, SimPlayer player, SerpentCombo legacy, int next)
    {
        FollowUpsFrom(g, LegacyLevel, (int)legacy, TailPresses);
        g->DreadCombo = (DreadCombo)next;
        if (g->AnguineTribute == 0) EndReawakened(g, player);
    }

    private void Open(ViperGauge* g, DreadCombo window)
    {
        g->DreadCombo = window;
        g->SerpentComboState = 0;
        windowLeft = WindowSeconds;
    }

    private static void CloseWindow(ViperGauge* g)
    {
        if ((int)g->DreadCombo < ReawakenedStep) g->DreadCombo = 0;
    }

    private void Window(ViperGauge* g, DreadCombo branch, DreadCombo other, int twins, int twinsLevel)
    {
        g->DreadCombo = g->DreadCombo == other ? 0 : branch;
        windowLeft = WindowSeconds;
        FollowUpsFrom(g, twinsLevel, twins, TwinPresses);
    }

    // The first follow-up spends its own buff for the partner's; anything else just ends both.
    private static void Twin(ViperGauge* g, SimPlayer player, ushort own, ushort partner, float partnerSeconds)
    {
        var handsOver = Hit.Bit && (g->SerpentComboState & 3) == TwinPresses && player.HasStatus(own);
        player.RemoveStatus(own);
        player.RemoveStatus(partner);
        if (handsOver) player.AddStatus(partner, partnerSeconds).ShownAsFrom(player);
        SpendPress(g);
    }
}
