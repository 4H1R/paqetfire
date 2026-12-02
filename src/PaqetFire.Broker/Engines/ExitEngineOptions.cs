using System.Net;
using PaqetFire.Broker.Runtime;
using PaqetFire.Core.Configuration;

namespace PaqetFire.Broker.Engines;

/// <param name="Size">The exact size of the pinned file, in bytes.</param>
/// <param name="FileName">The name it is installed under in the exit engines directory.</param>
public sealed record DownloadableEngine(
    ExitProxyKind Kind,
    string Version,
    Uri Uri,
    string Sha256,
    long Size,
    string FileName);

/// <summary>
/// The optional exit engines. Neither is in the installer: Psiphon is downloaded on request
/// and pinned like a bundled engine; OpenVPN is the user's own installation.
/// </summary>
internal static class ExitEngineOptions
{
    // The console client published in Psiphon-Labs/psiphon-tunnel-core-binaries at
    // commit ef9ab04f41a2a127976e02ea5f70a813b9ae1446; only a 32-bit Windows build exists.
    // A URL pinned to a full commit always serves these bytes.
    public static DownloadableEngine Psiphon { get; } = new(
        ExitProxyKind.Psiphon,
        "ef9ab04",
        new Uri("https://github.com/Psiphon-Labs/psiphon-tunnel-core-binaries/raw/ef9ab04f41a2a127976e02ea5f70a813b9ae1446/windows/psiphon-tunnel-core-i686.exe"),
        "ca9cb3ab5a9131c8c686da47027bb967d0dc5b8ea20ab9cfea10d4ebf4424f22",
        28225536,
        "psiphon-tunnel-core.exe");

    public static PsiphonProcessOptions CreatePsiphon(RuntimePaths paths) => new()
    {
        ExecutablePath = paths.PsiphonExecutablePath,
        ConfigurationPath = paths.PsiphonConfigurationPath,
        DataDirectory = paths.PsiphonDataDirectory,
        Version = Psiphon.Version,
        ExpectedExecutableSha256 = Psiphon.Sha256,
        SocksEndpoint = new IPEndPoint(IPAddress.Loopback, PsiphonJsonConfigurationWriter.LocalSocksPort),
        ReadinessTimeout = TimeSpan.FromSeconds(60),
    };

    public static OpenVpnProcessOptions CreateOpenVpn(RuntimePaths paths) => new()
    {
        ConfigurationPath = paths.OpenVpnConfigurationPath,
        AdapterName = OpenVpnConfigurationWriter.AdapterName,
        ReadinessTimeout = TimeSpan.FromSeconds(45),
    };
}
