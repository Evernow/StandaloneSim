using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using Dalamud.Game.Text;

namespace AnoMech.Core.Game;

// High-level orchestrator: owns the World, holds the scenario catalog, and routes UI calls to
// the current InstanceSession (the zone stay) and ScenarioSession (the run inside it).
public sealed class Game : IDisposable
{
    public EventScheduler Events { get; } = new();
    public SimWorld World { get; }  
    public ScenarioCatalog Catalog { get; } = ScenarioCatalog.Create();
    public float EventTimeScale { get; set; } = 1f;
    public bool GodMode { get; set; }
    
    public SimPlayer? Player => World.Party.Player;
    public IZone? Zone => instance?.Zone;
    public SessionMode? Mode => instance?.Mode;
    public IScenario? ActiveScenario => run?.Scenario;
    // The strat the run plays by; null on a guest, whose strat is the host's.
    public IScenarioAi? ActiveStrat => run?.Strat;
    public bool Paused => run?.Paused ?? false;
    public bool Spectating => run?.Spectating ?? false;
    public SessionStatus Status => run?.Status ?? (instance is null ? SessionStatus.Offline : SessionStatus.InZone);
    // The current run, else the one that ended last, so its result outlives a Stop.
    public ScenarioSession? LastRun => run ?? endedRun;
    
    // bool: a local run, not a multiplayer one.
    public event Action<RunScenarioParams, bool>? RunStarted;
    // However it ended, a restart included.
    public event Action? RunEnded;
    public event Action<bool>? RunFinished;
    public event Action? RunFailed;
    public event Action<string>? MechanicFailed;
    // A run's review and the run itself, to play again. Again as more goes wrong in it (ScenarioSession.Reviewed).
    public event Action<PullReview, RunScenarioParams>? RunReviewed;
    // statusId names the status that killed, for a death no action dealt (DieOfStatus).
    public event Action<PartyRole, string, uint?, ushort?>? PartyMemberKilled;
    // Back in the inn: a Leave, or the native zone going away under the stay.
    public event Action? InstanceExited;
    // Just before a stay's zone loads, while the player still stands in the inn.
    public event Action? InstanceEntering;

    private InstanceSession? instance;
    private ScenarioSession? run;
    private ScenarioSession? endedRun;

    public Game()
    {
        World = new SimWorld(Events);
    }


    // Resolves once the zone takes packets, seconds before the client has finished loading it.
    public void ZoneIn(IZone zone, SessionMode mode, Action<string?>? resolved = null)
        => Deferred(() => ZoneInNow(zone, mode), refusal =>
        {
            if (refusal != null) resolved?.Invoke(refusal);
            else WaitForZone(stay => stay.IsReady, resolved);
        });

    public void StartScenario(RunScenarioParams p, Action<string?>? resolved = null)
        => Deferred(() => StartScenarioNow(p), resolved);

    // A slow disk can take most of this over a zone's first load; the stay is left past it.
    private const float ZoneLoadTimeoutSeconds = 60f;

    private sealed class ZoneWait(Func<InstanceSession, bool> over, Action<string?>? resolved)
    {
        public Func<InstanceSession, bool> Over => over;
        public Action<string?>? Resolved => resolved;
        public float Waited { get; set; }
    }

    private readonly List<ZoneWait> zoneWaits = [];

    // The player sees the arena they start in, however long it took to load.
    private const float ZoneInStartDelay = 2f;
    private const float LoadedStartDelay = 1f;

    // Zones in first unless already staying in the run's zone in `mode`; a stay entered in another
    // mode refuses the run rather than playing it there. A fresh zone-in sets the run's stage while
    // the zone loads, and starts it both delays later.
    public void EnterAndStart(RunScenarioParams p, SessionMode mode, Action<string?>? resolved = null)
    {
        var zone = p.Scenario.Phase.Zone;
        if (Zone == zone && Mode == mode)
        {
            StartScenario(p, resolved);
            return;
        }
        ZoneIn(zone, mode, refusal =>
        {
            if (refusal != null)
            {
                resolved?.Invoke(refusal);
                return;
            }
            PrepareRunNow(p);
            WaitForZone(stay => stay.SecondsIn >= ZoneInStartDelay && stay.SecondsLoaded >= LoadedStartDelay, left =>
            {
                if (left != null) resolved?.Invoke(left);
                else StartScenario(p, resolved);
            });
        });
    }

    // The stage a run starts on, set before it: the phase applied and the party seated, so the
    // doppels are standing by the time the run talks to them. Resolves once the client has loaded
    // the zone: what a run does to an arena still loading is lost (a floor it raises stays away).
    public void PrepareRun(RunScenarioParams p, Action<string?>? resolved = null)
        => Deferred(() =>
        {
            if (instance is null || instance.Zone != p.Scenario.Phase.Zone) return $"not in {p.Scenario.Phase.Zone.Name}";
            if (!instance.IsReady) return $"{p.Scenario.Phase.Zone.Name} is still loading";
            PrepareRunNow(p);
            return null;
        }, refusal =>
        {
            if (refusal != null) resolved?.Invoke(refusal);
            else WaitForZone(stay => stay.HasLoaded, resolved);
        });

    private void PrepareRunNow(RunScenarioParams p)
    {
        instance?.ApplyPhase(p.Scenario);
        var player = Natives.BattleCharas.LocalPlayer;
        if (!player.Exists) return;
        World.Party.ThirdHealer = p.Party.ThirdHealer;
        World.SeatParty(LightParty.Fit(p.Party.Roster(player.ClassJob), p.Scenario.Phase.Zone.SeatOrder));
    }

    // Peer-only: what the host rolled for this run has come in.
    internal void HeardOfTheRun() => run?.HeardOfIt();

    public void Spectate(bool on) => Plugin.Framework.Run(() => run?.Spectate(on));

    public void Reset() => Plugin.Framework.Run(() =>
    {
        if (ActiveScenario is not null)
            instance?.ReturnPlayerIfOutsideArena();
        EndRun();
    });

    public void Leave() => Plugin.Framework.Run(() =>
    {
        LeaveNow();
        // Leaving always finalizes its own log segment, the run's last lines included.
        DiagnosticLog.RotateNow();
    });

    // Framework thread only.
    public void LeaveNow()
    {
        EndRun();
        ExitInstance();
    }


    // Null once in the zone, else why not.
    private string? ZoneInNow(IZone zone, SessionMode mode)
    {
        if (instance is not null)
        {
            DiagnosticLog.Warn($"Game: refusing to enter {zone.Name} -- already in {instance.Zone.Name}.");
            return $"already in {instance.Zone.Name}";
        }
        InstanceEntering?.Invoke();
        instance = InstanceSession.Enter(World, zone, mode, out var refusal);
        if (refusal is not null) DiagnosticLog.Warn($"InstanceSession: not entering {zone.Name} -- {refusal}.");
        return refusal;
    }

    // Null once the run is up, else why it was refused.
    private string? StartScenarioNow(RunScenarioParams p)
    {
        if (instance is null)
        {
            DiagnosticLog.Warn($"Game: refusing to start {p.Scenario.Name} -- not in a zone.");
            return "not in a zone";
        }
        if (!instance.HasLoaded) return $"{instance.Zone.Name} is still loading";
        if (ScenarioSession.Create(World, instance, p, () => GodMode, out var refusal) is not { } next) return refusal;

        EndRun();
        // A restart in the zone skips PrepareRunNow, and the strat may have changed.
        World.Party.ThirdHealer = p.Party.ThirdHealer;
        run = next;
        run.Finished += OnRunFinished;
        run.FailureSettled += OnRunFailed;
        run.MechanicFailed += OnMechanicFailed;
        run.Reviewed += OnRunReviewed;
        run.Start();
        RunStarted?.Invoke(p, instance.Mode == SessionMode.Local);
        return null;
    }
    
    private void EndRun()
    {
        if (run is { } ending)
        {
            run = null;
            endedRun = ending;
            ending.Finished -= OnRunFinished;
            ending.FailureSettled -= OnRunFailed;
            ending.MechanicFailed -= OnMechanicFailed;
            ending.End();
            ending.Reviewed -= OnRunReviewed;
            RunEnded?.Invoke();
        }
    }

    private void ExitInstance()
    {
        if (instance is null) return;
        instance.Exit();
        instance = null;
        InstanceExited?.Invoke();
        EndZoneWaits("left the zone before it finished loading");
    }

    private void WaitForZone(Func<InstanceSession, bool> over, Action<string?>? resolved)
    {
        if (instance is null) resolved?.Invoke("not in a zone");
        else if (over(instance)) resolved?.Invoke(null);
        else zoneWaits.Add(new ZoneWait(over, resolved));
    }

    private void EndZoneWaits(string refusal, bool leave = false)
    {
        var ended = zoneWaits.ToList();
        zoneWaits.Clear();
        if (leave) LeaveNow();
        foreach (var wait in ended) wait.Resolved?.Invoke(refusal);
    }

    private void TickZoneWaits(float deltaSeconds)
    {
        if (zoneWaits.Count == 0) return;
        foreach (var wait in zoneWaits.ToList())
        {
            // One before it left the zone.
            if (instance is null || !zoneWaits.Contains(wait)) return;
            if (wait.Over(instance))
            {
                zoneWaits.Remove(wait);
                wait.Resolved?.Invoke(null);
            }
            else if ((wait.Waited += deltaSeconds) >= ZoneLoadTimeoutSeconds)
            {
                DiagnosticLog.Warn($"Game: {instance.Zone.Name} didn't finish loading within {ZoneLoadTimeoutSeconds:F0}s; leaving.");
                EndZoneWaits("the zone didn't finish loading", leave: true);
            }
        }
    }
    
    public void Tick(float deltaSeconds)
    {
        // The native zone can go away under a live stay.
        if (instance is { IsLoaded: false })
        {
            DiagnosticLog.Warn($"Game: {instance.Zone.Name} is no longer loaded; ending the stay.");
            EndRun();
            ExitInstance();
        }
        instance?.Tick(deltaSeconds);
        TickZoneWaits(deltaSeconds);
        World.Party.Player?.TellServer(deltaSeconds);
        if (instance?.CatchFall() == true && run is not null)
            World.Party.Player?.Die(SimCharacterDeathExtensions.Environment, "Fell off the arena");
        if (Paused)
        {
            World.TickFrozen(deltaSeconds * EventTimeScale);
            return;
        }
        World.Party.JudgeGuestsAt(Events.Elapsed + deltaSeconds * EventTimeScale);
        Events.Tick(deltaSeconds * EventTimeScale);
        World.Tick(deltaSeconds * EventTimeScale);
        run?.Tick(deltaSeconds * EventTimeScale);
    }

    // Reports the death even in godmode, so the user learns what would have killed them; only the
    // actual kill is skipped. Returns false if nothing died (already dead or godmode), so callers
    // gate their own on-death logic on it.
    public bool Kill(ISimPartyMember target, string cause, uint? actionId = null, ushort? statusId = null)
    {
        if (target == null) return false;
        if (target.Dead) return false;

        DiagnosticLog.Warn(
            $"[Game] Kill: {target.Role} died at ({(target as IPositioned)?.Position.X:F1},{(target as IPositioned)?.Position.Z:F1}) -- {cause}");
        Plugin.ChatGui.Print(new XivChatEntry { Type = XivChatType.SystemMessage, Message = $"[AnoMech] {DescribeName(target)} died: {cause}" });
        run?.OnDeathReported(target.Role, DescribeName(target), cause, actionId, statusId);

        if (GodMode)
        {
            // TODO: don't kill player but indicate damage was fatal
            return false;
        }
        target.OnKilled(byEnvironment: actionId == SimCharacterDeathExtensions.Environment);
        PartyMemberKilled?.Invoke(target.Role, cause, actionId, statusId);
        run?.OnKilled();
        return true;
    }


    // Synchronous: Plugin.Dispose runs on the framework thread during unload, and a
    // Framework.Run wrapper would never fire.
    public void Dispose()
    {
        run?.Spectate(false);
        run = null;
        Events.Clear();
        instance?.Dispose();
        instance = null;
        World.Dispose();
    }
    
    private void OnRunFinished(bool clean) => RunFinished?.Invoke(clean);
    private void OnRunFailed() => RunFailed?.Invoke();
    private void OnMechanicFailed(string reason) => MechanicFailed?.Invoke(reason);
    private void OnRunReviewed(PullReview review) => RunReviewed?.Invoke(review, (run ?? endedRun)!.Run);
    

    private static string DescribeName(ISimPartyMember target) => target switch
    {
        SimPlayer => "You",
        SimPartyNpc pm => pm.DisplayName,
        SimNetworkPuppet pm => pm.DisplayName,
        _ => "Character",
    };
    
    // `resolved` runs in the same deferred callback, with why it was refused, or null once done;
    // an exception counts as a refusal.
    private static void Deferred(Func<string?> action, Action<string?>? resolved)
    {
        Plugin.Framework.Run(() =>
        {
            string? refusal;
            try
            {
                refusal = action();
            }
            catch (Exception e)
            {
                resolved?.Invoke($"the scenario threw {e.GetType().Name} while loading");
                throw;
            }
            resolved?.Invoke(refusal);
        });
    }
}

// A null Seed draws a fresh one on every start
// A null SelectedAi runs no strat: solo, or a peer
// Spectate: the strat plays the player's own seat too
// A null Start plays from the one that's picked
// Rotation: asked for the scenario and the player's job as each run starts; null is a fresh pull
public sealed record RunScenarioParams(IScenario Scenario, IPartyProvider Party, int? SelectedAi, int SelectedWaymark, int? Seed = null, bool Spectate = false, StartPick? Start = null,
    Func<IScenario, byte, RunRotation?>? Rotation = null);
