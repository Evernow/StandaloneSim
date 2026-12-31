using AnoMech.Core;
using AnoMech.Core.Scenarios;
using AnoMech.PlayerPlugins;
using AnoMech.Scenarios;
using AnoMech.Tests.TheirCode;

namespace AnoMech.Tests
{
    // The first run of a fight stutters over whatever this leaves out.
    public class CodeWarmupTests
    {
        private static readonly IReadOnlyList<IScenario> Scenarios = ScenarioCatalog.Create().Scenarios;

        private PluginServicesState services = null!;

        [SetUp]
        public void SetUp() => services = new PluginServicesState();

        [TearDown]
        public void TearDown() => services.Dispose();

        private static int LinesFor(IScenario picked) => DiagnosticLog.Snapshot().Count(line => line.Contains($"methods for {picked.Phase.Zone.Name} ahead of time"));

        // It goes by the fight's namespace.
        [Test]
        public void EveryMechanicIsInItsFightsNamespace()
        {
            Assert.That(Scenarios.Where(s => !$"{s.GetType().Namespace}.".StartsWith($"{s.Phase.Zone.GetType().Namespace}.")).Select(s => s.FullName()), Is.Empty);
        }

        private static readonly PluginCode Module = new("module", typeof(PluginModule).Assembly, type => type == typeof(PluginModule), type => type == typeof(PluginModule));

        // The app's own plugins load while the menu is already open.
        [TestCase(true)]
        [TestCase(false)]
        public void APluginThatLoadedAfterTheFightWasPickedIsCompiled(bool heardOfIt)
        {
            var picked = Scenarios[0];
            var (loaded, looks, before) = (false, 0, LinesFor(picked));
            using var warmup = new CodeWarmup(_ =>
            {
                looks++;
                return loaded ? [Module] : [];
            });
            warmup.Follow(null, entered: false);
            for (var frame = 0; frame < 3; frame++) warmup.Follow(picked, entered: false);
            warmup.Finish();
            Assert.That((looks, LinesFor(picked) - before), Is.EqualTo((1, 1)), "picked");
            loaded = true;
            if (heardOfIt) warmup.OnPluginsChanged();
            for (var frame = 0; frame < 3; frame++) warmup.Follow(picked, entered: !heardOfIt);
            warmup.Finish();
            Assert.That((looks, LinesFor(picked) - before), Is.EqualTo((2, 2)), heardOfIt ? "loaded" : "entered");
        }

        // An update of theirs may break this.
        [Test]
        public void APluginThatCantBeCompiledCostsTheFightNothing()
        {
            var picked = Scenarios[0];
            var before = LinesFor(picked);
            using var warmup = new CodeWarmup(_ => [Module with { Types = _ => throw new TypeLoadException() }]);
            warmup.Follow(picked, entered: false);
            warmup.Finish();
            Assert.That(LinesFor(picked) - before, Is.EqualTo(1));
        }

        [Test]
        public void ItStopsWithThePlugin()
        {
            var picked = Scenarios[^1];
            var before = LinesFor(picked);
            var warmup = new CodeWarmup(_ => []);
            warmup.Follow(picked, entered: false);
            warmup.Dispose();
            Assert.That(LinesFor(picked), Is.EqualTo(before));
        }
    }
}

namespace AnoMech.Tests.TheirCode
{
    internal sealed class PluginModule
    {
        public static int Answer() => 42;
    }
}
