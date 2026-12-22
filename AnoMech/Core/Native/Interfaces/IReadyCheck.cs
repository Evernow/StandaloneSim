using System;
using System.Collections.Generic;
using AnoMech.Core.Game.Party;

namespace AnoMech.Core.Native.Interfaces;

// The client's own ready check: the party list's Ready Check and /readycheck, its prompt, the
// marks on the party list and the result line.
public interface IReadyCheck
{
    // While set, the player's start and answer go to Started and Answered rather than to a server;
    // unset, the client sends them as it always does.
    bool Intercepting { get; set; }

    event Action? Started;
    event Action<bool>? Answered;

    // The server's start: who began it, among the party as the party list shows it. The starter is
    // told they began one; everyone else is told who did and asked.
    void Open(PartyRole starter, IReadOnlyList<PartyRole> members);

    // The server's word that a member answered. Once everyone has, the client gives the result.
    void Mark(PartyRole member, bool ready);
}
