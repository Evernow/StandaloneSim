using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using AnoMech.Multiplayer;
using static AnoMech.Scenarios.Ass.AssConstants;
using Actions = AnoMech.Scenarios.Ass.AssActions;

namespace AnoMech.Scenarios.Ass.CrypticPortal;

// The first Infern Brand: four Balls of Fire go through their portals and burn where they come out,
// the boss leaps onto two players, then cleaves at each from where it landed.
public sealed class AssCrypticPortalScenario : IScenario<AssCrypticPortalRolls>, IMultiplayerReplayable
{
    public string Name => "Cryptic Portal";
    public IPhase Phase => AssZone.Zeless;
    public FightMoment? Moment { get; } = new(AssZone.Opening, 0, 18.5f, 18, new(ActionId.InfernBrand, 5));
    public float BgmSecondsAtStart => 16.86f;
    public bool SupportsMultiplayer => true;

    public IReadOnlyList<IScenarioAi> AiStrats => [new AssCrypticPortalAi()];

    public const float FirstLeapAt = 27.54f;
    public const float SecondLeapAt = 28.83f;
    public const float FirstCleaveAt = 37.3f;
    public const float SecondCleaveAt = 39.5f;
    private const float ForbiddenPassageSeconds = 14f;

    private SimWorld world = null!;
    private Rolls<AssCrypticPortalRolls> rolls = null!;
    private Rolls<AssCrypticPortalRolls>? lastRolls;
    private ZelessFight fight = null!;
    private readonly List<SimEnemy?> balls = [];
    private readonly List<SimEventObject?> portals = [];

    public void Run(SimWorld worldParam, Rolls<AssCrypticPortalRolls> rollsParam, int? selectedAi)
    {
        world = worldParam;
        rolls = rollsParam;
        lastRolls = rolls;
        balls.Clear();
        portals.Clear();
        if (selectedAi is { } idx && idx < AiStrats.Count)
            ((IScenarioAi<Rolls<AssCrypticPortalRolls>>)AiStrats[idx]).Run(rolls, world);

        world.Events.Add(0f, () => fight = ZelessFight.Spawn(world, new Placement(Vector3.Zero, MathF.PI)));
        world.Events.Add(5f, () => fight.InfernBrand());
        world.Events.Add(10.21f, SpawnBallsOnPortals);
        world.Events.Add(12.15f, () => fight.Boss?.Cast(ActionId.CrypticPortal, animationLock: 2.1f));
        world.Events.Add(16.9f, ShowArrows);
        world.Events.Add(22.31f, () => fight.Boss?.Cast(ActionId.FiresteelStrike, animationLock: 2.1f));
        world.Events.Add(25.28f, () => PlayEachPortal(spot => spot.EndingBeat));
        world.Events.Add(26.32f, () => ZelessFight.PlayBeat(portals, PortalBeat.ArrowsGone));
        world.Events.Add(26.32f, () => balls.ForEach(ball => ZelessFight.SinkThroughPortal(ball, TimelineId.BallSink)));
        world.Events.Add(27.44f, RaiseBallsAtDestinations);
        world.Events.Add(FirstLeapAt, () => fight.Leap(Target(JumpTarget.First), Actions.FiresteelStrikeFirst));
        world.Events.Add(28.57f, () => balls.ForEach(ball => ball?.Cast(Actions.Burn)));
        world.Events.Add(SecondLeapAt, () => fight.Leap(Target(JumpTarget.Second), Actions.FiresteelStrikeSecond));
        world.Events.Add(29.28f, () => ZelessFight.PlayBeat(portals, PortalBeat.Gone));
        world.Events.Add(29.28f, () => fight.LivingMembers().ToList().ForEach(m => m.RemoveStatus(StatusId.ForbiddenPassage)));
        world.Events.Add(30.5f, () => balls.ForEach(ball => ball?.FadeOut()));
        world.Events.Add(31.25f, () => portals.ForEach(portal => portal?.FadeOut()));
        world.Events.Add(32.05f, () => fight.Boss?.Cast(ActionId.BlessedBeacon, animationLock: 2.1f));
        world.Events.Add(FirstCleaveAt, () => fight.BlessedBeacon(Target(JumpTarget.First), Actions.BlessedBeaconFirst));
        world.Events.Add(SecondCleaveAt, () => fight.BlessedBeacon(Target(JumpTarget.Second), Actions.BlessedBeaconSecond));
        world.Events.Add(44.69f, () => fight.FiresteelFracture());
    }

    private void SpawnBallsOnPortals()
    {
        var spots = rolls.Portals.Portals;
        for (var i = 0; i < spots.Count; i++)
        {
            balls.Add(fight.SpawnBallOfFire(spots[i].Position));
            portals.Add(fight.SpawnPortal(spots[i].Position, spots[i].Facing, i));
        }
    }

    private void ShowArrows()
    {
        PlayEachPortal(spot => spot.ArrowBeat);
        foreach (var member in fight.LivingMembers()) member.AddStatus(StatusId.ForbiddenPassage, ForbiddenPassageSeconds);
    }

    private void PlayEachPortal(Func<PortalSpot, (uint State, uint Mask)> beat)
    {
        var spots = rolls.Portals.Portals;
        for (var i = 0; i < portals.Count; i++)
        {
            var (state, mask) = beat(spots[i]);
            portals[i]?.PlayBeat(state, mask);
        }
    }

    private void RaiseBallsAtDestinations()
    {
        var spots = rolls.Portals.Portals;
        for (var i = 0; i < balls.Count; i++) ZelessFight.RiseFromPortal(balls[i], spots[i].Destination, TimelineId.BallRise);
    }

    private SimCharacter? Target(JumpTarget jump)
        => rolls.Jumps.Holders(jump) is [var role] ? world.Party.Get(role) : null;

    public MpMessage? BuildReplayStateMessage()
        => lastRolls is { } r
            ? new AssCrypticPortalAiReplayStateMessage(FireballPortals.All.ToList().IndexOf(r.Portals),
                r.Jumps.Holders(JumpTarget.First).FirstOrDefault(), r.Jumps.Holders(JumpTarget.Second).FirstOrDefault())
            : null;

    public object? StartReplay(MpMessage message, int aiIndex, PartyRole myRole, SimWorld replayWorld)
    {
        if (message is not AssCrypticPortalAiReplayStateMessage msg || aiIndex < 0 || aiIndex >= AiStrats.Count) return null;
        if (msg.Portals < 0 || msg.Portals >= FireballPortals.All.Count || msg.FirstLeap == msg.SecondLeap) return null;
        if (!Enum.IsDefined(msg.FirstLeap) || !Enum.IsDefined(msg.SecondLeap)) return null;
        var holders = new List<PartyRole> { msg.FirstLeap, msg.SecondLeap };
        var shadow = new Rolls<AssCrypticPortalRolls>(new Dictionary<Roll, object>
        {
            [AssCrypticPortalRolls.Portals] = FireballPortals.All[msg.Portals],
            [AssCrypticPortalRolls.Jumps] = new Assigned<JumpTarget>(holders,
                new Dictionary<PartyRole, JumpTarget> { [msg.FirstLeap] = JumpTarget.First, [msg.SecondLeap] = JumpTarget.Second }),
        });
        ((IScenarioAi<Rolls<AssCrypticPortalRolls>>)AiStrats[aiIndex]).Run(shadow, replayWorld);
        return shadow;
    }
}
