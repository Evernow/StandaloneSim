namespace AnoMech.Core.Native.Interfaces;

// The client's own count of the time since the player's last input in a duty. It warns in chat as
// the count nears its limit, and at the limit asks the server to expel the player.
public interface IInactivityTimer
{
    void Reset();
}
