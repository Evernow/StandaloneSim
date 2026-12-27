using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions.Jobs;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Core.UserActions;

internal static unsafe partial class JobActions
{
    internal const ushort MnkOpoForm = 107, MnkRaptorForm = 108, MnkCoeurlForm = 109, MnkPerfectBalance = 110, MnkFormlessFist = 2513;
    internal const ushort MnkBrotherhood = 1185, MnkMeditativeBrotherhood = 1182;
    internal const int MnkOpoFury = 0, MnkRaptorFury = 2, MnkCoeurlFury = 4;

    // Ten while the monk's own Brotherhood is up (only the player grants it in the sim).
    internal static readonly ResourceGauge MnkChakra = new()
    {
        Read = jgm => jgm->Monk.Chakra,
        Write = (jgm, v) => jgm->Monk.Chakra = (byte)v,
        Max = 5,
        Cap = () => Plugin.Game?.Player?.HasStatus(MnkBrotherhood) == true ? 10 : 5,
    };

    private static JobTable Monk() => new(JobId.Monk)
    {
        Actions = new()
        {
            [7395]  = [Status(1181, 20f), Unlocks(36950, Status(3843, 20f))],   // Riddle of Fire + Fire's Rumination
            [25766] = [Status(2687, 15f), Unlocks(36949, Status(3842, 15f))],   // Riddle of Wind + Wind's Rumination
            [7396]  = [TargetStatus(MnkBrotherhood, 20f), TargetStatus(MnkMeditativeBrotherhood, 20f)],   // Brotherhood: self + party within 30y
            [65]    = [TargetStatus(102, 15f)],                 // Mantra: self + party within 30y
            [69]    = [Status(MnkPerfectBalance, 20f, 3)],      // Perfect Balance (3 stk); the third Beast Chakra opens the Blitz window
            [4262]  = [new MonkUnbalancedEffect([Status(MnkFormlessFist, 30f)])],   // Form Shift: no hit, so no chakra
            [7394]  = [Status(1179, 10f), Status(3841, 30f)],   // Riddle of Earth + Earth's Rumination
            [36940] = [Meditation()], [36941] = [Meditation()], [36942] = [Meditation()], [36943] = [Meditation()],

            // Opo-opo form weaponskills → Raptor Form (Opo-opo Chakra under Perfect Balance).
            [53]    = [MnkChakraOn(MonkCrit.OpoFormBonus), SpendFury(MnkOpoFury), MnkForm(MnkRaptorForm, BeastChakraType.OpoOpo)],   // Bootshine
            [36945] = [MnkChakraOn(MonkCrit.OpoFormBonus), SpendFury(MnkOpoFury), MnkForm(MnkRaptorForm, BeastChakraType.OpoOpo)],   // Leaping Opo
            [74]    = [MnkChakraOn(MonkCrit.Roll), OpoFormBonus(SetFury(MnkOpoFury, 1)), MnkForm(MnkRaptorForm, BeastChakraType.OpoOpo)],   // Dragon Kick
            [62]    = [MnkChakraOn(MonkCrit.Roll), MnkForm(MnkRaptorForm, BeastChakraType.OpoOpo)],                 // Arm of the Destroyer
            [25767] = [MnkChakraOn(MonkCrit.OpoFormBonus), MnkForm(MnkRaptorForm, BeastChakraType.OpoOpo)],         // Shadow of the Destroyer
            // Raptor form weaponskills → Coeurl Form (Raptor Chakra).
            [54]    = [MnkChakraOn(MonkCrit.Roll), SpendFury(MnkRaptorFury), MnkForm(MnkCoeurlForm, BeastChakraType.Raptor)],   // True Strike
            [36946] = [MnkChakraOn(MonkCrit.Roll), SpendFury(MnkRaptorFury), MnkForm(MnkCoeurlForm, BeastChakraType.Raptor)],   // Rising Raptor
            [61]    = [MnkChakraOn(MonkCrit.Roll), SetFury(MnkRaptorFury, 1), MnkForm(MnkCoeurlForm, BeastChakraType.Raptor)],  // Twin Snakes
            [16473] = [MnkChakraOn(MonkCrit.Roll), MnkForm(MnkCoeurlForm, BeastChakraType.Raptor)],                 // Four-point Fury
            // Coeurl form weaponskills → Opo-opo Form (Coeurl Chakra).
            [56]    = [MnkChakraOn(MonkCrit.Roll), SpendFury(MnkCoeurlFury), MnkForm(MnkOpoForm, BeastChakraType.Coeurl)],   // Snap Punch
            [36947] = [MnkChakraOn(MonkCrit.Roll), SpendFury(MnkCoeurlFury), MnkForm(MnkOpoForm, BeastChakraType.Coeurl)],   // Pouncing Coeurl
            [66]    = [MnkChakraOn(MonkCrit.Roll), SetFury(MnkCoeurlFury, 2), MnkForm(MnkOpoForm, BeastChakraType.Coeurl)],  // Demolish
            [70]    = [MnkChakraOn(MonkCrit.Roll), MnkForm(MnkOpoForm, BeastChakraType.Coeurl)],                  // Rockbreaker

            // Masterful Blitz and every finisher it resolves to at 70-100 → Formless Fist; the handler moves the Nadi.
            [25764] = Blitz(), [3545] = Blitz(), [36948] = Blitz(), [25765] = Blitz(), [25882] = Blitz(), [25768] = Blitz(), [3543] = Blitz(), [25769] = Blitz(),
            [16476] = [SetGauge(MnkChakra, 0), MnkChakraOn(MonkCrit.Never), Status(2514, 5f, 20)],   // Six-sided Star: closes all chakra, its crits open none
            [36949] = [MnkChakraOn(MonkCrit.Roll)],                                       // Wind's Reply
            [36950] = [MnkChakraOn(MonkCrit.Roll), EvenImmune(new MonkUnbalancedEffect([Status(MnkFormlessFist, 30f)]))],   // Fire's Reply → Formless Fist, not under Perfect Balance
        },
        Clears = new()
        {
            [3843] = [ActionId(36950)], [3842] = [ActionId(36949)], [3841] = [ActionId(36944)],
        },
        CostGauges = new()
        {
            [28] = [MnkChakra],
        },
        // Meditation before the pull; Form Shift's is MonkStateHandler's.
        StartingResources = [SetGauge(MnkChakra, 5)],
    };

    private static IActionEffect[] Blitz() => [MnkChakraOn(MonkCrit.Roll), Regardless(Status(MnkFormlessFist, 30f))];

    private static IActionEffect MnkChakraOn(MonkCrit crit) => new MonkChakraEffect(crit);
    private static IActionEffect MnkForm(ushort next, BeastChakraType chakra) => new MonkFormEffect(next, chakra);
    private static IActionEffect OpoFormBonus(params IActionEffect[] inner) => new MonkOpoFormBonusEffect(inner);
    private static IActionEffect SetFury(int shift, int stacks) => new MonkFuryEffect(shift, stacks);
    private static IActionEffect SpendFury(int shift) => new MonkFuryEffect(shift, null);
    private static IActionEffect Meditation() => new MonkMeditationEffect();

    // Holding opo-opo form, or under Perfect Balance or Formless Fist, which employ all three stances.
    internal static bool MnkInOpoForm(SimCharacter player)
        => player.HasStatus(MnkOpoForm) || player.HasStatus(MnkPerfectBalance) || player.HasStatus(MnkFormlessFist);

    internal static void MnkOpenChakra(int count)
    {
        if (count <= 0) return;
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge != null) MnkChakra.Add(edit.Gauge, count);
    }

    // Slots fill left to right.
    internal static void MnkOpenBeastChakra(BeastChakraType type)
    {
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge == null) return;
        var g = &edit.Gauge->Monk;
        if (g->BeastChakra1 == BeastChakraType.None) g->BeastChakra1 = type;
        else if (g->BeastChakra2 == BeastChakraType.None) g->BeastChakra2 = type;
        else if (g->BeastChakra3 == BeastChakraType.None) g->BeastChakra3 = type;
    }

    internal static int MnkFuryStacks(int shift) => (JobGaugeEdit.Snapshot().Monk.BeastChakraStacks >> shift) & 3;

    // Fury stacks packed into BeastChakraStacks: Opo-opo bits 0-1, Raptor 2-3, Coeurl 4-5.
    internal static void MnkFury(int shift, int? stacks)
    {
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge == null) return;
        var g = &edit.Gauge->Monk;
        var value = stacks ?? ((g->BeastChakraStacks >> shift) & 3) - 1;
        g->BeastChakraStacks = (byte)((g->BeastChakraStacks & ~(3 << shift)) | (System.Math.Max(value, 0) << shift));
    }
}

// How a weaponskill's hit can crit for chakra: a roll, guaranteed by the Opo-opo Form Bonus (Bootshine,
// Leaping Opo, Shadow of the Destroyer), or never counted (Six-sided Star).
internal enum MonkCrit { Roll, OpoFormBonus, Never }

// Leaf: the chakra a landed weaponskill opens. Deep Meditation: a crit opens one, 80% of the time below 74
// (Deep Meditation II). The monk's own Meditative Brotherhood: one more per weaponskill, always from 88
// (Enhanced Brotherhood), 20% below. Reads the form before MonkFormEffect consumes it.
internal sealed class MonkChakraEffect(MonkCrit crit) : IActionEffect
{
    private const int DeepMeditationLevel = 38, DeepMeditationIILevel = 74, EnhancedBrotherhoodLevel = 88;
    private const float DeepMeditationChance = 0.8f, BrotherhoodChance = 0.2f;

    public void Apply(ActionContext ctx)
    {
        if (!ctx.CasterIsPlayer) return;
        var player = ctx.Caster;
        var level = Natives.PlayerActionState.Level;
        // The very crit the hit shows, one chakra however many enemies it was on.
        var crits = crit == MonkCrit.OpoFormBonus && JobActions.MnkInOpoForm(player)
                    || crit != MonkCrit.Never && ActionResult.Collecting is { AnyCrit: true };
        var opened = 0;
        if (crits && level >= DeepMeditationLevel && (level >= DeepMeditationIILevel || ctx.Rng.NextSingle() < DeepMeditationChance)) opened++;
        JobActions.MnkOpenChakra(opened);
        // Brotherhood's own waits for the hit to land, and for what the monk holds then.
        var chance = level >= EnhancedBrotherhoodLevel ? 1f : BrotherhoodChance;
        MonkStateHandler.Hits.Add(LandsAfter.GetValueOrDefault(ctx.ActionId, 0.8f), () =>
        {
            if (player.HasStatus(JobActions.MnkMeditativeBrotherhood) && (chance >= 1f || ctx.Rng.NextSingle() < chance)) JobActions.MnkOpenChakra(1);
        });
    }

    // Seconds from the press to the hit.
    private static readonly Dictionary<uint, float> LandsAfter = new()
    {
        [66] = 1.60f, [36950] = 1.39f, [74] = 1.24f, [36949] = 1.16f, [36947] = 0.97f, [36946] = 0.91f, [61] = 0.85f, [25768] = 0.73f, [16476] = 0.58f, [36945] = 0.54f, [25767] = 0.38f,
    };
}

// Leaf: a form weaponskill's stance. Under Perfect Balance it spends a stack, ends the held form and grants
// no new one, opening a Beast Chakra instead (Enhanced Perfect Balance, 60); otherwise it ends Formless Fist
// and the held form and changes form.
internal sealed class MonkFormEffect(ushort nextForm, BeastChakraType chakra) : IActionEffect
{
    public HitNeed Needs => HitNeed.Nothing;

    private const int EnhancedPerfectBalanceLevel = 60;
    private const float FormSeconds = 30f;
    private static readonly ushort[] Forms = [JobActions.MnkOpoForm, JobActions.MnkRaptorForm, JobActions.MnkCoeurlForm];

    public void Apply(ActionContext ctx)
    {
        if (!ctx.CasterIsPlayer) return;
        var player = ctx.Caster;
        var balanced = player.HasStatus(JobActions.MnkPerfectBalance);
        // Under Perfect Balance a miss opens its chakra all the same, which is how a blitz is readied with
        // nothing in reach; without it the form stays.
        if (!balanced && ctx.Reached < HitNeed.Bite) return;
        foreach (var form in Forms) player.RemoveStatus(form);
        if (balanced)
        {
            player.RemoveStatus(JobActions.MnkPerfectBalance, stacks: 1);
            if (Natives.PlayerActionState.Level >= EnhancedPerfectBalanceLevel) JobActions.MnkOpenBeastChakra(chakra);
            return;
        }
        player.RemoveStatus(JobActions.MnkFormlessFist);
        player.AddStatus(nextForm, FormSeconds).ShownAsFrom(player);
    }
}

// Wrapper: the Opo-opo Form Bonus (Dragon Kick's Fury), read before MonkFormEffect ends the form.
internal sealed class MonkOpoFormBonusEffect(IActionEffect[] inner) : IActionEffect
{
    public HitNeed Needs => HitNeed.Nothing;

    public void Apply(ActionContext ctx)
    {
        if (!ctx.CasterIsPlayer || !JobActions.MnkInOpoForm(ctx.Caster)) return;
        ctx.Run(inner);
    }
}

// Wrapper: Formless Fist, which Perfect Balance keeps off.
internal sealed class MonkUnbalancedEffect(IActionEffect[] inner) : IActionEffect
{
    public HitNeed Needs => HitNeed.Nothing;

    public void Apply(ActionContext ctx)
    {
        if (!ctx.Caster.HasStatus(JobActions.MnkPerfectBalance)) ctx.Run(inner);
    }
}

// Leaf: set a Fury to `stacks`, or spend one when null.
internal sealed class MonkFuryEffect(int shift, int? stacks) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        if (ctx.CasterIsPlayer) JobActions.MnkFury(shift, stacks);
    }
}

// Leaf: the Meditations open one chakra, or all five outside combat.
internal sealed class MonkMeditationEffect : IActionEffect
{
    private const int OutOfCombatChakra = 5;

    public void Apply(ActionContext ctx)
    {
        if (!ctx.CasterIsPlayer) return;
        JobActions.MnkOpenChakra(Plugin.Game?.World.Party.InCombat == true ? 1 : OutOfCombatChakra);
    }
}
