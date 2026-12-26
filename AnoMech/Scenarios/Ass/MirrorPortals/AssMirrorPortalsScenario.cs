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

namespace AnoMech.Scenarios.Ass.MirrorPortals;

// The fourth Infern Brand: three mirrors go through their portals and fire lines across the room, the
// boss leaps onto two players, then cleaves at each from where it landed.
public sealed class AssMirrorPortalsScenario : IScenario<AssMirrorPortalsRolls>, IMultiplayerReplayable
{
    public string Name => "Mirror Portals";
    public IPhase Phase => AssZone.Zeless;
    public FightMoment? Moment { get; } = new(AssZone.Opening, 0, 195.7f, 195, new(ActionId.InfernBrand, 5));
    public float BgmSecondsAtStart => 193.67f;
    public bool SupportsMultiplayer => true;

    public IReadOnlyList<IScenarioAi> AiStrats => [new AssMirrorPortalsAi()];

    public const float FirstLeapAt = 27.51f;
    public const float SecondLeapAt = 28.95f;
    public const float SecondCleaveAt = 39.5f;
    private const float ForbiddenPassageSeconds = 14f;
    // The side mirrors face east, the centre one north, whichever way their portals face.
    private const float SideFontFacing = MathF.PI / 2f;
    private const float CentreFontFacing = MathF.PI;

    private SimWorld world = null!;
    private Rolls<AssMirrorPortalsRolls> rolls = null!;
    private Rolls<AssMirrorPortalsRolls>? lastRolls;
    private ZelessFight fight = null!;
    private readonly List<SimEnemy?> fonts = [];
    private readonly List<SimEventObject?> portals = [];

    public void Run(SimWorld worldParam, Rolls<AssMirrorPortalsRolls> rollsParam, int? selectedAi)
    {
        world = worldParam;
        rolls = rollsParam;
        lastRolls = rolls;
        fonts.Clear();
        portals.Clear();
        if (selectedAi is { } idx && idx < AiStrats.Count)
            ((IScenarioAi<Rolls<AssMirrorPortalsRolls>>)AiStrats[idx]).Run(rolls, world);

        world.Events.Add(0f, () => fight = ZelessFight.Spawn(world, new Placement(Vector3.Zero, MathF.PI)));
        world.Events.Add(5f, () => fight.InfernBrand());
        world.Events.Add(9.83f, SpawnFontsOnPortals);
        world.Events.Add(12.14f, () => fight.Boss?.Cast(ActionId.CrypticPortal, animationLock: 2.1f));
        world.Events.Add(16.87f, ShowArrows);
        world.Events.Add(22.32f, () => fight.Boss?.Cast(ActionId.FiresteelStrike, animationLock: 2.1f));
        world.Events.Add(25.27f, () => PlayEachPortal(spot => spot.EndingBeat));
        world.Events.Add(26.2f, () => ZelessFight.PlayBeat(portals, PortalBeat.ArrowsGone));
        world.Events.Add(26.29f, () => fonts.ForEach(font => ZelessFight.SinkThroughPortal(font, TimelineId.FontSink)));
        world.Events.Add(27.29f, RaiseFontsAtDestinations);
        world.Events.Add(FirstLeapAt, () => fight.Leap(Target(JumpTarget.First), Actions.FiresteelStrikeFirst));
        world.Events.Add(28.44f, () => fonts.ForEach(font => font?.Activate(FontActivateState)));
        world.Events.Add(28.54f, () => fonts.ForEach(font => font?.Cast(Actions.BlazingBenifice)));
        world.Events.Add(SecondLeapAt, () => fight.Leap(Target(JumpTarget.Second), Actions.FiresteelStrikeSecond));
        world.Events.Add(29.21f, () => ZelessFight.PlayBeat(portals, PortalBeat.Gone));
        world.Events.Add(29.23f, () => fight.LivingMembers().ToList().ForEach(m => m.RemoveStatus(StatusId.ForbiddenPassage)));
        world.Events.Add(29.54f, () => fonts.ForEach(font => font?.FadeOut()));
        world.Events.Add(31.2f, () => portals.ForEach(portal => portal?.FadeOut()));
        world.Events.Add(32.04f, () => fight.Boss?.Cast(ActionId.BlessedBeacon, animationLock: 2.1f));
        world.Events.Add(37.33f, () => fight.BlessedBeacon(Target(JumpTarget.First), Actions.BlessedBeaconFirst));
        world.Events.Add(SecondCleaveAt, () => fight.BlessedBeacon(Target(JumpTarget.Second), Actions.BlessedBeaconSecond));
        world.Events.Add(44.65f, () => fight.ShowOfStrength());
    }

    private void SpawnFontsOnPortals()
    {
        var spots = rolls.Portals;
        for (var i = 0; i < spots.Count; i++)
        {
            fonts.Add(fight.SpawnArcaneFont(spots[i].Position, spots[i] == rolls.CentrePortal ? CentreFontFacing : SideFontFacing));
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
        var spots = rolls.Portals;
        for (var i = 0; i < portals.Count; i++)
        {
            var (state, mask) = beat(spots[i]);
            portals[i]?.PlayBeat(state, mask);
        }
    }

    private void RaiseFontsAtDestinations()
    {
        var spots = rolls.Portals;
        for (var i = 0; i < fonts.Count; i++) ZelessFight.RiseFromPortal(fonts[i], spots[i].Destination, TimelineId.FontRise);
    }

    private SimCharacter? Target(JumpTarget jump)
        => rolls.Jumps.Holders(jump) is [var role] ? world.Party.Get(role) : null;

    public MpMessage? BuildReplayStateMessage()
        => lastRolls is { } r
            ? new AssMirrorPortalsAiReplayStateMessage(SidePortals.All.ToList().IndexOf(r.Sides), CentreFacing.All.ToList().IndexOf(r.Centre),
                r.WestArrow.Clockwise, r.CentreArrow.Clockwise, r.EastArrow.Clockwise,
                r.Jumps.Holders(JumpTarget.First).FirstOrDefault(), r.Jumps.Holders(JumpTarget.Second).FirstOrDefault())
            : null;

    public object? StartReplay(MpMessage message, int aiIndex, PartyRole myRole, SimWorld replayWorld)
    {
        if (message is not AssMirrorPortalsAiReplayStateMessage msg || aiIndex < 0 || aiIndex >= AiStrats.Count) return null;
        if (msg.Sides < 0 || msg.Sides >= SidePortals.All.Count || msg.Centre < 0 || msg.Centre >= CentreFacing.All.Count) return null;
        if (msg.FirstLeap == msg.SecondLeap || !Enum.IsDefined(msg.FirstLeap) || !Enum.IsDefined(msg.SecondLeap)) return null;
        static PortalArrow Arrow(bool clockwise) => clockwise ? PortalArrow.Cw : PortalArrow.Ccw;
        var shadow = new Rolls<AssMirrorPortalsRolls>(new Dictionary<Roll, object>
        {
            [AssMirrorPortalsRolls.Sides] = SidePortals.All[msg.Sides],
            [AssMirrorPortalsRolls.Centre] = CentreFacing.All[msg.Centre],
            [AssMirrorPortalsRolls.WestArrow] = Arrow(msg.WestClockwise),
            [AssMirrorPortalsRolls.CentreArrow] = Arrow(msg.CentreClockwise),
            [AssMirrorPortalsRolls.EastArrow] = Arrow(msg.EastClockwise),
            [AssMirrorPortalsRolls.Jumps] = new Assigned<JumpTarget>([msg.FirstLeap, msg.SecondLeap],
                new Dictionary<PartyRole, JumpTarget> { [msg.FirstLeap] = JumpTarget.First, [msg.SecondLeap] = JumpTarget.Second }),
        });
        ((IScenarioAi<Rolls<AssMirrorPortalsRolls>>)AiStrats[aiIndex]).Run(shadow, replayWorld);
        return shadow;
    }
}
