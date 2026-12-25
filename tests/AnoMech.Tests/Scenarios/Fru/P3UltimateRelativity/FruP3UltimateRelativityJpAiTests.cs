using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Fru.P3UltimateRelativity;
using AnoMech.Windows;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

// The JP Mana strat orients on the single yellow tether as north (the hourglass at layout clock 4):
// DPS long/Blizzard N, short DPS NW/NE, mid DPS E, short T/H S, long T/H SW/SE, mid T/H W. Unturned
// layout, so the hourglass clocks are Mana's turned half a circle.
public class FruP3UltimateRelativityJpAiTests
{
    private static readonly int Mana = new FruP3UltimateRelativityScenario().AiStrats
        .Select((ai, index) => (ai, index))
        .Single(s => s.ai is FruP3UltimateRelativityJpAi)
        .index;

    private static readonly Dictionary<PartyRole, RelativityDebuff> Debuffs = new()
    {
        [MeleeDpsA] = RelativityDebuff.ShortDps,
        [MeleeDpsB] = RelativityDebuff.ShortDps,
        [PhysRangedDps] = RelativityDebuff.MediumDps,
        [CasterDps] = RelativityDebuff.LongDps,
        [MainTank] = RelativityDebuff.LongSupport,
        [OffTank] = RelativityDebuff.LongSupport,
        [RegenHealer] = RelativityDebuff.MediumSupport,
        [ShieldHealer] = RelativityDebuff.ShortSupport,
    };

    // Whoever presses their self-mark macro first takes number 1 of the shared mark: Attack 1 is NW
    // (layout clock 3), Bind 1 is SW (layout clock 1). The press order is random per seed.
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void EveryoneOutForTheirFireStandsAtTheirManaHourglass(int seed)
    {
        var firstFire = Capture(FruP3UltimateRelativityState.FireAt(0) - 0.05f, seed);
        var secondFire = Capture(FruP3UltimateRelativityState.FireAt(1) - 0.05f, seed);
        var thirdFire = Capture(FruP3UltimateRelativityState.FireAt(2) - 0.05f, seed);
        Assert.Multiple(() =>
        {
            ExpectPairSplit(firstFire, MeleeDpsA, MeleeDpsB, 3, 5);
            ExpectToward(secondFire, PhysRangedDps, clock: 6);
            ExpectToward(secondFire, RegenHealer, clock: 2);
            ExpectPairSplit(thirdFire, MainTank, OffTank, 1, 7);
        });
    }

    [Test]
    public void ThePairsSplitByWhoMarkedFirstNotByRole()
    {
        var meleeANorthwest = Enumerable.Range(1, 12)
            .Select(seed => Clock(Capture(FruP3UltimateRelativityState.FireAt(0) - 0.05f, seed)[MeleeDpsA]) == 3)
            .ToList();
        Assert.That(meleeANorthwest, Does.Contain(true).And.Contain(false),
            "across seeds, D1 should sometimes mark first (NW) and sometimes second (NE)");
    }

    // M1 presses the attack macro first or last: the hourglass of the number they got is theirs, and
    // the other short DPS goes to the other one.
    [Test]
    public void ThePlayersOwnNumberTellsWhoTakesWhichHourglass([Values(Sign.Attack1, Sign.Attack2)] Sign pressed, [Range(1, 4)] int seed)
    {
        var fire = Capture(FruP3UltimateRelativityState.FireAt(0) - 0.05f, seed, MeleeDpsA, pressed: (pressed == Sign.Attack1 ? 12.1f : 18.9f, pressed));
        Assert.Multiple(() =>
        {
            ExpectToward(fire, MeleeDpsA, pressed == Sign.Attack1 ? 3 : 5);
            ExpectToward(fire, MeleeDpsB, pressed == Sign.Attack1 ? 5 : 3);
        });
    }

    // C holds a number of the short DPS by mistake: those two still go to one hourglass each.
    [Test]
    public void AWrongSignOnThePlayerDoesntSendTwoToOneHourglass([Values(Sign.Attack1, Sign.Attack2)] Sign wrong, [Range(1, 4)] int seed)
    {
        var fire = Capture(FruP3UltimateRelativityState.FireAt(0) - 0.05f, seed, CasterDps, pressed: (12.1f, wrong));
        ExpectPairSplit(fire, MeleeDpsA, MeleeDpsB, 3, 5);
    }

    // The card for each seat: its own macro while its debuff counts down, then the hourglass it goes to,
    // counted from the lone yellow tether. The panel's map puts each sign on that same hourglass.
    [Test]
    public void TheCardAndTheMapNameTheHourglassEachSeatTakes([Values] PartyRole seat, [Values] bool dpsIce)
    {
        string[] compass = ["North", "North-east", "East", "South-east", "South", "South-west", "West", "North-west"];
        var cards = new Dictionary<float, SelfMarkPrompt?>();
        SelfMarkMacro? macro = null;
        var positions = Capture(HourglassAt(Debuffs[seat]), 1, seat, dpsIce, probe: p =>
        {
            macro = ((ISelfMarkingStrat)p.Game.ActiveStrat!).SelfMarks;
            foreach (var at in new[] { 11.5f, 12.7f, 21f, 55f })
                if (p.Crossed(at)) cards[at] = SelfMarkCard.Current();
        });
        var sign = cards[21f]!.Mark!.Sign;
        var fromLoneYellow = (Clock(positions[seat]) + 4) % 8;
        Assert.Multiple(() =>
        {
            Assert.That(cards[11.5f], Is.Null, "before the debuffs");
            Assert.That(cards[12.7f]?.Press?.Marks.Select(m => m.Sign), Does.Contain(sign), "the macro told is the one pressed");
            Assert.That(cards[12.7f]?.Debuff?.StatusId, Is.EqualTo(HasBlizzard(seat, dpsIce) ? FruConstants.StatusId.DarkBlizzardWaiting : FruConstants.StatusId.DarkFireWaiting));
            Assert.That(cards[21f]!.Job!.What, Is.EqualTo($"{compass[fromLoneYellow]} hourglass"));
            Assert.That(((SelfMarkSpots)macro!.Picture).Clocks[sign], Is.EqualTo(fromLoneYellow));
            Assert.That(cards[55f], Is.Null, "once the hourglasses are done");
        });
    }

    private static bool HasBlizzard(PartyRole seat, bool dpsIce) => seat == (dpsIce ? CasterDps : ShieldHealer);

    // Out at its own hourglass: as its laser starts.
    private static float HourglassAt(RelativityDebuff debuff) => FruP3UltimateRelativityState.LaserHitAt((FruP3UltimateRelativityState.FireWave(debuff) + 1) % 3, 0) - 0.05f;

    private static void ExpectPairSplit(Dictionary<PartyRole, Vector3> positions, PartyRole a, PartyRole b, int clockA, int clockB)
    {
        var clocks = new[] { Clock(positions[a]), Clock(positions[b]) }.OrderBy(c => c).ToArray();
        Assert.That(clocks, Is.EqualTo(new[] { clockA, clockB }.OrderBy(c => c).ToArray()), $"{a}/{b} should take one hourglass each");
    }

    private static int Clock(Vector3 p) => ((int)MathF.Round(MathF.Atan2(p.X, -p.Z) / (MathF.PI / 4)) % 8 + 8) % 8;

    private static Dictionary<PartyRole, Vector3> Capture(float at, int seed = 1, PartyRole player = ShieldHealer, bool dpsIce = true,
        (float At, Sign Sign)? pressed = null, Action<ScenarioProbe>? probe = null)
    {
        var positions = new Dictionary<PartyRole, Vector3>();
        var options = new ScenarioRunOptions
        {
            PlayerRole = player,
            Takeovers = pressed is null ? [] : [new Takeover(12f, null)],
            WriteArtifactsOnFailure = pressed is null,
            Overrides = o =>
            {
                var overrides = (FruP3UltimateRelativityStateOverrides)o;
                overrides.Debuffs = Debuffs;
                overrides.DpsIce = dpsIce;
                overrides.North = 0;
            },
            Probe = p =>
            {
                probe?.Invoke(p);
                if (pressed is { } press && p.Crossed(press.At)) PlayerMacro.Press(p.Member(player)!, press.Sign);
                if (pressed is not null && p.Crossed(19.1f)) DebugBotControl.Enabled = true;
                if (!p.Crossed(at)) return;
                foreach (var role in PerRole.All)
                    if (p.Member(role) is { } member)
                        positions[role] = member.Position;
            },
        };
        var run = ScenarioRun.Execute(typeof(FruP3UltimateRelativityScenario), Mana, seed, options);
        if (pressed is null) Assert.That(run.Passed, Is.True, run.ToString);
        return positions;
    }

    private static void ExpectToward(Dictionary<PartyRole, Vector3> positions, PartyRole role, int clock)
    {
        var p = positions[role];
        var octant = MathF.Atan2(p.X, -p.Z) / (MathF.PI / 4);
        var off = ((octant - clock) % 8 + 12) % 8 - 4;
        Assert.That(MathF.Abs(off), Is.LessThan(0.3f), $"{role} toward clock {octant:F2}, expected {clock}");
    }
}
