using System.Globalization;
using TelePilot.Core.Channels;
using TelePilot.Core.Models;

namespace TelePilot.App.Models;

internal static class FavoriteReconciliation
{
    // A provider can list HD/SD variants under the same XMLTV ID, in any order.
    // Only hash display metadata. A stream URL can rotate or contain credentials.
    private static Guid Variant(PlaylistSourceId source, string tvgId, string name, string? group = null) =>
        ChannelId.CreateStable(source, $"variant:{tvgId.Length}:{tvgId}{name.Length}:{name}" +
            (group is null ? "" : $"|{group}")).Value;

    public static FavoriteChannelPreference Create(Channel channel, IReadOnlyList<Channel> channels)
    {
        var key = channel.TvgId is { } id && channels.Any(other =>
                other.PlaylistSourceId == channel.PlaylistSourceId && other.Id != channel.Id && other.TvgId == id)
            ? Variant(channel.PlaylistSourceId, id, channel.Name, channel.GroupTitle ?? "")
            : (Guid?)null;
        return new(channel.PlaylistSourceId.Value, channel.Id.Value, channel.Name, key);
    }

    public static Dictionary<Guid, FavoriteChannelPreference> Changes(PlaylistSourceId source,
        IReadOnlyList<Channel> channels, IReadOnlyList<FavoriteChannelPreference> favorites)
    {
        var saved = favorites.Where(item => item.PlaylistSourceId == source.Value).ToArray();
        if (saved.Length == 0) return [];

        var byId = channels.ToDictionary(item => item.Id.Value);
        var names = saved.Select(item => item.ChannelName).ToHashSet(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var duplicates = new HashSet<string>(StringComparer.Ordinal);
        var matches = new Dictionary<Guid, Channel?>();
        var oldEnglishIds = new Dictionary<Guid, Channel>();
        for (var index = 0; index < channels.Count; index++)
        {
            var channel = channels[index];
            if (channel.TvgId is { } tvgId)
            {
                if (!seen.Add(tvgId)) duplicates.Add(tvgId);
                if (!names.Contains(channel.Name)) continue;
                Index(Variant(source, tvgId, channel.Name), channel);
                Index(Variant(source, tvgId, channel.Name, channel.GroupTitle ?? ""), channel);
            }
            else if (channel.TvgName is null)
            {
                // Before 2.1.9 a generated English name entered the stable hash.
                var ordinal = (index + 1).ToString(CultureInfo.InvariantCulture);
                var english = $"Channel {ordinal}";
                if (!names.Contains(english) || (channel.Name != english && channel.Name != $"Kanał {ordinal}")) continue;
                var oldKey = "name:" + ChannelTextNormalizer.NormalizeForSearch(english)
                    + "|group:" + ChannelTextNormalizer.NormalizeForSearch(channel.GroupTitle);
                oldEnglishIds[ChannelId.CreateStable(source, oldKey).Value] = channel;
            }
        }

        var changes = new Dictionary<Guid, FavoriteChannelPreference>();
        foreach (var item in saved)
        {
            var current = byId.GetValueOrDefault(item.ChannelId);
            var key = item.VariantKey;
            if (key is null && current?.TvgId is { } tvgId && duplicates.Contains(tvgId))
                key = Variant(source, tvgId, item.ChannelName);

            FavoriteChannelPreference updated;
            if (key is { } variant)
            {
                var match = matches.GetValueOrDefault(variant);
                // Keep a missing/ambiguous variant removable in Favorites without
                // letting its former occurrence number play another station.
                var newId = match?.Id.Value ?? (current is null ? item.ChannelId :
                    ChannelId.CreateStable(source, $"unavailable-favorite:{item.ChannelId:D}").Value);
                updated = item with { ChannelId = newId, VariantKey = match is null ? variant :
                    Variant(source, match.TvgId!, match.Name, match.GroupTitle ?? "") };
            }
            else if (current is null && oldEnglishIds.TryGetValue(item.ChannelId, out var generated))
            {
                updated = item with { ChannelId = generated.Id.Value, ChannelName = generated.Name };
            }
            else continue;

            if (updated != item) changes[item.ChannelId] = updated;
        }
        if (changes.Count == 0) return changes;

        // Never let preference normalization merge previously distinct favorites
        // when a provider collapses several indistinguishable variants into one.
        foreach (var collision in saved.GroupBy(item => changes.GetValueOrDefault(item.ChannelId, item).ChannelId)
                     .Where(group => group.Count() > 1))
        {
            foreach (var item in collision)
            {
                if (!changes.TryGetValue(item.ChannelId, out var replacement)) continue;
                var unavailable = byId.ContainsKey(item.ChannelId)
                    ? ChannelId.CreateStable(source, $"unavailable-favorite:{item.ChannelId:D}").Value
                    : item.ChannelId;
                replacement = replacement with { ChannelId = unavailable, VariantKey = item.VariantKey ?? replacement.VariantKey };
                if (replacement == item) changes.Remove(item.ChannelId);
                else changes[item.ChannelId] = replacement;
            }
        }
        return changes;

        void Index(Guid key, Channel channel)
        {
            if (!matches.TryAdd(key, channel)) matches[key] = null;
        }
    }
}
