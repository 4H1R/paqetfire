using System.Diagnostics;
using PaqetFire.Broker.Engines;
using Xunit;

namespace PaqetFire.Broker.Tests;

/// <summary>Readiness with ping.exe standing in for ProxiFyre, so no packet driver is touched.</summary>
public sealed class ProxiFyreReadinessTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "PaqetFire-proxifyre-ready-" + Guid.NewGuid());

    [Fact]
    public async Task TheReadyMarkerEndsTheWaitBeforeTheFallbackPeriod()
    {
        using var engine = StartStandIn();
        try
        {
            var tail = CreateTail();
            WriteMarker();
            var elapsed = Stopwatch.StartNew();

            await CreateAdapter().WaitUntilReadyAsync(engine, tail, CancellationToken.None);

            // At least the settling time, and well under the two seconds used without a marker.
            Assert.InRange(elapsed.ElapsedMilliseconds, 140, 1500);
        }
        finally
        {
            engine.Kill();
            await engine.WaitForExitAsync();
        }
    }

    [Fact]
    public async Task AnExitAfterTheReadyMarkerFailsTheStart()
    {
        using var engine = StartStandIn();
        var tail = CreateTail();
        WriteMarker();
        engine.Kill();
        await engine.WaitForExitAsync();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateAdapter().WaitUntilReadyAsync(engine, tail, CancellationToken.None));

        Assert.StartsWith("ProxiFyre exited during startup", error.Message, StringComparison.Ordinal);
    }

    public void Dispose()
    {
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private ProxiFyreLogTail CreateTail()
    {
        Directory.CreateDirectory(Path.Combine(directory, "logs"));
        return new ProxiFyreLogTail(directory);
    }

    private void WriteMarker() => File.AppendAllText(
        Path.Combine(directory, "logs", $"logfile_{DateTime.Now:yyyy-MM-dd}.txt"),
        "now|INFO|[info] SOCKS5 Local Router instance started successfully.\n");

    private static ProxiFyreProcessAdapter CreateAdapter() =>
        new(new ProxiFyreProcessOptions { ExecutablePath = "unused", ConfigurationPath = "unused" });

    private static Process StartStandIn() => Process.Start(new ProcessStartInfo
    {
        FileName = Path.Combine(Environment.SystemDirectory, "ping.exe"),
        Arguments = "-t 127.0.0.1",
        UseShellExecute = false,
        CreateNoWindow = true,
        RedirectStandardOutput = true,
    })!;
}
