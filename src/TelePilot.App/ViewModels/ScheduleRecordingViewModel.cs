using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TelePilot.App.Models;
using TelePilot.Recording;
using static TelePilot.Core.Localization.Localizer;

namespace TelePilot.App.ViewModels;

public sealed class ScheduleRecordingViewModel : ObservableObject
{
    private readonly Func<string, CancellationToken, Task<IReadOnlyList<RecordingAudioTrack>>>? discoverAudioTracks;
    private ChannelListItemViewModel selectedChannel;
    private DateTime? startDate;
    private DateTime? endDate;
    private string startTime;
    private string endTime;
    private DateTimeOffset initialStart;
    private DateTimeOffset initialEnd;
    private RecordingModeOption selectedMode;
    private string validationMessage = string.Empty;
    private string? programmeTitle;
    private CancellationTokenSource? activeDiscovery;
    private IReadOnlyList<RecordingAudioTrackOption> audioTracks = [];
    private RecordingAudioTrackOption? selectedAudioTrack;
    private string audioTrackStatus = string.Empty;

    public ScheduleRecordingViewModel(
        IEnumerable<ChannelListItemViewModel> channels,
        string initialChannelId,
        DateTimeOffset start,
        DateTimeOffset end,
        string? programmeTitle = null,
        Func<string, CancellationToken, Task<IReadOnlyList<RecordingAudioTrack>>>? discoverAudioTracks = null)
    {
        Channels = channels?.ToArray() ?? throw new ArgumentNullException(nameof(channels));
        if (Channels.Count == 0)
        {
            throw new ArgumentException(T("Do zaplanowania nagrania potrzebny jest co najmniej jeden kanał.", "At least one channel is needed to schedule a recording."), nameof(channels));
        }

        Modes =
        [
            new RecordingModeOption(RecordingMode.StreamCopy, T("Wideo w oryginalnym formacie TS", "Video in the original TS format")),
            new RecordingModeOption(RecordingMode.AudioOnly, T("Tylko audio", "Audio only")),
        ];
        selectedChannel = Channels.FirstOrDefault(channel => channel.Id == initialChannelId) ?? Channels[0];
        var localStart = start.ToLocalTime();
        var localEnd = end.ToLocalTime();
        initialStart = localStart;
        initialEnd = localEnd;
        startDate = localStart.Date;
        endDate = localEnd.Date;
        startTime = localStart.ToString("HH:mm", CultureInfo.InvariantCulture);
        endTime = localEnd.ToString("HH:mm", CultureInfo.InvariantCulture);
        selectedMode = Modes[0];
        this.programmeTitle = string.IsNullOrWhiteSpace(programmeTitle) ? null : programmeTitle.Trim();
        this.discoverAudioTracks = discoverAudioTracks;
        SaveCommand = new RelayCommand(Save);
        CancelCommand = new RelayCommand(() =>
        {
            CancelAudioTrackDiscovery();
            CloseRequested?.Invoke(this, null);
        });
        RetryAudioTracksCommand = new RelayCommand(StartAudioTrackDiscovery);
    }

    public event EventHandler<RecordingScheduleRequest?>? CloseRequested;

    public IReadOnlyList<ChannelListItemViewModel> Channels { get; }

    public IReadOnlyList<RecordingModeOption> Modes { get; }

    public string? ProgrammeTitle => programmeTitle;

    public string ProgrammeLabel => ProgrammeTitle is null ? T("Nagranie ręczne", "Manual recording")
        : T($"Audycja: {ProgrammeTitle}", $"Programme: {ProgrammeTitle}");

    public ChannelListItemViewModel SelectedChannel
    {
        get => selectedChannel;
        set
        {
            if (value is null || !SetProperty(ref selectedChannel, value))
                return;
            if (programmeTitle is not null)
            {
                programmeTitle = null;
                OnPropertyChanged(nameof(ProgrammeTitle));
                OnPropertyChanged(nameof(ProgrammeLabel));
                TryGetScheduleTimes(DateTimeOffset.Now, null, out var start, out var end);
                initialStart = start.ToLocalTime();
                initialEnd = end.ToLocalTime();
                StartDate = start.LocalDateTime.Date;
                EndDate = end.LocalDateTime.Date;
                StartTime = start.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);
                EndTime = end.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);
            }
            ValidationMessage = string.Empty;
            StartAudioTrackDiscovery();
        }
    }

    public DateTime? StartDate
    {
        get => startDate;
        set => SetProperty(ref startDate, value?.Date);
    }

    public DateTime? EndDate
    {
        get => endDate;
        set => SetProperty(ref endDate, value?.Date);
    }

    public string StartTime
    {
        get => startTime;
        set => SetProperty(ref startTime, value ?? string.Empty);
    }

    public string EndTime
    {
        get => endTime;
        set => SetProperty(ref endTime, value ?? string.Empty);
    }

    public RecordingModeOption SelectedMode
    {
        get => selectedMode;
        set
        {
            if (value is null || !SetProperty(ref selectedMode, value))
                return;
            OnPropertyChanged(nameof(IsAudioOnly));
            ValidationMessage = string.Empty;
            StartAudioTrackDiscovery();
        }
    }

    public bool IsAudioOnly => SelectedMode.Mode == RecordingMode.AudioOnly;

    public IReadOnlyList<RecordingAudioTrackOption> AudioTracks => audioTracks;

    public bool HasAudioTracks => AudioTracks.Count > 0;

    public bool CanRetryAudioTrackDiscovery => IsAudioOnly && activeDiscovery is null && !HasAudioTracks;

    public string RetryAudioTracksLabel { get; } = T("Wczytaj ponownie ścieżki dźwiękowe", "Reload audio tracks");

    public RecordingAudioTrackOption? SelectedAudioTrack
    {
        get => selectedAudioTrack;
        set => SetProperty(ref selectedAudioTrack, value);
    }

    public string AudioTrackStatus
    {
        get => audioTrackStatus;
        private set => SetProperty(ref audioTrackStatus, value);
    }

    public string ValidationMessage
    {
        get => validationMessage;
        private set => SetProperty(ref validationMessage, value);
    }

    public IRelayCommand SaveCommand { get; }

    public IRelayCommand CancelCommand { get; }

    public IRelayCommand RetryAudioTracksCommand { get; }

    internal Task AudioTrackDiscovery { get; private set; } = Task.CompletedTask;

    internal void CancelAudioTrackDiscovery()
    {
        var oldDiscovery = activeDiscovery;
        activeDiscovery = null;
        oldDiscovery?.Cancel();
    }

    private void StartAudioTrackDiscovery()
    {
        CancelAudioTrackDiscovery();
        SelectedAudioTrack = null;
        SetAudioTracks([]);
        AudioTrackStatus = string.Empty;
        if (!IsAudioOnly)
        {
            OnPropertyChanged(nameof(CanRetryAudioTrackDiscovery));
            return;
        }

        var probeCancellation = new CancellationTokenSource();
        activeDiscovery = probeCancellation;
        OnPropertyChanged(nameof(CanRetryAudioTrackDiscovery));
        AudioTrackStatus = T("Wczytywanie ścieżek dźwiękowych…", "Loading audio tracks…");
        AudioTrackDiscovery = LoadAudioTracksAsync(SelectedChannel.Id, probeCancellation);
    }

    private async Task LoadAudioTracksAsync(string channelId, CancellationTokenSource discovery)
    {
        try
        {
            IReadOnlyList<RecordingAudioTrack> tracks = discoverAudioTracks is null
                ? [] : await discoverAudioTracks(channelId, discovery.Token);
            if (!ReferenceEquals(activeDiscovery, discovery))
                return;

            var options = tracks.Select((track, index) => new RecordingAudioTrackOption(track, index + 1)).ToArray();
            SetAudioTracks(options);
            SelectedAudioTrack = options.FirstOrDefault();
            AudioTrackStatus = options.Length == 0
                ? T("Kanał nie udostępnił ścieżek dźwiękowych.", "The channel provided no audio tracks.")
                : T($"Dostępne ścieżki dźwiękowe: {options.Length}.", $"Available audio tracks: {options.Length}.");
        }
        catch (OperationCanceledException) when (discovery.IsCancellationRequested)
        {
        }
        catch (Exception)
        {
            if (ReferenceEquals(activeDiscovery, discovery))
                AudioTrackStatus = T("Nie udało się odczytać ścieżek dźwiękowych. Spróbuj ponownie.", "Could not read the audio tracks. Try again.");
        }
        finally
        {
            if (ReferenceEquals(activeDiscovery, discovery))
            {
                activeDiscovery = null;
                OnPropertyChanged(nameof(CanRetryAudioTrackDiscovery));
            }
            discovery.Dispose();
        }
    }

    private void SetAudioTracks(IReadOnlyList<RecordingAudioTrackOption> tracks)
    {
        if (SetProperty(ref audioTracks, tracks, nameof(AudioTracks)))
            OnPropertyChanged(nameof(HasAudioTracks));
    }

    private void Save()
    {
        if (!TryCreateLocalDateTime(StartDate, StartTime, initialStart, out var startValue))
        {
            ValidationMessage = T("Wpisz prawidłową datę i godzinę rozpoczęcia w formacie GG:mm.", "Enter a valid start date and time in HH:mm format.");
            return;
        }

        if (!TryCreateLocalDateTime(EndDate, EndTime, initialEnd, out var endValue))
        {
            ValidationMessage = T("Wpisz prawidłową datę i godzinę zakończenia w formacie GG:mm.", "Enter a valid end date and time in HH:mm format.");
            return;
        }

        if (startValue <= DateTimeOffset.Now.AddSeconds(15))
        {
            ValidationMessage = T("Nagranie musi rozpocząć się co najmniej 15 sekund w przyszłości.", "The recording must start at least 15 seconds in the future.");
            return;
        }

        if (endValue <= startValue)
        {
            ValidationMessage = T("Zakończenie nagrania musi przypadać po jego rozpoczęciu.", "The recording must end after it starts.");
            return;
        }

        RecordingAudioTrack? track = null;
        if (IsAudioOnly)
        {
            if (SelectedAudioTrack is null || !AudioTracks.Contains(SelectedAudioTrack))
            {
                ValidationMessage = T("Wybierz ścieżkę dźwiękową wybranego kanału.", "Choose an audio track for the selected channel.");
                return;
            }
            try
            {
                track = FfmpegAudioProbe.CaptureSelection(SelectedAudioTrack.Track, AudioTracks.Select(option => option.Track).ToArray());
            }
            catch (SelectedRecordingAudioTrackException exception)
            {
                ValidationMessage = exception.Message;
                return;
            }
        }

        ValidationMessage = string.Empty;
        CloseRequested?.Invoke(
            this,
            new RecordingScheduleRequest(
                SelectedChannel.Id,
                SelectedChannel.Name,
                startValue,
                endValue,
                SelectedMode.Mode,
                ProgrammeTitle,
                track));
    }

    internal static bool TryGetScheduleTimes(DateTimeOffset now, ProgramItemViewModel? programme,
        out DateTimeOffset start, out DateTimeOffset end)
    {
        // The dialog edits whole minutes, so suggest a safe future minute and
        // keep both displayed limits inside the selected programme.
        var minimumStart = RoundDownToMinute(now).AddMinutes(2);
        start = minimumStart;
        if (programme is null)
        {
            end = start.AddHours(1);
            return true;
        }

        if (programme.Start > minimumStart)
        {
            var rounded = RoundDownToMinute(programme.Start);
            start = rounded == programme.Start ? rounded : rounded.AddMinutes(1);
        }
        end = programme.End is { } programmeEnd ? RoundDownToMinute(programmeEnd) : start.AddHours(1);
        return end > start;
    }

    private static DateTimeOffset RoundDownToMinute(DateTimeOffset time) =>
        time.AddTicks(-(time.Ticks % TimeSpan.TicksPerMinute));

    private static bool TryCreateLocalDateTime(DateTime? date, string timeText, DateTimeOffset initial, out DateTimeOffset value)
    {
        value = default;
        if (date is null
            || !TimeOnly.TryParseExact(
                timeText?.Trim(),
                "HH:mm",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var time))
        {
            return false;
        }

        var local = DateTime.SpecifyKind(date.Value.Date + time.ToTimeSpan(), DateTimeKind.Unspecified);
        var timeZone = TimeZoneInfo.Local;
        if (timeZone.IsInvalidTime(local))
            return false;

        // The Guide has an exact instant even if this hour occurs twice locally.
        var offset = RoundDownToMinute(initial).DateTime == local && timeZone.IsAmbiguousTime(local)
            && timeZone.GetAmbiguousTimeOffsets(local).Contains(initial.Offset)
            ? initial.Offset : timeZone.GetUtcOffset(local);
        value = new DateTimeOffset(local, offset);
        return true;
    }
}

public sealed record RecordingModeOption(RecordingMode Mode, string Name)
{
    public override string ToString() => Name;
}

public sealed record RecordingAudioTrackOption(RecordingAudioTrack Track, int Number)
{
    public string Name => string.Join(", ", new[]
    {
        T($"Ścieżka {Number}", $"Track {Number}"), Track.Language, Track.Title, Track.Codec, Track.ChannelLayout,
    }.Where(part => !string.IsNullOrWhiteSpace(part)));

    public override string ToString() => Name;
}
