using System;
using System.Numerics;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Core.UserActions.Jobs;

// Black Mage's elemental gauge as the 7.2+ server keeps it: Astral Fire / Umbral Ice last until replaced,
// Thunderhead comes with each change of aspect, the Paradox marker with each swap out of a full stance,
// and EnochianTimer counts down to the next Polyglot. Also the MP the gauge moves (Ice-spell and Umbral
// Soul restores, Manafont, Flare and Despair taking all MP) and Ley Lines' Circle of Power.
// Runs after JobActionHandler; ManaHandler has already charged the client's cost.
internal sealed unsafe class BlackMageStateHandler : IUserActionHandler
{
    private const uint Fire = 141, FireII = 147, HighFireII = 25794, FireIII = 152, FireIV = 3577;
    private const uint Blizzard = 142, BlizzardII = 25793, HighBlizzardII = 25795, BlizzardIII = 154, BlizzardIV = 3576;
    private const uint Freeze = 159, Flare = 162, FlareStar = 36989, Despair = 16505;
    private const uint UmbralSoul = 16506, Transpose = 149, Manafont = 158, Paradox = 25797;
    private const int FlarePercent = 66;
    private const uint LeyLines = 3573, Retrace = 36988;
    private const ushort Firestarter = 165, Thunderhead = 3870, LeyLinesStatus = 737, CircleOfPower = 738;
    private const float PolyglotSeconds = 30f, CircleDelay = 0.5f;

    // Seconds to the next Polyglot, kept here so frames don't lose the fraction the short drops.
    private float polyglotLeft, circleIn;
    private readonly GroundCircle circle = new(areaId: 0x179, radius: 3f, appears: 0.7f);

    public void OnScenarioStart()
    {
        polyglotLeft = 0f;
        circle.Lift();
    }

    public void OnRotationStart()
    {
        if (PlayerJob.Current != JobId.BlackMage || Plugin.Game?.Player is not { } player) return;
        polyglotLeft = JobGaugeEdit.Snapshot().BlackMage.EnochianTimer is > 0 and var left ? left / 1000f : PolyglotSeconds;
        circleIn = 0f;
        if (player.HasStatus(LeyLinesStatus)) circle.Lay(player.Position);
    }

    public void OnSessionEnd() => circle.Lift();

    public void OnAction(ActionType actionType, uint actionId, ulong targetId, Vector3? location)
    {
        if (actionType != ActionType.Action || PlayerJob.Current != JobId.BlackMage) return;
        if (Plugin.Game?.Player is not { } player) return;
        if (actionId is LeyLines or Retrace)
        {
            // Retrace moves the circle without touching Ley Lines' timer.
            circle.Lay(player.Position);
            circleIn = CircleDelay;
            return;
        }

        var level = Natives.PlayerActionState.Level;
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge == null) return;
        var g = &edit.Gauge->BlackMage;
        int stance = g->ElementStance, cap = StanceCap(level);
        var bit = Hit.Bit;

        switch (actionId)
        {
            // "Grants Astral Fire or removes Umbral Ice": from Umbral Ice it goes neutral.
            case Fire:
                if (stance < 0) Aspect(g, 0, player, level);
                else
                {
                    if (stance > 0) SpendHearts(g, 1);
                    Aspect(g, Math.Min(stance + 1, cap), player, level);
                }
                break;

            // Below 35 Fire II grants one stack like Fire.
            case FireII or HighFireII:
                if (stance > 0) SpendHearts(g, 1);
                Aspect(g, level >= 35 ? 3 : stance < 0 ? 0 : Math.Min(stance + 1, cap), player, level);
                break;

            // A Firestarter Fire III costs nothing, so it spends no heart.
            case FireIII:
                if (stance > 0 && !player.HasStatus(Firestarter)) SpendHearts(g, 1);
                player.RemoveStatus(Firestarter);
                Aspect(g, 3, player, level);
                break;

            case FireIV:
                SpendHearts(g, 1);
                if (level >= 100 && bit) g->AstralSoulStacks = Math.Min(g->AstralSoulStacks + 1, 6);
                break;

            // Despair and Flare take all MP; with hearts Flare leaves 34% of it and spends them all.
            case Despair:
                SetMana(player, 0);
                Aspect(g, 3, player, level);
                break;

            case Flare:
                SetMana(player, g->UmbralHearts > 0 ? Mana(player) - Mana(player) * FlarePercent / 100 : 0);
                g->UmbralHearts = 0;
                Aspect(g, 3, player, level);
                if (level >= 100 && bit) g->AstralSoulStacks = Math.Min(g->AstralSoulStacks + 3, 6);
                break;

            case FlareStar:
                g->AstralSoulStacks = 0;
                break;

            case Blizzard:
                Aspect(g, stance > 0 ? 0 : Math.Max(stance - 1, -cap), player, level);
                IceLanded(stance, player);
                break;

            case BlizzardII or HighBlizzardII:
                Aspect(g, level >= 35 ? -3 : stance > 0 ? 0 : Math.Max(stance - 1, -cap), player, level);
                IceLanded(stance, player);
                break;

            case BlizzardIII:
                Aspect(g, -3, player, level);
                IceLanded(stance, player);
                break;

            case Freeze or BlizzardIV:
                if (level >= 58 && bit) g->UmbralHearts = 3;
                IceLanded(stance, player);
                break;

            // Out of combat it fills the stance, the hearts and the MP at once.
            case UmbralSoul when !InCombat():
                Aspect(g, -cap, player, level);
                if (level >= 58) g->UmbralHearts = 3;
                ManaHandler.Add(player, 10000);
                break;

            case UmbralSoul:
                Aspect(g, Math.Max(stance - 1, -cap), player, level);
                if (level >= 58) g->UmbralHearts = (byte)Math.Min(g->UmbralHearts + 1, 3);
                ManaHandler.Add(player, IceRestore(stance));
                break;

            case Transpose:
                if (stance != 0) Aspect(g, stance > 0 ? -1 : 1, player, level);
                break;

            case Manafont:
                ManaHandler.Add(player, 10000);
                Aspect(g, 3, player, level);
                if (level >= 58) g->UmbralHearts = 3;
                if (level >= 90) g->ParadoxActive = true;
                break;

            // In Astral Fire it grants Firestarter. In Umbral Ice it adds no stack (7.2 removed that).
            case Paradox:
                g->ParadoxActive = false;
                if (stance > 0 && bit) player.AddStatus(Firestarter).ShownAsFrom(player);
                break;
        }
    }

    // Moves the stance and everything a change of aspect brings.
    private void Aspect(BlackMageGauge* g, int stance, SimPlayer player, int level)
    {
        int old = g->ElementStance;
        // A spell that damages nobody changes no element; Transpose and the like are no attack.
        if (stance == old || !Hit.Bit) return;
        var swap = old != 0 && stance != 0 && Math.Sign(old) != Math.Sign(stance);
        if (old == 0 || swap) player.AddStatus(Thunderhead).ShownAsFrom(player);
        // Aspect Mastery V: armed by leaving Astral Fire III, or Umbral Ice III with 3 hearts, for the other element.
        if (swap && level >= 90 && (old == 3 || old == -3 && g->UmbralHearts == 3)) g->ParadoxActive = true;
        if (old > 0 && stance <= 0) g->AstralSoulStacks = 0;
        g->ElementStance = (sbyte)stance;
        if (stance == 0)
        {
            g->EnochianActive = false;
            g->ParadoxActive = false;
            g->UmbralHearts = 0;
            g->EnochianTimer = 0;
        }
        else if (level >= 56 && !g->EnochianActive)
        {
            g->EnochianActive = true;
            polyglotLeft = PolyglotSeconds;
            if (level >= 70) g->EnochianTimer = (short)(PolyglotSeconds * 1000f);
        }
    }

    // An Ice spell restores by the Umbral Ice it was cast in, not the one it leaves: nothing out of Astral Fire.
    private static void IceLanded(int stance, SimPlayer player)
    {
        if (Hit.Bit) ManaHandler.Add(player, IceRestore(stance));
    }

    private static int IceRestore(int stance) => stance switch { -1 => 2500, -2 => 5000, <= -3 => 10000, _ => 0 };

    private static int StanceCap(int level) => level >= 35 ? 3 : level >= 20 ? 2 : 1;

    private static void SpendHearts(BlackMageGauge* g, int n) => g->UmbralHearts = (byte)Math.Max(g->UmbralHearts - n, 0);

    private static int Mana(SimPlayer player) => player.Proxy is { Exists: true } chara ? (int)chara.Mana : 0;

    private static void SetMana(SimPlayer player, int mana) => ManaHandler.Add(player, mana - Mana(player));

    private static bool InCombat() => Plugin.Game?.World.Party.InCombat ?? false;

    public void OnTick(float deltaSeconds)
    {
        if (PlayerJob.Current != JobId.BlackMage || Plugin.Game?.Player is not { } player)
        {
            circle.Lift();
            return;
        }
        TickCircle(player, deltaSeconds);

        var level = Natives.PlayerActionState.Level;
        if (level < 70) return;
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge == null) return;
        var g = &edit.Gauge->BlackMage;
        if (!g->EnochianActive) return;
        // At the cap the countdown keeps cycling and the Polyglot is lost.
        polyglotLeft -= deltaSeconds;
        if (polyglotLeft <= 0f)
        {
            polyglotLeft += PolyglotSeconds;
            if (g->PolyglotStacks < JobActions.BlmPolyglotCap(level)) g->PolyglotStacks++;
        }
        g->EnochianTimer = (short)Math.Clamp(polyglotLeft * 1000f, 0f, PolyglotSeconds * 1000f);
    }

    // Circle of Power: held while standing in the circle Ley Lines drew, for as long as Ley Lines lasts.
    private void TickCircle(SimPlayer player, float deltaSeconds)
    {
        circleIn -= deltaSeconds;
        if (!player.HasStatus(LeyLinesStatus)) circle.Lift();
        circle.Tick(player, deltaSeconds);
        var inside = circleIn <= 0f && circle.Holds(player);
        if (inside && !player.HasStatus(CircleOfPower)) player.AddStatus(CircleOfPower).ShownAsFrom(player);
        else if (!inside && player.HasStatus(CircleOfPower)) player.RemoveStatus(CircleOfPower);
    }
}
