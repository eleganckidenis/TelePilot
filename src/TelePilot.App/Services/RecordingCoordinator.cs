using System.Text.Json;
using Microsoft.Extensions.Logging;
using TelePilot.App.Models;
using TelePilot.Core.Models;
using TelePilot.Recording;
using static TelePilot.Core.Localization.Localizer;

namespace TelePilot.App.Services;

public interface IRecordingCoordinator : IAsyncDisposable
{
    event EventHandler<RecordingProgress>? ProgressChanged;

    bool IsRecording { get; }

    Task<string> StartAsync(
        Channel channel,
        string? programmeTitle,
        RecordingMode mode,
        CancellationToken cancellationToken = default);

    Task StopAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RecordingAudioTrack>> DiscoverAudioTracksAsync(
        Channel channel, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<RecordingAudioTrack>>([]);

    Task<ScheduledRecordingEntry> ScheduleAsync(
        Channel channel,
        RecordingScheduleRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ScheduledRecordingEntry>> GetScheduledAsync(
        CancellationToken cancellationToken = default);

    Task CancelScheduledAsync(Guid id, CancellationToken cancellationToken = default);
}

public sealed class RecordingCoordinator : IRecordingCoordinator
{
    private static readonly Action<ILogger, Exception?> LogRecordingShutdownFailure = LoggerMessage.Define(
        LogLevel.Warning,
        new EventId(3101, nameof(LogRecordingShutdownFailure)),
        T("Nie udało się poprawnie zamknąć aktywnego nagrywania.", "Could not finish the active recording cleanly."));

    private readonly IFfmpegLocator ffmpegLocator;
    private readonly FfmpegRecordingService recordingService;
    private readonly IAppPreferencesService preferencesService;
    private readonly IScheduledRecordingStore scheduledStore;
    private readonly ICurrentUserDataProtector dataProtector;
    private readonly IRecordingTaskScheduler taskScheduler;
    private readonly ILogger<RecordingCoordinator> logger;
    private bool disposed;

    public RecordingCoordinator(
        IFfmpegLocator ffmpegLocator,
        FfmpegRecordingService recordingService,
        IAppPreferencesService preferencesService,
        IScheduledRecordingStore scheduledStore,
        ICurrentUserDataProtector dataProtector,
        IRecordingTaskScheduler taskScheduler,
        ILogger<RecordingCoordinator> logger)
    {
        this.ffmpegLocator = ffmpegLocator ?? throw new ArgumentNullException(nameof(ffmpegLocator));
        this.recordingService = recordingService ?? throw new ArgumentNullException(nameof(recordingService));
        this.preferencesService = preferencesService ?? throw new ArgumentNullException(nameof(preferencesService));
        this.scheduledStore = scheduledStore ?? throw new ArgumentNullException(nameof(scheduledStore));
        this.dataProtector = dataProtector ?? throw new ArgumentNullException(nameof(dataProtector));
        this.taskScheduler = taskScheduler ?? throw new ArgumentNullException(nameof(taskScheduler));
        this.logger = logger ?? throw new ArgumentNullException(nameof(logger));
        recordingService.ProgressChanged += OnProgressChanged;
    }

    public event EventHandler<RecordingProgress>? ProgressChanged;

    public bool IsRecording => recordingService.IsRecording;

    public async Task<string> StartAsync(
        Channel channel,
        string? programmeTitle,
        RecordingMode mode,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(channel);
        if (!Uri.TryCreate(channel.StreamUrl, UriKind.Absolute, out var streamUri))
        {
            throw new InvalidOperationException(T("Adres strumienia wybranego kanału jest nieprawidłowy.", "The selected channel has an invalid stream address."));
        }

        var preferences = preferencesService.Current.Recording;
        var ffmpeg = await FindFfmpegAsync(cancellationToken).ConfigureAwait(false);
        var request = CreateRequest(channel, streamUri, programmeTitle, mode, preferences, DateTimeOffset.Now);
        return await recordingService.StartAsync(ffmpeg.ExecutablePath, request, cancellationToken)
            .ConfigureAwait(false);
    }

    public Task StopAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        return recordingService.StopAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RecordingAudioTrack>> DiscoverAudioTracksAsync(
        Channel channel, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(channel);
        if (!Uri.TryCreate(channel.StreamUrl, UriKind.Absolute, out var streamUri))
            throw new InvalidOperationException(T("Adres strumienia wybranego kanału jest nieprawidłowy.", "The selected channel has an invalid stream address."));

        var ffmpeg = await FindFfmpegAsync(cancellationToken).ConfigureAwait(false);
        return await FfmpegAudioProbe.DiscoverAsync(ffmpeg.ExecutablePath, streamUri, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ScheduledRecordingEntry> ScheduleAsync(
        Channel channel,
        RecordingScheduleRequest request,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(channel);
        ArgumentNullException.ThrowIfNull(request);
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(T("Planowanie nagrań przez Harmonogram zadań jest dostępne tylko w Windows.", "Recording scheduling through Task Scheduler is only available on Windows."));
        }

        if (!string.Equals(channel.Id.ToString(), request.ChannelId, StringComparison.Ordinal))
            throw new ArgumentException(T("Wybrany kanał uległ zmianie.", "The selected channel has changed."), nameof(request));

        if (request.End <= request.Start)
        {
            throw new ArgumentException(T("Czas zakończenia nagrania musi być późniejszy niż czas rozpoczęcia.", "The recording end time must be after the start time."), nameof(request));
        }

        if (request.Start <= DateTimeOffset.Now.AddSeconds(15))
        {
            throw new ArgumentException(T("Czas rozpoczęcia nagrania musi przypadać co najmniej 15 sekund w przyszłości.", "The recording start time must be at least 15 seconds in the future."), nameof(request));
        }

        if (!Uri.TryCreate(channel.StreamUrl, UriKind.Absolute, out var streamUri))
        {
            throw new InvalidOperationException(T("Adres strumienia wybranego kanału jest nieprawidłowy.", "The selected channel has an invalid stream address."));
        }

        var preferences = preferencesService.Current.Recording;
        var selectedTrack = request.Mode == RecordingMode.AudioOnly ? request.SelectedAudioTrack : null;
        var entry = new ScheduledRecordingEntry(
            Guid.NewGuid(),
            channel.PlaylistSourceId.Value,
            channel.Id.Value,
            channel.Name,
            request.ProgrammeTitle,
            request.Start,
            request.End,
            request.Mode,
            dataProtector.Protect(streamUri.AbsoluteUri),
            preferences.OutputDirectory,
            preferences.AudioFormat,
            preferences.AudioBitrateKbps,
            preferences.FileNameTemplate,
            ProtectedSelectedAudioTrack: selectedTrack is null ? null : dataProtector.Protect(JsonSerializer.Serialize(selectedTrack)));

        await scheduledStore.SaveAsync(entry, cancellationToken).ConfigureAwait(false);
        try
        {
            var applicationPath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(applicationPath))
            {
                throw new InvalidOperationException(T("Nie udało się ustalić ścieżki programu TelePilot.", "Could not determine the path to TelePilot."));
            }

            await taskScheduler.RegisterAsync(
                entry,
                applicationPath,
                preferences.WakeComputerForScheduledRecording,
                cancellationToken).ConfigureAwait(false);
            return entry;
        }
        catch
        {
            await scheduledStore.RemoveAsync(entry.Id, CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    public async Task<IReadOnlyList<ScheduledRecordingEntry>> GetScheduledAsync(
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var entries = await scheduledStore.GetAllAsync(cancellationToken).ConfigureAwait(false);
        return entries
            .Where(static entry => entry.Status != ScheduledRecordingStatus.Completed)
            .ToArray();
    }

    public async Task CancelScheduledAsync(Guid id, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        // Make the scheduled row non-runnable before deleting the OS task.
        // An early launch may already be waiting in a separate process.
        var canceled = await scheduledStore.TryTransitionAsync(id, ScheduledRecordingStatus.Scheduled,
            ScheduledRecordingStatus.Cancelled, cancellationToken: cancellationToken).ConfigureAwait(false);
        if (canceled is null)
        {
            var current = await scheduledStore.GetAsync(id, cancellationToken).ConfigureAwait(false);
            if (current?.Status == ScheduledRecordingStatus.Recording)
                throw new InvalidOperationException(T("Nie można anulować zadania, które już nagrywa.", "A task that is already recording cannot be canceled."));
            if (current?.Status == ScheduledRecordingStatus.Failed)
            {
                await scheduledStore.RemoveAsync(id, CancellationToken.None).ConfigureAwait(false);
                return;
            }
            // If OS task deletion failed last time, allow cleanup to be retried.
            if (current?.Status != ScheduledRecordingStatus.Cancelled)
                return;
            canceled = current;
        }

        try
        {
            await taskScheduler.DeleteAsync(id, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // Task Scheduler may already have expired this canceled task.
            // Retain a retryable row only while there is still time to record.
            if (canceled.End > DateTimeOffset.Now)
                throw new ScheduledRecordingCleanupException();
        }
        await scheduledStore.RemoveAsync(id, CancellationToken.None).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        recordingService.ProgressChanged -= OnProgressChanged;
        try
        {
            await recordingService.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            LogRecordingShutdownFailure(logger, exception);
        }
    }

    internal static RecordingRequest CreateRequest(
        Channel channel,
        Uri streamUri,
        string? programmeTitle,
        RecordingMode mode,
        RecordingPreferences preferences,
        DateTimeOffset startedAt,
        RecordingAudioTrack? selectedAudioTrack = null) => new(
            streamUri,
            channel.Name,
            programmeTitle,
            startedAt,
            preferences.OutputDirectory,
            mode,
            Container: StreamContainer.MpegTransportStream,
            AudioFormat: preferences.AudioFormat,
            LossyBitrateKbps: preferences.AudioBitrateKbps,
            FileNameTemplate: preferences.FileNameTemplate,
            SelectedAudioTrack: mode == RecordingMode.AudioOnly ? selectedAudioTrack : null);

    private async Task<FfmpegInstallation> FindFfmpegAsync(CancellationToken cancellationToken) =>
        await ffmpegLocator.FindAsync(preferencesService.Current.Recording.FfmpegPath, AppContext.BaseDirectory,
            cancellationToken).ConfigureAwait(false)
        ?? throw new InvalidOperationException(
            T("Nie znaleziono FFmpeg. Zainstaluj ponownie TelePilot albo wskaż ffmpeg.exe w Ustawieniach.", "FFmpeg was not found. Reinstall TelePilot or choose ffmpeg.exe in Settings."));

    private void OnProgressChanged(object? sender, RecordingProgress progress)
    {
        ProgressChanged?.Invoke(this, progress);
    }
}

internal sealed class ScheduledRecordingCleanupException : InvalidOperationException
{
    public ScheduledRecordingCleanupException() : base(T(
        "Nagranie zostało anulowane. Nie udało się usunąć zadania w Windows. Możesz ponowić usunięcie.",
        "Recording was canceled. Windows could not remove the task. You can retry removal."))
    {
    }
}

internal sealed class UnavailableRecordingCoordinator : IRecordingCoordinator
{
    public event EventHandler<RecordingProgress>? ProgressChanged
    {
        add { }
        remove { }
    }

    public bool IsRecording => false;

    public Task<string> StartAsync(
        Channel channel,
        string? programmeTitle,
        RecordingMode mode,
        CancellationToken cancellationToken = default) =>
        Task.FromException<string>(new InvalidOperationException(T("Nagrywanie nie zostało skonfigurowane.", "Recording is not configured.")));

    public Task StopAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<ScheduledRecordingEntry> ScheduleAsync(
        Channel channel,
        RecordingScheduleRequest request,
        CancellationToken cancellationToken = default) =>
        Task.FromException<ScheduledRecordingEntry>(new InvalidOperationException(T("Planowanie nagrań nie zostało skonfigurowane.", "Recording scheduling is not configured.")));

    public Task<IReadOnlyList<ScheduledRecordingEntry>> GetScheduledAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ScheduledRecordingEntry>>([]);

    public Task CancelScheduledAsync(Guid id, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
