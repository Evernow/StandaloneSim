using System.Numerics;
using AnoMech.Core;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Umad.P5Kefka;
using static AnoMech.Scenarios.Umad.UmadConstants;

namespace AnoMech.Tests;

// One P5 Kefka run and what was to be seen in it, frame by frame, on the phase's clock.
internal sealed class KefkaPull
{
    public sealed record Look(float Time, PartyRole? On, float Hp, bool Targetable, bool Dead, float Bars, Dictionary<PartyRole, Vector2> At);

    public ScenarioRun Run { get; private set; } = null!;
    public Pull Recorded { get; private set; } = null!;
    public List<Look> Looks { get; } = [];
    private float clockStartsAt;

    // `person`: who sits at the keyboard and does only what `does` has them do.
    public static KefkaPull Play(int strat, int seed, UmadP5Part start, AfterStart then = AfterStart.Stop, PartyRole? person = null, Action<ScenarioProbe>? does = null,
        float? stopAt = null, Action<UmadP5KefkaStateOverrides>? pin = null, bool mitigation = false)
    {
        var pull = new KefkaPull { clockStartsAt = -KefkaPart.StartOf(start) };
        pull.Run = ScenarioRun.Execute(typeof(UmadP5KefkaScenario), strat, seed, new ScenarioRunOptions
        {
            WriteArtifactsOnFailure = false, PlayerRole = person ?? PartyRole.RegenHealer, StopAt = stopAt + pull.clockStartsAt, UserActionsEnabled = mitigation,
            Takeovers = person is null ? [] : [new Takeover(0f, null)],
            Overrides = KefkaPart.From(start, then, pin),
            Probe = p =>
            {
                pull.Recorded ??= p.World.SimEvents.Recorder!.Pull;
                pull.See(p);
                does?.Invoke(p);
            },
        });
        return pull;
    }

    public static SimEnemy? Kefka(ScenarioProbe p) => p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.KefkaP5);

    private void See(ScenarioProbe p)
    {
        if (Kefka(p) is not { } him) return;
        var gauge = AnoMech.Core.Native.Interfaces.Natives.LimitBreak.Read();
        Looks.Add(new Look(p.Time - clockStartsAt, (him.ShownTarget as ISimPartyMember)?.Role, him.Dead ? 0f : him.HpFraction, him.Targetable, him.Dead,
            gauge is { BarUnits: > 0 } bars ? (float)bars.CurrentUnits / bars.BarUnits : 0f,
            PerRole.All.Where(r => p.Member(r) is not null).ToDictionary(r => r, r => new Vector2(p.Member(r)!.Position.X, p.Member(r)!.Position.Z))));
    }

    public Look LookAt(float time) => Looks.First(l => l.Time >= time);
    public PartyRole? On(float time) => LookAt(time).On;
    public Vector2 At(PartyRole role, float time) => LookAt(time).At[role];

    // The hits of one action, on the phase's clock.
    public IReadOnlyList<(float Time, PullHit Hit)> HitsOf(params uint[] ids) => Recorded.HitsOf(ids).Select(h => (h.Time - clockStartsAt, h)).ToList();
    public float ToRunClock(float time) => time + clockStartsAt;

    // When they're first within `near` of the place and stay there until `until`.
    public float? ThereFrom(PartyRole role, Vector2 place, float near, float from, float until)
    {
        float? since = null;
        foreach (var look in Looks.Where(l => l.Time >= from && l.Time <= until))
            if (Vector2.Distance(look.At[role], place) > near) since = null;
            else since ??= look.Time;
        return since;
    }

    // Goes where the strat has them and presses nothing by themselves.
    public static Action<ScenarioProbe> Walks(PartyRole role) => p =>
    {
        if (p.Member(role) is not { StratPath: { } path } me || !me.IsAlive()) return;
        me.SetPosition(path.Position);
        me.SetRotation(path.Rotation);
    };

    public static Action<ScenarioProbe> All(params Action<ScenarioProbe>[] all) => p =>
    {
        foreach (var one in all) one(p);
    };
}
