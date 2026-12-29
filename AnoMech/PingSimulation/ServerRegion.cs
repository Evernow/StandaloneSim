using System.Collections.Generic;

namespace AnoMech.PingSimulation;

// One login server per region: it stands beside that region's game servers and answers a ping.
internal sealed record ServerRegion(string Key, string Name, string Host)
{
    public static readonly IReadOnlyList<ServerRegion> All =
    [
        new("NA", "North America", "neolobby02.ffxiv.com"),
        new("EU", "Europe", "neolobby06.ffxiv.com"),
        new("JP", "Japan", "neolobby01.ffxiv.com"),
        new("OCE", "Oceania", "neolobby09.ffxiv.com"),
    ];
}
