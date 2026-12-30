using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using AnoMech.Multiplayer;
using AnoMech.Scenarios.Ass.Banishment;
using AnoMech.Scenarios.Ass.CrypticFlames;
using AnoMech.Scenarios.Ass.CrypticPortal;
using AnoMech.Scenarios.Ass.FinalBrand;
using AnoMech.Scenarios.Ass.MirrorPortals;

namespace AnoMech.Scenarios.Ass;

// The parts a run plays, in order. A strat reads nothing else of it.
public sealed class ZelessParts
{
    private static readonly (ZelessPractice Practice, IReadOnlyList<Roll> Rolls)[] EveryRoll =
    [
        (ZelessPractice.CrypticPortal, AssCrypticPortalRolls.All),
        (ZelessPractice.CrypticFlames, AssCrypticFlamesRolls.All),
        (ZelessPractice.Banishment, AssBanishmentRolls.All),
        (ZelessPractice.MirrorPortals, AssMirrorPortalsRolls.All),
        (ZelessPractice.FinalBrand, AssFinalBrandRolls.All),
    ];

    public static readonly IReadOnlyList<Roll> AllRolls = EveryRoll.SelectMany(part => part.Rolls).ToList();

    public static ZelessPractice PartOf(Roll roll) => EveryRoll.First(part => part.Rolls.Contains(roll)).Practice;

    // Its Infern Brand on the fight's clock, less ZelessClock.BrandAt.
    private static float BeginsAt(ZelessPractice part) => part switch
    {
        ZelessPractice.CrypticPortal => 18.5f,
        ZelessPractice.CrypticFlames => 71.47f,
        ZelessPractice.Banishment => 133.8f,
        ZelessPractice.MirrorPortals => 195.12f,
        ZelessPractice.FinalBrand => 247.98f,
        _ => throw new ArgumentOutOfRangeException(nameof(part)),
    };

    private static ZelessPart New(ZelessPractice part) => part switch
    {
        ZelessPractice.CrypticPortal => new AssCrypticPortal(),
        ZelessPractice.CrypticFlames => new AssCrypticFlames(),
        ZelessPractice.Banishment => new AssBanishment(),
        ZelessPractice.MirrorPortals => new AssMirrorPortals(),
        ZelessPractice.FinalBrand => new AssFinalBrand(),
        _ => throw new ArgumentOutOfRangeException(nameof(part)),
    };

    private readonly SortedDictionary<ZelessPractice, ZelessPart> parts = [];

    public ZelessPractice Practice { get; }
    public bool KeepsGoing { get; }

    public ZelessParts(ZelessPractice practice, bool keepsGoing) : this(practice, keepsGoing, New) { }

    private ZelessParts(ZelessPractice practice, bool keepsGoing, Func<ZelessPractice, ZelessPart?> part)
    {
        (Practice, KeepsGoing) = (practice, keepsGoing);
        foreach (var (each, _) in EveryRoll)
            if (Plays(each) && part(each) is { } played) parts.Add(each, played);
    }

    public IEnumerable<ZelessPart> InOrder => parts.Values;
    public bool FromThePull => Plays(ZelessPractice.CrypticPortal);
    public bool Plays(ZelessPractice part) => AssZelessSettings.Plays(Practice, KeepsGoing, part);
    public T? Get<T>() where T : ZelessPart => parts.Values.OfType<T>().FirstOrDefault();

    // Seconds into the run that the fight's clock shows `sincePull`.
    public float OnTheRunClock(float sincePull) => sincePull - AssZelessSettings.Of(Practice).Start;

    public IEnumerable<(ZelessPart Part, ZelessClock Clock, bool GoesOn)> Clocked(SimWorld world)
        => parts.Select(part => (part.Value, new ZelessClock(world, OnTheRunClock(BeginsAt(part.Key))), part.Key != parts.Keys.Last()));

    public AssZelessAiReplayStateMessage ForNetworkReplay()
        => new(Practice, KeepsGoing, Get<AssCrypticPortal>()?.ForNetworkReplay(), Get<AssCrypticFlames>()?.ForNetworkReplay(), Get<AssBanishment>()?.ForNetworkReplay(),
            Get<AssMirrorPortals>()?.ForNetworkReplay(), Get<AssFinalBrand>()?.ForNetworkReplay());

    // Null for a run no host starts.
    public static ZelessParts? FromNetworkReplay(AssZelessAiReplayStateMessage message)
    {
        if (!Enum.IsDefined(message.Practice)) return null;
        var parts = new ZelessParts(message.Practice, message.KeepsGoing, part => part switch
        {
            ZelessPractice.CrypticPortal => AssCrypticPortal.FromNetworkReplay(message.CrypticPortal),
            ZelessPractice.CrypticFlames => AssCrypticFlames.FromNetworkReplay(message.CrypticFlames),
            ZelessPractice.Banishment => AssBanishment.FromNetworkReplay(message.Banishment),
            ZelessPractice.MirrorPortals => AssMirrorPortals.FromNetworkReplay(message.MirrorPortals),
            ZelessPractice.FinalBrand => AssFinalBrand.FromNetworkReplay(message.FinalBrand),
            _ => null,
        });
        return EveryRoll.All(part => !parts.Plays(part.Practice) || parts.parts.ContainsKey(part.Practice)) ? parts : null;
    }
}
