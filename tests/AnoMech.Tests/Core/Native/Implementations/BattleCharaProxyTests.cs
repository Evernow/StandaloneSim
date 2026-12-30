using AnoMech.Core.Native.Implementations;
using FFXIVClientStructs.FFXIV.Client.Graphics.Render;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;

namespace AnoMech.Tests;

public unsafe class BattleCharaProxyTests
{
    // 8: what the client adds while its main camera has the body in view.
    [TestCase(1, true)]
    [TestCase(1 | 8, true)]
    [TestCase(8, false)]
    [TestCase(0, false)]
    public void ABodyOutOfTheCamerasViewIsStillSwitchedOn(byte flags, bool on)
    {
        var body = default(DrawObject);
        body.Flags = flags;
        Assert.That(BattleCharaProxy.IsSwitchedOn(&body), Is.EqualTo(on));
    }

    // Both as the client leaves them: a body that is all there has no slot marked as loaded, and one
    // still on its way has.
    [TestCase(true, 0u)]
    [TestCase(false, 0x80000001u)]
    public void ABodyIsThereOnceItHasAPartWhateverTheClientMarksAsLoaded(bool there, uint marked)
    {
        var part = default(Model);
        var parts = stackalloc Model*[3];
        parts[2] = there ? &part : null;
        var body = default(CharacterBase);
        body.SlotCount = 3;
        body.Models = parts;
        body.HasModelInSlotLoaded = marked;
        Assert.That(BattleCharaProxy.HasAnyPart(&body), Is.EqualTo(there));
    }

    [Test]
    public void ABodyWithNoPlaceForPartsYetIsNotThere()
    {
        var body = default(CharacterBase);
        body.SlotCount = 3;
        Assert.That(BattleCharaProxy.HasAnyPart(&body), Is.False);
    }
}
