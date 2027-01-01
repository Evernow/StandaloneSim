using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;

namespace AnoMech.Scenarios.Tea.P3AlexanderPrime;

public enum InceptionDebuff { RestrainingOrder, SharedSentence, AggravatedAssault }

public sealed class TeaP3AlexanderPrimeStateOverrides : IStartPoints
{
    // --- Fight-wide: one roll the whole sim shares -------------------------------------
    public P3Practice Practice { get; set; }
    public AfterStart Then { get; set; }
    IReadOnlyList<StartPoint> IStartPoints.All => TeaP3AlexanderPrimePractice.All;
    int IStartPoints.Picked { get => (int)Practice; set => Practice = (P3Practice)value; }
    float IStartPoints.ClockAhead => 0f;
    internal bool Plays(P3Practice part) => TeaP3AlexanderPrimePractice.Plays(Practice, Then == AfterStart.KeepGoing, part);
    internal bool HasSettings => Plays(P3Practice.Inception) || Plays(P3Practice.Wormhole);
    internal bool Shows(string setting) => setting switch
    {
        nameof(RestrainingOrderTank) or nameof(AlexanderPrimeNorth) or nameof(SacramentSpot) or nameof(Orb) or nameof(Debuff) => Plays(P3Practice.Inception),
        nameof(BruteJusticeNorthWest) or nameof(PuddlesMirrored) or nameof(Number) or nameof(Enumeration) => Plays(P3Practice.Wormhole),
        _ => true,
    };
    // Null = random.
    public PartyRole? RestrainingOrderTank { get; set; }
    public bool? AlexanderPrimeNorth { get; set; }
    // 0..7: Alexander Prime's Sacrament spot, 22.5° + 45° × k clockwise from north.
    public int? SacramentSpot { get; set; }
    public bool? BruteJusticeNorthWest { get; set; }
    public bool? PuddlesMirrored { get; set; }

    // Headless runs pin the rest of the roll. Internal, so settings sync and the summary skip them.
    // The kill falls short: the enrage that check guards goes off.
    internal bool CruiseChaserSurvives { get; set; }
    internal bool AlexanderPrimeSurvives { get; set; }
    // Every player's damage over time ticks this far into each 3s.
    internal float? TickClock { get; set; }

    // --- Per player: everyone has their own ---------------------------------------------
    // True = a Plasmasphere's tether, false = a Judgment Crystal.
    public PerRoleSetting<bool> Orb { get; set; } = new();
    // DPS only; the Restraining Order's tank is the fight-wide row.
    public PerRoleSetting<InceptionDebuff> Debuff { get; set; } = new();
    // 1..8.
    public PerRoleSetting<int> Number { get; set; } = new();
    // DPS only.
    public PerRoleSetting<bool> Enumeration { get; set; } = new();

    public SettingsConflicts Validate()
    {
        var conflicts = new SettingsConflicts();
        if (!PerRole.SeatsActive) return conflicts;
        var (inception, wormhole) = (Plays(P3Practice.Inception), Plays(P3Practice.Wormhole));
        if (inception)
        {
            conflicts.AtMost(4, PerRole.All.Where(r => Orb[r] == true).ToList(), "a Plasmasphere");
            conflicts.AtMost(4, PerRole.All.Where(r => Orb[r] == false).ToList(), "a Judgment Crystal");
            conflicts.AtMost(1, PerRole.All.Where(r => Debuff[r] == InceptionDebuff.RestrainingOrder).ToList(), "the DPS Restraining Order");
            conflicts.AtMost(1, PerRole.All.Where(r => Debuff[r] == InceptionDebuff.SharedSentence).ToList(), "Shared Sentence");
            conflicts.AtMost(2, PerRole.All.Where(r => Debuff[r] == InceptionDebuff.AggravatedAssault).ToList(), "an Aggravated Assault");
        }
        if (wormhole)
        {
            foreach (var number in Enumerable.Range(1, 8))
                conflicts.AtMost(1, PerRole.All.Where(r => Number[r] == number).ToList(), $"number {number}");
            conflicts.AtMost(2, PerRole.All.Where(r => Enumeration[r] == true).ToList(), "an Enumeration");
        }
        var supportsAsking = PerRole.All.Where(r => !r.IsDps() && (inception && Debuff[r] is not null || wormhole && Enumeration[r] == true)).ToList();
        if (supportsAsking.Count > 0)
            conflicts.Add($"{SettingsConflicts.Seats(supportsAsking)} asked for a DPS-only debuff or marker.");
        return conflicts;
    }
}
