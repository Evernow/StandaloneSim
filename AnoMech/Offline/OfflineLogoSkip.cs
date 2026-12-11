using AnoMech.Core;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace AnoMech.Offline;

// The logo screen holds the title screen back until its animation ends. This does what it does then:
// tells the lobby it has finished, and hides.
internal static unsafe class OfflineLogoSkip
{
    private const byte LogoUiStage = 1;

    public static void Tick()
    {
        var lobby = AgentLobby.Instance();
        if (lobby == null || lobby->LobbyUIStage != LogoUiStage) return;
        var manager = RaptureAtkUnitManager.Instance();
        if (manager == null) return;
        var logo = manager->GetAddonByName("Logo");
        if (logo == null || !logo->IsVisible || !logo->IsReady) return;

        var finished = new AtkValue { Type = AtkValueType.Int, Int = 0 };
        logo->FireCallback(1, &finished);
        logo->Hide(false, false, 1);
        DiagnosticLog.Info("[Offline] Skipped the logo screen.");
    }
}
