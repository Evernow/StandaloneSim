using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios.Fru;

namespace AnoMech.Scenarios.M12s;

internal sealed class M12sArcadianHellWalks(M12sRegion region) : M12sWalks
{
    private const int Third = 2;

    private static readonly (float Share, float Seconds)[] TakesItForTheKick = [(0f, 456.5f), (0.1f, 457.2f), (0.5f, 460f), (0.9f, 462.6f), (1f, 463.4f)];

    private M12sDoubleSobatWalks sobat = null!;

    private Vector3 BossStands => Boss is { } boss ? boss.Position with { Y = 0f } : default;

    private float Lingers => State.Plans.IdyllicDream.Tethers() switch { IdyllicDreamPlan.TrueNorth => -1f, IdyllicDreamPlan.Caro => 0.4f, _ => 1.2f };

    public override void Prepare(Rng pace)
    {
        var taker = State.Plans.DoubleSobat(Third).Holder;
        At(Drawn(pace, TakesItForTheKick), () => Tanks.Provoke(taker));
        sobat = new M12sDoubleSobatWalks(State, () => Boss, Tanks, Third, M12sArcadianHell.SobatAt, region);
        sobat.Prepare(At, times => Drawn(pace, times));
    }

    public override void LayOut(SeatWalk walk, PartyRole role, Rng pace)
    {
        var plan = State.Plans.DoubleSobat(Third);
        var takes = role.IsTank() && (plan.Alone ?? role) == role;
        var holds = role == plan.Holder;
        var lingersAt = pace.NextBool() ? 1.5f : -1.5f;
        if (!takes) walk.Leave(456.3f, 458.8f, () => Spot(lingersAt, Lingers), 2f);
        sobat.LayOut(walk, role, pace, takes ? -8.4f : -0.6f, takes ? -5.9f : 2.3f);
        sobat.ComesBack(walk, role, () => BossStands + (role switch
        {
            _ when holds => Spot(0f, -4.8f),
            PartyRole.MainTank or PartyRole.OffTank => Spot(0.2f, -1.6f),
            PartyRole.MeleeDpsA or PartyRole.MeleeDpsB => Spot(0f, 3.6f),
            PartyRole.RegenHealer or PartyRole.ShieldHealer => Spot(0.3f, 3.6f),
            _ => Spot(0f, 4.2f),
        }), holds ? 0.8f : 1.8f);
    }
}
