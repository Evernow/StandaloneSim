using System.Collections.Generic;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

internal static unsafe partial class JobActions
{
    private const ushort HawksEye = 3861;
    private const float SongReach = 50f;

    private static JobTable Bard() => new(JobId.Bard)
    {
        Actions = new()
        {
            [97]    = [Random(0.2f, Status(HawksEye, 30f))],    // Heavy Shot (Heavier Shot)
            [16495] = [Random(0.35f, Status(HawksEye, 30f))],   // Burst Shot
            [106]   = [Random(0.2f, Status(HawksEye, 30f))],    // Quick Nock (Enhanced Quick Nock)
            [25783] = [Random(0.35f, Status(HawksEye, 30f))],   // Ladonsbite
            [100]   = [EnemyStatus(124, 45f)], [113] = [EnemyStatus(129, 45f)],   // Venomous Bite / Windbite
            // Caustic Bite / Stormbite / Iron Jaws: Hawk's Eye from Bite Mastery II. Iron Jaws' renewal is in BardStateHandler.
            [7406]  = [EnemyStatus(1200, 45f), AtLevel(76, Random(0.35f, Status(HawksEye, 30f)))],
            [7407]  = [EnemyStatus(1201, 45f), AtLevel(76, Random(0.35f, Status(HawksEye, 30f)))],
            [3560]  = [AtLevel(76, Random(0.35f, Status(HawksEye, 30f)))],
            [107]   = [Status(128, 10f), Unlocks(36976, Status(3862, 30f))],   // Barrage (+ Resonant Arrow Ready, Enhanced Barrage)
            // Apex Arrow spends the whole gauge; Blast Arrow Ready reads it first.
            [16496] = [AtLevel(86, new GaugeAtLeastEffect(BrdSoulVoice, 80, [Status(2692, 10f)])), SetGauge(BrdSoulVoice, 0)],
            // Radiant Finale: 2722 is the bard's own, 2964 the party's buff. The codas are spent in BardStateHandler.
            [25785] = [Status(2722, 20f), TargetStatus(2964, 20f), Unlocks(36977, Status(3863, 30f))],
            [101]   = [Status(125, 20f)],              // Raging Strikes
            [118]   = [TargetStatus(141, 20f)],        // Battle Voice
            [7405]  = [TargetStatus(1934, 15f)],       // Troubadour
            [7408]  = [TargetStatus(1202, 15f)],       // Nature's Minne
            // Songs: permanent statuses (Status sheet), ended with the song by BardStateHandler.
            [114]   = [new PartyStatusEffect(2217, 0f, SongReach)],   // Mage's Ballad
            [116]   = [new PartyStatusEffect(2218, 0f, SongReach)],   // Army's Paeon
            [3559]  = [new PartyStatusEffect(2216, 0f, SongReach)],   // the Wanderer's Minuet

            // Physical ranged role, shared by BRD, MCH and DNC. Leg Graze / Foot Graze are left out: bosses
            // are immune and the sim knows no enemy's immunities.
            [7557]  = [new OutOfCombatEffect([TargetStatus(PelotonStatus, 30f)])],   // Peloton
        },
        // Hawk's Eye and Barrage are spent one at a time by BardStateHandler.
        Clears = new()
        {
            [3862] = [ActionId(36976)], [2692] = [ActionId(25784)], [3863] = [ActionId(36977)],
        },
    };

    public const ushort PelotonStatus = 1199;

    // Peloton ends as the party enters battle. Ticked by the BRD, MCH and DNC state handlers.
    public static void EndPelotonInCombat()
    {
        if (Plugin.Game is not { World.Party: { InCombat: true } party }) return;
        foreach (var member in party.ActiveMembers())
            if (member.HasStatus(PelotonStatus)) member.RemoveStatus(PelotonStatus);
    }

    // Wrapper: apply the inner effects only while the player's gauge holds at least `value` (read before
    // anything the press spends from it).
    private sealed class GaugeAtLeastEffect(ResourceGauge gauge, int value, IActionEffect[] inner) : IActionEffect
    {
        public void Apply(ActionContext ctx)
        {
            if (!ctx.CasterIsPlayer) return;
            var jgm = JobGaugeEdit.Peek();
            if (jgm == null || gauge.Read(jgm) < value) return;
            foreach (var e in inner) e.Apply(ctx);
        }
    }

    // Leaf: a status on every party member within `radius` of the caster, for actions whose sheet range
    // doesn't say who they reach (songs, Technical Finish, Improvisation).
    private sealed class PartyStatusEffect(ushort statusId, float duration, float radius) : IActionEffect
    {
        public void Apply(ActionContext ctx)
        {
            if (Plugin.Game is not { } game) return;
            var roles = new List<PartyRole>();
            foreach (var member in game.World.Party.ActiveMembers())
            {
                var dx = member.Position.X - ctx.Caster.Position.X;
                var dz = member.Position.Z - ctx.Caster.Position.Z;
                var reach = radius + member.HitboxRadius;
                if (dx * dx + dz * dz > reach * reach) continue;
                member.AddStatus(statusId, duration).ShownAsFrom(ctx.Caster);
                if (member is ISimPartyMember slot) roles.Add(slot.Role);
            }
            HostReport.RoleStatus(roles, statusId, duration, 0);
        }
    }

    // Wrapper: apply the inner effects only out of combat (Peloton: "has no effect in battle").
    private sealed class OutOfCombatEffect(IActionEffect[] inner) : IActionEffect
    {
        public void Apply(ActionContext ctx)
        {
            if (Plugin.Game?.World.Party.InCombat ?? false) return;
            foreach (var e in inner) e.Apply(ctx);
        }
    }
}
