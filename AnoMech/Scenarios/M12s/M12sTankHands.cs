using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Scenarios.M12s;

// The bot tanks' Provoke and invulnerability, going by whom their own client shows the boss on.
internal sealed class M12sTankHands(M12sState state, SimWorld world)
{
    private const float ProvokeRecast = 30f, ShirkRecast = 120f;

    private readonly AiManager ai = new(world);
    private readonly Dictionary<PartyRole, float> provokedAt = [], shirkedAt = [], invulnerableAt = [];

    private SimEnemy? Boss => state.Objects.InFight;

    public bool Has(PartyRole role) => Boss?.ShownTarget is ISimPartyMember seat && seat.Role == role;

    public static PartyRole Other(PartyRole tank) => tank == PartyRole.MainTank ? PartyRole.OffTank : PartyRole.MainTank;

    public void Provoke(PartyRole role)
    {
        if (Has(role) || !IsReady(provokedAt, role, ProvokeRecast)) return;
        ai.UseAction(0f, role, JobActions.Provoke, () => Boss);
    }

    // The rest of the other tank's enmity, once that one has the boss.
    public void Shirk(PartyRole role)
    {
        if (Has(role) || !IsReady(shirkedAt, role, ShirkRecast)) return;
        ai.UseAction(0f, role, JobActions.Shirk, () => world.Party.Get(Other(role)));
    }

    // As soon as it's back, where that's a moment later.
    public void GoInvulnerable(PartyRole role)
    {
        if (world.Party.Get(role) is not ISimPartyMember tank || TheSheetHasThemDoIt(role)) return;
        var recast = InvulnerabilityOf(tank.ClassJob).Recast;
        var wait = invulnerableAt.TryGetValue(role, out var last) ? last + recast - world.Events.Elapsed : 0f;
        if (wait is > 0f and < 1.5f) world.Events.Add(wait + 0.05f, () => GoInvulnerable(role));
        else if (IsReady(invulnerableAt, role, recast)) ai.UseAction(0f, role, job => InvulnerabilityOf(job).Id);
    }

    private List<MitPress>? onTheSheet;

    // Their mit sheet's buttons press it too: once is enough.
    private bool TheSheetHasThemDoIt(PartyRole role)
    {
        if (world.Numbers is null) return false;
        var second = state.IsInTheSecondPhase;
        var startsAt = M12sSettings.Of(state.Part).Start;
        var known = M12sKnownHits.Of(second, state.Plans.Region == M12sRegion.Eu);
        onTheSheet ??= MitPlans.Chosen((second ? M12sZone.P2 : M12sZone.P1).Zone, Enum.Parse<MitRegion>(state.Plans.Region.ToString())) is not { } plan ? []
            : MitSchedule.Of(plan, plan.Of(second ? "Lindwurm II" : "Lindwurm", M12sRolledTankHits.Of(state), known), known, MitSchedule.PartyOf(world), FightLevel.Now, startsAt)
                .Where(p => p.Line.Button == MitButton.Invulnerability && !p.StillUp).ToList();
        var now = startsAt + world.Events.Elapsed;
        return onTheSheet.Any(p => p.Seat == role && p.HitAt > now && p.HitAt < now + 10f);
    }

    private bool IsReady(Dictionary<PartyRole, float> pressedAt, PartyRole role, float recast)
    {
        var now = world.Events.Elapsed;
        if (pressedAt.TryGetValue(role, out var last) && now < last + recast) return false;
        pressedAt[role] = now;
        return true;
    }

    public static (uint Id, float Recast) InvulnerabilityOf(byte classJob) => (JobId)classJob switch
    {
        JobId.Warrior => (43, 240f),
        JobId.DarkKnight => (3638, 300f),
        JobId.Gunbreaker => (16152, 360f),
        _ => (30, 420f),
    };
}
