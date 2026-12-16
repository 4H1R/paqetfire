using System.ComponentModel;
using System.Diagnostics;

namespace PaqetFire.Broker.Tests;

internal static class StandInProcess
{
    /// <summary>
    /// Starts a long-running ping from <paramref name="path"/> and waits until Windows reports
    /// its image path. Orphan cleanup matches processes by <see cref="Process.MainModule"/>,
    /// which cannot be read for a process whose modules are still loading, so a cleanup that
    /// runs right after <see cref="Process.Start()"/> would otherwise skip it on a slow machine.
    /// </summary>
    public static Process Start(string path)
    {
        var process = Process.Start(new ProcessStartInfo(path, "-t 127.0.0.1") { CreateNoWindow = true })!;
        var deadline = Stopwatch.StartNew();
        while (deadline.Elapsed < TimeSpan.FromSeconds(10))
        {
            try
            {
                process.Refresh();
                if (process.MainModule?.FileName is not null)
                {
                    return process;
                }
            }
            catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
            {
                // Still loading.
            }

            Thread.Sleep(20);
        }

        return process;
    }

    /// <summary>
    /// Deletes a temporary directory that held a stand-in executable. Windows, or an antivirus
    /// scan of the copied image, can keep the file open briefly after the process exits, so
    /// the delete is retried and finally left to the temp-folder cleanup.
    /// </summary>
    public static void DeleteDirectory(string path)
    {
        var deadline = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                Directory.Delete(path, recursive: true);
                return;
            }
            catch (DirectoryNotFoundException)
            {
                return;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                if (deadline.Elapsed >= TimeSpan.FromSeconds(5))
                {
                    return;
                }
            }

            Thread.Sleep(100);
        }
    }
}
