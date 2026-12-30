using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Tests;

internal sealed class FakeHaterList(SimTimeline timeline) : IHaterList
{
    private List<uint> listed = [];

    public IReadOnlyList<Hater> Shown { get; private set; } = [];
    public IReadOnlyList<PartyHate> PartyBars { get; private set; } = [];
    public uint PartyHateOn { get; private set; }

    // Whose each letter is. The box of an enemy with none shows "?".
    private readonly uint[] letters = new uint[Hater.Letters];
    public char BoxOf(uint entityId) => Array.IndexOf(letters, entityId) is >= 0 and var letter ? (char)('A' + letter) : '?';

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
        if (haters.Count == 0) Array.Clear(letters);
        foreach (var hater in haters.Where(h => h.Letter is >= 0 and < Hater.Letters))
        {
            if (Array.IndexOf(letters, hater.EntityId) is >= 0 and var had) letters[had] = 0;
            letters[hater.Letter] = hater.EntityId;
        }
        var now = haters.Select(h => h.EntityId).ToList();
        foreach (var id in now.Where(id => !listed.Contains(id)))
            timeline.Add("enemy_list", id, id: "1", name: "added", detail: $"position={now.IndexOf(id)}");
        foreach (var id in listed.Where(id => !now.Contains(id)))
            timeline.Add("enemy_list", id, id: "0", name: "removed");
        listed = now;
    }
}
