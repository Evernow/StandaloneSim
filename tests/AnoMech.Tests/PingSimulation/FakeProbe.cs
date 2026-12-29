using AnoMech.PingSimulation;

namespace AnoMech.Tests.PingSimulation;

// Answers in place of the login servers, which no test may ask.
internal sealed class FakeProbe : IPingProbe
{
    private static readonly double[] Usual = [76, 97, 174, 203];

    public List<string> Asked { get; } = [];
    public string? Only { get; set; }
    public Func<string, double?> Answer { get; set; } = host => Usual[ServerRegion.All.ToList().FindIndex(r => r.Host == host)];

    public Task<double?> Once(string host, CancellationToken cancel)
    {
        Asked.Add(host);
        return Task.FromResult(Only is null || Only == host ? Answer(host) : null);
    }
}
