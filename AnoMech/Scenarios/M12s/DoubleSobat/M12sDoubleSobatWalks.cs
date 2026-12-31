using System;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru;

namespace AnoMech.Scenarios.M12s;

internal sealed class M12sDoubleSobatWalks(M12sState state, Func<SimEnemy?> boss, M12sTankHands tanks, int which, float at, M12sRegion region, Func<PartyRole, Vector3>? aheadFor = null)
{
    private readonly (float Share, float Seconds)[] goesInvulnerable = region == M12sRegion.Jp
        ? [(0f, 0.7f), (0.1f, 1.15f), (0.25f, 1.95f), (0.5f, 3.5f), (0.75f, 4.25f), (1f, 4.7f)]
        : [(0f, 1.6f), (0.1f, 1.9f), (0.5f, 3.9f), (0.9f, 4.55f), (1f, 4.7f)];

    private Vector3 centre;
    private SimCharacter? marked;
    private float heading = MathF.PI;

    private float Turned => heading + float.DegreesToRadians(state.Rolls.DoubleSobat(which).Degrees);
    private Vector3 Boss => boss() is { } enemy ? enemy.Position with { Y = 0f } : centre;

    public void Prepare(Action<float, Action> script, Func<(float Share, float Seconds)[], float> drawn)
    {
        var plan = state.Plans.DoubleSobat(which);
        script(at - 0.05f, () => marked = boss()?.ShownTarget);
        script(at + M12sDoubleSobat.FirstKickAt + 0.05f, () =>
        {
            if (boss() is not { } enemy) return;
            (centre, heading) = (enemy.Position with { Y = 0f }, enemy.Rotation);
            if ((marked ?? enemy.ShownTarget) is { } kicked && kicked.IsAlive()) heading = enemy.Placement().Face(kicked.Position).Rotation;
        });
        if (plan.Alone is { } taker) script(at + drawn(goesInvulnerable), () => tanks.GoInvulnerable(taker));
    }

    public void LayOut(SeatWalk walk, PartyRole role, Rng pace, float gathersFrom, float gathersTo)
    {
        var takes = role.IsTank() && (state.Plans.DoubleSobat(which).Alone ?? role) == role;
        var behind = role.IsTank() ? 3.7f : role.IsMelee() ? 5f : role.IsHealer() ? 5.3f : 5.6f;
        walk.Leave(at + gathersFrom, at + gathersTo, () => Boss + (aheadFor?.Invoke(role) ?? -Vector3.UnitZ) * (takes ? 5.5f : -behind), takes ? 0.4f : 0.9f, inPlaceBy: at + 4.8f);

        if (role.IsTank())
        {
            var left = M12sDoubleSobat.ToHisLeft(role, state, which);
            walk.Leave(at + 7f, at + 7.9f, () => From(Turned, -2.2f, 4.3f * left), 0.5f, inPlaceBy: at + 9.7f, notBefore: at + 6.4f);
            walk.Leave(at + 10.35f, at + 11f, () => region == M12sRegion.Jp ? From(Turned, 8.2f, 9.6f * left) : From(Turned, 8.1f, 7.5f * left), 0.5f, inPlaceBy: at + 12.4f, notBefore: at + SecondKickIsOver);
            return;
        }
        var (away, thenAway) = role.IsMelee() ? (5.8f, 6.6f) : role.IsHealer() ? (6.4f, 8.8f) : (7.5f, 9.2f);
        walk.Leave(at + (region == M12sRegion.Jp ? 6.6f : 6.1f), at + (region == M12sRegion.Jp ? 8.2f : 7.9f), () => From(Turned, -away), 0.8f, inPlaceBy: at + 9.6f, notBefore: at + 5.9f);
        walk.Leave(at + 10.6f, at + 11.6f, () => From(Turned, -thenAway), 0.8f, notBefore: at + SecondKickIsOver);
    }

    public void ComesBack(SeatWalk walk, PartyRole role, Func<Vector3> spot, float scatter)
    {
        if (role.IsTank())
        {
            walk.Leave(at + 12.8f, at + 14.1f, spot, scatter, notBefore: at + 12.7f);
            return;
        }
        walk.Leave(at + 13.4f, at + 15.6f, () => From(Turned, role.IsMelee() ? -4.8f : -5.8f), 1.1f, notBefore: at + 13f);
        walk.Leave(at + 16.4f, role.IsMelee() ? at + 20.5f : at + 22f, spot, scatter);
    }

    private const float SecondKickIsOver = M12sDoubleSobat.SecondKick + 0.1f;

    private Vector3 From(float facing, float ahead, float toTheLeft = 0f)
    {
        var (sin, cos) = MathF.SinCos(facing);
        return centre + new Vector3(sin, 0f, cos) * ahead + new Vector3(cos, 0f, -sin) * toTheLeft;
    }
}
