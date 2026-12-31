using System.Globalization;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.SimObjects.Pets;
using AnoMech.Multiplayer;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// The pets the client is shown: each spawned as retail spawns it (SubKind 2, its owner, its Pet row as
// ObjectType), named the player's own by 257 (Dalamud's PetBuddy) with its row in the client's PetInfo
// by 260 (what the client's own action gates read), playing its own actions from its own entity on
// retail's timings, and gone when retail takes it.
public class PetTests
{
    private const uint NoTarget = 0xE0000000;
    // A frame either side of retail's midpoint.
    private const float Slack = 0.05f;

    private const uint SummonEos = 17215, SummonSeraph = 16545, Dissipation = 3587, WhisperingDawn = 16537, FeyIllumination = 16538, Consolation = 16546;
    private const ushort WhisperingDawnRegen = 315;
    private const uint RadiantAegis = 25799, SummonBahamut = 7427, SummonPhoenix = 25831, SummonSolarBahamut = 36992;
    private const uint AstralImpulse = 25820, FountainOfFire = 16514, UmbralImpulse = 36994, EnkindleBahamut = 7429;
    private const uint SummonIfrit = 25805, SummonIfritII = 25838;
    private const uint RookAutoturret = 2864, AutomatonQueen = 16501, LivingShadow = 16472;
    private const uint EosBase = 1008, SeraphBase = 10487, CarbuncleBase = 13498, RookBase = 3256, QueenBase = 10490, EsteemBase = 10489;

    private static RotationRig Rig(JobId job, byte level, bool party = false)
    {
        var rig = new RotationRig(job, level, party);
        rig.Fake.Timeline.Clock = () => rig.Time;
        return rig;
    }

    private static List<Dictionary<string, string>> Rows(RotationRig rig, string kind) => rig.Fake.Timeline.Rows.Where(r => r["kind"] == kind).ToList();

    private static Dictionary<string, string>? LastSpawn(RotationRig rig, uint bnpcBase) => Rows(rig, "spawn").LastOrDefault(r => r["id"] == bnpcBase.ToString());

    private static uint Entity(Dictionary<string, string> row) => uint.Parse(row["actor"], NumberStyles.HexNumber);

    private static float At(Dictionary<string, string> row) => float.Parse(row["t"], CultureInfo.InvariantCulture);

    // The pet's own ActionEffects, as (seconds after `from`, action id, lock); each one a peer replays.
    private static List<(float At, uint Id, float Lock)> Acts(RotationRig rig, uint pet, float from)
    {
        var acts = Rows(rig, "ability").Where(r => r["actor"] == pet.ToString("X8") && At(r) >= from - Slack)
            .Select(r => (At(r) - from, uint.Parse(r["id"]), float.Parse(r["anim_lock"], CultureInfo.InvariantCulture))).ToList();
        Assert.That(acts.Where(a => !SimAssets.AllowAction(a.Item2, "pet test")).Select(a => a.Item2), Is.Empty, "pet actions a peer refuses");
        return acts;
    }

    // A peer spawns only what its allowlist knows.
    [Test]
    public void APeerAcceptsEveryPet()
    {
        var kinds = Enum.GetValues<PetKind>().Select(PetIdentities.Of).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(kinds.Where(k => !SimAssets.IsKnown(SimAssetKind.BNpcBase, k.BNpcBase)).Select(k => k.Kind), Is.Empty);
            Assert.That(kinds.Where(k => !SimAssets.IsKnown(SimAssetKind.ModelChara, k.ModelChara)).Select(k => k.Kind), Is.Empty);
        });
    }

    private static List<Dictionary<string, string>> Controls(RotationRig rig, uint actor, string category)
        => rig.Fake.Timeline.Rows.Where(r => r["kind"] == "ac" && r["actor"] == actor.ToString("X8") && r["id"] == category).ToList();

    // ── Walking in ───────────────────────────────────────────────────────────

    [TestCase(JobId.Scholar, (byte)70, EosBase, 6)]
    [TestCase(JobId.Scholar, (byte)100, EosBase, 6)]
    [TestCase(JobId.Summoner, (byte)70, CarbuncleBase, 23)]
    [TestCase(JobId.Summoner, (byte)100, CarbuncleBase, 23)]
    public void AScholarOrSummonerWalksInWithItsPet(JobId job, byte level, uint bnpcBase, int row)
    {
        using var rig = Rig(job, level);
        var spawn = LastSpawn(rig, bnpcBase);
        var zoneIn = rig.Fake.BattleCharas.Buddy.ZoneIn;
        var shownAtSpawn = rig.PetBuddy?.IsDrawObjectVisible;
        rig.Wait(2f);
        Assert.Multiple(() =>
        {
            Assert.That(spawn, Is.Not.Null);
            // Spawned hidden like retail's, then faded in (0x10B), never popped in.
            Assert.That(shownAtSpawn, Is.False);
            Assert.That(rig.PetBuddy?.IsDrawObjectVisible, Is.True, "the walk-in pet is drawn");
            Assert.That(Controls(rig, Entity(spawn!), "0x10B"), Has.Count.EqualTo(1));
            Assert.That(Controls(rig, Entity(spawn!), "0x24"), Is.Empty);
            Assert.That(spawn!["detail"], Does.Contain($"sub_kind=2 object_type=0x{row:X}"));
            Assert.That(rig.Fake.BattleCharas.Find(Entity(spawn))?.OwnerId, Is.EqualTo(rig.PlayerEntityId));
            Assert.That(spawn["detail"], Does.Contain("display_flags=0x40028"));
            Assert.That(rig.PetRow, Is.EqualTo(row));
            Assert.That(rig.PetBuddy?.EntityId, Is.EqualTo(Entity(spawn)));
            Assert.That(zoneIn, Is.True);
            Assert.That(rig.Fake.BattleCharas.Buddy.ZoneIn, Is.False);
            Assert.That((rig.Fake.BattleCharas.Buddy.Order, rig.Fake.BattleCharas.Buddy.Stance, rig.Fake.BattleCharas.Buddy.Sic), Is.EqualTo(((byte)2, (byte)5, (byte)7)));
        });
    }

    [Test]
    public void OtherJobsWalkInWithoutAPet()
    {
        using var rig = Rig(JobId.WhiteMage, 100);
        Assert.Multiple(() =>
        {
            Assert.That(rig.PetRow, Is.EqualTo(0));
            Assert.That(rig.PetBuddy, Is.Null);
        });
    }

    // The firewall kept the last real zone's updates out: what the client still held is cleared.
    [Test]
    public void TheFirstSeatingClearsThePetTheClientStillHeld()
    {
        var fake = FakeGame.Install();
        DalamudServices.Install(nameof(Plugin.Log), TraceLog.Create(() => 0f));
        DalamudServices.Install(nameof(Plugin.Config), new Configuration());
        fake.BattleCharas.Player.ClassJob = (byte)JobId.WhiteMage;
        fake.BattleCharas.Buddy.SetBuddy(fake.BattleCharas.Player.EntityId, 23, 0x40001234, 1, 1);
        fake.BattleCharas.Buddy.SetPetInfo(23, 2, 5, 7, 0);
        var game = new Game();
        DalamudServices.Install(nameof(Plugin.Game), game);
        game.World.SeatParty(new LocalPartyProvider { Solo = true }.Roster((uint)JobId.WhiteMage));
        try
        {
            Assert.Multiple(() =>
            {
                Assert.That(fake.BattleCharas.Buddy.PetRow, Is.EqualTo(0));
                Assert.That(fake.BattleCharas.Buddy.HasPetBuddy, Is.False);
            });
        }
        finally { game.Dispose(); }
    }

    // Every summoned pet, the Rook and Seraph spawned 0x40028 too, is drawn once PopIn reveals it.
    [TestCase(JobId.Scholar, (byte)90, 0u, SummonSeraph)]
    [TestCase(JobId.Summoner, (byte)70, 0u, SummonBahamut)]
    [TestCase(JobId.Summoner, (byte)90, 0u, SummonIfritII)]
    [TestCase(JobId.Machinist, (byte)70, 2872u, RookAutoturret)]
    [TestCase(JobId.Machinist, (byte)100, 16500u, AutomatonQueen)]
    [TestCase(JobId.DarkKnight, (byte)100, 0u, LivingShadow)]
    public void ASummonedPetIsDrawnOnceRevealed(JobId job, byte level, uint battery, uint summon)
    {
        using var rig = Rig(job, level);
        for (var i = 0; battery != 0 && i < 3; i++) rig.Press(battery, after: 0.1f);
        rig.Press(summon, after: 2f);
        Assert.That(rig.PetBuddy?.IsDrawObjectVisible, Is.True);
    }

    // Every pet a player has out, walked in or called, has a body of its own: none is a human model
    // sent without the looks the client builds one from.
    [TestCase(JobId.Scholar, (byte)100, 0u, 0u)]
    [TestCase(JobId.Summoner, (byte)100, 0u, 0u)]
    [TestCase(JobId.Scholar, (byte)90, 0u, SummonSeraph)]
    [TestCase(JobId.Summoner, (byte)70, 0u, SummonBahamut)]
    [TestCase(JobId.Summoner, (byte)90, 0u, SummonPhoenix)]
    [TestCase(JobId.Summoner, (byte)100, 0u, SummonSolarBahamut)]
    [TestCase(JobId.Summoner, (byte)90, 0u, SummonIfritII)]
    [TestCase(JobId.Machinist, (byte)70, 2872u, RookAutoturret)]
    [TestCase(JobId.Machinist, (byte)100, 16500u, AutomatonQueen)]
    [TestCase(JobId.DarkKnight, (byte)100, 0u, LivingShadow)]
    [TestCase(JobId.Ninja, (byte)100, 0u, Bunshin)]
    public void NoPetIsDrawnInTheDefaultBody(JobId job, byte level, uint battery, uint summon)
    {
        using var rig = Rig(job, level);
        // Bunshin's shadow wears the player's own looks.
        rig.Fake.BattleCharas.Player.Appearance = new NpcAppearance(MainHand: 0x10001007A, Equipment: [0x1010E, 0x2010E],
            Customize: Enumerable.Range(1, 26).Select(i => (byte)i).ToArray());
        for (var i = 0; battery != 0 && i < 3; i++) rig.Press(battery, after: 0.1f);
        if (summon != 0) rig.Press(summon, after: 2f);
        else rig.Wait(2f);
        var pets = rig.Fake.BattleCharas.LiveNpcs.Where(n => n.OwnerId == rig.PlayerEntityId).ToList();
        Assert.That(pets, Is.Not.Empty);
        Assert.That(pets.Where(DefaultBody.Shows).Select(p => $"{p.Name} (ModelChara {p.ModelCharaId})"), Is.Empty);
    }

    // Living Shadow's Esteem is a human model in the same looks for every owner, as retail's spawn
    // carries them.
    [Test]
    public void LivingShadowsEsteemWearsRetailsLooks()
    {
        using var rig = Rig(JobId.DarkKnight, 100);
        rig.Press(LivingShadow, after: 2f);
        Assert.That(LastSpawn(rig, EsteemBase)?["detail"],
            Does.Contain(" appearance=mh:0x10001063F/eq1:0x123D6/cust:0100013201066C01FF291F000000002902050180A93200000000 "));
    }

    // A Summon Eos the client lets through while the sim holds a fairy means the client isn't
    // showing one: it gets a fresh fairy it can see, not nothing.
    [Test]
    public void SummonEosWithAFairyTheClientDoesntShowSummonsOneAfresh()
    {
        using var rig = Rig(JobId.Scholar, 100);
        var first = Entity(LastSpawn(rig, EosBase)!);
        rig.Game.World.Party.Pets.OwnerAction(rig.Player, SummonEos, (ulong)rig.Player.GameObjectId);
        rig.Wait(2f);
        Assert.Multiple(() =>
        {
            Assert.That(Rows(rig, "spawn").Count(r => r["id"] == EosBase.ToString()), Is.EqualTo(2));
            Assert.That(rig.PetBuddy?.EntityId, Is.Not.EqualTo(first));
            Assert.That(rig.PetBuddy?.IsDrawObjectVisible, Is.True);
            Assert.That(rig.PetRow, Is.EqualTo(6));
        });
    }

    // ── Scholar ──────────────────────────────────────────────────────────────

    [TestCase((byte)80)]
    [TestCase((byte)100)]
    public void SummonSeraphReplacesEosForTwentyTwoSecondsThenEosReturns(byte level)
    {
        using var rig = Rig(JobId.Scholar, level);
        var eos = Entity(LastSpawn(rig, EosBase)!);
        var pressed = rig.Time;
        rig.Press(SummonSeraph, after: 1f);
        var seraph = LastSpawn(rig, SeraphBase);
        var duringRow = rig.PetRow;
        var buddy = rig.PetBuddy?.EntityId;
        rig.Wait(21.5f);
        var back = LastSpawn(rig, EosBase);
        Assert.Multiple(() =>
        {
            Assert.That(Controls(rig, eos, "0xE"), Has.Count.EqualTo(1), "Eos plays its death");
            Assert.That(seraph, Is.Not.Null);
            Assert.That(At(seraph!) - pressed, Is.EqualTo(0.3f).Within(Slack));
            Assert.That(seraph["detail"], Does.Contain("display_flags=0x40028"));
            Assert.That(duringRow, Is.EqualTo(15));
            Assert.That(buddy, Is.EqualTo(Entity(seraph)));
            Assert.That(Rows(rig, "spawn").Count(r => r["id"] == EosBase.ToString()), Is.EqualTo(2));
            Assert.That(At(back!) - pressed, Is.EqualTo(22f + 0.25f).Within(Slack));
            Assert.That(back!["detail"], Does.Contain("display_flags=0x4002B"));
            Assert.That(rig.PetRow, Is.EqualTo(6));
        });
    }

    [Test]
    public void DissipationSendsEosOffAndItsBodyFadesThenDespawns()
    {
        using var rig = Rig(JobId.Scholar, 90);
        rig.Game.World.Party.SetInCombat(true);
        var eos = Entity(LastSpawn(rig, EosBase)!);
        var pressed = rig.Time;
        rig.Press(Dissipation, after: 4f);
        var despawn = rig.Fake.Timeline.Rows.FirstOrDefault(r => r["kind"] == "despawn" && r["actor"] == eos.ToString("X8"));
        Assert.Multiple(() =>
        {
            Assert.That(rig.PetRow, Is.EqualTo(0));
            Assert.That(rig.PetBuddy, Is.Null);
            Assert.That(Controls(rig, eos, "0x27"), Has.Count.EqualTo(1), "corpse fade");
            Assert.That(despawn, Is.Not.Null);
            Assert.That(At(despawn!) - pressed, Is.EqualTo(3.65f).Within(Slack));
        });
    }

    [TestCase((byte)70, 803u)]
    [TestCase((byte)100, 803u)]
    public void TheFairysOrderPlaysFromTheFairy(byte level, uint petAction)
    {
        using var rig = Rig(JobId.Scholar, level, party: true);
        var eos = Entity(LastSpawn(rig, EosBase)!);
        var pressed = rig.Time;
        rig.Press(WhisperingDawn, after: 1f);
        var acts = Acts(rig, eos, pressed);
        Assert.That(acts, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(acts[0].Id, Is.EqualTo(petAction));
            Assert.That(acts[0].At, Is.EqualTo(0.17f).Within(Slack));
            Assert.That(acts[0].Lock, Is.EqualTo(1.6f).Within(0.01f));
        });
    }

    [Test]
    public void AnOrderUnderSeraphIsSeraphsOwn()
    {
        using var rig = Rig(JobId.Scholar, 90, party: true);
        rig.Press(SummonSeraph, after: 1f);
        var seraph = Entity(LastSpawn(rig, SeraphBase)!);
        var pressed = rig.Time;
        rig.Press(WhisperingDawn, after: 2.5f);
        Assert.That(Acts(rig, seraph, pressed).Select(a => a.Id), Is.EqualTo(new[] { 16550u }));
    }

    // An order waits for what she is still at, and for a summoned Seraph to be ready.
    [Test]
    public void AnOrderWaitsUntilTheFairyIsFree()
    {
        using var rig = Rig(JobId.Scholar, 100, party: true);
        var eos = Entity(LastSpawn(rig, EosBase)!);
        var pressed = rig.Time;
        rig.Press(WhisperingDawn, after: 0.7f);
        rig.Press(FeyIllumination, after: 3f);
        var eosActs = Acts(rig, eos, pressed);
        pressed = rig.Time;
        rig.Press(SummonSeraph, after: 0.7f);
        rig.Press(Consolation, after: 3f);
        var seraphActs = Acts(rig, Entity(LastSpawn(rig, SeraphBase)!), pressed);
        Assert.Multiple(() =>
        {
            Assert.That(eosActs, Has.Count.EqualTo(2));
            Assert.That(eosActs[1].At, Is.EqualTo(0.17f + 1.6f).Within(2 * Slack));
            Assert.That(seraphActs, Has.Count.EqualTo(1));
            Assert.That(seraphActs[0].At, Is.InRange(2.3f, 2.6f));
        });
    }

    // Replaced before her order has reached anyone, it is lost: nobody keeps it and it can be given again.
    [TestCase(0.7f, false)]
    [TestCase(2f, true)]
    public void AnOrderIsLostWhenTheFairyLeavesTooSoon(float after, bool lands)
    {
        using var rig = Rig(JobId.Scholar, 100, party: true);
        rig.Press(WhisperingDawn, after: after);
        rig.Press(SummonSeraph, after: 2f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(WhisperingDawnRegen), Is.EqualTo(lands));
            Assert.That(rig.Others.All(m => HealerView.Shown(m, WhisperingDawnRegen) is not null), Is.EqualTo(lands));
            Assert.That(rig.Recast(WhisperingDawn).Total > 0f, Is.EqualTo(lands));
        });
    }

    // Retail removes the pet in the tick of its owner's death and nothing brings it back.
    [Test]
    public void TheOwnersDeathTakesThePetForGood()
    {
        using var rig = Rig(JobId.Scholar, 90);
        var eos = Entity(LastSpawn(rig, EosBase)!);
        rig.Player.Die("test");
        rig.Frame();
        var row = rig.PetRow;
        rig.Wait(35f);
        Assert.Multiple(() =>
        {
            Assert.That(row, Is.EqualTo(0));
            Assert.That(Controls(rig, eos, "0xE"), Has.Count.EqualTo(1));
            Assert.That(rig.PetRow, Is.EqualTo(0));
            Assert.That(Rows(rig, "spawn").Count(r => r["id"] == EosBase.ToString()), Is.EqualTo(1));
        });
    }

    [Test]
    public void SummonEosBringsTheFairyBackAfterADeath()
    {
        using var rig = Rig(JobId.Scholar, 90);
        rig.Player.Die("test");
        rig.Frame();
        rig.Game.World.Party.EndRun();
        rig.Frame();
        Assert.That(rig.PetRow, Is.EqualTo(0));
        var pressed = rig.Time;
        rig.Press(SummonEos, after: 2.5f);
        var eos = LastSpawn(rig, EosBase);
        Assert.Multiple(() =>
        {
            Assert.That(rig.PetRow, Is.EqualTo(6));
            Assert.That(At(eos!) - pressed, Is.EqualTo(1f + 0.4f).Within(2 * Slack), "0.4 s after the cast lands, half a second before its bar ends");
        });
    }

    // ── Pet commands ─────────────────────────────────────────────────────────

    [Test]
    public void PlaceStayAndHeelMoveThePetAndSetItsOrder()
    {
        using var rig = Rig(JobId.Scholar, 90);
        var eos = rig.Game.World.Party.Pets.PetOf(rig.Player)!;
        var point = rig.Game.World.Coordinates.ToGlobal(new Vector3(8f, 0f, 8f));
        rig.PetCommand(3, point);
        var placedOrder = rig.Fake.BattleCharas.Buddy.Order;
        rig.Wait(4f);
        var placed = Vector3.Distance(eos.Position, new Vector3(8f, 0f, 8f));
        rig.PetCommand(2);
        rig.Wait(4f);
        Assert.Multiple(() =>
        {
            Assert.That(placedOrder, Is.EqualTo(3));
            Assert.That(placed, Is.LessThan(0.5f));
            Assert.That(rig.Fake.BattleCharas.Buddy.Order, Is.EqualTo(2));
            Assert.That(Vector3.Distance(eos.Position, rig.Player.Position), Is.LessThan(2.5f));
        });
    }

    // Away sends the fairy off the field: the client is told it has none, nothing brings it back, the
    // next pull walks in without it, and Summon Eos returns a visible one that walks in again after.
    [Test]
    public void AwaySendsTheFairyOffUntilSummonEos()
    {
        using var rig = Rig(JobId.Scholar, 90);
        var eos = Entity(LastSpawn(rig, EosBase)!);
        rig.Wait(1f);
        rig.PetCommand(1);
        var (row, buddy) = (rig.PetRow, rig.PetBuddy);
        rig.Wait(35f);
        var rowLater = rig.PetRow;
        rig.Game.World.Party.EndRun();
        rig.Game.World.SeatParty(new LocalPartyProvider { Solo = true }.Roster((uint)JobId.Scholar));
        rig.Wait(2f);
        var rowNextPull = rig.PetRow;
        var spawnsBeforeSummon = Rows(rig, "spawn").Count(r => r["id"] == EosBase.ToString());
        // Its 1.5 s cast, the spawn 0.4 s later, PopIn 0.85 s after that.
        rig.Press(SummonEos, after: 3.5f);
        var (rowSummoned, shownSummoned, spawnsSummoned) = (rig.PetRow, rig.PetBuddy?.IsDrawObjectVisible, Rows(rig, "spawn").Count(r => r["id"] == EosBase.ToString()));
        rig.Game.World.Party.EndRun();
        rig.Game.World.SeatParty(new LocalPartyProvider { Solo = true }.Roster((uint)JobId.Scholar));
        rig.Wait(2f);
        Assert.Multiple(() =>
        {
            Assert.That(row, Is.EqualTo(0));
            Assert.That(buddy, Is.Null);
            Assert.That(Controls(rig, eos, "0xE"), Has.Count.EqualTo(1), "Eos leaves as retail's removals do");
            Assert.That(rowLater, Is.EqualTo(0), "no return");
            Assert.That(rowNextPull, Is.EqualTo(0), "the next pull walks in without her");
            Assert.That(spawnsBeforeSummon, Is.EqualTo(1));
            Assert.That(spawnsSummoned, Is.EqualTo(2));
            Assert.That(rowSummoned, Is.EqualTo(6));
            Assert.That(shownSummoned, Is.True);
            Assert.That(rig.PetRow, Is.EqualTo(6), "summoned again, she walks in with the next pull");
        });
    }

    // ── Summoner ─────────────────────────────────────────────────────────────

    [Test]
    public void RadiantAegisIsCarbunclesOwnAction()
    {
        using var rig = Rig(JobId.Summoner, 90);
        var carbuncle = Entity(LastSpawn(rig, CarbuncleBase)!);
        var pressed = rig.Time;
        rig.Press(RadiantAegis, after: 1f);
        var acts = Acts(rig, carbuncle, pressed);
        Assert.That(acts, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(acts[0].Id, Is.EqualTo(25841u));
            Assert.That(acts[0].At, Is.EqualTo(0.31f).Within(Slack));
            Assert.That(acts[0].Lock, Is.EqualTo(0.6f).Within(0.01f));
        });
    }

    // Four attacks a trance.
    [TestCase((byte)70, SummonBahamut, 6982u, AstralImpulse, 7428u, new[] { 3.16f, 6.32f, 9.48f, 12.11f })]
    [TestCase((byte)80, SummonPhoenix, 10488u, FountainOfFire, 16519u, new[] { 3.61f, 6.24f, 9.40f, 12.57f })]
    [TestCase((byte)100, SummonSolarBahamut, 16926u, UmbralImpulse, 36993u, new[] { 3.16f, 6.32f, 9.48f, 12.11f })]
    public void TheDemiAttacksFourTimesATrance(byte level, uint summon, uint demiBase, uint spell, uint attack, float[] at)
    {
        using var rig = Rig(JobId.Summoner, level);
        var summoned = rig.Time;
        rig.Press(summon, after: 2f);
        var demi = Entity(LastSpawn(rig, demiBase)!);
        for (var i = 0; i < 6; i++) rig.Press(spell, after: 2.2f);
        Assert.That(Acts(rig, demi, summoned).Where(a => a.Id == attack).Select(a => a.At), Is.EqualTo(at).Within(0.06f));
    }

    // It waits for its owner's first hit, then attacks within a moment and catches up.
    [Test]
    public void TheDemiWaitsForItsOwnersFirstHit()
    {
        using var rig = Rig(JobId.Summoner, 100);
        var summoned = rig.Time;
        rig.Press(SummonSolarBahamut, after: 7f);
        var solar = Entity(LastSpawn(rig, 16926)!);
        rig.Press(UmbralImpulse, after: 7.9f);
        var acts = Acts(rig, solar, summoned).Where(a => a.Id == 36993).Select(a => a.At).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(acts, Has.Count.EqualTo(4));
            Assert.That(acts[0], Is.InRange(7f, 7.6f));
            Assert.That(acts[1] - acts[0], Is.EqualTo(1.56f).Within(0.06f));
        });
    }

    // The demi attacks on its own clock; Enkindle's comes at once, and holds up the next.
    [TestCase((byte)70, SummonBahamut, 6982u, AstralImpulse, 7428u, EnkindleBahamut, 7449u, new[] { 3.16f, 6.32f, 9.48f })]
    [TestCase((byte)90, SummonPhoenix, 10488u, FountainOfFire, 16519u, 16516u, 16518u, new[] { 3.61f, 6.24f, 9.40f })]
    [TestCase((byte)100, SummonSolarBahamut, 16926u, UmbralImpulse, 36993u, 36998u, 36999u, new[] { 3.16f, 6.32f, 9.48f })]
    public void TheDemiAttacksOnItsOwnClock(byte level, uint summon, uint demiBase, uint spell, uint attack, uint enkindle, uint blast, float[] first)
    {
        using var rig = Rig(JobId.Summoner, level);
        var summoned = rig.Time;
        rig.Press(summon, after: 2f);
        var demi = Entity(LastSpawn(rig, demiBase)!);
        for (var i = 0; i < 3; i++) rig.Press(spell);
        // Between its third attack and its fourth.
        rig.Wait(summoned + 11.2f - rig.Time);
        var enkindled = rig.Time;
        rig.Press(enkindle, after: 7f);
        var spellActs = Acts(rig, demi, summoned).Where(a => a.Id == attack).ToList();
        var blastActs = Acts(rig, demi, enkindled).Where(a => a.Id == blast).ToList();
        Assert.Multiple(() =>
        {
            // The last falls due while the demi is still busy with Enkindle's.
            Assert.That(spellActs.Take(3).Select(a => a.At), Is.EqualTo(first).Within(Slack));
            Assert.That(spellActs, Has.Count.EqualTo(4));
            Assert.That(spellActs[3].At, Is.EqualTo(11.2f + 0.12f + 2.1f).Within(2 * Slack));
            Assert.That(spellActs.Select(a => a.Lock), Is.All.EqualTo(1.6f).Within(0.01f));
            Assert.That(blastActs.Select(a => a.At), Is.EqualTo(new[] { 0.12f }).Within(Slack));
            Assert.That(blastActs.Select(a => a.Lock), Is.EqualTo(new[] { 2.1f }).Within(0.01f));
        });
    }

    [Test]
    public void PhoenixOpensWithEverlastingFlight()
    {
        using var rig = Rig(JobId.Summoner, 90);
        var pressed = rig.Time;
        rig.Press(SummonPhoenix, after: 2f);
        var phoenix = Entity(LastSpawn(rig, 10488)!);
        Assert.That(Acts(rig, phoenix, pressed).Where(a => a.Id == 16517).Select(a => a.At), Is.EqualTo(new[] { 1f }).Within(Slack));
    }

    // Below 90 the egis are Ifrit-Egi and kin (rows 27-29) with a 2.1 s lock; from 90 Ruby Ifrit and kin
    // (30-32) with 4.1 s. It acts 2.1 s after the press and is gone 2 s later, from 90 4 s.
    [TestCase((byte)70, SummonIfrit, 13502u, 27, 25849u, 2.1f, 2.1f, 4.1f)]
    [TestCase((byte)80, SummonIfrit, 13502u, 27, 25849u, 2.1f, 2.1f, 4.1f)]
    [TestCase((byte)90, SummonIfritII, 13505u, 30, 25852u, 4.1f, 2.1f, 6.1f)]
    public void AnEgiActsOnceAndCarbuncleComesBack(byte level, uint summon, uint egiBase, int row, uint action, float animationLock, float acts, float leaves)
    {
        using var rig = Rig(JobId.Summoner, level);
        var pressed = rig.Time;
        rig.Press(summon, after: 3f);
        var egi = LastSpawn(rig, egiBase);
        var during = rig.PetRow;
        rig.Wait(3.5f);
        var carbuncle = LastSpawn(rig, CarbuncleBase);
        Assert.Multiple(() =>
        {
            Assert.That(egi, Is.Not.Null);
            Assert.That(during, Is.EqualTo(row));
            Assert.That(Acts(rig, Entity(egi!), pressed).Select(a => (a.Id, a.Lock)), Is.EqualTo(new[] { (action, animationLock) }));
            Assert.That(Acts(rig, Entity(egi!), pressed)[0].At, Is.EqualTo(acts).Within(Slack));
            Assert.That(At(carbuncle!) - pressed, Is.EqualTo(leaves + 0.25f).Within(Slack));
            Assert.That(rig.PetRow, Is.EqualTo(23));
        });
    }

    // Below 90 Ifrit runs in from farther out, and stays that much longer; the gauge says so too.
    [TestCase((byte)70, 3.9f)]
    [TestCase((byte)90, 2.1f)]
    public void AnEgiSentFromAfarRunsInFirst(byte level, float acts)
    {
        using var rig = Rig(JobId.Summoner, level);
        rig.Dummy.SetPosition(rig.Player.Position + new Vector3(0f, 0f, 12f + rig.Dummy.HitboxRadius));
        rig.Frame();
        var pressed = rig.Time;
        float? left = null;
        rig.Watch(() => { if (rig.Time - pressed > 1f && rig.Gauge.Summoner.SummonTimer == 0) left ??= rig.Time - pressed; });
        rig.Press(level < 90 ? SummonIfrit : SummonIfritII, after: 7f);
        var egi = Entity(LastSpawn(rig, level < 90 ? 13502u : 13505u)!);
        Assert.Multiple(() =>
        {
            Assert.That(Acts(rig, egi, pressed)[0].At, Is.EqualTo(acts).Within(Slack));
            Assert.That(left, Is.EqualTo(acts + (level < 90 ? 2f : 4f)).Within(Slack));
        });
    }

    // ── Machinist ────────────────────────────────────────────────────────────

    [Test]
    public void TheRookVolleysThenOverloadsAndGoes()
    {
        using var rig = Rig(JobId.Machinist, 70);
        var pressed = rig.Time;
        rig.Press(RookAutoturret, after: 19f);
        var rook = LastSpawn(rig, RookBase)!;
        var acts = Acts(rig, Entity(rook), pressed);
        var gone = rig.Fake.Timeline.Rows.First(r => r["kind"] == "despawn" && r["actor"] == rook["actor"]);
        Assert.Multiple(() =>
        {
            Assert.That(At(rook) - pressed, Is.EqualTo(0.75f).Within(Slack));
            Assert.That(rook["detail"], Does.Contain("display_flags=0x40028"));
            Assert.That(acts.First().Id, Is.EqualTo(2891u));
            Assert.That(acts.First().At, Is.EqualTo(2.7f).Within(Slack));
            Assert.That(acts.Last().Id, Is.EqualTo(7416u));
            Assert.That(acts.Last().At, Is.EqualTo(9.6f).Within(Slack));
            Assert.That(At(gone) - pressed, Is.EqualTo(14.3f + 3.65f).Within(Slack));
            Assert.That(rig.PetRow, Is.EqualTo(0));
        });
    }

    // Crowned Collider from 86; the Queen leaves at 20.5 s with it, 15.5 s without.
    [TestCase((byte)80, false, 15.5f)]
    [TestCase((byte)100, true, 20.5f)]
    public void TheQueenPunchesThenFinishes(byte level, bool collider, float goneAt)
    {
        using var rig = Rig(JobId.Machinist, level);
        rig.Dummy.SetPosition(new Vector3(0f, 0f, 2f));
        var pressed = rig.Time;
        rig.Press(AutomatonQueen, after: 21f);
        var queen = LastSpawn(rig, QueenBase)!;
        var acts = Acts(rig, Entity(queen), pressed);
        var death = Controls(rig, Entity(queen), "0xE").Single();
        Assert.Multiple(() =>
        {
            Assert.That(At(queen) - pressed, Is.EqualTo(0.7f).Within(Slack));
            Assert.That(acts.First().At, Is.EqualTo(5.75f).Within(Slack));
            Assert.That(acts.Single(a => a.Id == 16503).At, Is.EqualTo(13.5f).Within(Slack));
            Assert.That(acts.Any(a => a.Id == 25787), Is.EqualTo(collider));
            Assert.That(At(death) - pressed, Is.EqualTo(goneAt).Within(Slack));
        });
    }

    // ── Dark Knight ──────────────────────────────────────────────────────────

    [TestCase((byte)80, new uint[] { 17904, 38512, 17907, 17908, 17909, 17915 })]
    [TestCase((byte)90, new uint[] { 17904, 38512, 25881, 17908, 17909, 17915 })]
    [TestCase((byte)100, new uint[] { 17904, 38512, 25881, 17908, 17909, 36933 })]
    public void LivingShadowPlaysItsSequenceAndLeaves(byte level, uint[] sequence)
    {
        using var rig = Rig(JobId.DarkKnight, level);
        var pressed = rig.Time;
        rig.Press(LivingShadow, after: 24f);
        var esteem = LastSpawn(rig, EsteemBase)!;
        var acts = Acts(rig, Entity(esteem), pressed);
        var death = Controls(rig, Entity(esteem), "0xE").Single();
        Assert.Multiple(() =>
        {
            Assert.That(At(esteem) - pressed, Is.EqualTo(0.87f).Within(Slack));
            Assert.That(acts.Select(a => a.Id), Is.EqualTo(sequence));
            Assert.That(acts.Select(a => a.At), Is.EqualTo(Enumerable.Range(0, 6).Select(i => 6.9f + 2.2f * i)).Within(Slack));
            Assert.That(acts.Select(a => a.Lock), Is.All.EqualTo(2.2f).Within(0.01f));
            Assert.That(At(death) - pressed, Is.EqualTo(0.87f + 22.1f).Within(Slack));
        });
    }

    // ── Ninja ────────────────────────────────────────────────────────────────

    private const uint Bunshin = 16493, SpinningEdge = 2240, GustSlash = 2242, AeolianEdge = 2255, ArmorCrush = 3563, ThrowingDagger = 2247;
    private const uint DeathBlossom = 2254, PhantomKamaitachi = 25774, ForkedRaiju = 25777, FleetingRaiju = 25778;
    private const uint Ten = 2259, Chi = 2261, Ninjutsu = 2260, ShadowBase = 10897;
    private const ushort BunshinStatus = 1954;

    private static uint Shadow(RotationRig rig) => Entity(LastSpawn(rig, ShadowBase)!);

    private static List<Dictionary<string, string>> RowsOf(RotationRig rig, uint actor, float from)
        => rig.Fake.Timeline.Rows.Where(r => r["actor"] == actor.ToString("X8") && At(r) >= from - Slack).ToList();

    private static float F(Dictionary<string, string> row, string column) => float.Parse(row[column], CultureInfo.InvariantCulture);

    // Bunshin's shadow is a pet of the player's (row 19), spawned hidden in the player's looks 0.2 s after
    // the press and named by 257; it never reaches the client's PetInfo and is never made targetable.
    [TestCase((byte)80)]
    [TestCase((byte)90)]
    [TestCase((byte)100)]
    public void BunshinsShadowIsAHiddenPetInItsOwnersLooks(byte level)
    {
        using var rig = Rig(JobId.Ninja, level);
        var looks = new NpcAppearance(MainHand: 0x10001007A, OffHand: 0x10001007B, Equipment: [0x1010E, 0x2010E, 0x3010E, 0x4010E, 0x5010E, 0, 0, 0, 0, 0],
            Customize: Enumerable.Range(1, 26).Select(i => (byte)i).ToArray());
        rig.Fake.BattleCharas.Player.Appearance = looks with { Extras = new AppearanceExtras([1], [1], HatHidden: true) };
        var pressed = rig.Time;
        rig.Press(Bunshin, after: 0.5f);
        var spawn = LastSpawn(rig, ShadowBase);
        var config = (EnemySpawnConfig)rig.Fake.Timeline.Given.Where(g => ReferenceEquals(g.Row, spawn)).Select(g => ((SpawnData)g.Data).Config).Single();
        var shadow = rig.Fake.BattleCharas.Find(Entity(spawn!))!;
        Assert.Multiple(() =>
        {
            Assert.That(At(spawn!) - pressed, Is.EqualTo(0.2f).Within(Slack));
            Assert.That((shadow.OwnerId, shadow.SubKind, shadow.ObjectType), Is.EqualTo((rig.PlayerEntityId, (byte)2, 19u)));
            Assert.That((config.NameId, config.ModelCharaId, config.Level, config.Targetable), Is.EqualTo((8313u, 0u, level, false)));
            Assert.That(config.Appearance?.MainHand, Is.EqualTo(looks.MainHand));
            Assert.That(config.Appearance?.OffHand, Is.EqualTo(looks.OffHand));
            Assert.That(config.Appearance?.Equipment, Is.EqualTo(looks.Equipment));
            Assert.That(config.Appearance?.Customize, Is.EqualTo(looks.Customize));
            Assert.That(config.Appearance?.Extras, Is.Null);
            Assert.That(shadow.IsDrawObjectVisible, Is.False);
            Assert.That(rig.Fake.BattleCharas.Buddy.MemberPets.GetValueOrDefault(rig.PlayerEntityId), Is.EqualTo(shadow.EntityId));
            Assert.That(rig.PetRow, Is.EqualTo(0));
            Assert.That(Controls(rig, shadow.EntityId, "0x36"), Is.Empty);
            Assert.That(Controls(rig, shadow.EntityId, "0x24"), Is.Empty);
        });
    }

    // Each weaponskill that spends a stack is answered by the shadow's own action 0.115 s later, with
    // that action's retail lock; with the five spent and no Phantom Kamaitachi at 80 it is gone.
    [TestCase((byte)80)]
    [TestCase((byte)90)]
    [TestCase((byte)100)]
    public void EachWeaponskillUnderBunshinIsAnsweredByTheShadowsOwnAction(byte level)
    {
        using var rig = Rig(JobId.Ninja, level);
        rig.Press(Bunshin, after: 0.5f);
        var shadow = Shadow(rig);
        var pressed = new List<float>();
        foreach (var weaponskill in new[] { SpinningEdge, GustSlash, AeolianEdge, ThrowingDagger, DeathBlossom, ArmorCrush })
        {
            pressed.Add(rig.Time);
            rig.Press(weaponskill);
        }
        var acts = Acts(rig, shadow, pressed[0]);
        Assert.Multiple(() =>
        {
            Assert.That(acts.Select(a => a.Id), Is.EqualTo(new uint[] { 17413, 17414, 17415, 17418, 17419 }));
            Assert.That(acts.Select(a => a.At), Is.EqualTo(pressed.Take(5).Select(t => t - pressed[0] + 0.115f)).Within(Slack));
            Assert.That(acts.Select(a => a.Lock), Is.EqualTo(new[] { 1.97f, 1.93f, 2.23f, 2f, 1.57f }).Within(0.01f));
            Assert.That(rig.Has(BunshinStatus), Is.False);
        });
    }

    // The Raiju from 90: Forked Raiju's and Fleeting Raiju's own shadow actions.
    [TestCase((byte)90)]
    [TestCase((byte)100)]
    public void TheShadowAnswersTheRaiju(byte level)
    {
        using var rig = Rig(JobId.Ninja, level);
        for (var k = 0; k < 2; k++)
        {
            rig.Press(Ten, after: 0.5f);
            rig.Press(Chi, after: 0.5f);
            rig.Press(Ninjutsu);
        }
        rig.Press(Bunshin, after: 0.5f);
        var from = rig.Time;
        rig.Press(ForkedRaiju);
        rig.Press(FleetingRaiju);
        var acts = Acts(rig, Shadow(rig), from);
        Assert.Multiple(() =>
        {
            Assert.That(acts.Select(a => a.Id), Is.EqualTo(new uint[] { 25878, 25879 }));
            Assert.That(acts.Select(a => a.Lock), Is.EqualTo(new[] { 1.97f, 2.37f }).Within(0.01f));
            Assert.That(rig.Stacks(BunshinStatus), Is.EqualTo(3));
        });
    }

    // For each attack the shadow is set on its owner's spot facing the target and faded in, then faded
    // out again 0.15 s before its lock ends.
    [TestCase((byte)80)]
    [TestCase((byte)100)]
    public void TheShadowIsShownOnItsOwnersSpotForEachAttack(byte level)
    {
        using var rig = Rig(JobId.Ninja, level);
        rig.Press(Bunshin, after: 0.5f);
        var id = Shadow(rig);
        var shadow = rig.Fake.BattleCharas.Find(id)!;
        var player = rig.Fake.BattleCharas.Player;
        var hiddenBefore = !shadow.IsDrawObjectVisible;
        var pressed = rig.Time;
        rig.Press(SpinningEdge, after: 0.2f);
        var shownDuring = shadow.IsDrawObjectVisible;
        rig.Wait(2f);
        var rows = RowsOf(rig, id, pressed);
        var place = rows.FindIndex(r => r["kind"] == "set_pos");
        var fadeIn = rows.FindIndex(r => r["kind"] == "ac" && r["id"] == "0x5F4");
        var act = rows.FindIndex(r => r["kind"] == "ability");
        var fadeOut = rows.FindIndex(r => r["kind"] == "ac" && r["id"] == "0x5F3");
        var facing = new Placement(player.Position, 0f).Face(rig.Fake.BattleCharas.Find(rig.Dummy.EntityId)!.Position).Rotation;
        Assert.Multiple(() =>
        {
            Assert.That(hiddenBefore && shownDuring, Is.True);
            Assert.That(shadow.IsDrawObjectVisible, Is.False);
            Assert.That(new[] { place, fadeIn, act, fadeOut }.All(i => i >= 0), Is.True);
            Assert.That(place <= fadeIn && fadeIn < act && act < fadeOut, Is.True);
            Assert.That((F(rows[place], "x"), F(rows[place], "z")), Is.EqualTo((player.Position.X, player.Position.Z)));
            Assert.That(F(rows[place], "rot"), Is.EqualTo(facing).Within(0.01f));
            Assert.That(At(rows[act]) - pressed, Is.EqualTo(0.115f).Within(Slack));
            Assert.That(At(rows[fadeOut]) - At(rows[act]), Is.EqualTo(1.97f - 0.15f).Within(Slack));
        });
    }

    // "Your shadow deals wind damage": the player's Phantom Kamaitachi lists none, the shadow's 25775 does,
    // and its +10 Ninki is +5 at the press and +5 as the shadow's hit lands. Every shadow hit closes with
    // its own action's 0x1B entry.
    [TestCase((byte)90)]
    [TestCase((byte)100)]
    public void PhantomKamaitachisDamageIsTheShadows(byte level)
    {
        using var rig = Rig(JobId.Ninja, level);
        var own = new List<ActionEffectData>();
        ((FakeBattleChara)rig.Fake.BattleCharas.LocalPlayer).EffectReceived += own.Add;
        rig.Press(Bunshin, after: 0.5f);
        var shadow = Shadow(rig);
        var start = rig.Gauge.Ninja.Ninki;
        rig.Press(PhantomKamaitachi, after: 0f);
        rig.Frame();
        var atPress = rig.Gauge.Ninja.Ninki;
        rig.Wait(0.2f);
        var afterHit = rig.Gauge.Ninja.Ninki;
        rig.Wait(2.5f);
        var pressedEffect = own.Last(e => e.ActionId == PhantomKamaitachi);
        var hit = Effects(rig, shadow, 25775).Single();
        Assert.Multiple(() =>
        {
            Assert.That(pressedEffect.Targets!.SelectMany(t => t.Effects ?? []).Where(e => e.Type == DamageEntry), Is.Empty);
            Assert.That(DamageOn(hit, rig.Dummy), Is.GreaterThan(0));
            Assert.That(EntriesOf(hit, rig.Dummy).Last(), Is.EqualTo(new ActionEffectEntry(0x1B, 0, 0, 0, 0, 0x80, 25775)));
            Assert.That(atPress - start, Is.EqualTo(5));
            Assert.That(afterHit - start, Is.EqualTo(10));
        });
    }

    // "Ninki Gauge increases by 5 each time your shadow lands an attack": with its hit, not the press.
    [TestCase((byte)80)]
    [TestCase((byte)90)]
    [TestCase((byte)100)]
    public void TheShadowsNinkiLandsWithItsHit(byte level)
    {
        using var rig = Rig(JobId.Ninja, level);
        rig.Press(Bunshin, after: 0.5f);
        var shadow = Shadow(rig);
        var start = rig.Gauge.Ninja.Ninki;
        rig.Press(SpinningEdge, after: 0f);
        rig.Frame();
        var atPress = rig.Gauge.Ninja.Ninki;
        rig.Wait(0.2f);
        var hit = Effects(rig, shadow, 17413).Single();
        Assert.Multiple(() =>
        {
            Assert.That(atPress - start, Is.EqualTo(5));
            Assert.That(rig.Gauge.Ninja.Ninki - start, Is.EqualTo(10));
            Assert.That(DamageOn(hit, rig.Dummy), Is.GreaterThan(0));
        });
    }

    // With no stack and no Phantom Kamaitachi left it leaves 0.15 s after its last attack's lock: 0x69
    // on it and 257 cleared, the despawn 0.15 s later, and no death. Phantom Kamaitachi Ready (82) keeps it.
    [TestCase((byte)80, false)]
    [TestCase((byte)90, true)]
    [TestCase((byte)100, true)]
    public void TheShadowLeavesAfterItsLastAttack(byte level, bool kamaitachi)
    {
        using var rig = Rig(JobId.Ninja, level);
        rig.Press(Bunshin, after: 0.5f);
        var shadow = Shadow(rig);
        var last = 0f;
        for (var k = 0; k < 5; k++)
        {
            last = rig.Time;
            rig.Press(SpinningEdge);
        }
        rig.Wait(1f);
        var withdrawnBeforeKamaitachi = Controls(rig, shadow, "0x69").Count;
        var lockOfLast = 1.97f;
        if (kamaitachi)
        {
            last = rig.Time;
            rig.Press(PhantomKamaitachi);
            lockOfLast = 2.43f;
        }
        rig.Wait(3f);
        var withdraw = Controls(rig, shadow, "0x69");
        var despawn = RowsOf(rig, shadow, last).Where(r => r["kind"] == "despawn").ToList();
        Assert.Multiple(() =>
        {
            Assert.That(withdrawnBeforeKamaitachi, Is.EqualTo(kamaitachi ? 0 : 1));
            Assert.That(withdraw, Has.Count.EqualTo(1));
            Assert.That(At(withdraw[0]) - last, Is.EqualTo(0.115f + lockOfLast + 0.15f).Within(Slack));
            Assert.That(despawn, Has.Count.EqualTo(1));
            Assert.That(At(despawn[0]) - At(withdraw[0]), Is.EqualTo(0.15f).Within(Slack));
            Assert.That(Controls(rig, shadow, "0xE"), Is.Empty);
            Assert.That(rig.Fake.BattleCharas.Buddy.MemberPets.GetValueOrDefault(rig.PlayerEntityId), Is.EqualTo(NoTarget));
        });
    }

    // Unused, it leaves as Bunshin ends (30.7 s after the press), or Phantom Kamaitachi Ready (45.7 s) from 82.
    [TestCase((byte)80, 30.7f)]
    [TestCase((byte)90, 45.7f)]
    [TestCase((byte)100, 45.7f)]
    public void AnUnusedShadowLeavesAsTheLastOfItsStatusesEnds(byte level, float seconds)
    {
        using var rig = Rig(JobId.Ninja, level);
        var pressed = rig.Time;
        rig.Press(Bunshin, after: 47f);
        var withdraw = Controls(rig, Shadow(rig), "0x69");
        Assert.That(withdraw.Select(r => At(r) - pressed), Is.EqualTo(new[] { seconds }).Within(Slack));
    }

    // ── Party bots ───────────────────────────────────────────────────────────

    // A bot's pet is named to the client as the bot's (257, mine 0) and kept off the client's own
    // PetInfo; it keeps to the bot's heel.
    [Test]
    public void ABotScholarsEosIsTheBotsAndFollowsIt()
    {
        using var rig = Rig(JobId.WhiteMage, 90, party: true);
        var scholar = rig.Game.World.Party.Get(PartyRole.ShieldHealer)!;
        var eos = rig.Game.World.Party.Pets.PetOf(scholar)!;
        var spawn = LastSpawn(rig, EosBase)!;
        scholar.MoveTo(scholar.Position + new Vector3(10f, 0f, 0f));
        rig.Wait(5f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Fake.BattleCharas.Find(Entity(spawn))?.OwnerId, Is.EqualTo(scholar.EntityId));
            Assert.That(rig.Fake.BattleCharas.Buddy.MemberPets.GetValueOrDefault(scholar.EntityId), Is.EqualTo(eos.EntityId));
            Assert.That(rig.Game.World.Party.Pets.PetEntityIdOf(scholar.EntityId), Is.EqualTo(eos.EntityId));
            Assert.That(rig.PetRow, Is.EqualTo(0));
            Assert.That(rig.PetBuddy, Is.Null);
            Assert.That(Vector3.Distance(eos.Position, scholar.Position), Is.LessThan(2.5f));
        });
    }

    // A bot Ninja's Bunshin calls its own shadow (257 the bot's, never the client's PetInfo), which answers
    // its weaponskills, each spending one of the bot's stacks.
    [Test]
    public void ABotNinjasShadowAnswersItsWeaponskills()
    {
        using var rig = Rig(JobId.WhiteMage, 100, party: true);
        var roster = new LocalPartyProvider().Roster((uint)JobId.WhiteMage).ToList();
        roster[(int)PartyRole.MeleeDpsB] = new BotSlot(PartyPresets.Standard[4] with { Name = "Ninja", ClassJob = (byte)JobId.Ninja });
        rig.Game.World.SeatParty(roster);
        rig.Frame();
        var ninja = (SimPartyNpc)rig.Game.World.Party.Get(PartyRole.MeleeDpsB)!;
        ninja.UseAction(Bunshin);
        rig.Wait(1f);
        var from = rig.Time;
        ninja.UseAction(SpinningEdge, rig.Dummy);
        rig.Wait(2.5f);
        var shadow = Shadow(rig);
        var acts = Acts(rig, shadow, from);
        Assert.Multiple(() =>
        {
            Assert.That(ninja.ClassJob, Is.EqualTo((byte)JobId.Ninja));
            Assert.That(rig.Fake.BattleCharas.Find(shadow)?.OwnerId, Is.EqualTo(ninja.EntityId));
            Assert.That(rig.Fake.BattleCharas.Buddy.MemberPets.GetValueOrDefault(ninja.EntityId), Is.EqualTo(shadow));
            Assert.That(rig.PetRow, Is.EqualTo(0));
            Assert.That(acts.Select(a => (a.Id, a.At)), Is.EqualTo(new[] { (17413u, 0.115f) }).Using<(uint, float)>((a, b) => a.Item1 == b.Item1 && MathF.Abs(a.Item2 - b.Item2) <= Slack));
            Assert.That(DamageOn(Effects(rig, shadow, 17413).Single(), rig.Dummy), Is.GreaterThan(0));
            Assert.That(ninja.FindStatus(BunshinStatus)?.StatusParam, Is.EqualTo(4));
        });
    }

    // ── What a pet's action does ─────────────────────────────────────────────

    private const uint AkhMorn = 7449, FeyBlessing = 16543, ArmPunch = 16504, AirAnchor = 16500;
    private const uint DemiBahamutBase = 6982, IfritEgiBase = 13502, RubyIfritBase = 13505;
    private const byte DamageEntry = 0x03, HealEntry = 0x04, StatusEntry = 0x0E;

    // The pet's ActionEffects of one action, as the client got them.
    private static List<ActionEffectData> Effects(RotationRig rig, uint pet, uint actionId)
        => rig.Fake.Timeline.Given.Where(g => g.Row["kind"] == "ability" && g.Row["actor"] == pet.ToString("X8"))
            .Select(g => g.Data).OfType<ActionEffectData>().Where(e => e.ActionId == actionId).ToList();

    private static IReadOnlyList<ActionEffectEntry> EntriesOf(ActionEffectData effect, SimCharacter who)
        => effect.Targets!.Where(t => t.Id == who.GameObjectId).Select(t => t.Effects ?? []).FirstOrDefault() ?? [];

    private static uint Amount(ActionEffectEntry e) => (e.Param4 & 0x40) != 0 ? (uint)e.Param3 << 16 | e.Value : e.Value;

    private static long DamageOn(ActionEffectData effect, SimCharacter who) => EntriesOf(effect, who).Where(e => e.Type == DamageEntry).Sum(e => (long)Amount(e));

    private static long Median(IEnumerable<long> values)
    {
        var sorted = values.Order().ToList();
        return sorted.Count == 0 ? 0 : sorted[sorted.Count / 2];
    }

    private const int Dexterity = 2, Intelligence = 4;

    // The owner's client stats: Lv100's representative ones (DamageModel) with critical hit and direct
    // hit at the level's base, so 5% crits and no direct hits.
    private static void SteadyStats(RotationRig rig, int mainAttribute, int main = 5084, bool physical = false)
    {
        int[] attributes = [mainAttribute, 44, 27, 22, physical ? 45 : 46, 19, physical ? 12 : 13];
        int[] values = [main, 2353, 420, 420, 600, 900, 146];
        for (var i = 0; i < attributes.Length; i++) rig.Client.Attributes[attributes[i]] = values[i];
    }

    private static SimEnemy Enemy(RotationRig rig, Vector3 at)
    {
        var enemy = rig.Game.World.SpawnEnemy(new EnemySpawnConfig(8722, Targetable: true, Placement: new Placement(at, 0f)))!;
        rig.Frame();
        return enemy;
    }

    // The demi's Akh Morn on the dummy at full potency, on the enemy beside it with the tooltip's 50%
    // falloff, and not on one out of its 5 y.
    [Test]
    public void ADemisAkhMornListsEveryEnemyHitWithFalloff()
    {
        using var rig = Rig(JobId.Summoner, 100);
        SteadyStats(rig, Intelligence);
        var near = Enemy(rig, new Vector3(1.5f, 0f, 4.5f));
        var far = Enemy(rig, new Vector3(30f, 0f, 30f));
        rig.Press(SummonBahamut, after: 1f);
        var demi = Entity(LastSpawn(rig, DemiBahamutBase)!);
        for (var i = 0; i < 6; i++) rig.Press(EnkindleBahamut, after: 2.2f);
        var blasts = Effects(rig, demi, AkhMorn);
        Assert.That(blasts, Has.Count.EqualTo(6));
        Assert.Multiple(() =>
        {
            Assert.That(blasts.Select(b => b.Targets![0].Id), Is.All.EqualTo(rig.Dummy.GameObjectId));
            Assert.That(blasts.Select(b => b.Targets!.Any(t => t.Id == near.GameObjectId)), Is.All.True);
            Assert.That(blasts.Select(b => b.Targets!.Any(t => t.Id == far.GameObjectId)), Is.All.False);
            Assert.That(blasts.Select(b => DamageOn(b, rig.Dummy)), Is.All.GreaterThan(0));
            Assert.That(blasts.Select(b => DamageOn(b, near)), Is.All.GreaterThan(0));
            // Half, with variance and the odd crit between them.
            Assert.That(blasts.Sum(b => DamageOn(b, near)), Is.LessThan(blasts.Sum(b => DamageOn(b, rig.Dummy)) * 0.75));
        });
    }

    // The pet's hit moves nothing: every EffectResult after it says the HP the sim holds.
    [Test]
    public void APetsHitLeavesTheHpBarToTheScript()
    {
        using var rig = Rig(JobId.Summoner, 90);
        var results = new List<SentResult>();
        rig.Fake.BattleCharas.ResultSent += results.Add;
        try
        {
            rig.Press(SummonBahamut, after: 1f);
            var before = rig.Dummy.Proxy!.Health;
            rig.Press(EnkindleBahamut, after: 2f);
            var toDummy = results.Where(r => r.EntityId == rig.Dummy.EntityId).ToList();
            Assert.Multiple(() =>
            {
                Assert.That(Effects(rig, Entity(LastSpawn(rig, DemiBahamutBase)!), AkhMorn).Select(b => DamageOn(b, rig.Dummy)), Is.All.GreaterThan(0));
                Assert.That(toDummy, Is.Not.Empty);
                Assert.That(toDummy.Select(r => r.Health), Has.All.EqualTo(before));
                Assert.That(rig.Dummy.Proxy!.Health, Is.EqualTo(before));
            });
        }
        finally { rig.Fake.BattleCharas.ResultSent = null; }
    }

    // Fey Blessing's heal rides on Eos's own action, one Heal per member it reaches.
    [Test]
    public void AFairysHealListsAHealOnEveryMemberItReaches()
    {
        using var rig = Rig(JobId.Scholar, 90, party: true);
        var eos = Entity(LastSpawn(rig, EosBase)!);
        rig.Press(FeyBlessing, after: 1f);
        var blessing = Effects(rig, eos, 16544).Single();
        var healed = blessing.Targets!.Where(t => (t.Effects ?? []).Any(e => e.Type == HealEntry && Amount(e) > 0)).Select(t => t.Id).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(healed, Does.Contain(rig.Player.GameObjectId));
            Assert.That(healed, Has.Count.GreaterThan(1));
        });
    }

    // Whispering Dawn's regen ticks (0x604) in the fairy's name, as the status it ticks for shows.
    [Test]
    public void TheFairysRegenTicksInHerName()
    {
        using var rig = Rig(JobId.Scholar, 90, party: true);
        rig.Press(WhisperingDawn, after: 4f);
        var ticks = rig.Fake.Timeline.Rows.Where(r => r["kind"] is "ac" or "ac_self" && r["id"] == "0x604").ToList();
        Assert.Multiple(() =>
        {
            Assert.That(ticks, Is.Not.Empty);
            Assert.That(ticks.Select(r => r["p"].Split(',')[2]), Has.All.EqualTo($"0x{rig.PetBuddy!.EntityId:X}"));
        });
    }

    // A bot's fairy carries its order's status to the members around it, as the player's does.
    [Test]
    public void ABotScholarsFairyCarriesItsOrdersStatus()
    {
        using var rig = Rig(JobId.WhiteMage, 90, party: true);
        var scholar = (SimPartyNpc)rig.Game.World.Party.Get(PartyRole.ShieldHealer)!;
        var eos = rig.Game.World.Party.Pets.PetOf(scholar)!;
        Assert.That(scholar.UseAction(WhisperingDawn), Is.True);
        rig.Wait(1f);
        var dawn = Effects(rig, eos.EntityId, 803).Single();
        var given = dawn.Targets!.Where(t => (t.Effects ?? []).Any(e => e.Type == StatusEntry && e.Value == 315)).Select(t => t.Id).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(given, Does.Contain(scholar.GameObjectId));
            Assert.That(given, Has.Count.GreaterThan(1));
        });
    }

    // Carbuncle's Radiant Aegis carries the barrier it puts on its owner.
    [Test]
    public void RadiantAegisLandsWithCarbunclesAction()
    {
        using var rig = Rig(JobId.Summoner, 90);
        var carbuncle = Entity(LastSpawn(rig, CarbuncleBase)!);
        rig.Press(RadiantAegis, after: 1f);
        var aegis = Effects(rig, carbuncle, 25841).Single();
        Assert.Multiple(() =>
        {
            Assert.That(EntriesOf(aegis, rig.Player).Any(e => e.Type == StatusEntry && e.Value == 2702), Is.True);
            Assert.That(rig.Has(2702), Is.True);
        });
    }

    [Test]
    public void LivingShadowsHitsCarryDamage()
    {
        using var rig = Rig(JobId.DarkKnight, 100);
        rig.Press(LivingShadow, after: 24f);
        var esteem = Entity(LastSpawn(rig, EsteemBase)!);
        var hits = new uint[] { 17904, 38512, 25881, 17908, 17909, 36933 }.Select(id => Effects(rig, esteem, id).Single()).ToList();
        Assert.That(hits.Select(h => DamageOn(h, rig.Dummy)), Is.All.GreaterThan(0));
    }

    // The owner's Summon Ifrit II shows its own statuses; Inferno's damage is Ruby Ifrit's.
    [Test]
    public void AnOrdersOwnActionEffectLeavesTheDamageToThePet()
    {
        using var rig = Rig(JobId.Summoner, 90);
        var own = new List<ActionEffectData>();
        ((FakeBattleChara)rig.Fake.BattleCharas.LocalPlayer).EffectReceived += own.Add;
        rig.Press(SummonIfritII, after: 3f);
        var summon = own.Last(e => e.ActionId == SummonIfritII);
        var inferno = Effects(rig, Entity(LastSpawn(rig, RubyIfritBase)!), 25852).Single();
        Assert.Multiple(() =>
        {
            Assert.That(summon.Targets!.SelectMany(t => t.Effects ?? []).Where(e => e.Type == DamageEntry), Is.Empty);
            Assert.That(DamageOn(inferno, rig.Dummy), Is.GreaterThan(0));
        });
    }

    // Below 90 Ifrit-Egi rushes into a 5 y cone: the target it was sent at is hit wherever it stood.
    [Test]
    public void AnEgiHitsTheTargetItWasSentAt()
    {
        using var rig = Rig(JobId.Summoner, 70);
        rig.Dummy.SetPosition(new Vector3(0f, 0f, 15f));
        rig.Frame();
        rig.Press(SummonIfrit, after: 5f);
        var inferno = Effects(rig, Entity(LastSpawn(rig, IfritEgiBase)!), 25849).Single();
        Assert.That(DamageOn(inferno, rig.Dummy), Is.GreaterThan(0));
    }

    // The same Akh Morn hits harder at every sync level, from the owner's level and its stats there.
    [Test]
    public void APetsDamageGrowsWithTheSyncLevel()
    {
        var smallest = new[] { (byte)70, (byte)80, (byte)90, (byte)100 }.Select(level =>
        {
            using var rig = Rig(JobId.Summoner, level);
            rig.Press(SummonBahamut, after: 1f);
            var demi = Entity(LastSpawn(rig, DemiBahamutBase)!);
            for (var i = 0; i < 5; i++) rig.Press(EnkindleBahamut, after: 2.2f);
            // The smallest is no critical hit.
            return Effects(rig, demi, AkhMorn).Select(b => DamageOn(b, rig.Dummy)).Min();
        }).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(smallest, Is.All.GreaterThan(0));
            Assert.That(smallest, Is.Ordered.Ascending.And.Unique);
        });
    }

    // A demi's or egi's hit is worth less than its owner's own at the same potency: Akh Morn's 1300 next to Astral Impulse's.
    [TestCase((byte)70, 0.775)]
    [TestCase((byte)80, 0.78)]
    [TestCase((byte)90, 0.78)]
    [TestCase((byte)100, 0.795)]
    public void ASummonHitsForLessThanItsOwner(byte level, double share)
    {
        var (demis, owners) = (new List<long>(), new List<long>());
        for (var press = 0; press < 40; press++)
        {
            using var rig = Rig(JobId.Summoner, level);
            SteadyStats(rig, Intelligence);
            rig.Press(SummonBahamut, after: 1.5f);
            var demi = Entity(LastSpawn(rig, DemiBahamutBase)!);
            ActionEffectData? own = null;
            ((FakeBattleChara)rig.Fake.BattleCharas.LocalPlayer).EffectReceived += e => own = e.ActionId == AstralImpulse ? e : own;
            rig.Press(AstralImpulse, after: 1f);
            rig.Press(EnkindleBahamut, after: 1f);
            Note(demis, Effects(rig, demi, AkhMorn).Single(), rig.Dummy);
            Note(owners, own!.Value, rig.Dummy);
        }
        Assert.That((double)(demis.Min() + demis.Max()) / (owners.Min() + owners.Max()) * (level < 100 ? 440 : 500) / 1300, Is.EqualTo(share).Within(share * 0.012));

        // Critical and direct hits left out: the rest are within 5% of their middle.
        static void Note(List<long> to, ActionEffectData effect, SimCharacter who)
        {
            if (EntriesOf(effect, who).First(e => e.Type == DamageEntry).Param0 == 0) to.Add(DamageOn(effect, who));
        }
    }

    // A pet has no stats: twice its owner's main stat, about twice its hits. Critical hits left out: one alone
    // hides most of the difference.
    [Test]
    public void APetHitsWithItsOwnersStats()
    {
        long AkhMorns(int intelligence)
        {
            var hits = new List<long>();
            for (var summon = 0; summon < 10; summon++)
            {
                using var rig = Rig(JobId.Summoner, 100);
                SteadyStats(rig, Intelligence, intelligence);
                rig.Press(SummonBahamut, after: 1f);
                var demi = Entity(LastSpawn(rig, DemiBahamutBase)!);
                for (var i = 0; i < 5; i++) rig.Press(EnkindleBahamut, after: 1f);
                hits.AddRange(Effects(rig, demi, AkhMorn)
                    .Where(b => EntriesOf(b, rig.Dummy).First(e => e.Type == DamageEntry).Param0 == 0).Select(b => DamageOn(b, rig.Dummy)));
            }
            return Median(hits);
        }
        var plain = AkhMorns(5084);
        var geared = AkhMorns(2 * 5084);
        Assert.Multiple(() =>
        {
            Assert.That(plain, Is.GreaterThan(0));
            Assert.That(geared, Is.GreaterThan(plain * 1.5));
        });
    }

    // The tooltip's potencies are at the 50 battery a summon costs, double at 100.
    [Test]
    public void TheQueenHitsHarderOnMoreBattery()
    {
        long Punches(int airAnchors)
        {
            using var rig = Rig(JobId.Machinist, 100);
            SteadyStats(rig, Dexterity, physical: true);
            rig.Dummy.SetPosition(new Vector3(0f, 0f, 2f));
            for (var i = 0; i < airAnchors; i++) rig.Press(AirAnchor, after: 0.1f);
            rig.Press(AutomatonQueen, after: 21f);
            return Effects(rig, Entity(LastSpawn(rig, QueenBase)!), ArmPunch).Sum(e => DamageOn(e, rig.Dummy));
        }
        var least = Punches(0);
        var full = Punches(5);
        Assert.Multiple(() =>
        {
            Assert.That(least, Is.GreaterThan(0));
            Assert.That(full, Is.GreaterThan(least * 1.5));
        });
    }
}
