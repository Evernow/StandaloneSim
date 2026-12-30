using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AnoMech.Network;

// What a plugin says about the feedback it sends. Details is whatever that plugin finds worth
// knowing, shown in the order given; the relay reads nothing into it.
public sealed record FeedbackReport(string Plugin, string? Version, string? Kind, string? Description, Dictionary<string, string>? Details)
{
    // Fields the relay doesn't know, kept with the stored report.
    [JsonExtensionData] public Dictionary<string, JsonElement>? Other { get; init; }
}

// POST /feedback: a body of the report as JSON, then the logs exactly as they are to be stored.
// The header says where the one ends and the other starts, so the relay never looks into the logs.
public static class FeedbackWire
{
    public const string Path = "feedback";
    public const string ReportLengthHeader = "X-Feedback-Report-Length";
    public const int MaxReportJsonBytes = 64 * 1024;
    public const int MaxPluginLength = 64;
    public const int MaxDescriptionLength = 4000;
    public const int MaxDetails = 100;
    public const int MaxDetailLength = 1000;

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    // Throws InvalidDataException, worded for whoever is writing a plugin against this.
    public static FeedbackReport Parse(ReadOnlySpan<byte> json)
    {
        FeedbackReport? report;
        try
        {
            report = JsonSerializer.Deserialize<FeedbackReport>(json, Json);
        }
        catch (Exception e) when (e is JsonException or NotSupportedException)
        {
            throw new InvalidDataException($"the report isn't valid JSON: {e.Message}");
        }
        if (string.IsNullOrWhiteSpace(report?.Plugin) || report.Plugin.Length > MaxPluginLength || report.Plugin.Any(char.IsControl))
            throw new InvalidDataException($"\"plugin\" has to be 1 to {MaxPluginLength} characters.");
        if (report.Version?.Length > MaxPluginLength || report.Kind?.Length > MaxPluginLength)
            throw new InvalidDataException($"\"version\" and \"kind\" can be {MaxPluginLength} characters at most.");
        if (report.Description?.Length > MaxDescriptionLength)
            throw new InvalidDataException($"\"description\" can be {MaxDescriptionLength} characters at most.");
        if (report.Details is { } details
            && (details.Count > MaxDetails || details.Any(d => d.Key.Length > MaxDetailLength || d.Value is null || d.Value.Length > MaxDetailLength)))
            throw new InvalidDataException($"\"details\" can hold {MaxDetails} entries of {MaxDetailLength} characters at most.");
        return report;
    }
}
