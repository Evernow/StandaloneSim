using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;
using AnoMech.Scenarios.M12s;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.M12s.M12sConstants;
using static AnoMech.Tests.M12sPull;

namespace AnoMech.Tests;

// Pinned for the mistakes: he coils up with his head in the north, so the gap goes west, south, east, north, west,
// south, east; the first blob is the northeast one; the supports have alpha. MT and M1 are first in line, OT and M2
// second, RH and R third, SH and C fourth.
public class M12sAct2Tests
{
    private const M12sPart Start = M12sPart.Act2;
    private static readonly PartyRole[][] Pairs = [[MainTank, MeleeDpsA], [OffTank, MeleeDpsB], [RegenHealer, PhysRangedDps], [ShieldHealer, CasterDps]];

    private static void Pin(RollPins o) => Pin(o, Direction.N, Direction.NE, RoleGroup.Supports, shift: 0);

    private static void Pin(RollPins o, Direction head, Direction firstBlob, RoleGroup alphas, int shift)
    {
        o.Pin(M12sRolls.CruelCoilFrom, head);
        o.Pin(M12sRolls.FirstBlob, firstBlob);
        o.Pin(M12sRolls.Alphas, alphas);
        for (var pair = 0; pair < 4; pair++)
            foreach (var role in Pairs[pair]) o.Pin(M12sRolls.LineNumbers, role, (pair + shift) % 4 + 1);
    }

    private static NegativeRun<M12sScenario> Coil(PartyRole player) => From(Start, player, Pin);

    // A bot moved once walks on to its own next place.
    private static NegativeRun<M12sScenario> Held(NegativeRun<M12sScenario> run, PartyRole role, float from, float to, Vector3 place)
    {
        for (var at = from; at < to; at += 0.1f) run.At(On(at, Start), p => p.Member(role)!.SetPosition(place));
        return run;
    }

    [Test]
    public void EveryoneLives([Values(Na, Eu, Jp)] int strat) => Clears(strat, Start, 190f);

    [Test]
    public void EveryLayoutIsCleared([Values(Na, Eu, Jp)] int strat, [Values("N", "E", "S", "W")] string head)
        => Clears(strat, Start, 168f,
            from blob in Direction.Intercardinal
            from alphas in new[] { RoleGroup.Supports, RoleGroup.Dps }
            select (Action<RollPins>)(o =>
            {
                o.Pin(M12sRolls.CruelCoilFrom, Direction.Cardinal.Single(d => d.Name() == head));
                o.Pin(M12sRolls.FirstBlob, blob);
                o.Pin(M12sRolls.Alphas, alphas);
            }));

    [Test]
    public void EverySeatClearsEveryNumber([Values(Na, Eu, Jp)] int strat)
        => Clears(strat, Start, 168f,
            from shift in Enumerable.Range(0, 4)
            from alphas in new[] { RoleGroup.Supports, RoleGroup.Dps }
            select (Action<RollPins>)(o => Pin(o, Direction.W, Direction.SW, alphas, shift)));

    [Test]
    public void StandingInASpotlightDies()
        => Coil(CasterDps).TeleportAt(On(117f, Start), new Vector2(3f, -3f)).ShouldKill(ActionId.PhagocyteSpotlightAct2, CasterDps).ShouldKillNoOneElse();

    [Test]
    public void StandingInTheRingAsItTurnsDies()
        => Coil(CasterDps).TeleportAt(On(133f, Start), new Vector2(-11f, 0f)).ShouldKill(ActionId.SkinsplitterRing, CasterDps).ShouldKillNoOneElse();

    [Test]
    public void StayingInWithTheAlphaOfAChainDies()
        => Coil(MainTank).FreezeAt(On(136f, Start)).ShouldKill(ActionId.DramaticLysisChainRing, MainTank);

    [Test]
    public void StayingInTheMiddleWithTheBetaOfAChainDies()
        => Coil(MeleeDpsA).FreezeAt(On(136f, Start)).ShouldKill(ActionId.DramaticLysisChainRing, MeleeDpsA);

    [Test]
    public void StandingNextToABreakingChainDies()
        => Coil(CasterDps).TeleportAt(On(138.8f, Start), new Vector2(1f, -6f)).ShouldKill(ActionId.DramaticLysisChain, CasterDps);

    [Test]
    public void AnEmptyBlobTowerKillsItsSoakerAndThePairThatJustBroke()
        => Coil(RegenHealer).FreezeAt(On(130f, Start)).ShouldKill(ActionId.UnmitigatedExplosionTower, RegenHealer, MainTank, MeleeDpsA);

    [Test]
    public void AnEmptyChainTowerKillsItsSoakerAndThePairsThatJustBroke()
        => Coil(PhysRangedDps).FreezeAt(On(138f, Start)).Seed(3).ShouldKill(ActionId.UnmitigatedExplosionTower, PhysRangedDps, MainTank, MeleeDpsA, OffTank, MeleeDpsB);

    [Test]
    public void StayingInTheTowerOfYourOwnChainDies()
        => Coil(MeleeDpsA).FreezeAt(On(140f, Start)).Seed(3).ShouldKill(ActionId.RoilingMassBeta, MeleeDpsA).ShouldKillNoOneElse();

    [Test]
    public void ASecondTowerDies()
        => Coil(RegenHealer).TeleportAt(On(146.4f, Start), new Vector2(-4f, 4f)).ShouldKill(ActionId.RoilingMassAlpha, RegenHealer);

    [Test]
    public void WhoeverWasntInTheMiddleAsTheirChainAppearedDiesForItAlone()
        => Coil(PhysRangedDps).StrayFrom(On(146f, Start), On(147.4f, Start), _ => new Vector2(6f, 0f)).ShouldKill(ActionId.DramaticLysisChainRing, PhysRangedDps).ShouldKillNoOneElse();

    [Test]
    public void ABetaWhoGoesOutWithTheirAlphaDiesForItAlone()
        => Coil(MeleeDpsA).StrayFrom(On(136.7f, Start), On(143f, Start), _ => new Vector2(0f, 14f)).ShouldKill(ActionId.DramaticLysisChainRing, MeleeDpsA).ShouldKillNoOneElse();

    // RH stands at the first blob, where they belong.
    [Test]
    public void ABetaWhoBreaksTheirChainNextToSomebodyDiesForIt()
        => Coil(MeleeDpsA).StrayFrom(On(137f, Start), On(141f, Start), _ => new Vector2(4.2f, -6.8f)).ShouldKill(ActionId.DramaticLysisChain, MeleeDpsA);

    [Test]
    public void LeavingTheirBlobTowerToSomebodyElseKillsThem()
        => Coil(RegenHealer).FreezeAt(On(130f, Start)).At(On(141.9f, Start), p => p.Member(CasterDps)!.SetPosition(new Vector3(4f, 0f, -4f))).ShouldKill(ActionId.RoilingMassAlpha, RegenHealer);

    [Test]
    public void LeavingTheirChainTowerToSomebodyElseKillsThem()
        => Held(Coil(PhysRangedDps).FreezeAt(On(138f, Start)), CasterDps, 142.2f, 145f, new Vector3(0f, 0f, -7.5f)).ShouldKill(ActionId.RoilingMassBeta, PhysRangedDps);

    // The alpha at the wall, the beta out by the gap: the chain breaks, but nobody gets to its tower.
    [Test]
    public void ATowerOutsideTheCoilIsntItsSoakersFault()
        => Held(Coil(MeleeDpsA).FreezeAt(On(136f, Start)), MainTank, 137.2f, 144f, new Vector3(0f, 0f, -7.5f))
            .At(On(137.2f, Start), p => p.Member(MeleeDpsA)!.SetPosition(new Vector3(0f, 0f, 14.5f)))
            .At(On(139f, Start), p => p.Member(MeleeDpsA)!.SetPosition(new Vector3(9f, 0f, 12f)))
            .ShouldKill(ActionId.UnmitigatedExplosionTower, MeleeDpsA, MainTank);

    [Test]
    public void StillInTheCoilAtConstrictorDies()
        => Coil(CasterDps).TeleportAt(On(163f, Start), new Vector2(1f, 1f)).ShouldKill(ActionId.ConstrictorHits, CasterDps).ShouldKillNoOneElse();

    [Test]
    public void TheCoilPullsYouInAndHoldsYou()
    {
        Vector3? before = null, after = null;
        var held = false;
        Watch(1, p =>
        {
            if (Crossed(p, 125.6f)) before = p.Member(MeleeDpsA)!.Position;
            if (Crossed(p, 126.8f)) (after, held) = (p.Member(MeleeDpsA)!.Position, p.Member(MeleeDpsA)!.HasStatus(StatusId.Bind));
            if (Crossed(p, 130.8f)) held &= !p.Member(MeleeDpsA)!.HasStatus(StatusId.Bind);
        }, new Takeover(On(124f, Start), new Vector2(6f, -5f)), player: MeleeDpsA);
        Assert.Multiple(() =>
        {
            Assert.That(before!.Value.Length(), Is.GreaterThan(7f));
            Assert.That(after!.Value.Length(), Is.LessThan(0.1f));
            Assert.That(held, "bound from then until 130.7");
        });
    }

    // 0 is south, a quarter more is east.
    [TestCase("N", new[] { 180f, -90f, 0f, 90f, 180f, -90f, 0f, 90f })]
    [TestCase("E", new[] { 90f, 180f, -90f, 0f, 90f, 180f, -90f, 0f })]
    [TestCase("S", new[] { 0f, 90f, 180f, -90f, 0f, 90f, 180f, -90f })]
    [TestCase("W", new[] { -90f, 0f, 90f, 180f, -90f, 0f, 90f, 180f })]
    public void HisHeadGoesRoundCounterClockwiseWithTheGap(string head, float[] facings)
    {
        float[] opens = [129.3f, 132.17f, 137.14f, 142.1f, 147.06f, 152.04f, 156.99f, 161.94f];
        var seen = new List<(Vector3 At, float Facing)>();
        (Vector3 At, float Facing)? back = null;
        var shown = Watch(1, p =>
        {
            if (p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.Lindwurm) is not { } boss) return;
            foreach (var at in opens)
                if (Crossed(p, at + 0.1f)) seen.Add((boss.Position, float.RadiansToDegrees(boss.Rotation)));
            if (Crossed(p, 170f)) back = (boss.Position, boss.Rotation);
        }, pin: o => o.Pin(M12sRolls.CruelCoilFrom, Direction.Cardinal.Single(d => d.Name() == head)));
        string Open(float facing) => (MathF.Round(facing) switch { 0f => 6, 90f => 4, -90f => 8, _ => 2 }).ToString();
        var walls = Enumerable.Range(2, 9).SelectMany(slot => shown.Of("map_effect", (uint)slot)).Where(r => r["detail"].Contains("flags=0x10001")).OrderBy(ShownRun.Time)
            .Select(r => (Slot: r["id"], At: ShownRun.Time(r) - On(0f, Start))).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(seen, Has.Count.EqualTo(8));
            Assert.That(seen.Select(s => s.At.Length()), Is.All.LessThan(0.01f));
            Assert.That(seen.Zip(facings, (s, f) => MathF.Abs(MathF.IEEERemainder(s.Facing - f, 360f))), Is.All.LessThan(0.5f));
            Assert.That(back!.Value.At, Is.EqualTo(new Vector3(0f, 0f, -15f)));
            Assert.That(back.Value.Facing, Is.Zero.Within(0.01f));
            Assert.That(walls.Select(w => w.Slot), Is.EqualTo(facings.Skip(1).SelectMany(f => new[] { "10", Open(f) })), "shut, then open at his head");
            Assert.That(walls.Where((_, i) => i % 2 == 1).Select(w => w.At), Is.EqualTo(opens.Skip(1)).Within(0.05f));
        });
    }

    [Test]
    public void NobodyWalksThroughTheCoil([Range(1, 8)] int seed)
    {
        float[] opens = [132.17f, 137.14f, 142.1f, 147.06f, 152.04f, 156.99f, 161.94f];
        var through = new List<string>();
        var went = new HashSet<PartyRole>();
        Watch(seed, p =>
        {
            var time = p.Time - On(0f, Start);
            if (time < 130.7f || time > 166.3f || p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.Lindwurm) is not { } boss) return;
            foreach (var role in PerRole.All)
            {
                var at = p.Member(role)!.Position;
                if (at.Length() is < 9.3f or > 13.3f) continue;
                went.Add(role);
                var (sin, cos) = MathF.SinCos(boss.Rotation);
                var (ahead, beside) = (at.X * sin + at.Z * cos, MathF.Abs(at.X * cos - at.Z * sin));
                var shut = opens.Any(o => time > o - 1.2f && time < o - 0.02f);
                if (ahead < 0f || beside > 3f || shut) through.Add($"{role} at {time:0.00}: {at}");
            }
        });
        Assert.Multiple(() =>
        {
            Assert.That(through, Is.Empty);
            Assert.That(went, Has.Count.EqualTo(8));
        });
    }

    [Test]
    public void AChainBreaksAfterTwentyYalmsAndLeavesATowerWhereItsBetaStood([Range(1, 6)] int seed)
    {
        var chained = new Dictionary<int, float>();
        var broke = new Dictionary<int, (float At, float Longer, Vector3 Beta)>();
        var towers = new List<Vector3>();
        Watch(seed, p =>
        {
            for (var pair = 0; pair < 4; pair++)
            {
                var (alpha, beta) = (p.Member(Pairs[pair][0])!, p.Member(Pairs[pair][1])!);
                var apart = Vector3.Distance(alpha.Position, beta.Position);
                if (alpha.HasStatus(StatusId.UnbreakableFleshAlpha) && beta.HasStatus(StatusId.UnbreakableFleshBeta)) chained.TryAdd(pair, apart);
                else if (chained.TryGetValue(pair, out var from)) broke.TryAdd(pair, (p.Time - On(136.6f + 5f * pair, Start), apart - from, beta.Position));
            }
            foreach (var vessel in p.World.Children.OfType<SimEnemy>().Where(e => e is { IsCasting: true, CastActionId: ActionId.RoilingMassBeta }))
                if (!towers.Contains(vessel.Position)) towers.Add(vessel.Position);
        }, pin: Pin);
        Assert.Multiple(() =>
        {
            Assert.That(broke, Has.Count.EqualTo(4));
            Assert.That(broke.Values.Select(b => b.Longer), Is.All.InRange(20.7f, 21.1f));
            Assert.That(broke.Values.Select(b => b.At), Is.All.InRange(2.1f, 3.7f));
            Assert.That(towers, Has.Count.EqualTo(4));
            Assert.That(towers.Zip(broke.OrderBy(b => b.Key), (t, b) => Vector3.Distance(t, b.Value.Beta)), Is.All.LessThan(0.3f));
        });
    }

    [Test]
    public void EveryoneSoaksOneTower([Range(1, 4)] int seed)
    {
        var shown = Watch(seed, _ => { }, pin: Pin);
        (uint Action, PartyRole[] By)[] towers = [(ActionId.RoilingMassAlpha, [RegenHealer, ShieldHealer, MainTank, OffTank]), (ActionId.RoilingMassBeta, [PhysRangedDps, CasterDps, MeleeDpsA, MeleeDpsB])];
        Assert.Multiple(() =>
        {
            foreach (var (action, by) in towers)
                Assert.That(shown.Of("ability", action).OrderBy(ShownRun.Time).Select(r => ShownRun.Hits(r).Single()), Is.EqualTo(by.Select(shown.IdOf)));
            Assert.That(shown.Of("ability", ActionId.RoilingMassAlpha).Select(r => ShownRun.Time(r) - On(0f, Start)).Order(), Is.EqualTo(new[] { 142.43f, 147.43f, 152.44f, 157.44f }).Within(0.08f));
        });
    }

    [Test]
    public void WhoeverOutlivesTheirPartnerKeepsTheChainAndLives()
    {
        var alive = false;
        var shown = Watch(1, p =>
        {
            if (Crossed(p, 138f)) p.Member(MainTank)!.Die(ActionId.LindwurmAutoAttack);
            if (Crossed(p, 142.8f)) alive = p.Member(MeleeDpsA)!.IsAlive() && p.Member(MeleeDpsA)!.HasStatus(StatusId.UnbreakableFleshBeta);
        }, pin: Pin, clears: false);
        var pulses = shown.Of("ability", ActionId.DramaticLysisChainRing).Where(r => ShownRun.Hits(r).Length > 0).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(alive);
            Assert.That(pulses.Select(ShownRun.Hits), Is.Not.Empty.And.All.EqualTo(new[] { shown.IdOf(MeleeDpsA) }));
            Assert.That(ShownRun.Time(pulses[0]) - On(136.6f, Start), Is.EqualTo(5.44f).Within(0.05f));
        });
    }

    [Test]
    public void AChainWhoseEndsBothFallLeavesItsTower()
    {
        Vector3? fell = null, tower = null;
        Watch(1, p =>
        {
            if (Crossed(p, 138.5f))
            {
                fell = p.Member(MeleeDpsA)!.Position;
                foreach (var role in Pairs[0]) p.Member(role)!.Die(ActionId.LindwurmAutoAttack);
            }
            tower ??= p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e is { IsCasting: true, CastActionId: ActionId.RoilingMassBeta })?.Position;
        }, pin: Pin, clears: false);
        Assert.That(tower, Is.Not.Null);
        Assert.That(Vector3.Distance(tower!.Value, fell!.Value), Is.LessThan(0.3f));
    }

    [Test]
    public void SplattershedHitsEveryoneBackInTheMiddle([Values(Na, Eu, Jp)] int strat)
    {
        var farthest = 0f;
        var shown = Watch(1, p =>
        {
            if (Crossed(p, 178f)) farthest = PerRole.All.Max(role => p.Member(role)!.Position.Length());
        }, strat: strat, until: 180f);
        var hit = shown.Of("ability", ActionId.SplattershedHits).Single();
        Assert.Multiple(() =>
        {
            Assert.That(ShownRun.Hits(hit), Has.Length.EqualTo(8));
            Assert.That(ShownRun.Time(hit) - On(0f, Start), Is.EqualTo(178.03f).Within(0.05f));
            Assert.That(farthest, Is.LessThan(6.5f));
        });
    }

    // Alpha 1's short way to their blob in the northeast leads past the east, where alpha 2 leaves: some run past before
    // that chain breaks, the others wait short of it.
    [Test]
    public void AlphasRunPastTheNextExitOrWaitForIt([Values(Na, Eu, Jp)] int strat)
    {
        const int pulls = 24;
        var (past, waited, sprinted) = (0, 0, 0);
        for (var number = 1; number <= pulls; number++)
        {
            var (first, second) = NextToTheNextBreak(strat, number, out var pressed);
            Assert.That(Vector3.Distance(first, second), Is.GreaterThan(5f), $"pull {number}: clear of alpha 2 as their chain breaks");
            if (first.Z > 0f) waited++;
            else past++;
            if (first.Z <= 0f && pressed) sprinted++;
        }
        Assert.Multiple(() =>
        {
            Assert.That(past, strat == Jp ? Is.InRange(5, 14) : Is.InRange(9, 19));
            Assert.That(sprinted, Is.EqualTo(past), "whoever runs past sprints");
        });
    }

    [Test]
    public void AnAlphaHeldUpByTheirBetaStaysClearOfTheNextBreak([Values(Na, Jp)] int strat, [Values(139f, 139.6f, 140.2f, 140.8f)] float setsOff)
    {
        for (var number = 1; number <= 6; number++)
        {
            var (first, second) = NextToTheNextBreak(strat, number, out _, setsOff);
            Assert.That(Vector3.Distance(first, second), Is.GreaterThan(5f), $"pull {number}");
        }
    }

    // Where alphas 1 and 2 are as the chain of the second pair breaks. With setsOff the player is beta 1 and stays in the
    // middle until then.
    private static (Vector3 First, Vector3 Second) NextToTheNextBreak(int strat, int number, out bool sprinted, float? setsOff = null)
    {
        (Vector3, Vector3)? seen = null;
        var (chained, pressed) = (false, false);
        var strays = setsOff is { } late ? Astray.Walk(MeleeDpsA, On(136f, Start), On(late, Start), _ => Vector2.Zero) : null;
        var shown = Watch(Seed(number), p =>
        {
            strays?.Invoke(p);
            var (first, second) = (p.Member(MainTank)!, p.Member(OffTank)!);
            pressed |= first.HasStatus(JobActions.SprintStatus);
            if (second.HasStatus(StatusId.UnbreakableFleshAlpha)) chained = true;
            else if (chained) seen ??= (first.Position, second.Position);
        }, setsOff is null ? null : new Takeover(On(134.5f, Start), null), setsOff is null ? null : MeleeDpsA, o => Pin(o, Direction.N, Direction.NW, RoleGroup.Supports, shift: 0), clears: false, strat, until: 149f);
        Assert.That(shown.Run.Deaths, Is.Empty, $"pull {number}");
        sprinted = pressed;
        return seen!.Value;
    }

    [Test]
    public void SomeAlphasSprintAndAreFasterForIt([Values(Na, Eu, Jp)] int strat)
    {
        const int pulls = 24;
        var presses = new int[5];
        for (var number = 1; number <= pulls; number++)
        {
            var sprinted = new HashSet<PartyRole>();
            var before = new Dictionary<PartyRole, Vector3>();
            var (slowest, fastest, last) = (0f, 0f, 0f);
            Watch(Seed(number), p =>
            {
                var time = p.Time - On(0f, Start);
                foreach (var role in PerRole.All)
                {
                    var (member, sprints) = (p.Member(role)!, p.Member(role)!.HasStatus(JobActions.SprintStatus));
                    if (sprints) sprinted.Add(role);
                    if (time > 132f && before.TryGetValue(role, out var from) && p.Time > last)
                    {
                        var speed = Vector3.Distance(from, member.Position) / (p.Time - last);
                        if (sprints) fastest = MathF.Max(fastest, speed);
                        else slowest = MathF.Max(slowest, speed);
                    }
                    before[role] = member.Position;
                }
                last = p.Time;
            }, pin: Pin, clears: false, strat: strat, until: 154f);
            for (var pair = 0; pair < 4; pair++)
                if (sprinted.Contains(Pairs[pair][0])) presses[pair + 1]++;
            Assert.That(Pairs.Any(pair => sprinted.Contains(pair[1])), Is.False, "no beta does");
            Assert.That(slowest, Is.LessThan(6.5f), $"pull {number}, without Sprint");
            if (sprinted.Count > 0) Assert.That(fastest, Is.InRange(7.5f, 8.2f), $"pull {number}, with Sprint");
        }
        Assert.That(presses[1..], Is.All.InRange(2, 14), string.Join(" ", presses[1..]));
    }

    // Three in four of that region's players have left the middle for the second blob by then.
    [TestCase(Eu, 134.2f)]
    [TestCase(Jp, 135.8f)]
    public void TheFourthAlphaDoesntHangAboutInTheMiddle(int strat, float by)
    {
        const int pulls = 60;
        var gone = 0;
        for (var number = 1; number <= pulls; number++)
            Watch(Seed(number), p =>
            {
                if (Crossed(p, by) && p.Member(ShieldHealer)!.Position.Length() > 1f) gone++;
            }, pin: Pin, clears: false, strat: strat, until: by + 0.2f);
        Assert.That(gone / (float)pulls, Is.InRange(0.68f, 0.85f));
    }

    [Test]
    public void TheBlobsNeverStandReadyToFight()
    {
        const string weaponDrawn = "0x0", inCombat = "0x4";
        var shown = Watch(1, _ => { }, until: 118f);
        var vessels = shown.Of("spawn", BNpcBaseId.BloodVessel).Select(r => r["actor"]).ToHashSet();
        Assert.Multiple(() =>
        {
            Assert.That(vessels, Has.Count.EqualTo(8));
            Assert.That(shown.Of("ac").Where(r => vessels.Contains(r["actor"]) && r["id"] is weaponDrawn or inCombat), Is.Empty);
        });
    }

    // The voice is Metem's, who isn't there.
    [Test]
    public void TheLineAboutWhoeverConstrictorCaughtNamesNoSpeaker()
    {
        var shown = Watch(1, _ => { }, new Takeover(On(163f, Start), new Vector2(1f, 1f)), CasterDps, Pin, clears: false);
        var line = shown.Of("director").Single(r => r["id"] == $"0x{DirectorId.BattleTalk:X}" && r["detail"].StartsWith("values=0x5,"));
        Assert.That(line["detail"], Does.EndWith("0xE0000000"));
    }

    [TestCase(AfterStart.Stop)]
    [TestCase(AfterStart.KeepGoing)]
    public void HeStrikesTwiceMoreAfterSplattershed(AfterStart then)
    {
        var shown = ShownRun.Execute(Fight(Start), Na, Seed(1), new ScenarioRunOptions
        {
            Start = StartAt(Start, then), StopAt = then == AfterStart.Stop ? null : On(196f, Start), WriteArtifactsOnFailure = false, PacketSpawnFrames = (10, 10),
        });
        var swings = shown.Of("ability", ActionId.LindwurmAutoAttack).Select(r => ShownRun.Time(r) - On(0f, Start)).Where(at => at > 180f).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(swings, Is.EqualTo(new[] { 188.71f, 188.71f, 191.74f, 191.74f }).Within(0.05f), "one from each head");
            if (then == AfterStart.Stop) Assert.That(shown.Of("cast", ActionId.GrotesquerieAct3), Is.Empty);
        });
    }

    private static bool Crossed(ScenarioProbe p, float time) => p.Crossed(On(time, Start));

    private static ShownRun Watch(int seed, Action<ScenarioProbe> look, Takeover? takeover = null, PartyRole? player = null, Action<RollPins>? pin = null, bool clears = true, int strat = Na, float until = 171f)
    {
        var shown = ShownRun.Execute(Fight(Start), strat, seed, new ScenarioRunOptions
        {
            Start = StartAt(Start), StopAt = On(until, Start), Overrides = o => pin?.Invoke((RollPins)o), PlayerRole = player,
            Takeovers = takeover is null ? [] : [takeover], WriteArtifactsOnFailure = false, PacketSpawnFrames = (10, 10),
            Probe = p =>
            {
                ((FakeMapEffects)Natives.MapEffects).Loaded = true;
                look(p);
            },
        });
        if (clears && takeover is null) Assert.That(shown.Run.Passed, shown.Run.ToString);
        return shown;
    }
}
