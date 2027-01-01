using AnoMech.Core.Game.Ai;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using Newtonsoft.Json;

namespace AnoMech.Tests;

// Which start a run gets: the most common one until the player picks, and each pick kept for its job and mechanic.
public class RotationPicksTests
{
    private readonly PluginServicesState services = new();

    [OneTimeSetUp]
    public void Install() => DalamudServices.Install(nameof(Plugin.Config), new Configuration());

    [OneTimeTearDown]
    public void Restore() => services.Dispose();

    [SetUp]
    public void NothingPicked() => Use(new Configuration());

    private static void Use(Configuration config) => DalamudServices.Install(nameof(Plugin.Config), config);

    private static IScenario Mechanic(string name) => EveryUsualStart.Scenarios.Single(s => s.Name == name);

    [Test]
    public void TheMostCommonStartIsPlayedUntilOneIsPicked()
    {
        var wrong = from scenario in EveryUsualStart.Mechanics()
                    from job in EveryUsualStart.Jobs
                    let usual = CommonStarts.Of(scenario, job)!.Starts
                    where !ReferenceEquals(RotationPicks.StartOf(scenario, job), usual.FirstOrDefault()?.Start) || usual.Any(s => s.Share > usual[0].Share)
                    select $"{job} at {CommonStarts.PointOf(scenario)}";
        Assert.That(wrong, Is.Empty);
    }

    [Test]
    public void APickIsForItsJobAndMechanicOnly()
    {
        var (apocalypse, rampant) = (Mechanic("Apocalypse"), Mechanic("Light Rampant"));
        RotationPicks.Set(apocalypse, JobId.Samurai, new RotationPick { Card = RotationCard.Usual, Usual = 1 });
        RotationPicks.Set(apocalypse, JobId.Ninja, new RotationPick { Card = RotationCard.Fresh });
        Assert.Multiple(() =>
        {
            Assert.That(RotationPicks.StartOf(apocalypse, JobId.Samurai), Is.SameAs(CommonStarts.Of(apocalypse, JobId.Samurai)!.Starts[1].Start));
            Assert.That(RotationPicks.StartOf(apocalypse, JobId.Ninja), Is.Null);
            Assert.That(RotationPicks.For(apocalypse, (byte)JobId.Ninja), Is.Null, "a fresh pull, bots included");
            Assert.That(RotationPicks.StartOf(rampant, JobId.Samurai), Is.SameAs(CommonStarts.Of(rampant, JobId.Samurai)!.Starts[0].Start));
            Assert.That(RotationPicks.StartOf(apocalypse, JobId.Viper), Is.SameAs(CommonStarts.Of(apocalypse, JobId.Viper)!.Starts[0].Start));
        });
    }

    // What was saved for Zeless Gah's mechanics while each was a scenario of its own.
    [Test]
    public void SettingsSavedForAMechanicStayWithItOnceItIsAStartOfTheWholeFight()
    {
        const string zone = "Another Sil'dihn Subterrane";
        var config = new Configuration { LastSelectedScenario = $"{zone} — B3 Banishment" };
        config.RotationPicks[$"{zone}|Final Brand|Machinist"] = new RotationPick { Card = RotationCard.Usual, Usual = 1 };
        config.RotationPicks[$"{zone}|Cryptic Portal|Machinist"] = new RotationPick { Card = RotationCard.Usual, Usual = 1 };
        config.SavedRotationStarts[$"{zone}|Mirror Portals|Ninja"] = [new NamedStart { Name = "Mine", Code = "x" }];
        config = JsonConvert.DeserializeObject<Configuration>(JsonConvert.SerializeObject(config))!;
        RenamedScenarios.Update(config);
        Use(config);

        var zeless = Mechanic("Zeless Gah");
        IScenario From(string part)
        {
            zeless.StartPoints!.Picked = zeless.StartPoints.All.ToList().FindIndex(s => s.Label == part);
            return zeless;
        }
        Assert.Multiple(() =>
        {
            Assert.That(config.LastSelectedScenario, Is.EqualTo(zeless.FullName()));
            Assert.That(RotationPicks.Of(From("Final Brand"), JobId.Machinist).Usual, Is.EqualTo(1));
            Assert.That(RotationPicks.Of(From("Cryptic Portal"), JobId.Machinist).Usual, Is.Zero, "it starts at the pull now");
            Assert.That(RotationPicks.Saved(From("Mirror Portals"), JobId.Ninja).Select(s => s.Name), Is.EqualTo(new[] { "Mine" }));
        });
        zeless.StartPoints!.Picked = 0;
    }

    // Alexander Prime's Inception and Wormhole started with the tankbusters before them once, and what was picked for
    // those seconds follows them, one time only.
    [Test]
    public void PicksForAStartThatIsNowNamedOtherwiseFollowItOnce()
    {
        const string prime = "The Epic of Alexander|Alexander Prime: ";
        var config = new Configuration();
        config.RotationPicks[$"{prime}Inception|Samurai"] = new RotationPick { Card = RotationCard.Usual, Usual = 1 };
        config.RotationPicks[$"{prime}Wormhole|Samurai"] = new RotationPick { Card = RotationCard.Usual, Usual = 2 };
        config.SavedRotationStarts[$"{prime}Wormhole|Ninja"] = [new NamedStart { Name = "Mine", Code = "x" }];
        AfterARestart();
        var alexander = Mechanic("Alexander Prime");
        IScenario From(string part)
        {
            alexander.StartPoints!.Picked = alexander.StartPoints.All.ToList().FindIndex(s => s.Label == part);
            return alexander;
        }
        Assert.Multiple(() =>
        {
            Assert.That(Usual("Whole phase"), Is.EqualTo(1));
            Assert.That(Usual("Chastening Heat 1"), Is.EqualTo(1));
            Assert.That(Usual("Chastening Heat 2"), Is.EqualTo(2));
            Assert.That((Usual("Inception"), Usual("Wormhole")), Is.EqualTo((0, 0)), "they start later now");
            Assert.That(RotationPicks.Saved(From("Chastening Heat 2"), JobId.Ninja).Select(s => s.Name), Is.EqualTo(new[] { "Mine" }));
        });

        RotationPicks.Set(From("Inception"), JobId.Samurai, new RotationPick { Card = RotationCard.Usual, Usual = 2 });
        AfterARestart();
        Assert.That((Usual("Chastening Heat 1"), Usual("Inception")), Is.EqualTo((1, 2)), "a pick for the new Inception stays with it");
        alexander.StartPoints!.Picked = 0;

        int Usual(string part) => RotationPicks.Of(From(part), JobId.Samurai).Usual;
        void AfterARestart()
        {
            config = JsonConvert.DeserializeObject<Configuration>(JsonConvert.SerializeObject(config))!;
            RenamedScenarios.Update(config);
            Use(config);
        }
    }

    // TEA and Dancing Mad both have a Limit Cut.
    [Test]
    public void TwoMechanicsOfTheSameNameKeepTheirOwnPicks()
    {
        var cuts = EveryUsualStart.Scenarios.Where(s => s.Name == "Limit Cut").ToList();
        Assert.That(cuts, Has.Count.EqualTo(2));
        RotationPicks.Set(cuts[0], JobId.Samurai, new RotationPick { Usual = 1 });
        Assert.That(RotationPicks.StartOf(cuts[0], JobId.Samurai), Is.SameAs(CommonStarts.Of(cuts[0], JobId.Samurai)!.Starts[1].Start));
        Assert.That(RotationPicks.StartOf(cuts[1], JobId.Samurai), Is.SameAs(CommonStarts.Of(cuts[1], JobId.Samurai)!.Starts[0].Start));
    }

    // It is the pull: nothing on the player, and the party opens with its buffs.
    [Test]
    public void AMechanicAtThePullStartsFreshWithThePartysOpener()
    {
        var pulls = 0;
        // One at a time: a phase with several starts is handed out once for each, on the same scenario.
        foreach (var pull in EveryUsualStart.Mechanics().Where(s => s.Moment!.IsPull))
        {
            pulls++;
            Use(new Configuration());
            var run = RotationPicks.For(pull, (byte)JobId.Samurai);
            Assert.That(run?.Start, Is.Null);
            Assert.That(run?.PartyTimes?.Values, Is.Not.Empty.And.All.InRange(-20f, 15f), pull.Name);
            Plugin.Config.BotsUsePartyBuffs = false;
            Assert.That(RotationPicks.For(pull, (byte)JobId.Samurai), Is.Null);
        }
        Assert.That(pulls, Is.GreaterThan(0));
    }

    [Test]
    public void EachPartOfAPhaseHasItsOwnPick()
    {
        var pandora = Mechanic("Pandora");
        // The whole phase starts where its first part does.
        for (var part = 1; part < pandora.StartPoints!.All.Count; part++)
        {
            pandora.StartPoints.Picked = part;
            RotationPicks.Set(pandora, JobId.Samurai, new RotationPick { Usual = part % 2 });
        }
        for (var part = 1; part < pandora.StartPoints.All.Count; part++)
        {
            pandora.StartPoints.Picked = part;
            Assert.That(RotationPicks.StartOf(pandora, JobId.Samurai), Is.SameAs(CommonStarts.Of(pandora, JobId.Samurai)!.Starts[part % 2].Start), pandora.StartPoints.All[part].Label);
        }
    }

    // Its first part begins later on, so that part's rotation isn't the whole phase's.
    [Test]
    public void AWholePhaseThatOpensBeforeItsFirstPartIsAStartOfItsOwn()
    {
        var parts = Mechanic("Pandora").StartPoints!.All;
        var late = new OpensLate(Mechanic("Pandora"), [parts[0], .. parts.Where(p => p.Start > 0f)]);
        Assert.That(RotationPicks.StartOf(late, JobId.Samurai), Is.Null, "the whole phase");
        RotationPicks.Set(late, JobId.Samurai, new RotationPick { Card = RotationCard.Fresh });
        late.StartPoints.Picked = 1;
        Assert.That(RotationPicks.StartOf(late, JobId.Samurai), Is.SameAs(CommonStarts.Of(late, JobId.Samurai)!.Starts[0].Start), late.StartPoints.All[1].Label);
    }

    private sealed class OpensLate(IScenario phase, IReadOnlyList<StartPoint> parts) : IScenario
    {
        private sealed class Points(IReadOnlyList<StartPoint> all) : IStartPoints
        {
            public IReadOnlyList<StartPoint> All => all;
            public int Picked { get; set; }
            public AfterStart Then { get; set; }
        }

        public string Name => phase.Name;
        public IPhase Phase => phase.Phase;
        public IReadOnlyList<IScenarioAi> AiStrats => [];
        public IStartPoints StartPoints { get; } = new Points(parts);
        IStartPoints? IScenario.StartPoints => StartPoints;
        public void Run(SimWorld world, int? selectedAi) { }
    }

    // As Dalamud writes the configuration and reads it at the next start of the game.
    [Test]
    public void PicksAndSavedStartsAreThereTheNextTime()
    {
        var apocalypse = Mechanic("Apocalypse");
        var mine = CommonStarts.Of(apocalypse, JobId.Samurai)!.Starts[0].Start.Copy();
        mine.Mp = 4321;
        var code = StartCode.Write(mine, JobId.Samurai);
        RotationPicks.Save(apocalypse, JobId.Samurai, "Late burst", code);
        RotationPicks.Save(apocalypse, JobId.Samurai, "Late burst", code);
        RotationPicks.Save(apocalypse, JobId.Samurai, "Other", code);
        RotationPicks.Forget(apocalypse, JobId.Samurai, "Other");
        RotationPicks.Set(apocalypse, JobId.Samurai, new RotationPick { Card = RotationCard.Own, Own = code, Name = "Late burst" });
        Plugin.Config.BotsUsePartyBuffs = false;

        var settings = new JsonSerializerSettings { TypeNameHandling = TypeNameHandling.Objects, TypeNameAssemblyFormatHandling = TypeNameAssemblyFormatHandling.Simple };
        Use(JsonConvert.DeserializeObject<Configuration>(JsonConvert.SerializeObject(Plugin.Config, settings), settings)!);
        Assert.Multiple(() =>
        {
            Assert.That(RotationPicks.StartOf(apocalypse, JobId.Samurai)?.Mp, Is.EqualTo(4321));
            Assert.That(RotationPicks.Of(apocalypse, JobId.Samurai).Name, Is.EqualTo("Late burst"));
            Assert.That(RotationPicks.Saved(apocalypse, JobId.Samurai).Select(s => s.Name), Is.EqualTo(new[] { "Late burst" }));
            Assert.That(RotationPicks.Saved(apocalypse, JobId.Ninja), Is.Empty);
            Assert.That(RotationPicks.For(apocalypse, (byte)JobId.Samurai), Is.Not.Null.And.Property(nameof(RunRotation.PartyTimes)).Null);
        });
    }

    // A pick this version can't read, or of a card there are fewer of now, plays the most common start.
    [Test]
    public void APickThatNoLongerFitsPlaysTheMostCommonStart()
    {
        var apocalypse = Mechanic("Apocalypse");
        var usual = CommonStarts.Of(apocalypse, JobId.Samurai)!.Starts[0].Start;
        foreach (var pick in (RotationPick[])[new() { Usual = 9 }, new() { Usual = -1 }, new() { Card = RotationCard.Own, Own = "gone" }, new() { Card = RotationCard.Own }])
        {
            RotationPicks.Set(apocalypse, JobId.Samurai, pick);
            Assert.That(RotationPicks.StartOf(apocalypse, JobId.Samurai), Is.SameAs(usual));
        }
    }
}
