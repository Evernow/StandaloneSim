using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;

namespace AnoMech.Scenarios.Umad.P5Orchestra;

internal static class OrchestraSeats
{
    public static bool TakesHoly(this PartyRole role) => !role.IsTank();
}

public sealed class UmadP5OrchestraState
{
    public const int FirstHolies = 3;

    // Healers and DPS in the order the first Holies pick them.
    public IReadOnlyList<PartyRole> HolyOrder { get; }

    // Seeds when each bot goes and presses, and where around its spot it ends up.
    public int BotPacing { get; }

    // Where its own clock starts on the run's.
    public float StartsAt { get; set; }

    // The tank Kefka is on as it starts, who the plan gives the Flare; the other one takes him over.
    public PartyRole FlareTank { get; set; } = PartyRole.MainTank;
    public PartyRole HolyTank => FlareTank == PartyRole.MainTank ? PartyRole.OffTank : PartyRole.MainTank;

    public UmadP5OrchestraState(Rng rng, PartyRole playerRole, UmadP5OrchestraStateOverrides overrides)
    {
        var wanted = overrides.Holy.Resolve(playerRole).Where(w => w.Role.TakesHoly()).ToList();
        IEnumerable<PartyRole> Wanting(OrchestraHoly holy) => wanted.Where(w => w.Value == holy).Select(w => w.Role);
        var rolled = rng.Shuffle(PerRole.All.Where(r => r.TakesHoly()));
        HolyOrder = [.. Wanting(OrchestraHoly.First), .. rolled.Except(wanted.Select(w => w.Role)), .. Wanting(OrchestraHoly.Second)];
        BotPacing = rng.Fork("umad-p5-orchestra-bot-pacing").Seed;
    }

    private UmadP5OrchestraState(IReadOnlyList<PartyRole> holyOrder, int botPacing) => (HolyOrder, BotPacing) = (holyOrder, botPacing);

    // A peer's shadow of the host's roll (see IMultiplayerReplayable): nothing rolled.
    public static UmadP5OrchestraState? FromNetworkReplay(IReadOnlyList<PartyRole>? holyOrder, int botPacing)
        => holyOrder is not null && holyOrder.Order().SequenceEqual(PerRole.All.Where(r => r.TakesHoly()).Order()) ? new(holyOrder, botPacing) : null;
}
