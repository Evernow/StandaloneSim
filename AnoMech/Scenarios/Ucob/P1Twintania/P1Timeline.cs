using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;

namespace AnoMech.Scenarios.Ucob.P1Twintania;

public enum P1Kind
{
    Plummet,
    Twister,
    Fireball,
    DeathSentence,
    LiquidHell,
    Generate,
    Neurolink,
}

// One of Twintania's actions, at fight time (0 = the pull's first hit). Index counts its kind in
// fight order; Band is the HP band it falls in (0: to 74%, 1: to 44%, 2: to the push); Count is
// how many a Generate marks, or which chain of its band a Liquid Hell is.
public sealed record P1Step(float At, P1Kind Kind, int Index, int Band, int Count = 0);

// Twintania's loops, one per HP band, each giving way at the crossing (P1Pace) and the last at the
// push.
public static class P1Timeline
{
    // The slowest real push.
    public const float PushAt = 168.46f;
    public const float UntargetableAfterPush = 1.06f;
    public const float SecondBandAfterCrossing = 9.3f;
    public const float ThirdBandAfterCrossing = 9.4f;
    public const float FirstTwister = 11.43f;
    public const float SecondBandGenerate = 5.70f;
    public const float ThirdBandGenerate = 5.74f;
    public const float SecondBandPeriod = 45.88f;
    public const float ThirdBandPeriod = 48.93f;

    // From the step to the effect.
    public const float FireballLandsAfterMarkFirstBand = 5.26f;
    public const float FireballLandsAfterMarkThirdBand = 7.07f;
    public const float GenerateCastAfterMark = 0.09f;
    public const float GenerateResolvesAfterCast = 2.98f;
    public const float OrbSetsOffAfterResolve = 1.25f;
    public const float OrbBurstsUnmetAfterResolve = 10f;
    public const float OrbSpeed = 5f;
    public const float TwisterResolvesAfterCast = 1.97f;
    // The bar's end, where the sim snapshots: the ActionEffect follows 0.3s later.
    public const float TwisterSnapshotAfterCast = TwisterResolvesAfterCast - 0.27f;
    public const float TwistersShowAfterResolve = 0.39f;
    public const float TwistersStand = 5.75f;
    public const float DeathSentenceLandsAfterCast = 3.97f;
    // The soonest she attacks again after one lands.
    public const float AttacksAfterDeathSentence = 1f;
    public const float LiquidHellInterval = 1.16f;
    public const int LiquidHellDrops = 5;
    public const int FireballStackSize = 5;
    public const float LinkAfterTimeline = 1.3f;
    public const float HerStatusAfterLink = 1.07f;
    public const float SlashingResistanceDownSeconds = 34f;

    public static float FireballLandsAfterMark(int band) => band == 2 ? FireballLandsAfterMarkThirdBand : FireballLandsAfterMarkFirstBand;

    internal static readonly LimitGaugeFills LimitGauge = new(0f, 0f, [(16.23f, 7500f)]);

    // Time before the pull for everyone to get to their spots.
    public const float OpeningLead = 3f;
    // The track starts at the wipe's reset, about this long before the pull.
    public const float MusicBeforePull = 21f;

    public static IReadOnlyList<P1Step> Build(P1Pace pace)
    {
        var raw = new List<(float At, P1Kind Kind, int Band, int Count)>();
        void Add(float at, P1Kind kind, int band, float cutoff, int count = 0)
        {
            if (at < cutoff) raw.Add((at, kind, band, count));
        }

        var seventyFour = pace.SeventyFour;
        Add(7.27f, P1Kind.Plummet, 0, seventyFour);
        Add(11.34f, P1Kind.Fireball, 0, seventyFour);
        Add(FirstTwister, P1Kind.Twister, 0, seventyFour);
        Add(20.68f, P1Kind.DeathSentence, 0, seventyFour);
        Add(27.79f, P1Kind.Plummet, 0, seventyFour);
        Add(30.74f, P1Kind.Fireball, 0, seventyFour);
        Add(30.95f, P1Kind.Twister, 0, seventyFour);
        raw.Add((seventyFour, P1Kind.Neurolink, 0, 0));

        var fortyFour = pace.FortyFour;
        var chain = 0;
        for (var start = seventyFour + SecondBandAfterCrossing; start < fortyFour; start += SecondBandPeriod)
        {
            Add(start, P1Kind.LiquidHell, 1, fortyFour, chain++);
            Add(start + SecondBandGenerate, P1Kind.Generate, 1, fortyFour, 1);
            Add(start + 12.16f, P1Kind.LiquidHell, 1, fortyFour, chain++);
            Add(start + 20.0f, P1Kind.DeathSentence, 1, fortyFour);
            Add(start + 28.21f, P1Kind.Generate, 1, fortyFour, 1);
            Add(start + 32.34f, P1Kind.Twister, 1, fortyFour);
            Add(start + 40.48f, P1Kind.Plummet, 1, fortyFour);
        }
        raw.Add((fortyFour, P1Kind.Neurolink, 1, 0));

        chain = 0;
        for (var start = fortyFour + ThirdBandAfterCrossing; start < PushAt; start += ThirdBandPeriod)
        {
            Add(start, P1Kind.LiquidHell, 2, PushAt, chain++);
            Add(start + ThirdBandGenerate, P1Kind.Generate, 2, PushAt, 2);
            Add(start + 11.94f, P1Kind.Fireball, 2, PushAt);
            Add(start + 12.15f, P1Kind.LiquidHell, 2, PushAt, chain++);
            Add(start + 24.13f, P1Kind.DeathSentence, 2, PushAt);
            Add(start + 31.26f, P1Kind.Plummet, 2, PushAt);
            Add(start + 35.25f, P1Kind.Generate, 2, PushAt, 2);
            Add(start + 39.50f, P1Kind.Twister, 2, PushAt);
            Add(start + 46.66f, P1Kind.Plummet, 2, PushAt);
        }
        raw.Add((PushAt + UntargetableAfterPush, P1Kind.Neurolink, 2, 0));

        var counts = new Dictionary<P1Kind, int>();
        return raw.OrderBy(s => s.At).Select(s =>
        {
            var index = counts.GetValueOrDefault(s.Kind);
            counts[s.Kind] = index + 1;
            return new P1Step(s.At, s.Kind, index, s.Band, s.Count);
        }).ToList();
    }

    // The band Twintania is in at fight time `t`.
    public static int BandAt(P1Pace pace, float t) => t < pace.SeventyFour ? 0 : t < pace.FortyFour ? 1 : 2;

    // Shown HP: straight down each band to the next crossing, 1 HP at the push.
    public static float HpAt(P1Pace pace, float t)
    {
        if (t <= 0f) return 1f;
        if (t < pace.SeventyFour) return 1f - 0.26f * t / pace.SeventyFour;
        if (t < pace.FortyFour) return 0.74f - 0.30f * (t - pace.SeventyFour) / (pace.FortyFour - pace.SeventyFour);
        if (t < PushAt) return 0.44f - 0.44f * (t - pace.FortyFour) / (PushAt - pace.FortyFour);
        return 0f;
    }

    // Each Death Sentence leaves its tank weak to her next attacks, so the tanks trade after every one.
    public static readonly IReadOnlyList<TankStretch> Tanks = [new("Death Sentence") { Takes = "takes the first one" }];

    // The pull's first Fireball is taken without the tanks and this healer, for the limit break.
    public static readonly UcobDuty FireballHealer = new("Healer out of the first Fireball:", PartyRole.RegenHealer, PartyRole.ShieldHealer);
}
