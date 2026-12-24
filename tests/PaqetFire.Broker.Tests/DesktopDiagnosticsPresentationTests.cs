using PaqetFire.Core.Deployment;
using PaqetFire.Core.Diagnostics;
using PaqetFire.Desktop.Presentation;
using PaqetFire.Desktop.ViewModels;
using Xunit;

namespace PaqetFire.Broker.Tests;

public sealed class DesktopDiagnosticsPresentationTests
{
    [Fact]
    public void VerificationRowsListProblemsFirstAndKeepReportOrderWithinAGroup()
    {
        var report = Report(
            Check(VerificationCheckKind.EngineChain, VerificationCheckStatus.Passed, "Engine chain"),
            Check(VerificationCheckKind.ApplicationCapture, VerificationCheckStatus.Info, "Capture process"),
            Check(VerificationCheckKind.Ipv6, VerificationCheckStatus.Skipped, "IPv6 route"),
            Check(VerificationCheckKind.UdpDns, VerificationCheckStatus.Warning, "Routed UDP/DNS"),
            Check(VerificationCheckKind.TcpIpv4, VerificationCheckStatus.Failed, "TCP over IPv4"),
            Check(VerificationCheckKind.LocalRoute, VerificationCheckStatus.Passed, "Local Xray route"),
            Check(VerificationCheckKind.DnsLeak, VerificationCheckStatus.Failed, "DNS leak"));

        var rows = VerificationDisplayItem.FromReport(report);

        Assert.Equal(
            ["TCP over IPv4", "DNS leak", "Routed UDP/DNS", "Engine chain", "Capture process", "Local Xray route", "IPv6 route"],
            rows.Select(row => row.Name));
        Assert.Equal(
            [StatusTone.Critical, StatusTone.Critical, StatusTone.Caution, StatusTone.Success, StatusTone.Neutral, StatusTone.Success, StatusTone.Neutral],
            rows.Select(row => row.Tone));
    }

    [Fact]
    public void EveryFailedOrInconclusiveCheckSaysWhatToDo()
    {
        foreach (var kind in Enum.GetValues<VerificationCheckKind>())
        {
            foreach (var status in new[] { VerificationCheckStatus.Failed, VerificationCheckStatus.Warning })
            {
                var remedy = VerificationRemedy.For(kind, status);
                Assert.NotNull(remedy);
                Assert.False(string.IsNullOrWhiteSpace(remedy.Text));
                Assert.Equal(remedy.ActionText is null, remedy.Destination is null);
            }
        }
    }

    [Theory]
    [InlineData(VerificationCheckStatus.Passed)]
    [InlineData(VerificationCheckStatus.Info)]
    [InlineData(VerificationCheckStatus.Skipped)]
    public void ChecksThatNeedNothingHaveNoRemedy(VerificationCheckStatus status) =>
        Assert.Null(VerificationRemedy.For(VerificationCheckKind.DnsLeak, status));

    [Theory]
    [InlineData(VerificationCheckKind.TcpIpv4, VerificationRemedy.ConnectionPage)]
    [InlineData(VerificationCheckKind.PublicAddress, VerificationRemedy.ConnectionPage)]
    [InlineData(VerificationCheckKind.DnsLeak, VerificationRemedy.RoutingDnsPage)]
    [InlineData(VerificationCheckKind.Ipv6, VerificationRemedy.RoutingPage)]
    [InlineData(VerificationCheckKind.LocalRoute, null)]
    public void FailuresLinkToThePageThatFixesThem(VerificationCheckKind kind, string? destination)
    {
        var row = VerificationDisplayItem.FromCheck(Check(kind, VerificationCheckStatus.Failed, "Check"));

        Assert.Equal(destination ?? string.Empty, row.ActionDestination);
        Assert.Equal(destination is not null, row.HasAction);
        Assert.True(row.HasRemedy);
    }

    [Fact]
    public void PassedRowsCarryNoRemedyAndShowTheObservedValue()
    {
        var row = VerificationDisplayItem.FromCheck(new ConnectionVerificationCheck(
            VerificationCheckKind.PublicAddress, VerificationCheckStatus.Passed, "Proxied public address", "Returned.", 42, "198.51.100.10"));

        Assert.False(row.HasRemedy);
        Assert.False(row.HasAction);
        Assert.Equal("Returned. Observed: 198.51.100.10", row.Detail);
        Assert.Equal("42 ms", row.Duration);
    }

    [Theory]
    [InlineData("ERROR", StatusTone.Critical)]
    [InlineData("WARN", StatusTone.Caution)]
    [InlineData("INFO", StatusTone.Accent)]
    [InlineData("ENGINE", StatusTone.Accent)]
    public void ActivityLevelsHaveASeverityTone(string level, StatusTone expected) =>
        Assert.Equal(expected, StatusToneText.ForActivityLevel(level));

    [Fact]
    public void RowsReadAsTheirContentNotTheirClassName()
    {
        var row = VerificationDisplayItem.FromCheck(Check(VerificationCheckKind.DnsLeak, VerificationCheckStatus.Failed, "DNS leak"));
        var entry = new ActivityLogEntry("12:00:00", "Route connected.", "WARN");

        Assert.Equal($"DNS leak: Failed. Detail. {row.Remedy}", row.ToString());
        Assert.Equal(row.AutomationName, row.ToString());
        Assert.Equal("12:00:00, WARN: Route connected.", entry.ToString());
        Assert.Equal(StatusTone.Caution, entry.Tone);
    }

    [Fact]
    public void ReportSummaryNamesMissingSoftwareAndFailedChecks()
    {
        var summary = DiagnosticReportText.Summary(
            "Degraded",
            [
                new PrerequisiteStatus("npcap", "Npcap", false, "Missing."),
                new PrerequisiteStatus("winpkfilter", "Windows Packet Filter", true, "Installed."),
            ],
            Report(
                Check(VerificationCheckKind.TcpIpv4, VerificationCheckStatus.Failed, "TCP over IPv4"),
                Check(VerificationCheckKind.DnsLeak, VerificationCheckStatus.Passed, "DNS leak")));

        Assert.Equal("Summary: Degraded · missing Npcap · failed checks: TCP over IPv4", summary);
    }

    [Fact]
    public void ReportSummaryOfAHealthyOrUnknownState()
    {
        Assert.Equal(
            "Summary: Connected · required software installed · last verification 1 of 1 checks passed",
            DiagnosticReportText.Summary("Connected", [],
                Report(Check(VerificationCheckKind.EngineChain, VerificationCheckStatus.Passed, "Engine chain"))));
        Assert.Equal(
            "Summary: Disconnected · required software not reported · route not verified",
            DiagnosticReportText.Summary("Disconnected", null, null));
    }

    [Fact]
    public void ReportStartsWithTheSummaryAndLeavesEngineLinesToTheBrokerSection()
    {
        var report = DiagnosticReportText.Compose(
            "Summary: Connected",
            "PaqetFire diagnostics",
            [
                new ActivityLogEntry("12:00:02", "paqet: ERR handshake", "ERROR") { IsEngineLine = true },
                new ActivityLogEntry("12:00:01", "xray: started", "ENGINE") { IsEngineLine = true },
                new ActivityLogEntry("12:00:00", "Route connected."),
            ]);

        var lines = report.Split(Environment.NewLine);
        Assert.Equal(["Summary: Connected", "PaqetFire diagnostics", "[Desktop activity]", "12:00:00 [INFO] Route connected."], lines);
    }

    [Theory]
    [InlineData(ActivityLogFilter.All, "", "engine error,engine line,app warning,app line")]
    [InlineData(ActivityLogFilter.Problems, null, "engine error,app warning")]
    [InlineData(ActivityLogFilter.Engines, "", "engine error,engine line")]
    [InlineData(ActivityLogFilter.App, "", "app warning,app line")]
    [InlineData(ActivityLogFilter.All, "  LINE  engine ", "engine line")]
    [InlineData(ActivityLogFilter.All, "warn", "app warning")]
    [InlineData(ActivityLogFilter.App, "error", "")]
    public void ActivityLogShowsLinesThatPassTheFilterAndHoldEverySearchWord(
        ActivityLogFilter filter, string? search, string expected)
    {
        ActivityLogEntry[] entries =
        [
            new("12:00:03", "engine error", "ERROR") { IsEngineLine = true },
            new("12:00:02", "engine line", "ENGINE") { IsEngineLine = true },
            new("12:00:01", "app warning", "WARN"),
            new("12:00:00", "app line"),
        ];

        Assert.Equal(expected, string.Join(',', entries.Where(entry => ActivityLog.Matches(entry, filter, search)).Select(entry => entry.Message)));
    }

    private static ConnectionVerificationCheck Check(VerificationCheckKind kind, VerificationCheckStatus status, string name) =>
        new(kind, status, name, "Detail.");

    private static ConnectionVerificationReport Report(params ConnectionVerificationCheck[] checks) =>
        new(DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, checks);
}
