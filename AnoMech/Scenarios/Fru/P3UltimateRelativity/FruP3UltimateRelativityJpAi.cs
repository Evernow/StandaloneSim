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

public sealed class FruP3UltimateRelativityJpAi : IScenarioAi<FruP3UltimateRelativityState>, ISelfMarkingStrat, IRelativityStrat
{
    public string Name => "JP · Mana";
    public string Group => "JP";

    private const float S = 1f / 2.358f;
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

    private FruP3UltimateRelativityState state = null!;
    private SimWorld world = null!;
    private readonly Dictionary<PartyRole, Sign> selfMarks = new();

    public void Run(FruP3UltimateRelativityState stateParam, SimWorld worldParam)
    {
        state = stateParam;
        world = worldParam;
        SelfMarkInTheOrderEveryonePressesTheirMacro();
        var ai = new AiManager(world);
        ai.Move(1f, () => ByRole(CenterSpot));
        ai.Move(19.2f, () => ByRole(role => FireSpot(role, 0)), arrivalTime: FireAt(0));
        ai.Move(23.9f, () => ByRole(role => BaitSpot(role, 0)), arrivalTime: ReturnAt(earlyReturn: true));
        LeaveLaserNowOthersArriveBy(ai, 28.6f, 0, role => FireSpot(role, 1, intermediate: true), arrivalTime: 30.6f);
        ai.Move(30.6f, () => ByRole(role => FireSpot(role, 1)), jitter: 0f, arrivalTime: FireAt(1));
        ai.Move(34f, () => ByRole(role => BaitSpot(role, 1)), arrivalTime: ReturnAt(earlyReturn: false));
        LeaveLaserNowOthersArriveBy(ai, 38.7f, 1, role => FireSpot(role, 2), arrivalTime: FireAt(2));
        ai.Move(45f, () => ByRole(role => BaitSpot(role, 2)), arrivalTime: LaserHitAt(2, 0));
        LeaveLaserNowOthersArriveBy(ai, 49.1f, 2, CenterSpot, arrivalTime: 51f);
        world.Events.Add(51f, () => FaceOutwardForShadoweye(world));
        ai.Move(StunEndAt + 0.1f, () => ByRole(role => Direction(role) * 0.5f), arrivalTime: 59.2f);
        world.Events.Add(StunEndAt + 1f, world.Party.ClearMarks);
    }

    private void SelfMarkInTheOrderEveryonePressesTheirMacro()
    {
        selfMarks.Clear();
        state.PressOrder = HourglassMarks.PressAll(world, FamilyOf, "relativity-self-marks", state.PressOrder);
        foreach (var role in state.PressOrder)
            selfMarks[role] = FamilyOf(role).Marks.Select(m => m.Sign).First(sign => !selfMarks.ContainsValue(sign));
    }

    private SelfMarkFamily FamilyOf(PartyRole role) => state.Debuff(role) switch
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
            if (world.Party.Get(marked) is { } member && world.Party.SignOn(member) is { } shown && FamilyOf(marked).Marks.Any(m => m.Sign == shown))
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

    private void LeaveLaserNowOthersArriveBy(AiManager ai, float time, int laserWave, Func<PartyRole, Vector3?> at, float arrivalTime)
    {
        ai.Move(time, () => ByRole(role => BaitedLaser(role, laserWave) ? at(role) : null));
        ai.Move(time, () => ByRole(role => BaitedLaser(role, laserWave) ? null : at(role)), arrivalTime: arrivalTime);
    }

    private bool BaitedLaser(PartyRole role, int wave) => Wave(HourglassClock(role)) == wave;

    private void FaceOutwardForShadoweye(SimWorld world)
    {
        foreach (var role in Enum.GetValues<PartyRole>())
            if (world.Party.Get(role) is { } member && member.IsAlive())
            {
                member.StopMoving();
                member.Face(member.Position + Direction(role) * 100f);
            }
    }

    private static int HourglassClockFromSingleYellowTetherNorth(int manaClock) => (manaClock + 4) % 8;

    public int NorthClock => HourglassClockFromSingleYellowTetherNorth(0);
    public string WhichIsNorth => "New north is the hourglass with a yellow tether that's on its own";
    public string WhyHourglass(PartyRole role) => $"the sign over your head was {Voice.SignName(SignOf(role))}, and each sign has an hourglass of its own";

    public int HourglassClock(PartyRole role) => HourglassClockFromSingleYellowTetherNorth(Hourglasses.Clocks[SignOf(role)]);

    private Vector3 Direction(PartyRole role) => state.Direction(HourglassClock(role));
    private Vector3 At(PartyRole role, float radius) => Direction(role) * radius;

    private Vector3 Bait(PartyRole role)
    {
        var direction = Direction(role);
        var tangent = new Vector3(-direction.Z, 0f, direction.X);
        return direction * (23f * S) + tangent * (state.Clockwise(HourglassClock(role)) ? -1f : 1f) * (4.1f * S);
    }

    public Vector3? FireSpot(PartyRole role, int wave) => FireSpot(role, wave, intermediate: false);

    private Vector3? FireSpot(PartyRole role, int wave, bool intermediate)
    {
        var fireWave = FruP3UltimateRelativityState.FireWave(state.Debuff(role));
        if (wave == 0 && state.Debuff(role) == RelativityDebuff.ShortSupport && !state.DpsIce) return At(role, 20.5f * S);
        return At(role, fireWave == wave ? (intermediate ? 20.5f : 32.5f) * S : 3f * S);
    }

    public Vector3? BaitSpot(PartyRole role, int wave)
    {
        if (BaitedLaser(role, wave)) return Bait(role);
        if (wave == 0) return At(role, state.DarkEruption(role) ? 20.5f * S : 3f * S);
        if (wave == 1 && state.Debuff(role) is RelativityDebuff.MediumDps or RelativityDebuff.MediumSupport) return At(role, 10.25f * S);
        return At(role, 3f * S);
    }

    private Vector3? CenterSpot(PartyRole role) => At(role, 3f * S);

    private static IAiMove ByRole(Func<PartyRole, Vector3?> at)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(role => at(role) is { } p ? new Vector2(p.X, p.Z) : (Vector2?)null).ToArray()).NaturalOrder();
}
