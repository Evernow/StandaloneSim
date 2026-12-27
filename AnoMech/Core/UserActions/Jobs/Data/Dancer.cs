using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

internal static unsafe partial class JobActions
{
    public const ushort ClosedPosition = LastingBond.ClosedPosition, DancePartner = LastingBond.DancePartner;
    public const ushort StandardEsprit = 1847, TechnicalEsprit = 1848;
    private const float TechnicalReach = 30f, ImprovisationReach = 8f;

    private static JobTable Dancer() => new(JobId.Dancer)
    {
        Actions = new()
        {
            [15989] = [Random(0.5f, Status(2693, 30f)), Esprit(5)],          // Cascade → Silken Symmetry
            [15993] = [Random(0.5f, Status(2693, 30f)), Esprit(5)],          // Windmill → Silken Symmetry
            [15990] = [Combo(Random(0.5f, Status(2694, 30f))), Esprit(5)],   // Fountain → Silken Flow (combo bonus)
            [15994] = [Combo(Random(0.5f, Status(2694, 30f))), Esprit(5)],   // Bladeshower → Silken Flow (combo bonus)
            // Reverse Cascade / Fountainfall / Rising Windmill / Bloodshower: a feather, and Esprit +10 from
            // Enhanced Esprit. Their Silken / Flourishing proc is spent in DancerStateHandler.
            [15991] = [Random(0.5f, Gauge(DncFeathers, 1)), Below(84, Esprit(5)), AtLevel(84, Esprit(10))],
            [15992] = [Random(0.5f, Gauge(DncFeathers, 1)), Below(84, Esprit(5)), AtLevel(84, Esprit(10))],
            [15995] = [Random(0.5f, Gauge(DncFeathers, 1)), Below(84, Esprit(5)), AtLevel(84, Esprit(10))],
            [15996] = [Random(0.5f, Gauge(DncFeathers, 1)), Below(84, Esprit(5)), AtLevel(84, Esprit(10))],
            [16007] = [Unlocks(16009, Random(0.5f, Status(1820, 30f)))],   // Fan Dance → Threefold Fan Dance
            [16008] = [Unlocks(16009, Random(0.5f, Status(1820, 30f)))],   // Fan Dance II → Threefold Fan Dance
            [25790] = [Gauge(DncEsprit, 50)],                              // Tillana
            [15997] = [Status(1818, 15f)], [15998] = [Status(1819, 15f)],  // Standard / Technical Step; the steps in DancerStateHandler
            // A finish with no step danced grants no step bonus.
            [16003] = [Regardless(Unlocks(36983, Status(3867, 30f)))],
            [16191] = StandardFinishBonus(), [16192] = StandardFinishBonus(), [36984] = StandardFinishBonus(),   // Single / Double Standard Finish, Finishing Move
            [16004] = [Regardless(Unlocks(25790, Status(2698, 30f)), Unlocks(36985, Status(3869, 30f)))],
            [16193] = TechnicalFinishBonus(), [16194] = TechnicalFinishBonus(), [16195] = TechnicalFinishBonus(), [16196] = TechnicalFinishBonus(),
            [16011] = [Status(1825, 20f), new PartnerStatusEffect(1825, 20f), Unlocks(25792, Status(2700, 20f))],   // Devilment (+ Flourishing Starfall)
            [16013] = [Status(3017, 30f), Status(3018, 30f), Status(1820, 30f), Unlocks(25791, Status(2699, 30f)), Unlocks(36984, Status(3868, 30f))],   // Flourish
            [16012] = [TargetStatus(1826, 15f)],            // Shield Samba
            [16006] = [new ClosedPositionEffect()],         // Closed Position
            [18073] = [new EndingEffect()],                 // Ending
            // Improvisation: the dance and the party's regen. Rising Rhythm is DancerStateHandler's.
            [16014] = [Status(1827, 15f, 0x1B59), new PartyStatusEffect(2695, 15f, ImprovisationReach)],
            [25789] = [new PartyStatusEffect(2697, 30f, ImprovisationReach)],   // Improvised Finish
        },
        Clears = new()
        {
            [1820] = [ActionId(16009)], [2699] = [ActionId(25791)], [2700] = [ActionId(25792)], [2698] = [ActionId(25790)],
            [3867] = [ActionId(36983)], [3868] = [ActionId(36984)], [3869] = [ActionId(36985)],
            [1818] = [ActionId(16003), ActionId(16191), ActionId(16192)],
            [1819] = [ActionId(16004), ActionId(16193), ActionId(16194), ActionId(16195), ActionId(16196)],
            // Improvisation ends on any other action; the press that starts it re-grants after.
            [1827] = [new AnyActionPredicate()],
        },
        CostGauges = new()
        {
            [53] = [DncFeathers],
            [54] = [DncEsprit],
        },
    };

    // The dancer's own Esprit comes only with the Esprit trait and while an Esprit status (1847 from
    // Standard Finish, 1848 from Technical Finish) is held; the party's is DancerStateHandler's.
    private static IActionEffect Esprit(int amount) => AtLevel(76, new HoldingEffect([1847, 1848], [Gauge(DncEsprit, amount)]));

    // Standard Finish to the dancer (1821) and partner (2105), with Esprit to both from the trait.
    // A finish reaches the dancer and the party, so it gives them everything with no enemy in range.
    private static IActionEffect[] StandardFinishBonus() =>
    [
        Regardless(Status(1821, 60f), new PartnerStatusEffect(2105, 60f),
            AtLevel(76, Status(1847, 60f), new PartnerStatusEffect(1847, 60f)),
            Unlocks(36983, Status(3867, 30f))),
    ];

    private static IActionEffect[] TechnicalFinishBonus() =>
    [
        Regardless(new PartyStatusEffect(1822, 20f, TechnicalReach),
            AtLevel(76, new TechnicalEspritEffect()),
            Unlocks(25790, Status(2698, 30f)), Unlocks(36985, Status(3869, 30f))),
    ];

    // Whoever still holds Standard Finish's Esprit from this dancer keeps that one.
    private sealed class TechnicalEspritEffect : IActionEffect
    {
        public void Apply(ActionContext ctx)
        {
            var roles = new List<PartyRole>();
            foreach (var member in Aura.Within(ctx.Caster.Placement(), TechnicalReach))
            {
                if (member.FindStatus(StandardEsprit) is { } held && held.ShownSource == ctx.Caster.GameObjectId) continue;
                member.AddStatus(TechnicalEsprit, 20f).ShownAsFrom(ctx.Caster);
                if (member is ISimPartyMember slot) roles.Add(slot.Role);
            }
            HostReport.RoleStatus(roles, TechnicalEsprit, 20f, 0);
        }
    }

    // The party member the caster's Closed Position names.
    public static SimCharacter? PartnerOf(SimCharacter dancer)
        => Plugin.Game?.World.Party.ActiveMembers().FirstOrDefault(m => !ReferenceEquals(m, dancer) && IsPartnerOf(m, dancer));

    private static bool IsPartnerOf(SimCharacter member, SimCharacter dancer)
        => member.FindStatus(DancePartner) is { } partner && partner.ShownSource == dancer.GameObjectId;

    // Wrapper: apply the inner effects only while the caster holds one of the statuses.
    private sealed class HoldingEffect(ushort[] statusIds, IActionEffect[] inner) : IActionEffect
    {
        public HitNeed Needs => HitNeed.Nothing;

        public void Apply(ActionContext ctx)
        {
            if (!statusIds.Any(ctx.Caster.HasStatus)) return;
            ctx.Run(inner);
        }
    }

    // Leaf: the caster's dance partner gets the status too.
    private sealed class PartnerStatusEffect(ushort statusId, float duration) : IActionEffect
    {
        public void Apply(ActionContext ctx)
        {
            if (PartnerOf(ctx.Caster) is not { } partner) return;
            partner.AddStatus(statusId, duration).ShownAsFrom(ctx.Caster);
            if (partner is ISimPartyMember slot) HostReport.RoleStatus([slot.Role], statusId, duration, 0);
        }
    }

    // Leaf: Closed Position on the dancer and Dance Partner on the party member targeted, both
    // permanent; a partner named before is let go.
    private sealed class ClosedPositionEffect : IActionEffect
    {
        public void Apply(ActionContext ctx)
        {
            if (Plugin.Game is not { } game) return;
            var target = game.World.Party.ActiveMembers().FirstOrDefault(m => (ulong)m.GameObjectId == ctx.TargetId && !ReferenceEquals(m, ctx.Caster));
            if (target == null) return;
            LetGo(ctx.Caster);
            ctx.Caster.AddStatus(ClosedPosition).ShownAsFrom(ctx.Caster);
            target.AddStatus(DancePartner).ShownAsFrom(ctx.Caster);
        }
    }

    // Leaf: Ending lets the partner go.
    private sealed class EndingEffect : IActionEffect
    {
        public void Apply(ActionContext ctx)
        {
            LetGo(ctx.Caster);
            ctx.Caster.RemoveStatus(ClosedPosition);
        }
    }

    // Standard Finish, its Esprit and Devilment go with the partnership; Technical Finish's stay.
    private static readonly ushort[] PartnersOwn = [DancePartner, 2105, 1847, 1825];

    private static void LetGo(SimCharacter dancer)
    {
        if (PartnerOf(dancer) is not { } partner) return;
        foreach (var status in PartnersOwn)
            if (partner.FindStatus(status) is { } held && (held.ShownSource ?? held.SourceObject) == dancer.GameObjectId) partner.RemoveStatus(status);
    }
}
