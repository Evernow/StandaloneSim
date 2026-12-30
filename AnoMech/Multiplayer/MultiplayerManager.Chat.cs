using System;
using System.Linq;
using AnoMech.Core;
using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Multiplayer;

// Multiplayer chat: for the whole session the native chat's party channel is everyone's in it.
// A line typed there stays off the network the game would send it to; it goes to the host, which
// passes it to everyone. The typist's own client shows it as typed.
public sealed partial class MultiplayerManager
{
    // A chat box entry's own limit is 500 bytes.
    private const int MaxChatLength = 500;

    private bool chatClaimed;

    private void ShareOwnChat()
    {
        if (!InSession)
        {
            if (chatClaimed) chatClaimed = Natives.Chat.Claim(false);
            return;
        }
        if (!chatClaimed) chatClaimed = Natives.Chat.Claim(true);
        foreach (var typed in Natives.Chat.TakeOwnLines())
        {
            var text = ChatText(typed, "your");
            if (text.Length == 0) continue;
            LogChatLine(MyPeerId, text);
            Natives.Chat.Print(Session.NameOf(MyPeerId), text);
            if (IsHost) _ = Send(new PartyChatLineMessage(MyPeerId, text));
            else _ = Send(new PartyChatMessage(MyPeerId, text));
        }
    }

    private void OnPeerChat(PartyChatMessage chat)
    {
        if (!Session.Names.ContainsKey(chat.PeerId)) return;
        var text = ChatText(chat.Text, $"{Session.NameOf(chat.PeerId)}'s");
        if (text.Length == 0) return;
        ShowChatLine(chat.PeerId, text);
        _ = Send(new PartyChatLineMessage(chat.PeerId, text));
    }

    private void ShowChatLine(Guid peerId, string text)
    {
        if (peerId == MyPeerId) return;
        text = ChatText(text, $"{Session.NameOf(peerId)}'s");
        if (text.Length == 0) return;
        LogChatLine(peerId, text);
        Natives.Chat.Print(Session.NameOf(peerId), text);
    }

    // The feedback form tells players their report holds these.
    private void LogChatLine(Guid peerId, string text) => DiagnosticLog.Info($"[Multiplayer] Party chat, {Session.NameOf(peerId)}: {text}");

    // Control characters break the log line; past the limit it's cut, and the log says so.
    private static string ChatText(string? text, string whose)
    {
        var clean = new string((text ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (clean.Length <= MaxChatLength) return clean;
        DiagnosticLog.Warn($"[Multiplayer] Cut {whose} chat line from {clean.Length} to {MaxChatLength} characters.");
        return clean[..MaxChatLength];
    }
}
