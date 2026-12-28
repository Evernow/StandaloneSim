using System;
using System.Numerics;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.UserActions;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Windows.RotationStarts;

internal static unsafe partial class JobPictures
{
    private static JobPicture Paladin(int level)
    {
        const string Sheet = "JobHudPLD";
        GaugeField step = new(g => g->Paladin.ConfiteorComboStep, (g, v) => (g->Paladin.ConfiteorComboStep, g->Paladin.ConfiteorComboTimer) = ((byte)v, (ushort)(v > 0 ? 30000 : 0)), 3);
        return new(V(400, 165),
        [
            new Scenery(new(Sheet, 0, 0, 246, 120), V(0, 14)),
            new Bar("Oath", new(g => g->Paladin.OathGauge, (g, v) => g->Paladin.OathGauge = (byte)v, 100), new(Sheet, 246, 18, 168, 18), new(Sheet, 246, 0, 168, 18), V(39, 65), V(123, 73), 0.02f, 0.98f),
            new Scenery(new(Sheet, 180, 138, 136, 136), V(262, -8), 0.86f),
            new Scenery(new(Sheet, 384, 138, 68, 68), V(292, 21), 0.82f),
            .. level < 90 ? (GaugePiece[])[] : [new Route("After Confiteor", step, [(1, 16459), (2, 25748), (3, 25749)], V(272, 114))],
        ]);
    }

    private static JobPicture Warrior()
    {
        const string Sheet = "JobHudWAR";
        return new(V(400, 165),
        [
            new Scenery(new(Sheet, 0, 66, 236, 98), V(8, 8)),
            new Bar("Beast", new(g => g->Warrior.BeastGauge, (g, v) => g->Warrior.BeastGauge = (byte)v, 100), new(Sheet, 0, 246, 168, 22), new(Sheet, 0, 224, 168, 22), V(41, 102), V(125, 154), 0.02f, 0.98f),
            new Scenery(new(Sheet, 0, 0, 242, 66), V(4, 84)),
            new Scenery(new(Sheet, 242, 0, 108, 108), V(272, 28)),
            new Scenery(new(Sheet, 242, 108, 64, 64), V(294, 42)),
        ]);
    }

    private static JobPicture Gunbreaker(int level)
    {
        const string Sheet = "JobHudGNB";
        var cap = level >= 88 ? 3 : 2;
        GaugeField Ammo(int from) => new(g => Math.Clamp(g->Gunbreaker.Ammo - from, 0, cap), (g, v) => g->Gunbreaker.Ammo = (byte)(from + v), cap);
        GaugeField step = new(g => g->Gunbreaker.AmmoComboStep, (g, v) => (g->Gunbreaker.AmmoComboStep, g->Gunbreaker.MaxTimerDuration) = ((byte)v, (short)(v > 0 ? 30000 : 0)), 4);
        Art cartridge = new(Sheet, 245, 256, 42, 42);
        return new(V(400, 165),
        [
            new Scenery(new(Sheet, 0, 0, 136, 136), V(6, 14)),
            new Scenery(new(Sheet, 136, 68, 68, 68), V(52, 41)),
            new Pips("Cartridges", Ammo(0), null, cartridge, Row(182, 42, 50, cap), 1.1f),
            // Bloodfest makes room for as many again.
            .. level < 76 ? (GaugePiece[])[] : [new Pips($"Cartridges past {(cap == 3 ? "three" : "two")}, under Bloodfest", Ammo(cap), null, cartridge, Row(334, 42, 28, cap), 0.6f, g => Ammo(0).Read(g) == cap)],
            level < 100 ? new Route("Gnashing Fang", step, [(1, 16146), (2, 16147)], V(162, 94), 34f)
                : new Route("Gnashing Fang, Reign of Beasts", step, [(1, 16146), (2, 16147), (3, 36937), (4, 36938)], V(162, 94), 34f),
        ]);
    }
}
