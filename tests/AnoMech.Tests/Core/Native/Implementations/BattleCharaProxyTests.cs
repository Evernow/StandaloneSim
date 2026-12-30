using AnoMech.Core.Native.Implementations;
using FFXIVClientStructs.FFXIV.Client.Graphics.Render;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;

namespace AnoMech.Tests;

public unsafe class BattleCharaProxyTests
{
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
