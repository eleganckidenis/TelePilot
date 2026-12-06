using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using TelePilot.Core.Models;
using TelePilot.Playback;

namespace TelePilot.Tests.Playback;

[Collection(nameof(NativePlaybackTestGroup))]
public sealed class PlaybackChannelSwitchIntegrationTests
{
    [Fact]
    public async Task SwitchFromStalledHttpChannelStartsTheReplacementWithoutRestarting()
    {
        if (!OperatingSystem.IsWindows() || Environment.GetEnvironmentVariable("TELEPILOT_RUN_PLAYBACK_INTEGRATION") != "1")
        {
            Assert.Skip("Requires Windows and TELEPILOT_RUN_PLAYBACK_INTEGRATION=1; this test uses only local synthetic media.");
            return;
        }

        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        lifetime.CancelAfter(TimeSpan.FromSeconds(25));
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        var fixture = Path.Combine(Path.GetTempPath(), $"telepilot-switch-{Guid.NewGuid():N}.wav");

        // 30 seconds of silence. The HTTP server delivers the header and only
        // its first three seconds, leaving the connection open with no EOF.
        // A separate local file is the healthy channel.
        var wav = CreateSilentWav();
        await File.WriteAllBytesAsync(fixture, wav, lifetime.Token);
        var serving = ServeStalledPrefixAsync(server, wav, lifetime.Token);
        try
        {
            await using var player = new LibVlcPlaybackService(NullLogger<LibVlcPlaybackService>.Instance);
            try
            {
                await player.PrepareAsync(lifetime.Token);
                Assert.True(player.MediaPlayer.SetAudioOutput("dummy"));
                await player.SetVolumeAsync(0, lifetime.Token);
                await player.SetMutedAsync(true, lifetime.Token);
                var source = PlaylistSourceId.New();
                var port = ((IPEndPoint)server.LocalEndpoint).Port;
                var stalled = new Channel(ChannelId.New(), source, "Stalled channel", $"http://127.0.0.1:{port}/stall.wav");
                var healthy = new Channel(ChannelId.New(), source, "Healthy channel", new Uri(fixture).AbsoluteUri);
                Assert.True((await player.PlayAsync(stalled, new(), lifetime.Token)).IsSuccess);
                await WaitForAsync(() => player.Current.State == PlaybackState.Playing, lifetime.Token);
                // Let the buffered prefix run out while the server remains open.
                await Task.Delay(TimeSpan.FromSeconds(4), lifetime.Token);

                Assert.True((await player.PlayAsync(healthy, new(IsLive: false), lifetime.Token)
                    .WaitAsync(TimeSpan.FromSeconds(6), lifetime.Token)).IsSuccess);
                await WaitForAsync(() => player.Current is { State: PlaybackState.Playing, ChannelId: var id } && id == healthy.Id,
                    lifetime.Token);
                await Task.Delay(750, lifetime.Token);
                Assert.Equal(healthy.Id, player.Current.ChannelId);
                Assert.Equal(PlaybackState.Playing, player.Current.State);
                await player.StopAsync(lifetime.Token);
                Assert.Equal(PlaybackState.Idle, player.Current.State);
                using var media = player.MediaPlayer.Media;
                Assert.Null(media);
            }
            finally
            {
                // Release the synthetic peer before native disposal even if
                // a regression caused the new request to time out.
                await lifetime.CancelAsync();
                server.Stop();
                await serving;
            }
        }
        finally
        {
            File.Delete(fixture);
        }
    }

    private static async Task ServeStalledPrefixAsync(TcpListener server, byte[] wav, CancellationToken token)
    {
        try
        {
            using var client = await server.AcceptTcpClientAsync(token);
            await using var stream = client.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
            while (!string.IsNullOrEmpty(await reader.ReadLineAsync(token))) { }
            var header = Encoding.ASCII.GetBytes(
                $"HTTP/1.1 200 OK\r\nContent-Type: audio/wav\r\nContent-Length: {wav.Length}\r\nConnection: close\r\n\r\n");
            await stream.WriteAsync(header, token);
            await stream.WriteAsync(wav.AsMemory(0, 44 + 48_000 * 2 * 3), token);
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (SocketException) when (token.IsCancellationRequested) { }
        catch (IOException) when (token.IsCancellationRequested) { }
    }

    private static byte[] CreateSilentWav()
    {
        const int rate = 48_000;
        const int dataBytes = rate * 2 * 30;
        var wav = new byte[44 + dataBytes];
        "RIFF"u8.CopyTo(wav);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(4), 36 + dataBytes);
        "WAVEfmt "u8.CopyTo(wav.AsSpan(8));
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(16), 16);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(20), 1);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(22), 1);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(24), rate);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(28), rate * 2);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(32), 2);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(34), 16);
        "data"u8.CopyTo(wav.AsSpan(36));
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(40), dataBytes);
        return wav;
    }

    private static async Task WaitForAsync(Func<bool> condition, CancellationToken cancellationToken)
    {
        while (!condition()) await Task.Delay(25, cancellationToken);
    }
}
