using AnoMech.Core.Native.Implementations.Pointers;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.UserActions;
using AnoMech.Windows.RotationStarts;

namespace AnoMech.Tests;

// A run that starts mid-rotation: the player's client shows what the picked card shows, and everything on it runs
// on from there as if they had played up to it.
public unsafe class RotationStartTests
{
    // A frame either side.
    private const float Slack = 0.12f;
    private const int SlackMs = 120, ManaSlack = 200;

    // The seconds a gauge counts down, by the byte they start at.
    private static readonly Dictionary<JobId, int[]> Countdowns = new()
    {
        [JobId.Scholar] = [2], [JobId.Summoner] = [0, 2], [JobId.Bard] = [0], [JobId.Machinist] = [0, 2], [JobId.Monk] = [6], [JobId.Dragoon] = [0],
        [JobId.Reaper] = [2], [JobId.Viper] = [6], [JobId.Paladin] = [2], [JobId.Gunbreaker] = [2], [JobId.DarkKnight] = [2, 4],
    };

    // The ones it counts up, to 20 s and a gain.
    private static readonly Dictionary<JobId, int> CountsUp = new() { [JobId.WhiteMage] = 2, [JobId.Sage] = 0 };

    private const string DotTick = "0x605";
    private static readonly HashSet<ushort> DamageOverTime = [1228, 3871, 163, 1881, 843, 248, 1837, 1838, 1871, 144, 1895, 189, 3883, 2616, 2615, 2614, 2719, 118, 1200, 1201];

    private static byte[] Shown(RotationRig rig)
    {
        var packet = rig.Client.Gauge;
        return new ReadOnlySpan<byte>(packet.Values, ActorGaugePacket.ValuesLength).ToArray();
    }

    // Only what the job's picture shows of it.
    private static byte[] Pictured(JobId job, int level, byte[] gauge) => JobPictures.Of(job, level)!.Clean(gauge);

    private static int Word(byte[] gauge, int at) => gauge[at] | gauge[at + 1] << 8;

    // A time its card shows: an egi on its way out is not one.
    private static int TimeAt(JobId job, int level, RotationStart start, int at) => Word(Pictured(job, level, start.Gauge), at) == 0 ? 0 : Word(start.Gauge, at);

    [Test]
    public void EveryMechanicHasStartsForEveryJob([ValueSource(typeof(EveryUsualStart), nameof(EveryUsualStart.Jobs))] JobId job)
    {
        var without = EveryUsualStart.Mechanics().Where(s => CommonStarts.Of(s, job) is not ({ Starts.Count: > 0, Players: > 0, AtPull: null } or { Starts.Count: 0, AtPull.Count: > 0 })).Select(CommonStarts.PointOf).ToList();
        Assert.That(without, Is.Empty);
        Assert.That(EveryUsualStart.Mechanics().Where(s => s.Moment!.IsPull != (CommonStarts.Of(s, job)!.AtPull is not null)).Select(CommonStarts.PointOf), Is.Empty, "only the fight's first mechanic starts as a fresh pull");
    }

    [Test]
    public void EveryStartLooksAsItsCard([ValueSource(typeof(EveryUsualStart), nameof(EveryUsualStart.Jobs))] JobId job)
    {
        var wrong = new List<string>();
        foreach (var (name, start, level) in EveryUsualStart.Of(job))
        {
            using var rig = new RotationRig(job, (byte)level, start: start);
            wrong.AddRange(Differences(rig, job, level, start).Select(d => $"{name}: {d}"));
        }
        Assert.That(wrong, Is.Empty);
    }

    [Test]
    public void ARepeatStartsTheSameAgain([ValueSource(typeof(EveryUsualStart), nameof(EveryUsualStart.Jobs))] JobId job)
    {
        var (_, start, level) = EveryUsualStart.Of(job).First();
        using var rig = new RotationRig(job, (byte)level, framesPerSecond: 20f, start: start);
        rig.Wait(25f);
        rig.Module.OnScenarioStart(start);
        rig.Frame();
        Assert.That(Differences(rig, job, level, start, slack: 0.25f), Is.Empty);
    }

    [Test]
    public void AFreshPullKeepsNothingOfAnEarlierStart([ValueSource(typeof(EveryUsualStart), nameof(EveryUsualStart.Jobs))] JobId job)
    {
        var (_, start, level) = EveryUsualStart.Of(job).MaxBy(s => s.Start.OnBoss.Sum(b => b.Seconds));
        using var fresh = new RotationRig(job, (byte)level);
        var sheet = JobSheets.Of(job, level)!;
        using var rig = new RotationRig(job, (byte)level, start: start, bossComesLate: true);
        rig.Wait(0.5f);
        rig.Module.OnScenarioStart();
        rig.Dummy.SetTargetable(true);
        rig.Wait(1f);
        Assert.Multiple(() =>
        {
            Assert.That(Pictured(job, level, Shown(rig)), Is.EqualTo(Pictured(job, level, Shown(fresh))));
            Assert.That(sheet.OnBoss.Where(b => rig.DummyStatus(b.Id) is not null).Select(b => b.Id), Is.Empty);
            Assert.That(sheet.Attacks.Concat(sheet.Others).Where(r => rig.Recast(r.Action).Total > 0f), Is.Empty);
            Assert.That(rig.Client.ComboAction, Is.Zero);
        });
    }

    private static List<string> Differences(RotationRig rig, JobId job, int level, RotationStart start, float slack = Slack)
    {
        var sheet = JobSheets.Of(job, level)!;
        var wrong = new List<string>();
        var (shown, card) = (Shown(rig), start.Gauge.ToArray());
        var timers = Countdowns.GetValueOrDefault(job, []).Concat(CountsUp.TryGetValue(job, out var up) ? [up] : []).ToList();
        // A song rolls for Repertoire at every 3 s left of it, the frame this looks at included.
        if (job == JobId.Bard && Word(shown, 0) / 3000 != Word(card, 0) / 3000) (card[4], card[5]) = (shown[4], shown[5]);
        foreach (var at in timers)
        {
            var wanted = TimeAt(job, level, start, at);
            if (Math.Abs(Word(shown, at) - wanted) > slack * 1000f) wrong.Add($"the gauge's time at {at} is {Word(shown, at)}, not {wanted}");
            card[at] = shown[at];
            card[at + 1] = shown[at + 1];
        }
        (shown, card) = (Pictured(job, level, shown), Pictured(job, level, card));
        // A dance's steps are rolled as it starts.
        if (!shown.SequenceEqual(card)) wrong.Add($"gauge {Convert.ToHexString(shown)}, not {Convert.ToHexString(card)}");
        if (sheet.UsesMana && Math.Abs((int)rig.Mana - start.Mp) > ManaSlack) wrong.Add($"{rig.Mana} MP, not {start.Mp}");
        foreach (var buff in sheet.Buffs)
            wrong.AddRange(Difference("on the player", buff.Id, rig.Status(buff.Id), RotationStart.Find(start.Own, buff.Id), slack));
        foreach (var mark in sheet.OnBoss)
            wrong.AddRange(Difference("on the boss", mark.Id, rig.DummyStatus(mark.Id), RotationStart.Find(start.OnBoss, mark.Id), slack));
        foreach (var recast in sheet.Attacks.Concat(sheet.Others))
        {
            var (elapsed, total) = rig.Recast(recast.Action);
            var wanted = MathF.Min(start.Recast(recast.Action), recast.Full);
            // The client counts a recast on through the charges the player doesn't have yet.
            var left = total > 0f ? recast.Full - elapsed : 0f;
            if (MathF.Abs(left - wanted) > slack) wrong.Add($"action {recast.Action} is {left:F1}s from ready, not {wanted:F1}s");
            if (total > 0f && MathF.Abs(total - recast.Seconds * recast.Slots) > slack) wrong.Add($"action {recast.Action} recasts over {total:F1}s");
        }
        if (rig.Client.ComboAction != start.Combo) wrong.Add($"combo {rig.Client.ComboAction}, not {start.Combo}");
        return wrong;
    }

    private static IEnumerable<string> Difference(string where, ushort id, AnoMech.Core.Native.Interfaces.StatusSlot? shown, HeldStatus? card, float slack)
    {
        if (shown is null != card is null) yield return $"status {id} {where} is {(shown is null ? "missing" : "not on the card")}";
        if (shown is not { } now || card is not { } held) yield break;
        if (MathF.Abs(now.RemainingTime - held.Seconds) > slack) yield return $"status {id} {where} has {now.RemainingTime:F1}s, not {held.Seconds:F1}s";
        if (held.Stacks > 0 && now.Param != held.Stacks) yield return $"status {id} {where} has {now.Param} stacks, not {held.Stacks}";
    }

    // Songs, dragons, demis, robots and the rest of what a gauge times ends when the card said it would.
    [Test]
    public void WhatTheGaugeTimesRunsOut([ValueSource(nameof(Timed))] JobId job)
    {
        var wrong = new List<string>();
        foreach (var (name, start, level) in EveryUsualStart.Of(job))
        {
            if (Countdowns[job].All(at => TimeAt(job, level, start, at) == 0)) continue;
            using var rig = new RotationRig(job, (byte)level, framesPerSecond: 20f, start: start);
            foreach (var seconds in (ReadOnlySpan<float>)[4f, 10f, 20f, 31f])
            {
                rig.Wait(seconds - rig.Time);
                foreach (var at in Countdowns[job])
                {
                    var wanted = Math.Max(TimeAt(job, level, start, at) - (int)(rig.Time * 1000f), 0);
                    var left = Word(Shown(rig), at);
                    if (Math.Abs(left - wanted) > SlackMs) wrong.Add($"{name}: after {seconds:F0}s the time at {at} is {left}, not {wanted}");
                }
            }
        }
        Assert.That(wrong, Is.Empty);
    }

    private static IEnumerable<JobId> Timed => Countdowns.Keys;

    [TestCase(JobId.WhiteMage, 4)]
    [TestCase(JobId.Sage, 2)]
    public void TheNextLilyOrAddersgallComesWhenItIsDue(JobId job, int countAt)
    {
        var wrong = new List<string>();
        foreach (var (name, start, level) in EveryUsualStart.Of(job))
        {
            var had = start.Gauge[countAt];
            if (had >= 3) continue;
            using var rig = new RotationRig(job, (byte)level, framesPerSecond: 20f, start: start);
            rig.Game.World.Party.SetInCombat(true);
            var due = 20f - Word(start.Gauge, CountsUp[job]) / 1000f;
            rig.Wait(MathF.Max(due - 0.3f, 0f));
            var before = Shown(rig)[countAt];
            rig.Wait(0.6f);
            var after = Shown(rig)[countAt];
            if ((before, after) != (had, had + 1)) wrong.Add($"{name}: {before} then {after} around {due:F1}s, from {had}");
        }
        Assert.That(wrong, Is.Empty);
    }

    [Test]
    public void ADotLeftOnTheBossKeepsTicking([ValueSource(nameof(WithDots))] JobId job)
    {
        var wrong = new List<string>();
        foreach (var (name, start, level) in EveryUsualStart.Of(job))
        {
            using var rig = new RotationRig(job, (byte)level, framesPerSecond: 20f, start: start);
            rig.Fake.Timeline.Clock = () => rig.Time;
            rig.Wait(3.3f);
            var ticks = rig.Fake.Timeline.Rows.Count(r => r["kind"] == "ac" && r["id"] == DotTick);
            var dots = start.OnBoss.Count(s => DamageOverTime.Contains(s.Id) && s.Seconds > 3.5f);
            if (dots > 0 && ticks == 0) wrong.Add($"{name}: no tick of {dots} DoTs in {rig.Time:F1}s");
            if (!start.OnBoss.Any(s => DamageOverTime.Contains(s.Id)) && ticks > 0) wrong.Add($"{name}: {ticks} ticks without a DoT");
        }
        Assert.That(wrong, Is.Empty);
    }

    private static IEnumerable<JobId> WithDots => EveryUsualStart.Jobs.Where(j => JobSheets.Of(j)!.OnBoss.Any(s => DamageOverTime.Contains(s.Id)));

    // The boss appears after the run starts: what is left of the marks by then is on it at once.
    [TestCase(JobId.Samurai)]
    [TestCase(JobId.Scholar)]
    [TestCase(JobId.Reaper)]
    public void ABossThatComesLaterStillHasTheMarks(JobId job)
    {
        const float later = 3f;
        var (_, start, level) = EveryUsualStart.Of(job).First(s => s.Start.OnBoss.Any(b => b.Seconds > 10f));
        var mark = start.OnBoss.First(b => b.Seconds > 10f);
        using var rig = new RotationRig(job, (byte)level, start: start, bossComesLate: true);
        rig.Wait(later - rig.Time);
        Assert.That(rig.DummyStatus(mark.Id), Is.Null);
        rig.Dummy.SetTargetable(true);
        rig.Wait(0.1f);
        Assert.That(rig.DummyStatus(mark.Id)?.RemainingTime, Is.EqualTo(mark.Seconds - later).Within(Slack * 2f));
    }

    private const uint Carbuncle = 13498, Eos = 1008;

    // A pet that was out is out, does nothing twice, and leaves when its time is over.
    [TestCase(JobId.Summoner, 0, 15f, Carbuncle)]
    [TestCase(JobId.Scholar, 2, 22f, Eos)]
    [TestCase(JobId.Machinist, 2, 12f, 0u)]
    [TestCase(JobId.DarkKnight, 4, 20f, 0u)]
    public void APetThatWasOutIsOutAndLeavesInTime(JobId job, int timerAt, float longest, uint usualPet)
    {
        var wrong = new List<string>();
        var outNow = 0;
        foreach (var (name, start, level) in EveryUsualStart.Of(job))
        {
            var left = TimeAt(job, level, start, timerAt) / 1000f;
            using var rig = new RotationRig(job, (byte)level, framesPerSecond: 20f, start: start);
            uint[] Pets() => rig.Fake.BattleCharas.LiveNpcs.Where(n => n.OwnerId == rig.PlayerEntityId && n.IsDrawObjectVisible && n.BaseId != usualPet).Select(n => n.BaseId).ToArray();
            rig.Wait(1.5f);
            if (left > 3f)
            {
                outNow++;
                if (Pets().Length != 1) wrong.Add($"{name}: {Pets().Length} pets out with {left:F1}s left");
            }
            else if (left == 0f && Pets().Length > 0) wrong.Add($"{name}: pet {Pets()[0]} out with no time left");
            // The robot's last attacks run past the gauge's time, as they do after a press.
            rig.Wait(MathF.Max(left, 1f) + (job == JobId.Machinist ? 12f : 6f));
            if (Pets().Length > 0) wrong.Add($"{name}: pet {Pets()[0]} still out {rig.Time - left:F1}s after its time");
        }
        TestContext.Out.WriteLine($"{outNow} starts with a pet out for up to {longest:F0}s");
        Assert.That(wrong, Is.Empty);
    }

    private const ushort TechnicalStep = 1819, StandardStep = 1818, TechnicalFinish = 1822, StandardFinish = 1821;
    private const uint QuadrupleTechnicalFinish = 16196, DoubleStandardFinish = 16192, Emboite = 15999;

    // A dance under way asks for the steps it has left, and earns its finish.
    [Test]
    public void ADanceUnderWayCanBeFinished()
    {
        var dances = 0;
        var wrong = new List<string>();
        foreach (var (name, start, level) in EveryUsualStart.Of(JobId.Dancer))
        {
            var technical = RotationStart.Find(start.Own, TechnicalStep) is not null;
            if (!technical && RotationStart.Find(start.Own, StandardStep) is null) continue;
            dances++;
            using var rig = new RotationRig(JobId.Dancer, (byte)level, framesPerSecond: 20f, start: start);
            for (var step = rig.Gauge.Dancer.StepIndex; step < (technical ? 4 : 2); step++)
            {
                var gauge = rig.Gauge;
                rig.Press(Emboite - 1u + gauge.Dancer.DanceSteps[step], after: 1f);
            }
            rig.Press(technical ? QuadrupleTechnicalFinish : DoubleStandardFinish, after: 0.5f);
            if (rig.Remaining(technical ? TechnicalFinish : StandardFinish) is not (> 19f and < 61f)) wrong.Add($"{name}: no finish");
        }
        Assert.That(wrong, Is.Empty);
        Assert.That(dances, Is.GreaterThan(0));
    }

    [Test]
    public void ADemiPutOutByHandActsForWhatIsLeft()
    {
        var start = EveryUsualStart.Of(JobId.Summoner).First().Start.Copy();
        var demi = JobPictures.Of(JobId.Summoner, 100)!.Pieces.OfType<AnoMech.Windows.RotationStarts.Timer>().Single(p => p.Name == "Demi");
        demi.Milliseconds.Write(start.Gauge, 8000);
        using var rig = new RotationRig(JobId.Summoner, 100, framesPerSecond: 20f, start: start);
        rig.Fake.Timeline.Clock = () => rig.Time;
        rig.Wait(1.5f);
        Assert.That(rig.PetBuddy?.BaseId, Is.Not.Null.And.Not.EqualTo(Carbuncle), "the demi is out");
        rig.Wait(11f);
        Assert.That(rig.PetBuddy?.BaseId, Is.EqualTo(Carbuncle), "Carbuncle is back");
        Assert.That(Word(Shown(rig), 0), Is.Zero);
    }
}
