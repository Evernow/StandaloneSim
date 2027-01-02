using System.Collections.Generic;

namespace AnoMech.Core.Native.Interfaces;

public interface IInstanceContentDirector
{
    // The server's DirectorUpdate packet. False while there is no director yet; the caller retries.
    bool ProcessDirectorUpdate(uint category, uint arg1 = 0, uint arg2 = 0, uint arg3 = 0, uint arg4 = 0, uint arg5 = 0, uint arg6 = 0);

    void SetDirectorData(byte sequence, byte unknown, byte[] unionData);

    // Each of DutyCommence.Updates, as the server sends them.
    void Commence();

    // The server's BattleTalk packet: a boss line (InstanceContentTextData textId) in the BattleTalk
    // box under BNpcName speakerNameId, voiced, for durationMs, said by speakerEntityId (0 for a
    // line no actor says). False while there is no director yet; the caller retries.
    bool BattleTalk(uint speakerNameId, uint textId, uint durationMs, uint speakerEntityId);

    // The server's NpcYell packet: NpcYell row yellId said by speakerEntityId under BNpcName
    // speakerNameId. The row picks chat line, balloon and BattleTalk box. False outside a sim.
    bool NpcYell(uint speakerEntityId, uint speakerNameId, ushort yellId);
}

// The server's DirectorUpdates at a duty's commence: the duty begins with its time limit (an
// ultimate's 120 minutes), then the time left. Retail sends 0x4000000C ahead of them when someone
// in the party hasn't cleared the duty, which the client prints as its tomestone bonus line; a sim
// pays no bonus, and every start, restarts included, would print it.
public static class DutyCommence
{
    public static readonly IReadOnlyList<(uint Category, uint Arg1)> Updates = [(0x40000001, 0x1C20), (0x80000004, 0x1C1F)];
}
