namespace AnoMech.Scenarios.Fru.P4CrystallizeTime;

internal static class FruP4CrystallizeTimeRoutes
{
    // Whose catch leaves the puddle a blue takes.
    public static CrystallizeTimeAssignment PuddleOf(CrystallizeTimeAssignment blue) => blue switch
    {
        CrystallizeTimeAssignment.Eruption => CrystallizeTimeAssignment.IceWest,
        CrystallizeTimeAssignment.Ice => CrystallizeTimeAssignment.AeroWest,
        CrystallizeTimeAssignment.Darkness => CrystallizeTimeAssignment.IceEast,
        _ => CrystallizeTimeAssignment.AeroEast,
    };
}
