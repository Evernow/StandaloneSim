using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.RotationStarts;

// The bots' raid buffs when real parties use them. One used before the run starts runs on for what is left
// of it, and each comes again as its recast ends.
internal sealed class BotPartyBuffs
{
    private const float Retry = 0.5f;

    private sealed class Use(SimPartyNpc bot, PartyBuff buff, float at)
    {
        public SimPartyNpc Bot { get; } = bot;
        public PartyBuff Buff { get; } = buff;
        public float At { get; set; } = at;
    }

    private readonly SimWorld world;
    private readonly List<Use> uses = [];
    private float clock;

    public BotPartyBuffs(SimWorld world, IReadOnlyDictionary<uint, float> times)
    {
        this.world = world;
        foreach (var bot in Members.OfType<SimPartyNpc>())
            foreach (var buff in PartyBuffs.All.Where(b => b.From == (JobId)bot.ClassJob))
                if (times.TryGetValue(buff.Action, out var at)) uses.Add(new Use(bot, buff, PartyBuffs.Next(at)));
    }

    private List<SimCharacter> Members => world.Party.ActiveMembers().ToList();

    public void Tick(float deltaSeconds)
    {
        clock += deltaSeconds;
        foreach (var use in uses)
        {
            if (clock < use.At) continue;
            if (use.At < 0f ? RunsOn(use) : Press(use)) use.At += PartyBuffs.Recast;
            else if (use.At >= 0f) use.At = clock + Retry;
        }
    }

    // True once it is given, or has run out waiting for the boss.
    private bool RunsOn(Use use)
    {
        var left = PartyBuffs.Seconds + use.At - clock;
        if (left < PartyBuffs.TooShort) return true;
        var on = Reached(use);
        foreach (var who in on) who.AddReportedStatus(use.Buff.Status, left, null).ShownAsFrom(use.Bot);
        return on.Count > 0 || use.Buff.Reach != BuffReach.Boss;
    }

    private bool Press(Use use)
    {
        if (use.Buff.Reach != BuffReach.Boss) return use.Bot.UseAction(use.Buff.Action);
        return world.BossNow() is { } boss && use.Bot.UseAction(use.Buff.Action, boss);
    }

    private List<SimCharacter> Reached(Use use) => use.Buff.Reach switch
    {
        BuffReach.Boss => world.BossNow() is { } boss ? [boss] : [],
        BuffReach.Others => Members.Where(m => !ReferenceEquals(m, use.Bot)).ToList(),
        _ => Members,
    };

}

internal static class RunBoss
{
    // The enemy a rotation goes on: the largest one that can be hit.
    public static SimEnemy? BossNow(this SimWorld world)
        => world.Children.OfType<SimEnemy>().Where(ActionTargets.Hittable).MaxBy(e => e.Proxy?.MaxHealth ?? 0);
}
