using System.Collections.Generic;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

// What one status contributes to surviving a hit. Everything is a fraction (0.20f = 20%)
// except ShieldPotency; a status sets only what it grants. ShieldHp and MaxHp are fractions
// of the target's max HP.
public readonly record struct Mitigation(
    float Damage = 0f, float Magic = 0f, float Physical = 0f, float DamageFrom98 = 0f,
    float ShieldHp = 0f, float ShieldPotency = 0f, float MaxHp = 0f)
{
    // Rough: fitted to a tank's own shields. A healer's potency is worth more HP per point.
    public const float ShieldHpPerPotency = 0.00015f;

    private const float Invulnerable = 1f;

    // Off, no hit checks mitigation, so nothing a bot could press would change the outcome. A peer
    // goes by its host's setting: the host's checks decide who lives.
    public static bool Required => (Plugin.Multiplayer?.HostRequiresTankMitigation ?? Plugin.Config.EnableTankMitigation) && Natives.UserActions.Enabled;

    public bool IsShield => ShieldHp > 0f || ShieldPotency > 0f;
    public bool IsInvulnerability => Damage >= Invulnerable;

    // What Living Dead turns into as it holds, where hits take real HP.
    public const ushort WalkingDead = 811, UndeadRebirth = 3255;

    private float ShieldFractionOfMaxHp => ShieldHp + ShieldPotency * ShieldHpPerPotency;

    public static readonly IReadOnlyDictionary<ushort, Mitigation> ByStatusId = new Dictionary<ushort, Mitigation>
    {
        // Tank role
        [1191] = new(Damage: 0.20f),   // Rampart
        [1193] = new(Damage: 0.10f),   // Reprisal (on the enemy)

        // Melee / caster role (on the enemy)
        [1195] = new(Physical: 0.10f, Magic: 0.05f),   // Feint
        [1203] = new(Physical: 0.05f, Magic: 0.10f),   // Addle

        // PLD
        [82]   = new(Damage: Invulnerable),                   // Hallowed Ground
        [74]   = new(Damage: 0.30f),   // Sentinel
        [3829] = new(Damage: 0.40f),   // Guardian
        [3830] = new(ShieldPotency: 1000f),   // Guardian's Will
        [77]   = new(Damage: 0.20f),   // Bulwark (guaranteed block; the real reduction scales with the shield)
        [1856] = new(Damage: 0.15f),   // Sheltron
        [2674] = new(Damage: 0.15f),   // Holy Sheltron
        [2675] = new(Damage: 0.15f),   // Knight's Resolve
        [1174] = new(Damage: 0.10f),   // Intervention
        [1362] = new(ShieldHp: 0.10f), // Divine Veil
        [196]  = new(Damage: 0.80f),   // Last Bastion

        // WAR
        [409]  = new(Damage: Invulnerable),   // Holmgang
        [89]   = new(Damage: 0.30f),   // Vengeance
        [3832] = new(Damage: 0.40f),   // Damnation
        [87]   = new(MaxHp: 0.20f),    // Thrill of Battle
        [735]  = new(Damage: 0.10f),   // Raw Intuition
        [2678] = new(Damage: 0.10f),   // Bloodwhetting
        [2679] = new(Damage: 0.10f),   // Stem the Flow
        [2680] = new(ShieldPotency: 400f),    // Stem the Tide
        [1858] = new(Damage: 0.10f),   // Nascent Glint
        [1457] = new(ShieldHp: 0.15f), // Shake It Off
        [863]  = new(Damage: 0.80f),   // Land Waker

        // DRK
        [810]  = new(Damage: Invulnerable),   // Living Dead
        [747]  = new(Damage: 0.30f),   // Shadow Wall
        [3835] = new(Damage: 0.40f),   // Shadowed Vigil
        [746]  = new(Magic: 0.20f, Physical: 0.10f),   // Dark Mind
        [2682] = new(Damage: 0.10f),   // Oblation
        [1178] = new(ShieldHp: 0.25f), // The Blackest Night
        [1894] = new(Magic: 0.10f, Physical: 0.05f),   // Dark Missionary
        [864]  = new(Damage: 0.80f),   // Dark Force

        // GNB
        [1836] = new(Damage: Invulnerable),   // Superbolide
        [1834] = new(Damage: 0.30f),   // Nebula
        [3838] = new(Damage: 0.40f, MaxHp: 0.20f),     // Great Nebula
        [1832] = new(Damage: 0.10f),   // Camouflage
        [1840] = new(Damage: 0.15f),   // Heart of Stone
        [2683] = new(Damage: 0.15f),   // Heart of Corundum
        [2684] = new(Damage: 0.15f),   // Clarity of Corundum
        [1839] = new(Magic: 0.10f, Physical: 0.05f),   // Heart of Light
        [1898] = new(ShieldPotency: 200f),    // Brutal Shell
        [1931] = new(Damage: 0.80f),   // Gunmetal Soul

        // SAM
        [1232] = new(Damage: 0.10f),   // Third Eye (the next hit)
        [3853] = new(Damage: 0.10f),   // Tengentsu (the next hit)
        [3854] = new(Damage: 0.10f),   // Tengentsu's Foresight

        // RPR
        [2596] = new(ShieldHp: 0.10f), // Crest of Time Borrowed
        [2597] = new(ShieldHp: 0.10f), // the same, from 84

        // BRD / MCH / DNC: one exclusion group, so only one holds at a time.
        [1934] = new(Damage: 0.10f, DamageFrom98: 0.15f),   // Troubadour
        [1951] = new(Damage: 0.10f, DamageFrom98: 0.15f),   // Tactician
        [1826] = new(Damage: 0.10f, DamageFrom98: 0.15f),   // Shield Samba
        [860]  = new(Damage: 0.10f),   // Dismantled (on the enemy)

        // MNK
        [1179] = new(Damage: 0.20f),   // Riddle of Earth

        // NIN
        [488]  = new(ShieldHp: 0.20f), // Shade Shift

        // BLM
        [168]  = new(ShieldHp: 0.30f), // Manaward

        // SMN
        [2702] = new(ShieldHp: 0.20f), // Radiant Aegis

        // RDM
        [2707] = new(Magic: 0.10f),    // Magick Barrier

        // PCT
        [3686] = new(ShieldHp: 0.20f), // Tempera Coat
        [3687] = new(ShieldHp: 0.10f), // Tempera Grassa
    };

    // The single damage reduction that would let a full-HP target survive the same hit, 0..1:
    // 0.5 means a hit of twice its max HP is survivable. Percentage reductions stack
    // multiplicatively and shrink the hit; shields and bonus max HP add to the pool it lands on.
    public static float Effective(IEnumerable<ushort> statusIds, DamageType type)
    {
        // The whole party is synced to one level.
        var from98 = Natives.PlayerActionState.Level >= 98;
        var taken = 1f;
        var pool = 1f;
        foreach (var id in statusIds)
        {
            if (!ByStatusId.TryGetValue(id, out var m) || type.IgnoresInvulnerability && m.IsInvulnerability) continue;
            taken *= (1f - (from98 && m.DamageFrom98 > 0f ? m.DamageFrom98 : m.Damage)) * (1f - (type.IsMagic ? m.Magic : type.IsPhysical ? m.Physical : 0f));
            pool += m.ShieldFractionOfMaxHp + m.MaxHp;
        }
        return 1f - taken / pool;
    }

    // Banked shield as a fraction of max HP: what the gold overlay on the HP bar shows.
    public static float ShieldFraction(IEnumerable<ushort> statusIds)
    {
        var shield = 0f;
        foreach (var id in statusIds)
            if (ByStatusId.TryGetValue(id, out var m))
                shield += m.ShieldFractionOfMaxHp;
        return shield;
    }

    // A shield is used up by the hit it was counted against. A status carries either a
    // shield or a reduction, never both, so dropping the whole status loses nothing else.
    public static void SpendShields(SimCharacter target)
    {
        foreach (var status in new List<SimStatus>(target.Protections))
            if (ByStatusId.TryGetValue(status.StatusId, out var m) && m.IsShield)
                target.RemoveStatus(status.StatusId);
    }
}
