using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Tests;

// A client builds a human model from the looks its spawn carries, and draws a bare default body in
// its place without them. In every strat of every scenario, no NPC is drawn that way.
public class DefaultBodyTests
{
    [Test]
    public void NoNpcIsDrawnInTheDefaultBody()
    {
        var drawn = new SortedSet<string>();
        ScenarioCensus.EveryStrat((_, _) => { }, run => _ =>
        {
            foreach (var npc in DefaultBody.Drawn((FakeBattleCharas)Natives.BattleCharas))
                drawn.Add($"{run}: {npc.Name} (ModelChara {npc.ModelCharaId})");
        });

        Assert.That(drawn, Is.Empty, () => string.Join(Environment.NewLine, drawn));
    }
}
