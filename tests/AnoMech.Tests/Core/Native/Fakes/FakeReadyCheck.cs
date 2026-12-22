using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Tests;

// The client's ready check as its player sees it: what the chat log says, whether they're asked,
// the marks on the party list and the result. A test's player begins one (Begin) or answers the
// prompt (Answer); the client refuses a start while one is running. Not intercepted, the client
// sends either to a server, which here is nobody.
internal sealed class FakeReadyCheck : IReadyCheck
{
    public bool Intercepting { get; set; }
    public event Action? Started;
    public event Action<bool>? Answered;

    public List<string> Log { get; } = [];
    public bool Asked { get; private set; }
    public bool Running { get; private set; }
    public Dictionary<PartyRole, bool> Marks { get; } = [];
    public int SentToServer { get; private set; }
    private IReadOnlyList<PartyRole> members = [];

    public void Begin()
    {
        if (Running) return;
        if (Intercepting) Started?.Invoke();
        else SentToServer++;
    }

    public void Answer(bool ready)
    {
        if (!Asked) return;
        Asked = false;
        if (Intercepting) Answered?.Invoke(ready);
        else SentToServer++;
    }

    public void Open(PartyRole starter, IReadOnlyList<PartyRole> roles)
    {
        members = roles;
        Marks.Clear();
        Running = true;
        var self = Plugin.Game?.World.Party.PlayerRole == starter;
        Log.Add(self ? "You have commenced a ready check." : $"{starter} initiated a ready check.");
        Asked = !self;
    }

    public void Mark(PartyRole member, bool ready)
    {
        if (!Running) return;
        Marks[member] = ready;
        if (!members.All(Marks.ContainsKey)) return;
        Running = false;
        Asked = false;
        var count = members.Count;
        var yes = members.Count(m => Marks[m]);
        Log.Add($"Ready check complete. Ready: {yes}/{count}, Not Ready: {count - yes}/{count}");
    }
}
