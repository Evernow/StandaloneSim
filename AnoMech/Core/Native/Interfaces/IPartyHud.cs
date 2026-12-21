using System.Collections.Generic;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.Native.Interfaces;

// A session player the party list names before they have a character here.
public readonly record struct LobbyMember(string Name, byte ClassJob);

// Mirrors the sim party into the _PartyList addon.
public interface IPartyHud
{
    void Refresh(SimParty party);
    void Clear();

    // Offline, between zones: the local player, then the session's other players. In-game the
    // server owns the party list, so nothing changes there. The sim party's roster replaces it.
    void ShowLobby(IReadOnlyList<LobbyMember> others);
    void HideLobby();
}
