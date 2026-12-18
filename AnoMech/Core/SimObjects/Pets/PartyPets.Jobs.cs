using System.Collections.Generic;
using System.Linq;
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
    private const float SeraphSeconds = 22f, DissipationSeconds = 30.5f, DemiSeconds = 15f, EgiSeconds = 6.1f;

    // Fairy orders and Radiant Aegis land 0.1-0.25 / 0.24-0.39 s after the press.
    private const float OrderDelay = 0.17f, FeyBlessingDelay = 0.1f, AegisDelay = 0.31f;
    // The demi's attack follows its owner's spell by about 0.6 s, 1.08 s at level 70.
    private const float DemiAttackDelay = 0.6f, DemiAttackDelayAt70 = 1.08f;
    private const float EnkindleDelay = 0.19f, EverlastingFlightDelay = 1f, EgiActionDelay = 2.1f;

    // The fairy's own heals on an injured member in range: every 3.2-3.9 s (median 3.32) for Eos's
    // Embrace, 3.5-4 s for Seraph's Seraphic Veil.
    private const float EmbraceEvery = 3.32f, VeilEvery = 3.75f, AutoFirstDelay = 1f, AutoRange = 40f;

    private const uint SummonEos = 17215, SummonSeraph = 16545, Dissipation = 3587, Aetherpact = 7437;
    private const uint WhisperingDawn = 16537, FeyIllumination = 16538, FeyBlessing = 16543, Consolation = 16546;
    private const uint WhisperingDawnPet = 803, FeyIlluminationPet = 805, FeyBlessingPet = 16544, ConsolationPet = 16547;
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
    ];

    // The rotation's own GCD and oGCD locks.
    private const float LockShort = 0.6f, LockHeal = 1.1f, LockOrder = 1.6f, LockMid = 2.1f;

    // An owner's press, from every client's own player here, a bot's press, or a remote seat's
    // relayed to the host. `targetId` is the press's target.
    public void OwnerAction(SimCharacter owner, uint actionId, ulong targetId)
    {
        if (!Spawns || world is null || owner.Dead) return;
        var o = Get(owner);
        var level = LevelOf(owner);
        var target = Find(targetId);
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
                FairyOrder(o, IsSeraph(o) ? AngelsWhisperPet : WhisperingDawnPet, OrderDelay);
                break;
            case FeyIllumination:
                FairyOrder(o, IsSeraph(o) ? SeraphicIlluminationPet : FeyIlluminationPet, OrderDelay);
                break;
            case FeyBlessing:
                FairyOrder(o, FeyBlessingPet, FeyBlessingDelay);
                break;
            case Consolation:
                FairyOrder(o, ConsolationPet, OrderDelay);
                break;
            case Aetherpact when target is not null:
                // Fey Union's tether action was never seen in a replay: UNVERIFIED that the fairy plays it.
                PetAct(o, FeyUnionPet, OrderDelay, LockShort, target, friendly: true);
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
                if (demi == PetKind.DemiPhoenix) PetAct(o, EverlastingFlight, EverlastingFlightDelay, LockShort, null, friendly: true);
                After(o, DemiSeconds, () => Return(o, PetKind.Carbuncle));
                break;
            case var egi when EgiOf(egi, level) is { } kind:
                o.Target = target;
                Summon(o, kind, EgiSpawn);
                PetAct(o, EgiAction(kind), EgiActionDelay, level >= EgiTraitLevel ? 4.1f : LockMid, target);
                After(o, EgiSeconds, () => Return(o, PetKind.Carbuncle));
                break;
            case var spell when DemiAttack(o, spell) is { } attack:
                PetAct(o, attack, level <= 70 ? DemiAttackDelayAt70 : DemiAttackDelay, LockOrder, target);
                break;
            case var enkindle when Enkindled(o, enkindle) is { } blast:
                PetAct(o, blast, EnkindleDelay, LockMid, target);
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
            case RookOverdrive when o.Pet?.Kind == PetKind.Rook:
                // Retail's Overdrive was never seen in a replay: the Overload it forces, then the 0.06 s
                // to removal a natural one takes.
                o.Generation++;
                PetAct(o, RookOverload, 0f, LockHeal, o.Target);
                After(o, 0.06f, () => Remove(o));
                break;
            case QueenOverdrive when o.Pet?.Kind == PetKind.Queen:
                // UNVERIFIED (never seen): the Pile Bunker it forces, then the rest of a natural finish.
                o.Generation++;
                PetAct(o, PileBunker, 0f, LockMid, o.Target);
                var finish = 6.5f;
                if (level >= CrownedColliderLevel) PetAct(o, CrownedCollider, 2f, 5.1f, o.Target);
                else finish = 4.5f;
                After(o, finish, () => Remove(o));
                break;

            // Dark Knight.
            case LivingShadow:
                o.Target = target;
                Summon(o, PetKind.Esteem, EsteemSpawn);
                Esteem(o, level, target);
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

    // The fairy's order, on every member in its row's radius around it.
    private void FairyOrder(Owned o, uint petActionId, float delay)
    {
        if (!IsFairy(o)) return;
        PetAct(o, petActionId, delay, LockOrder, null, friendly: true);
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
        var at = (ulong)(target ?? o.Owner).GameObjectId;
        using var result = ActionResult.Begin(pet, petActionId, at, o.Owner, PotencyScale(o, pet));
        Landed(o.Owner, petActionId, pet);
        IReadOnlyList<SimCharacter> reached = friendly
            ? ActionTargets.Friendly(new ActionContext(petActionId, at, pet, System.Random.Shared))
            : target.IsAlive() ? [target!] : [];
        pet.Act(petActionId, animationLock, target, result, reached, marker);
    }

    // "Potency increases as Battery Gauge exceeds required cost": the tooltips' potencies are at the
    // cost, 50, and double at 100. Only the local player's gauge is kept; anyone else's robot plays
    // full battery's timeline, so it hits as full battery.
    private const int BatteryCost = 50, FullBattery = 100;

    private static double PotencyScale(Owned o, SimPet pet)
    {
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

    private static uint EgiAction(PetKind kind) => kind switch
    {
        PetKind.RubyIfrit => 25852,
        PetKind.TopazTitan => 25853,
        PetKind.EmeraldGaruda => 25854,
        PetKind.IfritEgi => 25849,
        PetKind.TitanEgi => 25850,
        _ => 25851,
    };

    // The demi's attack after its owner's spells: Astral Impulse / Flare, Fountain of Fire / Brand of
    // Purgatory, Umbral Impulse / Flare, and Deathflare, Rekindle, Sunflare. The flares come from the
    // tooltips; the replays show the impulses.
    private static uint? DemiAttack(Owned o, uint actionId) => (o.Pet?.Kind, actionId) switch
    {
        (PetKind.DemiBahamut, 25820 or 25821 or 3582) => 7428,
        (PetKind.DemiPhoenix, 16514 or 16515 or 25830) => 16519,
        (PetKind.SolarBahamut, 36994 or 36995 or 36996) => 36993,
        _ => null,
    };

    private static uint? Enkindled(Owned o, uint actionId) => (o.Pet?.Kind, actionId) switch
    {
        (PetKind.DemiBahamut, 7429) => 7449,
        (PetKind.DemiPhoenix, 16516) => 16518,
        (PetKind.SolarBahamut, 36998) => 36999,
        _ => null,
    };

    // ── Machinist ────────────────────────────────────────────────────────────

    private const float VolleyFirst = 2.7f, VolleyEvery = 1.65f, OverloadAt = 9.6f, RookRemovedAt = 9.66f;

    private void Rook(Owned o, SimCharacter? target)
    {
        for (var at = VolleyFirst; at < OverloadAt - LockShort; at += VolleyEvery) PetAct(o, VolleyFire, at, LockShort, target);
        PetAct(o, RookOverload, OverloadAt, LockHeal, target);
        After(o, RookRemovedAt, () => Remove(o));
    }

    // At full battery (the only one measured): the first action 5.5-6 s after the press, Roller Dash
    // in place of it out of melee with the next 3.2 s on, Arm Punch every 1.55 s, Pile Bunker at 13.5 s,
    // Crowned Collider at 15.5 s (from 86), gone at 20 s. How battery shortens it is UNVERIFIED.
    private const float QueenFirst = 5.75f, PunchEvery = 1.55f, DashRecovery = 3.2f, PileBunkerAt = 13.5f, CrownedColliderAt = 15.5f;
    private const float QueenGoneAt = 20f, QueenGoneWithoutCollider = 18f;
    private const int CrownedColliderLevel = 86;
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
        var gone = QueenGoneWithoutCollider;
        if (level >= CrownedColliderLevel)
        {
            PetAct(o, CrownedCollider, CrownedColliderAt, 5.1f, o.Target);
            gone = QueenGoneAt;
        }
        After(o, gone, () => Remove(o));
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
    private const float BunshinSeconds = 30f, KamaitachiReadySeconds = 45f;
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
        if (pet.Dismissed || clock < o.NextAuto || pet.Kind is not (PetKind.Eos or PetKind.Seraph)) return;
        var injured = (world?.Party.ActiveMembers() ?? [])
            .Where(m => m.Proxy is { MaxHealth: > 0 } p && p.Health < p.MaxHealth && Vector2Distance(pet, m) <= AutoRange + m.HitboxRadius)
            .OrderBy(m => (double)m.Proxy!.Health / m.Proxy.MaxHealth)
            .FirstOrDefault();
        if (injured is null) return;
        var (action, every) = pet.Kind == PetKind.Seraph ? (SeraphicVeil, VeilEvery) : (Embrace, EmbraceEvery);
        o.NextAuto = clock + every;
        Resolve(o, pet, action, LockHeal, injured, friendly: true);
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
