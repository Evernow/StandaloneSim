using AnoMech.Core.Native.Interfaces;
using FFXIVClientStructs.FFXIV.Client.Network;

namespace AnoMech.Core.Native.Implementations;

internal sealed unsafe class Weapon : IWeapon
{
    // p1 drawn, p2 whether the character plays the motion.
    private const uint WeaponCategory = 0x00;
    private const uint NoTarget = 0xE0000000;

    public bool OwnDrawn
    {
        get
        {
            var player = BattleCharaProxy.PtrAt(-1);
            return player != null && player->Timeline.IsWeaponDrawn;
        }
    }

    public void Show(uint entityId, bool drawn, bool animate)
        => PacketDispatcher.HandleActorControlPacket(entityId, WeaponCategory, drawn ? 1u : 0, animate ? 1u : 0, 0, 0, 0, 0, 0, 0, NoTarget, false);
}
