using System.Collections.Concurrent;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Fru.P2LightRampant;
using AnoMech.Scenarios.Fru.P3UltimateRelativity;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;

namespace AnoMech.Tests;

// Real HP in a session: everyone's mitigation counts for everyone, whoever pressed it, and every screen shows the same HP.
public class MitPlanSessionTests
{
    private const double Fps = 30;
    private static readonly ConnectionProfile Link = TestRelay.Perfect with { UploadLatency = 0.04, DownloadLatency = 0.04, HostFps = Fps, PeerFps = Fps };

    [SetUp]
    public void WalkOnly() => DebugBotControl.WalksOnly = true;

    [TearDown]
    public void AsUsual() => DebugBotControl.WalksOnly = false;

    private static IEnumerable<TestCaseData> Types() => MitPlanTests.Scenarios().Select(s => new TestCaseData(s.GetType()).SetArgDisplayNames(s.GetType().Name));

    private static MultiplayerRun Play(Type type, IReadOnlyList<(PartyRole Seat, JobId Job)> people, MitPlanMode mode, Action<TestClient>? frame, bool immortal = true, float? stopAt = null, int seed = 1, double after = 0, bool fresh = false,
        IEnumerable<(double At, int Client, Action<TestClient> Input)>? inputs = null)
    {
        var run = MultiplayerRun.Play(type, 0, seed, new PlayerSeat(people[0].Seat), people.Skip(1).Select(p => new PlayerSeat(p.Seat)).ToList(), Link, Link, immortal: immortal, stopAt: stopAt, after: after, inputs: inputs,
            configure: c =>
            {
                c.Config.MitPlanMode = c.IsHost ? mode : MitPlanMode.Off;
                var scenario = MitPlanTests.Scenarios().First(s => s.GetType() == type);
                if (fresh) c.Do(() => { foreach (var (_, job) in people) RotationPicks.Set(scenario, job, new RotationPick { Card = RotationCard.Fresh }); });
                PlanPlayer.PlayAs(c, people.First(p => p.Seat == c.Seat).Job);
            }, beforeFrame: frame);
        Assert.That(run.Failure, Is.Null);
        return run;
    }

    // What everyone died of, god mode or not, in the host's words.
    private static List<string> Missed(MultiplayerRun run)
        => run.Host.Log.Lines.Where(l => l.Contains("] Kill: ") && l.Contains(" not up for ")).Select(l => l[(l.IndexOf(" -- ", StringComparison.Ordinal) + 4)..].Trim()).Distinct().ToList();

    private static IEnumerable<TestCaseData> PartiesOfPeople()
        => from scenario in MitPlanTests.Scenarios()
           from party in MitPlanTests.Parties(scenario.Phase.Zone.SeatOrder).Select((p, i) => (Jobs: p, Index: i)).Where(p => p.Index < 6)
           select new TestCaseData(scenario.GetType(), party.Jobs).SetArgDisplayNames(scenario.GetType().Name, string.Join(" ", party.Jobs.Select(j => j.Job)));

    // Everyone a person, each pressing what the window has for them and nothing else.
    [TestCaseSource(nameof(PartiesOfPeople))]
    public void PressingWhatThePlanSaysIsEnough(Type type, IReadOnlyList<(PartyRole Seat, JobId Job)> party)
    {
        var people = party.ToDictionary(p => p.Seat, _ => new PlanPlayer());
        var run = Play(type, party, MitPlanMode.Strict, c => people[c.Seat].Frame(c));
        foreach (var (who, player) in people)
            TestContext.Out.WriteLine($"{who} pressed {string.Join(", ", player.Pressed.Select(p => $"{Natives.Data.ActionName(p.Action)} {p.At:F1}"))} of {string.Join(", ", player.Asked.Select(p => $"{p.Line.Button.Name} {p.At:F1} for {p.HitAt:F1}"))}");
        Assert.That(Missed(run), Is.Empty);
    }

    // Shiva swings at her tank between the mechanics, on every screen; without real HP there is nothing to heal for it.
    [TestCase(MitPlanMode.Flexible, 2)]
    [TestCase(MitPlanMode.Off, 0)]
    public void TheBossSwingsAtItsTankOnlyWhereHitsHurt(MitPlanMode mode, int swings)
    {
        var run = Play(typeof(FruP2LightRampantScenario), [(PartyRole.MainTank, JobId.Warrior), (PartyRole.ShieldHealer, JobId.Scholar)], mode, null);
        foreach (var client in run.Peers.Prepend(run.Host))
            Assert.That(client.Fake.Timeline.Rows.Count(r => r["kind"] == "ability" && r["id"] == $"{FruConstants.ActionId.UsurperAutoAttack}"), Is.EqualTo(swings), client.Name);
    }

    // The strip on each screen: what its own player presses is ticked, what they let go by is crossed.
    [TestCaseSource(nameof(Types))]
    public void TheStripTicksWhatWasPressedAndCrossesTheRest(Type type)
    {
        var seats = MitPlanTests.Scenarios().First(s => s.GetType() == type).Phase.Zone.SeatOrder;
        foreach (var pressing in new[] { true, false })
        {
            // A person of every kind, the host the one with most to press.
            var people = seats.Where((_, i) => i % 2 == 0).Select(s => (Seat: s, Job: (JobId)PartyPresets.Standard[(int)s].ClassJob)).OrderByDescending(p => p.Seat is PartyRole.RegenHealer or PartyRole.ShieldHealer).ToList();
            var players = people.ToDictionary(p => p.Seat, _ => new PlanPlayer(p => pressing && !p.StillUp && p.Fits && !p.Line.Extra));
            var strips = people.ToDictionary(p => p.Seat, _ => new OwnPlan());
            var ended = people.ToDictionary(p => p.Seat, _ => new Dictionary<OwnPlan.Item, OwnPress>());
            var tickedAt = new Dictionary<OwnPlan.Item, float>();
            Play(type, people, MitPlanMode.Flexible, c =>
            {
                strips[c.Seat].Update(c.Game);
                players[c.Seat].Frame(c);
                foreach (var item in strips[c.Seat].Update(c.Game))
                {
                    if (item.State == OwnPress.Pressed && ended[c.Seat].GetValueOrDefault(item) != OwnPress.Pressed) tickedAt[item] = c.Game.World.Events.Elapsed;
                    ended[c.Seat][item] = item.State;
                }
            });
            foreach (var (seat, items) in ended)
            {
                var over = items.Where(i => i.Value is OwnPress.Pressed or OwnPress.Missed).ToList();
                var pressed = over.Where(o => players[seat].Pressed.Any(p => p.Action == o.Key.Action && p.At > o.Key.At - 1f && p.At < o.Key.HitAt)).ToList();
                foreach (var (item, how) in over.Where(i => i.Value == OwnPress.Missed))
                    Assert.That(pressing && players[seat].Pressed.Count(p => p.Action == item.Action && p.At < item.HitAt) >= over.Count(o => o.Key.Action == item.Action && o.Key.HitAt <= item.HitAt), Is.False, $"{seat}: {item.Press.Line.Button.Name} for {item.Press.Row.Hit} crossed, but pressed");
                foreach (var (item, at) in tickedAt.Where(t => items.ContainsKey(t.Key)))
                    if (players[seat].Pressed.FirstOrDefault(p => p.Action == item.Action && MathF.Abs(p.At - at) < 5f) is { Action: > 0 } its && Natives.Data.Action(item.Action) is { CastSeconds: 0f })
                        Assert.That(at - its.At, Is.LessThan(0.5f), $"{seat}: {item.Press.Line.Button.Name} for {item.HitAt:F1}, due {item.At:F1}, ticked at {at:F1}; pressed at {string.Join(", ", players[seat].Pressed.Where(p => p.Action == item.Action).Select(p => $"{p.At:F1}"))}");
                if (pressing) Assert.That(over.Count(o => o.Value == OwnPress.Pressed), Is.GreaterThanOrEqualTo(Math.Min(over.Count, pressed.Count) * 0.9), $"{seat} ticked");
                else foreach (var (item, _) in over.Where(i => i.Value == OwnPress.Pressed && i.Key.Press.Line.Button.Reach == MitReach.Self))
                    Assert.Fail($"{seat}: {item.Press.Line.Button.Name} ticked, but never pressed");
            }
            // What someone else has up on the hit counts for them too.
            if (!pressing && ended.Sum(e => e.Value.Count(i => i.Value is OwnPress.Pressed or OwnPress.Missed)) > 2) Assert.That(ended.SelectMany(e => e.Value.Values), Does.Contain(OwnPress.Missed));
        }
    }

    private static string NameOf(MitPress press) => press.Line.Button.NameFor((byte)press.Job, Natives.PlayerActionState.Level);

    // One person among bots who leaves theirs out ends it for everybody.
    [TestCaseSource(nameof(SeatsToLeaveOut))]
    public void LeavingOutARequiredButtonKillsEveryone(Type type, PartyRole seat, bool asHost)
    {
        var seats = MitPlanTests.Scenarios().First(s => s.GetType() == type).Phase.Zone.SeatOrder;
        var job = (JobId)PartyPresets.Standard[(int)seat].ClassJob;
        var other = seats.Last(s => s != seat);
        List<(PartyRole, JobId)> people = [(seat, job), (other, (JobId)PartyPresets.Standard[(int)other].ClassJob)];
        if (!asHost) people.Reverse();
        IReadOnlyList<MitPress>? asked = null;
        void Look(TestClient client, PlanPlayer player)
        {
            player.Frame(client);
            if (client.Seat == seat && client.Game.ActiveScenario is not null) asked ??= player.Asked is { Count: > 0 } its ? its : null;
        }
        var all = people.ToDictionary(p => p.Item1, _ => new PlanPlayer());
        var kept = Play(type, people, MitPlanMode.Strict, c => Look(c, all[c.Seat]), immortal: false);
        foreach (var (who, player) in all) TestContext.Out.WriteLine($"{who} pressed {string.Join(", ", player.Pressed.Select(p => $"{Natives.Data.ActionName(p.Action)} {p.At:F1}"))} of {string.Join(", ", player.Asked.Select(p => $"{p.Line.Button.Name} {p.At:F1}"))}");
        Assert.That(Missed(kept), Is.Empty, "with everything pressed");
        if (asked is null) Assert.Ignore("Nothing is required of them here.");
        var first = asked![0];
        var left = people.ToDictionary(p => p.Item1, p => p.Item1 == seat ? new PlanPlayer(_ => false) : new PlanPlayer());
        var run = Play(type, people, MitPlanMode.Strict, c => left[c.Seat].Frame(c), immortal: false);
        Assert.That(Missed(run), Is.Not.Empty);
        Assert.That(Missed(run)[0], Does.Contain(NameOf(first)));
        Assert.That(run.Deaths.Select(d => d.Role).Distinct().Count(), Is.EqualTo(seats.Count), "everyone dies");
    }

    private static readonly MitButton[] Heals = [MitButton.Liturgy, MitButton.Asylum, MitButton.Assize, MitButton.WhisperingDawn, MitButton.Seraphism, MitButton.FeyBlessing, MitButton.Indomitability,
        MitButton.Macrocosmos, MitButton.CelestialOpposition, MitButton.Philosophia, MitButton.Physis, MitButton.Ixochole, MitButton.Krasis, MitButton.Mantra, MitButton.Minne];

    // Where most groups have a heal up that one of these healers could press.
    private static IEnumerable<TestCaseData> UsualHeals()
        => from scenario in MitPlanTests.Scenarios()
           let region = MitPlans.RegionOf(scenario.AiStrats[0])
           let plan = scenario.Phase.Zone.MitPlans.First(p => p.Region == region)
           from pair in new[] { (JobId.WhiteMage, JobId.Scholar), (JobId.Astrologian, JobId.Sage) }
           where plan.Of(scenario.Name).SelectMany(r => r.Lines).Any(l => !l.Extra && Heals.Contains(l.Button) && l.Clears.In(plan.Region) >= 0.7f && (l.Button.Presses.ContainsKey(pair.Item1) || l.Button.Presses.ContainsKey(pair.Item2)))
           select new TestCaseData(scenario.GetType(), pair.Item1, pair.Item2).SetArgDisplayNames(scenario.GetType().Name, pair.Item1.ToString(), pair.Item2.ToString());

    // Healers who keep every heal of the sheet to themselves and press all the rest have done what Strict asks.
    [TestCaseSource(nameof(UsualHeals))]
    public void NoHealIsEverRequired(Type type, JobId regen, JobId shield)
    {
        List<(PartyRole, JobId)> people = [(PartyRole.RegenHealer, regen), (PartyRole.ShieldHealer, shield)];
        var players = people.ToDictionary(p => p.Item1, _ => new PlanPlayer(p => p is { Required: true, Fits: true } && !Heals.Contains(p.Line.Button)));
        var run = Play(type, people, MitPlanMode.Strict, c => players[c.Seat].Frame(c));
        Assert.That(Missed(run), Is.Empty);
    }

    // A tank who uses an invulnerability needs none of the sheet's cooldowns for that hit.
    [Test]
    public void AnInvulnerabilityDoesForATanksOwnCooldowns([Values] bool used)
    {
        const string hit = "Hallowed Wings";
        const float before = 1.8f;
        List<(PartyRole, JobId)> people = [(PartyRole.MainTank, JobId.Warrior), (PartyRole.RegenHealer, JobId.WhiteMage)];
        var players = people.ToDictionary(p => p.Item1, p => new PlanPlayer(x => x is { Required: true, Fits: true } && !(p.Item1 == PartyRole.MainTank && x.Line.Button == MitButton.BigMitigation && x.Row.Hit == hit)));
        var pressed = !used;
        var run = Play(typeof(FruP4CrystallizeTimeScenario), people, MitPlanMode.Strict, c =>
        {
            players[c.Seat].Frame(c);
            if (pressed || c.Seat != PartyRole.MainTank || c.Game is not { ActiveScenario: { } scenario, Player: { } tank }) return;
            var at = PlanPlayer.Schedule(c, scenario).First(p => p.Row.Hit == hit).HitAt;
            if (c.Game.World.Events.Elapsed < at - before) return;
            pressed = true;
            c.Fake.PlayerInput.Execute(MitButton.Invulnerability.ActionOf((byte)JobId.Warrior), (ulong)tank.GameObjectId, null);
        });
        Assert.That(Missed(run).Any(m => m.Contains(hit)), Is.EqualTo(!used), string.Join("; ", Missed(run)));
    }

    // "What happened" names who left it out and which button, for the host's window and the guest's.
    [Test]
    public void WhatHappenedSaysWhoseButtonWasMissing([Values(PartyRole.MainTank, PartyRole.RegenHealer, PartyRole.MeleeDpsB, PartyRole.PhysRangedDps)] PartyRole seat, [Values] bool asHost, [Values] bool early)
    {
        var type = typeof(FruP3UltimateRelativityScenario);
        var job = (JobId)PartyPresets.Standard[(int)seat].ClassJob;
        var other = seat == PartyRole.MeleeDpsB ? PartyRole.MeleeDpsA : PartyRole.MeleeDpsB;
        List<(PartyRole, JobId)> people = [(seat, job), (other, (JobId)PartyPresets.Standard[(int)other].ClassJob)];
        if (!asHost) people.Reverse();
        MitPress? off = null;
        // Everything but one, or that one so early that it is over by then.
        var others = new PlanPlayer(p => p is { Required: true, Fits: true, StillUp: false } && (p.Line, p.HitAt) != (off?.Line, off?.HitAt));
        PlanPlayer? tooEarly = null;
        var players = people.ToDictionary(p => p.Item1, p => p.Item1 == seat ? others : new PlanPlayer());
        var run = Play(type, people, MitPlanMode.Strict, c =>
        {
            if (c.Seat == seat && c.Game is { ActiveScenario: { } scenario, Player: not null } && c.Game.World.Events.Elapsed > 0f)
            {
                off ??= PlanPlayer.Schedule(c, scenario).Where(p => p.Seat == seat && p is { Required: true, Fits: true, StillUp: false } && p.HitAt > p.Line.Button.Seconds + 4f).OrderBy(p => p.HitAt).FirstOrDefault();
                if (off is not null && early) (tooEarly ??= new PlanPlayer(p => (p.Line, p.HitAt) == (off.Line, off.HitAt), late: off.HitAt - off.At - off.Line.Button.Seconds - 2.5f)).Frame(c);
            }
            players[c.Seat].Frame(c);
        }, immortal: false, after: 6);
        if (off is null) Assert.Ignore("Nothing is required of them here.");
        if (early && (tooEarly!.Pressed.Count == 0 || tooEarly.Pressed[^1].At > off!.HitAt - off.Line.Button.Seconds - 0.5f)) Assert.Ignore("Out of reach that early.");
        foreach (var client in run.Peers.Prepend(run.Host))
        {
            Assert.That(client.Pulls.Latest, Is.Not.Null, client.Name);
            var mistakes = client.Pulls.Latest!.View.Review.Mistakes;
            var words = string.Join(" / ", mistakes.Select(m => $"{string.Join(",", m.By)}: {Voice.Render($"{m.What} {m.How}", client.Seat, client.Pulls.Latest.View.Review.Seats)} {string.Join(" ", m.Fixes.Select(f => f.Instead))}"));
            TestContext.Out.WriteLine($"{client.Name}: {words}");
            Assert.That(mistakes.Any(m => m.By.Contains(seat) && m.What.Contains(Natives.Data.ActionName(MitButton.AtLevel(off!.Line.Button.ActionOf((byte)off.Job), 100)))), words);
            if (early) Assert.That(mistakes[0].What, Does.Contain("run out"), words);
        }
    }

    // A party of eight, and one of four where there is one.
    private static IEnumerable<TestCaseData> SeatsToLeaveOut()
        => from scenario in MitPlanTests.Scenarios().Where(s => s is FruP3UltimateRelativityScenario || s.Phase.Zone.SeatOrder.Count < 8)
           from seat in scenario.Phase.Zone.SeatOrder
           from asHost in new[] { true, false }
           select new TestCaseData(scenario.GetType(), seat, asHost).SetArgDisplayNames(scenario.GetType().Name, seat.ToString(), asHost ? "host" : "guest");

    // A button that has run out again, or comes after the hit, is as good as none.
    [Test]
    public void TooEarlyAndTooLateAreCaught([Values(-1, 1)] int when, [Values] bool asHost)
    {
        const PartyRole seat = PartyRole.ShieldHealer;
        List<(PartyRole, JobId)> people = [(seat, JobId.Scholar), (PartyRole.MeleeDpsB, JobId.Monk)];
        if (!asHost) people.Reverse();
        MitPress? off = null;
        var players = people.ToDictionary(p => p.Item1, p => p.Item1 == seat ? new PlanPlayer(_ => false) : new PlanPlayer());
        var done = false;
        var run = Play(typeof(FruP3UltimateRelativityScenario), people, MitPlanMode.Strict, c =>
        {
            players[c.Seat].Frame(c);
            if (c.Seat != seat || done || c.Game is not { ActiveScenario: { } scenario, Player: { Dead: false } player }) return;
            off ??= PlanPlayer.Schedule(c, scenario).Where(p => p.Seat == seat && p is { Required: true, Fits: true, StillUp: false } && p.HitAt > p.Line.Button.Seconds + 4f).OrderBy(p => p.HitAt).First();
            if (c.Game.World.Events.Elapsed < (when < 0 ? off.HitAt - off.Line.Button.SecondsAt(Natives.PlayerActionState.Level) - 3f : off.HitAt + 0.3f)) return;
            c.Fake.PlayerInput.Execute(off.Line.Button.ActionOf((byte)off.Job), (ulong)player.GameObjectId);
            done = true;
        }, immortal: true);
        Assert.That(done);
        Assert.That(Missed(run).Any(m => m.Contains(NameOf(off!)) && m.Contains(off.Row.Hit)), $"{off!.Line.Button.Name} for {off.Row.Hit}, missed: {string.Join("; ", Missed(run))}");
    }

    // Each player's HP, max HP and shield, as each screen shows them, whenever they have stood still a moment.
    [TestCaseSource(nameof(Types))]
    public void EveryScreenShowsTheSameHp(Type type)
    {
        const double settled = 0.6;
        var party = MitPlanTests.Scenarios().First(s => s.GetType() == type).Phase.Zone.SeatOrder.Select(s => (Seat: s, Job: (JobId)PartyPresets.Standard[(int)s].ClassJob)).ToList();
        List<(PartyRole, JobId)> people = [party[0], party[^1], party.First(p => p.Seat is PartyRole.RegenHealer or PartyRole.ShieldHealer)];
        var shown = new Dictionary<PartyRole, Dictionary<PartyRole, (uint Hp, uint Max)>>();
        var since = new Dictionary<PartyRole, double>();
        var problems = new SortedSet<string>();
        var compared = 0;
        var lowest = 1.0;
        var players = people.ToDictionary(p => p.Item1, _ => new PlanPlayer(p => !p.StillUp));
        Play(type, people, MitPlanMode.Flexible, c =>
        {
            players[c.Seat].Frame(c);
            if (c.Game.ActiveScenario is null || c.Game.World.Party.Player is null) { shown.Remove(c.Seat); return; }
            var now = c.Game.World.Events.Elapsed;
            var mine = shown.TryGetValue(c.Seat, out var its) ? its : shown[c.Seat] = [];
            foreach (var (role, member) in c.Game.World.Party.FilledSlots())
            {
                if (c.Fake.BattleCharas.Find(member.EntityId) is not { } body) continue;
                var bar = (body.Health, body.MaxHealth);
                if (!mine.TryGetValue(role, out var was) || was != bar) since[role] = now;
                mine[role] = bar;
                if (body.MaxHealth > 0) lowest = Math.Min(lowest, (double)body.Health / body.MaxHealth);
            }
            if (!c.IsHost || shown.Count < 3) return;
            foreach (var (role, bar) in mine)
            {
                if (now < 3f || now - since.GetValueOrDefault(role) < settled) continue;
                compared++;
                foreach (var (screen, bars) in shown)
                    if (bars.TryGetValue(role, out var other) && other != bar) problems.Add($"{role} has {bar} for the host and {other} on {screen}'s screen at {now:F1}");
            }
        });
        Assert.That(compared, Is.GreaterThan(500));
        Assert.That(lowest, Is.LessThan(0.9), "somebody gets hurt");
        Assert.That(problems, Is.Empty);
    }

    // ── Each button, pressed by a guest or the host, on every screen ─────────

    private const float HitAt = 11.93f;
    private const ushort Guardian = 3829;

    private static IEnumerable<TestCaseData> Buttons()
        => typeof(MitButton).GetFields().Where(f => f.FieldType == typeof(MitButton)).Select(f => (MitButton)f.GetValue(null)!)
            // These do nothing for HP on their own.
            .Where(b => b != MitButton.Mantra && b != MitButton.Minne && b != MitButton.Philosophia && b != MitButton.Neutral && b != MitButton.Krasis)
            // Those of the other tanks count only for what would kill (AnInvulnerabilityOutlivesWhatWouldKill).
            .SelectMany(b => b.Presses.Keys.Where(job => b != MitButton.Invulnerability || job == JobId.Paladin).SelectMany(job => new[] { false, true }.Select(host => new TestCaseData(b, job, host).SetArgDisplayNames(b.Name, $"{job}", host ? "host" : "guest"))));

    private static readonly ConcurrentDictionary<(JobId, bool), Dictionary<(PartyRole Screen, PartyRole Who), (uint Low, uint End)>> Without = [];

    // Pressed for a raidwide, everyone it is for is left with more HP than without it, on every screen.
    [TestCaseSource(nameof(Buttons))]
    public void AButtonHelpsWhoeverItIsForOnEveryScreen(MitButton button, JobId job, bool byHost)
    {
        var without = Without.GetOrAdd((job, byHost), _ => HpAround(null, job, byHost));
        var with = HpAround(button, job, byHost);
        var seat = SeatOf(job);
        var problems = new List<string>();
        var softens = button.IsShield && button != MitButton.Liturgy || button.Shows.Any(s => Reductions.OnParty(s) || Reductions.OnEnemy(s));
        // Whoever stands behind the paladin.
        var behind = with.Where(w => w.Value.Low > without[w.Key].Low).Select(w => w.Key.Who).ToHashSet();
        if (button == MitButton.PassageOfArms) Assert.That(behind, Is.Not.Empty);
        foreach (var ((screen, who), (low, end)) in with)
        {
            var helped = button.Reach switch { MitReach.Self => who == seat, MitReach.Partner or MitReach.Tank => who == PartnerOf(seat), _ => true };
            var (lowWithout, endWithout) = without[(screen, who)];
            // The damage dealers also heal themselves; the healers and tanks here are people who press nothing.
            if (!helped || !softens && !(who.IsTank() || who is PartyRole.RegenHealer or PartyRole.ShieldHealer)) continue;
            if (button == MitButton.PassageOfArms && !behind.Contains(who)) continue;
            // The fairy's own heals go to whoever needs one most, so hers count together.
            var (has, had) = softens ? (low, lowWithout) : job == JobId.Scholar ? (Together(with, screen), Together(without, screen)) : (end, endWithout);
            if (has <= had) problems.Add($"{who}@{screen}: {low} {end}, without {lowWithout} {endWithout}");
        }
        Assert.That(with.Keys.Select(k => k.Screen).Distinct().Count(), Is.EqualTo(3));
        Assert.That(problems, Is.Empty, $"{problems.Count} of {with.Count}");
    }

    private static IEnumerable<TestCaseData> Invulnerable() => new[] { JobId.Paladin, JobId.Warrior, JobId.DarkKnight, JobId.Gunbreaker }
        .SelectMany(job => new[] { true, false }.SelectMany(host => new[] { true, false }.Select(pressed => new TestCaseData(job, host, pressed))));

    [TestCaseSource(nameof(Invulnerable))]
    public void AnInvulnerabilityOutlivesWhatWouldKill(JobId job, bool byHost, bool pressed)
    {
        const float hit = 5f;
        List<(PartyRole, JobId)> people = [(PartyRole.MainTank, job), (PartyRole.RegenHealer, JobId.WhiteMage)];
        if (!byHost) people.Reverse();
        var (used, struck) = (!pressed, false);
        var bars = new Dictionary<PartyRole, (uint Before, uint After)>();
        var run = Play(typeof(FruP3UltimateRelativityScenario), people, MitPlanMode.Flexible, c =>
        {
            if (c.Game is not { ActiveScenario: not null, Player: not null } || c.Game.World.Party.Get(PartyRole.MainTank) is not { } tank) return;
            var now = c.Game.World.Events.Elapsed;
            if (c.Seat == PartyRole.MainTank && !used && now >= hit - 1.5f)
            {
                used = true;
                c.Fake.PlayerInput.Execute(MitButton.Invulnerability.ActionOf((byte)job), (ulong)tank.GameObjectId, null);
            }
            if (c.IsHost && !struck && now >= hit)
            {
                struck = true;
                c.Game.World.Children.OfType<SimEnemy>().First(e => e.IsActive).Cast(new EnemyAction(FruConstants.ActionId.WingsBusterLight)
                {
                    Cast = new() { CastSecondsOverride = 0f },
                    Area = new() { CastTypeOverride = CastType.SingleTarget },
                    Effects = [EnemyActionEffects.Damage()],
                    Timing = new() { ImpactDelay = 0.5f },
                }, tank);
            }
            if (now > hit + 1.5f || c.Fake.BattleCharas.Find(tank.EntityId) is not { } body) return;
            var before = bars.TryGetValue(c.Seat, out var was) && now >= hit ? was.Before : body.Health;
            bars[c.Seat] = (before, body.Health);
        }, immortal: false, stopAt: hit + 2f, fresh: true);
        var died = run.Deaths.Any(d => d.Role == PartyRole.MainTank);
        Assert.That(died, Is.EqualTo(!pressed));
        Assert.That(bars.Keys, Is.EquivalentTo(people.Select(p => p.Item1)));
        foreach (var (screen, (before, after)) in bars)
            Assert.That(after, !pressed ? Is.Zero : job switch
            {
                JobId.Paladin or JobId.Gunbreaker => Is.GreaterThanOrEqualTo(before),
                _ => Is.InRange(1u, before / 2),
            }, $"{screen}: {before} before");
    }

    private static uint Together(Dictionary<(PartyRole Screen, PartyRole Who), (uint Low, uint End)> bars, PartyRole screen)
        => (uint)bars.Where(b => b.Key.Screen == screen && (b.Key.Who.IsTank() || b.Key.Who is PartyRole.RegenHealer or PartyRole.ShieldHealer)).Sum(b => b.Value.End);

    private static PartyRole SeatOf(JobId job) => job switch
    {
        JobId.Paladin or JobId.Warrior or JobId.DarkKnight or JobId.Gunbreaker => PartyRole.MainTank,
        JobId.WhiteMage or JobId.Scholar or JobId.Astrologian or JobId.Sage => PartyRole.RegenHealer,
        JobId.Bard or JobId.Machinist or JobId.Dancer => PartyRole.PhysRangedDps,
        JobId.BlackMage or JobId.Summoner or JobId.RedMage or JobId.Pictomancer => PartyRole.CasterDps,
        _ => PartyRole.MeleeDpsA,
    };

    private static PartyRole PartnerOf(PartyRole seat) => seat == PartyRole.MainTank ? PartyRole.OffTank : PartyRole.MainTank;

    // The lowest each bar gets as the raidwide lands, and what it holds a while after.
    private static Dictionary<(PartyRole Screen, PartyRole Who), (uint Low, uint End)> HpAround(MitButton? button, JobId job, bool byHost)
    {
        var seat = SeatOf(job);
        // The other two healers and tanks are people who press nothing, so nobody else heals.
        List<(PartyRole, JobId)> people = [(seat, job)];
        foreach (var other in new[] { PartnerOf(seat), PartyRole.ShieldHealer }) people.Add((other, (JobId)PartyPresets.Standard[(int)other].ClassJob));
        if (!byHost) people = [people[1], people[0], people[2]];
        var bars = new Dictionary<(PartyRole, PartyRole), (uint Low, uint End)>();
        uint[] chain = button is null ? [] : [.. Before(button), .. button.Presses[job]];
        var (done, lasts) = (0, false);
        // Macrocosmos heals as it runs out.
        var watched = job == JobId.Astrologian ? 14f : 6f;
        var nextAt = HitAt - 3.8f - (button is { IsHeal: true } && button != MitButton.Macrocosmos ? -4f : 0f) - (chain.Length - 1) * 2.4f;
        var run = Play(typeof(FruP3UltimateRelativityScenario), people, MitPlanMode.Flexible, c =>
        {
            if (c.Game is not { ActiveScenario: not null, Player: { } player }) return;
            var now = c.Game.World.Events.Elapsed;
            // The raidwide alone would kill.
            if (c.IsHost && now > 1f && !lasts)
            {
                lasts = true;
                foreach (var member in c.Game.World.Party.ActiveMembers()) member.AddStatus(Guardian, 30f);
            }
            if (c.Seat == seat && done < chain.Length && now >= nextAt && !c.Fake.BattleCharas.Player.IsCasting)
            {
                var action = Natives.Data.Action(chain[done])!;
                var target = button!.Reach switch
                {
                    MitReach.Boss => c.Game.World.Children.OfType<SimEnemy>().First(e => e.IsActive && e.SpawnConfig.EnemyList != EnemyListMode.Never),
                    MitReach.Partner or MitReach.Tank => c.Game.World.Party.Get(PartnerOf(seat))!,
                    _ => (SimCharacter)player,
                };
                if (action.CastSeconds > 0f) c.Fake.PlayerInput.ExecuteCast(chain[done], (ulong)target.GameObjectId);
                else c.Fake.PlayerInput.Execute(chain[done], (ulong)target.GameObjectId, action.TargetArea ? c.Game.World.Coordinates.ToGlobal(target.Position) : null);
                done++;
                nextAt = now + 2.4f;
            }
            if (now < HitAt - 0.6f || now > HitAt + watched) return;
            foreach (var (role, member) in c.Game.World.Party.FilledSlots())
                if (c.Fake.BattleCharas.Find(member.EntityId) is { } body)
                {
                    var low = bars.TryGetValue((c.Seat, role), out var was) ? was.Low : uint.MaxValue;
                    bars[(c.Seat, role)] = (now < HitAt + 0.7f ? Math.Min(low, body.Health) : low, body.Health);
                }
        }, stopAt: HitAt + watched + 1f, fresh: true);
        TestContext.Out.WriteLine($"{button?.Name ?? "Nothing"} pressed:");
        foreach (var line in run.Host.Log.Lines.Where(l => l.Contains("[Health]") && l.Contains(" takes "))) TestContext.Out.WriteLine(line);
        Assert.That(done, Is.EqualTo(chain.Length));
        return bars;
    }

    // The other tank is a person who presses nothing, so the bots heal them the same with and without it.
    [Test]
    public void AHealComesToTheSameWhoeverPressesIt([Values] bool byHost)
    {
        const uint tetragrammaton = 3570, low = 2_000;
        List<(PartyRole, JobId)> people = [(PartyRole.RegenHealer, JobId.WhiteMage), (PartyRole.OffTank, JobId.Paladin), (PartyRole.ShieldHealer, JobId.Sage)];
        if (!byHost) people.Reverse();
        Dictionary<PartyRole, uint> HpAfter(bool heals)
        {
            var (lowered, pressed) = (false, !heals);
            var bars = new Dictionary<PartyRole, uint>();
            Play(typeof(FruP3UltimateRelativityScenario), people, MitPlanMode.Flexible, c =>
            {
                if (c.Game is not { ActiveScenario: not null, Player: not null } || c.Game.World.Party.Get(PartyRole.OffTank) is not { } tank) return;
                var now = c.Game.World.Events.Elapsed;
                if (c.IsHost && now > 1.5f && !lowered)
                {
                    lowered = true;
                    tank.Vitals!.StartAt(low);
                    tank.HealthChanged();
                }
                if (c.Seat == PartyRole.RegenHealer && now > 2f && !pressed)
                {
                    pressed = true;
                    c.Fake.PlayerInput.Execute(tetragrammaton, (ulong)tank.GameObjectId);
                }
                if (now < 3.6f && c.Fake.BattleCharas.Find(tank.EntityId) is { } body) bars[c.Seat] = body.Health;
            }, stopAt: 4f, fresh: true);
            return bars;
        }
        var (with, without) = (HpAfter(true), HpAfter(false));
        Assert.That(with, Has.Count.EqualTo(3));
        foreach (var (screen, hp) in with)
            Assert.That(((double)hp - without[screen]) / FruDamage.Numbers.HealerHealing * 100, Is.InRange(700 * 0.94, 700 * 1.72), $"on {screen}'s screen");
    }

    // What makes the button usable at all.
    private static uint[] Before(MitButton button)
        => button == MitButton.DivineCaress ? [MitButton.Temperance.Presses[JobId.WhiteMage][0]] : button == MitButton.SunSign ? [MitButton.Neutral.Presses[JobId.Astrologian][0]] : [];
}
