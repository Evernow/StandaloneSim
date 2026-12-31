using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.M12s;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.M12s.M12sConstants;
using static AnoMech.Tests.M12sPull;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

// Pinned for the mistakes: the copies stand MT, OT, RH, SH, M1, M2, R, C clockwise from north; the clone with cones to
// its sides stands in the north and the slams are on the cardinals, so in the NA plan MT and RH have the first two slams,
// M1 and R the first two bursts; Arcadian Arcanum takes the supports.
public class M12sIdyllicDreamTests
{
    private const M12sPart Start = M12sPart.IdyllicDream;
    private static readonly PartyRole[] Clockwise = [MainTank, OffTank, RegenHealer, ShieldHealer, MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps];

    private static void Pin(RollPins o)
    {
        for (var i = 0; i < 8; i++) o.Pin(M12sRolls.DreamPlaces, Clockwise[i], Direction.All[i]);
        o.Pin(M12sRolls.CardinalUnderstudiesFirst, true);
        o.Pin(M12sRolls.SidewaysClone, Direction.N);
        o.Pin(M12sRolls.CardinalsHoldStacks, true);
        o.Pin(M12sRolls.ArcadianArcanumOn, RoleGroup.Supports);
    }

    private static NegativeRun<M12sScenario> Dream(PartyRole player) => From(Start, player, Pin);

    [Test]
    public void EveryoneLives([Values(Na, Eu, Jp)] int strat) => Clears(strat, Start, 379f);

    [Test]
    public void EveryLayoutIsCleared([Values(Na, Eu, Jp)] int strat)
        => Clears(strat, Start, 379f,
            from first in new[] { true, false }
            from sideways in new[] { Direction.N, Direction.S }
            from stacks in new[] { true, false }
            from lit in new[] { RoleGroup.Supports, RoleGroup.Dps }
            select (Action<RollPins>)(o =>
            {
                o.Pin(M12sRolls.CardinalUnderstudiesFirst, first);
                o.Pin(M12sRolls.SidewaysClone, sideways);
                o.Pin(M12sRolls.CardinalsHoldStacks, stacks);
                o.Pin(M12sRolls.ArcadianArcanumOn, lit);
            }));

    [Test]
    public void StandingByTheKickDies() => Dream(CasterDps).TeleportAt(On(328.8f, Start), new Vector2(4f, 9f)).ShouldKill(ActionId.SnakingKickCircle, CasterDps).ShouldKillNoOneElse();

    [Test]
    public void StandingInAConeDies() => Dream(CasterDps).TeleportAt(On(328.8f, Start), new Vector2(11f, -11f)).ShouldKill(ActionId.PowerGusher, CasterDps).ShouldKillNoOneElse();

    [Test]
    public void StayingInTheMiddleFalls() => Dream(CasterDps).TeleportAt(On(336f, Start), new Vector2(0f, 3f)).ShouldKill(TheEnvironment, CasterDps).ShouldKillNoOneElse();

    [Test]
    public void StandingBySomeoneWithArcadianArcanumDies()
        => Dream(CasterDps).TeleportTo(On(346.6f, Start), p => At(p, OffTank)).ShouldKill(ActionId.ArcadianArcanum, CasterDps).ShouldKillNoOneElse();

    [Test]
    public void BringingArcadianArcanumToSomeoneElseKillsWhoeverHasItToo()
        => Dream(RegenHealer).TeleportTo(On(346.6f, Start), p => At(p, MeleeDpsA)).ShouldKill(ActionId.ArcadianArcanum, MeleeDpsA).ShouldKill(ActionId.ArcadianArcanum, RegenHealer).ShouldKillNoOneElse();

    // Out of everybody's reach there, and unless somebody from there is on theirs.
    [TestCase(new[] { CasterDps }, false)]
    [TestCase(new[] { CasterDps, ShieldHealer }, false)]
    [TestCase(new[] { CasterDps, PhysRangedDps }, true)]
    public void TheOtherLightPartysPlatformKills(PartyRole[] over, bool live)
    {
        var run = Play(1, p =>
        {
            if (p.Time < On(337f, Start)) return;
            for (var i = 0; i < over.Length; i++)
                p.Member(over[i])!.SetPosition(live ? M12sSplitStage.Towers[M12sIdyllicTowersWalks.Own(over[1 - i])] : new Vector3(over[i].IsFirstOfItsPair() ? 14f : -14f, 0f, i == 0 ? 9f : -9f));
        }, On(348f, Start));
        Assert.That(run.Deaths.Select(d => d.Role), Is.EquivalentTo(live ? [] : over), run.ToString);
    }

    [Test]
    public void TakingASlamAloneDies()
        => Dream(RegenHealer).TeleportAt(On(359.5f, Start), new Vector2(0f, -16f)).ShouldKill(ActionId.HeavySlamVision, RegenHealer);

    [Test]
    public void SkippingBothStacksDies()
        => Dream(CasterDps).TeleportAt(On(358.5f, Start), new Vector2(0f, 16f)).ShouldKill(ActionId.HeavySlamVision, CasterDps).ShouldKillNoOneElse();

    // A tank gets over it alone, but the other three have nothing to stand in then. And it's never those three who die.
    [Test]
    public void TakingTheStackAwayFromTheOthersKills([Values(MainTank, RegenHealer)] PartyRole holder)
    {
        var run = Play(1, p =>
        {
            if (p.Crossed(On(359.9f, Start))) p.Member(holder)!.SetPosition(new Vector3(0f, 0f, -16f));
        }, On(362f, Start));
        Assert.That(run.Deaths.Select(d => d.Role), Is.EqualTo(new[] { holder }), run.ToString);
    }

    [Test]
    public void TheOtherGroupsStackKills()
    {
        var run = Play(1, p =>
        {
            if (p.Crossed(On(359.95f, Start))) p.Member(OffTank)!.SetPosition(Mirrored(p.Member(OffTank)!.Position));
        }, On(362f, Start));
        Assert.That(run.Deaths.Select(d => d.Role), Is.EqualTo(new[] { OffTank }), run.ToString);
    }

    // Two who swap groups, also the two who have the stacks.
    [Test]
    public void SwappingGroupsIsFine([Values] bool holders)
    {
        PartyRole[] east = [], west = [];
        var run = Play(1, p =>
        {
            if (!p.Crossed(On(359.95f, Start))) return;
            (east, west) = (PerRole.All.Where(r => p.Member(r)!.Position.X > 0f).ToArray(), PerRole.All.Where(r => p.Member(r)!.Position.X < 0f).ToArray());
            foreach (var role in new[] { east.First(r => r is MainTank or RegenHealer == holders), west.First(r => r is MainTank or RegenHealer == holders) }) p.Member(role)!.SetPosition(Mirrored(p.Member(role)!.Position));
        }, On(362f, Start));
        Assert.That((east.Length, west.Length), Is.EqualTo((4, 4)));
        Assert.That(run.Deaths, Is.Empty, run.ToString);
    }

    private static Vector3 Mirrored(Vector3 at) => at with { X = -at.X };

    // Two of the eight aren't enough for one, tanks aside; three are, whoever they are.
    [TestCase(new[] { RegenHealer, CasterDps }, false)]
    [TestCase(new[] { MainTank, OffTank }, true)]
    [TestCase(new[] { RegenHealer, CasterDps, ShieldHealer }, true)]
    public void ASlamTakesThreeOrTheTanks(PartyRole[] alone, bool live)
    {
        // Its holder is one of them.
        var run = Play(1, p =>
        {
            if (p.Crossed(On(359.95f, Start))) foreach (var role in alone) p.Member(role)!.SetPosition(new Vector3(0f, 0f, -16f));
        }, On(361f, Start));
        Assert.That(run.Deaths.Select(d => d.Role), Is.EquivalentTo(live ? [] : alone), run.ToString);
    }

    [TestCase(new[] { MeleeDpsA, CasterDps }, false)]
    [TestCase(new[] { MainTank, OffTank }, true)]
    [TestCase(new[] { MeleeDpsA, CasterDps, ShieldHealer }, true)]
    public void NorDoesItsRepeat(PartyRole[] alone, bool live)
    {
        const M12sPart towers = M12sPart.IdyllicTowers;
        var slam = Vector3.Zero;
        var run = ScenarioRun.Execute(Fight(towers), Na, 1, new ScenarioRunOptions
        {
            Start = StartAt(towers), StopAt = On(431f, towers), Overrides = o => Pin((RollPins)o), PacketSpawnFrames = (10, 10), WriteArtifactsOnFailure = false,
            Probe = p =>
            {
                if (!p.Crossed(On(429.85f, towers))) return;
                // The two stacks are where the tanks stand and where the others do; those who are to be alone go to one.
                var (one, other) = (p.Member(MainTank)!.Position, p.Member(RegenHealer)!.Position);
                foreach (var role in PerRole.All) p.Member(role)!.SetPosition(alone.Contains(role) ? one : other);
            },
        });
        // Where two were alone, the tanks were missing.
        Assert.That(run.Deaths.Select(d => d.Role), Is.EquivalentTo(live ? Array.Empty<PartyRole>() : [.. alone, MainTank, OffTank]), run.ToString);
    }

    // Whoever carried a defamation a round before has time to come back, too.
    [Test]
    public void MissingTheNextStacksKills([Values(MeleeDpsA, MeleeDpsB)] PartyRole late)
    {
        var run = Play(1, p =>
        {
            if (p.Crossed(On(370.1f, Start))) p.Member(late)!.SetPosition(new Vector3(12.8f, 0f, -13.7f));
        }, On(372f, Start));
        Assert.That(run.Deaths.Select(d => d.Role), Is.EquivalentTo(new[] { late }), run.ToString);
    }

    // On the whole stage the east's four stack and burst across from the west's.
    [TestCase(IdyllicDreamPlan.TrueNorthUptime, 6.6f, 0.3f, 12.8f, -13.7f)]
    [TestCase(IdyllicDreamPlan.CaroUptime, 5.8f, null, 12.8f, -13.7f)]
    [TestCase(IdyllicDreamPlan.OneAce, 5.6f, 5.8f, 12.8f, -13.7f)]
    [TestCase(IdyllicDreamPlan.TrueNorth, 0f, -7.7f, 19f, 0f)]
    [TestCase(IdyllicDreamPlan.Caro, 7.3f, 0f, 0f, -19f)]
    public void EachPlanHasItsPlacesForTheStacksAndTheDefamations(IdyllicDreamPlan plan, float stackX, float? stackZ, float burstX, float burstZ)
    {
        List<(int Place, Vector3 At)> stacks = [], bursts = [];
        var ties = new Dictionary<PartyRole, int>();
        for (var seed = 1; seed <= 3; seed++)
        {
            var run = Play(seed, p =>
            {
                if (p.Crossed(On(325.5f, Start)))
                    foreach (var (from, to, _) in M12sPassedTethers.On(p.World)) ties[((ISimPartyMember)to).Role] = Direction.Snap(from.Position).Index();
                foreach (var (role, place) in ties)
                {
                    if (place % 2 == 0 && p.Crossed(On(M12sIdyllicDream.SlamsAt[place % 4] - 0.1f, Start))) stacks.Add((place, p.Member(role)!.Position));
                    if (place % 2 == 1 && p.Crossed(On(M12sIdyllicDream.BurstsAt[place % 4] - 0.1f, Start))) bursts.Add((place, p.Member(role)!.Position));
                }
            }, On(377.5f, Start), plan: plan);
            Assert.That(run.Passed, run.ToString);
        }
        var across = plan is IdyllicDreamPlan.TrueNorth or IdyllicDreamPlan.Caro;
        void At(IReadOnlyList<(int Place, Vector3 At)> all, float x, float? z)
        {
            Assert.That(all, Has.Count.EqualTo(12));
            foreach (var (place, at) in all)
            {
                var east = place < 4 ? at : across ? -at : at with { X = -at.X };
                Assert.That(M12sScript.Apart(east, new Vector3(x, 0f, z ?? east.Z)), Is.LessThan(1.5f), $"{place} at {at}");
            }
        }
        At(stacks, stackX, stackZ);
        At(bursts, burstX, burstZ);
    }

    [Test]
    public void EveryRegionStartsWithTheUptimePlaces()
    {
        var none = new M12sSettings();
        Assert.That(new M12sStrat[] { new M12sNaStrat(none), new M12sEuStrat(none), new M12sJpStrat(none) }.Select(s => s.AsUsual.IdyllicDream),
            Is.EqualTo(new[] { IdyllicDreamPlan.TrueNorthUptime, IdyllicDreamPlan.CaroUptime, IdyllicDreamPlan.OneAce }));
    }

    // Whichever side his tank has gone to, he looks north from the leap to the cast's end.
    [Test]
    public void HeLooksNorthThroughTheCast([Values(MainTank, OffTank)] PartyRole tank)
    {
        var looked = new List<float>();
        Play(2, p =>
        {
            if (p.Time > On(252.5f, Start)) p.Member(tank)!.SetPosition(new Vector3(9f, 0f, 1f));
            if (p.Time > On(253.2f, Start) && p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.LindwurmII) is { } boss) looked.Add(MathF.Abs(MathF.IEEERemainder(boss.Rotation - MathF.PI, MathF.Tau)));
        }, On(261.5f, Start));
        Assert.That(looked, Is.Not.Empty.And.All.LessThan(0.05f));
    }

    // In NA one main tank in three stays where they hold him until the tethers come; most of the others go to their copy.
    [Test]
    public void TheTankSometimesStaysInTheNorth()
    {
        var stays = 0;
        const int pulls = 24;
        for (var seed = 1; seed <= pulls; seed++)
        {
            var run = Clear(seed, Na, 305f, p =>
            {
                if (p.Crossed(On(304f, Start)) && p.Member(MainTank)!.Position is { X: > -1.5f and < 1.5f, Z: < -3.5f and > -6.1f }) stays++;
            });
            Assert.That(run.Passed, run.ToString);
        }
        Assert.That(stays, Is.InRange(4, 14));
    }

    // Some stand well off to a side while he casts.
    [Test]
    public void TheyDontAllStandInOneHeap()
    {
        List<float> furthest = [];
        for (var seed = 1; seed <= 6; seed++)
            Clear(seed, Na, 259f, p =>
            {
                if (p.Crossed(On(258f, Start))) furthest.Add(PerRole.All.Where(role => !role.IsTank()).Max(role => M12sScript.Apart(p.Member(role)!.Position, new Vector3(0f, 0f, 3.6f))));
            });
        Assert.That(furthest.Average(), Is.GreaterThan(2f));
    }

    // The circles have hit at 346.8, and there's nothing to wait for.
    [Test]
    public void TheyComeBackInOnceArcadianArcanumHasHit([Values(Na, Eu, Jp)] int strat)
    {
        List<float> gone = [];
        for (var seed = 1; seed <= 4; seed++)
        {
            var stood = new Dictionary<PartyRole, Vector3>();
            Clear(seed, strat, 353f, p =>
            {
                if (p.Crossed(On(346.8f, Start))) foreach (var role in PerRole.All) stood[role] = p.Member(role)!.Position;
                foreach (var role in stood.Keys.Where(role => M12sScript.Apart(p.Member(role)!.Position, stood[role]) > 2f).ToList())
                {
                    gone.Add(p.Time - On(0f, Start));
                    stood.Remove(role);
                }
            });
        }
        Assert.That(gone.Order().ElementAt(gone.Count / 2), Is.InRange(348.2f, 349.6f));
    }

    [Test]
    public void BurstingAmongTheOthersKillsEveryoneThere()
        => Dream(MeleeDpsA).TeleportTo(On(366.2f, Start), p => At(p, OffTank)).ShouldKill(ActionId.ManaBurstVision, AllBut(MeleeDpsA, PhysRangedDps)).ShouldKill(ActionId.ManaBurstVision, MeleeDpsA);

    [Test]
    public void StandingByADefamationKillsNobodyElse()
        => Dream(OffTank).TeleportTo(On(366.2f, Start), p => At(p, MeleeDpsA)).ShouldKill(ActionId.ManaBurstVision, OffTank).ShouldKillNoOneElse();

    // The one who never passes a tether on keeps the first, and nobody else is left without or has two.
    [Test]
    public void EveryLindschratIsAfterSomeoneElse([Values(Na, Eu, Jp)] int strat)
    {
        var tied = new List<(Vector3 From, SimCharacter To)>();
        Play(strat + 1, p =>
        {
            if (p.Crossed(On(325.5f, Start))) tied.AddRange(M12sPassedTethers.On(p.World).Select(t => (t.From.Position, t.To)));
        }, On(327f, Start), strat, takeovers: new Takeover(On(316f, Start), null));
        Assert.That(tied.Select(t => t.To).Distinct().Count(), Is.EqualTo(8));
        Assert.That(tied.Select(t => Direction.Snap(t.From)).Distinct().Count(), Is.EqualTo(8));
        Assert.That(tied.Select(t => M12sScript.Apart(t.From, Vector3.Zero)), Has.All.EqualTo(10f).Within(0.01f));
    }

    [Test]
    public void TheClonesAreWhereTheirAttacksAre()
    {
        List<(Vector3 At, float Facing)> three = [], eight = [];
        Play(1, p =>
        {
            if (p.Crossed(On(294f, Start))) three.AddRange(Lindschrats(p));
            if (p.Crossed(On(316f, Start))) eight.AddRange(Lindschrats(p));
        }, On(317f, Start));
        Assert.That(three.Where(c => c.At != Vector3.Zero).Select(c => ((int)c.At.X, c.At.Z, c.Facing)), Is.EquivalentTo(new[] { (0, -12f, 0f), (0, 4.5f, 0f), (0, 12f, 0f) }));
        var ring = eight.Where(c => MathF.Abs(M12sScript.Apart(c.At, Vector3.Zero) - 10f) < 0.01f).ToList();
        Assert.That(ring, Has.Count.EqualTo(8));
        foreach (var (at, facing) in ring) Assert.That(Vector3.Normalize(-at), Is.EqualTo(new Vector3(MathF.Sin(facing), 0f, MathF.Cos(facing))).Using<Vector3>((a, b) => Vector3.Distance(a, b) < 0.01f ? 0 : 1));
    }

    // The dragon round the shoulders is his alone, and so is the fighting stance.
    [TestCase(Start, 316f)]
    [TestCase(M12sPart.ArcadianHell, 500f)]
    public void OnlyHeLooksLikeTheBoss(M12sPart part, float at)
    {
        List<(uint Base, byte Parts, bool Fights)> seen = [];
        ScenarioRun.Execute(Fight(part), Na, 1, new ScenarioRunOptions
        {
            Start = StartAt(part), StopAt = On(at + 1f, part), PacketSpawnFrames = (10, 10), WriteArtifactsOnFailure = false,
            Probe = p =>
            {
                if (!p.Crossed(On(at, part))) return;
                foreach (var enemy in p.World.Children.OfType<SimEnemy>())
                    if (((FakeBattleCharas)Natives.BattleCharas).Find(enemy.EntityId) is { } model) seen.Add((enemy.BNpcBaseId, enemy.SpawnConfig.InitialModeAttributeFlags ?? 0, model.WeaponDrawn || model.InCombat));
            },
        });
        Assert.That(seen.Where(e => e.Base == BNpcBaseId.LindwurmII), Is.EqualTo(new[] { (BNpcBaseId.LindwurmII, (byte)0, true) }));
        Assert.That(seen.Where(e => e.Base == BNpcBaseId.Lindschrat), Is.Not.Empty.And.All.EqualTo((BNpcBaseId.Lindschrat, (byte)0x10, false)));
        Assert.That(seen.Where(e => e.Base == BNpcBaseId.Luzzelwurm), Is.Not.Empty.And.All.EqualTo((BNpcBaseId.Luzzelwurm, (byte)0, false)));
    }

    // Before the clones it hangs on fade, and half a second into a slam.
    [Test]
    public void EveryTetherEndsWhenItShould()
    {
        (float At, int Left)[] expected = [(273.6f, 8), (273.8f, 0), (325.8f, 8), (326f, 0), (360.6f, 8), (360.8f, 6), (366.4f, 6), (366.6f, 4), (370.6f, 4), (370.8f, 2), (376.4f, 2), (376.6f, 0)];
        List<(float At, int Left)> left = [];
        Play(1, p =>
        {
            foreach (var (at, _) in expected) if (p.Crossed(On(at, Start))) left.Add((at, M12sPassedTethers.On(p.World).Count));
        }, On(377f, Start));
        Assert.That(left, Is.EqualTo(expected));
    }

    [Test]
    public void TheWurmComesOutTheWayHeFaces([Values(286.8f, 305.4f)] float at)
    {
        List<float> wurms = [];
        var his = 0f;
        Play(1, p =>
        {
            if (!p.Crossed(On(at, Start))) return;
            his = p.World.Children.OfType<SimEnemy>().Single(e => e.BNpcBaseId == BNpcBaseId.LindwurmII).Rotation;
            wurms.AddRange(p.World.Children.OfType<SimEnemy>().Where(e => e.BNpcBaseId == BNpcBaseId.Luzzelwurm && M12sScript.Apart(e.Position, Vector3.Zero) < 0.01f).Select(e => e.Rotation));
        }, On(at + 0.5f, Start));
        Assert.That(MathF.Abs(his), Is.GreaterThan(1f), "his tank is in the north");
        Assert.That(wurms, Has.Some.EqualTo(his).Within(0.02f));
    }

    [Test]
    public void HeStaysInTheMiddleAndFacesHisTank()
    {
        var wrong = new List<string>();
        Play(3, p =>
        {
            if (p.Time < On(256f, Start) || p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.LindwurmII) is not { } boss) return;
            if (M12sScript.Apart(boss.Position, Vector3.Zero) > 0.01f) wrong.Add($"{p.Time:F2} at {boss.Position}");
            if (p.Crossed(On(294.5f, Start)) && p.Member(MainTank) is { } tank && MathF.Abs(MathF.IEEERemainder(MathF.Atan2(tank.Position.X, tank.Position.Z) - boss.Rotation, MathF.Tau)) > 0.05f) wrong.Add($"faces {boss.Rotation:F2}");
        }, On(378f, Start));
        Assert.That(wrong.Take(5), Is.Empty);
    }

    private static Vector2 At(ScenarioProbe p, PartyRole role) => p.Member(role)!.Position is var at ? new Vector2(at.X, at.Z) : default;

    private static IEnumerable<(Vector3, float)> Lindschrats(ScenarioProbe p) => p.World.Children.OfType<SimEnemy>().Where(e => e.BNpcBaseId == BNpcBaseId.Lindschrat).Select(e => (e.Position, e.Rotation));

    private static ScenarioRun Play(int seed, Action<ScenarioProbe> probe, float until, int strat = Na, IdyllicDreamPlan? plan = null, params Takeover[] takeovers) => ScenarioRun.Execute(Fight(Start), strat, seed, new ScenarioRunOptions
    {
        Start = StartAt(Start), StopAt = until, Overrides = o => Pin((RollPins)o), PacketSpawnFrames = (10, 10), Probe = probe, WriteArtifactsOnFailure = false,
        PlayerRole = MeleeDpsA, Takeovers = takeovers, Settings = s => ((M12sSettings)s).IdyllicDreamWay = plan,
    });

    // Nothing pinned.
    private static ScenarioRun Clear(int seed, int strat, float until, Action<ScenarioProbe> probe) => ScenarioRun.Execute(Fight(Start), strat, Seed(seed), new ScenarioRunOptions
    {
        Start = StartAt(Start), StopAt = On(until, Start), PacketSpawnFrames = (10, 10), Probe = probe, WriteArtifactsOnFailure = false,
    });
}
