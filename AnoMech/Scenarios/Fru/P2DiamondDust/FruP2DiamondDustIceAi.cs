using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.P2DiamondDust.FruP2DiamondDustScenario;

namespace AnoMech.Scenarios.Fru.P2DiamondDust;

internal sealed class FruP2DiamondDustIceAi(SimWorld world, Rng noise, SeenHolyPuddles puddles, Rolls<FruP2DiamondDustRolls> rolls)
{
    private const float SlideDistance = 32f;
    private const float SlideSeconds = 1.6f;
    private const float EarlySlide = 40.9f;
    private const float SecondEarlySlide = 42.7f;
    private const float LatestEarlySlide = 42.9f;
    private const float FirstSlide = 44.2f;
    private const float SecondSlide = 46.6f;
    private const float LatestFirstSlide = 44.55f;
    private const float LatestSecondSlide = 46.95f;
    private const float FadeMargin = 0.15f;
    private static readonly Room PlentyOfRoom = new(FromPuddles: 0.9f, FromTheEdge: 1f, ArrivesAfterItFades: false);
    private static readonly Room JustEnoughRoom = new(FromPuddles: 0.05f, FromTheEdge: 0.4f, ArrivesAfterItFades: true);
    private const int HeadingsToSlideOn = 72;
    private const int HeadingsToPlanWith = 12;
    private static readonly float ConeCos = MathF.Sqrt(0.5f);

    private readonly record struct Room(float FromPuddles, float FromTheEdge, bool ArrivesAfterItFades);

    private readonly Dictionary<PartyRole, float> slidesUntil = [];

    public void Start()
    {
        foreach (var role in Enum.GetValues<PartyRole>())
        {
            world.Events.Add(noise.NextSingle(39.3f, 39.85f), () => FaceAwayFromGaze(role, onlyIfStanding: true));
            world.Events.Add(39.9f, () => FaceAwayFromGaze(role, onlyIfStanding: false));
            world.Events.Add(noise.NextSingle(40.8f, 41.1f), () => SlideTwiceEarlyIfOnceIsNotEnough(role));
            world.Events.Add(noise.NextSingle(EarlySlide, 41.9f), () => SlideEarlyIfATwinNeedsIt(role));
            world.Events.Add(noise.NextSingle(43.75f, 44.5f), () => SlideTo(role, FirstCleaveIsSafeBehind, LatestFirstSlide));
            world.Events.Add(noise.NextSingle(46.3f, 46.9f), () => SlideTo(role, !FirstCleaveIsSafeBehind, LatestSecondSlide));
        }
    }

    public bool CanSlideFrom(Vector3 spot) => CanSlideFrom(spot, puddles.Live(), PlentyOfRoom);

    public bool CanJustSlideFrom(Vector3 spot) => CanSlideFrom(spot, puddles.Live(), JustEnoughRoom);

    public bool CanSlideFromAfterAnEarlySlide(Vector3 spot)
    {
        var live = puddles.Live();
        return EveryLanding(spot, EarlySlide, live, HeadingsToPlanWith, PlentyOfRoom).Any(end => CanSlideFrom(end, live, PlentyOfRoom));
    }

    public bool CanJustSlideFromAfterEarlySlides(Vector3 spot)
    {
        var live = puddles.Live();
        var landings = EveryLanding(spot, EarlySlide, live, HeadingsToPlanWith, JustEnoughRoom).ToList();
        return landings.Any(end => CanSlideFrom(end, live, JustEnoughRoom)) || landings.Any(end => LeadsOnAfterASecondEarlySlide(end, live));
    }

    private bool LeadsOnAfterASecondEarlySlide(Vector3 landing, IReadOnlyList<SeenHolyPuddles.Puddle> live)
        => EveryLanding(landing, SecondEarlySlide, live, HeadingsToPlanWith, JustEnoughRoom).Any(next => CanSlideFrom(next, live, JustEnoughRoom));

    private bool CanSlideFrom(Vector3 spot, IReadOnlyList<SeenHolyPuddles.Puddle> live, Room room)
        => CanSlideFrom(spot, firstSafeBehind: true, live, room) && CanSlideFrom(spot, firstSafeBehind: false, live, room);

    private bool CanSlideFrom(Vector3 spot, bool firstSafeBehind, IReadOnlyList<SeenHolyPuddles.Puddle> live, Room room)
        => BehindMirror(spot) == firstSafeBehind && CanReach(spot, !firstSafeBehind, SecondSlide, live, room)
            || EveryLanding(spot, FirstSlide, live, HeadingsToPlanWith, room, firstSafeBehind)
                .Any(end => CanReach(end, !firstSafeBehind, SecondSlide, live, room));

    private bool CanReach(Vector3 from, bool behind, float at, IReadOnlyList<SeenHolyPuddles.Puddle> live, Room room)
        => EveryLanding(from, at, live, HeadingsToPlanWith, room, behind).Any();

    private bool FirstCleaveIsSafeBehind => rolls.Twin == DiamondDustTwin.Stillness;

    private SimCharacter? Slider(PartyRole role)
        => world.Party.Get(role) is { } member && member.IsAlive() && world.Party.StratMoves(member) ? member : null;

    private Vector3 SpotOf(SimCharacter member) => world.Party.StratPosition(member);

    private void FaceAwayFromGaze(PartyRole role, bool onlyIfStanding)
    {
        if (Slider(role) is not { } member || onlyIfStanding && (!world.Party.IsDrivenHere(member) || member.MoveDestination is not null)) return;
        member.StopMoving();
        member.Face(2 * SpotOf(member) - rolls.GazePosition);
    }

    private void SlideTwiceEarlyIfOnceIsNotEnough(PartyRole role)
    {
        if (Slider(role) is not { } member || slidesUntil.ContainsKey(role)) return;
        var live = puddles.Live();
        if (CanSlideFrom(SpotOf(member), live, JustEnoughRoom) || EarlyLanding(SpotOf(member), end => CanSlideFrom(end, live, JustEnoughRoom), live, JustEnoughRoom) is not null) return;
        if (EarlyLanding(SpotOf(member), end => LeadsOnAfterASecondEarlySlide(end, live), live, JustEnoughRoom) is { } landing) Slide(member, role, landing);
    }

    private void SlideEarlyIfATwinNeedsIt(PartyRole role)
    {
        if (Slider(role) is not { } member) return;
        if (slidesUntil.TryGetValue(role, out var until) && world.Events.Elapsed < until)
        {
            world.Events.Add(until - world.Events.Elapsed + 0.05f, () => SlideEarlyIfATwinNeedsIt(role));
            return;
        }
        var live = puddles.Live();
        foreach (var room in new[] { PlentyOfRoom, JustEnoughRoom })
        {
            if (CanSlideFrom(SpotOf(member), live, room)) return;
            if (EarlyLanding(SpotOf(member), end => CanSlideFrom(end, live, room), live, room) is not { } landing) continue;
            Slide(member, role, landing);
            return;
        }
        if (world.Events.Elapsed < LatestEarlySlide) world.Events.Add(0.2f, () => SlideEarlyIfATwinNeedsIt(role));
    }

    private Vector3? EarlyLanding(Vector3 from, Func<Vector3, bool> leadsOn, IReadOnlyList<SeenHolyPuddles.Puddle> live, Room room)
    {
        var now = world.Events.Elapsed;
        return EveryLanding(from, now, live, HeadingsToSlideOn, room)
            .OrderByDescending(end => float.Min(20f - end.Length(), PuddleGap(from, end, now, live, room)))
            .Where(leadsOn).Cast<Vector3?>().FirstOrDefault();
    }

    private void Slide(SimCharacter member, PartyRole role, Vector3 landing)
    {
        slidesUntil[role] = world.Events.Elapsed + SlideSeconds;
        if (world.Party.IsDrivenHere(member)) DiagnosticLog.Info($"[DiamondDust] {role} slides ({SpotOf(member).X:F1},{SpotOf(member).Z:F1}) -> ({landing.X:F1},{landing.Z:F1}).");
        member.IceSlideTo(landing, SlideSeconds);
    }

    private void SlideTo(PartyRole role, bool behind, float latest)
    {
        if (Slider(role) is not { } member) return;
        if (slidesUntil.TryGetValue(role, out var until) && world.Events.Elapsed < until)
        {
            world.Events.Add(until - world.Events.Elapsed + 0.01f, () => SlideTo(role, behind, latest));
            return;
        }
        var live = puddles.Live();
        var now = world.Events.Elapsed;
        var isFirst = now < SecondSlide - 1f;
        var isSafeHere = BehindMirror(SpotOf(member)) == behind;
        if (isSafeHere && (!isFirst || CanReach(SpotOf(member), !behind, SecondSlide, live, JustEnoughRoom))) return;
        var landings = EveryLanding(SpotOf(member), now, live, HeadingsToSlideOn, JustEnoughRoom, behind)
            .OrderByDescending(end => float.Min(20f - end.Length(), float.Min(PuddleGap(SpotOf(member), end, now, live, JustEnoughRoom), ConeMargin(end, behind)))).ToList();
        var onwards = isFirst
            ? landings.Where(end => CanReach(end, !behind, SecondSlide, live, PlentyOfRoom)).Concat(landings.Where(end => CanReach(end, !behind, SecondSlide, live, JustEnoughRoom)))
            : [];
        var landing = onwards.Concat(isSafeHere ? [] : landings).Cast<Vector3?>().FirstOrDefault();
        if (landing is { } spot) Slide(member, role, spot);
        else if (now < latest) world.Events.Add(float.Min(0.1f, latest - now + 0.01f), () => SlideTo(role, behind, latest));
        else if (world.Party.IsDrivenHere(member)) DiagnosticLog.Info($"[DiamondDust] {role} has no slide to {(behind ? "behind" : "in front of")} the mirror from ({SpotOf(member).X:F1},{SpotOf(member).Z:F1}); puddles: "
            + string.Join(" ", live.Select(p => $"({p.Center.X:F1},{p.Center.Z:F1}) until {p.FadesAt:F1}")) + ".");
    }

    private bool BehindMirror(Vector3 position)
    {
        var offset = position - rolls.MirrorPosition;
        return offset.LengthSquared() > 0.001f && ConeMargin(position, behind: true) > 0f;
    }

    private float ConeMargin(Vector3 position, bool behind)
    {
        var offset = position - rolls.MirrorPosition;
        var backDot = Vector3.Dot(Vector3.Normalize(offset), Vector3.Normalize(rolls.MirrorPosition));
        return (behind ? backDot - ConeCos : ConeCos - backDot) * offset.Length();
    }

    private IEnumerable<Vector3> EveryLanding(Vector3 from, float at, IReadOnlyList<SeenHolyPuddles.Puddle> live, int headingsEachSide, Room room, bool? behindMirror = null)
    {
        var radius = from.Length();
        var farthest = 20f - room.FromTheEdge;
        var cosine = (radius * radius + SlideDistance * SlideDistance - farthest * farthest) / (2f * radius * SlideDistance);
        if (radius < 1f || cosine >= 1f) return [];
        var widest = MathF.Acos(cosine) * 4f / MathF.PI;
        var acrossTheMiddle = MathF.Atan2(-from.X, from.Z) * 4f / MathF.PI;
        return Enumerable.Range(-headingsEachSide, 2 * headingsEachSide + 1)
            .Select(i => from + Point(acrossTheMiddle + widest * i / headingsEachSide, SlideDistance))
            .Where(end => (behindMirror is null || BehindMirror(end) == behindMirror) && HasRoom(from, end, at, live, room));
    }

    private static float PuddleGap(Vector3 from, Vector3 to, float at, IReadOnlyList<SeenHolyPuddles.Puddle> live, Room room)
        => live.Where(p => IsInTheWay(p, from, to, at, room)).Select(p => DistanceToSegment(p.Center, from, to) - SeenHolyPuddles.Radius).DefaultIfEmpty(20f).Min();

    private static bool HasRoom(Vector3 from, Vector3 to, float at, IReadOnlyList<SeenHolyPuddles.Puddle> live, Room room)
    {
        for (var i = 0; i < live.Count; i++)
            if (DistanceToSegment(live[i].Center, from, to) - SeenHolyPuddles.Radius < room.FromPuddles && IsInTheWay(live[i], from, to, at, room)) return false;
        return true;
    }

    private static bool IsInTheWay(SeenHolyPuddles.Puddle puddle, Vector3 from, Vector3 to, float at, Room room)
        => puddle.FadesAt > at && !(room.ArrivesAfterItFades && puddle.FadesAt + FadeMargin < at + SecondsUntilEntering(puddle, from, to));

    private static float SecondsUntilEntering(SeenHolyPuddles.Puddle puddle, Vector3 from, Vector3 to)
    {
        var way = Vector3.Normalize(to - from);
        var abreast = Vector3.Dot(puddle.Center - from, way);
        var aside = Vector3.Distance(puddle.Center, from + way * abreast);
        var halfChord = MathF.Sqrt(float.Max(0f, SeenHolyPuddles.Radius * SeenHolyPuddles.Radius - aside * aside));
        return SecondsToSlide(float.Max(0f, abreast - halfChord));
    }

    private static float SecondsToSlide(float yalms) => SlideSeconds * (1f - MathF.Sqrt(1f - float.Min(1f, yalms / SlideDistance)));

    private static float DistanceToSegment(Vector3 point, Vector3 from, Vector3 to)
    {
        var line = to - from;
        var t = line.LengthSquared() > 0 ? Math.Clamp(Vector3.Dot(point - from, line) / line.LengthSquared(), 0, 1) : 0;
        return Vector3.Distance(point, from + t * line);
    }
}
