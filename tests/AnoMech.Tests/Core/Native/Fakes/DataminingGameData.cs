using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects.Pets;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// Real sheet rows from the ffxiv-datamining CSVs that AnoMech.Tests.csproj downloads at build.
// Mirrors GameData's mapping column for column; sheets are loaded once per test run.
internal sealed class DataminingGameData(FakeRsvFunctions rsv) : IGameData
{
    private static readonly Lazy<Sheet> Actions = Load("Action");
    private static readonly Lazy<Sheet> BNpcBases = Load("BNpcBase");
    private static readonly Lazy<Sheet> BNpcNames = Load("BNpcName");
    private static readonly Lazy<Sheet> ClassJobs = Load("ClassJob");
    private static readonly Lazy<Sheet> ClassJobCategories = Load("ClassJobCategory");
    private static readonly Lazy<Sheet> Knockbacks = Load("Knockback");
    private static readonly Lazy<Sheet> ModelCharas = Load("ModelChara");
    private static readonly Lazy<Sheet> ModelSkeletons = Load("ModelSkeleton");
    private static readonly Lazy<Sheet> Omens = Load("Omen");
    private static readonly Lazy<Sheet> Statuses = Load("Status");
    private static readonly Lazy<Sheet> TerritoryTypes = Load("TerritoryType");
    private static readonly Lazy<Sheet> Transformations = Load("Transformation");
    private static readonly Lazy<Sheet> ContentFinderConditions = Load("ContentFinderCondition");
    private static readonly Lazy<Sheet> Weathers = Load("Weather");

    public ActionRow? Action(uint actionId)
    {
        if (Actions.Value.Row(actionId) is not { } row) return null;
        return new ActionRow(
            actionId,
            rsv.Resolve(row.Text("Name")),
            row.UInt("Cast100ms") / 10f,
            (CastType)row.Byte("CastType"),
            row.Byte("EffectRange"),
            row.Byte("XAxisModifier"),
            OmenPath(row.UInt("Omen")),
            OmenPath(row.UInt("OmenAlt")),
            row.UInt("ActionCategory"),
            row.Bool("CanTargetSelf"),
            row.Bool("CanTargetParty"),
            row.SByte("AttackType"),
            row.Byte("Aspect"),
            row.Bool("TargetArea"),
            row.Bool("IsPlayerAction"),
            row.Byte("ClassJobLevel"),
            row.UInt("ClassJobCategory"),
            row.UInt("ActionCombo"),
            row.Bool("PreservesCombo"),
            row.Bool("AffectsPosition"),
            row.Byte("PrimaryCostType"),
            (ushort)row.UInt("PrimaryCostValue"),
            row.Byte("SecondaryCostType"),
            (ushort)row.UInt("SecondaryCostValue"),
            row.UInt("Recast100ms") / 10f,
            row.Byte("CooldownGroup"),
            row.Byte("AdditionalCooldownGroup"),
            row.Byte("MaxCharges"),
            row.SByte("ClassJob"),
            row.Bool("IsRoleAction"),
            row.Bool("IsPvP"),
            row.Bool("CanTargetHostile"),
            row.UInt("Icon"));
    }

    public IEnumerable<uint> ComboPrerequisites()
        => Actions.Value.Ids.Select(id => Actions.Value.Row(id) is { } row ? row.UInt("ActionCombo") : 0u).Where(prereq => prereq != 0);

    // The ActionTimeline whoever does the action plays as it lands.
    public static int AnimationEnd(uint actionId) => Actions.Value.Row(actionId) is { } row ? int.Parse(row.Text("AnimationEnd"), CultureInfo.InvariantCulture) : 0;

    // The Resident row of the attacks a zone brings.
    public static uint ZonesAttackList(uint territory) => TerritoryTypes.Value.Row(territory) is { } row ? row.UInt("Resident") : 0;

    // Every action a player presses outside PvP, the ones a job's button only turns into included.
    public static IEnumerable<uint> PlayerActionIds()
        => Actions.Value.Ids.Where(id => Actions.Value.Row(id) is { } row && row.Bool("IsPlayerAction") && !row.Bool("IsPvP"))
            .Union(Enum.GetValues<JobId>().SelectMany(job => JobActionIds((uint)job, 100)));

    // Every action the job alone has by this level, the ones a button only turns into included, its pets' own left out.
    public static IEnumerable<uint> JobActionIds(uint job, byte level)
        => Actions.Value.Ids.Except(PartyPets.PetActionIds).Where(id => Actions.Value.Row(id) is { } row && !row.Bool("IsPvP") && row.Byte("ClassJobLevel") is > 0 and var from && from <= level
            && row.UInt("ActionCategory") is 2 or 3 or 4 && row.Text("Name").Length > 0 && OnlyJob(row.UInt("ClassJobCategory"), job));

    private static readonly ConcurrentDictionary<(uint Category, uint Job), bool> SoleJobs = new();

    private static bool OnlyJob(uint category, uint job) => SoleJobs.GetOrAdd((category, job), key =>
    {
        if (ClassJobCategories.Value.Row(key.Category) is not { } row) return false;
        var allowed = ClassJobs.Value.Ids.Where(id => id > 0 && ClassJobs.Value.Row(id) is { } j && j.Text("Abbreviation") is { Length: > 0 } a && row.Bool(a)).ToList();
        return allowed.Contains(key.Job) && allowed.All(id => id == key.Job || id == ClassJobParent(key.Job));
    });

    // What the game's client checks before it lets a press through, which the sim leaves to it.
    public static ActionUse? Use(uint actionId)
        => Actions.Value.Row(actionId) is { } row
            ? new ActionUse(actionId, int.Parse(row.Text("ClassJob"), CultureInfo.InvariantCulture), row.UInt("ClassJobCategory"),
                row.Bool("IsRoleAction"), row.Byte("ClassJobLevel"), row.UInt("Recast100ms") / 10f, row.Byte("CooldownGroup"),
                Math.Max((byte)1, row.Byte("MaxCharges")), row.Byte("PrimaryCostType"), row.UInt("PrimaryCostValue"), row.Bool("IsPvP"))
            : null;

    public static IEnumerable<uint> ActionIds => Actions.Value.Ids;

    // The base class a job grew from (Gladiator for Paladin); a job without one is its own.
    public static uint ClassJobParent(uint classJobId)
        => ClassJobs.Value.Row(classJobId) is { } row ? row.UInt("ClassJobParent") : classJobId;

    // Placed on a ground point rather than aimed at a target.
    public static bool TargetsArea(uint actionId) => Actions.Value.Row(actionId) is { } row && row.Bool("TargetArea");

    public KnockbackRow? Knockback(uint knockbackId)
        => Knockbacks.Value.Row(knockbackId) is { } row
            ? new KnockbackRow(knockbackId, row.Byte("Distance"), row.Byte("Speed"), row.Byte("Direction"))
            : null;

    public ClassJobRow? ClassJob(uint classJobId)
        => ClassJobs.Value.Row(classJobId) is { } row
            ? new ClassJobRow(classJobId, row.UInt("LimitBreak1"), row.UInt("LimitBreak2"), row.UInt("LimitBreak3"))
            : null;

    public BNpcBaseRow? BNpcBase(uint bnpcBaseId)
        => BNpcBases.Value.Row(bnpcBaseId) is { } row
            ? new BNpcBaseRow(bnpcBaseId, row.Float("Scale"), row.UInt("ModelChara"))
            : null;

    public ModelCharaRow? ModelChara(uint modelCharaId)
        => ModelCharas.Value.Row(modelCharaId) is { } row
            ? new ModelCharaRow(modelCharaId, row.Byte("Type"), row.UShort("Model"), row.Float("Radius"))
            : null;

    public ModelSkeletonRow? ModelSkeleton(uint skeletonId)
        => ModelSkeletons.Value.Row(skeletonId) is { } row
            ? new ModelSkeletonRow(skeletonId, row.Float("Radius"))
            : null;

    public StatusRow? Status(ushort statusId)
        => Statuses.Value.Row(statusId) is { } row
            ? new StatusRow(statusId, Resolve(row.Text("Name")) ?? "", row.Bool("LockMovement"), row.Bool("LockActions"), row.Bool("LockControl"), row.Byte("MaxStacks"),
                row.Byte("ParamEffect"), row.Bool("CanDispel"), row.Byte("ExclusionGroup"), row.Bool("Transfiguration"),
                row.Bool("CanStatusOff"), row.UInt("Icon"))
            : null;

    // What the game itself says a status does.
    public static string StatusText(ushort statusId) => Statuses.Value.Row(statusId)?.Text("Description") ?? "";

    public TransformationRow? Transformation(uint transformationId)
        => Transformations.Value.Row(transformationId) is { } row
            ? new TransformationRow(transformationId, row.UInt("BNpcName"))
            : null;

    public TerritoryTypeRow? TerritoryType(uint territoryId)
        => TerritoryTypes.Value.Row(territoryId) is { } row
            ? new TerritoryTypeRow(territoryId, row.UInt("ContentFinderCondition"))
            : null;

    public ContentFinderConditionRow? ContentFinderCondition(uint contentFinderConditionId)
        => ContentFinderConditions.Value.Row(contentFinderConditionId) is { } row
            ? new ContentFinderConditionRow(contentFinderConditionId, row.Byte("ClassJobLevelSync"))
            : null;

    // A column per ClassJob, named by its Abbreviation.
    public bool ClassJobCategoryIncludes(uint classJobCategoryId, byte classJob)
        => ClassJobCategories.Value.Row(classJobCategoryId) is { } category
           && ClassJobs.Value.Row(classJob) is { } job
           && category.Bool(job.Text("Abbreviation"));

    public string? BNpcName(uint nameId) => NonEmpty(Resolve(BNpcNames.Value.Row(nameId)?.Text("Singular")));

    public bool WeatherExists(byte weatherId) => Weathers.Value.Row(weatherId) is not null;

    public bool CanDispel(ushort statusId) => Statuses.Value.Row(statusId)?.Bool("CanDispel") ?? false;

    public bool FileExists(string path) => true;

    private static string? OmenPath(uint omenId)
        => omenId != 0 && Omens.Value.Row(omenId) is { } omen ? omen.Text("Path") : null;

    private string? Resolve(string? text) => text == null ? null : rsv.Resolve(text);

    private static string? NonEmpty(string? text) => string.IsNullOrEmpty(text) ? null : text;

    private static Lazy<Sheet> Load(string name) => new(() =>
    {
        var path = Path.Combine(AppContext.BaseDirectory, "datamining", name + ".csv");
        if (!File.Exists(path))
            throw new FileNotFoundException($"{name}.csv was not downloaded; add {name} to the DataminingSheet items in AnoMech.Tests.csproj.", path);

        var text = File.ReadAllText(path);
        var pos = 0;
        var header = ReadRecord(text, ref pos);
        var columns = new Dictionary<string, int>();
        for (var i = 0; i < header.Length; i++)
            columns.TryAdd(header[i], i);

        // Splitting every row up front costs seconds on Action.csv while a run reads a few hundred
        // rows, so only row offsets are indexed here.
        var rows = new Dictionary<uint, int>();
        while (pos < text.Length)
        {
            if (text[pos] is '\r' or '\n')
            {
                pos++;
                continue;
            }
            var start = pos;
            rows[uint.Parse(text.AsSpan(start, text.IndexOf(',', start) - start), CultureInfo.InvariantCulture)] = start;
            SkipRecord(text, ref pos);
        }
        return new Sheet(name, text, columns, rows);
    });

    private static void SkipRecord(string text, ref int pos)
    {
        var quoted = false;
        for (; pos < text.Length; pos++)
        {
            if (text[pos] == '"') quoted = !quoted;
            else if (text[pos] == '\n' && !quoted) break;
        }
        pos++;
    }

    private static string[] ReadRecord(string text, ref int pos)
    {
        var fields = new List<string>();
        while (true)
        {
            if (pos < text.Length && text[pos] == '"')
            {
                var field = new StringBuilder();
                for (pos++; pos < text.Length; pos++)
                {
                    if (text[pos] != '"')
                        field.Append(text[pos]);
                    else if (pos + 1 < text.Length && text[pos + 1] == '"')
                        field.Append(text[++pos]);
                    else
                        break;
                }
                pos++;
                fields.Add(field.ToString());
            }
            else
            {
                var start = pos;
                while (pos < text.Length && text[pos] is not (',' or '\r' or '\n')) pos++;
                fields.Add(text[start..pos]);
            }

            if (pos < text.Length && text[pos] == ',')
            {
                pos++;
                continue;
            }
            if (pos < text.Length && text[pos] == '\r') pos++;
            if (pos < text.Length && text[pos] == '\n') pos++;
            return fields.ToArray();
        }
    }

    private sealed class Sheet(string name, string text, Dictionary<string, int> columns, Dictionary<uint, int> rows)
    {
        private readonly ConcurrentDictionary<uint, string[]> parsed = new();

        public SheetRow? Row(uint id)
            => rows.TryGetValue(id, out var start)
                ? new SheetRow(this, parsed.GetOrAdd(id, _ =>
                {
                    var pos = start;
                    return ReadRecord(text, ref pos);
                }))
                : null;

        public IEnumerable<uint> Ids => rows.Keys;

        public int Column(string column)
            => columns.TryGetValue(column, out var index) ? index : throw new KeyNotFoundException($"{name}.csv has no column '{column}'.");
    }

    internal sealed record ActionUse(
        uint Id, int ClassJob, uint ClassJobCategory, bool IsRoleAction, byte Level, float RecastSeconds, byte CooldownGroup,
        byte MaxCharges, byte PrimaryCostType, uint PrimaryCostValue, bool IsPvP);

    private readonly struct SheetRow(Sheet sheet, string[] fields)
    {
        public string Text(string column) => fields[sheet.Column(column)];
        public uint UInt(string column) => uint.Parse(Text(column), CultureInfo.InvariantCulture);
        public byte Byte(string column) => byte.Parse(Text(column), CultureInfo.InvariantCulture);
        public sbyte SByte(string column) => sbyte.Parse(Text(column), CultureInfo.InvariantCulture);
        public ushort UShort(string column) => ushort.Parse(Text(column), CultureInfo.InvariantCulture);
        public float Float(string column) => float.Parse(Text(column), CultureInfo.InvariantCulture);
        public bool Bool(string column) => bool.Parse(Text(column));
    }
}
