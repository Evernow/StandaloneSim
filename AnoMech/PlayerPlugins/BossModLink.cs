using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Text.RegularExpressions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;

namespace AnoMech.PlayerPlugins;

// BossMod or BossMod Reborn, reached by reflection: neither offers this over IPC, and both kept these
// names through the fork. A module loads with the fight's first boss and walks its states from the
// pull; Join puts one where it would be by `moment`.
internal sealed partial class BossModLink : IFightLink
{
    public static readonly string[] AssemblyNames = ["BossMod", "BossModReborn"];

    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    // No spawned actor's.
    private const ulong AbsentBossId = 0x4000FEFF;

    // Its names for the party's roles, in PartyRole's order.
    private static readonly string[] Assignments = ["MT", "OT", "H1", "H2", "M1", "M2", "R1", "R2"];

    private readonly object manager;
    private readonly Assembly assembly;
    private readonly Dictionary<object, object?> assignedBefore = [];
    private IDictionary? assigned;

    private BossModLink(object manager)
    {
        this.manager = manager;
        assembly = manager.GetType().Assembly;
    }

    public string Name => assembly.GetName().Name!;

    // Null until the plugin has finished loading.
    public static BossModLink? Of(Assembly plugin)
    {
        if (plugin.GetType("BossMod.Service")?.GetField("WindowSystem", Any)?.GetValue(null) is not { } windowSystem) return null;
        if (Get(windowSystem, "Windows") is not IEnumerable windows) return null;
        foreach (var window in windows)
            if (FieldOfType(window, "BossModuleManager") is { } manager) return new BossModLink(manager);
        return null;
    }

    internal static BossModLink OfManager(object manager) => new(manager);

    // Its fights' own namespaces, and the window that shows any of them.
    public IEnumerable<PluginCode> CodeFor(IReadOnlyList<uint> firstBosses)
    {
        var find = assembly.GetType("BossMod.BossModuleRegistry")!.GetMethod("FindByOID", Any)!;
        foreach (var fight in firstBosses.Select(boss => find.Invoke(null, [boss])).OfType<object>().Select(info => ((Type)Get(info, "ModuleType")!).Namespace!).Distinct())
            yield return new PluginCode(fight, assembly, type => type.Namespace == fight, IsItsOwn);
        yield return new PluginCode("window", assembly, type => type == manager.GetType() || type.FullName == "BossMod.BossModuleMainWindow", IsItsOwn);
    }

    private bool IsItsOwn(Type type) => type.Assembly == assembly;

    // Its "party roles", which the player assigns to each real party by hand; without them it shows no
    // spot that depends on the role. The player's own come back as the run ends.
    public void RunStarted(uint territory) { }

    public bool Seat(IReadOnlyDictionary<uint, PartyRole> party)
    {
        var settings = assembly.GetType("BossMod.Service")!.GetField("Config", Any)!.GetValue(null)!;
        var roles = settings.GetType().GetMethod("Get", Any, Type.EmptyTypes)!.MakeGenericMethod(assembly.GetType("BossMod.PartyRolesConfig")!).Invoke(settings, null)!;
        assigned = (IDictionary)Get(roles, "Assignments")!;
        var assignment = assigned.GetType().GetGenericArguments()[1];
        var seated = 0;
        foreach (var member in (IEnumerable)Get(Get(Get(manager, "WorldState")!, "Party")!, "Members")!)
        {
            if (!party.TryGetValue((uint)(ulong)Get(member, "InstanceId")!, out var role)) continue;
            var id = Get(member, "ContentId")!;
            assignedBefore.TryAdd(id, assigned[id]);
            assigned[id] = Enum.Parse(assignment, Assignments[(int)role]);
            seated++;
        }
        return seated == party.Count;
    }

    // It reads the statuses that are there.
    public void Shielded(IReadOnlyList<uint> party) { }

    public void RunEnded()
    {
        foreach (var (id, before) in assignedBefore)
        {
            if (before is null) assigned!.Remove(id);
            else assigned![id] = before;
        }
        assignedBefore.Clear();
        // The next run may be another phase, or this one over again.
        Unload();
    }

    // False while the boss the run spawns isn't in yet; the caller retries.
    public bool Join(FightMoment moment, float elapsed, Vector3 center, out string outcome)
    {
        if (moment.IsPull)
        {
            outcome = "starts at the pull";
            return true;
        }
        var module = moment.FirstBossIsHere ? LoadedFor(moment.Opening.FirstBoss) : LoadWithoutBoss(moment.Opening.FirstBoss, center);
        if (module is null)
        {
            outcome = $"no module for {moment.Opening.FirstBoss:X}";
            return !moment.FirstBossIsHere;
        }
        var states = Get(module, "StateMachine")!;
        if (Get(states, "ActiveState") is null) Call(states, "Start", Get(Get(manager, "WorldState")!, "CurrentTime")!);
        // What stands in the arena from the pull is only looked up in the first phase.
        Call(module, "UpdateModule");
        if (!moment.FirstBossIsHere) Bury(Get(module, "PrimaryActor")!);
        foreach (var change in moment.Opening.ArenaChanges) ShowMapEffect(change);
        Seek(module, states, moment, elapsed);
        outcome = $"{module.GetType().Name} at phase {moment.Phase}, state {Get(Get(states, "ActiveState")!, "ID"):X}";
        return true;
    }

    private void Unload() => Call(manager, "ForceUnload", "practice run over");

    private object? LoadedFor(uint boss)
        => ((IEnumerable)Get(manager, "LoadedModules")!).Cast<object>()
            .FirstOrDefault(m => Get(m, "PrimaryActor") is { } primary && (uint)Get(primary, "OID")! == boss && !(bool)Get(primary, "IsDestroyed")!);

    // Loaded by the plugin's own rules, so a module its settings switch off stays off.
    private object? LoadWithoutBoss(uint boss, Vector3 center)
    {
        // What the run spawned may have loaded one that would start over from the pull.
        Unload();
        var constructor = assembly.GetType("BossMod.Actor")!.GetConstructors(Any).MaxBy(c => c.GetParameters().Length)!;
        var arguments = constructor.GetParameters().Select(p => p.Name switch
        {
            "instanceID" => AbsentBossId,
            "oid" => boss,
            "spawnIndex" => -1,
            "name" => string.Empty,
            "type" => Enum.Parse(p.ParameterType, "Enemy"),
            "posRot" => new Vector4(center, 0f),
            _ => p.HasDefaultValue && p.DefaultValue is { } value ? value : Activator.CreateInstance(p.ParameterType),
        }).ToArray();
        Call(manager, "ActorAdded", constructor.Invoke(arguments));
        return LoadedFor(boss);
    }

    private static void Bury(object actor)
    {
        Set(actor, "IsTargetable", false);
        Set(actor, "IsDead", true);
        Set(actor, "IsDestroyed", true);
    }

    private void ShowMapEffect(ArenaChange change)
    {
        var effect = Activator.CreateInstance(assembly.GetType("BossMod.WorldState+OpMapEffect")!, change.Slot, change.State);
        Call(Get(manager, "WorldState")!, "Execute", effect);
    }

    private void Seek(object module, object states, FightMoment moment, float elapsed)
    {
        // Through each phase in turn, since a module looks up a boss only in the phase it first shows
        // in. The last is entered even when already current: its first state may have run ahead.
        for (var phase = Math.Min(1, moment.Phase); phase <= moment.Phase; phase++)
        {
            Call(states, "TransitionToPhase", phase);
            Call(module, "UpdateModule");
        }
        var target = PhaseTime(module, states, moment) + elapsed;
        var at = 0f;
        while (Get(states, "ActiveState") is { } state && Next(state) is { } next && at + Duration(state) <= target)
        {
            at += Duration(state);
            Call(states, "TransitionToState", next);
        }
        Set(states, "_lastTransition", ((DateTime)Get(states, "_lastTransition")!).AddSeconds(at - target));
    }

    // Seconds into the phase, on the module's own schedule, at the start of the run.
    private float PhaseTime(object module, object states, FightMoment moment)
    {
        if (moment.Cue is not { } cue || ActionName(module, cue.ActionId) is not { } name) return moment.SecondsIntoPhase;
        var starts = new List<float>();
        var at = 0f;
        var phase = ((IList)Get(states, "Phases")!)[moment.Phase]!;
        for (var state = Get(phase, "InitialState"); state is not null && starts.Count < 100; state = Next(state))
        {
            at += Duration(state);
            // Set by the plugin on every state that ends as a cast starts, e.g. "Cast start: [Foo, Bar]".
            if (Get(state, "Comment") is string comment && comment.StartsWith("Cast start") && Words().Matches(comment).Any(w => w.Value == name))
                starts.Add(at - cue.At);
        }
        return starts.Count == 0 ? moment.SecondsIntoPhase : starts.MinBy(start => MathF.Abs(start - moment.SecondsIntoPhase));
    }

    private static string? ActionName(object module, uint actionId)
        => Get(Get(module, "Info")!, "ActionIDType") is Type { IsEnum: true } actions ? Enum.GetName(actions, Convert.ChangeType(actionId, Enum.GetUnderlyingType(actions))) : null;

    private static float Duration(object state) => (float)Get(state, "Duration")!;

    private static object? Next(object state) => Get(state, "NextStates") is Array { Length: > 0 } next ? next.GetValue(0) : null;

    [GeneratedRegex(@"\w+")]
    private static partial Regex Words();

    private static object? FieldOfType(object owner, string typeName)
        => Fields(owner.GetType()).FirstOrDefault(f => f.FieldType.Name == typeName)?.GetValue(owner);

    private static IEnumerable<FieldInfo> Fields(Type? type)
    {
        for (; type is not null; type = type.BaseType)
            foreach (var field in type.GetFields(Any | BindingFlags.DeclaredOnly)) yield return field;
    }

    private static object? Get(object owner, string member)
    {
        for (var type = owner.GetType(); type is not null; type = type.BaseType)
        {
            if (type.GetProperty(member, Any | BindingFlags.DeclaredOnly) is { } property) return property.GetValue(owner);
            if (type.GetField(member, Any | BindingFlags.DeclaredOnly) is { } field) return field.GetValue(owner);
        }
        throw new MissingMemberException(owner.GetType().FullName, member);
    }

    private static void Set(object owner, string member, object value)
    {
        for (var type = owner.GetType(); type is not null; type = type.BaseType)
        {
            if (type.GetProperty(member, Any | BindingFlags.DeclaredOnly) is { CanWrite: true } property)
            {
                property.SetValue(owner, value);
                return;
            }
            if (type.GetField(member, Any | BindingFlags.DeclaredOnly) is { } field)
            {
                field.SetValue(owner, value);
                return;
            }
        }
        throw new MissingMemberException(owner.GetType().FullName, member);
    }

    private static void Call(object owner, string method, params object?[] arguments)
    {
        for (var type = owner.GetType(); type is not null; type = type.BaseType)
        {
            if (type.GetMethod(method, Any | BindingFlags.DeclaredOnly) is not { } found) continue;
            found.Invoke(owner, arguments);
            return;
        }
        throw new MissingMethodException(owner.GetType().FullName, method);
    }
}
