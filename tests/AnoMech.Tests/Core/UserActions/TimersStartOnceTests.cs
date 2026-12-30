using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// Every timer a press starts reads its full time once: on the player it stands still until the action lands,
// on an enemy or another player it comes, or starts over, only then.
public class TimersStartOnceTests
{
    // The slowest to land takes 2 s; an aura is given again every 3.
    private const float Gap = 0.7f, Tail = 3f, OnePress = 2.5f;
    private const uint Biolysis = 16540, ChainStratagem = 7436, NoMercy = 16138, Dokumori = 36957;
    private const ushort BiolysisStatus = 1895, ChainStratagemStatus = 1221, NoMercyStatus = 1831, DokumoriStatus = 3849;

    private static IEnumerable<JobId> Jobs() => Enum.GetValues<JobId>().Where(j => j >= JobId.Paladin && j is not (JobId.Arcanist or JobId.Rogue or JobId.BlueMage));

    [TestCaseSource(nameof(Jobs))]
    public void NothingAPressGivesStartsTwice(JobId job)
    {
        using var rig = new RotationRig(job, 100, party: true);
        var characters = rig.Others.Select(o => (Who: "another player", Character: rig.Fake.BattleCharas.Find(o.EntityId)!))
            .Append(("the player", rig.Fake.BattleCharas.Player)).Append(("the enemy", rig.Fake.BattleCharas.Find(rig.Dummy.EntityId)!)).ToList();
        var shown = new Dictionary<(uint, ushort, uint), (float Left, float FullAt, ushort Param)>();
        var twice = new SortedSet<string>();
        var timed = new HashSet<ushort>();
        var pressedAt = 0f;
        rig.Watch(() =>
        {
            foreach (var (who, character) in characters)
                foreach (var (status, slot) in character.StatusSlots.Select((s, i) => (s, i)).Where(s => s.s.StatusId != 0 && s.s.RemainingTime != 0f))
                {
                    var key = (character.EntityId, status.StatusId, status.SourceEntityId);
                    var left = status.RemainingTime < 0f ? -status.RemainingTime : status.RemainingTime - character.StatusAges[slot];
                    timed.Add(status.StatusId);
                    var before = shown.GetValueOrDefault(key);
                    var startedOver = left > before.Left + 0.02f;
                    // Up again within one press, having run since that press first put it up. A stack more starts it over.
                    if (startedOver && before.FullAt >= pressedAt && before.FullAt > 0f && rig.Time - before.FullAt < OnePress && status.Param == before.Param)
                        twice.Add($"{Natives.Data.StatusName(status.StatusId)} ({status.StatusId}) on {who}");
                    shown[key] = (left, startedOver ? rig.Time : before.FullAt, status.Param);
                }
        });
        foreach (var id in DataminingGameData.JobActionIds((uint)job, 100))
        {
            pressedAt = rig.Time;
            rig.Press(id, Natives.Data.Action(id) is { CanTargetHostile: false, CanTargetParty: true, CanTargetSelf: false } ? rig.Others.First().GameObjectId
                : Natives.Data.Action(id) is { CanTargetHostile: false } ? rig.Player.GameObjectId : null, after: Gap);
        }
        rig.Wait(Tail);
        TestContext.Out.WriteLine($"{timed.Count} timers");
        Assert.That(timed, Has.Count.GreaterThan(2), "timers the job's buttons gave");
        Assert.That(twice, Is.Empty);
    }

    // The full time shows from the moment the server would have applied it; `atOnce` for the few it lists at the press.
    [TestCase(JobId.Scholar, Biolysis, BiolysisStatus, 30f, false)]
    [TestCase(JobId.Scholar, ChainStratagem, ChainStratagemStatus, 20f, false)]
    [TestCase(JobId.Ninja, Dokumori, DokumoriStatus, 20f, true)]
    public void AnEnemyShowsItAsItLands(JobId job, uint action, ushort status, float seconds, bool atOnce)
    {
        using var rig = new RotationRig(job, 100);
        var start = rig.Time;
        float? first = null, runs = null;
        rig.Watch(() =>
        {
            if (rig.Dummy.Proxy?.FindStatus(status) is not { } there) return;
            first ??= rig.Time - start;
            if (runs is null && there.RemainingTime > 0f)
            {
                runs = rig.Time - start;
                Assert.That(there.RemainingTime, Is.EqualTo(seconds).Within(0.05f));
            }
            else if (runs is null) Assert.That(there.RemainingTime, Is.EqualTo(-seconds));
        });
        rig.Press(action, after: 2f);
        Assert.That(first, atOnce ? Is.LessThan(0.1f) : Is.EqualTo(runs));
        Assert.That(runs, Is.InRange(0.3f, 1.5f));
    }

    [Test]
    public void ADotAppliedAgainKeepsItsOldTimeUntilItLands()
    {
        using var rig = new RotationRig(JobId.Scholar, 100);
        rig.Press(Biolysis, after: 10f);
        var start = rig.Time;
        var seen = new List<(float At, float Left)>();
        rig.Watch(() => seen.Add((rig.Time - start, rig.Dummy.Proxy?.FindStatus(BiolysisStatus)?.RemainingTime ?? 0f)));
        rig.Press(Biolysis, after: 2f);
        Assert.Multiple(() =>
        {
            Assert.That(seen.Where(s => s.At < 0.55f).Select(s => s.Left + s.At), Is.All.EqualTo(20.6f).Within(0.1f), "the old one's time");
            Assert.That(seen.Where(s => s.At > 0.7f).Select(s => s.Left + s.At), Is.All.EqualTo(30.6f).Within(0.1f), "the new one's");
        });
    }

    [Test]
    public void ThePlayersOwnShowsAtOnceAndStandsStillUntilItLands()
    {
        using var rig = new RotationRig(JobId.Gunbreaker, 100);
        var start = rig.Time;
        var seen = new List<(float At, float? Left)>();
        rig.Watch(() => seen.Add((rig.Time - start, rig.Status(NoMercyStatus)?.RemainingTime)));
        rig.Press(NoMercy, after: 2f);
        Assert.Multiple(() =>
        {
            Assert.That(seen.Where(s => s.At is > 0.05f and < 0.55f).Select(s => s.Left), Is.All.EqualTo(-20f));
            Assert.That(seen.Where(s => s.At > 0.7f).Select(s => s.Left + s.At), Is.All.EqualTo(20.6f).Within(0.1f));
        });
    }
}
