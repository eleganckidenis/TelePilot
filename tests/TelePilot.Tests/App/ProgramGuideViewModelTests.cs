using System.Globalization;
using TelePilot.App.ViewModels;

namespace TelePilot.Tests.App;

public sealed class ProgramGuideViewModelTests
{
    [Fact]
    public void Constructor_SelectsChannelSpecifiedByInitialChannelId()
    {
        ChannelListItemViewModel first = new("first", "Kanał pierwszy", "Testowe");
        ChannelListItemViewModel expected = new("expected", "Kanał właściwy", "Testowe");
        LoadRecorder loader = new();

        using ProgramGuideViewModel viewModel = CreateViewModel(
            [first, expected],
            loader,
            initialChannelId: expected.Id);

        Assert.Same(expected, viewModel.SelectedChannel);
    }

    [Fact]
    public async Task ChangingChannelPreventsSchedulingThePreviousProgrammeDuringAndAfterAFailedLoad()
    {
        ChannelListItemViewModel first = new("first", "First", "Test");
        ChannelListItemViewModel second = new("second", "Second", "Test");
        var programme = CreateProgramme("first-programme", "First programme", isNow: true);
        TaskCompletionSource<IReadOnlyList<ProgramItemViewModel>> pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        List<(string, ProgramItemViewModel?)> scheduled = [];
        using ProgramGuideViewModel viewModel = new(
            [first, second],
            (id, _, _, _) => id == first.Id ? Task.FromResult<IReadOnlyList<ProgramItemViewModel>>([programme]) : pending.Task,
            static (_, _) => Task.CompletedTask,
            static _ => Task.CompletedTask,
            scheduleRecording: (id, item) =>
            {
                scheduled.Add((id, item));
                return Task.CompletedTask;
            });
        Assert.Same(programme, viewModel.SelectedProgram);
        Assert.True(viewModel.ScheduleProgrammeCommand.CanExecute(null));

        viewModel.SelectedChannel = second;
        Assert.Empty(viewModel.Programs);
        Assert.Null(viewModel.SelectedProgram);
        Assert.False(viewModel.ScheduleProgrammeCommand.CanExecute(null));
        await viewModel.ScheduleProgrammeCommand.ExecuteAsync(null);

        TaskCompletionSource reported = new(TaskCreationOptions.RunContinuationsAsynchronously);
        viewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(ProgramGuideViewModel.StatusMessage)) reported.TrySetResult();
        };
        pending.SetException(new IOException("Test guide unavailable"));
        await reported.Task.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);

        Assert.Empty(viewModel.Programs);
        Assert.Null(viewModel.SelectedProgram);
        Assert.False(viewModel.ScheduleProgrammeCommand.CanExecute(null));
        await viewModel.ScheduleProgrammeCommand.ExecuteAsync(null);
        Assert.Empty(scheduled);
        Assert.True(viewModel.ScheduleChannelCommand.CanExecute(null));

        viewModel.SelectedChannel = first;
        await viewModel.ScheduleProgrammeCommand.ExecuteAsync(null);
        Assert.Equal((first.Id, programme), Assert.Single(scheduled));
    }

    [Fact]
    public async Task CompletingCommandsAfterClearingTheChannelPreservesTheCurrentGuideStatus()
    {
        ChannelListItemViewModel channel = new("first", "First", "Test");
        var programme = CreateProgramme("first-programme", "First programme", isNow: true);
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ProgramGuideViewModel viewModel = new(
            [channel],
            (_, _, _, _) => Task.FromResult<IReadOnlyList<ProgramItemViewModel>>([programme]),
            (_, _) => release.Task,
            static _ => Task.CompletedTask,
            scheduleRecording: (_, _) => release.Task);

        var play = viewModel.PlayChannelCommand.ExecuteAsync(null);
        var scheduleProgramme = viewModel.ScheduleProgrammeCommand.ExecuteAsync(null);
        var scheduleChannel = viewModel.ScheduleChannelCommand.ExecuteAsync(null);
        viewModel.SelectedChannel = null;
        var currentStatus = viewModel.StatusMessage;

        release.SetResult();
        await Task.WhenAll(play, scheduleProgramme, scheduleChannel);

        Assert.Equal(currentStatus, viewModel.StatusMessage);
    }

    [Fact]
    public void ClearingTheChannelCancelsItsPendingGuideLoad()
    {
        ChannelListItemViewModel channel = new("first", "First", "Test");
        CancellationToken loadToken = default;
        TaskCompletionSource<IReadOnlyList<ProgramItemViewModel>> pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ProgramGuideViewModel viewModel = new(
            [channel],
            (_, _, _, token) =>
            {
                loadToken = token;
                return pending.Task.WaitAsync(token);
            },
            static (_, _) => Task.CompletedTask,
            static _ => Task.CompletedTask);
        viewModel.SelectedChannel = null;
        Assert.True(loadToken.IsCancellationRequested);
        Assert.Empty(viewModel.Programs);
        Assert.False(viewModel.ScheduleProgrammeCommand.CanExecute(null));
    }

    [Fact]
    public async Task SubmittingANewDayPreventsSchedulingStaleProgramsEvenWhenLoadingFails()
    {
        var previous = CreateProgramme("old", "Previous day", isNow: false);
        var pending = new TaskCompletionSource<IReadOnlyList<ProgramItemViewModel>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var requests = 0;
        var schedules = 0;
        using var model = new ProgramGuideViewModel(
            [new("first", "First", "Test")],
            (_, _, _, _) => ++requests == 1 ? Task.FromResult<IReadOnlyList<ProgramItemViewModel>>([previous]) : pending.Task,
            static (_, _) => Task.CompletedTask,
            static _ => Task.CompletedTask,
            scheduleRecording: (_, _) => { schedules++; return Task.CompletedTask; });
        Assert.Same(previous, model.SelectedProgram);
        var load = model.NextDayCommand.ExecuteAsync(null);
        Assert.Empty(model.Programs);
        Assert.False(model.ScheduleProgrammeCommand.CanExecute(null));
        await model.ScheduleProgrammeCommand.ExecuteAsync(null);
        pending.SetException(new IOException("Synthetic guide error"));
        await load;
        Assert.Null(model.SelectedProgram);
        await model.ScheduleProgrammeCommand.ExecuteAsync(null);
        Assert.Equal(0, schedules);
    }

    [Fact]
    public async Task GoToNowClearsSearchAndRecoversFromMissingDate()
    {
        var current = CreateProgramme("current", "News", isNow: true);
        using var model = new ProgramGuideViewModel(
            [new("first", "First", "Test")],
            (_, _, query, _) => Task.FromResult<IReadOnlyList<ProgramItemViewModel>>(query is null ? [current] : []),
            static (_, _) => Task.CompletedTask,
            static _ => Task.CompletedTask);
        model.SearchText = "Unrelated title";
        await model.LoadCommand.ExecuteAsync(null);
        Assert.Empty(model.Programs);
        model.SelectedDate = null;
        Assert.True(model.GoToNowCommand.CanExecute(null));
        await model.GoToNowCommand.ExecuteAsync(null);
        Assert.Empty(model.SearchText);
        Assert.Same(current, model.SelectedProgram);

        model.SelectedDate = DateTime.MaxValue.Date;
        Assert.False(model.NextDayCommand.CanExecute(null));
        await model.NextDayCommand.ExecuteAsync(null);
        Assert.Equal(DateTime.MaxValue.Date, model.SelectedDate);
        model.SelectedDate = DateTime.MinValue;
        Assert.False(model.PreviousDayCommand.CanExecute(null));
        await model.PreviousDayCommand.ExecuteAsync(null);
        Assert.Equal(DateTime.MinValue, model.SelectedDate);
    }

    [Fact]
    public async Task SelectedDate_DoesNotLoadUntilLoadCommandAndPassesDateOnlyOnce()
    {
        ChannelListItemViewModel channel = new("channel-1", "Kanał testowy", "Testowe");
        LoadRecorder loader = new();
        using ProgramGuideViewModel viewModel = CreateViewModel(
            [channel],
            loader,
            initialDate: LocalDate(2026, 7, 30));
        loader.Reset();

        viewModel.SelectedDate = new DateTime(2026, 8, 2);

        Assert.Equal(0, loader.CallCount);

        await viewModel.LoadCommand.ExecuteAsync(null);

        Assert.Equal(1, loader.CallCount);
        Assert.Equal(channel.Id, loader.LastChannelId);
        Assert.Equal(new DateOnly(2026, 8, 2), loader.LastDate);
    }

    [Fact]
    public async Task PendingGuideLoadReportsTheRequestedDateAfterAnUnsubmittedDateEdit()
    {
        ChannelListItemViewModel channel = new("first", "First", "Test");
        var oldDate = LocalDate(2026, 7, 29);
        TaskCompletionSource<IReadOnlyList<ProgramItemViewModel>> pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ProgramGuideViewModel viewModel = new(
            [channel],
            (_, _, _, _) => pending.Task,
            static (_, _) => Task.CompletedTask,
            static _ => Task.CompletedTask,
            initialDate: oldDate);
        var load = viewModel.LoadCommand.ExecuteAsync(null);
        viewModel.SelectedDate = null;
        pending.SetResult([]);
        await load;

        Assert.Contains(oldDate.ToString("dddd, d MMMM yyyy", CultureInfo.CurrentCulture), viewModel.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PreviousAndNextDayCommands_LoadExactlyOncePerCommand()
    {
        ChannelListItemViewModel channel = new("channel-1", "Kanał testowy", "Testowe");
        LoadRecorder loader = new();
        using ProgramGuideViewModel viewModel = CreateViewModel(
            [channel],
            loader,
            initialDate: LocalDate(2026, 7, 30));
        loader.Reset();

        await viewModel.PreviousDayCommand.ExecuteAsync(null);

        Assert.Equal(1, loader.CallCount);
        Assert.Equal(new DateOnly(2026, 7, 29), loader.LastDate);

        loader.Reset();
        await viewModel.NextDayCommand.ExecuteAsync(null);

        Assert.Equal(1, loader.CallCount);
        Assert.Equal(new DateOnly(2026, 7, 30), loader.LastDate);
    }

    [Fact]
    public async Task GoToNow_DoesNotLeaveFirstProgrammeSelectedWhenNoneIsCurrent()
    {
        ChannelListItemViewModel channel = new("channel-1", "Kanał testowy", "Testowe");
        LoadRecorder loader = new(
        [
            CreateProgramme("first", "Pierwsza audycja", isNow: false),
            CreateProgramme("second", "Druga audycja", isNow: false),
        ]);
        using ProgramGuideViewModel viewModel = CreateViewModel(
            [channel],
            loader,
            initialDate: LocalDate(2026, 7, 29));
        Assert.NotNull(viewModel.SelectedProgram);
        loader.Reset();

        await viewModel.GoToNowCommand.ExecuteAsync(null);

        Assert.Equal(1, loader.CallCount);
        Assert.Null(viewModel.SelectedProgram);
        Assert.Contains(
            "brak aktualnie emitowanej audycji",
            viewModel.StatusMessage,
            StringComparison.CurrentCultureIgnoreCase);
    }

    [Fact]
    public async Task GoToNow_DoesNotClearNewerChannelSelectionWhenTheOldLoadFinishes()
    {
        ChannelListItemViewModel first = new("first", "First", "Test");
        ChannelListItemViewModel second = new("second", "Second", "Test");
        ProgramItemViewModel upcoming = CreateProgramme("next", "Next on the second channel", isNow: false);
        TaskCompletionSource<IReadOnlyList<ProgramItemViewModel>> pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstRequests = 0;
        using var viewModel = new ProgramGuideViewModel(
            [first, second],
            (id, _, _, _) => id == second.Id
                ? Task.FromResult<IReadOnlyList<ProgramItemViewModel>>([upcoming])
                : ++firstRequests == 1 ? Task.FromResult<IReadOnlyList<ProgramItemViewModel>>([]) : pending.Task,
            static (_, _) => Task.CompletedTask,
            static _ => Task.CompletedTask);
        var goToNow = viewModel.GoToNowCommand.ExecuteAsync(null);

        viewModel.SelectedChannel = second;
        Assert.Same(upcoming, viewModel.SelectedProgram);
        var status = viewModel.StatusMessage;
        pending.SetResult([]);
        await goToNow;

        Assert.Same(upcoming, viewModel.SelectedProgram);
        Assert.Equal(status, viewModel.StatusMessage);
    }

    [Fact]
    public async Task GoToNow_ReportsLoadingFailureInsteadOfNoCurrentProgramme()
    {
        ChannelListItemViewModel channel = new("first", "First", "Test");
        var requests = 0;
        using var viewModel = new ProgramGuideViewModel(
            [channel],
            (_, _, _, _) => ++requests == 1
                ? Task.FromResult<IReadOnlyList<ProgramItemViewModel>>([])
                : Task.FromException<IReadOnlyList<ProgramItemViewModel>>(new IOException("Test guide unavailable")),
            static (_, _) => Task.CompletedTask,
            static _ => Task.CompletedTask);

        await viewModel.GoToNowCommand.ExecuteAsync(null);

        Assert.Contains("Nie udało się wczytać programu", viewModel.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LoadCommand_StatusContainsSelectedDateAndChannelName()
    {
        ChannelListItemViewModel channel = new("channel-1", "Kanał informacyjny", "Testowe");
        LoadRecorder loader = new([CreateProgramme("programme", "Serwis", isNow: false)]);
        using ProgramGuideViewModel viewModel = CreateViewModel(
            [channel],
            loader,
            initialDate: LocalDate(2026, 7, 30));
        loader.Reset();

        await viewModel.LoadCommand.ExecuteAsync(null);

        string expectedDate = new DateTime(2026, 7, 30)
            .ToString("dddd, d MMMM yyyy", CultureInfo.CurrentCulture);
        Assert.Contains(expectedDate, viewModel.StatusMessage, StringComparison.CurrentCulture);
        Assert.Contains(channel.Name, viewModel.StatusMessage, StringComparison.CurrentCulture);
    }

    [Fact]
    public async Task Dispose_CancelsPendingGuideRefresh()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken refreshToken = default;
        using var viewModel = new ProgramGuideViewModel(
            [new ChannelListItemViewModel("test", "Test", "Test")],
            (_, _, _, _) => Task.FromResult<IReadOnlyList<ProgramItemViewModel>>([]),
            (_, _) => Task.CompletedTask,
            async token =>
            {
                refreshToken = token;
                entered.TrySetResult();
                await release.Task.WaitAsync(token);
            });
        var refresh = viewModel.RefreshCommand.ExecuteAsync(null);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
        viewModel.Dispose();
        try
        {
            Assert.True(refreshToken.IsCancellationRequested);
            await refresh.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
        }
        finally
        {
            release.TrySetResult();
            await refresh;
        }
    }

    private static ProgramGuideViewModel CreateViewModel(
        IEnumerable<ChannelListItemViewModel> channels,
        LoadRecorder loader,
        DateTimeOffset? initialDate = null,
        string? initialChannelId = null) =>
        new(
            channels,
            loader.LoadAsync,
            static (_, _) => Task.CompletedTask,
            static _ => Task.CompletedTask,
            initialDate,
            initialChannelId);

    private static ProgramItemViewModel CreateProgramme(string id, string title, bool isNow) =>
        new(
            id,
            new DateTimeOffset(2026, 7, 30, 12, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 7, 30, 13, 0, 0, TimeSpan.Zero),
            title,
            string.Empty,
            null,
            null,
            null,
            isNow);

    private static DateTimeOffset LocalDate(int year, int month, int day) =>
        new(new DateTime(year, month, day, 0, 0, 0, DateTimeKind.Local));

    private sealed class LoadRecorder
    {
        private readonly IReadOnlyList<ProgramItemViewModel> programmes;

        public LoadRecorder(IReadOnlyList<ProgramItemViewModel>? programmes = null)
        {
            this.programmes = programmes ?? Array.Empty<ProgramItemViewModel>();
        }

        public int CallCount { get; private set; }

        public string? LastChannelId { get; private set; }

        public DateOnly? LastDate { get; private set; }

        public Task<IReadOnlyList<ProgramItemViewModel>> LoadAsync(
            string channelId,
            DateOnly date,
            string? search,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CallCount++;
            LastChannelId = channelId;
            LastDate = date;
            return Task.FromResult(programmes);
        }

        public void Reset()
        {
            CallCount = 0;
            LastChannelId = null;
            LastDate = null;
        }
    }
}
