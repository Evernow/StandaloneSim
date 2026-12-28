using AnoMech.Core.Native.Implementations.Pointers;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.Native.Interfaces;

// The local player's own action state in the game's memory: its job, level, gauge, linear combo
// and recasts, and the server packets that change them. HP, MP, statuses and the cast bar are the
// player's proxy's. With no game client behind the player there is none of it.
public interface IPlayerActionState
{
    // The player's own character, outside what multiplayer records or replays: the server's answers
    // to the player's own presses go straight to it.
    IBattleCharaProxy Self { get; }

    byte ClassJob { get; }

    // The level the player acts at: the duty's sync level when synced.
    byte Level { get; }

    // False while there is no job gauge to read or write.
    bool HasJobGauge { get; }

    // The gauge bytes the client holds now, shaped as the server's ActorGauge packet.
    ActorGaugePacket Gauge { get; }

    // The server's ActorGauge packet.
    void SendGauge(ActorGaugePacket packet);

    // The action a running linear combo continues from, and the seconds left to continue it; 0
    // while none runs.
    uint ComboAction { get; }
    float ComboTimer { get; }

    // Has the client continue a linear combo from `actionId` for `seconds`, as after its marker; 0 ends it.
    void SetCombo(uint actionId, float seconds);

    // The id the game uses `actionId` as at the player's level: an upgrade's.
    uint AdjustedActionId(uint actionId);

    // The client's own verdict on using an action now: 0 when it would, its refusal otherwise.
    uint ActionStatus(ActionType actionType, uint actionId, bool checkRecast);

    // The recast group an action's cooldown runs in.
    int RecastGroup(uint actionId);

    // A recast group's elapsed and total seconds; both 0 while it is ready.
    (float Elapsed, float Total) Recast(int group);

    // Runs a recast group on by `seconds`, as the server's recast reductions do.
    void AdvanceRecast(int group, float seconds);

    // Starts a recast group at `seconds`, as the server does for a button that waits on another.
    void SetRecast(int group, uint actionId, float seconds);

    // What the server sends at zone-in: every recast group ready.
    void ClearRecasts();

    // The sequence of the player's last executed action.
    ushort LastActionSequence { get; }

    // The MP the client says the action costs now, after its job gauge and statuses (Astral Fire,
    // Thin Air) change it: 0 for one they make free.
    uint MpCost(uint actionId);

    // The player's Piety as the client holds it: the duty's synced value.
    int Piety { get; }

    // The player's own pet as the client holds it (UIState.Buddy.PetInfo): the Pet row 260 set, which
    // the client's own action gates read, 0 for none; and the entity 257 named, 0xE0000000 for none,
    // which Dalamud's PetBuddy reads.
    byte PetRow { get; }
    uint PetEntityId { get; }

    // PlayerState.Attributes[attribute] (CS PlayerAttribute); 0 when the client holds none.
    int Attribute(int attribute);

    // The percent every weaponskill, spell and cast of the player's takes of its usual time, as the server
    // sends it with the player's other stats whenever a speed effect starts or ends; 100 for none.
    int Haste { get; }
    void SendHaste(int percent);

    // The level the player's gear is for: their own, unsynced.
    byte GearLevel { get; }

    // The same character's native outside what multiplayer records or replays, for the server's
    // answers to the player's own presses (their EffectResults).
    IBattleCharaProxy Direct(IBattleCharaProxy proxy);
}
