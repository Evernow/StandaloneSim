using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru;

namespace AnoMech.Scenarios.Umad.P5Exaflares;

public sealed class UmadP5ExaflaresAi : IExaflaresStrat
{
    private const int Waves = 6;
    private const int TilesPerLine = 6;
    private const float FirstTile = 7.582f;
    private const float BetweenWaves = 2.5f;
    private const float BetweenTiles = 0.513f;
    private const float LineShowsBefore = 4.582f;
    private const float SeesItAfter = 0.4f;
    private const float TileRadius = 6.15f;
    private const float LaneReach = 5.4f;
    private const float SpreadHits = 25.09f;
    private const float SpreadReadyBy = 24.6f;
    private const float LanesFreeAt = 20.5f;
    private const float RoomWanted = 7.6f;
    private const float RoomNeeded = 6.5f;
    private const int Tries = 20;
    private const float WaitsOutFireFor = 1.5f;
    private const float StaysThere = 3f;

    private UmadP5ExaflaresState state = null!;
    private SimWorld world = null!;
    private RoomToSpread room = null!;
    private Dictionary<PartyRole, Vector3> places = [];

    internal void LayOut(UmadP5ExaflaresState stateParam, SeatWalks walks, SimWorld worldParam)
    {
        (state, world) = (stateParam, worldParam);
        var noise = new Rng(state.BotPacing).Fork("umad-p5-exaflares-ai");
        room = new RoomToSpread(world, state.StartsAt + SpreadHits);
        places = PickPlaces(noise.Fork("places"));
        var around = noise.Fork("around").Shuffle(Enum.GetValues<PartyRole>()).ToList();
        foreach (var role in Enum.GetValues<PartyRole>())
        {
            var own = noise.Fork(role.ToString());
            var reacts = own.Fork("reacts").NextSingle(0f, 0.5f);
            LayOutTheWalk(role, walks.Onward(role, own.Fork("walk"), state.StartsAt, (at, spot) => AroundTheFire(at, spot, reacts)), own, InTheGroup(around.IndexOf(role), own.Fork("own")), places[role]);
        }
    }

    public void Tick() => room.Look(world.Events.Elapsed);

    private float Elapsed => world.Events.Elapsed - state.StartsAt;

    private static Vector3 InTheGroup(int turn, Rng noise)
    {
        var (sin, cos) = MathF.SinCos((turn + noise.NextSingle(-0.35f, 0.35f)) * MathF.PI / 4f);
        return new Vector3(sin, 0f, cos) * noise.NextSingle(1.1f, 2.2f);
    }

    public Vector3 SpotFor(PartyRole role, int wave) => InTheLanes(wave, role, Vector3.Zero);
    public Vector3 SpreadSpotOf(PartyRole role) => places[role];

    private void LayOutTheWalk(PartyRole role, SeatWalk walk, Rng noise, Vector3 own, Vector3 place)
    {
        var near = StaysOnTheBoss(role);
        walk.Leave(0.3f, 2f, () => WaitsAt(role), 1.2f);
        for (var wave = 0; wave < Waves; wave++)
        {
            var spot = InTheLanes(wave, role, own + SeatWalk.Somewhere(noise.Fork($"wave {wave}"), 0.7f));
            var hits = FirstTileOf(wave);
            _ = wave switch
            {
                0 => walk.Leave(4f, 6.2f, () => spot, inPlaceBy: hits - 0.2f),
                1 => walk.Leave(hits - 3.6f, hits - 1.7f, () => spot, inPlaceBy: hits - 0.2f),
                _ => walk.Leave(hits - 2.7f, hits - 1.2f, () => spot, inPlaceBy: hits + 0.25f),
            };
        }
        var arrives = noise.NextSingle(near ? 24f : 23.6f, SpreadReadyBy + 0.2f);
        var leaves = MathF.Max(arrives - AlongAndAcross(InTheLanes(Waves - 1, role, own), place) / SeatWalk.RunSpeed, LanesFreeAt);
        walk.Leave(leaves, leaves + 0.1f, () => room.SpotFor(role, place));
    }

    private static bool StaysOnTheBoss(PartyRole role) => role.IsTank() || role is PartyRole.MeleeDpsA or PartyRole.MeleeDpsB;

    private static Vector3 WaitsAt(PartyRole role) => role switch
    {
        PartyRole.MainTank or PartyRole.OffTank => new Vector3(0f, 0f, -7.4f),
        PartyRole.RegenHealer or PartyRole.ShieldHealer => new Vector3(-5f, 0f, 5.2f),
        _ => new Vector3(5.6f, 0f, 5.8f),
    };

    private static float FirstTileOf(int wave) => FirstTile + BetweenWaves * wave;

    private static bool FromTheLeft(int wave) => wave % 2 == 0;

    private (int, int) LinesOf(int wave)
    {
        var order = FromTheLeft(wave) ? state.LeftOrder : state.RightOrder;
        return (order[wave / 2 * 2], order[wave / 2 * 2 + 1]);
    }

    private static float Line(int number) => -35f + 10f * number;

    private float LaneOf(int wave) => LinesOf(wave) is var (one, other) ? (Line(one) + Line(other)) / 2f : 0f;

    private float SettlesAt(int wave)
    {
        var (lane, before) = (LaneOf(wave), wave >= 2 ? LaneOf(wave - 2) : 0f);
        return lane == 0f ? -MathF.Sign(before) * 1.5f : lane * (before == -lane ? 0.76f : 0.9f);
    }

    private Vector3 InTheLanes(int wave, PartyRole role, Vector3 sway)
    {
        var (left, right) = Diagonals(sway);
        var (across, along) = FromTheLeft(wave) ? (left, right * 1.5f) : (right, left * 1.5f);
        var here = KeepInTheLane(wave, SettlesAt(wave) + across);
        var there = wave > 0 ? KeepInTheLane(wave - 1, SettlesAt(wave - 1) + along) : Diagonals(WaitsAt(role)).Right * 0.55f + along;
        return FromTheLeft(wave) ? FromDiagonals(here, there) : FromDiagonals(there, here);
    }

    private float KeepInTheLane(int wave, float at) => Math.Clamp(at, LaneOf(wave) - LaneReach, LaneOf(wave) + LaneReach);

    private Vector3 AroundTheFire(Vector3 at, Vector3 spot, float reacts)
    {
        if (!RunsIntoFire(at, spot, reacts) || WaveComing() is not { } wave) return spot;
        var ((atLeft, atRight), (left, right)) = (Diagonals(at), Diagonals(spot));
        var alongTheLane = FromTheLeft(wave) ? FromDiagonals(atLeft, right) : FromDiagonals(left, atRight);
        if (!RunsIntoFire(at, alongTheLane, reacts)) return alongTheLane;
        return BurnsSoon(at) ? spot : at;
    }

    private int? WaveComing() => (int)MathF.Floor((Elapsed - SeesItAfter + LineShowsBefore - FirstTile) / BetweenWaves) is >= 0 and var wave ? Math.Min(wave, Waves - 1) : null;

    private bool RunsIntoFire(Vector3 at, Vector3 spot, float reacts)
    {
        var away = Vector3.Distance(at, spot);
        var stride = away > 0.01f ? (spot - at) / away : Vector3.Zero;
        var until = away / SeatWalk.RunSpeed + (Elapsed >= LanesFreeAt ? StaysThere : 0f);
        return Fires(reacts).Any(fire => fire.BurnsIn < until && Vector3.Distance(at + stride * Math.Clamp(fire.BurnsIn * SeatWalk.RunSpeed, 0f, away), fire.At) < TileRadius);
    }

    private bool BurnsSoon(Vector3 at) => Fires().Any(fire => fire.BurnsIn < WaitsOutFireFor && Vector3.Distance(at, fire.At) < TileRadius);

    private IEnumerable<(Vector3 At, float BurnsIn)> Fires(float stillWaryFor = 0f)
    {
        for (var wave = 0; wave <= (WaveComing() ?? -1); wave++)
            for (var tile = 0; tile < TilesPerLine; tile++)
            {
                var burnsIn = FirstTileOf(wave) + BetweenTiles * tile - Elapsed;
                if (burnsIn <= -stillWaryFor) continue;
                var (one, other) = LinesOf(wave);
                yield return (Tile(wave, one, tile), burnsIn);
                yield return (Tile(wave, other, tile), burnsIn);
            }
    }

    private static Vector3 Tile(int wave, int line, int tile)
        => FromTheLeft(wave) ? FromDiagonals(Line(line), -25f + 10f * tile) : FromDiagonals(25f - 10f * tile, Line(line));

    private Dictionary<PartyRole, Vector3> PickPlaces(Rng noise)
    {
        var tries = new List<Dictionary<PartyRole, Vector3>>();
        do tries.Add(PickOnce(tries.Count == 0 ? noise : noise.Fork($"again {tries.Count}")));
        while (Tightest(tries[^1]) < RoomNeeded && tries.Count < Tries);
        return tries.MaxBy(Tightest)!;
    }

    private static float Tightest(Dictionary<PartyRole, Vector3> places)
        => MathF.Min(RoomNeeded, (from a in places from b in places where a.Key < b.Key select Vector3.Distance(a.Value, b.Value)).Min());

    private Dictionary<PartyRole, Vector3> PickOnce(Rng noise)
    {
        var picked = new Dictionary<PartyRole, Vector3>();
        foreach (var role in noise.Shuffle(Enum.GetValues<PartyRole>()))
        {
            var from = InTheLanes(Waves - 1, role, Vector3.Zero);
            picked[role] = Enumerable.Range(0, 40).Select(_ => AnyPlaceOfTheirs(role, noise)).OrderBy(place => ReachesItBy(from, place) > SpreadReadyBy - 0.3f)
                .ThenByDescending(place => picked.Values.Select(o => Vector3.Distance(o, place)).Append(RoomWanted).Min()).First();
        }
        return picked;
    }

    private static Vector3 AnyPlaceOfTheirs(PartyRole role, Rng noise)
    {
        var (towards, eitherSide) = role switch
        {
            PartyRole.MainTank or PartyRole.OffTank => (0f, 80f),
            PartyRole.MeleeDpsA or PartyRole.MeleeDpsB => (180f, 130f),
            PartyRole.RegenHealer => (-90f, 120f),
            PartyRole.ShieldHealer => (-135f, 140f),
            PartyRole.CasterDps => (65f, 100f),
            _ => (-40f, 150f),
        };
        var bearing = (towards + noise.NextSingle(-eitherSide, eitherSide)) * MathF.PI / 180f;
        return new Vector3(MathF.Sin(bearing), 0f, -MathF.Cos(bearing)) * (StaysOnTheBoss(role) ? noise.NextSingle(7.6f, 10.4f) : noise.NextSingle(15.6f, 18.4f));
    }

    private float ReachesItBy(Vector3 from, Vector3 place)
    {
        var ((left, right), (toLeft, toRight)) = (Diagonals(from), Diagonals(place));
        var there = LanesFreeAt + 0.3f + MathF.Abs(toLeft - left) / MathF.Sqrt(2f) / SeatWalk.RunSpeed;
        if (MathF.Abs(toRight - LaneOf(Waves - 1)) > LaneReach)
            there = MathF.Max(there, FirstTileOf(Waves - 1) + BetweenTiles * Math.Clamp(MathF.Floor((33.7f - toLeft) / 10f), 0, TilesPerLine - 1));
        return there + MathF.Abs(toRight - right) / MathF.Sqrt(2f) / SeatWalk.RunSpeed;
    }

    private static float AlongAndAcross(Vector3 from, Vector3 to)
        => Diagonals(to - from) is var (left, right) ? (MathF.Abs(left) + MathF.Abs(right)) / MathF.Sqrt(2f) : 0f;

    private static (float Left, float Right) Diagonals(Vector3 at) => (at.X - at.Z, at.X + at.Z);

    private static Vector3 FromDiagonals(float left, float right) => new((left + right) / 2f, 0f, (right - left) / 2f);
}
