using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using AnoMech.Core;

namespace AnoMech.PlayerPlugins;

internal enum PlayerPluginState
{
    Off,
    On,
    Failed,
    // On or off from the next start.
    NextStart,
}

// Turns on the plugins the launcher brought from the player's normal game, once offline mode's guards
// are up and the player stands in the inn, so none of them can keep the app from starting. One at a
// time: the game going down with one leaves its name behind, and it stays off the next time.
internal sealed class PlayerPluginLoader
{
    private static readonly TimeSpan LoadTimeout = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan SettleTime = TimeSpan.FromSeconds(5);

    private readonly string folder;
    private readonly Func<string, bool> isLoaded;
    private readonly Action<string> turnOn;
    private readonly Action<string> say;
    private readonly Func<TimeSpan> clock;
    private readonly PickedPlugins picked;
    private readonly HashSet<string> atStart;
    private readonly HashSet<string> failed = [];
    private readonly Queue<string> waiting;
    private string? loading;
    private TimeSpan since;
    private string? notice;

    public PlayerPluginLoader(string folder, Func<string, bool> isLoaded, Action<string> turnOn, Action<string> say, Func<TimeSpan>? clock = null)
    {
        this.folder = folder;
        this.isLoaded = isLoaded;
        this.turnOn = turnOn;
        this.say = say;
        this.clock = clock ?? (() => Stopwatch.GetElapsedTime(0));
        Found = PlayerPluginFiles.Read<FoundPlugins>(folder, PlayerPluginFiles.Found);
        picked = PlayerPluginFiles.Read<PickedPlugins>(folder, PlayerPluginFiles.Picked);
        if (picked.Loading is { } last)
        {
            picked.Names?.Remove(last);
            picked.Loading = null;
            Save();
            notice = $"The game closed while {NameOf(last)} was starting last time, so it's off now. Settings has it under your plugins.";
        }
        atStart = [.. Found.Plugins.Where(p => p.Brought && IsPicked(p.InternalName)).Select(p => p.InternalName)];
        waiting = new Queue<string>(atStart);
    }

    public FoundPlugins Found { get; }

    public bool On
    {
        get => picked.On;
        set
        {
            picked.On = value;
            // The first time, those of the tested ones the player plays with.
            if (value) picked.Names ??= [.. Found.Plugins.Where(p => p is { OnInNormalGame: true, Problem: null } && IsTested(p.InternalName)).Select(p => p.InternalName)];
            Save();
        }
    }

    public static bool IsTested(string internalName) => PlayerPluginFiles.Tested.Contains(internalName, StringComparer.OrdinalIgnoreCase);

    public bool IsPicked(string internalName) => picked.On && picked.Names?.Contains(internalName) == true;

    public void Pick(string internalName, bool on)
    {
        picked.Names ??= [];
        picked.Names.Remove(internalName);
        if (on) picked.Names.Add(internalName);
        Save();
    }

    public bool CopiesSettings(string internalName) => picked.CopySettings.Contains(internalName);

    public void CopySettings(string internalName)
    {
        if (CopiesSettings(internalName)) return;
        picked.CopySettings.Add(internalName);
        Save();
    }

    public PlayerPluginState StateOf(string internalName)
        => IsPicked(internalName) != atStart.Contains(internalName) ? PlayerPluginState.NextStart
            : !atStart.Contains(internalName) ? PlayerPluginState.Off
            : failed.Contains(internalName) ? PlayerPluginState.Failed
            : PlayerPluginState.On;

    public bool ChangesWait => picked.CopySettings.Count > 0 || Found.Plugins.Any(p => p.Problem == null && StateOf(p.InternalName) == PlayerPluginState.NextStart);

    public bool CanRestart => PlayerPluginFiles.CanRestart(folder);

    public bool AskForRestart() => PlayerPluginFiles.AskForRestart(folder);

    public void Tick(bool inWorld)
    {
        if (!inWorld) return;
        if (notice != null)
        {
            say(notice);
            notice = null;
        }
        if (loading != null)
        {
            if (!isLoaded(loading))
            {
                if (clock() - since < LoadTimeout) return;
                failed.Add(loading);
                say($"{NameOf(loading)} didn't start. The rest of the app works without it.");
            }
            loading = null;
            since = clock();
        }
        if (waiting.TryDequeue(out var next))
        {
            if (isLoaded(next)) return;
            picked.Loading = loading = next;
            Save();
            since = clock();
            turnOn(next);
        }
        else if (picked.Loading != null && clock() - since > SettleTime) Closing();
    }

    // The game closing by itself says nothing about the plugin that was loading.
    public void Closing()
    {
        if (picked.Loading == null) return;
        picked.Loading = null;
        Save();
    }

    private string NameOf(string internalName) => Found.Plugins.FirstOrDefault(p => p.InternalName == internalName)?.Name ?? internalName;

    private void Save()
    {
        try { PlayerPluginFiles.Write(folder, PlayerPluginFiles.Picked, picked); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { DiagnosticLog.Warn($"[PlayerPlugins] couldn't save what's picked: {e.Message}"); }
    }
}
