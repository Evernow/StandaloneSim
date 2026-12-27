using System.Collections.Generic;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Core.UserActions;

// How fast the player acts. The client reads no trait or status for it: it scales every weaponskill, spell
// and cast by one stat, which the server sends anew the moment a speed effect starts or ends.
internal sealed class HasteHandler : IUserActionHandler
{
    private const int Usual = 100;

    // Percent of the usual time from each level on: Greased Lightning and its enhancements, Huton's trait.
    private static readonly Dictionary<JobId, (int Level, int Percent)[]> Traits = new()
    {
        [JobId.Monk] = [(76, 80), (40, 85), (20, 90), (1, 95)],
        [JobId.Ninja] = [(45, 85)],
    };

    private static readonly Dictionary<ushort, (int Level, int Percent)[]> Statuses = new()
    {
        [157] = [(1, 80)],              // Presence of Mind
        [738] = [(1, 85)],              // Circle of Power
        [1299] = [(78, 87), (1, 90)],   // Fuka
        [3669] = [(1, 85)],             // Swiftscaled
        [9] = [(1, 120)],               // Slow
    };

    private const ushort ArmysMuse = 1932, RiddleOfWind = 2687;
    // Army's Muse by the Repertoire it was made from.
    private static readonly int[] Muse = [100, 99, 98, 96, 88];
    private const int PaeonPerRepertoire = 4;
    private const int RiddleOfWindAutos = 50;

    public void OnTick(float deltaSeconds)
    {
        if (Plugin.Game?.Player is not { } player) return;
        var percent = Percent(player);
        if (Natives.PlayerActionState.Haste != percent) Natives.PlayerActionState.SendHaste(percent);
    }

    public static int Percent(SimPlayer player)
    {
        int level = Natives.PlayerActionState.Level;
        var percent = Traits.TryGetValue(PlayerJob.Current, out var trait) ? At(trait, level) : Usual;
        foreach (var status in player.ActiveStatuses)
        {
            if (!status.Landed) continue;
            if (Statuses.TryGetValue(status.StatusId, out var speed)) percent = percent * At(speed, level) / Usual;
            else if (status.StatusId == ArmysMuse) percent = percent * Muse[System.Math.Min((int)status.StatusParam, Muse.Length - 1)] / Usual;
        }
        if (PlayerJob.Current == JobId.Bard) percent -= PaeonPerRepertoire * PaeonRepertoire();
        return percent;
    }

    // Auto-attacks keep the same pace, which Riddle of Wind halves again.
    public static float AutoAttackFactor(SimPlayer player)
        => Percent(player) / (float)Usual * (player.HasStatus(RiddleOfWind) ? RiddleOfWindAutos / (float)Usual : 1f);

    private static int At((int Level, int Percent)[] steps, int level)
    {
        foreach (var (from, percent) in steps)
            if (level >= from) return percent;
        return Usual;
    }

    private static unsafe int PaeonRepertoire()
    {
        var jgm = JobGaugeEdit.Peek();
        return jgm != null && ((int)jgm->Bard.SongFlags & 3) == (int)SongFlags.ArmysPaeon ? jgm->Bard.Repertoire : 0;
    }
}
