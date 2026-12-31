using System.Collections.Generic;

namespace AnoMech.Tests;

// The ActionTimelines that fade a human body out for a second or more, or leave it gone: the fades (C094) on
// the body's own track of each chara/action/*.tmb. Those only a monster's skeleton has are left out.
internal static class HidingAnimations
{
    public static bool Contains(int timeline) => Ids.Contains(timeline);

    private static readonly HashSet<int> Ids =
    [
        38, 163, 164, 305, 407, 1033, 1648, 1750, 2384, 2385, 3023, 3200, 3545, 3593, 4051, 4057, 4132, 4134, 4154,
        4498, 4501, 4502, 4561, 4562, 4573, 4574, 4575, 4576, 4577, 4578, 4579, 4580, 4581, 4582, 4583, 4584, 4943,
        4982, 4984, 5306, 5508, 5917, 5920, 5991, 6160, 6164, 6380, 6432, 6435, 6436, 6628, 6759, 6761, 6762, 6763,
        6764, 6801, 6856, 7513, 7740, 7741, 7993, 8255, 8305, 8319, 8320, 8332, 8377, 8437, 8453, 8470, 8519, 8756,
        8757, 8783, 8824, 8864, 8882, 8886, 8921, 8922, 8923, 8924, 8925, 8926, 8927, 8949, 9048, 9438, 9852, 9853,
        9854, 9855, 9856, 9859, 9860, 9861, 9862, 10521, 10546, 10584, 10591, 11007, 11202, 11248, 11249, 11515, 11516,
        11635, 11640, 11651, 11653, 11679, 11823, 11843, 11893, 11903, 11914, 11970, 12059, 12074, 12144, 12152, 12189,
        12256, 12262, 12264, 12324, 12325, 12339, 12543, 12602,
    ];
}
