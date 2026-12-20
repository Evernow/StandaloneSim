using System;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Hooking;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Component.GUI;
using InteropGenerator.Runtime;

namespace AnoMech.Core.Native.Implementations;

// A KO'd player in a duty that allows it (Another Sil'dihn Subterrane) gets the client's own
// "Return to starting point" prompt, answered by UIState's Revive. Its OK starts a zone
// transition only the server can finish, which the guard has to stop the game for. While the
// firewall is up nothing opens with Revive (or its agent) as the answer's handler.
public sealed unsafe partial class ZoneControl
{
    private Hook<RaptureAtkModule.Delegates.OpenAddon>? openAddonHook;
    private Hook<RaptureAtkModule.Delegates.OpenAddonByAgent>? openAddonByAgentHook;
    private int revivePromptsBlocked;

    private void InitRevivePromptBlock()
    {
        try
        {
            openAddonHook = Plugin.GameInterop.HookFromAddress<RaptureAtkModule.Delegates.OpenAddon>(
                (nint)RaptureAtkModule.MemberFunctionPointers.OpenAddon, OpenAddonDetour);
            openAddonHook.Enable();
            openAddonByAgentHook = Plugin.GameInterop.HookFromAddress<RaptureAtkModule.Delegates.OpenAddonByAgent>(
                (nint)RaptureAtkModule.MemberFunctionPointers.OpenAddonByAgent, OpenAddonByAgentDetour);
            openAddonByAgentHook.Enable();
        }
        catch (Exception e)
        {
            DiagnosticLog.Warn($"[RevivePrompt] The prompt block would not hook: {e.Message}");
        }
        Plugin.AddonLifecycle.RegisterListener(AddonEvent.PostSetup, OnAnyAddonSetupWhileDown);
    }

    private void DisposeRevivePromptBlock()
    {
        Plugin.AddonLifecycle.UnregisterListener(AddonEvent.PostSetup, OnAnyAddonSetupWhileDown);
        openAddonHook?.Dispose();
        openAddonByAgentHook?.Dispose();
    }

    private static bool IsReviveHandler(void* handler)
    {
        if (handler == null) return false;
        var uiState = UIState.Instance();
        if (uiState != null && handler == &uiState->Revive) return true;
        var agents = AgentModule.Instance();
        return agents != null && handler == agents->GetAgentByInternalId(AgentId.Revive);
    }

    private static bool LocalPlayerDown => Plugin.ObjectTable.LocalPlayer is { IsDead: true };

    private string ReviveState()
    {
        var uiState = UIState.Instance();
        var agents = AgentModule.Instance();
        var agent = agents != null ? (AgentRevive*)agents->GetAgentByInternalId(AgentId.Revive) : null;
        return $"revive {(uiState != null ? uiState->Revive.State.ToString() : "?")}, agent {(agent != null ? agent->State.ToString() : "?")}";
    }

    private ushort OpenAddonDetour(RaptureAtkModule* module, uint addonNameId, uint valueCount, AtkValue* values,
        AtkModuleInterface.AtkEventInterface* eventInterface, ulong eventKind, ushort parentAddonId, int depthLayer)
    {
        try
        {
            if (guardArmed && IsReviveHandler(eventInterface))
            {
                NoteBlocked($"OpenAddon name id {addonNameId}, kind {eventKind}, {valueCount} values, first \"{FirstText(values, valueCount)}\"");
                return 0;
            }
            if (guardArmed && LocalPlayerDown)
                DiagnosticLog.Info($"[RevivePrompt] OpenAddon while KO'd: name id {addonNameId}, kind {eventKind}, handler 0x{(nint)eventInterface:X}, first \"{FirstText(values, valueCount)}\", {ReviveState()}.");
        }
        catch (Exception e)
        {
            DiagnosticLog.Warn($"[RevivePrompt] OpenAddon check failed: {e.Message}");
        }
        return openAddonHook!.Original(module, addonNameId, valueCount, values, eventInterface, eventKind, parentAddonId, depthLayer);
    }

    private ushort OpenAddonByAgentDetour(RaptureAtkModule* module, CStringPointer addonName, AtkUnitBase* addon, int valueCount,
        AtkValue* values, AgentInterface* agent, ulong eventKind, ushort parentAddonId)
    {
        try
        {
            if (guardArmed && IsReviveHandler(agent))
            {
                NoteBlocked($"OpenAddonByAgent {addonName}, kind {eventKind}, {valueCount} values, first \"{FirstText(values, (uint)Math.Max(0, valueCount))}\"");
                return 0;
            }
            if (guardArmed && LocalPlayerDown)
                DiagnosticLog.Info($"[RevivePrompt] OpenAddonByAgent while KO'd: {addonName}, kind {eventKind}, agent 0x{(nint)agent:X}, {ReviveState()}.");
        }
        catch (Exception e)
        {
            DiagnosticLog.Warn($"[RevivePrompt] OpenAddonByAgent check failed: {e.Message}");
        }
        return openAddonByAgentHook!.Original(module, addonName, addon, valueCount, values, agent, eventKind, parentAddonId);
    }

    // The client may ask again every frame it finds the prompt closed.
    private void NoteBlocked(string what)
    {
        revivePromptsBlocked++;
        if (revivePromptsBlocked == 1 || revivePromptsBlocked % 300 == 0)
            DiagnosticLog.Info($"[RevivePrompt] Kept the return prompt closed ({revivePromptsBlocked} so far): {what}; {ReviveState()}.");
    }

    // What reaches the screen while KO'd in a stay, for a prompt that comes another way.
    private void OnAnyAddonSetupWhileDown(AddonEvent type, AddonArgs args)
    {
        if (!guardArmed || !LocalPlayerDown) return;
        try
        {
            var unit = (AtkUnitBase*)args.Addon.Address;
            var text = unit != null ? FirstText(unit->AtkValues, unit->AtkValuesCount) : "";
            DiagnosticLog.Info($"[RevivePrompt] Addon set up while KO'd: {args.AddonName}, first \"{text}\", {ReviveState()}.");
        }
        catch (Exception e)
        {
            DiagnosticLog.Warn($"[RevivePrompt] Addon setup log failed: {e.Message}");
        }
    }

    private static string FirstText(AtkValue* values, uint count)
    {
        if (values == null) return "";
        for (var i = 0; i < Math.Min(count, 4u); i++)
            if (values[i].Type is AtkValueType.String or AtkValueType.ManagedString or AtkValueType.ConstString)
            {
                var text = values[i].String.ToString();
                return text.Length > 80 ? text[..80] : text;
            }
        return "";
    }
}
