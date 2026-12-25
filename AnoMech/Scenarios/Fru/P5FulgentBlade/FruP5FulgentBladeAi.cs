using System;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios.Fru.P5FulgentBlade;

public sealed class FruP5FulgentBladeAi : IScenarioAi<FruP5FulgentBladeState>, IFulgentStrat
{
    private const float SecondHit = 20.65f;
    private const float ThirdHit = 22.7f;
    private const float FourthHit = 24.75f;
    private const float FifthHit = 26.8f;
    private const float SixthHit = 28.85f;
    private const float SeventhHit = 30.9f;
    private const float AkhMornPicksItsTargets = 34.05f;
    private const float InPlaceBeforeAHit = 0.1f;
    private const float Clumped = 1f;

    public string Name => "Standard";
    public string Group => "NA";

    private FruP5FulgentBladeState state = null!;
    private SeatWalks walks = null!;

    public void Run(FruP5FulgentBladeState stateParam, SimWorld world)
    {
        state = stateParam;
        var noise = new Rng(state.BotPacing).Fork("fru-p5-fulgent-blade-ai");
        walks = new SeatWalks(world);
        foreach (var role in Enum.GetValues<PartyRole>()) LayOutTheWalk(role, walks.For(role, noise.Fork(role.ToString())));
    }

    public void Tick(FruP5FulgentBladeState stateParam, SimWorld world, float delta) => walks.Tick();

    public Vector3 DodgeSpot(int dodge) => state.Around(dodge switch
    {
        0 => new Vector3(-1.9f, 0f, -2.2f),
        1 => new Vector3(-1.3f, 0f, 3.3f),
        2 => new Vector3(3.3f, 0f, 1.3f),
        _ => new Vector3(-0.4f, 0f, -2.6f),
    });

    public Vector3 AkhMornSpot(PartyRole role)
    {
        var outward = Vector3.Normalize(state.Origin);
        var bossLeft = new Vector3(outward.Z, 0f, -outward.X);
        return outward * 5.9f + bossLeft * ((int)role % 2 == 0 ? -4.1f : 4.1f);
    }

    private void LayOutTheWalk(PartyRole role, SeatWalk walk) => walk
        .Leave(0.3f, 2.5f, () => new Vector3(0f, 0f, 5f), 1.7f)
        .Leave(10.7f, 14f, () => state.Origin, 1.4f)
        .Leave(14f, 17.4f, () => DodgeSpot(0), Clumped)
        .Leave(SecondHit + 0.4f, SecondHit + 1.2f, () => DodgeSpot(1), Clumped, inPlaceBy: ThirdHit - InPlaceBeforeAHit)
        .Leave(FourthHit + 0.4f, FourthHit + 1.2f, () => DodgeSpot(2), Clumped, inPlaceBy: FifthHit - InPlaceBeforeAHit)
        .Leave(SixthHit + 0.4f, SixthHit + 1.2f, () => DodgeSpot(3), Clumped, inPlaceBy: SeventhHit - InPlaceBeforeAHit)
        .Leave(31.5f, 33.2f, () => AkhMornSpot(role), 0.85f, inPlaceBy: AkhMornPicksItsTargets - InPlaceBeforeAHit);
}
