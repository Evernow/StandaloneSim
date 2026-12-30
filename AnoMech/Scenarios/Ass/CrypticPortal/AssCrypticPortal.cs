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
public sealed class AssCrypticPortal : ZelessPart<AssCrypticPortalRolls>
{
    public const float FirstLeapAt = 27.54f;
    public const float SecondLeapAt = 28.83f;
    public const float FirstCleaveAt = 37.3f;
    public const float SecondCleaveAt = 39.5f;
    public const float FractureAt = 44.69f;
    private const float ForbiddenPassageSeconds = 14f;

    private readonly List<SimEnemy?> balls = [];
    private readonly List<SimEventObject?> portals = [];

    protected override void Schedule()
    {
        balls.Clear();
        portals.Clear();
        At(5f, () => Fight.InfernBrand());
        At(10.21f, SpawnBallsOnPortals);
        At(12.15f, () => Fight.Boss?.Cast(ActionId.CrypticPortal, animationLock: 2.1f));
        At(16.9f, ShowArrows);
        At(22.31f, () => Fight.Boss?.Cast(ActionId.FiresteelStrike, animationLock: 2.1f));
        At(22.31f, Fight.Aggro.StayPut);
        At(25.28f, () => PlayEachPortal(spot => spot.EndingBeat));
        At(26.32f, () => ZelessFight.PlayBeat(portals, PortalBeat.ArrowsGone));
        At(26.32f, () => balls.ForEach(ball => ZelessFight.SinkThroughPortal(ball, TimelineId.BallSink)));
        At(27.44f, RaiseBallsAtDestinations);
        At(FirstLeapAt, () => Fight.Leap(Target(JumpTarget.First), Actions.FiresteelStrikeFirst));
        At(28.57f, () => balls.ForEach(ball => ball?.Cast(Actions.Burn)));
        At(SecondLeapAt, () => Fight.Leap(Target(JumpTarget.Second), Actions.FiresteelStrikeSecond));
        At(29.28f, () => ZelessFight.PlayBeat(portals, PortalBeat.Gone));
        At(29.28f, () => Fight.LivingMembers().ToList().ForEach(m => m.RemoveStatus(StatusId.ForbiddenPassage)));
        At(30.5f, () => balls.ForEach(ball => ball?.FadeOut()));
        At(31.25f, () => portals.ForEach(portal => portal?.FadeOut()));
        At(32.05f, () => Fight.Boss?.Cast(ActionId.BlessedBeacon, animationLock: 2.1f));
        At(32.5f, () => portals.ForEach(portal => portal?.Despawn()));
        At(FirstCleaveAt, () => Fight.BlessedBeacon(Target(JumpTarget.First), Actions.BlessedBeaconFirst));
        At(SecondCleaveAt, () => Fight.BlessedBeacon(Target(JumpTarget.Second), Actions.BlessedBeaconSecond));
        At(SecondCleaveAt + 1.1f, Fight.Aggro.LetGo);
        At(FractureAt, () => Fight.FiresteelFracture());
    }

    private void SpawnBallsOnPortals()
    {
        var spots = Drawn.Portals.Portals;
        for (var i = 0; i < spots.Count; i++)
        {
            balls.Add(Fight.SpawnBallOfFire(spots[i].Position));
            portals.Add(Fight.SpawnPortal(spots[i].Position, spots[i].Facing, i));
        }
    }

    private void ShowArrows()
    {
        PlayEachPortal(spot => spot.ArrowBeat);
        foreach (var member in Fight.LivingMembers()) member.AddStatus(StatusId.ForbiddenPassage, ForbiddenPassageSeconds);
    }

    private void PlayEachPortal(Func<PortalSpot, (uint State, uint Mask)> beat)
    {
        var spots = Drawn.Portals.Portals;
        for (var i = 0; i < portals.Count; i++)
        {
            var (state, mask) = beat(spots[i]);
            portals[i]?.PlayBeat(state, mask);
        }
    }

    private void RaiseBallsAtDestinations()
    {
        var spots = Drawn.Portals.Portals;
        for (var i = 0; i < balls.Count; i++) ZelessFight.RiseFromPortal(balls[i], spots[i].Destination, TimelineId.BallRise);
    }

    private SimCharacter? Target(JumpTarget jump)
        => Drawn.Jumps.Holders(jump) is [var role] ? World.Party.Get(role) : null;

    public override void RunBots(SimWorld world, ZelessClock clock, bool goesOn) => new AssCrypticPortalAi().Run(Drawn, world, clock, goesOn);

    public AssCrypticPortalRound ForNetworkReplay()
        => new(FireballPortals.All.ToList().IndexOf(Drawn.Portals), Drawn.Jumps.Holders(JumpTarget.First).FirstOrDefault(), Drawn.Jumps.Holders(JumpTarget.Second).FirstOrDefault());

    // Null for rolls no host makes.
    public static AssCrypticPortal? FromNetworkReplay(AssCrypticPortalRound? round)
    {
        if (round is null || round.Portals < 0 || round.Portals >= FireballPortals.All.Count || round.FirstLeap == round.SecondLeap) return null;
        if (!Enum.IsDefined(round.FirstLeap) || !Enum.IsDefined(round.SecondLeap)) return null;
        return new AssCrypticPortal
        {
            Drawn = new Rolls<AssCrypticPortalRolls>(new Dictionary<Roll, object>
            {
                [AssCrypticPortalRolls.Portals] = FireballPortals.All[round.Portals],
                [AssCrypticPortalRolls.Jumps] = new Assigned<JumpTarget>([round.FirstLeap, round.SecondLeap],
                    new Dictionary<PartyRole, JumpTarget> { [round.FirstLeap] = JumpTarget.First, [round.SecondLeap] = JumpTarget.Second }),
            }),
        };
    }
}
