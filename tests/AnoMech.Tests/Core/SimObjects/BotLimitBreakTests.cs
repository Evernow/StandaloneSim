using System.Globalization;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Umad.P3LimitCut;
using static AnoMech.Core.Game.Party.PartyRole;
using Umad = AnoMech.Scenarios.Umad.UmadConstants;

namespace AnoMech.Tests;

// A bot's limit break, cast as a player casts it: the sheet's bar, the effect 0.53s before the bar
// ends at the target or on the ground, the bot rooted from the press through the lock its effect
// starts, and nothing of it once the bot dies mid-cast. UMAD P3 Limit Cut, pinned as its scenario
// tests pin it, starts on a full gauge; each order goes out at 2s, the player in the shield
// healer's seat. The bots' jobs: MT WAR, RH WHM, M1 DRG, M2 MNK, C BLM.
public class BotLimitBreakTests
{
    private const float PressAt = 2f;
    private const float Lead = 0.53f;
    private const uint Meteor = 205;
    private const uint PulseOfLife = 208;
    private const uint LandWaker = 4240;
    private const uint DragonsongDive = 4242;
    private const uint FinalHeaven = 202;
    private const uint CancelCastCategory = 0x0F;
    private const float Frame = ScenarioRun.FrameSeconds + 1e-3f;
    private static readonly Vector3 GroundPoint = new(3f, 0f, -4f);

    [Test]
    public void CastersLimitBreakComesDownOnItsGroundPoint()
    {
        var run = Order(CasterDps, _ => GroundPoint);

        Assert.That(run.Ordered, Is.True);
        var cast = Rows(run, "cast", Meteor).Single();
        Assert.That(Time(cast), Is.EqualTo(run.At).Within(1e-3));
        Assert.That(cast["detail"], Does.Contain("cast=4.50s"));
        Assert.That(Vector2.Distance(new(Float(cast, "x"), Float(cast, "z")), new(run.WorldPoint.X, run.WorldPoint.Z)), Is.LessThan(0.02f));
        var (landedAt, landing) = run.Landings.Single();
        Assert.That(landedAt, Is.EqualTo(run.At + 4.5f - Lead).Within(Frame));
        Assert.That(Time(Rows(run, "ability", Meteor).Single()), Is.EqualTo(landedAt).Within(1e-3));
        Assert.That((landing.Role, landing.ActionId, landing.Level), Is.EqualTo((CasterDps, Meteor, 3)));
        Assert.That(landing.Aim.Location, Is.EqualTo(GroundPoint));
        Assert.That(landing.Aim.Origin, Is.EqualTo(run.From));
        Assert.That(landing.Aim.Heading, Is.EqualTo(Heading(run.From, GroundPoint)).Within(1e-3f));
        Assert.That(run.FilledBarsAfter, Is.Zero);
    }

    [Test]
    public void MeleeLimitBreakLandsOnItsTarget()
    {
        var run = Order(MeleeDpsA, p => Chaos(p));

        var (landedAt, landing) = run.Landings.Single();
        Assert.That(landedAt, Is.EqualTo(run.At + 4.5f - Lead).Within(Frame));
        Assert.That(landing.ActionId, Is.EqualTo(DragonsongDive));
        Assert.That(landing.Aim.Location, Is.Null);
        Assert.That(landing.Aim.Heading, Is.EqualTo(Heading(run.From, run.ChaosAtLanding)).Within(1e-3f));
        Assert.That(Rows(run, "ability", DragonsongDive).Single()["target"], Is.EqualTo(run.ChaosId.ToString("X8")));
    }

    [Test]
    public void HealersLimitBreakLandsAPlayersLeadBeforeItsShorterBar()
    {
        var run = Order(RegenHealer, _ => default);

        var (landedAt, landing) = run.Landings.Single();
        Assert.That(landing.ActionId, Is.EqualTo(PulseOfLife));
        Assert.That(landedAt, Is.EqualTo(run.At + 2f - Lead).Within(Frame));
    }

    [Test]
    public void TanksLimitBreakLandsOnThePress()
    {
        var run = Order(MainTank, _ => default);

        var (landedAt, landing) = run.Landings.Single();
        Assert.That(landing.ActionId, Is.EqualTo(LandWaker));
        Assert.That(landedAt, Is.EqualTo(run.At).Within(1e-3));
        Assert.That(Rows(run, "cast", LandWaker), Is.Empty);
    }

    // Each walked off at once: it stands until its effect's lock runs out, then goes.
    [TestCase(MeleeDpsB, FinalHeaven, 4.5f - Lead + 3.7f)]
    [TestCase(RegenHealer, PulseOfLife, 2f - Lead + 8.1f)]
    [TestCase(MainTank, LandWaker, 3.86f)]
    public void BotStandsFromThePressThroughItsFinisher(PartyRole role, uint actionId, float rootSeconds)
    {
        var run = Order(role, _ => default, during: (p, r) =>
        {
            if (p.Crossed(PressAt + 0.1f)) p.Member(role)!.MoveTo(r.From + new Vector3(0f, 0f, 6f));
        });

        Assert.That(run.Landings.Single().Landing.ActionId, Is.EqualTo(actionId));
        var rooted = run.Path.Where(s => s.At < run.At + rootSeconds - Frame).ToList();
        Assert.That(rooted.Max(s => Vector3.Distance(s.Position, run.From)), Is.LessThan(0.01f));
        var after = run.Path.First(s => s.At >= run.At + rootSeconds + 0.5f);
        Assert.That(Vector3.Distance(after.Position, run.From), Is.GreaterThan(1f));
    }

    [Test]
    public void DeathMidCastTakesTheLimitBreakWithIt()
    {
        var run = Order(CasterDps, _ => GroundPoint, during: (p, _) =>
        {
            if (p.Crossed(PressAt + 1f)) p.Member(CasterDps)!.Die(SimCharacterDeathExtensions.Environment, "test");
        });

        Assert.That(run.Landings, Is.Empty);
        Assert.That(Rows(run, "ability", Meteor), Is.Empty);
        var cancel = run.Rows.Single(r => r["kind"] == "ac" && Id(r) == $"0x{CancelCastCategory:X}" && Actor(r) == run.EntityId);
        Assert.That(cancel["p"], Is.EqualTo($"0x21C,0x1,0x{Meteor:X},0x1"));
        Assert.That(run.FilledBarsAfter, Is.EqualTo(3));
    }

    [Test]
    public void LimitBreakAsMitigationWaitsUntilMitigationIsChecked()
    {
        var off = Order(MainTank, _ => default, mechanic: false);
        var on = Order(MainTank, _ => default, mechanic: false, userActions: true);

        Assert.That((off.Ordered, off.Landings.Count), Is.EqualTo((false, 0)));
        Assert.That((on.Ordered, on.Landings.Count), Is.EqualTo((true, 1)));
    }

    [Test]
    public void OnlyOneLimitBreakIsCastAtATime()
    {
        var second = true;
        var run = Order(CasterDps, _ => GroundPoint, during: (p, _) =>
        {
            if (p.Crossed(PressAt + 1f)) second = p.World.Party.UseLimitBreak(MeleeDpsA, Chaos(p), mechanic: true);
        });

        Assert.That(second, Is.False);
        Assert.That(run.Landings.Select(l => l.Landing.Role), Is.EqualTo(new[] { CasterDps }));
    }

    // Only a scenario with OneLimitBreakAtATime refuses the player's.
    [Test]
    public void ThePlayersOwnPressStillGoesThroughBesideABotsHere()
    {
        var taken = false;
        Order(CasterDps, _ => GroundPoint, during: (p, _) =>
        {
            if (p.Crossed(PressAt + 1f)) taken = Natives.PlayerInput.PressLimitBreakThree((ulong)p.Member(ShieldHealer)!.GameObjectId, null);
        });

        Assert.That(taken, Is.True);
    }

    private sealed class Pressed
    {
        public bool Ordered;
        public float At;
        public Vector3 From;
        public uint EntityId;
        public Vector3 WorldPoint;
        public Vector3 ChaosAtLanding;
        public uint ChaosId;
        public int FilledBarsAfter;
        public List<(float At, LimitBreakLanding Landing)> Landings { get; } = [];
        public List<(float At, Vector3 Position)> Path { get; } = [];
        public List<Dictionary<string, string>> Rows { get; } = [];
    }

    private static Pressed Order(PartyRole role, Func<ScenarioProbe, CastTarget> target, bool mechanic = true, bool userActions = false,
        Action<ScenarioProbe, Pressed>? during = null)
    {
        var run = new Pressed();
        ScenarioRun.Execute(typeof(UmadP3LimitCutScenario), 0, 1, new ScenarioRunOptions
        {
            PlayerRole = ShieldHealer,
            StopAt = 16f,
            WriteArtifactsOnFailure = false,
            UserActionsEnabled = userActions,
            Overrides = o => UmadP3LimitCutScenarioTests.Pin((UmadP3LimitCutStateOverrides)o),
            Probe = p =>
            {
                if (p.Crossed(PressAt))
                {
                    var user = p.Member(role)!;
                    p.World.OnLimitBreakLanded(landing =>
                    {
                        run.Landings.Add((p.Time, landing));
                        if (Chaos(p) is { } chaos) run.ChaosAtLanding = chaos.Position;
                    });
                    run.At = p.Time;
                    run.From = user.Position;
                    run.EntityId = user.EntityId;
                    run.WorldPoint = p.World.Coordinates.ToGlobal(GroundPoint);
                    run.ChaosId = Chaos(p)?.EntityId ?? 0;
                    run.Ordered = p.World.Party.UseLimitBreak(role, target(p), mechanic);
                }
                if (p.Time >= PressAt && p.Member(role) is { } member) run.Path.Add((p.Time, member.Position));
                during?.Invoke(p, run);
                run.FilledBarsAfter = p.World.Party.LimitBreak.FilledBars;
            },
            Finished = fake => run.Rows.AddRange(fake.Timeline.RunRows),
        });
        return run;
    }

    private static SimEnemy? Chaos(ScenarioProbe p)
        => p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.IsActive && e.BNpcBaseId == Umad.BNpcBaseId.ChaosP3);

    private static IEnumerable<Dictionary<string, string>> Rows(Pressed run, string kind, uint actionId)
        => run.Rows.Where(r => r["kind"] == kind && Id(r) == actionId.ToString(CultureInfo.InvariantCulture) && Actor(r) == run.EntityId);

    private static string Id(Dictionary<string, string> row) => row["id"];

    private static uint Actor(Dictionary<string, string> row)
        => row["actor"] is { Length: > 0 } hex ? uint.Parse(hex, NumberStyles.HexNumber) : 0;

    private static double Time(Dictionary<string, string> row) => double.Parse(row["t"], CultureInfo.InvariantCulture);

    private static float Float(Dictionary<string, string> row, string column) => float.Parse(row[column], CultureInfo.InvariantCulture);

    private static float Heading(Vector3 from, Vector3 to) => MathF.Atan2(to.X - from.X, to.Z - from.Z);
}
