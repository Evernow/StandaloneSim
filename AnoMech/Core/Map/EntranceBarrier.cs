using System.Numerics;

namespace AnoMech.Core.Map;

// A duty's spawn wall: a layout SharedGroup (wall VFX, sound and collision) bound to an EObj
// placement. The server spawns that EObj at zone-in and opens the wall at commence with
// DirectorEObjMod. Position is global, as the server sends it; the player spawns there.
// CommenceState null: a dungeon arena whose wall the server leaves as it spawned for the fight.
// A dungeon boss's exit spawns in event state 7, hidden until the kill.
public readonly record struct EntranceBarrier(uint EObjId, uint EObjLayoutId, uint WallLayoutId, Vector3 Position, float Rotation,
                                              uint? CommenceState = 7, byte SpawnEventState = 0, byte TargetableStatus = 5);
