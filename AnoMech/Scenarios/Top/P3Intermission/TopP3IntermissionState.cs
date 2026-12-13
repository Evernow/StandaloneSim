using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios.Top.P3Intermission;

public sealed class TopP3IntermissionState
{
    public const int ReactionsPerSeat = 2;

    private readonly Rng rng = Rng.Detached;

    // [0..3] hold Sniper Cannon Fodder, [4,5] High-powered Sniper Cannon Fodder, [6,7] nothing.
    public IReadOnlyList<PartyRole> Debuffs { get; }
    public FirstHands FirstHands { get; }
    // The six arm spots, north first and clockwise: whether a left arm unit takes it.
    public IReadOnlyList<bool> LeftArms { get; }
    // Who the arms go for: the first of these still standing.
    public IReadOnlyList<PartyRole> ArmsTargets { get; }
    // How quickly each seat's player reacts: ReactionsPerSeat rolls in [0, 1) for each role, in role
    // order. Rolled here, not by the bots, so every client's bots move alike.
    public IReadOnlyList<float> Reactions { get; }

    public IEnumerable<PartyRole> Spreads => Debuffs.Take(4);
    public IEnumerable<PartyRole> Stacks => Debuffs.Skip(4).Take(2);
    public IEnumerable<PartyRole> Unmarked => Debuffs.Skip(6);

    public float Reaction(PartyRole role, int index) => Reactions[ReactionsPerSeat * (int)role + index];

    public TopP3IntermissionState(Rng rng, SimParty party, TopP3IntermissionStateOverrides overrides)
    {
        this.rng = rng;
        Debuffs = new RoleListBuilder
        {
            Slots = overrides.Debuff.Resolve(party.PlayerRole).ToDictionary(r => r.Role, r => SlotsOf(r.Value)),
        }.Build(rng, party).List;
        FirstHands = overrides.Hands ?? (rng.NextBool() ? FirstHands.North : FirstHands.South);
        LeftArms = rng.Shuffle(true, true, true, false, false, false).ToArray();
        ArmsTargets = rng.Shuffle(PerRole.All.Where(role => !role.IsTank())).ToArray();
        Reactions = Enumerable.Range(0, ReactionsPerSeat * PerRole.All.Length).Select(_ => rng.NextSingle()).ToArray();
    }

    private TopP3IntermissionState(PartyRole[] debuffs, FirstHands firstHands, float[] reactions)
    {
        Debuffs = debuffs;
        FirstHands = firstHands;
        LeftArms = new bool[6];
        ArmsTargets = [];
        Reactions = reactions;
    }

    public static TopP3IntermissionState? FromNetworkReplay(PartyRole[]? debuffs, bool firstHandsNorth, float[]? reactions)
    {
        if (debuffs is not { Length: 8 } || !debuffs.All(Enum.IsDefined) || debuffs.Distinct().Count() != 8) return null;
        if (reactions is null || reactions.Length != ReactionsPerSeat * PerRole.All.Length
            || reactions.Any(r => !float.IsFinite(r) || r < 0f || r > 1f)) return null;
        return new TopP3IntermissionState(debuffs, firstHandsNorth ? FirstHands.North : FirstHands.South, reactions);
    }

    // The run's own dice, for the one choice made mid-run: who a dead holder's debuff goes off on.
    public T PickRandom<T>(T[] values) => rng.NextObj(values);

    public static float SpotBearing(int spot) => 60f * spot;

    // The first set is FirstHands's three spots, the second the other three.
    public IReadOnlyList<int> SetSpots(int set)
    {
        var start = (FirstHands == FirstHands.North ? 0 : 1) ^ set;
        return [start, start + 2, start + 4];
    }

    private static int[] SlotsOf(SniperDebuff debuff) => debuff switch
    {
        SniperDebuff.Spread => [0, 1, 2, 3],
        SniperDebuff.Stack => [4, 5],
        _ => [6, 7],
    };
}
