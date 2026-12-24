using System.Text.Json;
using PaqetFire.Core.Configuration;

namespace PaqetFire.Desktop.ViewModels;

public sealed class DesktopPreferences
{
    public PaqetAdvancedOptions Advanced { get; set; } = new();

    public string ProfileName { get; set; } = "My Paqet route";

    public string ServerEndpoint { get; set; } = string.Empty;

    public Guid? NetworkInterfaceGuid { get; set; }

    public string LocalTcpFlags { get; set; } = "PA";

    public string RemoteTcpFlags { get; set; } = "PA";

    public string KcpMode { get; set; } = "fast";

    public bool RouteAllApplications { get; set; } = true;

    public string SelectedApplications { get; set; } = string.Empty;

    public string UserExclusions { get; set; } = string.Empty;

    public string DirectRouteDestinations { get; set; } = string.Empty;

    public bool BypassLan { get; set; } = true;

    public RegionalRoutingPreset RegionalPreset { get; set; } = RegionalRoutingPreset.IranDirect;

    public XrayDomainStrategy DomainStrategy { get; set; } = XrayDomainStrategy.IPIfNonMatch;

    public XrayDnsResolver DnsResolver { get; set; } = XrayDnsResolver.Cloudflare;

    public bool FakeDns { get; set; } = true;

    public bool BlockAds { get; set; } = true;

    public bool BlockMalware { get; set; } = true;

    public bool BlockQuic { get; set; } = true;

    public bool DirectBitTorrent { get; set; } = true;

    public ExitProxyKind ExitProxy { get; set; } = ExitProxyKind.None;

    public string PsiphonRegion { get; set; } = string.Empty;

    public bool KillSwitch { get; set; }

    public bool ShareWithLan { get; set; }

    public int LanSocksPort { get; set; } = 1082;

    public string LanSocksUsername { get; set; } = "paqetfire";

    public bool ShareViaHotspot { get; set; }

    public int HotspotSocksPort { get; set; } = 10808;

    public bool RouteTcp { get; set; } = true;

    public bool RouteUdp { get; set; } = true;

    public bool RouteIpv4 { get; set; } = true;

    public bool RouteIpv6 { get; set; } = true;

    public bool StartWithWindows { get; set; }

    public bool ConnectOnLaunch { get; set; }

    public bool MinimizeToTray { get; set; } = true;

    public bool CheckForUpdatesOnLaunch { get; set; } = true;

    public bool ShowNotifications { get; set; } = true;

    public AppTheme Theme { get; set; }

    /// <summary>The first close to the notification area has explained that PaqetFire keeps running.</summary>
    public bool TrayNoticeShown { get; set; }

    public bool EnableNetworkAutomation { get; set; }

    public bool ConnectOnTrustedNetworks { get; set; }

    public List<NetworkRulePreference> NetworkRules { get; set; } = [];
}

/// <summary>The window theme; the Settings list shows these in order.</summary>
public enum AppTheme
{
    System,
    Light,
    Dark,
}

public sealed class NetworkRulePreference
{
    public string NetworkId { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public bool IsTrusted { get; set; }

    public Guid? ProfileId { get; set; }
}

public sealed class DesktopPreferencesStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    private readonly string filePath;

    public DesktopPreferencesStore()
    {
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PaqetFire");
        filePath = Path.Combine(directory, "desktop-settings.json");
    }

    public async Task<DesktopPreferences> LoadAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            if (!File.Exists(filePath))
            {
                return new DesktopPreferences();
            }

            await using var stream = File.OpenRead(filePath);
            return await JsonSerializer.DeserializeAsync<DesktopPreferences>(
                    stream,
                    SerializerOptions,
                    cancellationToken)
                .ConfigureAwait(false) ?? new DesktopPreferences();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return new DesktopPreferences();
        }
    }

    public async Task SaveAsync(
        DesktopPreferences preferences,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(preferences);

        var directory = Path.GetDirectoryName(filePath)
            ?? throw new InvalidOperationException("The settings directory is unavailable.");
        Directory.CreateDirectory(directory);

        var temporaryPath = filePath + ".tmp";
        await using (var stream = new FileStream(
                         temporaryPath,
                         FileMode.Create,
                         FileAccess.Write,
                         FileShare.None,
                         4096,
                         FileOptions.Asynchronous))
        {
            await JsonSerializer.SerializeAsync(
                    stream,
                    preferences,
                    SerializerOptions,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        File.Move(temporaryPath, filePath, overwrite: true);
    }
}

public sealed class ActivityLogEntry
{
    public ActivityLogEntry()
    {
    }

    public ActivityLogEntry(string time, string message, string level = "INFO")
    {
        Time = time;
        Message = message;
        Level = level;
    }

    public string Time { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    public string Level { get; set; } = "INFO";

    /// <summary>A line copied from an engine's log in a broker snapshot.</summary>
    public bool IsEngineLine { get; set; }

    public Presentation.StatusTone Tone => Presentation.StatusToneText.ForActivityLevel(Level);

    /// <summary>What a screen reader says for the row.</summary>
    public string AutomationName => $"{Time}, {Level}: {Message}";

    public override string ToString() => AutomationName;
}
