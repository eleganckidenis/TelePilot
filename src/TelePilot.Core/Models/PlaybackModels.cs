using static TelePilot.Core.Localization.Localizer;

namespace TelePilot.Core.Models;

public enum PlaybackState
{
    Idle,
    Connecting,
    Playing,
    Paused,
    Stopping,
    Error,
}

public enum MediaTrackKind
{
    Audio,
    Subtitle,
}

public enum PlaybackCommandStatus
{
    Succeeded,
    Unsupported,
    Rejected,
}

public sealed record PlaybackOptions(
    int NetworkCachingMilliseconds = 25_000,
    int MaximumReconnectAttempts = 6,
    bool IsLive = true,
    PlaybackBufferSettings? Buffering = null,
    Channel? ArchiveSource = null,
    DateTimeOffset? ArchiveStart = null,
    DateTimeOffset? ArchiveEnd = null)
{
    public void Validate()
    {
        if (NetworkCachingMilliseconds is < 0 or > 300_000)
        {
            throw new ArgumentOutOfRangeException(
                nameof(NetworkCachingMilliseconds),
                T("Bufor sieciowy musi mieścić się w zakresie od 0 do 300000 ms.", "The network buffer must be between 0 and 300000 ms."));
        }

        if (MaximumReconnectAttempts is < 0 or > 20)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MaximumReconnectAttempts),
                T("Liczba ponownych prób musi mieścić się w zakresie od 0 do 20.", "The number of retries must be between 0 and 20."));
        }
    }
}

public sealed record MediaTrack(
    int EngineId,
    MediaTrackKind Kind,
    string Description,
    string? Language,
    bool IsSelected)
{
    public string AccessibleName
    {
        get
        {
            var language = string.IsNullOrWhiteSpace(Language) ? null : Language.Trim();
            var selected = IsSelected ? T(", wybrana", ", selected") : string.Empty;
            return language is null
                ? T($"{Description}, identyfikator {EngineId}{selected}", $"{Description}, ID {EngineId}{selected}")
                : T($"{Description}, język {language}, identyfikator {EngineId}{selected}", $"{Description}, language {language}, ID {EngineId}{selected}");
        }
    }
}

public sealed record PlaybackError(
    string ChannelName,
    string Message,
    string? TechnicalCode = null);

public sealed record PlaybackAudioSettings(
    int Volume = 100, bool IsMuted = false, bool IsVolumeBoostEnabled = false)
{
    public const int StandardVolumeLimit = 100;
    public const int BoostedVolumeLimit = 150;

    public static int GetVolumeLimit(bool isVolumeBoostEnabled) =>
        isVolumeBoostEnabled ? BoostedVolumeLimit : StandardVolumeLimit;
}

public sealed record PlaybackSnapshot(
    PlaybackState State,
    ChannelId? ChannelId,
    string? ChannelName,
    int Volume,
    bool IsMuted,
    bool CanPause,
    string? StatusMessage = null,
    PlaybackError? Error = null,
    bool IsTerminal = false,
    long TerminalSequence = 0)
{
    public bool IsVolumeBoostEnabled { get; init; }

    public static PlaybackSnapshot Initial { get; } = new(
        PlaybackState.Idle,
        null,
        null,
        100,
        false,
        false);
}

public sealed record PlaybackCommandResult(
    PlaybackCommandStatus Status,
    string? Message = null)
{
    public bool IsSuccess => Status == PlaybackCommandStatus.Succeeded;

    public static PlaybackCommandResult Success() => new(PlaybackCommandStatus.Succeeded);

    public static PlaybackCommandResult Unsupported(string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        return new PlaybackCommandResult(PlaybackCommandStatus.Unsupported, message);
    }

    public static PlaybackCommandResult Rejected(string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        return new PlaybackCommandResult(PlaybackCommandStatus.Rejected, message);
    }
}

public sealed class PlaybackStateChangedEventArgs(PlaybackSnapshot snapshot) : EventArgs
{
    public PlaybackSnapshot Snapshot { get; } = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
}

public sealed class MediaTracksChangedEventArgs(
    MediaTrackKind kind,
    IReadOnlyList<MediaTrack> tracks) : EventArgs
{
    public MediaTrackKind Kind { get; } = kind;

    public IReadOnlyList<MediaTrack> Tracks { get; } =
        Array.AsReadOnly((tracks ?? throw new ArgumentNullException(nameof(tracks))).ToArray());
}
