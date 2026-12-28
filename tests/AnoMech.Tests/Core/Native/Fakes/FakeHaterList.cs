using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Tests;

internal sealed class FakeHaterList(SimTimeline timeline) : IHaterList
{
    private List<uint> listed = [];

    public IReadOnlyList<Hater> Shown { get; private set; } = [];
    public IReadOnlyList<PartyHate> PartyBars { get; private set; } = [];
    public uint PartyHateOn { get; private set; }

    public void ReceiveParty(IReadOnlyList<PartyHate> shares) => PartyBars = [.. shares];

    // The player targeting something else.
    public void Target(uint entityId)
    {
        if (entityId != PartyHateOn) PartyBars = [];
        PartyHateOn = entityId;
    }

    // Rows only for enemies entering or leaving the list, like the replay's `enemy_list`.
    public void Receive(IReadOnlyList<Hater> haters)
    {
        Shown = [.. haters];
        var now = haters.Select(h => h.EntityId).ToList();
        foreach (var id in now.Where(id => !listed.Contains(id)))
            timeline.Add("enemy_list", id, id: "1", name: "added", detail: $"position={now.IndexOf(id)}");
        foreach (var id in listed.Where(id => !now.Contains(id)))
            timeline.Add("enemy_list", id, id: "0", name: "removed");
        listed = now;
    }
}
