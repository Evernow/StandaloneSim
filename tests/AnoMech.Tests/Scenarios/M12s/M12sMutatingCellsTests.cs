using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;
using AnoMech.Scenarios.M12s;
using FFXIVClientStructs.FFXIV.Client.Game;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.M12s.M12sConstants;
using static AnoMech.Tests.M12sPull;

namespace AnoMech.Tests;

// Pinned for the mistakes: MT, RH, M1 and R begin with alpha; water and thunder close on the west hole, so its safe
// half comes second; Netherworld Near.
public class M12sMutatingCellsTests
{
    private const M12sPart Start = M12sPart.MutatingCells;
    private static readonly PartyRole[] AlphasFirst = [MainTank, RegenHealer, MeleeDpsA, PhysRangedDps];

    private static void Pin(RollPins o)
    {
        foreach (var role in AlphasFirst) o.Pin(M12sRolls.Mutations, role, Mutation.Alpha);
        o.Pin(M12sRolls.CloseSpheresAt, Direction.W);
        o.Pin(M12sRolls.CloseKinds, CloseSpheres.WaterAndThunder);
        o.Pin(M12sRolls.CloseSpheresLean, Direction.NW);
        o.Pin(M12sRolls.Netherworld, Reach.Near);
    }

    private static NegativeRun<M12sScenario> Cells(PartyRole player) => From(Start, player, Pin);

    [Test]
    public void EveryoneLives([Values(Na, Eu, Jp)] int strat) => Clears(strat, Start, 250f);

    [Test]
    public void EveryLayoutIsCleared([Values(Na, Eu, Jp)] int strat, [Values] bool closeWest)
        => Clears(strat, Start, 224f,
            from kinds in new[] { CloseSpheres.WaterAndThunder, CloseSpheres.WindAndFire }
            from lean in new[] { Direction.NW, Direction.NE }
            from reach in Enum.GetValues<Reach>()
            select (Action<RollPins>)(o =>
            {
                o.Pin(M12sRolls.CloseSpheresAt, closeWest ? Direction.W : Direction.E);
                o.Pin(M12sRolls.CloseKinds, kinds);
                o.Pin(M12sRolls.CloseSpheresLean, lean);
                o.Pin(M12sRolls.Netherworld, reach);
            }));

    [Test]
    public void EveryFourWithAlphaAreCleared([Values(Na, Eu, Jp)] int strat)
        => Clears(strat, Start, 224f,
            from tank in new[] { MainTank, OffTank }
            from healer in new[] { RegenHealer, ShieldHealer }
            from left in new[] { MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps }
            from other in new[] { MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps }
            where left < other
            select (Action<RollPins>)(o =>
            {
                foreach (var role in new[] { tank, healer, left, other }) o.Pin(M12sRolls.Mutations, role, Mutation.Alpha);
            }));

    [Test]
    public void StandingInABurstWithAlphaDies()
        => Cells(PhysRangedDps).TeleportAt(On(189.8f, Start), AtTheSouthernOne).ShouldKill(ActionId.UnmitigatedExplosionWrong, PhysRangedDps);

    [Test]
    public void StandingInAnEruptionDies()
        => Cells(CasterDps).TeleportAt(On(207f, Start), new Vector2(-10f, 3f)).ShouldKill(ActionId.LindwurmsWater, CasterDps);

    // Where the shared spheres are with those pins: the tank's own, and the other three's.
    private static readonly Vector2 AtTheNorthernOne = new(4.9f, -10f), AtTheSouthernOne = new(13.5f, 8.5f);

    private static (ScenarioRun Run, List<Dictionary<string, string>> Sent) Play(int strat, int seed, float until, Action<RollPins>? pin = null, Action<ScenarioProbe>? probe = null, PartyRole? player = null, params Takeover[] takeovers)
    {
        List<Dictionary<string, string>> sent = [];
        var run = ScenarioRun.Execute(Fight(Start), strat, seed, new ScenarioRunOptions
        {
            Start = StartAt(Start), StopAt = On(until, Start), Overrides = o => pin?.Invoke((RollPins)o), Probe = probe, PlayerRole = player, Takeovers = takeovers,
            PacketSpawnFrames = (10, 10), WriteArtifactsOnFailure = false, Finished = fake => sent = [.. fake.Timeline.RunRows],
        });
        return (run, sent);
    }

    private static void SeenAt(float time, ScenarioProbe p, Action see)
    {
        if (p.Crossed(On(time, Start))) see();
    }

    private static SimEnemy Him(ScenarioProbe p) => p.World.Children.OfType<SimEnemy>().Single(e => e.BNpcBaseId == BNpcBaseId.LindwurmII);

    private static float When(Dictionary<string, string> row) => float.Parse(row["t"], System.Globalization.CultureInfo.InvariantCulture);

    // The other one did what he had to, and lives through his explosion.
    [Test]
    public void LettingTheOtherTankKeepHimDies()
    {
        var weakened = false;
        Cells(OffTank).FreezeAt(On(174.9f, Start)).TeleportAt(On(190f, Start), AtTheNorthernOne)
            .At(On(193f, Start), p => weakened = p.Member(MainTank) is { } left && left.IsAlive() && left.HasStatus(StatusId.DamageDown))
            .ShouldKill(ActionId.UnmitigatedExplosionWrong, OffTank).ShouldKillNoOneElse();
        Assert.That(weakened);
    }

    [Test]
    public void TheTankLeftWithHimDiesOfAnythingElse()
    {
        var (run, _) = Play(Na, 1, 193f, Pin, p =>
        {
            if (p.Time > On(190f, Start) && p.Time < On(191.5f, Start)) p.Member(MainTank)!.SetPosition(new Vector3(AtTheSouthernOne.X, 0f, AtTheSouthernOne.Y));
        }, OffTank, new Takeover(On(174.9f, Start), null), new Takeover(On(190f, Start), AtTheNorthernOne));
        Assert.That(run.Deaths.Select(d => d.Role), Is.EquivalentTo(new[] { MainTank, OffTank }), run.ToString);
    }

    // He keeps him either way, so that isn't what gets him hurt.
    [Test]
    public void ProvokingHimWhileYouHaveHimIsNoMistake()
        => Cells(OffTank).FreezeAt(On(174.9f, Start)).TeleportAt(On(190f, Start), AtTheNorthernOne).At(On(178f, Start), p => Astray.Provoke(p, p.Member(MainTank)!))
            .ShouldKill(ActionId.UnmitigatedExplosionWrong, OffTank).ShouldKillNoOneElse();

    // With beta gone and alpha about to come, he takes him from the one who has just done it right.
    [Test]
    public void TakingHimBackBetweenTheLettersDies()
    {
        var tookHim = false;
        for (var seed = 1; seed <= 12 && !tookHim; seed++)
        {
            var swungAt = false;
            var (run, _) = Play(Na, seed, 223f, Pin, p =>
            {
                SeenAt(193.9f, p, () =>
                {
                    if (Him(p).ShownTarget == p.Member(MainTank)) Astray.Provoke(p, p.Member(OffTank)!);
                });
                SeenAt(196.5f, p, () => swungAt = Him(p).ShownTarget == p.Member(OffTank));
            }, CasterDps);
            Assert.That(run.Deaths.Select(d => d.Role), Is.EquivalentTo(swungAt ? [OffTank] : Array.Empty<PartyRole>()), run.ToString());
            tookHim = swungAt;
        }
        Assert.That(tookHim);
    }

    // The auto-attacks are enough for his letter, but not for the other three.
    [Test]
    public void StayingOutOfNetherworldDiesAsATankToo([Values(Na, Eu, Jp)] int strat, [Values] Reach reach)
    {
        Vector2 him = default;
        var walk = Astray.Walk(MainTank, On(213.7f, Start), On(219.6f, Start), home => reach == Reach.Near ? home + new Vector2(0f, -9f) : him);
        var (run, sent) = Play(strat, 1, 223f, o =>
        {
            Pin(o);
            o.Pin(M12sRolls.Netherworld, reach);
        }, p =>
        {
            him = new Vector2(Him(p).Position.X, Him(p).Position.Z);
            walk(p);
        }, MainTank, new Takeover(On(212.6f, Start), null));
        Assert.That(sent.Where(r => r["kind"] == "ability" && r["id"] == ActionId.WailingWave.ToString()), Is.Not.Empty);
        Assert.That(run.Deaths.Select(d => (d.Role, d.ActionId)), Is.EqualTo(new[] { (MainTank, (uint?)ActionId.UnmitigatedExplosionWrong) }), run.ToString());
    }

    // Whoever skips it has nowhere to go when it comes out of the hole with the others.
    [Test]
    public void SkippingTheTanksSphereKillsHimToo([Values(Na, Eu, Jp)] int strat, [Values] bool closeWindAndFire, [Values] bool leansWest)
    {
        var (run, _) = Play(strat, 1, 216f, o =>
        {
            Pin(o);
            o.Pin(M12sRolls.CloseKinds, closeWindAndFire ? CloseSpheres.WindAndFire : CloseSpheres.WaterAndThunder);
            o.Pin(M12sRolls.CloseSpheresLean, leansWest ? Direction.NW : Direction.NE);
        }, Astray.Walk(OffTank, On(188f, Start), On(192.1f, Start), _ => new Vector2(0f, -3f)), OffTank, new Takeover(On(186.9f, Start), null));
        Assert.That(run.Deaths.Where(d => d.Role == OffTank).Select(d => d.ActionId), Is.EqualTo(new[] { (uint?)ActionId.LindwurmsWater }).Or.EqualTo(new[] { (uint?)ActionId.LindwurmsAero }).Or.EqualTo(new[] { (uint?)ActionId.StraightforwardThunder }).Or.EqualTo(new[] { (uint?)ActionId.SidewaysFire }), run.ToString());
    }

    // The one with beta never provokes.
    [Test]
    public void HandingHimOverWithShirkIsASwapToo()
    {
        var (run, _) = Play(Na, 1, 193f, Pin, p => SeenAt(177.5f, p, () => ((ISimPartyMember)p.Member(MainTank)!).UseAction(JobActions.Shirk, p.Member(OffTank))),
            OffTank, new Takeover(On(174.9f, Start), null), new Takeover(On(190f, Start), AtTheNorthernOne));
        Assert.That(run.Passed, run.ToString());
    }

    // Both tanks are people, and the one who has him is on another client.
    [Test]
    public void AGuestCanHandHimOverWithShirk()
    {
        PartyRole? before = null, after = null;
        var pressed = false;
        MultiplayerRun.Play(Fight(Start), Na, 1, new PlayerSeat(OffTank, BotControlled: false), [new PlayerSeat(MainTank, BotControlled: false)], stopAt: On(180f, Start), beforeFrame: client =>
        {
            HostPicks(client, Start);
            var world = client.Game.World;
            if (client.IsHost || client.Game.ActiveScenario is null || world.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.LindwurmII) is not { } him) return;
            var has = (him.ShownTarget as ISimPartyMember)?.Role;
            if (world.Events.Elapsed < On(177f, Start)) before = has;
            else after = has ?? after;
            if (pressed || world.Events.Elapsed < On(177f, Start)) return;
            pressed = true;
            client.Fake.UserActions.Act(new PlayerAction(PlayerActionStep.Resolved, ActionType.Action, JobActions.Shirk, (ulong)world.Party.Get(OffTank)!.GameObjectId));
        });
        Assert.That((before, after), Is.EqualTo((MainTank, OffTank)));
    }

    [Test]
    public void TheBotWhoLostHimMostlyShirks()
    {
        int swapped = 0, had = 0;
        for (var seed = 1; seed <= 12; seed++)
        {
            var needed = false;
            var (_, sent) = Play(Na, seed, 182f, null, p => SeenAt(175.1f, p, () => needed = p.Member(MainTank)!.HasStatus(StatusId.MutationAlpha)), CasterDps);
            var shirks = sent.Count(r => r["kind"] == "ability" && r["id"] == JobActions.Shirk.ToString());
            if (needed) (swapped, had) = (swapped + shirks, had + 1);
            else Assert.That(shirks, Is.Zero, $"seed {seed}: he was on the right one from the start");
        }
        Assert.That(swapped, Is.InRange(had / 3, had - 1), $"of {had}");
    }

    [Test]
    public void MissingYourSphereKillsTheTwoWhoAreThereToo()
        => Cells(CasterDps).FreezeAt(On(185f, Start)).ShouldKill(ActionId.BloodyBurst, ShieldHealer, MeleeDpsB).ShouldKill(ActionId.UnmitigatedExplosionWrong, CasterDps).ShouldKillNoOneElse();

    [Test]
    public void TakingTheTanksAloneDies()
        => Cells(ShieldHealer).FreezeAt(On(185f, Start)).MoveBotAt(On(190.2f, Start), OffTank, new Vector2(-4f, 2f)).TeleportAt(On(190.3f, Start), AtTheNorthernOne)
            .ShouldKill(ActionId.BloodyBurst, ShieldHealer).ShouldKill(ActionId.BloodyBurst, MeleeDpsB, CasterDps).ShouldKillNoOneElse();

    [Test]
    public void OnlyTheTankLivesWhenTwoShareHis()
        => Cells(ShieldHealer).FreezeAt(On(185f, Start)).TeleportAt(On(190.3f, Start), AtTheNorthernOne).ShouldKill(ActionId.BloodyBurst, ShieldHealer).ShouldKill(ActionId.BloodyBurst, MeleeDpsB, CasterDps).ShouldKillNoOneElse();

    [Test]
    public void ATankNeedsMitigationOnlyAlone([Values] bool alone)
    {
        var tank = Cells(OffTank).WithMitigationChecks().FreezeAt(On(188f, Start)).TeleportAt(On(190f, Start), AtTheNorthernOne).TeleportAt(On(192f, Start), new Vector2(0f, -6f));
        if (alone) { tank.ShouldKill(ActionId.BloodyBurst, OffTank); return; }
        // Early enough for the two at the other one to wait for him.
        for (var time = 186f; time < 190.4f; time += 0.2f) tank = tank.MoveBotAt(On(time, Start), ShieldHealer, AtTheNorthernOne);
        tank.ShouldKill(ActionId.BloodyBurst, ShieldHealer).ShouldKill(ActionId.BloodyBurst, MeleeDpsB, CasterDps).ShouldKillNoOneElse();
    }

    // Nobody has to touch any of the others, so not even a tank gets away with it.
    [Test]
    public void WalkingIntoASphereLaterDies()
    {
        var (run, _) = Play(Na, 1, 200f, Pin, p => SeenAt(195f, p, () =>
        {
            var last = p.World.Children.OfType<SimEnemy>().Where(e => e.BNpcBaseId == BNpcBaseId.FireSphere).MinBy(e => MathF.Abs(e.Position.X - 11.3f) + MathF.Abs(e.Position.Z + 2.8f))!;
            p.Member(MainTank)!.SetPosition(last.Position);
        }), CasterDps);
        Assert.That(run.Deaths.Select(d => (d.Role, d.ActionId)), Is.EqualTo(new[] { (MainTank, (uint?)ActionId.BloodyBurst) }), run.ToString());
    }

    // Until shortly before their letters run out.
    [Test]
    public void TheOthersWaitForTheThird([Values(Na, Eu, Jp)] int strat, [Values(ShieldHealer, MeleeDpsB, CasterDps)] PartyRole late)
    {
        var (run, _) = Play(strat, 1, 193f, Pin, null, late, new Takeover(On(185f, Start), null), new Takeover(On(191.2f, Start), AtTheSouthernOne));
        Assert.That(run.Passed, run.ToString());
    }

    // The player walks as the strat has it, the way a person does.
    [Test]
    public void EverySeatCanBeAPersons([Values(Na, Eu, Jp)] int strat, [Values] PartyRole person)
    {
        var (run, _) = Play(strat, Seed(1 + (int)person), 224f, null, Astray.Walk(person, On(175f, Start), On(224f, Start), home => home), person, new Takeover(On(174f, Start), null));
        Assert.That(run.Passed, run.ToString());
    }

    private static readonly uint[] Spheres = [BNpcBaseId.WaterSphere, BNpcBaseId.WindSphere, BNpcBaseId.ThunderSphere, BNpcBaseId.FireSphere];

    // Inside it, out where they fly to and once they drift back.
    [Test]
    public void TheSpheresFaceTheirHoleAllAlong()
    {
        Dictionary<uint, List<float>> faces = [];
        Dictionary<uint, Vector3> places = [];
        float[] moments = [183.5f, 184.5f, 189f, 191.5f];
        var (run, _) = Play(Na, 1, 192f, Pin, p =>
        {
            foreach (var moment in moments) SeenAt(moment, p, () =>
            {
                foreach (var sphere in p.World.Children.OfType<SimEnemy>().Where(e => Spheres.Contains(e.BNpcBaseId)))
                {
                    if (!faces.TryGetValue(sphere.EntityId, out var seen)) faces[sphere.EntityId] = seen = [];
                    seen.Add(sphere.Rotation);
                    if (moment == 189f) places[sphere.EntityId] = sphere.Position;
                }
            });
        });
        Assert.That(run.Passed, run.ToString());
        Assert.That(faces, Has.Count.EqualTo(8));
        foreach (var (sphere, seen) in faces)
        {
            var place = places[sphere];
            var hole = new Vector3(MathF.Sign(place.X) * 10f, 0f, 0f);
            var toTheHole = MathF.Atan2(hole.X - place.X, hole.Z - place.Z);
            Assert.That(seen.Select(f => MathF.Abs(MathF.IEEERemainder(f - toTheHole, MathF.Tau))), Is.All.LessThan(0.05f), $"at {place}");
        }
    }

    // Only he does.
    [Test]
    public void SpheresAndHolesDontStandReadyToFight()
    {
        const string weaponOut = "0x0", inCombat = "0x4";
        var (_, sent) = Play(Na, 1, 175f, Pin);
        var they = sent.Where(r => r["kind"] == "spawn" && Spheres.Append(BNpcBaseId.BlackHole).Any(s => r["id"] == s.ToString())).Select(r => r["actor"]).ToList();
        Assert.That(they, Has.Count.EqualTo(10));
        Assert.That(sent.Where(r => r["kind"] == "ac" && r["id"] is weaponOut or inCombat && they.Contains(r["actor"])), Is.Empty);
    }

    // They open as the spheres come out and close again on each that goes in.
    [Test]
    public void TheHolesAreOpenOnlyWhileTheSpheresAreOut()
    {
        var (_, sent) = Play(Na, 1, 201f, Pin);
        var holes = sent.Where(r => r["kind"] == "spawn" && r["id"] == BNpcBaseId.BlackHole.ToString()).ToList();
        Assert.That(holes, Has.Count.EqualTo(2));
        foreach (var hole in holes)
        {
            var open = !hole["detail"].Contains("animation_state=0x1");
            var changes = new List<(float At, bool Open)> { (When(hole), open) };
            foreach (var row in sent.Where(r => r["actor"] == hole["actor"] && r["kind"] == "ac" && r["id"] == "0x3E")) changes.Add((When(row), !row["p"].EndsWith("0x1")));
            bool OpenAt(float time) => changes.Last(c => c.At <= On(time, Start)).Open;
            Assert.That(new[] { OpenAt(182f), OpenAt(184f), OpenAt(192f), OpenAt(200.9f) }, Is.EqualTo(new[] { false, true, true, false }));
        }
    }

    // The far hole's spheres go in while the first hole is the far one.
    [Test]
    public void NobodyWalksIntoASphereAgain([Values(Na, Eu, Jp)] int strat)
    {
        for (var seed = 1; seed <= 10; seed++)
        {
            var (_, sent) = Play(strat, Seed(seed), 201f, o => o.Pin(M12sRolls.CloseKinds, CloseSpheres.WaterAndThunder));
            Assert.That(sent.Count(r => r["kind"] == "ability" && r["id"] == ActionId.BloodyBurst.ToString()), Is.EqualTo(2), $"seed {seed}");
        }
    }

    // One that was soaked goes in last, right past where they line up for the first eruption.
    [Test]
    public void NobodyLinesUpBeforeTheLastSphereIsIn([Values(Na, Eu, Jp)] int strat, [Values(10, 23)] int seed)
    {
        var closest = float.MaxValue;
        Play(strat, Seed(seed), 200f, o => o.Pin(M12sRolls.CloseKinds, CloseSpheres.WaterAndThunder), p =>
        {
            if (p.Time < On(195f, Start) || p.Time > On(199.2f, Start)) return;
            foreach (var sphere in p.World.Children.OfType<SimEnemy>().Where(e => e.IsActive && Spheres.Contains(e.BNpcBaseId)))
                closest = MathF.Min(closest, PerRole.All.Min(role => Vector3.Distance(p.Member(role)!.Position, sphere.Position)));
        });
        Assert.That(closest, Is.GreaterThan(3f));
    }

    // From his leap to his first auto-attack, and from Netherworld until just before Double Sobat, wherever his tank goes.
    [TestCase(172f, 181.9f, 182.8f)]
    [TestCase(220f, 228.8f, 229.6f)]
    public void HeDoesntTurnToHisTankForAWhile(float from, float still, float turned)
    {
        List<float> off = [];
        var faced = 0f;
        Play(Na, 1, turned + 0.1f, null, p =>
        {
            if (p.Time < On(from, Start)) return;
            var him = Him(p);
            SeenAt(from, p, () => faced = him.Rotation);
            foreach (var tank in new[] { MainTank, OffTank }) p.Member(tank)!.SetPosition(him.Position + new Vector3(3f, 0f, 4f));
            foreach (var time in new[] { still, turned }) SeenAt(time, p, () => off.Add(MathF.Abs(MathF.IEEERemainder(him.Rotation - faced, MathF.Tau))));
        }, CasterDps);
        Assert.That(off[0], Is.LessThan(0.05f));
        Assert.That(off[1], Is.GreaterThan(0.3f));
    }

    // The healer and the caster go round the outside of the ones still drifting in, half the melees ahead of them.
    [Test]
    public void TheyTakeTheirTimeComingBackFromAnOuterSphere([Values(Na, Eu, Jp)] int strat)
    {
        var cutInside = 0;
        for (var seed = 1; seed <= 10; seed++)
            Play(strat, Seed(seed), 195f, Pin, p =>
            {
                SeenAt(193f, p, () => cutInside += p.Member(MeleeDpsB)!.Position.Z < 6f ? 1 : 0);
                SeenAt(194.3f, p, () => Assert.That(new[] { ShieldHealer, CasterDps }.Select(r => p.Member(r)!.Position.Z), Is.All.GreaterThan(8f), $"seed {seed}"));
            }, MainTank);
        Assert.That(cutInside, Is.InRange(2, 9));
    }

    [Test]
    public void AfterNetherworldJapanStaysUnderHim([Values(Na, Eu, Jp)] int strat)
    {
        for (var seed = 1; seed <= 4; seed++)
            Play(strat, Seed(seed), 227f, null, p => SeenAt(226f, p, () =>
            {
                var behind = PerRole.All.Where(r => r is not (MainTank or OffTank)).Average(r => p.Member(r)!.Position.Z - Him(p).Position.Z);
                Assert.That(behind, strat == Jp ? Is.InRange(1f, 2.6f) : Is.InRange(3.8f, 5.6f), $"seed {seed}");
            }), MainTank);
    }

    // The other one, who has beta, did nothing wrong.
    [Test]
    public void TakingHimWithAlphaDies()
    {
        var run = ScenarioRun.Execute(Fight(Start), Na, 1, new ScenarioRunOptions
        {
            Start = StartAt(Start), Overrides = o => Pin((RollPins)o), StopAt = On(193f, Start), WriteArtifactsOnFailure = false,
            Probe = p =>
            {
                if (p.Crossed(On(180f, Start))) Him(p).Provoke(p.Member(MainTank)!);
            },
        });
        Assert.That(run.Deaths.Select(d => d.Role), Is.EqualTo(new[] { MainTank }), run.ToString);
    }
}
