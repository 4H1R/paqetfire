using System.Net;
using PaqetFire.Broker.Runtime;
using PaqetFire.Core.Configuration;

namespace PaqetFire.Broker.Engines;

internal static class BundledEngineOptions
{
    public const string XrayVersion = "26.11.9";

    public static PaqetProcessOptions CreatePaqet(RuntimePaths paths) => new()
    {
        ExecutablePath = paths.PaqetExecutablePath,
        ConfigurationPath = paths.PaqetConfigurationPath,
        TrustedExecutableRoot = paths.PayloadRoot,
        TrustedConfigurationRoot = paths.PayloadRoot,
        SocksEndpoint = new IPEndPoint(IPAddress.Loopback, 1080),
        Version = "v1.0.0-alpha.21-a2",
        ExpectedExecutableSha256 = "8939e1d8ac79e67075d6e6a4ded0ff8bb69141a9c1c3ef5aa955cec37cc3dfb5",
        ReadinessTimeout = TimeSpan.FromSeconds(30),
    };

    public static XrayProcessOptions CreateXray(RuntimePaths paths) => new()
    {
        ExecutablePath = paths.XrayExecutablePath,
        ConfigurationPath = paths.XrayConfigurationPath,
        GeoIpPath = paths.XrayGeoIpPath,
        GeoSitePath = paths.XrayGeoSitePath,
        Version = XrayVersion,
        ExpectedExecutableSha256 = "1ca7a2cf61ba2c5d20b21a80d405b57933939751081cb289f07bd8ddf7cc3185",
        InboundEndpoint = new IPEndPoint(IPAddress.Loopback, XrayJsonConfigurationWriter.InboundPort),
        ReadinessTimeout = TimeSpan.FromSeconds(15),
    };

    public static ProxiFyreProcessOptions CreateProxiFyre(RuntimePaths paths) => new()
    {
        ExecutablePath = paths.ProxiFyreExecutablePath,
        ConfigurationPath = paths.ProxiFyreConfigurationPath,
        Version = "2.10.1",
        ExpectedExecutableSha256 = "db1656ba753a6a5226cc9094d6a8d31f2167ade0e12013bdaa4bb077824a67b9",
        ReadinessTimeout = TimeSpan.FromSeconds(8),
    };
}
