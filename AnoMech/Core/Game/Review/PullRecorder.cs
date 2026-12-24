using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.Game.Review;

// Fills a Pull while its run plays.
internal sealed class PullRecorder(SimWorld world)
{
    private const float FrameSeconds = 0.1f;
    private const float SameDeathSeconds = 1.5f;

    private readonly Dictionary<(PartyRole, uint?, ushort?), float> lastDeath = [];

    private float nextFrameAt;
    private bool stopped;

    public Pull Pull { get; } = new();

    private float Now => world.Events.Elapsed;

    // The party's seats, once it stands where the run starts.
    public void Start()
    {
        world.Party.TraceStratPaths(world.Obstacles);
        foreach (var (role, member) in world.Party.FilledSlots())
            Pull.Seats[(int)role] = new PullSeat(role, NameOf(member));
        world.SimEvents.Recorder = this;
        RecordFrame();
    }

    private static string? NameOf(SimCharacter member) => member switch
    {
        SimPlayer => Natives.BattleCharas.LocalPlayer is { Exists: true } player ? player.Name : null,
        SimPartyNpc npc => npc.DisplayName,
        SimNetworkPuppet puppet => puppet.DisplayName,
        _ => null,
    };

    public void Stop()
    {
        if (stopped) return;
        stopped = true;
        RecordFrame();
        world.SimEvents.Recorder = null;
        world.Party.EndStratPaths();
    }

    public void Tick(bool godMode)
    {
        if (stopped) return;
        Pull.GodMode |= godMode;
        if (Now < nextFrameAt) return;
        RecordFrame();
    }

    // Also at every hit and status, so that Pull.At is exact there.
    private void RecordFrame()
    {
        nextFrameAt = Now + FrameSeconds;
        if (Pull.Frames.Count > 0 && Now <= Pull.End) return;
        Pull.Frames.Add(new PullFrame(Now, SeatFrames()));
    }

    private SeatFrame?[] SeatFrames()
    {
        var seats = new SeatFrame?[8];
        foreach (var (role, member) in world.Party.FilledSlots())
        {
            var path = member.StratPath;
            seats[(int)role] = new SeatFrame(Flat(member.Position), member.Rotation, member.IsAlive(),
                Flat(path?.Position ?? member.Position), path?.Rotation ?? member.Rotation);
        }
        return seats;
    }

    private static Vector2 Flat(Vector3 at) => new(at.X, at.Z);

    public void Resolved(EnemyAction action, AoeQuery? area, SimCharacter caster, SimCharacter? aimed,
        IReadOnlyList<SimCharacter> hits, IReadOnlyList<SimCharacter> killed, IReadOnlyList<SimEnemy> npcHits)
    {
        Pull.Hits.Add(new PullHit(Now, action.ActionId, area, (aimed as ISimPartyMember)?.Role, Flat(caster.Position),
            Roles(hits), Roles(killed), npcHits.Select(n => new PullNpc(n.BNpcBaseId, new Vector2(n.Position.X, n.Position.Z), n.HitboxRadius)).ToList()));
        RecordFrame();
    }

    private static List<PartyRole> Roles(IEnumerable<SimCharacter> members)
        => members.OfType<ISimPartyMember>().Select(m => m.Role).ToList();

    public void StatusChanged(SimCharacter holder, ushort statusId, int stacks)
    {
        if (holder is not ISimPartyMember member) return;
        Pull.Statuses.Add(new PullStatus(Now, member.Role, statusId, stacks));
        RecordFrame();
    }

    // False for more of a death it already has.
    public bool Died(PartyRole role, string cause, uint? actionId, ushort? statusId)
    {
        if (stopped) return false;
        // God mode reports one again and again while it lasts: every frame past the edge of the arena.
        var same = (role, actionId, statusId);
        var again = lastDeath.TryGetValue(same, out var last) && Now - last < SameDeathSeconds;
        lastDeath[same] = Now;
        if (!again) Pull.Deaths.Add(new PullDeath(Now, role, cause, actionId, statusId));
        return !again;
    }

    public void Failed(string reason)
    {
        if (!stopped) Pull.Failures.Add(new PullFailure(Now, reason));
    }
}
