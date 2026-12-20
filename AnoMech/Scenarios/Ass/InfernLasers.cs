using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Ass.AssConstants;
using Actions = AnoMech.Scenarios.Ass.AssActions;

namespace AnoMech.Scenarios.Ass;

// One Cryptic Flames laser: on the south wall its beam runs north along x = Offset, on the east wall
// west along z = Offset.
public sealed record InfernLaser(bool SouthWall, float Offset, int Number)
{
    // UNVERIFIED: the beam's width. Retail's emitters stand 2y apart, so it is under a yard each way.
    public const float BeamHalfWidth = 0.75f;

    public Placement Emitter => SouthWall
        ? new Placement(new Vector3(Offset, 0f, Arena.HalfLength), MathF.PI)
        : new Placement(new Vector3(Arena.HalfWidth, 0f, Offset), -MathF.PI / 2f);

    public ushort Counter => (ushort)((SouthWall ? AssConstants.CounterParam.SouthWallFirst : AssConstants.CounterParam.EastWallFirst) + Number - 1);

    public float Across(Vector3 p) => SouthWall ? p.X : p.Z;

    public bool Touches(Vector3 p) => MathF.Abs(Across(p) - Offset) <= BeamHalfWidth;
}

// Cryptic Flames: each Flame breaks one laser on each wall, in number order, by standing in its beam.
// A wrong break, or a Flame lost any other way than by its second break, sets off Big Burst on everyone.
public sealed class InfernLasers
{
    // Retail's party-wide Big Burst follows a wrong break by this much.
    private const float BurstAfterWrongBreak = 0.7f;

    private readonly SimWorld world;
    private readonly ZelessFight fight;
    private readonly List<(InfernLaser Laser, SimEnemy? Actor)> lasers;
    private readonly HashSet<InfernLaser> broken = [];
    private readonly Dictionary<SimCharacter, int> breaks = [];
    private readonly HashSet<SimCharacter> spent = [];
    private readonly Dictionary<SimCharacter, int> branded = [];
    private bool armed;
    private bool bursting;

    public InfernLasers(SimWorld world, ZelessFight fight, IReadOnlyList<InfernLaser> layout)
    {
        this.world = world;
        this.fight = fight;
        lasers = layout.Select((laser, i) => (laser, i < fight.Lasers.Count ? fight.Lasers[i] : null)).ToList();
    }

    public int BrokenCount => broken.Count;

    public int CurrentNumber => broken.Count < 4 ? broken.Count + 1 : broken.Count < 8 ? broken.Count - 3 : 0;

    public void Show()
    {
        foreach (var (laser, actor) in lasers) ZelessFight.Place(actor, laser.Emitter, TimelineId.LaserShow);
    }

    public void Number()
    {
        foreach (var (laser, actor) in lasers) actor?.AddStatus(StatusId.Counter, statusParam: laser.Counter);
    }

    public void Brand(IEnumerable<(SimCharacter Member, int Number)> brands, float seconds)
    {
        foreach (var (member, number) in brands)
        {
            member.AddStatus(StatusId.Brand(number), seconds);
            branded[member] = number;
        }
    }

    // Each Brand turns to its Flame as it runs out, and from then on a beam breaks or punishes.
    public void Ignite(float flameSeconds)
    {
        foreach (var (member, number) in branded)
        {
            if (!member.IsAlive()) continue;
            member.RemoveStatus(StatusId.Brand(number));
            member.AddStatus(StatusId.Flame(number), flameSeconds);
        }
        armed = true;
    }

    // The boss is down: nothing breaks or bursts any more.
    public void Stop() => armed = false;

    public void HideAll()
    {
        foreach (var (_, actor) in lasers) actor?.PlayActionTimeline(TimelineId.LaserHide);
    }

    private static int FlameNumber(SimCharacter member)
    {
        for (var number = 1; number <= 4; number++)
            if (member.HasStatus(StatusId.Flame(number))) return number;
        return 0;
    }

    public void Tick()
    {
        if (!armed || bursting) return;
        foreach (var member in fight.LivingMembers().ToList())
        {
            var number = FlameNumber(member);
            if (number == 0) continue;
            var touching = lasers.Where(l => !broken.Contains(l.Laser) && l.Laser.Touches(member.Position)).ToList();
            if (touching.Count == 0) continue;
            if (touching is [var only] && only.Laser.Number == number && number == CurrentNumber) Break(member, only.Laser, only.Actor, number);
            else WrongBreak(member);
            if (bursting) return;
        }
    }

    private void Break(SimCharacter member, InfernLaser laser, SimEnemy? actor, int number)
    {
        broken.Add(laser);
        actor?.RemoveStatus(StatusId.Counter);
        actor?.PlayActionTimeline(TimelineId.LaserHide);
        (actor ?? fight.Boss)?.CastFromHelper(Actions.LaserBreak, member, at: member.Placement());
        breaks[member] = breaks.GetValueOrDefault(member) + 1;
        if (breaks[member] < 2) return;
        spent.Add(member);
        member.RemoveStatus(StatusId.Flame(number));
    }

    private void WrongBreak(SimCharacter member)
    {
        bursting = true;
        fight.Boss?.CastFromHelper(Actions.WrongLaser, member, at: member.Placement());
        world.Events.Add(BurstAfterWrongBreak, () =>
        {
            foreach (var holder in fight.LivingMembers())
                if (FlameNumber(holder) is var n and > 0) holder.RemoveStatus(StatusId.Flame(n));
            BigBurst();
        });
    }

    private bool burst;

    private void BigBurst()
    {
        if (burst) return;
        burst = true;
        if (fight.Boss is { } boss) boss.CastFromHelper(Actions.BigBurst, at: boss.Placement());
    }

    public void OnStatusLost(StatusLost lost)
    {
        if (!armed) return;
        if (lost.StatusId < StatusId.Flame(1) || lost.StatusId > StatusId.Flame(4)) return;
        if (spent.Contains(lost.Holder)) return;
        bursting = true;
        BigBurst();
    }
}
