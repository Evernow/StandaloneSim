using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.M12s.M12sConstants;
using Actions = AnoMech.Scenarios.M12s.M12sArcadianHellActions;

namespace AnoMech.Scenarios.M12s;

// The last Double Sobat, then raidwides out of ever more Lindschrats: four, those split into eight and those into
// sixteen, whose own nobody lives through.
internal sealed class M12sArcadianHell
{
    public const float SecondDreamAt = 456.52f, SobatAt = 464.66f, EnrageCast = 533.5f, EnrageAt = 543.49f;
    private const float South = 0f, East = MathF.PI / 2f, West = -MathF.PI / 2f, North = MathF.PI;

    private static readonly Placement[] Four = [Stands(10, 0, West), Stands(-10, 0, East), Stands(0, -10, South), Stands(0, 10, North)];
    // Two for each of the four, in their order.
    private static readonly Placement[] Eight =
    [
        Stands(10, 5, West), Stands(10, -5, West), Stands(-10, -5, East), Stands(-10, 5, East),
        Stands(5, -10, South), Stands(-5, -10, South), Stands(-5, 10, North), Stands(5, 10, North),
    ];
    // And two for each of those.
    private static readonly Placement[] Sixteen =
    [
        Stands(10, 10, West), Stands(10, 0, West), Stands(15, -5, South), Stands(5, -5, South), Stands(-10, -10, East), Stands(-10, 0, East), Stands(-5, 5, South), Stands(-15, 5, South),
        Stands(10, -10, South), Stands(0, -10, South), Stands(-5, -15, East), Stands(-5, -5, East), Stands(0, 10, South), Stands(-10, 10, South), Stands(5, 15, West), Stands(5, 5, West),
    ];

    private readonly M12sScript script;
    private readonly List<SimEnemy?> clones = [], smoke = [], glows = [];

    private M12sArcadianHell(M12sScript script) => this.script = script;

    public static void Schedule(M12sScript script) => new M12sArcadianHell(script).Schedule();

    private SimWorld World => script.World;

    private void Schedule()
    {
        if (script.State.Part == M12sPart.ArcadianHell) World.Events.Add(0f, script.Aggro.TurnOnTheSpot);
        script.BossCastsAt(SecondDreamAt, M12sIdyllicDreamActions.IdyllicDream);
        M12sDream.Vision(script, 462.75f, MapEffect.VisionOver);
        M12sDoubleSobat.Schedule(script, which: 2, at: SobatAt);
        // He doesn't leave the middle any more.
        script.At(SobatAt + 14.7f, script.Aggro.TurnOnTheSpot);

        script.BossCastsAt(485.95f, Actions.Replication);
        script.At(486.1f, script.Objects.Dream.Clear);
        script.At(486.2f, () =>
        {
            for (var i = 0; i < Sixteen.Length + Eight.Length; i++) clones.Add(M12sDream.Lindschrat(World));
            for (var i = 0; i < Four.Length; i++) smoke.Add(M12sDream.Luzzelwurm(World));
            SpawnGlows();
        });
        script.At(490.99f, () => smoke.FirstOrDefault()?.SetPosition(new Placement(new Vector3(0f, 0.2f, 0f), script.Boss?.Rotation ?? North)));
        script.At(491.08f, () => smoke.FirstOrDefault()?.PlayActionTimeline(TimelineId.WurmComesOut));
        script.At(494.18f, () =>
        {
            Place(First, Four);
            Place(smoke, Four);
        });
        script.At(494.22f, () => Play(smoke, TimelineId.WurmArrives));
        script.At(496.33f, () => Play(smoke, TimelineId.WurmTurnsIntoClone));
        script.At(497.36f, () => First.ForEach(clone => script.Comes(clone, TimelineId.CloneAppears)));
        script.BossCastsAt(499.43f, Actions.ArcadianHell);
        script.At(499.43f, () => First.ForEach(clone => clone?.Cast(Actions.FromFour)));

        script.TalkAt(507.5f, 0x20);
        SplitAt(507.64f, () => First, Four, () => Second, Eight);
        script.At(507.7f, () => smoke.ForEach(luzzelwurm => luzzelwurm?.Despawn()));
        script.At(507.91f, SpawnGlows);
        script.BossCastsAt(515.7f, Actions.ArcadianHell);
        script.At(515.7f, () => Second.ForEach(clone => clone?.Cast(Actions.FromEight)));

        script.TalkAt(523.76f, 0x21);
        SplitAt(525.49f, () => Second, Eight, () => Third, Sixteen);
        script.TalkAt(533.41f, 0x22);
        script.BossCastsAt(EnrageCast, Actions.Enrage);
        script.At(EnrageCast, () => Third.ForEach(clone => clone?.Cast(Actions.EnrageFromSixteen)));
        script.At(EnrageAt, () =>
        {
            if (script.Boss is { Dead: false } boss) boss.SetTargetable(false);
        });
        script.While(486.2f, EnrageAt, _ =>
        {
            if (script.Boss is { Dead: true }) Go();
        });
    }

    // The four are among the sixteen again.
    private List<SimEnemy?> First => clones.Skip(Eight.Length + 12).ToList();
    private List<SimEnemy?> Second => clones.Take(Eight.Length).ToList();
    private List<SimEnemy?> Third => clones.Skip(Eight.Length).ToList();

    private void SpawnGlows()
    {
        for (var i = 0; i < 4; i++) glows.Add(M12sDream.Hidden(World, BNpcBaseId.Silhouette, BNpcNameId.Lindschrat, LayoutId.Silhouette));
    }

    private void SplitAt(float at, Func<List<SimEnemy?>> from, Placement[] whereTheyWere, Func<List<SimEnemy?>> into, Placement[] places) => script.At(at, () =>
    {
        Play(from(), TimelineId.CloneSplits);
        Place(into(), places);
        // Each faces the way the two out of it do.
        Place(glows, whereTheyWere.Zip(places.Chunk(2), (at, two) => at with { Rotation = two[0].Rotation }).ToArray());
        Play(into(), TimelineId.CopyComesOut);
        Play(glows.Take(whereTheyWere.Length), TimelineId.CloneSplits);
        script.ListsTheSplit(from(), into());
    });

    private bool gone;

    // With him.
    private void Go()
    {
        if (gone) return;
        gone = true;
        World.Map.AddEffect(MapEffect.StageMiddleHide, MapEffect.StageMiddle);
        World.Map.DirectorUpdate(DirectorId.Floor, DirectorId.Stage);
        var others = clones.Concat(smoke).Concat(glows).OfType<SimEnemy>().ToList();
        others.ForEach(enemy => enemy.CancelCast(CastCancelReason.Silent));
        World.Events.Add(0.15f, () => others.ForEach(enemy => enemy.Despawn()));
    }

    private static void Place(IEnumerable<SimEnemy?> these, Placement[] places)
    {
        foreach (var (enemy, place) in these.Zip(places)) enemy?.SetPosition(place);
    }

    private static void Play(IEnumerable<SimEnemy?> these, ushort timeline)
    {
        foreach (var enemy in these) enemy?.PlayActionTimeline(timeline);
    }

    private static Placement Stands(float x, float z, float facing) => new(new Vector3(x, 0f, z), facing);
}
