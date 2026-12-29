using System.Diagnostics;
using System.Runtime.ExceptionServices;
using AnoMech.Core.Scenarios.Rolls;

namespace AnoMech.Tests;

// Every exception thrown on this thread meanwhile, one the plugin caught and only logged included: the player
// loses whatever it cut short.
internal sealed class ThrownErrors : IDisposable
{
    private readonly int thread = Environment.CurrentManagedThreadId;
    private readonly List<string> thrown = [];

    public ThrownErrors() => AppDomain.CurrentDomain.FirstChanceException += Note;

    public IReadOnlyList<string> All => thrown;

    public void Dispose() => AppDomain.CurrentDomain.FirstChanceException -= Note;

    private void Note(object? sender, FirstChanceExceptionEventArgs e)
    {
        if (Environment.CurrentManagedThreadId != thread || e.Exception is AssertionException) return;
        var calls = new StackTrace(1, fNeedFileInfo: true);
        // How the settings find out which picks go together.
        if (calls.GetFrames().Any(call => call.GetMethod()?.Name == nameof(Roll.CanDraw))) return;
        thrown.Add($"{e.Exception.GetType().Name}: {e.Exception.Message}{Environment.NewLine}{calls}");
    }
}
