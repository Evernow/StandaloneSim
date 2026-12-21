using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;

namespace AnoMech.Tests;

// The _PartyList addon: who it lists, in its order, with each one's job.
internal sealed class FakePartyHud(FakeBattleCharas charas) : IPartyHud
{
    private readonly List<(string Name, byte ClassJob)> listed = [];

    public IReadOnlyList<(string Name, byte ClassJob)> Listed => listed;

    public void Refresh(SimParty party)
    {
        if (party.AllMembers().Count() < 2) return;
        listed.Clear();
        foreach (var member in party.AllMembers().OrderBy(m => m is SimNpc ? 1 : 0))
            if (charas.Find(member.EntityId) is { } chara) listed.Add((chara.Name, chara.ClassJob));
    }

    public void Clear() => listed.Clear();

    public void ShowLobby(IReadOnlyList<LobbyMember> others)
    {
        listed.Clear();
        listed.Add((charas.Player.Name, charas.Player.ClassJob));
        listed.AddRange(others.Select(o => (o.Name, o.ClassJob)));
    }

    public void HideLobby() => listed.Clear();
}
