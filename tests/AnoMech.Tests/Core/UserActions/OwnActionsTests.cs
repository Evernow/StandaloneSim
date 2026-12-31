using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Tests;

// What a player's own buttons do to their own body and buttons, for every job. The checks that no body
// vanishes and no cast breaks are PlayerTrouble's, on every test; these see to it that every button is pressed.
public class OwnActionsTests
{
    // The levels the fights are played at.
    private static readonly byte[] Levels = [70, 80, 90, 100];
    // A star or a bell stands 20 seconds.
    private const float LongEnough = 24f;
    private const float FramesPerSecond = 20f;
    private const uint StrikesEvery = 11;

    private static IEnumerable<JobId> Jobs() => Enum.GetValues<JobId>().Where(j => DataminingGameData.JobActionIds((uint)j, 100).Any());

    private static List<uint> ActionsOf(JobId job, byte level) => DataminingGameData.JobActionIds((uint)job, level).ToList();

    // Alone, with all it sets off left to come.
    [Test]
    public void NoButtonTurnsOnItsOwnPlayer([ValueSource(nameof(Jobs))] JobId job, [ValueSource(nameof(Levels))] byte level)
    {
        using var rig = new RotationRig(job, level, party: true, framesPerSecond: FramesPerSecond);
        var actions = ActionsOf(job, level);
        foreach (var action in actions) rig.Press(action, after: LongEnough);
        Assert.That(actions, Is.Not.Empty);
        StillPlays(rig, actions);
    }

    // As real pulls go: whatever is ready, one after another, many of them out at once, hit now and then.
    [Test]
    public void NoOrderOfButtonsDoes([ValueSource(nameof(Jobs))] JobId job, [Values(1, 2, 3)] int seed)
    {
        var rng = new Random(seed * 1000 + (int)job);
        using var rig = new RotationRig(job, Levels[rng.Next(Levels.Length)], party: true, framesPerSecond: FramesPerSecond);
        var actions = ActionsOf(job, rig.Client.Level);
        var spells = actions.Where(a => Natives.Data.Action(a)!.CastSeconds > 0f).ToList();
        for (var presses = 1u; rig.Time < 180f; presses++)
        {
            // Half of them spells, where the job has any: those are what breaks.
            var ready = (spells.Count > 0 && rng.Next(2) == 0 ? spells : actions).Where(a => rig.Client.ActionStatus(ActionType.Action, a, true) == 0).ToList();
            if (ready.Count == 0) rig.Wait(0.5f);
            else rig.Press(ready[rng.Next(ready.Count)], after: 0.6f + rng.NextSingle());
            if (presses % StrikesEvery == 0) rig.Strike([rig.Player]);
        }
        rig.Wait(LongEnough);
        StillPlays(rig, actions);
    }

    // On screen, and what they press next comes out.
    private static void StillPlays(RotationRig rig, List<uint> actions)
    {
        var refused = actions.Where(a => rig.Client.ActionStatus(ActionType.Action, a, true) == FakePlayerActionState.CastingRefusal).ToList();
        var landed = 0;
        rig.Fake.BattleCharas.EffectSent += (caster, e) => landed += caster == rig.PlayerEntityId && e.SourceSequence != 0 ? 1 : 0;
        rig.Press(actions.MaxBy(a => Natives.Data.Action(a)!.CastSeconds), after: 3f);
        var body = rig.Fake.BattleCharas.LocalPlayer.Body;
        Assert.Multiple(() =>
        {
            Assert.That((body.HasModel, body.Drawn, body.Opacity), Is.EqualTo((true, true, 1f)));
            Assert.That(refused, Is.Empty);
            Assert.That(landed, Is.EqualTo(1));
        });
    }
}
