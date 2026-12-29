using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Ping;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.Game.Review;

// Fills a Pull while its run plays.
internal sealed class PullRecorder(SimWorld world)
{
    private const float FrameSeconds = 0.1f;
    private const float SameDeathSeconds = 1.5f;

    private readonly Dictionary<(PartyRole, uint?, ushort?), float> lastDeath = [];

    private float nextFrameAt;
    private bool stopped;

    // With a simulated ping: the strat's own walk as the server would have it, and what they hold that
    // doesn't count yet.
    private readonly Dictionary<PartyRole, SendHistory> strats = [];
    private readonly List<Gain> pending = [];
    private readonly List<(SimNetworkPuppet Guest, JudgedSpot Spot)> guestScreens = [];

    // Of a player with a simulated ping, looked at again a frame later: a press says only after adding
    // it that it lands later.
    private sealed record Gain(SimCharacter Holder, PartyRole Role, SimStatus Status, int Stacks, float Time, bool Waited = false);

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
        FollowPing();
        if (Now < nextFrameAt) return;
        RecordFrame();
    }

    private void FollowPing()
    {
        foreach (var (role, member) in world.Party.FilledSlots())
            if (member.Ping is not null && member.StratPath is { } path)
            {
                if (!strats.TryGetValue(role, out var sent)) strats[role] = sent = new SendHistory();
                sent.Sample(new Placement(path.Position, path.Rotation), Now);
            }
        foreach (var (guest, spot) in guestScreens.Where(g => g.Guest.ShowsAsOf(g.Spot.ShownAt)).ToList())
        {
            spot.OnScreen = Flat(guest.Live.Position);
            guestScreens.Remove((guest, spot));
        }
        for (var i = 0; i < pending.Count; i++)
        {
            if (pending[i].Status is { IsActive: true, Landed: false })
            {
                pending[i] = pending[i] with { Waited = true };
                continue;
            }
            if (pending[i].Status.IsActive) Up(pending[i]);
            pending.RemoveAt(i--);
        }
    }

    private void Up(Gain gain) => Pull.Statuses.Add(new PullStatus(gain.Waited ? Now : gain.Time, gain.Role, gain.Status.StatusId, gain.Stacks));

    // As a cast bar ends whose hit is decided only later.
    public void Mark()
    {
        if (!stopped) RecordFrame();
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
            seats[(int)role] = new SeatFrame(Flat(OnScreen(member).Position), OnScreen(member).Rotation, member.IsAlive(),
                Flat(path?.Position ?? OnScreen(member).Position), path?.Rotation ?? OnScreen(member).Rotation);
        }
        return seats;
    }

    private static Placement OnScreen(SimCharacter member) => member.Ping is null ? member.Placement() : member.Live;

    private static Vector2 Flat(Vector3 at) => new(at.X, at.Z);

    public void Resolved(EnemyAction action, AoeQuery? area, SimCharacter caster, SimCharacter? aimed,
        IReadOnlyList<SimCharacter> hits, IReadOnlyList<SimCharacter> killed, IReadOnlyList<SimEnemy> npcHits,
        float releaseDelay, IReadOnlyList<SimCharacter> undefended)
    {
        var judged = Judged(Now + releaseDelay, undefended);
        // Decided late, it goes where it happened.
        Pull.Hits.Insert(Pull.Hits.FindLastIndex(h => h.Time <= Now) + 1, new PullHit(Now, action.ActionId, area, (aimed as ISimPartyMember)?.Role, Flat(caster.Position),
            Roles(hits), Roles(killed), npcHits.Select(n => new PullNpc(n.BNpcBaseId, new Vector2(n.Position.X, n.Position.Z), n.HitboxRadius)).ToList()) { Judged = judged });
        RecordFrame();
        if (judged.Count > 0 && Pull.Frames.FindLast(f => f.Time == Now) is { } frame)
            foreach (var spot in judged)
                if (frame.Seats[(int)spot.Role] is { Judged: null } seat) frame.Seats[(int)spot.Role] = seat with { Judged = spot };
    }

    private List<JudgedSpot> Judged(float shownAt, IReadOnlyList<SimCharacter> undefended)
    {
        var judged = new List<JudgedSpot>();
        foreach (var (role, member) in world.Party.FilledSlots())
        {
            if (member.Ping is not { } ping) continue;
            var spot = strats.TryGetValue(role, out var sent) && sent.Any ? sent.At(shownAt - ping.LookBack) : member.Placement();
            judged.Add(new JudgedSpot(role, Flat(member.Position), member.Rotation, Flat(spot.Position), spot.Rotation, shownAt, Flat(member.Live.Position),
                undefended.Contains(member) ? pending.Where(p => p.Holder == member && !p.Status.Landed && Defends(p.Status.StatusId)).Select(p => p.Status.StatusId).ToList() : []));
            if (member is SimNetworkPuppet guest) guestScreens.Add((guest, judged[^1]));
        }
        return judged;
    }

    private static bool Defends(ushort statusId) => Mitigation.ByStatusId.ContainsKey(statusId) || KnockbackImmunity.IsImmunity(statusId);

    private static List<PartyRole> Roles(IEnumerable<SimCharacter> members)
        => members.OfType<ISimPartyMember>().Select(m => m.Role).ToList();

    public void StatusChanged(SimCharacter holder, ushort statusId, int stacks)
    {
        if (holder is not ISimPartyMember member) return;
        if (holder.Ping is not null)
        {
            // Up only once it counts.
            foreach (var gain in pending.Where(p => p.Holder == holder && p.Status.StatusId == statusId && p.Status.Landed)) Up(gain);
            pending.RemoveAll(p => p.Holder == holder && p.Status.StatusId == statusId);
            if (stacks > 0 && holder.FindStatus(statusId) is { } status)
            {
                pending.Add(new Gain(holder, member.Role, status, stacks, Now));
                RecordFrame();
                return;
            }
            if (stacks == 0 && Pull.Statuses.FindLast(s => s.Role == member.Role && s.StatusId == statusId) is not { Stacks: > 0 }) return;
        }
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
