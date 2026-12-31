using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.M12s.M12sConstants;
using Actions = AnoMech.Scenarios.M12s.M12sAct2Actions;

namespace AnoMech.Scenarios.M12s;

// The coil with its chains and blobs, the towers, and Splattershed.
internal sealed class M12sAct2
{
    private const byte CoiledUp = 0x1C;
    private const float BondsFrom = 110.62f, BondsLast = 26f, NextPairAfter = 5f, InLineLasts = 9999f;
    private const float FleshLasts = 18f, BreaksAfter = 20.7f, PulsesAfter = 0.09f, PulsesEvery = 1.07f, BreaksShow = 0.09f, TowerAfterBreak = 1.2f;
    // The pulses before this one hit nobody.
    private const int FirstHit = 5;
    // How far out by its own way each end has to be for its share of the length, and where a beta stands for it.
    private const float AlphasShare = 12.6f, BetasShare = 6.5f, BetasPlace = 8.1f;
    // Chained farther than this from the middle, the way is too long for the room there is.
    private const float InTheMiddle = 1.5f;
    private const float BurstRadius = 4f, BarelyOff = 1.6f;
    private const float EmptyAfter = 1.46f, FallenHoldIt = 0.2f, OutOfReach = 12f;
    private static readonly Placement InTheNorth = new(new Vector3(0f, 0f, -15f), 0f);

    // Its number is the pair's, and that of the tower it leaves.
    private sealed class Chain(int number)
    {
        public int Number { get; } = number;
        public float Length { get; set; }
        public bool Holds { get; set; }
        // Its ends that weren't in the middle as it appeared.
        public List<SimCharacter> StartedAway { get; } = [];
        public float? BothFellAt { get; set; }
        public SimTether? Tether { get; set; }
    }

    private readonly M12sScript script;
    private readonly List<SimEnemy?> blobs = [], flesh = [];
    private readonly Chain[] chains = [.. M12sCoil.Places.Select(n => new Chain(n))];
    private bool constrictorCaughtSomeone;

    private M12sAct2(M12sScript script) => this.script = script;

    public static void Schedule(M12sScript script)
    {
        new M12sAct2(script).Schedule();
        M12sSplattershed.Schedule(script, 172.57f, afterCurtainCall: false);
    }

    private Direction Head => script.Rolls.CruelCoilFrom;

    private void Schedule()
    {
        script.WhenResolved(WhenResolved);

        script.At(100.64f, SpawnVessels);
        script.BossCastsAt(106.48f, Actions.Grotesquerie);
        script.At(BondsFrom, HandOutBonds);
        foreach (var place in M12sCoil.Places)
        {
            var (spotlight, at) = (M12sCoil.SpotlightAt(place), M12sCoil.Blob(script.Rolls, place));
            script.At(spotlight, () => script.Helper(Actions.Spotlight, new Placement(at, 0f)));
            script.At(spotlight - 0.04f, () => blobs.ElementAtOrDefault(place - 1)?.SetPosition(new Placement(at, 0f)));
            script.At(spotlight + 3.64f, () => blobs.ElementAtOrDefault(place - 1)?.PlayActionTimeline(TimelineId.VesselAppears));
            script.At(M12sCoil.BlobTowerAt(place), () => blobs.ElementAtOrDefault(place - 1)?.Cast(Actions.BlobTower));
        }

        CoilsUp();
        foreach (var chain in chains)
        {
            var at = M12sCoil.ChainedAt(chain.Number);
            script.At(at - NextPairAfter, () => Mark(chain));
            script.At(at, () => Tie(chain));
            script.While(at + 0.001f, at + FleshLasts, _ => Watch(chain));
            for (var pulse = 0; at + PulsesAfter + pulse * PulsesEvery < at + FleshLasts; pulse++)
            {
                var which = pulse;
                script.At(at + PulsesAfter + pulse * PulsesEvery, () => Pulse(chain, which));
            }
        }
        script.At(172.43f, () =>
        {
            foreach (var vessel in blobs.Concat(flesh)) vessel?.Despawn();
        });
    }

    // -- The coil --

    private void CoilsUp()
    {
        script.At(121.65f, () => script.Boss?.Cast(Actions.CoilsUp(Head), Vector3.Zero));
        script.At(125.66f, () =>
        {
            foreach (var member in script.Alive) M12sScript.Bind(member, 5f);
        });
        script.At(125.75f, () =>
        {
            script.Helper(Actions.PullsThemIn, new Placement(Vector3.Zero, MathF.PI));
            script.Boss?.ActorControl.SetModelState(CoiledUp);
        });
        // The client takes him there and turns his head by itself.
        script.At(129.2f, () => Lie(0));
        for (var turn = 1; turn <= M12sCoil.LastTurn; turn++)
        {
            var (which, at) = (turn, M12sCoil.TurnAt(turn));
            script.BossCastsAt(at, Actions.Turns);
            script.At(at + M12sCoil.Shuts, () => ShowRing(MapEffect.CoilShut));
            foreach (var hit in new[] { M12sCoil.Hits, M12sCoil.HitsAgain })
                script.At(at + hit, () => script.Helper(Actions.Skinsplitter, new Placement(Vector3.Zero, MathF.PI)));
            script.At(at + M12sCoil.Opens, () =>
            {
                Lie(which);
                ShowRing(M12sCoil.OpenAt(M12sCoil.Gap(script.Rolls, which)));
            });
        }
        script.At(M12sCoil.TurnAt(1), () => script.Helper(Actions.Hisses, new Placement(Vector3.Zero, MathF.PI)));
        script.TalkAt(133.58f, 0x04);

        script.At(165.4f, () =>
        {
            script.Boss?.Cast(Actions.Constrictor(Head), InTheNorth.Position);
            script.Helper(Actions.ConstrictorHits, new Placement(Vector3.Zero, MathF.PI));
        });
        script.At(M12sCoil.Gone, () => ShowRing(null));
        script.At(166.9f, () => script.Boss?.ActorControl.SetModelState(0));
        script.At(168.4f, () =>
        {
            if (constrictorCaughtSomeone) script.World.Map.DirectorUpdate(M12sConstants.DirectorId.BattleTalk, 0x05, 2U, M12sConstants.DirectorId.BattleTalkSheet, 0xE0000000U);
        });
        script.At(169.82f, () => script.Boss?.SetPosition(InTheNorth));
    }

    private void Lie(int turn) => script.Boss?.SetPosition(new Placement(Vector3.Zero, M12sCoil.Facing(M12sCoil.Gap(script.Rolls, turn))));

    // What of the ring is there to run into.
    private void ShowRing(byte? shown)
    {
        for (var part = MapEffect.CoilOpenNorth; part <= MapEffect.CoilShut; part++)
            script.World.Map.AddEffect(part == shown ? MapEffect.CoilShow : MapEffect.CoilHide, part);
    }

    // -- The chains --

    private SimCharacter? End(int number, bool alpha) => script.World.Party.Get(script.Rolls.InLine(number, alpha));

    private static readonly ushort[] InLine = [StatusId.FirstInLine, StatusId.SecondInLine, StatusId.ThirdInLine, StatusId.FourthInLine];
    private static ushort Bonds(bool alpha) => alpha ? StatusId.BondsOfFleshAlpha : StatusId.BondsOfFleshBeta;
    private static ushort Unbreakable(bool alpha) => alpha ? StatusId.UnbreakableFleshAlpha : StatusId.UnbreakableFleshBeta;

    private void EachEnd(int number, Action<SimCharacter, bool> act)
    {
        foreach (var alpha in new[] { true, false })
            if (End(number, alpha) is { } end && end.IsAlive()) act(end, alpha);
    }

    private void HandOutBonds()
    {
        foreach (var number in M12sCoil.Places)
            EachEnd(number, (end, alpha) =>
            {
                end.AddStatus(InLine[number - 1], InLineLasts);
                end.AddStatus(Bonds(alpha), BondsLast + NextPairAfter * (number - 1));
            });
    }

    private void Mark(Chain chain) => EachEnd(chain.Number, (end, _) => end.AttachLockonVfx(LockonId.Chain));

    private void Tie(Chain chain)
    {
        EachEnd(chain.Number, (end, alpha) =>
        {
            end.RemoveStatus(Bonds(alpha));
            end.RemoveStatus(InLine[chain.Number - 1]);
            end.AddStatus(Unbreakable(alpha), FleshLasts);
            if (M12sScript.Apart(end.Position, Vector3.Zero) > InTheMiddle) chain.StartedAway.Add(end);
        });
        chain.Holds = true;
        if (End(chain.Number, alpha: true) is not { } from || End(chain.Number, alpha: false) is not { } to) return;
        chain.Length = M12sScript.Apart(from, to) + BreaksAfter;
        if (from.IsAlive() && to.IsAlive()) chain.Tether = script.World.Tether(from, to, TetherId.Flesh, FleshLasts);
    }

    // Whoever is left when the other end falls keeps it, however far they go.
    private void Watch(Chain chain)
    {
        if (!chain.Holds || End(chain.Number, alpha: true) is not { } alpha || End(chain.Number, alpha: false) is not { } beta) return;
        if (alpha.IsAlive() && beta.IsAlive())
        {
            if (M12sScript.Apart(alpha, beta) > chain.Length) Break(chain, beta);
        }
        else if (!alpha.IsAlive() && !beta.IsAlive())
        {
            chain.BothFellAt ??= script.World.Events.Elapsed;
            if (script.World.Events.Elapsed >= chain.BothFellAt + FallenHoldIt) Break(chain, beta);
        }
    }

    private void Break(Chain chain, SimCharacter beta)
    {
        chain.Holds = false;
        chain.Tether?.Despawn();
        EachEnd(chain.Number, (end, alpha) => end.RemoveStatus(Unbreakable(alpha)));
        var vessel = flesh.ElementAtOrDefault(chain.Number - 1);
        vessel?.SetPosition(new Placement(beta.Position with { Y = 0f }, beta.Rotation));
        script.World.Events.Add(BreaksShow, () =>
        {
            vessel?.PlayActionTimeline(TimelineId.VesselAppears);
            EachEnd(chain.Number, (end, alpha) => script.Helper(!alpha && CatchesPeopleWhoAreRight(chain, end) ? Actions.ChainBreaksOnOthers : Actions.ChainBreaks, end.Placement(), end.Position));
        });
        script.World.Events.Add(TowerAfterBreak, () => vessel?.Cast(Actions.ChainTower));
    }

    private Vector3 OutBy(Chain chain, bool alpha)
        => M12sCoil.Gap(script.Rolls, M12sCoil.LeavesByTurn(chain.Number)).Apply(new Vector3(0f, 0f, -1f)) * (alpha ? 1f : -1f);

    // A beta somewhere else than across from the gap, and nobody it catches would have been hit from there or by its alpha.
    private bool CatchesPeopleWhoAreRight(Chain chain, SimCharacter beta)
    {
        var (own, alphas) = (OutBy(chain, alpha: false) * BetasPlace, OutBy(chain, alpha: true) * AlphasShare);
        var caught = script.Alive.Where(m => m != beta && M12sScript.Apart(m, beta) <= BurstRadius).ToList();
        return caught.Count > 0 && M12sScript.Apart(beta.Position, own) > BarelyOff
            && caught.All(m => M12sScript.Apart(m.Position, own) > BurstRadius && M12sScript.Apart(m.Position, alphas) > BurstRadius);
    }

    private void Pulse(Chain chain, int which)
    {
        if (!chain.Holds) return;
        var middle = new Placement(Vector3.Zero, MathF.PI);
        if (which < FirstHit)
        {
            script.Helper(Actions.ChainPulses, middle);
            return;
        }
        var ends = new List<(SimCharacter End, bool Alpha)>();
        EachEnd(chain.Number, (end, alpha) => ends.Add((end, alpha)));
        var late = ends.Where(e => Vector3.Dot(e.End.Position, OutBy(chain, e.Alpha)) < (e.Alpha ? AlphasShare : BetasShare)).ToList();
        if (late.Count == 0) late = ends.Where(e => chain.StartedAway.Contains(e.End)).ToList();
        foreach (var (end, alpha) in ends)
            script.Helper(ends.Count == 2 && (late.Count == 0 || late.Contains((end, alpha))) ? Actions.ChainKills : Actions.ChainHits, middle, end);
    }

    // -- The towers --

    private void SpawnVessels()
    {
        foreach (var some in new[] { blobs, flesh })
            for (var i = 0; i < M12sCoil.Places.Count; i++)
                some.Add(script.World.SpawnEnemy(new EnemySpawnConfig(BNpcBaseId: BNpcBaseId.BloodVessel, NameId: BNpcNameId.BloodVessel, Level: Level,
                    EnemyList: EnemyListMode.Never, Visibility: SpawnVisibility.HiddenUntilShown, Engaged: false, LayoutId: LayoutId.BloodVessel)));
    }

    private void WhenResolved(ActionResolved resolved)
    {
        if (resolved.Action.ActionId == ActionId.ConstrictorHits) constrictorCaughtSomeone |= resolved.Hits.Count > 0;
        if (resolved.Action.ActionId is not (ActionId.RoilingMassAlpha or ActionId.RoilingMassBeta)) return;
        var ofBlobs = resolved.Action.ActionId == ActionId.RoilingMassAlpha;
        var tower = (ofBlobs ? blobs : flesh).IndexOf(resolved.Caster as SimEnemy) + 1;
        if (tower == 0) return;
        var at = resolved.Origin;
        // Where nobody inside can get to it, that's its beta's doing.
        var isOutside = !ofBlobs && M12sScript.Apart(at.Position, Vector3.Zero) > OutOfReach;
        var whose = isOutside ? End(tower, alpha: false) : End(M12sCoil.SoakedBy(tower), ofBlobs);
        if (resolved.Hits.Count > 0)
        {
            if (whose is not null && whose.IsAlive() && !resolved.Hits.Contains(whose)) script.Helper(ofBlobs ? Actions.BlobTowerMissed : Actions.ChainTowerMissed, at, whose);
            return;
        }
        script.World.Events.Add(EmptyAfter, () =>
        {
            script.Helper(Actions.TowerLeftEmpty, at, whose is not null && whose.IsAlive() ? whose : default(CastTarget));
        });
    }
}
