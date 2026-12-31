using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.M12s;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.M12s.M12sConstants;
using static AnoMech.Tests.M12sPull;

namespace AnoMech.Tests;

// Pinned for the mistakes: every round the four DPS spread in the northeast, the regen healer has the stack in the
// northwest, and the west arm comes first.
public class M12sSlaughtershedTests
{
    private const M12sPart Start = M12sPart.Slaughtershed;
    private const float Round1 = 326.71f, Round2 = 355.62f, Round3 = 384.52f, Overkill = 417.96f;

    private static Action<RollPins> Same(RoleGroup spread, int stack, Direction orb, params ArmsTell[] arms) => o =>
    {
        o.Pin(M12sRolls.SlaughtershedSpreads, [spread, spread, spread]);
        o.Pin(M12sRolls.SlaughtershedStacks, [stack, stack, stack]);
        o.Pin(M12sRolls.SlaughtershedOrbs, [orb, orb, orb]);
        o.Pin(M12sRolls.SlaughtershedTells, arms.Length == 1 ? [arms[0], arms[0], arms[0]] : arms);
    };

    private static NegativeRun<M12sScenario> Fists(PartyRole player) => From(Start, player, Same(RoleGroup.Dps, 0, Direction.W, ArmsTell.FistsWest));
    private static NegativeRun<M12sScenario> Snakes(PartyRole player) => From(Start, player, Same(RoleGroup.Dps, 0, Direction.W, ArmsTell.SnakesWest));

    private static readonly ArmsTell[] Tells = [ArmsTell.SnakesWest, ArmsTell.FistsWest, ArmsTell.SnakesEast, ArmsTell.FistsEast];

    [Test]
    public void EveryoneLives([Values(Na, Eu, Jp)] int strat) => Clears(strat, Start, Overkill + 25f);

    [Test]
    public void EveryLayoutIsCleared([Values(Na, Eu, Jp)] int strat, [Values] bool dpsSpread)
        => Clears(strat, Start, Round3 + 30f,
            from first in Enumerable.Range(0, 4)
            from orb in new[] { Direction.W, Direction.E }
            select Same(dpsSpread ? RoleGroup.Dps : RoleGroup.Supports, first, orb, Tells[first], Tells[(first + 1) % 4], Tells[(first + 2 + (orb == Direction.W ? 0 : 1)) % 4]));

    // -- What kills --

    [Test]
    public void StandingInABurstDies()
        => Snakes(CasterDps).TeleportAt(On(Round1 + 14.2f, Start), new Vector2(2f, 6f)).ShouldKill(ActionId.Burst, CasterDps).ShouldKillNoOneElse();

    [Test]
    public void TwoSpreadsOnTopOfEachOtherKillBoth()
        => Snakes(CasterDps).TeleportAt(On(Round1 + 13.9f, Start), new Vector2(19f, -11f)).ShouldKill(ActionId.SlaughtershedSpread, CasterDps, PhysRangedDps).ShouldKillNoOneElse();

    [Test]
    public void TheStackAloneDies()
        => Snakes(RegenHealer).TeleportAt(On(Round1 + 13.9f, Start), new Vector2(-19f, -5f)).ShouldKill(ActionId.SlaughtershedStack, RegenHealer).ShouldKillNoOneElse();

    // Among the spreads, where no burst and only one of the spreads reaches.
    [Test]
    public void WhoeverIsMissingFromTheStackDies()
        => Snakes(ShieldHealer).TeleportAt(On(Round1 + 13.9f, Start), new Vector2(19.9f, -5.9f)).ShouldKill(ActionId.SlaughtershedStack, ShieldHealer).ShouldKillNoOneElse();

    [Test]
    public void ThreeInTheStackLive()
        => Snakes(OffTank).TeleportAt(On(Round1 + 13.9f, Start), new Vector2(0f, -14.9f)).ShouldKill(ActionId.Burst, OffTank).ShouldKillNoOneElse();

    [Test]
    public void StayingInTheFirstSnakesHalfDies()
        => Snakes(ShieldHealer).TeleportAt(On(Round1 + 19f, Start), new Vector2(-4f, -3f)).ShouldKill(ActionId.SerpentineScourge, ShieldHealer).ShouldKillNoOneElse();

    [Test]
    public void NotCrossingToWhereTheFirstSnakesWereDies()
        => Snakes(ShieldHealer).FreezeAt(On(Round1 + 20.6f, Start)).ShouldKill(ActionId.SerpentineScourge, ShieldHealer).ShouldKillNoOneElse();

    [Test]
    public void ThrownFromTooFarOffTheFistFallsOff()
        => Fists(CasterDps).TeleportAt(On(Round1 + 16.4f, Start), new Vector2(0f, 0f)).ShouldKill(NegativeRun.TheEnvironment, CasterDps).ShouldKillNoOneElse();

    [Test]
    public void WithMoreThanHisLastHitPointLeftHeKillsEveryone()
        => Snakes(MainTank).FreezeAt(On(Overkill, Start)).At(On(Overkill + 10.18f, Start), probe => Lindwurm(probe).SetHpFraction(0.01f))
            .BlamedOn().ShouldKill(ActionId.RefreshingOverkillEnrage, PerRole.All);

    // Six recorded parties that had 15.95% or more left got The Fixer, everyone from 14.85% down Refreshing Overkill.
    [TestCase(0.16f, ActionId.TheFixerEnrage), TestCase(0.148f, ActionId.RefreshingOverkillEnrage)]
    public void APartyFarBehindGetsTheFixerInstead(float left, uint enrage)
    {
        var shown = Shown(_ => { }, Overkill + 16.5f, probe =>
        {
            if (probe.World.Events.Elapsed >= On(Overkill - 0.05f, Start)) Lindwurm(probe).SetHpFraction(left);
        });
        Assert.That(shown.Run.Deaths.Select(d => d.Role), Is.EquivalentTo(PerRole.All));
        Assert.That(shown.Run.Deaths.Select(d => d.ActionId).Distinct(), Is.EqualTo(new[] { enrage }));
        uint[] ends = [ActionId.TheFixerEnrage, ActionId.RefreshingOverkill, ActionId.RefreshingOverkillEnrage];
        var hisEnd = shown.Of("ability").Where(r => ends.Contains(uint.Parse(r["id"]))).Select(r => (uint.Parse(r["id"]), MathF.Round(ShownRun.Time(r) - On(Overkill, Start), 1))).ToList();
        Assert.That(hisEnd, Is.EqualTo(enrage == ActionId.TheFixerEnrage
            ? new[] { (ActionId.TheFixerEnrage, 5f) }
            : [(ActionId.RefreshingOverkill, 10f), (ActionId.RefreshingOverkillEnrage, 10.2f)]));
        Assert.That(shown.Of("ability", enrage).Single()["amounts"].Split(' ').Distinct(), Is.EqualTo(new[] { "9999999" }));
    }

    // -- What the player sees --

    private static readonly Vector2[] InEveryRound = [new(0.8f, -8f), new(18.5f, 6.16f), new(2.5f, 6.4f), new(-13.5f, 5.9f)];

    [Test]
    public void TheVesselsStandWhereTheyBurst([Values] bool west)
    {
        List<Vector2> vessels = [], bursts = [];
        var left = -1;
        Shown(Same(RoleGroup.Dps, 0, west ? Direction.W : Direction.E, ArmsTell.SnakesWest), Round1 + 18f, probe =>
        {
            var there = probe.World.Children.OfType<SimEventObject>().Where(v => v.IsAlive).Select(v => Flat(v.Position)).ToList();
            if (probe.Crossed(On(Round1 + 7f, Start))) vessels = there;
            if (probe.Crossed(On(Round1 + 15f, Start))) bursts = probe.World.SimEvents.Recorder!.Pull.HitsOf(ActionId.Burst).Select(h => Rounded(h.Centre)).ToList();
            if (probe.Crossed(On(Round1 + 17f, Start))) left = there.Count;
        });
        Assert.That(vessels, Is.EquivalentTo(InEveryRound.Append(new(west ? -10.75f : 10.75f, -3.5f))));
        Assert.That(bursts, Is.EquivalentTo(vessels));
        Assert.That(left, Is.Zero, "vessels after they burst");
    }

    [Test]
    public void FourOfOneGroupSpreadAndOneOfTheOtherHasTheStack([Values] bool dpsSpread)
    {
        var (spread, other) = dpsSpread ? (RoleGroup.Dps, RoleGroup.Supports) : (RoleGroup.Supports, RoleGroup.Dps);
        for (var stack = 0; stack < 4; stack++)
        {
            var shown = Shown(Same(spread, stack, Direction.W, ArmsTell.SnakesWest), Round1 + 9f);
            Assert.That(Marked(shown, LockonId.SlaughtershedSpread), Is.EquivalentTo(spread.Roles));
            Assert.That(Marked(shown, LockonId.SlaughtershedStack), Has.Count.EqualTo(1).And.All.Matches<PartyRole?>(r => other.Contains(r!.Value) && !r.Value.IsTank()));
        }
    }

    // The two tanks and the regen healer are dead: the other DPS join the healer who is left.
    [Test]
    public void TheDeadOnesMarksGoToTheLiving()
    {
        var shown = Shown(Same(RoleGroup.Supports, 2, Direction.W, ArmsTell.SnakesWest), Round1 + 9f, probe =>
        {
            if (!probe.Crossed(On(Round1 + 3f, Start))) return;
            foreach (var role in new[] { MainTank, OffTank, RegenHealer }) probe.Member(role)!.Die(SimCharacterDeathExtensions.Environment, "test");
        });
        Assert.That(Marked(shown, LockonId.SlaughtershedStack), Is.EqualTo(new PartyRole?[] { PhysRangedDps }));
        Assert.That(Marked(shown, LockonId.SlaughtershedSpread), Is.EquivalentTo(new PartyRole?[] { ShieldHealer, MeleeDpsA, MeleeDpsB, CasterDps }));
    }

    // Each round's own cast shows the arms he has from the one before, fists in the first.
    [Test]
    public void HeBeginsWithTheArmsHeStillHas()
    {
        var shown = Shown(Same(RoleGroup.Dps, 0, Direction.W, ArmsTell.SnakesEast, ArmsTell.FistsWest, ArmsTell.SnakesWest), Round3 + 5f);
        var begins = shown.Of("ability").Where(r => r["id"] is "46278" or "46275").Select(r => uint.Parse(r["id"]));
        Assert.That(begins, Is.EqualTo(new[] { ActionId.SlaughtershedFists, ActionId.SlaughtershedSnakes, ActionId.SlaughtershedFists }));
    }

    // What he shows 13 seconds before says both arms: the side it is on, then the other one, of the same kind.
    [Test]
    public void TheTellSaysBothArms([Values(0, 1, 2, 3)] int tell)
    {
        var arms = Tells[tell];
        var shown = Shown(Same(RoleGroup.Dps, 0, Direction.W, arms), Round1 + 27f);
        Assert.That(shown.Of("ability", arms.Tell).Select(ShownRun.Time), Has.One.EqualTo(On(Round1 + 7.13f, Start)).Within(0.05f));
        var hits = shown.Of("ability", arms.FistsFirst ? ActionId.RaptorKnuckles : ActionId.SerpentineScourge).Select(r => (West: ShownRun.Number(r, "x") < M12sZone.Instance.Origin.X, At: ShownRun.Time(r))).ToList();
        Assert.That(hits.Select(h => h.West), Is.EqualTo(new[] { arms.WestFirst, !arms.WestFirst }));
        Assert.That(hits[0].At, Is.EqualTo(On(Round1 + (arms.FistsFirst ? 20.52f : 20.74f), Start)).Within(0.1f));
        Assert.That(hits[1].At - hits[0].At, Is.EqualTo(4.57f).Within(0.05f));
    }

    [Test]
    public void ArmsLengthKeepsYouWhereYouAre()
    {
        var (before, after) = (Vector2.Zero, Vector2.Zero);
        Shown(Same(RoleGroup.Dps, 0, Direction.W, ArmsTell.FistsWest), Round1 + 22f, probe =>
        {
            if (probe.Crossed(On(Round1 + 19.5f, Start))) probe.Member(MainTank)!.AddStatus(ArmsLength, 6f);
            if (probe.Crossed(On(Round1 + 19.9f, Start))) before = Flat(probe.Member(MainTank)!.Position);
            if (probe.Crossed(On(Round1 + 21.5f, Start))) after = Flat(probe.Member(MainTank)!.Position);
        }, MainTank);
        Assert.That(Vector2.Distance(before, after), Is.LessThan(0.1f));
    }

    // The orbs of the part before have only just gone off: he holds himself as for them until 319.3.
    [Test]
    public void AStartFindsHimAsThePartBeforeLeavesHim()
    {
        var shown = Shown(_ => { }, 322f);
        var he = shown.Of("spawn").Single(r => r["id"] == $"{BNpcBaseId.Lindwurm}");
        Assert.That(he["detail"], Does.Contain("model_state=0x1F"));
        var changes = shown.Of("ac").Where(r => r["actor"] == he["actor"] && r["id"] == "0x3F").Select(r => (r["p"], ShownRun.Time(r))).ToList();
        Assert.That(changes, Has.Count.EqualTo(1));
        Assert.That(changes[0].Item1, Is.Empty);
        Assert.That(changes[0].Item2, Is.EqualTo(On(319.37f, Start)).Within(0.05f));
    }

    // -- Like people --

    // In recorded pulls a group stands 1.5 to 2 yalms from its own middle while it waits, in JP half that.
    [TestCase(Na, 1f, 2.6f), TestCase(Eu, 1f, 2.8f), TestCase(Jp, 0.5f, 1.6f)]
    public void AGroupDoesntWaitOnASingleSpot(int strat, float from, float to)
    {
        List<float> apart = [];
        for (var pull = 1; pull <= 8; pull++)
            Watch(strat, pull, Round3 + 4.5f, probe =>
            {
                foreach (var round in new[] { Round2, Round3 })
                    if (probe.Crossed(On(round + 4f, Start)))
                        foreach (var group in new[] { RoleGroup.Supports, RoleGroup.Dps })
                        {
                            var spots = group.Roles.Select(role => At(probe, role)).ToList();
                            var middle = spots.Aggregate(Vector2.Zero, (sum, spot) => sum + spot) / spots.Count;
                            apart.Add(spots.Average(spot => Vector2.Distance(spot, middle)));
                        }
            });
        Assert.That(apart.Order().ElementAt(apart.Count / 2), Is.InRange(from, to));
    }

    // Eleven seconds into a round recorded people have 6 to 7 yalms left to the far corners, and half a second before the hits
    // they are there.
    [Test]
    public void TheyReachTheCornersInTimeButNotEarly([Values(Na, Eu, Jp)] int strat)
    {
        List<float> toGo = [], off = [];
        for (var pull = 1; pull <= 6; pull++)
        {
            Dictionary<PartyRole, Vector2> then = [], nearly = [];
            Watch(strat, pull, Round3 + 14.3f, probe =>
            {
                foreach (var round in new[] { Round1, Round2, Round3 })
                {
                    if (probe.Crossed(On(round + 11f, Start))) foreach (var role in PerRole.All) then[role] = At(probe, role);
                    if (probe.Crossed(On(round + 13.75f, Start))) foreach (var role in PerRole.All) nearly[role] = At(probe, role);
                    if (!probe.Crossed(On(round + 14.1f, Start))) continue;
                    foreach (var role in PerRole.All)
                    {
                        var there = At(probe, role);
                        off.Add(Vector2.Distance(nearly[role], there));
                        if (MathF.Abs(there.X) > 18f) toGo.Add(Vector2.Distance(then[role], there));
                    }
                }
            });
        }
        Assert.That(toGo.Average(), Is.InRange(5.8f, 7.8f));
        Assert.That(off.Max(), Is.LessThan(0.5f));
    }

    // Thrown across by the second hand, people stand where they landed for a moment before they come back.
    [Test]
    public void NobodyHurriesBackFromTheSecondHand()
    {
        List<float> away = [];
        for (var pull = 1; pull <= 6; pull++)
            Watch(Na, pull, Round1 + 28.5f, probe =>
            {
                if (probe.Crossed(On(Round1 + 28f, Start))) away.AddRange(PerRole.All.Select(role => MathF.Abs(At(probe, role).X)));
            }, Same(RoleGroup.Dps, 0, Direction.W, ArmsTell.FistsWest));
        Assert.That(away.Order().ElementAt(away.Count / 2), Is.InRange(5f, 9f));
    }

    // It can be used once in these three rounds, and people save it: about a fifth of them take the first round's hands
    // with it, half of those who have it left the last round's.
    [Test]
    public void ArmsLengthIsSavedForLaterRounds([Values(Na, Eu, Jp)] int strat)
    {
        var used = new int[3];
        const int Pulls = 10;
        for (var pull = 1; pull <= Pulls; pull++)
        {
            HashSet<(int Round, PartyRole Who)> pressed = [];
            Watch(strat, pull, Round3 + 27f, probe =>
            {
                var round = probe.World.Events.Elapsed < On(Round2, Start) ? 0 : probe.World.Events.Elapsed < On(Round3, Start) ? 1 : 2;
                foreach (var role in PerRole.All)
                    if (probe.Member(role) is { } member && (member.HasStatus(ArmsLength) || member.HasStatus(Surecast))) pressed.Add((round, role));
            }, Same(RoleGroup.Dps, 0, Direction.W, ArmsTell.FistsWest));
            for (var round = 0; round < 3; round++) used[round] += pressed.Count(p => p.Round == round);
        }
        Assert.That(used[0] / (8f * Pulls), Is.InRange(0.1f, 0.3f), "of everyone in the first round");
        Assert.That(used[2] / (8f * Pulls - used[0] - used[1]), Is.InRange(0.42f, 0.75f), "of who has it left in the third");
    }

    // Nothing more happens after his last cast, and it shows on them: most stay, some take a few steps or run about.
    [Test]
    public void AfterHeIsBeatenSomeOfThemRunAbout([Values(Na, Jp)] int strat)
    {
        const float From = Overkill + 12f, To = Overkill + 20.5f;
        List<float> walked = [];
        for (var pull = 1; pull <= 10; pull++)
        {
            var (last, sofar) = (new Dictionary<PartyRole, Vector2>(), new Dictionary<PartyRole, float>());
            Watch(strat, pull, To + 0.1f, probe =>
            {
                var now = probe.World.Events.Elapsed;
                if (now < On(From, Start) || now > On(To, Start)) return;
                foreach (var role in PerRole.All)
                {
                    var at = At(probe, role);
                    if (last.TryGetValue(role, out var before)) sofar[role] = sofar.GetValueOrDefault(role) + Vector2.Distance(before, at);
                    last[role] = at;
                }
            });
            walked.AddRange(sofar.Values);
        }
        Assert.That(walked, Has.Count.EqualTo(80));
        Assert.That(walked.Count(w => w < 1f), Is.InRange(36, 68), "who stay");
        Assert.That(walked.Count(w => w is >= 1f and < 9f), Is.InRange(6, 32), "who take a few steps");
        Assert.That(walked.Count(w => w >= 9f), Is.InRange(4, 24), "who run about");
    }

    // -- Next to people --

    // The second melee, played by a person, takes the first one's place: the bot takes theirs.
    [Test]
    public void ABotGivesWayToAPersonOnItsPlace()
    {
        var takes = new Vector2(12f, -14f);
        var where = Vector2.Zero;
        var run = ScenarioRun.Execute(Fight(Start), Na, 1, new ScenarioRunOptions
        {
            PlayerRole = MeleeDpsB, Start = StartAt(Start), StopAt = On(Round1 + 15f, Start), WriteArtifactsOnFailure = false,
            Overrides = o => Same(RoleGroup.Dps, 0, Direction.W, ArmsTell.SnakesWest)((RollPins)o), Takeovers = [new Takeover(On(Round1 + 10f, Start), takes)],
            Probe = probe =>
            {
                if (probe.Crossed(On(Round1 + M12sSlaughtershed.Hits, Start))) where = Flat(probe.Member(MeleeDpsA)!.Position);
            },
        });
        Assert.That(run.Passed, run.ToString());
        Assert.That(Vector2.Distance(where, new(12.95f, -5.85f)), Is.LessThan(1f));
    }

    private const ushort ArmsLength = 1209, Surecast = 160;

    private static SimEnemy Lindwurm(ScenarioProbe probe) => probe.World.Children.OfType<SimEnemy>().First(e => e.BNpcBaseId == BNpcBaseId.Lindwurm);

    private static Vector2 At(ScenarioProbe probe, PartyRole role) => probe.Member(role) is { } member ? new(member.Position.X, member.Position.Z) : Vector2.Zero;

    private static void Watch(int strat, int pull, float until, Action<ScenarioProbe> probe, Action<RollPins>? pin = null)
    {
        var run = ScenarioRun.Execute(Fight(Start), strat, Seed(pull), new ScenarioRunOptions
        {
            Start = StartAt(Start), StopAt = On(until, Start), Overrides = o => pin?.Invoke((RollPins)o), Probe = probe, WriteArtifactsOnFailure = false,
        });
        Assert.That(run.Passed, run.ToString());
    }

    private static Vector2 Flat(Vector3 at) => Rounded(new(at.X, at.Z));
    private static Vector2 Rounded(Vector2 at) => new(MathF.Round(at.X, 2), MathF.Round(at.Y, 2));

    private static List<PartyRole?> Marked(ShownRun shown, uint marker)
        => shown.Rows.Where(r => r["kind"] is "ac" or "ac_self" && r["id"] == "0x22" && r["p"].Split(',')[0] == $"0x{marker:X}").Select(r => shown.SeatOf(r["actor"])).ToList();

    private static ShownRun Shown(Action<RollPins> pin, float until, Action<ScenarioProbe>? probe = null, PartyRole? player = null) => ShownRun.Execute(Fight(Start), Na, 1, new ScenarioRunOptions
    {
        Start = StartAt(Start), StopAt = On(until, Start), Overrides = o => pin((RollPins)o), Probe = probe, PlayerRole = player, WriteArtifactsOnFailure = false,
        Takeovers = player is null ? [] : [new Takeover(On(Round1 + 19.5f, Start), null)],
    });
}
