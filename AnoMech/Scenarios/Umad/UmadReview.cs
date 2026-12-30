using System.Numerics;
using AnoMech.Core.Game.Review;

namespace AnoMech.Scenarios.Umad;

// What more than one of the fight's reviews uses.
public abstract class UmadReview(Pull pull) : MechanicReview(pull)
{
    protected static Vector2 Flat(Vector3 at) => new(at.X, at.Z);

    protected static string Clockwise(bool clockwise) => clockwise ? "clockwise" : "counterclockwise";
}
