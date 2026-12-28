using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Core.UserActions.Jobs;

// Pictomancer's Motif -> Canvas -> Muse pipeline (the CanvasFlags / CreatureFlags bitfields a scalar
// ResourceGauge can't hold), Starry Muse's landscape (Hyperphantasia spent and Inspiration held only
// inside it, Rainbow Bright when the last stack goes), and Tempera's recast refund when its barrier is
// used up. PalleteGauge, Paint and the other statuses are the JobActions table's.
//
// CreatureFlags holds the depictions Pom(1) / Wings(2) / Claw(4) that pick the next Creature Motif, and
// the Moogle(16) / Madeen(32) portraits. Ids arrive GetAdjustedActionId-resolved, so a Living Muse press
// is the concrete Pom/Winged/Clawed/Fanged Muse.
internal sealed unsafe class PictomancerStateHandler : IUserActionHandler
{
    private const uint StarryMuse = 34675, TemperaCoat = 34685, TemperaGrassa = 34686, StarPrism = 34681, StarPrismHeal = 34682;
    private const float StarPrismHealsAfter = 1.24f;
    private const ushort Hyperphantasia = 3688, Inspiration = 3689, RainbowBright = 3679;
    private const ushort TemperaCoatStatus = 3686, TemperaGrassaStatus = 3687;
    // A barrier gone with more left than a frame was used up, not run out.
    private const float AbsorbedIfLeft = 0.1f;

    private readonly GroundCircle landscape = new(areaId: 0x6DF, radius: 8f, appears: 0.8f);
    private float coatLeft, grassaLeft;
    private bool coatTraded;

    public void OnScenarioStart()
    {
        landscape.Lift();
        coatLeft = grassaLeft = 0f;
        coatTraded = false;
    }

    public void OnRotationStart()
    {
        if (PlayerJob.Current == JobId.Pictomancer && Plugin.Game?.Player is { } player && player.HasStatus(Hyperphantasia)) landscape.Lay(player.Position);
    }

    public void OnSessionEnd() => landscape.Lift();

    public void OnAction(ActionType actionType, uint actionId)
    {
        if (actionType != ActionType.Action) return;
        if (PlayerJob.Current != JobId.Pictomancer || Plugin.Game?.Player is not { } player) return;
        var level = Natives.PlayerActionState.Level;

        if (actionId == StarryMuse) landscape.Lay(player.Position);
        if (actionId == StarPrism) Plugin.Game.World.PressEvents.Add(StarPrismHealsAfter, () => ActionEffectHandler.Follow(StarPrismHeal));
        if (actionId == TemperaGrassa) coatTraded = true;
        if (actionId == TemperaCoat) coatTraded = false;
        if (SpendsHyperphantasia(actionId) && landscape.Holds(player) && player.HasStatus(Hyperphantasia))
        {
            player.RemoveStatus(Hyperphantasia, stacks: 1);
            if (!player.HasStatus(Hyperphantasia) && level >= 92) player.AddStatus(RainbowBright, 30f).ShownAsFrom(player);
        }

        using var edit = JobGaugeEdit.Begin();
        var jgm = edit.Gauge;
        if (jgm == null) return;
        ref var g = ref jgm->Pictomancer;

        switch (actionId)
        {
            // Motif draws paint the matching canvas (Creature/Weapon/Landscape Motif buttons swap to these):
            case 34664: g.CanvasFlags |= CanvasFlags.Pom;       break;   // Pom Motif
            case 34665: g.CanvasFlags |= CanvasFlags.Wing;      break;   // Wing Motif
            case 34666: g.CanvasFlags |= CanvasFlags.Claw;      break;   // Claw Motif
            case 34667: g.CanvasFlags |= CanvasFlags.Maw;       break;   // Maw Motif
            case 34668: g.CanvasFlags |= CanvasFlags.Weapon;    break;   // Hammer Motif (Weapon Motif swap)
            case 34669: g.CanvasFlags |= CanvasFlags.Landscape; break;   // Starry Sky Motif (Landscape Motif swap)

            // Creature muses: spend the painted creature, depict it. Winged Muse paints the moogle once Pom is
            // depicted; Fanged Muse paints Madeen once Pom, Wings and Claw are, and wipes the depictions.
            case 34670:                                                  // Pom Muse
                g.CanvasFlags &= ~CanvasFlags.Pom;
                g.CreatureFlags |= CreatureFlags.Pom;
                break;
            case 34671:                                                  // Winged Muse
                g.CanvasFlags &= ~CanvasFlags.Wing;
                g.CreatureFlags |= CreatureFlags.Wings;
                if (g.CreatureFlags.HasFlag(CreatureFlags.Pom))
                    g.CreatureFlags |= CreatureFlags.MooglePortait;
                // Below 96 the cycle is Pom, Wing only: the next motif is Pom again.
                if (level < 96) g.CreatureFlags &= ~(CreatureFlags.Pom | CreatureFlags.Wings);
                break;
            case 34672:                                                  // Clawed Muse
                g.CanvasFlags &= ~CanvasFlags.Claw;
                g.CreatureFlags |= CreatureFlags.Claw;
                break;
            case 34673:                                                  // Fanged Muse
                g.CanvasFlags &= ~CanvasFlags.Maw;
                if (g.CreatureFlags.HasFlag(CreatureFlags.Pom | CreatureFlags.Wings | CreatureFlags.Claw))
                    g.CreatureFlags |= CreatureFlags.MadeenPortrait;
                g.CreatureFlags &= ~(CreatureFlags.Pom | CreatureFlags.Wings | CreatureFlags.Claw);
                break;

            case 34674: g.CanvasFlags &= ~CanvasFlags.Weapon;    break;   // Striking Muse (Steel Muse swap)
            case 34675: g.CanvasFlags &= ~CanvasFlags.Landscape; break;   // Starry Muse (Scenic Muse swap)

            case 34676: g.CreatureFlags &= ~CreatureFlags.MooglePortait;  break;   // Mog of the Ages
            case 34677: g.CreatureFlags &= ~CreatureFlags.MadeenPortrait; break;   // Retribution of the Madeen
        }
    }

    // The aetherhue spells, Holy, Comet and Star Prism; not motifs, hammers or Rainbow Drip.
    private static bool SpendsHyperphantasia(uint actionId)
        => actionId is >= 34650 and <= 34663 or 34681;

    public void OnTick(float deltaSeconds)
    {
        if (PlayerJob.Current != JobId.Pictomancer || Plugin.Game?.Player is not { } player)
        {
            landscape.Lift();
            return;
        }

        // Inspiration: inside the landscape while Hyperphantasia lasts; the landscape goes with it.
        if (!player.HasStatus(Hyperphantasia)) landscape.Lift();
        landscape.Tick(player, deltaSeconds);
        var inspired = landscape.Holds(player);
        if (inspired && !player.HasStatus(Inspiration)) player.AddStatus(Inspiration).ShownAsFrom(player);
        else if (!inspired && player.HasStatus(Inspiration)) player.RemoveStatus(Inspiration);

        // Tempera Coat's recast comes back 60 s when its barrier is used up, 30 s when Tempera Grassa's is.
        // Trading the coat for Tempera Grassa isn't using it up.
        var coat = player.FindStatus(TemperaCoatStatus);
        if (coat == null && coatLeft > AbsorbedIfLeft && !coatTraded && !player.Dead) Refund(60f);
        coatLeft = coat?.RemainingTime ?? 0f;
        var grassa = player.FindStatus(TemperaGrassaStatus);
        if (grassa == null && grassaLeft > AbsorbedIfLeft && !player.Dead) Refund(30f);
        grassaLeft = grassa?.RemainingTime ?? 0f;
    }

    private static void Refund(float seconds)
    {
        var state = Natives.PlayerActionState;
        state.AdvanceRecast(state.RecastGroup(TemperaCoat), seconds);
    }
}
