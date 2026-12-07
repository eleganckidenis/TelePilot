import Foundation

/// Playlist channel IDs use an occurrence number when several variants share an
/// XMLTV ID. Match those variants against the last saved copy before reusing a slot.
package enum FavoriteReconciliation {
    private struct Variant: Hashable {
        let tvgID: String
        let name: String
        let group: String

        init?(_ channel: Channel) {
            guard let id = channel.tvgID, !id.isEmpty else { return nil }
            tvgID = id
            name = channel.name
            group = channel.group
        }

        func pendingKey(source: UUID) -> String {
            let identity = [tvgID, name, group].map { "\($0.utf8.count):\($0)" }.joined()
            return source.uuidString + ":" + stableID(identity)
        }
    }

    package static func reconcile(_ favorites: Set<String>, source: UUID, previous: [Channel], current: [Channel]) -> Set<String> {
        guard !favorites.isEmpty else { return favorites }
        let selected = previous.filter { favorites.contains($0.id) && !($0.tvgID ?? "").isEmpty }
        let pending = favorites.filter { $0.hasPrefix(source.uuidString + ":") }
        guard !selected.isEmpty || !pending.isEmpty else { return favorites }

        let tracked = Set(selected.compactMap(\.tvgID))
        let selectedVariants = Dictionary(grouping: selected.compactMap(Variant.init), by: { $0 })
        var oldCounts: [String: Int] = [:], newCounts: [String: Int] = [:]
        for channel in previous {
            if let id = channel.tvgID, tracked.contains(id) { oldCounts[id, default: 0] += 1 }
        }
        var variants: [Variant: [String]] = [:]
        for channel in current {
            guard let variant = Variant(channel), !pending.isEmpty || tracked.contains(variant.tvgID) else { continue }
            newCounts[variant.tvgID, default: 0] += 1
            variants[variant, default: []].append(channel.id)
        }

        // Apply as a set so swapping two selected variants cannot drop a favorite.
        var removed: Set<String> = [], added: Set<String> = []
        for channel in selected {
            guard let variant = Variant(channel),
                  oldCounts[variant.tvgID, default: 0] > 1 || newCounts[variant.tvgID, default: 0] > 1 else { continue }
            removed.insert(channel.id)
            if let matches = variants[variant], matches.count == 1, selectedVariants[variant]?.count == 1 { added.insert(matches[0]) }
            else { added.insert(variant.pendingKey(source: source) + ":" + channel.id) }
        }
        if !pending.isEmpty {
            let grouped = Dictionary(grouping: pending) { key in
                key.lastIndex(of: ":").map { String(key[..<$0]) } ?? key
            }
            for (variant, matches) in variants where matches.count == 1 {
                let key = variant.pendingKey(source: source)
                if let entries = grouped[key], entries.count == 1 { removed.insert(entries[0]); added.insert(matches[0]) }
            }
        }
        return favorites.subtracting(removed).union(added)
    }
}
