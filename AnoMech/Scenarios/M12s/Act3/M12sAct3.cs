using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.M12s.M12sConstants;
using Actions = AnoMech.Scenarios.M12s.M12sAct3Actions;

namespace AnoMech.Scenarios.M12s;

// Everyone throws their cells the way their arrow points from one of the four platforms the snakes leave of the floor,
// and stands where someone else's land; then the two heads come up over what stays missing.
internal sealed class M12sAct3
{
    private const float PartsArrive = 172.9f;
    private const float ShapeAfterTheHit = 0.27f;
    private const float Thrown = 206.93f;
    private const float EmptyAfter = 1.38f, BesideTheirPlace = 2f;
    private const ushort ShapeInTheFloor = 0x447;
    private const byte InTheFloor = 6;
    private const ushort FirstArrow = 0x436;
    private const string Fell = "fell off what was left of the floor";
    private const string LeftAHead = "left a line of Split Scourge to someone else", TurnedALine = "turned a line of Split Scourge onto someone else",
        LeftTheirCircle = "left their Venomous Scourge to someone else", TookACircle = "took someone else's Venomous Scourge", CircleOnSomebody = "brought Venomous Scourge onto someone else";

    private readonly M12sScript script;
    private readonly bool cardinalsStay;
    private readonly List<PartyRole> infected = [];
    private readonly List<(PartyRole Role, Vector3 From)> throwers = [];
    private readonly Dictionary<SimEnemy, float> aims = [];
    private M12sStands? asTheyAim, asTheyShoot, asTheySpit;

    private M12sAct3(M12sScript script) => (this.script, cardinalsStay) = (script, script.Rolls.CardinalsStay);

    public static void Schedule(M12sScript script) => new M12sAct3(script).Schedule();

    // Out of sight long before, or as a run begins that starts after that.
    public static void PartsArriveFor(M12sScript script)
        => script.At(MathF.Max(PartsArrive, 0.05f - script.State.OnTheRunClock(0f)), () => script.Objects.Parts = new M12sLindwurmsParts(script.World, script.Boss));

    private void Schedule()
    {
        PartsArriveFor(script);
        script.WhenResolved(resolved => Towers.ResolveTower(script.World, resolved, ActionId.Metamitosis, Actions.UnmitigatedExplosion, 1, delay: EmptyAfter));
        script.WhenResolved(MissedEachOther);
        script.WhenResolved(ByTheHeads);

        script.BossCastsAt(192.81f, Actions.GrotesquerieAct3);
        script.At(196.95f, Infect);
        script.At(198.91f, () => script.Boss?.SetTargetable(false));
        script.BossCastsAt(199f, Actions.FeralFission);
        Dive();
        script.At(202.1f, () => script.Boss?.ActorControl.SetModelState(InTheFloor));
        script.At(202.12f, () => script.Boss?.AddStatus(StatusId.LindwurmsShape, statusParam: ShapeInTheFloor));
        BreakTheFloor();

        script.At(Thrown, HoldEveryone);
        script.At(207.02f, ThrowCells);
        script.TalkAt(207.2f, 0x07);
        script.At(208.49f, () => Everyone(member => member.RemoveStatus(StatusId.DirectionShown)));
        script.At(208.58f, CellsBurst);

        script.At(211.21f, () =>
        {
            script.Boss?.SetTargetable(true);
            EachHead((head, place) => head.SetPosition(place));
        });
        script.At(211.3f, () => EachHead((head, _) => head.PlayActionTimeline(TimelineId.HeadRises)));
        script.At(217.52f, () => EachHead((head, _) => head.Cast(Actions.SplitScourgeAims)));
        script.At(217.57f, Aim);
        script.At(218.68f, () => asTheyShoot = new M12sStands(script.World));
        script.At(218.68f, () => EachHead((head, place) => script.Helper(Actions.SplitScourge(script.State.Plans.Heads), place with { Rotation = aims.GetValueOrDefault(head, place.Rotation) })));
        script.At(221.15f, () => asTheySpit = new M12sStands(script.World));
        script.At(221.15f, () => EachHead((_, place) =>
        {
            foreach (var target in script.Alive.OrderByDescending(member => M12sScript.Apart(member.Position, place.Position)).Take(3))
                script.Helper(Actions.VenomousScourge(script.State.Plans.Heads), target.Placement(), target);
        }));
        script.At(221.15f, LeftACircle);
        script.BossCastsAt(222.32f, Actions.HeadsLeave);
        script.At(223.1f, () =>
        {
            script.Boss?.RemoveStatus(StatusId.LindwurmsShape);
            script.Boss?.ActorControl.SetModelState(0);
        });
    }

    private void Infect() => Everyone(member =>
    {
        member.AddStatus(StatusId.MitoticPhase, Thrown - 196.95f);
        if (member is not ISimPartyMember seat) return;
        infected.Add(seat.Role);
        member.AddStatus(StatusId.DirectionShown, statusParam: (ushort)(FirstArrow + script.Rolls.Arrow(seat.Role).Index() / 2));
    });

    // -- The floor --

    private void Dive()
    {
        var (dives, firstIn, firstOut) = (M12sPlatforms.Dives(cardinalsStay), cardinalsStay ? MapEffect.FirstDiveCardinals : MapEffect.FirstDiveIntercardinals,
            cardinalsStay ? MapEffect.FirstRiseCardinals : MapEffect.FirstRiseIntercardinals);
        for (var i = 0; i < dives.Count; i++)
        {
            var (dive, at, which, slot) = (dives[i], dives[i].At, dives.Take(i).Count(d => d.Kind == dives[i].Kind), i);
            SimEnemy? Snake() => script.Objects.Parts?.Snake(dive.Kind, which);
            script.At(at - 0.09f, () => Snake()?.SetPosition(new Placement(dive.In, dive.Facing)));
            script.At(at, () =>
            {
                Snake()?.Cast(Actions.Dives(dive.Kind));
                script.Helper(Actions.ComesOut, new Placement(dive.Out, 0f));
            });
            script.At(at + FloorSnakeDive.GoesIn, () => script.World.Map.AddEffect(MapEffect.SnakeHoleShow, (byte)(firstIn + slot)));
            script.At(at + FloorSnakeDive.GoesIn + ShapeAfterTheHit, () => Snake()?.ActorControl.SetModelState((byte)(4 + (int)dive.Kind)));
            script.At(at + FloorSnakeDive.ComesOut, () => script.World.Map.AddEffect(MapEffect.SnakeHoleShow, (byte)(firstOut + slot)));
            script.At(205.23f, () => Snake()?.Cast(Actions.Leaves(dive.Kind)));
            script.At(205.93f, () =>
            {
                script.World.Map.AddEffect(MapEffect.SnakeHoleHide, (byte)(firstIn + slot));
                script.World.Map.AddEffect(MapEffect.SnakeHoleHide, (byte)(firstOut + slot));
            });
        }
    }

    private void BreakTheFloor()
    {
        script.BossCastsAt(205.15f, Actions.BringDownTheHouse);
        script.At(205.15f, () =>
        {
            foreach (var (action, from) in M12sPlatforms.Breaks(cardinalsStay)) script.Helper(action, new Placement(from, 0f));
        });
        script.FloorAt(205.93f, cardinalsStay ? MapEffect.OnlyCardinalPlatforms : MapEffect.OnlyIntercardinalPlatforms,
            cardinalsStay ? DirectorId.OnlyCardinalPlatforms : DirectorId.OnlyIntercardinalPlatforms);
        script.At(205.93f, () => Everyone(member => member.AddStatus(StatusId.FateOfTheWurm)));
        // Whoever stood on what broke away has been hit for it by then.
        script.At(206.35f, () => script.World.EnforceArenaBoundary(M12sFloors.PlatformsOnly(cardinalsStay), Fell));
        script.At(209.91f, () => Everyone(member => member.RemoveStatus(StatusId.FateOfTheWurm)));
        script.FloorAt(209.92f, cardinalsStay ? MapEffect.HolesAtTheCorners : MapEffect.HolesAtTheCardinals,
            cardinalsStay ? DirectorId.HolesAtTheCorners : DirectorId.HolesAtTheCardinals);
        script.At(209.92f, () => script.World.EnforceArenaBoundary(M12sPlatforms.WithHoles(cardinalsStay), Fell));
    }

    // -- The cells --

    // The fallen still throw theirs, from where they lie.
    private void HoldEveryone()
    {
        foreach (var role in infected)
            if (script.World.Party.Get(role) is { } thrower) throwers.Add((role, thrower.Position with { Y = 0f }));
        Everyone(member =>
        {
            member.RemoveStatus(StatusId.MitoticPhase);
            M12sScript.Bind(member, 3f);
        });
    }

    private void ThrowCells()
    {
        foreach (var (role, from) in throwers)
        {
            var arrow = script.Rolls.Arrow(role);
            script.Helper(Actions.MetamitosisArrow, new Placement(from, M12sPlatforms.Heading(arrow)));
            script.Helper(Actions.Metamitosis, new Placement(from + M12sPlatforms.Throw(arrow), M12sPlatforms.Heading(arrow)));
        }
    }

    private void CellsBurst()
    {
        foreach (var (role, from) in throwers)
        {
            if (script.World.Party.Get(role) is { } thrower && thrower.IsAlive()) script.Helper(Actions.DramaticLysis, thrower.Placement(), thrower);
            else script.Helper(Actions.DramaticLysis, new Placement(from, 0f));
        }
    }

    // Two with opposite arrows stand where the other's cells land. Tanks can get over what comes of missing each other,
    // so whichever of the two stands farther from where they belong pays for it.
    private void MissedEachOther(ActionResolved resolved)
    {
        if (resolved.Action != Actions.Metamitosis || resolved.Hits.Count > 0) return;
        var thrower = throwers.MinBy(t => M12sScript.Apart(t.From + M12sPlatforms.Throw(script.Rolls.Arrow(t.Role)), resolved.Origin.Position)).Role;
        var across = Direction.All[(script.Rolls.Arrow(thrower).Index() + 4) % 8];
        var soaker = Enum.GetValues<PartyRole>().First(role => RoleGroup.Supports.Contains(role) == RoleGroup.Supports.Contains(thrower) && script.Rolls.Arrow(role) == across);
        if (script.World.Party.Get(soaker) is not { } missing || !missing.IsAlive()) return;
        var astray = new[] { soaker, thrower }.Where(role => script.World.Party.Get(role) is { } seat && seat.IsAlive()).MaxBy(FromTheirPlace);
        if (FromTheirPlace(astray) < BesideTheirPlace) return;
        script.World.Events.Add(EmptyAfter + Actions.UnmitigatedExplosion.Timing.ImpactDelay, () =>
        {
            if (script.World.Party.Get(astray) is { } seat && seat.IsAlive()) seat.Die(ActionId.UnmitigatedExplosionTower, "didn't stand where someone else's cells landed");
        });
    }

    private float FromTheirPlace(PartyRole role)
    {
        if (script.World.Party.Get(role) is not { } seat) return 0f;
        var platform = M12sPlatforms.ThrownFrom(script.Rolls.Arrow(role), cardinalsStay);
        return M12sPlatforms.Corners.Min(corner => M12sScript.Apart(seat.Position, platform + corner));
    }

    // -- The heads --

    private void EachHead(Action<SimEnemy, Placement> act)
    {
        foreach (var (head, place) in (script.Objects.Parts?.Heads ?? []).Zip(M12sPlatforms.Heads(cardinalsStay))) act(head, place);
    }

    private void Aim()
    {
        asTheyAim = new M12sStands(script.World);
        EachHead((head, place) =>
        {
            if (script.Alive.MinBy(member => M12sScript.Apart(member.Position, place.Position)) is not { } nearest) return;
            aims[head] = place.Face(nearest.Position).Rotation;
            head.TurnTo(aims[head]);
        });
    }

    // Whoever sent one at someone else pays along with them.
    private void ByTheHeads(ActionResolved resolved)
    {
        if (resolved.Killed.Count == 0) return;
        if (resolved.Action.ActionId == ActionId.SplitScourge && asTheyAim is { } aim)
            foreach (var role in aim.AtFault(LinesKill)) M12sStands.Pays(script, role, resolved.Action, role.IsTank() && !NearestToAHead(aim.Only(role)).Contains(role) ? LeftAHead : TurnedALine);
        if (resolved.Action.ActionId == ActionId.VenomousScourge && asTheySpit is { } spit)
            foreach (var role in spit.AtFault(CirclesKill)) M12sStands.Pays(script, role, resolved.Action, CircleOnSomebody);
    }

    private IEnumerable<PartyRole> NearestToAHead(Func<PartyRole, Vector3> at)
        => M12sPlatforms.Heads(cardinalsStay).Select(head => asTheyAim!.Roles.MinBy(role => M12sScript.Apart(at(role), head.Position)));

    private bool LinesKill(PartyRole? astray)
    {
        var (aimedAt, at) = (asTheyAim!.Only(astray), asTheyShoot!.Only(astray));
        var lines = M12sPlatforms.Heads(cardinalsStay).Zip(NearestToAHead(aimedAt), (head, nearest) => new AoeQuery(ActionId.SplitScourge, head.Face(aimedAt(nearest)))).ToList();
        return asTheyShoot.Roles.Any(role => lines.Count(line => line.SignedDistance(at(role)) <= 0f) > (role.IsTank() ? 1 : 0));
    }

    // The three farthest from each head.
    private List<PartyRole> CirclesGoTo(Func<PartyRole, Vector3> at)
        => M12sPlatforms.Heads(cardinalsStay).SelectMany(head => asTheySpit!.Roles.OrderByDescending(role => M12sScript.Apart(at(role), head.Position)).Take(3)).ToList();

    private bool CirclesKill(PartyRole? astray)
    {
        var at = asTheySpit!.Only(astray);
        var circles = CirclesGoTo(at).Select(role => new AoeQuery(ActionId.VenomousScourge, new Placement(at(role), 0f))).ToList();
        return asTheySpit.Roles.Any(role => circles.Count(circle => circle.SignedDistance(at(role)) <= 0f) > (IsWeak(role) ? 0 : 1));
    }

    private bool IsWeak(PartyRole role) => script.State.Plans.Heads != HeadsPlan.StayOutInvulnerable && script.World.Party.Get(role) is { } seat && seat.HasStatus(StatusId.MagicVulnerabilityUp)
        && !Actions.Invulnerable.Any(id => seat.HasStatus(id));

    // Whoever isn't out there leaves theirs to someone else, and whoever is to stay in takes somebody's.
    private void LeftACircle()
    {
        if (asTheySpit is not { } spit) return;
        var (meant, goTo) = (CirclesGoTo(spit.Only(null)), CirclesGoTo(spit.At));
        foreach (var role in spit.Roles.Where(spit.IsAstray))
            if (meant.Contains(role) != goTo.Contains(role) && meant.Contains(role) != CirclesGoTo(spit.Only(role)).Contains(role))
                M12sStands.Pays(script, role, Actions.VenomousScourge(script.State.Plans.Heads), meant.Contains(role) ? LeftTheirCircle : TookACircle);
    }

    private void Everyone(Action<SimCharacter> act)
    {
        foreach (var member in script.Alive) act(member);
    }
}
