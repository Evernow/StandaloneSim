using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.P2DiamondDust.FruP2DiamondDustScenario;

namespace AnoMech.Scenarios.Fru.P2DiamondDust;

public sealed class FruP2DiamondDustAi(bool lpdu = false) : IScenarioAi<Rolls<FruP2DiamondDustRolls>>, IDiamondDustStrat
{
    public string Name => lpdu ? "LPDU" : "NA · Partner Swap";
    public string Group => lpdu ? "EU" : "NA";
    private const float IceArrival = 39.9f;

    private static readonly int[] Clocks = [0, 2, 6, 4, 5, 3, 7, 1];
    private const float SlideDistance = 32f;
    private const float SlideSeconds = 1.6f;
    private const float PuddleRadius = 6f;
    private const float NeedleCircleRadius = 5f;
    private const float NeedleLineHalfWidth = 2.5f;
    private const float EdgeRadius = 19f;
    private const float EdgeSearchOctants = 25f / 45f;

    private Rolls<FruP2DiamondDustRolls> rolls = null!;
    private SimWorld world = null!;
    private readonly List<(int Wave, Vector3 Position)> puddles = [];

    public void Run(Rolls<FruP2DiamondDustRolls> rollsParam, SimWorld worldParam)
    {
        rolls = rollsParam;
        world = worldParam;
        puddles.Clear();
        var ai = new AiManager(world);
        ai.Move(15.3f, () => ByRole(KickSpot), arrivalTime: 20.6f);
        ai.Move(20.7f, () => ByRole(StoneSpot), arrivalTime: 23.3f);
        ai.Move(23.35f, () => ByRole(KnockbackSpot), jitter: 0f, arrivalTime: 27.4f);
        ai.Move(29.05f, () => ByRole(NeedleSafeEdgeSpot), jitter: 0f, arrivalTime: 30.05f);
        ai.Move(30.1f, () => ByRole(role => HolySpot(role, 0)), arrivalTime: 31.4f);
        for (var wave = 0; wave < HolyWaves; wave++)
        {
            var w = wave;
            world.Events.Add(HolyAt(w) - FruHolyPuddles.SnapshotBeforeHit, () => RememberHolyPuddles(w));
            var walkOn = lpdu && w == HolyWaves - 1;
            ai.Move(HolyAt(w), () => ByRole(role => walkOn ? IceSpot(role) : HolySpot(role, w + 1)), arrivalTime: walkOn ? null : HolyAt(w + 1));
        }
        if (!lpdu) ai.Move(HolyAt(HolyWaves), () => ByRole(IceSpot), arrivalTime: IceArrival);
        world.Events.Add(39.9f, FaceAwayFromGaze);
        world.Events.Add(IceStart + 0.2f, () => SlideEveryone(behind: false, recovery: true));
        world.Events.Add(44.2f, () => SlideEveryone(behind: rolls.Twin == DiamondDustTwin.Stillness));
        world.Events.Add(46.6f, () => SlideEveryone(behind: rolls.Twin != DiamondDustTwin.Stillness));
        world.Events.Add(IceEnd, puddles.Clear);
        ai.Move(IceEnd + 0.3f, () => ByRole(_ => new Vector3(0, 0, 4)));
    }

    public int ClockOf(PartyRole role) => Clock(role);

    public string WhyClock(PartyRole role)
    {
        var (circles, markers) = (rolls.FirstIcicle.Index() & 1) == 0 ? ("cardinal", "intercardinal") : ("intercardinal", "cardinal");
        var starts = (Clocks[(int)role] & 1) == 0 ? "a cardinal" : "an intercardinal";
        var goes = Clock(role) == Clocks[(int)role] ? "stay there"
            : $"go one direction {((int)role < 4 ? "counterclockwise" : "clockwise")}, to {Voice.Octants[Clock(role)]}";
        return $"The first two ice circles were on {circles}s, so everyone with a Frigid Stone marker goes {markers} and everyone else goes {circles}. "
               + $"{Voice.You(role)} start from {Voice.Octants[Clocks[(int)role]]}, which is {starts}, so {Voice.They(role)} {goes}. When it has to change, DPS go clockwise and tanks and healers counterclockwise.";
    }

    public string? MirrorNote => Cursed ? "in line with the first ice circles, so everyone goes clockwise" : null;

    public string WhichIcicle => "The two sides are where the first two ice circles landed. MT, H1, M1 and R1 take the one that was north, or the one to the west if neither was. OT, H2, M2 and R2 take the one across from it.";
    public bool WalksClockwise(PartyRole role) => RotationAroundRim(role) > 0;
    public string WhyThatWay => Cursed ? "That's in line with where the first ice circles landed, so everyone goes clockwise."
        : lpdu ? "Everyone goes clockwise, unless the mirror copy is the next waymark clockwise from where their group landed. Then that group goes counterclockwise."
        : "It isn't in line with where the first ice circles landed, so each group walks away from it, and both end up across from it.";

    private bool Cursed => (rolls.Mirror.Index() - rolls.FirstIcicle.Index() + 8) % 4 == 0;

    private static bool GroupOne(PartyRole role) => ((int)role & 1) == 0;

    private int Clock(PartyRole role)
    {
        var original = Clocks[(int)role];
        var requiredParity = (rolls.FirstIcicle.Index() + (rolls.FrigidStones.Contains(role) ? 1 : 0)) & 1;
        return (original + ((original & 1) == requiredParity ? 0 : (int)role < 4 ? 7 : 1)) % 8;
    }

    private Vector3? KickSpot(PartyRole role) => Point(Clock(role), (rolls.Kick == DiamondDustKick.Axe ? 16 : 0) + (rolls.FrigidStones.Contains(role) ? 3 : 1));

    private Vector3? StoneSpot(PartyRole role)
        => Point(Clock(role), rolls.FrigidStones.Contains(role) ? rolls.Kick == DiamondDustKick.Axe ? 19 : 8 : rolls.Kick == DiamondDustKick.Axe ? 4 : 1);

    public int KnockbackOctant(PartyRole role)
    {
        var groupOne = rolls.FirstIcicle.Index() == 0 ? 0 : rolls.FirstIcicle.Index() + 4;
        return (groupOne + (GroupOne(role) ? 0 : 4)) % 8;
    }

    private Vector3? KnockbackSpot(PartyRole role) => Point(NeedleSafeEdgeOctant(role), 3);

    private Vector3? NeedleSafeEdgeSpot(PartyRole role) => Point(NeedleSafeEdgeOctant(role), EdgeRadius);

    private float NeedleSafeEdgeOctant(PartyRole role)
    {
        var holyOctant = KnockbackOctant(role) + (Cursed ? 1f / 3 : 0);
        var stars = Enum.GetValues<PartyRole>().Where(rolls.FrigidStones.Contains).Select(r => StoneSpot(r)!.Value).ToList();
        return Enumerable.Range(-50, 101)
            .Select(step => holyOctant + step / 50f * EdgeSearchOctants)
            .OrderByDescending(octant => NeedleClearance(Point(octant, EdgeRadius), stars))
            .ThenBy(octant => MathF.Abs(octant - holyOctant))
            .First();
    }

    private static float NeedleClearance(Vector3 spot, List<Vector3> stars)
    {
        var clearance = float.PositiveInfinity;
        foreach (var star in stars)
        {
            var offset = spot - star;
            clearance = MathF.Min(clearance, offset.Length() - NeedleCircleRadius);
            for (var line = 0; line < 4; line++)
            {
                var along = Point(line, 1);
                var across = MathF.Abs(offset.X * along.Z - offset.Z * along.X);
                clearance = MathF.Min(clearance, across - NeedleLineHalfWidth);
            }
        }
        return clearance;
    }

    private int RotationAroundRim(PartyRole role)
    {
        if (Cursed) return 1;
        if (lpdu) return (rolls.Mirror.Index() - KnockbackOctant(role) + 8) % 8 == 1 ? -1 : 1;
        var clockwiseDestination = Point(KnockbackOctant(role) + 2, 1);
        return Vector3.Dot(clockwiseDestination, rolls.MirrorPosition) < 0 ? 1 : -1;
    }

    private Vector3 HolySpot(PartyRole role, int step)
        => Point(KnockbackOctant(role) + (Cursed ? 1f / 3 : 0) + RotationAroundRim(role) * step * 0.5f, 18);

    private Vector3? IceSpot(PartyRole role) => lpdu && !Cursed ? BehindOrOppositeMirror(role) : HolySpot(role, Cursed ? 5 : 4) * (17f / 18);

    private Vector3 BehindOrOppositeMirror(PartyRole role)
    {
        var way = RotationAroundRim(role);
        var end = KnockbackOctant(role) + way * HolyWaves * 0.5f;
        foreach (var octant in new[] { rolls.Mirror.Index(), rolls.Mirror.Index() + 4 })
        {
            var spot = Point(octant, 17);
            var ahead = ((octant - end) * way % 8 + 8) % 8;
            if (ahead > 0.5f && ahead < 1.5f && puddles.All(p => Vector3.Distance(p.Position, spot) > PuddleRadius + 1)) return spot;
        }
        return Point(end, 17);
    }

    private void RememberHolyPuddles(int wave)
    {
        foreach (var healer in new[] { PartyRole.RegenHealer, PartyRole.ShieldHealer })
            if (world.Party.Get(healer) is { } member && member.IsAlive()) puddles.Add((wave, member.Position));
    }

    private IEnumerable<Vector3> LivePuddles()
        => puddles.Where(p => PuddleFadesAt(p.Wave) > world.Events.Elapsed).Select(p => p.Position);

    private void FaceAwayFromGaze()
    {
        foreach (var member in world.Party.ActiveMembers().ToList())
        {
            member.StopMoving();
            member.Face(2 * world.Party.StratPosition(member) - rolls.GazePosition);
        }
    }

    private void SlideEveryone(bool behind, bool recovery = false)
    {
        foreach (var member in world.Party.ActiveMembers().ToList())
        {
            var from = world.Party.StratPosition(member);
            var skip = recovery
                ? !Cursed || Vector3.Dot(from, rolls.MirrorPosition) <= 0
                : BehindMirror(from) == behind;
            if (skip || SlideDestination(from, behind, prepareNextSlide: recovery) is not { } destination) continue;
            member.IceSlideTo(destination, SlideSeconds);
        }
    }

    private bool BehindMirror(Vector3 position)
    {
        var offset = position - rolls.MirrorPosition;
        return offset.LengthSquared() > 0.001f
            && Vector3.Dot(Vector3.Normalize(offset), Vector3.Normalize(rolls.MirrorPosition)) > MathF.Sqrt(0.5f);
    }

    private Vector3? SlideDestination(Vector3 from, bool behind, bool prepareNextSlide = false)
    {
        Vector3? best = null;
        var bestMargin = float.NegativeInfinity;
        var live = LivePuddles().ToList();
        for (var degree = 0; degree < 720; degree++)
        {
            var end = from + Point(degree / 90f, SlideDistance);
            if (end.Length() > 19 || BehindMirror(end) != behind) continue;
            var clearance = live.Select(p => DistanceToSegment(p, from, end) - PuddleRadius).DefaultIfEmpty(20).Min();
            if (clearance < 0.35f) continue;
            var relative = end - rolls.MirrorPosition;
            var backDot = Vector3.Dot(Vector3.Normalize(relative), Vector3.Normalize(rolls.MirrorPosition));
            var coneMargin = (behind ? backDot - MathF.Sqrt(0.5f) : MathF.Sqrt(0.5f) - backDot) * relative.Length();
            var margin = MathF.Min(MathF.Min(20 - end.Length(), clearance), coneMargin);
            if (margin > bestMargin && (!prepareNextSlide || SlideDestination(end, true) != null))
            {
                bestMargin = margin;
                best = end;
            }
        }
        return best;
    }

    private static float DistanceToSegment(Vector3 point, Vector3 from, Vector3 to)
    {
        var line = to - from;
        var t = line.LengthSquared() > 0 ? Math.Clamp(Vector3.Dot(point - from, line) / line.LengthSquared(), 0, 1) : 0;
        return Vector3.Distance(point, from + t * line);
    }


    private static IAiMove ByRole(Func<PartyRole, Vector3?> at)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(role => at(role) is { } p ? new Vector2(p.X, p.Z) : (Vector2?)null).ToArray()).NaturalOrder();
}
