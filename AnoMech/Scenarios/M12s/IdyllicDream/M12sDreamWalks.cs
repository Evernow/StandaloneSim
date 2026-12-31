using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

internal abstract class M12sDreamWalks : M12sWalks
{
    protected M12sDream Dream => Objects.Dream;
    protected IdyllicDreamPlan Plan => State.Plans.IdyllicDream.Tethers();

    protected static bool IsWest(PartyRole role) => role.IsFirstOfItsPair();
    protected static float SideOf(PartyRole role) => IsWest(role) ? -1f : 1f;

    protected Vector3? PositionOf(PartyRole role) => Seat(role) is { } member && member.IsAlive() ? World.Party.StratPosition(member) with { Y = 0f } : null;

    protected int? CopyOf(PartyRole role) => M12sDream.CopyOf(Rolls, role);

    protected int? PlannedFor(PartyRole role) => CopyOf(role) is { } copy ? M12sDreamPlans.LindschratOf(Plan, copy, Rolls.CardinalsHoldStacks) : null;

    protected int? TiedTo(PartyRole role) => Array.IndexOf(Dream.SeenAfter, role) is >= 0 and var place ? place : PlannedFor(role);

    protected void SeeTethers()
    {
        foreach (var (from, to, id) in M12sPassedTethers.On(World))
            if (id == TetherId.Locked && from.BNpcBaseId == BNpcBaseId.Lindschrat && to is ISimPartyMember seat && RingPlaceOf(from.Position) is { } place) Dream.SeenAfter[place] = seat.Role;
    }

    protected static int? RingPlaceOf(Vector3 at) => MathF.Abs(M12sScript.Apart(at, Vector3.Zero) - M12sDream.RingRadius) < 1f ? Direction.Snap(at).Index() : null;

    protected SimCharacter? HolderOf(int place)
        => M12sPassedTethers.On(World).Where(t => t.Id != TetherId.Locked && RingPlaceOf(t.From.Position) == place).Select(t => t.To).FirstOrDefault();

    protected static Vector3 Towards(int place, float away) => At(45f * place, away);
}
