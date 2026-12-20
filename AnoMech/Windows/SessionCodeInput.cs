using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Network;

namespace AnoMech.Windows;

// What the Multiplayer screen's code box holds, read the way a player types or pastes it: in any
// case, split by spaces or dashes, or inside a message ("join me: K7MPQX").
internal static class SessionCodeInput
{
    internal const string Empty = "Type the session code first.";
    internal const string NotOneCode = "Paste or type only the 6-character code.";
    internal static readonly string WrongLength = $"A session code is {RelayWire.CodeLength} characters.";
    internal const string Typo = "Session codes never contain 0, O, 1 or I. Check it for typos.";

    internal static bool CanPressJoin(string typed) => typed.Any(c => !char.IsWhiteSpace(c));

    internal static (string? Code, string? Problem) Read(string typed)
    {
        var words = Words(typed);
        if (words.Count == 0) return (null, Empty);
        var joined = string.Concat(words);
        if (RelayWire.IsValidCode(joined)) return (joined, null);

        var codes = words.Where(RelayWire.IsValidCode).Distinct().ToList();
        // Codes are random, so an all-letter word in the message ("PLEASE") is the one to drop.
        if (codes.Count > 1) codes = codes.Where(c => c.Any(char.IsDigit)).ToList();
        if (codes.Count == 1) return (codes[0], null);

        if (words.Count == 1 || joined.Length == RelayWire.CodeLength)
            return (null, joined.Length != RelayWire.CodeLength ? WrongLength : Typo);
        return (null, NotOneCode);
    }

    // What pressing Join does: the code to join, or why it can't. A server that can't be used yet
    // (no address, password missing) is reported by the screen itself, as it stands now.
    internal readonly record struct JoinPress(string? Code, string? Problem, bool BlockedByServer);

    internal static JoinPress OnJoin(string typed, bool serverUsable, Func<string, bool> sessionCanExist)
    {
        var (code, problem) = Read(typed);
        if (problem != null) return new JoinPress(null, problem, false);
        if (!serverUsable) return new JoinPress(null, null, true);
        if (!sessionCanExist(code!)) return new JoinPress(null, $"No server has a session {code}. Check the code for typos.", false);
        return new JoinPress(code, null, false);
    }

    private static List<string> Words(string typed)
    {
        var words = new List<string>();
        var current = new System.Text.StringBuilder();
        foreach (var c in typed.ToUpperInvariant())
        {
            if (c is >= 'A' and <= 'Z' or >= '0' and <= '9')
            {
                current.Append(c);
                continue;
            }
            if (current.Length > 0) words.Add(current.ToString());
            current.Clear();
        }
        if (current.Length > 0) words.Add(current.ToString());
        return words;
    }
}
