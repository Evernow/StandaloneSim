using System.Numerics;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Tests;

// Starts in the inn; Enter puts the player at the spawn and loads in LoadSeconds, at once by
// default; Revert puts them back. As in the real client the zone takes packets from the start,
// loaded or not.
internal sealed class FakeZoneControl(FakeCharacter player, FakeArena arena, FakeAttackLists attackLists, SimTimeline timeline) : IZoneControl
{
    private Vector3 innPosition;
    private float innRotation;

    private float loadedAt;
    private bool loaded;

    public bool IsActive { get; private set; }

    public float LoadSeconds { get; set; }

    public bool IsReady(bool mapEffects) => IsActive;

    // Kept once reached: a run's start sets the clock back.
    public bool HasLoaded => IsActive && (loaded |= timeline.Clock() >= loadedAt);

    public bool IsInInn() => !IsActive;

    // With GatesOnInput, the real gate's refusals a player's own doing brings on, out of a stay: a cast,
    // a jump, a pose or a fashion accessory refuses outright, and what they did last settles for SettleSeconds. Off, nothing
    // refuses, as the tests written before it expect.
    public bool GatesOnInput { get; set; }
    public float SettleSeconds { get; set; } = (float)ZoneControl.SettleSeconds;
    public Func<bool> Posing { get; set; } = () => false;
    public bool AccessoryOut { get; set; }
    public Func<bool> Airborne { get; set; } = () => false;
    private float? lastBusyAt;

    public void NoteBusy() => lastBusyAt = timeline.Clock();

    public string? StartBlockedReason(out string? settling)
    {
        settling = null;
        if (!GatesOnInput || IsActive) return null;
        if (player.IsCasting) return $"casting {player.CastActionId}";
        if (Airborne()) return "busy";
        if (Posing()) return "seated, dozing or in an emote";
        if (AccessoryOut) return "a fashion accessory is out";
        if (lastBusyAt is not { } at || timeline.Clock() - at >= SettleSeconds) return null;
        settling = "the last action";
        return "the last action is still settling";
    }

    public void EndSpeedBuffs() { }

    public bool Enter(uint territoryId, Vector3 playerSpawn)
    {
        if (StartBlockedReason(out _) != null) return false;
        innPosition = player.Position;
        innRotation = player.Rotation;
        player.Position = playerSpawn;
        IsActive = true;
        loadedAt = timeline.Clock() + LoadSeconds;
        loaded = false;
        arena.Load(territoryId);
        attackLists.Enter(territoryId);
        return true;
    }

    public void Revert()
    {
        if (!IsActive) return;
        player.Position = innPosition;
        player.Rotation = innRotation;
        IsActive = false;
        arena.Load(0);
        attackLists.Leave();
    }

    public void ApplyWeather(byte weatherId) => ShowWeather(weatherId, "apply");
    public void SetWeather(byte weatherId, float transition = 0.5f) => ShowWeather(weatherId, $"transition={SimTimeline.F(transition, "F1")}");
    private void ShowWeather(byte weatherId, string detail)
    {
        timeline.Add("weather", id: weatherId.ToString(), name: "Weather", detail: detail);
        arena.SetWeather(weatherId);
    }

    public void TickWeather() { }
    public void TickGuard() { }
    public bool InjectIncomingPacket(uint sourceEntityId, ushort opcode, ReadOnlySpan<byte> body, string what) => false;
    public void HoldSendFirewall(bool hold) { }
    public uint MaxActionEffectCounter => 0;

    public void Dispose() { }
}
