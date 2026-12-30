using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Ass.AssConstants;
using static AnoMech.Scenarios.Ass.Banishment.AssBanishment;

namespace AnoMech.Scenarios.Ass.Banishment;

public sealed class AssBanishmentAi
{
    private static readonly Vector3 WaymarkA = ZelessWaymarks.Single(w => w.Slot == WaymarkSlot.A).Offset;
    private static readonly Vector3 WaymarkC = ZelessWaymarks.Single(w => w.Slot == WaymarkSlot.C).Offset;
    private static readonly Vector3 WaymarkOne = ZelessWaymarks.Single(w => w.Slot == WaymarkSlot.One).Offset;
    private static readonly Vector3 WaymarkThree = ZelessWaymarks.Single(w => w.Slot == WaymarkSlot.Three).Offset;

    private Rolls<AssBanishmentRolls> rolls = null!;
    private SimWorld world = null!;
    private ZelessClock clock = null!;

    public void Run(Rolls<AssBanishmentRolls> rollsParam, SimWorld worldParam, ZelessClock clockParam)
    {
        rolls = rollsParam;
        world = worldParam;
        clock = clockParam;
        var ai = new AiManager(world);
        ai.Move(clock.OnTheRunClock(26.9f), () => ByRole(LinkEndSpot), jitter: 0f);
        ai.MoveOnceShown(clock.OnTheRunClock(RideAt + 0.45f), EveryoneShowsTheirPassage, () => ByRole(FirstWaveSpot), jitter: 0f, maxWait: 2f);
        ai.MoveOnceShown(clock.OnTheRunClock(RiteAt + 0.4f), EveryoneShowsTheirPassage, () => ByRole(SecondWaveSpot), jitter: 0f, maxWait: 2f);
        ai.Move(clock.OnTheRunClock(SecondWaveAt + 0.5f), () => ByRole(FractureSpot));
    }

    private bool EveryoneShowsTheirPassage()
        => world.Party.ActiveMembers().Where(m => m.IsAlive()).All(m => m.ShowsStatus(StatusId.ForbiddenPassageShort));

    private OwnPortal? Own(PartyRole role) => rolls.OwnPortals.TryGet(role, out var own) ? own : null;

    private Vector3? LinkEndSpot(PartyRole role) => Own(role) switch
    {
        var own when own == OwnPortal.NorthCw => rolls.NorthLink.Position,
        var own when own == OwnPortal.SouthCw => rolls.NorthLink.Destination,
        var own when own == OwnPortal.NorthCcw => rolls.SouthLink.Destination,
        var own when own == OwnPortal.SouthCcw => rolls.SouthLink.Position,
        _ => null,
    };

    private Vector3? FirstWaveSpot(PartyRole role) => Own(role) switch
    {
        var own when own == OwnPortal.NorthCw => WaymarkOne,
        var own when own == OwnPortal.SouthCw => WaymarkA,
        var own when own == OwnPortal.NorthCcw => WaymarkC,
        var own when own == OwnPortal.SouthCcw => WaymarkThree,
        _ => null,
    };

    private Vector3? SecondWaveSpot(PartyRole role) => Own(role) switch
    {
        var own when own == OwnPortal.NorthCw => WaymarkA,
        var own when own == OwnPortal.SouthCw => WaymarkOne,
        var own when own == OwnPortal.NorthCcw => WaymarkThree,
        var own when own == OwnPortal.SouthCcw => WaymarkC,
        _ => null,
    };

    private static Vector3? FractureSpot(PartyRole role) => role switch
    {
        PartyRole.MainTank => new Vector3(0f, 0f, -8.5f),
        PartyRole.RegenHealer => new Vector3(-2.5f, 0f, 5f),
        PartyRole.MeleeDpsA => new Vector3(0f, 0f, 4f),
        _ => new Vector3(2.5f, 0f, 5f),
    };

    private static IAiMove ByRole(Func<PartyRole, Vector3?> at)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(role => at(role) is { } p ? new Vector2(p.X, p.Z) : (Vector2?)null).ToArray()).NaturalOrder();
}
