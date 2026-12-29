using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace AnoMech.PingSimulation;

// An ordinary ping; where those are blocked (some networks, Wine without the rights for it), the
// time a connection to the login port takes to be accepted, which is one round trip too.
internal sealed class NetworkPingProbe : IPingProbe
{
    private const int TimeoutMs = 1000;
    private const int LoginPort = 54994;

    private readonly ConcurrentDictionary<string, IPAddress> addresses = new();
    private readonly ConcurrentDictionary<string, bool> pingBlocked = new();

    public async Task<double?> Once(string host, CancellationToken cancel)
    {
        if (await Resolve(host, cancel).ConfigureAwait(false) is not { } address) return null;
        if (!pingBlocked.ContainsKey(host))
        {
            if (await Echo(address).ConfigureAwait(false) is { } echoed) return echoed;
            cancel.ThrowIfCancellationRequested();
        }
        var connected = await Connect(address, cancel).ConfigureAwait(false);
        if (connected is not null) pingBlocked[host] = true;
        return connected;
    }

    private async Task<IPAddress?> Resolve(string host, CancellationToken cancel)
    {
        if (addresses.TryGetValue(host, out var known)) return known;
        try
        {
            var found = await Dns.GetHostAddressesAsync(host, AddressFamily.InterNetwork, cancel).WaitAsync(TimeSpan.FromMilliseconds(TimeoutMs), cancel).ConfigureAwait(false);
            if (found.FirstOrDefault() is not { } address) return null;
            return addresses[host] = address;
        }
        catch (Exception e) when (e is SocketException or TimeoutException) { return null; }
    }

    private static async Task<double?> Echo(IPAddress address)
    {
        try
        {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync(address, TimeoutMs).ConfigureAwait(false);
            return reply.Status == IPStatus.Success ? reply.RoundtripTime : null;
        }
        catch (Exception e) when (e is PingException or PlatformNotSupportedException or SocketException) { return null; }
    }

    private static async Task<double?> Connect(IPAddress address, CancellationToken cancel)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(TimeoutMs);
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        var clock = Stopwatch.StartNew();
        try
        {
            await socket.ConnectAsync(address, LoginPort, limit.Token).ConfigureAwait(false);
            return clock.Elapsed.TotalMilliseconds;
        }
        catch (SocketException) { return null; }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested) { return null; }
    }
}
