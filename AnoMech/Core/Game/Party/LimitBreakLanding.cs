using System.Numerics;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.Game.Party;

// Where a limit break was aimed as it landed, scenario-local: from its user toward the character it
// was used on, else the way the user faced. Location is an area-targeted one's ground point.
public readonly record struct LimitBreakAim(Vector3 Origin, float Heading, Vector3? Location);

// A limit break as it lands, whoever used it: this client's player, a bot, or on the host another
// player. Level 1-3.
public sealed record LimitBreakLanding(SimCharacter User, PartyRole Role, uint ActionId, int Level, LimitBreakAim Aim);
