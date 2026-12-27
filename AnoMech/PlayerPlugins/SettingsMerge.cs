using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AnoMech.PlayerPlugins;

// One .json file of settings that changed both in the normal game and in the app, put together. A
// plugin keeps all its presets in one file and writes to it as it runs, so nearly every new preset
// meets a change of the app's. A single value changed on both sides stays the app's.
internal sealed class SettingsMerge(bool blind)
{
    // Longer texts are whole presets in one.
    private const int LongText = 100;

    private bool lost;

    // before: as both were when they last matched. Without it only what one side has more of can be
    // put together, and something deleted on one side comes back. Null where either would lose something.
    public static byte[]? Of(byte[]? before, byte[] ours, byte[] theirs)
    {
        try
        {
            if ((before is null ? new JsonObject() : Parse(before)) is not JsonObject b || Parse(ours) is not JsonObject o || Parse(theirs) is not JsonObject t) return null;
            // The app's plugin brings its own up to this version as it runs.
            if (!Same(b["Version"], t["Version"]) && !Same(o["Version"], t["Version"])) return null;
            var merge = new SettingsMerge(blind: before is null);
            var merged = merge.Objects(b, o, t);
            return merge.lost ? null : JsonSerializer.SerializeToUtf8Bytes(merged, new JsonSerializerOptions
                { WriteIndented = theirs.AsSpan().Contains((byte)'\n'), Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        }
        catch (Exception e) when (e is JsonException or ArgumentException or InvalidOperationException) { return null; }
    }

    // References go by an object's place in its own file.
    private static JsonNode? Parse(byte[] file)
    {
        var text = new StreamReader(new MemoryStream(file)).ReadToEnd();
        return text.Contains("\"$ref\"") ? null : JsonNode.Parse(text);
    }

    private JsonNode? Values(JsonNode? before, JsonNode? ours, JsonNode? theirs)
    {
        if (Same(before, theirs) || Same(ours, theirs)) return ours;
        if (Same(before, ours)) return theirs;
        switch (ours, theirs)
        {
            case (JsonObject o, JsonObject t): return Objects(before as JsonObject ?? [], o, t);
            case (JsonArray o, JsonArray t):
                var b = before as JsonArray ?? [];
                if (AreItems(b) && AreItems(o) && AreItems(t)) return Items(b, o, t);
                lost |= blind || o.Count != t.Count;
                return ours;
            default:
                lost |= blind || IsLong(ours) || IsLong(theirs);
                return ours;
        }
    }

    // Theirs' order: a type's name has to stay first.
    private JsonObject Objects(JsonObject before, JsonObject ours, JsonObject theirs)
    {
        var merged = new JsonObject();
        foreach (var (key, there) in theirs)
        {
            var had = before.TryGetPropertyValue(key, out var was);
            if (ours.TryGetPropertyValue(key, out var here)) merged[key] = Values(was, here, there)?.DeepClone();
            else if (!had || !Same(was, there)) merged[key] = there?.DeepClone();
        }
        foreach (var (key, here) in ours)
            if (!theirs.ContainsKey(key) && (!before.TryGetPropertyValue(key, out var was) || !Same(was, here))) merged[key] = here?.DeepClone();
        return merged;
    }

    private JsonArray Items(JsonArray before, JsonArray ours, JsonArray theirs)
    {
        var (b, o, t) = (Texts(before), Texts(ours), Texts(theirs));
        var added = theirs.Where(item => !b.Contains(Text(item)) && !o.Contains(Text(item))).ToList();
        // The same item changed on both sides, each in its own way.
        lost |= added.Count > 0 && o.Any(item => !b.Contains(item) && !t.Contains(item)) && (blind || b.Any(item => !o.Contains(item) && !t.Contains(item)));
        return new JsonArray([.. ours.Where(item => t.Contains(Text(item)) || !b.Contains(Text(item))).Concat(added).Select(item => item?.DeepClone())]);
    }

    private static bool AreItems(JsonArray list) => list.All(item => item is JsonObject) || list.All(item => item?.GetValueKind() == JsonValueKind.String);
    private static HashSet<string> Texts(JsonArray list) => [.. list.Select(Text)];
    private static string Text(JsonNode? item) => item?.ToJsonString() ?? "null";
    private static bool IsLong(JsonNode? value) => value is not null && value.GetValueKind() == JsonValueKind.String && value.GetValue<string>().Length > LongText;
    private static bool Same(JsonNode? one, JsonNode? other) => JsonNode.DeepEquals(one, other);
}
