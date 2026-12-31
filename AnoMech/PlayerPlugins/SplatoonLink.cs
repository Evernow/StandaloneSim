using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;

namespace AnoMech.PlayerPlugins;

// Splatoon, reached by reflection: its fight clock and phase number have no IPC. It counts both from
// the moment the player enters combat, so a preset timed from the pull would be that late. Its scripts
// need two more things that only a login and the player's own typing give it: to be turned on, and its
// list of who is T1 to R2.
internal sealed class SplatoonLink : IFightLink
{
    public const string AssemblyName = "Splatoon";

    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    // A shield healers give the whole party.
    private const ushort Galvanize = 297;

    private static readonly string[] Drawing = ["Splatoon,", "ECommons,", "Pictomancy,"];

    private readonly object plugin;
    private readonly PropertyInfo clock;
    private readonly PropertyInfo phase;
    private readonly long clockBefore;
    private IList? roles;
    private List<object> rolesBefore = [];
    private List<(object Row, string Name)> rolesGiven = [];

    private SplatoonLink(object plugin)
    {
        this.plugin = plugin;
        clock = Property("CombatStarted");
        phase = Property("Phase");
        clockBefore = (long)clock.GetValue(plugin)!;
    }

    public string Name => AssemblyName;

    // Null until the plugin has finished loading.
    public static SplatoonLink? Of(Assembly assembly)
        => assembly.GetType("Splatoon.Splatoon")?.GetField("P", Any)?.GetValue(null) is { } plugin ? new SplatoonLink(plugin) : null;

    // What it draws with, and not the C# compiler it brings for its scripts.
    public IEnumerable<PluginCode> CodeFor(IReadOnlyList<uint> firstBosses)
        => [new PluginCode(AssemblyName, plugin.GetType().Assembly, type => type.Namespace?.StartsWith(AssemblyName, StringComparison.Ordinal) == true,
            type => type.Assembly.FullName is { } from && Drawing.Any(own => from.StartsWith(own, StringComparison.Ordinal)))];

    // Splatoon turns a fight's scripts on only for a player who is logged in, which the app never is:
    // offline mode takes that for a real login and closes the game. Leaving the zone turns them off.
    public void RunStarted(uint territory)
    {
        var script = SplatoonType("Splatoon.SplatoonScripting.SplatoonScript");
        var zones = script.GetProperty("ValidTerritories", Any)!;
        var enable = script.GetMethod("Enable", Any, Type.EmptyTypes)!;
        var scripts = SplatoonType("Splatoon.SplatoonScripting.ScriptingProcessor").GetProperty("Scripts", Any)!;
        foreach (var each in ((IEnumerable)scripts.GetValue(null)!).Cast<object>().ToList())
            if (zones.GetValue(each) is not HashSet<uint> { Count: > 0 } only || only.Contains(territory)) enable.Invoke(each, null);
    }

    // The run's roles replace whatever the list held, even one for this very party: bots stand where
    // the run seats them. The window asking for the list closes only once Splatoon finds the right
    // player for every role in it.
    public bool Seat(IReadOnlyDictionary<uint, PartyRole> party)
    {
        var window = plugin.GetType().GetField("PriorityPopupWindow", Any)!.GetValue(plugin)!;
        var list = (IList)window.GetType().GetField("Assignments", Any)!.GetValue(window)!;
        var row = list.GetType().GetGenericArguments()[0];
        var name = row.GetField("Name", Any)!;
        var jobs = row.GetField("Jobs", Any)!;
        var universal = row.GetMethod("IsInParty", Any)!.GetParameters()[1].ParameterType.GetElementType()!.Assembly.GetType("ECommons.PartyFunctions.UniversalParty")!;
        var given = new (object Row, string Name)[Enum.GetValues<PartyRole>().Length];
        foreach (var member in (IEnumerable)universal.GetProperty("MembersPlayback", Any)!.GetValue(null)!)
        {
            if (Get(member, "IGameObject") is not { } character || !party.TryGetValue((uint)Get(character, "EntityId")!, out var role)) continue;
            var filled = Activator.CreateInstance(row)!;
            var called = (string)Get(member, "Name")!;
            name.SetValue(filled, called);
            var job = jobs.GetValue(filled)!;
            job.GetType().GetMethod("Add")!.Invoke(job, [Get(member, "ClassJob")]);
            given[(int)role] = (filled, called);
        }
        if (given.Count(g => g.Row is not null) < party.Count) return false;
        if (roles is null || AsGiven())
        {
            if (roles is null) rolesBefore = list.Cast<object>().ToList();
            roles = list;
            rolesGiven = given.Select(g => g.Row is null ? (Activator.CreateInstance(row)!, "") : g).ToList();
            Fill(rolesGiven.Select(g => g.Row));
        }
        var right = party.All(seat => list.Count > (int)seat.Value && Holder(list[(int)seat.Value]!) == seat.Key);
        if (right) window.GetType().GetProperty("IsOpen", Any)!.SetValue(window, false);
        return right;
    }

    // False until Splatoon has seen this run's combat start.
    public bool Join(FightMoment moment, float elapsed, Vector3 center, out string outcome)
    {
        var started = (long)clock.GetValue(plugin)!;
        outcome = "hasn't noticed the fight";
        if (started == 0 || started == clockBefore) return false;
        clock.SetValue(plugin, started - (long)(moment.SecondsSincePull * 1000f));
        var number = moment.Phase == 0 ? 1 : moment.Opening.SplatoonPhase;
        if ((int)phase.GetValue(plugin)! != number) phase.SetValue(plugin, number);
        outcome = $"phase {number}, {moment.SecondsSincePull:F0} s since the pull";
        return true;
    }

    // Only its scripts hear of a status landing; everything else reads the ones that are there.
    public void Shielded(IReadOnlyList<uint> party)
    {
        var tell = SplatoonType("Splatoon.SplatoonScripting.ScriptingProcessor").GetMethod("OnGainBuffEffect", Any) ?? throw new MissingMethodException("OnGainBuffEffect");
        var shield = Activator.CreateInstance(tell.GetParameters()[1].ParameterType)!;
        shield.GetType().GetField("StatusId", Any)!.SetValue(shield, Galvanize);
        foreach (var member in party) tell.Invoke(null, [member, shield]);
    }

    // It resets the rest itself as the player leaves combat. A list the player changed since is theirs.
    public void RunEnded()
    {
        if (roles is null) return;
        if (AsGiven()) Fill(rolesBefore);
        roles = null;
    }

    private bool AsGiven() => roles!.Cast<object>().Select(r => (r, (string)Get(r, "Name")!)).SequenceEqual(rolesGiven);

    // Whom Splatoon itself takes a row of its list for.
    private static uint? Holder(object row)
    {
        object?[] arguments = [false, null];
        var found = (bool)row.GetType().GetMethod("IsInParty", Any)!.Invoke(row, arguments)!;
        return found && Get(arguments[1]!, "IGameObject") is { } character ? (uint)Get(character, "EntityId")! : null;
    }

    private void Fill(IEnumerable<object> rows)
    {
        roles!.Clear();
        foreach (var row in rows) roles.Add(row);
    }

    private Type SplatoonType(string name) => plugin.GetType().Assembly.GetType(name) ?? throw new MissingMemberException(name);

    private static object? Get(object from, string name)
    {
        var type = from.GetType();
        return type.GetProperty(name, Any) is { } property ? property.GetValue(from) : (type.GetField(name, Any) ?? throw new MissingMemberException(type.FullName, name)).GetValue(from);
    }

    private PropertyInfo Property(string name)
        => plugin.GetType().GetProperty(name, Any) ?? throw new MissingMemberException(plugin.GetType().FullName, name);
}
