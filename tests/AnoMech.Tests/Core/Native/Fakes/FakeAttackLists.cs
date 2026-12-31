using System.Globalization;
using AnoMech.Core.Scenarios;

namespace AnoMech.Tests;

// The enemies' attacks a client has loaded before they're used. As in the real one, a zone brings the list its
// TerritoryType names, the server puts another beside it or in its place, and leaving takes both away.
internal sealed class FakeAttackLists
{
    private const string AnAction = "3";

    // Resident sheet: each row's attacks.
    private static readonly Lazy<IReadOnlyDictionary<uint, IReadOnlySet<uint>>> Sheet = new(() =>
    {
        using var lines = File.ReadLines(Path.Combine(AppContext.BaseDirectory, "datamining", "Resident.csv")).GetEnumerator();
        lines.MoveNext();
        var columns = lines.Current.Split(',');
        var (id, type) = (Array.IndexOf(columns, "Model"), Array.IndexOf(columns, "Unknown1"));
        var rows = new Dictionary<uint, IReadOnlySet<uint>>();
        while (lines.MoveNext())
        {
            var fields = lines.Current.Split(',');
            if (fields[type] != AnAction) continue;
            var row = uint.Parse(fields[0].AsSpan(0, fields[0].IndexOf('.')), CultureInfo.InvariantCulture);
            if (!rows.TryGetValue(row, out var attacks)) rows[row] = attacks = new HashSet<uint>();
            ((HashSet<uint>)attacks).Add(uint.Parse(fields[id], CultureInfo.InvariantCulture));
        }
        return rows;
    });

    private uint zones, phases;

    public static IReadOnlyDictionary<uint, IReadOnlySet<uint>> All => Sheet.Value;

    public string Loaded => $"{zones} and {phases}";

    public bool Holds(uint attack) => new[] { zones, phases }.Any(row => All.TryGetValue(row, out var attacks) && attacks.Contains(attack));

    public void Enter(uint territory) => (zones, phases) = (DataminingGameData.ZonesAttackList(territory), 0);
    public void Leave() => (zones, phases) = (0, 0);

    public void Told(uint category, uint row)
    {
        if (category == AttackList.BesideTheZones) phases = row;
        else if (category == AttackList.InPlaceOfTheZones) zones = row;
    }
}
