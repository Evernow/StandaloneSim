using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.RotationStarts;

internal enum BuffReach { Everyone, Others, Boss }

internal readonly record struct PartyBuff(JobId From, uint Action, ushort Status, BuffReach Reach = BuffReach.Everyone);

// The raid buffs, each 20 s every 120 s.
internal static class PartyBuffs
{
    public const float Seconds = 20f, Recast = 120f;

    // Less than this left is as good as gone.
    public const float TooShort = 0.5f;

    // Seconds until it is used, or 0 or less while it still runs.
    public static float Next(float time) => time <= TooShort - Seconds ? time + Recast : time;

    public static IEnumerable<PartyBuff> At(int level) => All.Where(b => JobSheets.At(b.Action, level) != 0);

    public static readonly PartyBuff[] All =
    [
        new(JobId.Astrologian, 16552, 1878),
        new(JobId.Scholar, 7436, 1221, BuffReach.Boss),
        new(JobId.Dragoon, 3557, 786),
        new(JobId.Monk, 7396, 1185),
        new(JobId.Ninja, 36957, 3849, BuffReach.Boss),
        new(JobId.Reaper, 24405, 2599),
        new(JobId.Bard, 118, 141),
        new(JobId.Bard, 25785, 2964),
        new(JobId.Dancer, 16196, 1822),
        new(JobId.Summoner, 25801, 2703),
        new(JobId.RedMage, 7520, 1297, BuffReach.Others),
        new(JobId.Pictomancer, 34675, 3685),
    ];
}
