using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Map;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;

namespace AnoMech.Tests;

// A zone nothing runs in, for what reads a zone's seat order.
internal sealed class FakeZone : IZone
{
    public string Name => "Fake zone";
    public uint TerritoryId => 0;
    public Vector3 Origin => Vector3.Zero;
    public IReadOnlyList<WaymarkLayout> WaymarkPresets { get; } = [new WaymarkLayout("None", [])];
    public EntranceBarrier EntranceBarrier => default;
    public DutyInitData DutyInitData => throw new NotSupportedException("Nothing runs in this zone.");
    public IReadOnlyList<PartyRole> SeatOrder { get; init; } = PerRole.All;
}
