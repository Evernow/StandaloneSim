using System;
using System.Numerics;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.Game.Health;

// One bot's buttons: what is ready, what it is casting, and a press at a time as anyone's.
internal sealed class BotHands(SimCharacter body)
{
    private const float AnimationLock = 0.7f, Gcd = 2.5f, EffectLead = 0.5f;
    private const byte GcdGroup = 58;
    private const uint Swiftcast = 7561, Eukrasia = 24290;
    private const float EukrasiaGcd = 1f;
    // Before they go on after a spell that was cut short.
    private const float NoticesCut = 0.35f;

    internal static event Action<BotHands, uint>? Pressed;
    internal static event Action<BotHands, uint>? Began;

    // Several actions that spend one gauge: how many it holds, and the seconds one takes to come back.
    private sealed record Gauge(int Holds, float Each);

    // Aetherflow: with what Dissipation adds.
    private static readonly Gauge Lilies = new(3, 20f), Aetherflow = new(3, 16f), Oath = new(2, 22f), Addersgall = new(3, 20f);
    private static readonly Dictionary<uint, Gauge> Costs = new()
    {
        [16531] = Lilies, [16534] = Lilies,
        [189] = Aetherflow, [188] = Aetherflow, [3583] = Aetherflow, [7434] = Aetherflow,
        [3542] = Oath, [25746] = Oath, [7382] = Oath,
        [24296] = Addersgall, [24298] = Addersgall, [24299] = Addersgall, [24303] = Addersgall,
    };

    // Only with that up, which another press leaves: Divine Caress, Sun Sign.
    private static readonly Dictionary<uint, ushort> Unlocked = new() { [37011] = 3881, [37031] = 3895 };

    // Until when what was used is still coming back.
    private readonly Dictionary<object, float> spent = [];
    private float locked, gcdAt, now, swiftUntil;
    private (uint Action, SimCharacter Target, float Lands, Action? Cut)? casting;

    public SimCharacter Body => body;
    public ISimPartyMember Seat => (ISimPartyMember)body;
    public JobId Job => (JobId)Seat.ClassJob;
    public bool IsCasting => casting is not null;
    // Spectating can begin and end at any time.
    public bool Plays => body is not SimPlayer || DebugBotControl.Enabled && !DebugBotControl.WalksOnly;
    public bool Free => Plays && now >= locked && casting is null && body.IsAlive();
    public bool GcdReady => now >= gcdAt;
    public bool GcdSoon => !GcdReady && now >= gcdAt - 0.5f;
    // On a walk with time to spare they stop for a spell, as anyone would.
    public bool Standing => !body.OnTheMove || body.TimeToSpare > LongestStop;
    private const float LongestStop = 1.8f;
    public float StandsIn => Standing ? 0f : body.MoveDestination is { } to ? Vector3.Distance(body.Position, to) / AiManager.RunSpeed : float.MaxValue;

    private static ActionRow? Row(uint action) => Natives.Data.Action(action);
    public static bool IsGcd(uint action) => Row(action) is { } row && (row.CooldownGroup == GcdGroup || row.AdditionalCooldownGroup == GcdGroup);
    // When its effect comes, from when it is begun.
    public static float GoesOffAfter(uint action) => MathF.Max(0f, CastTime(action) - EffectLead);
    public static float CastTime(uint action) => Row(action)?.CastSeconds ?? 0f;

    private static object Key(uint action) => Row(action) is { CooldownGroup: > 0 and not GcdGroup } row ? row.CooldownGroup : action;

    private ShownRecast Shown(uint action) => MitSchedule.RecastOf(Job, FightLevel.Now, action);
    private int Charges(uint action) => Shown(action).Charges;
    public float Recast(uint action) => Shown(action).Seconds;

    public bool Knows(uint action) => Row(action) is { } row && row.ClassJobLevel <= FightLevel.Now && Natives.Data.CanUse(Seat.ClassJob, action);

    // When it can be used, as things stand.
    public float ReadyAt(uint action)
    {
        var recast = Recast(action);
        var at = IsGcd(action) && recast <= 3f ? gcdAt : spent.GetValueOrDefault(Key(action)) - recast * (Charges(action) - 1);
        if (Costs.TryGetValue(action, out var gauge)) at = MathF.Max(at, spent.GetValueOrDefault(gauge) - gauge.Each * (gauge.Holds - 1));
        return at;
    }

    private const float WalksFor = 2.5f;

    // The soonest a spell can be counted on to go off.
    public float GoesOffAt(uint action) => casting is { } it && it.Action == action ? it.Lands : MathF.Max(now, gcdAt) + (now < swiftUntil ? 0f : GoesOffAfter(action) + (Standing ? 0f : WalksFor));

    // Until when it may still act.
    public float QuietAt { get; set; } = float.MaxValue;
    private bool DoneInTime(uint action) => now + (now < swiftUntil ? 0f : CastTime(action)) + 0.2f < QuietAt;

    public bool Ready(uint action) => Knows(action) && ReadyAt(action) <= now && DoneInTime(action) && (!Unlocked.TryGetValue(action, out var by) || body.HasStatus(by));

    // How many it could be used for right now, of its charges or what its gauge holds; for one without either, many.
    public int Left(uint action) => Costs.TryGetValue(action, out var gauge)
        ? gauge.Holds - (int)MathF.Ceiling(MathF.Max(0f, spent.GetValueOrDefault(gauge) - now) / gauge.Each)
        : Charges(action) is > 1 and var charges ? charges - (int)MathF.Ceiling(MathF.Max(0f, spent.GetValueOrDefault(Key(action)) - now) / Recast(action)) : int.MaxValue;

    // Used now, it is back by then.
    public bool BackBy(uint action, float time)
        => MathF.Max(spent.GetValueOrDefault(Key(action)), now) + Recast(action) * (2 - Charges(action)) <= time;

    public float CastsUntil { get; set; } = float.MaxValue;

    // Cut: for a spell they have to walk out of.
    public bool Use(uint action, SimCharacter? target, Action? cut = null)
    {
        if (!DoneInTime(action)) return false;
        var cast = CastTime(action);
        if (cast > 0f && now < swiftUntil && GcdReady)
        {
            if (!Seat.UseAction(action, target)) return false;
            swiftUntil = 0f;
            gcdAt = now + Gcd;
            Spend(action);
            locked = now + AnimationLock;
            Pressed?.Invoke(this, action);
            return true;
        }
        if (cast > 0f)
        {
            if (!Standing || !GcdReady || now + cast > CastsUntil || now < HurriesAt && now + Gcd > HurriesAt) return false;
            if (body.OnTheMove) body.StopMoving();
            body.StandsToCast = true;
            if (body is SimPartyNpc) body.Casting.NativeCast(action, ActionType.Action, 0f, cast, interruptible: true, targetId: (target ?? body).GameObjectId);
            casting = (action, target ?? body, now + cast - EffectLead, cut);
            gcdAt = now + Gcd;
            Began?.Invoke(this, action);
            return true;
        }
        if (!Seat.UseAction(action, target)) return false;
        Spend(action);
        Pressed?.Invoke(this, action);
        locked = now + AnimationLock;
        return true;
    }

    // It was last used that much longer ago than now.
    public void UsedEarlier(uint action, float seconds)
    {
        if (spent.TryGetValue(Key(action), out var back)) spent[Key(action)] = back - seconds;
    }

    // Used now, what it spends still lasts for the ones wanted at those times.
    public bool GaugeLasts(uint action, IEnumerable<(uint Action, float At)> wanted)
    {
        if (!Costs.TryGetValue(action, out var gauge)) return true;
        var back = MathF.Max(spent.GetValueOrDefault(gauge), now) + gauge.Each;
        foreach (var (next, at) in wanted.Where(w => Costs.GetValueOrDefault(w.Action) == gauge).OrderBy(w => w.At))
        {
            if (back - gauge.Each * (gauge.Holds - 1) > at) return false;
            back = MathF.Max(back, at) + gauge.Each;
        }
        return true;
    }

    public bool SameRecast(uint one, uint other) => one == other || Key(one).Equals(Key(other));

    // The next spell needs no standing still.
    // When its plan casts something on the run: until then Swiftcast only goes where it is back by then.
    public float HurriesAt { get; set; } = float.MaxValue;

    public bool Hurry()
    {
        if (now < swiftUntil) return true;
        if (!Ready(Swiftcast) || !BackBy(Swiftcast, HurriesAt) || !Use(Swiftcast, body)) return false;
        swiftUntil = now + 10f;
        return true;
    }

    public bool Hurried => now < swiftUntil;

    // A spell's recast runs from when it was begun.
    private void Spend(uint action, bool wasCast = false)
    {
        if (!wasCast && IsGcd(action)) gcdAt = MathF.Max(gcdAt, now + (action == Eukrasia ? EukrasiaGcd : Gcd));
        if (Recast(action) is > 3f and var recast) spent[Key(action)] = MathF.Max(spent.GetValueOrDefault(Key(action)), now) + recast;
        if (Costs.TryGetValue(action, out var gauge)) spent[gauge] = MathF.Max(spent.GetValueOrDefault(gauge), now) + gauge.Each;
    }

    public void Tick(float time)
    {
        now = time;
        body.StandsToCast = casting is not null;
        if (casting is not { } cast) return;
        if (!Plays || !body.IsAlive() || !cast.Target.IsAlive() || body.OnTheMove)
        {
            casting = null;
            gcdAt = now;
            locked = now + NoticesCut;
            cast.Cut?.Invoke();
            if (Plays && body.IsAlive() && body.Casting.IsCasting) body.Casting.Cancel(CastCancelReason.Interrupted);
            return;
        }
        if (now < cast.Lands) return;
        casting = null;
        body.StandsToCast = false;
        if (Seat.UseAction(cast.Action, cast.Target))
        {
            Spend(cast.Action, wasCast: true);
            Pressed?.Invoke(this, cast.Action);
        }
        locked = now + 0.1f;
    }
}
