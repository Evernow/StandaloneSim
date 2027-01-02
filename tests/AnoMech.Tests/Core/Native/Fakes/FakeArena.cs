namespace AnoMech.Tests;

// What the client goes on showing of the arena whatever run is on: only the zone's next load clears
// it. Nothing here knows a run from the time between two.
internal sealed class FakeArena(Func<float> clock, Func<bool> hasLoaded)
{
    public const string Director = "director";

    // By territory, the pieces known to load in a look a run can also set, named as it would set it: a
    // run that finds one of them that way needn't.
    private static readonly Dictionary<uint, IEnumerable<(string Piece, string State)>> LoadsAs = new()
    {
        [777] = [(Director, "0x40")],
        [887] = Enumerable.Range(0x7C5C3E, 8).Select(clock => (Piece((uint)clock), "4")),
    };

    // UNVERIFIED what the client draws of the first two; the server sets them again at each start. The third is
    // UCoB's gauge, on screen until the server takes it away.
    private static readonly HashSet<uint> LastingUpdates = [0x8000000D, 0x80000028, 0x8000000C];

    private SortedDictionary<string, string> look = [];
    private byte directorValue;
    private bool? directorFindsItsPieces;

    // By piece: the weather, each map effect slot, each layout piece bound to an EObj, what the
    // director draws and the state its updates set. A piece nothing has touched since the load is only
    // in it when how it loads is known.
    public IReadOnlyDictionary<string, string> Look => look;

    // Each look it has had, from when.
    public List<(float At, IReadOnlyDictionary<string, string> Look)> History { get; } = [];

    public static string Piece(uint gimmickId) => $"piece 0x{gimmickId:X}";

    public void Load(uint territoryId)
    {
        directorValue = 0;
        directorFindsItsPieces = null;
        look = new SortedDictionary<string, string>(LoadsAs.GetValueOrDefault(territoryId, []).ToDictionary());
        History.Add((clock(), look));
    }

    public void SetWeather(byte weatherId) => Show([("weather", weatherId.ToString())]);

    // The low half is the state it rests in, the high half only what it plays on the way.
    public void SetMapEffect(byte slot, uint packetFlags) => Show([(Slot(slot), $"{packetFlags & 0xFFFF}")]);

    public void SetMapEffects(ReadOnlySpan<ushort> states)
        => Show(states.ToArray().Select((state, slot) => (Slot(slot), state.ToString())).ToList());

    // Each bit newly set plays its look over the last one; clearing a bit plays nothing. The first
    // value looks the pieces up, and one that finds none, the zone still loading, is never made up for.
    public void SetDirectorValue(byte value)
    {
        directorFindsItsPieces ??= hasLoaded();
        var played = (byte)(value & ~directorValue);
        directorValue = value;
        if (played != 0 && directorFindsItsPieces.Value) Show([(Director, $"0x{played:X2}")]);
    }

    public void Update(uint category, params ReadOnlySpan<uint> values)
    {
        if (LastingUpdates.Contains(category)) Show([($"director update 0x{category:X}", string.Join(",", values.ToArray()))]);
    }

    // Spawned at 0 it leaves the piece as it is, and so does its despawn. The client takes about a
    // second to bind the two, and shows the state only then.
    public void SetPiece(uint gimmickId, uint state)
    {
        if (gimmickId != 0 && state != 0) Show([(Piece(gimmickId), state.ToString())]);
    }

    private static string Slot(int slot) => $"map effect {slot}";

    private void Show(IReadOnlyList<(string Piece, string State)> changes)
    {
        if (changes.All(c => look.GetValueOrDefault(c.Piece) == c.State)) return;
        look = new SortedDictionary<string, string>(look);
        foreach (var (piece, state) in changes) look[piece] = state;
        History.Add((clock(), look));
    }

    // Null when they show the same.
    public static string? Difference(IReadOnlyDictionary<string, string> actual, IReadOnlyDictionary<string, string> expected)
    {
        var differing = actual.Keys.Union(expected.Keys).Order()
            .Where(piece => actual.GetValueOrDefault(piece) != expected.GetValueOrDefault(piece))
            .Select(piece => $"{piece} shows {actual.GetValueOrDefault(piece, "what it loaded with")}, not {expected.GetValueOrDefault(piece, "what it loaded with")}")
            .ToList();
        return differing.Count == 0 ? null : string.Join("; ", differing);
    }
}
