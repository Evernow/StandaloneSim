using System.Collections.Generic;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Core.UserActions;

// Canvases, creature depictions, Hyperphantasia / Inspiration / Rainbow Bright and the Tempera refunds
// are PictomancerStateHandler's. Every spell's MP is cost type 92/96, hence ExtraMpCost.
internal static unsafe partial class JobActions
{
    // The canvases as bits: Pom 1, Hammer 16, Starry Sky 32.
    private const int PctPainted = 0x31;
    private static readonly ResourceGauge PctCanvases = new()
    {
        Read = jgm => (byte)jgm->Pictomancer.CanvasFlags,
        Write = (jgm, v) => jgm->Pictomancer.CanvasFlags = (CanvasFlags)v,
        Max = byte.MaxValue,
    };

    private static JobTable Pictomancer() => new(JobId.Pictomancer)
    {
        // Every pull starts with all three painted.
        StartingResources = [SetGauge(PctCanvases, PctPainted)],
        Actions = new()
        {
            [34650] = [Status(3675, 30f), ExtraMpCost()], [34656] = [Status(3675, 30f), ExtraMpCost()],   // Fire (II) in Red → Aetherhues
            [34653] = [Status(3675, 30f), ExtraMpCost()], [34659] = [Status(3675, 30f), ExtraMpCost()],   // Blizzard (II) in Cyan → Aetherhues
            [34651] = [Status(3676, 30f), ExtraMpCost()], [34657] = [Status(3676, 30f), ExtraMpCost()],   // Aero (II) in Green → Aetherhues II
            [34654] = [Status(3676, 30f), ExtraMpCost()], [34660] = [Status(3676, 30f), ExtraMpCost()],   // Stone (II) in Yellow → Aetherhues II
            // White Paint from the Water and Thunder spells is Enhanced Artistry's (80): a sync below has none.
            [34652] = [Gauge(PctPalette, 25), AtLevel(80, Gauge(PctPaint, 1)), ExtraMpCost()], [34658] = [Gauge(PctPalette, 25), AtLevel(80, Gauge(PctPaint, 1)), ExtraMpCost()], // Water (II) in Blue
            [34655] = [AtLevel(80, Gauge(PctPaint, 1)), ExtraMpCost()], [34661] = [AtLevel(80, Gauge(PctPaint, 1)), ExtraMpCost()],   // Thunder (II) in Magenta: no palette
            [34688] = [Gauge(PctPaint, 1)],                                                                 // Rainbow Drip
            [34662] = [Gauge(PctPaint, -1), ExtraMpCost()], [34663] = [Gauge(PctPaint, -1), ExtraMpCost()], // Holy in White / Comet in Black
            [34683] = [Status(3674, 0f, 3), AtLevel(90, Status(3691, 0f))],   // Subtractive Palette (3 stk) + Monochrome Tones (Enhanced Palette)
            [34674] = [Status(3680, 30f, 3)],                                 // Striking Muse → Hammer Time (3 stk)
            // Starry Muse: party buff + Subtractive Spectrum; Hyperphantasia from 82, Starstruck from 100.
            [34675] = [TargetStatus(3685, 20f), Status(3690, 30f), AtLevel(82, Status(3688, 30f, 5)), Unlocks(34681, Status(3681, 20f))],
            [34685] = [Status(3686, 10f)],                                    // Tempera Coat
            [34686] = [TargetStatus(3687, 10f)],                              // Tempera Grassa (self + party within 30 y)
            [34684] = [AtLevel(84, Status(3684, 5f, 30))],                        // Smudge (Enhanced Smudge)
        },
        Clears = new()
        {
            [3675] = [ActionId(34651), ActionId(34657), ActionId(34654), ActionId(34660)],
            [3676] = [ActionId(34652), ActionId(34658), ActionId(34655), ActionId(34661)],
            [3674] = [ActionId(34653), ActionId(34659), ActionId(34654), ActionId(34660), ActionId(34655), ActionId(34661)],
            [3691] = [ActionId(34663)], [3690] = [ActionId(34683)], [3680] = [ActionId(34678), ActionId(34679), ActionId(34680)],
            [3681] = [ActionId(34681)], [3679] = [ActionId(34688)], [3686] = [ActionId(34686)],
        },
        FreeUnder = new()
        {
            [34683] = 3690,   // Subtractive Palette under Subtractive Spectrum
        },
        CostGauges = new()
        {
            [91] = [PctPalette],
        },
    };
}
