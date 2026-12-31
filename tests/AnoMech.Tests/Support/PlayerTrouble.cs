using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework.Interfaces;

[assembly: AnoMech.Tests.PlayersStayWhole]

namespace AnoMech.Tests;

// What the real game would have done to a player that they can't get out of: a body gone, buttons dead. Every
// fake client writes it here, and every test in the project fails on it, whatever the test itself looks at.
internal static class PlayerTrouble
{
    private static readonly List<string> seen = [];

    public static void Note(string what)
    {
        lock (seen) seen.Add(what);
    }

    // For a test that causes it on purpose: what there was, and none of it held against the test.
    public static IReadOnlyList<string> Take()
    {
        lock (seen)
        {
            var taken = seen.ToList();
            seen.Clear();
            return taken;
        }
    }
}

[AttributeUsage(AttributeTargets.Assembly)]
internal sealed class PlayersStayWholeAttribute : Attribute, ITestAction
{
    public ActionTargets Targets => ActionTargets.Test;

    public void BeforeTest(ITest test) => PlayerTrouble.Take();

    public void AfterTest(ITest test)
    {
        var trouble = PlayerTrouble.Take();
        if (trouble.Count > 0)
            Assert.Fail($"{trouble.Count} times a player was left invisible or unable to act:\n{string.Join("\n", trouble.Distinct().Take(20))}");
    }
}
