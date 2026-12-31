using System.Globalization;
using System.Numerics;
using AnoMech.Core.Game;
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

namespace AnoMech.Tests;

// Pinned for the mistakes, the west side's way: the boss's tether is for OT, slams for M1 (northwest) and MT (southwest), cones
// for RH (north) and M2 (south), bursts for R (northeast) and SH (southeast), none for C; the kick at C; Netherwrath Near.
public class M12sReplication2Tests
{
    private const M12sPart Start = M12sPart.Replication2;
    private const float End = 167.4f;

    private static readonly CloneAttack[] Attacks = [CloneAttack.Projection, CloneAttack.Projection, CloneAttack.Burst, CloneAttack.Burst, CloneAttack.Slam, CloneAttack.Slam];
    private static readonly PartyRole[] FromNorth = [RegenHealer, PhysRangedDps, CasterDps, ShieldHealer, MeleeDpsB, MainTank, OffTank, MeleeDpsA];

    private static void Pin(RollPins o)
    {
        for (var i = 0; i < 8; i++) o.Pin(M12sRolls.UnderstudyPlaces, FromNorth[i], Direction.All[i]);
        o.Pin(M12sRolls.CloneRing, [CloneAttack.Slam, CloneAttack.Burst, CloneAttack.Projection, CloneAttack.Projection, CloneAttack.Burst, CloneAttack.Slam]);
        o.Pin(M12sRolls.FirstCloneTethers, PerRole.All);
        o.Pin(M12sRolls.SecondSnakingKick, Beginning(PerRole.All, CasterDps));
        o.Pin(M12sRolls.Netherwrath, Reach.Near);
    }

    private static IReadOnlyList<PartyRole> Beginning(IReadOnlyList<PartyRole> roles, PartyRole with) => [with, .. roles.Where(r => r != with)];

    private static NegativeRun<M12sScenario> Replication(PartyRole player) => From(Start, player, Pin);

    private static IEnumerable<IReadOnlyList<CloneAttack>> Rings()
    {
        IEnumerable<IReadOnlyList<CloneAttack>> Orders(IReadOnlyList<CloneAttack> left)
            => left.Count == 0 ? [[]] : left.Distinct().SelectMany(first => Orders([.. left.Take(IndexOf(left, first)), .. left.Skip(IndexOf(left, first) + 1)]).Select(rest => (IReadOnlyList<CloneAttack>)[first, .. rest]));
        return Orders(Attacks);

        static int IndexOf(IReadOnlyList<CloneAttack> list, CloneAttack attack) => list.TakeWhile(a => a != attack).Count();
    }

    private static T[] Turned<T>(IReadOnlyList<T> list, int by) => Enumerable.Range(0, list.Count).Select(i => list[(i + by) % list.Count]).ToArray();

    [Test]
    public void EveryoneLives([Values(Na, Eu, Jp)] int strat) => Clears(strat, Start, End);

    [Test]
    public void EveryRingIsCleared([Values(0, 1, 2)] int third, [Values(Na, Eu, Jp)] int strat)
        => Clears(strat, Start, 131.5f, Rings().Where((_, i) => i % 9 == third * 3 + strat).Select((ring, i) => (Action<RollPins>)(o =>
        {
            o.Pin(M12sRolls.CloneRing, ring);
            o.Pin(M12sRolls.SecondSnakingKick, Beginning(PerRole.All, PerRole.All[i % 8]));
        })));

    [Test]
    public void EveryoneCanStandAnywhere([Values(Na, Eu, Jp)] int strat, [Values] Reach reach)
        => Clears(strat, Start, End, Enumerable.Range(0, 8).Select(i => (Action<RollPins>)(o =>
        {
            for (var seat = 0; seat < 8; seat++) o.Pin(M12sRolls.UnderstudyPlaces, PerRole.All[seat], Direction.All[(seat * 3 + i) % 8]);
            o.Pin(M12sRolls.FirstCloneTethers, Turned(PerRole.All, i));
            o.Pin(M12sRolls.SecondSnakingKick, Beginning(PerRole.All, PerRole.All[7 - i]));
            o.Pin(M12sRolls.Netherwrath, reach);
        })));

    [Test]
    public void StandingWhereHeLandsDies()
        => Replication(MeleeDpsA).TeleportAt(On(117.3f, Start), new Vector2(-13.5f, -1f)).ShouldKill(ActionId.FirefallSplash, MeleeDpsA);

    [Test]
    public void BringingYourBurstToTheOthersKillsThem()
        => Replication(CasterDps).TeleportAt(On(119.3f, Start), new Vector2(-9f, 0f)).ShouldKill(ActionId.ManaBurst, OffTank, MeleeDpsA, RegenHealer, MainTank, MeleeDpsB, CasterDps);

    [Test]
    public void TwoBurstsTogetherKillBoth()
        => Replication(CasterDps).TeleportAt(On(119.3f, Start), new Vector2(8f, 16f)).ShouldKill(ActionId.ManaBurst, CasterDps, ShieldHealer);

    // The third is for whoever is farthest from where he landed: not for someone without a tether who stays too close.
    [Test]
    public void StayingTooCloseWithoutATetherSendsTheThirdBurstToSomeoneElse()
        => Assert.That(FirstOnes(CasterDps, On(119f, Start), new Vector2(12.2f, 0f)),
            Is.EquivalentTo(new[] { (CasterDps, ActionId.ManaBurst), (PhysRangedDps, ActionId.ManaBurst) }).Or.EquivalentTo(new[] { (CasterDps, ActionId.ManaBurst), (ShieldHealer, ActionId.ManaBurst) }));

    // Brought down near the middle, he is closest to the wrong people and far from nobody. That is no one else's fault.
    [Test]
    public void TakingTheBossToTheMiddleDies()
        => Assert.That(FirstOnes(OffTank, On(117.2f, Start), new Vector2(3f, 0f)), Is.EqualTo(new[] { (OffTank, ActionId.ScaldingWaves) }));

    [Test]
    public void ACopyDoesOnlyWhatReallyHitItsPlayer()
    {
        List<(float At, uint Action, Vector2 From)> uses = [];
        Watch(Na, Pin, 160f, _ => { }, CasterDps, new Takeover(On(119f, Start), new Vector2(12.2f, 0f)), clean: false, god: true, finished: list => uses = list);
        Assert.Multiple(() =>
        {
            Assert.That(At(new Vector2(10f, 0f), 156f), Is.Empty);
            Assert.That(At(new Vector2(-10f, 0f), 156f), Has.Count.EqualTo(1));
            Assert.That(At(new Vector2(7.07f, -7.07f), 152f), Is.EqualTo(new[] { ActionId.ManaBurstReenactedCast }));
        });

        List<uint> At(Vector2 place, float from) => uses.Where(u => u.At > from && u.At < from + 1.5f && Vector2.Distance(u.From, place) < 0.05f).Select(u => u.Action).ToList();
    }

    [Test]
    public void WithWhoeverHasNoTetherDeadTheThirdBurstStillComes()
    {
        List<float> at = [];
        Watch(Na, Pin, 121f, p =>
        {
            if (p.Crossed(On(117f, Start))) p.Member(CasterDps)!.Die(ActionId.ManaBurst);
        }, clean: false, finished: uses => at = uses.Where(u => u.Action == ActionId.ManaBurst).Select(u => u.At).ToList());
        Assert.That(at, Has.Count.EqualTo(3));
    }

    [Test]
    public void TakingASlamAloneDies()
        => Replication(MainTank).TeleportAt(On(124.9f, Start), new Vector2(10f, 10f)).ShouldKill(ActionId.HeavySlam, MainTank).ShouldKillNoOneElse();

    [Test]
    public void TurningTheConeOnTheOthersKillsThem()
        => Replication(RegenHealer).TeleportAt(On(126.6f, Start), new Vector2(-7.4f, 0f), MathF.PI).ShouldKill(ActionId.HemorrhagicProjectionClone, OffTank, PhysRangedDps, MeleeDpsA, RegenHealer);

    [Test]
    public void StandingInFrontOfTheKickDies()
        => Replication(PhysRangedDps).TeleportAt(On(129.9f, Start), new Vector2(-5f, 0f)).ShouldKill(ActionId.SnakingKick, PhysRangedDps).ShouldKillNoOneElse();

    [Test]
    public void LeavingYourPartnerAloneWithNetherwrathKillsThem()
        => Replication(RegenHealer).TeleportAt(On(150f, Start), new Vector2(15f, 0f)).ShouldKill(ActionId.TimelessSpite, MeleeDpsA, RegenHealer);

    // The tank they leave lives.
    [Test]
    public void LeavingATankAloneWithNetherwrathDies()
        => Replication(MeleeDpsB).TeleportAt(On(150f, Start), new Vector2(15f, 0f)).ShouldKill(ActionId.TimelessSpite, MeleeDpsB).ShouldKillNoOneElse();

    [Test]
    public void TakingNetherwrathForSomeoneElseDies()
        => Assert.That(FirstOnes(CasterDps, On(150f, Start), p => At(p, RegenHealer)), Is.EqualTo(new[] { (CasterDps, ActionId.TimelessSpite) }));

    [Test]
    public void LeavingNetherwrathToSomeoneElseDies()
        => Assert.That(FirstOnes(MeleeDpsA, On(150f, Start), new Vector2(15f, 0f)), Has.Some.EqualTo((MeleeDpsA, ActionId.TimelessSpite)));

    // -- Where the real fight has only somebody else die, or nobody --

    [Test]
    public void TakingTheBossToWhereSomeoneStandsKillsBoth()
        => Assert.That(FirstOnes(OffTank, On(117.3f, Start), new Vector2(-17.8f, 6.4f)), Is.EquivalentTo(new[] { (MainTank, ActionId.FirefallSplash), (MeleeDpsB, ActionId.FirefallSplash), (OffTank, ActionId.FirefallSplash) }));

    [Test]
    public void ALineThroughSomeoneFarAwayKillsBoth()
        => Assert.That(FirstOnes(MeleeDpsA, On(118f, Start), new Vector2(-5.6f, 7.1f)), Is.EquivalentTo(new[] { (ShieldHealer, ActionId.ScaldingWaves), (MeleeDpsA, ActionId.ScaldingWaves) }));

    // It leaves one of the four lines to somebody whose defamation comes right after.
    [Test]
    public void StayingAwayFromTheLinesDies()
        => Replication(MeleeDpsA).TeleportAt(On(118f, Start), new Vector2(8f, -17.3f)).ShouldKill(ActionId.ScaldingWaves, MeleeDpsA).ShouldKillSomeone(ActionId.ManaBurst);

    [Test]
    public void BeingInNoneOfTheStacksDies()
        => Replication(CasterDps).TeleportAt(On(124.6f, Start), new Vector2(15f, 0f)).ShouldKill(ActionId.HeavySlam, CasterDps).ShouldKillNoOneElse();

    [Test]
    public void BeingInTheWrongStackIsFineWhileTheirsHasThree()
        => Watch(Na, Pin, 126.5f, _ => { }, CasterDps, new Takeover(On(124.8f, Start), new Vector2(-7.3f, -5.2f)));

    [Test]
    public void BeingInTheWrongStackDiesOnceTheirsComesUpShort()
        => Replication(CasterDps).TeleportAt(On(124.8f, Start), new Vector2(-7.3f, -5.2f)).MoveBotAt(On(125.05f, Start), ShieldHealer, new Vector2(15f, 0f)).ShouldKill(ActionId.HeavySlam, CasterDps, MainTank, MeleeDpsB);

    [Test]
    public void BeingInNoneOfTheRepeatedStacksDies()
        => Replication(CasterDps).TeleportAt(On(153.9f, Start), new Vector2(-14f, -2f)).ShouldKill(ActionId.HeavySlamReenacted, CasterDps).ShouldKillNoOneElse();

    // The others bleed.
    [Test]
    public void LeavingARepeatedStackToNobodyDies()
        => Assert.That(FirstOnes(CasterDps, Na, On(154.25f, Start), p =>
        {
            if (!p.Crossed(On(154.25f, Start))) return;
            foreach (var role in PerRole.All) p.Member(role)!.SetPosition(new Vector3(15f, 0f, 0f));
        }), Is.EqualTo(new[] { (CasterDps, ActionId.HeavySlamReenacted) }));

    [Test]
    public void ARepeatedLineThroughSomeoneElseKillsBoth()
        => Assert.That(FirstOnes(MeleeDpsA, On(158.1f, Start), p => Vector2.Lerp(new Vector2(-14f, 0f), At(p, CasterDps), 0.7f)), Is.SupersetOf(new[] { (CasterDps, ActionId.ScaldingWavesReenacted), (MeleeDpsA, ActionId.ScaldingWavesReenacted) }));

    // Everyone's place goes by where he has landed, so the copies' cones reach them.
    [Test]
    public void TakingTheBossTooFarKillsThemOnceItReachesTheOthers()
        => Assert.That(FirstOnes(OffTank, On(112f, Start), On(117.6f, Start), _ => new Vector2(-5.5f, 0f)), Has.Some.EqualTo((OffTank, ActionId.HemorrhagicProjectionReenacted)).And.Some.Not.EqualTo((OffTank, ActionId.HemorrhagicProjectionReenacted)));

    // Somebody else has it then, and the two copies do the wrong things.
    [Test]
    public void WhoeverMissedTheirTetherIsAmongTheFirstToDieOfIt([Values(Na, Eu, Jp)] int strat, [ValueSource(typeof(PerRole), nameof(PerRole.All))] PartyRole player)
    {
        var first = FirstOnes(player, On(104f, Start), On(111.5f, Start), _ => StandsStill(player), strat);
        Assert.That(first, Is.Empty.Or.Some.Matches<(PartyRole Role, uint? Action)>(d => d.Role == player));
    }

    [Test]
    public void StandingInARepeatedConeDies()
        => Replication(PhysRangedDps).TeleportAt(On(150.5f, Start), new Vector2(0f, -4f)).ShouldKill(ActionId.HemorrhagicProjectionReenacted, PhysRangedDps);

    [Test]
    public void StandingInARepeatedBurstDies()
        => Replication(PhysRangedDps).TeleportAt(On(154f, Start), new Vector2(0f, 0f)).ShouldKill(ActionId.ManaBurstReenacted, PhysRangedDps);

    [Test]
    public void TakingARepeatedSlamAfterNetherwrathDies()
        => Replication(MeleeDpsA).TeleportAt(On(154.2f, Start), new Vector2(-9.9f, 9.9f)).ShouldKill(ActionId.HeavySlamReenacted, MeleeDpsA).ShouldKillNoOneElse();

    [Test]
    public void StandingWhereHeLandedOnceMoreDies()
        => Replication(PhysRangedDps).TeleportAt(On(156.7f, Start), new Vector2(-14f, 0f)).ShouldKill(ActionId.FirefallSplashReenacted, PhysRangedDps);

    [Test]
    public void SomeoneWhoStandsStillLeavesNoTetherBehind([Values(Na, Eu, Jp)] int strat, [ValueSource(typeof(PerRole), nameof(PerRole.All))] PartyRole player)
    {
        List<SimCharacter> holders = [];
        Watch(strat, Pin, 111.4f, p =>
        {
            if (p.Crossed(On(111.3f, Start))) holders = TethersOf(p.World, TetherId.HemorrhagicProjection, TetherId.ManaBurst, TetherId.HeavySlam, TetherId.FirefallSplash).Select(t => t.B!).ToList();
        }, player, new Takeover(On(103.3f, Start), null));
        Assert.That(holders, Has.Count.EqualTo(7).And.Unique);
    }

    [Test]
    public void SomeoneElseDoesWhatWhoeverStoodStillShouldHave([Values(Na, Eu, Jp)] int strat, [ValueSource(typeof(PerRole), nameof(PerRole.All))] PartyRole player)
    {
        var place = Direction.All[Array.IndexOf(FromNorth, player)].Apply(new Vector3(0f, 0f, -6.4f));
        Watch(strat, Pin, 148.7f, Astray.Walk(player, On(104f, Start), On(111.5f, Start), _ => new Vector2(place.X, place.Z)), player, new Takeover(On(103f, Start), null));
    }

    [Test]
    public void NoTetherFlickersBetweenTwoPlayers([Values(Na, Eu, Jp)] int strat, [Values(1, 2, 3, 4)] int seed)
    {
        var had = new Dictionary<SimCharacter, (SimCharacter Now, SimCharacter? Before, float Since)>();
        var flickers = new List<string>();
        Watch(strat, _ => { }, 111.4f, p =>
        {
            foreach (var tether in TethersOf(p.World, TetherId.HemorrhagicProjection, TetherId.ManaBurst, TetherId.HeavySlam, TetherId.FirefallSplash))
            {
                if (had.TryGetValue(tether.A!, out var last) && last.Now == tether.B) continue;
                if (last.Before == tether.B && p.Time - last.Since < 0.1f) flickers.Add($"{PerRole.All.First(r => p.Member(r) == tether.B)} at {p.Time - On(0f, Start):F2}");
                had[tether.A!] = (tether.B!, last.Now, p.Time);
            }
        }, seed: seed);
        Assert.Multiple(() =>
        {
            Assert.That(had, Has.Count.EqualTo(7));
            Assert.That(flickers, Is.Empty);
        });
    }

    [Test]
    public void ATetherStaysWithWhoeverHasItAtTheEnd()
    {
        SimCharacter? caster = null, before = null, after = null;
        Watch(Na, Pin, 112f, p =>
        {
            SimCharacter? Boss(params ushort[] ids) => TethersOf(p.World, ids).FirstOrDefault(t => t.A is SimEnemy { BNpcBaseId: BNpcBaseId.LindwurmII })?.B;
            if (p.Crossed(On(111.4f, Start))) (caster = p.Member(CasterDps)!).SetPosition(Boss(TetherId.FirefallSplash)!.Position / 2f);
            if (p.Crossed(On(111.43f, Start))) before = Boss(TetherId.FirefallSplash);
            if (p.Crossed(On(111.6f, Start))) after = Boss(TetherId.Locked);
        });
        Assert.Multiple(() =>
        {
            Assert.That(before, Is.Not.Null.And.SameAs(caster));
            Assert.That(after, Is.SameAs(before));
        });
    }

    [Test]
    public void EveryUnderstudyLooksLikeWhoeverHasItsPlace([Values(Na, Eu, Jp)] int strat)
    {
        var seen = 0;
        Watch(strat, Pin, 94f, p =>
        {
            if (p.Crossed(On(80f, Start)))
                foreach (var role in PerRole.All)
                {
                    var player = ((FakeBattleCharas)Natives.BattleCharas).Find(p.Member(role)!.EntityId)!;
                    player.Appearance = player.Appearance! with { Extras = new AppearanceExtras([1, (byte)role], [(ushort)role, 0], HatHidden: true, VisorToggled: role < MeleeDpsA) };
                }
            if (!p.Crossed(On(93.5f, Start))) return;
            for (var i = 0; i < 8; i++)
            {
                var place = Direction.All[i].Apply(new Vector3(0f, 0f, -14f));
                var looks = Enemies(p.World, BNpcBaseId.Understudy).Where(e => Vector3.Distance(e.Position, place) < 0.1f && e.Placement().IsLookingAt(Vector3.Zero)).Select(e => e.FullAppearance).ToList();
                if (looks.Contains(p.Member(FromNorth[i])!.FullAppearance)) seen++;
            }
        });
        Assert.That(seen, Is.EqualTo(8));
    }

    // His dragon is on the same model: only the clones' own look leaves it out.
    [Test]
    public void NoClonePassesForTheBoss()
    {
        List<byte?> clones = [];
        Watch(Na, Pin, 103f, p =>
        {
            if (p.Crossed(On(102.5f, Start))) clones = Enemies(p.World, BNpcBaseId.Lindschrat).Select(e => e.SpawnConfig.InitialModeAttributeFlags).ToList();
        });
        Assert.That(clones, Has.Count.EqualTo(6).And.All.EqualTo(0x10));
    }

    [Test]
    public void OnlyTheBossStandsReadyToFight([Values(90f, 103f)] float at)
    {
        var ready = new Dictionary<uint, bool>();
        Watch(Na, Pin, at + 1.5f, p =>
        {
            if (!p.Crossed(On(at + 1f, Start))) return;
            foreach (var id in new[] { BNpcBaseId.LindwurmII, BNpcBaseId.Understudy, BNpcBaseId.Lindschrat, BNpcBaseId.Luzzelwurm })
                ready[id] = Enemies(p.World, id).Any(e => ((FakeBattleCharas)Natives.BattleCharas).Find(e.EntityId)!.InCombat);
        });
        Assert.That(ready.Where(r => r.Value).Select(r => r.Key), Is.EqualTo(new[] { BNpcBaseId.LindwurmII }));
    }

    [Test]
    public void TheWurmComesOutOfTheBossTheWayHeFaces([Values(1, 2, 3)] int seed)
    {
        (Placement Wurm, Placement Boss)? seen = null;
        Watch(Na, _ => { }, 96f, p =>
        {
            if (p.Crossed(On(95.15f, Start))) seen = (Enemies(p.World, BNpcBaseId.Luzzelwurm)[0].Placement(), Enemies(p.World, BNpcBaseId.LindwurmII).Single().Placement());
        }, seed: seed);
        Assert.Multiple(() =>
        {
            Assert.That(Vector3.Distance(seen!.Value.Wurm.Position, seen.Value.Boss.Position), Is.LessThan(0.3f));
            Assert.That(MathF.IEEERemainder(seen.Value.Wurm.Rotation - seen.Value.Boss.Rotation, MathF.Tau), Is.Zero.Within(0.02f));
        });
    }

    [Test]
    public void TheClonesStandInARing()
    {
        List<Vector3> at = [];
        Watch(Na, Pin, 103f, p =>
        {
            if (p.Crossed(On(102.5f, Start))) at = Enemies(p.World, BNpcBaseId.Lindschrat).Select(e => e.Position).Where(e => e.Length() > 1f).ToList();
        });
        var ring = Enumerable.Range(0, 6).Select(i => new Vector3(10f * MathF.Sin(i * MathF.PI / 3f), 0f, -10f * MathF.Cos(i * MathF.PI / 3f)));
        Assert.That(ring.All(place => at.Any(a => Vector3.Distance(a, place) < 0.05f)), Is.True, string.Join(' ', at));
    }

    [Test]
    public void HeLandsOnWhoeverHasHisTetherAndStaysThereFacingHisTank([Values(Na, Eu, Jp)] int strat)
    {
        Vector3 holder = default;
        List<(Vector3 At, bool FacesHisTank)> boss = [];
        Watch(strat, _ => { }, 152f, p =>
        {
            var him = Enemies(p.World, BNpcBaseId.LindwurmII).Single();
            if (p.Crossed(On(117.4f, Start))) holder = TethersOf(p.World, TetherId.Locked).Single(t => t.A == him).B!.Position;
            foreach (var time in new[] { 118.6f, 123.5f, 135f, 143f, 151.8f })
                if (p.Crossed(On(time, Start))) boss.Add((him.Position, time < 119f || him.Placement().IsLookingAt(p.Member(MainTank)!.Position)));
        });
        Assert.Multiple(() =>
        {
            Assert.That(boss, Has.Count.EqualTo(5));
            Assert.That(boss.Select(b => Vector3.Distance(b.At, holder)), Is.All.LessThan(0.3f));
            Assert.That(boss.Select(b => b.FacesHisTank), Is.All.True);
        });
    }

    [Test]
    public void AfterwardsHeWalksAfterHisTank([Values(Na, Eu, Jp)] int strat)
    {
        var (near, stood) = (0f, 0f);
        Watch(strat, _ => { }, End, p =>
        {
            var him = Enemies(p.World, BNpcBaseId.LindwurmII).Single();
            if (p.Crossed(On(151.8f, Start))) stood = him.Position.Length();
            if (p.Crossed(On(152.5f, Start))) p.Member(MainTank)!.SetPosition(him.Position * -1f);
            if (p.Crossed(On(152.5f, Start) + 2.5f)) near = Vector3.Distance(him.Position, p.Member(MainTank)!.Position);
        }, clean: false);
        Assert.Multiple(() =>
        {
            Assert.That(stood, Is.GreaterThan(9f));
            Assert.That(near, Is.LessThan(9f));
        });
    }

    [Test]
    public void ThePlacesTakeTheirTurnsWithWhatTheirPlayersHad([Values(Na, Eu, Jp)] int strat)
    {
        Direction[][] turns = [[Direction.N, Direction.S], [Direction.NE, Direction.SW], [Direction.E, Direction.W], [Direction.SE, Direction.NW]];
        float[] starts = [148.86f, 152.84f, 156.85f, 160.86f];
        var hadWhat = new Dictionary<PartyRole, ushort>();
        List<(float At, uint Action, Vector2 From)> uses = [];
        Watch(strat, Pin, End, p =>
        {
            if (!p.Crossed(On(111.4f, Start))) return;
            foreach (var tether in TethersOf(p.World, TetherId.HemorrhagicProjection, TetherId.ManaBurst, TetherId.HeavySlam, TetherId.FirefallSplash))
                hadWhat[PerRole.All.Single(r => p.Member(r) == tether.B)] = tether.TetherId;
        }, finished: list => uses = list);
        Assert.Multiple(() =>
        {
            Assert.That(hadWhat, Has.Count.EqualTo(7));
            for (var turn = 0; turn < 4; turn++)
                foreach (var place in turns[turn])
                {
                    var action = hadWhat.GetValueOrDefault(FromNorth[Direction.All.ToList().IndexOf(place)]) switch
                    {
                        TetherId.HemorrhagicProjection => ActionId.GrotesquerieReenacted,
                        TetherId.HeavySlam => ActionId.HeavySlamReenactedCast,
                        TetherId.FirefallSplash => ActionId.FirefallSplashReenacted,
                        _ => ActionId.ManaBurstReenactedCast,
                    };
                    var from = place.Apply(new Vector3(0f, 0f, -10f));
                    Assert.That(uses.Where(u => u.Action == action && Vector2.Distance(u.From, new Vector2(from.X, from.Z)) < 0.05f).Select(u => u.At), Is.EqualTo(new[] { starts[turn] }).Within(0.03f), $"{place}");
                }
        });
    }

    [Test]
    public void ASlamNobodyTakesHitsEveryone()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Impact(129.3f, p =>
            {
                if (p.Crossed(On(124.5f, Start))) p.Member(MainTank)!.Die(ActionId.HeavySlam);
            }), Is.EqualTo(new[] { 129.1f }).Within(0.06f));
            Assert.That(Impact(158.6f, p =>
            {
                if (!p.Crossed(On(154.25f, Start))) return;
                foreach (var role in PerRole.All) p.Member(role)!.SetPosition(new Vector3(15f, 0f, 0f));
            }), Is.EqualTo(new[] { 156.38f }).Within(0.06f));
        });

        static List<float> Impact(float until, Action<ScenarioProbe> change)
        {
            List<float> at = [];
            Watch(Na, Pin, until, change, clean: false, finished: uses => at = uses.Where(u => u.Action == ActionId.UnmitigatedImpact).Select(u => u.At).ToList());
            return at;
        }
    }

    [Test]
    public void ASlamNobodyTakesLeavesEveryoneBleeding()
    {
        List<float> bleeding = [];
        Watch(Na, Pin, 129.95f, p =>
        {
            if (p.Crossed(On(125f, Start))) p.Member(MainTank)!.Die(ActionId.HeavySlam);
            if (p.Crossed(On(129.9f, Start))) bleeding = PerRole.All.Where(r => r != MainTank).Select(r => p.Member(r)!.FindStatus(StatusId.SustainedDamage)?.RemainingTime ?? 0f).ToList();
        }, clean: false);
        Assert.That(bleeding, Has.Count.EqualTo(7).And.All.InRange(14f, 15f));
    }

    [Test]
    public void NobodyRunsBehindHimOnceMoreAfterTheKick([Values(Na, Eu, Jp)] int strat, [Values(1, 2, 3)] int seed)
    {
        var from = new Dictionary<PartyRole, Vector3>();
        var last = new Dictionary<PartyRole, Vector3>();
        var ran = PerRole.All.ToDictionary(r => r, _ => 0f);
        Watch(strat, _ => { }, 137.5f, p =>
        {
            if (p.Time < On(130.6f, Start)) return;
            foreach (var role in PerRole.All)
            {
                var at = p.Member(role)!.Position;
                from.TryAdd(role, at);
                ran[role] += Vector3.Distance(last.GetValueOrDefault(role, at), at);
                last[role] = at;
            }
        }, seed: seed);
        Assert.That(PerRole.All.Where(r => ran[r] > Vector3.Distance(from[r], last[r]) + 1f), Is.Empty);
    }

    [Test]
    public void EveryoneIsOnTheirWayOnceItIsOver([Values(Na, Eu, Jp)] int strat, [Values(1, 2, 3)] int seed)
    {
        var stood = new Dictionary<PartyRole, Vector3>();
        var still = new List<PartyRole>();
        Watch(strat, _ => { }, 166.5f, p =>
        {
            if (p.Crossed(On(162.7f, Start))) foreach (var role in PerRole.All) stood[role] = p.Member(role)!.Position;
            if (p.Crossed(On(166.4f, Start))) still.AddRange(PerRole.All.Where(r => Vector3.Distance(p.Member(r)!.Position, stood[r]) < 0.5f));
        }, seed: seed);
        Assert.That(still, Is.Empty);
    }

    [Test]
    public void ADeathSaysWhatWentWrong()
    {
        Assert.Multiple(() =>
        {
            Says(ActionId.ScaldingWaves, RegenHealer, On(117.9f, Start), new Vector2(-19.2f, -3.1f), "stood in the line at someone else");
            Says(ActionId.ManaBurst, CasterDps, On(119.3f, Start), new Vector2(8f, 16f), "was hit right after another hit");
            Says(ActionId.ManaBurst, CasterDps, On(119f, Start), new Vector2(12.2f, 0f), "wasn't the farthest from the boss, so the third defamation went to someone else");
            Says(ActionId.HemorrhagicProjectionReenacted, PhysRangedDps, On(150.5f, Start), new Vector2(0f, -4f), "stood in front of a player clone doing a cone");
            Says(ActionId.ManaBurstReenacted, PhysRangedDps, On(154f, Start), new Vector2(0f, 0f), "too close to a player clone doing a defamation");
            Says(ActionId.FirefallSplashReenacted, PhysRangedDps, On(156.7f, Start), new Vector2(-14f, 0f), "stood where a boss clone landed");
        });

        static void Says(uint action, PartyRole player, float at, Vector2 to, string why)
            => Assert.That(Deaths(player, new Takeover(at, to)).Where(d => d.Role == player && d.ActionId == action).Select(d => d.Cause), Has.One.Contains(why), $"{action}");
    }

    [Test]
    public void EveryHitComesWhenItShould([Values(Na, Eu, Jp)] int strat)
    {
        List<(float At, uint Action, Vector2 From)> uses = [];
        Watch(strat, Pin, End, _ => { }, finished: list => uses = list);
        Assert.Multiple(() =>
        {
            Check(ActionId.FirefallSplash, 117.48f, 1);
            Check(ActionId.ScaldingWaves, 118.11f, 4);
            Check(ActionId.ManaBurst, 119.58f, 3);
            Check(ActionId.HeavySlam, 125.07f, 2);
            Check(ActionId.HemorrhagicProjectionClone, 126.89f, 2);
            Check(ActionId.SnakingKick, 130.54f, 1);
            Check(ActionId.TimelessSpite, 150.19f, 2);
        });

        void Check(uint action, float at, int times)
            => Assert.That(uses.Where(u => u.Action == action).Select(u => u.At), Is.EqualTo(Enumerable.Repeat(at, times)).Within(0.06f), $"{action}");
    }

    private static Vector2 StandsStill(PartyRole player) => Flat(Direction.All[Array.IndexOf(FromNorth, player)].Apply(new Vector3(0f, 0f, -6.4f)));

    private static Vector2 Flat(Vector3 at) => new(at.X, at.Z);

    private static Vector2 At(ScenarioProbe p, PartyRole role) => Flat(p.Member(role)!.Position);

    private static IReadOnlyList<(PartyRole Role, uint? Action)> FirstOnes(PartyRole player, float at, Vector2 to) => FirstOnes(player, at, _ => to);

    // Stays there from then on.
    private static IReadOnlyList<(PartyRole Role, uint? Action)> FirstOnes(PartyRole player, float at, Func<ScenarioProbe, Vector2> to)
        => FirstOnes(player, Na, at, p => { if (p.Crossed(at) && to(p) is var there) p.Member(player)!.SetPosition(new Vector3(there.X, 0f, there.Y)); });

    // Walks there, and goes on with the strat afterwards.
    private static IReadOnlyList<(PartyRole Role, uint? Action)> FirstOnes(PartyRole player, float from, float until, Func<Vector2, Vector2> to, int strat = Na)
        => FirstOnes(player, strat, from - 1f, Astray.Walk(player, from, until, to));

    private static IReadOnlyList<(PartyRole Role, uint? Action)> FirstOnes(PartyRole player, int strat, float at, Action<ScenarioProbe> moves)
    {
        var deaths = ScenarioRun.Execute(Fight(Start), strat, 1, new ScenarioRunOptions
        {
            Start = StartAt(Start), Overrides = o => Pin((RollPins)o), PlayerRole = player, PacketSpawnFrames = (10, 10), Takeovers = [new Takeover(at, null)], Probe = moves, WriteArtifactsOnFailure = false,
        }).Deaths;
        return deaths.Where(d => d.Time < deaths[0].Time + 0.05f).Select(d => (d.Role, d.ActionId)).ToList();
    }

    private static List<SimTether> TethersOf(SimWorld world, params ushort[] ids) => world.Children.OfType<SimTether>().Where(t => t is { IsActive: true, B: not null } && ids.Contains(t.TetherId)).ToList();

    private static List<SimEnemy> Enemies(SimWorld world, uint baseId) => world.Children.OfType<SimEnemy>().Where(e => e.BNpcBaseId == baseId).ToList();

    private static IReadOnlyList<Death> Deaths(PartyRole player, Takeover takeover) => ScenarioRun.Execute(Fight(Start), Na, 1, new ScenarioRunOptions
    {
        Start = StartAt(Start), Overrides = o => Pin((RollPins)o), PlayerRole = player, PacketSpawnFrames = (10, 10), Takeovers = [takeover], WriteArtifactsOnFailure = false,
    }).Deaths;

    private static void Watch(int strat, Action<RollPins> pin, float until, Action<ScenarioProbe> look, PartyRole? player = null, Takeover? takeover = null, bool clean = true, bool god = false, int seed = 1,
        Action<List<(float At, uint Action, Vector2 From)>>? finished = null)
    {
        static float Number(string s) => float.Parse(s, CultureInfo.InvariantCulture);
        var run = ScenarioRun.Execute(Fight(Start), strat, seed, new ScenarioRunOptions
        {
            Start = StartAt(Start), StopAt = On(until, Start), Overrides = o => pin((RollPins)o), Probe = look, PlayerRole = player, PacketSpawnFrames = (10, 10),
            Takeovers = takeover is null ? [] : [takeover], WriteArtifactsOnFailure = false, GodMode = god,
            Finished = fake => finished?.Invoke(fake.Timeline.Given.Where(g => g.Row["kind"] == "ability")
                .Select(g => (Number(g.Row["t"]) - On(0f, Start), uint.Parse(g.Row["id"]), new Vector2(Number(g.Row["x"]) - 100f, Number(g.Row["z"]) - 100f))).ToList()),
        });
        if (clean) Assert.That(run.Passed, Is.True, run.ToString());
        else Assert.That(run.Failure, Is.Null);
    }
}
