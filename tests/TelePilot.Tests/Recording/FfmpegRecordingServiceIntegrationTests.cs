using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using TelePilot.App.Models;
using TelePilot.App.Services;
using TelePilot.Recording;

namespace TelePilot.Tests.Recording;

public sealed class FfmpegRecordingServiceIntegrationTests
{
    [Fact]
    public async Task TransportStreamKeepsBothTracksAndScheduledAudioRecordsTheSelectedSecondTrack()
    {
        var ffmpegPath = Environment.GetEnvironmentVariable("TELEPILOT_TEST_FFMPEG");
        if (string.IsNullOrWhiteSpace(ffmpegPath) || !File.Exists(ffmpegPath))
        {
            Assert.Skip("Set TELEPILOT_TEST_FFMPEG to run this synthetic integration test.");
            return;
        }

        var directory = Directory.CreateTempSubdirectory("telepilot-ffmpeg-two-tracks-");
        var cancellationToken = TestContext.Current.CancellationToken;
        try
        {
            var inputPath = Path.Combine(directory.FullName, "source.ts");
            await RunFfmpegAsync(ffmpegPath, ["-f", "lavfi", "-i", "testsrc2=size=128x72:rate=25",
                "-f", "lavfi", "-i", "sine=frequency=440:sample_rate=48000",
                "-f", "lavfi", "-i", "sine=frequency=880:sample_rate=48000",
                "-t", "2", "-map", "0:v", "-map", "1:a", "-map", "2:a", "-c:v", "mpeg2video", "-c:a", "aac",
                "-streamid", "1:257", "-streamid", "2:258", "-metadata:s:a:0", "language=eng",
                "-metadata:s:a:1", "language=pol", inputPath], cancellationToken);

            var inputUri = new Uri(inputPath);
            var tracks = await FfmpegAudioProbe.DiscoverAsync(ffmpegPath, inputUri, cancellationToken);
            Assert.Equal(["eng", "pol"], tracks.Select(track => track.Language));
            Assert.Equal([257, 258], tracks.Select(track => track.TransportStreamId));
            await using var service = new FfmpegRecordingService(new FfmpegArgumentBuilder(),
                NullLogger<FfmpegRecordingService>.Instance);
            var video = await RunRecordingAsync(service, ffmpegPath, new RecordingRequest(inputUri, "Synthetic channel", null,
                DateTimeOffset.UtcNow, directory.FullName, RecordingMode.StreamCopy,
                Container: StreamContainer.MpegTransportStream, TrackSelection: AudioTrackSelection.Specific,
                AudioTrackIndex: 1, FileNameTemplate: "all-tracks"));
            var recordedTracks = await FfmpegAudioProbe.DiscoverAsync(ffmpegPath, new Uri(video), cancellationToken);
            Assert.Equal(["eng", "pol"], recordedTracks.Select(track => track.Language));

            var protector = OperatingSystem.IsWindows()
                ? (ICurrentUserDataProtector)new WindowsCurrentUserDataProtector() : new SyntheticDataProtector();
            var start = DateTimeOffset.UtcNow;
            var scheduled = new ScheduledRecordingEntry(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Synthetic channel", null,
                start, start.AddMinutes(1), RecordingMode.AudioOnly, protector.Protect(inputUri.AbsoluteUri), directory.FullName,
                AudioOutputFormat.Wav, 192, "selected-track",
                ProtectedSelectedAudioTrack: protector.Protect(JsonSerializer.Serialize(tracks[1])));
            var audioRequest = ScheduledRecordingRunner.CreateRequest(scheduled, protector);
            Assert.Equal(tracks[1], audioRequest.SelectedAudioTrack);
            var audio = await RunRecordingAsync(service, ffmpegPath, audioRequest);
            Assert.Single(await FfmpegAudioProbe.DiscoverAsync(ffmpegPath, new Uri(audio), cancellationToken));

            Assert.InRange(await ReadFrequencyAsync(ffmpegPath, audio, cancellationToken), 820, 940);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task HlsMaster_ExposesSameLanguageRenditionsAndRejectsADisappearedSelection()
    {
        var ffmpegPath = Environment.GetEnvironmentVariable("TELEPILOT_TEST_FFMPEG");
        if (string.IsNullOrWhiteSpace(ffmpegPath) || !File.Exists(ffmpegPath))
        {
            Assert.Skip("Set TELEPILOT_TEST_FFMPEG to run this synthetic integration test.");
            return;
        }

        const string describedRendition = """
            #EXT-X-MEDIA:TYPE=AUDIO,GROUP-ID="sound",NAME="Audio description",LANGUAGE="pol",DEFAULT=NO,AUTOSELECT=YES,URI="described.m3u8"
            """;
        var directory = Directory.CreateTempSubdirectory("telepilot-ffmpeg-hls-tracks-");
        var cancellationToken = TestContext.Current.CancellationToken;
        try
        {
            await RunFfmpegAsync(ffmpegPath, ["-f", "lavfi", "-i", "testsrc2=size=128x72:rate=25",
                "-f", "lavfi", "-i", "sine=frequency=440:sample_rate=48000",
                "-f", "lavfi", "-i", "sine=frequency=880:sample_rate=48000",
                "-map", "0:v", "-c:v", "mpeg2video", "-t", "2", "-f", "hls", "-hls_list_size", "0", Path.Combine(directory.FullName, "video.m3u8"),
                "-map", "1:a", "-c:a", "aac", "-t", "2", "-f", "hls", "-hls_list_size", "0", Path.Combine(directory.FullName, "main.m3u8"),
                "-map", "2:a", "-c:a", "aac", "-t", "2", "-f", "hls", "-hls_list_size", "0", Path.Combine(directory.FullName, "described.m3u8")], cancellationToken);
            var master = $$"""
                #EXTM3U
                #EXT-X-VERSION:3
                #EXT-X-MEDIA:TYPE=AUDIO,GROUP-ID="sound",NAME="Main audio",LANGUAGE="pol",DEFAULT=YES,AUTOSELECT=YES,URI="main.m3u8"
                {{describedRendition}}
                #EXT-X-STREAM-INF:BANDWIDTH=400000,AUDIO="sound"
                video.m3u8
                """;
            var inputPath = Path.Combine(directory.FullName, "master.m3u8");
            await File.WriteAllTextAsync(inputPath, master + "\n", cancellationToken);
            var inputUri = new Uri(inputPath);
            var tracks = await FfmpegAudioProbe.DiscoverAsync(ffmpegPath, inputUri, cancellationToken);
            Assert.Equal(["Main audio", "Audio description"], tracks.Select(track => track.Title));
            Assert.All(tracks, track => Assert.Equal("pol", track.Language));

            await using var service = new FfmpegRecordingService(new FfmpegArgumentBuilder(),
                NullLogger<FfmpegRecordingService>.Instance);
            var video = await RunRecordingAsync(service, ffmpegPath, new RecordingRequest(inputUri, "Synthetic channel", null,
                DateTimeOffset.UtcNow, directory.FullName, RecordingMode.StreamCopy,
                Container: StreamContainer.MpegTransportStream, FileNameTemplate: "all-renditions"));
            Assert.Equal(2, (await FfmpegAudioProbe.DiscoverAsync(ffmpegPath, new Uri(video), cancellationToken)).Count);

            var request = new RecordingRequest(inputUri, "Synthetic channel", null, DateTimeOffset.UtcNow, directory.FullName,
                RecordingMode.AudioOnly, AudioFormat: AudioOutputFormat.Wav, FileNameTemplate: "selected-rendition",
                SelectedAudioTrack: FfmpegAudioProbe.CaptureSelection(tracks[1], tracks));
            var audio = await RunRecordingAsync(service, ffmpegPath, request);
            Assert.InRange(await ReadFrequencyAsync(ffmpegPath, audio, cancellationToken), 820, 940);

            await File.WriteAllTextAsync(inputPath, master.Replace(describedRendition, string.Empty, StringComparison.Ordinal) + "\n",
                cancellationToken);
            await Assert.ThrowsAsync<SelectedRecordingAudioTrackException>(() => service.StartAsync(ffmpegPath,
                request with { FileNameTemplate = "unavailable-rendition" }, cancellationToken));
            Assert.False(File.Exists(Path.Combine(directory.FullName, "unavailable-rendition.wav")));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task RealFfmpeg_RecordsTransportStreamThenAudioWhenExplicitlyEnabled()
    {
        var ffmpegPath = Environment.GetEnvironmentVariable("TELEPILOT_TEST_FFMPEG");
        var mediaPath = Environment.GetEnvironmentVariable("TELEPILOT_TEST_MEDIA");
        if (string.IsNullOrWhiteSpace(ffmpegPath)
            || string.IsNullOrWhiteSpace(mediaPath)
            || !File.Exists(ffmpegPath)
            || !File.Exists(mediaPath))
        {
            Assert.Skip("Test wymaga TELEPILOT_TEST_FFMPEG i TELEPILOT_TEST_MEDIA.");
            return;
        }

        var outputDirectory = Path.Combine(
            Path.GetTempPath(),
            $"telepilot-ffmpeg-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(outputDirectory);
        try
        {
            await using var service = new FfmpegRecordingService(
                new FfmpegArgumentBuilder(),
                NullLogger<FfmpegRecordingService>.Instance);
            var inputUri = new Uri(Path.GetFullPath(mediaPath));

            var videoPath = await RunRecordingAsync(
                service,
                ffmpegPath,
                new RecordingRequest(
                    inputUri,
                    "Kanał syntetyczny",
                    "Test wideo",
                    DateTimeOffset.Now,
                    outputDirectory,
                    RecordingMode.StreamCopy,
                    Container: StreamContainer.MpegTransportStream,
                    FileNameTemplate: "test-video"));
            Assert.Equal(".ts", Path.GetExtension(videoPath));
            Assert.True(new FileInfo(videoPath).Length > 0);

            var audioPath = await RunRecordingAsync(
                service,
                ffmpegPath,
                new RecordingRequest(
                    inputUri,
                    "Kanał syntetyczny",
                    "Test audio",
                    DateTimeOffset.Now,
                    outputDirectory,
                    RecordingMode.AudioOnly,
                    AudioFormat: AudioOutputFormat.Mp3,
                    LossyBitrateKbps: 192,
                    FileNameTemplate: "test-audio"));
            Assert.Equal(".mp3", Path.GetExtension(audioPath));
            Assert.True(new FileInfo(audioPath).Length > 0);

            await using var liveSource = new SlowHttpStreamServer(mediaPath);
            var livePath = await service.StartAsync(
                ffmpegPath,
                new RecordingRequest(
                    liveSource.Uri,
                    "Kanał syntetyczny",
                    "Test zatrzymania",
                    DateTimeOffset.Now,
                    outputDirectory,
                    RecordingMode.StreamCopy,
                    Container: StreamContainer.MpegTransportStream,
                    FileNameTemplate: "test-live-stop"),
                TestContext.Current.CancellationToken);
            await Task.Delay(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
            await service.StopAsync(TestContext.Current.CancellationToken);
            var stoppedProgress = await service.WaitForCompletionAsync(TestContext.Current.CancellationToken);
            Assert.Equal(RecordingState.Completed, stoppedProgress.State);
            Assert.True(new FileInfo(livePath).Length > 0);
        }
        finally
        {
            Directory.Delete(outputDirectory, recursive: true);
        }
    }

    private static async Task<string> RunRecordingAsync(
        FfmpegRecordingService service,
        string ffmpegPath,
        RecordingRequest request)
    {
        var outputPath = await service.StartAsync(
            ffmpegPath,
            request,
            TestContext.Current.CancellationToken);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        var progress = await service.WaitForCompletionAsync(timeout.Token);
        Assert.Equal(RecordingState.Completed, progress.State);
        return outputPath;
    }

    private static async Task<byte[]> RunFfmpegAsync(string ffmpegPath, string[] arguments, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo(ffmpegPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        string[] command = ["-hide_banner", "-nostdin", "-loglevel", "error", .. arguments];
        foreach (var argument in command)
            startInfo.ArgumentList.Add(argument);
        using var process = Process.Start(startInfo)!;
        using var output = new MemoryStream();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        var errorTask = process.StandardError.ReadToEndAsync(timeout.Token);
        try
        {
            await Task.WhenAll(process.StandardOutput.BaseStream.CopyToAsync(output, timeout.Token),
                errorTask, process.WaitForExitAsync(timeout.Token)).WaitAsync(timeout.Token);
            Assert.True(process.ExitCode == 0, await errorTask);
            return output.ToArray();
        }
        finally
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
    }

    private static async Task<double> ReadFrequencyAsync(string ffmpegPath, string audio, CancellationToken cancellationToken)
    {
        var pcm = await RunFfmpegAsync(ffmpegPath, ["-i", audio, "-map", "0:a:0", "-f", "s16le", "-ac", "1", "-ar", "48000", "pipe:1"], cancellationToken);
        int crossings = 0;
        int previousSign = 0;
        for (var index = 0; index + 1 < pcm.Length; index += 2)
        {
            var sign = Math.Sign(BinaryPrimitives.ReadInt16LittleEndian(pcm.AsSpan(index, 2)));
            if (sign == 0)
                continue;
            if (previousSign != 0 && sign != previousSign)
                crossings++;
            previousSign = sign;
        }
        // A 48 kHz sine wave crosses zero twice per period, with two bytes per sample.
        return crossings * 48000.0 / pcm.Length;
    }

    private sealed class SyntheticDataProtector : ICurrentUserDataProtector
    {
        public string Protect(string value) => Convert.ToBase64String(Encoding.UTF8.GetBytes(value));
        public string Unprotect(string protectedValue) => Encoding.UTF8.GetString(Convert.FromBase64String(protectedValue));
    }

    private sealed class SlowHttpStreamServer : IAsyncDisposable
    {
        private readonly byte[] media;
        private readonly TcpListener listener;
        private readonly CancellationTokenSource cancellation = new();
        private readonly Task serverTask;

        public SlowHttpStreamServer(string mediaPath)
        {
            media = File.ReadAllBytes(mediaPath);
            listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var endpoint = (IPEndPoint)listener.LocalEndpoint;
            Uri = new Uri($"http://127.0.0.1:{endpoint.Port}/synthetic.ts");
            serverTask = ServeAsync(cancellation.Token);
        }

        public Uri Uri { get; }

        public async ValueTask DisposeAsync()
        {
            await cancellation.CancelAsync();
            listener.Stop();
            try
            {
                await serverTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
            catch (SocketException)
            {
            }
            finally
            {
                cancellation.Dispose();
            }
        }

        private async Task ServeAsync(CancellationToken cancellationToken)
        {
            using var client = await listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
            await using var stream = client.GetStream();
            var header = Encoding.ASCII.GetBytes(
                "HTTP/1.1 200 OK\r\nContent-Type: video/mp2t\r\nConnection: close\r\n\r\n");
            await stream.WriteAsync(header, cancellationToken).ConfigureAwait(false);

            const int chunkSize = 188 * 40;
            while (!cancellationToken.IsCancellationRequested)
            {
                for (var offset = 0; offset < media.Length; offset += chunkSize)
                {
                    var length = Math.Min(chunkSize, media.Length - offset);
                    await stream.WriteAsync(
                        media.AsMemory(offset, length),
                        cancellationToken).ConfigureAwait(false);
                    await Task.Delay(TimeSpan.FromMilliseconds(50), cancellationToken).ConfigureAwait(false);
                }
            }
        }
    }
}
