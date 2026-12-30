using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// Marks whoever he's on. The mark explodes on them, and on whoever is closest to them.
internal static class FruP1PowderMarkTrail
{
    public static void Schedule(FruP1Script script, float castAt, float explodesAt)
    {
        SimCharacter? marked = null;
        script.At(castAt, script.Aggro.OnlyTurn);
        script.At(castAt, () =>
        {
            marked = script.Aggro.Holder;
            if (marked is null) return;
            marked.AttachLockonVfx(LockonId.PowderMarkTrail);
            script.Boss?.Cast(Actions.PowderMarkTrail, marked);
        });
        script.At(castAt + 4.98f, () => script.Boss?.VoiceLine(VoiceLineId.PowderMarkTrail));
        script.At(explodesAt, () =>
        {
            if (marked is null || !marked.IsAlive()) return;
            var closest = script.World.Party.ActiveMembers().Where(m => m != marked && m.IsAlive()).MinBy(m => FruP1Script.Apart(m, marked));
            foreach (var victim in new[] { marked, closest })
                if (victim is not null) script.Boss?.CastFromHelper(Actions.BurnMark, victim, victim.Placement());
        });
    }
}
