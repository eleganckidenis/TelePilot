using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using static TelePilot.Core.Localization.Localizer;

namespace TelePilot.App.ViewModels;

public sealed class ProgramGuideViewModel : ObservableObject, IDisposable
{
    private readonly Func<string, DateOnly, string?, CancellationToken, Task<IReadOnlyList<ProgramItemViewModel>>> loadPrograms;
    private readonly Func<string, CancellationToken, Task> playChannel;
    private readonly Func<CancellationToken, Task> refreshGuide;
    private readonly Func<string, ProgramItemViewModel?, Task>? scheduleRecording;
    private readonly AsyncRelayCommand loadCommand;
    private readonly AsyncRelayCommand refreshCommand;
    private readonly AsyncRelayCommand playChannelCommand;
    private readonly AsyncRelayCommand previousDayCommand;
    private readonly AsyncRelayCommand nextDayCommand;
    private readonly AsyncRelayCommand goToNowCommand;
    private readonly AsyncRelayCommand scheduleProgrammeCommand;
    private readonly AsyncRelayCommand scheduleChannelCommand;
    private readonly CancellationTokenSource lifetimeCancellation = new();
    private CancellationTokenSource? activeLoad;
    private ChannelListItemViewModel? selectedChannel;
    private ProgramItemViewModel? selectedProgram;
    private DateTime? selectedDate;
    private DateOnly? displayedDate;
    private string? displayedQuery;
    private string searchText = string.Empty;
    private string statusMessage = T("Wybierz kanał i datę.", "Choose a channel and date.");
    private bool disposed;

    public ProgramGuideViewModel(
        IEnumerable<ChannelListItemViewModel> channels,
        Func<string, DateOnly, string?, CancellationToken, Task<IReadOnlyList<ProgramItemViewModel>>> loadPrograms,
        Func<string, CancellationToken, Task> playChannel,
        Func<CancellationToken, Task> refreshGuide,
        DateTimeOffset? initialDate = null,
        string? initialChannelId = null,
        Func<string, ProgramItemViewModel?, Task>? scheduleRecording = null)
    {
        ArgumentNullException.ThrowIfNull(channels);
        this.loadPrograms = loadPrograms ?? throw new ArgumentNullException(nameof(loadPrograms));
        this.playChannel = playChannel ?? throw new ArgumentNullException(nameof(playChannel));
        this.refreshGuide = refreshGuide ?? throw new ArgumentNullException(nameof(refreshGuide));
        this.scheduleRecording = scheduleRecording;

        Channels = new ObservableCollection<ChannelListItemViewModel>(channels);
        Programs = [];
        selectedDate = initialDate?.ToLocalTime().Date ?? DateTime.Today;
        loadCommand = new AsyncRelayCommand(LoadAsync, CanLoad);
        refreshCommand = new AsyncRelayCommand(RefreshAsync);
        playChannelCommand = new AsyncRelayCommand(PlaySelectedChannelAsync, () => SelectedChannel is not null);
        previousDayCommand = new AsyncRelayCommand(() => ChangeDayAsync(-1), () => CanChangeDay(-1));
        nextDayCommand = new AsyncRelayCommand(() => ChangeDayAsync(1), () => CanChangeDay(1));
        goToNowCommand = new AsyncRelayCommand(GoToNowAsync, () => SelectedChannel is not null);
        scheduleProgrammeCommand = new AsyncRelayCommand(
            ScheduleSelectedProgrammeAsync,
            () => this.scheduleRecording is not null && SelectedChannel is not null && SelectedProgram is not null);
        scheduleChannelCommand = new AsyncRelayCommand(
            ScheduleSelectedChannelAsync,
            () => this.scheduleRecording is not null && SelectedChannel is not null);
        SelectedChannel = string.IsNullOrWhiteSpace(initialChannelId)
            ? Channels.FirstOrDefault()
            : Channels.FirstOrDefault(channel => channel.Id == initialChannelId) ?? Channels.FirstOrDefault();
    }

    public ObservableCollection<ChannelListItemViewModel> Channels { get; }

    public ObservableCollection<ProgramItemViewModel> Programs { get; }

    public ChannelListItemViewModel? SelectedChannel
    {
        get => selectedChannel;
        set
        {
            if (SetProperty(ref selectedChannel, value))
            {
                SelectedProgram = null;
                Programs.Clear();
                OnPropertyChanged(nameof(ChannelSelectorAccessibleName));
                loadCommand.NotifyCanExecuteChanged();
                playChannelCommand.NotifyCanExecuteChanged();
                NotifyDateCommandStates();
                scheduleProgrammeCommand.NotifyCanExecuteChanged();
                scheduleChannelCommand.NotifyCanExecuteChanged();
                _ = LoadAsync();
            }
        }
    }

    public ProgramItemViewModel? SelectedProgram
    {
        get => selectedProgram;
        set
        {
            if (SetProperty(ref selectedProgram, value))
            {
                OnPropertyChanged(nameof(SelectedProgramDetails));
                scheduleProgrammeCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public DateTime? SelectedDate
    {
        get => selectedDate;
        set
        {
            var date = value?.Date;
            if (SetProperty(ref selectedDate, date))
            {
                OnPropertyChanged(nameof(DateSelectorAccessibleName));
                NotifyDateCommandStates();
            }
        }
    }

    public string SearchText
    {
        get => searchText;
        set => SetProperty(ref searchText, value ?? string.Empty);
    }

    public string StatusMessage
    {
        get => statusMessage;
        private set => SetProperty(ref statusMessage, value);
    }

    public string SelectedProgramDetails => SelectedProgram?.Details ?? T("Wybierz audycję, aby poznać szczegóły.", "Choose a program to see its details.");

    public string ChannelSelectorAccessibleName => SelectedChannel is null
        ? T("Kanał programu telewizyjnego, nie wybrano", "TV guide channel, none selected")
        : T($"Kanał programu telewizyjnego, wybrano: {SelectedChannel.Name}, grupa: {SelectedChannel.Group}", $"TV guide channel, selected: {SelectedChannel.Name}, group: {SelectedChannel.Group}");

    public string DateSelectorAccessibleName => SelectedDate is null
        ? T("Data programu telewizyjnego, nie wpisano prawidłowej daty", "TV guide date, no valid date entered")
        : T($"Data programu telewizyjnego, wybrano: {SelectedDate.Value:dddd, d MMMM yyyy}", $"TV guide date, selected: {SelectedDate.Value:dddd, d MMMM yyyy}");

    public IAsyncRelayCommand LoadCommand => loadCommand;

    public IAsyncRelayCommand RefreshCommand => refreshCommand;

    public IAsyncRelayCommand PlayChannelCommand => playChannelCommand;

    public IAsyncRelayCommand PreviousDayCommand => previousDayCommand;

    public IAsyncRelayCommand NextDayCommand => nextDayCommand;

    public IAsyncRelayCommand GoToNowCommand => goToNowCommand;

    public IAsyncRelayCommand ScheduleProgrammeCommand => scheduleProgrammeCommand;

    public IAsyncRelayCommand ScheduleChannelCommand => scheduleChannelCommand;

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        lifetimeCancellation.Cancel();
        lifetimeCancellation.Dispose();
        activeLoad?.Cancel();
        activeLoad?.Dispose();
        activeLoad = null;
    }

    private bool CanLoad()
    {
        return SelectedChannel is not null && SelectedDate is not null;
    }

    private Task LoadAsync() => LoadAsync(selectCurrentOnly: false);

    private async Task LoadAsync(bool selectCurrentOnly)
    {
        if (disposed)
        {
            return;
        }

        activeLoad?.Cancel();
        activeLoad?.Dispose();
        if (SelectedChannel is null || SelectedDate is null)
        {
            activeLoad = null;
            StatusMessage = T("Wybierz kanał i datę.", "Choose a channel and date.");
            return;
        }

        activeLoad = new CancellationTokenSource();
        var token = activeLoad.Token;
        var channel = SelectedChannel;
        var date = DateOnly.FromDateTime(SelectedDate.Value);
        var query = string.IsNullOrWhiteSpace(SearchText) ? null : SearchText.Trim();

        // A date edit alone is not a request. Once submitted, the previous
        // listing must not remain available to the recording commands.
        if (displayedDate != date || displayedQuery != query || selectCurrentOnly)
        {
            SelectedProgram = null;
            Programs.Clear();
        }
        try
        {
            StatusMessage = T("Wczytywanie programu…", "Loading TV guide…");
            var result = await loadPrograms(channel.Id, date, query, token);
            token.ThrowIfCancellationRequested();

            displayedDate = date;
            displayedQuery = query;
            Programs.Clear();
            foreach (var program in result)
            {
                Programs.Add(program);
            }

            var current = Programs.FirstOrDefault(program => program.IsNow);
            SelectedProgram = current ?? (selectCurrentOnly ? null : Programs.FirstOrDefault());
            if (selectCurrentOnly && current is null)
            {
                StatusMessage = T($"Kanał {channel.Name}: brak aktualnie emitowanej audycji.", $"{channel.Name}: no program is on air now.");
                return;
            }

            var context = T($"{date:dddd, d MMMM yyyy}, kanał {channel.Name}", $"{date:dddd, d MMMM yyyy}, channel {channel.Name}");
            StatusMessage = Programs.Count == 0
                ? T($"{context}: brak audycji.", $"{context}: no programs.")
                : T($"{context}: wczytano {Programs.Count} audycji.", $"{context}: loaded {Programs.Count} programs.");
        }
        catch (Exception) when (token.IsCancellationRequested)
        {
        }
        catch (Exception)
        {
            StatusMessage = T("Nie udało się wczytać programu. Spróbuj ponownie lub odśwież dane EPG.", "Could not load the TV guide. Try again or refresh the EPG.");
        }
    }

    private async Task RefreshAsync()
    {
        if (disposed)
        {
            return;
        }

        try
        {
            StatusMessage = T("Odświeżanie programu…", "Refreshing TV guide…");
            await refreshGuide(lifetimeCancellation.Token);
            await LoadAsync();
        }
        catch (OperationCanceledException)
        {
            if (!disposed)
            {
                StatusMessage = T("Anulowano odświeżanie programu.", "TV guide refresh canceled.");
            }
        }
        catch (Exception)
        {
            if (!disposed)
            {
                StatusMessage = T("Nie udało się odświeżyć programu. Sprawdź źródło EPG i spróbuj ponownie.", "Could not refresh the TV guide. Check the EPG source and try again.");
            }
        }
    }

    private async Task PlaySelectedChannelAsync()
    {
        var channel = SelectedChannel;
        if (channel is null)
        {
            return;
        }

        string message;
        try
        {
            await playChannel(channel.Id, CancellationToken.None);
            message = T($"Rozpoczęto odtwarzanie kanału {channel.Name}.", $"Started playing {channel.Name}.");
        }
        catch (Exception)
        {
            message = T($"Nie udało się odtworzyć kanału {channel.Name}. Wróć do listy i spróbuj ponownie.", $"Could not play channel {channel.Name}. Return to the list and try again.");
        }

        if (SelectedChannel == channel)
        {
            StatusMessage = message;
        }
    }

    private Task GoToNowAsync()
    {
        SelectedDate = DateTime.Today;
        SearchText = string.Empty;
        return LoadAsync(selectCurrentOnly: true);
    }

    private bool CanChangeDay(int difference) => SelectedChannel is not null && SelectedDate is { } date
        && (difference < 0 ? date > DateTime.MinValue : date < DateTime.MaxValue.Date);

    private async Task ChangeDayAsync(int difference)
    {
        if (!CanChangeDay(difference) || SelectedDate is not { } date)
        {
            return;
        }

        SelectedDate = date.AddDays(difference);
        await LoadAsync();
    }

    private async Task ScheduleSelectedProgrammeAsync()
    {
        var channel = SelectedChannel;
        var programme = SelectedProgram;
        if (scheduleRecording is null || channel is null || programme is null)
        {
            return;
        }

        await scheduleRecording(channel.Id, programme);
        if (SelectedChannel == channel && SelectedProgram == programme)
        {
            StatusMessage = T($"Otwarto planowanie nagrania audycji {programme.Title}.", $"Opened recording schedule for {programme.Title}.");
        }
    }

    private async Task ScheduleSelectedChannelAsync()
    {
        var channel = SelectedChannel;
        if (scheduleRecording is null || channel is null)
        {
            return;
        }

        await scheduleRecording(channel.Id, null);
        if (SelectedChannel == channel)
        {
            StatusMessage = T($"Otwarto planowanie nagrania kanału {channel.Name}.", $"Opened recording schedule for {channel.Name}.");
        }
    }

    private void NotifyDateCommandStates()
    {
        loadCommand.NotifyCanExecuteChanged();
        previousDayCommand.NotifyCanExecuteChanged();
        nextDayCommand.NotifyCanExecuteChanged();
        goToNowCommand.NotifyCanExecuteChanged();
        scheduleProgrammeCommand.NotifyCanExecuteChanged();
        scheduleChannelCommand.NotifyCanExecuteChanged();
    }
}
