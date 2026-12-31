using System.Collections.Generic;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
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
        if (world.Party.Get(role) is not ISimPartyMember tank) return;
        var recast = InvulnerabilityOf(tank.ClassJob).Recast;
        var wait = invulnerableAt.TryGetValue(role, out var last) ? last + recast - world.Events.Elapsed : 0f;
        if (wait is > 0f and < 1.5f) world.Events.Add(wait + 0.05f, () => GoInvulnerable(role));
        else if (IsReady(invulnerableAt, role, recast)) ai.UseAction(0f, role, job => InvulnerabilityOf(job).Id);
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
