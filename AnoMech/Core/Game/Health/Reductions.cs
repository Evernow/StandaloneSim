using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.Game.Health;

// What gets through of a hit past everything up on its target and on the enemy that deals it.
internal static class Reductions
{
    // On a party member, besides what Mitigation knows of the tanks' and the damage dealers'.
    private static readonly Dictionary<ushort, Mitigation> OfHealers = new()
    {
        // WHM
        [1873] = new(Damage: 0.10f),   // Temperance
        [1219] = new(Damage: 0.10f),   // Confession
        [2708] = new(Damage: 0.15f),   // Aquaveil

        // SCH
        [299]  = new(Damage: 0.10f),   // Sacred Soil
        [317]  = new(Magic: 0.05f),    // Fey Illumination
        [1875] = new(Magic: 0.05f),    // Seraphic Illumination
        [2711] = new(Damage: 0.10f),   // Desperate Measures (Expedient)

        // AST
        [849]  = new(Damage: 0.10f),   // Collective Unconscious
        [2717] = new(Damage: 0.10f),   // Exaltation
        [3890] = new(Damage: 0.10f),   // the Bole
        [3896] = new(Damage: 0.10f),   // Sun Sign

        // SGE
        [2618] = new(Damage: 0.10f),   // Kerachole
        [2619] = new(Damage: 0.10f),   // Taurochole
        [3003] = new(Damage: 0.10f),   // Holos

        // PLD, on those behind
        [1176] = new(Damage: 0.15f),   // Passage of Arms
    };

    private static readonly HashSet<ushort> OnEnemies = [1193, 1195, 1203, 860];

    private static Mitigation? Of(ushort statusId)
        => OfHealers.TryGetValue(statusId, out var healer) ? healer : Mitigation.ByStatusId.TryGetValue(statusId, out var other) ? other : null;

    public static bool OnParty(ushort statusId) => !OnEnemies.Contains(statusId) && Of(statusId) is { } m && (m.Damage > 0f || m.Magic > 0f || m.Physical > 0f);
    public static bool OnEnemy(ushort statusId) => OnEnemies.Contains(statusId);

    public static float MaxHpGain(ushort statusId) => statusId switch { Protraction => 0.10f, HpPenalty => -0.99f, _ => Of(statusId)?.MaxHp ?? 0f };
    private const ushort Protraction = 2710, HpPenalty = 3401;

    // The share that gets through. An HP floor lets the whole hit through.
    public static float Through(IEnumerable<ushort> onTarget, IEnumerable<ushort> onDealer, DamageType type, int level)
    {
        var through = 1f;
        foreach (var id in onTarget.Where(id => !OnEnemies.Contains(id)).Distinct()) through *= Past(id, type, level);
        foreach (var id in onDealer.Where(OnEnemies.Contains).Distinct()) through *= Past(id, type, level);
        return through;
    }

    private static float Past(ushort statusId, DamageType type, int level)
    {
        if (Of(statusId) is not { } m || StopsAtOne(statusId) || m.IsInvulnerability && type.IgnoresInvulnerability) return 1f;
        var all = level >= 98 && m.DamageFrom98 > 0f ? m.DamageFrom98 : m.Damage;
        return (1f - all) * (1f - (type.IsMagic ? m.Magic : type.IsPhysical ? m.Physical : 0f));
    }

    // Holmgang, Living Dead and what it turns into.
    public static bool StopsAtOne(ushort statusId) => statusId is 409 or 810 or 811 or 3255;
}
