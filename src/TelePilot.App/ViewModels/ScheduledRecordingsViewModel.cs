using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TelePilot.App.Models;
using TelePilot.App.Services;
using TelePilot.Recording;
using static TelePilot.Core.Localization.Localizer;

namespace TelePilot.App.ViewModels;

public sealed class ScheduledRecordingsViewModel : ObservableObject
{
    private readonly Func<Guid, Task> cancelRecording;
    private ScheduledRecordingItemViewModel? selectedRecording;
    private string statusMessage;

    public ScheduledRecordingsViewModel(
        IEnumerable<ScheduledRecordingEntry> recordings,
        Func<Guid, Task> cancelRecording)
    {
        ArgumentNullException.ThrowIfNull(recordings);
        this.cancelRecording = cancelRecording ?? throw new ArgumentNullException(nameof(cancelRecording));
        Recordings = new ObservableCollection<ScheduledRecordingItemViewModel>(
            recordings.Select(static entry => new ScheduledRecordingItemViewModel(entry)));
        selectedRecording = Recordings.FirstOrDefault();
        statusMessage = Recordings.Count == 0
            ? T("Brak zaplanowanych nagrań.", "No scheduled recordings.")
            : T($"Zaplanowane nagrania: {Recordings.Count}.", $"Scheduled recordings: {Recordings.Count}.");
        CancelSelectedCommand = new AsyncRelayCommand(CancelSelectedAsync,
            () => SelectedRecording is { Entry.Status: not ScheduledRecordingStatus.Recording });
        CloseCommand = new RelayCommand(() => CloseRequested?.Invoke(this, EventArgs.Empty));
    }

    public event EventHandler? CloseRequested;

    public ObservableCollection<ScheduledRecordingItemViewModel> Recordings { get; }

    public ScheduledRecordingItemViewModel? SelectedRecording
    {
        get => selectedRecording;
        set
        {
            if (SetProperty(ref selectedRecording, value))
            {
                CancelSelectedCommand.NotifyCanExecuteChanged();
                OnPropertyChanged(nameof(SelectedActionLabel));
            }
        }
    }

    public string StatusMessage
    {
        get => statusMessage;
        private set => SetProperty(ref statusMessage, value);
    }

    public IAsyncRelayCommand CancelSelectedCommand { get; }

    public IRelayCommand CloseCommand { get; }

    public string SelectedActionLabel => SelectedRecording?.Entry.Status switch
    {
        ScheduledRecordingStatus.Cancelled => T("Ponów usunięcie zadania", "Retry removing task"),
        ScheduledRecordingStatus.Failed => T("Usuń nieudane nagranie z listy", "Dismiss failed recording"),
        _ => T("Anuluj wybrane zadanie", "Cancel selected task"),
    };

    private async Task CancelSelectedAsync()
    {
        var selected = SelectedRecording;
        if (selected is null)
        {
            return;
        }

        try
        {
            await cancelRecording(selected.Id);
            Recordings.Remove(selected);
            SelectedRecording = Recordings.FirstOrDefault();
            StatusMessage = selected.Entry.Status == ScheduledRecordingStatus.Scheduled
                ? T($"Anulowano nagranie kanału {selected.ChannelName}.", $"Canceled recording for {selected.ChannelName}.")
                : T($"Usunięto zadanie kanału {selected.ChannelName} z listy.", $"Removed the task for {selected.ChannelName} from the list.");
        }
        catch (ScheduledRecordingCleanupException exception)
        {
            var canceled = new ScheduledRecordingItemViewModel(selected.Entry with
            {
                Status = ScheduledRecordingStatus.Cancelled,
                ProtectedStreamUrl = string.Empty,
                ProtectedSelectedAudioTrack = null,
            });
            Recordings[Recordings.IndexOf(selected)] = canceled;
            SelectedRecording = canceled;
            StatusMessage = exception.Message;
        }
        catch (Exception)
        {
            StatusMessage = T("Nie udało się wykonać akcji. Otwórz ponownie listę, aby odświeżyć stan zadań.", "Could not complete the action. Reopen the list to refresh the task status.");
        }
    }
}

public sealed class ScheduledRecordingItemViewModel
{
    public ScheduledRecordingItemViewModel(ScheduledRecordingEntry entry)
    {
        Entry = entry ?? throw new ArgumentNullException(nameof(entry));
    }

    public ScheduledRecordingEntry Entry { get; }

    public Guid Id => Entry.Id;

    public string ChannelName => Entry.ChannelName;

    public string AccessibleName
    {
        get
        {
            var time = T($"{Entry.Start.ToLocalTime():g} do {Entry.End.ToLocalTime():g}",
                $"{Entry.Start.ToLocalTime():g} to {Entry.End.ToLocalTime():g}");
            var mode = Entry.Mode == RecordingMode.StreamCopy ? T("wideo TS", "TS video") : "audio";
            var status = Entry.Status switch
            {
                ScheduledRecordingStatus.Recording => T("nagrywanie trwa", "recording in progress"),
                ScheduledRecordingStatus.Failed => T("nagranie nieudane", "recording failed"),
                ScheduledRecordingStatus.Cancelled => T("anulowane, zadanie oczekuje na usunięcie", "canceled, task removal pending"),
                _ => T("zaplanowane", "scheduled"),
            };
            return string.Join(", ", new[] { Entry.ChannelName, Entry.ProgrammeTitle, time, mode, status, Entry.LastError }
                .Where(value => !string.IsNullOrWhiteSpace(value)));
        }
    }

    public string AutomationId => $"scheduled-recording-{Id:D}";
}
