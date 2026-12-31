using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using static AnoMech.Core.EnemyActions.EnemyActionEffects;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

// A kick at whoever has him, a second one over half the stage, then a buster on each of the two with the most enmity.
internal static class M12sDoubleSobat
{
    // From the cast.
    public const float FirstKickAt = 5.57f, SecondKick = 10.16f, Finisher = 12.61f;
    // Where the tanks take that: this far in front of him as he stands for the second kick, and to either side.
    private const float Ahead = 8.1f, Aside = 7.5f, Reach = 10f, Leeway = 2f;
    private const float Marker = -0.09f, TurnsToThem = 5.2f, TurnsRound = 8.7f, LetsGo = 14.7f;

    // From when on a tank takes him for each, on the phase's clock.
    private static readonly float[] SwapsFrom = [-20f, 219.4f, 456.2f];

    // Alone it takes one no mitigation short of an invulnerability is enough for.
    private static readonly Severity Alone = Severity.TankBuster.MinMit(0.79f), Shared = Severity.TankBuster.MinMit(0.41f);

    private static readonly EnemyAction Cast = new(ActionId.DoubleSobat) { Cast = new() { AnimationLock = 0.2f } };

    // `alone`: who is to take it by themselves.
    private static EnemyAction FirstKick(SobatTurn turn, PartyRole? alone) => new(turn.FirstKick)
    {
        Cast = new() { AnimationLock = 10.1f },
        Area = new() { CastTypeOverride = CastType.Cone, Size = MathF.PI / 2f },
        Effects = [On(Targets.Tanks, Damage(Shared, new M12sPlannedBuster(tank => tank == alone, Distribution.Stack(2, understacked: Alone)))), On(Targets.NonTanks, Damage(Severity.TankBuster))],
        Timing = new() { ImpactDelay = 1.16f },
    };

    private static readonly EnemyAction SecondKicks = new(ActionId.DoubleSobatSecond)
    {
        Cast = new() { AnimationLock = 1.1f },
        Area = new() { Size = MathF.PI / 2f },
        Effects = [Damage(Severity.Lethal), ApplyStatus(StatusId.DamageDown, 30f, atImpact: true)],
        Timing = new() { ImpactDelay = 0.48f },
    };

    private static readonly EnemyAction EsotericFinisher = new(ActionId.EsotericFinisher)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        // Half of the tanks who lived in both had more up than that.
        Effects = [On(Targets.Tanks, Damage(Severity.TankBuster.MinMit(0.35f), Distribution.Exactly(1, wrongCount: Severity.TankBuster.MinMit(0.68f)))), On(Targets.NonTanks, Damage(Severity.TankBuster))],
        Timing = new() { ImpactDelay = 0.62f },
    };

    // `which`: 0 to 2. `at`: when the cast starts.
    public static void Schedule(M12sScript script, int which, float at)
    {
        var turn = script.Rolls.DoubleSobat(which);
        var plan = script.State.Plans.DoubleSobat(which);
        var firstKick = FirstKick(turn, plan.Alone);
        SimCharacter? marked = null;
        var (heading, turned, isOn) = (0f, 0f, false);
        script.WhenResolved(resolved =>
        {
            if (!isOn) return;
            if (resolved.Action == firstKick) AfterTheFirstKick(resolved.Hits);
            else if (resolved.Action == EsotericFinisher) AfterAFinisher(resolved);
        });

        script.At(at + Marker, () =>
        {
            isOn = true;
            script.Aggro.HoldStill();
            (marked = script.Aggro.Holder)?.AttachLockonVfx(LockonId.TankLaser);
        });
        script.At(at, () => script.Boss?.Cast(Cast));
        script.At(at + TurnsToThem, TurnToThem);
        script.At(at + FirstKickAt, () =>
        {
            if (script.Boss is not { } boss) return;
            TurnToThem();
            heading = marked is not null ? boss.Placement().Face(marked.Position).Rotation : boss.Rotation;
            turned = heading + float.DegreesToRadians(turn.Degrees);
            boss.Cast(firstKick, marked is not null ? marked : boss);
            script.Helper(SecondKicks, new Placement(boss.Position, turned));
        });
        script.At(at + TurnsRound, () => script.Boss?.TurnTo(turned));
        script.At(at + Finisher, () =>
        {
            foreach (var victim in script.Aggro.Top(2)) script.Helper(EsotericFinisher, script.Boss?.Placement() ?? default, victim);
        });
        script.At(at + LetsGo, () =>
        {
            isOn = false;
            script.Aggro.TurnWithThem();
        });

        void TurnToThem()
        {
            if (script.Boss is { } boss && marked is not null && marked.IsAlive()) boss.TurnTo(boss.Placement().Face(marked.Position).Rotation);
        }

        void AfterTheFirstKick(IReadOnlyList<SimCharacter> hits)
        {
            if (marked is not ISimPartyMember { Role: var kicked } || !kicked.IsTank()) return;
            var (tanks, others) = (script.Alive.Where(DamageCheck.IsTank).ToList(), script.Alive.Where(m => !DamageCheck.IsTank(m)).ToList());
            if (plan.Alone is { } taker && taker != kicked)
            {
                if (script.World.Party.Get(taker) is not { } missing || !missing.IsAlive()) return;
                if (TakenAway(script.Aggro.Record, script.World.Events.Elapsed - at - FirstKickAt, which, at, from: taker, by: kicked) is not null) script.Pays(marked, firstKick, "took him from the tank whose turn it was");
                else script.Pays(missing, firstKick, "it was their turn to have him");
            }
            else if (others.Count(hits.Contains) is > 1 and var many && many * 2 > others.Count) script.Pays(marked, firstKick, "stood where the others were, so he kicked them too");
            else if (plan.Alone is null) foreach (var tank in tanks.Where(tank => !hits.Contains(tank))) script.Pays(tank, firstKick, "wasn't there to share it");
        }

        void AfterAFinisher(ActionResolved resolved)
        {
            if (script.Boss is not { } boss || resolved.Hits.MinBy(m => M12sScript.Apart(m.Position, resolved.Origin.Position)) is not { } carrier || !DamageCheck.IsTank(carrier)) return;
            var places = new[] { PartyRole.MainTank, PartyRole.OffTank }.ToDictionary(role => role, role => FinisherAt(boss.Position, turned, ToHisLeft(role, script.State, which)));
            // Clear of both circles, had the tanks been where they belong.
            if (resolved.Hits.Any(m => !DamageCheck.IsTank(m) && places.Values.All(place => M12sScript.Apart(m.Position, place) > Reach + Leeway))) script.Pays(carrier, EsotericFinisher, "brought it to the others");
            var both = resolved.Hits.Where(DamageCheck.IsTank).ToList();
            if (both.Count > 1) script.Pays(both.MaxBy(tank => M12sScript.Apart(tank.Position, places[((ISimPartyMember)tank).Role]))!, EsotericFinisher, "stood in the other tank's circle");
        }
    }

    // When that tank provoked him away from the one who takes this one. `zero`: where the phase's clock starts on the record's.
    public static float? TakenAway(AggroRecord record, float zero, int which, float at, PartyRole from, PartyRole by)
        => record.LastProvoke(by, zero + SwapsFrom[which], zero + at + Marker) is { } pressed && record.On(pressed + BossAggro.ProvokeTakes - 0.05f) == from ? pressed : null;

    public static float ToHisLeft(PartyRole tank, M12sState state, int which)
    {
        var degrees = state.Rolls.DoubleSobat(which).Degrees;
        return state.Plans.KickedTankKeepsTheirSide && MathF.Abs(degrees) == 90f ? (tank == state.Plans.DoubleSobat(which).Holder ? -1f : 1f) * MathF.Sign(degrees) : tank == PartyRole.MainTank ? 1f : -1f;
    }

    private static Vector3 FinisherAt(Vector3 centre, float facing, float left)
    {
        var (sin, cos) = MathF.SinCos(facing);
        return centre + new Vector3(sin, 0f, cos) * Ahead + new Vector3(cos, 0f, -sin) * Aside * left;
    }
}
