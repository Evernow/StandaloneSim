using System.Collections.Generic;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

internal static unsafe partial class JobActions
{
    private const ushort GnbBloodfest = 5051, GnbBrutalShell = 1898;

    // Cartridge Charge (2), Cartridge Charge II (3); Bloodfest raises the cap to 4 / 6 while it lasts.
    // Excess over the base cap is lost when Bloodfest ends (GunbreakerStateHandler).
    private static readonly ResourceGauge GnbAmmo = new()
    {
        Read = jgm => jgm->Gunbreaker.Ammo,
        Write = (jgm, v) => jgm->Gunbreaker.Ammo = (byte)v,
        Max = 6,
        Cap = () => GnbAmmoCap(Plugin.Game?.Player?.HasStatus(GnbBloodfest) ?? false),
    };

    public static int GnbAmmoCap(bool bloodfest) => Natives.PlayerActionState.Level >= 88 ? bloodfest ? 6 : 3 : bloodfest ? 4 : 2;

    // The Gnashing Fang (1, 2) and Reign of Beasts (3, 4) routes, which drive the button swaps via the
    // game's GetAdjustedActionId. Each route's opener sets its step outright, so either breaks the other.
    private static readonly ResourceGauge GnbAmmoComboStep = new()
    {
        Read = jgm => jgm->Gunbreaker.AmmoComboStep,
        Write = (jgm, v) => jgm->Gunbreaker.AmmoComboStep = (byte)v,
        Max = 4,
    };

    private static JobTable Gunbreaker() => new(JobId.Gunbreaker)
    {
        Actions = new()
        {
            [16139] = [Combo(AtLevel(52, Status(GnbBrutalShell, 30f))), SetGauge(GnbAmmoComboStep, 0)],   // Brutal Shell → barrier (Enhanced Brutal Shell)
            [16145] = [Combo(Gauge(GnbAmmo, 1)), SetGauge(GnbAmmoComboStep, 0)],   // Solid Barrel (+ breaks the routes)
            [16149] = [Combo(Gauge(GnbAmmo, 1)), SetGauge(GnbAmmoComboStep, 0)],   // Demon Slaughter (+ breaks)
            [16137] = [SetGauge(GnbAmmoComboStep, 0)],   // Keen Edge
            [16141] = [SetGauge(GnbAmmoComboStep, 0)],   // Demon Slice
            // Bloodfest's cap first, then the cartridges on top of what is held:
            [16164] = [Status(GnbBloodfest, 30f), Below(88, Gauge(GnbAmmo, 2)), AtLevel(88, Gauge(GnbAmmo, 3)), AtLevel(100, Status(3840, 30f))],   // Bloodfest (+ Ready to Reign)
            // Routes + the Ready-to status that lights the Continuation:
            [16146] = [EvenImmune(SetGauge(GnbAmmoComboStep, 1)), Status(1842, 10f)],   // Gnashing Fang → Ready to Rip
            [16147] = [EvenImmune(SetGauge(GnbAmmoComboStep, 2)), Status(1843, 10f)],   // Savage Claw → Ready to Tear
            [16150] = [SetGauge(GnbAmmoComboStep, 0), Status(1844, 10f)],   // Wicked Talon → Ready to Gouge
            [36937] = [EvenImmune(SetGauge(GnbAmmoComboStep, 3))],   // Reign of Beasts
            [36938] = [EvenImmune(SetGauge(GnbAmmoComboStep, 4))],   // Noble Blood
            [36939] = [SetGauge(GnbAmmoComboStep, 0)],   // Lion Heart
            // buffs / Continuation procs / DoTs:
            [16138] = [Status(1831, 20f), Status(3886, 30f)],   // No Mercy (+ Ready to Break)
            [16162] = [AtLevel(86, Status(2686, 10f))],         // Burst Strike → Ready to Blast (Enhanced Continuation)
            [16163] = [AtLevel(96, Status(3839, 10f))],         // Fated Circle → Ready to Raze (Enhanced Continuation II)
            [16153] = [EnemyStatus(1837, 15f)],                 // Sonic Break → DoT
            [16159] = [EnemyStatus(1838, 15f)],                 // Bow Shock → DoT
            [16142] = [TankStance(1833)],                       // Royal Guard
            [32068] = [Remove(1833)],                           // Release Royal Guard
            // mitigation:
            [16152] = [Status(1836, 10f)],                      // Superbolide
            [16148] = [Status(1834, 15f)],                      // Nebula
            [36935] = [Status(3838, 15f)],                      // Great Nebula
            [16140] = [Status(1832, 20f)],                      // Camouflage
            [16151] = [TargetStatus(1835, 18f)],                // Aurora
            [16160] = [TargetStatus(1839, 15f)],                // Heart of Light
            [16161] = [TargetStatus(1840, 7f), new GnbShareBrutalShellEffect()],   // Heart of Stone (+ Brutal Shell to a party member)
            [25758] = [TargetStatus(2683, 8f), TargetStatus(2684, 4f), TargetStatus(2685, 20f, 50), new GnbShareBrutalShellEffect()],   // Heart of Corundum + Clarity + Catharsis
        },
        Clears = new()
        {
            [1842] = [ActionId(16156), AnyWeaponskill()],   // Ready to Rip:   Jugular Rip   or any WS
            [1843] = [ActionId(16157), AnyWeaponskill()],   // Ready to Tear:  Abdomen Tear  or any WS
            [1844] = [ActionId(16158), AnyWeaponskill()],   // Ready to Gouge: Eye Gouge     or any WS
            [2686] = [ActionId(25759), AnyWeaponskill()],   // Ready to Blast: Hypervelocity or any WS
            [3839] = [ActionId(36936), AnyWeaponskill()],   // Ready to Raze:  Fated Brand   or any WS
            [3840] = [ActionId(36937)],                     // Ready to Reign: Reign of Beasts
            [3886] = [ActionId(16153)],                     // Ready to Break: Sonic Break
        },
        CostGauges = new()
        {
            [55] = [GnbAmmo],
        },
        TimedGauges =
        [
            new(JobId.Gunbreaker, GnbAmmoComboStep, 30f, decay: true, writeTimer: (jgm, v) => jgm->Gunbreaker.MaxTimerDuration = (short)v, readTimer: jgm => jgm->Gunbreaker.MaxTimerDuration),   // the route's time left
        ],
    };
}

// Heart of Stone / Corundum on a party member while the gunbreaker holds Brutal Shell gives them its
// barrier too.
internal sealed class GnbShareBrutalShellEffect : IActionEffect
{
    private const ushort BrutalShell = 1898;
    private const float Seconds = 30f;

    public void Apply(ActionContext ctx)
    {
        if (!ctx.Caster.HasStatus(BrutalShell)) return;
        foreach (var member in ActionTargets.Friendly(ctx))
        {
            if (ReferenceEquals(member, ctx.Caster)) continue;
            member.AddStatus(BrutalShell, Seconds).ShownAsFrom(ctx.Caster);
            if (member is ISimPartyMember slot) HostReport.RoleStatus([slot.Role], BrutalShell, Seconds, 0);
        }
    }
}
