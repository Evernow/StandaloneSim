using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.P3UltimateRelativity.FruP3UltimateRelativityState;

namespace AnoMech.Scenarios.Fru.P3UltimateRelativity;

public sealed class FruP3UltimateRelativityJpAi : FruP3UltimateRelativityMovementAi, ISelfMarkingStrat
{
    public override string Name => "JP · Mana";
    public override string Group => "JP";

    private const float WhoeverIsUnmarkedGetsASignAt = 19f;

    private static readonly string[] Compass = ["North", "North-east", "East", "South-east", "South", "South-west", "West", "North-west"];
    private static readonly Vector3 Yellow = new(0.95f, 0.8f, 0.3f);
    private static readonly Vector3 Purple = new(0.7f, 0.45f, 0.95f);
    private static readonly SelfMarkSpots Hourglasses = new("the yellow tether away from the other two",
        new Dictionary<Sign, int>
        {
            [Sign.Bind3] = 0, [Sign.Attack2] = 1, [Sign.Ignore2] = 2, [Sign.Bind2] = 3,
            [Sign.Attack3] = 4, [Sign.Bind1] = 5, [Sign.Ignore1] = 6, [Sign.Attack1] = 7,
        },
        [
            new([Sign.Bind1, Sign.Bind2, Sign.Bind3], "yellow tether, 1st lasers", Yellow),
            new([Sign.Attack1, Sign.Attack2, Sign.Attack3], "no tether, 2nd lasers"),
            new([Sign.Ignore1, Sign.Ignore2], "purple tether, 3rd lasers", Purple),
        ]);
    private static readonly SelfMarkFamily ShortDps = Family("attack", RelativityDebuff.ShortDps, Sign.Attack1, Sign.Attack2);
    private static readonly SelfMarkFamily ShortSupport = Family("attack3", RelativityDebuff.ShortSupport, Sign.Attack3);
    private static readonly SelfMarkFamily MediumDps = Family("ignore2", RelativityDebuff.MediumDps, Sign.Ignore2);
    private static readonly SelfMarkFamily MediumSupport = Family("ignore1", RelativityDebuff.MediumSupport, Sign.Ignore1);
    private static readonly SelfMarkFamily LongDps = Family("bind3", RelativityDebuff.LongDps, Sign.Bind3);
    private static readonly SelfMarkFamily LongSupport = Family("bind", RelativityDebuff.LongSupport, Sign.Bind1, Sign.Bind2);
    private static readonly SelfMarkMacro HourglassMarks =
        new(AssignAt, WhoeverIsUnmarkedGetsASignAt, Hourglasses, ShortDps, ShortSupport, MediumDps, MediumSupport, LongDps, LongSupport);

    public SelfMarkMacro SelfMarks => HourglassMarks;

    private readonly Dictionary<PartyRole, Sign> selfMarks = new();

    protected override float GathersFrom => 14f;
    protected override float GathersTo => 18.5f;

    public override void Run(FruP3UltimateRelativityState state, SimWorld world)
    {
        base.Run(state, world);
        SelfMarkInTheOrderEveryonePressesTheirMacro();
        world.Events.Add(StunEndAt + 1f, world.Party.ClearMarks);
    }

    protected override bool KnowsTheirHourglass(PartyRole role)
        => World.Events.Elapsed >= WhoeverIsUnmarkedGetsASignAt || World.Party.Get(role) is { } member && World.Party.SignOn(member) is not null;

    private void SelfMarkInTheOrderEveryonePressesTheirMacro()
    {
        selfMarks.Clear();
        State.PressOrder = HourglassMarks.PressAll(World, FamilyOf, "relativity-self-marks", State.PressOrder);
        foreach (var role in State.PressOrder)
            selfMarks[role] = FamilyOf(role).Marks.Select(m => m.Sign).First(sign => !selfMarks.ContainsValue(sign));
    }

    private SelfMarkFamily FamilyOf(PartyRole role) => State.Debuff(role) switch
    {
        RelativityDebuff.ShortDps => ShortDps,
        RelativityDebuff.ShortSupport => ShortSupport,
        RelativityDebuff.MediumSupport => MediumSupport,
        RelativityDebuff.MediumDps => MediumDps,
        RelativityDebuff.LongSupport => LongSupport,
        _ => LongDps,
    };

    private Sign SignOf(PartyRole role)
    {
        foreach (var marked in Enum.GetValues<PartyRole>())
            if (World.Party.Get(marked) is { } member && World.Party.SignOn(member) is { } shown && FamilyOf(marked).Marks.Any(m => m.Sign == shown))
                TradeForTheSignShown(marked, shown);
        return selfMarks[role];
    }

    private void TradeForTheSignShown(PartyRole role, Sign shown)
    {
        var planned = selfMarks.Single(mark => mark.Value == shown).Key;
        (selfMarks[planned], selfMarks[role]) = (selfMarks[role], shown);
    }

    private static SelfMarkFamily Family(string word, RelativityDebuff debuff, params Sign[] signs)
    {
        var dps = debuff is RelativityDebuff.ShortDps or RelativityDebuff.MediumDps or RelativityDebuff.LongDps;
        var wave = FruP3UltimateRelativityState.FireWave(debuff);
        var fire = new SelfMarkDebuff(FruConstants.StatusId.DarkFireWaiting, FireAt(wave) - AssignAt);
        SelfMarkDebuff[] debuffs = debuff is RelativityDebuff.ShortSupport or RelativityDebuff.LongDps
            ? [fire, new SelfMarkDebuff(FruConstants.StatusId.DarkBlizzardWaiting)]
            : [fire];
        return new SelfMarkFamily(dps ? "DPS" : "Tank / healer", word, debuffs, signs.Select(sign => new SelfMark(sign, [HourglassJob(sign)])).ToArray(), dps);
    }

    private static SelfMarkJob HourglassJob(Sign sign)
        => new($"{Compass[Hourglasses.Clocks[sign]]} hourglass", StunAt, $"{Hourglasses.Notes.Single(note => note.Signs.Contains(sign)).Text}; the lone yellow is north");

    private static int HourglassClockFromSingleYellowTetherNorth(int manaClock) => (manaClock + 4) % 8;

    public override int NorthClock => HourglassClockFromSingleYellowTetherNorth(0);
    public override string WhichIsNorth => "New north is the hourglass with a yellow tether that's on its own";
    public override string WhyHourglass(PartyRole role) => $"the sign over your head was {Voice.SignName(SignOf(role))}, and each sign has an hourglass of its own";

    public override int HourglassClock(PartyRole role) => HourglassClockFromSingleYellowTetherNorth(Hourglasses.Clocks[SignOf(role)]);
}
