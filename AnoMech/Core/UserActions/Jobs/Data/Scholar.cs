using System.Collections.Generic;

namespace AnoMech.Core.UserActions;

internal static unsafe partial class JobActions
{
    private const ushort Recitation = 1896;
    public const int SacredSoilUpgrade = 78;
    public const ushort SacredSoilStatus = 298, SacredSoilRegenStatus = 1944;

    private static JobTable Scholar() => new(JobId.Scholar)
    {
        // Barriers (Galvanize/Catalyze), the fairy and its gauge: ScholarStateHandler.
        Actions = new()
        {
            // The fairy's orders, landing with its action (Eos's, or Seraph's while she is out).
            [16537] = [FairyOrder(803, 315, 16550, 1874, 21f)],     // Whispering Dawn / Angel's Whisper
            [16538] = [FairyOrder(805, 317, 16551, 1875, 20f)],     // Fey Illumination / Seraphic Illumination
            [16546] = [FairyOrder(16547, 1917, 16547, 1917, 30f)],  // Consolation
            [188]   = [Below(SacredSoilUpgrade, Status(SacredSoilStatus, 15f)), AtLevel(SacredSoilUpgrade, Status(SacredSoilRegenStatus, 15f))],   // Sacred Soil: whoever stands in it (ScholarStateHandler)
            [17864] = [EnemyStatus(179, 30f)],    // Bio
            [17865] = [EnemyStatus(189, 30f)],    // Bio II (the lv70 form)
            [16540] = [EnemyStatus(1895, 30f)],   // Biolysis
            [166]   = [Gauge(SchAetherflow, 3), RestoreMana(20)],   // Aetherflow
            [3587]  = [Gauge(SchAetherflow, 3), Status(791, 30f)],  // Dissipation
            [7434]  = [TargetStatus(1220, 45f, 50)],  // Excogitation
            [3586]  = [Status(792, 15f)],         // Emergency Tactics
            [37037] = [Status(792, 15f)],         // Emergency Tactics, its Seraphism form
            // Chain Stratagem on the enemy; Impact Imminent from 92 (trait 627).
            [7436]  = [EnemyStatus(1221, 20f), EvenImmune(Unlocks(37012, Status(3882, 30f)))],
            [37012] = [EnemyStatus(3883, 15f)],   // Baneful Impaction
            [16542] = [Status(Recitation, 15f)],
            [25867] = [TargetStatus(2710, 10f)],  // Protraction
            [25868] = [TargetStatus(2712, 10f, 30), TargetStatus(2711, 20f)],   // Expedient → Expedience + Desperate Measures
            // Seraphism: the party's 3885 is its aura (ScholarStateHandler); Emergency Tactics' recast is reset.
            [37014] = [Status(3884, 20f), ReduceRecast(3586, 15f)],
        },
        Clears = new()
        {
            [3882] = [ActionId(37012)],
            // The tooltip's four (Succor below 96, Concitation from it); Manifestation/Accession aren't listed.
            [Recitation] = [ActionId(185), ActionId(186), ActionId(37013), ActionId(3583), ActionId(7434)],
        },
        // Recitation: "without consuming resources" — Aetherflow here, MP in ManaHandler.
        FreeUnder = new()
        {
            [3583] = Recitation,   // Indomitability
            [7434] = Recitation,   // Excogitation
        },
        CostGauges = new()
        {
            [30] = [SchAetherflow],
        },
    };
}
