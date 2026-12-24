using System;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using FFXIVClientStructs.FFXIV.Client.UI;

namespace AnoMech.Offline;

// The server info bar names the world the offline character stands on, which is no real login's.
internal sealed unsafe class OfflineServerBar : IDisposable
{
    private const string Label = "Local server";

    private readonly ServerBarName name = new();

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
        var container = bar->WorldInfoContainer;
        var text = bar->WorldText;
        var icon = bar->WorldVisitImage;
        if (container == null || text == null || icon == null) return;

        ushort drawn, height;
        name.Read(container->X, text->X, icon->X);
        if (text->NodeText.ToString() != Label)
        {
            text->GetTextDrawSize(&drawn, &height);
            name.Measure(text->Width, drawn);
            text->SetText(Label);
        }
        text->GetTextDrawSize(&drawn, &height);

        var (containerX, textX) = name.Place(text->Width, drawn);
        if (container->X != containerX) container->SetXFloat(containerX);
        if (text->X != textX) text->SetXFloat(textX);
    }
}

// The world's part of the bar: a container with the home-world icon at its left and the name
// right-aligned in it, placed by the game for its own name. Dalamud's entries end where the
// container starts, so a longer name moves the container, not just what is in it.
internal sealed class ServerBarName
{
    // Where the game put a node, and where this did: any other position is one the game has set again.
    private struct Node
    {
        private float? placed;
        public float Game { get; private set; }

        public void Read(float x)
        {
            if (x != placed) Game = x;
        }

        public float Place(float x)
        {
            placed = x;
            return x;
        }
    }

    private Node container, text;
    private float icon;
    private float? gap;

    public void Read(float containerX, float textX, float iconX)
    {
        container.Read(containerX);
        text.Read(textX);
        icon = iconX;
    }

    // From the icon to the game's own name, while that is the one there.
    public void Measure(float width, float drawn) => gap = text.Game + width - drawn - icon;

    public (float Container, float Text) Place(float width, float drawn)
    {
        var longer = gap is { } space ? MathF.Max(0f, icon + space - (text.Game + width - drawn)) : 0f;
        return (container.Place(container.Game - longer), text.Place(text.Game + longer));
    }
}
