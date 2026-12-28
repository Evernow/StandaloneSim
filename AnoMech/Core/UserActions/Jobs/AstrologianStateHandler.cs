using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Core.UserActions.Jobs;

// Astrologian's Astrosign deck — the packed AstrologianGauge.Cards short (three 4-bit play slots at
// bits 0-3/4-7/8-11 + the Minor-Arcana slot at bits 12-15, each nibble an AstrologianCard value) plus
// the CurrentDraw enum. A scalar ResourceGauge can't hold this, so the deck lives here; the cards'
// statuses and the Draws' MP stay in the JobActions data table.
//
// Astral/Umbral Draw deal a fixed 3-card + arcana set and flip which draw button is shown next; the
// Play I/II/III and Minor Arcana buttons swap (GetAdjustedActionId) to the held card's own action id,
// so pressing them fires the resolved card id — we key on both the base and swapped ids and clear the
// matching slot.
//
// Also what follows server objects the sim can't spawn: Earthly Star becomes Stellar Detonation while the star
// stands (its Dominance status) and goes off where it was put, Horoscope its second reading while Horoscope is
// on the Astrologian; and the Collective Unconscious ring, which moving ends.
internal sealed unsafe class AstrologianStateHandler : IUserActionHandler
{
    private const float FollowUpWait = 1f;
    private const uint EarthlyStar = 7439, StellarDetonation = 8324, Horoscope = 16557, HoroscopeReading = 16558;
    private const ushort EarthlyDominance = 1224, GiantDominance = 1248, HoroscopeStatus = 1890, HoroscopeHelios = 1891;
    internal const ushort CollectiveUnconscious = 848;
    private const ushort WheelOfFortune = 956;
    private const float RingRadius = 8f, WheelSeconds = 15f, Moved = 0.01f;

    // The star pressed young or left to grow, how long it grows and how long it stays.
    private const uint StellarBurst = 7440, StellarExplosion = 7441;
    private const float StarGrows = 10f, StarSeconds = 20.1f, StarGoesOffAfter = 0.09f, DominanceEndsAfter = 1.65f;

    private readonly Aura wheel = new();
    private Vector3? ringCentre;
    private float ringFacing;
    private (Placement Spot, float Age)? star;
    private readonly LandingHits landing = new();

    // A pull starts with the Astral hand and the Umbral Draw to come.
    public void OnScenarioStart()
    {
        ringCentre = null;
        star = null;
        landing.Clear();
        if (PlayerJob.Current != JobId.Astrologian) return;
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge != null) DealAstral(ref edit.Gauge->Astrologian);
    }

    public void OnRotationStart()
    {
        if (PlayerJob.Current != JobId.Astrologian || Plugin.Game?.Player is not { } player) return;
        if (player.FindStatus(EarthlyDominance) is { } young) star = (player.Placement(), StarGrows - young.RemainingTime);
        else if (player.FindStatus(GiantDominance) is { } grown) star = (player.Placement(), StarGrows * 2f - grown.RemainingTime);
    }

    private static void DealAstral(ref AstrologianGauge g)
    {
        g.Cards = Pack(AstrologianCard.Balance, AstrologianCard.Arrow, AstrologianCard.Spire, AstrologianCard.Lord);
        g.CurrentDraw = AstrologianDraw.Umbral;
    }

    public void OnAction(ActionType actionType, uint actionId, ulong targetId, Vector3? location)
    {
        if (PlayerJob.Current != JobId.Astrologian || Plugin.Game?.Player is not { } caster) return;
        // So does anything used from the bag.
        if (actionType != ActionType.Action)
        {
            caster.RemoveStatus(CollectiveUnconscious);
            return;
        }
        if (actionId == 3613)
        {
            ringCentre = caster.Position;
            ringFacing = caster.Rotation;
            wheel.Restart();
        }
        else if (actionId == EarthlyStar)
        {
            star = (caster.SpotOf(location), 0f);
            Wait(StellarDetonation);
        }
        else if (actionId == Horoscope) Wait(HoroscopeReading);
        else if (actionId == StellarDetonation)
        {
            GoOff(StarGoesOffAfter);
            landing.Add(DominanceEndsAfter, () =>
            {
                caster.RemoveStatus(EarthlyDominance);
                caster.RemoveStatus(GiantDominance);
            });
        }
        using var edit = JobGaugeEdit.Begin();
        var jgm = edit.Gauge;
        if (jgm == null) return;
        ref var g = ref jgm->Astrologian;

        switch (actionId)
        {
            // Draws fill all four slots from the fixed DT sets and flip to the other draw as "next":
            // RSR allows Astral Draw only at ActiveDraw == Astral, XIVCombo shows OriginalHook(Astral Draw) then.
            case 37017: // Astral Draw
                DealAstral(ref g);
                break;
            case 37018: // Umbral Draw
                g.Cards = Pack(AstrologianCard.Spear, AstrologianCard.Bole, AstrologianCard.Ewer, AstrologianCard.Lady);
                g.CurrentDraw = AstrologianDraw.Astral;
                break;

            // Play I — slot 0. Base id + swapped The Balance / The Spear.
            case 37019 or 37023 or 37026: g.Cards = ClearSlot(g.Cards, 0); break;
            // Play II — slot 1. Base id + swapped The Arrow / The Bole.
            case 37020 or 37024 or 37027: g.Cards = ClearSlot(g.Cards, 1); break;
            // Play III — slot 2. Base id + swapped The Spire / The Ewer.
            case 37021 or 37025 or 37028: g.Cards = ClearSlot(g.Cards, 2); break;
            // Minor Arcana — arcana slot. Base id + swapped Lord / Lady of Crowns.
            case 37022 or 7444 or 7445: g.Cards = ClearSlot(g.Cards, 3); break;
        }
    }

    private void GoOff(float after)
    {
        if (star is not { } standing) return;
        star = null;
        var burst = standing.Age < StarGrows ? StellarBurst : StellarExplosion;
        Plugin.Game?.World.PressEvents.Add(after, () => ActionEffectHandler.Follow(burst, standing.Spot));
    }

    // The server keeps the button that follows shut for a second, so a double tap doesn't use it up.
    private static void Wait(uint followUp)
        => Natives.PlayerActionState.SetRecast(Natives.PlayerActionState.RecastGroup(followUp), followUp, FollowUpWait);

    public void OnSessionEnd()
    {
        star = null;
        landing.Clear();
    }

    public void OnTick(float deltaSeconds)
    {
        landing.Tick(deltaSeconds);
        if (PlayerJob.Current != JobId.Astrologian) star = null;
        if (star is { } standing)
        {
            star = standing with { Age = standing.Age + deltaSeconds };
            if (star.Value.Age >= StarSeconds) GoOff(0f);
        }
        TickRing(deltaSeconds);
    }

    // The ring ends when the Astrologian moves or turns; everyone in it gets a fresh Wheel of Fortune at every beat.
    private void TickRing(float deltaSeconds)
    {
        if (ringCentre is not { } centre || Plugin.Game?.Player is not { } player) return;
        if (PlayerJob.Current != JobId.Astrologian || !player.HasStatus(CollectiveUnconscious))
        {
            ringCentre = null;
            return;
        }
        if (Vector3.Distance(player.Position, centre) > Moved || System.MathF.Abs(player.Rotation - ringFacing) > Moved)
        {
            player.RemoveStatus(CollectiveUnconscious);
            ringCentre = null;
            return;
        }
        wheel.Tick(deltaSeconds, WheelOfFortune, WheelSeconds, player, player.Placement(), RingRadius);
    }

    public uint? AdjustActionId(uint actionId) => actionId switch
    {
        EarthlyStar when StarStands() => StellarDetonation,
        Horoscope when HoroscopeHeld() => HoroscopeReading,
        _ => null,
    };

    // Their second forms need the server's object (the star) or state, which the client doesn't have here.
    public uint? AdjustActionStatus(ActionType actionType, uint actionId, bool checkRecast)
    {
        if (actionType != ActionType.Action) return null;
        uint? form = actionId switch
        {
            EarthlyStar or StellarDetonation when StarStands() => StellarDetonation,
            Horoscope or HoroscopeReading when HoroscopeHeld() => HoroscopeReading,
            _ => null,
        };
        if (form is not { } id) return null;
        return checkRecast && !HealerRecast.Ready(id) ? null : 0u;
    }

    private static bool StarStands() => HasOwn(EarthlyDominance) || HasOwn(GiantDominance);

    private static bool HoroscopeHeld() => HasOwn(HoroscopeStatus) || HasOwn(HoroscopeHelios);

    private static bool HasOwn(ushort statusId)
        => PlayerJob.Current == JobId.Astrologian && Plugin.Game?.Player is { } player && player.HasStatus(statusId);

    private static short Pack(AstrologianCard slot0, AstrologianCard slot1, AstrologianCard slot2, AstrologianCard arcana)
        => unchecked((short)((int)slot0 | ((int)slot1 << 4) | ((int)slot2 << 8) | ((int)arcana << 12)));

    private static short ClearSlot(short cards, int slot) => (short)(cards & ~(0xF << (4 * slot)));
}
