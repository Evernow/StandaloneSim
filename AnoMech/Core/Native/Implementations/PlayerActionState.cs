using System;
using AnoMech.Core.Native.Implementations.Pointers;
using AnoMech.Core.Native.Interfaces;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;

namespace AnoMech.Core.Native.Implementations;

internal sealed unsafe class PlayerActionState : IPlayerActionState
{
    public IBattleCharaProxy Self => BattleCharaProxy.LocalPlayer;

    public byte ClassJob => (byte)Plugin.PlayerState.ClassJob.RowId;

    public byte Level => Plugin.ObjectTable.LocalPlayer is { } player ? player.Level : (byte)0;

    public bool HasJobGauge
    {
        get
        {
            var live = JobGaugeManager.Instance();
            return live != null && live->CurrentGauge != null;
        }
    }

    public ActorGaugePacket Gauge
    {
        get
        {
            var live = JobGaugeManager.Instance();
            var packet = new ActorGaugePacket();
            if (live == null) return packet;
            packet.ClassJobId = live->ClassJobId;
            Buffer.MemoryCopy((byte*)live + ActorGaugePacket.ManagerValuesOffset, packet.Values,
                ActorGaugePacket.ValuesLength, ActorGaugePacket.ValuesLength);
            return packet;
        }
    }

    public void SendGauge(ActorGaugePacket packet)
    {
        var live = JobGaugeManager.Instance();
        if (live == null) return;
        PacketDispatcherPointers.HandleActorGaugePacket(live, &packet);
    }

    public uint ComboAction
    {
        get
        {
            var am = ActionManager.Instance();
            return am == null ? 0 : am->Combo.Action;
        }
    }

    public float ComboTimer
    {
        get
        {
            var am = ActionManager.Instance();
            return am == null ? 0f : am->Combo.Timer;
        }
    }

    public void SetCombo(uint actionId, float seconds)
    {
        var am = ActionManager.Instance();
        if (am == null) return;
        am->Combo.Action = actionId;
        am->Combo.Timer = actionId == 0 ? 0f : seconds;
    }

    public uint AdjustedActionId(uint actionId)
    {
        var am = ActionManager.Instance();
        return am == null ? actionId : am->GetAdjustedActionId(actionId);
    }

    public uint ActionStatus(ActionType actionType, uint actionId, bool checkRecast)
    {
        var am = ActionManager.Instance();
        return am == null ? 1u : am->GetActionStatus(actionType, actionId, checkRecastActive: checkRecast);
    }

    public int RecastGroup(uint actionId)
    {
        var am = ActionManager.Instance();
        return am == null ? -1 : am->GetRecastGroup((int)ActionType.Action, actionId);
    }

    public (float Elapsed, float Total) Recast(int group)
    {
        var detail = Detail(group);
        return detail == null || !detail->IsActive ? (0f, 0f) : (detail->Elapsed, detail->Total);
    }

    // The client keeps recasts itself. The server's reductions come as an ActorControlSelf whose handler
    // does only this: elapsed on by the delta, capped at the total.
    public void AdvanceRecast(int group, float seconds)
    {
        var detail = Detail(group);
        if (detail == null || !detail->IsActive) return;
        detail->Elapsed = Math.Min(detail->Elapsed + seconds, detail->Total);
    }

    public void SetRecast(int group, uint actionId, float seconds)
    {
        var detail = Detail(group);
        if (detail == null) return;
        detail->IsActive = true;
        detail->ActionId = actionId;
        detail->Elapsed = 0f;
        detail->Total = seconds;
    }

    public void ClearRecasts()
    {
        if (Plugin.ObjectTable.LocalPlayer is not { } player) return;
        var packet = new UpdateRecastTimesPacket();
        PacketDispatcherPointers.HandleUpdateRecastTimesPacket(player.EntityId, &packet);
    }

    public uint MpCost(uint actionId) => (uint)Math.Max(0, ActionManager.GetActionCost(ActionType.Action, actionId, 0, 0, 1, 0));

    public int Piety
    {
        get
        {
            var ui = UIState.Instance();
            return ui == null ? 0 : ui->PlayerState.Attributes[(int)PlayerAttribute.Piety];
        }
    }

    // PetInfo.Pet is set for the client's whole life (the Buddy ctor points it at _battleBuddies[1]);
    // the null checks are for a client still starting.
    public byte PetRow
    {
        get
        {
            var ui = UIState.Instance();
            return ui == null || ui->Buddy.PetInfo.Pet == null ? (byte)0 : ui->Buddy.PetInfo.Pet->DataId;
        }
    }

    public uint PetEntityId
    {
        get
        {
            var ui = UIState.Instance();
            return ui == null || ui->Buddy.PetInfo.Pet == null ? 0xE0000000 : ui->Buddy.PetInfo.Pet->EntityId;
        }
    }

    public int Attribute(int attribute)
    {
        var ui = UIState.Instance();
        return ui == null || attribute < 0 || attribute >= ui->PlayerState.Attributes.Length ? 0 : ui->PlayerState.Attributes[attribute];
    }

    public int Haste => Attribute((int)PlayerAttribute.Haste);

    public void SendHaste(int percent) => LevelSync.SendAttribute(PlayerAttribute.Haste, percent);

    public byte GearLevel
    {
        get
        {
            var ui = UIState.Instance();
            return ui == null ? (byte)0 : (byte)ui->PlayerState.CurrentLevel;
        }
    }

    public IBattleCharaProxy Direct(IBattleCharaProxy proxy) => proxy.Slot < 0 ? BattleCharaProxy.LocalPlayer : BattleCharaProxy.ForSlot(proxy.Slot);

    public ushort LastActionSequence
    {
        get
        {
            var am = ActionManager.Instance();
            return am == null ? (ushort)0 : am->LastUsedActionSequence;
        }
    }

    private static RecastDetail* Detail(int group)
    {
        var am = ActionManager.Instance();
        return am == null || group < 0 ? null : am->GetRecastGroupDetail(group);
    }
}
