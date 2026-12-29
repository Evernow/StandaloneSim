using System.Threading;
using System.Threading.Tasks;

namespace AnoMech.PingSimulation;

internal interface IPingProbe
{
    // The round trip in milliseconds, or null when nothing came back in time.
    Task<double?> Once(string host, CancellationToken cancel);
}
