using CommunityToolkit.Mvvm.ComponentModel;
using static TelePilot.Core.Localization.Localizer;

namespace TelePilot.App.ViewModels;

public sealed class ChannelListItemViewModel : ObservableObject
{
    private string currentProgram = string.Empty;
    private string playbackState = string.Empty;
    private bool isFavorite;

    public ChannelListItemViewModel(string id, string name, string group)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        Id = id;
        Name = name.Trim();
        Group = string.IsNullOrWhiteSpace(group) ? T("Bez grupy", "No group") : group.Trim();
    }

    public string Id { get; }

    public string Name { get; }

    public string Group { get; }

    public string CurrentProgram
    {
        get => currentProgram;
        set
        {
            if (SetProperty(ref currentProgram, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(AccessibleName));
                OnPropertyChanged(nameof(DetailsText));
            }
        }
    }

    public string PlaybackState
    {
        get => playbackState;
        set
        {
            if (SetProperty(ref playbackState, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(AccessibleName));
                OnPropertyChanged(nameof(DetailsText));
            }
        }
    }

    public bool IsFavorite
    {
        get => isFavorite;
        set
        {
            if (SetProperty(ref isFavorite, value))
            {
                OnPropertyChanged(nameof(AccessibleName));
                OnPropertyChanged(nameof(DetailsText));
            }
        }
    }

    public string AutomationId => $"channel-{SanitizeAutomationId(Id)}";

    public string AccessibleName => $"{Name}, {string.Join(", ", DescribeDetails())}";

    public string DetailsText => string.Join(" · ", DescribeDetails());

    private IEnumerable<string> DescribeDetails()
    {
        if (!string.IsNullOrWhiteSpace(CurrentProgram))
        {
            yield return T($"teraz: {CurrentProgram.Trim()}", $"now: {CurrentProgram.Trim()}");
        }

        if (!string.IsNullOrWhiteSpace(PlaybackState))
        {
            yield return PlaybackState.Trim();
        }

        if (IsFavorite)
        {
            yield return T("ulubiony", "favorite");
        }

        yield return T($"grupa: {Group}", $"group: {Group}");
    }

    public override string ToString() => Name;

    private static string SanitizeAutomationId(string value)
    {
        var characters = value
            .Where(character => char.IsLetterOrDigit(character) || character is '-' or '_')
            .Take(80)
            .ToArray();

        return characters.Length == 0 ? "unknown" : new string(characters);
    }
}
