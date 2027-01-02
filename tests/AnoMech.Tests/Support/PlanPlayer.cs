using System.Numerics;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// Somebody at a client who presses exactly what the mit plan window has for their seat, when it says to. The strat walks
// them (DebugBotControl.WalksOnly).
internal sealed class PlanPlayer(Func<MitPress, bool>? presses = null, float late = 0f)
{
    private const float Again = 0.7f;

    private List<Task>? tasks;
    private sealed class Task(MitPress press)
    {
        public MitPress Press => press;
        public int Done { get; set; } = press.From;
        public float NextAt { get; set; } = press.At;
    }

    public List<(float At, uint Action)> Pressed { get; } = [];
    // What it was asked to press.
    public IReadOnlyList<MitPress> Asked => tasks?.Select(t => t.Press).ToList() ?? [];

    public static void PlayAs(TestClient client, JobId? job) => client.Do(() =>
    {
        if (job is { } played) client.Fake.BattleCharas.Player.ClassJob = (byte)played;
        client.Fake.PlayerActionState.HasJobGauge = true;
        var module = new UserActions(Natives.PlayerInput);
        Natives.UserActions = module;
        module.Enable();
    });

    public static IReadOnlyList<MitPress> Schedule(TestClient client, IScenario scenario)
    {
        var strat = client.Game.ActiveStrat ?? scenario.AiStrats.FirstOrDefault();
        return MitPlans.Chosen(scenario.Phase.Zone, MitPlans.RegionOf(strat)) is { } plan
            ? MitSchedule.Of(plan, plan.Of(scenario), scenario.KnownHits ?? [], MitSchedule.PartyOf(client.Game.World), CommonStarts.LevelOf(scenario)) : [];
    }

    public void Frame(TestClient client)
    {
        if (client.Game is not { ActiveScenario: { } scenario, Player: { Dead: false } player } || client.Game.World.Events.Elapsed <= 0f) return;
        var now = client.Game.World.Events.Elapsed;
        tasks ??= Schedule(client, scenario).Where(p => p.Seat == client.Seat && !p.StillUp && (presses?.Invoke(p) ?? p is { Required: true, Fits: true })).OrderBy(p => p.At).Select(p => new Task(p)).ToList();
        foreach (var task in tasks)
        {
            var (press, chain) = (task.Press, task.Press.Line.Button.Presses[task.Press.Job]);
            if (task.Done >= chain.Length || now < task.NextAt + late || client.Fake.BattleCharas.Player.IsCasting) continue;
            var action = MitButton.AtLevel(chain[task.Done], CommonStarts.LevelOf(scenario));
            var target = TargetOf(client, press.Line.Button, player, action);
            var ground = client.Game.World.Coordinates.ToGlobal(WhereTheyStand(client, Boss(client)?.Position ?? target.Position));
            if (!InReach(client, action)) continue;
            if (Natives.Data.Action(action) is { CastSeconds: > 0f } row)
            {
                // They wait for the moment they stand; what they walked out of they cast again.
                if (player.OnTheMove || !client.Fake.PlayerInput.ExecuteCast(action, (ulong)target.GameObjectId, row.TargetArea ? ground : null)) continue;
            }
            else client.Fake.PlayerInput.Execute(action, (ulong)target.GameObjectId, Natives.Data.Action(action) is { TargetArea: true } ? ground : null);
            Pressed.Add((now, action));
            task.Done++;
            task.NextAt = now + (Natives.Data.Action(action)?.CastSeconds ?? 0f) + Again + (task.Done == 1 ? press.Waits : 0f) - late;
            return;
        }
    }

    private const float TooFarFromThem = 8f;

    // Under the boss, or in the middle of everyone where they are somewhere else.
    private static Vector3 WhereTheyStand(TestClient client, Vector3 boss)
    {
        var alive = client.Game.World.Party.ActiveMembers().Where(m => m.IsAlive()).Select(m => m.Position).ToList();
        if (alive.Count == 0) return boss;
        var middle = alive.Aggregate(Vector3.Zero, (sum, p) => sum + p) / alive.Count;
        return Vector2.Distance(new(middle.X, middle.Z), new(boss.X, boss.Z)) > TooFarFromThem ? middle : boss;
    }

    // They wait until they are near enough, as the button shows them.
    private static bool InReach(TestClient client, uint action) => action is not (7535 or 7549 or 7560) || Boss(client) is null || Boss(client, action) is not null;

    // Of several, the largest they can reach.
    private static SimEnemy? Boss(TestClient client, uint action)
        => client.Game.Player is { } player ? Bosses(client).Where(b => Vector2.Distance(new(b.Position.X, b.Position.Z), new(player.Position.X, player.Position.Z)) - b.HitboxRadius
            <= (action == 7535 ? 5f : action == 7549 ? 10f : 25f)).MaxBy(b => b.Proxy?.MaxHealth ?? 0) : null;

    private static SimEnemy? Boss(TestClient client) => Bosses(client).MaxBy(e => e.Proxy?.MaxHealth ?? 0);

    private static IEnumerable<SimEnemy> Bosses(TestClient client)
        => client.Game.World.Children.OfType<SimEnemy>().Where(e => e.IsActive && e.SpawnConfig.EnemyList != EnemyListMode.Never);

    private static SimCharacter TargetOf(TestClient client, MitButton button, SimCharacter self, uint action)
    {
        var world = client.Game.World;
        var tanks = world.Party.ActiveMembers().Where(m => m is ISimPartyMember { Role: PartyRole.MainTank or PartyRole.OffTank } && m.IsAlive()).ToList();
        var boss = Boss(client, action) ?? Boss(client);
        return button.Reach switch
        {
            MitReach.Boss => boss ?? self,
            MitReach.Partner => tanks.FirstOrDefault(t => t != self) ?? self,
            MitReach.Tank => tanks.FirstOrDefault(t => world.Children.OfType<SimEnemy>().Any(e => (e.Target ?? e.ShownTarget) == t)) ?? tanks.FirstOrDefault() ?? self,
            _ => self,
        };
    }
}
