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
public sealed class AssMirrorPortals : ZelessPart<AssMirrorPortalsRolls>
{
    public const float StrikeAt = 22.32f;
    public const float FirstLeapAt = 27.51f;
    public const float SecondLeapAt = 28.95f;
    public const float FirstCleaveAt = 37.33f;
    public const float SecondCleaveAt = 39.5f;
    public const float ShowOfStrengthAt = 44.65f;
    private const float ForbiddenPassageSeconds = 14f;
    // The side mirrors face east, the centre one north, whichever way their portals face.
    private const float SideFontFacing = MathF.PI / 2f;
    private const float CentreFontFacing = MathF.PI;

    private readonly List<SimEnemy?> fonts = [];
    private readonly List<SimEventObject?> portals = [];

    protected override void Schedule()
    {
        fonts.Clear();
        portals.Clear();
        At(5f, () => Fight.InfernBrand());
        At(9.83f, SpawnFontsOnPortals);
        At(12.14f, () => Fight.Boss?.Cast(ActionId.CrypticPortal, animationLock: 2.1f));
        At(16.87f, ShowArrows);
        At(StrikeAt, () => Fight.Boss?.Cast(ActionId.FiresteelStrike, animationLock: 2.1f));
        At(StrikeAt, Fight.Aggro.StayPut);
        At(25.27f, () => PlayEachPortal(spot => spot.EndingBeat));
        At(26.2f, () => ZelessFight.PlayBeat(portals, PortalBeat.ArrowsGone));
        At(26.29f, () => fonts.ForEach(font => ZelessFight.SinkThroughPortal(font, TimelineId.FontSink)));
        At(27.29f, RaiseFontsAtDestinations);
        At(FirstLeapAt, () => Fight.Leap(Target(JumpTarget.First), Actions.FiresteelStrikeFirst));
        At(28.44f, () => fonts.ForEach(font => font?.Activate(FontActivateState)));
        At(28.54f, () => fonts.ForEach(font => font?.Cast(Actions.BlazingBenifice)));
        At(SecondLeapAt, () => Fight.Leap(Target(JumpTarget.Second), Actions.FiresteelStrikeSecond));
        At(29.21f, () => ZelessFight.PlayBeat(portals, PortalBeat.Gone));
        At(29.23f, () => Fight.LivingMembers().ToList().ForEach(m => m.RemoveStatus(StatusId.ForbiddenPassage)));
        At(29.54f, () => fonts.ForEach(font => font?.FadeOut()));
        At(31.2f, () => portals.ForEach(portal => portal?.FadeOut()));
        At(32.45f, () => portals.ForEach(portal => portal?.Despawn()));
        At(32.04f, () => Fight.Boss?.Cast(ActionId.BlessedBeacon, animationLock: 2.1f));
        At(FirstCleaveAt, () => Fight.BlessedBeacon(Target(JumpTarget.First), Actions.BlessedBeaconFirst));
        At(SecondCleaveAt, () => Fight.BlessedBeacon(Target(JumpTarget.Second), Actions.BlessedBeaconSecond));
        At(SecondCleaveAt + 1.1f, Fight.Aggro.LetGo);
        At(ShowOfStrengthAt, () => Fight.ShowOfStrength());
    }

    private void SpawnFontsOnPortals()
    {
        var spots = Drawn.Portals;
        for (var i = 0; i < spots.Count; i++)
        {
            fonts.Add(Fight.SpawnArcaneFont(spots[i].Position, spots[i] == Drawn.CentrePortal ? CentreFontFacing : SideFontFacing));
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
        var spots = Drawn.Portals;
        for (var i = 0; i < portals.Count; i++)
        {
            var (state, mask) = beat(spots[i]);
            portals[i]?.PlayBeat(state, mask);
        }
    }

    private void RaiseFontsAtDestinations()
    {
        var spots = Drawn.Portals;
        for (var i = 0; i < fonts.Count; i++) ZelessFight.RiseFromPortal(fonts[i], spots[i].Destination, TimelineId.FontRise);
    }

    private SimCharacter? Target(JumpTarget jump)
        => Drawn.Jumps.Holders(jump) is [var role] ? World.Party.Get(role) : null;

    public override void RunBots(SimWorld world, ZelessClock clock, bool goesOn) => new AssMirrorPortalsAi().Run(Drawn, world, clock, goesOn);

    public AssMirrorPortalsRound ForNetworkReplay()
        => new(SidePortals.All.ToList().IndexOf(Drawn.Sides), CentreFacing.All.ToList().IndexOf(Drawn.Centre),
            Drawn.WestArrow.Clockwise, Drawn.CentreArrow.Clockwise, Drawn.EastArrow.Clockwise,
            Drawn.Jumps.Holders(JumpTarget.First).FirstOrDefault(), Drawn.Jumps.Holders(JumpTarget.Second).FirstOrDefault());

    // Null for rolls no host makes.
    public static AssMirrorPortals? FromNetworkReplay(AssMirrorPortalsRound? round)
    {
        if (round is null || round.Sides < 0 || round.Sides >= SidePortals.All.Count || round.Centre < 0 || round.Centre >= CentreFacing.All.Count) return null;
        if (round.FirstLeap == round.SecondLeap || !Enum.IsDefined(round.FirstLeap) || !Enum.IsDefined(round.SecondLeap)) return null;
        static PortalArrow Arrow(bool clockwise) => clockwise ? PortalArrow.Cw : PortalArrow.Ccw;
        return new AssMirrorPortals
        {
            Drawn = new Rolls<AssMirrorPortalsRolls>(new Dictionary<Roll, object>
            {
                [AssMirrorPortalsRolls.Sides] = SidePortals.All[round.Sides],
                [AssMirrorPortalsRolls.Centre] = CentreFacing.All[round.Centre],
                [AssMirrorPortalsRolls.WestArrow] = Arrow(round.WestClockwise),
                [AssMirrorPortalsRolls.CentreArrow] = Arrow(round.CentreClockwise),
                [AssMirrorPortalsRolls.EastArrow] = Arrow(round.EastClockwise),
                [AssMirrorPortalsRolls.Jumps] = new Assigned<JumpTarget>([round.FirstLeap, round.SecondLeap],
                    new Dictionary<PartyRole, JumpTarget> { [round.FirstLeap] = JumpTarget.First, [round.SecondLeap] = JumpTarget.Second }),
            }),
        };
    }
}
