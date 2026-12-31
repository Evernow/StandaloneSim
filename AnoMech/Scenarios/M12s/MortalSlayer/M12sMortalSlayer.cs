using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.M12s.M12sConstants;
using Actions = AnoMech.Scenarios.M12s.M12sMortalSlayerActions;

namespace AnoMech.Scenarios.M12s;

// The orbs behind him: each goes at whoever is nearest to him on its own half.
internal sealed class M12sMortalSlayer
{
    // The second time everything comes that much later.
    public const float SecondAfter = 275.11f;

    // When each pair shows, and when it goes off.
    public static readonly float[] Shows = [19.58f, 22.11f, 24.64f, 27.14f];
    public static readonly float[] Hits = [30.41f, 33.44f, 36.43f, 39.43f];

    public const float StanceEnds = 44.26f;
    public const byte OrbsAreOut = 0x1F;

    private const float LeavesAfter = 2.3f, Reaches = 6f;

    // By the side's first to fourth orb.
    private static readonly ushort[] WestPlaces = [0x12, 0x13, 0x14, 0x15], EastPlaces = [0x16, 0x17, 0x18, 0x76];

    private static readonly Vector3 HisMiddle = new(0f, 0f, -15f);

    private readonly record struct Orb(bool IsPurple, bool IsWest, SimEnemy? Shown);

    private readonly M12sScript script;
    private readonly List<Orb>[] pairs = [[], [], [], []];
    private readonly M12sOrbTurns turns;
    private int west, east;

    private M12sMortalSlayer(M12sScript script, bool second)
    {
        this.script = script;
        turns = new M12sOrbTurns(new M12sOrbPlan(script.Rolls.Orbs(second), script.State.Plans.MortalSlayer, script.State.Plans.Region));
    }

    public static void Schedule(M12sScript script, bool second) => new M12sMortalSlayer(script, second).Schedule(second);

    private void Schedule(bool second)
    {
        var later = second ? SecondAfter : 0f;
        script.BossCastsAt(15.27f + later, Actions.Raises);
        script.At(17.42f + later, () => script.Boss?.SetModelState(OrbsAreOut));
        script.BossCastsAt(18.34f + later, Actions.MortalSlayer);
        for (var i = 0; i < pairs.Length; i++)
        {
            var pair = i;
            script.At(Shows[pair] + later, () => Show(pair, script.Rolls.Orbs(second).Pairs[pair]));
        }
        for (var i = 0; i < pairs.Length; i++)
        {
            var pair = i;
            script.At(Hits[pair] + later, () => GoOff(pair));
        }
        script.BossCastsAt(42.43f + later, Actions.Ends);
        script.At(StanceEnds + later, () => script.Boss?.SetModelState(0));
    }

    private void Show(int pair, string orbs)
    {
        var isWest = true;
        foreach (var orb in orbs)
        {
            if (orb == '|') isWest = false;
            else pairs[pair].Add(new Orb(orb == 'T', isWest, Spawn(orb == 'T', isWest ? WestPlaces[west++] : EastPlaces[east++])));
        }
    }

    // On the middle: the client hangs it behind him, and lets it drift.
    private SimEnemy? Spawn(bool isPurple, ushort place) => script.World.SpawnEnemy(new EnemySpawnConfig(
        BNpcBaseId: isPurple ? BNpcBaseId.PurpleOrb : BNpcBaseId.GreenOrb,
        NameId: BNpcNameId.Lindwurm,
        Level: Level,
        EnemyList: EnemyListMode.Never,
        Engaged: false,
        LayoutId: isPurple ? LayoutId.PurpleOrb : LayoutId.GreenOrb,
        Statuses: script.Boss is { } boss ? [new SpawnStatus(StatusId.HangsBehindLindwurm, place, boss.EntityId)] : null));

    private void GoOff(int pair)
    {
        var alive = script.Alive.OrderBy(m => M12sScript.Apart(m.Position, HisMiddle)).ToList();
        if (alive.Count == 0) return;
        // The ones with nobody on their side last: what those do to someone depends on whether they had an orb, this moment's too.
        foreach (var (half, there) in pairs[pair].GroupBy(orb => orb.IsWest).Select(half => (half, There: alive.Where(m => m.Position.X < 0f == half.Key).ToList())).OrderBy(half => half.There.Count == 0))
        {
            var hits = new List<(EnemyAction Orb, List<SimCharacter> Hit)>();
            if (there.Count == 0)
            {
                turns.WentOff(pair, half.Key, AwayFromHim(alive, half.Key), []);
                foreach (var m in alive.Where(m => turns.MistakeOn(half.Key, RoleOf(m)) is not null || pair == pairs.Length - 1 && !turns.HasHad(RoleOf(m)))) m.AddStatus(StatusId.OwesAnOrb, 0.1f);
            }
            foreach (var (orb, nth) in half.Select((orb, nth) => (orb, nth)))
            {
                if (there.Count > 0)
                {
                    var (shot, at) = (orb.IsPurple ? Actions.Purple : Actions.Green, there[Math.Min(nth, there.Count - 1)]);
                    hits.Add((shot, alive.Where(m => M12sScript.Apart(m, at) <= Reaches).ToList()));
                    orb.Shown?.Cast(shot, at);
                }
                else orb.Shown?.Cast(orb.IsPurple ? Actions.PurpleAtNobody : Actions.GreenAtNobody, alive[0]);
                script.World.Events.Add(LeavesAfter, () => orb.Shown?.Despawn());
            }
            if (there.Count > 0) WhoseMistake(pair, half.Key, alive, hits);
        }
    }

    // Whoever made it dies with those an orb kills in their place. A tank with too little up dies of that alone.
    private void WhoseMistake(int pair, bool isWest, List<SimCharacter> alive, List<(EnemyAction Orb, List<SimCharacter> Hit)> hits)
    {
        bool Kills(EnemyAction orb, SimCharacter who) => turns.HasHad(RoleOf(who)) || hits.Count(other => other.Hit.Contains(who)) > 1 || orb == Actions.Purple && !RoleOf(who).IsTank();
        var dead = hits.SelectMany(orb => orb.Hit.Where(who => Kills(orb.Orb, who)), (orb, who) => (orb.Orb, Who: who)).ToList();
        turns.WentOff(pair, isWest, AwayFromHim(alive, isWest), hits.SelectMany(orb => orb.Hit).Select(RoleOf).ToHashSet());
        if (dead.Count == 0) return;
        var killer = dead[0].Orb;
        foreach (var m in alive.Except(dead.Select(each => each.Who)))
            if (turns.MistakeOn(isWest, RoleOf(m)) is { } mistake) script.World.Events.Add(killer.Timing.ImpactDelay, () => m.Die(killer.ActionId, mistake));
    }

    // Nothing for those on the other half.
    private static Dictionary<PartyRole, float?> AwayFromHim(List<SimCharacter> alive, bool isWest)
        => alive.ToDictionary(RoleOf, m => m.Position.X < 0f == isWest ? M12sScript.Apart(m.Position, HisMiddle) : (float?)null);

    private static PartyRole RoleOf(SimCharacter member) => ((ISimPartyMember)member).Role;
}
