using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Umad.P5Celestriad;
using AnoMech.Scenarios.Umad.P5Exaflares;
using AnoMech.Scenarios.Umad.P5Flood;
using AnoMech.Scenarios.Umad.P5Forsaken;
using AnoMech.Scenarios.Umad.P5Orchestra;

namespace AnoMech.Scenarios.Umad.P5Kefka;

public sealed class UmadP5KefkaAi(string name, string group, bool meleesSplit, bool startsNortheast) : IScenarioAi<UmadP5KefkaState>
{
    private const float PressesAgainAfter = 0.25f;
    private const float FinisherTakes = 6f;
    private const float SameWay = 0.999f;

    public string Name => name;
    public string Group => group;

    private readonly UmadP5FloodAi flood = new();
    private readonly UmadP5OrchestraAi[] orchestras = UmadP5KefkaState.OrchestraParts.Select(_ => new UmadP5OrchestraAi(meleesSplit)).ToArray();
    private readonly UmadP5CelestriadAi celestriad = new();
    private readonly UmadP5ExaflaresAi exaflares = new();
    private readonly UmadP5ForsakenAi forsaken = new(startsNortheast);
    private UmadP5KefkaState state = null!;
    private SimWorld world = null!;
    private SeatWalks walks = null!;
    private Dictionary<PartyRole, Rng> noise = [];

    public IFloodStrat Flood => flood;
    public IOrchestraStrat Orchestra(int round) => orchestras[round];
    public ICelestriadStrat Celestriad => celestriad;
    public IExaflaresStrat Exaflares => exaflares;
    public IForsakenStrat Forsaken => forsaken;

    public void Run(UmadP5KefkaState stateParam, SimWorld worldParam)
    {
        (state, world, walks) = (stateParam, worldParam, new SeatWalks(worldParam));
        var pacing = new Rng(state.BotPacing).Fork("umad-p5-kefka-ai");
        noise = Enum.GetValues<PartyRole>().ToDictionary(role => role, role => pacing.Fork(role.ToString()));
        new UmadP5KefkaTankAi(state, world, pacing.Fork("tanks")).LayOut();

        if (state.Plays(UmadP5Part.UltimaRepeater)) GatherInRoleGroups(-4.8f, -2.2f, -0.3f);
        if (state.Plays(UmadP5Part.Flood)) flood.LayOut(state.Flood, walks);
        if (state.Plays(UmadP5Part.OrchestraOne))
        {
            orchestras[0].LayOut(state.Orchestras[0], walks, world);
            GatherInRoleGroups(46.1f, 48.4f, 49.8f, Everybody.Where(role => !role.IsTank()));
        }
        if (state.Plays(UmadP5Part.Celestriad)) celestriad.LayOut(state.Celestriad, walks);
        if (state.ComesTo(UmadP5Part.Exaflares))
        {
            GatherInRoleGroups(81.2f, 84.4f, 86f, howFarOut: 0.5f);
            GatherInRoleGroups(85f, 87.8f, 90.5f);
        }
        if (state.Plays(UmadP5Part.Exaflares)) exaflares.LayOut(state.Exaflares, walks, world);
        if (state.Plays(UmadP5Part.OrchestraTwo))
        {
            orchestras[1].LayOut(state.Orchestras[1], walks, world);
            GatherInRoleGroups(138.1f, 140.4f, 141.8f, Everybody.Where(role => !role.IsTank()));
            GatherInRoleGroups(145.6f, 146.6f, 147.9f, Everybody.Where(role => role.IsTank()));
        }
        if (state.Plays(UmadP5Part.Forsaken)) forsaken.LayOut(state.Forsaken, walks, world);
        if (!state.Plays(UmadP5Part.Forsaken)) return;
        var press = pacing.Fork("limit break");
        world.Events.Add(state.OnTheRunClock(float.Lerp(193.2f, 200.5f, press.NextSingle() * press.NextSingle())), () => PressTheLimitBreak(UmadP5KefkaHealth.DiesAt - FinisherTakes));
    }

    public void Tick(UmadP5KefkaState stateParam, SimWorld worldParam, float delta)
    {
        for (var round = 0; round < orchestras.Length; round++)
            if (state.Plays(UmadP5KefkaState.OrchestraParts[round])) orchestras[round].Tick();
        if (state.Plays(UmadP5Part.Exaflares)) exaflares.Tick();
        if (state.Plays(UmadP5Part.Forsaken)) forsaken.Tick();
        walks.Tick();
        foreach (var member in world.Party.ActiveMembers().Where(world.Party.StratMoves).ToList())
            if (member.MoveDestination is null && LooksAwayFromHim(member)) member.Face(state.Objects.Kefka);
    }

    private static readonly PartyRole[] Everybody = Enum.GetValues<PartyRole>();

    private void GatherInRoleGroups(float from, float to, float inPlaceBy, IEnumerable<PartyRole>? who = null, float howFarOut = 1f)
    {
        foreach (var role in who ?? Everybody)
            walks.Onward(role, noise[role], state.OnTheRunClock(0f)).Leave(from, to, () => SwingSpot(role) * howFarOut, howFarOut < 1f ? 1.2f : 0.7f, inPlaceBy: inPlaceBy);
    }

    public static Vector3 SwingSpot(PartyRole role) => role switch
    {
        PartyRole.MainTank or PartyRole.OffTank => new Vector3(0f, 0f, -7.1f),
        PartyRole.RegenHealer or PartyRole.ShieldHealer => new Vector3(-4.6f, 0f, 5.2f),
        _ => new Vector3(5.6f, 0f, 5.8f),
    };

    private bool LooksAwayFromHim(SimCharacter member)
        => state.Objects.Kefka is { } kefka && Vector3.Distance(member.Position, kefka.Position) > 0.5f
           && MathF.Cos(member.Rotation - member.Placement().Face(kefka.Position).Rotation) < SameWay;

    private void PressTheLimitBreak(float until)
    {
        CastTarget target = state.Objects.Kefka;
        if (world.Party.UseLimitBreak(state.LimitBreaker, target, mechanic: true) || world.Events.Elapsed + PressesAgainAfter > state.OnTheRunClock(until)) return;
        world.Events.Add(PressesAgainAfter, () => PressTheLimitBreak(until));
    }
}
