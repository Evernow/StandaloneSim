using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;

namespace AnoMech.Scenarios.Fru.P3UltimateRelativity;

public sealed class FruP3UltimateRelativityAi(bool lpdu = false) : FruP3UltimateRelativityMovementAi
{
    public override string Name => lpdu ? "LPDU" : "NA";
    public override string Group => lpdu ? "EU" : "NA";

    private static readonly PartyRole[] NaDpsPriority = [PartyRole.CasterDps, PartyRole.PhysRangedDps, PartyRole.MeleeDpsA, PartyRole.MeleeDpsB];
    private static readonly PartyRole[] NaSupportPriority = [PartyRole.ShieldHealer, PartyRole.RegenHealer, PartyRole.MainTank, PartyRole.OffTank];
    private static readonly PartyRole[] LpduDpsPriority = [PartyRole.PhysRangedDps, PartyRole.MeleeDpsA, PartyRole.MeleeDpsB, PartyRole.CasterDps];
    private static readonly PartyRole[] LpduSupportPriority = [PartyRole.RegenHealer, PartyRole.MainTank, PartyRole.OffTank, PartyRole.ShieldHealer];

    private PartyRole[] DpsPriority => lpdu ? LpduDpsPriority : NaDpsPriority;
    private PartyRole[] SupportPriority => lpdu ? LpduSupportPriority : NaSupportPriority;

    protected override float GathersFrom => 11.5f;
    protected override float GathersTo => 17f;

    public override int HourglassClock(PartyRole role)
    {
        var debuff = State.Debuff(role);
        return debuff switch
        {
            RelativityDebuff.ShortDps => IsWestOfPair(role, DpsPriority) ? 5 : 3,
            RelativityDebuff.ShortSupport => 0,
            RelativityDebuff.MediumDps => 2,
            RelativityDebuff.MediumSupport => 6,
            RelativityDebuff.LongSupport => IsWestOfPair(role, SupportPriority) ? 7 : 1,
            _ => 4,
        };
    }

    public override int NorthClock => 0;
    public override string WhichIsNorth => "New north is between the two hourglasses with a yellow tether that are close together";

    public override string WhyHourglass(PartyRole role) => State.Debuff(role) switch
    {
        RelativityDebuff.ShortDps => WhyInPair(role, DpsPriority, "short fire DPS"),
        RelativityDebuff.LongSupport => WhyInPair(role, SupportPriority, "long fire tanks and healers"),
        RelativityDebuff.ShortSupport => "the tank or healer with short fire, or with Dark Blizzard in its place, always takes it",
        RelativityDebuff.MediumDps => "the medium fire DPS always takes it",
        RelativityDebuff.MediumSupport => "the medium fire tank or healer always takes it",
        _ => "the DPS with long fire, or with Dark Blizzard in its place, always takes it",
    };

    private string WhyInPair(PartyRole role, PartyRole[] priority, string pair)
        => $"{Voice.You(role)}{Voice.Verb(role, "'re", " is")} the {(IsWestOfPair(role, priority) ? "first" : "second")} of the two {pair} in the {Name} order ({string.Join(", ", priority.Select(Voice.ShortName))})";

    private bool IsWestOfPair(PartyRole role, PartyRole[] priority)
        => priority.First(r => State.Debuff(r) == State.Debuff(role)) == role;
}
