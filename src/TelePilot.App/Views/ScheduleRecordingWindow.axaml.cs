using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using TelePilot.App.ViewModels;

namespace TelePilot.App.Views;

public sealed partial class ScheduleRecordingWindow : Window
{
    private ScheduleRecordingViewModel? scheduleViewModel;

    public ScheduleRecordingWindow()
    {
        InitializeComponent();
        ChannelPicker.PreviousTabTarget = SaveButton;
        ChannelPicker.NextTabTarget = StartDatePicker;
        StartDatePicker.PreviousTabTarget = ChannelPicker;
        StartDatePicker.NextTabTarget = StartTimeBox;
        StartTimeBox.PreviousTabTarget = StartDatePicker;
        StartTimeBox.NextTabTarget = EndDatePicker;
        EndDatePicker.PreviousTabTarget = StartTimeBox;
        EndDatePicker.NextTabTarget = EndTimeBox;
        EndTimeBox.PreviousTabTarget = EndDatePicker;
        EndTimeBox.NextTabTarget = ModePicker;
        ModePicker.PreviousTabTarget = EndTimeBox;
        ModePicker.NextTabTarget = CancelButton;
        AudioTrackPicker.PreviousTabTarget = ModePicker;
        AudioTrackPicker.NextTabTarget = CancelButton;
        RetryAudioTracksButton.Click += (_, _) => ModePicker.FocusSelector();
        DataContextChanged += OnScheduleDataContextChanged;
        Closed += (_, _) =>
        {
            if (scheduleViewModel is not null)
            {
                scheduleViewModel.PropertyChanged -= OnSchedulePropertyChanged;
                scheduleViewModel.CancelAudioTrackDiscovery();
            }
        };
        SaveButton.AddHandler(
            InputElement.KeyDownEvent,
            OnSaveButtonKeyDown,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
        AddHandler(
            InputElement.KeyDownEvent,
            OnKeyDown,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
        Opened += (_, _) => ChannelPicker.FocusSelector();
    }

    private void OnScheduleDataContextChanged(object? sender, EventArgs e)
    {
        if (scheduleViewModel is not null)
            scheduleViewModel.PropertyChanged -= OnSchedulePropertyChanged;
        scheduleViewModel = DataContext as ScheduleRecordingViewModel;
        if (scheduleViewModel is not null)
            scheduleViewModel.PropertyChanged += OnSchedulePropertyChanged;
        UpdateAudioTrackTabTarget();
    }

    private void OnSchedulePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ScheduleRecordingViewModel.IsAudioOnly)
            or nameof(ScheduleRecordingViewModel.HasAudioTracks)
            or nameof(ScheduleRecordingViewModel.CanRetryAudioTrackDiscovery))
        {
            UpdateAudioTrackTabTarget();
        }
    }

    private void UpdateAudioTrackTabTarget()
    {
        ModePicker.NextTabTarget = scheduleViewModel switch
        {
            { IsAudioOnly: true, HasAudioTracks: true } => AudioTrackPicker,
            { CanRetryAudioTrackDiscovery: true } => RetryAudioTracksButton,
            _ => CancelButton,
        };
    }

    private void OnSaveButtonKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Tab || e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        e.Handled = true;
        Dispatcher.UIThread.Post(() => ChannelPicker.FocusSelector(), DispatcherPriority.Input);
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && DataContext is ScheduleRecordingViewModel viewModel)
        {
            e.Handled = true;
            viewModel.CancelCommand.Execute(null);
        }
    }
}
