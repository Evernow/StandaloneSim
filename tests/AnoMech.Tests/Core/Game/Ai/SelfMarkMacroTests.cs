using System.Text.RegularExpressions;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Umad;
using AnoMech.Scenarios.Umad.P3BlackHole;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

// A strat's self-marks as the party list shows them: bots press their macro in no set order, the
// player presses their own, and everyone goes by the signs that stand. Played on UMAD's JP Black Hole
// with the player on M1, First in Line with MT and SH; OT M2 C are Second, RH R Third.
public class SelfMarkMacroTests
{
    private const int Jp = 3;
    // The bots press between 9.4 and 17.4; whoever has no sign gets one at 24, the first tether comes at 26.
    private const float BeforeAnyBot = 8.6f, AfterEveryBot = 18.5f, BeforeLastCall = 23.8f, AfterLastCall = 24.2f;

    private static readonly Sign[] Attacks = [Sign.Attack1, Sign.Attack2, Sign.Attack3];
    private static readonly Sign[] Binds = [Sign.Bind1, Sign.Bind2, Sign.Bind3];
    private static readonly Sign[] Ignores = [Sign.Ignore1, Sign.Ignore2];

    private static IEnumerable<int> Seeds => Enumerable.Range(1, 6);

    // First to press: Attack 1 stays theirs, and the bots number themselves around it.
    [TestCaseSource(nameof(Seeds))]
    public void ThePlayersOwnSignStandsAndTheBotsTakeTheRest(int seed)
    {
        var (run, signs) = Play(seed, (BeforeAnyBot, me => PlayerMacro.Press(me, PlayerMacro.NextFree(Attacks)!.Value)));
        Assert.That(run.Passed, Is.True, run.ToString);
        Assert.That(signs[AfterLastCall][Sign.Attack1], Is.EqualTo(MeleeDpsA));
        AssertEveryLineIsNumbered(signs[AfterLastCall]);
    }

    // Never presses: no sign while there is still time to, the number the bots left once there isn't.
    [TestCaseSource(nameof(Seeds))]
    public void APlayerWhoNeverPressesIsGivenTheNumberLeftOverAtTheLastMoment(int seed)
    {
        var (run, signs) = Play(seed);
        Assert.That(run.Passed, Is.True, run.ToString);
        Assert.That(signs[BeforeLastCall].Values, Does.Not.Contain(MeleeDpsA));
        Assert.That(signs[AfterLastCall][Sign.Attack3], Is.EqualTo(MeleeDpsA));
        AssertEveryLineIsNumbered(signs[AfterLastCall]);
    }

    // The bind macro on First in Line: it stays, the bots play by it, and it costs lives.
    [Test]
    public void AWrongSignStaysAndKills()
    {
        var (run, signs) = Play(1, (BeforeAnyBot, me => PlayerMacro.Press(me, PlayerMacro.NextFree(Binds)!.Value)));
        Assert.That(signs[AfterLastCall][Sign.Bind1], Is.EqualTo(MeleeDpsA));
        Assert.That(signs[AfterLastCall], Does.Not.ContainKey(Sign.Attack3));
        Assert.That(run.Passed, Is.False);
    }

    // The player takes a bot's Attack 1 by name: the bot presses again, for the number that leaves.
    [TestCaseSource(nameof(Seeds))]
    public void ABotWhoseSignThePlayerTookTakesTheNextFreeOne(int seed)
    {
        PartyRole? robbed = null;
        var (run, signs) = Play(seed, (AfterEveryBot, me =>
        {
            robbed = Holder(Sign.Attack1);
            PlayerMacro.Press(me, Sign.Attack1);
        }));
        Assert.That(run.Passed, Is.True, run.ToString);
        Assert.That(robbed, Is.Not.Null.And.Not.EqualTo(MeleeDpsA));
        Assert.That(signs[AfterLastCall][Sign.Attack1], Is.EqualTo(MeleeDpsA));
        Assert.That(signs[AfterLastCall][Sign.Attack3], Is.EqualTo(robbed));
        AssertEveryLineIsNumbered(signs[AfterLastCall]);
    }

    // Signs left on the party from before: a bot's macro replaces its own, and a number on an enemy is taken.
    [Test]
    public void SignsAlreadyStandingCountAsTheyStand()
    {
        var (_, signs) = Play(1, (BeforeAnyBot, me =>
        {
            PlayerMacro.Press(Member(OffTank), Sign.Circle);
            PlayerMacro.Press(Plugin.Game.World.Children.OfType<SimEnemy>().First(e => e.EntityId != 0), Sign.Ignore1);
        }));
        Assert.That(signs[AfterLastCall], Does.Not.ContainKey(Sign.Circle));
        Assert.That(Binds.Select(b => signs[AfterLastCall].GetValueOrDefault(b)), Does.Contain(OffTank));
        Assert.That(signs[AfterLastCall], Does.Not.ContainKey(Sign.Ignore1).And.ContainKey(Sign.Ignore2));
    }

    // The panel's line for each number is what its holder does: every set they hold a tether in, which
    // one clockwise from Kefka, and for which hits.
    [Test]
    public void ThePanelTellsWhatEachNumberTakes([Range(1, 3)] int seed)
    {
        (float At, int Set, int Hit)[] shots = [(32.2f, 1, 1), (39.25f, 1, 2), (62.75f, 2, 1), (67.85f, 2, 2), (72.95f, 2, 3), (97.05f, 3, 1), (102.15f, 3, 2), (107.25f, 3, 3), (130.52f, 4, 1), (137.58f, 4, 2)];
        var played = new List<(Sign Sign, int Set, int Hit, int Clockwise)>();
        UmadP3BlackHoleScenario? scenario = null;
        var run = ScenarioRun.Execute(typeof(UmadP3BlackHoleScenario), Jp, seed, new ScenarioRunOptions
        {
            Probe = p =>
            {
                scenario ??= p.Game.Catalog.Scenarios.OfType<UmadP3BlackHoleScenario>().Single();
                foreach (var (at, set, hit) in shots.Where(s => p.Crossed(s.At)))
                {
                    var kefka = scenario.LastState!.KefkaPosition[set - 1];
                    var held = p.World.Children.OfType<SimTether>().Where(t => t is { IsActive: true, TetherId: UmadConstants.TetherId.GrabbyTether, A: not null, B: not null })
                        .OrderBy(t => kefka.ClockwiseSteps(Direction.Snap(t.A!.Position))).ToList();
                    for (var i = 0; i < held.Count; i++)
                        if (p.World.Party.SignOn(held[i].B!) is { } sign) played.Add((sign, set, hit, i + 1));
                }
            },
        });
        Assert.That(run.Passed, Is.True, run.ToString);

        var macro = ((ISelfMarkingStrat)scenario!.AiStrats[Jp]).SelfMarks!;
        var marks = macro.Families.SelectMany(f => f.Marks).ToList();
        Assert.That(marks.Select(m => m.Sign), Is.EquivalentTo(played.Select(p => p.Sign).Distinct()));
        Assert.Multiple(() =>
        {
            foreach (var mark in marks)
            {
                var mine = played.Where(p => p.Sign == mark.Sign).ToList();
                var told = mark.Takes.Select(line => Regex.Match(line, @"^Set (\d): (?:(\d)(?:st|nd|rd) clockwise from Kefka(?:, hits? (\d)(?:-(\d))?)?)?")).ToList();
                Assert.That(told.Select(m => int.Parse(m.Groups[1].Value)).Distinct(), Is.EquivalentTo(mine.Select(p => p.Set).Distinct()), $"{mark.Sign}'s sets");
                foreach (var line in told.Where(m => m.Groups[3].Success))
                {
                    var set = mine.Where(p => p.Set == int.Parse(line.Groups[1].Value)).ToList();
                    var first = int.Parse(line.Groups[3].Value);
                    var last = line.Groups[4].Success ? int.Parse(line.Groups[4].Value) : first;
                    Assert.That(set.Select(p => p.Hit), Is.EqualTo(Enumerable.Range(first, last - first + 1)), $"{mark.Sign}: {line.Value}");
                    Assert.That(set.Select(p => p.Clockwise).Distinct(), Is.EqualTo(new[] { int.Parse(line.Groups[2].Value) }), $"{mark.Sign}: {line.Value}");
                }
            }
        });
    }

    private static void AssertEveryLineIsNumbered(IReadOnlyDictionary<Sign, PartyRole> signs)
    {
        Assert.That(Attacks.Select(s => signs[s]), Is.EquivalentTo(new[] { MainTank, ShieldHealer, MeleeDpsA }));
        Assert.That(Binds.Select(s => signs[s]), Is.EquivalentTo(new[] { OffTank, MeleeDpsB, CasterDps }));
        Assert.That(Ignores.Select(s => signs[s]), Is.EquivalentTo(new[] { RegenHealer, PhysRangedDps }));
    }

    private static SimCharacter Member(PartyRole role) => Plugin.Game.World.Party.Get(role)!;

    private static PartyRole? Holder(Sign sign)
        => PerRole.All.Where(r => Natives.Markings.SignTarget(sign) == Member(r).EntityId).Select(r => (PartyRole?)r).FirstOrDefault();

    // The player is a person from the debuffs to the last call, walking with M2, then plays on as a
    // bot reading the same signs, through the second set.
    private static (ScenarioRun Run, Dictionary<float, Dictionary<Sign, PartyRole>> Signs) Play(int seed, params (float At, Action<SimCharacter> Press)[] presses)
    {
        var signs = new Dictionary<float, Dictionary<Sign, PartyRole>>();
        var run = ScenarioRun.Execute(typeof(UmadP3BlackHoleScenario), Jp, seed, new ScenarioRunOptions
        {
            PlayerRole = MeleeDpsA,
            StopAt = 76f,
            WriteArtifactsOnFailure = false,
            Overrides = o => UmadP3BlackHoleScenarioTests.Pin((UmadP3BlackHoleStateOverrides)o),
            Takeovers = [new Takeover(8.4f, null)],
            Probe = p =>
            {
                var me = p.Member(MeleeDpsA)!;
                if (p.Time is > 8.4f and < AfterLastCall) me.SetPosition(p.Member(MeleeDpsB)!.Position);
                foreach (var (at, press) in presses)
                    if (p.Crossed(at)) press(me);
                foreach (var at in new[] { BeforeLastCall, AfterLastCall })
                    if (p.Crossed(at))
                        signs[at] = Enum.GetValues<Sign>().Where(s => Holder(s) is not null).ToDictionary(s => s, s => Holder(s)!.Value);
                if (p.Crossed(AfterLastCall)) DebugBotControl.Enabled = true;
            },
        });
        return (run, signs);
    }
}
