using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;
using TelePilot.Recording;

namespace TelePilot.Tests.Recording;

public sealed class FfmpegLocatorTests
{
    [Fact]
    public async Task DiscoveryDrainsBothPipesAndKeepsTheVersionLine()
    {
        if (!OperatingSystem.IsLinux())
        {
            Assert.Skip("Synthetic FFmpeg executable requires a Linux shell.");
            return;
        }

        var fixture = Directory.CreateTempSubdirectory("telepilot-ffmpeg-probe-");
        try
        {
            var executable = CreateExecutable(fixture.FullName, """
                printf 'ffmpeg version synthetic\n'
                dd if=/dev/zero bs=1024 count=128 2>/dev/null
                dd if=/dev/zero bs=1024 count=128 1>&2 2>/dev/null
                """);
            var result = await new FfmpegLocator().FindAsync(executable, fixture.FullName,
                TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(7));

            Assert.NotNull(result);
            Assert.Equal(executable, result.ExecutablePath);
            Assert.Equal("ffmpeg version synthetic", result.VersionDescription);
        }
        finally
        {
            fixture.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task CancelledDiscoveryStopsTheProbeProcess()
    {
        if (!OperatingSystem.IsLinux())
        {
            Assert.Skip("Synthetic FFmpeg executable requires a Linux shell.");
            return;
        }

        var fixture = Directory.CreateTempSubdirectory("telepilot-ffmpeg-probe-");
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        int? probeId = null;
        try
        {
            var executable = CreateExecutable(fixture.FullName, """
                printf '%s\n' "$$" > "$0.pid"
                exec sleep 60
                """);
            var find = new FfmpegLocator().FindAsync(executable, fixture.FullName, caller.Token);
            probeId = await ReadProbeIdAsync(executable + ".pid", TestContext.Current.CancellationToken);
            await caller.CancelAsync();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => find.WaitAsync(TimeSpan.FromSeconds(4)));
            Assert.False(IsRunning(probeId.Value));
        }
        finally
        {
            if (probeId is int pid && IsRunning(pid))
            {
                using var process = Process.GetProcessById(pid);
                process.Kill();
                await process.WaitForExitAsync(TestContext.Current.CancellationToken);
            }
            fixture.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task StuckOverrideIsStoppedAndDiscoveryFallsBackToBundledFfmpeg()
    {
        if (!OperatingSystem.IsLinux())
        {
            Assert.Skip("Synthetic FFmpeg executable requires a Linux shell.");
            return;
        }

        var fixture = Directory.CreateTempSubdirectory("telepilot-ffmpeg-probe-");
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        int? probeId = null;
        try
        {
            var stuck = CreateExecutable(fixture.FullName, """
                printf '%s\n' "$$" > "$0.pid"
                exec sleep 60
                """);
            var bundled = CreateExecutable(Path.Combine(fixture.FullName, "tools", "ffmpeg"),
                "printf 'ffmpeg version bundled\n'");
            var find = new FfmpegLocator().FindAsync(stuck, fixture.FullName, caller.Token);
            probeId = await ReadProbeIdAsync(stuck + ".pid", TestContext.Current.CancellationToken);
            var result = await find.WaitAsync(TimeSpan.FromSeconds(9));

            Assert.NotNull(result);
            Assert.Equal(bundled, result.ExecutablePath);
            Assert.False(IsRunning(probeId.Value));
        }
        finally
        {
            await caller.CancelAsync();
            if (probeId is int pid && IsRunning(pid))
            {
                using var process = Process.GetProcessById(pid);
                process.Kill();
                await process.WaitForExitAsync(TestContext.Current.CancellationToken);
            }
            fixture.Delete(recursive: true);
        }
    }

    [SupportedOSPlatform("linux")]
    private static string CreateExecutable(string directory, string body)
    {
        Directory.CreateDirectory(directory);
        var executable = Path.Combine(directory, "ffmpeg");
        File.WriteAllText(executable, "#!/bin/sh\nset -eu\n" + body + "\n");
        File.SetUnixFileMode(executable, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return executable;
    }

    private static async Task<int> ReadProbeIdAsync(string marker, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(3));
        while (true)
        {
            if (File.Exists(marker) && int.TryParse(await File.ReadAllTextAsync(marker, timeout.Token),
                CultureInfo.InvariantCulture, out var pid))
                return pid;
            await Task.Delay(20, timeout.Token);
        }
    }

    private static bool IsRunning(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
