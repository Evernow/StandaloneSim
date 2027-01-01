using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.Game.Health;

// Keeps up with when each planned button was up, for "What happened": which were missing on a hit that killed, and why.
internal sealed class MitWatch
{
    // How far a hit may be off the time it always comes at.
    private const float Late = 1.6f;
    // The least any shield of the plan holds, of the max HP.
    private const float ShieldWorth = 0.10f;

    private sealed class Use(float from)
    {
        public float From => from;
        public float Until { get; set; } = float.MaxValue;
        public string? For { get; set; }
    }

    private readonly SimWorld world;
    private readonly Pull pull;
    private readonly float startsAt, ahead;
    private readonly List<MitPress> planned = [];
    private readonly List<(float At, string Name)> hits = [];
    private readonly Dictionary<(PartyRole Seat, MitButton Button), List<Use>> uses = [];
    private readonly Dictionary<(SimCharacter, uint), IReadOnlyList<PullMitSlip>> missing = [];

    public MitWatch(SimWorld world, IScenario scenario, MitPlan? plan, Pull pull)
    {
        (this.world, this.pull) = (world, pull);
        (startsAt, ahead) = (scenario.StartPoints?.Start.Start ?? 0f, scenario.StartPoints?.ClockAhead ?? 0f);
        if (world.Party.Health is not { } health) return;
        if (plan is not null && scenario.KnownHits is { } known)
        {
            var rows = plan.Of(scenario);
            planned.AddRange(MitSchedule.Of(plan, rows, known, MitSchedule.PartyOf(world), FightLevel.Now, startsAt).Where(p => p.Fits && !p.Line.Extra && !p.Line.Button.OnlyHeals));
            hits.AddRange(rows.Select(r => (r.In(known)?.At ?? -1f, r.InWords)).Where(h => h.Item1 >= startsAt).OrderBy(h => h.Item1));
        }
        foreach (var press in planned) uses.TryAdd((press.Seat, press.Line.Button), []);
        health.Decided += (who, action) => missing[(who, action)] = Missing(who, action, Now, b => !b.IsUp(world, [who]));
        health.Taken += OnTaken;
    }

    private const float LooksEvery = 0.1f;
    private float looksAt;

    private float Now => ahead + world.Events.Elapsed;

    public void Tick()
    {
        var now = Now;
        if (now < looksAt) return;
        looksAt = now + LooksEvery;
        foreach (var ((seat, button), its) in uses)
        {
            var up = IsUp(seat, button);
            if (up && its.LastOrDefault() is not { Until: float.MaxValue }) its.Add(new Use(now) { For = planned.Where(p => p.Line.Button == button && p.HitAt > now).OrderBy(p => p.HitAt).FirstOrDefault()?.Row.InWords });
            else if (!up && its.LastOrDefault() is { Until: float.MaxValue } open) open.Until = now;
        }
    }

    private bool IsUp(PartyRole seat, MitButton button)
    {
        if (world.Party.Get(seat) is not { } owner) return false;
        IEnumerable<SimCharacter> on = button.OnBoss ? world.Children.OfType<SimEnemy>().Where(e => e.IsAlive()) : world.Party.ActiveMembers();
        return on.Any(who => who.ActiveStatuses.Any(s => button.Shows.Contains(s.StatusId) && s.ShownSource == owner.GameObjectId));
    }

    // Everyone dies of what the sheet had on it.
    public void Failed(uint action, string hit, IReadOnlyList<MitButton> without)
        => pull.Mits.Add(new PullMit(world.Events.Elapsed, action, hit, true, Missing(null, action, Now, without.Contains).Where(s => s.Required).ToList(), []));

    private void OnTaken(PartyHealth.HitTaken taken)
    {
        if (taken.HpAfter > 0 || taken.Who is not ISimPartyMember { Role: var role } || world.Party.Health?.Of(taken.Who) is not { } its) return;
        var slips = missing.GetValueOrDefault((taken.Who, taken.ActionId)) ?? [];
        var had = (double)taken.HpBefore + taken.ShieldBefore;
        var with = slips.Aggregate((Through: 1.0, Shield: 0.0), (sum, s) => s.Shield ? (sum.Through, sum.Shield + ShieldWorth * its.Max) : (sum.Through * s.Through, sum.Shield));
        var usual = world.Party.Health.Last(taken.ActionId) is { } row && taken.Raw <= Math.Max(row.On(taken.Who, true), row.On(taken.Who, false)) * 1.05;
        var hp = new PullHp(role, taken.HpBefore, taken.ShieldBefore, its.Max, taken.Amount, usual, taken.Amount * with.Through < had + with.Shield, taken.Amount < its.Max + taken.ShieldBefore);
        var at = world.Events.Elapsed;
        var hit = Named(taken.ActionId);
        if (pull.Mits.FindIndex(m => !m.Strict && m.ActionId == taken.ActionId && at - m.Time < 0.5f) is >= 0 and var same)
            pull.Mits[same] = pull.Mits[same] with { Fell = [.. pull.Mits[same].Fell, hp], Slips = pull.Mits[same].Slips.Union(slips).ToList() };
        else pull.Mits.Add(new PullMit(at, taken.ActionId, hit, false, slips, [hp]) { After = Before(Now, 60f) });
    }

    private string Named(uint action)
        => planned.Where(p => p.Row.Actions.Contains(action)).OrderBy(p => MathF.Abs(p.HitAt - Now)).FirstOrDefault()?.Row.InWords ?? Natives.Data.ActionName(action);

    // The hit someone sees land last before that moment.
    private string? Before(float at, float within) => hits.LastOrDefault(h => h.At < at - 1f && h.At > at - within).Name;

    private IReadOnlyList<PullMitSlip> Missing(SimCharacter? who, uint action, float now, Func<MitButton, bool> isMissing)
    {
        var slips = new List<PullMitSlip>();
        foreach (var press in planned.Where(p => p.Row.Actions.Contains(action) && MathF.Abs(p.HitAt - now) < Late + 1.3f).OrderByDescending(p => p.Required))
        {
            var button = press.Line.Button;
            if (!isMissing(button) || slips.Any(s => s.Seat == press.Seat && s.Button == button.Name)) continue;
            if (button.Reach == MitReach.Self && who is ISimPartyMember { Role: var struck } && struck != press.Seat) continue;
            if (world.Party.Get(press.Seat) is not { } owner || !owner.IsAlive()) continue;
            var level = FightLevel.Now;
            var (actionId, last) = (MitButton.AtLevel(button.ActionOf((byte)press.Job), level), uses[(press.Seat, button)].LastOrDefault());
            var lasts = button.SecondsAt(level);
            var recast = MitSchedule.RecastOf(press.Job, level, actionId);
            var slip = last is null ? MitSlip.NotPressed
                : last.Until > now - 12f && last.From + lasts > now - 12f ? MitSlip.RanOut
                : last.From + recast.Seconds > now ? MitSlip.Recharging : MitSlip.NotPressed;
            var through = button.IsShield ? 1f : button.Shows.Select(id => Reductions.Through([id], [id], DamageType.Of(Natives.Data.Action(action)), level)).DefaultIfEmpty(1f).Min();
            slips.Add(new PullMitSlip(press.Seat, button.Name, actionId, slip, press.Required, through, button.IsShield)
            {
                UsedFor = slip == MitSlip.Recharging ? last?.For : null,
                After = Before(MathF.Max(press.At, now - lasts + 2f) + 1f, lasts),
            });
        }
        return slips;
    }
}
