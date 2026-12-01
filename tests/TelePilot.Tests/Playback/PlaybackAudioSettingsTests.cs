using Microsoft.Extensions.Logging.Abstractions;
using TelePilot.Core.Contracts;
using TelePilot.Core.Models;
using TelePilot.Infrastructure;
using TelePilot.Playback;

namespace TelePilot.Tests.Playback;

public sealed class PlaybackAudioSettingsTests
{
    [Fact]
    public void WindowsVolumeCompensatesForCubedNativeGain()
    {
        Assert.Equal(0, LibVlcPlaybackService.ToNativeWindowsVolume(0));
        Assert.Equal(100, LibVlcPlaybackService.ToNativeWindowsVolume(100));

        var previousNativeVolume = 0;
        for (var volume = 1; volume <= 100; volume++)
        {
            var nativeVolume = LibVlcPlaybackService.ToNativeWindowsVolume(volume);
            Assert.InRange(nativeVolume, Math.Max(previousNativeVolume, 1), 100);
            var effectiveVolume = 100 * Math.Pow(nativeVolume / 100d, 3);
            Assert.InRange(effectiveVolume, volume - 1.5, volume + 1.5);
            previousNativeVolume = nativeVolume;
        }
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(37, false)]
    public async Task AudioSettingsAreSavedInCommandOrderAndRestoredBeforePreparingNativePlayback(
        int volume, bool muted)
    {
        var file = Path.Combine(Path.GetTempPath(), $"telepilot-audio-{Guid.NewGuid():N}.json");
        var cancellationToken = TestContext.Current.CancellationToken;
        var logger = NullLogger<LibVlcPlaybackService>.Instance;
        var storeLogger = NullLogger<JsonSettingsStore<PlaybackAudioSettings>>.Instance;
        static void RejectUnexpectedInitialization() =>
            throw new InvalidOperationException("The audio preferences should not initialize native playback.");

        try
        {
            using (var firstStore = new PlaybackAudioSettingsStore(file, storeLogger))
            {
                await using var first = new LibVlcPlaybackService(logger, RejectUnexpectedInitialization, firstStore);
                await first.GetPositionAsync(cancellationToken); // Wait behind the startup settings load.
                Assert.Equal(100, first.Current.Volume);
                Assert.False(first.Current.IsMuted);

                var initialVolume = first.SetVolumeAsync(75, cancellationToken);
                var finalVolume = first.SetVolumeAsync(volume, cancellationToken);
                var finalMute = first.SetMutedAsync(muted, cancellationToken);
                await first.DisposeAsync();
                await Task.WhenAll(initialVolume, finalVolume, finalMute);
            }

            using var nextStore = new PlaybackAudioSettingsStore(file, storeLogger);
            await using var next = new LibVlcPlaybackService(logger, RejectUnexpectedInitialization, nextStore);
            await next.GetPositionAsync(cancellationToken);
            Assert.Equal(volume, next.Current.Volume);
            Assert.Equal(muted, next.Current.IsMuted);
            Assert.Equal(PlaybackState.Idle, next.Current.State);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task SlowStorageDoesNotBlockPlaybackCommandsAndShutdownSavesTheLatestAudioSettings(
        int failSaveAttempt)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var timeout = TimeSpan.FromSeconds(5);
        var store = new GatedAudioSettingsStore { FailSaveAttempt = failSaveAttempt };
        var service = new LibVlcPlaybackService(NullLogger<LibVlcPlaybackService>.Instance,
            () => throw new InvalidOperationException("Native playback should not be initialized."), store);
        Task? shutdown = null;
        try
        {
            var firstVolume = service.SetVolumeAsync(75, cancellationToken);
            await store.FirstSaveStarted.Task.WaitAsync(timeout, cancellationToken);

            var intermediateVolume = service.SetVolumeAsync(50, cancellationToken);
            var finalMute = service.SetMutedAsync(true, cancellationToken);
            var finalVolume = service.SetVolumeAsync(33, cancellationToken);
            var position = service.GetPositionAsync(cancellationToken);
            await Task.WhenAll(firstVolume, intermediateVolume, finalMute, finalVolume, position)
                .WaitAsync(timeout, cancellationToken);
            Assert.Equal(33, service.Current.Volume);
            Assert.True(service.Current.IsMuted);
            Assert.Null(await position);

            shutdown = service.DisposeAsync().AsTask();
            Assert.False(shutdown.IsCompleted);
        }
        finally
        {
            store.AllowFirstSave.TrySetResult();
            await (shutdown ?? service.DisposeAsync().AsTask()).WaitAsync(timeout, cancellationToken);
        }

        Assert.Equal(failSaveAttempt == 1
            ? [new PlaybackAudioSettings(33, true)]
            : [new PlaybackAudioSettings(75), new PlaybackAudioSettings(33, true)], store.Writes);
        Assert.Equal(failSaveAttempt == 2 ? 3 : 2, store.SaveAttempts);
    }

    internal sealed class GatedAudioSettingsStore : IPlaybackAudioSettingsStore
    {
        public TaskCompletionSource FirstSaveStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource AllowFirstSave { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public List<PlaybackAudioSettings> Writes { get; } = [];
        public int FailSaveAttempt { get; init; }
        public int SaveAttempts { get; private set; }

        public Task<PlaybackAudioSettings> LoadAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new PlaybackAudioSettings());

        public async Task SaveAsync(PlaybackAudioSettings settings, CancellationToken cancellationToken)
        {
            SaveAttempts++;
            if (SaveAttempts == 1)
            {
                FirstSaveStarted.SetResult();
                await AllowFirstSave.Task.WaitAsync(cancellationToken);
            }

            if (SaveAttempts == FailSaveAttempt)
            {
                throw new IOException("Synthetic failure writing audio settings.");
            }

            Writes.Add(settings);
        }
    }
}
