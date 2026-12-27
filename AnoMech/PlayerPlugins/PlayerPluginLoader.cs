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
// time: the game going down with one leaves its name behind, and it stays off the next time. The game
// stutters meanwhile, so the loading screen stays up until it runs smoothly again.
internal sealed class PlayerPluginLoader
{
    private static readonly TimeSpan LoadTimeout = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan SettleTime = TimeSpan.FromSeconds(5);
    // However slow the plugins are, or however rough the game runs with them.
    private static readonly TimeSpan LongestHold = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan LongestWaitForSmooth = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan SmoothFor = TimeSpan.FromSeconds(1.5);
    private static readonly TimeSpan SmoothFrame = TimeSpan.FromMilliseconds(50);
    private const int FewestFrames = 5;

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
    private readonly Queue<string> notices = [];
    private readonly Queue<(TimeSpan At, TimeSpan Took)> frames = [];
    private TimeSpan? arrived;
    private TimeSpan lastTick;
    private bool turnedOnAny;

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
            notices.Enqueue($"The game closed while {NameOf(last)} was starting last time, so it's off now. Settings has it under your plugins.");
        }
        foreach (var plugin in Found.Plugins.Where(p => p.SettingsLeftIsNew)) SayLeft(plugin);
        atStart = [.. Found.Plugins.Where(p => p.Brought && IsPicked(p.InternalName)).Select(p => p.InternalName)];
        waiting = new Queue<string>(atStart);
        HoldsScreen = waiting.Count > 0;
    }

    // Keeps the loading screen up. Once let go, it's never held again.
    public bool HoldsScreen { get; private set; }

    public string? Loading => loading is { } name ? NameOf(name) : null;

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

    // Of settings the plugin keeps outside the ones the launcher copies.
    public void Left(FoundPlugin plugin, (SettingsLeft Left, bool IsNew) outside)
    {
        if (outside.Left == SettingsLeft.None) return;
        if (outside.IsNew && !plugin.SettingsLeftIsNew) SayLeft(plugin);
        plugin.SettingsLeft = outside.Left;
    }

    private void SayLeft(FoundPlugin plugin)
        => notices.Enqueue($"{plugin.Name} has newer settings in your normal game that weren't copied. Settings has it under your plugins.");

    public PlayerPluginState StateOf(string internalName)
        => IsPicked(internalName) != atStart.Contains(internalName) ? PlayerPluginState.NextStart
            : !atStart.Contains(internalName) ? PlayerPluginState.Off
            : failed.Contains(internalName) ? PlayerPluginState.Failed
            : PlayerPluginState.On;

    public bool ChangesWait => picked.CopySettings.Count > 0 || Found.Plugins.Any(p => p.Problem == null && StateOf(p.InternalName) == PlayerPluginState.NextStart);

    public bool CanRestart => PlayerPluginFiles.CanRestart(folder);

    public bool AskForRestart() => PlayerPluginFiles.AskForRestart(folder);

    public void Tick(bool inWorld, bool screenUp)
    {
        if (!inWorld) return;
        if (HoldsScreen) HoldsScreen = StillHolds();
        while (!screenUp && notices.TryDequeue(out var notice)) say(notice);
        if (loading != null)
        {
            if (!isLoaded(loading))
            {
                if (clock() - since < LoadTimeout) return;
                failed.Add(loading);
                notices.Enqueue($"{NameOf(loading)} didn't start. The rest of the app works without it.");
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
            turnedOnAny = true;
            turnOn(next);
        }
        else if (picked.Loading != null && clock() - since > SettleTime) Closing();
    }

    private bool StillHolds()
    {
        var now = clock();
        var took = arrived == null ? TimeSpan.Zero : now - lastTick;
        lastTick = now;
        arrived ??= now;
        if (now - arrived > LongestHold)
        {
            DiagnosticLog.Warn($"[PlayerPlugins] the loading screen goes away after {LongestHold.TotalSeconds:0} s with {(Loading is { } name ? $"{name} still loading" : "the game still stuttering")}");
            return false;
        }
        if (loading != null || waiting.Count > 0)
        {
            frames.Clear();
            return true;
        }
        if (!turnedOnAny) return false;
        frames.Enqueue((now, took));
        while (now - frames.Peek().At > SmoothFor) frames.Dequeue();
        var waited = now - since;
        if (waited < SmoothFor || waited < LongestWaitForSmooth && !Smooth()) return true;
        DiagnosticLog.Info($"[PlayerPlugins] all in {(since - arrived.Value).TotalSeconds:0.0} s after the inn, and the loading screen away {waited.TotalSeconds:0.0} s later");
        return false;
    }

    // Against the frames around it, so a player's low frame rate isn't a stutter.
    private bool Smooth()
    {
        var took = frames.Select(f => f.Took).Order().ToList();
        return took.Count >= FewestFrames && (took[^1] <= SmoothFrame || took[^1] <= took[took.Count / 2] * 2);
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
