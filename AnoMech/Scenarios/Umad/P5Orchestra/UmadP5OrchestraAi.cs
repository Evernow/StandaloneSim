using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru;
using static AnoMech.Scenarios.Umad.UmadConstants;

namespace AnoMech.Scenarios.Umad.P5Orchestra;

public interface IOrchestraStrat
{
    Vector3 FirstSpot(PartyRole role);
    Vector3 SecondSpot(PartyRole role);
    Vector3 LastSpot(PartyRole role);
}

public sealed class UmadP5OrchestraAi(bool meleesSplit) : IOrchestraStrat
{
    private const float HolyShowsFor = 2.6f;
    private const float NearKefka = 6f;
    private const float FarFromKefka = 14.4f;
    private const float GapBetweenThem = 74f;
    private const float AllSouth = 12.8f;
    private const float Degrees = MathF.PI / 180f;

    private static readonly PartyRole[] Holies = [.. PerRole.All.Where(r => r.TakesHoly())];

    private readonly HashSet<PartyRole> tookHoly = [];
    private readonly HashSet<PartyRole> deadBeforeTheSecondHolies = [];
    private readonly Dictionary<PartyRole, bool> flareSide = [];
    private PartyRole? hasFlare;
    private UmadP5OrchestraState state = null!;
    private SimWorld world = null!;

    internal void LayOut(UmadP5OrchestraState stateParam, SeatWalks walks, SimWorld worldParam)
    {
        (state, world) = (stateParam, worldParam);
        tookHoly.Clear();
        deadBeforeTheSecondHolies.Clear();
        hasFlare = null;
        var noise = new Rng(state.BotPacing).Fork("umad-p5-orchestra-ai");
        foreach (var role in Enum.GetValues<PartyRole>())
        {
            var own = noise.Fork(role.ToString());
            var walk = walks.Onward(role, own, state.StartsAt);
            if (role.TakesHoly()) SpreadForTheHolies(role, walk, own);
            else ShareTheFlares(role, walk, own);
        }
    }

    public void Tick()
    {
        var elapsed = world.Events.Elapsed - state.StartsAt;
        if (elapsed is < UmadP5Orchestra.FirstHitAt or > UmadP5Orchestra.FirstHitAt + HolyShowsFor) return;
        foreach (var role in Holies)
        {
            if (world.Party.Get(role)?.ShowsStatus(StatusId.MagicVulnerabilityUp) == true) tookHoly.Add(role);
            if (elapsed < UmadP5Orchestra.SecondHitAt && world.Party.Get(role)?.IsAlive() != true) deadBeforeTheSecondHolies.Add(role);
        }
    }

    private void SpreadForTheHolies(PartyRole role, SeatWalk walk, Rng own)
    {
        var (near, wide) = (own.NextSingle(-0.5f, 0.6f), own.NextSingle(-1.4f, 1.6f));
        walk.Leave(-1.6f, 2.6f, () => FirstSpot(role), 0.5f, inPlaceBy: 6.9f)
            .Once(() => tookHoly.Count > 0, 0.4f, 1.5f, () => SecondSpot(role, near, wide), 0.2f, notBefore: UmadP5Orchestra.FirstHitAt, atTheLatest: UmadP5Orchestra.FirstHitAt + 1.7f)
            .Leave(11.1f, 12.3f, () => LastSpot(role), 2.2f, inPlaceBy: UmadP5Orchestra.MarksGoOffAt - 0.5f, notBefore: UmadP5Orchestra.SecondHitAt + 0.15f);
    }

    private void ShareTheFlares(PartyRole role, SeatWalk walk, Rng own)
    {
        flareSide[role] = own.NextSingle() < 0.65f;
        walk.Leave(-1.6f, 3f, () => FirstSpot(role), 0.4f, inPlaceBy: 6.9f)
            .Leave(8f, 9.1f, () => new Vector3(0f, 0f, -9.2f), 0.5f, inPlaceBy: 10.2f)
            .Leave(10.75f, 11.3f, () => LastSpot(role), 0.3f, notBefore: UmadP5Orchestra.SecondHitAt + 0.15f)
            .Leave(14.8f, 16.6f, () => HasTheFlare(role) ? BesideTheOtherTank(role) : new Vector3(0f, 0f, -7.1f), 0.5f);
    }

    public Vector3 FirstSpot(PartyRole role) => role switch
    {
        PartyRole.MainTank => new Vector3(-3.5f, 0f, -8.8f),
        PartyRole.OffTank => new Vector3(3.5f, 0f, -8.8f),
        PartyRole.RegenHealer => meleesSplit ? new Vector3(-3.9f, 0f, 8.7f) : new Vector3(-9.4f, 0f, 3.7f),
        PartyRole.ShieldHealer => meleesSplit ? new Vector3(3.9f, 0f, 8.9f) : new Vector3(9.3f, 0f, 4f),
        PartyRole.MeleeDpsA => meleesSplit ? new Vector3(-9f, 0f, -3f) : new Vector3(-4.1f, 0f, 8.9f),
        PartyRole.MeleeDpsB => meleesSplit ? new Vector3(9f, 0f, -3f) : new Vector3(4.1f, 0f, 8.9f),
        PartyRole.PhysRangedDps => meleesSplit ? new Vector3(-9.7f, 0f, 4.3f) : new Vector3(-9.9f, 0f, -3.7f),
        _ => meleesSplit ? new Vector3(9.4f, 0f, 3.9f) : new Vector3(9.6f, 0f, -3.7f),
    };

    public Vector3 SecondSpot(PartyRole role) => role.TakesHoly() ? SecondSpot(role, 0f, 0f) : new Vector3(0f, 0f, -9.2f);

    public Vector3 LastSpot(PartyRole role)
    {
        if (!role.TakesHoly()) return new Vector3(0f, 0f, HasTheFlare(role) ? -18.6f : -8.6f);
        return FromSouth(Bearing(role) * 0.14f, AllSouth);
    }

    private Vector3 SecondSpot(PartyRole role, float nearer, float wider)
        => tookHoly.Contains(role) ? FromSouth(Bearing(role) * 0.55f, FarFromKefka + wider) : FromSouth(BearingBetweenTheOthers(role), NearKefka + nearer);

    private float BearingBetweenTheOthers(PartyRole role)
    {
        var goingIn = Holies.Where(r => !tookHoly.Contains(r) && !deadBeforeTheSecondHolies.Contains(r)).OrderBy(Bearing).ToList();
        if (goingIn.Count > UmadP5OrchestraState.FirstHolies || !goingIn.Contains(role)) return Bearing(role);
        var bearings = goingIn.Select(Bearing).ToArray();
        for (var pass = 0; pass < 12; pass++)
            for (var i = 0; i + 1 < bearings.Length; i++)
            {
                var short_ = GapBetweenThem - (bearings[i + 1] - bearings[i]);
                if (short_ <= 0f) continue;
                bearings[i] -= short_ / 2f;
                bearings[i + 1] += short_ / 2f;
            }
        return bearings[goingIn.IndexOf(role)];
    }

    private bool HasTheFlare(PartyRole role)
    {
        if (world.Party.Get(role)?.ShowsStatus(StatusId.SurpriseFlare) == true) hasFlare = role;
        else if (world.Party.Get(role)?.ShowsStatus(StatusId.SurpriseHoly) == true) hasFlare = role == PartyRole.MainTank ? PartyRole.OffTank : PartyRole.MainTank;
        return (hasFlare ?? state.FlareTank) == role;
    }

    private Vector3 BesideTheOtherTank(PartyRole role) => flareSide[role] ? new Vector3(5.6f, 0f, -6f) : new Vector3(-5.6f, 0f, -6f);

    private float Bearing(PartyRole role) => FirstSpot(role) is var spot ? MathF.Atan2(spot.X, spot.Z) / Degrees : 0f;

    private static Vector3 FromSouth(float degrees, float away) => new(MathF.Sin(degrees * Degrees) * away, 0f, MathF.Cos(degrees * Degrees) * away);
}
