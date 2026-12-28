using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P5FulgentBlade;
using AnoMech.Scenarios.Fru.P5ParadiseRegained;

namespace AnoMech.Scenarios.Fru.P5Pandora;

public sealed class FruP5PandoraAi(Func<FruP5ParadiseRegainedMovementAi> paradiseRegained) : IScenarioAi<FruP5PandoraState>
{
    private const float PressesAgainAfter = 0.25f;
    private const float BoxHits = 108.21f;
    private const float FinisherTakes = 5f;
    private const float AkhMornLands = 34.47f;
    private const float StaysWhereAkhMornLeftThem = 0.6f;
    private const float SameWay = 0.999f;

    private readonly FruP5ParadiseRegainedMovementAi strat = paradiseRegained();
    public string Name => strat.Name;
    public string Group => strat.Group;

    private readonly FruP5FulgentBladeAi[] fulgentBlades = FruP5PandoraState.FulgentBladeParts.Select(_ => new FruP5FulgentBladeAi()).ToArray();
    private readonly FruP5ParadiseRegainedMovementAi[] paradisesRegained = FruP5PandoraState.ParadiseRegainedParts.Select(_ => paradiseRegained()).ToArray();
    private FruP5PandoraState state = null!;
    private SimWorld world = null!;
    private SeatWalks walks = null!;
    private FruP5PandoraTankAi tanks = null!;
    private Dictionary<PartyRole, Rng> noise = [];
    private Dictionary<PartyRole, Vector3> places = [];

    public IFulgentStrat FulgentBlade(int round) => fulgentBlades[round];
    public IParadiseStrat ParadiseRegained(int round) => paradisesRegained[round];

    public void Run(FruP5PandoraState stateParam, SimWorld worldParam)
    {
        (state, world, walks) = (stateParam, worldParam, new SeatWalks(worldParam));
        var pacing = new Rng(state.BotPacing).Fork("fru-p5-pandora-ai");
        noise = Enum.GetValues<PartyRole>().ToDictionary(role => role, role => pacing.Fork(role.ToString()));
        places = [];
        tanks = new FruP5PandoraTankAi(state, world, pacing.Fork("tanks"));
        tanks.LayOut();

        if (FruP5PandoraState.FulgentBladeParts.Contains(state.First)) WalkTo(InLineWithHer, 0f, state.OpensThePhase ? LeavesOnceFree : role => noise[role].NextSingle(0.3f, 2.5f));
        FulgentBladeWalks(0);
        if (Follows(P5Practice.ParadiseRegainedOne))
        {
            WalkInAfterAkhMorn(0, 0.9f);
            MeleeStepRoundHer(40.3f, 43.6f, 0.75f);
        }
        ParadiseRegainedWalks(0);
        if (state.Plays(P5Practice.PandorasBox))
        {
            LineUpAfterTheStrikes(0, Follows(P5Practice.PandorasBox));
            MeleeStepRoundHer(97.5f, 105f, 0.85f, comesBack: true);
            MeleeStepRoundHer(108.5f, 117f, 0.85f, comesBack: true);
            SomeShiftInLine(98f, 121f, 0.35f);
            var press = pacing.Fork("tank").NextSingle(102.6f, 105.8f);
            world.Events.Add(state.OnTheRunClock(press), () => Press(state.TankLimitBreaker, () => default, BoxHits));
        }
        FulgentBladeWalks(1);
        if (Follows(P5Practice.ParadiseRegainedTwo))
        {
            WalkInAfterAkhMorn(1, 0.9f);
            MeleeStepRoundHer(152.5f, 160f, 0.9f);
        }
        ParadiseRegainedWalks(1);
        if (Follows(P5Practice.FulgentBladeThree)) LineUpAfterTheStrikes(1, true);
        FulgentBladeWalks(2);
        if (state.Plays(P5Practice.ParadiseLost))
        {
            WalkInAfterAkhMorn(2, 1.06f);
            MeleeStepRoundHer(247.5f, 256.5f, 0.45f);
            var press = pacing.Fork("melee").NextSingle(259.5f, 261.5f);
            world.Events.Add(state.OnTheRunClock(press), () => Press(state.MeleeLimitBreaker, () => state.Objects.Pandora, FruP5PandoraHealth.DiesAt - FinisherTakes));
        }
    }

    public void Tick(FruP5PandoraState stateParam, SimWorld worldParam, float delta)
    {
        tanks.Tick();
        walks.Tick();
        foreach (var member in world.Party.ActiveMembers().Where(world.Party.StratMoves).ToList())
            if (member.MoveDestination is null && LooksAwayFromHer(member)) member.Face(state.Objects.Pandora);
    }

    private bool LooksAwayFromHer(SimCharacter member)
        => state.Objects.Pandora is { } pandora
           && MathF.Cos(member.Rotation - member.Placement().Face(pandora.Position).Rotation) < SameWay;

    private bool Follows(P5Practice part) => state.Plays(part) && part != state.First;

    private void FulgentBladeWalks(int round)
    {
        if (state.Plays(FruP5PandoraState.FulgentBladeParts[round])) fulgentBlades[round].LayOut(state.FulgentBlades[round], walks);
    }

    private void ParadiseRegainedWalks(int round)
    {
        if (state.Plays(FruP5PandoraState.PolarizingStrikesParts[round])) paradisesRegained[round].LayOut(state.ParadisesRegained[round], walks, world, tanks.Has, () => state.Objects.Pandora);
    }

    private SeatWalk Walk(PartyRole role, float startsAt) => walks.Onward(role, noise[role], startsAt);

    private void WalkTo(Func<PartyRole, Vector3> spot, float startsAt, Func<PartyRole, float> leavesAt, Func<PartyRole, Vector3>? roundHer = null)
    {
        var spots = noise.Keys.ToDictionary(role => role, spot);
        foreach (var (role, place) in spots)
        {
            places[role] = place;
            var (walk, leaves) = (Walk(role, startsAt), leavesAt(role));
            if (!role.IsTank())
            {
                walk.Leave(leaves, leaves, () => place);
                continue;
            }
            bool GoesToHerFront() => role == PartyRole.MainTank || tanks.Has(role);
            Vector3 There() => GoesToHerFront() ? spots[PartyRole.MainTank] : place;
            if (roundHer is null)
            {
                walk.Leave(leaves, leaves, There);
                continue;
            }
            var aside = SeatWalk.Somewhere(noise[role], 0.6f);
            walk.Leave(leaves, leaves, () => GoesToHerFront() ? roundHer(role) + aside : place).Then(There);
        }
    }

    private void LineUpAfterTheStrikes(int round, bool strikesPlayed)
        => WalkTo(InLineWithHer, state.ParadisesRegained[round].StartsAt + state.ParadisesRegained[round].EchoAt(3), role => LeavesAfterTheStrikes(role, strikesPlayed && paradisesRegained[round].SkipsTheLastGapAs(role)), strikesPlayed ? paradisesRegained[round].BesideHer : null);

    private void WalkInAfterAkhMorn(int round, float howFarOut)
        => WalkTo(role => OnTheirSide(role, round, howFarOut), state.FulgentBlades[round].StartsAt + AkhMornLands, LeavesAfterAkhMorn);

    private float LeavesOnceFree(PartyRole role) => role switch
    {
        PartyRole.MainTank => noise[role].NextSingle(0.1f, 0.8f),
        PartyRole.OffTank or PartyRole.MeleeDpsA or PartyRole.MeleeDpsB => noise[role].NextSingle(0.1f, 1.4f),
        _ => noise[role].NextSingle(0.4f, 2.4f),
    };

    private float LeavesAfterTheStrikes(PartyRole role, bool alreadyOnTheWay) => role switch
    {
        _ when alreadyOnTheWay => noise[role].NextSingle(0f, 0.3f),
        PartyRole.MainTank => noise[role].NextSingle(0.2f, 1.3f),
        PartyRole.RegenHealer or PartyRole.ShieldHealer => noise[role].NextSingle(0.4f, 5.4f),
        PartyRole.CasterDps => noise[role].NextSingle(0.3f, 4.4f),
        _ => noise[role].NextSingle(0.3f, 3.8f),
    };

    private float LeavesAfterAkhMorn(PartyRole role)
    {
        var (first, last) = role switch
        {
            PartyRole.MainTank => (0.8f, 3.4f),
            PartyRole.OffTank => (0.7f, 6f),
            PartyRole.PhysRangedDps => (1.3f, 6.4f),
            PartyRole.CasterDps => (1.7f, 7.2f),
            _ => (1.2f, 5.4f),
        };
        return float.Lerp(first, last, MathF.Pow(noise[role].NextSingle(), 2f));
    }

    private void MeleeStepRoundHer(float from, float to, float chance, bool comesBack = false)
    {
        foreach (var role in new[] { PartyRole.MeleeDpsA, PartyRole.MeleeDpsB })
        {
            var pace = noise[role];
            if (pace.NextSingle() > chance) continue;
            var (stood, turn, goes) = (places[role], pace.NextSingle(0.5f, comesBack ? 1.15f : 1.6f), pace.NextSingle(from, to));
            var (oneWay, theOther) = (Turned(stood, turn), Turned(stood, -turn));
            var place = oneWay.Z > theOther.Z ? oneWay : theOther;
            var walk = Walk(role, state.OnTheRunClock(0f)).Leave(goes, goes, () => place);
            if (comesBack) walk.Leave(goes + 1.8f, goes + 4.5f, () => stood, 0.5f);
            else places[role] = place;
        }
    }

    private void SomeShiftInLine(float from, float to, float chance)
    {
        foreach (var role in new[] { PartyRole.RegenHealer, PartyRole.ShieldHealer, PartyRole.PhysRangedDps, PartyRole.CasterDps })
        {
            if (noise[role].NextSingle() > chance) continue;
            var place = InLineWithHer(role);
            Walk(role, state.OnTheRunClock(0f)).Leave(from, to, () => place);
        }
    }

    private Vector3 InLineWithHer(PartyRole role)
    {
        var (near, far) = role switch
        {
            PartyRole.MainTank => (-3f, -6.5f),
            PartyRole.OffTank => (3f, 6.5f),
            PartyRole.PhysRangedDps => (4.7f, 7.9f),
            _ => (4f, 7.5f),
        };
        return new Vector3(noise[role].NextSingle(-0.7f, 0.7f), 0f, noise[role].NextSingle(near, far));
    }

    private Vector3 OnTheirSide(PartyRole role, int round, float howFarOut)
    {
        if (role == PartyRole.MainTank)
        {
            var stays = noise[role].NextSingle() < StaysWhereAkhMornLeftThem;
            return (stays ? FruP5FulgentBladeAi.AkhMornSpot(state.FulgentBlades[round], role) * 0.8f : new Vector3(0f, 0f, -5.6f)) + SeatWalk.Somewhere(noise[role], 1.2f);
        }
        var outward = Vector3.Normalize(state.FulgentBlades[round].Origin);
        var across = new Vector3(outward.Z, 0f, -outward.X) * ((int)role % 2 == 0 ? -1f : 1f);
        var (aside, away) = role switch
        {
            PartyRole.OffTank => (1.6f, 3.8f),
            PartyRole.RegenHealer or PartyRole.ShieldHealer => (1.9f, 4.5f),
            PartyRole.MeleeDpsA or PartyRole.MeleeDpsB => (3.2f, 4.5f),
            PartyRole.PhysRangedDps => (2.6f, 5.6f),
            _ => (3.2f, 5f),
        };
        return (outward * away + across * aside) * howFarOut + SeatWalk.Somewhere(noise[role], 1.9f);
    }

    private static Vector3 Turned(Vector3 place, float turn) => Vector3.Transform(place, Matrix4x4.CreateRotationY(turn));

    private void Press(PartyRole role, Func<CastTarget> target, float until)
    {
        if (world.Party.UseLimitBreak(role, target(), mechanic: true) || world.Events.Elapsed + PressesAgainAfter > state.OnTheRunClock(until)) return;
        world.Events.Add(PressesAgainAfter, () => Press(role, target, until));
    }
}
