using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Tests;

// The client's music scene and our player, down to what comes out of the speakers. The client reads
// the scene once a frame, so a reset and a set in one frame change nothing, and a track that ran out
// still counts as playing.
internal sealed class FakeMusicOutput : IMusicOutput
{
    // The zone's own music, back once the scene is handed back.
    public const ushort ZoneMusic = 0;
    private const ushort NullTrack = 1;

    // Every track's length and loop.
    public float TrackSeconds { get; set; } = 240f;
    public bool TracksLoop { get; set; } = true;
    public float Volume { get; set; } = 1f;
    // No sound device for our player, or none of its dlls.
    public bool PlayerFails { get; set; }

    private readonly List<Player> players = [];
    private ushort scene = ZoneMusic;
    private ushort playing = ZoneMusic;
    private float position;

    public bool SceneExists => true;
    public float ChangeFadeOutSeconds => 3.5f;
    public float ChangeStartsAfterSeconds => 1.5f;
    public void SetScene(ushort bgmId) => scene = bgmId;
    public void ResetScene() => scene = ZoneMusic;

    public IMusicPlayer StartPlayer(ushort bgmId, float secondsIn, bool once)
    {
        var player = new Player(bgmId, secondsIn, once, this);
        players.Add(player);
        return player;
    }

    // What is sounding now, each track with how far into it it is.
    public IReadOnlyList<(ushort Track, float At)> Heard
    {
        get
        {
            var heard = players.Where(p => p.Audible).Select(p => (p.Track, Wrapped(p.Position))).ToList();
            var ranOut = playing != ZoneMusic && !TracksLoop && position >= TrackSeconds;
            if (Volume > 0f && playing != NullTrack && !ranOut) heard.Add((playing, Wrapped(position)));
            return heard;
        }
    }

    // Tracks loop back to their top here, whatever the outputs.
    public float Wrapped(float seconds) => seconds % TrackSeconds;

    public void Tick(float deltaSeconds)
    {
        if (scene != playing) (playing, position) = (scene, 0f);
        else position += deltaSeconds;
        foreach (var player in players) player.Tick(deltaSeconds);
    }

    // MusicPlayerTests has the real one's loop.
    private sealed class Player(ushort track, float secondsIn, bool once, FakeMusicOutput output) : IMusicPlayer
    {
        private float? fadeLeft;

        public ushort Track => track;
        public float Position { get; private set; } = secondsIn;
        public float Volume { get; set; } = output.Volume;
        public double PositionSeconds => Position;
        public bool Failed => output.PlayerFails;
        public bool Sounding => !Failed && Position >= 0f && (output.TracksLoop || !once || Position < output.TrackSeconds);
        public bool FadedOut => fadeLeft <= 0f;
        public bool Audible => Sounding && Volume > 0f && !FadedOut;

        public void FadeOut(float seconds) => fadeLeft = seconds;

        public void Tick(float deltaSeconds)
        {
            Position += deltaSeconds;
            fadeLeft -= deltaSeconds;
        }

        public void Dispose() => output.players.Remove(this);
    }
}
