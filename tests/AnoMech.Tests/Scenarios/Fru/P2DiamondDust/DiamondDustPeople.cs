using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Fru.P2DiamondDust;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.P2DiamondDust.FruP2DiamondDustRolls;
using static AnoMech.Scenarios.Fru.P2DiamondDust.FruP2DiamondDustScenario;

namespace AnoMech.Tests;

// Every roll of a Diamond Dust, numbered: 256 of them, the gaze varied along with the rest.
internal readonly record struct DiamondDustPattern(int Number)
{
    public const int Count = 256;

    public bool Cursed => (Mirror - Icicle) % 4 == 0;
    public bool StonesOnSupports => (Number >> 2 & 1) == 0;
    public int Icicle => Number >> 3 & 3;
    public int Mirror => Number >> 5 & 7;

    public void Pin(RollPins pins)
    {
        pins.Pin(FruP2DiamondDustRolls.Kick, (Number & 1) == 0 ? DiamondDustKick.Axe : DiamondDustKick.Scythe);
        pins.Pin(FruP2DiamondDustRolls.Twin, (Number >> 1 & 1) == 0 ? DiamondDustTwin.Stillness : DiamondDustTwin.Silence);
        pins.Pin(FruP2DiamondDustRolls.FrigidStones, StonesOnSupports ? RoleGroup.Supports : RoleGroup.Dps);
        pins.Pin(FruP2DiamondDustRolls.FirstIcicle, Direction.All[Icicle]);
        pins.Pin(FruP2DiamondDustRolls.Mirror, Direction.All[Mirror]);
        pins.Pin(FruP2DiamondDustRolls.Gaze, Direction.All[(Number * 5 + 3) % 8]);
    }
}

// The ways real healers walk the rim, from the slowest tenth to the quickest, and the odd ones.
public enum HealerHabit { Usual, Slow, Quick, StandsAtEachPuddle, CutsTheCorner, HugsTheEdge, RushesAllTheWay, LeavesLate }

// A healer's way round the rim for the four Holies: how many degrees from where they landed at each
// hit, a Holy's time after the last, and where they stop.
internal sealed record RimWalk(float[] Degrees, float Radius, bool StandsAtEachPuddle)
{
    public const float FastestYalms = 8.3f;
    private const float StandsFor = 0.4f;
    private static readonly float[] Times = [HolyAt(0), HolyAt(1), HolyAt(2), HolyAt(3), HolyAt(4), HolyAt(4) + 1.3f];

    public static RimWalk Of(HealerHabit habit, bool cursed, bool threeMarkers)
    {
        var degrees = (cursed, threeMarkers, habit) switch
        {
            (true, _, HealerHabit.Slow) => new float[] { 0, 11, 40, 64, 95, 125 },
            (true, _, HealerHabit.Quick) => [17, 50, 86, 121, 158, 170],
            (true, _, HealerHabit.RushesAllTheWay) => [0, 42, 84, 126, 153, 153],
            (true, _, HealerHabit.LeavesLate) => [0, 4, 42, 80, 118, 150],
            (true, _, _) => [2, 25, 57, 91, 130, 150],
            (_, true, HealerHabit.Slow) => [0, 13, 37, 62, 95, 124],
            (_, true, HealerHabit.LeavesLate) => [0, 3, 35, 67, 99, 133],
            (_, true, HealerHabit.RushesAllTheWay) => [0, 29, 58, 87, 116, 136],
            (_, true, HealerHabit.Quick) => [5, 30, 58, 90, 127, 136],
            (_, true, _) => [1, 20, 46, 78, 110, 133],
            (_, _, HealerHabit.Slow) => [0, 11, 30, 48, 71, 86],
            (_, _, HealerHabit.LeavesLate) => [0, 3, 30, 58, 86, 90],
            (_, _, HealerHabit.RushesAllTheWay) => [0, 29, 58, 87, 90, 90],
            (_, _, HealerHabit.Quick) => [3, 22, 42, 64, 88, 95],
            _ => [0, 16, 36, 56, 80, 90],
        };
        var radius = habit switch { HealerHabit.CutsTheCorner => 14f, HealerHabit.HugsTheEdge => 18.7f, _ => cursed ? 16.5f : 17.5f };
        return new RimWalk(degrees, radius, habit == HealerHabit.StandsAtEachPuddle);
    }

    public float DegreesAt(float time)
    {
        if (time <= Times[0]) return Degrees[0] * float.Clamp(time - Times[0] + 1f, 0f, 1f);
        var leg = Enumerable.Range(0, Times.Length).Last(i => time >= Times[i]);
        if (leg == Times.Length - 1) return Degrees[^1];
        var from = Times[leg] + (StandsAtEachPuddle ? StandsFor : 0f);
        return float.Lerp(Degrees[leg], Degrees[leg + 1], float.Clamp((time - from) / (Times[leg + 1] - from), 0f, 1f));
    }
}

// Seats played by hand through the Holies; before and after, they do what the strat has them do.
internal sealed class DiamondDustPeople(int strat, DiamondDustPattern pattern)
{
    public const float LetGoAt = 38.1f;
    private const float FollowersLetGoAt = 37.6f;
    private const float TakeOverAt = 30.7f;

    private readonly Dictionary<PartyRole, Func<float, Vector3>> healers = [];
    private readonly Dictionary<PartyRole, (float Late, float Along, float Outward)> followers = [];
    private readonly Dictionary<PartyRole, Vector3> hands = [];
    private readonly Dictionary<PartyRole, List<(float At, Vector3 Position)>> healersSeen = new() { [RegenHealer] = [], [ShieldHealer] = [] };
    private float last = TakeOverAt;

    public DiamondDustPeople Healer(PartyRole healer, HealerHabit habit)
    {
        var (landing, way, threeMarkers) = PartyOf(healer);
        var walk = RimWalk.Of(habit, pattern.Cursed, threeMarkers);
        healers[healer] = time => ClearOfPuddles(Point(landing + way * walk.DegreesAt(time) / 45f, walk.Radius), way, time);
        return this;
    }

    public DiamondDustPeople Healer(PartyRole healer, (float At, float X, float Z)[] path)
    {
        healers[healer] = time =>
        {
            var next = Math.Clamp(Array.FindIndex(path, p => p.At > time), 1, path.Length - 1);
            var ((from, x0, z0), (to, x1, z1)) = (path[next - 1], path[next]);
            return Vector3.Lerp(new(x0, 0, z0), new(x1, 0, z1), float.Clamp((time - from) / (to - from), 0f, 1f));
        };
        return this;
    }

    // late: how long behind their healer. along and outward: yalms further round the rim and further out.
    public DiamondDustPeople Follower(PartyRole role, float late, float along = 0f, float outward = 0f)
    {
        followers[role] = (late, along, outward);
        return this;
    }

    public static PartyRole HealerOf(PartyRole role) => (int)role % 2 == 0 ? RegenHealer : ShieldHealer;

    public void Drive(ScenarioProbe probe) => Drive(probe.Time, probe.Member);

    public void Drive(float now, Func<PartyRole, SimCharacter?> seat)
    {
        if (now < TakeOverAt || now > LetGoAt) return;
        var seconds = now - last;
        last = now;
        foreach (var (healer, spotAt) in healers) Put(seat(healer), healer, spotAt(now), seconds);
        foreach (var (healer, seen) in healersSeen)
            if (seat(healer) is { } member) seen.Add((now, member.Position));
        if (now > FollowersLetGoAt) return;
        foreach (var (role, (late, along, outward)) in followers)
        {
            var seen = healersSeen[HealerOf(role)];
            var spot = seen[Math.Max(seen.FindLastIndex(s => s.At <= now - late), 0)].Position;
            var outwards = Vector3.Normalize(spot);
            var onwards = new Vector3(-outwards.Z, 0, outwards.X) * PartyOf(HealerOf(role)).Way;
            Put(seat(role), role, ClearOfPuddles(spot + onwards * along + outwards * float.Min(outward, 18.5f - spot.Length()), PartyOf(HealerOf(role)).Way, now), seconds);
        }
    }

    // However they walk, people step on out of a puddle before it burns, and stop short of one ahead.
    private Vector3 ClearOfPuddles(Vector3 spot, int way, float now)
    {
        var burning = healersSeen.Values.Where(seen => seen.Count > 0)
            .SelectMany(seen => Enumerable.Range(0, HolyWaves).Where(wave => now >= HolyAt(wave) + PuddleShowsAfterHoly + PuddleArmsAfterShowing - 1f)
                .Select(wave => seen[Math.Max(seen.FindLastIndex(s => s.At <= HolyAt(wave) - FruHolyPuddles.SnapshotBeforeHit), 0)].Position)).ToList();
        return Enumerable.Range(0, 24).Concat(Enumerable.Range(1, 60).Select(i => -i))
            .Select(i => Vector3.Transform(spot, Quaternion.CreateFromAxisAngle(Vector3.UnitY, -i * way * 0.02f)))
            .Where(clear => burning.All(puddle => Vector3.Distance(puddle, clear) > 6.4f)).DefaultIfEmpty(spot).First();
    }

    private void Put(SimCharacter? member, PartyRole role, Vector3 spot, float seconds)
    {
        if (member is null || !member.IsAlive()) return;
        var from = hands.GetValueOrDefault(role, member.Position);
        var step = RimWalk.FastestYalms * seconds;
        hands[role] = Vector3.Distance(from, spot) <= step ? spot : from + Vector3.Normalize(spot - from) * step;
        member.StopMoving();
        member.SetPosition(hands[role]);
    }

    private static readonly Dictionary<(int Strat, int Icicle, int Mirror), Dictionary<PartyRole, (float Landing, int Way, bool ThreeMarkers)>> Parties = [];

    // Where the strat lands a healer's party and which way round it goes, from a run of the bots alone.
    private (float Landing, int Way, bool ThreeMarkers) PartyOf(PartyRole healer)
    {
        if (Parties.TryGetValue((strat, pattern.Icicle, pattern.Mirror), out var known)) return known[healer];
        Dictionary<PartyRole, float> landed = [], after = [], stopped = [];
        ScenarioRun.Execute(typeof(FruP2DiamondDustScenario), strat, 1, new ScenarioRunOptions
        {
            StopAt = 39.6f,
            Overrides = o => pattern.Pin((RollPins)o),
            Probe = p =>
            {
                foreach (var role in healersSeen.Keys)
                {
                    if (p.Crossed(TakeOverAt)) landed[role] = Octant(p.Member(role)!.Position);
                    if (p.Crossed(HolyAt(2))) after[role] = Octant(p.Member(role)!.Position);
                    if (p.Crossed(39.5f)) stopped[role] = Octant(p.Member(role)!.Position);
                }
            },
        });
        return (Parties[(strat, pattern.Icicle, pattern.Mirror)] = healersSeen.Keys.ToDictionary(role => role,
            role => (MathF.Round(landed[role]), MathF.Sign(MathF.IEEERemainder(after[role] - landed[role], 8f)),
                MathF.Abs(MathF.IEEERemainder(stopped[role] - landed[role], 8f)) > 2.5f)))[healer];
    }

    private static float Octant(Vector3 position) => MathF.Atan2(position.X, -position.Z) * 4f / MathF.PI;
}
