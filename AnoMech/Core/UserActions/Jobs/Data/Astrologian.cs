using System.Collections.Generic;

namespace AnoMech.Core.UserActions;

internal static unsafe partial class JobActions
{
    private const ushort NeutralSect = 1892, NeutralSectBarrier = 1921, Horoscope = 1890, HoroscopeHelios = 1891;

    // A Helios heal: its regen, the Neutral Sect barrier, and Horoscope upgraded on whoever holds it.
    private static IActionEffect[] HeliosHeal(ushort regen) =>
    [
        TargetStatus(regen, 15f), WhileSelf(NeutralSect, TargetStatus(NeutralSectBarrier, 30f)),
        UpgradeOnRecipients(Horoscope, HoroscopeHelios, 30f),
    ];

    private static JobTable Astrologian() => new(JobId.Astrologian)
    {
        // The deck (Draws, Play, Minor Arcana) and the Earthly Star / Horoscope buttons: AstrologianStateHandler.
        Actions = new()
        {
            [3599]  = [EnemyStatus(838, 30f)],    // Combust
            [3608]  = [EnemyStatus(843, 30f)],    // Combust II (the lv70 form)
            [16554] = [EnemyStatus(1881, 30f)],   // Combust III
            [3594]  = [AtLevel(36, Random(0.15f, Status(815, 15f)))],   // Benefic → Enhanced Benefic II (trait 124)
            [3595]  = [TargetStatus(835, 15f), WhileSelf(NeutralSect, TargetStatus(NeutralSectBarrier, 30f))],   // Aspected Benefic
            [3600]  = [UpgradeOnRecipients(Horoscope, HoroscopeHelios, 30f)],   // Helios
            [3601]  = HeliosHeal(836),            // Aspected Helios
            [37030] = HeliosHeal(3894),           // Helios Conjunction
            [3606]  = [Status(841, 15f)],         // Lightspeed
            [3612]  = [Status(845, 20f), TargetStatus(846, 20f)],   // Synastry
            // Collective Unconscious: the ring (ends on the Astrologian's next action), 10% for 30y, Wheel of Fortune within 8y.
            [3613]  = [Status(848, 18f), TargetStatus(849, 10f), PartyWithin(8f, 956, 15f)],
            // Divination on the party; Divining from 92 (trait 632).
            [16552] = [TargetStatus(1878, 20f), Unlocks(37029, Status(3893, 30f))],
            [16553] = [TargetStatus(1879, 15f)],  // Celestial Opposition
            [7439]  = [StatusThen(1224, 10f, 1248, 10f)],   // Earthly Star: Earthly → Giant Dominance, then it detonates
            [37017] = [RestoreMana(20)],          // Astral Draw
            [37018] = [RestoreMana(20)],          // Umbral Draw
            [37023] = [TargetStatus(3887, 15f)],  // the Balance
            [37024] = [TargetStatus(3888, 15f)],  // the Arrow
            [37025] = [TargetStatus(3892, 30f)],  // the Spire
            [37026] = [TargetStatus(3889, 15f)],  // the Spear
            [37027] = [TargetStatus(3890, 15f)],  // the Bole
            [37028] = [TargetStatus(3891, 15f)],  // the Ewer
            [16556] = [TargetStatus(1889, 30f)],  // Celestial Intersection
            [16557] = [TargetStatus(Horoscope, 10f)],   // Horoscope: party 30y
            [16558] = [RemoveFromRecipients(Horoscope, HoroscopeHelios)],   // its second reading heals and ends them
            // Neutral Sect; Suntouched from 100 (trait 635).
            [16559] = [Status(NeutralSect, 20f), Unlocks(37031, Status(3895, 30f))],
            [37031] = [TargetStatus(3896, 15f)],  // Sun Sign: party 30y
            [25873] = [TargetStatus(2717, 8f)],   // Exaltation
            [25874] = [TargetStatus(2718, 15f)],  // Macrocosmos: party 20y
            [25875] = [RemoveFromRecipients(2718)],   // Microcosmos: every Macrocosmos heals and ends
        },
        Clears = new()
        {
            [3893] = [ActionId(37029)],   // Divining: Oracle
            [3895] = [ActionId(37031)],   // Suntouched: Sun Sign
            [815]  = [ActionId(3610)],    // Enhanced Benefic II: Benefic II
            [1224] = [ActionId(8324)], [1248] = [ActionId(8324)],   // Stellar Detonation ends either Dominance
            [848]  = [new AnyActionPredicate()],   // Collective Unconscious: "ends upon using another action"
        },
    };

    private static IActionEffect WhileSelf(ushort statusId, params IActionEffect[] inner) => new WhileSelfEffect(statusId, inner);

    // Effects that land only while the caster holds a status (Neutral Sect's barriers).
    private sealed class WhileSelfEffect(ushort statusId, IActionEffect[] inner) : IActionEffect
    {
        public void Apply(ActionContext ctx)
        {
            if (!ctx.Caster.HasStatus(statusId)) return;
            foreach (var e in inner) e.Apply(ctx);
        }
    }

}
