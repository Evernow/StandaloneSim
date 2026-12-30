using System.Globalization;
using System.Numerics;

namespace AnoMech.Tests;

// Where the client draws an actor on the ground: it walks to each packet's place at the packet's own speed. The fakes glide
// every packet over the same second instead, which hides one sent with the wrong speed.
internal sealed class WalkedModel(FakeBattleCharas actors, uint entityId)
{
    private readonly string actor = entityId.ToString("X8");
    private int read;
    private Vector2 target;
    private float speed;

    public Vector2 At { get; private set; }
    public float Facing { get; private set; }

    public void Frame(float seconds)
    {
        for (; read < actors.Timeline.Rows.Count; read++)
        {
            var row = actors.Timeline.Rows[read];
            if (row["actor"] != actor || row["kind"] is not ("spawn" or "set_pos" or "move")) continue;
            target = new Vector2(Number(row["x"]), Number(row["z"]));
            Facing = Number(row["rot"]);
            if (row["kind"] == "move") speed = Number(row["detail"].Split("speed=")[1]);
            else At = target;
        }
        var way = target - At;
        var step = speed * seconds;
        At = way.Length() <= step ? target : At + Vector2.Normalize(way) * step;
    }

    private static float Number(string text) => float.Parse(text, CultureInfo.InvariantCulture);
}
