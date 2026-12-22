namespace AnoMech.Core.Native.Interfaces;

// The local player's weapon, drawn or sheathed, and another player's shown on their copy as the
// server shows it.
public interface IWeapon
{
    bool OwnDrawn { get; }

    // ActorControl 0x00 on the copy. Animate: they draw or sheathe it now; without, they already had.
    void Show(uint entityId, bool drawn, bool animate);
}
