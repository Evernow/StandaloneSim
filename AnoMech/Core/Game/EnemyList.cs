using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.Game;

// Plays the server's side of the enemy list: a Hater packet about once a second with every
// listed enemy, so an enemy joins or leaves the list up to a second after it qualifies, as in
// retail. The game resolves each name when the packet lands, so the resend also fills in an
// enemy whose actor arrived after the previous one. Those that are EnemyListMode.InTurn come below
// the others, in the order they joined, and don't wait for the next second.
public sealed class EnemyList
{
    private const float SendInterval = 1f;

    // The player shows at full enmity on every enemy that doesn't show who has it.
    private const byte PlayerEnmity = 100;

    private readonly List<Hater> haters = new();

    // Each enemy gets the next letter when it's first listed, A again after Z, and keeps it. Those of
    // the enemies still there are passed over.
    private readonly Dictionary<SimEnemy, int> letters = [];
    private int nextLetter;

    private List<SimEnemy> sentInTurn = [];
    private int turns;

    private float untilNextSend;
    private bool sentAny;

    internal int NextTurn() => ++turns;

    public void Tick(IEnumerable<SimEnemy> enemies, SimPlayer? player, float deltaSeconds)
    {
        untilNextSend -= deltaSeconds;
        var inTurn = enemies.Where(e => IsInTurn(e) && IsListed(e)).OrderBy(e => e.EnemyListTurn).ToList();
        var isDue = untilNextSend <= 0f || !inTurn.SequenceEqual(sentInTurn);
        foreach (var enemy in enemies)
            if (!letters.ContainsKey(enemy) && (IsInTurn(enemy) ? enemy.IsActive : isDue && IsListed(enemy))) letters[enemy] = NextLetter();
        if (!isDue) return;
        untilNextSend = SendInterval;
        sentInTurn = inTurn;

        haters.Clear();
        foreach (var enemy in enemies.Where(e => !IsInTurn(e) && IsListed(e)).Concat(inTurn))
        {
            var on = enemy.ShowsWhoHasIt ? enemy.Target : null;
            haters.Add(new Hater(enemy.EntityId, player is null || on is null ? PlayerEnmity : PartyEnmity.Share(on == player, player.Role), on?.EntityId ?? 0, letters[enemy]));
        }

        // Nobody else sends one in the inn, so an empty list only needs sending once.
        if (haters.Count == 0 && !sentAny) return;
        Natives.HaterList.Receive(haters);
        sentAny = haters.Count > 0;
    }

    private static bool IsInTurn(SimEnemy enemy) => enemy.EnemyListMode == EnemyListMode.InTurn;
    private static bool IsListed(SimEnemy enemy) => enemy.IsActive && enemy.InEnemyList && enemy.EntityId != 0;

    private int NextLetter()
    {
        var taken = letters.Where(l => l.Key.IsActive).Select(l => l.Value).ToHashSet();
        if (taken.Count < Hater.Letters)
            while (taken.Contains(nextLetter % Hater.Letters)) nextLetter++;
        return nextLetter++ % Hater.Letters;
    }

    public void Clear()
    {
        if (sentAny) Natives.HaterList.Receive([]);
        haters.Clear();
        letters.Clear();
        nextLetter = 0;
        sentInTurn = [];
        untilNextSend = 0f;
        sentAny = false;
    }
}
