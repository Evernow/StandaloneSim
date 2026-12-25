using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using static AnoMech.Scenarios.Fru.P2LightRampant.FruP2LightRampantState;

namespace AnoMech.Scenarios.Fru.P2LightRampant;

public sealed class FruP2LightRampantAi(bool lpdu = false) : FruP2LightRampantMovementAi
{
    public override string Name => lpdu ? "LPDU" : "NA · Conga";
    public override string Group => lpdu ? "EU" : "NA";

    private const float S = 1f / 2.358f;

    private static readonly PartyRole[] WestToEast =
    [
        PartyRole.RegenHealer, PartyRole.ShieldHealer, PartyRole.MainTank, PartyRole.OffTank,
        PartyRole.PhysRangedDps, PartyRole.CasterDps, PartyRole.MeleeDpsA, PartyRole.MeleeDpsB,
    ];

    private static readonly Vector3[] TrailFromTheEastWall =
        [new(19f, 0, 0), new(17.1f, 0, 0), new(14.9f, 0, 0), new(12.1f, 0, 0), new(8.9f, 0, 0.1f), new(7.5f, 0, 1.3f), new(6.9f, 0, 4.7f), new(6.8f, 0, 7.6f), new(6.5f, 0, 11.4f)];
    private static readonly Vector3[] TrailClockwiseFromTheNorth =
        [new(0, 0, -8f), new(1.8f, 0, -7.4f), new(3.9f, 0, -6.4f), new(6.2f, 0, -4.4f), new(7.8f, 0, -0.8f), new(8.1f, 0, 1.4f), new(8.1f, 0, 5.4f), new(7.8f, 0, 8.5f), new(6.7f, 0, 12.9f)];

    protected override void LineUp(AiManager ai)
    {
        foreach (var role in Enum.GetValues<PartyRole>())
        {
            var conga = Conga(role);
            ai.Move(conga.LeavesTheMiddleAt, () => Only(role, conga.Spot));
        }
        if (!lpdu) ai.Move(10.75f, () => ByRole(role => State.BaitsHammer(role) ? null : Diamond(role)), arrivalTime: 12.3f);
    }

    protected override (float From, float To) LeavesForTheTower => lpdu ? (10.6f, 12.9f) : (12.3f, 13.1f);
    protected override (float From, float To) LeavesForTheFirstPuddle => (9.9f, 11.6f);

    protected override Vector3[] PuddleTrail(PartyRole role) => lpdu
        ? Array.ConvertAll(TrailClockwiseFromTheNorth, spot => spot * (role == NorthStarter() ? 1f : -1f))
        : Array.ConvertAll(TrailFromTheEastWall, spot => spot * (State.Index(role) == 6 ? -1f : 1f));

    public override string WhyTower(PartyRole role)
    {
        if (!lpdu) return $"you were {Corners[State.Index(role)]} in the diamond. North and south swap, northwest and northeast swap, and southwest and southeast go straight out. {WhoIsWhereInTheDiamond}";
        var northLine = State.Index(role) < 3;
        var places = Enumerable.Range(northLine ? 0 : 3, 3).Select(State.Slot).ToList();
        return $"the {(northLine ? "north" : "south")} line's three with chains take {(northLine ? "northwest, south and northeast" : "southwest, north and southeast")}, "
               + $"in the order {string.Join(", ", places.Select(Voice.ShortName))}";
    }

    private static readonly string[] Corners = ["northeast", "north", "northwest", "southwest", "south", "southeast"];

    private string WhoIsWhereInTheDiamond
    {
        get
        {
            var moved = State.Slot(5).IsDps() ? State.Slot(2).IsDps() ? "With both hammers on tanks or healers, R1 moves over to the northwest. " : "" : "With both hammers on DPS, OT moves over to the southeast. ";
            return $"{moved}From west to east it was {Names(2, 1, 0)} in the north and {Names(3, 4, 5)} in the south";
        }
    }

    private string Names(params int[] indexes) => string.Join(", ", indexes.Select(State.Slot).Select(Voice.ShortName));

    public override Vector3? DiamondSpot(PartyRole role) => lpdu || State.BaitsHammer(role) ? null : Diamond(role);

    public override bool StacksNorth(PartyRole role) => lpdu && State.BaitsHammer(role) ? role != NorthStarter() : State.NorthGroup(role);

    public override string LineupRule => $"From west to east it's {string.Join(", ", WestToEast.Take(4).Select(Voice.ShortName))} in the north and {string.Join(", ", WestToEast.Skip(4).Select(Voice.ShortName))} in the south.";

    public override string HammerPath(PartyRole role) => lpdu
        ? $"Go just inside the {(role == NorthStarter() ? "north" : "south")} waymark and wait there for the first hit. From then on keep walking clockwise, just inside the waymarks, and don't stop. When the towers go off you should be about a quarter of the way around with three puddles down. Keep going the same way for the fourth, and head out toward the wall for the last one."
        : $"Go to the wall straight {(State.Index(role) == 6 ? "west" : "east")} and wait there for the first hit. From then on keep walking slowly toward the middle and don't stop: the second puddle goes a few steps in from the wall, the third at the waymark. When the towers go off, turn {(State.Index(role) == 6 ? "north" : "south")} for the last two.";

    public override string WhichHammerPath => lpdu
        ? $"With one DPS and one tank or healer, the DPS starts south. Otherwise whoever comes first in {string.Join(", ", WestToEast.Select(Voice.ShortName))} starts north."
        : $"Of the two with hammers, whoever comes first in {string.Join(", ", PuddlePriority.Select(Voice.ShortName))} takes the west side.";

    private PartyRole NorthStarter()
    {
        var baiters = State.HammerBaiters.ToList();
        var supports = baiters.Where(role => !role.IsDps()).ToList();
        return supports.Count == 1 ? supports[0] : baiters.MinBy(role => Array.IndexOf(WestToEast, role));
    }

    private static Vector3 FromSim(float north, float east) => new(east * S, 0, -north * S);

    private static (Vector3 Spot, float LeavesTheMiddleAt) Conga(PartyRole role) => role switch
    {
        PartyRole.RegenHealer => (new(-6.6f, 0, -4.2f), 1f),
        PartyRole.ShieldHealer => (new(-2.6f, 0, -7.2f), 0.8f),
        PartyRole.MainTank => (new(2.7f, 0, -7.15f), 0.6f),
        PartyRole.OffTank => (new(6.35f, 0, -4f), 0.75f),
        PartyRole.PhysRangedDps => (new(-7.1f, 0, 4.3f), 1f),
        PartyRole.CasterDps => (new(-3f, 0, 7.45f), 1.35f),
        PartyRole.MeleeDpsA => (new(2.45f, 0, 7.45f), 1.1f),
        _ => (new(6.45f, 0, 4.4f), 1.35f),
    };

    private static IAiMove Only(PartyRole role, Vector3 spot) => ByRole(r => r == role ? spot : null);

    private Vector3 Diamond(PartyRole role) => State.Index(role) switch
    {
        0 => FromSim(7, 13.7f),
        1 => FromSim(16.1f, 0),
        2 => FromSim(7, -13.7f),
        3 => FromSim(-7, -13.7f),
        4 => FromSim(-16.1f, 0),
        _ => FromSim(-7, 13.7f),
    };

    protected override int PairOctant(PartyRole role) => ClockOctant(role switch
    {
        PartyRole.MainTank => PartyRole.PhysRangedDps,
        PartyRole.OffTank => PartyRole.CasterDps,
        PartyRole.RegenHealer => PartyRole.MeleeDpsA,
        PartyRole.ShieldHealer => PartyRole.MeleeDpsB,
        _ => role,
    });

    protected override int ClockOctant(PartyRole role) => role switch
    {
        PartyRole.MainTank => 0,
        PartyRole.CasterDps => 1,
        PartyRole.OffTank => 2,
        PartyRole.MeleeDpsB => 3,
        PartyRole.ShieldHealer => 4,
        PartyRole.MeleeDpsA => 5,
        PartyRole.RegenHealer => 6,
        _ => 7,
    };
}
