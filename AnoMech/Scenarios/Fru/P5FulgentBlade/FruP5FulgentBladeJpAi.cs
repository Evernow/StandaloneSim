using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios.Fru.P5FulgentBlade;

public sealed class FruP5FulgentBladeJpAi : IScenarioAi<FruP5FulgentBladeState>, IFulgentStrat
{
    public string Name => "JP · Mana";
    public string Group => "JP";

    private readonly FruP5FulgentBladeAi sameAsNa = new();

    public void Run(FruP5FulgentBladeState state, SimWorld world) => sameAsNa.Run(state, world);

    public void Tick(FruP5FulgentBladeState state, SimWorld world, float delta) => sameAsNa.Tick(state, world, delta);

    public Vector3 DodgeSpot(int dodge) => sameAsNa.DodgeSpot(dodge);
    public Vector3 AkhMornSpot(PartyRole role) => sameAsNa.AkhMornSpot(role);
}
