using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Tests;

// The director exists while a zone is loaded.
internal sealed class FakeInstanceContentDirector(FakeZoneControl zone, FakeArena arena, FakeAttackLists attackLists, SimTimeline timeline) : IInstanceContentDirector
{
    public bool ProcessDirectorUpdate(uint category, uint arg1 = 0, uint arg2 = 0, uint arg3 = 0, uint arg4 = 0, uint arg5 = 0, uint arg6 = 0)
    {
        if (!zone.IsActive) return false;
        timeline.Add("director", id: $"0x{category:X}", detail: $"values={SimTimeline.Params(arg1, arg2, arg3, arg4, arg5, arg6)}",
            p: SimTimeline.Params(category, arg1, arg2, arg3, arg4, arg5, arg6));
        arena.Update(category, arg1, arg2, arg3, arg4, arg5, arg6);
        attackLists.Told(category, arg1);
        return true;
    }

    public void SetDirectorData(byte sequence, byte unknown, byte[] unionData)
    {
        timeline.Add("director_data", id: sequence.ToString(), detail: $"unknown={unknown} data={Convert.ToHexString(unionData)}");
        if (zone.IsActive && unionData.Length > 0) arena.SetDirectorValue(unionData[0]);
    }

    // Kept apart from the run's own DirectorUpdates, which peers take as packets of their own.
    public void Commence()
    {
        if (!zone.IsActive) return;
        foreach (var (category, arg1) in DutyCommence.Updates)
            timeline.Add("commence", id: $"0x{category:X}", detail: $"values={SimTimeline.Params(arg1)}", p: SimTimeline.Params(category, arg1));
    }

    public bool BattleTalk(uint speakerNameId, uint textId, uint durationMs, uint speakerEntityId)
    {
        if (zone.IsActive)
            timeline.Add("battle_talk", actor: speakerEntityId, id: textId.ToString(), name: "BattleTalk", detail: $"speaker={speakerNameId} duration_ms={durationMs}");
        return zone.IsActive;
    }

    public bool NpcYell(uint speakerEntityId, uint speakerNameId, ushort yellId)
    {
        if (zone.IsActive)
            timeline.Add("npc_yell", actor: speakerEntityId, id: yellId.ToString(), name: "NpcYell", detail: $"speaker={speakerNameId}");
        return zone.IsActive;
    }
}
