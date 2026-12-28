using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Scenarios;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.RotationStarts;

public enum RotationCard { Usual, Fresh, Own }

// The card picked for one job at one mechanic. Own: the player's own start, as its code, kept while another is picked.
[Serializable]
public sealed class RotationPick
{
    public RotationCard Card { get; set; }
    public int Usual { get; set; }
    public string Own { get; set; } = "";
    // The saved start Own was taken from, until it is changed.
    public string Name { get; set; } = "";
}

[Serializable]
public sealed class NamedStart
{
    public string Name { get; set; } = "";
    public string Code { get; set; } = "";
}

// Each player's picks, kept per job and mechanic; the most common start where they never picked.
public static class RotationPicks
{
    private static string Key(IScenario scenario, JobId job) => $"{scenario.Phase.Zone.Name}|{CommonStarts.PointOf(scenario)}|{job}";

    public static RotationPick Of(IScenario scenario, JobId job) => Plugin.Config.RotationPicks.GetValueOrDefault(Key(scenario, job)) ?? new RotationPick();

    public static void Set(IScenario scenario, JobId job, RotationPick pick) => Plugin.Config.RotationPicks[Key(scenario, job)] = pick;

    public static IReadOnlyList<NamedStart> Saved(IScenario scenario, JobId job) => Plugin.Config.SavedRotationStarts.GetValueOrDefault(Key(scenario, job)) ?? [];

    // Over the one of that name.
    public static void Save(IScenario scenario, JobId job, string name, string code)
    {
        if (!Plugin.Config.SavedRotationStarts.TryGetValue(Key(scenario, job), out var saved)) Plugin.Config.SavedRotationStarts[Key(scenario, job)] = saved = [];
        if (saved.FirstOrDefault(s => s.Name == name) is { } same) same.Code = code;
        else saved.Add(new NamedStart { Name = name, Code = code });
    }

    public static void Forget(IScenario scenario, JobId job, string name)
        => Plugin.Config.SavedRotationStarts.GetValueOrDefault(Key(scenario, job))?.RemoveAll(s => s.Name == name);

    // The start a card stands for; null for a fresh pull.
    public static RotationStart? StartOf(IScenario scenario, JobId job)
    {
        if (CommonStarts.Of(scenario, job) is not { Starts: var usual }) return null;
        var pick = Of(scenario, job);
        return pick.Card switch
        {
            RotationCard.Fresh => null,
            RotationCard.Own when StartCode.Read(pick.Own, job, CommonStarts.LevelOf(scenario)) is { } own => own,
            _ => usual.Count > 0 ? usual[pick.Usual >= 0 && pick.Usual < usual.Count ? pick.Usual : 0].Start : null,
        };
    }

    public static RunRotation? For(IScenario scenario, byte classJob)
    {
        var start = StartOf(scenario, (JobId)classJob);
        var times = Plugin.Config.BotsUsePartyBuffs ? start?.PartyTimes ?? CommonStarts.Of(scenario, (JobId)classJob)?.AtPull : null;
        return start is null && times is null ? null : new RunRotation(start, times);
    }
}
