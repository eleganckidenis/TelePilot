using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using static TelePilot.Core.Localization.Localizer;

namespace TelePilot.Recording;

public static partial class FfmpegAudioProbe
{
    public static async Task<IReadOnlyList<RecordingAudioTrack>> DiscoverAsync(
        string executablePath, Uri inputUri, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        ArgumentNullException.ThrowIfNull(inputUri);
        cancellationToken.ThrowIfCancellationRequested();
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo(executablePath)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                StandardErrorEncoding = Encoding.UTF8,
            },
        };
        foreach (var argument in new[]
        {
            "-hide_banner", "-nostdin", "-loglevel", "info", "-rw_timeout", "10000000", "-i",
            inputUri.IsFile ? inputUri.LocalPath : inputUri.AbsoluteUri,
        })
            process.StartInfo.ArgumentList.Add(argument);
        // Keep stderr machine-readable regardless of the parent terminal configuration.
        process.StartInfo.Environment["AV_LOG_FORCE_NOCOLOR"] = "1";

        try
        {
            if (!process.Start())
                throw ProbeFailed();

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(12));
            var read = ReadInputTracksAsync(process.StandardError, timeout.Token);
            var discardOutput = process.StandardOutput.BaseStream.CopyToAsync(Stream.Null, timeout.Token);
            var probe = Task.WhenAll(read, discardOutput, process.WaitForExitAsync(timeout.Token));
            try
            {
                await probe.WaitAsync(timeout.Token).ConfigureAwait(false);
                return await read.ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (timeout.IsCancellationRequested)
            {
                await FfmpegLocator.StopProbeAsync(process).ConfigureAwait(false);
                _ = FfmpegLocator.ObserveStoppedProbeAsync(probe);
                cancellationToken.ThrowIfCancellationRequested();
                throw new TimeoutException(T("Przekroczono czas odczytu ścieżek dźwiękowych.", "Reading audio tracks timed out."));
            }
        }
        catch (Exception exception) when (exception is Win32Exception or IOException or UnauthorizedAccessException)
        {
            throw ProbeFailed();
        }
    }

    public static RecordingAudioTrack CaptureSelection(RecordingAudioTrack selected, IReadOnlyList<RecordingAudioTrack> tracks)
    {
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(tracks);
        if (selected.TransportStreamId is null)
        {
            var positions = tracks.Where(track => FingerprintMatches(selected, track)).Select(track => track.StreamIndex).Order().ToArray();
            if (positions.Length > 1)
                selected = selected with { IndistinguishableStreamIndices = positions };
        }
        Resolve(selected, tracks);
        return selected;
    }

    public static RecordingAudioTrack Resolve(RecordingAudioTrack selected, IReadOnlyList<RecordingAudioTrack> tracks)
    {
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(tracks);
        var matches = selected.TransportStreamId is int id
            ? tracks.Where(track => track.TransportStreamId == id).ToArray()
            : tracks.Where(track => FingerprintMatches(selected, track)).OrderBy(track => track.StreamIndex).ToArray();

        if (selected.TransportStreamId is null && selected.IndistinguishableStreamIndices is { } savedPositions)
        {
            if (matches.Select(track => track.StreamIndex).SequenceEqual(savedPositions)
                && matches.SingleOrDefault(track => track.StreamIndex == selected.StreamIndex) is { } positionalMatch
                && selected.AudioOrdinal == positionalMatch.AudioOrdinal)
            {
                return positionalMatch;
            }
            throw new SelectedRecordingAudioTrackException();
        }

        if (matches.Length != 1 || !FingerprintMatches(selected, matches[0])
            || (selected.TransportStreamId is null && selected.Language is null && selected.Title is null
                && matches[0].StreamIndex != selected.StreamIndex))
        {
            throw new SelectedRecordingAudioTrackException();
        }

        return matches[0];
    }

    private static bool FingerprintMatches(RecordingAudioTrack selected, RecordingAudioTrack candidate) =>
        string.Equals(selected.Codec, candidate.Codec, StringComparison.OrdinalIgnoreCase)
        && (selected.Language is null || string.Equals(selected.Language, candidate.Language, StringComparison.OrdinalIgnoreCase))
        && (selected.Title is null || string.Equals(selected.Title, candidate.Title, StringComparison.Ordinal))
        && (selected.ChannelLayout is null || string.Equals(selected.ChannelLayout, candidate.ChannelLayout, StringComparison.OrdinalIgnoreCase))
        && (selected.SampleRate is null || selected.SampleRate == candidate.SampleRate);

    private static InvalidOperationException ProbeFailed() =>
        new(T("Nie udało się odczytać ścieżek dźwiękowych kanału.", "Could not read the channel’s audio tracks."));

    private static async Task<IReadOnlyList<RecordingAudioTrack>> ReadInputTracksAsync(
        StreamReader diagnostics, CancellationToken cancellationToken)
    {
        const int maxLineLength = 4096;
        var buffer = new char[2048];
        var line = new StringBuilder(maxLineLength);
        var listing = new InputListing();
        int count;
        while ((count = await diagnostics.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false)) != 0)
        {
            // Discard oversized lines while still draining stderr. In particular,
            // input descriptions and arbitrary provider metadata never leave this reader.
            for (var index = 0; index < count; index++)
            {
                var character = buffer[index];
                if (character == '\n')
                {
                    if (line.Length < maxLineLength)
                        listing.Read(line.ToString().TrimEnd('\r'));
                    line.Clear();
                }
                else if (line.Length < maxLineLength)
                {
                    line.Append(character);
                }
            }
        }
        if (line.Length is > 0 and < maxLineLength)
            listing.Read(line.ToString().TrimEnd('\r'));
        return listing.GetResult();
    }

    private sealed class InputListing
    {
        private readonly List<RecordingAudioTrack> tracks = [];
        private bool inputStarted;
        private bool inputEnded;
        private bool isTransportStream;
        private bool trackMetadata;
        private bool audioStream;
        private bool hasTitle;

        public void Read(string line)
        {
            if (inputEnded)
                return;
            if (line.StartsWith("Input #0, ", StringComparison.Ordinal))
            {
                inputStarted = true;
                isTransportStream = line.StartsWith("Input #0, mpegts,", StringComparison.Ordinal);
                return;
            }
            if (!inputStarted)
                return;
            if (line.Equals("At least one output file must be specified", StringComparison.Ordinal))
            {
                inputEnded = true;
                return;
            }
            var stream = InputStreamPattern().Match(line);
            if (stream.Success)
            {
                trackMetadata = false;
                hasTitle = false;
                var hasIndex = int.TryParse(stream.Groups["index"].ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture, out var index);
                audioStream = stream.Groups["codec"].Success && tracks.Count < 1024 && hasIndex;
                if (!audioStream)
                    return;

                var language = stream.Groups["language"].Value;
                int? transportId = isTransportStream && int.TryParse(stream.Groups["id"].ValueSpan,
                    NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var id) && id is >= 0 and < 8192
                    ? id : null;
                var audioLayout = AudioLayoutPattern().Match(line);
                int? sampleRate = int.TryParse(audioLayout.Groups["rate"].ValueSpan, NumberStyles.None,
                    CultureInfo.InvariantCulture, out var rate) && rate > 0 ? rate : null;
                var channelLayout = audioLayout.Groups["layout"].Value.Trim();
                tracks.Add(new RecordingAudioTrack(index, transportId,
                    language.Length == 0 || language.Equals("und", StringComparison.OrdinalIgnoreCase) ? null : language,
                    null, stream.Groups["codec"].Value, string.IsNullOrEmpty(channelLayout) ? null : channelLayout, sampleRate));
                return;
            }
            if (!audioStream)
                return;
            if (line.StartsWith("  ", StringComparison.Ordinal) && line.Trim().Equals("Metadata:", StringComparison.Ordinal))
            {
                trackMetadata = true;
                return;
            }
            if (!trackMetadata)
                return;
            var title = TrackNamePattern().Match(line);
            if (title.Success && (!hasTitle || title.Groups["key"].ValueSpan.SequenceEqual("title")))
            {
                var value = title.Groups["name"].Value.Trim();
                if (value.Length is > 0 and <= 120 && !value.Any(char.IsControl)
                    && !value.Contains("://", StringComparison.Ordinal) && !Uri.TryCreate(value, UriKind.Absolute, out _))
                {
                    tracks[^1] = tracks[^1] with { Title = value };
                    hasTitle = title.Groups["key"].ValueSpan.SequenceEqual("title");
                }
            }
        }

        public RecordingAudioTrack[] GetResult() => inputEnded && tracks.Count < 1024
            ? tracks.DistinctBy(track => track.StreamIndex).OrderBy(track => track.StreamIndex)
                .Select((track, ordinal) => track with { AudioOrdinal = ordinal }).ToArray()
            : throw ProbeFailed();
    }

    [GeneratedRegex(@"^ {2,12}Stream #0:(?<index>[0-9]+)(?:\[0x(?<id>[0-9a-fA-F]+)\])?(?:\((?<language>[a-zA-Z0-9_-]+)\))?: (?:Audio: (?<codec>[a-zA-Z0-9_]+))?", RegexOptions.CultureInvariant)]
    private static partial Regex InputStreamPattern();

    [GeneratedRegex(@", (?<rate>[0-9]+) Hz, (?<layout>[^,]+)(?:,|$)", RegexOptions.CultureInvariant)]
    private static partial Regex AudioLayoutPattern();

    [GeneratedRegex(@"^ {6,16}(?<key>title|comment) *: *(?<name>.+)$", RegexOptions.CultureInvariant)]
    private static partial Regex TrackNamePattern();
}

public sealed class SelectedRecordingAudioTrackException : InvalidOperationException
{
    public SelectedRecordingAudioTrackException()
        : base(T("Wybrana ścieżka audio jest niedostępna lub nie można jej jednoznacznie rozpoznać.",
            "The selected audio track is unavailable or cannot be identified uniquely."))
    {
    }
}
