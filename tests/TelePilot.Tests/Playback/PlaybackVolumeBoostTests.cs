using Microsoft.Extensions.Logging.Abstractions;
using TelePilot.Core.Models;
using TelePilot.Infrastructure;
using TelePilot.Playback;

namespace TelePilot.Tests.Playback;

public sealed class PlaybackVolumeBoostTests
{
    [Fact]
    public async Task OptInRaisesOnlyTheCeilingAndPersistsAcrossRestarts()
    {
        var path = Path.Combine(Path.GetTempPath(), $"telepilot-boost-{Guid.NewGuid():N}.json");
        var token = TestContext.Current.CancellationToken;
        var storeLogger = NullLogger<JsonSettingsStore<PlaybackAudioSettings>>.Instance;
        static void RejectNativeStartup() => throw new InvalidOperationException("Volume settings should not initialize VLC.");

        try
        {
            // Older versions stored only volume and mute. The new setting must start disabled.
            await File.WriteAllTextAsync(path, """{"volume":65,"isMuted":true}""", token);
            using (var store = new PlaybackAudioSettingsStore(path, storeLogger))
            {
                await using var player = new LibVlcPlaybackService(NullLogger<LibVlcPlaybackService>.Instance, RejectNativeStartup, store);
                await player.GetPositionAsync(token); // Wait behind the queued audio settings load.
                Assert.False(player.Current.IsVolumeBoostEnabled);
                Assert.Equal(65, player.Current.Volume);
                Assert.True(player.Current.IsMuted);
                await player.SetVolumeAsync(135, token);
                Assert.Equal(100, player.Current.Volume);
                await player.SetVolumeAsync(65, token);
                await player.SetVolumeBoostEnabledAsync(true, token);
                Assert.Equal(65, player.Current.Volume);
                Assert.True(player.Current.IsMuted);
                await player.SetVolumeAsync(200, token);
                Assert.Equal(200, player.Current.Volume);
                await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => player.SetVolumeAsync(201, token));
            }

            using (var store = new PlaybackAudioSettingsStore(path, storeLogger))
            {
                await using var player = new LibVlcPlaybackService(NullLogger<LibVlcPlaybackService>.Instance, RejectNativeStartup, store);
                await player.GetPositionAsync(token);
                Assert.True(player.Current.IsVolumeBoostEnabled);
                Assert.Equal(200, player.Current.Volume);
                var disable = player.SetVolumeBoostEnabledAsync(false, token);
                var queuedVolume = player.SetVolumeAsync(145, token);
                await Task.WhenAll(disable, queuedVolume);
                Assert.False(player.Current.IsVolumeBoostEnabled);
                Assert.Equal(100, player.Current.Volume);
                Assert.True(player.Current.IsMuted);
            }

            using var finalStore = new PlaybackAudioSettingsStore(path, storeLogger);
            Assert.Equal(new PlaybackAudioSettings(100, true), await finalStore.LoadAsync(token));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(105, 102)]
    [InlineData(125, 108)]
    [InlineData(150, 114)]
    [InlineData(200, 126)]
    public void BoostedWindowsVolumeMapsToActualVlcAmplification(int percent, int nativePercent)
    {
        Assert.Equal(nativePercent, LibVlcPlaybackService.ToNativeWindowsVolume(percent));
        Assert.InRange(100 * Math.Pow(nativePercent / 100d, 3), percent - 2, percent + 2);
    }
}
