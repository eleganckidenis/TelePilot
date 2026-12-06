using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TelePilot.App.Accessibility;
using TelePilot.App.Controls;
using TelePilot.App.Models;
using TelePilot.App.Services;
using TelePilot.App.ViewModels;
using TelePilot.App.Views;
using TelePilot.Core.Contracts;
using TelePilot.Core.Models;
using TelePilot.Epg.Models;
using TelePilot.Epg.Services;
using TelePilot.Infrastructure;
using TelePilot.Playback;
using TelePilot.Recording;

namespace TelePilot.Tests.App;

public sealed class MainWindowPlaybackNavigationTests
{
    [AvaloniaTheory]
    [InlineData("en-US", "Mute", "Unmute", "Recording…", "Recording — stop or choose an option…")]
    [InlineData("pl-PL", "Wycisz", "Włącz dźwięk", "Nagrywanie…", "Nagrywanie — zatrzymaj lub wybierz opcję…")]
    public async Task PlayerButtons_LocalizeVisibleAndAccessibleLabelsInBothStates(
        string culture, string muteLabel, string unmuteLabel, string recordLabel, string recordingLabel)
    {
        var previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
            var source = new PlaylistSource(PlaylistSourceId.New(), "Test playlist", PlaylistSourceKind.File, "test.m3u");
            var recording = new ControllableRecordingCoordinator();
            using var viewModel = new MainWindowViewModel(
                new FixedPlaylistService(CreatePlaylist(source, "Test channel")),
                new FixedPlaylistSourceStore(source), new ImmediatePlaybackService(), new EmptyEpgSourceManager(),
                new NoOpWindowService(), new RecordingAccessibleStatusService(), new FocusCoordinator(),
                recordingCoordinator: recording);
            var window = new MainWindow { DataContext = viewModel };
            try
            {
                window.Show();
                await viewModel.InitializeAsync();
                await viewModel.PlaySelectedCommand.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                var buttons = window.GetVisualDescendants().OfType<Button>().ToArray();
                var mute = Assert.Single(buttons, button => AutomationProperties.GetAutomationId(button) == "toggle-mute");
                var record = Assert.Single(buttons, button => AutomationProperties.GetAutomationId(button) == "recording-menu-button");
                AssertButtonLabel(mute, muteLabel);
                AssertButtonLabel(record, recordLabel);

                Assert.IsAssignableFrom<IInvokeProvider>(ControlAutomationPeer.CreatePeerForElement(mute)).Invoke();
                recording.Publish(RecordingState.Recording);
                Dispatcher.UIThread.RunJobs();
                AssertButtonLabel(mute, unmuteLabel);
                AssertButtonLabel(record, recordingLabel);

                Assert.IsAssignableFrom<IInvokeProvider>(ControlAutomationPeer.CreatePeerForElement(mute)).Invoke();
                recording.Publish(RecordingState.Completed);
                Dispatcher.UIThread.RunJobs();
                AssertButtonLabel(mute, muteLabel);
                AssertButtonLabel(record, recordLabel);
            }
            finally
            {
                window.Close();
            }
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    private static void AssertButtonLabel(Button button, string expected)
    {
        Assert.True(button.IsEffectivelyVisible);
        Assert.Equal(expected, button.Content);
        Assert.Equal(expected, ControlAutomationPeer.CreatePeerForElement(button).GetName());
    }

    [AvaloniaFact]
    public async Task Startup_FocusesSearchBeforeSourcesOrPlaybackPreparationComplete()
    {
        using var fixture = new StartupFixture();
        fixture.Window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.True(fixture.Window.IsActive);
        Assert.True(fixture.Sources.Started.Task.IsCompletedSuccessfully);
        Assert.True(fixture.Provider.Started.Task.IsCompletedSuccessfully);
        Assert.False(fixture.Sources.Completion.Task.IsCompleted);
        Assert.False(fixture.Provider.Completion.Task.IsCompleted);
        var search = fixture.Window.FindControl<AccessibleSearchBox>("SearchBox")!;
        Assert.True(search.IsKeyboardFocusWithin);
        var focused = Assert.IsAssignableFrom<Control>(fixture.Window.FocusManager!.GetFocusedElement());
        Assert.IsType<TextBox>(focused);
        Assert.True(ControlAutomationPeer.CreatePeerForElement(focused).HasKeyboardFocus());

        await fixture.CompleteStartupAsync();
    }

    [AvaloniaFact]
    public async Task Startup_CompletingSourcesAndPlaybackPreservesTheControlChosenByTheUser()
    {
        using var fixture = new StartupFixture();
        fixture.Window.Show();
        Dispatcher.UIThread.RunJobs();
        var chosen = fixture.Window.FindControl<AccessibleComboBox>("GroupSelector")!;
        Assert.True(chosen.FocusSelector());

        await fixture.CompleteStartupAsync();

        Assert.True(chosen.IsKeyboardFocusWithin);
        var focused = Assert.IsAssignableFrom<Control>(fixture.Window.FocusManager!.GetFocusedElement());
        Assert.True(ControlAutomationPeer.CreatePeerForElement(focused).HasKeyboardFocus());
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Startup_OpensTheEmptyPlaylistManagerOnlyForFirstRun(bool firstRun)
    {
        var windows = new WindowService();
        using var fixture = new StartupFixture(windows);
        windows.SetOwner(fixture.Window);
        fixture.Window.ShowPlaylistManagerOnStartup = firstRun;
        fixture.Window.Show();
        fixture.Sources.Completion.TrySetResult([]);
        fixture.Provider.Completion.TrySetResult();
        await WaitForStartupConditionAsync(() =>
            firstRun ? fixture.Window.OwnedWindows.OfType<PlaylistManagerWindow>().Any()
                : fixture.Model.AccessibleStatus.StatusMessage.Contains("Dodaj playlistę", StringComparison.Ordinal));

        if (!firstRun)
        {
            Assert.Empty(fixture.Window.OwnedWindows);
            return;
        }

        var manager = Assert.Single(fixture.Window.OwnedWindows.OfType<PlaylistManagerWindow>());
        var add = Assert.IsType<Button>(manager.FindControl<Button>("AddFileSourceButton"));
        Assert.True(add.IsKeyboardFocusWithin);
        manager.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.None, null);
        await WaitForStartupConditionAsync(() => !manager.IsVisible);
        Assert.True(fixture.Window.FindControl<AccessibleSearchBox>("SearchBox")!.IsKeyboardFocusWithin);
    }

    [AvaloniaFact]
    public async Task Startup_CompletingInTheBackgroundDoesNotReactivateTheMainWindow()
    {
        using var fixture = new StartupFixture();
        fixture.Window.Show();
        Dispatcher.UIThread.RunJobs();
        var otherControl = new Button { Content = "Other application" };
        var otherWindow = new Window { Content = otherControl };
        try
        {
            otherWindow.Show();
            otherWindow.Activate();
            // Headless activation does not notify previously active windows.
            // Deliver the platform notification that the desktop OS supplies.
            var deactivated = Assert.IsType<Action>(typeof(Avalonia.Platform.IWindowBaseImpl)
                .GetProperty("Deactivated", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
                .GetValue(fixture.Window.PlatformImpl));
            deactivated();
            Dispatcher.UIThread.RunJobs();
            Assert.True(otherControl.Focus());
            Assert.False(fixture.Window.IsActive);

            await fixture.CompleteStartupAsync();

            Assert.False(fixture.Window.IsActive);
            Assert.True(otherWindow.IsActive);
            Assert.Same(otherControl, otherWindow.FocusManager!.GetFocusedElement());
        }
        finally
        {
            otherWindow.Close();
        }
    }

    [AvaloniaFact]
    public async Task Startup_CompletingAfterCloseDoesNotShowOrFocusTheClosedWindow()
    {
        using var fixture = new StartupFixture();
        fixture.Window.Show();
        Dispatcher.UIThread.RunJobs();
        fixture.Sources.Release();
        await WaitForStartupConditionAsync(() => fixture.Playlist.Started.Task.IsCompletedSuccessfully);
        fixture.Window.Close();
        var focusEventsAfterClose = 0;
        fixture.Window.AddHandler(InputElement.GotFocusEvent, (_, _) => focusEventsAfterClose++);

        fixture.Playlist.Release();
        fixture.Provider.Completion.TrySetResult();
        await WaitForStartupConditionAsync(() => fixture.Playlist.Completion.Task.IsCompletedSuccessfully);
        await Task.Yield();
        Dispatcher.UIThread.RunJobs();

        Assert.False(fixture.Window.IsVisible);
        Assert.Equal(0, focusEventsAfterClose);
    }

    private static async Task WaitForStartupConditionAsync(Func<bool> condition)
    {
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(5);
        while (!condition() && DateTimeOffset.UtcNow < deadline)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
        }

        Assert.True(condition(), "Startup did not reach the expected lifecycle checkpoint.");
        Dispatcher.UIThread.RunJobs();
    }

    private sealed class StartupFixture : IDisposable
    {
        public StartupFixture(IWindowService? windowService = null)
        {
            var coordinator = new FocusCoordinator();
            Model = new MainWindowViewModel(
                Playlist, Sources, new ImmediatePlaybackService(), new EmptyEpgSourceManager(),
                windowService ?? new NoOpWindowService(), new RecordingAccessibleStatusService(), coordinator);
            Window.Initialize(Model, coordinator, Provider);
        }

        public MainWindow Window { get; } = new();

        public MainWindowViewModel Model { get; }

        public GatedStartupSources Sources { get; } = new();

        public GatedStartupPlaylist Playlist { get; } = new();

        public GatedStartupProvider Provider { get; } = new();

        public async Task CompleteStartupAsync()
        {
            Sources.Release();
            await WaitForStartupConditionAsync(() => Playlist.Started.Task.IsCompletedSuccessfully);
            Assert.True(Model.IsLoading);
            Playlist.Release();
            await WaitForStartupConditionAsync(() => !Model.IsLoading);
            Provider.Completion.TrySetResult();
            await Task.Yield();
            Dispatcher.UIThread.RunJobs();
        }

        public void Dispose()
        {
            Window.Close();
            Sources.Release();
            Playlist.Release();
            Provider.Completion.TrySetResult();
            Model.Dispose();
            Dispatcher.UIThread.RunJobs();
        }
    }

    private sealed class GatedStartupSources : IPlaylistSourceStore
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource<IReadOnlyList<PlaylistSource>> Completion { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<IReadOnlyList<PlaylistSource>> GetAllAsync(CancellationToken cancellationToken = default)
        {
            Started.TrySetResult();
            return Completion.Task;
        }

        public void Release() => Completion.TrySetResult(
            [new PlaylistSource(PlaylistSourceId.New(), "Startup test", PlaylistSourceKind.File, "test.m3u")]);

        public Task<PlaylistSource> ImportFileAsync(LocalPlaylistSourceImport import, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task RefreshFileAsync(PlaylistSource source, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task SaveAsync(PlaylistSource source, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<bool> RemoveAsync(PlaylistSourceId sourceId, CancellationToken cancellationToken = default) => Task.FromResult(false);
    }

    private sealed class GatedStartupPlaylist : IPlaylistService
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource<PlaylistLoadResult> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<PlaylistLoadResult> LoadAsync(PlaylistSource source, CancellationToken cancellationToken = default)
        {
            Started.TrySetResult();
            return Completion.Task;
        }

        public void Release() => Completion.TrySetResult(
            PlaylistLoadResult.Success(new PlaylistParseResult(new PlaylistHeader(), [], [], "UTF-8", 0)));
    }

    private sealed class GatedStartupProvider : ILibVlcMediaPlayerProvider
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task PrepareAsync(CancellationToken cancellationToken = default)
        {
            Started.TrySetResult();
            return Completion.Task;
        }

        public LibVLCSharp.Shared.MediaPlayer MediaPlayer => throw new InvalidOperationException("Startup must not attach a player.");

        public void SetVideoViewport(int width, int height) { }

        public string LibVlcVersion => "Startup test";
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StopOrDisposeDuringPlayerPreparation_PreventsObsoletePlayAndPlayerViewActivation(bool close)
    {
        var sourceId = PlaylistSourceId.New();
        var source = new PlaylistSource(sourceId, "Test", PlaylistSourceKind.File, "test.m3u");
        var channel = new Channel(ChannelId.New(), sourceId, "Test", "https://example.test/live");
        var playback = new ImmediatePlaybackService { Preparation = new TaskCompletionSource() };
        using var model = new MainWindowViewModel(
            new FixedPlaylistService(PlaylistLoadResult.Success(new PlaylistParseResult(new PlaylistHeader(), [channel], [], "UTF-8", 0))),
            new FixedPlaylistSourceStore(source), playback, new EmptyEpgSourceManager(),
            new NoOpWindowService(), new RecordingAccessibleStatusService(), new FocusCoordinator());
        await model.InitializeAsync();

        var play = model.PlaySelectedCommand.ExecuteAsync(null);
        Assert.False(play.IsCompleted);
        if (close)
        {
            model.Dispose();
        }
        else
        {
            await model.StopCommand.ExecuteAsync(null);
        }
        playback.Preparation.SetResult();
        await play;

        Assert.Empty(playback.PlayedChannelNames);
        Assert.False(model.IsPlayerViewVisible);
        Assert.True(model.IsChannelListViewVisible);
    }

    [AvaloniaFact]
    public async Task FavoriteAndRecording_UseLoadedAndPlayingSourcesWhenSelectorAndLoadedListDiffer()
    {
        var first = new PlaylistSource(PlaylistSourceId.New(), "First", PlaylistSourceKind.File, "first.m3u");
        var second = new PlaylistSource(PlaylistSourceId.New(), "Second", PlaylistSourceKind.File, "second.m3u");
        var firstChannel = new Channel(ChannelId.New(), first.Id, "First channel", "https://example.test/first");
        var secondChannel = new Channel(ChannelId.New(), second.Id, "Second channel", "https://example.test/second");
        var preferences = new MemoryPreferenceStore(AppPreferences.CreateDefault());
        var recording = new ControllableRecordingCoordinator();
        var playback = new ImmediatePlaybackService();
        using var model = new MainWindowViewModel(
            new SourcePlaylistService(new Dictionary<PlaylistSourceId, Channel> { [first.Id] = firstChannel, [second.Id] = secondChannel }),
            new FixedPlaylistSourceStore(first, second), playback, new EmptyEpgSourceManager(),
            new NoOpWindowService(), new RecordingAccessibleStatusService(), new FocusCoordinator(),
            new AppPreferencesService(preferences), recording);
        await model.InitializeAsync();

        // Selecting the second source does not load it until F5. A favorite
        // from that source must still load its playlist before resolving its ID.
        model.SelectedSource = model.Sources[1];
        await model.PlayFavoriteAsync(second.Id.Value, secondChannel.Id.Value);
        Assert.Equal([secondChannel.Name], playback.PlayedChannelNames);

        // F5 can replace the list while the second source keeps playing.
        model.SelectedSource = model.Sources[0];
        await model.RefreshSourceCommand.ExecuteAsync(null);
        await model.AddCurrentToFavoritesCommand.ExecuteAsync(null);
        await model.StartVideoRecordingCommand.ExecuteAsync(null);

        var favorite = Assert.Single(preferences.Settings.Favorites);
        Assert.Equal(second.Id.Value, favorite.PlaylistSourceId);
        Assert.Equal(secondChannel.Id.Value, favorite.ChannelId);
        Assert.Same(secondChannel, recording.StartedChannel);
        Assert.Equal(firstChannel.Id.ToString(), Assert.Single(model.Channels).Id);
    }

    [AvaloniaFact]
    public async Task ControlL_DuringPlayerActivationRetainsListFocusAfterPlaybackStarts()
    {
        var coordinator = new FocusCoordinator();
        using var model = CreateSearchViewModel(coordinator);
        var window = new MainWindow { DataContext = model };
        var focusHandler = typeof(MainWindow).GetMethod("OnFocusRequested", BindingFlags.NonPublic | BindingFlags.Instance)!
            .CreateDelegate<EventHandler<FocusRequest>>(window);
        coordinator.FocusRequested += focusHandler;
        try
        {
            window.Show();
            window.Activate();
            await model.InitializeAsync();
            var play = model.PlaySelectedCommand.ExecuteAsync(null);
            model.ToggleChannelListCommand.Execute(null);
            await play;
            Dispatcher.UIThread.RunJobs();

            Assert.True(model.IsChannelListViewVisible);
            Assert.True(model.IsPlayerViewVisible);
            Assert.True(window.FindControl<ListBox>("ChannelList")!.IsKeyboardFocusWithin);
        }
        finally
        {
            coordinator.FocusRequested -= focusHandler;
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FullscreenFillsTheWindowUntilTabRevealsControlsAndEscapeRestoresFocus(bool moveBackwardFirst)
    {
        var coordinator = new FocusCoordinator();
        var channelName = string.Concat(Enumerable.Repeat("Long synthetic channel name ", 50)).TrimEnd();
        using var model = CreateSearchViewModel(coordinator, channelName);
        var window = new MainWindow { DataContext = model, Width = 780, Height = 560 };
        coordinator.FocusRequested += typeof(MainWindow).GetMethod("OnFocusRequested", BindingFlags.NonPublic | BindingFlags.Instance)!
            .CreateDelegate<EventHandler<FocusRequest>>(window);
        try
        {
            window.Show();
            window.Activate();
            await model.InitializeAsync();
            await model.PlaySelectedCommand.ExecuteAsync(null);
            model.ReturnToChannelListCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            var player = window.FindControl<Grid>("PlayerView")!;
            var list = window.FindControl<ListBox>("ChannelList")!;
            var video = window.FindControl<AccessibleVideoView>("VideoView")!;
            var fullscreen = window.FindControl<Button>("FullscreenButton")!;
            var pause = window.FindControl<Button>("PauseResumeButton")!;
            var stop = window.FindControl<Button>("StopPlaybackButton")!;
            var volumeSlider = window.FindControl<Slider>("VolumeSlider")!;
            var root = Assert.IsType<Grid>(window.Content);
            var menu = window.FindControl<Menu>("MainMenu")!;
            var statusBar = window.FindControl<Border>("StatusBar")!;
            var displayName = player.Children.OfType<StackPanel>().Single().Children.OfType<TextBlock>().First();
            var toolbar = window.FindControl<ScrollViewer>("PlaybackControlsScroll")!;
            var volume = window.FindControl<Grid>("VolumeControls")!;
            var splitWidth = video.Bounds.Width;
            Assert.True(list.IsKeyboardFocusWithin);
            var previousFocus = window.FocusManager!.GetFocusedElement();
            Assert.True(video.Bounds.Height > 0, $"Video {video.Bounds}, player {player.Bounds}, toolbar {toolbar.Bounds}, volume {volume.Bounds}.");
            Assert.True(volume.Bounds.Y >= toolbar.Bounds.Bottom);
            Assert.True(volume.Bounds.Bottom <= player.Bounds.Height);
            Assert.Equal(channelName, AutomationProperties.GetName(displayName));

            window.KeyPress(Key.F11, RawInputModifiers.None, PhysicalKey.F11, null);
            window.KeyRelease(Key.F11, RawInputModifiers.None, PhysicalKey.F11, null);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.Equal(WindowState.FullScreen, window.WindowState);
            Assert.True(model.IsPlaybackFullscreen);
            Assert.False(model.IsChannelListViewVisible);
            Assert.Same(video, window.FindControl<AccessibleVideoView>("VideoView"));
            Assert.Equal(root.Bounds.Width, video.Bounds.Width, 1);
            Assert.Equal(root.Bounds.Height, video.Bounds.Height, 1);
            Assert.Equal(default(Point), video.TranslatePoint(default, root)!.Value);
            Assert.True(video.Bounds.Width > splitWidth);
            Assert.False(menu.IsEffectivelyVisible);
            Assert.False(toolbar.IsEffectivelyVisible);
            Assert.False(volume.IsEffectivelyVisible);
            Assert.Equal(0, statusBar.Bounds.Height);
            Assert.True(statusBar.IsVisible);
            Assert.Same(player, window.FocusManager.GetFocusedElement());
            var playerPeer = ControlAutomationPeer.CreatePeerForElement(player);
            Assert.True(playerPeer.IsControlElement());
            Assert.True(playerPeer.HasKeyboardFocus());
            Assert.Equal(AutomationControlType.Group, playerPeer.GetAutomationControlType());
            Assert.Contains("Tab", playerPeer.GetName(), StringComparison.Ordinal);
            Assert.Equal(fullscreen.Content, AutomationProperties.GetName(fullscreen));

            PressTab(moveBackwardFirst);
            Assert.True(toolbar.IsEffectivelyVisible);
            Assert.True(volume.IsEffectivelyVisible);
            Assert.False(menu.IsEffectivelyVisible);
            Assert.Equal(WindowState.FullScreen, window.WindowState);
            Assert.False(player.Focusable);
            var firstPlayerControl = pause.IsEffectivelyEnabled ? pause : stop;
            Assert.Same(moveBackwardFirst ? (Control)volumeSlider : firstPlayerControl,
                window.FocusManager.GetFocusedElement());

            PressTab(!moveBackwardFirst);
            var wrapped = moveBackwardFirst ? (Control)firstPlayerControl : volumeSlider;
            Assert.Same(wrapped, window.FocusManager.GetFocusedElement());
            var wrappedPeer = ControlAutomationPeer.CreatePeerForElement(wrapped);
            Assert.True(wrappedPeer.HasKeyboardFocus());
            Assert.False(string.IsNullOrWhiteSpace(wrappedPeer.GetName()));

            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.Equal(WindowState.Normal, window.WindowState);
            Assert.False(model.IsPlaybackFullscreen);
            Assert.True(model.IsChannelListViewVisible);
            Assert.Equal(splitWidth, video.Bounds.Width);
            Assert.True(menu.IsEffectivelyVisible);
            Assert.True(toolbar.IsEffectivelyVisible);
            Assert.True(volume.IsEffectivelyVisible);
            Assert.True(list.IsKeyboardFocusWithin);
            Assert.Same(previousFocus, window.FocusManager.GetFocusedElement());

            PressTab(moveBackward: false);
            Assert.NotSame(previousFocus, window.FocusManager.GetFocusedElement());

            var focusBeforeOpeningFullscreenMenu = window.FocusManager.GetFocusedElement();
            window.KeyPress(Key.F11, RawInputModifiers.None, PhysicalKey.F11, null);
            window.KeyRelease(Key.F11, RawInputModifiers.None, PhysicalKey.F11, null);
            Dispatcher.UIThread.RunJobs();
            PressTab(moveBackward: true);
            Assert.Same(volumeSlider, window.FocusManager.GetFocusedElement());

            if (moveBackwardFirst)
            {
                menu.Open();
            }
            else
            {
                window.KeyPress(Key.F10, RawInputModifiers.None, PhysicalKey.F10, null);
                window.KeyRelease(Key.F10, RawInputModifiers.None, PhysicalKey.F10, null);
            }

            Assert.Equal(WindowState.Normal, window.WindowState);
            Assert.True(menu.IsVisible && menu.IsOpen);
            Dispatcher.UIThread.RunJobs();
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Dispatcher.UIThread.RunJobs();
            Assert.False(menu.IsOpen);
            Assert.Same(focusBeforeOpeningFullscreenMenu, window.FocusManager.GetFocusedElement());

            void PressTab(bool moveBackward)
            {
                var modifiers = moveBackward ? RawInputModifiers.Shift : RawInputModifiers.None;
                window.KeyPress(Key.Tab, modifiers, PhysicalKey.Tab, null);
                window.KeyRelease(Key.Tab, modifiers, PhysicalKey.Tab, null);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
            }
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task RapidPageNavigationAndVideoOutputChangesKeepPlayerControlsFocused()
    {
        var coordinator = new FocusCoordinator();
        using var model = CreateSearchViewModel(coordinator);
        var window = new MainWindow { DataContext = model };
        var focusHandler = typeof(MainWindow).GetMethod("OnFocusRequested", BindingFlags.NonPublic | BindingFlags.Instance)!
            .CreateDelegate<EventHandler<FocusRequest>>(window);
        var videoOutputChanged = typeof(MainWindow).GetMethod("QueueVideoOutputFocusRecovery", BindingFlags.NonPublic | BindingFlags.Instance)!
            .CreateDelegate<Action>(window);
        coordinator.FocusRequested += focusHandler;
        try
        {
            window.Show();
            window.Activate();
            await model.InitializeAsync();
            await model.PlaySelectedCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            for (var cycle = 0; cycle < 20; cycle++)
            {
                var key = cycle % 2 == 0 ? Key.PageDown : Key.PageUp;
                window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
                window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
                var command = cycle % 2 == 0 ? model.NextChannelCommand : model.PreviousChannelCommand;
                await command.ExecutionTask!;
                Dispatcher.UIThread.RunJobs();
                Assert.Equal(cycle % 2 == 0 ? "Paramount" : "Canal+", model.CurrentChannelName);

                // A burst from VLC after changing channels must preserve the
                // control reached by Tab and Shift+Tab, including its UIA peer.
                var modifiers = cycle % 2 == 0 ? RawInputModifiers.None : RawInputModifiers.Shift;
                window.KeyPress(Key.Tab, modifiers, PhysicalKey.Tab, null);
                window.KeyRelease(Key.Tab, modifiers, PhysicalKey.Tab, null);
                var chosen = Assert.IsAssignableFrom<Control>(window.FocusManager!.GetFocusedElement());
                var peer = ControlAutomationPeer.CreatePeerForElement(chosen);
                for (var output = 0; output < 5; output++)
                {
                    videoOutputChanged();
                }
                Dispatcher.UIThread.RunJobs();
                Assert.Same(chosen, window.FocusManager.GetFocusedElement());
                Assert.True(peer.HasKeyboardFocus());
                Assert.True(window.FindControl<Grid>("PlayerView")!.IsKeyboardFocusWithin);
            }

            // A native event can arrive long after the last status checkpoint.
            await Task.Delay(350, TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
            window.FocusManager!.Focus(null);
            videoOutputChanged();
            Dispatcher.UIThread.RunJobs();
            Assert.Same(window.FindControl<Button>("PauseResumeButton"), window.FocusManager.GetFocusedElement());

            // A queued native event must respect a newer Ctrl+L view change.
            videoOutputChanged();
            model.ToggleChannelListCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            Assert.True(window.FindControl<ListBox>("ChannelList")!.IsKeyboardFocusWithin);
            Assert.True(model.IsChannelListViewVisible);
            model.ToggleChannelListCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            Assert.True(window.FindControl<Grid>("PlayerView")!.IsKeyboardFocusWithin);
        }
        finally
        {
            coordinator.FocusRequested -= focusHandler;
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task ControlL_TogglesListWithoutRestartingPlaybackAndPreservesListContainers()
    {
        var coordinator = new FocusCoordinator();
        using var model = CreateSearchViewModel(coordinator);
        var window = new MainWindow { DataContext = model };
        var focusHandler = typeof(MainWindow).GetMethod("OnFocusRequested", BindingFlags.NonPublic | BindingFlags.Instance)!
            .CreateDelegate<EventHandler<FocusRequest>>(window);
        coordinator.FocusRequested += focusHandler;
        try
        {
            window.Show();
            window.Activate();
            await model.InitializeAsync();
            Dispatcher.UIThread.RunJobs();
            var list = window.FindControl<ListBox>("ChannelList")!;
            var channel = model.SelectedChannel!;
            var row = list.ContainerFromItem(channel);
            var playerActivations = 0;
            model.PlayerViewRequested += (_, _) => playerActivations++;

            PressControlL(window);
            Assert.True(model.IsChannelListViewVisible);
            Assert.False(model.IsPlayerViewVisible);
            await model.PlaySelectedCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            for (var cycle = 0; cycle < 3; cycle++)
            {
                PressControlL(window);
                Assert.True(model.IsChannelListViewVisible);
                Assert.True(model.IsPlayerViewVisible);
                Assert.Same(row, window.FocusManager!.GetFocusedElement());
                PressControlL(window);
                Assert.False(model.IsChannelListViewVisible);
                Assert.True(model.IsPlayerViewVisible);
                Assert.Same(window.FindControl<Button>("PauseResumeButton"), window.FocusManager!.GetFocusedElement());
                PressWindowTab(window);
                Assert.True(window.FindControl<Grid>("PlayerView")!.IsKeyboardFocusWithin);
            }

            Assert.Equal(1, playerActivations);
            Assert.Same(row, list.ContainerFromItem(channel));
            await model.StopCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            PressControlL(window);
            Assert.True(model.IsChannelListViewVisible);
            Assert.False(model.IsPlayerViewVisible);
        }
        finally
        {
            coordinator.FocusRequested -= focusHandler;
            window.Close();
        }
    }

    private static void PressControlL(Window window)
    {
        window.KeyPress(Key.L, RawInputModifiers.Control, PhysicalKey.L, "l");
        window.KeyRelease(Key.L, RawInputModifiers.Control, PhysicalKey.L, "l");
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaTheory]
    [InlineData("fokus", 1)]
    [InlineData("polsat sport 1", 1)]
    [InlineData("polsat", 2)]
    public async Task FilteredChannel_EnterAfterTabAndAfterStopFocusesPlayerAndPreservesNavigation(string query, int count)
    {
        var coordinator = new FocusCoordinator();
        using var model = CreateSearchViewModel(coordinator, "Fokus", "Polsat Sport 1", "Polsat Sport 2", "TVP 1");
        var window = new MainWindow { DataContext = model };
        var focusHandler = typeof(MainWindow).GetMethod("OnFocusRequested", BindingFlags.NonPublic | BindingFlags.Instance)!
            .CreateDelegate<EventHandler<FocusRequest>>(window);
        coordinator.FocusRequested += focusHandler;
        try
        {
            window.Show();
            window.Activate();
            await model.InitializeAsync();
            Dispatcher.UIThread.RunJobs();
            var search = window.FindControl<AccessibleSearchBox>("SearchBox")!;
            Assert.True(search.FocusEditor());
            window.KeyTextInput(query);
            await Task.Delay(400, TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(count, model.Channels.Count);

            PressWindowTab(window);
            PressWindowTab(window);
            var list = window.FindControl<ListBox>("ChannelList")!;
            var pause = window.FindControl<Button>("PauseResumeButton")!;
            for (var cycle = 0; cycle < 2; cycle++)
            {
                Assert.True(list.IsKeyboardFocusWithin);
                var channel = model.SelectedChannel!;
                var row = Assert.IsType<ListBoxItem>(list.ContainerFromItem(channel));
                window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                await model.PlaySelectedCommand.ExecutionTask!;
                Dispatcher.UIThread.RunJobs();

                Assert.Same(pause, window.FocusManager?.GetFocusedElement());
                Assert.True(ControlAutomationPeer.CreatePeerForElement(pause).HasKeyboardFocus());
                Assert.True(model.IsPlayerViewVisible);
                PressWindowTab(window);
                var nextControl = window.FocusManager?.GetFocusedElement();
                Assert.NotSame(pause, nextControl);
                Assert.IsType<Button>(nextControl);
                await Task.Delay(400, TestContext.Current.CancellationToken);
                Dispatcher.UIThread.RunJobs();
                Assert.Same(nextControl, window.FocusManager?.GetFocusedElement());

                await model.StopCommand.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();
                Assert.Same(row, window.FocusManager?.GetFocusedElement());
                Assert.Same(row, list.ContainerFromItem(channel));
                Assert.Equal(query, model.SearchText);
                Assert.Equal(query, search.Text);
                Assert.Equal(count, model.Channels.Count);
                if (cycle == 0 && count > 1)
                {
                    window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
                    window.KeyRelease(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
                    Dispatcher.UIThread.RunJobs();
                    Assert.NotSame(channel, model.SelectedChannel);
                }
            }
        }
        finally
        {
            coordinator.FocusRequested -= focusHandler;
            window.Close();
        }
    }

    private static void PressWindowTab(Window window)
    {
        window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
        window.KeyRelease(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public async Task ChannelTextInput_FocusesMatchOutsideRealizedRowsEvenAfterUnmatchedCharacter()
    {
        string[] names = [.. Enumerable.Range(1, 150).Select(index => $"Kanał {index}"), "Polsat"];
        using var model = CreateSearchViewModel(names);
        var window = new MainWindow { DataContext = model };
        try
        {
            window.Show();
            window.Activate();
            await model.InitializeAsync();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var list = window.FindControl<ListBox>("ChannelList")!;
            Assert.Null(list.ContainerFromItem(model.Channels[^1]));
            Assert.True(((ListBoxItem)list.ContainerFromItem(model.SelectedChannel!)!).Focus());
            window.KeyTextInput("pol");
            window.KeyTextInput("x");
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("Polsat", model.SelectedChannel?.Name);
            Assert.True(((ListBoxItem)list.ContainerFromItem(model.SelectedChannel!)!).IsFocused);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task ChannelTextInput_NarrowsPrefixFocusesStandardRowAndDoesNotStealTabFocus()
    {
        using var model = CreateSearchViewModel();
        var window = new MainWindow { DataContext = model };
        try
        {
            window.Show();
            window.Activate();
            await model.InitializeAsync();
            Dispatcher.UIThread.RunJobs();
            var list = window.FindControl<ListBox>("ChannelList")!;
            window.UpdateLayout();
            Assert.True(((ListBoxItem)list.ContainerFromItem(model.SelectedChannel!)!).Focus());
            Assert.True(list.IsKeyboardFocusWithin);
            window.KeyTextInput("p");
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("Paramount", model.SelectedChannel?.Name);
            window.KeyTextInput("o");
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("Polsat", model.SelectedChannel?.Name);
            window.KeyTextInput("l");
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("Polsat", model.SelectedChannel?.Name);
            var row = Assert.IsType<ListBoxItem>(list.ContainerFromItem(model.SelectedChannel!));
            Assert.True(row.IsFocused);
            var peer = ControlAutomationPeer.CreatePeerForElement(row)!;
            Assert.True(peer.GetProvider<ISelectionItemProvider>()!.IsSelected);
            Assert.StartsWith("Polsat", peer.GetName(), StringComparison.Ordinal);

            // Queue a new match and leave the list before its focus callback runs.
            window.KeyTextInput("o");
            var button = window.FindControl<Grid>("ChannelActionsPanel")!.Children.OfType<Button>()
                .First(control => control.IsEffectivelyVisible && control.IsEffectivelyEnabled);
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            window.KeyRelease(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            Dispatcher.UIThread.RunJobs();
            Assert.True(button.IsFocused);
            Assert.Equal("Polo TV", model.SelectedChannel?.Name);

            Assert.True(((ListBoxItem)list.ContainerFromItem(model.SelectedChannel!)!).Focus());
            window.KeyTextInput("pol");
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("Polsat", model.SelectedChannel?.Name);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task SupersededPlaylistLoad_CannotPublishOldChannelsOrClearNewLoadingState()
    {
        var source = new PlaylistSource(PlaylistSourceId.New(), "Test", PlaylistSourceKind.File, "test.m3u");
        var loader = new DelayedPlaylistService();
        var status = new RecordingAccessibleStatusService();
        using var model = new MainWindowViewModel(loader, new FixedPlaylistSourceStore(source),
            new ImmediatePlaybackService(), new EmptyEpgSourceManager(), new NoOpWindowService(), status, new FocusCoordinator());
        var firstLoad = model.InitializeAsync();
        var secondLoad = model.InitializeAsync();
        Assert.Equal(2, loader.Loads.Count);
        loader.Loads[0].SetResult(CreatePlaylist(source, "Stary kanał"));
        await firstLoad;
        Assert.True(model.IsLoading);
        Assert.Empty(model.Channels);
        Assert.DoesNotContain("Anulowano", status.StatusMessage, StringComparison.Ordinal);
        loader.Loads[1].SetResult(CreatePlaylist(source, "Nowy kanał"));
        await secondLoad;
        Assert.False(model.IsLoading);
        Assert.Equal("Nowy kanał", Assert.Single(model.Channels).Name);
    }

    private static PlaylistLoadResult CreatePlaylist(PlaylistSource source, params string[] names) =>
        PlaylistLoadResult.Success(new PlaylistParseResult(new PlaylistHeader(),
            names.Select(name => new Channel(ChannelId.New(), source.Id, name, "https://example.invalid/live")).ToArray(),
            [], "UTF-8", 0));

    private static MainWindowViewModel CreateSearchViewModel(params string[] names)
        => CreateSearchViewModel(new FocusCoordinator(), names);

    private static MainWindowViewModel CreateSearchViewModel(IFocusCoordinator coordinator, params string[] names)
    {
        var source = new PlaylistSource(PlaylistSourceId.New(), "Test", PlaylistSourceKind.File, "test.m3u");
        return new MainWindowViewModel(new FixedPlaylistService(CreatePlaylist(source,
            names.Length > 0 ? names : ["Canal+", "Paramount", "Polsat", "Polsat News", "Polo TV"])),
            new FixedPlaylistSourceStore(source), new ImmediatePlaybackService(), new EmptyEpgSourceManager(),
            new NoOpWindowService(), new RecordingAccessibleStatusService(), coordinator);
    }

    private sealed class DelayedPlaylistService : IPlaylistService
    {
        public List<TaskCompletionSource<PlaylistLoadResult>> Loads { get; } = [];
        public Task<PlaylistLoadResult> LoadAsync(PlaylistSource source, CancellationToken cancellationToken = default)
        {
            var completion = new TaskCompletionSource<PlaylistLoadResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            Loads.Add(completion);
            return completion.Task;
        }
    }

    [AvaloniaFact]
    public Task ClosingDuringRecording_CancelKeepsRecordingActive() =>
        VerifyRecordingCloseAsync(confirmationResult: false, expectedStopCalls: 0);

    [AvaloniaFact]
    public Task ClosingDuringRecording_ConfirmationStopsRecording() =>
        VerifyRecordingCloseAsync(confirmationResult: true, expectedStopCalls: 1);

    private static async Task VerifyRecordingCloseAsync(
        bool confirmationResult,
        int expectedStopCalls)
    {
        var recording = new ControllableRecordingCoordinator();
        using var viewModel = new MainWindowViewModel(
            new FixedPlaylistService(PlaylistLoadResult.Success(new PlaylistParseResult(
                new PlaylistHeader(),
                [],
                [],
                "UTF-8",
                0))),
            new FixedPlaylistSourceStore(new PlaylistSource(
                PlaylistSourceId.New(),
                "Test playlist",
                PlaylistSourceKind.File,
                "test.m3u")),
            new ImmediatePlaybackService(),
            new EmptyEpgSourceManager(),
            new NoOpWindowService(confirmationResult),
            new RecordingAccessibleStatusService(),
            new FocusCoordinator(),
            recordingCoordinator: recording);
        recording.Publish(RecordingState.Recording);
        Dispatcher.UIThread.RunJobs();

        var canClose = await viewModel.ConfirmCloseAsync();

        Assert.Equal(confirmationResult, canClose);
        Assert.Equal(expectedStopCalls, recording.StopCallCount);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RecordingQuitConsentPrecedesUpdaterCancellation(bool acceptQuit)
    {
        var recording = new ControllableRecordingCoordinator();
        using var model = new MainWindowViewModel(
            new FixedPlaylistService(PlaylistLoadResult.Success(new PlaylistParseResult(new PlaylistHeader(), [], [], "UTF-8", 0))),
            new FixedPlaylistSourceStore(), new ImmediatePlaybackService(), new EmptyEpgSourceManager(),
            new NoOpWindowService(acceptQuit), new RecordingAccessibleStatusService(), new FocusCoordinator(), recordingCoordinator: recording);
        var handler = new HeldUpdateMetadata();
        var window = new MainWindow { DataContext = model };
        window.Show(); window.Activate();
        await using var update = new UpdateStartupSession(window, new Version(2, 0, 2), System.Runtime.InteropServices.Architecture.X64,
            () => new HttpClient(handler));
        UpdateStartup.ForOwner(window, _ => update);
        try
        {
            recording.Publish(RecordingState.Recording); Dispatcher.UIThread.RunJobs();
            update.Request(manual: false);
            await handler.Started.Task.WaitAsync(TimeSpan.FromSeconds(2));
            window.Close(); Dispatcher.UIThread.RunJobs();
            if (acceptQuit)
            {
                await update.Completion;
                for (var tick = 0; tick < 100 && window.IsVisible; tick++) { await Task.Delay(10); Dispatcher.UIThread.RunJobs(); }
                Assert.False(window.IsVisible); Assert.True(handler.Token.IsCancellationRequested);
            }
            else
            {
                Assert.True(window.IsVisible); Assert.False(handler.Token.IsCancellationRequested);
                Assert.True(update.HasWork); Assert.Equal(0, recording.StopCallCount);
            }
        }
        finally
        {
            await update.StopAsync(); recording.Publish(RecordingState.Completed); Dispatcher.UIThread.RunJobs(); window.Close();
        }
    }

    private sealed class HeldUpdateMetadata : HttpMessageHandler
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public CancellationToken Token { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Token = cancellationToken; Started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK);
        }
    }

    [AvaloniaFact]
    public async Task Favorites_AreLoadedPersistedAndFilterTheExistingChannelList()
    {
        var sourceId = PlaylistSourceId.New();
        var source = new PlaylistSource(sourceId, "Test playlist", PlaylistSourceKind.File, "test.m3u");
        var favoriteChannel = new Channel(ChannelId.New(), sourceId, "TTV", "https://example.test/1");
        var otherChannel = new Channel(ChannelId.New(), sourceId, "TVP 1", "https://example.test/2");
        var playlist = new PlaylistParseResult(
            new PlaylistHeader(),
            [favoriteChannel, otherChannel],
            [],
            "UTF-8",
            0);
        var preferenceStore = new MemoryPreferenceStore(new AppPreferences
        {
            Favorites =
            [
                new FavoriteChannelPreference(
                    sourceId.Value,
                    favoriteChannel.Id.Value,
                    favoriteChannel.Name),
            ],
        });

        using var viewModel = new MainWindowViewModel(
            new FixedPlaylistService(PlaylistLoadResult.Success(playlist)),
            new FixedPlaylistSourceStore(source),
            new ImmediatePlaybackService(),
            new EmptyEpgSourceManager(),
            new NoOpWindowService(),
            new RecordingAccessibleStatusService(),
            new FocusCoordinator(),
            new AppPreferencesService(preferenceStore));

        await viewModel.InitializeAsync();

        Assert.Equal(2, viewModel.Channels.Count);
        Assert.True(Assert.Single(viewModel.Channels, item => item.Id == favoriteChannel.Id.ToString()).IsFavorite);
        viewModel.ToggleFavoritesFilterCommand.Execute(null);
        Assert.Equal(favoriteChannel.Id.ToString(), Assert.Single(viewModel.Channels).Id);

        await viewModel.ToggleFavoriteCommand.ExecuteAsync(null);

        Assert.Empty(viewModel.Channels);
        Assert.Empty(preferenceStore.Settings.Favorites);
    }

    [AvaloniaFact]
    public async Task SearchText_DebouncesChannelListRebuilds()
    {
        var sourceId = PlaylistSourceId.New();
        var source = new PlaylistSource(sourceId, "Test playlist", PlaylistSourceKind.File, "test.m3u");
        var channel = new Channel(
            ChannelId.New(),
            sourceId,
            "Test channel",
            "https://example.test/live",
            groupTitle: "Test group");
        var playlist = new PlaylistParseResult(
            new PlaylistHeader(),
            [channel],
            [],
            "UTF-8",
            0);

        using var viewModel = new MainWindowViewModel(
            new FixedPlaylistService(PlaylistLoadResult.Success(playlist)),
            new FixedPlaylistSourceStore(source),
            new ControllablePlaybackService(),
            new EmptyEpgSourceManager(),
            new NoOpWindowService(),
            new RecordingAccessibleStatusService(),
            new FocusCoordinator());

        await viewModel.InitializeAsync();
        Assert.Single(viewModel.Channels);

        viewModel.SearchText = "brak takiego kanału";

        // Wpisywanie nie przebudowuje listy synchronicznie po każdym znaku.
        Assert.Single(viewModel.Channels);

        await Task.Delay(TimeSpan.FromMilliseconds(400));
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(viewModel.Channels);
    }

    [AvaloniaFact]
    public async Task ChannelLetterJump_SelectsNextMatchingChannelAndWraps()
    {
        var sourceId = PlaylistSourceId.New();
        var source = new PlaylistSource(sourceId, "Test playlist", PlaylistSourceKind.File, "test.m3u");
        Channel[] channels =
        [
            new(ChannelId.New(), sourceId, "Canal+", "https://example.test/1"),
            new(ChannelId.New(), sourceId, "TTV", "https://example.test/2"),
            new(ChannelId.New(), sourceId, "TVP 1", "https://example.test/3"),
            new(ChannelId.New(), sourceId, "TTV 2", "https://example.test/4"),
            new(ChannelId.New(), sourceId, "Łódź TV", "https://example.test/5"),
        ];

        using var viewModel = new MainWindowViewModel(
            new FixedPlaylistService(PlaylistLoadResult.Success(
                new PlaylistParseResult(new PlaylistHeader(), channels, [], "UTF-8", 0))),
            new FixedPlaylistSourceStore(source),
            new ImmediatePlaybackService(),
            new EmptyEpgSourceManager(),
            new NoOpWindowService(),
            new RecordingAccessibleStatusService(),
            new FocusCoordinator());

        await viewModel.InitializeAsync();
        viewModel.SelectedChannel = Assert.Single(viewModel.Channels, channel => channel.Name == "Canal+");

        Assert.Equal("TTV", viewModel.SelectNextChannelStartingWith("t")?.Name);
        Assert.Equal("TVP 1", viewModel.SelectNextChannelStartingWith("T")?.Name);
        Assert.Equal("TTV 2", viewModel.SelectNextChannelStartingWith("t")?.Name);
        Assert.Equal("TTV", viewModel.SelectNextChannelStartingWith("t")?.Name);
        Assert.Equal("Łódź TV", viewModel.SelectNextChannelStartingWith("l")?.Name);

        ChannelListItemViewModel selectedBeforeMiss = viewModel.SelectedChannel!;
        Assert.Null(viewModel.SelectNextChannelStartingWith("x"));
        Assert.Same(selectedBeforeMiss, viewModel.SelectedChannel);
    }

    [AvaloniaFact]
    public async Task ReturnToChannelList_WhilePlaybackCommandIsPending_RestoresFocusAndKeepsControlsResponsive()
    {
        var sourceId = PlaylistSourceId.New();
        var source = new PlaylistSource(sourceId, "Test playlist", PlaylistSourceKind.File, "test.m3u");
        var channel = new Channel(
            ChannelId.New(),
            sourceId,
            "Test channel",
            "https://example.test/live",
            groupTitle: "Test group");
        var playlist = new PlaylistParseResult(
            new PlaylistHeader(),
            [channel],
            [],
            "UTF-8",
            0);
        var playback = new ControllablePlaybackService();
        var focusCoordinator = new FocusCoordinator();
        var focusRequests = new List<FocusRequest>();
        var accessibleStatus = new RecordingAccessibleStatusService();
        focusCoordinator.FocusRequested += (_, request) => focusRequests.Add(request);

        using var viewModel = new MainWindowViewModel(
            new FixedPlaylistService(PlaylistLoadResult.Success(playlist)),
            new FixedPlaylistSourceStore(source),
            playback,
            new EmptyEpgSourceManager(),
            new NoOpWindowService(),
            accessibleStatus,
            focusCoordinator);

        await viewModel.InitializeAsync();
        Assert.Equal(channel.Id.ToString(), viewModel.SelectedChannel?.Id);

        var playTask = viewModel.PlaySelectedCommand.ExecuteAsync(null);
        await playback.PlayStarted.Task.WaitAsync(TimeSpan.FromSeconds(1));
        Dispatcher.UIThread.RunJobs();

        Assert.True(viewModel.IsPlayerViewVisible);
        Assert.False(viewModel.IsChannelListViewVisible);
        Assert.Equal(PlaybackState.Playing, playback.Current.State);
        Assert.Contains(
            focusRequests,
            request => request.Target == FocusTarget.PlayerControls
                && request.PreserveExistingFocus);

        viewModel.ReturnToChannelListCommand.Execute(null);

        Assert.True(viewModel.IsChannelListViewVisible);
        Assert.True(viewModel.IsPlayerViewVisible);
        Assert.Equal(1, viewModel.ChannelListColumnSpan);
        Assert.Equal(1, viewModel.PlayerColumn);
        Assert.Equal(1, viewModel.PlayerColumnSpan);
        var focusRequest = Assert.IsType<FocusRequest>(focusRequests.LastOrDefault());
        Assert.Equal(FocusTarget.ChannelList, focusRequest.Target);
        Assert.Equal(channel.Id.ToString(), focusRequest.ItemId);
        Assert.Equal(0, playback.StopCallCount);
        Assert.Equal(PlaybackState.Playing, playback.Current.State);

        await viewModel.VolumeDownCommand.ExecuteAsync(null).WaitAsync(TimeSpan.FromSeconds(1));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal([60], playback.SetVolumeCalls);
        Assert.Equal("Głośność 60 procent.", accessibleStatus.StatusMessage);

        playback.CompletePlay();
        await playTask.WaitAsync(TimeSpan.FromSeconds(1));
    }

    [AvaloniaFact]
    public async Task PreviousAndNextChannelCommandsUseVisibleListOrderAndDoNotWrap()
    {
        var sourceId = PlaylistSourceId.New();
        var source = new PlaylistSource(sourceId, "Test playlist", PlaylistSourceKind.File, "test.m3u");
        Channel[] channels =
        [
            new(ChannelId.New(), sourceId, "Kanał pierwszy", "https://example.test/1"),
            new(ChannelId.New(), sourceId, "Kanał drugi", "https://example.test/2"),
            new(ChannelId.New(), sourceId, "Kanał trzeci", "https://example.test/3"),
        ];
        var playlist = new PlaylistParseResult(new PlaylistHeader(), channels, [], "UTF-8", 0);
        var playback = new ImmediatePlaybackService();
        var status = new RecordingAccessibleStatusService();

        using var viewModel = new MainWindowViewModel(
            new FixedPlaylistService(PlaylistLoadResult.Success(playlist)),
            new FixedPlaylistSourceStore(source),
            playback,
            new EmptyEpgSourceManager(),
            new NoOpWindowService(),
            status,
            new FocusCoordinator());

        await viewModel.InitializeAsync();
        viewModel.SelectedChannel = viewModel.Channels[1];
        await viewModel.PlaySelectedCommand.ExecuteAsync(null);
        await viewModel.NextChannelCommand.ExecuteAsync(null);

        Assert.Equal("Kanał trzeci", viewModel.SelectedChannel?.Name);
        Assert.Equal(["Kanał drugi", "Kanał trzeci"], playback.PlayedChannelNames);

        await viewModel.NextChannelCommand.ExecuteAsync(null);
        Assert.Equal(["Kanał drugi", "Kanał trzeci"], playback.PlayedChannelNames);
        Assert.Equal("To ostatni kanał na liście.", status.StatusMessage);

        await viewModel.PreviousChannelCommand.ExecuteAsync(null);
        Assert.Equal("Kanał drugi", viewModel.SelectedChannel?.Name);
        Assert.Equal(["Kanał drugi", "Kanał trzeci", "Kanał drugi"], playback.PlayedChannelNames);
    }

    [AvaloniaFact]
    public async Task RapidNextStepsPastPendingChannelEvenWhenOldStreamEndsDuringPreparation()
    {
        var sourceId = PlaylistSourceId.New();
        var source = new PlaylistSource(sourceId, "Test playlist", PlaylistSourceKind.File, "test.m3u");
        Channel[] channels =
        [
            new(ChannelId.New(), sourceId, "First", "https://example.test/1"),
            new(ChannelId.New(), sourceId, "Second", "https://example.test/2"),
            new(ChannelId.New(), sourceId, "Third", "https://example.test/3"),
        ];
        var playback = new ControllablePlaybackService();
        playback.CompletePlay();
        var status = new RecordingAccessibleStatusService();
        using var model = new MainWindowViewModel(
            new FixedPlaylistService(PlaylistLoadResult.Success(
                new PlaylistParseResult(new PlaylistHeader(), channels, [], "UTF-8", 0))),
            new FixedPlaylistSourceStore(source), playback, new EmptyEpgSourceManager(),
            new NoOpWindowService(), status, new FocusCoordinator());

        await model.InitializeAsync();
        await model.PlaySelectedCommand.ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();
        var prepare = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        playback.Preparation = prepare;
        var step1 = model.NextChannelCommand.ExecuteAsync(null);
        Task? step2 = null;
        try
        {
            Assert.False(step1.IsCompleted);
            Assert.Equal("Second", model.SelectedChannel?.Name);
            Assert.True(model.NextChannelCommand.CanExecute(null));
            step2 = model.NextChannelCommand.ExecuteAsync(null);
            Assert.False(step2.IsCompleted);
            Assert.Equal("Third", model.SelectedChannel?.Name);

            playback.Publish(PlaybackSnapshot.Initial with
            {
                State = PlaybackState.Error,
                IsTerminal = true,
                TerminalSequence = 12,
                StatusMessage = "The old input ended.",
            });
            Dispatcher.UIThread.RunJobs();
            Assert.True(model.IsPlayerViewVisible);
            Assert.NotEqual("The old input ended.", status.AlertMessage);
        }
        finally
        {
            prepare.TrySetResult();
            await step1.WaitAsync(TimeSpan.FromSeconds(3));
            if (step2 is not null) await step2.WaitAsync(TimeSpan.FromSeconds(3));
        }

        Dispatcher.UIThread.RunJobs();
        Assert.Equal(channels[2].Id, playback.Current.ChannelId);
        Assert.True(model.IsPlayerViewVisible);
    }

    [AvaloniaFact]
    public async Task StopThenPlayAnotherChannelRequestsACompleteSecondPlayerActivation()
    {
        var sourceId = PlaylistSourceId.New();
        var source = new PlaylistSource(sourceId, "Test playlist", PlaylistSourceKind.File, "test.m3u");
        Channel[] channels =
        [
            new(ChannelId.New(), sourceId, "Kanał pierwszy", "https://example.test/1"),
            new(ChannelId.New(), sourceId, "Kanał drugi", "https://example.test/2"),
        ];
        var playlist = new PlaylistParseResult(new PlaylistHeader(), channels, [], "UTF-8", 0);
        var playback = new ImmediatePlaybackService();
        var focusCoordinator = new FocusCoordinator();
        var focusRequests = new List<FocusRequest>();
        var playerViewActivationCount = 0;
        focusCoordinator.FocusRequested += (_, request) => focusRequests.Add(request);

        using var viewModel = new MainWindowViewModel(
            new FixedPlaylistService(PlaylistLoadResult.Success(playlist)),
            new FixedPlaylistSourceStore(source),
            playback,
            new EmptyEpgSourceManager(),
            new NoOpWindowService(),
            new RecordingAccessibleStatusService(),
            focusCoordinator);
        viewModel.PlayerViewRequested += (_, _) => playerViewActivationCount++;

        await viewModel.InitializeAsync();
        await viewModel.PlaySelectedCommand.ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();

        await viewModel.StopCommand.ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();
        Assert.True(viewModel.IsChannelListViewVisible);
        Assert.False(viewModel.IsPlayerViewVisible);

        viewModel.SelectedChannel = viewModel.Channels[1];
        await viewModel.PlaySelectedCommand.ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(2, playerViewActivationCount);
        Assert.Equal(["Kanał pierwszy", "Kanał drugi"], playback.PlayedChannelNames);
        Assert.True(viewModel.IsPlayerViewVisible);
        Assert.False(viewModel.IsChannelListViewVisible);

        var forcedPlayerRequests = focusRequests
            .Select((request, index) => (request, index))
            .Where(entry => entry.request.Target == FocusTarget.PlayerControls
                && !entry.request.PreserveExistingFocus)
            .ToArray();
        Assert.Equal(2, forcedPlayerRequests.Length);
        Assert.Contains(
            focusRequests
                .Skip(forcedPlayerRequests[0].index + 1)
                .Take(forcedPlayerRequests[1].index - forcedPlayerRequests[0].index - 1),
            request => request.Target == FocusTarget.ChannelList);
    }

    [AvaloniaFact]
    public async Task RepeatedStopsRecoverThenVerifyFocusWithoutDuplicateLogicalTransitionAndAnnounceChannel()
    {
        var sourceId = PlaylistSourceId.New();
        var source = new PlaylistSource(sourceId, "Test playlist", PlaylistSourceKind.File, "test.m3u");
        var channel = new Channel(
            ChannelId.New(),
            sourceId,
            "Kanał pierwszy",
            "https://example.test/1");
        var playback = new ImmediatePlaybackService();
        var focusCoordinator = new FocusCoordinator();
        var status = new RecordingAccessibleStatusService();
        MainWindowViewModel? viewModel = null;
        var stopFocusStates = new List<bool>();
        var stopFocusRequests = new List<FocusRequest>();
        focusCoordinator.FocusRequested += (_, request) =>
        {
            if (request.Target == FocusTarget.ChannelList && viewModel is not null)
            {
                stopFocusStates.Add(viewModel.IsPlayerViewVisible);
                stopFocusRequests.Add(request);
            }
        };

        using (viewModel = new MainWindowViewModel(
            new FixedPlaylistService(PlaylistLoadResult.Success(new PlaylistParseResult(
                new PlaylistHeader(),
                [channel],
                [],
                "UTF-8",
                0))),
            new FixedPlaylistSourceStore(source),
            playback,
            new EmptyEpgSourceManager(),
            new NoOpWindowService(),
            status,
            focusCoordinator))
        {
            await viewModel.InitializeAsync();

            for (var cycle = 0; cycle < 2; cycle++)
            {
                await viewModel.PlaySelectedCommand.ExecuteAsync(null);
                stopFocusStates.Clear();
                stopFocusRequests.Clear();
                await viewModel.StopCommand.ExecuteAsync(null);
                Dispatcher.UIThread.RunJobs();

                Assert.Equal([true, true, false], stopFocusStates);
                Assert.False(stopFocusRequests[0].PreserveExistingFocus);
                Assert.False(stopFocusRequests[1].PreserveExistingFocus);
                Assert.True(stopFocusRequests[2].PreserveExistingFocus);
            }

            string expectedAnnouncement =
                $"Odtwarzanie zatrzymane. Zaznaczony kanał: {viewModel.SelectedChannel!.AccessibleName}.";
            Assert.Equal([expectedAnnouncement, expectedAnnouncement], status.Announcements);
        }
    }

    [AvaloniaFact]
    public async Task PendingPlayDoesNotDisableEnterAndStaleFailureDoesNotHideReplacement()
    {
        var sourceId = PlaylistSourceId.New();
        var source = new PlaylistSource(sourceId, "Test playlist", PlaylistSourceKind.File, "test.m3u");
        var first = new Channel(ChannelId.New(), sourceId, "First", "https://example.test/1");
        var second = new Channel(ChannelId.New(), sourceId, "Second", "https://example.test/2");
        var firstConnecting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstResult = new TaskCompletionSource<PlaybackCommandResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var playback = new ImmediatePlaybackService
        {
            BeforePlayCompletes = channel =>
            {
                if (channel.Id != first.Id)
                    return Task.FromResult(PlaybackCommandResult.Success());
                firstConnecting.TrySetResult();
                return firstResult.Task;
            },
        };
        var status = new RecordingAccessibleStatusService();
        using var model = new MainWindowViewModel(
            new FixedPlaylistService(PlaylistLoadResult.Success(
                new PlaylistParseResult(new PlaylistHeader(), [first, second], [], "UTF-8", 0))),
            new FixedPlaylistSourceStore(source), playback, new EmptyEpgSourceManager(),
            new NoOpWindowService(), status, new FocusCoordinator());

        await model.InitializeAsync();
        var stalled = model.PlaySelectedCommand.ExecuteAsync(null);
        try
        {
            await firstConnecting.Task.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.False(stalled.IsCompleted);

            model.SelectedChannel = model.Channels[1];
            // This is the same CanExecute check as the window's Enter handler.
            Assert.True(model.PlaySelectedCommand.CanExecute(null));
            await model.PlaySelectedCommand.ExecuteAsync(null).WaitAsync(TimeSpan.FromSeconds(3));
        }
        finally
        {
            firstResult.TrySetResult(PlaybackCommandResult.Rejected("Stale synthetic failure."));
            await stalled.WaitAsync(TimeSpan.FromSeconds(3));
        }

        Dispatcher.UIThread.RunJobs();
        Assert.Equal(["First", "Second"], playback.PlayedChannelNames);
        Assert.Equal(second.Id, playback.Current.ChannelId);
        Assert.True(model.IsPlayerViewVisible);
        Assert.DoesNotContain("Stale synthetic failure.", status.StatusMessage ?? "");
    }

    [AvaloniaFact]
    public async Task StopThenQuickPlay_QueuesStopFirstAndKeepsTheNewPlayerView()
    {
        var sourceId = PlaylistSourceId.New();
        var source = new PlaylistSource(sourceId, "Test playlist", PlaylistSourceKind.File, "test.m3u");
        Channel[] channels =
        [
            new(ChannelId.New(), sourceId, "Kanał pierwszy", "https://example.test/1"),
            new(ChannelId.New(), sourceId, "Kanał drugi", "https://example.test/2"),
        ];
        var playback = new OrderedStopPlaybackService();
        var focusCoordinator = new FocusCoordinator();
        var focusRequests = new List<FocusRequest>();
        var status = new RecordingAccessibleStatusService();
        focusCoordinator.FocusRequested += (_, request) => focusRequests.Add(request);

        using var viewModel = new MainWindowViewModel(
            new FixedPlaylistService(PlaylistLoadResult.Success(
                new PlaylistParseResult(new PlaylistHeader(), channels, [], "UTF-8", 0))),
            new FixedPlaylistSourceStore(source),
            playback,
            new EmptyEpgSourceManager(),
            new NoOpWindowService(),
            status,
            focusCoordinator);

        await viewModel.InitializeAsync();
        await viewModel.PlaySelectedCommand.ExecuteAsync(null);

        var stopTask = viewModel.StopCommand.ExecuteAsync(null);
        viewModel.SelectedChannel = viewModel.Channels[1];
        var playTask = viewModel.PlaySelectedCommand.ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();

        await playback.StopStarted.Task.WaitAsync(TimeSpan.FromSeconds(1));
        await playback.SecondPlayQueued.Task.WaitAsync(TimeSpan.FromSeconds(1));
        Assert.Equal(["Play:Kanał pierwszy", "Stop", "Play:Kanał drugi"], playback.GetOperations());

        playback.ReleaseStop();
        await Task.WhenAll(stopTask, playTask).WaitAsync(TimeSpan.FromSeconds(1));
        Dispatcher.UIThread.RunJobs();

        Assert.True(viewModel.IsPlayerViewVisible);
        Assert.False(viewModel.IsChannelListViewVisible);
        Assert.NotEqual("Odtwarzanie zatrzymane.", status.StatusMessage);
        Assert.Equal(FocusTarget.PlayerControls, focusRequests.Last().Target);
    }

    [AvaloniaFact]
    public async Task PlayWaitingForPlayerViewThenStop_DoesNotStartTheStaleChannel()
    {
        var sourceId = PlaylistSourceId.New();
        var source = new PlaylistSource(sourceId, "Test playlist", PlaylistSourceKind.File, "test.m3u");
        var channel = new Channel(ChannelId.New(), sourceId, "Kanał pierwszy", "https://example.test/1");
        var playback = new OrderedStopPlaybackService();
        var focusCoordinator = new FocusCoordinator();
        var focusRequests = new List<FocusRequest>();
        var playerViewActivationCount = 0;
        focusCoordinator.FocusRequested += (_, request) => focusRequests.Add(request);

        using var viewModel = new MainWindowViewModel(
            new FixedPlaylistService(PlaylistLoadResult.Success(
                new PlaylistParseResult(new PlaylistHeader(), [channel], [], "UTF-8", 0))),
            new FixedPlaylistSourceStore(source),
            playback,
            new EmptyEpgSourceManager(),
            new NoOpWindowService(),
            new RecordingAccessibleStatusService(),
            focusCoordinator);
        viewModel.PlayerViewRequested += (_, _) => playerViewActivationCount++;

        await viewModel.InitializeAsync();

        var playTask = viewModel.PlaySelectedCommand.ExecuteAsync(null);
        var stopTask = viewModel.StopCommand.ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();

        await playback.StopStarted.Task.WaitAsync(TimeSpan.FromSeconds(1));
        await playTask.WaitAsync(TimeSpan.FromSeconds(1));
        Assert.Equal(["Stop"], playback.GetOperations());

        playback.ReleaseStop();
        await stopTask.WaitAsync(TimeSpan.FromSeconds(1));
        Dispatcher.UIThread.RunJobs();

        Assert.True(viewModel.IsChannelListViewVisible);
        Assert.False(viewModel.IsPlayerViewVisible);
        Assert.Equal(FocusTarget.ChannelList, focusRequests.Last().Target);
        Assert.Equal(0, playerViewActivationCount);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task TerminalStreamReturnsToSelectedChannelAndPreservesFinalStatus(bool failed, bool archive)
    {
        var sourceId = PlaylistSourceId.New();
        var source = new PlaylistSource(sourceId, "Test playlist", PlaylistSourceKind.File, "test.m3u");
        var channel = new Channel(ChannelId.New(), sourceId, "Selected channel", "https://example.test/1");
        var playback = new ControllablePlaybackService();
        var coordinator = new FocusCoordinator();
        var requests = new List<FocusRequest>();
        coordinator.FocusRequested += (_, request) => requests.Add(request);
        var status = new RecordingAccessibleStatusService();
        var recording = new ControllableRecordingCoordinator();
        using var model = new MainWindowViewModel(
            new FixedPlaylistService(PlaylistLoadResult.Success(
                new PlaylistParseResult(new PlaylistHeader(), [channel], [], "UTF-8", 0))),
            new FixedPlaylistSourceStore(source), playback, new EmptyEpgSourceManager(),
            new NoOpWindowService(), status, coordinator, recordingCoordinator: recording);
        await model.InitializeAsync();
        playback.CompletePlay();
        await model.PlaySelectedCommand.ExecuteAsync(null);
        Dispatcher.UIThread.RunJobs();
        Assert.True(model.IsPlayerViewVisible);
        var selected = model.SelectedChannel;
        if (archive) model.SelectedSectionIndex = 2;
        recording.Publish(RecordingState.Recording);
        Dispatcher.UIThread.RunJobs();
        var message = failed ? "Could not restore the stream. Select a channel to try again." : "The stream ended. Channel list.";
        playback.Publish(PlaybackSnapshot.Initial with
        {
            IsTerminal = true,
            State = failed ? PlaybackState.Error : PlaybackState.Idle,
            StatusMessage = message,
            Error = failed ? new PlaybackError(channel.Name, message, "stream-lost") : null,
        });
        Dispatcher.UIThread.RunJobs();
        Assert.False(model.IsPlayerViewVisible);
        Assert.True(model.IsChannelListViewVisible);
        Assert.Same(selected, model.SelectedChannel);
        Assert.Equal(FocusTarget.ChannelList, requests.Last().Target);
        Assert.Equal(selected!.Id, requests.Last().ItemId);
        Assert.Equal(message, failed ? status.AlertMessage : status.StatusMessage);
        Assert.Equal(0, playback.StopCallCount);
        Assert.Equal(0, recording.StopCallCount);
        Assert.True(model.IsRecording);
        Assert.False(model.IsArchiveSection);
    }

    [AvaloniaFact]
    public async Task StaleTerminalSnapshotCannotHideOrAnnounceOverNewPlayback()
    {
        var sourceId = PlaylistSourceId.New();
        var source = new PlaylistSource(sourceId, "Test playlist", PlaylistSourceKind.File, "test.m3u");
        var channel = new Channel(ChannelId.New(), sourceId, "Selected channel", "https://example.test/1");
        var playback = new ControllablePlaybackService();
        var status = new RecordingAccessibleStatusService();
        using var model = new MainWindowViewModel(
            new FixedPlaylistService(PlaylistLoadResult.Success(
                new PlaylistParseResult(new PlaylistHeader(), [channel], [], "UTF-8", 0))),
            new FixedPlaylistSourceStore(source), playback, new EmptyEpgSourceManager(),
            new NoOpWindowService(), status, new FocusCoordinator());
        await model.InitializeAsync(); playback.CompletePlay();
        await model.PlaySelectedCommand.ExecuteAsync(null); Dispatcher.UIThread.RunJobs();
        var active = playback.Current;
        playback.Publish(PlaybackSnapshot.Initial with { IsTerminal = true, StatusMessage = "Old terminal" });
        playback.Publish(active with { StatusMessage = "New playback" });
        Dispatcher.UIThread.RunJobs();
        Assert.True(model.IsPlayerViewVisible);
        Assert.False(model.IsChannelListViewVisible);
        Assert.Equal("New playback", status.StatusMessage);
    }

    [AvaloniaFact]
    public async Task FinishedArchiveRevealsItsChannelAndRestoresActualListFocusBeforeHidingPlayer()
    {
        var sourceId = PlaylistSourceId.New();
        var source = new PlaylistSource(sourceId, "Test playlist", PlaylistSourceKind.File, "test.m3u");
        var channelA = new Channel(ChannelId.New(), sourceId, "Channel A", "https://example.test/a", groupTitle: "Group A");
        var channelB = new Channel(ChannelId.New(), sourceId, "Channel B", "https://example.test/b", groupTitle: "Group B",
            attributes: new Dictionary<string, string> { ["catchup"] = "default", ["catchup-days"] = "7",
                ["catchup-source"] = "https://example.test/archive/{utc}/{duration}" });
        var playback = new ControllablePlaybackService(); playback.CompletePlay();
        var coordinator = new FocusCoordinator();
        using var model = new MainWindowViewModel(
            new FixedPlaylistService(PlaylistLoadResult.Success(
                new PlaylistParseResult(new PlaylistHeader(), [channelA, channelB], [], "UTF-8", 0))),
            new FixedPlaylistSourceStore(source), playback, new EmptyEpgSourceManager(),
            new NoOpWindowService(), new RecordingAccessibleStatusService(), coordinator);
        var states = new List<bool>();
        coordinator.FocusRequested += (_, request) =>
        {
            if (request.Target == FocusTarget.ChannelList) states.Add(model.IsPlayerViewVisible);
        };
        var window = new MainWindow { DataContext = model };
        var handler = typeof(MainWindow).GetMethod("OnFocusRequested", BindingFlags.NonPublic | BindingFlags.Instance)!
            .CreateDelegate<EventHandler<FocusRequest>>(window);
        coordinator.FocusRequested += handler;
        try
        {
            window.Show(); window.Activate(); await model.InitializeAsync();
            model.SelectedGroup = "Group A"; model.SearchText = "Channel A"; model.SelectedSectionIndex = 2;
            Assert.Equal(channelA.Id.ToString(), Assert.Single(model.Channels).Id);
            var playArchive = typeof(MainWindowViewModel).GetMethod("PlayArchiveAsync", BindingFlags.NonPublic | BindingFlags.Instance)!
                .CreateDelegate<Func<Channel, Programme, CancellationToken, Task>>(model);
            var now = DateTimeOffset.Now;
            await playArchive(channelB, new Programme("epg-b", now.AddHours(-2), now.AddHours(-1), [new EpgLocalizedText("Archive B")]), CancellationToken.None);
            Dispatcher.UIThread.RunJobs();
            Assert.True(model.IsArchivePlayback);
            Assert.Equal(channelA.Id.ToString(), model.SelectedChannel!.Id);
            states.Clear();
            playback.Publish(PlaybackSnapshot.Initial with { IsTerminal = true, TerminalSequence = 1, StatusMessage = "Archive finished" });
            Dispatcher.UIThread.RunJobs();
            Assert.Equal([true, true, false], states);
            Assert.Equal(0, model.SelectedSectionIndex);
            Assert.Equal(channelB.Id.ToString(), model.SelectedChannel!.Id);
            Assert.Contains(model.SelectedChannel, model.Channels);
            Assert.Empty(model.SearchText);
            Assert.False(model.IsPlayerViewVisible);
            var list = window.FindControl<ListBox>("ChannelList")!;
            Assert.Same(list.ContainerFromItem(model.SelectedChannel), window.FocusManager!.GetFocusedElement());
        }
        finally { coordinator.FocusRequested -= handler; window.Close(); }
    }

    [AvaloniaFact]
    public async Task FinishedArchiveRestoresItsOriginalPlaylistAfterUserBrowsesAnotherSource()
    {
        var sourceA = new PlaylistSource(PlaylistSourceId.New(), "Playlist A", PlaylistSourceKind.File, "a.m3u");
        var sourceB = new PlaylistSource(PlaylistSourceId.New(), "Playlist B", PlaylistSourceKind.File, "b.m3u");
        var channelA = new Channel(ChannelId.New(), sourceA.Id, "Channel A", "https://example.test/a");
        var channelB = new Channel(ChannelId.New(), sourceB.Id, "Channel B", "https://example.test/b",
            attributes: new Dictionary<string, string> { ["catchup"] = "default", ["catchup-days"] = "7",
                ["catchup-source"] = "https://example.test/archive/{utc}/{duration}" });
        var playback = new ControllablePlaybackService(); playback.CompletePlay();
        var status = new RecordingAccessibleStatusService();
        using var model = new MainWindowViewModel(
            new SourcePlaylistService(new Dictionary<PlaylistSourceId, Channel> { [sourceA.Id] = channelA, [sourceB.Id] = channelB }),
            new FixedPlaylistSourceStore(sourceA, sourceB), playback, new EmptyEpgSourceManager(), new NoOpWindowService(), status, new FocusCoordinator());
        await model.InitializeAsync();
        model.SelectedSource = model.Sources.Single(item => item.Source.Id == sourceB.Id);
        await model.ActivateSourceCommand.ExecuteAsync(null);
        model.SelectedSectionIndex = 2;
        var playArchive = typeof(MainWindowViewModel).GetMethod("PlayArchiveAsync", BindingFlags.NonPublic | BindingFlags.Instance)!
            .CreateDelegate<Func<Channel, Programme, CancellationToken, Task>>(model);
        var now = DateTimeOffset.Now;
        await playArchive(channelB, new Programme("epg-b", now.AddHours(-2), now.AddHours(-1), [new EpgLocalizedText("Archive B")]), CancellationToken.None);
        model.SelectedSource = model.Sources.Single(item => item.Source.Id == sourceA.Id);
        await model.ActivateSourceCommand.ExecuteAsync(null);
        Assert.Equal(channelA.Id.ToString(), model.SelectedChannel!.Id);
        playback.Publish(PlaybackSnapshot.Initial with { IsTerminal = true, TerminalSequence = 2, StatusMessage = "Archive finished" });
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(sourceB.Id, model.SelectedSource!.Source.Id);
        Assert.Equal(channelB.Id.ToString(), model.SelectedChannel!.Id);
        Assert.False(model.IsPlayerViewVisible);
        Assert.Equal("Archive finished", status.StatusMessage);
    }

    [AvaloniaFact]
    public async Task GuidePlayCancelsTerminalPlaylistRestoreBeforeItCanOverwriteChannelsOrStatus()
    {
        var sourceA = new PlaylistSource(PlaylistSourceId.New(), "Playlist A", PlaylistSourceKind.File, "a.m3u");
        var sourceB = new PlaylistSource(PlaylistSourceId.New(), "Playlist B", PlaylistSourceKind.File, "b.m3u");
        var channelA = new Channel(ChannelId.New(), sourceA.Id, "Channel A", "https://example.test/a");
        var channelB = new Channel(ChannelId.New(), sourceB.Id, "Channel B", "https://example.test/b",
            attributes: new Dictionary<string, string> { ["catchup"] = "default", ["catchup-days"] = "7",
                ["catchup-source"] = "https://example.test/archive/{utc}/{duration}" });
        var playlists = new SourcePlaylistService(new Dictionary<PlaylistSourceId, Channel> { [sourceA.Id] = channelA, [sourceB.Id] = channelB });
        var playback = new ControllablePlaybackService(); playback.CompletePlay();
        var status = new RecordingAccessibleStatusService();
        using var model = new MainWindowViewModel(playlists, new FixedPlaylistSourceStore(sourceA, sourceB), playback,
            new EmptyEpgSourceManager(), new NoOpWindowService(), status, new FocusCoordinator());
        await model.InitializeAsync();
        model.SelectedSource = model.Sources.Single(item => item.Source.Id == sourceB.Id);
        await model.ActivateSourceCommand.ExecuteAsync(null);
        model.SelectedSectionIndex = 2;
        var playArchive = typeof(MainWindowViewModel).GetMethod("PlayArchiveAsync", BindingFlags.NonPublic | BindingFlags.Instance)!
            .CreateDelegate<Func<Channel, Programme, CancellationToken, Task>>(model);
        var now = DateTimeOffset.Now;
        await playArchive(channelB, new Programme("epg-b", now.AddHours(-2), now.AddHours(-1), [new EpgLocalizedText("Archive B")]), CancellationToken.None);
        model.SelectedSource = model.Sources.Single(item => item.Source.Id == sourceA.Id);
        await model.ActivateSourceCommand.ExecuteAsync(null);
        playlists.HeldSource = sourceB.Id;
        playback.Publish(PlaybackSnapshot.Initial with { IsTerminal = true, TerminalSequence = 3, StatusMessage = "Old archive terminal" });
        Dispatcher.UIThread.RunJobs();
        Assert.True(playlists.HeldStarted.Task.IsCompleted);
        var directPlay = typeof(MainWindowViewModel).GetMethod("PlayChannelByIdAsync", BindingFlags.NonPublic | BindingFlags.Instance)!
            .CreateDelegate<Func<string, CancellationToken, Task>>(model);
        await directPlay(channelA.Id.ToString(), CancellationToken.None);
        Assert.True(playlists.HeldToken.IsCancellationRequested);
        var loadFinished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        model.PropertyChanged += (_, args) => { if (args.PropertyName == nameof(model.IsLoading) && !model.IsLoading) loadFinished.TrySetResult(); };
        playlists.HeldLoad.SetResult(PlaylistLoadResult.Success(new PlaylistParseResult(new PlaylistHeader(), [channelB], [], "UTF-8", 0)));
        await loadFinished.Task.WaitAsync(TimeSpan.FromSeconds(2));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(channelA.Id.ToString(), Assert.Single(model.Channels).Id);
        Assert.Equal(channelA.Id, playback.Current.ChannelId);
        Assert.True(model.IsPlayerViewVisible);
        Assert.DoesNotContain("Old archive terminal", status.StatusMessage, StringComparison.Ordinal);
        Assert.DoesNotContain("Playlist loading canceled", status.StatusMessage, StringComparison.Ordinal);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TerminalEventAndItsVolumeCopiesCannotCancelNewPlayWaitingForPrepare(bool consumeFirst)
    {
        var sourceId = PlaylistSourceId.New();
        var source = new PlaylistSource(sourceId, "Test playlist", PlaylistSourceKind.File, "test.m3u");
        var channel = new Channel(ChannelId.New(), sourceId, "Channel", "https://example.test/1");
        var playback = new ControllablePlaybackService(); playback.CompletePlay();
        using var model = new MainWindowViewModel(
            new FixedPlaylistService(PlaylistLoadResult.Success(new PlaylistParseResult(new PlaylistHeader(), [channel], [], "UTF-8", 0))),
            new FixedPlaylistSourceStore(source), playback, new EmptyEpgSourceManager(), new NoOpWindowService(),
            new RecordingAccessibleStatusService(), new FocusCoordinator());
        await model.InitializeAsync(); await model.PlaySelectedCommand.ExecuteAsync(null); Dispatcher.UIThread.RunJobs();
        playback.Publish(PlaybackSnapshot.Initial with { IsTerminal = true, TerminalSequence = 10, StatusMessage = "Previous terminal" });
        if (consumeFirst) Dispatcher.UIThread.RunJobs();
        var preparation = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        playback.Preparation = preparation;
        var play = model.PlaySelectedCommand.ExecuteAsync(null);
        Assert.False(play.IsCompleted);
        playback.PublishVolume(42); // Copying a terminal snapshot is not another terminal transition.
        Dispatcher.UIThread.RunJobs();
        preparation.SetResult();
        await play; Dispatcher.UIThread.RunJobs();
        Assert.Equal(PlaybackState.Playing, playback.Current.State);
        Assert.True(model.IsPlayerViewVisible);
        Assert.False(model.IsChannelListViewVisible);
    }

    [AvaloniaFact]
    public async Task TerminalSnapshotCopiesKeepVolumeAndMuteResponsiveWithoutRepeatingNavigation()
    {
        var sourceId = PlaylistSourceId.New();
        var source = new PlaylistSource(sourceId, "Test playlist", PlaylistSourceKind.File, "test.m3u");
        var channel = new Channel(ChannelId.New(), sourceId, "Channel", "https://example.test/1");
        var playback = new ControllablePlaybackService(); playback.CompletePlay();
        var coordinator = new FocusCoordinator();
        var navigation = new List<FocusRequest>();
        coordinator.FocusRequested += (_, request) => navigation.Add(request);
        using var model = new MainWindowViewModel(
            new FixedPlaylistService(PlaylistLoadResult.Success(new PlaylistParseResult(new PlaylistHeader(), [channel], [], "UTF-8", 0))),
            new FixedPlaylistSourceStore(source), playback, new EmptyEpgSourceManager(), new NoOpWindowService(),
            new RecordingAccessibleStatusService(), coordinator);
        await model.InitializeAsync(); await model.PlaySelectedCommand.ExecuteAsync(null); Dispatcher.UIThread.RunJobs();
        playback.Publish(PlaybackSnapshot.Initial with { IsTerminal = true, TerminalSequence = 11, Volume = 50, StatusMessage = "Finished" });
        Dispatcher.UIThread.RunJobs();
        navigation.Clear();
        await model.VolumeUpCommand.ExecuteAsync(null); Dispatcher.UIThread.RunJobs();
        await model.VolumeUpCommand.ExecuteAsync(null); Dispatcher.UIThread.RunJobs();
        await model.VolumeDownCommand.ExecuteAsync(null); Dispatcher.UIThread.RunJobs();
        Assert.Equal([55, 60, 55], playback.SetVolumeCalls);
        Assert.Equal(55, model.Volume);
        await model.ToggleMuteCommand.ExecuteAsync(null); Dispatcher.UIThread.RunJobs();
        Assert.True(model.IsMuted);
        await model.ToggleMuteCommand.ExecuteAsync(null); Dispatcher.UIThread.RunJobs();
        Assert.False(model.IsMuted);
        Assert.False(playback.Current.IsMuted);
        Assert.Empty(navigation);
        Assert.False(model.IsPlayerViewVisible);
    }

    [AvaloniaFact]
    public async Task RepeatedVolumeShortcutsReachThePlayerWhileAnEarlierRequestIsPending()
    {
        var source = new PlaylistSource(PlaylistSourceId.New(), "Test playlist", PlaylistSourceKind.File, "test.m3u");
        var firstVolume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var playback = new ControllablePlaybackService
        {
            BeforeSetVolume = _ => firstVolume.Task,
        };
        playback.CompletePlay();
        using var model = new MainWindowViewModel(
            new FixedPlaylistService(CreatePlaylist(source, "Test channel")), new FixedPlaylistSourceStore(source),
            playback, new EmptyEpgSourceManager(), new NoOpWindowService(), new RecordingAccessibleStatusService(),
            new FocusCoordinator());
        var window = new MainWindow { DataContext = model };
        try
        {
            window.Show();
            await model.InitializeAsync();
            await model.PlaySelectedCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            var pause = window.FindControl<Button>("PauseResumeButton")!;
            Assert.True(pause.Focus());
            var startVolume = model.Volume;

            window.KeyPress(Key.Home, RawInputModifiers.None, PhysicalKey.Home, null);
            window.KeyPress(Key.Home, RawInputModifiers.None, PhysicalKey.Home, null);
            window.KeyPress(Key.Up, RawInputModifiers.Control, PhysicalKey.ArrowUp, null);
            window.KeyPress(Key.End, RawInputModifiers.None, PhysicalKey.End, null);
            window.KeyPress(Key.Down, RawInputModifiers.Control, PhysicalKey.ArrowDown, null);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal([startVolume + 5, startVolume + 10, startVolume + 15, startVolume + 10, startVolume + 5],
                playback.SetVolumeCalls);
            Assert.Equal(startVolume + 5, model.Volume);
            Assert.Equal(startVolume, playback.Current.Volume);
            var slider = window.FindControl<Slider>("VolumeSlider")!;
            var accessibleSlider = Assert.IsAssignableFrom<IRangeValueProvider>(ControlAutomationPeer.CreatePeerForElement(slider));
            Assert.Equal(startVolume + 5, accessibleSlider.Value);
            Assert.True(pause.IsFocused);
        }
        finally
        {
            firstVolume.TrySetResult();
            await Task.WhenAll(model.VolumeUpCommand.ExecutionTask ?? Task.CompletedTask,
                model.VolumeDownCommand.ExecutionTask ?? Task.CompletedTask);
            Dispatcher.UIThread.RunJobs();
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task BoostedVolumeUpdatesAccessibleSliderAndKeyboardCeiling()
    {
        var source = new PlaylistSource(PlaylistSourceId.New(), "Test playlist", PlaylistSourceKind.File, "test.m3u");
        var playback = new ControllablePlaybackService();
        playback.CompletePlay();
        using var model = new MainWindowViewModel(
            new FixedPlaylistService(CreatePlaylist(source, "Test channel")), new FixedPlaylistSourceStore(source),
            playback, new EmptyEpgSourceManager(), new NoOpWindowService(), new RecordingAccessibleStatusService(),
            new FocusCoordinator());
        var window = new MainWindow { DataContext = model };
        try
        {
            window.Show();
            await model.InitializeAsync();
            await model.PlaySelectedCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            var slider = Assert.IsType<Slider>(window.FindControl<Slider>("VolumeSlider"));
            var range = Assert.IsAssignableFrom<IRangeValueProvider>(ControlAutomationPeer.CreatePeerForElement(slider));
            await model.SetVolumeAsync(145);
            Assert.Equal(100, range.Maximum);
            Assert.Equal(100, range.Value);

            playback.Publish(playback.Current with { IsVolumeBoostEnabled = true });
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(200, range.Maximum);
            Assert.Equal(100, range.Value);
            await model.VolumeUpCommand.ExecuteAsync(null);
            Assert.Equal(105, range.Value);
            await model.SetVolumeAsync(205);
            Assert.Equal(200, range.Value);

            playback.Publish(playback.Current with { IsVolumeBoostEnabled = false, Volume = 100 });
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(100, range.Maximum);
            Assert.Equal(100, range.Value);
            Assert.Equal([100, 105, 200], playback.SetVolumeCalls);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task SliderCanReturnToPreviousVolumeWhilePlaybackWorkerIsBusy()
    {
        var source = new PlaylistSource(PlaylistSourceId.New(), "Test playlist", PlaylistSourceKind.File, "test.m3u");
        var first = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var second = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var playback = new ControllablePlaybackService
        {
            BeforeSetVolume = volume => volume == 70 ? first.Task : second.Task,
        };
        using var viewModel = new MainWindowViewModel(
            new FixedPlaylistService(PlaylistLoadResult.Success(new PlaylistParseResult(new PlaylistHeader(), [], [], "UTF-8", 0))),
            new FixedPlaylistSourceStore(source), playback, new EmptyEpgSourceManager(), new NoOpWindowService(),
            new RecordingAccessibleStatusService(), new FocusCoordinator());

        var volumeDown = viewModel.SetVolumeAsync(70);
        var volumeBackUp = viewModel.SetVolumeAsync(100);
        Assert.Equal([70, 100], playback.SetVolumeCalls);

        first.SetResult();
        await volumeDown;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(70, playback.Current.Volume);
        Assert.Equal(100, viewModel.Volume);

        second.SetResult();
        await volumeBackUp;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(100, playback.Current.Volume);
        Assert.Equal(100, viewModel.Volume);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task QueuedPlaybackUpdatesDoNotTouchTheViewModelAfterDisposal(bool audioOnly)
    {
        var source = new PlaylistSource(PlaylistSourceId.New(), "Test playlist", PlaylistSourceKind.File, "test.m3u");
        var channel = new Channel(ChannelId.New(), source.Id, "Synthetic channel", "https://example.test/1");
        var playback = new ControllablePlaybackService();
        using var httpClient = new HttpClient();
        using var epg = new XmlTvEpgService(httpClient);
        using var model = new MainWindowViewModel(
            new FixedPlaylistService(PlaylistLoadResult.Success(new PlaylistParseResult(new PlaylistHeader(), [channel], [], "UTF-8", 0))),
            new FixedPlaylistSourceStore(source), playback, epg, new NoOpWindowService(),
            new RecordingAccessibleStatusService(), new FocusCoordinator());
        await model.InitializeAsync();

        var playing = PlaybackSnapshot.Initial with
        {
            State = PlaybackState.Playing, ChannelId = channel.Id, ChannelName = channel.Name,
        };
        playback.Publish(playing);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(channel.Name, model.CurrentChannelName);

        var queued = audioOnly ? playing with { Volume = 42 } : playing with { State = PlaybackState.Paused };
        playback.Publish(queued);
        model.Dispose();
        epg.Dispose();

        var changes = new List<string?>();
        model.PropertyChanged += (_, args) => changes.Add(args.PropertyName);
        Dispatcher.UIThread.RunJobs();
        Assert.Empty(changes);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task PendingAudioCommandCompletesAfterTheViewModelAndStatusServiceAreDisposed(bool mute, bool fails)
    {
        var source = new PlaylistSource(PlaylistSourceId.New(), "Test playlist", PlaylistSourceKind.File, "test.m3u");
        var finishCommand = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var playback = new ControllablePlaybackService
        {
            BeforeSetVolume = _ => finishCommand.Task,
            BeforeSetMuted = _ => finishCommand.Task,
        };
        using var status = new AccessibleStatusService();
        using var model = new MainWindowViewModel(
            new FixedPlaylistService(CreatePlaylist(source, "Synthetic channel")), new FixedPlaylistSourceStore(source),
            playback, new EmptyEpgSourceManager(), new NoOpWindowService(), status, new FocusCoordinator());
        var command = mute ? model.ToggleMuteCommand : model.VolumeDownCommand;
        var execution = command.ExecuteAsync(null);
        Assert.False(execution.IsCompleted);

        model.Dispose();
        status.Dispose();
        if (fails)
        {
            finishCommand.SetException(new IOException("Synthetic audio command failure."));
        }
        else
        {
            finishCommand.SetResult();
        }

        await execution.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(model.IsMuted);
    }

    [AvaloniaFact]
    public void UnknownNativeVolume_PreservesTheLastAccessibleVolume()
    {
        var source = new PlaylistSource(
            PlaylistSourceId.New(),
            "Test playlist",
            PlaylistSourceKind.File,
            "test.m3u");
        var playback = new ControllablePlaybackService();

        using var viewModel = new MainWindowViewModel(
            new FixedPlaylistService(PlaylistLoadResult.Success(new PlaylistParseResult(
                new PlaylistHeader(),
                [],
                [],
                "UTF-8",
                0))),
            new FixedPlaylistSourceStore(source),
            playback,
            new EmptyEpgSourceManager(),
            new NoOpWindowService(),
            new RecordingAccessibleStatusService(),
            new FocusCoordinator());

        playback.PublishVolume(75);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(75, viewModel.Volume);
        Assert.Equal("Głośność 75 procent", viewModel.VolumeText);

        playback.PublishVolume(-1);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(75, viewModel.Volume);
        Assert.Equal("Głośność 75 procent", viewModel.VolumeText);
    }

    private sealed class FixedPlaylistService(PlaylistLoadResult result) : IPlaylistService
    {
        public Task<PlaylistLoadResult> LoadAsync(
            PlaylistSource source,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(result);
    }

    private sealed class SourcePlaylistService(IReadOnlyDictionary<PlaylistSourceId, Channel> channels) : IPlaylistService
    {
        public PlaylistSourceId? HeldSource { get; set; }
        public TaskCompletionSource HeldStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<PlaylistLoadResult> HeldLoad { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public CancellationToken HeldToken { get; private set; }
        public Task<PlaylistLoadResult> LoadAsync(PlaylistSource source, CancellationToken cancellationToken = default)
        {
            if (source.Id == HeldSource)
            {
                HeldToken = cancellationToken;
                HeldStarted.TrySetResult();
                return HeldLoad.Task;
            }
            return Task.FromResult(PlaylistLoadResult.Success(new PlaylistParseResult(new PlaylistHeader(), [channels[source.Id]], [], "UTF-8", 0)));
        }
    }

    private sealed class FixedPlaylistSourceStore(params PlaylistSource[] sources) : IPlaylistSourceStore
    {
        public Task<IReadOnlyList<PlaylistSource>> GetAllAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PlaylistSource>>(sources);

        public Task<PlaylistSource> ImportFileAsync(
            LocalPlaylistSourceImport import,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task RefreshFileAsync(
            PlaylistSource source,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task SaveAsync(PlaylistSource source, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<bool> RemoveAsync(
            PlaylistSourceId sourceId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(false);
    }

    private sealed class ControllablePlaybackService : IPlaybackService
    {
        private readonly TaskCompletionSource<PlaybackCommandResult> playCompletion =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource? Preparation { get; set; }
        public Task PrepareAsync(CancellationToken cancellationToken = default) => Preparation?.Task ?? Task.CompletedTask;

        public PlaybackSnapshot Current { get; private set; } = PlaybackSnapshot.Initial;

        public TaskCompletionSource PlayStarted { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public List<int> SetVolumeCalls { get; } = [];
        public Func<int, Task>? BeforeSetVolume { get; init; }
        public Func<bool, Task>? BeforeSetMuted { get; init; }

        public int StopCallCount { get; private set; }

        public event EventHandler<PlaybackStateChangedEventArgs>? StateChanged;

        public event EventHandler<MediaTracksChangedEventArgs>? TracksChanged
        {
            add { }
            remove { }
        }

        public Task<PlaybackCommandResult> PlayAsync(
            Channel channel,
            PlaybackOptions options,
            CancellationToken cancellationToken = default)
        {
            Current = new PlaybackSnapshot(
                PlaybackState.Playing,
                channel.Id,
                channel.Name,
                65,
                false,
                true,
                $"Odtwarzanie kanału {channel.Name}.");
            StateChanged?.Invoke(this, new PlaybackStateChangedEventArgs(Current));
            PlayStarted.TrySetResult();
            return playCompletion.Task;
        }

        public void CompletePlay() => playCompletion.TrySetResult(PlaybackCommandResult.Success());

        public void Publish(PlaybackSnapshot snapshot)
        {
            Current = snapshot;
            StateChanged?.Invoke(this, new PlaybackStateChangedEventArgs(snapshot));
        }

        public void PublishVolume(int volume)
        {
            Current = Current with { Volume = volume };
            StateChanged?.Invoke(this, new PlaybackStateChangedEventArgs(Current));
        }

        public Task StopAsync(CancellationToken cancellationToken = default)
        {
            StopCallCount++;
            return Task.CompletedTask;
        }

        public Task<PlaybackCommandResult> TogglePauseAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult(PlaybackCommandResult.Success());

        public async Task SetVolumeAsync(int volume, CancellationToken cancellationToken = default)
        {
            SetVolumeCalls.Add(volume);
            if (BeforeSetVolume is not null)
            {
                await BeforeSetVolume(volume);
            }
            PublishVolume(volume);
        }

        public async Task SetMutedAsync(bool isMuted, CancellationToken cancellationToken = default)
        {
            if (BeforeSetMuted is not null)
            {
                await BeforeSetMuted(isMuted);
            }
            Publish(Current with { IsMuted = isMuted });
        }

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

    private sealed class ImmediatePlaybackService : IPlaybackService
    {
        public TaskCompletionSource? Preparation { get; init; }

        public Func<Channel, Task<PlaybackCommandResult>>? BeforePlayCompletes { get; init; }

        public Task PrepareAsync(CancellationToken cancellationToken = default) => Preparation?.Task ?? Task.CompletedTask;

        public PlaybackSnapshot Current { get; private set; } = PlaybackSnapshot.Initial;

        public List<string> PlayedChannelNames { get; } = [];

        public event EventHandler<PlaybackStateChangedEventArgs>? StateChanged;

        public event EventHandler<MediaTracksChangedEventArgs>? TracksChanged
        {
            add { }
            remove { }
        }

        public Task<PlaybackCommandResult> PlayAsync(
            Channel channel,
            PlaybackOptions options,
            CancellationToken cancellationToken = default)
        {
            PlayedChannelNames.Add(channel.Name);
            Current = new PlaybackSnapshot(
                PlaybackState.Playing,
                channel.Id,
                channel.Name,
                Current.Volume,
                Current.IsMuted,
                true,
                $"Odtwarzanie kanału {channel.Name}.");
            StateChanged?.Invoke(this, new PlaybackStateChangedEventArgs(Current));
            return BeforePlayCompletes?.Invoke(channel) ?? Task.FromResult(PlaybackCommandResult.Success());
        }

        public Task StopAsync(CancellationToken cancellationToken = default)
        {
            Current = PlaybackSnapshot.Initial with
            {
                Volume = Current.Volume,
                IsMuted = Current.IsMuted,
                StatusMessage = "Odtwarzanie zatrzymane.",
            };
            StateChanged?.Invoke(this, new PlaybackStateChangedEventArgs(Current));
            return Task.CompletedTask;
        }

        public Task<PlaybackCommandResult> TogglePauseAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(PlaybackCommandResult.Success());

        public Task SetVolumeAsync(int volume, CancellationToken cancellationToken = default)
        {
            Current = Current with { Volume = volume };
            StateChanged?.Invoke(this, new PlaybackStateChangedEventArgs(Current));
            return Task.CompletedTask;
        }

        public Task SetMutedAsync(bool isMuted, CancellationToken cancellationToken = default)
        {
            Current = Current with { IsMuted = isMuted };
            StateChanged?.Invoke(this, new PlaybackStateChangedEventArgs(Current));
            return Task.CompletedTask;
        }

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

    private sealed class OrderedStopPlaybackService : IPlaybackService
    {
        private readonly object operationsGate = new();
        private readonly List<string> operations = [];
        private readonly TaskCompletionSource stopRelease =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource stopFinished =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int playCallCount;
        private int stopInFlight;

        public PlaybackSnapshot Current { get; private set; } = PlaybackSnapshot.Initial;

        public TaskCompletionSource StopStarted { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource SecondPlayQueued { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public event EventHandler<PlaybackStateChangedEventArgs>? StateChanged;

        public event EventHandler<MediaTracksChangedEventArgs>? TracksChanged
        {
            add { }
            remove { }
        }

        public async Task<PlaybackCommandResult> PlayAsync(
            Channel channel,
            PlaybackOptions options,
            CancellationToken cancellationToken = default)
        {
            AddOperation($"Play:{channel.Name}");
            if (Interlocked.Increment(ref playCallCount) == 2)
            {
                SecondPlayQueued.TrySetResult();
            }

            if (Volatile.Read(ref stopInFlight) == 1)
            {
                await stopFinished.Task.WaitAsync(cancellationToken);
            }

            Current = new PlaybackSnapshot(
                PlaybackState.Playing,
                channel.Id,
                channel.Name,
                Current.Volume,
                Current.IsMuted,
                true,
                $"Odtwarzanie kanału {channel.Name}.");
            StateChanged?.Invoke(this, new PlaybackStateChangedEventArgs(Current));
            return PlaybackCommandResult.Success();
        }

        public async Task StopAsync(CancellationToken cancellationToken = default)
        {
            AddOperation("Stop");
            Volatile.Write(ref stopInFlight, 1);
            StopStarted.TrySetResult();
            await stopRelease.Task.WaitAsync(cancellationToken);

            Current = PlaybackSnapshot.Initial with
            {
                Volume = Current.Volume,
                IsMuted = Current.IsMuted,
                StatusMessage = "Odtwarzanie zatrzymane.",
            };
            StateChanged?.Invoke(this, new PlaybackStateChangedEventArgs(Current));
            Volatile.Write(ref stopInFlight, 0);
            stopFinished.TrySetResult();
        }

        public void ReleaseStop() => stopRelease.TrySetResult();

        public string[] GetOperations()
        {
            lock (operationsGate)
            {
                return [.. operations];
            }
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

        private void AddOperation(string operation)
        {
            lock (operationsGate)
            {
                operations.Add(operation);
            }
        }
    }

    private sealed class EmptyEpgSourceManager : IEpgSourceManager
    {
        public string Source => string.Empty;

        public IReadOnlyList<string> Sources => [];

        public EpgServiceStatus Status { get; } = new(EpgServiceState.Empty);

        public Task SetSourcesAsync(
            IEnumerable<string> sources,
            Uri? baseUri = null,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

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

    private sealed class NoOpWindowService(bool confirmationResult = false) : IWindowService
    {
        public Task<IReadOnlyList<LocalPlaylistFileInput>> PickPlaylistFilesAsync() =>
            Task.FromResult<IReadOnlyList<LocalPlaylistFileInput>>([]);

        public Task<PlaylistSourceInput?> PromptForUrlSourceAsync() =>
            Task.FromResult<PlaylistSourceInput?>(null);

        public Task<bool> ShowConfirmationAsync(
            string title,
            string message,
            string confirmButtonText,
            string cancelButtonText = "Anuluj") =>
            Task.FromResult(confirmationResult);

        public Task<int?> SelectTrackAsync(TrackSelectionViewModel viewModel) =>
            Task.FromResult<int?>(null);

        public Task ShowKeyboardShortcutsAsync() => Task.CompletedTask;

        public Task ShowProgramGuideAsync(ProgramGuideViewModel viewModel) => Task.CompletedTask;

        public Task ShowMessageAsync(string title, string message, string buttonText = "OK") =>
            Task.CompletedTask;
    }

    private sealed class ControllableRecordingCoordinator : IRecordingCoordinator
    {
        public Channel? StartedChannel { get; private set; }
        public event EventHandler<RecordingProgress>? ProgressChanged;

        public bool IsRecording { get; private set; }

        public int StopCallCount { get; private set; }

        public Task<string> StartAsync(
            Channel channel,
            string? programmeTitle,
            RecordingMode mode,
            CancellationToken cancellationToken = default)
        {
            StartedChannel = channel;
            return Task.FromResult("test.ts");
        }

        public Task StopAsync(CancellationToken cancellationToken = default)
        {
            StopCallCount++;
            Publish(RecordingState.Completed);
            return Task.CompletedTask;
        }

        public Task<ScheduledRecordingEntry> ScheduleAsync(
            Channel channel,
            RecordingScheduleRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<ScheduledRecordingEntry>> GetScheduledAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ScheduledRecordingEntry>>([]);

        public Task CancelScheduledAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public void Publish(RecordingState state)
        {
            IsRecording = state is RecordingState.Preparing or RecordingState.Recording or RecordingState.Stopping;
            ProgressChanged?.Invoke(
                this,
                new RecordingProgress(state, TimeSpan.Zero, null, state.ToString()));
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class RecordingAccessibleStatusService : IAccessibleStatusService
    {
        public string StatusMessage { get; private set; } = "Ready";

        public string AlertMessage { get; private set; } = string.Empty;

        public event PropertyChangedEventHandler? PropertyChanged;

        public List<string> Announcements { get; } = [];

        public void ReportStatus(string message)
        {
            StatusMessage = message;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(StatusMessage)));
        }

        public void AnnounceStatus(string message)
        {
            Announcements.Add(message);
            ReportStatus(message);
        }

        public void ReportError(string message)
        {
            StatusMessage = message;
            AlertMessage = message;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(StatusMessage)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(AlertMessage)));
        }
    }

    private sealed class MemoryPreferenceStore(AppPreferences settings) : ISettingsStore<AppPreferences>
    {
        public AppPreferences Settings { get; private set; } = settings;

        public Task<AppPreferences> LoadAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Settings);

        public Task SaveAsync(AppPreferences value, CancellationToken cancellationToken = default)
        {
            Settings = value;
            return Task.CompletedTask;
        }
    }
}
