using System;
using System.Numerics;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.UserActions;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Windows.RotationStarts;

internal static unsafe partial class JobPictures
{
    private static JobPicture WhiteMage(int level)
    {
        const string Sheet = "JobHudWHM";
        // Runs up to 20 s; what is left of it reads better.
        GaugeField lilies = new(g => g->WhiteMage.Lily, (g, v) => (g->WhiteMage.Lily, g->WhiteMage.LilyTimer) = ((byte)v, v >= 3 ? (short)0 : g->WhiteMage.LilyTimer), 3);
        GaugeField next = new(g => g->WhiteMage.Lily >= 3 ? 0 : 20000 - g->WhiteMage.LilyTimer, (g, v) => g->WhiteMage.LilyTimer = (short)(g->WhiteMage.Lily >= 3 ? 0 : 20000 - v), 20000);
        return new(V(400, 165),
        [
            new Scenery(new(Sheet, 0, 0, 152, 186), V(-2, -2), 0.88f),
            new Pips("Lilies", lilies, null, new(Sheet, 152, 0, 44, 44), Row(172, 52, 52, 3), 1.15f),
            new Timer("Next Lily", next, V(224, 96), 16f),
            .. level < 74 ? (GaugePiece[])[] : [new Choice("Blood Lily", new(g => g->WhiteMage.BloodLily, (g, v) => g->WhiteMage.BloodLily = (byte)v, 3),
                [(0, "none", new(Sheet, 104, 186, 52, 52), Unlit), (1, "1 of 3", new(Sheet, 0, 186, 52, 52), 0), (2, "2 of 3", new(Sheet, 52, 186, 52, 52), 0), (3, "in bloom", new(Sheet, 104, 186, 52, 52), 0)], V(312, 34), V(82, 82))],
        ]);
    }

    private static JobPicture Scholar(int level)
    {
        const string Flow = "JobHudSCH0", Fairy = "JobHudSCH1";
        return new(V(400, 165),
        [
            new Scenery(new(Fairy, 0, 0, 248, 80), V(6, 2)),
            new Bar("Faerie", new(g => g->Scholar.FairyGauge, (g, v) => g->Scholar.FairyGauge = (byte)v, 100), new(Fairy, 3, 124, 174, 44), new(Fairy, 3, 80, 174, 44), V(61, 9), V(158, 72), 0.02f, 0.98f),
            new Scenery(new(Flow, 0, 0, 152, 76), V(26, 88)),
            new Pips("Aetherflow", new(g => g->Scholar.Aetherflow, (g, v) => g->Scholar.Aetherflow = (byte)v, 3), null, new(Flow, 0, 76, 44, 44), [V(62, 125), V(101, 125), V(139, 125)], 0.95f),
            .. level < 80 ? (GaugePiece[])[] :
            [
                new Scenery(new(Fairy, 244, 192, 76, 188), V(330, 2), 0.86f),
                new Scenery(new(Fairy, 198, 264, 44, 80), V(284, 34), 1.15f),
                new Timer("Seraph", new(g => g->Scholar.SeraphTimer, (g, v) => (g->Scholar.SeraphTimer, g->Scholar.DismissedFairy) = ((short)v, v > 0 && g->Scholar.DismissedFairy == 0 ? (byte)6 : v > 0 ? g->Scholar.DismissedFairy : (byte)0), 22000), V(310, 142), 18f),
            ],
        ]);
    }

    private static JobPicture Sage()
    {
        const string Nouliths = "JobHudGFF0", Case = "JobHudGFF1";
        GaugeField gall = new(g => g->Sage.Addersgall, (g, v) => (g->Sage.Addersgall, g->Sage.AddersgallTimer) = ((byte)v, v >= 3 ? (short)0 : g->Sage.AddersgallTimer), 3);
        GaugeField fill = new(g => g->Sage.AddersgallTimer, (g, v) => g->Sage.AddersgallTimer = (short)(g->Sage.Addersgall >= 3 ? 0 : v), 20000);
        Vector2[] rings = [V(80, 26), V(124, 18), V(168, 26)];
        Scenery Ring(int i) => new(new(Case, 88, 56, 36, 44), rings[i] - V(21.6f, 26.4f), 1.2f);
        return new(V(400, 165),
        [
            new Scenery(new(Case, 0, 0, 200, 56), V(14, 42), 1.1f),
            new Bar("Next Addersgall", fill, null, new(Case, 1, 124, 142, 24), V(46, 67), V(124, 80), 0.02f, 0.98f) { Scale = V(1.1f, 1.1f), Milliseconds = true, Fills = true, TextSize = 15f },
            Ring(0), Ring(1), Ring(2),
            new Pips("Addersgall", gall, new(Case, 144, 56, 20, 24), new(Case, 124, 56, 20, 24), rings, 1.2f),
            new Pips("Addersting", new(g => g->Sage.Addersting, (g, v) => g->Sage.Addersting = (byte)v, 3), new(Case, 44, 56, 44, 68), new(Case, 0, 56, 44, 68), Row(78, 130, 46, 3), 0.98f),
            new Pips("Eukrasia", new(g => g->Sage.Eukrasia, (g, v) => g->Sage.Eukrasia = (byte)v, 1), new(Nouliths, 36, 0, 36, 56), new(Nouliths, 0, 0, 36, 56), [V(316, 82)], 2.2f),
        ]);
    }
}
