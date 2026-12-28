using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.RotationStarts;

// The sheets are written for level 100. In a duty synced lower, a button, buff or combo step is the one it
// grew out of, or not there yet.
internal static partial class JobSheets
{
    public const int Full = 100;

    // What an action is before it is learned; one that isn't here is nothing.
    private static readonly Dictionary<uint, uint> Before = new()
    {
        [36963] = 7477, [25780] = 7483, [16481] = 7496, [36962] = 7498,
        [36927] = 3636, [36920] = 17, [36921] = 7383, [25747] = 29, [36923] = 44, [25751] = 3551,
        [16165] = 16144, [36935] = 16148, [25758] = 16161,
        [24313] = 24307, [24307] = 24289,
        [36954] = 78, [36955] = 87, [25771] = 84, [25772] = 88, [16478] = 92, [36958] = 2258,
        [36975] = 110, [16500] = 2872, [36979] = 2874, [36980] = 2890,
    };

    // The level each number of charges comes at.
    private static readonly Dictionary<uint, (int From, int Charges)[]> Charges = new()
    {
        [7499] = [(0, 1), (76, 2)], [16556] = [(0, 1), (88, 2)], [3614] = [(0, 1), (78, 2), (98, 3)], [7386] = [(0, 2), (88, 3)], [16151] = [(0, 1), (84, 2)],
        [7432] = [(0, 1), (88, 2)], [3570] = [(0, 1), (98, 2)], [25762] = [(0, 2), (84, 3)], [83] = [(0, 1), (88, 2)], [36951] = [(0, 1), (84, 2)],
        [2262] = [(0, 1), (64, 2)], [24380] = [(0, 1), (78, 2)], [34646] = [(0, 2), (84, 3)], [110] = [(0, 2), (84, 3)], [16498] = [(0, 1), (94, 2)],
        [2876] = [(0, 1), (84, 2)], [2874] = [(0, 2), (74, 3)], [2890] = [(0, 2), (74, 3)], [16010] = [(0, 1), (68, 2), (78, 3)], [25799] = [(0, 1), (88, 2)],
        [7518] = [(0, 1), (88, 2)], [35348] = [(0, 1), (86, 2)], [35347] = [(0, 2), (96, 3)],
    };

    // How long an action recasts until a trait shortens it.
    private static readonly Dictionary<uint, (int Until, float Seconds)> SlowerBefore = new()
    {
        [16481] = (94, 120), [7496] = (94, 120), [158] = (84, 120), [7561] = (94, 60), [16542] = (98, 90), [3585] = (88, 120), [24300] = (88, 120), [24294] = (94, 90),
        [7405] = (88, 120), [16889] = (88, 120), [16012] = (88, 120), [7519] = (78, 45),
    };

    // The level a status comes at (or loses its stacks at) and what it is before that; 0 for nothing.
    private static readonly Dictionary<ushort, (int From, ShownStatus Before)> StatusBefore = new()
    {
        [3856] = (100, default), [2959] = (90, default), [3855] = (96, default), [4216] = (74, default), [4218] = (100, default),
        [3871] = (92, new(163, 27)),
        [3893] = (92, default), [3894] = (96, new(836, 15)), [1892] = (80, default), [3895] = (100, default), [1881] = (72, new(843, 30)),
        [3836] = (96, new(1972, 15, 3)), [3837] = (100, default), [3835] = (92, new(747, 15)),
        [3019] = (80, default), [3831] = (100, default), [1902] = (76, default), [3827] = (76, default), [3828] = (76, default), [3829] = (92, new(74, 15)),
        [2624] = (90, default), [3834] = (100, default), [3833] = (96, default), [3901] = (96, default), [1897] = (72, default), [3832] = (92, new(89, 15)), [2678] = (82, new(735, 6)),
        [5051] = (76, default), [3840] = (100, default), [2686] = (86, default), [3838] = (92, new(1834, 15)),
        [3879] = (92, default), [1872] = (80, default), [3881] = (100, default), [3880] = (96, new(150, 15)), [1871] = (72, new(144, 30)),
        [3882] = (92, default), [1896] = (74, default), [3884] = (100, default), [2711] = (90, default), [2710] = (86, default), [1895] = (72, new(189, 30)), [3883] = (92, default),
        [3898] = (100, default), [2938] = (78, default), [3003] = (76, default), [2613] = (80, default), [2616] = (82, new(2615, 30)), [2615] = (72, new(2614, 30)),
        [2687] = (72, default), [3843] = (100, default), [3842] = (96, default),
        [1863] = (76, default), [3845] = (92, default), [3846] = (100, default), [2719] = (86, new(118, 24)),
        [1954] = (80, default), [2723] = (82, default), [3850] = (96, default), [2690] = (90, default), [2689] = (88, default), [3851] = (100, default), [3906] = (92, new(3254, 15)),
        [2599] = (72, default), [2592] = (88, default), [3905] = (88, default), [2593] = (80, default), [3857] = (92, default), [3859] = (100, default), [3860] = (100, default),
        [2590] = (80, default), [2591] = (80, default), [2587] = (96, new(2587, 30, 2)), [3858] = (96, default), [2594] = (82, default),
        [3657] = (75, default), [3658] = (75, default), [3665] = (92, default), [3666] = (92, default), [3670] = (90, default), [3671] = (90, default),
        [2722] = (90, default), [2964] = (90, default), [2692] = (86, default), [3862] = (96, default), [3863] = (100, default), [1932] = (78, default), [1933] = (78, default),
        [3865] = (96, default), [3866] = (100, default),
        [1847] = (76, default), [3017] = (72, default), [3018] = (72, default), [2699] = (86, default), [2698] = (82, default), [2700] = (90, default),
        [3867] = (92, default), [3868] = (96, default), [3869] = (100, default),
        [3873] = (96, default), [2724] = (86, default), [4403] = (86, default), [2853] = (86, default), [2725] = (86, default), [3874] = (100, default), [1868] = (80, default),
        [3876] = (92, default), [3878] = (100, default), [3877] = (96, default), [2707] = (86, default),
        [3688] = (82, default), [3681] = (100, default), [3691] = (90, default), [3679] = (92, default),
    };

    private static readonly Dictionary<(JobId, int), JobSheet> Synced = [];

    public static JobSheet? Of(JobId job, int level)
    {
        if (Of(job) is not { } sheet || level >= Full) return Of(job);
        if (!Synced.TryGetValue((job, level), out var synced)) Synced[(job, level)] = synced = At(sheet, level);
        return synced;
    }

    // 0 for one with nothing in its place.
    public static uint At(uint action, int level)
    {
        while (action != 0 && Natives.Data.Action(action)?.ClassJobLevel > level) action = Before.GetValueOrDefault(action);
        return action;
    }

    private static ShownStatus At(ShownStatus status, int level)
    {
        while (status.Id != 0 && StatusBefore.TryGetValue(status.Id, out var known) && known.From > level && known.Before != status) status = known.Before;
        return status;
    }

    private static ShownRecast At(ShownRecast recast, int level)
    {
        var action = At(recast.Action, level);
        return new(action, SlowerBefore.TryGetValue(action, out var slower) && level < slower.Until ? slower.Seconds : recast.Seconds,
            Charges.TryGetValue(action, out var steps) ? steps.Last(s => s.From <= level).Charges : recast.Charges) { Slots = recast.Slots };
    }

    private static JobSheet At(JobSheet sheet, int level)
    {
        ShownRecast[] Recasts(ShownRecast[] recasts) => recasts.Select(r => At(r, level)).Where(r => r.Action != 0).ToArray();
        ShownStatus[] Statuses(ShownStatus[] statuses) => statuses.Select(s => At(s, level)).Where(s => s.Id != 0).ToArray();
        uint[] Steps(uint[] steps) => steps.Select(s => At(s, level)).Where(s => s != 0).Distinct().ToArray();
        return sheet with
        {
            Attacks = Recasts(sheet.Attacks), Others = Recasts(sheet.Others), Buffs = Statuses(sheet.Buffs), OnBoss = Statuses(sheet.OnBoss),
            Combos = sheet.Combos.Select(c => (Last: At(c.Last, level), Next: Steps(c.Next))).Where(c => c.Last != 0 && c.Next.Length > 0).DistinctBy(c => c.Last).ToArray(),
        };
    }
}
