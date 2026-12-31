using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game;

namespace AnoMech.Scenarios.M12s;

// The first phase's floor and the second's stage each have marks of their own.
internal static class M12sWaymarks
{
    public const string ToxicFriends = "Toxic Friends", SecondPhase = "M12 P2", ToxicFriendsSecondPhase = "Toxic Friends P2", Banana = "Banana P2", Game8 = "Game8 P1", Game8SecondPhase = "Game8 P2";

    public static IReadOnlyList<WaymarkLayout> All { get; } =
    [
        new(ToxicFriends,
        [
            new(WaymarkSlot.A, new Vector3(-0.02f, 0f, -12.41f)),
            new(WaymarkSlot.B, new Vector3(12.41f, 0f, -0.09f)),
            new(WaymarkSlot.C, new Vector3(0.01f, 0f, 12.34f)),
            new(WaymarkSlot.D, new Vector3(-12.25f, 0f, 0.02f)),
            new(WaymarkSlot.One, new Vector3(-15.9f, 0f, -12.41f)),
            new(WaymarkSlot.Two, new Vector3(15.84f, 0f, -12.46f)),
            new(WaymarkSlot.Three, new Vector3(15.92f, 0f, 12.35f)),
            new(WaymarkSlot.Four, new Vector3(-15.92f, 0f, 12.37f)),
        ]),
        new(SecondPhase,
        [
            new(WaymarkSlot.A, new Vector3(-0.14f, 0f, -13.59f)),
            new(WaymarkSlot.B, new Vector3(13.71f, 0f, -0.02f)),
            new(WaymarkSlot.C, new Vector3(0.04f, 0f, 13.55f)),
            new(WaymarkSlot.D, new Vector3(-13.63f, 0f, 0.03f)),
            new(WaymarkSlot.One, new Vector3(0.1f, 0f, -8.63f)),
            new(WaymarkSlot.Two, new Vector3(8.28f, 0f, 0.02f)),
            new(WaymarkSlot.Three, new Vector3(0f, 0f, 8.25f)),
            new(WaymarkSlot.Four, new Vector3(-8.22f, 0f, 0.05f)),
        ]),
        new(ToxicFriendsSecondPhase,
        [
            new(WaymarkSlot.A, new Vector3(0f, 0f, -13.65f)),
            new(WaymarkSlot.B, new Vector3(13.65f, 0f, 0f)),
            new(WaymarkSlot.C, new Vector3(0f, 0f, 13.65f)),
            new(WaymarkSlot.D, new Vector3(-13.65f, 0f, 0f)),
            new(WaymarkSlot.One, new Vector3(9.65f, 0f, -9.65f)),
            new(WaymarkSlot.Two, new Vector3(9.65f, 0f, 9.65f)),
            new(WaymarkSlot.Three, new Vector3(-9.65f, 0f, 9.65f)),
            new(WaymarkSlot.Four, new Vector3(-9.65f, 0f, -9.65f)),
        ]),
        new(Banana,
        [
            new(WaymarkSlot.A, new Vector3(0f, 0f, -10f)),
            new(WaymarkSlot.B, new Vector3(10f, 0f, 0f)),
            new(WaymarkSlot.C, new Vector3(0f, 0f, 10f)),
            new(WaymarkSlot.D, new Vector3(-10f, 0f, 0f)),
            new(WaymarkSlot.One, new Vector3(6.17f, 0f, -6.17f)),
            new(WaymarkSlot.Two, new Vector3(6.17f, 0f, 6.17f)),
            new(WaymarkSlot.Three, new Vector3(-6.17f, 0f, 6.17f)),
            new(WaymarkSlot.Four, new Vector3(-6.17f, 0f, -6.17f)),
        ]),
        new(Game8,
        [
            new(WaymarkSlot.A, new Vector3(0f, 0f, -9f)),
            new(WaymarkSlot.B, new Vector3(9f, 0f, 0f)),
            new(WaymarkSlot.C, new Vector3(0f, 0f, 9f)),
            new(WaymarkSlot.D, new Vector3(-9f, 0f, 0f)),
            new(WaymarkSlot.One, new Vector3(-10.6f, 0f, -5.3f)),
            new(WaymarkSlot.Two, new Vector3(10.6f, 0f, -5.3f)),
            new(WaymarkSlot.Three, new Vector3(10.6f, 0f, 5.3f)),
            new(WaymarkSlot.Four, new Vector3(-10.6f, 0f, 5.3f)),
        ]),
        new(Game8SecondPhase,
        [
            new(WaymarkSlot.A, new Vector3(0f, 0f, -13.61f)),
            new(WaymarkSlot.B, new Vector3(13.61f, 0f, 0f)),
            new(WaymarkSlot.C, new Vector3(0f, 0f, 13.61f)),
            new(WaymarkSlot.D, new Vector3(-13.61f, 0f, 0f)),
            new(WaymarkSlot.One, new Vector3(-8.17f, 0f, -8.17f)),
            new(WaymarkSlot.Two, new Vector3(8.17f, 0f, -8.17f)),
            new(WaymarkSlot.Three, new Vector3(8.17f, 0f, 8.17f)),
            new(WaymarkSlot.Four, new Vector3(-8.17f, 0f, 8.17f)),
        ]),
    ];
}
