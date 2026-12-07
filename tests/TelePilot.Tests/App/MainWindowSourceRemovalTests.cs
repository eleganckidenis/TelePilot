using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using TelePilot.App.Accessibility;
using TelePilot.App.Models;
using TelePilot.App.Services;
using TelePilot.App.ViewModels;
using TelePilot.App.Views;
using TelePilot.Core.Contracts;
using TelePilot.Core.Models;
using TelePilot.Epg.Models;
using TelePilot.Epg.Services;

namespace TelePilot.Tests.App;

public sealed class MainWindowSourceRemovalTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Startup_SkipsOptedOutUrlButKeepsManualActivationAvailable(bool hasAutomaticSource)
    {
        var manual = new PlaylistSource(PlaylistSourceId.New(), "Manual", PlaylistSourceKind.Url,
            "https://example.test/manual", refreshOnStartup: false);
        var automatic = new PlaylistSource(PlaylistSourceId.New(), "Auto", PlaylistSourceKind.Url,
            "https://example.test/auto");
        var store = hasAutomaticSource ? new MutablePlaylistSourceStore(manual, automatic) : new MutablePlaylistSourceStore(manual);
        var service = new SourceAwarePlaylistService();
        using var viewModel = new MainWindowViewModel(service, store, new NoOpPlaybackService(), new EmptyEpgSourceManager(),
            new ConfirmationWindowService(confirmResult: false), new RecordingAccessibleStatusService(), new FocusCoordinator());
        await viewModel.InitializeAsync();

        if (hasAutomaticSource)
        {
            Assert.Equal(automatic.Id, Assert.Single(service.LoadedSourceIds));
        }
        else
        {
            Assert.Empty(service.LoadedSourceIds);
            Assert.Empty(viewModel.Channels);
        }
        viewModel.SelectedSource = viewModel.Sources[0];
        await viewModel.ActivateSourceCommand.ExecuteAsync(null);
        Assert.Equal(manual.Id, service.LoadedSourceIds[^1]);
        Assert.Equal("Kanał Manual", Assert.Single(viewModel.Channels).Name);
    }

    [AvaloniaFact]
    public async Task AddFileSources_WhenSecondImportFailsKeepsFirstSelectedAndReportsSafeSummary()
    {
        const string firstPath = "C:\\prywatne\\pierwsza.m3u";
        const string failingPath = "C:\\prywatne\\sekretna-druga.m3u";
        var store = new MutablePlaylistSourceStore
        {
            FailingImportPath = failingPath,
        };
        var status = new RecordingAccessibleStatusService();
        var windowService = new ConfirmationWindowService(
            confirmResult: false,
            pickedFiles:
            [
                new LocalPlaylistFileInput("Pierwsza.m3u", firstPath),
                new LocalPlaylistFileInput("Druga.m3u", failingPath),
            ]);

        using var viewModel = new MainWindowViewModel(
            new SourceAwarePlaylistService(),
            store,
            new NoOpPlaybackService(),
            new EmptyEpgSourceManager(),
            windowService,
            status,
            new FocusCoordinator());

        var exception = await Record.ExceptionAsync(() => viewModel.AddFileSourceCommand.ExecuteAsync(null));

        Assert.Null(exception);
        Assert.Single(store.ImportedFiles);
        Assert.Single(viewModel.Sources);
        Assert.Equal("Pierwsza", viewModel.SelectedSource?.Name);
        Assert.Equal("Pierwsza", viewModel.Sources[0].Name);
        Assert.Contains("Dodano playlisty: 1", status.AlertMessage, StringComparison.Ordinal);
        Assert.Contains("Nie udało się dodać: 1", status.AlertMessage, StringComparison.Ordinal);
        Assert.DoesNotContain(firstPath, status.AlertMessage, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(failingPath, status.AlertMessage, StringComparison.OrdinalIgnoreCase);
    }

    [AvaloniaFact]
    public async Task AddFileSources_WhenEveryImportFailsKeepsExistingSelectionAndChannels()
    {
        const string failingPath = "C:\\prywatne\\niedostępna.m3u";
        var existing = new PlaylistSource(
            PlaylistSourceId.New(),
            "Istniejące źródło",
            PlaylistSourceKind.Url,
            "https://example.test/list.m3u");
        var store = new MutablePlaylistSourceStore(existing)
        {
            FailingImportPath = failingPath,
        };
        var status = new RecordingAccessibleStatusService();
        using var viewModel = new MainWindowViewModel(
            new SourceAwarePlaylistService(),
            store,
            new NoOpPlaybackService(),
            new EmptyEpgSourceManager(),
            new ConfirmationWindowService(
                confirmResult: false,
                pickedFiles: [new LocalPlaylistFileInput("Błędna.m3u", failingPath)]),
            status,
            new FocusCoordinator());
        await viewModel.InitializeAsync();
        var channelBeforeImport = Assert.Single(viewModel.Channels);

        var exception = await Record.ExceptionAsync(() => viewModel.AddFileSourceCommand.ExecuteAsync(null));

        Assert.Null(exception);
        Assert.Equal(existing.Id, viewModel.SelectedSource?.Source.Id);
        Assert.Single(viewModel.Sources);
        Assert.Same(channelBeforeImport, Assert.Single(viewModel.Channels));
        Assert.Contains("Nie udało się dodać żadnej", status.AlertMessage, StringComparison.Ordinal);
        Assert.DoesNotContain(failingPath, status.AlertMessage, StringComparison.OrdinalIgnoreCase);
    }

    [AvaloniaFact]
    public async Task AddFileSources_WhenFilePickerFailsReportsSafeError()
    {
        const string privatePath = "C:\\prywatne\\playlista.m3u";
        var windowService = new ConfirmationWindowService(confirmResult: false)
        {
            PickerException = new IOException(privatePath),
        };
        var status = new RecordingAccessibleStatusService();
        using var viewModel = new MainWindowViewModel(
            new SourceAwarePlaylistService(),
            new MutablePlaylistSourceStore(),
            new NoOpPlaybackService(),
            new EmptyEpgSourceManager(),
            windowService,
            status,
            new FocusCoordinator());

        await viewModel.AddFileSourceCommand.ExecuteAsync(null);

        Assert.Empty(viewModel.Sources);
        Assert.Contains("Nie udało się wybrać plików playlist", status.AlertMessage, StringComparison.Ordinal);
        Assert.DoesNotContain(privatePath, status.AlertMessage, StringComparison.Ordinal);
        Assert.NotEmpty(windowService.Message);
        Assert.DoesNotContain(privatePath, windowService.Message, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task AddUrlSource_DoesNotPersistAnInvalidDownload()
    {
        var store = new MutablePlaylistSourceStore();
        var windows = new ConfirmationWindowService(confirmResult: false)
        {
            UrlSource = new PlaylistSourceInput("Empty", new Uri("https://example.test/empty"), true),
        };
        var service = new SourceAwarePlaylistService { FailEveryLoad = true };
        using var viewModel = new MainWindowViewModel(service, store, new NoOpPlaybackService(),
            new EmptyEpgSourceManager(), windows, new RecordingAccessibleStatusService(), new FocusCoordinator());
        await viewModel.AddUrlSourceCommand.ExecuteAsync(null);

        Assert.Single(service.LoadedSourceIds);
        Assert.Empty(viewModel.Sources);
        Assert.Empty(await store.GetAllAsync(TestContext.Current.CancellationToken));
        Assert.NotEmpty(windows.Message);
    }

    [AvaloniaFact]
    public async Task AddUrlSource_WhenSavingFailsKeepsCurrentChannelsAndReportsSafeError()
    {
        var source = new PlaylistSource(PlaylistSourceId.New(), "Domowa", PlaylistSourceKind.Url, "https://example.test/home.m3u");
        const string privateUrl = "https://example.test/playlist.m3u?token=secret";
        var store = new MutablePlaylistSourceStore(source) { SaveException = new IOException(privateUrl) };
        var windowService = new ConfirmationWindowService(confirmResult: false)
        {
            UrlSource = new PlaylistSourceInput("Nowa", new Uri(privateUrl), true),
        };
        var status = new RecordingAccessibleStatusService();
        using var viewModel = new MainWindowViewModel(
            new SourceAwarePlaylistService(),
            store,
            new NoOpPlaybackService(),
            new EmptyEpgSourceManager(),
            windowService,
            status,
            new FocusCoordinator());
        await viewModel.InitializeAsync();
        var activeChannel = Assert.Single(viewModel.Channels);

        await viewModel.AddUrlSourceCommand.ExecuteAsync(null);

        Assert.Equal(source.Id, Assert.Single(viewModel.Sources).Source.Id);
        Assert.Same(activeChannel, Assert.Single(viewModel.Channels));
        Assert.Contains("Nie udało się dodać playlisty z URL", status.AlertMessage, StringComparison.Ordinal);
        Assert.DoesNotContain(privateUrl, status.AlertMessage, StringComparison.Ordinal);
        Assert.NotEmpty(windowService.Message);
        Assert.DoesNotContain(privateUrl, windowService.Message, StringComparison.Ordinal);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PlaylistManager_AsyncInitialAddRespectsKeyboardFocus(bool moveFocus)
    {
        var saving = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var store = new MutablePlaylistSourceStore { BeforeSave = () => saving.Task };
        var windowService = new ConfirmationWindowService(confirmResult: false)
        {
            UrlSource = new PlaylistSourceInput("Nowa", new Uri("https://example.test/playlist.m3u"), true),
        };
        using var viewModel = new MainWindowViewModel(
            new SourceAwarePlaylistService(), store, new NoOpPlaybackService(), new EmptyEpgSourceManager(),
            windowService, new RecordingAccessibleStatusService(), new FocusCoordinator());
        var manager = new PlaylistManagerWindow
        {
            DataContext = viewModel,
            InitialAction = PlaylistManagerAction.AddUrl,
        };

        try
        {
            manager.Show();
            manager.Activate();
            Dispatcher.UIThread.RunJobs();
            Assert.True(manager.IsActive);
            Assert.True(viewModel.AddUrlSourceCommand.IsRunning);
            var close = Assert.IsType<Button>(manager.FindControl<Button>("CloseButton"));
            if (moveFocus)
            {
                Assert.True(close.Focus());
            }

            saving.SetResult();
            await viewModel.AddUrlSourceCommand.ExecutionTask!;
            Dispatcher.UIThread.RunJobs();

            Assert.Single(viewModel.Sources);
            Control expectedFocus = moveFocus
                ? close
                : Assert.IsType<ListBox>(manager.FindControl<ListBox>("SourcesList"));
            Assert.True(expectedFocus.IsKeyboardFocusWithin);
        }
        finally
        {
            saving.TrySetResult();
            manager.Close();
        }
    }

    [AvaloniaFact]
    public async Task RefreshSource_RefreshesManagedFileBeforeReloadingPlaylist()
    {
        var source = new PlaylistSource(
            PlaylistSourceId.New(),
            "Lista domowa",
            PlaylistSourceKind.File,
            "C:\\TelePilot\\managed.m3u",
            relativeReferenceBaseLocation: "C:\\Playlisty\\oryginal.m3u");
        var operations = new List<string>();
        var store = new MutablePlaylistSourceStore(source)
        {
            RefreshAction = _ => operations.Add("refresh"),
        };
        var playlistService = new SourceAwarePlaylistService
        {
            LoadAction = _ => operations.Add("load"),
        };
        using var viewModel = new MainWindowViewModel(
            playlistService,
            store,
            new NoOpPlaybackService(),
            new EmptyEpgSourceManager(),
            new ConfirmationWindowService(confirmResult: false),
            new RecordingAccessibleStatusService(),
            new FocusCoordinator());
        await viewModel.InitializeAsync();
        operations.Clear();

        await viewModel.RefreshSourceCommand.ExecuteAsync(null);

        Assert.Equal(["refresh", "load"], operations);
        Assert.Equal([source.Id], store.RefreshedSourceIds);
        Assert.Equal([source.Id, source.Id], playlistService.LoadedSourceIds);
    }

    [AvaloniaFact]
    public async Task RefreshSource_WhenManagedCopyRefreshFailsKeepsChannelsAndReportsExistingError()
    {
        var source = new PlaylistSource(
            PlaylistSourceId.New(),
            "Lista domowa",
            PlaylistSourceKind.File,
            "C:\\TelePilot\\managed.m3u",
            relativeReferenceBaseLocation: "C:\\Playlisty\\oryginal.m3u");
        var store = new MutablePlaylistSourceStore(source)
        {
            RefreshException = new IOException("Testowy błąd ponownego kopiowania."),
        };
        var playlistService = new SourceAwarePlaylistService();
        var windowService = new ConfirmationWindowService(confirmResult: false);
        var status = new RecordingAccessibleStatusService();
        using var viewModel = new MainWindowViewModel(
            playlistService,
            store,
            new NoOpPlaybackService(),
            new EmptyEpgSourceManager(),
            windowService,
            status,
            new FocusCoordinator());
        await viewModel.InitializeAsync();
        var channelBeforeRefresh = Assert.Single(viewModel.Channels);

        var exception = await Record.ExceptionAsync(
            () => viewModel.RefreshSourceCommand.ExecuteAsync(null));

        Assert.Null(exception);
        Assert.Same(channelBeforeRefresh, Assert.Single(viewModel.Channels));
        Assert.Single(playlistService.LoadedSourceIds);
        Assert.Contains("Nie udało się wczytać źródła", status.AlertMessage, StringComparison.Ordinal);
        Assert.Contains("Testowy błąd ponownego kopiowania", windowService.Message, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task RemoveSource_AfterConfirmationRemovesOnlyEntryLoadsNextAndRequestsSelectorFocus()
    {
        var first = new PlaylistSource(
            PlaylistSourceId.New(),
            "Pierwsze źródło",
            PlaylistSourceKind.Url,
            "https://example.test/list.m3u?token=sekret");
        var second = new PlaylistSource(
            PlaylistSourceId.New(),
            "Drugie źródło",
            PlaylistSourceKind.File,
            "C:\\playlisty\\druga.m3u");
        var store = new MutablePlaylistSourceStore(first, second);
        var playlistService = new SourceAwarePlaylistService();
        var windowService = new ConfirmationWindowService(confirmResult: true);
        var focusCoordinator = new FocusCoordinator();
        var focusRequests = new List<FocusRequest>();
        focusCoordinator.FocusRequested += (_, request) => focusRequests.Add(request);

        using var viewModel = new MainWindowViewModel(
            playlistService,
            store,
            new NoOpPlaybackService(),
            new EmptyEpgSourceManager(),
            windowService,
            new RecordingAccessibleStatusService(),
            focusCoordinator);

        await viewModel.InitializeAsync();
        Assert.Equal(first.Id, viewModel.SelectedSource?.Source.Id);

        await viewModel.RemoveSourceCommand.ExecuteAsync(null);

        Assert.Equal([first.Id], store.RemovedSourceIds);
        Assert.DoesNotContain(first.Location, windowService.ConfirmationMessage, StringComparison.Ordinal);
        Assert.DoesNotContain("sekret", windowService.ConfirmationMessage, StringComparison.Ordinal);
        Assert.Single(viewModel.Sources);
        Assert.Equal(second.Id, viewModel.SelectedSource?.Source.Id);
        Assert.Equal([first.Id, second.Id], playlistService.LoadedSourceIds);
        Assert.Single(viewModel.Channels);
        Assert.Contains("Drugie źródło", viewModel.Channels[0].Name, StringComparison.Ordinal);
        Assert.Equal(FocusTarget.PlaylistSourceSelector, focusRequests.Last().Target);
    }

    [AvaloniaFact]
    public async Task RemoveSource_WhenSelectionIsInactivePreservesActivePlaylistAndGuide()
    {
        var active = new PlaylistSource(PlaylistSourceId.New(), "Aktywna", PlaylistSourceKind.Url, "https://example.test/active.m3u");
        var inactive = new PlaylistSource(PlaylistSourceId.New(), "Do usunięcia", PlaylistSourceKind.Url, "https://example.test/inactive.m3u");
        var next = new PlaylistSource(PlaylistSourceId.New(), "Niedostępna", PlaylistSourceKind.Url, "https://example.test/next.m3u");
        var store = new MutablePlaylistSourceStore(active, inactive, next);
        var playlistService = new SourceAwarePlaylistService(next.Id);
        var epgService = new EmptyEpgSourceManager();
        using var viewModel = new MainWindowViewModel(
            playlistService,
            store,
            new NoOpPlaybackService(),
            epgService,
            new ConfirmationWindowService(confirmResult: true),
            new RecordingAccessibleStatusService(),
            new FocusCoordinator());
        await viewModel.InitializeAsync();
        var activeChannel = Assert.Single(viewModel.Channels);
        viewModel.SelectedSource = viewModel.Sources[1];

        await viewModel.RemoveSourceCommand.ExecuteAsync(null);

        Assert.Equal([inactive.Id], store.RemovedSourceIds);
        Assert.Equal([active.Id, next.Id], viewModel.Sources.Select(item => item.Source.Id));
        Assert.Equal([active.Id], playlistService.LoadedSourceIds);
        Assert.Same(activeChannel, Assert.Single(viewModel.Channels));
        Assert.NotEmpty(Assert.Single(epgService.SetSourceCalls));
    }

    [AvaloniaFact]
    public async Task RemoveSource_WhenConfirmationIsCancelledLeavesSourceAndPlaylistUntouched()
    {
        var source = new PlaylistSource(
            PlaylistSourceId.New(),
            "Domowa",
            PlaylistSourceKind.File,
            "C:\\playlisty\\domowa.m3u");
        var store = new MutablePlaylistSourceStore(source);
        var playlistService = new SourceAwarePlaylistService();

        using var viewModel = new MainWindowViewModel(
            playlistService,
            store,
            new NoOpPlaybackService(),
            new EmptyEpgSourceManager(),
            new ConfirmationWindowService(confirmResult: false),
            new RecordingAccessibleStatusService(),
            new FocusCoordinator());

        await viewModel.InitializeAsync();
        await viewModel.RemoveSourceCommand.ExecuteAsync(null);

        Assert.Empty(store.RemovedSourceIds);
        Assert.Single(viewModel.Sources);
        Assert.Equal(source.Id, viewModel.SelectedSource?.Source.Id);
        Assert.Single(playlistService.LoadedSourceIds);
    }

    [AvaloniaFact]
    public async Task RemoveSource_WhenNextSourceFailsClearsRemovedChannelsAndKeepsPlaybackRunning()
    {
        var first = new PlaylistSource(
            PlaylistSourceId.New(),
            "Pierwsze źródło",
            PlaylistSourceKind.File,
            "C:\\playlisty\\pierwsza.m3u");
        var second = new PlaylistSource(
            PlaylistSourceId.New(),
            "Uszkodzone źródło",
            PlaylistSourceKind.File,
            "C:\\playlisty\\uszkodzona.m3u");
        var playlistService = new SourceAwarePlaylistService(second.Id);
        var playbackService = new NoOpPlaybackService();
        var epgService = new EmptyEpgSourceManager();

        using var viewModel = new MainWindowViewModel(
            playlistService,
            new MutablePlaylistSourceStore(first, second),
            playbackService,
            epgService,
            new ConfirmationWindowService(confirmResult: true),
            new RecordingAccessibleStatusService(),
            new FocusCoordinator());

        await viewModel.InitializeAsync();
        await viewModel.PlaySelectedCommand.ExecuteAsync(null);
        Assert.True(viewModel.IsPlayerViewVisible);

        await viewModel.RemoveSourceCommand.ExecuteAsync(null);

        Assert.Equal(second.Id, viewModel.SelectedSource?.Source.Id);
        Assert.Empty(viewModel.Channels);
        Assert.Null(viewModel.SelectedChannel);
        Assert.Equal([MainWindowViewModel.AllGroupsLabel], viewModel.Groups);
        Assert.Equal([first.Id, second.Id], playlistService.LoadedSourceIds);
        Assert.Empty(epgService.SetSourceCalls.Last());
        Assert.Equal(0, playbackService.StopCallCount);
        Assert.True(viewModel.IsPlayerViewVisible);
        Assert.True(viewModel.IsChannelListViewVisible);
    }

    [AvaloniaFact]
    public async Task RemoveSource_WhenLastSourceIsRemovedClearsChannelsAndEpg()
    {
        var source = new PlaylistSource(
            PlaylistSourceId.New(),
            "Ostatnie źródło",
            PlaylistSourceKind.File,
            "C:\\playlisty\\ostatnia.m3u");
        var epgService = new EmptyEpgSourceManager();

        using var viewModel = new MainWindowViewModel(
            new SourceAwarePlaylistService(),
            new MutablePlaylistSourceStore(source),
            new NoOpPlaybackService(),
            epgService,
            new ConfirmationWindowService(confirmResult: true),
            new RecordingAccessibleStatusService(),
            new FocusCoordinator());

        await viewModel.InitializeAsync();
        Assert.Single(viewModel.Channels);
        Assert.Single(epgService.SetSourceCalls);
        Assert.NotEmpty(epgService.SetSourceCalls[0]);

        await viewModel.RemoveSourceCommand.ExecuteAsync(null);

        Assert.Empty(viewModel.Sources);
        Assert.Null(viewModel.SelectedSource);
        Assert.Empty(viewModel.Channels);
        Assert.Null(viewModel.SelectedChannel);
        Assert.Equal([MainWindowViewModel.AllGroupsLabel], viewModel.Groups);
        Assert.Equal(2, epgService.SetSourceCalls.Count);
        Assert.Empty(epgService.SetSourceCalls[^1]);
        Assert.False(viewModel.RemoveSourceCommand.CanExecute(null));
    }

    private sealed class MutablePlaylistSourceStore(params PlaylistSource[] sources) : IPlaylistSourceStore
    {
        private readonly List<PlaylistSource> sourceItems = [.. sources];

        public List<PlaylistSourceId> RemovedSourceIds { get; } = [];

        public List<LocalPlaylistSourceImport> ImportedFiles { get; } = [];

        public List<PlaylistSourceId> RefreshedSourceIds { get; } = [];

        public string? FailingImportPath { get; init; }

        public Action<PlaylistSource>? RefreshAction { get; init; }

        public Exception? RefreshException { get; init; }

        public Exception? SaveException { get; init; }

        public Func<Task>? BeforeSave { get; init; }

        public Task<IReadOnlyList<PlaylistSource>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PlaylistSource>>([.. sourceItems]);

        public Task<PlaylistSource> ImportFileAsync(
            LocalPlaylistSourceImport import,
            CancellationToken cancellationToken = default)
        {
            if (string.Equals(import.OriginalPath, FailingImportPath, StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException($"Testowy błąd dla {import.OriginalPath}");
            }

            ImportedFiles.Add(import);
            var source = new PlaylistSource(
                import.SourceId,
                import.DisplayName,
                PlaylistSourceKind.File,
                Path.Combine(Path.GetTempPath(), "TelePilot.Tests", $"{import.SourceId.Value:N}.m3u"),
                import.RefreshOnStartup,
                relativeReferenceBaseLocation: import.OriginalPath);
            sourceItems.Add(source);
            return Task.FromResult(source);
        }

        public Task RefreshFileAsync(
            PlaylistSource source,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            RefreshedSourceIds.Add(source.Id);
            RefreshAction?.Invoke(source);
            return RefreshException is null
                ? Task.CompletedTask
                : Task.FromException(RefreshException);
        }

        public async Task SaveAsync(PlaylistSource source, CancellationToken cancellationToken = default)
        {
            if (SaveException is not null)
            {
                throw SaveException;
            }

            if (BeforeSave is not null)
            {
                await BeforeSave().WaitAsync(cancellationToken);
            }

            sourceItems.RemoveAll(candidate => candidate.Id == source.Id);
            sourceItems.Add(source);
        }

        public Task<bool> RemoveAsync(PlaylistSourceId sourceId, CancellationToken cancellationToken = default)
        {
            var removed = sourceItems.RemoveAll(source => source.Id == sourceId) > 0;
            if (removed)
            {
                RemovedSourceIds.Add(sourceId);
            }

            return Task.FromResult(removed);
        }
    }

    private sealed class SourceAwarePlaylistService(PlaylistSourceId? failingSourceId = null) : IPlaylistService
    {
        public List<PlaylistSourceId> LoadedSourceIds { get; } = [];
        public bool FailEveryLoad { get; init; }

        public Action<PlaylistSource>? LoadAction { get; init; }

        public Task<PlaylistLoadResult> LoadAsync(
            PlaylistSource source,
            CancellationToken cancellationToken = default)
        {
            LoadedSourceIds.Add(source.Id);
            LoadAction?.Invoke(source);
            if (FailEveryLoad || failingSourceId == source.Id)
            {
                return Task.FromResult(PlaylistLoadResult.Failure(new PlaylistLoadError(
                    PlaylistLoadErrorCode.InvalidSource,
                    "Testowy błąd wczytywania następnego źródła.")));
            }

            var channel = new Channel(
                ChannelId.New(),
                source.Id,
                $"Kanał {source.Name}",
                "https://stream.example.test/live");
            var playlist = new PlaylistParseResult(
                new PlaylistHeader(epgUrls: ["https://epg.example.test/guide.xml"]),
                [channel],
                [],
                "UTF-8",
                0);
            return Task.FromResult(PlaylistLoadResult.Success(playlist));
        }
    }

    private sealed class ConfirmationWindowService(
        bool confirmResult,
        IReadOnlyList<LocalPlaylistFileInput>? pickedFiles = null) : IWindowService
    {
        public string ConfirmationMessage { get; private set; } = string.Empty;

        public string Message { get; private set; } = string.Empty;

        public Exception? PickerException { get; init; }

        public PlaylistSourceInput? UrlSource { get; init; }

        public Task<IReadOnlyList<LocalPlaylistFileInput>> PickPlaylistFilesAsync() =>
            PickerException is null
                ? Task.FromResult(pickedFiles ?? (IReadOnlyList<LocalPlaylistFileInput>)[])
                : Task.FromException<IReadOnlyList<LocalPlaylistFileInput>>(PickerException);

        public Task<PlaylistSourceInput?> PromptForUrlSourceAsync() =>
            Task.FromResult(UrlSource);

        public Task<bool> ShowConfirmationAsync(
            string title,
            string message,
            string confirmButtonText,
            string cancelButtonText = "Anuluj")
        {
            ConfirmationMessage = message;
            return Task.FromResult(confirmResult);
        }

        public Task<int?> SelectTrackAsync(TrackSelectionViewModel viewModel) =>
            Task.FromResult<int?>(null);

        public Task ShowKeyboardShortcutsAsync() => Task.CompletedTask;

        public Task ShowProgramGuideAsync(ProgramGuideViewModel viewModel) => Task.CompletedTask;

        public Task ShowMessageAsync(string title, string message, string buttonText = "OK")
        {
            Message = message;
            return Task.CompletedTask;
        }
    }

    private sealed class NoOpPlaybackService : IPlaybackService
    {
        public PlaybackSnapshot Current => PlaybackSnapshot.Initial;

        public int StopCallCount { get; private set; }

        public event EventHandler<PlaybackStateChangedEventArgs>? StateChanged
        {
            add { }
            remove { }
        }

        public event EventHandler<MediaTracksChangedEventArgs>? TracksChanged
        {
            add { }
            remove { }
        }

        public Task<PlaybackCommandResult> PlayAsync(
            Channel channel,
            PlaybackOptions options,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(PlaybackCommandResult.Success());

        public Task StopAsync(CancellationToken cancellationToken = default)
        {
            StopCallCount++;
            return Task.CompletedTask;
        }

        public Task<PlaybackCommandResult> TogglePauseAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(PlaybackCommandResult.Success());

        public Task SetVolumeAsync(int volume, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SetMutedAsync(bool isMuted, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<IReadOnlyList<MediaTrack>> GetTracksAsync(
            MediaTrackKind kind,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MediaTrack>>([]);

        public Task<PlaybackCommandResult> SelectTrackAsync(
            MediaTrackKind kind,
            int engineId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(PlaybackCommandResult.Success());

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class EmptyEpgSourceManager : IEpgSourceManager
    {
        public List<IReadOnlyList<string>> SetSourceCalls { get; } = [];

        public string Source => string.Empty;

        public IReadOnlyList<string> Sources => [];

        public EpgServiceStatus Status { get; } = new(EpgServiceState.Empty);

        public Task SetSourcesAsync(
            IEnumerable<string> sources,
            Uri? baseUri = null,
            CancellationToken cancellationToken = default)
        {
            SetSourceCalls.Add(sources.ToArray());
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<Programme>> GetProgrammesAsync(
            Channel channel,
            DateOnly scheduleDate,
            string? search = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Programme>>([]);

        public Programme? GetCurrentProgramme(Channel channel, DateTimeOffset at) => null;

        public Task<EpgRefreshResult> RefreshAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(EpgRefreshResult.NoSources);
    }

    private sealed class RecordingAccessibleStatusService : IAccessibleStatusService
    {
        public string StatusMessage { get; private set; } = string.Empty;

        public string AlertMessage { get; private set; } = string.Empty;

        public event PropertyChangedEventHandler? PropertyChanged;

        public void ReportStatus(string message)
        {
            StatusMessage = message;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(StatusMessage)));
        }

        public void ReportError(string message)
        {
            StatusMessage = message;
            AlertMessage = message;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(StatusMessage)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(AlertMessage)));
        }
    }
}
