using System;
using System.Numerics;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.UserActions;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Windows.RotationStarts;

internal static unsafe partial class JobPictures
{
    private static JobPicture Monk()
    {
        const string Chakra = "JobHudMNK0", Dragon = "JobHudMNK1";
        GaugeField Beast(int slot) => new(
            g => (int)(slot switch { 0 => g->Monk.BeastChakra1, 1 => g->Monk.BeastChakra2, _ => g->Monk.BeastChakra3 }),
            (g, v) =>
            {
                if (slot == 0) g->Monk.BeastChakra1 = (BeastChakraType)v;
                else if (slot == 1) g->Monk.BeastChakra2 = (BeastChakraType)v;
                else (g->Monk.BeastChakra3, g->Monk.BlitzTimeRemaining) = ((BeastChakraType)v, (ushort)(v != 0 ? 20000 : 0));
            }, 3);
        Choice Slot(int slot, float x) => new($"Beast Chakra {slot + 1}", Beast(slot),
            [(0, "none", new(Chakra, 196, 0, 36, 36), 0x90FFFFFF), (1, "opo-opo", new(Chakra, 0, 64, 40, 40), 0), (2, "raptor", new(Chakra, 80, 64, 40, 40), 0), (3, "coeurl", new(Chakra, 40, 64, 40, 40), 0)], V(x, 13), V(44, 44));
        GaugeField Nadi(NadiFlags nadi) => new(g => (g->Monk.Nadi & nadi) != 0 ? 1 : 0, (g, v) => g->Monk.Nadi = v != 0 ? g->Monk.Nadi | nadi : g->Monk.Nadi & ~nadi, 1);
        GaugeField Fury(int shift, int max) => new(g => g->Monk.BeastChakraStacks >> shift & 3, (g, v) => g->Monk.BeastChakraStacks = (byte)(g->Monk.BeastChakraStacks & ~(3 << shift) | v << shift), max);
        GaugeField Open(int from) => new(g => Math.Clamp(g->Monk.Chakra - from, 0, 5), (g, v) => g->Monk.Chakra = (byte)(from + v), 5);
        Vector2[] holes = [V(300, 57), V(327, 37), V(354, 57), V(342, 86.5f), V(312, 86.5f)];
        return new(V(400, 165),
        [
            new Scenery(new(Chakra, 0, 0, 160, 64), V(-2, 0), 1.1f),
            Slot(0, 24.4f), Slot(1, 64), Slot(2, 103.6f),
            new Timer("Masterful Blitz", new(g => g->Monk.BlitzTimeRemaining, (g, v) => g->Monk.BlitzTimeRemaining = (ushort)(g->Monk.BeastChakra3 != 0 ? v : 0), 20000), V(86, 80), 15f),
            new Pips("Lunar Nadi", Nadi(NadiFlags.Lunar), null, new(Chakra, 160, 136, 30, 30), [V(188, 34)], 1.05f) { Tint = new(0.62f, 0.66f, 1f) },
            new Pips("Solar Nadi", Nadi(NadiFlags.Solar), null, new(Chakra, 160, 136, 30, 30), [V(222, 34)], 1.05f) { Tint = new(1f, 0.82f, 0.35f) },
            new Scenery(new(Chakra, 160, 0, 36, 36), V(170, 16)), new Scenery(new(Chakra, 160, 0, 36, 36), V(204, 16)),
            new Scenery(new(Chakra, 0, 152, 46, 46), V(8, 96)), new Scenery(new(Chakra, 46, 152, 46, 46), V(76, 96)), new Scenery(new(Chakra, 92, 166, 46, 46), V(144, 96)),
            new Pips("Opo-opo's Fury", Fury(JobActions.MnkOpoFury, 1), new(Chakra, 0, 198, 20, 20), new(Chakra, 20, 198, 18, 18), [V(31, 150)]),
            new Pips("Raptor's Fury", Fury(JobActions.MnkRaptorFury, 1), new(Chakra, 0, 198, 20, 20), new(Chakra, 38, 198, 18, 18), [V(99, 150)]),
            new Pips("Coeurl's Fury", Fury(JobActions.MnkCoeurlFury, 2), new(Chakra, 0, 198, 20, 20), new(Chakra, 56, 198, 18, 18), [V(157, 150), V(177, 150)]),
            new Scenery(new(Dragon, 0, 0, 172, 130), V(228, 0)),
            new Pips("Chakra", Open(0), null, new(Dragon, 213, 1, 38, 38), holes, 1f),
            new Pips("Chakra past five, under Brotherhood", Open(5), null, new(Dragon, 173, 1, 38, 38), Row(272, 146, 22, 5), 0.62f, g => Open(0).Read(g) == 5),
        ]);
    }

    private static JobPicture Dragoon(int level)
    {
        const string Sheet = "JobHudDRG0";
        GaugeField life = new(g => g->Dragoon.LotdTimer, (g, v) => (g->Dragoon.LotdTimer, g->Dragoon.LotdState) = ((short)v, (byte)(v > 0 ? 2 : 0)), 20000);
        return new(V(400, 165),
        [
            new Scenery(new(Sheet, 0, 0, 320, 108), V(6, 0), 1.05f),
            new Bar("Life of the Dragon", life, new(Sheet, 1, 389, 152, 18), new(Sheet, 1, 369, 152, 18), V(56, 116), V(132, 125)) { Milliseconds = true, Tint = 0xFFFF9A50, TextSize = 16f },
            new Scenery(new(Sheet, 0, 208, 244, 40), V(-6, 85)), new Scenery(new(Sheet, 0, 248, 244, 40), V(-6, 125)),
            .. level < 90 ? (GaugePiece[])[] :
            [
                new Scenery(new(Sheet, 1, 409, 70, 42), V(262, 98), 1.5f),
                new Pips("Firstminds' Focus", new(g => g->Dragoon.FirstmindsFocusCount, (g, v) => g->Dragoon.FirstmindsFocusCount = (byte)v, 2), null, new(Sheet, 73, 409, 30, 30), [V(293, 128), V(337, 128)], 1.45f),
            ],
        ]);
    }

    private static JobPicture Ninja()
    {
        const string Scroll = "JobHudNIN0", Kunai = "JobHudNIN1";
        return new(V(400, 165),
        [
            new Scenery(new(Scroll, 0, 0, 256, 100), V(0, 0)),
            new Bar("Ninki", new(g => g->Ninja.Ninki, (g, v) => g->Ninja.Ninki = (byte)v, 100), null, new(Scroll, 29, 101, 178, 46), V(24, 32), V(114, 55)) { Tint = 0x9030B0FF },
            new Scenery(new(Kunai, 0, 102, 138, 102), V(262, 0)),
            new Pips("Kazematoi", new(g => g->Ninja.Kazematoi, (g, v) => g->Ninja.Kazematoi = (byte)v, 5), new(Kunai, 92, 204, 46, 78), new(Kunai, 0, 204, 46, 78), Row(110, 130, 46, 5), 0.86f),
        ]);
    }

    private static JobPicture Reaper(int level)
    {
        const string Scythe = "JobHudRRP0", Cloth = "JobHudRRP1";
        Art empty = new(Scythe, 0, 0, 184, 14);
        return new(V(400, 165),
        [
            new Scenery(new(Scythe, 0, 96, 264, 100), V(-4, -4), 0.96f),
            new Scenery(new(Scythe, 0, 42, 206, 54), V(2, 76), 0.96f),
            new Bar("Soul", new(g => g->Reaper.Soul, (g, v) => g->Reaper.Soul = (byte)v, 100), empty, new(Scythe, 0, 14, 184, 14), V(10, 124), V(214, 131)) { TextSize = 15f },
            .. level < 80 ? (GaugePiece[])[] : [new Bar("Shroud", new(g => g->Reaper.Shroud, (g, v) => g->Reaper.Shroud = (byte)v, 100), empty, new(Scythe, 0, 28, 184, 14), V(10, 146), V(214, 153)) { TextSize = 15f }],
            new Scenery(new(Cloth, 0, 0, 154, 130), V(246, 4), 1f),
            .. level < 80 ? (GaugePiece[])[] : [new Pips("Lemure Shroud", new(g => g->Reaper.LemureShroud, (g, v) => g->Reaper.LemureShroud = (byte)v, 5), null, new(Cloth, 154, 88, 32, 32), Row(276, 52, 22, 5), 0.95f)],
            .. level < 86 ? (GaugePiece[])[] : [new Pips("Void Shroud", new(g => g->Reaper.VoidShroud, (g, v) => g->Reaper.VoidShroud = (byte)v, 5), null, new(Cloth, 186, 88, 32, 32), Row(276, 84, 22, 5), 0.95f)],
            .. level < 80 ? (GaugePiece[])[] : [new Timer("Enshroud", new(g => g->Reaper.EnshroudedTimeRemaining, (g, v) => g->Reaper.EnshroudedTimeRemaining = (ushort)v, 30000), V(320, 142), 18f)],
        ]);
    }

    private static JobPicture Viper(int level)
    {
        const string Coils = "JobHudRDB0", Mirror = "JobHudRDB1";
        int tributes = level >= 96 ? 5 : 4, coils = level >= 88 ? 3 : level >= 82 ? 2 : 0;
        return new(V(400, 165),
        [
            .. level < 90 ? (GaugePiece[])[] : [new Bar("Serpent Offerings", new(g => g->Viper.SerpentOffering, (g, v) => g->Viper.SerpentOffering = (byte)v, 100), new(Mirror, 92, 124, 64, 64), new(Mirror, 156, 124, 64, 64), V(36, 17), V(75, 56)) { Scale = V(1.22f, 1.22f), Upwards = true, TextSize = 24f }],
            new Scenery(new(Mirror, 0, 0, 124, 124), V(0, 0), 1.22f),
            .. level < 90 ? (GaugePiece[])[] :
            [
                new Pips("Anguine Tribute", new(g => g->Viper.AnguineTribute, (g, v) => g->Viper.AnguineTribute = (byte)v, tributes), new(Mirror, 156, 188, 30, 30), new(Mirror, 186, 188, 30, 30), Row(178, 26, 32, tributes), 1.05f),
                new Timer("Reawakened", new(g => g->Viper.ReawakenedTimer, (g, v) => g->Viper.ReawakenedTimer = (ushort)v, 30000), V(356, 26), 16f),
            ],
            .. coils == 0 ? (GaugePiece[])[] : [new Pips("Rattling Coils", new(g => g->Viper.RattlingCoilStacks, (g, v) => g->Viper.RattlingCoilStacks = (byte)v, coils), new(Coils, 0, 140, 30, 46), new(Coils, 30, 140, 30, 46), Row(182, 80, 36, coils), 1.15f)],
            new Route("Coils", new(g => (int)g->Viper.DreadCombo is var v && v <= 3 ? v : 0, (g, v) => g->Viper.DreadCombo = (DreadCombo)v, 3), [(1, 34620), (2, 34621), (3, 34622)], V(166, 114), 32f),
            new Scenery(new(Coils, 170, 0, 104, 120), V(292, 46), 0.98f),
        ]);
    }
}
