using System.Text.RegularExpressions;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Umad;
using AnoMech.Scenarios.Umad.P3BlackHole;
using AnoMech.Windows;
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

    // Every tether shot is a sign in the panel's table where the table counts it, and the card tells its
    // holder about it: the set, which one from where, that hit, and who takes the tether over after.
    [Test]
    public void ThePanelAndTheCardTellEveryTetherShot([Range(1, 3)] int seed)
    {
        (float At, int Set, int Hit)[] shots = [(32.2f, 1, 1), (39.25f, 1, 2), (62.75f, 2, 1), (67.85f, 2, 2), (72.95f, 2, 3), (97.05f, 3, 1), (102.15f, 3, 2), (107.25f, 3, 3), (130.52f, 4, 1), (137.58f, 4, 2)];
        var played = new List<(int Set, int Hit, int Clockwise, Sign Sign, SelfMarkJob? Job)>();
        Direction? firstHole = null;
        SelfMarkMacro? macro = null;
        var run = ScenarioRun.Execute(typeof(UmadP3BlackHoleScenario), Jp, seed, new ScenarioRunOptions
        {
            Probe = p =>
            {
                macro ??= ((ISelfMarkingStrat)p.Game.ActiveStrat!).SelfMarks!;
                var state = ((UmadP3BlackHoleScenario)p.Game.ActiveScenario!).LastState!;
                foreach (var (at, set, hit) in shots.Where(s => p.Crossed(s.At)))
                {
                    var tethers = p.World.Children.OfType<SimTether>().Where(t => t is { IsActive: true, TetherId: UmadConstants.TetherId.GrabbyTether, A: not null, B: not null }).ToList();
                    firstHole ??= Direction.Snap(tethers.Single().A!.Position);
                    var from = set == 1 ? firstHole : state.KefkaPosition[set - 1];
                    var held = tethers.OrderBy(t => from.ClockwiseSteps(Direction.Snap(t.A!.Position))).ToList();
                    for (var i = 0; i < held.Count; i++)
                    {
                        var holder = (SimCharacter)held[i].B!;
                        var sign = p.World.Party.SignOn(holder)!.Value;
                        var clockwise = set == 1 ? from.ClockwiseSteps(Direction.Snap(held[i].A!.Position)) : i + 1;
                        played.Add((set, hit, clockwise, sign, macro.PromptFor(holder, ((ISimPartyMember)holder).Role, sign, at)?.Job));
                    }
                }
            },
        });
        Assert.That(run.Passed, Is.True, run.ToString);

        var table = (SelfMarkHits)macro!.Picture;
        var shown = table.Sets.SelectMany((set, s) => set.Tethers.SelectMany((tether, t) => tether.Select((sign, h) => (Set: s + 2, Hit: h + 1, Clockwise: t + 1, Sign: sign)))).ToList();
        // The last set's own last tether comes alone: the table's third row, its second hit.
        var counted = played.Where(p => p.Set > 1).Select(p => p is { Set: 4, Hit: 2 } ? (p.Set, Hit: 1, Clockwise: 3, p.Sign) : (p.Set, p.Hit, p.Clockwise, p.Sign));
        Assert.Multiple(() =>
        {
            Assert.That(shown, Is.EquivalentTo(counted), "the table");
            Assert.That(table.Sets[^1].LastNote, Is.EqualTo("last"));
            Assert.That(played.Where(p => p.Set == 1).Select(p => (p.Hit, p.Clockwise, p.Sign)),
                Is.EquivalentTo(new[] { (1, 0, Sign.Attack1), (2, 6, Sign.Attack1), (2, 4, Sign.Attack2) }), "first, then the next counter-clockwise; opposite the first");
            foreach (var shot in played)
            {
                var told = $"set {shot.Set} hit {shot.Hit}, {shot.Sign}: {shot.Job}";
                Assert.That(shot.Job, Is.Not.Null, told);
                Assert.That(shot.Job!.What, Does.StartWith($"Set {shot.Set}: "), told);
                if (shot is { Set: 1 }) Assert.That(shot.Job.What, Does.EndWith(shot.Clockwise switch { 0 => "the first tether", 6 => "the next one counter-clockwise", _ => "opposite the first tether" }), told);
                else if (shot is { Set: 4, Hit: 2 }) Assert.That(shot.Job.What, Does.EndWith("the last tether"), told);
                else Assert.That(shot.Job.What, Does.EndWith($"{shot.Clockwise}{(shot.Clockwise switch { 1 => "st", 2 => "nd", _ => "rd" })} clockwise from Kefka"), told);
                if (shot.Set is not (2 or 3)) continue;
                var hits = shot.Job.How == "all 3 hits" ? [1, 2, 3] : Regex.Matches(shot.Job.How!, @"\d").Select(m => int.Parse(m.Value)).ToArray();
                Assert.That(hits, Is.EqualTo(played.Where(p => p.Set == shot.Set && p.Clockwise == shot.Clockwise && p.Sign == shot.Sign).Select(p => p.Hit)), told);
                var after = played.FirstOrDefault(p => p.Set == shot.Set && p.Clockwise == shot.Clockwise && p.Hit == hits[^1] + 1);
                Assert.That(shot.Job.GivesTo, Is.EqualTo(after == default ? (Sign?)null : after.Sign), told);
            }
        });
    }

    // From the player's own card: nothing before the debuff, their macro until they press it, their
    // sign's jobs in turn, and nothing once the last is done.
    [Test]
    public void TheCardFollowsThePlayerThroughTheirJobs()
    {
        var card = new Dictionary<float, SelfMarkPrompt?>();
        Play(1, [(BeforeAnyBot + 0.4f, me => PlayerMacro.Press(me, Sign.Attack1))], probe: p =>
        {
            foreach (var at in new[] { 8.2f, 8.9f, 9.2f, 33f, 45f, 64f })
                if (p.Crossed(at)) card[at] = SelfMarkCard.Current();
        });
        Assert.Multiple(() =>
        {
            Assert.That(card[8.2f], Is.Null, "before the debuff");
            Assert.That(card[8.9f]?.Press?.Word, Is.EqualTo("attack"));
            Assert.That(card[9.2f]?.Mark?.Sign, Is.EqualTo(Sign.Attack1));
            Assert.That(card[9.2f]?.Job?.What, Is.EqualTo("Set 1: the first tether"));
            Assert.That(card[33f]?.Job?.What, Is.EqualTo("Set 1: the next one counter-clockwise"));
            Assert.That(card[45f]?.Job?.What, Is.EqualTo("Set 2: 1st clockwise from Kefka"));
            Assert.That(card[64f], Is.Null, "after Attack 1's last hit");
        });
    }

    // Turned off, or on a strat that marks nobody, there is no card.
    [Test]
    public void TheCardStaysAwayWhenTurnedOffAndOnAStratWithoutSelfMarks([Values] bool selfMarkingStrat)
    {
        var shown = new List<SelfMarkPrompt?>();
        ScenarioRun.Execute(typeof(UmadP3BlackHoleScenario), selfMarkingStrat ? Jp : 0, 1, new ScenarioRunOptions
        {
            StopAt = 30f,
            WriteArtifactsOnFailure = false,
            Probe = p =>
            {
                Plugin.Config.ShowSelfMarkCard = !selfMarkingStrat;
                if (p.Time > 8.5f) shown.Add(SelfMarkCard.Current());
            },
        });
        Assert.That(shown, Is.Not.Empty.And.All.Null);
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
    private static (ScenarioRun Run, Dictionary<float, Dictionary<Sign, PartyRole>> Signs) Play(int seed, params (float At, Action<SimCharacter> Press)[] presses) => Play(seed, presses, null);

    private static (ScenarioRun Run, Dictionary<float, Dictionary<Sign, PartyRole>> Signs) Play(int seed, (float At, Action<SimCharacter> Press)[] presses, Action<ScenarioProbe>? probe)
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
                probe?.Invoke(p);
            },
        });
        return (run, signs);
    }
}
