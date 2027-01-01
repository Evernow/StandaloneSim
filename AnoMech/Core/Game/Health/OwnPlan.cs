using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.Game.Health;

public enum OwnPress { Waiting, Due, Pressed, Missed }

// What the mit plan still has for this client's own player in the run going on, and how the last ones went.
public sealed class OwnPlan
{
    // It is time this long before the plan's own; how a press went stays up this long.
    private const float DueBefore = 1f, StaysFor = 2.5f, CountsFrom = 10f, HealsWithin = 6f;

    public sealed class Item(MitPress press, uint action, float at, float hitAt)
    {
        public MitPress Press => press;
        // Seconds into this run.
        public float At => at;
        public float HitAt => hitAt;
        public uint Action => action;
        public OwnPress State { get; internal set; }
        internal float SettledAt { get; set; } = float.MaxValue;
        internal float Until => hitAt + (press.Line.Button.IsHeal ? HealsWithin : 0f);
    }

    private readonly List<Item> items = [];
    private IUserActions? heard;
    private ScenarioSession? run;
    private MitPlan? plan;
    private MitRegion region;
    private IReadOnlyList<TankHit>? rolled;
    private float last;

    // In order, the one to press next first; empty outside a run with a plan.
    public IReadOnlyList<Item> Update(Game game)
    {
        if (!ReferenceEquals(heard, Natives.UserActions))
        {
            if (heard is not null) heard.Acted -= OnActed;
            (heard = Natives.UserActions).Acted += OnActed;
        }
        var world = game.World;
        var now = world.Events.Elapsed;
        if (game.ActiveScenario is not { } running || world.Numbers is null || world.Party.Player is null)
        {
            items.Clear();
            run = null;
            return items;
        }
        if (!ReferenceEquals(run, game.LastRun)) Begin(world, game.LastRun!, MitPlans.Chosen(running.Phase.Zone, region = MitPlans.RegionOf(game.ActiveStrat ?? Plugin.Multiplayer?.SeatNamingStrat(null))));
        else if (!ReferenceEquals(rolled, running.RolledTankHits)) Begin(world, game.LastRun!, plan);
        last = now;
        foreach (var item in items.Where(i => i.State is OwnPress.Waiting or OwnPress.Due))
            if (now >= item.Until) Settle(item, item.Press.Line.Button.IsUp(world, item.Press.Line.Button.Reach == MitReach.Self ? [world.Party.Player!] : world.Party.ActiveMembers().ToList()) ? OwnPress.Pressed : OwnPress.Missed);
            else if (now >= item.At - DueBefore) item.State = OwnPress.Due;
        items.RemoveAll(i => now > i.SettledAt + StaysFor || i.State == OwnPress.Missed && i.Press.Line.Button.OnlyHeals);
        return items;
    }

    // The sheet it began with, whatever is picked for the next.
    private void Begin(SimWorld world, ScenarioSession its, MitPlan? chosen)
    {
        var running = its.Scenario;
        (run, plan, rolled) = (its, chosen, running.RolledTankHits);
        items.Clear();
        if (chosen is null || world.Party.Player is not ISimPartyMember { Role: var seat } || running.KnownHitsIn(region) is not { } known) return;
        var (level, startsAt, ahead) = (CommonStarts.LevelOf(running), running.StartPoints?.Start.Start ?? 0f, running.StartPoints?.ClockAhead ?? 0f);
        items.AddRange(MitSchedule.Of(chosen, chosen.Of(running), known, MitSchedule.PartyOf(world), level, startsAt)
            .Where(p => p.Seat == seat && p is { StillUp: false, Fits: true } && !p.Line.Extra)
            .Select(p => new Item(p, MitButton.AtLevel(p.Line.Button.ActionOf((byte)p.Job), level), p.At + p.Waits - ahead, p.HitAt - ahead)).OrderBy(i => i.At));
    }

    private void OnActed(PlayerAction action)
    {
        if (action.Step != PlayerActionStep.Resolved) return;
        if (items.FirstOrDefault(i => i.State is OwnPress.Waiting or OwnPress.Due && i.Action == action.ActionId && last >= i.At - CountsFrom) is { } item) Settle(item, OwnPress.Pressed);
    }

    private void Settle(Item item, OwnPress how) => (item.State, item.SettledAt) = (how, last);
}
