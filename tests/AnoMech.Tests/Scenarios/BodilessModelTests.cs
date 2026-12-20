using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Tests;

// A ModelChara of Type 5 has no body of its own: retail spawns the actors on one as parts of
// another actor (FRU's Great Wyrm, the Usurper's). Sent as a combatant of its own, the client drew
// a bare human in its place. In every strat of every scenario, none reaches the client as one.
public class BodilessModelTests
{
    private const byte BodilessModelType = 5;
    private const byte CombatantSubKind = 5;

    [Test]
    public void NoBodilessModelIsDrawnAsAnActorOfItsOwn()
    {
        var drawn = new SortedSet<string>();
        ScenarioCensus.EveryStrat((_, _) => { }, run => _ =>
        {
            var fake = (FakeBattleCharas)Natives.BattleCharas;
            foreach (var id in fake.LiveEntityIds)
            {
                if (fake.Find(id) is not { SubKind: CombatantSubKind, IsDrawObjectVisible: true } actor
                    || Natives.Data.ModelChara(actor.ModelCharaId) is not { Type: BodilessModelType }) continue;
                drawn.Add($"{run}: {actor.Name} (ModelChara {actor.ModelCharaId}) is a combatant of its own");
            }
        });

        Assert.That(drawn, Is.Empty, () => string.Join(Environment.NewLine, drawn));
    }
}
