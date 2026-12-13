using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Top.TopConstants;

namespace AnoMech.Scenarios.Top.P3Monitors;

// Which side of its own facing a monitor fires at. Mul follows CharacterFind.OnSideN.
public sealed record CleaveSide(int Mul, uint BossActionId, ushort LoadingStatusId)
{
    public static readonly CleaveSide Left = new(1, ActionId.OversampledWaveCannonLeft, StatusId.PlayerMonitorLeft);
    public static readonly CleaveSide Right = new(-1, ActionId.OversampledWaveCannonRight, StatusId.PlayerMonitorRight);
}

public sealed class TopP3MonitorsState
{
    public const float MaxDepartureLag = 0.6f;
    public const float MaxSettleLag = 0.4f;

    public CleaveSide BossSide { get; }
    public IReadOnlyList<PartyRole> Monitors { get; }
    public IReadOnlyList<CleaveSide> MonitorSides { get; }
    // By PartyRole: how late each player leaves the conga, and settles onto their spot.
    public IReadOnlyList<float> DepartureLags { get; }
    public IReadOnlyList<float> SettleLags { get; }
    public IReadOnlyList<PartyRole> SynchronizationDebuggers { get; }
    public IReadOnlyList<byte> AutoAttackSwings { get; }

    public TopP3MonitorsState(Rng rng, SimParty party, TopP3MonitorsStateOverrides overrides)
    {
        var bossSide = RandomSide(rng);
        BossSide = overrides.BossSide switch
        {
            MonitorCleave.Left => CleaveSide.Left,
            MonitorCleave.Right => CleaveSide.Right,
            _ => bossSide,
        };
        var wanted = overrides.Monitor.Resolve(party.PlayerRole).ToDictionary(r => r.Role, r => r.Value);
        var monitors = new RoleListBuilder { Size = 3, Membership = wanted }.Build(rng, party).List;
        Monitors = overrides.Monitors?.ToArray() ?? monitors;
        var monitorSides = RollMonitorSides(rng);
        MonitorSides = overrides.MonitorSides?.Select(Side).ToArray() ?? monitorSides;
        SynchronizationDebuggers = rng.Shuffle(PerRole.All).Take(4).ToArray();
        AutoAttackSwings = Enumerable.Range(0, 4).Select(_ => (byte)rng.NextInt(3)).ToArray();
        DepartureLags = Enum.GetValues<PartyRole>().Select(_ => rng.NextSingle(0f, MaxDepartureLag)).ToArray();
        SettleLags = Enum.GetValues<PartyRole>().Select(_ => rng.NextSingle(0f, MaxSettleLag)).ToArray();
    }

    // UNVERIFIED: never all three on the same side.
    private static CleaveSide[] RollMonitorSides(Rng rng)
    {
        while (true)
        {
            var sides = new[] { RandomSide(rng), RandomSide(rng), RandomSide(rng) };
            if (sides.Distinct().Count() > 1) return sides;
        }
    }

    // A peer's shadow of the host's roll: what TopP3MonitorsAi reads.
    private TopP3MonitorsState(CleaveSide bossSide, PartyRole[] monitors, CleaveSide[] monitorSides, float[] departureLags, float[] settleLags)
    {
        BossSide = bossSide;
        Monitors = monitors;
        MonitorSides = monitorSides;
        DepartureLags = departureLags;
        SettleLags = settleLags;
        SynchronizationDebuggers = [];
        AutoAttackSwings = [];
    }

    public static TopP3MonitorsState? FromNetworkReplay(
        bool bossIsLeft, PartyRole[]? monitors, bool[]? monitorsAreLeft, float[]? departureLags, float[]? settleLags)
    {
        if (monitors is not { Length: 3 } || monitors.Distinct().Count() != 3 || !monitors.All(Enum.IsDefined)) return null;
        if (monitorsAreLeft is not { Length: 3 }) return null;
        if (!AreLags(departureLags, MaxDepartureLag) || !AreLags(settleLags, MaxSettleLag)) return null;
        return new(Side(bossIsLeft), monitors, monitorsAreLeft.Select(Side).ToArray(), departureLags!, settleLags!);
    }

    private static bool AreLags(float[]? lags, float max) => lags is { Length: 8 } && lags.All(lag => lag >= 0f && lag <= max);

    private static CleaveSide Side(bool left) => left ? CleaveSide.Left : CleaveSide.Right;

    private static CleaveSide Side(MonitorCleave cleave) => Side(cleave == MonitorCleave.Left);

    private static CleaveSide RandomSide(Rng rng) => Side(rng.NextBool());
}
