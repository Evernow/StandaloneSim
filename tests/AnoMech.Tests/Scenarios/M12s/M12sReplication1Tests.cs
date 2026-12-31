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

// Pinned for the mistakes: cones to the north and south from the east and west clones, fire at the north and dark
// at the south; the second time the outer dark clone is in the southwest. The kick goes at R1 in the northwest.
public class M12sReplication1Tests
{
    private const M12sPart Start = M12sPart.Replication1;

    private static Action<RollPins> Layout(Direction cones, Direction fire, Direction split, bool eastNorth) => o =>
    {
        o.Pin(M12sRolls.WingedScourges, cones);
        o.Pin(M12sRolls.TopTierSlam, fire);
        o.Pin(M12sRolls.NorthAndSouthSplit, split);
        o.Pin(M12sRolls.EastSplitsNorth, eastNorth);
    };

    private static IEnumerable<Action<RollPins>> EveryLayout =>
        from cones in new[] { Direction.N, Direction.E }
        from fire in Direction.Cardinal
        from split in new[] { Direction.NE, Direction.NW }
        from eastNorth in new[] { true, false }
        select Layout(cones, fire, split, eastNorth);

    private static void Watch(int strat, int seed, float until, Replication1Plan? plan, Action<RollPins>? pin, Action<ScenarioProbe> probe)
    {
        var run = Play(strat, seed, until, plan, pin, probe);
        Assert.That(run.Passed, run.ToString());
    }

    private static ScenarioRun Play(int strat, int seed, float until, Replication1Plan? plan = null, Action<RollPins>? pin = null, Action<ScenarioProbe>? probe = null)
        => ScenarioRun.Execute(Fight(Start), strat, seed, new ScenarioRunOptions
        {
            Start = StartAt(Start), StopAt = On(until, Start), Overrides = o => pin?.Invoke((RollPins)o), Probe = probe, PacketSpawnFrames = (10, 10),
            Settings = s => ((M12sSettings)s).Replication1Way = plan, WriteArtifactsOnFailure = false,
        });

    [Test]
    public void EveryoneLives([Values(Na, Eu, Jp)] int strat) => Clears(strat, Start, 69f);

    private static readonly PartyRole[] KickedFirst = [PhysRangedDps, OffTank, RegenHealer, ShieldHealer, MeleeDpsA, MeleeDpsB, CasterDps, MainTank];

    private static void Pin(RollPins o)
    {
        Layout(Direction.N, Direction.N, Direction.NE, true)(o);
        o.Pin(M12sRolls.FirstSnakingKick, KickedFirst);
    }

    private static NegativeRun<M12sScenario> Clones(PartyRole player) => From(Start, player, Pin);

    // For one of the outer fire's pair alone: with the cones up and down, M1 can be closer to it.
    private static NegativeRun<M12sScenario> ClonesWithConesAcross(PartyRole player) => From(Start, player, o =>
    {
        Layout(Direction.E, Direction.N, Direction.NE, true)(o);
        o.Pin(M12sRolls.FirstSnakingKick, KickedFirst);
    });

    private static void AllClear(IEnumerable<ScenarioRun> runs)
    {
        var failed = runs.Where(run => !run.Passed).ToList();
        Assert.That(failed, Is.Empty, $"{failed.Count}:{Environment.NewLine}{string.Join(Environment.NewLine, failed.Take(4))}");
    }

    [TestCase(Replication1Plan.TrueNorth, Na)]
    [TestCase(Replication1Plan.CloneRelative, Na)]
    [TestCase(Replication1Plan.Static, Eu)]
    [TestCase(Replication1Plan.Zenith, Eu)]
    [TestCase(Replication1Plan.Fixed, Jp)]
    public void EveryLayoutIsCleared(Replication1Plan plan, int strat) => AllClear(EveryLayout.Select((pin, i) => Play(strat, i + 1, 54f, plan, pin)));

    // Four that put the outer dark clone in every corner.
    [Test]
    public void AnyRegionCanPlayItAnyWay([Values] Replication1Plan plan, [Values(Na, Eu, Jp)] int strat)
        => AllClear(EveryLayout.Take(4).Select((pin, i) => Play(strat, i + 40, 54f, plan, pin)));

    // Clockwise from the northwest.
    [TestCase(Replication1Plan.TrueNorth, Na, "RegenHealer PhysRangedDps", "MainTank MeleeDpsA", "ShieldHealer CasterDps", "OffTank MeleeDpsB")]
    [TestCase(Replication1Plan.CloneRelative, Na, "RegenHealer PhysRangedDps", "MainTank MeleeDpsA", "ShieldHealer CasterDps", "OffTank MeleeDpsB")]
    [TestCase(Replication1Plan.Static, Eu, "MainTank OffTank", "PhysRangedDps CasterDps", "MeleeDpsA MeleeDpsB", "RegenHealer ShieldHealer")]
    [TestCase(Replication1Plan.Zenith, Eu, "MainTank OffTank", "PhysRangedDps CasterDps", "MeleeDpsA MeleeDpsB", "RegenHealer ShieldHealer")]
    [TestCase(Replication1Plan.Fixed, Jp, "MainTank MeleeDpsA", "ShieldHealer CasterDps", "OffTank MeleeDpsB", "RegenHealer PhysRangedDps")]
    public void EveryPairHasItsCorner(Replication1Plan plan, int strat, params string[] corners)
    {
        for (var seed = 1; seed <= 4; seed++)
        {
            var stands = new Dictionary<PartyRole, Vector3>();
            Watch(strat, seed, 29f, plan, null, p => SeenAt(28.6f, p, () => stands = PerRole.All.ToDictionary(r => r, r => p.Member(r)!.Position)));
            string At(int x, int z) => string.Join(' ', PerRole.All.Where(r => MathF.Sign(stands[r].X) == x && MathF.Sign(stands[r].Z) == z));
            string[] seen = [At(-1, -1), At(1, -1), At(1, 1), At(-1, 1)];
            Assert.That(seen.Select(Sorted), Is.EqualTo(corners.Select(Sorted)));
        }

        static string Sorted(string roles) => string.Join(' ', roles.Split(' ').Order());
    }

    // By the outer dark clone: who takes dark where (a healer or the first ranged or healer, the other one, a tank or
    // the main tank or first melee, the other one), and where the pair goes for the outer fire.
    [TestCase(Replication1Plan.TrueNorth, Na, "NE: N E S W S", "SE: E S N W N", "SW: S W N E N", "NW: N W E S E")]
    [TestCase(Replication1Plan.CloneRelative, Na, "NE: N E S W S", "SE: E S W N W", "SW: S W N E N", "NW: W N E S E")]
    [TestCase(Replication1Plan.Static, Eu, "NE: N E W S W", "SE: E S N W N", "SW: S W E N E", "NW: W N S E S")]
    [TestCase(Replication1Plan.Fixed, Jp, "NE: N E S W S", "SE: E S W N W", "SW: S W N E N", "NW: W N E S E")]
    public void EverybodyTakesTheirOwnSideOfTheSecondSet(Replication1Plan plan, int strat, params string[] sides)
    {
        var corners = new HashSet<string>();
        foreach (var (pin, i) in EveryLayout.Take(16).Select((pin, i) => (pin, i)))
        {
            var outerDark = "";
            Watch(strat, i + 1, 51f, plan, pin, p =>
            {
                SeenAt(49f, p, () => corners.Add(outerDark = Named(Listed(p).Single(e => e.CastActionId == ActionId.MightyMagicCast && Flat(e.Position).Length() > 10f).Position, corner: true)));
                SeenAt(50.3f, p, () => EverybodyIsAt(p, outerDark));
            });
        }
        Assert.That(corners, Has.Count.EqualTo(4));

        void EverybodyIsAt(ScenarioProbe p, string outerDark)
        {
            var goes = sides.Single(s => s.StartsWith(outerDark, StringComparison.Ordinal)).Split(' ')[1..];
            foreach (var role in PerRole.All)
            {
                var member = p.Member(role)!;
                var (inner, tookDark) = (role is MainTank or OffTank or MeleeDpsA or MeleeDpsB, member.HasStatus(StatusId.DarkResistanceDown));
                if (inner && tookDark) Assert.That((Named(member.Position, corner: true), Flat(member.Position).Length() < 3f), Is.EqualTo((outerDark, true)), $"{outerDark} {role} inner fire");
                else
                {
                    var isTheFirst = plan == Replication1Plan.Static ? role is MainTank or MeleeDpsA or RegenHealer or PhysRangedDps : role is MainTank or OffTank or RegenHealer or ShieldHealer;
                    Assert.That(Named(member.Position, corner: false), Is.EqualTo(goes[tookDark ? 4 : (inner ? 2 : 0) + (isTheFirst ? 0 : 1)]), $"{outerDark} {role} {(tookDark ? "fire" : "dark")}");
                }
            }
        }

    }

    private static string Named(Vector3 at, bool corner) => corner
        ? (at.Z < 0f ? "N" : "S") + (at.X < 0f ? "W" : "E")
        : MathF.Abs(at.X) > MathF.Abs(at.Z) ? at.X < 0f ? "W" : "E" : at.Z < 0f ? "N" : "S";

    // By how the cones go and the outer dark clone: the side for the outer dark, the outer fire, the inner fire and the
    // inner dark. Who is first of a pair takes the outer dark farther out, and the inner dark under him.
    [Test]
    public void ZenithStandsByTheCones()
    {
        string[] sides =
        [
            "E NE: N S E W", "E SE: S N E W", "E SW: S N W E", "E NW: N S W E",
            "N NE: E W N S", "N SE: E W S N", "N SW: W E S N", "N NW: W E N S",
        ];
        var layouts = new HashSet<string>();
        foreach (var (pin, i) in EveryLayout.Where((_, i) => i % 2 == 0).Select((pin, i) => (pin, i)))
        {
            var layout = "";
            Watch(Eu, i + 1, 51f, Replication1Plan.Zenith, pin, p =>
            {
                SeenAt(49f, p, () => layouts.Add(layout = $"{(i < 8 ? "N" : "E")} {Named(Listed(p).Single(e => e.CastActionId == ActionId.MightyMagicCast && Flat(e.Position).Length() > 10f).Position, corner: true)}"));
                SeenAt(50.3f, p, () => Assert.Multiple(() =>
                {
                    var goes = sides.Single(s => s.StartsWith(layout, StringComparison.Ordinal)).Split(": ")[1].Split(' ');
                    foreach (var role in PerRole.All)
                    {
                        var member = p.Member(role)!;
                        var (inner, tookDark, isTheFirst) = (role is MainTank or OffTank or MeleeDpsA or MeleeDpsB, member.HasStatus(StatusId.DarkResistanceDown), role is MainTank or MeleeDpsA or RegenHealer or PhysRangedDps);
                        var away = Flat(member.Position).Length();
                        if (inner && !tookDark && isTheFirst) Assert.That(away, Is.LessThan(2f), $"{layout} {role} under him");
                        else Assert.That(Named(member.Position, corner: false), Is.EqualTo(goes[inner ? tookDark ? 2 : 3 : tookDark ? 1 : 0]), $"{layout} {role} {(tookDark ? "fire" : "dark")}");
                        if (!inner && !tookDark) Assert.That(away > 17f, Is.EqualTo(isTheFirst), $"{layout} {role} {away:F1} out");
                    }
                }));
            });
        }
        Assert.That(layouts, Has.Count.EqualTo(8));
    }

    // The main tank's, under him.
    [Test]
    public void WhoeverTakesTheirPartnersPlaceInZenithGetsTheOtherOneFree()
    {
        var main = Vector2.Zero;
        var run = ScenarioRun.Execute(Fight(Start), Eu, 5, new ScenarioRunOptions
        {
            Start = StartAt(Start), StopAt = On(54f, Start), Overrides = o => Pin((RollPins)o), PlayerRole = OffTank, Settings = s => ((M12sSettings)s).Replication1Way = Replication1Plan.Zenith,
            Takeovers = [new Takeover(On(45f, Start), new Vector2(0.2f, -1.2f))], WriteArtifactsOnFailure = false, Probe = p => SeenAt(50.3f, p, () => main = Flat(p.Member(MainTank)!.Position)),
        });
        Assert.That(run.Passed, run.ToString());
        Assert.That(Vector2.Distance(main, new(0.3f, -7.7f)), Is.LessThan(1f));
    }

    // The off tank comes late and through the main tank's place, right when the others look where everyone stands.
    [Test]
    public void RunningPastYourPartnerDoesNotSendThemAway()
    {
        var main = Vector2.Zero;
        var walk = Astray.Walk(OffTank, On(46f, Start), On(48.7f, Start), _ => new(0.2f, 6.5f));
        var run = ScenarioRun.Execute(Fight(Start), Eu, 5, new ScenarioRunOptions
        {
            Start = StartAt(Start), StopAt = On(54f, Start), Overrides = o => Pin((RollPins)o), PlayerRole = OffTank, Settings = s => ((M12sSettings)s).Replication1Way = Replication1Plan.Zenith,
            Takeovers = [new Takeover(On(45f, Start), null)], WriteArtifactsOnFailure = false,
            Probe = p =>
            {
                walk(p);
                SeenAt(51.6f, p, () => main = Flat(p.Member(MainTank)!.Position));
            },
        });
        Assert.That(run.Passed, run.ToString());
        Assert.That(Vector2.Distance(main, new(0.2f, -1.2f)), Is.LessThan(1f));
    }

    private static IReadOnlyList<SimEnemy> Listed(ScenarioProbe p)
        => p.World.Children.OfType<SimEnemy>().Where(e => e.BNpcBaseId == BNpcBaseId.Lindschrat && e.InEnemyList).ToList();

    private static SimEnemy Him(ScenarioProbe p) => p.World.Children.OfType<SimEnemy>().Single(e => e.BNpcBaseId == BNpcBaseId.LindwurmII);

    private static Vector2 Flat(Vector3 at) => new(at.X, at.Z);

    private static void SeenAt(float time, ScenarioProbe p, Action see)
    {
        if (p.Crossed(On(time, Start))) see();
    }

    // Where they cast from, both times, and which attack each has.
    [Test]
    public void TheClonesStandWhereTheirAttacksComeFrom()
    {
        foreach (var (pin, i) in EveryLayout.Select((pin, i) => (pin, i)))
        {
            List<(uint Cast, Vector2 At, float Faces)> first = [], second = [];
            Watch(Na, i + 1, 48.5f, null, pin, p =>
            {
                SeenAt(26.5f, p, () => first = Listed(p).Select(c => (c.CastActionId, Flat(c.Position), c.Rotation)).ToList());
                SeenAt(48f, p, () => second = Listed(p).Select(c => (c.CastActionId, Flat(c.Position), c.Rotation)).ToList());
            });
            uint At(Vector2 spot) => first.Single(c => Vector2.Distance(c.At, spot) < 0.1f).Cast;
            uint Corner(float x, float z) => second.Single(c => Vector2.Distance(c.At, new(x, z)) < 0.15f).Cast;
            Assert.That(first.Concat(second).All(c => MathF.Abs(MathF.IEEERemainder(c.Faces, MathF.Tau)) < 0.05f), "every clone casts facing south");
            Assert.That(first, Has.Count.EqualTo(4));
            uint[] across = [At(new(0f, -14f)), At(new(0f, 14f)), At(new(14f, 0f)), At(new(-14f, 0f))];
            Assert.That(across[0] == across[1] || across[2] == across[3], "the two with cones stand across from each other");
            Assert.That(across.Count(c => c == ActionId.TopTierSlamCast), Is.EqualTo(1));
            Assert.That(across.Count(c => c == ActionId.MightyMagicCast), Is.EqualTo(1));

            Assert.That(second, Has.Count.EqualTo(8));
            foreach (var (x, z) in new[] { (1f, 1f), (1f, -1f) })
            {
                var (outer, inner, innerAcross, outerAcross) = (Corner(9.9f * x, 9.9f * z), Corner(5f * x, 5f * z), Corner(-5f * x, -5f * z), Corner(-9.9f * x, -9.9f * z));
                Assert.That((innerAcross, outerAcross), Is.EqualTo((outer, inner)), "a corner has the two attacks of the one across, the other way round");
                Assert.That(outer == inner, Is.EqualTo(outer is ActionId.WingedScourgeA or ActionId.WingedScourgeB), "fire and dark share a line, the cones have the other");
            }
        }
    }

    // Lindwurm to the middle, then the copies to their places.
    [Test]
    public void WhoeverLeapsLooksWhereTheyLand()
    {
        var shown = ShownRun.Execute(Fight(Start), Na, 1, new ScenarioRunOptions
        {
            Start = StartAt(Start), StopAt = On(60f, Start), PacketSpawnFrames = (10, 10), WriteArtifactsOnFailure = false,
        });
        Assert.That(LookWhereTheyLeap(shown, ActionId.Reposition), Is.EqualTo(9));
    }

    // Seven of the eight from the north clone's side, as its two copies come out.
    [Test]
    public void EachCloneSplitsAcrossTheMiddle()
    {
        Dictionary<uint, Vector2> cameOut = [], landed = [];
        Watch(Na, 1, 47f, null, Pin, p =>
        {
            SeenAt(43.2f, p, () => cameOut = Listed(p).ToDictionary(c => c.EntityId, c => Flat(c.Position)));
            SeenAt(46.9f, p, () => landed = Listed(p).ToDictionary(c => c.EntityId, c => Flat(c.Position)));
        });
        Vector2 From(float x, float z) => landed[cameOut.Single(c => Vector2.Distance(c.Value, new(x, z)) < 0.1f).Key];
        Assert.Multiple(() =>
        {
            Assert.That(Vector2.Distance(From(5f, 14f), new(-9.9f, 9.9f)), Is.LessThan(0.15f), "south clone, its left");
            Assert.That(Vector2.Distance(From(-5f, 14f), new(5f, -5f)), Is.LessThan(0.15f), "south clone, its right");
            Assert.That(Vector2.Distance(From(19f, 0f), new(5f, 5f)), Is.LessThan(0.15f), "east clone, its left");
            Assert.That(Vector2.Distance(From(9f, 0f), new(-9.9f, -9.9f)), Is.LessThan(0.15f), "east clone, its right");
            Assert.That(Vector2.Distance(From(-9f, 0f), new(-5f, -5f)), Is.LessThan(0.15f), "west clone, its left");
            Assert.That(Vector2.Distance(From(-19f, 0f), new(9.9f, 9.9f)), Is.LessThan(0.15f), "west clone, its right");
        });
    }

    [Test]
    public void TheTankTakesHimThroughTheMiddleAndHeStaysThere([Values(Na, Eu, Jp)] int strat)
    {
        for (var seed = 1; seed <= 4; seed++)
        {
            var strayed = 0f;
            Watch(strat, seed, 54f, null, null, p =>
            {
                SeenAt(-5f, p, () =>
                {
                    Assert.That(p.Member(MainTank)!.Position.Z, Is.LessThan(Him(p).Position.Z - 3f), "the tank is north of him");
                    Assert.That(Him(p).Position.Z, Is.InRange(-2.5f, 1f), "he came to the middle");
                    Assert.That(MathF.Abs(MathF.IEEERemainder(Him(p).Rotation - MathF.PI, MathF.Tau)), Is.LessThan(0.3f), "he faces north");
                });
                SeenAt(16f, p, () => Assert.That(MathF.Abs(MathF.IEEERemainder(Him(p).Rotation - MathF.PI, MathF.Tau)), Is.LessThan(0.02f), "he faces north for Replication"));
                foreach (var time in new[] { 28f, 41f })
                    SeenAt(time, p, () =>
                    {
                        var to = p.Member(MainTank)!.Position - Him(p).Position;
                        Assert.That(MathF.Abs(MathF.IEEERemainder(Him(p).Rotation - MathF.Atan2(to.X, to.Z), MathF.Tau)), Is.LessThan(0.2f), "he faces his tank");
                    });
                if (p.Time > On(13.3f, Start)) strayed = MathF.Max(strayed, Flat(Him(p).Position).Length());
            });
            Assert.That(strayed, Is.LessThan(0.01f), "he never leaves the middle");
        }
    }

    [Test]
    public void TheKickGoesAtSomebodyHeIsNotOn([Values(Na, Eu, Jp)] int strat)
    {
        var chosen = new HashSet<PartyRole>();
        for (var seed = 1; seed <= 8; seed++)
        {
            float Turned(ScenarioProbe p, PartyRole role)
            {
                var to = p.Member(role)!.Position - Him(p).Position;
                return MathF.Abs(MathF.IEEERemainder(Him(p).Rotation - MathF.Atan2(to.X, to.Z), MathF.Tau));
            }

            float kicks = 0f, lands = 1f;
            Watch(strat, seed, 35f, null, null, p =>
            {
                SeenAt(30.1f, p, () =>
                {
                    kicks = Him(p).Rotation;
                    var at = PerRole.All.MinBy(role => Turned(p, role));
                    chosen.Add(at);
                    Assert.That(Turned(p, at), Is.LessThan(0.06f), "he looks right at somebody");
                    Assert.That(Turned(p, MainTank), Is.GreaterThan(0.01f), "and not at his tank");
                });
                SeenAt(34.5f, p, () => lands = Him(p).Rotation);
            });
            Assert.That(lands, Is.EqualTo(kicks).Within(0.001f), "he doesn't turn with anyone");
        }
        Assert.That(chosen, Has.Count.GreaterThan(3));
    }

    [Test]
    public void WhoeverTookDarkTakesFireNext([Values(Na, Eu, Jp)] int strat)
    {
        for (var seed = 1; seed <= 6; seed++)
        {
            Dictionary<PartyRole, (bool Fire, bool Dark)> first = [], second = [];
            Dictionary<PartyRole, (bool, bool)> Held(ScenarioProbe p) => PerRole.All.ToDictionary(r => r, r => (p.Member(r)!.HasStatus(StatusId.FireResistanceDown), p.Member(r)!.HasStatus(StatusId.DarkResistanceDown)));
            var (fire, dark) = (0f, 0f);
            Watch(strat, seed, 57f, null, null, p =>
            {
                SeenAt(29.4f, p, () => fire = PerRole.All.Max(r => p.Member(r)!.FindStatus(StatusId.FireResistanceDown)?.RemainingTime ?? 0f) + (p.Time - On(29.18f, Start)));
                SeenAt(30.5f, p, () => dark = PerRole.All.Max(r => p.Member(r)!.FindStatus(StatusId.DarkResistanceDown)?.RemainingTime ?? 0f) + (p.Time - On(30.28f, Start)));
                SeenAt(31f, p, () => first = Held(p));
                SeenAt(56f, p, () => second = Held(p));
            });
            Assert.Multiple(() =>
            {
                Assert.That(fire, Is.EqualTo(24.96f).Within(0.05f));
                Assert.That(dark, Is.EqualTo(23.96f).Within(0.05f));
                Assert.That((first.Values.Count(h => h.Fire), first.Values.Count(h => h.Dark)), Is.EqualTo((2, 4)));
                foreach (var role in PerRole.All) Assert.That(second[role], Is.EqualTo((first[role].Dark, !first[role].Dark)), $"{role}");
            });
        }
    }

    [Test]
    public void HeSpeaksHisFirstLineOnce()
    {
        var shown = ShownRun.Execute(Fight(Start), Na, 1, new ScenarioRunOptions { Start = StartAt(Start), StopAt = On(-5f, Start), PacketSpawnFrames = (10, 10), WriteArtifactsOnFailure = false });
        Assert.That(shown.Of("director").Where(r => r["id"] == $"0x{DirectorId.BattleTalk:X}" && r["detail"].StartsWith("values=0x15,", StringComparison.Ordinal)).Select(ShownRun.Time), Is.EqualTo(new[] { On(-10.05f, Start) }).Within(0.05f));
    }

    // Clones hang there with loose arms.
    [Test]
    public void OnlyHeDrawsHisWeapon()
    {
        var shown = ShownRun.Execute(Fight(Start), Na, 1, new ScenarioRunOptions { Start = StartAt(Start), StopAt = On(-5f, Start), PacketSpawnFrames = (10, 10), WriteArtifactsOnFailure = false });
        var drawn = shown.Of("ac").Where(r => r["id"] is "0x0" or "0x4" && r["p"].StartsWith("0x1", StringComparison.Ordinal)).Select(r => r["actor"]).ToHashSet();
        string[] Spawned(uint id) => shown.Of("spawn", id).Select(r => r["actor"]).ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(Spawned(BNpcBaseId.LindwurmII).Single(), Is.AnyOf([.. drawn]));
            Assert.That(Spawned(BNpcBaseId.Lindschrat), Has.Length.EqualTo(12).And.None.AnyOf([.. drawn]));
            Assert.That(Spawned(BNpcBaseId.Silhouette).Concat(Spawned(BNpcBaseId.Luzzelwurm)), Has.Exactly(8).Items.And.None.AnyOf([.. drawn]));
        });
    }

    [Test]
    public void TheClonesAreThereUntilReplicationTwo()
    {
        var left = new List<int>();
        ScenarioRun.Execute(Fight(Start), Na, 1, new ScenarioRunOptions
        {
            Start = StartAt(Start, AfterStart.KeepGoing), StopAt = On(74.2f, Start), WriteArtifactsOnFailure = false,
            Probe = p =>
            {
                foreach (var at in new[] { 73.6f, 73.8f }) SeenAt(at, p, () => left.Add(p.World.Children.OfType<SimEnemy>().Count(e => e.IsActive && e.BNpcBaseId == BNpcBaseId.Lindschrat)));
            },
        });
        Assert.That(left, Is.EqualTo(new[] { 12, 0 }));
    }

    [Test]
    public void StandingInAConeDies()
        => Clones(RegenHealer).TeleportAt(On(28f, Start), new Vector2(-14f, 6f)).ShouldKill(ActionId.WingedScourge, RegenHealer);

    [Test]
    public void StandingInFrontOfTheKickDies()
        => Clones(PhysRangedDps).FreezeAt(On(30.4f, Start)).ShouldKill(ActionId.SnakingKick, PhysRangedDps);

    [Test]
    public void TakingDarkTwiceDies()
        => ClonesWithConesAcross(ShieldHealer).TeleportAt(On(48f, Start), new Vector2(-11f, 16.5f)).ShouldKill(ActionId.TopTierSlam, CasterDps).ShouldKill(ActionId.MightyMagic, ShieldHealer);

    [Test]
    public void StandingWhereTheDarkCirclesOverlapDies()
        => Clones(MeleeDpsB).TeleportAt(On(28f, Start), new Vector2(1.5f, 7.5f)).ShouldKill(ActionId.MightyMagic, MeleeDpsB, ShieldHealer);

    [Test]
    public void TakingFireTwiceDies()
        => Clones(RegenHealer).TeleportAt(On(28f, Start), new Vector2(-4f, -8f)).TeleportAt(On(31f, Start), new Vector2(3f, 3f)).TeleportAt(On(48f, Start), new Vector2(0.5f, -13f))
            .ShouldKill(ActionId.TopTierSlam, RegenHealer);

    // R1 is 5.005 yalms from RH: just out of the slam.
    [Test]
    public void ASlamThatOnlyJustMissesThePartnerIsAloneInIt()
        => Clones(RegenHealer).Seed(1299522005).TeleportAt(On(28f, Start), new Vector2(-4f, -8f)).ShouldKill(ActionId.TopTierSlam, RegenHealer);

    [Test]
    public void LeavingTheFireToYourPartnerKillsBothOfYou()
        => ClonesWithConesAcross(CasterDps).TeleportAt(On(48f, Start), new Vector2(3f, 6f)).ShouldKill(ActionId.TopTierSlam, ShieldHealer).ShouldKill(ActionId.TopTierSlam, CasterDps);

    // The tank lives through it alone.
    [Test]
    public void LeavingTheFireToATankKillsYou()
        => Clones(MeleeDpsB).TeleportAt(On(48f, Start), new Vector2(3f, 6f)).ShouldKill(ActionId.TopTierSlam, MeleeDpsB);

    [Test]
    public void LeavingTheFirstFireToYourPartnerKillsBothOfYou()
        => NegativeRun.Negative<M12sScenario>(Fight(Start), PhysRangedDps, Jp).Overrides<RollPins>(Layout(Direction.N, Direction.W, Direction.NE, true)).From(StartAt(Start)).TeleportAt(On(27f, Start), new Vector2(-12f, -14f))
            .ShouldKill(ActionId.TopTierSlam, RegenHealer).ShouldKill(ActionId.TopTierSlam, PhysRangedDps);

    // To the west of everything, where nothing hits: dark finds the two healers and one melee.
    [Test]
    public void LeavingYourCornerWhenDarkComesForItKillsYou()
        => Clones(OffTank).TeleportAt(On(28f, Start), new Vector2(-18.5f, -1f)).ShouldKill(ActionId.MightyMagic, OffTank);

    // The tanks: dark still hits two in the middle and two at the edge.
    [Test]
    public void TradingCornersWithSomebodyIsFine()
    {
        var run = ScenarioRun.Execute(Fight(Start), Na, 5, new ScenarioRunOptions
        {
            Start = StartAt(Start), StopAt = On(54f, Start), Overrides = o => Pin((RollPins)o), PlayerRole = MainTank, WriteArtifactsOnFailure = false,
            Takeovers = [new Takeover(On(27f, Start), new Vector2(-5.9f, 3.9f)), new Takeover(On(31f, Start), new Vector2(3f, 3f)), new Takeover(On(48f, Start), new Vector2(-1f, 1f))],
            Probe = p =>
            {
                if (p.Time > On(29f, Start) && p.Time < On(30.5f, Start)) p.Member(OffTank)!.SetPosition(new Vector3(5.7f, 0f, -4.1f));
            },
        });
        Assert.That(run.Passed, run.ToString());
    }

    // North of everything, once the cones are over: their circle finds somebody it isn't for.
    [TestCase(Na, MeleeDpsA)]
    [TestCase(Eu, MainTank)]
    [TestCase(Jp, MeleeDpsA)]
    public void LeavingYourDarkCloneToTheOthersKillsYouToo(int strat, PartyRole player)
    {
        for (var seed = 1; seed <= 6; seed++)
        {
            var run = ScenarioRun.Execute(Fight(Start), strat, seed, new ScenarioRunOptions
            {
                Start = StartAt(Start), StopAt = On(54f, Start), Overrides = o => Pin((RollPins)o), PlayerRole = player, WriteArtifactsOnFailure = false,
                Takeovers = [new Takeover(On(51.55f, Start), new Vector2(-6f, -17f))],
            });
            Assert.That(run.Deaths.Where(d => d.Role == player).Select(d => d.ActionId), Is.EqualTo(new uint?[] { ActionId.MightyMagic }), $"{seed}: {run}");
        }
    }

    [Test]
    public void TheBotsGetBehindHimWhereverTheTankTakesTheSobat()
    {
        foreach (var spot in new[] { new Vector2(0f, 5.5f), new Vector2(5.5f, 0f), new Vector2(-5.5f, 0f) })
        {
            var run = ScenarioRun.Execute(Fight(Start), Na, 7, new ScenarioRunOptions
            {
                Start = StartAt(Start), StopAt = On(61f, Start), Overrides = o => Pin((RollPins)o), PlayerRole = MainTank,
                Takeovers = [new Takeover(On(53f, Start), spot)], WriteArtifactsOnFailure = false,
            });
            Assert.That(run.Passed, $"{spot}: {run}");
        }
    }
}
