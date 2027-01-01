using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.Game.Health;

// What statuses do for HP by themselves: as it falls, as a shield breaks, every three seconds, or as they end.
internal sealed class AutoHeals(SimWorld world, PartyHealth health, FightNumbers numbers)
{
    // Heals its holder once: when their HP is down to Below of their max, or as it ends.
    private readonly record struct Wait(int Potency, float Below = 0f);

    private static readonly Dictionary<ushort, Wait> Waits = new()
    {
        [1220] = new(800, 0.5f),    // Excogitation
        [3902] = new(1200, 0.5f),   // Vigilant
        [2685] = new(900, 0.5f),    // Catharsis of Corundum
        [2717] = new(500),          // Exaltation
        [1890] = new(200),          // Horoscope
        [1891] = new(400),          // Horoscope Helios
        [2718] = new(200),          // Macrocosmos, and half of what they took meanwhile
        [2642] = new(150),          // Haimatinon, a stack
        [2643] = new(100),          // Panhaimatinon, a stack
    };

    // By a potency every three seconds, where no press left a regen of its own.
    private static readonly Dictionary<ushort, int> Regens = new()
    {
        [299]  = 100,   // Sacred Soil
        [1912] = 100,   // Asylum
        [956]  = 100,   // Wheel of Fortune
        [3885] = 100,   // Seraphism
        [2695] = 100,   // Improvisation
        [2598] = 50,    // Crest of Time Returned
        [1180] = 100,   // Earth's Resolve
        [3854] = 200,   // Tengentsu's Foresight
        [3900] = 300,   // Primeval Impulse
        [1868] = 100,   // Everlasting Flight
        [2705] = 200,   // Undying Flame
    };

    private const ushort Macrocosmos = 2718, Horoscope = 1890, HoroscopeHelios = 1891, Rekindle = 2704, UndyingFlame = 2705;
    private const ushort Haima = 2612, Haimatinon = 2642, Panhaima = 2613, Panhaimatinon = 2643;
    private const ushort Superbolide = 1836, LivingDead = 810, WalkingDead = 811, UndeadRebirth = 3255;
    private const ushort Bell = 2709, CrestBorrowed = 2597, CrestReturned = 2598, RiddleOfEarth = 1179, EarthsResolve = 1180;
    private const ushort ThirdEye = 1232, Tengentsu = 3853, TengentsusForesight = 3854;
    private const ushort PassageOfArms = 1175, ArmsUp = 1176;
    private const int BellPotency = 400, SoilRegenSince = 78;
    // From the hit to the bell's first heal, and from each to the next.
    private const float BellRings = 0.49f, BellNext = 0.134f;
    private const float BellRadius = 20f, CrestRadius = 15f, PassageReach = 8f, PassageHalfAngle = MathF.PI / 3f;

    private readonly Random rng = new(world.Stream("auto-heals").Next(int.MaxValue));
    private readonly Dictionary<SimStatus, SimCharacter> waiting = [];
    private readonly Dictionary<SimStatus, int> stacksLeft = [];
    private readonly Dictionary<SimStatus, uint> taken = [];
    private readonly HashSet<SimStatus> begun = [];
    private readonly Dictionary<SimCharacter, float> bellReadyAt = [];
    private readonly Dictionary<SimCharacter, uint> broughtBack = [];
    private float now;

    public void Advance(float seconds)
    {
        now += seconds;
        foreach (var (status, who) in waiting.Where(w => !w.Key.IsActive).ToList())
        {
            waiting.Remove(status);
            if (who.IsAlive()) Ended(who, status);
            taken.Remove(status);
            stacksLeft.Remove(status);
        }
        begun.RemoveWhere(s => !s.IsActive);
        PassArms();
    }

    public void Tick(SimCharacter who, Vitals its)
    {
        foreach (var status in who.ActiveStatuses.Where(s => s.Landed).ToList())
        {
            if (Waits.TryGetValue(status.StatusId, out var wait))
            {
                waiting.TryAdd(status, who);
                stacksLeft[status] = status.Stacks;
                if (wait.Below > 0f && its.Fraction <= wait.Below) who.RemoveStatus(status.StatusId, sourceObject: status.SourceObject);
            }
            if (Regens.TryGetValue(status.StatusId, out var potency) && (status.StatusId != 299 || FightLevel.Now >= SoilRegenSince)
                && PeriodicTicks.Active.All(s => s.Status != status))
                Regen(who, status, potency);
            if (status.StatusId == Rekindle && its.Fraction < 0.75f)
            {
                var from = Giver(status) ?? who;
                who.RemoveStatus(Rekindle, sourceObject: status.SourceObject);
                who.AddStatus(UndyingFlame, 15f).ShownAsFrom(from);
            }
            if (status.StatusId == Superbolide && begun.Add(status)) health.LoseHalf(who);
        }
    }

    private void Regen(SimCharacter who, SimStatus status, int potency)
    {
        var giver = Giver(status) ?? who;
        var job = (giver as ISimPartyMember)?.ClassJob ?? 0;
        int level = FightLevel.Now;
        var stats = DamageModel.StatsOf(giver, job, level);
        PeriodicTicks.Add(new PeriodicTicks.Snapshot(who, status, giver, true, Healing.Base(numbers, job, potency), stats, level, DamageModel.CritRate(stats, level), 0f, 1.0));
    }

    private void Ended(SimCharacter who, SimStatus status)
    {
        var giver = Giver(status) ?? who;
        var potency = Waits[status.StatusId].Potency;
        switch (status.StatusId)
        {
            case Horoscope when who.HasStatus(HoroscopeHelios): return;
            case Haimatinon or Panhaimatinon: potency *= stacksLeft.GetValueOrDefault(status); break;
        }
        Cure(who, giver, potency, status.StatusId == Macrocosmos ? taken.GetValueOrDefault(status) / 2 : 0);
    }

    // What Walking Dead still asks for.
    public uint? StillToHeal(SimCharacter who) => broughtBack.TryGetValue(who, out var so) && who.Vitals is { } its ? its.Max - Math.Min(its.Max, so) : null;

    public void Cure(SimCharacter who, SimCharacter giver, int potency, uint besides = 0)
    {
        if (potency <= 0) return;
        var job = (giver as ISimPartyMember)?.ClassJob ?? 0;
        int level = FightLevel.Now;
        var stats = DamageModel.StatsOf(giver, job, level);
        var amount = DamageModel.Roll(Healing.Base(numbers, job, potency), stats, level, DamageModel.CritRate(stats, level), 0f, false, false, Healing.ReceivedBy(who), rng, heal: true).Amount + besides;
        who.ActorControl.HotTick(amount, giver.EntityId);
        health.Heal(who, amount);
    }

    private SimCharacter? Giver(SimStatus status)
    {
        var id = status.ShownSource ?? status.SourceObject;
        return world.Party.AllMembers().FirstOrDefault(m => m.GameObjectId == id);
    }

    // A hit or a bleed has just taken HP or shields.
    public void Hurt(SimCharacter who, Vitals its, uint amount)
    {
        foreach (var status in who.ActiveStatuses.ToList())
            switch (status.StatusId)
            {
                case Macrocosmos:
                    taken[status] = taken.GetValueOrDefault(status) + amount;
                    break;
                case Bell when now >= bellReadyAt.GetValueOrDefault(who, float.MinValue):
                    bellReadyAt[who] = now + 1f;
                    who.RemoveStatus(Bell, stacks: 1);
                    var lands = BellRings;
                    foreach (var member in Aura.Within(world.Party.Pets.PetOf(who)?.Placement() ?? who.Placement(), BellRadius).Where(m => m.IsAlive()).OrderBy(_ => rng.Next()).ToList())
                    {
                        world.PressEvents.Add(lands, () => Cure(member, who, BellPotency));
                        lands += BellNext;
                    }
                    break;
                case ThirdEye or Tengentsu:
                    who.RemoveStatus(status.StatusId);
                    if (status.StatusId == Tengentsu) who.AddStatus(TengentsusForesight, 9f).ShownAsFrom(who);
                    break;
                case RiddleOfEarth when !who.HasStatus(EarthsResolve):
                    who.AddStatus(EarthsResolve, 15f).ShownAsFrom(who);
                    break;
                case LivingDead when its.Hp <= 1:
                    who.RemoveStatus(LivingDead);
                    broughtBack[who] = 0;
                    who.AddStatus(WalkingDead, 10f).ShownAsFrom(who).RanOut = () =>
                    {
                        if (broughtBack.Remove(who)) who.DieOfStatus(WalkingDead, "not healed back to full");
                    };
                    break;
            }
    }

    public void Healed(SimCharacter who, Vitals its, uint amount)
    {
        if (!broughtBack.TryGetValue(who, out var so)) return;
        broughtBack[who] = so + amount;
        if (so + amount < its.Max || who.FindStatus(WalkingDead) is not { } walking) return;
        broughtBack.Remove(who);
        var left = walking.RemainingTime;
        who.RemoveStatus(WalkingDead);
        who.AddStatus(UndeadRebirth, left).ShownAsFrom(who);
    }

    // A hit used the shield up.
    public void Broke(SimCharacter who, SimStatus shield)
    {
        var giver = Giver(shield) ?? who;
        switch (shield.StatusId)
        {
            case Haima: Renew(Haimatinon); break;
            case Panhaima: Renew(Panhaimatinon); break;
            case CrestBorrowed:
                foreach (var member in Aura.Within(who.Placement(), CrestRadius)) member.AddStatus(CrestReturned, 15f).ShownAsFrom(who);
                break;
        }

        void Renew(ushort stacks)
        {
            if (who.ActiveStatuses.FirstOrDefault(s => s.StatusId == stacks) is not { Stacks: > 0 } held) return;
            var left = held.RemainingTime;
            if (held.Stacks == 1)
            {
                waiting.Remove(held);
                who.RemoveStatus(stacks);
            }
            else who.RemoveStatus(stacks, stacks: 1);
            health.Shield(who, shield.StatusId, Shields.Again(numbers, who, shield.StatusId));
            who.AddStatus(shield.StatusId, left).ShownAsFrom(giver);
        }
    }

    // Behind a paladin holding Passage of Arms.
    private void PassArms()
    {
        var paladins = world.Party.ActiveMembers().Where(m => m.IsAlive() && m.HasStatus(PassageOfArms)).ToList();
        foreach (var who in world.Party.ActiveMembers())
        {
            var by = paladins.FirstOrDefault(p => p != who && Behind(p.Position, p.Rotation, who.Position, who.HitboxRadius));
            var holds = who.HasStatus(ArmsUp);
            if (by is not null && !holds) who.AddStatus(ArmsUp, 0f).ShownAsFrom(by);
            else if (by is null && holds) who.RemoveStatus(ArmsUp);
        }
    }

    // UNVERIFIED: how wide the cone is.
    private static bool Behind(Vector3 paladin, float rotation, Vector3 who, float hitbox)
    {
        var (dx, dz) = (who.X - paladin.X, who.Z - paladin.Z);
        var distance = MathF.Sqrt(dx * dx + dz * dz);
        if (distance > PassageReach + hitbox) return false;
        if (distance < 0.5f) return true;
        var back = -(dx * MathF.Sin(rotation) + dz * MathF.Cos(rotation)) / distance;
        return back >= MathF.Cos(PassageHalfAngle);
    }

    // The way to face with the most of them behind, where they are headed.
    public static float BackTo(SimCharacter paladin, IReadOnlyList<SimCharacter> others)
    {
        var spots = others.Select(o => (At: o.MoveDestination ?? o.Position, o.HitboxRadius)).ToList();
        var middle = spots.Aggregate(Vector3.Zero, (sum, s) => sum + s.At) / Math.Max(1, spots.Count);
        float AwayFrom(Vector3 at) => MathF.Atan2(paladin.Position.X - at.X, paladin.Position.Z - at.Z);
        return spots.Select(s => AwayFrom(s.At)).Prepend(AwayFrom(middle)).MaxBy(r => spots.Count(s => Behind(paladin.Position, r, s.At, s.HitboxRadius)));
    }
}
