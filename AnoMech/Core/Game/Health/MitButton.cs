using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.Game.Health;

// Whose a button's effect is.
public enum MitReach { Party, Boss, Self, Partner, Tank }

// One thing a mit plan asks for, whichever button each job has for it.
// Presses: a job's presses in order, the last the one the plan is about. Shows: any of these up says it was
// pressed, on whoever it reaches.
public sealed record MitButton(string Name, float Seconds, MitReach Reach, IReadOnlyDictionary<JobId, uint[]> Presses, params ushort[] Shows)
{
    public bool HasIt(byte classJob) => Presses.ContainsKey((JobId)classJob);
    // A tank's own goes by the name on their hotbar.
    public string NameFor(byte classJob, int level) => Reach == MitReach.Self && ActionOf(classJob) is var own and not 0 ? Natives.Data.ActionName(AtLevel(own, level)) : Name;
    public uint ActionOf(byte classJob) => Presses.TryGetValue((JobId)classJob, out var presses) ? presses[^1] : 0;

    // The icon it goes by: that job's own, else the first job's.
    public uint IconAction(byte classJob) => ActionOf(classJob) is var own and not 0 ? own : Presses.Values.First()[^1];

    public bool OnBoss => Reach == MitReach.Boss;

    // A trait lengthens these three.
    public float SecondsAt(int level) => level < 98 && (this == Reprisal || this == Feint || this == Addle) ? 10f : Seconds;

    // For after the hit: it heals and leaves nothing to look for.
    public bool IsHeal { get; init; }

    // It gives HP, or more from heals, and keeps no damage off.
    public bool OnlyHeals { get => field || IsHeal; init; }

    // A hit uses it up.
    public bool IsShield => Shows.Any(id => id is 297 or 2607 or 2609 or 2612 or 1917 or 2613 or 3903 or 1362 or 1457 or 2709);

    // The Blackest Night, on the one it is for.
    public bool IsUsedUp => IsShield || Shows.Contains((ushort)1178);

    // What the button is at that level, as the game itself turns one into the other.
    public static uint AtLevel(uint action, int level) => action switch
    {
        36920 when level < 92 => 17,
        36923 when level < 92 => 44,
        36927 when level < 92 => 3636,
        36935 when level < 92 => 16148,
        25746 when level < 82 => 3542,
        25751 when level < 82 => 3551,
        25754 when level < 82 => 7393,
        25758 when level < 82 => 16161,
        186 when level >= 96 => 37013,
        3601 when level >= 96 => 37030,
        24292 when level >= 96 => 37034,
        _ => action,
    };

    private static IReadOnlyDictionary<JobId, uint[]> By(params (JobId Job, uint[] Presses)[] by) => by.ToDictionary(b => b.Job, b => b.Presses);
    private static IReadOnlyDictionary<JobId, uint[]> All(uint action, params JobId[] jobs) => jobs.ToDictionary(j => j, _ => new[] { action });

    private static readonly JobId[] Tanks = [JobId.Paladin, JobId.Warrior, JobId.DarkKnight, JobId.Gunbreaker];
    private static readonly JobId[] Melees = [JobId.Monk, JobId.Dragoon, JobId.Ninja, JobId.Samurai, JobId.Reaper, JobId.Viper];
    private static readonly JobId[] Casters = [JobId.BlackMage, JobId.Summoner, JobId.RedMage, JobId.Pictomancer];

    // The tanks'
    public static readonly MitButton Reprisal = new("Reprisal", 15f, MitReach.Boss, All(7535, Tanks), 1193);
    public static readonly MitButton TankParty = new("Tank party mitigation", 15f, MitReach.Party,
        By((JobId.Paladin, [3540]), (JobId.Warrior, [7388]), (JobId.DarkKnight, [16471]), (JobId.Gunbreaker, [16160])), 1362, 1457, 1894, 1839);
    public static readonly MitButton PassageOfArms = new("Passage of Arms", 18f, MitReach.Party, By((JobId.Paladin, [7385])), 1175, 1176);

    public static readonly MitButton Invulnerability = new("Invulnerability", 10f, MitReach.Self,
        By((JobId.Paladin, [30]), (JobId.Warrior, [43]), (JobId.DarkKnight, [3638]), (JobId.Gunbreaker, [16152])), 82, 409, 810, 1836, 811, 3255);
    public static readonly MitButton BigMitigation = new("40% mitigation", 15f, MitReach.Self,
        By((JobId.Paladin, [36920]), (JobId.Warrior, [36923]), (JobId.DarkKnight, [36927]), (JobId.Gunbreaker, [36935])), 3829, 3832, 3835, 3838, 74, 89, 747, 1834);
    public static readonly MitButton Rampart = new("Rampart", 20f, MitReach.Self, All(7531, Tanks), 1191);
    public static readonly MitButton ExtraMitigation = new("Second mitigation", 10f, MitReach.Self,
        By((JobId.Paladin, [22]), (JobId.Warrior, [40]), (JobId.DarkKnight, [3634]), (JobId.Gunbreaker, [16140])), 77, 87, 746, 1832);
    public static readonly MitButton ShortMitigation = new("Short mitigation", 4f, MitReach.Self,
        By((JobId.Paladin, [25746]), (JobId.Warrior, [25751]), (JobId.DarkKnight, [7393]), (JobId.Gunbreaker, [25758])), 2674, 2678, 1178, 2683, 1856, 735, 1840);
    public static readonly MitButton PartnerMitigation = new("Mitigation on the other tank", 4f, MitReach.Partner,
        By((JobId.Paladin, [7382]), (JobId.Warrior, [16464]), (JobId.DarkKnight, [7393]), (JobId.Gunbreaker, [25758])), 1174, 1858, 1178, 2683, 1840);

    // The damage dealers'
    public static readonly MitButton Feint = new("Feint", 15f, MitReach.Boss, All(7549, Melees), 1195);
    public static readonly MitButton Addle = new("Addle", 15f, MitReach.Boss, All(7560, Casters), 1203);
    public static readonly MitButton RangedParty = new("Ranged party mitigation", 15f, MitReach.Party,
        By((JobId.Bard, [7405]), (JobId.Machinist, [16889]), (JobId.Dancer, [16012])), 1934, 1951, 1826);
    public static readonly MitButton Dismantle = new("Dismantle", 10f, MitReach.Boss, By((JobId.Machinist, [2887])), 860);
    public static readonly MitButton CasterParty = new("Caster party mitigation", 10f, MitReach.Party,
        By((JobId.RedMage, [25857]), (JobId.Pictomancer, [34685, 34686])), 2707, 3687);
    public static readonly MitButton Mantra = new("Mantra", 15f, MitReach.Party, By((JobId.Monk, [65])), 102) { OnlyHeals = true };
    public static readonly MitButton Minne = new("Nature's Minne", 15f, MitReach.Party, By((JobId.Bard, [7408])), 1202) { OnlyHeals = true };

    // A healer's on whichever tank is in for it.
    public static readonly MitButton TankCare = new("Healer's mitigation on the tank", 8f, MitReach.Tank,
        By((JobId.WhiteMage, [25861]), (JobId.Scholar, [25867]), (JobId.Astrologian, [25873]), (JobId.Sage, [24303])), 2708, 2710, 2717, 2619);

    // White Mage
    public static readonly MitButton Temperance = new("Temperance", 22f, MitReach.Party, By((JobId.WhiteMage, [16536])), 1873);
    public static readonly MitButton DivineCaress = new("Divine Caress", 10f, MitReach.Party, By((JobId.WhiteMage, [37011])), 3903);
    public static readonly MitButton Plenary = new("Plenary Indulgence", 10f, MitReach.Party, By((JobId.WhiteMage, [7433])), 1219);
    public static readonly MitButton Asylum = new("Asylum", 24f, MitReach.Party, By((JobId.WhiteMage, [3569])), 1912) { OnlyHeals = true };
    public static readonly MitButton Liturgy = new("Liturgy of the Bell", 20f, MitReach.Party, By((JobId.WhiteMage, [25862])), 2709) { OnlyHeals = true };

    // Scholar
    public static readonly MitButton SacredSoil = new("Sacred Soil", 17f, MitReach.Party, By((JobId.Scholar, [188])), 299);
    public static readonly MitButton Succor = new("Succor", 30f, MitReach.Party, By((JobId.Scholar, [186])), 297);
    public static readonly MitButton Spreadlo = new("Deployment Tactics", 28f, MitReach.Party, By((JobId.Scholar, [16542, 185, 3585])), 297);
    public static readonly MitButton Illumination = new("Fey Illumination", 20f, MitReach.Party, By((JobId.Scholar, [16538])), 317, 1875);
    public static readonly MitButton Expedient = new("Expedient", 20f, MitReach.Party, By((JobId.Scholar, [25868])), 2711);
    public static readonly MitButton Consolation = new("Consolation", 30f, MitReach.Party, By((JobId.Scholar, [16545, 16546])), 1917);
    public static readonly MitButton WhisperingDawn = new("Whispering Dawn", 21f, MitReach.Party, By((JobId.Scholar, [16537])), 315, 1874) { OnlyHeals = true };
    public static readonly MitButton Seraphism = new("Seraphism", 20f, MitReach.Party, By((JobId.Scholar, [37014])), 3885) { OnlyHeals = true };

    public static readonly MitButton FeyBlessing = new("Fey Blessing", 1f, MitReach.Party, By((JobId.Scholar, [16543]))) { IsHeal = true };
    public static readonly MitButton Indomitability = new("Indomitability", 1f, MitReach.Party, By((JobId.Scholar, [3583]))) { IsHeal = true };
    public static readonly MitButton Assize = new("Assize", 1f, MitReach.Party, By((JobId.WhiteMage, [3571]))) { IsHeal = true };

    // Astrologian
    public static readonly MitButton Neutral = new("Neutral Sect", 20f, MitReach.Party, By((JobId.Astrologian, [16559])), 1892, 1921);
    public static readonly MitButton SunSign = new("Sun Sign", 15f, MitReach.Party, By((JobId.Astrologian, [37031])), 3896);
    public static readonly MitButton Collective = new("Collective Unconscious", 10f, MitReach.Party, By((JobId.Astrologian, [3613])), 849);
    public static readonly MitButton Macrocosmos = new("Macrocosmos", 15f, MitReach.Party, By((JobId.Astrologian, [25874])), 2718) { OnlyHeals = true };
    public static readonly MitButton CelestialOpposition = new("Celestial Opposition", 15f, MitReach.Party, By((JobId.Astrologian, [16553])), 1879) { OnlyHeals = true };

    // Sage
    public static readonly MitButton Kerachole = new("Kerachole", 15f, MitReach.Party, By((JobId.Sage, [24298])), 2618);
    public static readonly MitButton Holos = new("Holos", 20f, MitReach.Party, By((JobId.Sage, [24310])), 3003);
    public static readonly MitButton Panhaima = new("Panhaima", 15f, MitReach.Party, By((JobId.Sage, [24311])), 2613, 2643);
    public static readonly MitButton SageShields = new("Eukrasian Prognosis", 30f, MitReach.Party, By((JobId.Sage, [24290, 24292])), 2609);
    public static readonly MitButton Philosophia = new("Philosophia", 20f, MitReach.Party, By((JobId.Sage, [37035])), 3899) { OnlyHeals = true };
    public static readonly MitButton Haima = new("Haima", 15f, MitReach.Tank, By((JobId.Sage, [24305])), 2612, 2642);
    public static readonly MitButton SageShield = new("Eukrasian Diagnosis", 30f, MitReach.Tank, By((JobId.Sage, [24290, 24291])), 2607);
    public static readonly MitButton Krasis = new("Krasis", 10f, MitReach.Tank, By((JobId.Sage, [24317])), 2622) { OnlyHeals = true };
    public static readonly MitButton Ixochole = new("Ixochole", 1f, MitReach.Party, By((JobId.Sage, [24299]))) { IsHeal = true };
    public static readonly MitButton Physis = new("Physis", 15f, MitReach.Party, By((JobId.Sage, [24302])), 2620) { OnlyHeals = true };

    // Pressed and still up: on an enemy, on the tanks hit, or on anyone of the party. Whom it reached is what the damage is for.
    // Pressed there now, it gets to most of the party: one that goes off around whoever presses it doesn't from far away.
    public bool GetsToMost(SimWorld world, SimCharacter presser)
    {
        if (Reach != MitReach.Party || this == PassageOfArms || presser is not ISimPartyMember { ClassJob: var job } || ActionOf(job) is not (var own and > 0)) return true;
        if (Natives.Data.Action(AtLevel(own, FightLevel.Now)) is not { TargetArea: false, CanTargetParty: false, EffectRange: var range and > 0 }) return true;
        var all = world.Party.ActiveMembers().Where(m => m.IsAlive()).ToList();
        return all.Count(m => Vector3.Distance(m.Position, presser.Position) <= range) * 2 >= all.Count;
    }

    public bool IsUp(SimWorld world, IReadOnlyCollection<SimCharacter>? struck = null)
    {
        var on = (Reach switch
        {
            MitReach.Self or MitReach.Partner or MitReach.Tank => struck ?? [],
            MitReach.Boss => world.Children.OfType<SimEnemy>().Where(e => e.IsAlive()),
            _ => world.Party.ActiveMembers().Where(m => m.IsAlive()),
        }).ToList();
        var have = on.Count(who => who.ActiveStatuses.Any(s => Shows.Contains(s.StatusId)));
        // Adloquium leaves the same on one person.
        return Reach == MitReach.Party && Shows.Contains(Galvanize) ? have * 3 >= on.Count && have > 0 : have > 0;
    }

    private const ushort Galvanize = 297;

    // How long it still lasts on the party.
    public float Left(SimWorld world) => world.Party.ActiveMembers().Select(LeftOn).DefaultIfEmpty(0f).Max();

    public float LeftOn(SimCharacter who) => who.ActiveStatuses.Where(s => Shows.Contains(s.StatusId)).Select(s => s.RemainingTime).DefaultIfEmpty(0f).Max();

}
