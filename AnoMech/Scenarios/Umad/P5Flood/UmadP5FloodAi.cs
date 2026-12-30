using System;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios.Fru;

namespace AnoMech.Scenarios.Umad.P5Flood;

public sealed class UmadP5FloodAi : IFloodStrat
{
    private const float ThirdWave = 9.19f;
    private const float FourthWave = 10.21f;
    private const float InPlaceBeforeAWave = 0.15f;
    private const float PartyStandsWithin = 0.7f;
    private const float Clumped = 0.9f;
    private const float StrungOut = 1.4f;

    private UmadP5FloodState state = null!;

    internal void LayOut(UmadP5FloodState stateParam, SeatWalks walks)
    {
        state = stateParam;
        var noise = new Rng(state.BotPacing).Fork("umad-p5-flood-ai");
        var party = SeatWalk.Somewhere(noise.Fork("party"), PartyStandsWithin);
        foreach (var role in Enum.GetValues<PartyRole>()) TurnWithTheParty(walks.Onward(role, noise.Fork(role.ToString()), state.StartsAt), party);
    }

    private void TurnWithTheParty(SeatWalk walk, Vector3 party) => walk
        .Leave(2.7f, 4.6f, () => QuarterTurnsOn(0f, 3.4f) + party, Clumped, inPlaceBy: 5.8f)
        .Leave(7.85f, 8.3f, () => QuarterTurnsOn(1.1f, 2.9f), StrungOut, inPlaceBy: ThirdWave - InPlaceBeforeAWave)
        .Leave(9f, 9.4f, () => QuarterTurnsOn(1.95f, 3.7f), StrungOut, inPlaceBy: FourthWave - InPlaceBeforeAWave);

    public Vector3 PartySpot(int wave) => wave switch
    {
        < 2 => QuarterTurnsOn(0f, 3.4f),
        2 => QuarterTurnsOn(1f, 3.4f),
        _ => QuarterTurnsOn(2f, 3.6f),
    };

    private Vector3 QuarterTurnsOn(float turns, float fromTheMiddle)
    {
        var clockwise = (state.StartQuadrant + (state.RotationClockwise ? turns : -turns)) * MathF.PI / 2f;
        return new Vector3(MathF.Sin(clockwise), 0f, -MathF.Cos(clockwise)) * fromTheMiddle;
    }
}
