using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.PlayerPlugins;

namespace AnoMech.Tests
{
    // The links reach into Splatoon and BossMod by name; the stand-ins below have the members, and
    // the ways of moving on, that both BossMods' and Splatoon's sources have.
    public class PluginLinkTests
    {
        private const uint FirstBoss = 0x3D5C;
        private static readonly FightOpening Opening = new(FirstBoss, SplatoonPhase: 2);

        [Test]
        public void SplatoonsClockCountsFromTheRealPull()
        {
            var splatoon = global::Splatoon.Splatoon.P = new global::Splatoon.Splatoon { CombatStarted = 5_000 };
            var link = SplatoonLink.Of(GetType().Assembly)!;
            var moment = new FightMoment(Opening, 5, 77.9f, 757f);
            Assert.That(link.Join(moment, 0.5f, default, out _), Is.False, "still counting the run before");
            splatoon.CombatStarted = 0;
            Assert.That(link.Join(moment, 0.5f, default, out _), Is.False, "out of combat");
            splatoon.CombatStarted = 900_000;
            Assert.That(link.Join(moment, 0.5f, default, out _), Is.True);
            Assert.Multiple(() =>
            {
                Assert.That(splatoon.CombatStarted, Is.EqualTo(900_000 - 757_000));
                Assert.That(splatoon.Phase, Is.EqualTo(2));
            });
        }

        // The app never counts as logged in, and Splatoon leaves the scripts of a fight off without that.
        [Test]
        public void SplatoonsScriptsForTheFightAreOnFromTheStartOfTheRun()
        {
            global::Splatoon.Splatoon.P = new global::Splatoon.Splatoon();
            Splatoon.SplatoonScripting.SplatoonScript Script(HashSet<uint>? zones, bool off = false) => new Splatoon.SplatoonScripting.SplatoonScript<int>(zones) { DisabledByUser = off };
            var here = Script([1238, 1363]);
            var elsewhere = Script([1238]);
            var anywhere = Script([]);
            var off = Script([1363], off: true);
            Splatoon.SplatoonScripting.ScriptingProcessor.Scripts = [here, elsewhere, anywhere, off];
            var link = SplatoonLink.Of(GetType().Assembly)!;
            link.RunStarted(1363);
            Assert.That(new[] { here, elsewhere, anywhere, off }.Select(s => s.IsEnabled), Is.EqualTo(new[] { true, false, true, false }));
        }

        private static readonly Dictionary<uint, PartyRole> Eight = Enum.GetValues<PartyRole>().ToDictionary(role => 0x10FFFE00u + (uint)role);

        // A script that asks for "my partner, T2" finds that player only through this list.
        [Test]
        public void SplatoonsScriptsFindEveryRoleAndThePlayersOwnListComesBack()
        {
            var splatoon = global::Splatoon.Splatoon.P = new global::Splatoon.Splatoon();
            var window = splatoon.PriorityPopupWindow;
            var own = new Splatoon.SplatoonScripting.Priority.JobbedPlayer { Name = "Somebody Else" };
            window.Assignments.Add(own);
            window.IsOpen = true;
            var link = SplatoonLink.Of(GetType().Assembly)!;

            // The player first, then the rest: the order the party list has them in.
            var order = Eight.Keys.OrderBy(id => Eight[id] == PartyRole.ShieldHealer ? 0 : 1).ToList();
            ECommons.PartyFunctions.UniversalParty.MembersPlayback = order.Take(7).Select(Member).ToList();
            Assert.That(link.Seat(Eight), Is.False, "one of them isn't in its party yet");
            Assert.That(window.Assignments, Is.EqualTo(new[] { own }));

            ECommons.PartyFunctions.UniversalParty.MembersPlayback = order.Select(Member).ToList();
            Assert.That(link.Seat(Eight), Is.True);
            Assert.Multiple(() =>
            {
                foreach (var (id, role) in Eight)
                    Assert.That(window.Assignments[(int)role].IsInParty(false, out var found) && found!.IGameObject.EntityId == id, Is.True, $"{role}");
                Assert.That(window.IsOpen, Is.False, "it has nothing left to ask the player");
            });
            link.RunEnded();
            Assert.That(window.Assignments, Is.EqualTo(new[] { own }));
        }

        // Its bots stand where the run seats them, so a script that goes by another list sends the
        // player into one of them.
        [Test]
        public void EachRunGoesByItsOwnRolesWhateverTheListHeld()
        {
            var window = (global::Splatoon.Splatoon.P = new global::Splatoon.Splatoon()).PriorityPopupWindow;
            var members = ECommons.PartyFunctions.UniversalParty.MembersPlayback = Eight.Keys.OrderBy(id => Eight[id]).Select(Member).ToList();
            uint? Holder(PartyRole role) => window.Assignments[(int)role].IsInParty(false, out var found) ? found!.IGameObject.EntityId : null;
            var tanksSwapped = members.Take(2).Reverse().Concat(members.Skip(2)).ToList();
            foreach (var member in tanksSwapped) window.Assignments.Add(new() { Name = member.Name, Jobs = [member.ClassJob] });
            var theirs = window.Assignments.ToList();
            window.IsOpen = true;

            var first = SplatoonLink.Of(GetType().Assembly)!;
            Assert.That(first.Seat(Eight), Is.True);
            Assert.That(Eight.Values.Select(Holder), Is.EqualTo(Eight.Keys.Cast<uint?>()));
            Assert.That(window.IsOpen, Is.False);
            first.RunEnded();
            Assert.That(window.Assignments, Is.EqualTo(theirs), "theirs again after the run");

            var second = SplatoonLink.Of(GetType().Assembly)!;
            second.Seat(Eight);
            window.Assignments.Move(7, 0);
            var changed = window.Assignments.ToList();
            second.RunEnded();
            Assert.That(window.Assignments, Is.EqualTo(changed), "changed during a run");
        }

        // A wrong role sends the player to a wrong spot, so the window it can be put right in stays.
        [Test]
        public void SplatoonGoesOnAskingWhileARoleIsNotWithItsPlayer()
        {
            var window = (global::Splatoon.Splatoon.P = new global::Splatoon.Splatoon()).PriorityPopupWindow;
            window.IsOpen = true;
            var members = Eight.Keys.Select(Member).ToList();
            var tanks = members.Take(2).ToList();
            ECommons.PartyFunctions.UniversalParty.MembersPlayback = [.. tanks.Select(t => new ECommons.PartyFunctions.UniversalPartyMember { Name = "Same Name", IGameObject = t.IGameObject }), .. members.Skip(2)];
            var link = SplatoonLink.Of(GetType().Assembly)!;
            Assert.That(link.Seat(Eight), Is.False, "it takes both tanks for the same player");
            Assert.That(window.IsOpen, Is.True);

            ECommons.PartyFunctions.UniversalParty.MembersPlayback = members;
            Assert.That(link.Seat(Eight), Is.True, "it can tell them apart now");
            Assert.That(window.IsOpen, Is.False);
            link.RunEnded();
            Assert.That(window.Assignments, Is.Empty);
        }

        // As a script that learns the debuffs when a healer shields everyone.
        [Test]
        public void SplatoonsScriptsHearOfAShieldOnEveryoneInTheParty()
        {
            global::Splatoon.Splatoon.P = new global::Splatoon.Splatoon();
            var script = new Splatoon.SplatoonScripting.SplatoonScript<int>([1238]);
            Splatoon.SplatoonScripting.ScriptingProcessor.Scripts = [script];
            var link = SplatoonLink.Of(GetType().Assembly)!;
            link.RunStarted(1238);
            link.Shielded([.. Eight.Keys]);
            Assert.That(script.Gained.Select(g => g.Source), Is.EquivalentTo(Eight.Keys));
            Assert.That(script.Gained.Select(g => (int)g.StatusId), Is.All.EqualTo(297), "Galvanize");
        }

        private static ECommons.PartyFunctions.UniversalPartyMember Member(uint id)
            => new() { Name = $"Member {id:X}", ClassJob = (ECommons.ExcelServices.Job)(id & 7), IGameObject = new ECommons.PartyFunctions.Character(id) };

        [Test]
        public void BossModsCodeForAFightIsItsNamespaceAndTheWindow()
        {
            Install();
            var code = BossModLink.Of(GetType().Assembly)!.CodeFor([FirstBoss, 1]).ToList();
            Assert.That(code.Select(c => c.Name), Is.EqualTo(new[] { typeof(BossMod.TwoPhaseModule).Namespace, "window" }));
            Assert.That(code[0].Types(typeof(BossMod.TwoPhaseModule)) && code[1].Types(typeof(BossMod.BossModuleManager)));
        }

        // Its scripts' C# compiler would take most of a minute.
        [Test]
        public void SplatoonsCodeIsItsOwn()
        {
            Splatoon.Splatoon.P = new Splatoon.Splatoon();
            var code = SplatoonLink.Of(GetType().Assembly)!.CodeFor([FirstBoss]).Single();
            Assert.That((code.Types(typeof(Splatoon.Gui.Priority.PriorityPopupWindow)), code.Types(typeof(BossMod.TwoPhaseModule)), code.Follows(typeof(Enumerable))), Is.EqualTo((true, false, false)));
        }

        [Test]
        public void BossModStartsAtTheCueNearestTheMomentWithItsFirstBossGone()
        {
            var manager = Install();
            var link = BossModLink.Of(GetType().Assembly)!;
            Assert.That(link.Join(new FightMoment(Opening, 1, 50f, 0f, new CastCue(7, 3f)), 0.5f, new Vector3(100f, 0f, 100f), out _), Is.True);
            var module = manager.LoadedModules.Single();
            Assert.Multiple(() =>
            {
                Assert.That(module.StateMachine.ActivePhaseIndex, Is.EqualTo(1));
                // Foo starts 20 and 55 s into the phase, so the run starts 52 s in, 27 s into the third state.
                Assert.That(module.StateMachine.ActiveState!.Name, Is.EqualTo("until the second Foo"));
                Assert.That(module.StateMachine.TimeSinceTransition, Is.EqualTo(27.5f).Within(0.01f));
                Assert.That(module.PhasesSeen, Is.EqualTo(new[] { 0, 1 }), "each phase the fight went through");
                Assert.That(module.PrimaryActor is { IsDead: true, IsDestroyed: true, IsTargetable: false }, "the first boss is gone");
            });
            link.RunEnded();
            Assert.That(manager.LoadedModules, Is.Empty, "the next run starts afresh");
        }

        [Test]
        public void BossModWaitsForTheBossARunSpawnsItself()
        {
            var manager = Install();
            var link = BossModLink.Of(GetType().Assembly)!;
            var moment = new FightMoment(Opening, 0, 4f, 4f);
            Assert.That(link.Join(moment, 0.5f, default, out _), Is.False, "not in yet");
            manager.Spawn(FirstBoss);
            Assert.That(link.Join(moment, 0.6f, default, out _), Is.True);
            Assert.Multiple(() =>
            {
                Assert.That(manager.LoadedModules.Single().StateMachine.TimeSinceTransition, Is.EqualTo(4.6f).Within(0.01f));
                Assert.That(manager.LoadedModules.Single().PrimaryActor.IsDestroyed, Is.False);
            });
        }

        // Its module changes the arena as the change comes, so only one already loaded sees it.
        [Test]
        public void BossModSeesWhatHadAlreadyChangedTheArena()
        {
            var manager = Install();
            var link = BossModLink.Of(GetType().Assembly)!;
            var opening = new FightOpening(FirstBoss, ArenaChanges: [new ArenaChange(2, 0x00080004), new ArenaChange(5, 0x00200010)]);
            link.Join(new FightMoment(opening, 1, 50f, 0f), 0.5f, default, out _);
            Assert.That(manager.LoadedModules.Single().ArenaSeen, Is.EqualTo(new[] { "phase 0: 2 80004", "phase 0: 5 200010" }));
        }

        [Test]
        public void BossModKnowsEachRunsRolesAndGetsThePlayersOwnBack()
        {
            var manager = Install();
            var roles = BossMod.Service.Config.Get<BossMod.PartyRolesConfig>().Assignments;
            const ulong Me = 0x0040_0000_0000_0001, Friend = 0x0040_0000_0000_0002, Bot = 0xFF00_0000_10FF_FE00;
            roles[Me] = BossMod.PartyRolesConfig.Assignment.OT;
            roles[Friend] = BossMod.PartyRolesConfig.Assignment.H1;
            manager.WorldState.Party.Members[0] = new BossMod.PartyState.Member(Me, 0x10000001);
            var party = new Dictionary<uint, PartyRole> { [0x10000001] = PartyRole.ShieldHealer, [0x10FFFE00] = PartyRole.CasterDps };

            var link = BossModLink.Of(GetType().Assembly)!;
            Assert.That(link.Seat(party), Is.False, "one of them isn't in its party yet");
            manager.WorldState.Party.Members[1] = new BossMod.PartyState.Member(Bot, 0x10FFFE00);
            Assert.That(link.Seat(party), Is.True);
            Assert.That(roles, Is.EquivalentTo(new Dictionary<ulong, BossMod.PartyRolesConfig.Assignment>
            {
                [Me] = BossMod.PartyRolesConfig.Assignment.H2,
                [Friend] = BossMod.PartyRolesConfig.Assignment.H1,
                [Bot] = BossMod.PartyRolesConfig.Assignment.R2,
            }));
            link.RunEnded();
            Assert.That(roles, Is.EquivalentTo(new Dictionary<ulong, BossMod.PartyRolesConfig.Assignment>
            {
                [Me] = BossMod.PartyRolesConfig.Assignment.OT,
                [Friend] = BossMod.PartyRolesConfig.Assignment.H1,
            }));
        }

        [Test]
        public void AFightWithNoModuleIsLeftAlone()
        {
            var manager = Install();
            var link = BossModLink.Of(GetType().Assembly)!;
            var moment = new FightMoment(new FightOpening(1), 2, 4f, 4f);
            Assert.That(link.Join(moment, 0.5f, default, out _), Is.True);
            Assert.That(manager.LoadedModules, Is.Empty);
        }

        private static BossMod.BossModuleManager Install()
        {
            var manager = new BossMod.BossModuleManager(FirstBoss);
            BossMod.Service.Config.Get<BossMod.PartyRolesConfig>().Assignments.Clear();
            BossMod.Service.WindowSystem = new BossMod.WindowSystem { Windows = { new BossMod.OtherWindow(), new BossMod.ModuleWindow(manager) } };
            return manager;
        }
    }
}

namespace Splatoon
{
    internal sealed class Splatoon
    {
        public static Splatoon P = null!;
        internal long CombatStarted { get; set; }
        internal int Phase { get; set; } = 1;
        internal Gui.Priority.PriorityPopupWindow PriorityPopupWindow = new();
    }
}

namespace Splatoon.SplatoonScripting
{
    internal static class ScriptingProcessor
    {
        internal static IReadOnlyList<SplatoonScript> Scripts { get; set; } = [];

        internal static void OnGainBuffEffect(uint sourceId, FFXIVClientStructs.FFXIV.Client.Game.Status status)
        {
            foreach (var script in Scripts)
                if (script.IsEnabled) script.Gained.Add((sourceId, status.StatusId));
        }
    }

    // Splatoon's own scripts come from a generic class on top of this one, as most of the wiki's do.
    internal abstract class SplatoonScript
    {
        public abstract HashSet<uint>? ValidTerritories { get; }
        public bool IsEnabled { get; private set; }
        public bool DisabledByUser { get; init; }
        public List<(uint Source, ushort StatusId)> Gained { get; } = [];

        internal bool Enable()
        {
            if (IsEnabled || DisabledByUser) return false;
            return IsEnabled = true;
        }
    }

    internal sealed class SplatoonScript<T>(HashSet<uint>? zones) : SplatoonScript
    {
        public override HashSet<uint>? ValidTerritories => zones;
    }
}

namespace Splatoon.SplatoonScripting.Priority
{
    internal sealed class JobbedPlayer
    {
        public string Name = "";
        public HashSet<ECommons.ExcelServices.Job> Jobs = [];

        public bool IsInParty(bool byRole, out ECommons.PartyFunctions.UniversalPartyMember? member)
        {
            member = ECommons.PartyFunctions.UniversalParty.MembersPlayback.FirstOrDefault(m => m.Name == Name && Jobs.Contains(m.ClassJob));
            return member is not null;
        }
    }
}

namespace Splatoon.Gui.Priority
{
    internal class Window
    {
        public bool IsOpen { get; set; }
    }

    internal sealed class PriorityPopupWindow : Window
    {
        public readonly System.Collections.ObjectModel.ObservableCollection<SplatoonScripting.Priority.JobbedPlayer> Assignments = [];
    }
}

namespace ECommons.ExcelServices
{
    internal enum Job : uint;
}

namespace ECommons.PartyFunctions
{
    internal sealed record Character(uint EntityId);

    internal sealed class UniversalPartyMember
    {
        public string Name { get; init; } = "";
        public ExcelServices.Job ClassJob { get; init; }
        public Character IGameObject { get; init; } = null!;
    }

    internal static class UniversalParty
    {
        public static List<UniversalPartyMember> MembersPlayback { get; set; } = [];
    }
}

namespace BossMod
{
    internal static class Service
    {
        public static WindowSystem? WindowSystem;
        public static readonly ConfigRoot Config = new();
    }

    internal sealed class ConfigRoot
    {
        private readonly Dictionary<Type, object> _nodes = new() { [typeof(PartyRolesConfig)] = new PartyRolesConfig() };
        public T Get<T>() => (T)_nodes[typeof(T)];
        public T Get<T>(Type derived) => (T)_nodes[derived];
    }

    internal sealed class PartyRolesConfig
    {
        public enum Assignment { MT, OT, H1, H2, M1, M2, R1, R2, Unassigned }

        public Dictionary<ulong, Assignment> Assignments = [];
    }

    internal sealed class PartyState
    {
        internal readonly record struct Member(ulong ContentId, ulong InstanceId);

        public readonly Member[] Members = new Member[64];
    }

    internal sealed class WindowSystem
    {
        public List<object> Windows { get; } = [];
    }

    internal sealed class OtherWindow;

    internal sealed class ModuleWindow(BossModuleManager manager)
    {
        private readonly BossModuleManager _mgr = manager;
        public override string ToString() => $"{_mgr}";
    }

    internal enum ActorType : ushort
    {
        None = 0,
        Enemy = 0x205,
    }

    internal sealed class Actor(ulong instanceID, uint oid, int spawnIndex, string name, ActorType type, Vector4 posRot, bool targetable = true)
    {
        public readonly ulong InstanceID = instanceID;
        public readonly uint OID = oid;
        public readonly int SpawnIndex = spawnIndex;
        public readonly string Name = name;
        public readonly ActorType Type = type;
        public readonly Vector4 PosRot = posRot;
        public bool IsTargetable = targetable;
        public bool IsDead;
        public bool IsDestroyed;
    }

    internal sealed class WorldState
    {
        internal abstract record Operation;

        internal sealed record OpMapEffect(byte Index, uint State) : Operation;

        public DateTime CurrentTime = new(2026, 1, 1);
        public readonly PartyState Party = new();
        public Action<OpMapEffect>? MapEffect;

        public void Execute(Operation op)
        {
            if (op is OpMapEffect effect) MapEffect?.Invoke(effect);
        }
    }

    internal enum ActionId : uint
    {
        Bar = 6,
        Foo = 7,
    }

    internal sealed class State(uint id, string name, float duration, string comment)
    {
        public uint ID = id;
        public string Name = name;
        public float Duration = duration;
        public string Comment = comment;
        public State[]? NextStates;
    }

    internal sealed class StateMachine(List<StateMachine.Phase> phases)
    {
        internal sealed class Phase(State first)
        {
            public State InitialState = first;
        }

        private DateTime _curTime;
        private DateTime _lastTransition;

        public List<Phase> Phases = phases;
        public int ActivePhaseIndex { get; private set; } = -1;
        public State? ActiveState { get; private set; }
        public float TimeSinceTransition => (float)(_curTime - _lastTransition).TotalSeconds;

        public void Start(DateTime now)
        {
            _curTime = _lastTransition = now;
            TransitionToPhase(0);
        }

        private void TransitionToPhase(int index)
        {
            ActivePhaseIndex = index;
            TransitionToState(Phases[index].InitialState);
        }

        private void TransitionToState(State next)
        {
            ActiveState = next;
            _lastTransition = _curTime;
        }
    }

    internal static class BossModuleRegistry
    {
        internal sealed class Info
        {
            public Type ModuleType = typeof(TwoPhaseModule);
        }

        public static Info? FindByOID(uint oid) => oid == 0x3D5C ? new Info() : null;
    }

    internal sealed class ModuleInfo
    {
        public Type? ActionIDType = typeof(ActionId);
    }

    internal abstract class BossModule(Actor primary, StateMachine states)
    {
        public readonly Actor PrimaryActor = primary;
        public readonly StateMachine StateMachine = states;
        public readonly ModuleInfo Info = new();
        public List<int> PhasesSeen { get; } = [];
        public List<string> ArenaSeen { get; } = [];

        protected virtual void UpdateModule() => PhasesSeen.Add(StateMachine.ActivePhaseIndex);
    }

    internal sealed class TwoPhaseModule(Actor primary) : BossModule(primary, new StateMachine(
    [
        new(Chain(new State(1, "opener", 200f, "Cast start: Foo"))),
        new(Chain(new State(10, "until the first Foo", 20f, "Cast start: [Bar, Foo]"), new State(11, "Foo", 5f, "Cast end"),
            new State(12, "until the second Foo", 30f, "Cast start: Foo"), new State(13, "Foo again", 5f, "Cast end"))),
    ]))
    {
        private static State Chain(params State[] states)
        {
            for (var i = 0; i + 1 < states.Length; i++) states[i].NextStates = [states[i + 1]];
            return states[0];
        }
    }

    internal sealed class BossModuleManager(uint boss)
    {
        public readonly WorldState WorldState = new();
        public readonly List<BossModule> LoadedModules = [];

        public void Spawn(uint oid) => ActorAdded(new Actor(1, oid, 0, "", ActorType.Enemy, default));

        public void ForceUnload(string? reason) => LoadedModules.Clear();

        private void ActorAdded(Actor actor)
        {
            if (actor.OID != boss || actor.Type != ActorType.Enemy) return;
            var module = new TwoPhaseModule(actor);
            WorldState.MapEffect = e => module.ArenaSeen.Add($"phase {module.StateMachine.ActivePhaseIndex}: {e.Index} {e.State:X}");
            LoadedModules.Add(module);
        }
    }
}
