using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace TelePilot.Recording;

public interface IFfmpegLocator
{
    Task<FfmpegInstallation?> FindAsync(
        string? configuredPath,
        string applicationDirectory,
        CancellationToken cancellationToken = default);
}

public sealed class FfmpegLocator : IFfmpegLocator
{
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(5);

    public async Task<FfmpegInstallation?> FindAsync(
        string? configuredPath,
        string applicationDirectory,
        CancellationToken cancellationToken = default)
    {
        var executableName = OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg";
        var candidates = new List<string>();

        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            try
            {
                candidates.Add(Path.GetFullPath(configuredPath));
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
            {
                // A stale or malformed override must not hide a bundled FFmpeg.
            }
        }

        var bundledDirectoryName = OperatingSystem.IsWindows() && RuntimeInformation.ProcessArchitecture == Architecture.Arm64
            ? "ffmpeg-arm64"
            : "ffmpeg";
        var bundledDirectory = Path.Combine(applicationDirectory, "tools", bundledDirectoryName);
        candidates.Add(Path.Combine(bundledDirectory, executableName));
        candidates.AddRange(GetBundledCandidates(bundledDirectory, executableName));
        candidates.AddRange(GetPathCandidates(executableName));

        var pathComparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        foreach (var candidate in candidates.Distinct(pathComparer))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!File.Exists(candidate))
            {
                continue;
            }

            var version = await TryReadVersionAsync(candidate, cancellationToken).ConfigureAwait(false);
            if (version is not null)
            {
                return new FfmpegInstallation(candidate, version);
            }
        }

        return null;
    }

    private static IEnumerable<string> GetBundledCandidates(string bundledDirectory, string executableName)
    {
        if (!Directory.Exists(bundledDirectory))
        {
            yield break;
        }

        IEnumerable<string> files;
        try
        {
            files = Directory.EnumerateFiles(bundledDirectory, executableName, SearchOption.AllDirectories);
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or DirectoryNotFoundException)
        {
            yield break;
        }

        using var enumerator = files.GetEnumerator();
        while (true)
        {
            string current;
            try
            {
                if (!enumerator.MoveNext())
                {
                    yield break;
                }

                current = enumerator.Current;
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or DirectoryNotFoundException)
            {
                yield break;
            }

            yield return current;
        }
    }

    private static IEnumerable<string> GetPathCandidates(string executableName)
    {
        var path = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(path))
        {
            yield break;
        }

        foreach (var directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string candidate;
            try
            {
                candidate = Path.Combine(directory, executableName);
            }
            catch (ArgumentException)
            {
                continue;
            }

            yield return candidate;
        }
    }

    private static async Task<string?> TryReadVersionAsync(string executablePath, CancellationToken cancellationToken)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo(executablePath)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            },
        };
        process.StartInfo.ArgumentList.Add("-version");

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!process.Start())
            {
                return null;
            }

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(ProbeTimeout);
            // Both pipes must be drained until EOF. Reading just the first
            // line and waiting on the process can deadlock on either pipe.
            var version = ReadVersionDescriptionAsync(process.StandardOutput, timeout.Token);
            var diagnostics = process.StandardError.BaseStream.CopyToAsync(Stream.Null, timeout.Token);
            var probe = Task.WhenAll(version, diagnostics, process.WaitForExitAsync(timeout.Token));
            try
            {
                // Some redirected pipe handles do not interrupt a read on
                // cancellation until the child closes them. Bound the join
                // itself so we can terminate the child to release the readers.
                await probe.WaitAsync(timeout.Token).ConfigureAwait(false);
                var description = await version.ConfigureAwait(false);
                return process.ExitCode == 0 && description.StartsWith("ffmpeg version ", StringComparison.OrdinalIgnoreCase)
                    ? description
                    : null;
            }
            catch (OperationCanceledException) when (timeout.IsCancellationRequested)
            {
                await StopProbeAsync(process).ConfigureAwait(false);
                _ = ObserveStoppedProbeAsync(probe);
                cancellationToken.ThrowIfCancellationRequested();
                return null;
            }
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    internal static async Task ObserveStoppedProbeAsync(Task probe)
    {
        try
        {
            await probe.ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is OperationCanceledException or IOException or ObjectDisposedException)
        {
            // Termination or disposal may have interrupted either pipe.
        }
    }

    private static async Task<string> ReadVersionDescriptionAsync(StreamReader output, CancellationToken cancellationToken)
    {
        const int maximumDescriptionLength = 512;
        var buffer = new char[1024];
        var description = new StringBuilder(maximumDescriptionLength);
        var readFirstLine = false;
        int count;
        while ((count = await output.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false)) != 0)
        {
            if (readFirstLine)
                continue;
            var newline = Array.IndexOf(buffer, '\n', 0, count);
            var length = newline < 0 ? count : newline;
            description.Append(buffer, 0, Math.Min(length, maximumDescriptionLength - description.Length));
            readFirstLine = newline >= 0 || description.Length == maximumDescriptionLength;
        }
        return description.ToString().TrimEnd('\r');
    }

    internal static async Task StopProbeAsync(Process process)
    {
        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException) when (process.HasExited)
        {
            // The probe exited between the check and Kill.
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // The child may already have exited or may no longer be stoppable.
        }
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        try
        {
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            // Discovery is bounded even when the OS won't reap the probe.
        }
    }
}
