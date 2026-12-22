using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using FFXIVClientStructs.FFXIV.Client.Game.Character;

namespace AnoMech.Multiplayer;

// What the players show each other in the zone, between runs and in them: their emotes, and the
// signs and waymarks they place. The host's client is the one truth: a peer's own goes to the
// host, which shows it and passes it to everyone. Out of the zone, the party list names them.
public sealed partial class MultiplayerManager
{
    private static readonly Sign[] Signs = Enum.GetValues<Sign>();
    private static readonly WaymarkSlot[] WaymarkSlots = Enum.GetValues<WaymarkSlot>();
    private const byte NormalMode = (byte)CharacterModes.Normal;
    // A waymark comes back off the client's preset packet rounded to its thousandths.
    private const float WaymarkTolerance = 0.01f;

    // The copies stand in the zone, from its entry and between runs.
    private bool InZoneStay => IsHost ? HostInStay : PeerInStay;

    private (byte Mode, byte Param) sharedLoop = (NormalMode, 0);
    // Each seat's loop as last told, our own included: the host tells a client seated after it
    // began. A copy holds it once it stands, a copy spawned again too.
    private readonly Dictionary<PartyRole, (byte Mode, byte Param)> heldLoops = new();
    private readonly Dictionary<PartyRole, (uint Copy, (byte Mode, byte Param) Loop)> shownLoops = new();

    // What the client's marking table held as the last frame ended; null outside the zone.
    private uint[]? signsAtFrameEnd;
    private Vector3?[]? waymarksAtFrameEnd;
    private MarkingStateMessage? sentMarking;
    // Host: a peer's edit landed since the last broadcast; once one went out, a client seated
    // later is sent the table.
    private bool peerMarked, markingShared;

    // What the player did since the last frame, before this frame's messages land on top of it.
    private void ShareOwnSocial()
    {
        var emotes = Natives.Emotes.TakeOwnEmotes();
        var loop = Natives.Emotes.OwnLoop;
        if (!InZoneStay || MyClaimedRole is not { } role)
        {
            // The others' copies of us stand fresh when we enter.
            sharedLoop = (NormalMode, 0);
            return;
        }
        // UNVERIFIED: retail's order when both go out together; the server emulators set the mode first.
        if (loop != sharedLoop)
        {
            sharedLoop = loop;
            if (IsHost)
            {
                heldLoops[role] = loop;
                _ = Send(new PlayerEmoteLoopMessage(role, loop.Mode, loop.Param));
            }
            else _ = Send(new EmoteLoopMessage(MyPeerId, loop.Mode, loop.Param));
        }
        foreach (var emote in emotes)
        {
            var target = SeatOf(emote.TargetEntityId);
            if (IsHost) _ = Send(new PlayerEmotedMessage(role, emote.EmoteId, target, emote.Silent));
            else _ = Send(new EmotedMessage(MyPeerId, emote.EmoteId, target, emote.Silent));
        }
        if (!IsHost) SendOwnMarkingEdits();
    }

    // After the frame's messages: the host's table goes out if it changed, and what every client's
    // holds now is what the next frame's own edits are told apart from.
    private void AfterSocialTick()
    {
        ListLobby();
        if (!InZoneStay)
        {
            signsAtFrameEnd = null;
            waymarksAtFrameEnd = null;
            sentMarking = null;
            peerMarked = markingShared = false;
            heldLoops.Clear();
            shownLoops.Clear();
            return;
        }
        if (IsHost)
        {
            // Entering: what the table holds now is each client's own.
            if (signsAtFrameEnd == null)
            {
                sentMarking = MarkingNow();
                recorder?.TakeSimMarks();
            }
            else BroadcastMarkingIfChanged();
        }
        ShowHeldLoops();
        signsAtFrameEnd = Signs.Select(Natives.Markings.SignTarget).ToArray();
        waymarksAtFrameEnd = WaymarkSlots.Select(Natives.Markings.Waymark).ToArray();
        if (peerNatives != null) peerNatives.Waymarks.Written = false;
    }

    private static PartyRole? SeatOf(uint entityId)
    {
        if (entityId is 0 or NoTargetId) return null;
        var party = Plugin.Game.World.Party;
        foreach (var role in Enum.GetValues<PartyRole>())
            if (party.Get(role) is { } member && member.EntityId == entityId) return role;
        return null;
    }

    private static uint EntityOfSeat(PartyRole? role)
        => role is { } seat && Enum.IsDefined(seat) && Plugin.Game.World.Party.Get(seat) is { EntityId: not 0 } member ? member.EntityId : 0;

    // ── Party list ──────────────────────────────────────────────────────────

    private bool listingLobby;

    // Before the zone, where nobody else has a character yet: everyone in the session, by seat.
    private void ListLobby()
    {
        if (!InSession || Plugin.Game.World.Map.IsInInstance)
        {
            if (listingLobby && !InSession) Natives.PartyHud.HideLobby();
            listingLobby = false;
            return;
        }
        var seatOf = Session.ClaimedBy.ToDictionary(kv => kv.Value, kv => kv.Key);
        var others = Session.Names.Keys.Where(id => id != MyPeerId)
            .OrderBy(id => seatOf.TryGetValue(id, out var seat) ? (int)seat : int.MaxValue)
            .ThenBy(Session.NameOf, StringComparer.Ordinal)
            .Select(id => new LobbyMember(Session.NameOf(id), Session.JobOf(id)))
            .ToList();
        Natives.PartyHud.ShowLobby(others);
        listingLobby = true;
    }

    // ── Emotes ──────────────────────────────────────────────────────────────

    private void OnPeerEmoted(EmotedMessage emoted)
    {
        if (!HostInStay || Session.RoleOf(emoted.PeerId) is not { } role || emoted.EmoteId == 0) return;
        ShowEmote(role, emoted.EmoteId, emoted.Target, emoted.Silent);
        _ = Send(new PlayerEmotedMessage(role, emoted.EmoteId, emoted.Target, emoted.Silent));
    }

    private void OnPeerEmoteLoop(EmoteLoopMessage loop)
    {
        if (!HostInStay || Session.RoleOf(loop.PeerId) is not { } role || !IsEmoteLoop(loop.Mode)) return;
        HoldLoop(role, loop.Mode, loop.Param);
        _ = Send(new PlayerEmoteLoopMessage(role, loop.Mode, loop.Param));
    }

    // A client just seated in the zone, a stay's next run included: the loops still held and the
    // marking table as they stand. Seats a bot took over hold nothing.
    private void ResendSocialState()
    {
        if (markingShared) sentMarking = null;
        foreach (var (role, loop) in heldLoops)
        {
            if (loop.Mode != NormalMode && Session.ClaimedBy.ContainsKey(role))
                _ = Send(new PlayerEmoteLoopMessage(role, loop.Mode, loop.Param));
        }
    }

    private static bool IsEmoteLoop(byte mode) => (CharacterModes)mode is CharacterModes.Normal or CharacterModes.EmoteLoop or CharacterModes.InPositionLoop;

    // On this client's copy of the seat; our own seat already played it.
    private void ShowEmote(PartyRole role, ushort emoteId, PartyRole? target, bool silent)
    {
        if (role == MyClaimedRole || !Enum.IsDefined(role) || emoteId == 0 || EntityOfSeat(role) is not (not 0 and var copy)) return;
        Natives.Emotes.Play(copy, emoteId, EntityOfSeat(target), silent);
    }

    private void HoldLoop(PartyRole role, byte mode, byte param)
    {
        if (role == MyClaimedRole || !Enum.IsDefined(role) || !IsEmoteLoop(mode)) return;
        heldLoops[role] = (mode, mode == NormalMode ? (byte)0 : param);
    }

    // Each frame: a copy standing now that doesn't hold its seat's loop yet. Seats a bot took over
    // hold nothing.
    private void ShowHeldLoops()
    {
        foreach (var (role, loop) in heldLoops.ToList())
        {
            if (!Session.ClaimedBy.ContainsKey(role))
            {
                heldLoops.Remove(role);
                continue;
            }
            if (role == MyClaimedRole || EntityOfSeat(role) is not (not 0 and var copy) || !Natives.BattleCharas.IsInCharacterManager(copy)) continue;
            var shown = shownLoops.TryGetValue(role, out var last) && last.Copy == copy ? last.Loop : (NormalMode, (byte)0);
            if (shown == loop) continue;
            Natives.Emotes.Hold(copy, loop.Mode, loop.Param);
            shownLoops[role] = (copy, loop);
        }
    }

    // ── Signs and waymarks ──────────────────────────────────────────────────

    // A peer's own: whatever its table holds that the last frame didn't leave there.
    private void SendOwnMarkingEdits()
    {
        if (signsAtFrameEnd is not { } signsBefore || waymarksAtFrameEnd is not { } waymarksBefore) return;
        var signs = new List<SignEdit>();
        foreach (var sign in Signs)
        {
            var now = Natives.Markings.SignTarget(sign);
            if (now == signsBefore[(int)sign]) continue;
            // An actor the host doesn't know of can't be marked for everyone.
            if (ActorOfEntity(now) is { } actor) signs.Add(new SignEdit(sign, actor));
        }
        var waymarks = new List<WaymarkEdit>();
        // The run's preset our own sim placed, as the host's did.
        foreach (var slot in peerNatives?.Waymarks.Written == true ? Array.Empty<WaymarkSlot>() : WaymarkSlots)
        {
            var now = Natives.Markings.Waymark(slot);
            if (now == waymarksBefore[(int)slot]) continue;
            waymarks.Add(new WaymarkEdit(slot, now is { } spot ? new WaymarkSpot(spot.X, spot.Y, spot.Z) : null));
        }
        if (signs.Count == 0 && waymarks.Count == 0) return;
        DiagnosticLog.Info($"[Multiplayer] Placed {signs.Count} sign(s) and {waymarks.Count} waymark(s) -- telling the host.");
        _ = Send(new MarkingEditMessage(MyPeerId, signs.Count > 0 ? signs : null, waymarks.Count > 0 ? waymarks : null));
    }

    private void OnPeerMarkingEdit(MarkingEditMessage edit)
    {
        if (!HostInStay || Session.RoleOf(edit.PeerId) == null) return;
        foreach (var sign in NetGuard.Cap(edit.Signs, Signs.Length))
            if (sign != null && Enum.IsDefined(sign.Sign)) peerMarked |= SetSign(sign.Sign, HostEntityOf(sign.Target));
        var spots = WaymarkSlots.Select(Natives.Markings.Waymark).ToArray();
        var changed = false;
        foreach (var w in NetGuard.Cap(edit.Waymarks, WaymarkSlots.Length))
            if (w != null && Enum.IsDefined(w.Slot)) changed |= SetSpot(spots, (int)w.Slot, w.Spot);
        if (changed) PlaceWaymarks(spots);
        peerMarked |= changed;
    }

    // Only a change: a peer's own copy of the run's preset, or the host's own packet replayed,
    // writes nothing twice.
    private static bool SetSign(Sign sign, uint entityId)
    {
        if (Natives.Markings.SignTarget(sign) == entityId) return false;
        Natives.Markings.SetSign(sign, entityId);
        return true;
    }

    private static bool SetSpot(Vector3?[] spots, int slot, WaymarkSpot? spot)
    {
        Vector3? want = spot is { } s && NetGuard.TryPosition(s.X, s.Y, s.Z, out var position) ? position : null;
        if (want is { } a && spots[slot] is { } b ? Vector3.Distance(a, b) <= WaymarkTolerance : want == spots[slot]) return false;
        spots[slot] = want;
        return true;
    }

    private void BroadcastMarkingIfChanged()
    {
        // After the run's own packets that wrote it, which a peer's client shows as the host's did.
        if (recorder is { HasPending: true }) return;
        // Only what a player placed goes out, one in the same frame as the run's too: the run's
        // preset and its signs reach every client as they reached ours.
        var (simSigns, simWaymarks) = recorder?.TakeSimMarks() ?? ([], false);
        var state = MarkingNow();
        var bySim = !peerMarked && sentMarking is { } sent && state.Signs.SequenceEqual(WithSimSigns(sent.Signs, simSigns))
                    && (simWaymarks || state.Waymarks.SequenceEqual(sent.Waymarks));
        peerMarked = false;
        if (sentMarking != null && state.Signs.SequenceEqual(sentMarking.Signs) && state.Waymarks.SequenceEqual(sentMarking.Waymarks)) return;
        sentMarking = state;
        if (bySim) return;
        markingShared = true;
        _ = Send(state);
    }

    private List<uint> WithSimSigns(IReadOnlyList<uint> signs, IReadOnlyList<(Sign Sign, uint Target)> placed)
    {
        var table = signs.ToList();
        foreach (var (sign, target) in placed)
        {
            var actor = ActorOfEntity(target) ?? PacketActor.None;
            if (actor != PacketActor.None && table.IndexOf(actor) is >= 0 and var held) table[held] = PacketActor.None;
            table[(int)sign] = actor;
        }
        return table;
    }

    private MarkingStateMessage MarkingNow() => new(
        Signs.Select(s => ActorOfEntity(Natives.Markings.SignTarget(s)) ?? PacketActor.None).ToList(),
        WaymarkSlots.Select(w => Natives.Markings.Waymark(w) is { } p ? new WaymarkSpot(p.X, p.Y, p.Z) : null).ToList());

    private void ApplyMarkingState(MarkingStateMessage state)
    {
        if (!PeerInStay) return;
        var signs = NetGuard.Cap(state.Signs, Signs.Length);
        for (var i = 0; i < signs.Count; i++) SetSign((Sign)i, PeerEntityOf(signs[i]));
        var spots = WaymarkSlots.Select(Natives.Markings.Waymark).ToArray();
        var waymarks = NetGuard.Cap(state.Waymarks, WaymarkSlots.Length);
        var changed = false;
        for (var i = 0; i < waymarks.Count; i++) changed |= SetSpot(spots, i, waymarks[i]);
        if (changed) PlaceWaymarks(spots);
    }

    private static void PlaceWaymarks(Vector3?[] spots)
        => Natives.Waymarks.Place(WaymarkSlots.Where(s => spots[(int)s] != null).Select(s => (s, spots[(int)s]!.Value)).ToList());

    // A seat, or an actor the host spawned by its entity id there; null for one the others can't have.
    private uint? ActorOfEntity(uint entityId)
    {
        if (entityId is 0 or NoTargetId) return PacketActor.None;
        if (SeatOf(entityId) is { } role) return PacketActor.Seat(role);
        if (IsHost) return entityId > PacketActor.Self ? entityId : null;
        return replay?.HostActorOfObject(entityId) is { } actor and not PacketActor.None ? actor : null;
    }

    private static uint HostEntityOf(uint actor)
    {
        if (PacketActor.IsSeat(actor, out var role)) return EntityOfSeat(role);
        return PacketActor.IsSpawned(actor) && Natives.BattleCharas.IsInCharacterManager(actor) ? actor : 0;
    }

    private uint PeerEntityOf(uint actor)
    {
        if (PacketActor.IsSeat(actor, out var role)) return EntityOfSeat(role);
        return PacketActor.IsSpawned(actor) && replay?.MirrorOfHost(actor) is { EntityId: not 0 } mirror ? mirror.EntityId : 0;
    }
}
