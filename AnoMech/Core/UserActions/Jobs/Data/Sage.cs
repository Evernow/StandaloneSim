using System.Collections.Generic;

namespace AnoMech.Core.UserActions;

internal static unsafe partial class JobActions
{
    private const ushort Eukrasia = 2606, Zoe = 2611;

    private static JobTable Sage() => new(JobId.Sage)
    {
        // The Eukrasian forms' MP (cost type 70) and Soteria's Kardia stacks: SageStateHandler.
        Actions = new()
        {
            [24290] = [Status(Eukrasia, 0f), Gauge(SgeEukrasia, 1)],   // Eukrasia (toggle, no expiry)
            [24291] = [Gauge(SgeEukrasia, -1), TargetStatus(2607, 30f)],   // Eukrasian Diagnosis
            [24292] = [Gauge(SgeEukrasia, -1), TargetStatus(2609, 30f)],   // Eukrasian Prognosis: party 20y
            [37034] = [Gauge(SgeEukrasia, -1), TargetStatus(2609, 30f)],   // Eukrasian Prognosis II
            [24293] = [Gauge(SgeEukrasia, -1), EnemyStatus(2614, 30f)],    // Eukrasian Dosis (the lv70 form)
            [24308] = [Gauge(SgeEukrasia, -1), EnemyStatus(2615, 30f)],    // Eukrasian Dosis II
            [24314] = [Gauge(SgeEukrasia, -1), EnemyStatus(2616, 30f)],    // Eukrasian Dosis III
            [37032] = [Gauge(SgeEukrasia, -1), EnemyStatus(3897, 30f)],    // Eukrasian Dyskrasia (excludes E. Dosis III)
            [24285] = [Status(2604, 0f), MoveTargetStatus(2605)],   // Kardia → Kardion on one member at a time
            [24294] = [Status(2610, 15f, 4)],     // Soteria: 4 stacks
            [24300] = [Status(Zoe, 30f)],
            [24296] = [RestoreMana(7)],           // Druochole
            [24298] = [TargetStatus(2618, 15f), AtLevel(78, TargetStatus(2938, 15f)), RestoreMana(7)],   // Kerachole (+ Kerakeia, trait 375)
            [24299] = [RestoreMana(7)],           // Ixochole
            [24303] = [TargetStatus(2619, 15f), RestoreMana(7)],   // Taurochole (excludes Kerachole)
            [24301] = [RemoveFromRecipients(2607, 2609)],          // Pepsis
            [24288] = [TargetStatus(2617, 15f)],  // Physis (below 60)
            // Physis II; Autophysis 15 s from 98 (trait 638).
            [24302] = [TargetStatus(2620, 15f), Below(98, TargetStatus(2621, 10f)), AtLevel(98, TargetStatus(2621, 15f))],
            [24305] = [TargetStatus(2612, 15f), TargetStatus(2642, 15f, 5)],   // Haima + 5 Haimatinon
            [24311] = [TargetStatus(2613, 15f), TargetStatus(2643, 15f, 5)],   // Panhaima + 5 Panhaimatinon
            [24310] = [TargetStatus(3003, 20f), TargetStatus(3365, 30f)],      // Holos + Holosakos
            [24317] = [TargetStatus(2622, 10f)],  // Krasis
            [24309] = [Gauge(SgeAddersgall, 1)],  // Rhizomata → +1 Addersgall (passive fill in TimedGauges)
            [37035] = [Status(3898, 20f), TargetStatus(3899, 20f)],   // Philosophia + Eudaimonia on the party
        },
        Clears = new()
        {
            [Eukrasia] = [ActionId(24291), ActionId(24292), ActionId(24293), ActionId(24308), ActionId(24314), ActionId(37032), ActionId(37034)],
            // Zoe: "your next healing spell".
            [Zoe] = [ActionId(24284), ActionId(24286), ActionId(24291), ActionId(24292), ActionId(37034), ActionId(24318)],
        },
        CostGauges = new()
        {
            [68] = [SgeAddersgall],
            [69] = [SgeAddersting],
        },
        // Addersgall fills out of combat too (trait 370), so a Sage walks into a pull with all 3.
        StartingResources = [SetGauge(SgeAddersgall, 3)],
        TimedGauges =
        [
            new(JobId.Sage, SgeAddersgall, 20f, decay: false, writeTimer: (jgm, v) => jgm->Sage.AddersgallTimer = (short)v), // Addersgall: +1 every 20s, in or out of combat (trait 370)
        ],
    };
}
