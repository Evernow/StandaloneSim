using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.UserActions;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Windows.RotationStarts;

// Each job's gauge as a picture, out of the game's own art, on a canvas of its own size.
internal sealed record JobPicture(Vector2 Canvas, GaugePiece[] Pieces)
{
    // What of a gauge the picture shows, and nothing a player couldn't set on it.
    public byte[] Clean(byte[] gauge)
    {
        var clean = new byte[gauge.Length];
        foreach (var piece in Pieces) piece.Take(gauge, clean);
        return clean;
    }
}

internal static unsafe partial class JobPictures
{
    private static readonly Dictionary<(JobId, int), JobPicture> Drawn = [];

    // By level: what isn't learned yet isn't on it.
    private static readonly Dictionary<JobId, Func<int, JobPicture>> All = new()
    {
        [JobId.Samurai] = Samurai,
        [JobId.BlackMage] = BlackMage,
        [JobId.Astrologian] = _ => Astrologian(),
        [JobId.DarkKnight] = DarkKnight,
        [JobId.Paladin] = Paladin,
        [JobId.Warrior] = _ => Warrior(),
        [JobId.Gunbreaker] = Gunbreaker,
        [JobId.WhiteMage] = WhiteMage,
        [JobId.Scholar] = Scholar,
        [JobId.Sage] = _ => Sage(),
        [JobId.Monk] = _ => Monk(),
        [JobId.Dragoon] = Dragoon,
        [JobId.Ninja] = _ => Ninja(),
        [JobId.Reaper] = Reaper,
        [JobId.Viper] = Viper,
        [JobId.Bard] = Bard,
        [JobId.Machinist] = Machinist,
        [JobId.Dancer] = Dancer,
        [JobId.Summoner] = Summoner,
        [JobId.RedMage] = _ => RedMage(),
        [JobId.Pictomancer] = Pictomancer,
    };

    public static JobPicture? Of(JobId job, int level)
    {
        if (!All.TryGetValue(job, out var picture)) return null;
        if (!Drawn.TryGetValue((job, level), out var drawn)) Drawn[(job, level)] = drawn = picture(level);
        return drawn;
    }

    private static Vector2 V(float x, float y) => new(x, y);

    // `count` places in a row.
    private static Vector2[] Row(float x, float y, float step, int count)
    {
        var places = new Vector2[count];
        for (var i = 0; i < count; i++) places[i] = new(x + i * step, y);
        return places;
    }

    private static readonly uint Unlit = 0x50606060;

    private static JobPicture Samurai(int level)
    {
        const string Blade = "JobHudSAM0", Seals = "JobHudSAM1";
        GaugeField Sen(SenFlags seal) => new(g => (g->Samurai.SenFlags & seal) != 0 ? 1 : 0,
            (g, v) => g->Samurai.SenFlags = v != 0 ? g->Samurai.SenFlags | seal : g->Samurai.SenFlags & ~seal, 1);
        Pips Seal(string name, SenFlags seal, int column, float x)
            => new(name, Sen(seal), new(Seals, column * 80, 80, 80, 80), new(Seals, column * 80, 0, 80, 80), [V(x, 116)], 0.95f);
        return new(V(400, 165),
        [
            new Bar("Kenki", new(g => g->Samurai.Kenki, (g, v) => g->Samurai.Kenki = (byte)v, 100), new(Blade, 116, 50, 278, 50), new(Blade, 116, 0, 278, 50), V(116, 4), V(152, 62), 0.01f, 0.98f),
            new Scenery(new(Blade, 0, 0, 116, 50), V(2, 4)),
            .. level < 80 ? (GaugePiece[])[] :
            [
                new Scenery(new(Blade, 0, 176, 102, 62), V(14, 86), 1.15f),
                new Pips("Meditation", new(g => g->Samurai.MeditationStacks, (g, v) => g->Samurai.MeditationStacks = (byte)v, 3), null, new(Blade, 66, 78, 24, 20), [V(45.6f, 123.4f), V(72.1f, 114.8f), V(99.1f, 123.4f)], 1.1f),
            ],
            Seal("Setsu", SenFlags.Setsu, 0, 196), Seal("Getsu", SenFlags.Getsu, 1, 274), Seal("Ka", SenFlags.Ka, 2, 352),
        ]);
    }

    private static JobPicture BlackMage(int level)
    {
        const string Moon = "JobHudBLM0", Soul = "JobHudBLM1";
        GaugeField element = new(g => g->BlackMage.ElementStance switch { > 0 => 1, < 0 => 2, _ => 0 },
            (g, v) => g->BlackMage.ElementStance = (sbyte)(v switch { 1 => 3, 2 => -3, _ => 0 }), 2);
        GaugeField stacks = new(g => Math.Abs(g->BlackMage.ElementStance),
            (g, v) => g->BlackMage.ElementStance = (sbyte)(g->BlackMage.ElementStance < 0 ? -v : v), 3);
        GaugeField paradox = new(g => (g->BlackMage.EnochianFlags & EnochianFlags.Paradox) != 0 ? 1 : 0,
            (g, v) => g->BlackMage.EnochianFlags = v != 0 ? g->BlackMage.EnochianFlags | EnochianFlags.Paradox : g->BlackMage.EnochianFlags & ~EnochianFlags.Paradox, 1);
        GaugeField souls = new(g => (int)g->BlackMage.EnochianFlags >> 2 & 7,
            (g, v) => g->BlackMage.EnochianFlags = (EnochianFlags)((int)g->BlackMage.EnochianFlags & 3 | v << 2), 6);
        var polyglots = JobActions.BlmPolyglotCap(level);
        Vector2[] crystals = [V(178, 34), V(202, 34), V(226, 34)];
        bool Ice(byte[] gauge) => element.Read(gauge) == 2;
        return new(V(400, 165),
        [
            new Scenery(new(Moon, 0, 0, 162, 144), V(4, 8)),
            new Choice("Element", element, [(0, "none", new(Moon, 302, 238, 52, 52), 0), (1, "Astral Fire III", new(Moon, 290, 52, 52, 52), 0), (2, "Umbral Ice III", new(Moon, 290, 0, 52, 52), 0)], V(58, 38), V(82, 82)),
            new Pips("Astral Fire", stacks, null, new(Moon, 342, 48, 20, 48), crystals, 1.05f, g => !Ice(g)),
            new Pips("Umbral Ice", stacks, null, new(Moon, 342, 0, 20, 48), crystals, 1.05f, Ice),
            new Pips("Umbral Hearts", new(g => g->BlackMage.UmbralHearts, (g, v) => g->BlackMage.UmbralHearts = (byte)v, 3), null, new(Moon, 182, 236, 24, 68), [V(178, 96), V(202, 96), V(226, 96)], 0.8f),
            .. Enumerable.Range(0, polyglots).Select(i => new Scenery(new(Moon, 270, 150, 54, 83), V(245 + i * 30, 0), 0.62f)),
            new Pips("Polyglot", new(g => g->BlackMage.PolyglotStacks, (g, v) => g->BlackMage.PolyglotStacks = (byte)v, polyglots), null, new(Moon, 324, 192, 30, 46), Row(262, 25.5f, 30, polyglots), 0.72f),
            .. level < 90 ? (GaugePiece[])[] : [new Pips("Paradox", paradox, new(Moon, 0, 324, 86, 40), new(Moon, 86, 324, 86, 40), [V(200, 144)], 1f)],
            .. level < 100 ? (GaugePiece[])[] :
            [
                new Scenery(new(Soul, 0, 0, 128, 128), V(262, 44), 0.95f),
                new Pips("Astral Soul", souls, null, new(Soul, 64, 128, 40, 40), [V(322.7f, 65.5f), V(354.8f, 84.3f), V(354.8f, 121.7f), V(322.7f, 142.5f), V(290.6f, 121.7f), V(290.6f, 84.3f)], 0.95f),
            ],
        ]);
    }

    private static JobPicture Astrologian()
    {
        const string Sheet = "JobHudAST0";
        (int, string, Art, uint) Symbol(AstrologianCard card, int column, int row) => ((int)card, $"the {card}", new(Sheet, 1 + column * 62, 1 + row * 62, 60, 60), 0);
        (int, string, Art, uint) none = (0, "none", new(Sheet, 390, 235, 1, 1), 0x01000000);
        GaugeField Card(int slot) => new(g => g->Astrologian.Cards >> slot * 4 & 0xF,
            (g, v) => g->Astrologian.Cards = (short)(g->Astrologian.Cards & ~(0xF << slot * 4) | v << slot * 4), 8);
        Scenery Frame(float x) => new(new(Sheet, 368, 2, 64, 88), V(x, 30), 1f);
        return new(V(400, 165),
        [
            new Scenery(new(Sheet, 1, 460, 146, 126), V(0, 16)),
            new Choice("Next draw", new(g => (int)g->Astrologian.CurrentDraw, (g, v) => g->Astrologian.CurrentDraw = (AstrologianDraw)v, 1),
                [(0, "Astral Draw", new(Sheet, 225, 362, 36, 36), 0), (1, "Umbral Draw", new(Sheet, 185, 362, 36, 36), 0)], V(48, 56), V(54, 54)),
            Frame(130), Frame(194), Frame(258), Frame(332),
            new Choice("First card", Card(0), [none, Symbol(AstrologianCard.Balance, 0, 0), Symbol(AstrologianCard.Spear, 3, 0)], V(140, 52), V(44, 44)),
            new Choice("Second card", Card(1), [none, Symbol(AstrologianCard.Arrow, 2, 0), Symbol(AstrologianCard.Bole, 1, 0)], V(204, 52), V(44, 44)),
            new Choice("Third card", Card(2), [none, Symbol(AstrologianCard.Spire, 0, 1), Symbol(AstrologianCard.Ewer, 1, 1)], V(268, 52), V(44, 44)),
            new Choice("Crown card", Card(3), [none, Symbol(AstrologianCard.Lord, 3, 1), Symbol(AstrologianCard.Lady, 2, 1)], V(342, 52), V(44, 44)),
        ]);
    }

    private static JobPicture DarkKnight(int level)
    {
        const string Sword = "JobHudDRK0", Mask = "JobHudDRK1";
        GaugeField dark = new(g => g->DarkKnight.DarksideTimer, (g, v) => g->DarkKnight.DarksideTimer = (ushort)v, 60000);
        GaugeField shadow = new(g => g->DarkKnight.ShadowTimer, (g, v) => g->DarkKnight.ShadowTimer = (ushort)v, 22000);
        return new(V(400, 165),
        [
            new Scenery(new(Sword, 0, 0, 96, 88), V(4, 2)),
            new Bar("Blood", new(g => g->DarkKnight.Blood, (g, v) => g->DarkKnight.Blood = (byte)v, 100), null, new(Sword, 57, 92, 173, 16), V(112, 38), V(52, 47)),
            new Scenery(new(Sword, 96, 0, 228, 88), V(88, 2)),
            new Scenery(new(Mask, 0, 0, 124, 136), V(300, 40), 0.86f),
            new Timer("Darkside", dark, V(356, 104), 20f),
            new Pips("Dark Arts", new(g => g->DarkKnight.DarkArtsState != 0 ? 1 : 0, (g, v) => g->DarkKnight.DarkArtsState = (byte)v, 1), new(Sword, 324, 28, 56, 56), new(Sword, 0, 88, 56, 56), [V(52, 126)], 1f),
            .. level < 80 ? (GaugePiece[])[] : [new Scenery(new(Sword, 0, 212, 240, 60), V(96, 98), 0.8f, 0.8f), new Timer("Living Shadow", shadow, V(192, 140), 18f)],
        ]);
    }
}
