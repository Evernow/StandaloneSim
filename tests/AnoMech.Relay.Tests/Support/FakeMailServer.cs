using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace AnoMech.Relay.Tests;

internal sealed record ReceivedMail(IReadOnlyList<string> To, string Raw)
{
    public string Subject => Regex.Replace(Header("Subject"), @"=\?utf-8\?B\?(.*?)\?=\s*", word => Encoding.UTF8.GetString(Convert.FromBase64String(word.Groups[1].Value)));

    public string Text => Part("text/plain") is { } part ? Encoding.UTF8.GetString(part).Replace("\r\n", "\n") : "";

    public byte[]? Attachment => Part("application/octet-stream");

    // A header a sender smuggled in would be one of these lines.
    public IEnumerable<string> HeaderLines => Raw[..Raw.IndexOf("\r\n\r\n", StringComparison.Ordinal)].Split("\r\n");

    private string Header(string name)
        => Regex.Match(Regex.Replace(Raw, "\r\n[ \t]+", " "), $"^{name}: (.*?)\r?$", RegexOptions.Multiline).Groups[1].Value;

    // SmtpClient writes each part's headers, a blank line and its body in base64.
    private byte[]? Part(string type)
    {
        var part = Regex.Match(Raw, $"Content-Type: {type}.*?\r\n\r\n(.*?)(\r\n--|$)", RegexOptions.Singleline);
        if (!part.Success) return null;
        Assert.That(part.Value, Does.Contain("Content-Transfer-Encoding: base64"));
        return Convert.FromBase64String(part.Groups[1].Value);
    }
}

// Enough of a mail server on loopback for the relay to send to. Nothing leaves this process.
internal sealed class FakeMailServer : IDisposable
{
    private readonly TcpListener listener;
    public readonly BlockingCollection<ReceivedMail> Mails = [];

    // A mail with more than this is refused as too large, after it was sent in full.
    public int RefuseAbove { get; init; } = int.MaxValue;

    public FakeMailServer(int port = 0)
    {
        listener = new TcpListener(IPAddress.Loopback, port);
        listener.Start();
        _ = AcceptAsync();
    }

    public int Port => ((IPEndPoint)listener.LocalEndpoint).Port;

    public ReceivedMail Next(double seconds = 10)
        => Mails.TryTake(out var mail, TimeSpan.FromSeconds(seconds)) ? mail : throw new AssertionException($"No mail within {seconds} s.");

    private async Task AcceptAsync()
    {
        try
        {
            while (true) _ = ServeAsync(await listener.AcceptTcpClientAsync());
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException) { }
    }

    private async Task ServeAsync(TcpClient client)
    {
        using var _ = client;
        using var reader = new StreamReader(client.GetStream(), Encoding.Latin1);
        await using var writer = new StreamWriter(client.GetStream(), Encoding.Latin1) { NewLine = "\r\n", AutoFlush = true };
        var to = new List<string>();
        try
        {
            await writer.WriteLineAsync("220 fake");
            while (await reader.ReadLineAsync() is { } line)
            {
                if (line.StartsWith("RCPT TO:", StringComparison.OrdinalIgnoreCase)) to.Add(line[8..].Trim(' ', '<', '>'));
                if (line.Equals("DATA", StringComparison.OrdinalIgnoreCase))
                {
                    await writer.WriteLineAsync("354 go on");
                    var raw = new StringBuilder();
                    while (await reader.ReadLineAsync() is { } data && data != ".") raw.Append(data.StartsWith("..") ? data[1..] : data).Append("\r\n");
                    if (raw.Length > RefuseAbove)
                    {
                        await writer.WriteLineAsync("552 too large");
                        continue;
                    }
                    Mails.Add(new ReceivedMail([.. to], raw.ToString()));
                    to.Clear();
                }
                await writer.WriteLineAsync(line.StartsWith("QUIT", StringComparison.OrdinalIgnoreCase) ? "221 bye" : "250 ok");
            }
        }
        catch (IOException) { }
    }

    public void Dispose() => listener.Stop();
}
