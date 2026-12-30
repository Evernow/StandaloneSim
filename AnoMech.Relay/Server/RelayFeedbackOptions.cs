using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Mail;
using System.Text.Json;

namespace AnoMech.Relay;

// Whether and how a relay takes feedback (RelayOptions.Feedback), as the operator's own file
// (--feedback) says it. Sizes are in the units a person would write.
public sealed record RelayFeedbackOptions
{
    private const double Gigabyte = 1024.0 * 1024 * 1024;
    private const long Megabyte = 1024 * 1024;

    // One folder per report, the oldest deleted first.
    public string Folder { get; init; } = "";
    public double MaxStoredGB { get; init; } = 50;
    // Left free on the disk whatever MaxStoredGB allows.
    public double KeepFreeGB { get; init; } = 5;

    public double MaxReportMB { get; init; } = 50;
    // From one address (RelayServer.AbuseKey).
    public int MaxReportsPerHour { get; init; } = 20;
    public double MaxMBPerDay { get; init; } = 500;
    // Everyone's together.
    public int MaxUploadsAtOnce { get; init; } = 16;

    // Null stores the reports without telling anyone.
    public RelayMailOptions? Mail { get; init; }

    internal long MaxStoredBytes => (long)(MaxStoredGB * Gigabyte);
    internal long KeepFreeBytes => (long)(KeepFreeGB * Gigabyte);
    internal long MaxReportBytes => (long)(MaxReportMB * Megabyte);
    internal long MaxBytesPerDay => (long)(MaxMBPerDay * Megabyte);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        // A misspelled setting would otherwise be left at its default without a word.
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
    };

    // Throws JsonException when the text isn't a feedback configuration.
    public static RelayFeedbackOptions Parse(string json)
        => JsonSerializer.Deserialize<RelayFeedbackOptions>(json, Json) ?? throw new JsonException("Expected the feedback settings.");

    // Null when the options are usable, otherwise what to change.
    public string? Validate()
    {
        if (string.IsNullOrWhiteSpace(Folder)) return "\"folder\" has to say where the reports go.";
        if (MaxStoredGB <= 0 || MaxReportMB <= 0 || KeepFreeGB < 0) return "\"maxStoredGB\" and \"maxReportMB\" have to be above 0, and \"keepFreeGB\" at least 0.";
        if (MaxReportBytes > MaxStoredBytes) return "\"maxReportMB\" is more than \"maxStoredGB\" can hold.";
        if (MaxReportsPerHour < 1 || MaxUploadsAtOnce < 1 || MaxMBPerDay < MaxReportMB)
            return "\"maxReportsPerHour\" and \"maxUploadsAtOnce\" have to be at least 1, and \"maxMBPerDay\" at least \"maxReportMB\".";
        return Mail?.Validate();
    }
}

// Every address here is the operator's: nothing a client sends adds to them or picks among them
// beyond naming its plugin.
public sealed record RelayMailOptions
{
    public const string AnyOtherPlugin = "*";
    public const string PasswordVariable = "ANOMECH_RELAY_MAIL_PASSWORD";
    private const int ImplicitTlsPort = 465;

    public string Server { get; init; } = "";
    public int Port { get; init; } = 587;
    public string? Username { get; init; }
    public string? Password { get; init; }
    public string From { get; init; } = "";
    // By plugin name; AnyOtherPlugin for the ones not named.
    public Dictionary<string, string[]> To { get; init; } = [];

    // Logs above this stay on the relay and the mail says where. Encoding adds a third to them,
    // and most mail servers refuse a mail over 20 to 25 MB.
    public double MaxAttachmentMB { get; init; } = 15;
    // To one entry of To. Reports past it wait, and go out together in one mail.
    public int MaxMailsPerHour { get; init; } = 30;
    // STARTTLS. Off only for a mail server on this machine.
    public bool Encrypted { get; init; } = true;

    internal long MaxAttachmentBytes => (long)(MaxAttachmentMB * 1024 * 1024);

    // The entry of To a plugin's reports go to; null when nobody is told about them.
    internal string? RouteFor(string plugin)
        => To.Keys.FirstOrDefault(name => name.Equals(plugin, StringComparison.OrdinalIgnoreCase))
           ?? (To.ContainsKey(AnyOtherPlugin) ? AnyOtherPlugin : null);

    // Keeps the password out of anything that prints these options.
    public override string ToString() => $"mail through {Server}:{Port}";

    internal string? Validate()
    {
        if (string.IsNullOrWhiteSpace(Server)) return "\"mail\" needs the \"server\" to send through.";
        if (Port == ImplicitTlsPort) return "\"mail\": port 465 isn't supported. Use the server's STARTTLS port, usually 587, or 2525 or 2587 where 587 is blocked.";
        if (Port is < 1 or > 65535) return "\"mail\": \"port\" isn't a port number.";
        if (!MailAddress.TryCreate(From, out _)) return "\"mail\": \"from\" has to be the address the mails come from.";
        if (To.Count == 0) return "\"mail\": \"to\" has to name who gets the reports, by plugin (\"*\" for every other plugin).";
        foreach (var (plugin, addresses) in To)
            if (addresses is null || addresses.Length == 0 || addresses.Any(address => !MailAddress.TryCreate(address, out _)))
                return $"\"mail\": \"to\" needs at least one working address for {plugin}.";
        if (MaxMailsPerHour < 1 || MaxAttachmentMB < 0) return "\"mail\": \"maxMailsPerHour\" has to be at least 1, and \"maxAttachmentMB\" at least 0.";
        if (string.IsNullOrEmpty(Username) != string.IsNullOrEmpty(Password))
            return $"\"mail\": \"username\" and \"password\" go together (the password can also come from {PasswordVariable}).";
        if (!Encrypted && !IsThisMachine(Server)) return "\"mail\": \"encrypted\" can only be off for a mail server on this machine.";
        return null;
    }

    private static bool IsThisMachine(string server)
        => server.Equals("localhost", StringComparison.OrdinalIgnoreCase)
           || System.Net.IPAddress.TryParse(server, out var address) && System.Net.IPAddress.IsLoopback(address);
}
