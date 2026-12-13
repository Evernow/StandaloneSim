using System;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using AnoMech.Core;
using AnoMech.Core.Scenarios;

namespace AnoMech.Scenarios;

// Carries the host's scenario overrides to every peer, so the knobs a peer's own code reads
// (IScenario.RunInstanceEvents, anything else outside the host-only Run) match what
// the host set. ScenarioSettingsSummary shows the same values; this is what makes them true.
//
// The JSON is host-controlled, so it is never deserialized into anything but the peer's own
// overrides type: a plain settings POCO of bools, nullable ints, enums, Directions and named
// values. A named value is one of the public static readonly instances its type lists of itself
// (OmegaAttack.Legs, GlitchType.Mid, Side.Left, ...) and travels as that field's name, so a host
// can only pick one of them, never build its own. Each property is read on its own: an enum member
// the build doesn't define, a name it has no value for, a direction that isn't a number, or
// anything else it can't read keeps the peer's own value without costing the rest.
public static class ScenarioSettingsSync
{
    private static readonly JsonSerializerOptions Options = new()
    {
        IncludeFields = false,
        Converters = { new NamedValueConverter() },
    };

    public static string? Serialize(object? overrides)
    {
        if (overrides == null) return null;
        try
        {
            return JsonSerializer.Serialize(overrides, overrides.GetType(), Options);
        }
        catch (Exception e)
        {
            DiagnosticLog.Warn($"[ScenarioSettingsSync] Could not serialize {overrides.GetType().Name}: {e.Message}");
            return null;
        }
    }

    // Copies every writable property of `json` onto `target` in place: the scenario holds that
    // instance for the plugin's lifetime, so replacing it is not an option. One the host left out
    // takes the value a fresh instance has.
    public static bool Apply(object target, string json)
    {
        var type = target.GetType();
        JsonElement sent;
        object? defaults;
        try
        {
            sent = JsonSerializer.Deserialize<JsonElement>(json);
            defaults = JsonSerializer.Deserialize("{}", type, Options);
        }
        catch (Exception e)
        {
            DiagnosticLog.Warn($"[ScenarioSettingsSync] Could not read {type.Name} settings from the host: {e.Message}");
            return false;
        }
        if (sent.ValueKind != JsonValueKind.Object || defaults == null) return false;

        var applied = 0;
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!property.CanRead || !property.CanWrite || property.GetIndexParameters().Length > 0) continue;
            object? value;
            try
            {
                value = sent.TryGetProperty(property.Name, out var field)
                    ? field.Deserialize(property.PropertyType, Options)
                    : property.GetValue(defaults);
            }
            catch (Exception e)
            {
                DiagnosticLog.Warn($"[ScenarioSettingsSync] {type.Name}.{property.Name} arrived as nothing this build can read ({e.Message}) -- keeping ours.");
                continue;
            }
            if (!IsAcceptable(property.PropertyType, value))
            {
                DiagnosticLog.Warn($"[ScenarioSettingsSync] {type.Name}.{property.Name} arrived as '{value}', which this build has no such value for -- keeping ours.");
                continue;
            }
            try
            {
                // A per-player setting carries eight seats of its own, none of them validated by
                // the enum check above.
                (value as IPerRoleSetting)?.Sanitize();
                property.SetValue(target, value);
                applied++;
            }
            catch (Exception e) { DiagnosticLog.Warn($"[ScenarioSettingsSync] Could not set {property.Name}: {e.Message}"); }
        }
        DiagnosticLog.Info($"[ScenarioSettingsSync] Applied {applied} setting(s) from the host to {type.Name}.");
        return true;
    }

    // System.Text.Json takes any number for an enum, defined or not.
    private static bool IsAcceptable(Type declared, object? value)
    {
        if (value == null) return true;
        if (value is Direction direction) return float.IsFinite(direction.RadiansFromNorth);
        var type = Nullable.GetUnderlyingType(declared) ?? declared;
        return !type.IsEnum || Enum.IsDefined(type, value);
    }

    private sealed class NamedValueConverter : JsonConverterFactory
    {
        public override bool CanConvert(Type type) => NamedFields(type).Length > 0;

        public override JsonConverter CreateConverter(Type type, JsonSerializerOptions options)
            => (JsonConverter)Activator.CreateInstance(typeof(ByName<>).MakeGenericType(type))!;

        // The plugin's own types only, as string.Empty is no named value; and Direction keeps its
        // radians, since a setting can hold one between the eight it names.
        private static FieldInfo[] NamedFields(Type type)
            => type.IsClass && type != typeof(Direction) && type.Assembly == typeof(ScenarioSettingsSync).Assembly
                ? type.GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.IsInitOnly && f.FieldType == type).ToArray()
                : [];

        private sealed class ByName<T> : JsonConverter<T> where T : class
        {
            private readonly (string Name, T Value)[] named =
                NamedFields(typeof(T)).Select(f => (f.Name, (T)f.GetValue(null)!)).ToArray();

            public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                var name = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
                foreach (var (candidate, value) in named)
                    if (candidate == name) return value;
                throw new JsonException($"no {typeof(T).Name} is named '{(name?.Length > 40 ? name[..40] + "..." : name)}'");
            }

            // Anything but one of its named values has no name to go by, so it travels unset.
            public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
            {
                foreach (var (name, candidate) in named)
                    if (candidate.Equals(value))
                    {
                        writer.WriteStringValue(name);
                        return;
                    }
                writer.WriteNullValue();
            }
        }
    }
}
