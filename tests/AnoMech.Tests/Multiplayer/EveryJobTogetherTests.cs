using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Umad.P5Kefka;

namespace AnoMech.Tests;

// A host and two guests press every button their jobs have, then go on casting while all of it comes due.
// Nobody's body goes missing on anybody's screen, and everyone's buttons still work.
public class EveryJobTogetherTests
{
    private const double FirstPress = 1, Between = 0.7, AfterACast = 0.15, CastsFor = 26, Fps = 30;
    private static readonly ConnectionProfile Link = TestRelay.Perfect with { UploadLatency = 0.04, DownloadLatency = 0.04, HostFps = Fps, PeerFps = Fps };
    private static readonly List<JobId> Jobs = Enum.GetValues<JobId>()
        .Where(j => j is not (JobId.Arcanist or JobId.Rogue or JobId.BlueMage) && DataminingGameData.JobActionIds((uint)j, 100).Any()).ToList();

    // Every job hosts once, with the two of other seats that have been guests the least.
    private static IEnumerable<TestCaseData> Parties()
    {
        var guests = Jobs.ToDictionary(j => j, _ => 0);
        foreach (var host in Jobs)
        {
            var party = guests.OrderBy(g => g.Value).Select(g => g.Key).Prepend(host).DistinctBy(SeatOf).Take(3).ToArray();
            foreach (var guest in party.Skip(1)) guests[guest]++;
            yield return new TestCaseData((object)party).SetArgDisplayNames(string.Join(" ", party));
        }
    }

    [Test]
    public void EveryJobIsAGuestToo()
        => Assert.That(Jobs.Except(Parties().SelectMany(p => ((JobId[])p.Arguments[0]!).Skip(1))), Is.Empty);

    [TestCaseSource(nameof(Parties))]
    public void NobodyVanishesAndEveryoneCanStillAct(JobId[] jobs)
    {
        List<List<uint>> buttons;
        using (new PluginServicesState())
        {
            FakeGame.Install();
            buttons = jobs.Select(j => DataminingGameData.JobActionIds((uint)j, 100).ToList()).ToList();
        }
        // What is put on the ground goes down once more at the end, to go off by itself while they cast.
        foreach (var b in buttons) b.AddRange(b.Where(a => Natives.Data.Action(a) is { TargetArea: true, CastSeconds: <= 0f }).ToList());
        var done = FirstPress + buttons.Max(b => b.Sum(Takes)) + CastsFor;
        var inputs = new List<(double At, int Client, Action<TestClient> Input)>();
        var missing = new List<string>();
        var refused = new List<string>();
        var without = new List<string>();
        for (var i = 0; i < jobs.Length; i++)
        {
            var (index, actions) = (i, buttons[i]);
            // A job without a spell goes on with its first button.
            var next = actions.Where(a => Seconds(a) is > 0f and < 2.6f).OrderByDescending(OnThemselves).Append(actions[0]).First();
            var last = actions.First(OnThemselves);
            var came = new HashSet<uint>();
            inputs.Add((FirstPress / 2, index, c => c.Fake.BattleCharas.EffectSent += (caster, e) => _ = caster == c.Fake.BattleCharas.Player.EntityId && e.SourceSequence != 0 && came.Add(e.ActionId)));
            // Each a little after the last, so that theirs come due while the others cast.
            var at = FirstPress + i * 0.2;
            foreach (var action in actions)
            {
                inputs.Add((at, index, c => { if (!Press(c, action)) refused.Add($"{c.Name}'s {Natives.Data.ActionName(action)}"); }));
                at += Takes(action);
            }
            for (; at < done; at += Math.Max(Takes(next), 1.5)) inputs.Add((at, index, c => Press(c, next)));
            inputs.Add((done, index, c =>
            {
                without.AddRange(actions.Distinct().Except(came).Select(a => $"{c.Name}'s {Natives.Data.ActionName(a)} ({a})"));
                came.Clear();
            }));
            // Again until it comes out: a cast begun just before is still on its bar.
            for (at = done + 1; at < done + 12; at += 3) inputs.Add((at, index, c => _ = came.Contains(last) || Press(c, last)));
            inputs.Add((done + 12, index, c =>
            {
                if (!came.Contains(last)) without.Add($"{c.Name}'s {Natives.Data.ActionName(last)} ({last}) at the end");
                missing.AddRange(c.Game.World.Party.FilledSlots()
                    .Where(s => c.Fake.BattleCharas.Find(s.member.EntityId) is not { HasDrawObject: true, IsDrawObjectVisible: true, Opacity: 1f })
                    .Select(s => $"{s.role} on {c.Name}'s screen"));
            }));
        }

        var run = MultiplayerRun.Play(typeof(UmadP5KefkaScenario), 0, 1, new PlayerSeat(SeatOf(jobs[0]), BotControlled: false),
            [new PlayerSeat(SeatOf(jobs[1]), BotControlled: false), new PlayerSeat(SeatOf(jobs[2]), BotControlled: false)], Link, Link, immortal: true,
            inputs: inputs, stopAt: (float)done + 14f, configure: c => PlayAs(c, jobs.First(j => SeatOf(j) == c.Seat)));
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.InputsLeft, Is.Zero);
        Assert.Multiple(() =>
        {
            Assert.That(refused, Is.Empty);
            Assert.That(without, Is.Empty, "pressed without effect");
            Assert.That(missing, Is.Empty);
        });
    }

    private static PartyRole SeatOf(JobId job) => job switch
    {
        JobId.Paladin or JobId.Warrior or JobId.DarkKnight or JobId.Gunbreaker => PartyRole.MainTank,
        JobId.WhiteMage or JobId.Scholar or JobId.Astrologian or JobId.Sage => PartyRole.RegenHealer,
        JobId.Bard or JobId.Machinist or JobId.Dancer => PartyRole.PhysRangedDps,
        JobId.BlackMage or JobId.Summoner or JobId.RedMage or JobId.Pictomancer => PartyRole.CasterDps,
        _ => PartyRole.MeleeDpsA,
    };

    private static bool OnThemselves(uint action) => Natives.Data.Action(action) is { CanTargetSelf: true };

    private static float Seconds(uint action) => Natives.Data.Action(action)?.CastSeconds ?? 0f;

    private static double Takes(uint action) => Math.Max(Between, Seconds(action) + AfterACast);

    // As the client takes it: not while casting, and a spell with its bar.
    private static bool Press(TestClient client, uint actionId)
    {
        if (client.Game.Player is not { Dead: false } player || client.Fake.BattleCharas.Player.IsCasting) return false;
        var action = Natives.Data.Action(actionId)!;
        var target = action.CanTargetSelf ? player
            : action.CanTargetParty ? client.Game.World.Party.FilledSlots().First(s => !ReferenceEquals(s.member, player)).member
            : (SimCharacter?)client.Game.World.Children.OfType<SimEnemy>().FirstOrDefault(Core.UserActions.ActionTargets.Hittable) ?? player;
        Vector3? ground = action.TargetArea ? client.Fake.BattleCharas.Player.Position : null;
        if (action.CastSeconds > 0f) return client.Fake.PlayerInput.ExecuteCast(actionId, (ulong)target.GameObjectId, ground);
        client.Fake.PlayerInput.Execute(actionId, (ulong)target.GameObjectId, ground);
        return true;
    }

    private static void PlayAs(TestClient client, JobId job) => client.Do(() =>
    {
        client.Fake.BattleCharas.Player.ClassJob = (byte)job;
        client.Fake.PlayerActionState.HasJobGauge = true;
        var module = new UserActions(Natives.PlayerInput);
        Natives.UserActions = module;
        module.Enable();
    });
}
