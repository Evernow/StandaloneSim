using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading;
using AnoMech.Core.Scenarios;
using AnoMech.PlayerPlugins;

namespace AnoMech.Core;

// .NET compiles a method the first time it runs, and a fight's first run calls thousands of them in its first
// frames. Compiles them ahead, on threads of its own: the sim's and those of the player's plugins that show the fight.
internal sealed class CodeWarmup(Func<IZone, IEnumerable<PluginCode>> pluginCode) : IDisposable
{
    // Compiling a plugin's code takes three times as long as a program's own: Dalamud loads it so that it can be unloaded.
    private const int Threads = 2;
    // Every pull's, a wipe's, and only a session's.
    private static readonly string[][] Shared = [["AnoMech.Core", "AnoMech.PlayerPlugins"], ["AnoMech.Windows"], ["AnoMech.Multiplayer"]];

    private readonly CancellationTokenSource stop = new();
    private readonly List<Thread> threads = [];
    private (IScenario Scenario, bool Entered)? asked;
    private volatile bool pluginsChanged;

    // Under its own lock, with what follows.
    private readonly Queue<PluginCode> next = [];
    private readonly HashSet<string> taken = [];
    private string fight = "";
    private int working;
    private int compiled;
    private long since;

    // The app's own load while the menu is already open.
    public void OnPluginsChanged() => pluginsChanged = true;

    // Every frame, with the scenario that's picked. Entering asks again, for a plugin that was still setting up.
    public void Follow(IScenario? scenario, bool entered)
    {
        if (scenario is null || asked == (scenario, entered) && !pluginsChanged) return;
        pluginsChanged = false;
        asked = (scenario, entered);
        var code = InOrderOfUse(scenario, pluginCode(scenario.Phase.Zone));
        lock (next)
        {
            fight = scenario.Phase.Zone.Name;
            next.Clear();
            foreach (var piece in code)
                if (!taken.Contains(Key(piece))) next.Enqueue(piece);
            if (working == 0) (since, compiled) = (Stopwatch.GetTimestamp(), 0);
            for (threads.RemoveAll(t => !t.IsAlive); working < Math.Min(Threads, next.Count); working++)
            {
                // Not the lowest priority: the game waits for a method that is being compiled as it calls it.
                var thread = new Thread(Work) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "AnoMech code warm-up" };
                threads.Add(thread);
                thread.Start();
            }
        }
    }

    // Until everything asked for is compiled.
    internal void Finish() => threads.ForEach(t => t.Join());

    public void Dispose()
    {
        stop.Cancel();
        Finish();
        stop.Dispose();
    }

    private static IEnumerable<PluginCode> InOrderOfUse(IScenario scenario, IEnumerable<PluginCode> plugins)
    {
        string[] mechanic = [scenario.GetType().Namespace!], fight = [scenario.Phase.Zone.GetType().Namespace!];
        yield return Own(mechanic, fight);
        yield return Own(Shared[0], Shared[0]);
        foreach (var plugin in plugins) yield return plugin;
        yield return Own(Shared[1], Shared[1]);
        yield return Own(fight, fight);
        yield return Own(Shared[2], Shared[2]);
    }

    private static PluginCode Own(string[] spaces, string[] follows) => new(spaces[0], typeof(CodeWarmup).Assembly, type => IsIn(type, spaces), type => IsIn(type, follows));

    private static string Key(PluginCode piece) => $"{piece.Assembly.FullName}|{piece.Name}";

    private void Work()
    {
        while (true)
        {
            PluginCode? piece;
            lock (next)
            {
                if (stop.IsCancellationRequested) next.Clear();
                if (!next.TryDequeue(out piece))
                {
                    if (--working == 0 && compiled > 0 && !stop.IsCancellationRequested)
                        DiagnosticLog.Info($"[Frames] Compiled {compiled} methods for {fight} ahead of time, in {Stopwatch.GetElapsedTime(since).TotalSeconds:F1} s.");
                    return;
                }
                if (!taken.Add(Key(piece))) continue;
            }
            // One each: it keeps every method it has seen.
            var compiler = new MethodCompiler(() => stop.IsCancellationRequested);
            // Uncaught here, it would close the game; compiled ahead or not, the fight runs the same.
            try { compiler.Compile(piece.Assembly.GetTypes().Where(piece.Types), piece.Follows); }
            catch (Exception e) { DiagnosticLog.Warn($"[Frames] {piece.Name} can't be compiled ahead: {e}"); }
            lock (next) compiled += compiler.Compiled;
        }
    }

    private static bool IsIn(Type type, string[] spaces)
        => type.Namespace is { } its && spaces.Any(space => its.StartsWith(space, StringComparison.Ordinal) && (its.Length == space.Length || its[space.Length] == '.'));
}
