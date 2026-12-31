using AnoMech.Core.Native.Implementations;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game.Network;

namespace AnoMech.Tests;

// The look a spawn packet gives an NPC that wears a player's.
public unsafe class SpawnAppearanceTests
{
    private const uint Visible = 0x4000B, HatHidden = 0x40, Visor = 0x800;

    private static CommonSpawnData Written(AppearanceExtras? extras)
    {
        var common = new CommonSpawnData { DisplayFlags = Visible };
        BattleCharas.WriteAppearance(&common, new NpcAppearance(Equipment: [0x0701010E], Extras: extras));
        return common;
    }

    [Test]
    public void ItHasTheSecondDyesTheGlassesAndTheHelmetAsWorn()
    {
        var common = Written(new AppearanceExtras([1, 2, 3, 4, 5, 6, 7, 8, 9, 10], [11, 12], HatHidden: true, VisorToggled: true));
        Assert.Multiple(() =>
        {
            Assert.That(common.EquipmentModelIds[0].Stain, Is.EqualTo(7));
            Assert.That(common.ModelStain2Ids.ToArray(), Is.EqualTo(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 }));
            Assert.That(common.GlassesIds.ToArray(), Is.EqualTo(new ushort[] { 11, 12 }));
            Assert.That(common.DisplayFlags, Is.EqualTo(Visible | HatHidden | Visor));
        });
    }

    [Test]
    public void WithoutThemItHasNone()
    {
        var common = Written(null);
        Assert.Multiple(() =>
        {
            Assert.That(common.ModelStain2Ids.ToArray(), Is.All.Zero);
            Assert.That(common.GlassesIds.ToArray(), Is.All.Zero);
            Assert.That(common.DisplayFlags, Is.EqualTo(Visible));
        });
    }
}
