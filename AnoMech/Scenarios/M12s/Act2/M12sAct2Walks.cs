using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

internal sealed class M12sAct2Walks(M12sRegion region) : M12sWalks
{
    private const float AtTheWall = 8.1f, OutOfTheRing = 14.1f, GivesUpAfter = 6.5f, SoonestBreak = 1.5f;

    private readonly Dictionary<int, SimEnemy> chainTowers = [];
    private readonly HashSet<int> glowing = [], wentOff = [];
    private readonly Dictionary<PartyRole, float> besideEachOther = [];
    private M12sRoundTheRing round = null!;

    public override void Prepare(Rng pace)
    {
        round = new M12sRoundTheRing(Rolls, () => Now, number => !chainTowers.ContainsKey(number));
        var side = pace.NextSingle() < 0.5f ? -1f : 1f;
        foreach (var (first, second) in new[] { (PartyRole.MainTank, PartyRole.OffTank), (PartyRole.MeleeDpsA, PartyRole.MeleeDpsB) })
            (besideEachOther[first], besideEachOther[second]) = (side, -side);
    }

    public override void Tick()
    {
        var number = M12sCoil.Places.LastOrDefault(n => Now >= M12sCoil.ChainedAt(n) + SoonestBreak);
        if (number == 0) return;
        foreach (var vessel in World.Children.OfType<SimEnemy>().Where(e => e.BNpcBaseId == BNpcBaseId.BloodVessel && !chainTowers.ContainsValue(e)))
        {
            if (M12sScript.Apart(vessel.Position, Vector3.Zero) < 0.05f || M12sCoil.Places.Any(p => M12sScript.Apart(vessel.Position, M12sCoil.Blob(Rolls, p)) < 0.05f)) continue;
            chainTowers.TryAdd(number, vessel);
        }
        foreach (var (at, tower) in chainTowers)
        {
            if (tower.IsCasting) glowing.Add(at);
            else if (glowing.Contains(at)) wentOff.Add(at);
        }
    }

    public override void LayOut(SeatWalk walk, PartyRole role, Rng pace)
    {
        var (number, alpha) = (Rolls.InLine(role), Rolls.Alphas.Contains(role));
        var isInTheWay = alpha && number <= 2 && round.LeadsPastTheNextExit(number);
        var runsPast = isInTheWay && pace.NextSingle() < (region == M12sRegion.Jp ? 0.41f : 0.58f);
        walk.From(State.OnTheRunClock(0f), pace, round.Way(runsPast));
        BeforeTheCoil(walk, role, pace);
        if (alpha && (runsPast || !isInTheWay)) Sprint(walk, number, runsPast, pace);
        if (alpha && number <= 2) ChainThenBlob(walk, number, pace);
        else if (alpha) BlobThenChain(walk, number, pace);
        else if (number <= 2) ChainThenTower(walk, number, pace);
        else TowerThenChain(walk, role, number, pace);
        AfterTheCoil(walk, role, pace);
    }

    private void BeforeTheCoil(SeatWalk walk, PartyRole role, Rng pace)
    {
        var side = besideEachOther.GetValueOrDefault(role);
        var rest = role switch
        {
            PartyRole.MainTank => Spot(1.7f * side, -2.6f),
            PartyRole.OffTank => Spot(1.7f * side, -2.4f),
            PartyRole.MeleeDpsA or PartyRole.MeleeDpsB => Spot(1.2f * side, -0.9f),
            PartyRole.PhysRangedDps => Spot(-0.2f, 0.3f),
            _ => Spot(0f, 0f),
        };
        walk.Leave(98.2f, 100.5f, () => rest, role.IsTank() ? 0.8f : role.IsHealer() || role == PartyRole.CasterDps ? 0.4f : 0.6f);

        var first = M12sCoil.Blob(Rolls, 1);
        var across = Vector3.Normalize(new Vector3(first.X * MathF.Sign(first.Z), 0f, -MathF.Abs(first.X)));
        var away = role switch
        {
            PartyRole.MainTank or PartyRole.OffTank => pace.NextSingle(3.2f, 4.1f),
            PartyRole.MeleeDpsA or PartyRole.MeleeDpsB => pace.NextSingle(2.3f, 3.4f),
            PartyRole.PhysRangedDps => pace.NextSingle(2.2f, 3f) * (pace.NextSingle() < 0.5f ? 1f : -1f),
            _ => pace.NextSingle(0f, 1f),
        };
        walk.Leave(116.1f, 117.2f, () => across * away, 0.4f, inPlaceBy: 118.1f, notBefore: 116f);
        walk.Leave(121.3f, 123.6f, () => rest * 0.6f, 0.4f);
        walk.Rest(125.5f);
    }

    private void Sprint(SeatWalk walk, int number, bool runsPast, Rng pace)
    {
        var share = (region, number <= 2) switch
        {
            (M12sRegion.Na, true) => 0.32f,
            (M12sRegion.Na, _) => 0.28f,
            (M12sRegion.Eu, true) => 0.26f,
            (M12sRegion.Eu, _) => 0.22f,
            (_, true) => 0.25f,
            _ => 0.23f,
        };
        if (!runsPast && pace.NextSingle() >= share) return;
        walk.PressesSprint(M12sCoil.ChainedAt(number) + Drawn(pace, (runsPast, number <= 2) switch
        {
            (true, _) => [(0f, -3.3f), (0.25f, -1.2f), (0.5f, 0.7f), (0.75f, 2.7f), (1f, 3f)],
            (_, true) => [(0f, -4.5f), (0.1f, -3f), (0.25f, -1.7f), (0.5f, -0.2f), (0.75f, 1.5f), (0.9f, 4.8f), (1f, 7f)],
            _ => [(0f, -3f), (0.1f, -2.2f), (0.25f, -1.2f), (0.5f, -0.2f), (0.75f, 0.9f), (0.9f, 1.8f), (1f, 2.5f)],
        }));
    }

    private void ChainThenBlob(SeatWalk walk, int number, Rng pace)
    {
        LeaveByTheGap(walk, number, pace, 0.6f, 0.9f);
        var blob = M12sCoil.Blob(Rolls, number + 2);
        walk.Once(() => chainTowers.ContainsKey(number), 0.1f, 0.7f, () => blob - Vector3.Normalize(blob) * 1.2f, 0.4f, atTheLatest: M12sCoil.ChainedAt(number) + GivesUpAfter);
    }

    private void BlobThenChain(SeatWalk walk, int number, Rng pace)
    {
        var (blob, goesOff) = (M12sCoil.Blob(Rolls, number - 2), M12sCoil.BlobTowerAt(number - 2) + 2.99f);
        (float, float)[] sets = (region, number) switch
        {
            (M12sRegion.Jp, 3) => [(0f, 130.75f), (0.1f, 130.85f), (0.25f, 131.25f), (0.5f, 132.55f), (0.75f, 135.1f), (0.9f, 138.1f), (1f, 139.3f)],
            (M12sRegion.Jp, _) => [(0f, 130.75f), (0.1f, 130.85f), (0.25f, 131.55f), (0.5f, 132.95f), (0.75f, 135.5f), (0.9f, 142f), (1f, 144.3f)],
            (_, 3) => [(0f, 130.75f), (0.1f, 130.8f), (0.25f, 130.95f), (0.5f, 131.95f), (0.75f, 133.4f), (0.9f, 135.2f), (1f, 138f)],
            _ => [(0f, 130.75f), (0.1f, 130.8f), (0.25f, 131.2f), (0.5f, 132.35f), (0.75f, 133.8f), (0.9f, 137f), (1f, 141f)],
        };
        var at = Drawn(pace, sets);
        walk.Leave(at, at, () => blob * (region == M12sRegion.Jp ? 0.83f : 0.92f), 0.5f);
        walk.Leave(goesOff + 0.8f, goesOff + 1.3f, () => Vector3.Zero, 0.3f);
        LeaveByTheGap(walk, number, pace, number == 3 ? 0.65f : 0.55f, number == 3 ? 1.05f : 0.9f);
        walk.Once(() => chainTowers.ContainsKey(number), 0.4f, 1.6f, OutsideOf(M12sCoil.LeavesByTurn(number), pace), 0f, atTheLatest: M12sCoil.ChainedAt(number) + GivesUpAfter);
    }

    private void ChainThenTower(SeatWalk walk, int number, Rng pace)
    {
        ToTheWall(walk, number);
        SoakTheChainTower(walk, number + 2, 0.6f);
        if (number == 1 && pace.NextSingle() < 0.25f)
        {
            walk.Once(() => wentOff.Contains(3), 1f, 1.6f, () => Vector3.Zero, 0.3f);
            LeaveForGood(walk, 7, 160.7f, 161.4f, pace);
        }
        else if (number == 1) LeaveForGood(walk, 6, 156.9f, 157.3f, pace);
        else LeaveForGood(walk, 7, 161.8f, 162.2f, pace);
    }

    private void TowerThenChain(SeatWalk walk, PartyRole role, int number, Rng pace)
    {
        SoakTheChainTower(walk, number - 2, 0.7f);
        walk.Once(() => wentOff.Contains(number - 2), 0.8f, 1.2f, () => Vector3.Zero, 0.3f, atTheLatest: M12sCoil.ChainedAt(number) + 0.5f);
        ToTheWall(walk, number);
        var waits = number == 4 ? role.IsTank() || role.IsMelee() ? 0.71f : 0.82f : role.IsTank() || role.IsMelee() ? 0.36f : 0.21f;
        if (pace.NextSingle() < waits) LeaveForGood(walk, 7, 160.8f, 161.4f, pace);
        else if (number == 3) LeaveForGood(walk, 6, 156.2f, 156.7f, pace);
        else LeaveForGood(walk, 6, 157f, 157.4f, pace);
    }

    private void LeaveByTheGap(SeatWalk walk, int number, Rng pace, float from, float to)
    {
        var (gap, beside) = (M12sCoil.Gap(Rolls, M12sCoil.LeavesByTurn(number)).Index() * 45f, pace.NextSingle(-1.3f, 1.3f));
        walk.Leave(M12sCoil.ChainedAt(number) + from, M12sCoil.ChainedAt(number) + to, () => At(gap, OutOfTheRing, beside));
    }

    private void ToTheWall(SeatWalk walk, int number)
    {
        var opposite = M12sCoil.Gap(Rolls, M12sCoil.LeavesByTurn(number)).Flip().Index() * 45f;
        walk.Leave(M12sCoil.ChainedAt(number) + 0.8f, M12sCoil.ChainedAt(number) + (number <= 2 ? 1.1f : 1.3f), () => At(opposite, AtTheWall), 0.5f);
        walk.Once(() => chainTowers.ContainsKey(number), 0.6f, 1.2f, () => Vector3.Zero, 0.3f, atTheLatest: M12sCoil.ChainedAt(number) + GivesUpAfter);
    }

    private void SoakTheChainTower(SeatWalk walk, int tower, float reactsFrom)
        => walk.Once(() => chainTowers.ContainsKey(tower), reactsFrom, reactsFrom + 0.5f, () => InTheTower(tower), 0.4f, atTheLatest: M12sCoil.ChainedAt(tower) + GivesUpAfter);

    private Vector3 InTheTower(int tower)
    {
        if (!chainTowers.TryGetValue(tower, out var vessel)) return Vector3.Zero;
        var at = vessel.Position with { Y = 0f };
        return at - (at.Length() > 1.1f ? Vector3.Normalize(at) * 1.1f : at);
    }

    private void LeaveForGood(SeatWalk walk, int turn, float from, float to, Rng pace) => walk.Leave(from, to, OutsideOf(turn, pace));

    private Func<Vector3> OutsideOf(int turn, Rng pace)
    {
        var gap = M12sCoil.Gap(Rolls, turn).Index() * 45f;
        var sideways = gap is 0f or 180f ? pace.NextSingle(8.5f, 12f) : pace.NextSingle(0f, 6f);
        var away = gap is 0f or 180f ? pace.NextSingle(12f, 13.2f) : pace.NextSingle(15f, 17.3f);
        var side = pace.NextSingle() < 0.5f ? -1f : 1f;
        return () => At(gap, away, side * sideways);
    }

    private void AfterTheCoil(SeatWalk walk, PartyRole role, Rng pace)
    {
        var late = role switch
        {
            PartyRole.MainTank or PartyRole.OffTank => 0f,
            PartyRole.MeleeDpsA or PartyRole.MeleeDpsB or PartyRole.PhysRangedDps => 0.5f,
            PartyRole.CasterDps => 1.7f,
            _ => 1f,
        };
        var back = late + Drawn(pace, [(0f, 166.7f), (0.1f, 166.9f), (0.5f, 167.8f), (0.9f, 169.3f), (1f, 169.8f)]);
        var side = besideEachOther.GetValueOrDefault(role);
        walk.Leave(back, back, () => role switch
        {
            PartyRole.MainTank => Spot(1.7f * side, -4.6f),
            PartyRole.OffTank => Spot(1.7f * side, -4.9f),
            PartyRole.MeleeDpsA or PartyRole.MeleeDpsB => Spot(1.2f * side, -2.4f),
            PartyRole.RegenHealer => Spot(-0.6f, -0.6f),
            PartyRole.ShieldHealer => Spot(0f, -0.4f),
            PartyRole.PhysRangedDps => Spot(-0.2f, 0.5f),
            _ => Spot(0.1f, 0f),
        }, 0.7f);
        if (region == M12sRegion.Jp && role.IsTank()) walk.Leave(182f, 185f, () => Spot(role == PartyRole.MainTank ? -1.7f : 1.9f, -4.5f), 0.6f);
    }
}
