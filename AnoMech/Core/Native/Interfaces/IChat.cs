using System;
using System.Collections.Generic;

namespace AnoMech.Core.Native.Interfaces;

// The native chat, lent to a multiplayer session: its party channel is "Multiplayer chat".
public interface IChat
{
    // On: typing defaults to the party channel, the first tab is named for it and shows party chat
    // only, and every party line typed stays on this PC for TakeOwnLines. Off: all as it was. In
    // memory only: no saved setting changes. False when the client can't be lent.
    bool Claim(bool claimed);

    // What the player typed to the party since the last call, while claimed.
    IReadOnlyList<string> TakeOwnLines();

    // A party line from a session player, on this client only.
    void Print(string sender, string text);
}

public static class ChatLines
{
    // The chat log kinds of party chat: the party's own and a cross-world party's.
    public const ushort PartyKind = 14;
    public const ushort CrossPartyKind = 32;

    // RaptureShellModule's channel number for the party.
    public const int PartyChannel = 2;

    public const string TabName = "Multiplayer chat";

    // The log's filters tell a line's kind apart by whose it is and whom it is about: 12 relations
    // each (you, a party member, an enemy...), 0 for a line with neither.
    private const int Relations = 12;
    private const int Kinds = 128;

    public static ushort LogKind(int kind, int source = 0, int target = 0) => (ushort)((source << 4 | target) << 7 | kind);

    // Leaves a tab party chat alone. The game's filter holds what a tab hides, so a kind nothing
    // hid shows.
    public static void FilterToParty(Action<ushort> hide, Action<ushort> show)
    {
        for (var kind = 0; kind < Kinds; kind++)
        {
            var set = kind is PartyKind or CrossPartyKind ? show : hide;
            for (var source = 0; source < Relations; source++)
                for (var target = 0; target < Relations; target++)
                    set(LogKind(kind, source, target));
        }
    }

    // The party line a chat box entry is, or null: one of the party commands with text after it,
    // or plain text while the party channel is the chat box's. A bare command only switches the
    // channel, which stays the game's own.
    public static string? PartyText(string line, bool partyChannel, IReadOnlySet<string> partyCommands)
    {
        if (line.StartsWith('/'))
        {
            var space = line.IndexOf(' ');
            var command = space < 0 ? line : line[..space];
            if (!partyCommands.Contains(command)) return null;
            var text = space < 0 ? "" : line[(space + 1)..].Trim();
            return text.Length > 0 ? text : null;
        }
        return partyChannel && line.Trim().Length > 0 ? line.Trim() : null;
    }

    public static HashSet<string> Commands(IEnumerable<string> names)
        => new(names, StringComparer.OrdinalIgnoreCase);
}
