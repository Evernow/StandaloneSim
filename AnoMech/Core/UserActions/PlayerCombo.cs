using System.Collections.Generic;
using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Core.UserActions;

// How using an action participates in the player's linear combo right now.
internal enum ComboRole { None, Starter, Continuation }

// Queries the player's live linear-combo state (ActionManager.Combo) against the Action
// sheet's ActionCombo chain. Shared by the combo and resource-gen handlers (resource
// gen is combo-gated). Reads the PRE-advance state, so callers that also advance the
// combo (ActionEffectHandler) must query before firing. Combo routes (Gnashing Fang etc.) use
// a separate system and aren't covered.
//
// An action that upgrades with level or a proc (Hakaze->Gyofu, True Thrust->Raiden Thrust) is pressed
// as its form, but the sheet records combos against the base id: ComboForms maps each form back. The
// client's GetAdjustedActionId can't answer this, as a combo plugin's hook replaces what it returns.
internal static class PlayerCombo
{
    // Actions that are the prerequisite of some action's combo — i.e. combo starters
    // and middles. Built once from the sheet (base ids; upgrades resolved at compare time).
    private static HashSet<uint>? starters;
    private static HashSet<uint> Starters => starters ??= BuildStarters();

    private static HashSet<uint> BuildStarters()
    {
        return [.. Natives.Data.ComboPrerequisites()];
    }

    // Actions the sheet doesn't chain but the game combos as another: RDM's enchanted melee, whose swap
    // is gone by the time the press resolves, having spent the mana it read; Verholy, which leads
    // into Scorch as Verflare does though the sheet names only Verflare; and the level and proc forms.
    private static readonly Dictionary<uint, uint> ComboForms = new()
    {
        [7527] = 7504, [45960] = 7504, // Enchanted Riposte
        [7528] = 7512, [45961] = 7512, // Enchanted Zwerchhau
        [7529] = 7516, [45962] = 7516, // Enchanted Redoublement
        [7526] = 7525,                 // Verholy
        [7411] = 2866, [7412] = 2868,  // Heated Split Shot, Heated Slug Shot
        [16479] = 75, [36954] = 78, [25771] = 84,   // Raiden Thrust, Lance Barrage, Heavens' Thrust
        [36955] = 87, [25772] = 88, [25770] = 86,   // Spiral Blow, Chaotic Spring, Draconian Fury
        [36963] = 7477, [25780] = 7483,             // Gyofu, Fuko
        [34607] = 34606, [34615] = 34614,           // Reaving Fangs, Reaving Maw
    };

    // A second step a continuation follows, which the sheet's single ActionCombo can't name.
    private static readonly Dictionary<uint, uint> AlsoFollows = new()
    {
        [36952] = 3556,   // Drakesbane after Wheeling Thrust
        // Viper's third step follows either second step; its venom picks which one the button becomes.
        [34610] = 34609, [34611] = 34609,   // Flanksting Strike, Flanksbane Fang after Swiftskin's Sting
        [34612] = 34608, [34613] = 34608,   // Hindsting Strike, Hindsbane Fang after Hunter's Sting
        [34618] = 34617, [34619] = 34617,   // Jagged Maw, Bloodied Maw after Swiftskin's Bite
    };

    // The forms retail's own marker names by the base id; every other action's marker is itself.
    private static readonly HashSet<uint> MarkedAsBase = [7411, 7412, 7413, 7527, 45960, 7528, 45961];

    // The id the combo marker of `actionId`'s ActionEffect carries, or null for none: the server marks every
    // action that lands, abilities included, unless the sheet says it keeps the combo or it is a combo step
    // pressed out of order. One that isn't a step so ends the combo.
    public static uint? MarkerOf(uint actionId, ComboRole role)
        => role != ComboRole.None || actionId != RepellingShot && Natives.Data.Action(actionId) is { PreservesCombo: false, ActionCombo: 0, ActionCategory: 2 or 3 or 4 } ? Marker(actionId) : null;

    // Never marked, though its row is like the others'.
    private const uint RepellingShot = 112;

    private static uint Marker(uint actionId) => !MarkedAsBase.Contains(actionId) ? actionId : actionId == HeatedCleanShot ? CleanShot : ComboId(actionId);

    private const uint HeatedCleanShot = 7413, CleanShot = 2873;

    private static uint ComboId(uint actionId) => ComboForms.GetValueOrDefault(actionId, actionId);

    // The action `actionId` combos from (0 = it isn't a continuation).
    private static uint PrerequisiteOf(uint actionId) => Natives.Data.Action(actionId)?.ActionCombo ?? 0;

    // Classifies how using `actionId` now participates in a linear combo: Continuation
    // (correctly follows the active combo, so it gets its bonus), Starter (begins one),
    // or None (not a combo action, or a continuation used out of order → doesn't advance).
    public static ComboRole RoleOf(uint actionId)
    {
        var player = Natives.PlayerActionState;
        actionId = ComboId(actionId);
        // A route (Gnashing Fang, the Confiteor blades, Viper's coils) runs beside the linear combo,
        // which it keeps: its steps are on the gauge, and no marker of theirs may overwrite the combo.
        if (Natives.Data.Action(actionId) is { PreservesCombo: true }) return ComboRole.None;
        var prereq = PrerequisiteOf(actionId);
        if (prereq != 0)
            return WaivesPrerequisites() || player.ComboTimer > 0f && (Same(player.ComboAction, prereq) || AlsoFollows.TryGetValue(actionId, out var also) && Same(player.ComboAction, also))
                ? ComboRole.Continuation : ComboRole.None;

        return Starters.Contains(actionId) ? ComboRole.Starter : ComboRole.None;
    }

    // True while using `actionId` correctly continues the active combo (gets its bonus).
    public static bool IsActiveContinuation(uint actionId) => RoleOf(actionId) == ComboRole.Continuation;

    // Meikyo Shisui: every step counts as a combo hit without its prerequisite, so the client's combo
    // moves to it as after the step before.
    private const ushort MeikyoShisui = 1233;

    private static bool WaivesPrerequisites() => Plugin.Game?.Player?.HasStatus(MeikyoShisui) ?? false;

    // Whether two action ids denote the same combo step once forms are mapped back.
    private static bool Same(uint a, uint b) => ComboId(a) == ComboId(b);
}
