using System.Xml.Linq;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using TelePilot.App.Controls;
using TelePilot.App.Models;
using TelePilot.App.Services;
using TelePilot.App.ViewModels;
using TelePilot.App.Views;
using TelePilot.Recording;
using Microsoft.Extensions.Logging.Abstractions;
using TelePilot.Infrastructure;

namespace TelePilot.Tests.App;

public sealed class ScheduleRecordingTests
{
    [Fact]
    public async Task TaskXml_FileEncodingMatchesDeclarationAndPreservesPolishText()
    {
        var path = Path.Combine(Path.GetTempPath(), $"telepilot-task-encoding-{Guid.NewGuid():N}.xml");
        try
        {
            var entry = CreateEntry() with { ChannelName = "Łódź i Śląsk" };
            var document = WindowsRecordingTaskScheduler.BuildTaskDocument(entry, "TelePilot.exe", false);
            await WindowsRecordingTaskScheduler.WriteTaskDocumentAsync(path, document, TestContext.Current.CancellationToken);
            var parsed = XDocument.Load(path);
            XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";
            Assert.Equal("Nagranie TelePilot: Łódź i Śląsk", parsed.Descendants(ns + "Description").Single().Value);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task ScheduleStore_ConcurrentInstancesPreserveAllRecordings()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"telepilot-schedule-concurrency-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "schedule.json");
        try
        {
            using var first = new ScheduledRecordingStore(new JsonSettingsStore<ScheduledRecordingSettings>(
                path, () => new(), NullLogger<JsonSettingsStore<ScheduledRecordingSettings>>.Instance));
            using var second = new ScheduledRecordingStore(new JsonSettingsStore<ScheduledRecordingSettings>(
                path, () => new(), NullLogger<JsonSettingsStore<ScheduledRecordingSettings>>.Instance));
            var entries = Enumerable.Range(0, 12).Select(_ => CreateEntry()).ToArray();
            await Task.WhenAll(entries.Select((entry, index) =>
                (index % 2 == 0 ? first : second).SaveAsync(entry, TestContext.Current.CancellationToken)));
            var stored = await first.GetAllAsync(TestContext.Current.CancellationToken);
            Assert.Equal(entries.Select(entry => entry.Id).Order(), stored.Select(entry => entry.Id).Order());
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public async Task ScheduleStore_WaitingRunnerCannotRecreateCancelledOrRemovedEntry()
    {
        var directory = Directory.CreateTempSubdirectory("telepilot-schedule-claim-");
        try
        {
            var path = Path.Combine(directory.FullName, "schedule.json");
            using var runner = CreateStore(path);
            using var ui = CreateStore(path);
            var token = TestContext.Current.CancellationToken;
            var canceled = CreateEntry();
            var removed = CreateEntry();
            await ui.SaveAsync(canceled, token);
            await ui.SaveAsync(removed, token);

            // Both launches have read a pending row but have not yet claimed it.
            Assert.Equal(ScheduledRecordingStatus.Scheduled, (await runner.GetAsync(canceled.Id, token))?.Status);
            Assert.Equal(ScheduledRecordingStatus.Scheduled, (await runner.GetAsync(removed.Id, token))?.Status);
            Assert.NotNull(await ui.TryTransitionAsync(canceled.Id, ScheduledRecordingStatus.Scheduled,
                ScheduledRecordingStatus.Cancelled, cancellationToken: token));
            Assert.True(await ui.RemoveAsync(removed.Id, token));

            Assert.Null(await runner.TryTransitionAsync(canceled.Id, ScheduledRecordingStatus.Scheduled,
                ScheduledRecordingStatus.Recording, cancellationToken: token));
            Assert.Null(await runner.TryTransitionAsync(removed.Id, ScheduledRecordingStatus.Scheduled,
                ScheduledRecordingStatus.Recording, cancellationToken: token));
            Assert.Equal(ScheduledRecordingStatus.Cancelled, (await ui.GetAsync(canceled.Id, token))?.Status);
            Assert.Null(await ui.GetAsync(removed.Id, token));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task ScheduleStore_ExactlyOneRunnerClaimsAndRecordingCannotBeCancelled()
    {
        var directory = Directory.CreateTempSubdirectory("telepilot-schedule-claim-");
        try
        {
            var path = Path.Combine(directory.FullName, "schedule.json");
            using var first = CreateStore(path);
            using var second = CreateStore(path);
            var token = TestContext.Current.CancellationToken;
            var entry = CreateEntry();
            await first.SaveAsync(entry, token);

            var claims = await Task.WhenAll(first.TryTransitionAsync(entry.Id, ScheduledRecordingStatus.Scheduled,
                ScheduledRecordingStatus.Recording, cancellationToken: token),
                second.TryTransitionAsync(entry.Id, ScheduledRecordingStatus.Scheduled,
                    ScheduledRecordingStatus.Recording, cancellationToken: token));

            Assert.Single(claims, claim => claim is not null);
            Assert.Null(await second.TryTransitionAsync(entry.Id, ScheduledRecordingStatus.Scheduled,
                ScheduledRecordingStatus.Cancelled, cancellationToken: token));
            Assert.Equal(ScheduledRecordingStatus.Recording, (await second.GetAsync(entry.Id, token))?.Status);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static ScheduledRecordingStore CreateStore(string path) => new(new JsonSettingsStore<ScheduledRecordingSettings>(
        path, static () => new(), NullLogger<JsonSettingsStore<ScheduledRecordingSettings>>.Instance));

    [Fact]
    public async Task ScheduleStore_LoadsLegacyPendingAudioAndClearsCredentialsOnlyForTerminalRows()
    {
        var directory = Directory.CreateTempSubdirectory("telepilot-schedule-legacy-");
        try
        {
            var path = Path.Combine(directory.FullName, "schedule.json");
            var token = TestContext.Current.CancellationToken;
            var oldAudio = CreateEntry() with { Mode = RecordingMode.AudioOnly };
            var oldCompleted = CreateEntry() with { Status = ScheduledRecordingStatus.Completed };
            var json = JsonSerializer.SerializeToNode(
                new ScheduledRecordingSettings { Recordings = [oldAudio, oldCompleted] },
                JsonSerializerOptions.Web)!.AsObject();
            foreach (var row in json["recordings"]!.AsArray())
                Assert.True(row!.AsObject().Remove("protectedSelectedAudioTrack"));
            await File.WriteAllTextAsync(path, json.ToJsonString(), token);
            using var store = CreateStore(path);

            Assert.Equal(oldAudio, await store.GetAsync(oldAudio.Id, token));
            Assert.Equal(string.Empty, (await store.GetAsync(oldCompleted.Id, token))?.ProtectedStreamUrl);
            var canceled = await store.TryTransitionAsync(oldAudio.Id, ScheduledRecordingStatus.Scheduled,
                ScheduledRecordingStatus.Cancelled, cancellationToken: token);
            Assert.NotNull(canceled);
            Assert.Empty(canceled.ProtectedStreamUrl);
            Assert.Null(canceled.ProtectedSelectedAudioTrack);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void ViewModel_RejectsEndBeforeStart()
    {
        var channel = new ChannelListItemViewModel(Guid.NewGuid().ToString("D"), "TTV", "Ogólne");
        var start = DateTimeOffset.Now.AddHours(2);
        var viewModel = new ScheduleRecordingViewModel([channel], channel.Id, start, start.AddHours(1));
        viewModel.EndDate = start.LocalDateTime.Date;
        viewModel.EndTime = start.AddMinutes(-5).ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);

        viewModel.SaveCommand.Execute(null);

        Assert.Contains("po jego rozpoczęciu", viewModel.ValidationMessage, StringComparison.CurrentCulture);
    }

    [Fact]
    public async Task ViewModel_ChannelSwitchCancelsAndDiscardsStaleAudioDiscoveryAndProgramme()
    {
        var firstChannel = new ChannelListItemViewModel("first", "First", "Public fixtures");
        var secondChannel = new ChannelListItemViewModel("second", "Second", "Public fixtures");
        var firstTrack = new RecordingAudioTrack(1, 257, "eng", null, "aac");
        var secondTrack = new RecordingAudioTrack(2, 258, "pol", null, "aac");
        var firstTracks = new TaskCompletionSource<IReadOnlyList<RecordingAudioTrack>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondTracks = new TaskCompletionSource<IReadOnlyList<RecordingAudioTrack>>(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken firstToken = default;
        var start = DateTimeOffset.Now.AddDays(1);
        var model = new ScheduleRecordingViewModel([firstChannel, secondChannel], firstChannel.Id, start, start.AddHours(2),
            "First channel programme", (id, token) =>
            {
                if (id == firstChannel.Id)
                {
                    firstToken = token;
                    return firstTracks.Task;
                }
                return secondTracks.Task;
            });
        RecordingScheduleRequest? result = null;
        model.CloseRequested += (_, request) => result = request;
        Assert.False(model.IsAudioOnly);

        model.SelectedMode = model.Modes[1];
        var obsoleteLoad = model.AudioTrackDiscovery;
        model.SelectedChannel = secondChannel;
        Assert.True(firstToken.IsCancellationRequested);
        Assert.Null(model.ProgrammeTitle);
        Assert.NotEqual(start.Date, model.StartDate);
        secondTracks.SetResult([secondTrack]);
        await model.AudioTrackDiscovery.WaitAsync(TestContext.Current.CancellationToken);
        firstTracks.SetResult([firstTrack]);
        await obsoleteLoad.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(secondTrack, Assert.Single(model.AudioTracks).Track);
        model.SaveCommand.Execute(null);
        Assert.NotNull(result);
        Assert.Equal(secondChannel.Id, result.ChannelId);
        Assert.Equal(secondTrack, result.SelectedAudioTrack);

        model.SelectedMode = model.Modes[0];
        Assert.False(model.IsAudioOnly);
        Assert.Empty(model.AudioTracks);
        model.SaveCommand.Execute(null);
        Assert.NotNull(result);
        Assert.Null(result.SelectedAudioTrack);
    }

    [Fact]
    public void Guide_EndInThePastOrTooCloseDoesNotBecomeASeparateHour()
    {
        var now = new DateTimeOffset(2026, 12, 7, 9, 0, 30, TimeSpan.Zero);
        var programme = new ProgramItemViewModel("test", now.AddHours(-1), now.AddSeconds(-1), "Synthetic programme", "",
            null, null, null, false);

        Assert.False(ScheduleRecordingViewModel.TryGetScheduleTimes(now, programme, out _, out _));
        Assert.False(ScheduleRecordingViewModel.TryGetScheduleTimes(now, programme with { End = now.AddMinutes(2) }, out _, out _));
        Assert.True(ScheduleRecordingViewModel.TryGetScheduleTimes(now, programme with { End = null }, out var start, out var end));
        Assert.Equal(TimeSpan.FromHours(1), end - start);
    }

    [AvaloniaFact]
    public void ScheduleWindow_AudioTrackParticipatesInTheKeyboardCycleOnlyForAudioMode()
    {
        var channel = new ChannelListItemViewModel("first", "First", "Public fixtures");
        var start = DateTimeOffset.Now.AddHours(1);
        var model = new ScheduleRecordingViewModel([channel], channel.Id, start, start.AddHours(1),
            discoverAudioTracks: (_, _) => Task.FromResult<IReadOnlyList<RecordingAudioTrack>>([new(1, 257, "eng", null, "aac")]));
        var window = new ScheduleRecordingWindow { DataContext = model };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var modePicker = Assert.IsType<AccessibleComboBox>(window.FindControl<AccessibleComboBox>("ModePicker"));
            var audioPicker = Assert.IsType<AccessibleComboBox>(window.FindControl<AccessibleComboBox>("AudioTrackPicker"));
            var cancel = Assert.IsType<Button>(window.FindControl<Button>("CancelButton"));
            Assert.False(audioPicker.IsEffectivelyVisible);
            Assert.Same(cancel, modePicker.NextTabTarget);

            model.SelectedMode = model.Modes[1];
            Dispatcher.UIThread.RunJobs();

            Assert.True(audioPicker.IsEffectivelyVisible);
            Assert.True(audioPicker.IsEnabled);
            Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(audioPicker)));
            Assert.Same(audioPicker, modePicker.NextTabTarget);
            Assert.Same(modePicker, audioPicker.PreviousTabTarget);
            Assert.Same(cancel, audioPicker.NextTabTarget);
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void TaskXml_UsesOneTimeTriggerLeastPrivilegeAndHeadlessRecordingId()
    {
        var entry = CreateEntry() with
        {
            Start = new DateTimeOffset(2027, 10, 31, 2, 15, 0, TimeSpan.FromHours(2)),
            End = new DateTimeOffset(2027, 10, 31, 2, 45, 0, TimeSpan.FromHours(1)),
        };
        var executable = Path.Combine("C:\\Program Files", "TelePilot", "TelePilot.exe");

        XDocument document = WindowsRecordingTaskScheduler.BuildTaskDocument(entry, executable, wakeComputer: true);
        XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";

        Assert.Equal("InteractiveToken", document.Descendants(ns + "LogonType").Single().Value);
        Assert.Equal("LeastPrivilege", document.Descendants(ns + "RunLevel").Single().Value);
        Assert.Equal("true", document.Descendants(ns + "WakeToRun").Single().Value);
        Assert.Equal(executable, document.Descendants(ns + "Command").Single().Value);
        Assert.Equal($"--run-scheduled-recording {entry.Id:D}", document.Descendants(ns + "Arguments").Single().Value);
        Assert.Equal(
            "2027-10-31T00:15:00Z",
            document.Descendants(ns + "StartBoundary").Single().Value);
        Assert.Equal(
            "2027-10-31T02:15:00Z",
            document.Descendants(ns + "EndBoundary").Single().Value);
        Assert.Equal("PT1H", document.Descendants(ns + "DeleteExpiredTaskAfter").Single().Value);
    }

    [Fact]
    public void CurrentUserProtector_RoundTripsWithoutLeavingPlainText()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        const string secret = "https://example.invalid/live?token=ściśle-tajne";
        var protector = new WindowsCurrentUserDataProtector();

        var protectedValue = protector.Protect(secret);

        Assert.DoesNotContain("example.invalid", protectedValue, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(secret, protector.Unprotect(protectedValue));
    }

    [Theory]
    [InlineData("--run-scheduled-recording")]
    [InlineData("--run-scheduled-recording", "not-a-guid")]
    [InlineData("--run-scheduled-recording", "00000000-0000-0000-0000-000000000000")]
    public void CommandLineParser_RejectsInvalidScheduledInvocation(params string[] args)
    {
        Assert.False(TelePilot.App.Program.TryGetScheduledRecordingId(args, out _));
    }

    [Fact]
    public void CommandLineParser_AcceptsExactScheduledInvocation()
    {
        var id = Guid.NewGuid();

        Assert.True(
            TelePilot.App.Program.TryGetScheduledRecordingId(
                ["--run-scheduled-recording", id.ToString("D")],
                out var parsed));
        Assert.Equal(id, parsed);
    }

    [Fact]
    public async Task RealTaskScheduler_RegistersAndDeletesWhenExplicitlyEnabled()
    {
        if (!OperatingSystem.IsWindows()
            || !string.Equals(
                Environment.GetEnvironmentVariable("TELEPILOT_TEST_TASK_SCHEDULER"),
                "1",
                StringComparison.Ordinal))
        {
            Assert.Skip("Test wymaga Windows i TELEPILOT_TEST_TASK_SCHEDULER=1.");
            return;
        }

        var processPath = Environment.ProcessPath;
        Assert.False(string.IsNullOrWhiteSpace(processPath));
        var entry = CreateEntry() with
        {
            Start = DateTimeOffset.Now.AddHours(12),
            End = DateTimeOffset.Now.AddHours(13),
        };
        var scheduler = new WindowsRecordingTaskScheduler();
        var registered = false;
        try
        {
            await scheduler.RegisterAsync(
                entry,
                processPath,
                wakeComputer: false,
                TestContext.Current.CancellationToken);
            registered = true;
        }
        finally
        {
            if (registered)
            {
                await scheduler.DeleteAsync(entry.Id, CancellationToken.None);
            }
        }
    }

    private static ScheduledRecordingEntry CreateEntry()
    {
        var start = DateTimeOffset.Now.AddHours(1);
        return new ScheduledRecordingEntry(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "TTV",
            "Program",
            start,
            start.AddHours(2),
            RecordingMode.StreamCopy,
            "protected",
            Path.GetTempPath(),
            AudioOutputFormat.Mp3,
            192,
            SafeFileNameGenerator.DefaultTemplate);
    }
}
