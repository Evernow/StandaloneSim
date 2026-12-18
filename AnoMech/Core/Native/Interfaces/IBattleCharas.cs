using System;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.Native.Interfaces;

// Creates and finds BattleCharas. Placements are world space.
public interface IBattleCharas
{
    IBattleCharaProxy LocalPlayer { get; }

    // The engine's own NpcSpawn handler builds the actor from a packet built from the config, a
    // few frames later; until then the proxy doesn't exist. Its
    // slot stays reserved until ReleaseSlot. Null when a sheet row is missing or no slot is free.
    IBattleCharaProxy? SpawnBattleNpcFromPacket(EnemySpawnConfig config, Placement placement, out uint entityId);

    // A Lalafell party doppel wearing the preset's gear, built by the engine's own PlayerSpawn
    // handler; arrives and reserves its slot like SpawnBattleNpcFromPacket.
    IBattleCharaProxy? SpawnDoppel(PartyMemberPreset preset, byte level, Placement placement, out uint entityId);

    bool IsInCharacterManager(uint entityId);

    void ReleaseSlot(int slot);

    // False where another client's sim spawns every NPC (a multiplayer peer): its own sim spawns
    // none, pets included.
    bool SpawnsOwnNpcs => true;

    // False until a multiplayer host's seats are known to its recording.
    bool SpawnsReachEveryClient => true;

    // A multiplayer host records what `show` sends, and the actors it spawns from then on, for its
    // peers even before the run's recording starts.
    void ReachEveryClient(Action show) => show();
}
