using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.M12s;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.M12s.M12sConstants;
using static AnoMech.Tests.M12sPull;

namespace AnoMech.Tests;

// What a tank lives through, and how Lindwurm II goes after and turns to whoever has him.
public class M12sTankTests
{
    private const ushort Rampart = 1191, HolySheltron = 2674, Guardian = 3829, GuardiansWill = 3830, Damnation = 3832, Bloodwhetting = 2678, StemTheFlow = 2679, StemTheTide = 2680,
        ShadowedVigil = 3835, BlackestNight = 1178, Oblation = 2682, GreatNebula = 3838, HeartOfCorundum = 2683, ClarityOfCorundum = 2684;

    private static SimEnemy Him(ScenarioProbe p) => p.World.Children.OfType<SimEnemy>().Single(e => e.BNpcBaseId == BNpcBaseId.LindwurmII);

    private static float Apart(float a, float b) => float.RadiansToDegrees(MathF.Abs(MathF.IEEERemainder(a - b, MathF.Tau)));

    private static float ToTheTank(ScenarioProbe p) => Him(p).Placement().Face(p.Member(MainTank)!.Position).Rotation;

    // The main tank is a person, who stops there and goes where `probe` puts them.
    private static ScenarioRun AsTheMainTank(M12sPart start, float from, float until, Action<ScenarioProbe> probe)
        => ScenarioRun.Execute(Fight(start), Na, Seed(1), new ScenarioRunOptions
        {
            Start = StartAt(start), StopAt = On(until, start), PlayerRole = MainTank, UserActionsEnabled = true, PacketSpawnFrames = (10, 10), WriteArtifactsOnFailure = false,
            Takeovers = [new Takeover(On(from, start), null)], Probe = probe,
        });

    // -- Act 1's two tankbusters, both on both tanks --

    private static (int Hits, bool Lives) InBothBursts(params ushort[] up)
    {
        var hits = 0;
        void Count(MitigationNeed need) => hits += need is { ActionId: ActionId.VisceralBurst, Judged: true } ? 1 : 0;
        DamageCheck.NeedsMitigation += Count;
        try
        {
            var run = AsTheMainTank(M12sPart.Act1, 86f, 88.5f, p =>
            {
                if (!p.Crossed(On(86f, M12sPart.Act1))) return;
                p.Member(MainTank)!.SetPosition(new Vector3(17.5f, 0f, 0.2f));
                foreach (var status in up) p.Member(MainTank)!.AddStatus(status, 8f);
            });
            Assert.That(run.Failure, Is.Null);
            return (hits, run.Deaths.All(d => d.Role != MainTank));
        }
        finally
        {
            DamageCheck.NeedsMitigation -= Count;
        }
    }

    [TestCase(ShadowedVigil, BlackestNight, Oblation)]
    [TestCase(ShadowedVigil, BlackestNight)]
    [TestCase(Damnation, Bloodwhetting, StemTheFlow, StemTheTide)]
    [TestCase(Guardian, GuardiansWill, HolySheltron)]
    [TestCase(GreatNebula, HeartOfCorundum, ClarityOfCorundum)]
    public void TheBigMitigationWithAShortOneIsEnoughForBothBursts(params int[] up)
        => Assert.That(InBothBursts([.. up.Select(status => (ushort)status)]), Is.EqualTo((2, true)));

    [Test]
    public void RampartWithAShortOneIsntEnoughForBothBursts() => Assert.That(InBothBursts(Rampart, HolySheltron).Lives, Is.False);

    // -- How far his tank gets before he comes along --

    [TestCase(7.9f, 7.9f)]
    [TestCase(8.3f, 7.5f)]
    [TestCase(9.3f, 7.5f)]
    public void HeComesAlongOnceHisTankIsEightYalmsAway(float tankGoes, float thenApart)
    {
        var apart = 0f;
        AsTheMainTank(M12sPart.Replication1, -6.2f, -4.2f, p =>
        {
            if (p.Crossed(On(-6f, M12sPart.Replication1))) p.Member(MainTank)!.SetPosition(Him(p).Position + Vector3.UnitX * tankGoes);
            apart = M12sScript.Apart(Him(p), p.Member(MainTank)!);
        });
        Assert.That(apart, Is.EqualTo(thenApart).Within(0.15f));
    }

    // -- How he stands between his casts --

    // From the last turn anybody ever sees before it to the first one after it.
    private static readonly (float From, float Until)[] NeverTurns =
        [(276.7f, 289.3f), (328.7f, 348.2f), (350f, 356.3f), (380.4f, 386.8f), (416.4f, 429.1f), (431.7f, 438.1f), (456.7f, 469.4f)];

    [Test]
    public void HeKeepsHisWayBetweenCasts([Values(Na, Eu, Jp)] int strat)
    {
        const M12sPart start = M12sPart.IdyllicDream;
        var turns = new SortedSet<float>();
        float? before = null;
        var run = ScenarioRun.Execute(Fight(start), strat, Seed(strat + 1), new ScenarioRunOptions
        {
            Start = StartAt(start, AfterStart.KeepGoing), StopAt = On(470f, start), PacketSpawnFrames = (10, 10), WriteArtifactsOnFailure = false,
            Probe = p =>
            {
                var now = p.Time - On(0f, start);
                if (!NeverTurns.Any(still => now > still.From && now < still.Until)) before = null;
                else
                {
                    if (before is { } way && Apart(way, Him(p).Rotation) > 1f) turns.Add(MathF.Round(now, 1));
                    before = Him(p).Rotation;
                }
            },
        });
        Assert.That(run.Passed, run.ToString());
        Assert.That(turns, Is.Empty);
    }

    // -- Double Sobat --

    // His tank goes round him just as the bar comes up.
    [Test]
    public void HeTurnsToHisTankOnlyAtTheEndOfDoubleSobatsBar()
    {
        const M12sPart start = M12sPart.Replication1;
        const float bar = 54.02f;
        float before = float.NaN, turned = 0f, sideways = 0f, atTheKick = float.NaN;
        AsTheMainTank(start, 53.2f, bar + 5.5f, p =>
        {
            if (p.Time < On(bar, start) && p.Time + ScenarioRun.FrameSeconds >= On(bar, start))
            {
                before = Him(p).Rotation;
                p.Member(MainTank)!.SetPosition(Him(p).Position + new Vector3(MathF.Cos(before), 0f, -MathF.Sin(before)) * 5.5f);
                sideways = Apart(before, ToTheTank(p));
            }
            if (p.Time >= On(bar + 0.1f, start) && p.Time <= On(bar + 5.1f, start)) turned = MathF.Max(turned, Apart(before, Him(p).Rotation));
            if (p.Crossed(On(bar + 5.4f, start))) atTheKick = Apart(Him(p).Rotation, ToTheTank(p));
        });
        Assert.That(sideways, Is.EqualTo(90f).Within(1f));
        Assert.That((turned, atTheKick), Is.EqualTo((0f, 0f)).Within(1f));
    }

    // -- A tank's mistake costs that tank, not only the others --

    private const ushort HallowedGround = 82;
    private const float Sobat1 = 54.02f, Sobat2 = 230.3f;

    private static readonly uint[] FirstKicks = [ActionId.DoubleSobatThenAhead, ActionId.DoubleSobatThenLeft, ActionId.DoubleSobatThenBehind, ActionId.DoubleSobatThenRight];

    // That tank is a person who stands still from `from` on, unless `probe` moves them.
    private static ScenarioRun AsATank(PartyRole tank, M12sPart start, float from, float until, Action<M12sSettings> pick, Action<ScenarioProbe, SimCharacter> probe, Action<RollPins>? pin = null, params Takeover[] bots)
    {
        var run = ScenarioRun.Execute(Fight(start), Na, Seed(1), new ScenarioRunOptions
        {
            Start = StartAt(start), StopAt = On(until, start), PlayerRole = tank, UserActionsEnabled = true, PacketSpawnFrames = (10, 10), WriteArtifactsOnFailure = false,
            Settings = o => pick((M12sSettings)o), Overrides = o =>
            {
                ((RollPins)o).Pin(M12sRolls.DoubleSobats, [SobatTurn.Ahead, SobatTurn.Ahead, SobatTurn.Ahead]);
                pin?.Invoke((RollPins)o);
            },
            Takeovers = [new Takeover(On(from, start), null), .. bots], Probe = p => probe(p, p.Member(tank)!),
        });
        Assert.That(run.Failure, Is.Null);
        return run;
    }

    private static Vector3 By(ScenarioProbe p, float ahead) => Him(p).Position + new Vector3(MathF.Sin(Him(p).Rotation), 0f, MathF.Cos(Him(p).Rotation)) * ahead;
    private static bool DiedTo(ScenarioRun run, PartyRole role, params uint[] actions) => run.Deaths.Any(d => d.Role == role && d.ActionId is { } by && actions.Contains(by));

    // The other one still has him and gets the kick, among everyone else.
    [Test]
    public void NotTakingHimForTheirDoubleSobatKillsATank()
    {
        const M12sPart start = M12sPart.MutatingCells;
        var run = AsATank(OffTank, start, 219f, Sobat2 + 8f, o => o.SecondSobat = SobatPlan.OffTank, (p, me) =>
        {
            if (p.Crossed(On(Sobat2 + 4f, start))) me.SetPosition(Him(p).Position - Vector3.UnitZ * 5.5f);
        });
        Assert.That(DiedTo(run, OffTank, FirstKicks), run.ToString());
    }

    [Test]
    public void TakingHimOnTheOthersTurnKillsATankEvenInvulnerable()
    {
        const M12sPart start = M12sPart.Replication1;
        var run = AsATank(MainTank, start, Sobat1 - 2.5f, Sobat1 + 8f, o => o.FirstSobat = SobatPlan.OffTank, (p, me) =>
        {
            if (p.Crossed(On(Sobat1 - 2f, start))) Astray.Provoke(p, me);
            if (!p.Crossed(On(Sobat1 + 4f, start))) return;
            me.AddStatus(HallowedGround, 10f);
            me.SetPosition(Him(p).Position - Vector3.UnitZ * 5.5f);
        });
        Assert.That(DiedTo(run, MainTank, FirstKicks), run.ToString());
    }

    [Test]
    public void LeavingTheOtherTankAloneWithASharedKickKillsATank()
    {
        const M12sPart start = M12sPart.Replication1;
        var run = AsATank(OffTank, start, Sobat1 + 3f, Sobat1 + 8f, o => o.FirstSobat = SobatPlan.Both, (p, me) =>
        {
            if (p.Crossed(On(Sobat1 + 4f, start))) me.SetPosition(Him(p).Position + Vector3.UnitZ * 5.5f);
        });
        Assert.That(DiedTo(run, OffTank, FirstKicks), run.ToString());
    }

    [Test]
    public void BringingTheFirstKickToEveryoneElseKillsATankEvenInvulnerable()
    {
        const M12sPart start = M12sPart.Replication1;
        var run = AsATank(MainTank, start, Sobat1 + 3f, Sobat1 + 8f, o => o.FirstSobat = SobatPlan.MainTank, (p, me) =>
        {
            if (!p.Crossed(On(Sobat1 + 5.3f, start))) return;
            me.AddStatus(HallowedGround, 10f);
            me.SetPosition(Him(p).Position + Vector3.UnitZ * 5.5f);
        });
        Assert.That(DiedTo(run, MainTank, FirstKicks), run.ToString());
    }

    // Somebody who isn't a tank ran in, and that's no half of it.
    [Test]
    public void OnlyAnotherTankMakesTheFirstKickSmaller()
    {
        const M12sPart start = M12sPart.Replication1;
        var run = AsATank(MainTank, start, Sobat1 + 3f, Sobat1 + 8f, o => o.FirstSobat = SobatPlan.MainTank, (p, me) =>
        {
            if (!p.Crossed(On(Sobat1 + 5f, start))) return;
            foreach (var status in new[] { ShadowedVigil, BlackestNight }) me.AddStatus(status, 10f);
            p.Member(CasterDps)!.SetPosition(me.Position);
        }, bots: new Takeover(On(Sobat1 + 4.9f, start), null, Bot: CasterDps));
        Assert.That(DiedTo(run, MainTank, FirstKicks) && DiedTo(run, CasterDps, FirstKicks), run.ToString());
    }

    [Test]
    public void BringingEsotericFinisherToTheOthersKillsATankEvenInvulnerable()
    {
        const M12sPart start = M12sPart.Replication1;
        var run = AsATank(OffTank, start, Sobat1 + 11f, Sobat1 + 14.5f, o => o.FirstSobat = SobatPlan.MainTank, (p, me) =>
        {
            if (!p.Crossed(On(Sobat1 + 12.2f, start))) return;
            me.AddStatus(HallowedGround, 10f);
            me.SetPosition(By(p, -5f));
        });
        Assert.That(DiedTo(run, OffTank, ActionId.EsotericFinisher), run.ToString());
    }

    [Test]
    public void StandingInTheOtherTanksEsotericFinisherKillsATankEvenInvulnerable()
    {
        const M12sPart start = M12sPart.Replication1;
        var run = AsATank(OffTank, start, Sobat1 + 11f, Sobat1 + 14.5f, o => o.FirstSobat = SobatPlan.MainTank, (p, me) =>
        {
            if (!p.Crossed(On(Sobat1 + 12.4f, start))) return;
            me.AddStatus(HallowedGround, 10f);
            me.SetPosition(p.Member(MainTank)!.Position);
        });
        Assert.That(DiedTo(run, OffTank, ActionId.EsotericFinisher) && !run.Deaths.Any(d => d.Role == MainTank), run.ToString());
    }

    [Test]
    public void StandingTogetherForAct1sBustersKillsATankWhereTheyAreToBeApart()
    {
        const M12sPart start = M12sPart.Act1;
        var run = AsATank(OffTank, start, 86.7f, 89f, o => o.Act1Busters = Act1BusterPlan.Apart, (p, me) =>
        {
            if (!p.Crossed(On(86.8f, start))) return;
            me.AddStatus(HallowedGround, 10f);
            me.SetPosition(p.Member(MainTank)!.Position);
        }, o =>
        {
            o.Pin(M12sRolls.RavenousReachSafe, Direction.W);
            o.Pin(M12sRolls.BurstsLeave, Direction.NE);
        });
        Assert.That(DiedTo(run, OffTank, ActionId.VisceralBurst) && !run.Deaths.Any(d => d.Role == MainTank), run.ToString());
    }

    // The Off Tank takes the corner, so the Main Tank goes to the place south of it. Then the Off Tank joins him there.
    [Test]
    public void TanksWhoTradedPlacesForAct1sBustersGoByTheNewOnes()
    {
        const M12sPart start = M12sPart.Act1;
        var run = AsATank(OffTank, start, 80f, 89f, o => o.Act1Busters = Act1BusterPlan.Apart, (p, me) =>
        {
            if (p.Crossed(On(80.1f, start))) me.SetPosition(new Vector3(18.8f, 0f, -13.3f));
            if (!p.Crossed(On(86.8f, start))) return;
            me.AddStatus(HallowedGround, 10f);
            me.SetPosition(p.Member(MainTank)!.Position);
        }, o =>
        {
            o.Pin(M12sRolls.RavenousReachSafe, Direction.W);
            o.Pin(M12sRolls.BurstsLeave, Direction.NE);
        });
        Assert.That(DiedTo(run, OffTank, ActionId.VisceralBurst) && !run.Deaths.Any(d => d.Role == MainTank), run.ToString());
    }

    // -- Whoever doesn't do what the tank settings say dies --

    private static readonly ushort[] Mitigated = [Guardian, GuardiansWill, HolySheltron], Invulnerable = [HallowedGround];

    private static void Gets(SimCharacter tank, ushort[] up)
    {
        foreach (var status in up) tank.AddStatus(status, 10f);
    }

    [TestCase(Act1BusterPlan.BothInvulnerable, MainTank, false)]
    [TestCase(Act1BusterPlan.BothInvulnerable, OffTank, false)]
    [TestCase(Act1BusterPlan.OneInvulnerable, MainTank, false)]
    [TestCase(Act1BusterPlan.OneInvulnerable, OffTank, true)]
    [TestCase(Act1BusterPlan.Mitigated, MainTank, true)]
    [TestCase(Act1BusterPlan.Mitigated, OffTank, true)]
    public void MitigationIsOnlyEnoughForAct1sBustersWhereTheSettingsSaySo(Act1BusterPlan plan, PartyRole tank, bool lives)
    {
        foreach (var up in new[] { Mitigated, Invulnerable })
        {
            // They walk as a bot would, and press nothing by themselves.
            var run = AsATank(tank, M12sPart.Act1, 80f, 89f, o => o.Act1Busters = plan, (p, me) =>
            {
                if (p.Time > On(80f, M12sPart.Act1) && me is { StratPath: { } walk } && me.IsAlive()) me.SetPosition(walk.Position);
                if (p.Crossed(On(86f, M12sPart.Act1))) Gets(me, up);
            });
            Assert.That(run.Deaths.Select(d => (d.Role, d.ActionId)), Is.EqualTo(lives || up == Invulnerable ? [] : new[] { (tank, (uint?)ActionId.VisceralBurst) }), run.ToString());
        }
    }

    [Test]
    public void LeavingTheOtherTankForAct1sBustersKillsATankWhereTheyAreToBeTogether([Values(Act1BusterPlan.Mitigated, Act1BusterPlan.OneInvulnerable)] Act1BusterPlan plan)
    {
        var run = AsATank(OffTank, M12sPart.Act1, 86f, 89f, o => o.Act1Busters = plan, (p, me) =>
        {
            if (!p.Crossed(On(86.7f, M12sPart.Act1))) return;
            Gets(me, Invulnerable);
            me.SetPosition(new Vector3(19.3f, 0f, -5.6f));
        }, o =>
        {
            o.Pin(M12sRolls.RavenousReachSafe, Direction.W);
            o.Pin(M12sRolls.BurstsLeave, Direction.NE);
        });
        Assert.That(run.Deaths.Select(d => (d.Role, d.ActionId)), Is.EqualTo(new[] { (OffTank, (uint?)ActionId.VisceralBurst) }), run.ToString());
    }

    // `staysOut`: where that tank goes once the lines have hit.
    private static ScenarioRun AtTheHeads(HeadsPlan plan, PartyRole tank, ushort[] up, bool staysOut)
    {
        var side = tank == MainTank ? -1f : 1f;
        return AsATank(tank, M12sPart.Act3, 212.5f, 223f, o => o.Heads = plan, (p, me) =>
        {
            if (p.Crossed(On(213f, M12sPart.Act3))) me.SetPosition(new Vector3(side * 9.2f, 0f, -14f));
            if (p.Crossed(On(217f, M12sPart.Act3))) Gets(me, up);
            if (p.Crossed(On(219.2f, M12sPart.Act3)) && !staysOut) me.SetPosition(new Vector3(side * 0.7f, 0f, -5f));
        }, o => o.Pin(M12sRolls.CardinalsStay, true));
    }

    [TestCase(HeadsPlan.RunInBothInvulnerable, MainTank, false)]
    [TestCase(HeadsPlan.RunInBothInvulnerable, OffTank, false)]
    [TestCase(HeadsPlan.RunInMainTankInvulnerable, MainTank, false)]
    [TestCase(HeadsPlan.RunInMainTankInvulnerable, OffTank, true)]
    [TestCase(HeadsPlan.RunInOffTankInvulnerable, OffTank, false)]
    [TestCase(HeadsPlan.RunInMitigated, MainTank, true)]
    public void MitigationIsOnlyEnoughForTheHeadsWhereTheSettingsSaySo(HeadsPlan plan, PartyRole tank, bool lives)
    {
        Assert.That(AtTheHeads(plan, tank, Invulnerable, staysOut: false).Deaths, Is.Empty);
        Assert.That(AtTheHeads(plan, tank, Mitigated, staysOut: false).Deaths.Select(d => (d.Role, d.ActionId)), Is.EqualTo(lives ? [] : new[] { (tank, (uint?)ActionId.SplitScourge) }));
    }

    [Test]
    public void ATankWhoStaysOutWhereTheyAreToRunInDiesAndTheOtherWayRound([Values(HeadsPlan.RunInBothInvulnerable, HeadsPlan.RunInMitigated, HeadsPlan.StayOutInvulnerable)] HeadsPlan plan)
    {
        var isToStayOut = plan == HeadsPlan.StayOutInvulnerable;
        Assert.That(AtTheHeads(plan, MainTank, Invulnerable, staysOut: isToStayOut).Deaths, Is.Empty);
        var other = AtTheHeads(plan, MainTank, Invulnerable, staysOut: !isToStayOut);
        Assert.That(other.Deaths.Select(d => (d.Role, d.ActionId)), Has.Member((MainTank, (uint?)ActionId.VenomousScourge)), other.ToString());
    }

    // The other one comes to help, and between them they would have enough.
    [Test]
    public void SharingADoubleSobatWithNothingUpButMitigationKillsWhoeverIsToTakeItInvulnerable()
    {
        const M12sPart start = M12sPart.Replication1;
        foreach (var up in new[] { Mitigated, Invulnerable })
        {
            var run = AsATank(MainTank, start, Sobat1 + 3f, Sobat1 + 8f, o => o.FirstSobat = SobatPlan.MainTank, (p, me) =>
            {
                if (!p.Crossed(On(Sobat1 + 5.2f, start))) return;
                Gets(me, up);
                p.Member(OffTank)!.SetPosition(me.Position);
            }, bots: new Takeover(On(Sobat1 + 4.9f, start), null, Bot: OffTank));
            Assert.That(run.Deaths.Select(d => d.Role), Is.EqualTo(up == Invulnerable ? [] : new[] { MainTank }), run.ToString());
        }
    }
}
