using System;
using System.Linq;
using System.Reflection;
using AnoMech.Core;
using AnoMech.Offline;
using Dalamud.Plugin.Services;

namespace AnoMech.Core.Native.Implementations;

// The zone Dalamud tells every plugin the player is in. It follows the server's zone-ins only, so the
// sim's own loads would leave it on the inn, and plugins that go by the fight's zone (Splatoon's
// presets) would do nothing. Only the app's follows the sim: in the normal game it stays the server's.
internal static class PluginTerritory
{
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    private static uint? server;

    // Where the server has the player, whatever plugins are told.
    public static uint Server => server ?? Plugin.ClientState.TerritoryType;

    // True while plugins hear of a zone the sim loaded.
    public static bool Following { get; private set; }

    public static void Follow(uint territory, bool backToInn)
    {
        if (!OfflineApp.Active) return;
        server ??= Plugin.ClientState.TerritoryType;
        Following = true;
        try
        {
            if (Tell(Plugin.ClientState, territory)) DiagnosticLog.Info($"[PluginTerritory] Plugins are told territory {territory}.");
            else DiagnosticLog.Warn($"[PluginTerritory] Dalamud's zone can't be set; plugins still see {Plugin.ClientState.TerritoryType}, not {territory}.");
        }
        catch (Exception e)
        {
            DiagnosticLog.Warn($"[PluginTerritory] Telling plugins of territory {territory} threw: {e}");
        }
        finally
        {
            Following = false;
            if (backToInn) server = null;
        }
    }

    // What a plugin is handed only passes on what the service it holds says. Setting that one raises
    // TerritoryChanged in every plugin, as a zone-in does.
    internal static bool Tell(IClientState handed, uint territory)
    {
        var service = handed.GetType().GetFields(Any).Select(field => field.GetValue(handed)).OfType<IClientState>().FirstOrDefault() ?? handed;
        if (service.GetType().GetProperty(nameof(IClientState.TerritoryType), Any)?.GetSetMethod(nonPublic: true) is not { } set) return false;
        set.Invoke(service, [territory]);
        return handed.TerritoryType == territory;
    }
}
