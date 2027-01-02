using System;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios.Ucob.P5Exaflares;

public sealed class UcobP5ExaflaresAi : IScenarioAi<UcobP5ExaflaresState>
{
    public string Name => "Dodge";

    private const float BossHitbox = 4.2f;

    private static readonly float[] TankBearings = [-8f, 8f];
    private static readonly float[] PartyBearings = [150f, 162f, 174f, 186f, 198f, 210f];

    public void Run(UcobP5ExaflaresState state, SimWorld world)
    {
        new AiManager(world).Move(0f, TanksNorthPartySouthOfTheBoss);
        _ = new ExaflareDodge(state, world);
    }

    private static IAiMove TanksNorthPartySouthOfTheBoss()
    {
        var spots = new Vector2?[8];
        spots[(int)PartyRole.MainTank] = OnBossHitbox(TankBearings[0]);
        spots[(int)PartyRole.OffTank] = OnBossHitbox(TankBearings[1]);
        for (var i = 0; i < PartyBearings.Length; i++)
            spots[(int)PartyRole.RegenHealer + i] = OnBossHitbox(PartyBearings[i]);
        return AiMove.Create(spots).NaturalOrder();
    }

    private static Vector2 OnBossHitbox(float bearingDegrees)
    {
        var radians = bearingDegrees * MathF.PI / 180f;
        return new Vector2(MathF.Sin(radians), -MathF.Cos(radians)) * BossHitbox;
    }
}
