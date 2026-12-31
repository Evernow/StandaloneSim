using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru;

namespace AnoMech.Scenarios.M12s;

// A region's party: its walks for each part, and how it plays what groups have more than one way for.
public abstract class M12sStrat(M12sSettings picked) : IScenarioAi<M12sState>, ISelfMarkingStrat
{
    private const float SameWay = 0.03f;

    private M12sState state = null!;
    private SimWorld world = null!;
    private SeatWalks walks = null!;
    private readonly List<(float From, M12sWalks Walks)> parts = [];

    // Each phase has its own.
    public string Name => IsTheSecond ? Names.Second : Names.First;
    public string Waymarks => IsTheSecond ? Marks.Second : Marks.First;
    private protected abstract (string First, string Second) Names { get; }
    private protected abstract (string First, string Second) Marks { get; }
    private bool IsTheSecond => M12sSettings.IsInTheSecondPhase(picked.Part);

    public abstract string Group { get; }
    internal abstract M12sRegion Region { get; }

    // Lindwurm II isn't one guide's all the way through.
    public string? Note => IsTheSecond ? $"{WhatIsWhat}\nYou can change both Replications and Idyllic Dream below." : null;
    private protected abstract string WhatIsWhat { get; }

    public abstract M12sPlans AsUsual { get; }

    // One Ace's alone.
    public SelfMarkMacro? SelfMarks => (picked.IdyllicDreamWay ?? AsUsual.IdyllicDream) == IdyllicDreamPlan.OneAce && picked.Plays(M12sPart.IdyllicDream) ? M12sOneAceSigns.For(picked.Part, Marks.Second) : null;

    // In the order the fight comes to them.
    private protected abstract IEnumerable<(M12sPart Part, M12sWalks Walks)> WalksFor(M12sPlans plans);

    public void Run(M12sState runState, SimWorld simWorld)
    {
        (state, world, walks) = (runState, simWorld, new SeatWalks(simWorld));
        parts.Clear();
        var tanks = new M12sTankHands(state, world);
        var pacing = new Rng(state.Rolls.BotPacing).Fork("m12s-strat");
        foreach (var (part, partWalks) in WalksFor(state.Plans).Where(p => state.Plays(p.Part)))
        {
            partWalks.Begin(state, world, part, tanks);
            partWalks.Prepare(pacing.Fork($"{part}"));
            foreach (var role in Enum.GetValues<PartyRole>())
            {
                var pace = pacing.Fork($"{part}-{role}");
                partWalks.LayOut(walks.Onward(role, pace, state.OnTheRunClock(0f)), role, pace);
            }
            parts.Add((state.OnTheRunClock(M12sTimes.Begins(part)), partWalks));
        }
    }

    public void Tick(M12sState runState, SimWorld simWorld, float delta)
    {
        var now = parts.LastOrDefault(p => world.Events.Elapsed >= p.From).Walks ?? parts.FirstOrDefault().Walks;
        now?.Tick();
        walks.Tick();
        foreach (var member in world.Party.ActiveMembers().Where(world.Party.StratMoves).ToList())
        {
            if (member.MoveDestination is not null || member is not ISimPartyMember seat) continue;
            if (now?.Faces(seat.Role) is { } wanted) Turn(member, wanted);
            else if (state.Objects.InFight is { } boss && M12sScript.Apart(member, boss) > 0.5f) Turn(member, member.Placement().Face(boss.Position).Rotation);
        }
    }

    internal Vector3? GoesOnTo(PartyRole role, Vector3 from, float since, float until) => walks.GoesOnTo(role, from, since, until);

    private static void Turn(SimCharacter member, float rotation)
    {
        if (MathF.Abs(MathF.IEEERemainder(member.Rotation - rotation, MathF.Tau)) > SameWay) member.TurnTo(rotation);
    }
}
