using System.Globalization;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;

namespace AnoMech.Tests;

// A bar shorter than the sheet's 60s cast, as for an enrage already under way when a scenario
// starts: it releases CastSpec.ActionEffectOffset after the bar ends, so a cancelled one leaves
// nothing scheduled to keep the run going. An override of 0 makes the action instant.
public class EnemyActionHandlerTests
{
    private const uint LaserShower = 31557;
    private const uint OmegaHelper = 9020;
    private const float Bar = 2f;

    private static readonly EnemyAction Overridden = new(LaserShower) { Cast = new() { CastSecondsOverride = Bar } };
    private static readonly EnemyAction MadeInstant = new(LaserShower) { Cast = new() { CastSecondsOverride = 0f } };

    [Test]
    public void AnOverriddenBarReleasesAsItEnds()
    {
        using var party = new SeatedParty();
        var castAt = party.Time;
        Caster(party).Cast(Overridden);
        party.RunFor(Bar + 1f);

        var releases = Releases(party);
        Assert.That(releases, Has.Count.EqualTo(1));
        Assert.That(releases[0], Is.EqualTo(castAt + Bar + CastSpec.ActionEffectOffset).Within(2 * ScenarioRun.FrameSeconds));
    }

    [Test]
    public void ACancelledOverriddenBarLeavesNothingScheduled()
    {
        using var party = new SeatedParty();
        var caster = Caster(party);
        Assume.That(party.World.Events.IsEmpty, Is.True);
        caster.Cast(Overridden);
        party.RunFor(0.5f);
        caster.CancelCast(CastCancelReason.Cancelled);
        party.RunFor(Bar);

        Assert.That(party.World.Events.IsEmpty, Is.True);
        Assert.That(Releases(party), Is.Empty);
    }

    [Test]
    public void AnOverrideOfZeroReleasesAtOnce()
    {
        using var party = new SeatedParty();
        var caster = Caster(party);
        Assume.That(party.World.Events.IsEmpty, Is.True);
        var castAt = party.Time;
        caster.Cast(MadeInstant);

        Assert.That(party.World.Events.IsEmpty, Is.True);
        Assert.That(Releases(party), Is.EqualTo(new[] { castAt }).Within(0.001f));
    }

    private static List<float> Releases(SeatedParty party)
        => party.Fake.Timeline.Rows.Where(r => r["kind"] == "ability" && r["id"] == LaserShower.ToString())
            .Select(r => float.Parse(r["t"], CultureInfo.InvariantCulture)).ToList();

    private static SimEnemy Caster(SeatedParty party)
        => party.World.SpawnEnemy(new EnemySpawnConfig(OmegaHelper, Visibility: SpawnVisibility.InvisibleHelper))
           ?? throw new InvalidOperationException("The caster didn't spawn.");
}
