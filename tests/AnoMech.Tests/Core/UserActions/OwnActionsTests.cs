using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects.Pets;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// What the client is told its own player does, for every action of every job.
public class OwnActionsTests
{
    // A star or a bell stands 20 seconds.
    private const float LongEnough = 24f;
    private const float LockSeconds = 0.6f;
    private const byte GcdGroup = 58;
    // The disappearing a star or a dying enemy plays: a player's body stays gone for up to a minute.
    private const int Vanishes = 4573;

    // An action of the player's own that answers no press ends the spell they are casting, and the client then
    // refuses every button. The server's follow-ups come before the next spell can start.
    [TestCaseSource(nameof(Jobs))]
    public void NothingOfTheirsComesOnceTheyCouldBeCasting(JobId job)
    {
        using var rig = new RotationRig(job, 100, party: true, framesPerSecond: 20f);
        var (pressed, freeAt) = (0u, 0f);
        var late = new List<string>();
        var vanished = new List<string>();
        rig.Fake.BattleCharas.EffectSent += (caster, e) =>
        {
            if (caster != rig.PlayerEntityId) return;
            var what = $"{Natives.Data.ActionName(e.ActionId)} ({e.ActionId}) after {Natives.Data.ActionName(pressed)} ({pressed})";
            if (e.SourceSequence == 0 && rig.Time > freeAt) late.Add($"{what}, {rig.Time - freeAt:F1} s into the next spell");
            if (DataminingGameData.AnimationEnd(e.ActionId) == Vanishes) vanished.Add(what);
        };
        foreach (var action in DataminingGameData.JobActionIds((uint)job, 100).Except(PartyPets.PetActionIds).ToList())
        {
            var row = Natives.Data.Action(action)!;
            pressed = action;
            freeAt = rig.Time + (row.CooldownGroup == GcdGroup || row.AdditionalCooldownGroup == GcdGroup ? float.Max(RotationRig.Gcd, row.CastSeconds) : row.CastSeconds + LockSeconds);
            rig.Press(action, after: LongEnough);
        }
        Assert.Multiple(() =>
        {
            Assert.That(pressed, Is.Not.Zero);
            Assert.That(late, Is.Empty);
            Assert.That(vanished, Is.Empty);
        });
    }

    private static IEnumerable<JobId> Jobs() => Enum.GetValues<JobId>().Where(j => DataminingGameData.JobActionIds((uint)j, 100).Any());
}
