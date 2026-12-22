using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;
using PaqetFire.Broker.Engines;
using PaqetFire.Broker.Runtime;
using PaqetFire.Core.Configuration;
using PaqetFire.Core.Deployment;
using PaqetFire.Core.Engines;
using Xunit;

namespace PaqetFire.Broker.Tests;

/// <summary>Starts the pinned Xray on free loopback ports with generated configurations; needs a staged payload.</summary>
public sealed class XrayStartTests : IDisposable
{
    private readonly string configurationPath = Path.Combine(Path.GetTempPath(), $"PaqetFire-xray-start-{Guid.NewGuid():N}.json");

    /// <summary>
    /// A name that no domain rule lists still has to reach the IP rules under IPIfNonMatch,
    /// and everything else still has to reach the route.
    /// </summary>
    [BundledEngineTheory]
    [InlineData(XrayDomainStrategy.IPIfNonMatch, "listed-address.test", false, true)]
    [InlineData(XrayDomainStrategy.IPIfNonMatch, "other-address.test", false, false)]
    [InlineData(XrayDomainStrategy.IPIfNonMatch, "listed-address.test", true, true)]
    [InlineData(XrayDomainStrategy.IPIfNonMatch, "other-address.test", true, false)]
    [InlineData(XrayDomainStrategy.AsIs, "listed-address.test", false, false)]
    public async Task ANameIsRoutedByTheAddressItResolvesTo(XrayDomainStrategy strategy, string host, bool withExit, bool expectDirect)
    {
        using var destination = new TcpListener(IPAddress.Parse("127.0.0.2"), 0);
        using var route = new TcpListener(IPAddress.Loopback, 0);
        destination.Start();
        route.Start();
        var routePort = ((IPEndPoint)route.LocalEndpoint).Port;
        var ports = FreePorts();
        var policy = new XrayRoutingPolicy(
            RegionalRoutingPreset.IranDirect, strategy, BypassLan: false, BlockAds: true, BlockQuic: true, DirectBitTorrent: true,
            DirectRouteDestinations: ["127.0.0.2"],
            Dns: new XrayDnsPolicy(XrayDnsResolver.Cloudflare, [], UseFakeDns: true),
            Exit: withExit ? new SocksExitOutbound(routePort) : null,
            Ports: withExit ? ports : ports with { Paqet = routePort });
        await using var xray = await StartAsync(policy, configuration => configuration["dns"]!["hosts"] = new JsonObject
        {
            ["listed-address.test"] = "127.0.0.2",
            ["other-address.test"] = "203.0.113.9",
        });
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var direct = destination.AcceptTcpClientAsync(deadline.Token).AsTask();
        var routed = route.AcceptTcpClientAsync(deadline.Token).AsTask();

        using var client = await ConnectThroughSocksAsync(
            ports.XrayInbound, host, ((IPEndPoint)destination.LocalEndpoint).Port, deadline.Token);
        await client.GetStream().WriteAsync(
            Encoding.ASCII.GetBytes($"GET / HTTP/1.1\r\nHost: {host}\r\n\r\n"), deadline.Token);

        var first = await Task.WhenAny(direct, routed);
        using var accepted = await first;
        Assert.Equal(expectDirect, first == direct);
    }

    [BundledEngineFact]
    public async Task ARejectedConfigurationFailsTheStartWithXraysReason()
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await using var xray = await StartAsync(
                new XrayRoutingPolicy(RegionalRoutingPreset.None, XrayDomainStrategy.AsIs, false, false, false, false, Ports: FreePorts()),
                configuration => configuration["routing"]!["rules"]!.AsArray().Insert(0, new JsonObject
                {
                    ["type"] = "field",
                    ["domain"] = new JsonArray("geosite:paqetfire-missing"),
                    ["outboundTag"] = "block",
                }));
        });

        Assert.Contains("Xray exited during startup", error.Message, StringComparison.Ordinal);
        Assert.Contains("paqetfire-missing", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    public void Dispose() => File.Delete(configurationPath);

    private async Task<XrayProcessAdapter> StartAsync(XrayRoutingPolicy policy, Action<JsonNode> change)
    {
        var configuration = JsonNode.Parse(new XrayJsonConfigurationWriter().Write(policy))!;
        change(configuration);
        await File.WriteAllTextAsync(configurationPath, configuration.ToJsonString());

        var root = Path.GetFullPath(Environment.GetEnvironmentVariable("PAQETFIRE_TEST_PAYLOAD_ROOT")!);
        var manifest = ProductPayloadManifest.Load(Path.Combine(root, "payload-manifest.json"));
        var executable = Path.Combine(root, manifest.Engines.Single(engine => engine.Engine == EngineKind.Xray).EntryPoint);
        var directory = Path.GetDirectoryName(executable)!;
        var paths = new RuntimePaths("unused", "unused", "unused", executable, configurationPath,
            Path.Combine(directory, "geoip.dat"), Path.Combine(directory, "geosite.dat"), "unused", "unused", "unused");
        var adapter = new XrayProcessAdapter(BundledEngineOptions.CreateXray(paths) with
        {
            InboundEndpoint = new IPEndPoint(IPAddress.Loopback, policy.Ports!.XrayInbound),
        });
        try
        {
            await adapter.StartAsync(CancellationToken.None);
            return adapter;
        }
        catch
        {
            await adapter.DisposeAsync();
            throw;
        }
    }

    private static async Task<TcpClient> ConnectThroughSocksAsync(int port, string host, int destinationPort, CancellationToken token)
    {
        var client = new TcpClient(AddressFamily.InterNetwork);
        try
        {
            await client.ConnectAsync(IPAddress.Loopback, port, token);
            var stream = client.GetStream();
            await stream.WriteAsync(new byte[] { 5, 1, 0 }, token);
            await stream.ReadExactlyAsync(new byte[2], token);
            byte[] request =
            [
                5, 1, 0, 3, (byte)host.Length, .. Encoding.ASCII.GetBytes(host),
                (byte)(destinationPort >> 8), (byte)destinationPort,
            ];
            await stream.WriteAsync(request, token);
            await stream.ReadExactlyAsync(new byte[10], token);
            return client;
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    private static LocalEnginePorts FreePorts()
    {
        var listeners = Enumerable.Range(0, 4).Select(_ => new TcpListener(IPAddress.Loopback, 0)).ToArray();
        try
        {
            foreach (var listener in listeners)
            {
                listener.Start();
            }

            var free = listeners.Select(listener => ((IPEndPoint)listener.LocalEndpoint).Port).ToArray();
            return new LocalEnginePorts(free[0], free[1], free[2], free[3]);
        }
        finally
        {
            foreach (var listener in listeners)
            {
                listener.Stop();
            }
        }
    }
}
