using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.M12s;
using AnoMech.Windows;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Tests.M12sPull;

namespace AnoMech.Tests;

// The signs One Ace has everyone put on themselves in Idyllic Dream, once they stand at the place of their copy or,
// for four of them, at the one they swap to.
public class M12sOneAceSignsTests
{
    private const M12sPart Start = M12sPart.IdyllicDream;
    private const float AllPressed = 283f, LastCall = 301f;

    // Clockwise from north.
    private static readonly Sign[] Signs = [Sign.Attack4, Sign.Attack1, Sign.Attack3, Sign.Attack2, Sign.Bind1, Sign.Ignore1, Sign.Bind2, Sign.Ignore2];

    [Test]
    public void TheBotsPressTheirsOneAfterTheOtherAtTheirPlaces([Range(1, 4)] int seed)
    {
        var pressed = new Dictionary<PartyRole, (float At, Sign Sign)>();
        var places = new Dictionary<PartyRole, Direction>();
        Play(seed, Jp, null, AllPressed + 1f, p =>
        {
            foreach (var role in PerRole.All)
                if (!pressed.ContainsKey(role) && p.World.Party.SignOn(p.Member(role)!) is { } sign) pressed[role] = (p.Time - On(0f, Start), sign);
            if (p.Crossed(On(AllPressed, Start))) foreach (var role in PerRole.All) places[role] = Direction.Snap(p.Member(role)!.Position);
        });
        Assert.That(pressed, Has.Count.EqualTo(8));
        Assert.Multiple(() =>
        {
            // A main tank who keeps holding him in the north still has their own place's.
            foreach (var role in PerRole.All.Where(role => role != MainTank)) Assert.That(pressed[role].Sign, Is.EqualTo(Signs[places[role].Index()]), $"{role}");
            Assert.That(pressed.Values.Select(p => p.Sign), Is.EquivalentTo(Signs));
            Assert.That(pressed.Values.Select(p => p.At), Has.All.InRange(276f, AllPressed));
            Assert.That(pressed.Values.Select(p => p.At), Is.Unique);
        });
    }

    [Test]
    public void OnlyOneAceMarksAnyone([Values(Na, Eu, Jp)] int strat, [Values] IdyllicDreamPlan plan)
    {
        var signs = 0;
        SelfMarkMacro? macro = null;
        Play(1, strat, plan, AllPressed + 1f, p =>
        {
            macro = ((ISelfMarkingStrat)p.Game.ActiveStrat!).SelfMarks;
            if (p.Crossed(On(AllPressed, Start))) signs = PerRole.All.Count(role => p.World.Party.SignOn(p.Member(role)!) is not null);
        });
        Assert.That((signs, macro is not null), Is.EqualTo(plan == IdyllicDreamPlan.OneAce ? (8, true) : (0, false)));
    }

    // The player's own card: the macro of the place they stand at, then what its sign has them do, as the bots do it.
    [Test]
    public void TheCardTellsWhatEachSignDoes([Values] PartyRole seat, [Values(1, 2)] int seed)
    {
        var cards = new Dictionary<float, SelfMarkPrompt?>();
        var (tether, bursts, stacks) = ("", new List<(float At, Vector3 Spot)>(), new List<Vector3>());
        var run = Play(seed, Jp, null, 378f, p =>
        {
            foreach (var at in new[] { 270f, 275.3f, 284f, 330f, 377.5f }) if (p.Crossed(On(at, Start))) cards[at] = SelfMarkCard.Current();
            var me = p.Member(seat)!;
            var slams = M12sDream.Slams(((M12sScenario)p.Game.ActiveScenario!).LastState!.Rolls, 0);
            if (p.Crossed(On(325.5f, Start)))
                foreach (var (from, to, _) in M12sPassedTethers.On(p.World).Where(t => t.To == me))
                    tether = $"{(Direction.Snap(from.Position).Index() % 2 == 0 == slams ? "stack" : "defamation")} {Direction.Snap(from.Position).Index() / 2}";
            for (var round = 0; round < 4; round++)
            {
                if (round % 2 == 0 == slams && p.Crossed(On(M12sIdyllicDream.SlamsAt[round] - 0.05f, Start))) stacks.Add(me.Position);
                if (round % 2 == 0 != slams && p.Crossed(On(M12sIdyllicDream.BurstsAt[round] - 0.05f, Start)) && me.Position.Z < -8f) bursts.Add((round / 2, me.Position));
            }
        }, player: seat);
        Assert.That(run.Passed, run.ToString);

        var sign = cards[284f]!.Mark!.Sign;
        var place = Array.IndexOf(Signs, sign);
        string[] quarters = ["north or north-east", "east or south-east", "south or south-west", "west or north-west"];
        var kind = tether.Split(' ')[0];
        Assert.Multiple(() =>
        {
            Assert.That(cards[270f], Is.Null, "before anyone knows their place");
            if (cards[275.3f] is { Press: { } press }) Assert.That(press.Marks[0].Sign, Is.EqualTo(sign), "the macro told is the one pressed");
            Assert.That(cards[284f]!.Job!.What, Is.EqualTo($"Take the {kind} tether, {quarters[int.Parse(tether.Split(' ')[1])]}"));
            Assert.That(cards[377.5f], Is.Null, "after the last of them");
            var side = stacks.All(at => at.X > 0f) ? "east" : "west";
            Assert.That(stacks.All(at => at.Z > 3f && at.X > 0f == (side == "east")), $"stacks at {string.Join(" ", stacks)}");
            if (kind == "stack") Assert.That((cards[330f]!.Job!.What, bursts.Count), Is.EqualTo(($"Stack south-{side}", 0)));
            else
            {
                Assert.That(cards[330f]!.Job!.What, Is.EqualTo($"{(bursts.Single().At == 0f ? "1st" : "2nd")} defamation, north-{side}"));
                Assert.That(cards[330f]!.Job!.How, Is.EqualTo($"stack south-{side}"));
                Assert.That(bursts.Single().Spot.X > 0f, Is.EqualTo(side == "east"));
            }
            Assert.That(((SelfMarkSpots)Macro(Jp).Picture).Clocks[sign], Is.EqualTo(place));
        });
    }

    // Someone who stands at their place and does nothing is told their macro until they're given its sign.
    [Test]
    public void WhoeverNeverPressesIsGivenTheirsBeforeTheNextClones()
    {
        var cards = new List<(float At, SelfMarkPrompt? Shown, Sign? Has)>();
        Play(1, Jp, null, LastCall + 1f, p =>
        {
            // North-east, whose macro is Attack 1's.
            if (p.Time > On(274f, Start)) p.Member(CasterDps)!.SetPosition(new Vector3(6f, 0f, -6f));
            foreach (var at in new[] { 276f, 284f, LastCall - 0.5f, LastCall + 0.5f })
                if (p.Crossed(On(at, Start))) cards.Add((at, SelfMarkCard.Current(), p.World.Party.SignOn(p.Member(CasterDps)!)));
        }, player: CasterDps, new Takeover(On(273f, Start), null));
        Assert.Multiple(() =>
        {
            foreach (var (at, shown, has) in cards.SkipLast(1)) Assert.That((shown?.Press?.Marks[0].Sign, has), Is.EqualTo(((Sign?)Sign.Attack1, (Sign?)null)), $"{at}");
            Assert.That(cards[^1].Has, Is.Not.Null);
            Assert.That(cards[^1].Shown?.Mark?.Sign, Is.EqualTo(cards[^1].Has));
        });
    }

    // Every client shows the same signs, and a guest's card is about their own.
    [Test]
    public void AGuestIsToldTheSameAsTheHost()
    {
        PlayerSeat host = new(MeleeDpsA, BotControlled: false);
        PlayerSeat[] guests = [new(MainTank, BotControlled: false), new(CasterDps, BotControlled: false), new(RegenHealer)];
        var signs = new Dictionary<string, List<PartyRole?>>();
        var cards = new Dictionary<PartyRole, (SelfMarkPrompt? Before, SelfMarkPrompt? After, Sign? Has)>();
        MultiplayerRun.Play(Fight(Start), Jp, 1, host, guests, immortal: true, stopAt: On(LastCall + 2f, Start), beforeFrame: client =>
        {
            HostPicks(client, Start);
            if (client.Game.ActiveScenario is null) return;
            var (now, me) = (client.Game.World.Events.Elapsed, client.Game.World.Party.Get(client.Seat)!);
            var person = client.Seat is MeleeDpsA or MainTank or CasterDps;
            if (person && now > On(273f, Start)) me.SetPosition(M12sUnderstudy.At(Direction.All[client.Seat == MeleeDpsA ? 2 : client.Seat == MainTank ? 0 : 5], 7f).Position);
            if (person && now >= On(276f, Start) && !cards.ContainsKey(client.Seat)) cards[client.Seat] = (SelfMarkCard.Current(), null, null);
            if (now < On(LastCall + 1f, Start) || !signs.TryAdd(client.Name, PerRole.All.Select(role => (PartyRole?)role).Where(role => client.Game.World.Party.SignOn(client.Game.World.Party.Get(role!.Value)!) is not null).ToList())) return;
            if (person) cards[client.Seat] = cards[client.Seat] with { After = SelfMarkCard.Current(), Has = client.Game.World.Party.SignOn(me) };
        });
        Assert.That(signs.Values, Has.Count.EqualTo(4).And.All.EquivalentTo(PerRole.All.Select(role => (PartyRole?)role)));
        Assert.That(new[] { MeleeDpsA, MainTank, CasterDps }.Select(seat => cards[seat].Before?.Press?.Marks[0].Sign), Is.EqualTo(new Sign?[] { Sign.Attack3, Sign.Attack4, Sign.Ignore1 }));
        foreach (var (seat, card) in cards) Assert.That(card.After?.Mark?.Sign, Is.EqualTo(card.Has), $"{seat}");
    }

    // Japan's waymarks are named with the places, since its groups go by them.
    [Test]
    public void ThePanelNamesTheWaymarksOfTheRegion()
    {
        Assert.That(Macro(Jp).Families.Select(f => f.Holders), Is.EqualTo(new[] { "North (A)", "North-east (2)", "East (B)", "South-east (3)", "South (C)", "South-west (4)", "West (D)", "North-west (1)" }));
        Assert.That(Macro(Na).Families.Select(f => f.Holders), Is.EqualTo(new[] { "North (A)", "North-east", "East (B)", "South-east", "South (C)", "South-west", "West (D)", "North-west" }));
    }

    private static SelfMarkMacro Macro(int strat)
    {
        var picked = new M12sSettings { Part = Start, IdyllicDreamWay = IdyllicDreamPlan.OneAce };
        M12sStrat[] all = [new M12sNaStrat(picked), new M12sEuStrat(picked), new M12sJpStrat(picked)];
        return all[strat].SelfMarks!;
    }

    private static ScenarioRun Play(int seed, int strat, IdyllicDreamPlan? plan, float until, Action<ScenarioProbe> probe, PartyRole? player = null, params Takeover[] takeovers)
        => ScenarioRun.Execute(Fight(Start), strat, Seed(seed), new ScenarioRunOptions
        {
            Start = StartAt(Start), StopAt = On(until, Start), Settings = s => ((M12sSettings)s).IdyllicDreamWay = plan, Probe = probe,
            PacketSpawnFrames = (10, 10), WriteArtifactsOnFailure = false, PlayerRole = player, Takeovers = takeovers,
        });
}
