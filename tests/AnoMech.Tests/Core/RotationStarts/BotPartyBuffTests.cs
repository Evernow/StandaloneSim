using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Fru.P3Apocalypse;

namespace AnoMech.Tests;

// The bots' raid buffs in a run: on everyone they reach, when real parties have them.
public class BotPartyBuffTests
{
    private const uint BattleLitany = 3557, Brotherhood = 7396, BattleVoice = 118, RadiantFinale = 25785, ChainStratagem = 7436;
    private const ushort Litany = 786, Meditative = 1185, Voice = 141, Finale = 2964, Chain = 1221;
    private const float Lasts = 20f, Slack = 1.5f;

    private static readonly Dictionary<uint, float> Times = new()
    {
        [BattleLitany] = -8f, [Brotherhood] = 5f, [BattleVoice] = 12f, [RadiantFinale] = -21f, [ChainStratagem] = -110f,
    };

    private sealed record Seen(List<(float From, float To)> Spans, HashSet<string> Who);

    private static Dictionary<ushort, Seen> Play(RunRotation? rotation, float until = 60f, bool ownActions = true)
    {
        var seen = new Dictionary<ushort, Seen>();
        var up = new Dictionary<ushort, float>();
        ScenarioRun.Execute(typeof(FruP3ApocalypseScenario), 0, seed: 1, new ScenarioRunOptions
        {
            Rotation = rotation, UserActionsEnabled = ownActions, PlayerRole = PartyRole.CasterDps, GodMode = true, WriteArtifactsOnFailure = false, StopAt = until,
            Probe = probe =>
            {
                if (probe.Time > until) return;
                foreach (var status in (ushort[])[Litany, Meditative, Voice, Finale, Chain])
                {
                    var on = probe.World.Party.ActiveMembers().Cast<SimCharacter>().Concat(probe.World.Children.OfType<SimEnemy>())
                        .Where(c => c.Proxy?.FindStatus(status) is not null).ToList();
                    if (on.Count > 0 && !up.ContainsKey(status)) up[status] = probe.Time;
                    if (on.Count == 0 && up.Remove(status, out var from)) Of(status).Spans.Add((from, probe.Time));
                    foreach (var who in on) Of(status).Who.Add(who is SimEnemy ? "boss" : ((ISimPartyMember)who).Role.ToString());
                }
            },
        });
        foreach (var (status, from) in up) Of(status).Spans.Add((from, until));
        return seen;

        Seen Of(ushort status) => seen.TryGetValue(status, out var s) ? s : seen[status] = new([], []);
    }

    [Test]
    public void TheBotsUseThemWhenRealPartiesDo()
    {
        var seen = Play(new RunRotation(null, Times));
        var party = Enum.GetValues<PartyRole>().Select(r => r.ToString()).ToList();
        Assert.Multiple(() =>
        {
            Span(Litany, 0f, Lasts - 8f, party);
            Span(Meditative, 5f, 5f + Lasts, party);
            Span(Voice, 12f, 12f + Lasts, party);
            Assert.That(seen.ContainsKey(Finale), Is.False, "one that had run out before the start");
            Span(Chain, 10f, 10f + Lasts, ["boss"]);
        });

        void Span(ushort status, float from, float to, List<string> who)
        {
            if (!seen.TryGetValue(status, out var s))
            {
                Assert.Fail($"status {status} never came");
                return;
            }
            Assert.That(s.Spans, Has.Count.EqualTo(1), $"status {status}: {string.Join(", ", s.Spans)}");
            Assert.That(s.Spans[0].From, Is.EqualTo(from).Within(Slack), $"status {status} begins");
            Assert.That(s.Spans[0].To, Is.EqualTo(to).Within(Slack), $"status {status} ends");
            Assert.That(s.Who, Is.EquivalentTo(who), $"status {status} is on");
        }
    }

    [Test]
    public void NoneComeOnAFreshPullOrWithTheSwitchOffOrWithoutOwnActions()
    {
        Assert.That(Play(new RunRotation(null, Times), 30f, ownActions: false), Is.Empty);
        Assert.That(Play(null, 30f), Is.Empty);
        Assert.That(Play(new RunRotation(EveryUsualStart.Of(JobId.Samurai).First().Start, null), 30f), Is.Empty);
    }
}
