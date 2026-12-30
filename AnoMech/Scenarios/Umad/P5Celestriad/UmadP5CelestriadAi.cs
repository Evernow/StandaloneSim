using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios.Fru;

namespace AnoMech.Scenarios.Umad.P5Celestriad;

public sealed class UmadP5CelestriadAi : ICelestriadStrat
{
    private const float InnerHalf = -1.85f;
    private const float OuterHalf = 1.8f;
    private const float BesideTheirPartner = 0.45f;
    private const float LooselyAroundTheBoss = 1.8f;

    private UmadP5CelestriadState state = null!;

    internal void LayOut(UmadP5CelestriadState stateParam, SeatWalks walks)
    {
        state = stateParam;
        var noise = new Rng(state.BotPacing).Fork("umad-p5-celestriad-ai");
        foreach (var role in Enum.GetValues<PartyRole>()) LayOutTheWalk(role, walks.Onward(role, noise.Fork(role.ToString()), state.StartsAt));
    }

    public CelestriadTower TowerOf(PartyRole role, int set)
    {
        var element = state.ElementForSet(role, set);
        var lit = state.SetActiveTowers[set].Select(tower => state.AllTowers[tower]).Where(tower => tower.Element == element).ToList();
        return IsFree(role) ? lit[^1] : lit[0];
    }

    public Vector3 HalfOf(PartyRole role, int set, bool outer) => InTheTower(role, set, outer ? OuterHalf : InnerHalf);

    private bool IsFree(PartyRole role) => state.PlayerDebuffElement[role] is null;

    private void LayOutTheWalk(PartyRole role, SeatWalk walk)
    {
        walk.Leave(0.5f, 3f, () => AroundTheBoss(role), LooselyAroundTheBoss)
            .Leave(9.55f, 10.6f, () => InTheTower(role, 0, InnerHalf), BesideTheirPartner, inPlaceBy: 14f);
        if (IsEarth(0)) walk.Leave(12f, 13.4f, () => InTheTower(role, 0, OuterHalf), BesideTheirPartner);
        walk.Leave(16.2f, 17.7f, () => InTheTower(role, 1, InnerHalf), BesideTheirPartner, inPlaceBy: 20.5f)
            .Leave(22.4f, 23.9f, () => InTheTower(role, 2, InnerHalf), BesideTheirPartner, inPlaceBy: 26.4f);
        if (IsEarth(2)) walk.Leave(24.7f, 25.9f, () => InTheTower(role, 2, OuterHalf), BesideTheirPartner, inPlaceBy: 26.7f);
    }

    private bool IsEarth(int set) => state.AeroVariant[set] == CatastrophicChoice.Earth;

    private Vector3 InTheTower(PartyRole role, int set, float awayFromTheBoss)
    {
        var tower = TowerOf(role, set).Position;
        return tower + Vector3.Normalize(tower) * awayFromTheBoss;
    }

    private static Vector3 AroundTheBoss(PartyRole role) => role switch
    {
        PartyRole.MainTank or PartyRole.OffTank => new Vector3(0f, 0f, -4f),
        PartyRole.RegenHealer or PartyRole.ShieldHealer => new Vector3(-1.6f, 0f, 2.7f),
        PartyRole.CasterDps => new Vector3(2.1f, 0f, 4.1f),
        _ => new Vector3(1f, 0f, 4.3f),
    };
}
