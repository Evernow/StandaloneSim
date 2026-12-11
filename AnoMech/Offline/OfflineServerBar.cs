using System;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using FFXIVClientStructs.FFXIV.Client.UI;

namespace AnoMech.Offline;

// The server info bar names the world the offline character stands on, which is no real login's.
internal sealed unsafe class OfflineServerBar : IDisposable
{
    private const string Label = "Local server";

    // The game's own icon position, and where this last put it: a value that is no longer what was
    // put there is one the game has set again.
    private float nativeIconX;
    private float placedIconX = float.NaN;
    private int nativeDrawn;

    // The game writes its own name back every few seconds and lays the nodes out before drawing, so
    // a fix made only just before the draw shows the game's own for a frame.
    public OfflineServerBar()
    {
        foreach (var type in new[] { AddonEvent.PostUpdate, AddonEvent.PostRequestedUpdate, AddonEvent.PreDraw })
            Plugin.AddonLifecycle.RegisterListener(type, "_DTR", Draw);
    }

    public void Dispose() => Plugin.AddonLifecycle.UnregisterListener(Draw);

    private void Draw(AddonEvent type, AddonArgs args)
    {
        if (!OfflineProcessState.InWorld) return;
        var bar = (AddonDtr*)args.Addon.Address;
        var text = bar->WorldText;
        var icon = bar->WorldVisitImage;
        if (text == null || icon == null) return;

        ushort drawn, height;
        if (text->NodeText.ToString() != Label)
        {
            text->GetTextDrawSize(&drawn, &height);
            nativeDrawn = drawn;
            text->SetText(Label);
        }
        text->GetTextDrawSize(&drawn, &height);

        // The name is right-aligned in a node already wide enough for the label, and the game sets the
        // node's position from its width, so only the home-world icon left of the name moves.
        var iconNode = &icon->AtkResNode;
        if (iconNode->X != placedIconX) nativeIconX = iconNode->X;
        placedIconX = nativeIconX - Math.Max(0, drawn - nativeDrawn);
        iconNode->SetXFloat(placedIconX);
    }
}
