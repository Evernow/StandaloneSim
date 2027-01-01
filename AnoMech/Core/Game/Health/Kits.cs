using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.Game.Health;

// What a press heals besides its row's own cure, where hits take real HP: by what its user holds, what its combo
// adds, or what waits on its target. In cure potency, a member each.
internal static class Kits
{
    private const uint Spell = 2, Weaponskill = 3, Ability = 4;
    // About a tenth of the damage, as cure potency.
    private const ushort Bloodbath = 84;
    private const float BloodbathShare = 0.27f;
    private const uint Benediction = 140, EssentialDignity = 3614, Pepsis = 24301, CuringWaltz = 16015, EarthsReply = 36944, Clemency = 3541;
    private const ushort RawIntuition = 735, Bloodwhetting = 2678, NascentFlash = 1857, NascentGlint = 1858;
    private const ushort LivingDead = 810, WalkingDead = 811, UndeadRebirth = 3255;
    private const ushort Kardia = 2604, Kardion = 2605, Soteria = 2610, Eudaimonia = 3899, Confession = 1219;
    private const ushort EmergencyTactics = 792, Synastry = 845, SynastryBond = 846, DancePartner = 1824, EarthsResolve = 1180;
    private const ushort EukrasianDiagnosis = 2607, EukrasianPrognosis = 2609;

    // On the user themselves. Combo: only as its combo's next step.
    private static readonly Dictionary<uint, (int Potency, int Since, bool Combo)> OnSelf = new()
    {
        [42]    = (250, 0, true),     // Storm's Path
        [3632]  = (300, 0, true),     // Souleater
        [16139] = (200, 0, true),     // Brutal Shell
        [3641]  = (500, 0, false),    // Abyssal Drain
        [3643]  = (500, 0, false),    // Carve and Spit
        [7384]  = (400, 84, false),   // Holy Spirit
        [16458] = (400, 84, false),   // Holy Circle
        [16459] = (400, 84, false),   // Confiteor
        [25748] = (400, 0, false), [25749] = (400, 0, false), [25750] = (400, 0, false),   // the Blades
    };

    // On everyone a barrier of the action reaches.
    private static readonly Dictionary<uint, (int Potency, int Since)> OnParty = new()
    {
        [7388] = (300, 76),   // Shake It Off
        [3540] = (400, 88),   // Divine Veil
    };

    private static readonly HashSet<uint> RaisedByConfession = [124, 133, 37010, 131, 16534];
    private static readonly HashSet<uint> Barriers = [185, 186, 37013, 37015, 37016];

    // Read before the effects apply, so what they spend still counts.
    public static Dictionary<SimCharacter, int> Extra(ActionContext ctx, byte classJob, int level, PotencyRow? row, bool hit, bool combo)
    {
        var extra = new Dictionary<SimCharacter, int>();
        var source = ctx.Caster;
        void Add(SimCharacter who, int potency)
        {
            if (potency > 0 && who.IsAlive()) extra[who] = extra.GetValueOrDefault(who) + potency;
        }
        if (OnSelf.TryGetValue(ctx.ActionId, out var own) && hit && level >= own.Since && (combo || !own.Combo)) Add(source, own.Potency);
        if (ctx.ActionId == Clemency && ActionTargets.Friendly(ctx).Any(who => who != source)) Add(source, 500);
        if (OnParty.TryGetValue(ctx.ActionId, out var shared) && level >= shared.Since)
            foreach (var who in ActionTargets.Friendly(ctx)) Add(who, shared.Potency);

        var category = Natives.Data.Action(ctx.ActionId)?.ActionCategory;
        if (category is Weaponskill or Ability && hit && row is { Potency: > 0 } && source.HasStatus(Bloodbath)) Add(source, (int)(row.Potency * BloodbathShare));
        if (category == Weaponskill && hit)
        {
            if (source.HasStatus(Bloodwhetting) || source.HasStatus(RawIntuition) || source.HasStatus(NascentFlash)) Add(source, 400);
            if (source.HasStatus(NascentFlash))
                foreach (var who in HeldFrom(source, NascentGlint)) Add(who, 400);
        }
        if (category is Weaponskill or Spell && hit && (source.HasStatus(LivingDead) || source.HasStatus(WalkingDead) || source.HasStatus(UndeadRebirth))) Add(source, 1500);
        if (category == Spell)
        {
            if (hit && row is { Damages: true } or { Dot: > 0 } && source.HasStatus(Kardia))
                foreach (var who in HeldFrom(source, Kardion)) Add(who, (int)((level >= 85 ? 170 : 130) * (source.HasStatus(Soteria) ? 1.7 : 1.0)));
            foreach (var who in HeldFrom(source, Eudaimonia)) Add(who, 150);
        }
        if (row is { Cure: > 0 })
        {
            foreach (var who in ActionTargets.Friendly(ctx))
            {
                if (RaisedByConfession.Contains(ctx.ActionId) && who.HasStatus(Confession)) Add(who, 200);
                if (Barriers.Contains(ctx.ActionId) && source.HasStatus(EmergencyTactics)) Add(who, row.Cure * row.Barrier / 100);
                if (ctx.ActionId == EssentialDignity) Add(who, (int)((row.UpTo - row.Cure) * Math.Clamp((1f - Left(who)) / 0.7f, 0f, 1f)));
                if (ctx.ActionId == EarthsReply && who == source && who.HasStatus(EarthsResolve)) Add(who, 200);
            }
            if (category == Spell && Natives.Data.Action(ctx.ActionId)?.CastType == CastType.SingleTarget && source.HasStatus(Synastry))
                foreach (var who in HeldFrom(source, SynastryBond)) Add(who, row.Cure * 2 / 5);
            if (ctx.ActionId == CuringWaltz)
                foreach (var partner in HeldFrom(source, DancePartner).ToList())
                    foreach (var who in Aura.Within(partner.Placement(), Natives.Data.Action(CuringWaltz)?.EffectRange ?? 3)) Add(who, row.Cure);
        }
        if (ctx.ActionId == Pepsis)
            foreach (var who in Party) Add(who, Holds(who, EukrasianDiagnosis, source) ? 450 : Holds(who, EukrasianPrognosis, source) ? 350 : 0);
        return extra;
    }

    // All of it at once.
    public static bool HealsToFull(uint actionId) => actionId == Benediction;

    private static float Left(SimCharacter who) => who.Proxy is { Exists: true, MaxHealth: > 0 } p ? (float)p.Health / p.MaxHealth : 1f;

    private static IEnumerable<SimCharacter> Party => Plugin.Game?.World.Party.ActiveMembers() ?? [];
    private static IEnumerable<SimCharacter> HeldFrom(SimCharacter source, ushort statusId) => Party.Where(m => Holds(m, statusId, source));

    private static bool Holds(SimCharacter who, ushort statusId, SimCharacter source)
        => who.ActiveStatuses.Any(s => s.StatusId == statusId && (s.ShownSource ?? s.SourceObject) == source.GameObjectId);
}
