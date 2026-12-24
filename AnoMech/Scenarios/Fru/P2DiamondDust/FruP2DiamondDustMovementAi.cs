using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.P2DiamondDust.FruP2DiamondDustScenario;

namespace AnoMech.Scenarios.Fru.P2DiamondDust;

public abstract class FruP2DiamondDustMovementAi : IScenarioAi<Rolls<FruP2DiamondDustRolls>>, IDiamondDustStrat
{
    private const float NeedleCircleRadius = 5f;
    private const float NeedleLineHalfWidth = 2.5f;
    private const float EdgeRadius = 19f;
    private const float EdgeSearchOctants = 25f / 45f;
    private const float StoodUp = 52.75f;
    private const float OnTheSameClock = 0.45f;
    private static readonly float[] StepsAlongTheEdge = [0.5f, -0.5f];
    private static readonly float[] StepsAroundTheMiddle = [2f, -2f, 4f, 0.5f, -0.5f];

    public abstract string Name { get; }
    public abstract string Group { get; }

    protected abstract int OwnClock(PartyRole role);
    protected abstract int ClockOctant(PartyRole role);
    protected abstract int LandingOctant(PartyRole role);
    protected abstract HolyWalk HolyWalkOf(PartyRole healer);

    protected static HolyWalk StepAfterEachHit(float octants) => new(octants, WithoutStopping: false, LeavesEarliest: 0.3f, LeavesLatest: 0.75f);

    protected Rolls<FruP2DiamondDustRolls> Rolls { get; private set; } = null!;
    private SimWorld world = null!;
    private AiManager ai = null!;
    private Rng noise = null!;
    private readonly List<Vector3> stars = [];
    private readonly Dictionary<PartyRole, float> clockTaken = [];

    protected bool Cursed => (Rolls.Mirror.Index() - Rolls.FirstIcicle.Index() + 8) % 4 == 0;
    protected bool Marked(PartyRole role) => Rolls.FrigidStones.Contains(role);
    private bool Axe => Rolls.Kick == DiamondDustKick.Axe;

    public int ClockOf(PartyRole role) => ClockOctant(role);
    public int KnockbackOctant(PartyRole role) => LandingOctant(role);
    public bool WalksClockwise(PartyRole role) => HolyWalkOf(role).Octants > 0f;
    public bool WalksWithoutStopping => Cursed;
    public abstract string WhyClock(PartyRole role);
    public abstract string WhichIcicle { get; }
    public abstract string WhyThatWay { get; }

    public void Run(Rolls<FruP2DiamondDustRolls> rolls, SimWorld simWorld)
    {
        Rolls = rolls;
        world = simWorld;
        ai = new AiManager(world);
        noise = new Rng(Rolls.BotPacing).Fork("fru-p2-diamond-dust-ai");
        stars.Clear();
        clockTaken.Clear();
        WaitOnOwnClock();
        ReadTheKick();
        BaitHouseOfLightAndDropStones();
        GatherForTheKnockback();
        SidestepTheNeedles();
        var puddles = new SeenHolyPuddles(world);
        var ice = new FruP2DiamondDustIceAi(world, noise, puddles, Rolls);
        new FruP2DiamondDustHolyWalkAi(world, noise, puddles, HolyParties(), ice, RunsInFromTheEdge).Start();
        ice.Start();
        Leave(StoodUp, StoodUp + 0.8f, _ => new Vector3(0, 0, 4));
    }

    private void WaitOnOwnClock()
    {
        foreach (var role in Enum.GetValues<PartyRole>())
        {
            var radius = noise.NextSingle(2.5f, 5.5f);
            LeaveIf(r => r == role, 0.4f, 1.5f, _ => Point(OwnClock(role), radius));
        }
    }

    private void ReadTheKick() => Leave(15.7f, 16.9f, role => Point(ClockOctant(role), (Axe ? 16 : 0) + (Marked(role) ? 3 : 1)));

    private void BaitHouseOfLightAndDropStones()
    {
        foreach (var role in Enum.GetValues<PartyRole>())
            world.Events.Add(noise.NextSingle(19.6f, 20.2f), () => GiveWayIfSomeoneIsOnMyClock(role));
        if (Axe)
        {
            LeaveIf(role => !Marked(role), 20.85f, 21.3f, role => Point(ClockTaken(role), 4));
            LeaveIf(Marked, 20.8f, 21.4f, role => Point(ClockTaken(role), 19));
        }
        else LeaveIf(Marked, 21.35f, 21.9f, role => Point(ClockTaken(role), 8));
        world.Events.Add(23.35f, SeeWhereTheStonesFell);
    }

    private float ClockTaken(PartyRole role) => clockTaken.GetValueOrDefault(role, ClockOctant(role));

    private void GiveWayIfSomeoneIsOnMyClock(PartyRole role)
    {
        if (world.Party.Get(role) is not { } bot || !world.Party.IsDrivenHere(bot)) return;
        var others = world.Party.ActiveMembers().Where(member => member != bot && member.Position.Length() > 0.5f)
            .Select(member => MathF.Atan2(member.Position.X, -member.Position.Z) * 4f / MathF.PI).ToList();
        var mine = ClockOctant(role);
        if (others.All(other => OctantsApart(other, mine) > OnTheSameClock)) return;
        var free = (Axe ? StepsAlongTheEdge : StepsAroundTheMiddle).Select(turn => mine + turn)
            .Where(octant => others.All(other => OctantsApart(other, octant) > OnTheSameClock) && !(Marked(role) && IsUnderTheFirstIcicles(octant)))
            .Cast<float?>().FirstOrDefault();
        if (free is not { } clock) return;
        clockTaken[role] = clock;
        bot.MoveTo(Point(clock, Axe ? float.Max(bot.Position.Length(), 17f) : bot.Position.Length()), AiManager.RunSpeed);
    }

    private bool IsUnderTheFirstIcicles(float octant) => MathF.Abs(MathF.IEEERemainder(octant - Rolls.FirstIcicle.Index(), 4f)) < 0.74f;

    private static float OctantsApart(float one, float other) => MathF.Abs(MathF.IEEERemainder(one - other, 8f));

    private void SeeWhereTheStonesFell()
        => stars.AddRange(Enum.GetValues<PartyRole>().Where(Marked).Select(world.Party.Get).OfType<SimCharacter>().Where(member => member.IsAlive()).Select(member => member.Position));

    private void GatherForTheKnockback()
    {
        LeaveIf(RunsInFromTheEdge, 23.45f, 23.95f, role => Point(NeedleSafeEdgeOctant(role), 3), jitter: 0f, sprint: true);
        LeaveIf(role => !RunsInFromTheEdge(role), 23.45f, 24f, role => Point(NeedleSafeEdgeOctant(role), 3), jitter: 0f);
    }

    private bool RunsInFromTheEdge(PartyRole role) => Axe && Marked(role);

    private void SidestepTheNeedles() => Leave(29.05f, 29.25f, role => Point(NeedleSafeEdgeOctant(role), EdgeRadius), jitter: 0f);

    private void Leave(float from, float to, Func<PartyRole, Vector3?> spot, float jitter = 0.3f) => LeaveIf(_ => true, from, to, spot, jitter);

    private void LeaveIf(Func<PartyRole, bool> goes, float from, float to, Func<PartyRole, Vector3?> spot, float jitter = 0.3f, bool sprint = false)
    {
        foreach (var role in Enum.GetValues<PartyRole>().Where(goes))
            ai.Move(noise.NextSingle(from, to), () => OnlyFor(role, spot(role)), jitter, sprint: sprint);
    }

    private static IAiMove OnlyFor(PartyRole role, Vector3? spot)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(r => r == role && spot is { } p ? new Vector2(p.X, p.Z) : (Vector2?)null).ToArray()).NaturalOrder();

    private List<HolyParty> HolyParties()
        => new[] { PartyRole.RegenHealer, PartyRole.ShieldHealer }.Select(healer => new HolyParty(healer,
            Enum.GetValues<PartyRole>().Where(role => LandingOctant(role) == LandingOctant(healer)).ToList(), LandingOctant(healer), HolyWalkOf(healer))).ToList();

    protected int MarkersClockwiseToTheMirror(PartyRole role) => (Rolls.Mirror.Index() - LandingOctant(role) + 8) % 8;

    protected float ClockwiseUnlessTheMirrorIsOneMarkerThatWay(PartyRole role) => MarkersClockwiseToTheMirror(role) switch
    {
        1 => -2f,
        3 or 7 => 3f,
        _ => 2f,
    };

    private float NeedleSafeEdgeOctant(PartyRole role)
    {
        var landing = LandingOctant(role);
        return Enumerable.Range(-50, 101)
            .Select(step => landing + step / 50f * EdgeSearchOctants)
            .OrderByDescending(octant => NeedleClearance(Point(octant, EdgeRadius)))
            .ThenBy(octant => MathF.Abs(octant - landing))
            .First();
    }

    private float NeedleClearance(Vector3 spot)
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
}
