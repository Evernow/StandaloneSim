using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.UserActions;
using AnoMech.Windows.RotationStarts;

namespace AnoMech.Tests;

// A start as text: what a friend pastes is what was copied, and nothing the game wouldn't allow gets in with it.
public class StartCodeTests
{
    private const float Rounding = 0.051f;

    [OneTimeSetUp]
    public void Install() => FakeGame.Install();

    [Test]
    public void ACopiedStartPastesTheSame([ValueSource(typeof(EveryUsualStart), nameof(EveryUsualStart.Jobs))] JobId job)
    {
        var wrong = new List<string>();
        foreach (var (name, start, level) in EveryUsualStart.Of(job))
        {
            var sheet = JobSheets.Of(job, level)!;
            var code = StartCode.Write(start, job);
            if (StartCode.Read($"  {code}\n", job, level) is not { } pasted)
            {
                wrong.Add($"{name}: not read");
                continue;
            }
            if (!pasted.Gauge.SequenceEqual(start.Gauge)) wrong.Add($"{name}: gauge");
            foreach (var status in sheet.Buffs) Same($"status {status.Id}", RotationStart.Find(start.Own, status.Id), RotationStart.Find(pasted.Own, status.Id));
            foreach (var status in sheet.OnBoss) Same($"boss status {status.Id}", RotationStart.Find(start.OnBoss, status.Id), RotationStart.Find(pasted.OnBoss, status.Id));
            foreach (var recast in sheet.Attacks.Concat(sheet.Others))
                if (MathF.Abs(start.Recast(recast.Action) - pasted.Recast(recast.Action)) > Rounding) wrong.Add($"{name}: action {recast.Action}");
            if (start.PartyTimes.Count != pasted.PartyTimes.Count || start.PartyTimes.Any(t => MathF.Abs(pasted.PartyTimes.GetValueOrDefault(t.Key, float.NaN) - t.Value) is not <= Rounding))
                wrong.Add($"{name}: party buffs");
            if (pasted.Combo != start.Combo || MathF.Abs(pasted.ComboSeconds - start.ComboSeconds) > Rounding) wrong.Add($"{name}: combo");
            if (pasted.Mp != start.Mp) wrong.Add($"{name}: MP");

            void Same(string what, HeldStatus? copied, HeldStatus? read)
            {
                if (copied is null != read is null || copied is { } a && read is { } b && (MathF.Abs(a.Seconds - b.Seconds) > Rounding || a.Stacks != b.Stacks)) wrong.Add($"{name}: {what} {copied} became {read}");
            }
        }
        Assert.That(wrong, Is.Empty);
    }

    [Test]
    public void AnotherJobsStartIsRefused()
    {
        var code = StartCode.Write(EveryUsualStart.Of(JobId.Samurai).First().Start, JobId.Samurai);
        Assert.That(EveryUsualStart.Jobs.Where(job => StartCode.Read(code, job, 100) is not null), Is.EqualTo(new[] { JobId.Samurai }));
    }

    [Test]
    public void AnythingElseIsRefusedAndNeverThrows()
    {
        var code = StartCode.Write(EveryUsualStart.Of(JobId.Samurai).First().Start, JobId.Samurai);
        string?[] texts = [null, "", "hello", "ROT1-", "ROT1-!!!", "ROT2-" + code[5..], "https://example.com/?a=1", new string('A', 100_000)];
        Assert.That(texts.Where(t => StartCode.Read(t, JobId.Samurai, 100) is not null), Is.Empty);
        // Cut anywhere, it is refused or whole.
        for (var length = 0; length < code.Length - 2; length++) Assert.That(StartCode.Read(code[..length], JobId.Samurai, 100), Is.Null, $"{length} of {code.Length} letters");
    }

    // Whatever bytes it holds, what comes out is within the job's own limits.
    [Test]
    public void CustomOffersOnlyWhatTheJobHasLearned([ValueSource(typeof(EveryUsualStart), nameof(EveryUsualStart.Jobs))] JobId job, [Values(70, 80, 90, 100)] int level)
    {
        var sheet = JobSheets.Of(job, level)!;
        var offered = sheet.Attacks.Concat(sheet.Others).Select(r => r.Action).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(offered.Where(a => Natives.Data.Action(a) is not { } row || row.ClassJobLevel > level).Select(a => Natives.Data.Action(a)?.Name), Is.Empty);
            Assert.That(offered, Is.Unique);
            Assert.That(sheet.Buffs.Concat(sheet.OnBoss).Where(s => s.Id == 0), Is.Empty);
        });
    }

    [Test]
    public void AMadeUpCodeStaysWithinTheGamesLimits([ValueSource(typeof(EveryUsualStart), nameof(EveryUsualStart.Jobs))] JobId job, [Values(70, 80, 90, 100)] int level)
    {
        var random = new Random(5);
        var sheet = JobSheets.Of(job, level)!;
        var usual = StartCode.Write(EveryUsualStart.Of(job).First().Start, job)[5..].Replace('-', '+').Replace('_', '/');
        var bytes = Convert.FromBase64String(usual.PadRight((usual.Length + 3) / 4 * 4, '='));
        for (var i = 0; i < 200; i++)
        {
            var made = bytes.ToArray();
            for (var changed = random.Next(1, 12); changed > 0; changed--) made[random.Next(1, made.Length)] = (byte)random.Next(256);
            if (StartCode.Read("ROT1-" + Convert.ToBase64String(made).TrimEnd('=').Replace('+', '-').Replace('/', '_'), job, level) is not { } start) continue;
            Assert.Multiple(() =>
            {
                Assert.That(start.Own.All(s => sheet.Buffs.Any(b => b.Id == s.Id && s.Seconds >= 0f && s.Seconds <= b.Seconds && s.Stacks <= b.Stacks)));
                Assert.That(start.OnBoss.All(s => sheet.OnBoss.Any(b => b.Id == s.Id && s.Seconds >= 0f && s.Seconds <= b.Seconds && s.Stacks <= b.Stacks)));
                Assert.That(start.Recasts.All(r => sheet.Attacks.Concat(sheet.Others).Any(a => a.Action == r.Key && r.Value >= 0f && r.Value <= a.Full)));
                Assert.That(start.Mp, Is.InRange(0, 10000));
                Assert.That(start.ComboSeconds, Is.InRange(0f, 30f));
                Assert.That(() => JobPictures.Of(job, level)!.Clean(start.Gauge), Throws.Nothing);
            });
        }
    }

    // Never two of what only one of can be up: two cards of a kind, two forms.
    [Test]
    public void NoUsualStartHoldsWhatCantBeHeldTogether([ValueSource(typeof(EveryUsualStart), nameof(EveryUsualStart.Jobs))] JobId job)
    {
        var sheet = JobSheets.Of(job)!;
        var wrong = from start in EveryUsualStart.Of(job)
                    from one in sheet.OneOf
                    let held = one.Where(id => RotationStart.Find(start.Start.Own, id) is not null).ToList()
                    where held.Count > 1
                    select $"{start.Name}: {string.Join(" and ", held)}";
        Assert.That(wrong, Is.Empty);
    }
}
