using System.Globalization;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Ping;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Dsr;
using AnoMech.Scenarios.Fru;
using static AnoMech.Core.EnemyActions.EnemyActionEffects;

namespace AnoMech.Tests.PingSimulation;

// A helper's 3y circle with a cast bar, over the local player or a bot: when they have to be out of
// it, what covers them, and that only the player with a simulated ping is judged any differently.
public class PingJudgingTests
{
    private const uint StorageViolation = 31492;
    private const uint OmegaHelper = 9020;
    private const float Bar = 2f;
    private const float ShowsAt = Bar + CastSpec.ActionEffectOffset;
    private const float Frame = ScenarioRun.FrameSeconds;
    private static readonly Vector3 Centre = new(10f, 0f, 10f);
    // Reached in one frame, as the end of a run out of the circle; less than a teleport.
    private static readonly Vector3 Inside = Centre + new Vector3(2.6f, 0f, 0f);
    private static readonly Vector3 Outside = Centre + new Vector3(3.4f, 0f, 0f);

    private static readonly int[] Pings = [0, 60, 76, 150, 203, 300, 400];

    private static EnemyAction Hit(IEnemyActionEffect effect, float impact = 0.5f) => new(StorageViolation)
    {
        Cast = new() { CastSecondsOverride = Bar },
        Area = new() { CastTypeOverride = CastType.Circle },
        Effects = [effect],
        Timing = new() { ImpactDelay = impact },
    };

    private static SeatedParty Party(int? ping, Vector3 at)
    {
        var party = new SeatedParty();
        // Nobody walks the player but the test.
        DebugBotControl.Enabled = false;
        foreach (var member in party.World.Party.ActiveMembers()) member.SetPosition(new Vector3(-15f, 0f, -15f));
        party.Game.Player!.SetPosition(at);
        party.Game.Player!.SimulatePing(ping is { } ms ? PingTiming.Of(ms) : null);
        party.RunFor(1f);
        return party;
    }

    private static SimEnemy Helper(SeatedParty party)
        => party.World.SpawnEnemy(new EnemySpawnConfig(OmegaHelper, Visibility: SpawnVisibility.InvisibleHelper, Placement: new Placement(Centre, 0f)))
           ?? throw new InvalidOperationException("The helper didn't spawn.");

    // The player's own feet, as the client moves them.
    private static void Step(SeatedParty party, Vector3 to) => party.Fake.BattleCharas.Player.Position = party.World.Coordinates.ToGlobal(to);

    // Out of the circle that many seconds after its cast began; whether it killed them.
    private static bool Dies(int? ping, float leavesAt, Vector3? from = null, Vector3? to = null)
    {
        using var party = Party(ping, from ?? Inside);
        Helper(party).Cast(Hit(Damage(Severity.Lethal)));
        party.RunFor(leavesAt);
        Step(party, to ?? Outside);
        party.RunFor(ShowsAt + 1f - leavesAt);
        return party.Deaths.Any(d => d.Role == SeatedParty.PlayerRole);
    }

    [Test]
    public void WithoutPingTheyHaveUntilTheBarEnds()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Dies(null, Bar - 3 * Frame), Is.False);
            Assert.That(Dies(null, Bar + 3 * Frame), Is.True);
        });
    }

    [TestCaseSource(nameof(Pings))]
    public void TheyHaveToBeOutALookBackBeforeTheHitShows(int ping)
    {
        var deadline = ShowsAt - PingTiming.Of(ping).LookBack;
        Assert.Multiple(() =>
        {
            Assert.That(Dies(ping, deadline - 3 * Frame), Is.False, "just in time");
            Assert.That(Dies(ping, deadline + 3 * Frame), Is.True, "just too late");
        });
    }

    [TestCaseSource(nameof(Pings))]
    public void WalkingInIsForgivenForAsLong(int ping)
    {
        var deadline = ShowsAt - PingTiming.Of(ping).LookBack;
        Assert.Multiple(() =>
        {
            Assert.That(Dies(ping, deadline - 3 * Frame, Outside, Inside), Is.True, "in too early");
            Assert.That(Dies(ping, deadline + 3 * Frame, Outside, Inside), Is.False, "in after the server looked");
        });
    }

    // On for the player only: a bot in the same circle dies or lives, and at the same moment, as without.
    [TestCase(-0.05f)]
    [TestCase(0.05f)]
    public void ABotIsJudgedAsEver(float afterTheBar)
    {
        (bool Died, float At) Bot(int? ping)
        {
            using var party = Party(ping, Outside);
            party[PartyRole.RegenHealer].SetPosition(Inside);
            Helper(party).Cast(Hit(Damage(Severity.Lethal)));
            party.RunFor(Bar + afterTheBar);
            party[PartyRole.RegenHealer].SetPosition(Outside);
            party.RunFor(1f);
            var death = party.Deaths.FirstOrDefault(d => d.Role == PartyRole.RegenHealer);
            return (death is not null, death?.Time ?? 0f);
        }

        var (without, with) = (Bot(null), Bot(300));
        Assert.That(with.Died, Is.EqualTo(without.Died));
        Assert.That(without.Died, Is.EqualTo(afterTheBar > 0f));
        Assert.That(with.At, Is.EqualTo(without.At).Within(1.5f * Frame));
    }

    // The debuff shows and ends when it did: only the deciding is later.
    [Test]
    public void WhatFollowsComesWhenItAlwaysDid()
    {
        List<(string Kind, float At, string Detail)> Seen(int? ping)
        {
            using var party = Party(ping, Inside);
            party[PartyRole.RegenHealer].SetPosition(Inside);
            party.Frame();
            var from = party.Time;
            Helper(party).Cast(Hit(ApplyStatus(3456, 5f)));
            var lasts = new List<(string, float, string)>();
            for (var i = 0; i < 9f / Frame; i++)
            {
                party.Frame();
                foreach (var role in new[] { SeatedParty.PlayerRole, PartyRole.RegenHealer })
                {
                    var has = party[role].ShowsStatus(3456);
                    if (has != (lasts.Count(l => l.Item1 == $"{role}") % 2 == 1)) lasts.Add(($"{role}", party.Time - from, has ? "gained" : "lost"));
                }
            }
            return lasts;
        }

        var (without, with) = (Seen(null), Seen(203));
        Assert.That(without, Has.Count.EqualTo(4));
        Assert.That(with.Select(s => (s.Kind, s.Detail)), Is.EquivalentTo(without.Select(s => (s.Kind, s.Detail))));
        foreach (var (kind, at, detail) in without)
            Assert.That(with.Single(s => s.Kind == kind && s.Detail == detail).At, Is.EqualTo(at).Within(2.5f * Frame), $"{kind} {detail}");
    }

    // Cancelled between the bar's end and the hit, it does nothing: as if it had never gone out.
    [Test]
    public void ACancelledCastLeavesNothingBehind()
    {
        using var party = Party(76, Inside);
        var helper = Helper(party);
        Assume.That(party.World.Events.IsEmpty, Is.True);
        helper.Cast(Hit(Damage(Severity.Lethal)));
        party.RunFor(1f);
        helper.CancelCast(CastCancelReason.Cancelled);
        party.RunFor(3f);
        Assert.That((party.World.Events.IsEmpty, party.Deaths.Count), Is.EqualTo((true, 0)));
    }

    // Gazes: looking at the source is needed, side-on isn't enough.
    [TestCase(null, 90f, false)]
    [TestCase(null, 180f, true)]
    [TestCase(76, 0f, false)]
    [TestCase(76, 90f, true)]
    [TestCase(76, 180f, true)]
    public void AGazeToLookAtHitsWhoeverIsSideOnOnlyWithPing(int? ping, float degreesOff, bool dies)
    {
        using var party = Party(ping, Inside);
        var towards = MathF.Atan2(Centre.X - Inside.X, Centre.Z - Inside.Z);
        party.Fake.BattleCharas.Player.Rotation = towards + degreesOff * MathF.PI / 180f;
        party.RunFor(1f);
        Helper(party).Cast(Hit(Gaze(lookAway: false)));
        party.RunFor(ShowsAt + 1f);
        Assert.That(party.Deaths.Any(d => d.Role == SeatedParty.PlayerRole), Is.EqualTo(dies));
    }

    // A move the server makes itself is never behind.
    [Test]
    public void ATeleportCountsAtOnce()
        => Assert.That(Dies(400, ShowsAt - 3 * Frame, Inside, Centre + new Vector3(20f, 0f, 0f)), Is.False);

    // Across a tether at a run, at any point between two of the spots the client sends: whoever runs
    // through one has it, and whoever is put down behind it hasn't.
    [Test]
    public void ATetherIsTakenByRunningThroughIt([Values(null, 76, 203)] int? ping, [Values(0f, 0.7f, 1.4f)] float start)
    {
        using var party = Party(ping, new Vector3(2.5f + start, 0f, 10f));
        var tether = Beam(party);
        for (var x = 2.5f + start; x > -4f; x -= 6f * Frame)
        {
            Step(party, new Vector3(x, 0f, 10f));
            party.Frame();
        }
        party.RunFor(0.5f);
        Assert.That(tether.B, Is.SameAs(party.Game.Player));
    }

    [Test]
    public void ATetherIsNotTakenByATeleportPastIt([Values(null, 76)] int? ping)
    {
        using var party = Party(ping, new Vector3(4f, 0f, 10f));
        var tether = Beam(party);
        party.RunFor(0.2f);
        Step(party, new Vector3(-4f, 0f, 10f));
        party.RunFor(1f);
        Assert.That(tether.B, Is.Not.SameAs(party.Game.Player));
    }

    // From an enemy in the middle to a bot 20 y south of it.
    private static SimTether Beam(SeatedParty party)
    {
        var holder = party.World.Party.Get(PartyRole.OffTank)!;
        holder.SetPosition(new Vector3(0f, 0f, 20f));
        var enemy = party.World.SpawnEnemy(new EnemySpawnConfig(OmegaHelper, Visibility: SpawnVisibility.InvisibleHelper, Placement: new Placement(Vector3.Zero, 0f)));
        return party.World.Tether(enemy, End.Passable(holder), 17);
    }

    // The server walks a confused player, so there's nothing it could hear late.
    [Test]
    public void AConfusedPlayerCountsWhereTheyAre()
    {
        using var party = Party(203, Inside);
        party.Game.Player!.ActorControl.SetConfused(true);
        for (var i = 1; i < 60; i++)
        {
            var at = Inside + new Vector3(6f * Frame * i, 0f, 0f);
            Step(party, at);
            party.Frame();
            Assert.That(Vector3.Distance(party.Game.Player.Position, at), Is.LessThan(0.25f), $"{i * Frame:F2}s in");
        }
    }

    private const ushort ArmsLength = KnockbackImmunity.ArmsLength, TheBlackestNight = 1178;

    // Pressed and shown, but not landed: it stops nothing, whichever way a mechanic asks.
    [TestCase(null, true)]
    [TestCase(76, false)]
    public void AnImmunityStillOnItsWayStopsNoKnockback(int? ping, bool stops)
    {
        using var party = Party(ping, Inside);
        var player = party.Game.Player!;
        player.AddStatus(ArmsLength, 6f).StartIn(0.5f);
        party.Frame();
        Assert.That(KnockbackImmunity.Has(player), Is.EqualTo(stops));
        party.RunFor(0.6f);
        Assert.That(KnockbackImmunity.Has(player), Is.True);
    }

    [TestCase(null, false)]
    [TestCase(76, true)]
    public void AShieldThatDidNotCountIsNotUsedUp(int? ping, bool stays)
    {
        using var party = Party(ping, Inside);
        var player = party.Game.Player!;
        player.AddStatus(TheBlackestNight, 7f).StartIn(0.6f);
        party.Frame();
        Mitigation.SpendShields(player);
        Assert.That(player.HasStatus(TheBlackestNight), Is.EqualTo(stays));
    }

    // Somebody else's, which needs no time to land.
    [Test]
    public void OneGivenAgainMeanwhileCounts()
    {
        using var party = Party(76, Inside);
        var player = party.Game.Player!;
        player.AddStatus(ArmsLength, 6f).StartIn(0.5f);
        party.Frame();
        player.AddStatus(ArmsLength, 6f);
        Assert.That(player.FindProtection(ArmsLength), Is.Not.Null);
    }

    // The two pushes Arm's Length stops in the real fight and not in the sim.
    [TestCase(null, true)]
    [TestCase(76, false)]
    public void ArmsLengthStopsThesePushesOnlyWithPing(int? ping, bool pushed)
    {
        foreach (var action in new[] { FruActions.HeavenlyStrike, DsrActions.FaithUnmoving })
        {
            using var party = Party(ping, new Vector3(2f, 0f, 0f));
            party.Game.Player!.AddStatus(ArmsLength, 6f);
            var pushes = 0;
            party.World.SpawnEnemy(new EnemySpawnConfig(OmegaHelper, Visibility: SpawnVisibility.InvisibleHelper, Placement: new Placement(Vector3.Zero, 0f)))!.Cast(action with { Cast = action.Cast with { CastSecondsOverride = Bar } });
            for (var i = 0; i < 5f / Frame; i++)
            {
                party.Frame();
                if (party.Game.Player!.ConfusedChaseHeld) pushes++;
            }
            Assert.That(pushes > 0, Is.EqualTo(pushed), $"{action.ActionId}");
        }
    }

    // Holmgang only stops the HP at 1, so it's in time up to when the HP goes.
    [TestCase(null, 0.2f, true)]
    [TestCase(76, 0.2f, false)]
    [TestCase(76, 0.6f, true)]
    public void HolmgangIsInTimeUntilTheHpGoesOnlyWithPing(int? ping, float afterTheHit, bool dies)
    {
        const ushort holmgang = 409;
        using var party = Party(ping, Inside);
        Plugin.Config.EnableTankMitigation = true;
        Natives.UserActions = new UserActions(Natives.PlayerInput);
        Natives.UserActions.Enable();
        Helper(party).Cast(Hit(Damage(new Severity(SeverityKind.TankBuster, 0.5f))));
        party.RunFor(ShowsAt + afterTheHit);
        party.Game.Player!.AddStatus(holmgang, 10f);
        party.RunFor(1f);
        Assert.That(party.Deaths.Any(d => d.Role == SeatedParty.PlayerRole), Is.EqualTo(dies));
    }
}
