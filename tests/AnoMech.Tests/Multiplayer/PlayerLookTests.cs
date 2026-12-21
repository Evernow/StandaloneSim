using AnoMech.Core.Game.Party;
using AnoMech.Scenarios.Umad.P3BlackHole;

namespace AnoMech.Tests;

// Each player's copy, on every other client, wears that player's own character: race, face, gear,
// glamour, both dyes, weapons, glasses and the hat, weapon and visor toggles. A host and two
// peers, each in a look of their own.
public class PlayerLookTests
{
    private static readonly PlayerSeat Host = new(PartyRole.MeleeDpsA);
    private static readonly PlayerSeat[] Peers = [new(PartyRole.MainTank), new(PartyRole.CasterDps)];

    // The host's Stop, once every copy stands in the zone.
    private const double StopAt = 3;

    // An Au Ra, a Roegadyn and a Miqo'te: none the seats' stand-in Lalafell.
    private static readonly Dictionary<PartyRole, PlayerLook> Looks = new()
    {
        [PartyRole.MeleeDpsA] = Look(race: 6, tribe: 12, sex: 1, face: 3, weapon: 0x0011_0000_0001_0899, firstGear: 0x0005_1101_2710, hatHidden: true),
        [PartyRole.MainTank] = Look(race: 5, tribe: 10, sex: 0, face: 2, weapon: 0x2200_0001_0002_0130, firstGear: 0x0000_3302_1F40, visor: true),
        [PartyRole.CasterDps] = Look(race: 4, tribe: 7, sex: 1, face: 4, weapon: 0x0000_0001_0003_0B54, firstGear: 0x0009_0001_1388, weaponHidden: true),
    };

    // One the Peer1 player changes into in the lobby, after joining.
    private static readonly PlayerLook Changed = Look(race: 8, tribe: 15, sex: 1, face: 1, weapon: 0x0000_0001_0004_0BB8, firstGear: 0x0001_0101_0FA0);

    [Test]
    public void EveryClientShowsEachPlayerInTheirOwnLook()
    {
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, Peers,
            configure: client => client.Fake.BattleCharas.LocalPlayerLook = Looks[client.Seat],
            inputs: [(StopAt, 0, client => client.Game.Reset())]);
        Assert.That(run.Failure, Is.Null);
        AssertWorn(run, Worn());
    }

    [Test]
    public void ALookChangedInTheLobbyIsTheOneTheOthersSee()
    {
        var changed = false;
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, Peers,
            configure: client => client.Fake.BattleCharas.LocalPlayerLook = Looks[client.Seat],
            beforeFrame: client =>
            {
                if (changed || client.Seat != Peers[0].Role || client.Multiplayer.MyClaimedRole == null) return;
                client.Fake.BattleCharas.LocalPlayerLook = Changed;
                changed = true;
            },
            inputs: [(StopAt, 0, client => client.Game.Reset())]);
        Assert.That(run.Failure, Is.Null);
        AssertWorn(run, Worn((Peers[0].Role, Changed)));
    }

    // A look no player's character can have, from a client of another build, leaves that player's
    // copy in its seat's stand-in look, and everyone else's as they are.
    [Test]
    public void ALookNoCharacterCanHaveLeavesTheStandIn()
    {
        var broken = Looks[Peers[1].Role] with { Customize = new byte[PlayerLook.CustomizeBytes] };
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, Peers,
            configure: client => client.Fake.BattleCharas.LocalPlayerLook = client.Seat == Peers[1].Role ? broken : Looks[client.Seat],
            inputs: [(StopAt, 0, client => client.Game.Reset())]);
        Assert.That(run.Failure, Is.Null);
        AssertWorn(run, Worn((Peers[1].Role, null)));
    }

    // Each player's own look, but for these.
    private static Dictionary<PartyRole, PlayerLook?> Worn(params (PartyRole Seat, PlayerLook? Look)[] except)
    {
        var worn = Looks.ToDictionary(l => l.Key, l => (PlayerLook?)l.Value);
        foreach (var (seat, look) in except) worn[seat] = look;
        return worn;
    }

    // null: the seat's stand-in look.
    private static void AssertWorn(MultiplayerRun run, IReadOnlyDictionary<PartyRole, PlayerLook?> looks)
    {
        var problems = new List<string>();
        foreach (var viewer in run.Peers.Prepend(run.Host))
        foreach (var (seat, look) in looks.Where(l => l.Key != viewer.Seat))
        {
            var who = $"{viewer.Name}'s copy of {seat}";
            if (viewer.Game.World.Party.Get(seat) is not { EntityId: not 0 } member || viewer.Fake.BattleCharas.Find(member.EntityId) is not { } copy)
            {
                problems.Add($"{who} isn't there");
                continue;
            }
            TestContext.Out.WriteLine($"{who} wears {Describe(copy.Look)}");
            if (look is null && copy.Look is not null) problems.Add($"{who} wears {Describe(copy.Look)}, not the stand-in");
            else if (look is not null && !look.Equals(copy.Look)) problems.Add($"{who} wears {Describe(copy.Look)}, not {Describe(look)}");
        }
        Assert.That(problems, Is.Empty, string.Join(Environment.NewLine, problems));
    }

    private static string Describe(PlayerLook? look) => look is null
        ? "the stand-in look"
        : $"customize {Convert.ToHexString(look.Customize)}, weapons 0x{look.MainHand:X}/0x{look.OffHand:X}, gear {string.Join(",", look.Equipment.Select(e => $"0x{e:X}"))}, "
          + $"glasses {look.Glasses[0]}/{look.Glasses[1]}, hat hidden {look.HatHidden}, weapon hidden {look.WeaponHidden}, visor {look.VisorToggled}";

    private static PlayerLook Look(byte race, byte tribe, byte sex, byte face, ulong weapon, ulong firstGear,
        bool hatHidden = false, bool weaponHidden = false, bool visor = false)
    {
        var customize = new byte[PlayerLook.CustomizeBytes];
        customize[0] = race;
        customize[1] = sex;
        customize[2] = 1;
        customize[3] = 50;
        customize[4] = tribe;
        customize[5] = face;
        customize[6] = (byte)(face + 10);
        var gear = Enumerable.Range(0, PlayerLook.EquipmentSlots).Select(i => firstGear + (ulong)i).ToArray();
        return new PlayerLook(customize, weapon, weapon + 0x10000, gear, [(ushort)face, 0], hatHidden, weaponHidden, visor);
    }
}
