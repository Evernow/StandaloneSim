using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Tests;

// What the fake client does to a player, as the real one does, so that no test can miss it.
public class OwnPlayerRulesTests
{
    private const uint Malefic = 25871, StellarExplosion = 7441, Benefic = 3594, Shukuchi = 2262, AutoAttack = 7;
    private const ushort StarVanishes = 4573, PlayAnimation = 0x197;
    private const ulong Nobody = 0xE0000000;

    private FakeGame game = null!;
    private FakeCharacter Player => game.BattleCharas.Player;

    [SetUp]
    public void InstallGame() => game = FakeGame.Install();

    private void Does(IBattleCharaProxy who, uint action, ushort sequence = 0)
        => who.ReceiveActionEffect(new ActionEffectData(action, ActionType.Action, 0.6f, (ushort)action, 0, 0, 0f, who.Position,
            AnimationTarget: who.GameObjectId, Targets: [], SourceSequence: sequence));

    private void Pass(float seconds)
    {
        for (var left = seconds; left > 0f; left -= 0.05f) game.Frame(0.05f, _ => { });
    }

    // ffxiv_dx11 0x9045C2: only its own player's, and only by an action that answers no press.
    [TestCase(true, (ushort)0, true)]
    [TestCase(true, (ushort)1, false)]
    [TestCase(false, (ushort)0, false)]
    public void AnActionNobodyPressedEndsThePlayersCastAndTheirButtons(bool own, ushort sequence, bool breaks)
    {
        var other = game.BattleCharas.SpawnDoppel(PartyPresets.Standard[(int)PartyRole.RegenHealer], 100, new Placement(Vector3.Zero, 0f), out _)!;
        Assert.That(game.PlayerInput.ExecuteCast(Malefic, Nobody), Is.True);
        Pass(0.5f);
        Does(own ? game.BattleCharas.LocalPlayer : other, Benefic, sequence);
        Assert.Multiple(() =>
        {
            Assert.That(Player.IsCasting, Is.EqualTo(!breaks));
            Assert.That(PlayerTrouble.Take(), Has.Count.EqualTo(breaks ? 1 : 0));
        });
        Pass(3f);
        Assert.Multiple(() =>
        {
            Assert.That(game.PlayerInput.ExecuteCast(Malefic, Nobody), Is.EqualTo(!breaks), "a later press");
            Assert.That(game.PlayerActionState.ActionStatus(ActionType.Action, Benefic, true), Is.EqualTo(breaks ? FakePlayerActionState.CastingRefusal : 0u));
        });
    }

    // Whether or not they happen to be casting: the next player will be.
    [TestCase(0.3f, false)]
    [TestCase(3f, true)]
    public void OneThatCouldHaveBrokenACastCounts(float after, bool counts)
    {
        Does(game.BattleCharas.LocalPlayer, Benefic, sequence: 1);
        Pass(after);
        Does(game.BattleCharas.LocalPlayer, Benefic);
        Assert.That(PlayerTrouble.Take(), Has.Count.EqualTo(counts ? 1 : 0));
    }

    [Test]
    public void AnAutoAttackNeverCounts()
    {
        Does(game.BattleCharas.LocalPlayer, Benefic, sequence: 1);
        Pass(5f);
        Does(game.BattleCharas.LocalPlayer, AutoAttack);
        Assert.That(PlayerTrouble.Take(), Is.Empty);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void AStarsBlastHidesThePlayerWhoDoesIt(bool own)
    {
        var who = own ? game.BattleCharas.LocalPlayer
            : game.BattleCharas.SpawnDoppel(PartyPresets.Standard[(int)PartyRole.RegenHealer], 100, new Placement(Vector3.Zero, 0f), out _)!;
        Does(who, StellarExplosion);
        Assert.That(who.Body.Opacity, Is.Zero);
        Assert.That(PlayerTrouble.Take(), Has.Count.EqualTo(1));
        Pass(46f);
        Assert.That(who.Body.Opacity, Is.EqualTo(1f));
    }

    [Test]
    public void SoDoesTheAnimationAlone()
    {
        game.BattleCharas.LocalPlayer.ActorControl(PlayAnimation, StarVanishes);
        Assert.That(game.BattleCharas.LocalPlayer.Body.Opacity, Is.Zero);
        Assert.That(PlayerTrouble.Take(), Has.Count.EqualTo(1));
    }

    // A Ninja's own leap fades them for a moment, and that is theirs.
    [Test]
    public void AnActionOfTheirOwnJobHidesNobody()
    {
        Does(game.BattleCharas.LocalPlayer, Shukuchi, sequence: 1);
        Assert.That(game.BattleCharas.LocalPlayer.Body.Opacity, Is.EqualTo(1f));
        Assert.That(PlayerTrouble.Take(), Is.Empty);
    }
}
