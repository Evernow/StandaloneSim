using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

internal static unsafe partial class JobActions
{
    // The MP cost the client takes off itself, in percent.
    private const ushort FreeOfMp = unchecked((ushort)-100);
    private const ushort Freecure = 155, ThinAir = 1217, Temperance = 1872, LiturgyOfTheBell = 2709;

    private static JobTable WhiteMage() => new(JobId.WhiteMage)
    {
        Actions = new()
        {
            [120]   = [AtLevel(32, Random(0.15f, Status(Freecure, 15f)))],   // Cure → Freecure (trait 25)
            [121]   = [EnemyStatus(143, 30f)],    // Aero
            [132]   = [EnemyStatus(144, 30f)],    // Aero II (the lv70 form)
            [16532] = [EnemyStatus(1871, 30f)],   // Dia
            [133]   = [TargetStatus(150, 15f)],   // Medica II: party regen
            [37010] = [TargetStatus(3880, 15f)],  // Medica III
            [137]   = [TargetStatus(158, 18f)],   // Regen
            [136]   = [Status(157, 15f), Unlocks(37009, Status(3879, 30f, 3))],   // Presence of Mind (+3 Sacred Sight, trait 623)
            [3571]  = [Regardless(RestoreMana(5))],           // Assize
            [7430]  = [Status(ThinAir, 12f, FreeOfMp)],     // Thin Air: spent by WhiteMageStateHandler
            [7432]  = [TargetStatus(1218, 15f)],  // Divine Benison
            [7433]  = [TargetStatus(1219, 10f, unchecked((ushort)-10))],  // Plenary Indulgence → Confession, party 30y
            // Blood Lily from Transcendent Afflatus (74), which unlocks Misery with it.
            [16531] = [Unlocks(16535, Gauge(WhmBloodLily, 1))],   // Afflatus Solace
            [16534] = [Unlocks(16535, Gauge(WhmBloodLily, 1))],   // Afflatus Rapture
            // Temperance: the party's 1873 is its aura (WhiteMageStateHandler); Divine Grace from 100 (trait 626).
            [16536] = [Status(Temperance, 20f), Unlocks(37011, Status(3881, 30f))],
            [25861] = [TargetStatus(2708, 8f)],   // Aquaveil
            [25862] = [Status(LiturgyOfTheBell, 20f, 5)],   // Liturgy of the Bell: 5 stacks
            [28509] = [Remove(LiturgyOfTheBell)],           // its second press: the remaining stacks heal at once
            // Divine Caress: barrier, then Divine Aura's regen once it ends.
            [37011] = [TargetStatusThen(3903, 10f, 3904, 15f, regen: 200)],
            [3569]  = [Below(AsylumUpgrade, Status(739, 24f)), AtLevel(AsylumUpgrade, Status(AsylumStatus, 24f))],   // Asylum: whoever stands in it (WhiteMageStateHandler)
        },
        Clears = new()
        {
            [3879] = [ActionId(37009)],   // Sacred Sight: a stack per Glare IV
            [3881] = [ActionId(37011)],   // Divine Grace: consumed by Divine Caress
            [Freecure] = [ActionId(135)], // consumed by Cure II
        },
        CostGauges = new()
        {
            [56] = [WhmBloodLily],
            [57] = [WhmLily],
        },
        // Lilies grow only in combat, but a duty and every pull start with them full.
        StartingResources = [SetGauge(WhmLily, 3), AtLevel(74, SetGauge(WhmBloodLily, 3))],
    };

    public const int AsylumUpgrade = 78;
    public const ushort AsylumStatus = 1911;

    // ---- Effects the healer tables share (WHM, SCH, AST, SGE) ----

    private static IActionEffect RestoreMana(int percentOfMax) => new RestoreManaEffect(percentOfMax);
    private static IActionEffect TargetStatusThen(ushort statusId, float duration, ushort thenId, float thenDuration, int regen = 0)
        => new StatusThenEffect(statusId, duration, thenId, thenDuration, self: false, regen);
    private static IActionEffect StatusThen(ushort statusId, float duration, ushort thenId, float thenDuration)
        => new StatusThenEffect(statusId, duration, thenId, thenDuration, self: true);
    private static IActionEffect RemoveFromRecipients(params ushort[] statusIds) => new RemoveFromRecipientsEffect(statusIds);
    private static IActionEffect UpgradeOnRecipients(ushort fromId, ushort toId, float duration) => new UpgradeOnRecipientsEffect(fromId, toId, duration);
    private static IActionEffect PartyWithin(float radius, ushort statusId, float duration) => new PartyWithinEffect(radius, statusId, duration);
    private static IActionEffect MoveTargetStatus(ushort statusId) => new MoveTargetStatusEffect(statusId);

    // A percentage of the player's max MP back (Assize, Aetherflow, the Draws, the Addersgall spenders).
    private sealed class RestoreManaEffect(int percentOfMax) : IActionEffect
    {
        public void Apply(ActionContext ctx)
        {
            if (!ctx.CasterIsPlayer || ctx.Caster.Proxy is not { Exists: true } chara) return;
            ManaHandler.Add(ctx.Caster, (int)(chara.MaxMana * percentOfMax / 100));
        }
    }

    // A status that leaves another behind when it runs out (Divine Caress → Divine Aura, Earthly →
    // Giant Dominance). Removed early, it leaves nothing.
    // regen: the potency the second one heals by.
    private sealed class StatusThenEffect(ushort statusId, float duration, ushort thenId, float thenDuration, bool self, int regen = 0) : IActionEffect
    {
        public void Apply(ActionContext ctx)
        {
            IReadOnlyList<SimCharacter> recipients = self ? [ctx.Caster] : ActionTargets.Friendly(ctx);
            foreach (var member in recipients)
            {
                var caster = ctx.Caster;
                var status = member.AddStatus(statusId, duration).ShownAsFrom(caster);
                status.RanOut = () =>
                {
                    var then = member.AddStatus(thenId, thenDuration).ShownAsFrom(caster);
                    if (regen > 0 && caster is SimPlayer player) PeriodicTicks.Regen(player, member, then, regen);
                };
            }
        }
    }

    // Takes the caster's own copies of the statuses off everyone the action reaches (Microcosmos, Pepsis).
    private sealed class RemoveFromRecipientsEffect(ushort[] statusIds) : IActionEffect
    {
        public void Apply(ActionContext ctx)
        {
            foreach (var member in ActionTargets.Friendly(ctx))
                foreach (var id in statusIds)
                    if (member.FindStatus(id) is { } status && status.ShownSource == ctx.Caster.GameObjectId)
                        member.RemoveStatus(id);
        }
    }

    // Recipients holding the caster's `fromId` get `toId` instead (Horoscope → Horoscope Helios; the
    // exclusion group swaps them).
    private sealed class UpgradeOnRecipientsEffect(ushort fromId, ushort toId, float duration) : IActionEffect
    {
        public void Apply(ActionContext ctx)
        {
            foreach (var member in ActionTargets.Friendly(ctx))
                if (member.FindStatus(fromId) is { } status && status.ShownSource == ctx.Caster.GameObjectId)
                {
                    member.RemoveStatus(fromId);
                    member.AddStatus(toId, duration).ShownAsFrom(ctx.Caster);
                }
        }
    }

    // A status on every party member within `radius` of the caster, a radius the sheet row doesn't carry
    // (Collective Unconscious's Wheel of Fortune ring).
    private sealed class PartyWithinEffect(float radius, ushort statusId, float duration) : IActionEffect
    {
        public void Apply(ActionContext ctx)
        {
            foreach (var member in HealerParty.Within(ctx.Caster, radius))
                member.AddStatus(statusId, duration).ShownAsFrom(ctx.Caster);
        }
    }

    // A status only one party member holds from the caster at a time: pressing again moves it (Kardion).
    private sealed class MoveTargetStatusEffect(ushort statusId) : IActionEffect
    {
        public void Apply(ActionContext ctx)
        {
            foreach (var member in Plugin.Game?.World.Party.ActiveMembers() ?? [])
                if (member.FindStatus(statusId) is { } status && status.ShownSource == ctx.Caster.GameObjectId)
                    member.RemoveStatus(statusId);
            foreach (var member in ActionTargets.Friendly(ctx))
                member.AddStatus(statusId, 0f).ShownAsFrom(ctx.Caster);
        }
    }
}

// Party lookups the healer state handlers share.
internal static class HealerParty
{
    public static IEnumerable<SimCharacter> Within(SimCharacter centre, float radius)
        => (Plugin.Game?.World.Party.ActiveMembers() ?? []).Where(m => InRange(centre, m, radius)).ToList();

    public static bool InRange(SimCharacter centre, SimCharacter member, float radius)
    {
        var dx = member.Position.X - centre.Position.X;
        var dz = member.Position.Z - centre.Position.Z;
        var reach = radius + member.HitboxRadius;
        return dx * dx + dz * dz <= reach * reach;
    }

    // Where a press on the ground went, the player's own spot if it names none.
    public static Placement SpotOf(this SimPlayer player, Vector3? location)
        => location is { } point && Plugin.Game is { } game ? new Placement(game.World.Coordinates.ToLocal(point), player.Rotation) : player.Placement();

    // What a status on the holder gives everyone in reach of it, or of the spot it was laid at (Temperance,
    // Seraphism, Asylum, Sacred Soil, Collective Unconscious).
    public static void TickAura(this Aura aura, float deltaSeconds, SimCharacter holder, ushort sourceId, ushort auraId, float seconds, float radius, Placement? spot = null)
    {
        if (holder.FindStatus(sourceId) is not { Landed: true }) aura.End();
        else aura.Tick(deltaSeconds, auraId, seconds, holder, spot ?? holder.Placement(), radius);
    }

    public static bool InCombat => Plugin.Game?.World.Party.InCombat ?? false;
}
