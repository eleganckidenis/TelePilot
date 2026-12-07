using TelePilot.App.Models;
using TelePilot.Core.Channels;
using TelePilot.Core.Models;

namespace TelePilot.Tests.App;

public sealed class FavoriteReconciliationTests
{
    [Fact]
    public void ReorderedVariants_PreserveLegacyFavoritesAndIgnoreRotatingAddresses()
    {
        var source = PlaylistSourceId.New();
        Channel Variant(int slot, string name) =>
            new(ChannelId.CreateStable(source, "tvg-id:one", slot), source, name,
                "https://example.invalid/changed", tvgId: "one");
        var current = new[] { Variant(0, "SD"), Variant(1, "HD") };
        var old = new FavoriteChannelPreference(source.Value, current[0].Id.Value, "HD");
        var other = old with { PlaylistSourceId = Guid.NewGuid() };
        var changed = FavoriteReconciliation.Changes(source, current, [old, other]);

        var updated = Assert.Single(changed).Value;
        Assert.Equal(current[1].Id.Value, updated.ChannelId);
        Assert.NotNull(updated.VariantKey);
        Assert.Empty(FavoriteReconciliation.Changes(source, current, [updated]));
        var unavailable = Assert.Single(FavoriteReconciliation.Changes(source, [Variant(0, "SD"), Variant(1, "4K")], [updated])).Value;
        Assert.DoesNotContain(current, channel => channel.Id.Value == unavailable.ChannelId);
        var restored = Assert.Single(FavoriteReconciliation.Changes(source, [Variant(0, "HD")], [unavailable])).Value;
        Assert.Equal(current[0].Id.Value, restored.ChannelId);
    }

    [Fact]
    public void AmbiguousLegacyName_IsUnavailableUntilUniqueAndNewFavoritesRememberGroup()
    {
        var source = PlaylistSourceId.New();
        Channel Variant(int slot, string group) =>
            new(ChannelId.CreateStable(source, "tvg-id:one", slot), source, "TV", "https://example.invalid/live",
                tvgId: "one", groupTitle: group);
        var channels = new[] { Variant(0, "East"), Variant(1, "West") };
        var old = new FavoriteChannelPreference(source.Value, channels[0].Id.Value, "TV");
        var unavailable = Assert.Single(FavoriteReconciliation.Changes(source, channels, [old])).Value;
        Assert.DoesNotContain(channels, channel => channel.Id.Value == unavailable.ChannelId);
        var oldBoth = new[] { old, old with { ChannelId = channels[1].Id.Value } };
        var pending = FavoriteReconciliation.Changes(source, channels, oldBoth).Values.ToArray();
        Assert.Equal(2, pending.Length);
        Assert.NotEqual(pending[0].ChannelId, pending[1].ChannelId);
        Assert.Empty(FavoriteReconciliation.Changes(source, [channels[0]], pending));
        var added = FavoriteReconciliation.Create(channels[0], channels);
        var reversed = new[] { Variant(0, "West"), Variant(1, "East") };
        var moved = Assert.Single(FavoriteReconciliation.Changes(source, reversed, [added])).Value;
        Assert.Equal(reversed[1].Id.Value, moved.ChannelId);
    }

    [Fact]
    public void OldEnglishGeneratedName_MapsOnlyItsOriginalSourceAndOrdinal()
    {
        var source = PlaylistSourceId.New();
        Guid OldId(string name) => ChannelId.CreateStable(source,
            "name:" + ChannelTextNormalizer.NormalizeForSearch(name) + "|group:").Value;
        var current = new Channel(new ChannelId(OldId("Kanał 1")), source, "Kanał 1", "https://example.invalid/live");
        var saved = new FavoriteChannelPreference(source.Value, OldId("Channel 1"), "Channel 1");
        var updated = Assert.Single(FavoriteReconciliation.Changes(source, [current], [saved])).Value;
        Assert.Equal(current.Id.Value, updated.ChannelId);
        Assert.Equal(current.Name, updated.ChannelName);
    }
}
