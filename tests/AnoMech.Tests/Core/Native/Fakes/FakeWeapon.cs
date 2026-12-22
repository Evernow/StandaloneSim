using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Tests;

// The player's own weapon, and the weapon packets the client got for the others' copies, as
// `weapon` rows.
internal sealed class FakeWeapon(FakeBattleCharas charas, SimTimeline timeline) : IWeapon
{
    public bool OwnDrawn { get; set; }

    public void Show(uint entityId, bool drawn, bool animate)
    {
        timeline.Add("weapon", entityId, charas.Find(entityId)?.Name ?? "", drawn ? "1" : "0", "Drawn", detail: animate ? "animated" : "");
        if (charas.Find(entityId) is { } chara) chara.WeaponDrawn = drawn;
    }
}
