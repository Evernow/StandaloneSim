using System;
using System.Numerics;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.UserActions;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Windows.RotationStarts;

internal static unsafe partial class JobPictures
{
    private static JobPicture Bard(int level)
    {
        const string Sheet = "JobHudBRD0";
        const SongFlags Songs = (SongFlags)3;
        GaugeField song = new(g => (int)(g->Bard.SongFlags & Songs), (g, v) =>
        {
            g->Bard.SongFlags = g->Bard.SongFlags & ~Songs | (SongFlags)v;
            (g->Bard.SongTimer, g->Bard.Repertoire) = ((ushort)(v == 0 ? 0 : g->Bard.SongTimer == 0 ? 45000 : g->Bard.SongTimer), v is 0 or 1 ? (byte)0 : g->Bard.Repertoire);
        }, 3);
        GaugeField Coda(SongFlags coda) => new(g => (g->Bard.SongFlags & coda) != 0 ? 1 : 0, (g, v) => g->Bard.SongFlags = v != 0 ? g->Bard.SongFlags | coda : g->Bard.SongFlags & ~coda, 1);
        Pips Medal(string name, SongFlags coda, int column, float x) => new(name, Coda(coda), new(Sheet, 152 + column * 28, 430, 28, 28), new(Sheet, 152 + column * 22, 458, 22, 22), [V(x, 144)], 1.3f);
        return new(V(400, 165),
        [
            new Choice("Song", song, [(0, "none", new(Sheet, 188, 308, 92, 92), Unlit), (1, "Mage's Ballad", new(Sheet, 1, 1, 114, 106), 0), (2, "Army's Paeon", new(Sheet, 117, 1, 114, 106), 0), (3, "the Wanderer's Minuet", new(Sheet, 233, 1, 114, 106), 0)], V(2, 0), V(130, 121)),
            new Timer("Song", new(g => g->Bard.SongTimer, (g, v) => g->Bard.SongTimer = (ushort)((g->Bard.SongFlags & Songs) != 0 ? v : 0), 45000), V(67, 140), 20f),
            new Pips("Repertoire", new(g => g->Bard.Repertoire, (g, v) => g->Bard.Repertoire = (byte)v, 4), new(Sheet, 244, 109, 32, 32), new(Sheet, 278, 109, 32, 32), Row(166, 32, 42, 4), 1.3f),
            .. level < 80 ? (GaugePiece[])[] :
            [
                new Scenery(new(Sheet, 280, 356, 226, 46), V(150, 56), 1f),
                new Bar("Soul Voice", new(g => g->Bard.SoulVoice, (g, v) => g->Bard.SoulVoice = (byte)v, 100), new(Sheet, 0, 418, 152, 8), new(Sheet, 0, 402, 152, 8), V(150, 106), V(386, 112)) { Scale = V(1.42f, 1.5f), TextSize = 17f },
            ],
            .. level < 90 ? (GaugePiece[])[] :
            [
                new Scenery(new(Sheet, 0, 434, 116, 46), V(186, 116), 1.22f),
                Medal("Mage's Coda", SongFlags.MagesBalladCoda, 0, 220), Medal("Army's Coda", SongFlags.ArmysPaeonCoda, 1, 251), Medal("Wanderer's Coda", SongFlags.WanderersMinuetCoda, 2, 282),
            ],
        ]);
    }

    private static JobPicture Machinist(int level)
    {
        const string Sheet = "JobHudMCH0";
        GaugeField overheat = new(g => g->Machinist.OverheatTimeRemaining, (g, v) => (g->Machinist.OverheatTimeRemaining, g->Machinist.TimerActive) = ((short)v, (byte)(v > 0 ? g->Machinist.TimerActive | 1 : g->Machinist.TimerActive & ~1)), 10000);
        GaugeField robot = new(g => g->Machinist.SummonTimeRemaining, (g, v) =>
        {
            (g->Machinist.SummonTimeRemaining, g->Machinist.TimerActive) = ((short)v, (byte)(v > 0 ? g->Machinist.TimerActive | 2 : g->Machinist.TimerActive & ~2));
            g->Machinist.LastSummonBatteryPower = (byte)(v == 0 ? 0 : g->Machinist.LastSummonBatteryPower == 0 ? 100 : g->Machinist.LastSummonBatteryPower);
        }, 12000);
        Art empty = new(Sheet, 0, 150, 148, 36);
        return new(V(400, 165),
        [
            new Scenery(new(Sheet, 0, 32, 192, 46), V(56, 16), 1.12f),
            new Bar("Heat", new(g => g->Machinist.Heat, (g, v) => g->Machinist.Heat = (byte)v, 100), empty, new(Sheet, 0, 222, 148, 36), V(84, 20), V(168, 40), 0.07f, 0.93f) { Scale = V(1.12f, 1.12f) },
            new Scenery(new(Sheet, 148, 150, 64, 64), V(4, 4), 1.1f),
            new Timer("Overheated", overheat, V(322, 40), 20f),
            new Scenery(new(Sheet, 0, 78, 200, 72), V(48, 82), 1.12f),
            new Bar("Battery", new(g => g->Machinist.Battery, (g, v) => g->Machinist.Battery = (byte)v, 100), empty, new(Sheet, 0, 186, 148, 36), V(84, 102), V(168, 122), 0.07f, 0.93f) { Scale = V(1.12f, 1.12f) },
            new Scenery(new(Sheet, 148, 214, 68, 64), V(2, 88), 1.1f),
            new Timer(level >= 80 ? "Automaton Queen" : "Rook Autoturret", robot, V(322, 122), 20f),
        ]);
    }

    private static JobPicture Dancer(int level)
    {
        const string Fan = "JobHudDNC1", Dance = "JobHudDNC0";
        // Which steps they are is rolled as the run starts.
        GaugeField danced = new(g => g->Dancer.StepIndex, (g, v) => g->Dancer.StepIndex = (byte)v, 4);
        return new(V(400, 165),
        [
            new Scenery(new(Fan, 216, 0, 84, 100), V(8, 34), 1.15f), new Scenery(new(Fan, 216, 0, 84, 100), V(104.6f, 34), 1.15f, Mirrored: true),
            .. level < 76 ? (GaugePiece[])[] : [new Bar("Esprit", new(g => g->Dancer.Esprit, (g, v) => g->Dancer.Esprit = (byte)v, 100), new(Fan, 1, 77, 166, 74), new(Fan, 0, 0, 168, 76), V(8, 8), V(105, 84), 0.05f, 0.95f) { Scale = V(1.15f, 1.15f), Tint = 0xFF4AC8FF, TextSize = 24f }],
            new Pips("Fourfold Feathers", new(g => g->Dancer.Feathers, (g, v) => g->Dancer.Feathers = (byte)v, 4), null, new(Fan, 168, 0, 48, 108), Row(236, 60, 44, 4), 0.95f),
            new Scenery(new(Dance, 4, 86, 178, 46), V(214, 116), 1f),
            new Pips("Steps danced, under Technical or Standard Step", danced, null, new(Dance, 0, 0, 40, 40), Row(241, 139, 43, 4), 0.95f),
        ]);
    }

    private static JobPicture Summoner(int level)
    {
        const string Flow = "JobHudSMN0", Demis = "JobHudSMN1";
        GaugeField flags(int mask, int shift, int max) => new(g => (byte)g->Summoner.AetherFlags >> shift & mask, (g, v) => g->Summoner.AetherFlags = (AetherFlags)((byte)g->Summoner.AetherFlags & ~(mask << shift) | v << shift), max);
        // A demi is out only with every Arcanum lit and no attunement.
        GaugeField demi = new(g => PetOut.DemiOut(g->Summoner) ? g->Summoner.SummonTimer : 0, (g, v) =>
        {
            (g->Summoner.SummonTimer, g->Summoner.ReturnSummon) = ((ushort)v, (byte)(v > 0 ? 23 : 0));
            if (v == 0) return;
            g->Summoner.AetherFlags = (AetherFlags)((byte)g->Summoner.AetherFlags | 0xE0);
            (g->Summoner.Attunement, g->Summoner.AttunementTimer) = (0, 0);
        }, 15000);
        GaugeField Lit(int bit) => new(g => (byte)g->Summoner.AetherFlags >> bit & 1, (g, v) =>
        {
            if (v == 0) (g->Summoner.SummonTimer, g->Summoner.ReturnSummon) = (0, 0);
            g->Summoner.AetherFlags = (AetherFlags)((byte)g->Summoner.AetherFlags & ~(1 << bit) | v << bit);
        }, 1);
        GaugeField kind = new(g => g->Summoner.Attunement & 3, (g, v) =>
        {
            if (v != 0) (g->Summoner.SummonTimer, g->Summoner.ReturnSummon) = (0, 0);
            g->Summoner.Attunement = (byte)(v == 0 ? 0 : (v == 1 ? 2 : 4) << 2 | v);
            g->Summoner.AttunementTimer = (ushort)(v == 0 ? 0 : 30000);
        }, 3);
        GaugeField count = new(g => g->Summoner.Attunement >> 2, (g, v) =>
        {
            g->Summoner.Attunement = (byte)(v == 0 ? 0 : v << 2 | g->Summoner.Attunement & 3);
            if (v == 0) g->Summoner.AttunementTimer = 0;
        }, 4);
        Art Demi(int x, int y) => new(Demis, x, y, 108, 132);
        (Art, Vector2)[] frames = [(new(Demis, 164, 428, 56, 62), V(262, 0)), (new(Demis, 220, 428, 56, 62), V(308, 0)), (new(Demis, 276, 428, 56, 62), V(354, 0))];
        Pips Arcanum(string name, int bit, int x, float at) => new(name, Lit(bit), null, new(Demis, x, 490, 34, 34), [V(at, 28)], 0.86f);
        (int, string, Art, uint) bahamut = (JobActions.SmnBahamut, "Bahamut", Demi(216, 204), 0), phoenix = (JobActions.SmnPhoenix, "Phoenix", Demi(432, 0), 0);
        (int, string, Art, uint)[] demis = level < 80 ? [bahamut] : level < 100 ? [bahamut, phoenix]
            : [(JobActions.SmnSolarFirst, "Solar Bahamut", Demi(540, 0), 0), bahamut, (JobActions.SmnSolarSecond, "Solar Bahamut", Demi(540, 0), 0), phoenix];
        bool Attuned(byte[] g) => kind.Read(g) != 0;
        return new(V(400, 165),
        [
            new Choice("Next demi", flags(3, 2, 3), demis, V(132, 2), V(118, 144)),
            new Timer("Demi", demi, V(190, 150), 18f),
            new Scenery(new(Flow, 0, 0, 112, 76), V(6, 42), 1.05f),
            new Pips("Aetherflow", flags(3, 0, 2), null, new(Flow, 0, 76, 44, 44), [V(45, 81), V(84.5f, 81)], 1f),
            new Scenery(frames[0].Item1, frames[0].Item2, 0.86f), new Scenery(frames[1].Item1, frames[1].Item2, 0.86f), new Scenery(frames[2].Item1, frames[2].Item2, 0.86f),
            Arcanum("Ruby Arcanum", 5, 164, 286), Arcanum("Topaz Arcanum", 6, 198, 332), Arcanum("Emerald Arcanum", 7, 232, 378),
            new Choice("Attunement", kind, [(0, "none", new(Demis, 306, 534, 64, 64), Unlit), (1, "Ifrit", new(Demis, 306, 534, 64, 64), 0), (2, "Titan", new(Demis, 242, 598, 64, 64), 0), (3, "Garuda", new(Demis, 370, 598, 64, 64), 0)], V(262, 60), V(78, 78)),
            new Pips("Attunement uses", count, null, new(Demis, 466, 630, 32, 32), [V(350, 82), V(374, 82), V(350, 106), V(374, 106)], 0.8f, Attuned),
            new Timer("Attunement", new(g => g->Summoner.AttunementTimer, (g, v) => g->Summoner.AttunementTimer = (ushort)((g->Summoner.Attunement & 3) != 0 ? v : 0), 30000), V(332, 146), 16f),
        ]);
    }

    private static JobPicture RedMage()
    {
        const string Sheet = "JobHudRDM0";
        const float S = 0.79f;
        return new(V(400, 165),
        [
            new Scenery(new(Sheet, 0, 0, 116, 208), V(54, 0), S),
            new Bar("White Mana", new(g => g->RedMage.WhiteMana, (g, v) => g->RedMage.WhiteMana = (byte)v, 100), null, new(Sheet, 186, 3, 26, 124), V(54 + 32 * S, 46 * S), V(28, 70)) { Scale = V(S, S), Upwards = true, TextSize = 26f },
            new Bar("Black Mana", new(g => g->RedMage.BlackMana, (g, v) => g->RedMage.BlackMana = (byte)v, 100), null, new(Sheet, 212, 3, 26, 124), V(54 + 58 * S, 46 * S), V(172, 70)) { Scale = V(S, S), Upwards = true, TextSize = 26f },
            new Scenery(new(Sheet, 40, 208, 40, 56), V(54 + 58 * S - 13, 8), 0.65f),
            new Scenery(new(Sheet, 0, 319, 117, 61), V(214, 46), 1.4f),
            new Pips("Mana Stacks", new(g => g->RedMage.ManaStacks, (g, v) => g->RedMage.ManaStacks = (byte)v, 3), null, new(Sheet, 81, 239, 30, 40), [V(256, 92), V(294, 92), V(331, 92)], 1.35f),
        ]);
    }

    private static JobPicture Pictomancer(int level)
    {
        const string Canvas = "JobHudRPM0", Palette = "JobHudRPM1";
        const CanvasFlags Creatures = CanvasFlags.Pom | CanvasFlags.Wing | CanvasFlags.Claw | CanvasFlags.Maw;
        const CreatureFlags Portraits = CreatureFlags.MooglePortait | CreatureFlags.MadeenPortrait;
        Art Painting(int column, int row) => new(Canvas, column * 116, 168 + row * 86, 116, 86);
        GaugeField Painted(CanvasFlags what) => new(g => (g->Pictomancer.CanvasFlags & what) != 0 ? 1 : 0, (g, v) => g->Pictomancer.CanvasFlags = v != 0 ? g->Pictomancer.CanvasFlags | what : g->Pictomancer.CanvasFlags & ~what, 1);
        GaugeField Drawn(CreatureFlags what) => new(g => (g->Pictomancer.CreatureFlags & what) != 0 ? 1 : 0, (g, v) => g->Pictomancer.CreatureFlags = v != 0 ? g->Pictomancer.CreatureFlags | what : g->Pictomancer.CreatureFlags & ~what, 1);
        Scenery Frame(float x) => new(new(Canvas, 0, 0, 116, 86), V(x, 0), 0.68f);
        Pips Depicted(string name, CreatureFlags what, int column, float x) => new(name, Drawn(what), null, new(Canvas, column * 38, 86, 38, 38), [V(x, 88)], 0.75f);
        (int, string, Art, uint) blank = (0, "blank", new(Canvas, 20, 20, 1, 1), 0x01000000);
        return new(V(400, 165),
        [
            new Bar("Palette", new(g => g->Pictomancer.PalleteGauge, (g, v) => g->Pictomancer.PalleteGauge = (byte)v, 100), new(Palette, 134, 0, 156, 40), new(Palette, 134, 40, 156, 40), V(0, 0), V(78, 21)) { Tint = 0xFF60C8FF },
            new Scenery(new(Palette, 0, 0, 134, 110), V(2, 46), 1.08f),
            .. level < 80 ? (GaugePiece[])[] : [new Pips("White Paint", new(g => g->Pictomancer.Paint, (g, v) => g->Pictomancer.Paint = (byte)v, 5), new(Palette, 0, 110, 36, 36), new(Palette, 36, 110, 36, 36), [V(34, 126), V(34, 98), V(56, 78), V(86, 72), V(114, 84)], 0.86f)],
            Frame(158), Frame(238), Frame(318),
            new Choice("Creature canvas", new(g => (int)(g->Pictomancer.CanvasFlags & Creatures), (g, v) => g->Pictomancer.CanvasFlags = g->Pictomancer.CanvasFlags & ~Creatures | (CanvasFlags)v, 15),
                [blank, ((int)CanvasFlags.Pom, "Pom", Painting(0, 0), 0), ((int)CanvasFlags.Wing, "Wing", Painting(1, 0), 0), .. level < 96 ? ((int, string, Art, uint)[])[] : [((int)CanvasFlags.Claw, "Claw", Painting(1, 1), 0), ((int)CanvasFlags.Maw, "Maw", Painting(0, 1), 0)]], V(158, 0), V(78.9f, 58.5f)),
            new Pips("Weapon canvas", Painted(CanvasFlags.Weapon), null, Painting(1, 2), [V(277.4f, 29.2f)], 0.68f),
            new Pips("Landscape canvas", Painted(CanvasFlags.Landscape), null, Painting(0, 2), [V(357.4f, 29.2f)], 0.68f),
            Depicted("Pom depicted", CreatureFlags.Pom, 0, 180), Depicted("Wings depicted", CreatureFlags.Wings, 1, 212),
            .. level < 96 ? (GaugePiece[])[] : [Depicted("Claw depicted", CreatureFlags.Claw, 2, 244)],
            new Choice("Portrait", new(g => (int)(g->Pictomancer.CreatureFlags & Portraits), (g, v) => g->Pictomancer.CreatureFlags = g->Pictomancer.CreatureFlags & ~Portraits | (CreatureFlags)v, 48),
                [(0, "none", new(Canvas, 210, 0, 50, 72), Unlit), ((int)CreatureFlags.MooglePortait, "Moogle", new(Canvas, 210, 0, 50, 72), 0),
                    .. level < 96 ? ((int, string, Art, uint)[])[] : [((int)CreatureFlags.MadeenPortrait, "Madeen", new(Canvas, 116, 66, 60, 92), 0)]], V(318, 66), V(66, 96)),
        ]);
    }
}
