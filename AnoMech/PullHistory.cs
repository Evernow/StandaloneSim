using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Scenarios;

namespace AnoMech;

// Run: null for a peer, which can't start one.
public sealed record ReviewedPull(ReviewView View, DateTime EndedAt, RunScenarioParams? Run)
{
    public ScenarioSelection? SameAgain => Run is { } run
        ? new ScenarioSelection(run.Scenario, run.SelectedAi, run.SelectedWaymark, run.Seed, View.Viewer, Start: run.Start)
        : null;

    // The small window's, once another run has started.
    public string Earlier => $"{(View.Review.Wiped ? "Last wipe" : "Last mistake")}: {EndedAt:HH:mm}";
}

// The last few pulls something went wrong in, newest first. Gone with the plugin.
public sealed class PullHistory
{
    public const int Kept = 5;

    private readonly List<ReviewedPull> pulls = [];

    public IReadOnlyList<ReviewedPull> Pulls => pulls;

    // What the small window shows: the last one since going in, for as long as the scenario and its start stay the same.
    public ReviewedPull? Latest { get; private set; }
    public bool LatestIsOnScreen { get; private set; }

    public PullHistory(Game game)
    {
        game.RunReviewed += (review, run) => Add(review, game.World.Party.PlayerRole, run);
        game.RunStarted += (run, _) =>
        {
            LatestIsOnScreen = false;
            if (Latest?.View.Review.Scenario != run.Scenario.NameWithStart(run.Scenario.DisplayName())) Latest = null;
        };
        game.InstanceExited += () => Latest = null;
    }

    public void Add(PullReview review, PartyRole viewer, RunScenarioParams? run)
    {
        Latest = new ReviewedPull(new ReviewView(review, viewer), DateTime.Now, run);
        LatestIsOnScreen = true;
        if (NewestOf(review.Id) is { } earlier) pulls[pulls.IndexOf(earlier)] = Latest;
        else pulls.Insert(0, Latest);
        if (pulls.Count > Kept) pulls.RemoveRange(Kept, pulls.Count - Kept);
    }

    public ReviewedPull? NewestOf(Guid pull) => pulls.FirstOrDefault(p => p.View.Review.Id == pull);
}
