using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using AnoMech.Core;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;

namespace AnoMech.PlayerPlugins;

// A run usually starts mid-fight, with no pull for the player's own plugins to count from. Tells the
// ones that need it where in the fight they are, and who plays which role. Each client does this for
// its own plugins, so it works the same for a guest.
internal sealed class FightFollower : IDisposable
{
    // The plugins have seen combat start by now.
    private const float JoinAt = 0.5f;
    private const float GiveUpAt = 10f;
    // In a real party healers' shields and mitigation keep landing on everyone, and that's when some
    // scripts look at who has which debuff. The bots use neither.
    private const float ShieldEvery = 2.5f;

    private readonly Game game;
    private readonly Func<IEnumerable<IFightLink>> findLinks;
    private readonly Func<uint> territory;
    private readonly List<IFightLink> links = [];
    private readonly HashSet<IFightLink> unseated = [];
    private readonly HashSet<IFightLink> waiting = [];
    private readonly HashSet<IFightLink> unshieldable = [];
    private FightMoment? moment;
    private float elapsed;
    private bool enemiesIn;
    private float shieldAt;

    public FightFollower(Game game) : this(game, LoadedPlugins, () => Plugin.ClientState.TerritoryType) { }

    internal FightFollower(Game game, Func<IEnumerable<IFightLink>> findLinks, Func<uint> territory)
    {
        this.game = game;
        this.findLinks = findLinks;
        this.territory = territory;
        game.RunStarted += OnRunStarted;
        game.RunEnded += OnRunEnded;
    }

    public void Tick(float deltaSeconds)
    {
        if (links.Count == 0 || game.Paused) return;
        elapsed += deltaSeconds * game.EventTimeScale;
        Shield();
        if (waiting.Count == 0 && unseated.Count == 0) return;
        foreach (var link in unseated.ToList())
        {
            var seated = false;
            if (Try(link, () => seated = link.Seat(Party())) && !seated)
            {
                if (elapsed < GiveUpAt) continue;
                DiagnosticLog.Warn($"[PlayerPlugins] {link.Name} doesn't find everyone's role");
            }
            else if (seated) DiagnosticLog.Info($"[PlayerPlugins] {link.Name}: everyone's role is set");
            unseated.Remove(link);
        }
        // The plugins look around once a frame, after this, and a phase whose boss they haven't seen is over to BossMod.
        var enemiesSeen = enemiesIn;
        enemiesIn = EnemiesAreIn();
        if (elapsed < JoinAt || !(enemiesSeen && enemiesIn) && elapsed < GiveUpAt) return;
        var center = game.World.Coordinates.ToGlobal(Vector3.Zero);
        foreach (var link in waiting.ToList())
        {
            var outcome = string.Empty;
            var joined = false;
            if (Try(link, () => joined = link.Join(moment!, elapsed, center, out outcome)))
            {
                if (!joined && elapsed < GiveUpAt) continue;
                DiagnosticLog.Info($"[PlayerPlugins] {link.Name}: {outcome}");
            }
            waiting.Remove(link);
        }
    }

    // What the player's plugins show the zone's fights with.
    public IEnumerable<PluginCode> CodeFor(IZone zone)
    {
        var bosses = game.Catalog.Scenarios.Where(s => s.Phase.Zone == zone).Select(s => s.Moment?.Opening.FirstBoss).OfType<uint>().Distinct().ToList();
        var code = new List<PluginCode>();
        foreach (var link in findLinks())
            Try(link, () => code.AddRange(link.CodeFor(bosses)));
        return code;
    }

    public void Dispose()
    {
        game.RunStarted -= OnRunStarted;
        game.RunEnded -= OnRunEnded;
    }

    private void OnRunStarted(RunScenarioParams run, bool local)
    {
        links.Clear();
        unseated.Clear();
        waiting.Clear();
        unshieldable.Clear();
        elapsed = 0f;
        shieldAt = ShieldEvery;
        enemiesIn = false;
        moment = run.Scenario.Moment;
        if (moment is null) return;
        try { links.AddRange(findLinks()); }
        catch (Exception e) { DiagnosticLog.Warn($"[PlayerPlugins] looking for the player's plugins threw: {e}"); }
        foreach (var link in links) Try(link, () => link.RunStarted(territory()));
        unseated.UnionWith(links);
        waiting.UnionWith(links);
    }

    private void OnRunEnded()
    {
        unseated.Clear();
        waiting.Clear();
        foreach (var link in links) Try(link, link.RunEnded);
        links.Clear();
    }

    private void Shield()
    {
        if (elapsed < shieldAt) return;
        shieldAt = elapsed + ShieldEvery;
        var party = Enum.GetValues<PartyRole>().Select(game.World.Party.Get).Where(member => member?.IsAlive() == true).Select(member => member!.EntityId).ToList();
        foreach (var link in links.Where(link => !unseated.Contains(link) && !unshieldable.Contains(link)))
            if (!Try(link, () => link.Shielded(party))) unshieldable.Add(link);
    }

    // The client creates an enemy some frames after its spawn, most of a second when it stutters.
    private bool EnemiesAreIn()
    {
        var enemies = game.World.Children.OfType<SimEnemy>().ToList();
        return enemies.Count > 0 && enemies.All(e => !e.PacketSpawnPending);
    }

    private Dictionary<uint, PartyRole> Party()
        => Enum.GetValues<PartyRole>().Select(role => (Role: role, Member: game.World.Party.Get(role))).Where(seat => seat.Member is not null)
            .ToDictionary(seat => seat.Member!.EntityId, seat => seat.Role);

    // An update to one of these plugins may rename what its link reads; that costs the link, not the run.
    private static bool Try(IFightLink link, Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception e)
        {
            DiagnosticLog.Warn($"[PlayerPlugins] {link.Name} can't follow this run: {e}");
            return false;
        }
    }

    private static IEnumerable<IFightLink> LoadedPlugins()
    {
        // The last of a name: an updated or reloaded plugin's old assembly lingers.
        var assemblies = AppDomain.CurrentDomain.GetAssemblies().GroupBy(a => a.GetName().Name).ToDictionary(g => g.Key ?? string.Empty, g => g.Last());
        if (assemblies.TryGetValue(SplatoonLink.AssemblyName, out var splatoon) && SplatoonLink.Of(splatoon) is { } splatoonLink) yield return splatoonLink;
        foreach (var name in BossModLink.AssemblyNames)
            if (assemblies.TryGetValue(name, out var bossMod) && BossModLink.Of(bossMod) is { } bossModLink) yield return bossModLink;
    }
}
