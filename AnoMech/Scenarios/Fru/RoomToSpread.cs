using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios.Fru;

// Where each seat stands for a spread: its own spot while that's free, else the nearest place with nobody around.
// Goes by where everyone is seen to stand or run, whoever plays them, looked at about as often as a person looks.
// With placeOf, someone running for their own place is expected to stop there, and someone who hasn't left yet to go there.
// With free, nobody goes looking where it says no.
internal sealed class RoomToSpread(SimWorld world, float hitsAt, Vector3? keepClearOf = null, Func<PartyRole, Vector3>? placeOf = null, float lastToLeaveForTheirPlace = 0.9f, Func<Vector3, bool>? free = null)
{
    private const float LooksEvery = 0.25f;
    private const float LooksOver = 0.12f;
    private const float StartsLooking = 3.4f;
    // By now anyone still standing where the spread started isn't going anywhere.
    private const float LastToLeave = 1.5f;
    // Before this there's no telling where somebody running will stop.
    private const float RunsOn = 0.95f;
    private const float TooClose = 6.3f;
    private const float RoomEnough = 7.5f;
    private const float Standing = 1f;
    private const float FarthestOut = 18.2f;
    private const float KeepClear = 9f;
    private const float Stops = 0.15f;
    private const float InTheirPlace = 2.5f;

    private readonly Dictionary<PartyRole, Vector3> spots = [];
    private readonly Dictionary<PartyRole, Vector3> startedAt = [];
    private readonly Dictionary<PartyRole, float> nextLook = [];
    private readonly List<(float Time, Dictionary<PartyRole, Vector3> At)> lately = [];

    private sealed record Seen(PartyRole Role, Vector3 At, Vector3 Velocity, bool HasLeft)
    {
        public bool Stands => Velocity.Length() < Standing;
    }

    public Vector3 SpotFor(PartyRole role, Vector3 own) => spots.TryGetValue(role, out var spot) ? spot : spots[role] = own;

    public void Look(float elapsed)
    {
        var left = hitsAt - elapsed;
        if (left is > StartsLooking + LooksOver or <= Stops) return;
        lately.RemoveAll(l => l.Time < elapsed - LooksOver);
        lately.Add((elapsed, world.Party.ActiveMembers().Where(m => m is ISimPartyMember).ToDictionary(m => ((ISimPartyMember)m).Role, m => m.Position)));
        if (left > StartsLooking) return;
        var party = lately[^1].At.Keys.Select(See).ToList();
        foreach (var me in party)
        {
            if (world.Party.Get(me.Role) is not { } member || !world.Party.StratMoves(member) || !spots.TryGetValue(me.Role, out var spot) || !LooksNow(me.Role, elapsed)) continue;
            var others = party.Where(o => o.Role != me.Role).ToList();
            if (others.Any(o => WillBeAt(o, left) is { } there && Apart(there, spot) < TooClose))
                spots[me.Role] = RoomNear(world.Party.StratPosition(member), others, left) ?? spot;
        }
    }

    // Each at a moment of its own, so two never jump for the same gap at once.
    private bool LooksNow(PartyRole role, float elapsed)
    {
        if (!nextLook.TryGetValue(role, out var next)) next = hitsAt - StartsLooking + LooksEvery * (int)role / 8f;
        if (elapsed < next) return false;
        nextLook[role] = MathF.Max(next + LooksEvery, elapsed);
        return true;
    }

    private Seen See(PartyRole role)
    {
        var at = lately[^1].At[role];
        startedAt.TryAdd(role, at);
        var (then, before) = lately.Where(l => l.At.ContainsKey(role)).Select(l => (l.Time, l.At[role])).First();
        var seconds = lately[^1].Time - then;
        return new Seen(role, at, seconds > 0f ? (at - before) / seconds : Vector3.Zero, Apart(at, startedAt[role]) > 1.5f);
    }

    // Null while there's no telling.
    private Vector3? WillBeAt(Seen other, float left) => other.Stands
        ? other.HasLeft || left < (placeOf is null ? LastToLeave : lastToLeaveForTheirPlace) ? other.At : null
        : left < RunsOn ? Ahead(other, left) : null;

    private Vector3 Ahead(Seen other, float left)
    {
        var further = other.Velocity * MathF.Min(left, 0.6f);
        if (placeOf is null || other.Stands) return other.At + further;
        var place = placeOf(other.Role);
        var stopsThere = other.At + Vector3.Normalize(other.Velocity) * Apart(other.At, place);
        return Apart(stopsThere, place) < InTheirPlace && Apart(other.At, place) < further.Length() ? stopsThere : other.At + further;
    }

    private Vector3? RoomNear(Vector3 me, List<Seen> others, float left)
    {
        var ahead = others.Select(o => placeOf is not null && o is { Stands: true, HasLeft: false } ? placeOf(o.Role) : Ahead(o, left)).ToList();
        var reach = SeatWalk.RunSpeed * (left - Stops);
        return Around(me).Where(c => Apart(c, me) <= reach && c.Length() <= FarthestOut && (keepClearOf is not { } clear || Apart(c, clear) >= KeepClear) && free?.Invoke(c) != false).Select(c => (Vector3?)c)
            .OrderByDescending(c => MathF.Min(RoomEnough, ahead.Min(o => Apart(c!.Value, o)))).ThenBy(c => Apart(c!.Value, me)).FirstOrDefault();
    }

    private static IEnumerable<Vector3> Around(Vector3 me)
    {
        yield return me;
        for (var away = 0.75f; away <= 16f; away += 0.75f)
            for (var turn = 0; turn < 24; turn++)
                yield return me + new Vector3(MathF.Sin(turn * MathF.Tau / 24), 0f, MathF.Cos(turn * MathF.Tau / 24)) * away;
    }

    private static float Apart(Vector3 a, Vector3 b) => Vector2.Distance(new(a.X, a.Z), new(b.X, b.Z));
}
