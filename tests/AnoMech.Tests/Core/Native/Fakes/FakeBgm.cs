using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Tests;

// The real one, on a fake client, noting what the sim asked for.
internal sealed class FakeBgm(SimTimeline timeline, FakeMusicOutput output) : IBgm
{
    private readonly Bgm bgm = new(output);

    public void Play(ushort bgmId, float secondsIn = 0f)
    {
        timeline.Add("bgm", id: bgmId.ToString(), name: "BGM", detail: $"seconds_in={SimTimeline.F(secondsIn)}");
        bgm.Play(bgmId, secondsIn);
    }

    public void Switch(ushort bgmId)
    {
        timeline.Add("bgm", id: bgmId.ToString(), name: "BGM", detail: "switch");
        bgm.Switch(bgmId);
    }

    public void Silence()
    {
        timeline.Add("bgm", name: "BGM", detail: "silence");
        bgm.Silence();
    }

    public void Sync(float secondsIn) => bgm.Sync(secondsIn);
    public void Reset() => bgm.Reset();
    public void Tick(float deltaSeconds) => bgm.Tick(deltaSeconds);
    public void LogPosition(string label) { }

    public void Dispose() => bgm.Dispose();
}
