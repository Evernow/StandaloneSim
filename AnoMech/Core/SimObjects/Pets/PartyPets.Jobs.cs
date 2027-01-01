using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.SimObjects.Pets;

// What each job's presses do to its pet, and the pets' own actions, with retail's delays from the
// press (batched replays, +-0.3 s: the midpoints are used, so a run replays exactly). Locks are the
// pet ActionEffects' AnimationLock as retail sends them.
public sealed partial class PartyPets
{
    // Press to spawn.
    private const float FairySpawn = 0.4f, SeraphSpawn = 0.3f, DemiSpawn = 0.25f, EgiSpawn = 0.25f;
    private const float RookSpawn = 0.75f, QueenSpawn = 0.7f, EsteemSpawn = 0.87f;
    // A base pet coming back after what replaced it: 257 0.13 s after the removal, the spawn 0.12 s later.
    private const float ReturnLead = 0.13f, ReturnSpawn = 0.12f;
    private const float SeraphSeconds = 22f, DissipationSeconds = 30.5f, DemiSeconds = 15f;

    // Fairy orders and Radiant Aegis land 0.1-0.25 / 0.24-0.39 s after the press.
    private const float OrderDelay = 0.17f, FeyBlessingDelay = 0.1f, AegisDelay = 0.31f;
    // A demi's four attacks of a trance fall due three seconds apart, and it makes each at its first look for
    // work after that, once its owner has hit something. It does nothing before it has settled.
    private const float DemiFirstAttack = 3.09f, DemiAttackEvery = 3f, DemiSettled = 2.09f, PhoenixSettled = 2f;
    private const float DemiLooksEvery = 0.535f, DemiLooksAfterAttack = 1.56f, DemiLooksAfterEnkindle = 2.07f;
    private const int DemiAttacksPerTrance = 4;
    private const float EnkindleDelay = 0.09f, EverlastingFlightDelay = 1.03f;
    // An egi attacks as it arrives and goes a while after. Below 90 Ifrit and Titan reach only 5 y, and run in
    // first from farther out.
    private const float EgiActionDelay = 2.1f, EgiReach = 5f, EgiRunStart = 0.8f, EgiRunSpeed = 7f;
    private const float EgiLeavesAfterAttack = 2f, EgiLeavesAfterAttackFrom90 = 4f;

    // The fairy's own heals on an injured member in range, Seraph's first one as soon as she has settled.
    private const float HealEvery = 3.4f, AutoFirstDelay = 1f, SeraphFirstHeal = 2f, AutoRange = 40f;
    // A summoned Seraph carries out no order before.
    private const float SeraphReady = 2.1f;
    // Aetherpact to Fey Union, and the longest a full gauge keeps it up.
    private const float UnionDelay = 0.55f, UnionLongest = 36f;

    private const uint SummonEos = 17215, SummonSeraph = 16545, Dissipation = 3587, Aetherpact = 7437;
    private const uint WhisperingDawn = 16537, FeyIllumination = 16538, FeyBlessing = 16543, Consolation = 16546;
    private const uint WhisperingDawnPet = 803, FeyIlluminationPet = 805, FeyBlessingPet = 16544, ConsolationPet = 16547;
    private const uint DissolveUnion = 7869;
    private const uint AngelsWhisperPet = 16550, SeraphicIlluminationPet = 16551, FeyUnionPet = 7438;
    private const uint Embrace = 802, SeraphicVeil = 16548;

    private const uint SummonCarbuncle = 25798, RadiantAegis = 25799, RadiantAegisPet = 25841;
    private const uint SummonBahamut = 7427, SummonPhoenix = 25831, SummonSolarBahamut = 36992;
    private const uint EverlastingFlight = 16517;

    private const uint RookAutoturret = 2864, AutomatonQueen = 16501, RookOverdrive = 7415, QueenOverdrive = 16502;
    private const uint VolleyFire = 2891, RookOverload = 7416, ArmPunch = 16504, RollerDash = 17206, PileBunker = 16503, CrownedCollider = 25787;

    private const uint LivingShadow = 16472;

    private const uint Bunshin = 16493, PhantomKamaitachi = 25774;

    // Every action a pet plays, for the peers' allowlist (SimAssets harvests it by its field name).
    public static readonly uint[] PetActionIds =
    [
        WhisperingDawnPet, FeyIlluminationPet, FeyBlessingPet, ConsolationPet, AngelsWhisperPet, SeraphicIlluminationPet, FeyUnionPet,
        Embrace, SeraphicVeil, RadiantAegisPet, EverlastingFlight, 25849, 25850, 25851, 25852, 25853, 25854,
        7428, 16519, 36993, 7449, 16518, 36999,
        VolleyFire, RookOverload, ArmPunch, RollerDash, PileBunker, CrownedCollider,
        17904, 38512, 17907, 25881, 17908, 17909, 17915, 36933,
        17413, 17414, 17415, 17417, 17418, 17419, 17420, 25775, 25878, 25879,
        StellarBurst, StellarExplosion, BellHeal,
    ];

    // The rotation's own GCD and oGCD locks.
    private const float LockShort = 0.6f, LockHeal = 1.1f, LockOrder = 1.6f, LockMid = 2.1f;

    // An owner's press, from every client's own player here, a bot's press, or a remote seat's
    // relayed to the host. `targetId` is the press's target, `location` the ground point it named.
    public void OwnerAction(SimCharacter owner, uint actionId, ulong targetId, Vector3? location = null)
    {
        if (!Spawns || world is null || owner.Dead) return;
        var o = Get(owner);
        var level = LevelOf(owner);
        var target = Find(targetId);
        if (actionId is DissolveUnion or WhisperingDawn or FeyIllumination or FeyBlessing) EndUnion(owner);
        switch (actionId)
        {
            // Scholar.
            // A press that gets through with the same pet out means the client isn't showing it (UNVERIFIED
            // that retail's client refuses it then): it is summoned afresh. Carbuncle's alike.
            case SummonEos when o.Coming is null && o.Pet?.Kind is null or PetKind.Eos:
                Summon(o, PetKind.Eos, FairySpawn);
                break;
            case SummonSeraph:
                Summon(o, PetKind.Seraph, SeraphSpawn);
                After(o, SeraphSeconds, () => Return(o, PetKind.Eos));
                break;
            case Dissipation:
                Remove(o);
                After(o, DissipationSeconds, () => Summon(o, PetKind.Eos, ReturnSpawn));
                break;
            case WhisperingDawn:
                Order(o, actionId, IsSeraph(o) ? AngelsWhisperPet : WhisperingDawnPet, OrderDelay);
                break;
            case FeyIllumination:
                Order(o, actionId, IsSeraph(o) ? SeraphicIlluminationPet : FeyIlluminationPet, OrderDelay);
                break;
            case FeyBlessing:
                Order(o, actionId, FeyBlessingPet, FeyBlessingDelay);
                break;
            case Consolation:
                Order(o, actionId, ConsolationPet, OrderDelay);
                break;
            case Aetherpact when target is not null:
                o.Union = target;
                o.UnionUntil = clock + UnionDelay + UnionLongest;
                PetAct(o, FeyUnionPet, UnionDelay, LockHeal, target, friendly: true);
                break;

            // Summoner.
            case SummonCarbuncle when o.Coming is null && o.Pet?.Kind is null or PetKind.Carbuncle:
                Summon(o, PetKind.Carbuncle, FairySpawn);
                break;
            case RadiantAegis when o.Pet?.Kind == PetKind.Carbuncle:
                PetAct(o, RadiantAegisPet, AegisDelay, LockShort, owner, friendly: true);
                break;
            case SummonBahamut or SummonPhoenix or SummonSolarBahamut:
                var demi = actionId switch { SummonBahamut => PetKind.DemiBahamut, SummonPhoenix => PetKind.DemiPhoenix, _ => PetKind.SolarBahamut };
                Summon(o, demi, DemiSpawn);
                o.Target = target;
                o.SummonedAt = clock;
                o.NextLook = clock + Settled(demi);
                o.OwnerHit = false;
                o.DemiAttacks = 0;
                if (demi == PetKind.DemiPhoenix) PetAct(o, EverlastingFlight, EverlastingFlightDelay, LockShort, null, friendly: true);
                After(o, DemiSeconds, () => Return(o, PetKind.Carbuncle));
                break;
            case var egi when EgiOf(egi, level) is { } kind:
                o.Target = target;
                Summon(o, kind, EgiSpawn);
                PetAct(o, EgiAction(kind), EgiAttacksAt(kind, owner, target), level >= EgiTraitLevel ? 4.1f : LockMid, target);
                After(o, EgiStays(kind, level, owner, target), () => Return(o, PetKind.Carbuncle));
                break;
            case var enkindle when Enkindled(o, enkindle) is { } blast:
                NoteOwnerHit(o, actionId, level, target);
                ActWhenFree(o, blast, System.MathF.Max(clock + EnkindleDelay, o.SummonedAt + Settled(o.Pet!.Kind)), LockMid, target);
                break;
            case var attack when IsDemi(o):
                NoteOwnerHit(o, attack, level, target);
                break;

            // Machinist.
            case RookAutoturret:
                o.Target = target;
                Summon(o, PetKind.Rook, RookSpawn);
                Rook(o, target);
                break;
            case AutomatonQueen:
                o.Target = target;
                Summon(o, PetKind.Queen, QueenSpawn);
                Queen(o, level);
                break;
            case RookOverdrive when o.Pet?.Kind == PetKind.Rook && clock < o.FinisherAt:
                // The Overload at once, though never before the first Volley Fire has gone off.
                o.Generation++;
                var firstVolley = o.OutAt - RookSpawn + VolleyFirst - clock;
                if (firstVolley > 0f) PetAct(o, VolleyFire, firstVolley, LockShort, o.Target);
                var overloadAt = System.MathF.Max(firstVolley + OverloadAfterFirstVolley, OverdriveDelay);
                PetAct(o, RookOverload, overloadAt, LockHeal, o.Target);
                o.FinisherAt = clock + overloadAt;
                After(o, overloadAt + RookGoneAfterOverload, () => Remove(o));
                break;
            case QueenOverdrive when o.Pet?.Kind == PetKind.Queen && clock < o.FinisherAt:
                // Pile Bunker as soon as she is free, never before her first attack would have come; with
                // nobody left to hit she goes on as she was.
                if (o.Target is not { } foe || !ActionTargets.Hittable(foe)) break;
                o.Generation++;
                var bunkerAt = System.MathF.Max(System.MathF.Max(o.OutAt - QueenSpawn + OverdriveFirst, o.BusyUntil) - clock, 0f);
                PetAct(o, PileBunker, bunkerAt, LockMid, o.Target);
                o.FinisherAt = clock + bunkerAt;
                if (level >= CrownedColliderLevel) PetAct(o, CrownedCollider, bunkerAt + ColliderAfterBunker, 5.1f, o.Target);
                After(o, bunkerAt + (level >= CrownedColliderLevel ? ColliderAfterBunker + 5f : 2f), () => Remove(o));
                break;

            // Dark Knight.
            case LivingShadow:
                o.Target = target;
                Summon(o, PetKind.Esteem, EsteemSpawn);
                Esteem(o, level, target);
                break;

            // Astrologian.
            case EarthlyStar:
                PutDown(o, PetKind.EarthlyStar, location, StarStands, StellarExplosion);
                break;
            case StellarDetonation when IsPutDown(o):
                var size = clock - o.PutDownAt < StarGrows ? StellarBurst : StellarExplosion;
                After(o, DetonationDelay, () => GoOff(o, size));
                break;

            // White Mage.
            case LiturgyOfTheBell:
                PutDown(o, PetKind.LiturgicBell, location, BellStands, BellHeal);
                break;
            case RingTheBell when IsPutDown(o):
                After(o, RingDelay, () => GoOff(o, BellHeal));
                break;

            // Ninja.
            case Bunshin:
                CallShadow(o, level);
                break;
            case var weaponskill when ShadowAttackOf(weaponskill) is { } attack && IsShadow(o):
                ShadowStrikes(o, weaponskill, attack, target);
                break;
        }
    }

    private void Return(Owned o, PetKind kind)
    {
        Remove(o);
        After(o, ReturnLead, () => Summon(o, kind, ReturnSpawn));
    }

    private static bool IsSeraph(Owned o) => o.Pet?.Kind == PetKind.Seraph || o.Coming == PetKind.Seraph;

    private static bool IsFairy(Owned o) => o.Pet?.Kind is PetKind.Eos or PetKind.Seraph || o.Coming is PetKind.Eos or PetKind.Seraph;

    // The fairy's order, on every member in its row's radius around it, once she is done with what she is at.
    private void Order(Owned o, uint actionId, uint petActionId, float delay)
    {
        if (!IsFairy(o)) return;
        var order = new FairyOrder(actionId, petActionId);
        o.Orders.Add(order);
        After(o, delay, () => CarryOut(o, order));
    }

    private void CarryOut(Owned o, FairyOrder order)
    {
        var free = System.MathF.Max(o.ReadyAt, o.BusyUntil);
        if (o.Pet is not { Dismissed: false } pet || clock < free)
        {
            After(o, System.MathF.Max(free - clock, 0f) + 0.01f, () => CarryOut(o, order));
            return;
        }
        order.LandsAt = clock + LandsAfter(order.PetActionId);
        Resolve(o, pet, order.PetActionId, LockOrder, null, friendly: true);
        o.Orders.RemoveAll(gone => gone.LandsAt < clock);
    }

    // What an order gives comes some time after she acts. If she has been replaced or sent away by then nobody
    // gets it, and the order can be given again at once.
    private static float LandsAfter(uint petActionId) => petActionId switch
    {
        WhisperingDawnPet or AngelsWhisperPet => 1.16f,
        FeyIlluminationPet or SeraphicIlluminationPet => 1.2f,
        FeyBlessingPet => 0.67f,
        _ => 0f,
    };

    private static ushort? StatusOf(uint petActionId) => petActionId switch
    {
        WhisperingDawnPet => 315,
        FeyIlluminationPet => 317,
        AngelsWhisperPet => 1874,
        SeraphicIlluminationPet => 1875,
        _ => null,
    };

    private void LoseOrders(Owned o)
    {
        foreach (var order in o.Orders.Where(order => order.LandsAt is not { } lands || lands > clock))
        {
            landings.RemoveAll(l => ReferenceEquals(l.Owner, o.Owner) && l.PetActionId == order.PetActionId);
            if (o.Pet is { } fairy && StatusOf(order.PetActionId) is { } given)
                foreach (var member in (world?.Party.ActiveMembers() ?? []).Where(m => m.FindStatus(given)?.ShownSource == fairy.GameObjectId).ToList())
                    member.RemoveStatus(given);
            // Whether a lost Consolation comes back is not known.
            if (o.Owner is not SimPlayer || order.ActionId == Consolation) continue;
            var group = Natives.PlayerActionState.RecastGroup(order.ActionId);
            Natives.PlayerActionState.AdvanceRecast(group, Natives.PlayerActionState.Recast(group).Total);
        }
        o.Orders.Clear();
    }

    private bool StillToPlay(Landing landing)
        => owners.GetValueOrDefault(landing.Owner)?.Orders.Any(order => order.LandsAt is null && order.PetActionId == landing.PetActionId) == true;

    // The fairy is free again: another order, Dissolve Union, an empty gauge.
    internal void EndUnion(SimCharacter owner)
    {
        if (owners.TryGetValue(owner, out var o)) o.Union = null;
    }

    // Plays the pet's action `delay` s from now, if a pet is out by then: at `target` (null for
    // itself), on the friendly members its row reaches when friendly. The handler waiting on it
    // lands its statuses (WhenActs).
    private void PetAct(Owned o, uint petActionId, float delay, float animationLock, SimCharacter? target, bool friendly = false, bool marker = false)
    {
        void Play()
        {
            if (o.Pet is not { Dismissed: false } pet)
            {
                Landed(o.Owner, petActionId, o.Owner);
                return;
            }
            Resolve(o, pet, petActionId, animationLock, target, friendly, marker);
        }
        if (delay <= 0f) Play();
        else After(o, delay, Play);
    }

    // One result for the pet's action: the statuses its owner's order lands meanwhile, and its damage
    // and heals from its owner's stats, as a pet has none of its own.
    private void Resolve(Owned o, SimPet pet, uint petActionId, float animationLock, SimCharacter? target, bool friendly, bool marker = false)
    {
        if (catchingUpTo is not null)
        {
            o.BusyUntil = clock + animationLock;
            return;
        }
        var at = (ulong)(target ?? o.Owner).GameObjectId;
        using var result = ActionResult.Begin(pet, petActionId, at, o.Owner, PotencyScale(o, pet));
        Landed(o.Owner, petActionId, pet);
        IReadOnlyList<SimCharacter> reached = friendly
            ? ActionTargets.Friendly(new ActionContext(petActionId, at, pet, PartyHealth.Dice))
            : target.IsAlive() ? [target!] : [];
        pet.Act(petActionId, animationLock, target, result, reached, marker);
        o.BusyUntil = clock + animationLock;
        if (petActionId is AkhMorn or Revelation or Exodus) o.NextLook = clock + DemiLooksAfterEnkindle;
    }

    // "Potency increases as Battery Gauge exceeds required cost": the tooltips' potencies are at the
    // cost, 50, and double at 100. Only the local player's gauge is kept; anyone else's robot plays
    // full battery's timeline, so it hits as full battery.
    private const int BatteryCost = 50, FullBattery = 100;

    private double PotencyScale(Owned o, SimPet pet)
    {
        if (IsSummons(pet.Kind)) return LevelOf(o.Owner) switch { < 80 => 0.775, < 100 => 0.78, _ => 0.795 };
        if (pet.Kind is not (PetKind.Rook or PetKind.Queen)) return 1.0;
        var spent = o.Owner is SimPlayer ? JobGaugeEdit.Snapshot().Machinist.LastSummonBatteryPower : FullBattery;
        return System.Math.Clamp((int)spent, BatteryCost, FullBattery) / (double)BatteryCost;
    }

    // ── Summoner ─────────────────────────────────────────────────────────────

    // From 90 the egis are Ruby / Topaz / Emerald (Pet rows 30-32), their actions 25852-25854 with
    // a 4.1 s lock; below it Ifrit- / Titan- / Garuda-Egi (27-29) with 25849-25851 and 2.1 s.
    private const int EgiTraitLevel = 90;

    private static PetKind? EgiOf(uint actionId, int level) => actionId switch
    {
        25805 or 25838 => level >= EgiTraitLevel ? PetKind.RubyIfrit : PetKind.IfritEgi,
        25806 or 25839 => level >= EgiTraitLevel ? PetKind.TopazTitan : PetKind.TitanEgi,
        25807 or 25840 => level >= EgiTraitLevel ? PetKind.EmeraldGaruda : PetKind.GarudaEgi,
        _ => null,
    };

    private static bool IsSummons(PetKind kind) => kind is PetKind.IfritEgi or PetKind.TitanEgi or PetKind.GarudaEgi
        or PetKind.RubyIfrit or PetKind.TopazTitan or PetKind.EmeraldGaruda or PetKind.DemiBahamut or PetKind.DemiPhoenix or PetKind.SolarBahamut;

    private static float EgiAttacksAt(PetKind egi, SimCharacter owner, SimCharacter? target)
    {
        if (egi is not (PetKind.IfritEgi or PetKind.TitanEgi) || target is null) return EgiActionDelay;
        var to = target.Position - owner.Position;
        var gap = new Vector2(to.X, to.Z).Length() - target.HitboxRadius - EgiReach;
        return gap <= 0f ? EgiActionDelay : EgiActionDelay + EgiRunStart + gap / EgiRunSpeed;
    }

    // From the press until the egi is gone.
    private static float EgiStays(PetKind egi, int level, SimCharacter owner, SimCharacter? target)
        => EgiAttacksAt(egi, owner, target) + (level >= EgiTraitLevel ? EgiLeavesAfterAttackFrom90 : EgiLeavesAfterAttack);

    public float EgiStays(uint summon, SimCharacter owner, ulong targetId)
        => EgiOf(summon, LevelOf(owner)) is { } egi ? EgiStays(egi, LevelOf(owner), owner, Find(targetId)) : 0f;

    private static uint EgiAction(PetKind kind) => kind switch
    {
        PetKind.RubyIfrit => 25852,
        PetKind.TopazTitan => 25853,
        PetKind.EmeraldGaruda => 25854,
        PetKind.IfritEgi => 25849,
        PetKind.TitanEgi => 25850,
        _ => 25851,
    };

    // Wyrmwave, Scarlet Flame, Luxwave.
    private static uint? DemiAttack(PetKind? demi) => demi switch
    {
        PetKind.DemiBahamut => 7428,
        PetKind.DemiPhoenix => 16519,
        PetKind.SolarBahamut => 36993,
        _ => null,
    };

    private static bool IsDemi(Owned o) => DemiAttack(o.Pet?.Kind ?? o.Coming) is not null;

    // The demi goes for what its owner goes for.
    private void NoteOwnerHit(Owned o, uint actionId, int level, SimCharacter? target)
    {
        if (target is not SimEnemy || Potencies.For((byte)JobId.Summoner, actionId, level) is not { Damages: true } && Enkindled(o, actionId) is null) return;
        o.Target = target;
        o.OwnerHit = true;
    }

    private static float Settled(PetKind demi) => demi == PetKind.DemiPhoenix ? PhoenixSettled : DemiSettled;

    private void TickDemi(Owned o, SimPet pet)
    {
        if (pet.Dismissed || DemiAttack(pet.Kind) is not { } attack || o.DemiAttacks >= DemiAttacksPerTrance) return;
        if (clock < o.NextLook || clock < o.BusyUntil || clock >= o.SummonedAt + DemiSeconds) return;
        if (!o.OwnerHit || clock < o.SummonedAt + DemiFirstAttack + DemiAttackEvery * o.DemiAttacks || !o.Target.IsAlive())
        {
            o.NextLook += DemiLooksEvery;
            return;
        }
        o.DemiAttacks++;
        o.NextLook = clock + DemiLooksAfterAttack;
        Resolve(o, pet, attack, LockOrder, o.Target, friendly: false);
    }

    private void ActWhenFree(Owned o, uint petActionId, float at, float animationLock, SimCharacter? target)
        => After(o, System.MathF.Max(at - clock, 0f), () =>
        {
            if (clock < o.BusyUntil) ActWhenFree(o, petActionId, o.BusyUntil, animationLock, target);
            else PetAct(o, petActionId, 0f, animationLock, target);
        });

    private const uint AkhMorn = 7449, Revelation = 16518, Exodus = 36999;

    private static uint? Enkindled(Owned o, uint actionId) => (o.Pet?.Kind, actionId) switch
    {
        (PetKind.DemiBahamut, 7429) => AkhMorn,
        (PetKind.DemiPhoenix, 16516) => Revelation,
        (PetKind.SolarBahamut, 36998) => Exodus,
        _ => null,
    };

    // ── Machinist ────────────────────────────────────────────────────────────

    private const float VolleyFirst = 2.7f, VolleyEvery = 1.65f, OverloadAt = 9.6f, RookRemovedAt = 14.3f;
    private const float OverdriveDelay = 0.1f, OverloadAfterFirstVolley = 0.85f, RookGoneAfterOverload = 1.02f;

    private void Rook(Owned o, SimCharacter? target)
    {
        for (var at = VolleyFirst; at < OverloadAt - LockShort; at += VolleyEvery) PetAct(o, VolleyFire, at, LockShort, target);
        PetAct(o, RookOverload, OverloadAt, LockHeal, target);
        o.FinisherAt = clock + OverloadAt;
        After(o, RookTimeUp, () => LeaveIdle(o));
        After(o, RookRemovedAt, () => Remove(o));
    }

    // At full battery (the only one measured): the first action 5.5-6 s after the press, Roller Dash
    // in place of it out of melee with the next 3.2 s on, Arm Punch every 1.55 s, Pile Bunker at 13.5 s,
    // Crowned Collider at 15.5 s (from 86), gone as the last one's lock ends. Battery changes none of it.
    private const float QueenFirst = 5.75f, PunchEvery = 1.55f, DashRecovery = 3.2f, PileBunkerAt = 13.5f, CrownedColliderAt = 15.5f;
    private const float QueenGoneAt = 20.5f, QueenGoneWithoutCollider = 15.5f;
    private const int CrownedColliderLevel = 86;
    private const float ColliderAfterBunker = 2.05f, OverdriveFirst = 5.5f;
    private const float MeleeRange = 3f;

    private void Queen(Owned o, int level)
    {
        After(o, QueenFirst, () =>
        {
            var target = o.Target;
            var outOfReach = o.Pet is { } pet && target is not null
                && Vector2Distance(pet, target) > MeleeRange + pet.HitboxRadius + target.HitboxRadius;
            PetAct(o, outOfReach ? RollerDash : ArmPunch, 0f, LockOrder, target);
            for (var at = QueenFirst + (outOfReach ? DashRecovery : PunchEvery); at < PileBunkerAt - LockOrder / 2; at += PunchEvery)
                PetAct(o, ArmPunch, at - QueenFirst, LockOrder, target);
        });
        PetAct(o, PileBunker, PileBunkerAt, LockMid, o.Target);
        o.FinisherAt = clock + PileBunkerAt;
        After(o, QueenTimeUp, () => LeaveIdle(o));
        var gone = QueenGoneWithoutCollider;
        if (level >= CrownedColliderLevel)
        {
            PetAct(o, CrownedCollider, CrownedColliderAt, 5.1f, o.Target);
            gone = QueenGoneAt;
        }
        After(o, gone, () => Remove(o));
    }

    // A robot whose time is up stays for its last attacks, unless there is nothing left to hit.
    private const float RookTimeUp = 9.5f, QueenTimeUp = 12.4f;

    private void LeaveIdle(Owned o)
    {
        if (world?.Children.OfType<SimEnemy>().Any(ActionTargets.Hittable) != true) Remove(o);
    }

    private static float Vector2Distance(SimCharacter a, SimCharacter b)
    {
        var dx = a.Position.X - b.Position.X;
        var dz = a.Position.Z - b.Position.Z;
        return System.MathF.Sqrt(dx * dx + dz * dz);
    }

    // ── Dark Knight ──────────────────────────────────────────────────────────

    // Lock 2.2 each, 2.2 s apart from 6.9 s after the press; gone 22.1 s after its spawn. Shadowbringer
    // takes Flood of Shadow's place from 90, Disesteem Carve and Spit's at 100 (trait 573; not seen).
    private const float ShadowFirst = 6.9f, ShadowEvery = 2.2f, ShadowLock = 2.2f, ShadowLifetime = 22.1f;

    private void Esteem(Owned o, int level, SimCharacter? target)
    {
        uint[] sequence =
        [
            17904,
            38512,
            level >= 90 ? 25881u : 17907u,
            17908,
            17909,
            level >= 100 ? 36933u : 17915u,
        ];
        for (var i = 0; i < sequence.Length; i++) PetAct(o, sequence[i], ShadowFirst + ShadowEvery * i, ShadowLock, target);
        After(o, EsteemSpawn + ShadowLifetime, () => Remove(o));
    }

    // ── Ninja ────────────────────────────────────────────────────────────────

    // Bunshin's shadow (replays: 756 shadows over 98 pulls): spawned hidden in its owner's looks
    // 0.2 s after the press and named by 257, with no 260, PopIn or Targetable. Each weaponskill
    // that spends a Bunshin stack, and Phantom Kamaitachi while it is Ready, has it set on its owner's
    // spot facing the target, faded in and playing its own action 0.115 s after its owner's; it fades
    // out 0.15 s before that action's lock ends. With no stack and no Phantom Kamaitachi left it
    // leaves 0.15 s after the lock, or as the last of them runs out: 0x69 and 257 cleared, the despawn
    // 0.15 s later.
    private const float ShadowSpawn = 0.2f, ShadowAttackDelay = 0.115f, ShadowFadeLead = 0.15f, ShadowLeaveAfter = 0.15f, ShadowDespawn = 0.15f;
    // As long as their statuses, which start to run as Bunshin lands.
    private const float BunshinSeconds = 30.7f, KamaitachiReadySeconds = 45.7f;
    private const int BunshinStacks = 5, KamaitachiLevel = 82;
    private const ushort BunshinStatus = 1954, KamaitachiReadyStatus = 2723;

    // The shadow's action for its owner's weaponskill, with the lock retail's ActionEffect gives it.
    public static (uint ActionId, float Lock)? ShadowAttackOf(uint actionId) => actionId switch
    {
        2240 => (17413, 1.97f),     // Spinning Edge
        2242 => (17414, 1.93f),     // Gust Slash
        2255 => (17415, 2.23f),     // Aeolian Edge
        3563 => (17417, 2.23f),     // Armor Crush
        2247 => (17418, 2f),        // Throwing Dagger
        2254 => (17419, 1.57f),     // Death Blossom
        16488 => (17420, 1.4f),     // Hakke Mujinsatsu
        25777 => (25878, 1.97f),    // Forked Raiju
        25778 => (25879, 2.37f),    // Fleeting Raiju
        PhantomKamaitachi => (25775, 2.43f),
        _ => null,
    };

    private static bool IsShadow(Owned o) => o.Pet?.Kind == PetKind.Bunshin || o.Coming == PetKind.Bunshin;

    private void CallShadow(Owned o, int level)
    {
        if (world is null) return;
        if (o.Pet is not null || o.Coming is not null) Remove(o);
        o.Generation++;
        o.ShadowStrikes = BunshinStacks;
        o.ShadowKamaitachi = level >= KamaitachiLevel;
        o.ShadowShown = false;
        o.Coming = PetKind.Bunshin;
        After(o, ShadowSpawn, () =>
        {
            o.Coming = null;
            var identity = PetIdentities.Of(PetKind.Bunshin);
            if (SimPet.Spawn(world, identity, o.Owner, LevelOf(o.Owner), popsIn: true, o.Owner.Placement(), o.Owner.Appearance) is not { } shadow)
            {
                DiagnosticLog.Warn($"[PartyPets] Bunshin's shadow for 0x{o.Owner.EntityId:X} didn't spawn.");
                return;
            }
            o.Pet = shadow;
            SendBuddy(o, identity.Row, shadow.EntityId);
            shadow.Stay();
        });
        After(o, BunshinSeconds, () =>
        {
            o.ShadowStrikes = 0;
            LeaveWhenSpent(o, 0f);
        });
        if (o.ShadowKamaitachi)
            After(o, KamaitachiReadySeconds, () =>
            {
                o.ShadowKamaitachi = false;
                LeaveWhenSpent(o, 0f);
            });
    }

    // A bot's own statuses are spent here; the player's by NinjaStateHandler.
    private void ShadowStrikes(Owned o, uint weaponskill, (uint ActionId, float Lock) attack, SimCharacter? target)
    {
        if (weaponskill == PhantomKamaitachi)
        {
            if (!o.ShadowKamaitachi) return;
            o.ShadowKamaitachi = false;
            if (o.Owner is SimPartyNpc) o.Owner.RemoveStatus(KamaitachiReadyStatus);
        }
        else
        {
            if (o.ShadowStrikes == 0) return;
            o.ShadowStrikes--;
            if (o.Owner is SimPartyNpc) o.Owner.RemoveStatus(BunshinStatus, stacks: 1);
        }
        var strike = ++o.ShadowStrike;
        var at = target as SimEnemy;
        After(o, ShadowAttackDelay, () =>
        {
            if (o.Pet is { Kind: PetKind.Bunshin, Dismissed: false } shadow)
            {
                if (o.ShadowShown) shadow.ActorControl.ShadowFadeOut();
                var spot = o.Owner.Placement();
                shadow.SetPosition(at is null ? spot : spot.Face(at.Position));
                shadow.ActorControl.ShadowFadeIn();
                o.ShadowShown = true;
                After(o, attack.Lock - ShadowFadeLead, () =>
                {
                    if (o.ShadowStrike != strike || !o.ShadowShown) return;
                    shadow.ActorControl.ShadowFadeOut();
                    o.ShadowShown = false;
                });
            }
            PetAct(o, attack.ActionId, 0f, attack.Lock, at, marker: true);
            LeaveWhenSpent(o, attack.Lock + ShadowLeaveAfter);
        });
    }

    private void LeaveWhenSpent(Owned o, float after)
    {
        if (o.ShadowStrikes > 0 || o.ShadowKamaitachi) return;
        if (after <= 0f) Remove(o);
        else After(o, after, () => Remove(o));
    }

    private void ShadowLeaves(Owned o)
    {
        o.Generation++;
        o.Coming = null;
        o.ShadowStrikes = 0;
        o.ShadowKamaitachi = o.ShadowShown = false;
        SendBuddy(o, 0, NoTarget);
        if (o.Pet is not { } shadow) return;
        o.Pet = null;
        shadow.ActorControl.Withdraw();
        fading.Add(shadow);
        After(null, ShadowDespawn, () =>
        {
            fading.Remove(shadow);
            shadow.Despawn();
        });
    }

    // ── The fairy's own heals ────────────────────────────────────────────────

    private void TickAuto(Owned o, SimPet pet)
    {
        if (pet.Dismissed || clock < o.NextAuto || clock < o.BusyUntil || pet.Kind is not (PetKind.Eos or PetKind.Seraph)) return;
        // Tethered by Fey Union she does nothing else.
        if (o.Union.IsAlive() && clock < o.UnionUntil) return;
        var injured = (world?.Party.ActiveMembers() ?? [])
            .Where(m => m.Proxy is { MaxHealth: > 0 } p && p.Health < p.MaxHealth && Vector2Distance(pet, m) <= AutoRange + m.HitboxRadius)
            .OrderBy(m => (double)m.Proxy!.Health / m.Proxy.MaxHealth)
            .FirstOrDefault();
        if (injured is null) return;
        o.NextAuto = clock + HealEvery;
        Resolve(o, pet, pet.Kind == PetKind.Seraph ? SeraphicVeil : Embrace, LockHeal, injured, friendly: true);
    }

    // The character a press names, enemy or member.
    private SimCharacter? Find(ulong targetId)
    {
        if (world is null || (uint)targetId is 0 or NoTarget) return null;
        foreach (var enemy in world.Children.OfType<SimEnemy>())
            if ((ulong)enemy.GameObjectId == targetId) return enemy;
        return world.Party.ActiveMembers().FirstOrDefault(m => (ulong)m.GameObjectId == targetId);
    }
}
