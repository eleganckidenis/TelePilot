import Foundation
import Testing
import CZlib
@testable import TelePilotCore

struct CoreTests {
    let source = UUID(uuidString: "12345678-1234-1234-1234-123456789abc")!
    let base = URL(string: "https://example.invalid/lists/main.m3u?secret=hidden")!
    @Test func playlistMetadataRelativeURLsAndStableDuplicateIDs() throws {
        let text = """
        #EXTM3U x-tvg-url="guide.xml.gz;second.xml"
        #EXTINF:-1 broken-flag tvg-id="one" tvg-name="News, World" group-title='Świat',News, World
        streams/one.m3u8?token=synthetic&profile=main
        #EXTINF:-1 tvg-id="one",Duplicate
        #EXTGRP:Radio
        streams/two
        #EXTINF:-1,Missing
        """
        let first = try M3UParser.parse(Data(text.utf8), sourceID: source, baseURL: base)
        let second = try M3UParser.parse(Data(text.utf8), sourceID: source, baseURL: base)
        #expect(first.channels.count == 2)
        #expect(first.channels[0].name == "News, World")
        #expect(first.channels[0].group == "Świat")
        #expect(first.channels[0].tvgID == "one")
        #expect(first.channels[1].group == "Radio")
        #expect(first.channels[0].streamURL.absoluteString == "https://example.invalid/lists/streams/one.m3u8?token=synthetic&profile=main")
        #expect(first.epgURLs.map(\.lastPathComponent) == ["guide.xml.gz", "second.xml"])
        #expect(first.channels.map(\.id) == second.channels.map(\.id))
        #expect(first.channels[0].id == "f1efaf7505d4acfd7a9e8a9975270d2d7624fa746bf78382b2dc718d4b57488c")
        #expect(Set(first.channels.map(\.id)).count == 2)
        #expect(!first.warnings.isEmpty)
        #expect(!first.warnings.joined().contains("synthetic"))
        let tokenChange = text.replacingOccurrences(of: "synthetic", with: "changed")
        #expect(try M3UParser.parse(Data(tokenChange.utf8), sourceID: source, baseURL: base).channels.map(\.id) == first.channels.map(\.id))
    }
    @Test func utf16PlainAndLegacyPlaylist() throws {
        let text = "#EXTM3U\r#EXTINF:-1,Łódź i Żółw\rhttps://example.invalid/one\n"
        let utf16 = Data([0xff, 0xfe]) + text.data(using: .utf16LittleEndian)!
        #expect(try M3UParser.parse(utf16, sourceID: source, baseURL: base).channels.first?.name == "Łódź i Żółw")
        let plain = try M3UParser.parse(Data("https://example.invalid/one\n".utf8), sourceID: source, baseURL: base)
        #expect(plain.channels.first?.name == "Kanał 1")
        #expect(!plain.warnings.isEmpty)
    }
    @Test(arguments: ["<!DOCTYPE HTML>", "<html lang=\"en\">", "<?xml version=\"1.0\"?>"])
    func markupDocumentIsNotTreatedAsHeaderlessPlaylist(_ openingLine: String) throws {
        let text = "\n\(openingLine)\nAccount login\n</html>"
        let playlist = try M3UParser.parse(Data(text.utf8), sourceID: source, baseURL: base)

        #expect(playlist.channels.isEmpty)
        #expect(playlist.warnings.count == 1)
        #expect(try M3UParser.parse(Data("stream.ts".utf8), sourceID: source, baseURL: base).channels.count == 1)
    }
    @Test(arguments: ["file:///local/guide.xml", "FILE://storage.example.invalid/share/guide.xml",
                      #"C:\fixtures\guide.xml"#, #"\\storage.example.invalid\share\guide.xml"#,
                      "smb://storage.example.invalid/share/guide.xml"])
    func webPlaylistSkipsLocalGuideAndChannelLocations(_ location: String) throws {
        let text = """
        #EXTM3U x-tvg-url="\(location);/guide.xml" url-tvg="//guide.example.invalid/epg.xml"
        #EXTINF:-1,Local file
        \(location)
        #EXTINF:-1,Network stream
        rtsp://media.example.invalid/live
        """
        let playlist = try M3UParser.parse(Data(text.utf8), sourceID: source, baseURL: base)

        #expect(playlist.epgURLs.map(\.absoluteString) == ["https://example.invalid/guide.xml", "https://guide.example.invalid/epg.xml"])
        #expect(playlist.channels.map(\.streamURL.absoluteString) == ["rtsp://media.example.invalid/live"])
        #expect(playlist.warnings.count == 2)
        #expect(!playlist.warnings.joined().contains(location))
    }
    @Test func localPlaylistRetainsLocalGuideAndStreams() throws {
        let text = """
        #EXTM3U x-tvg-url="file:///fixtures/guide.xml;guide.xml"
        #EXTINF:-1,Relative stream
        stream.ts
        #EXTINF:-1,Absolute stream
        /fixtures/stream.ts
        """
        let local = URL(fileURLWithPath: "/playlists/main.m3u")
        let playlist = try M3UParser.parse(Data(text.utf8), sourceID: source, baseURL: local)

        #expect(playlist.epgURLs.map(\.absoluteString) == ["file:///fixtures/guide.xml", "file:///playlists/guide.xml"])
        #expect(playlist.channels.map(\.streamURL.absoluteString) == ["file:///playlists/stream.ts", "file:///fixtures/stream.ts"])
        #expect(playlist.warnings.isEmpty)
    }
    @Test func largePlaylistPreservesOrderGroupsAndDuplicateIDs() throws {
        let count = 20_000
        let text = "#extm3u catchup-timezone='UTC'\r\n" +
            (0..<count).map { index in
                "#extinf:-1 tvg-id='duplicate' group-title='Grupa \(index % 20)',Kanał \(index)\r\nstreams/\(index).ts\r\n"
            }.joined()
        let playlist = try M3UParser.parse(Data(text.utf8), sourceID: source, baseURL: base)
        #expect(playlist.channels.count == count)
        #expect(Set(playlist.channels.map(\.id)).count == count)
        #expect(playlist.channels.first?.name == "Kanał 0")
        #expect(playlist.channels.last?.name == "Kanał 19999")
        #expect(playlist.channels.last?.group == "Grupa 19")
        #expect(playlist.channels.last?.attributes["_dispatcharr"] == "1")
        #expect(playlist.channels.last?.streamURL == URL(string: "https://example.invalid/lists/streams/19999.ts"))
    }
    @Test func xmlDatesAndMalformedInput() throws {
        #expect(XMLTVParser.date("20261025013000 +0200") == XMLTVParser.date("20261024233000Z"))
        #expect(XMLTVParser.date("2026") == XMLTVParser.date("20260101000000 UTC"))
        #expect(XMLTVParser.date("20260230000000") == nil)
        #expect(XMLTVParser.date("20261025013000 +1460") == nil)
        #expect(XMLTVParser.date("20261025013000 Europe/Warsaw") == nil)
        #expect(throws: TelePilotError.self) { try XMLTVParser.parse(Data("<tv><programme>".utf8)) }
        #expect(throws: TelePilotError.self) { try XMLTVParser.parse(Data("<!DOCTYPE tv [<!ENTITY x 'secret'>]><tv/>".utf8)) }
    }
    @Test func exactIDWinsNamesAreUnambiguousAndDayIncludesOvernight() throws {
        let xml = """
        <tv>
        <channel id="one"><display-name>ŻÓŁĆ TV-1</display-name></channel>
        <channel id="two"><display-name>News-24</display-name></channel>
        <channel id="three"><display-name>NEWS 24</display-name></channel>
        <programme channel="one" start="20261024233000 +0000" stop="20261025010000 +0000"><title>Noc</title><desc><![CDATA[Opis & szczegóły]]></desc></programme>
        <programme channel="one" start="20261025010000 +0000"><title>Bez końca</title></programme>
        <programme channel="one" start="20261025020000 +0000" stop="20261025030000 +0000"><title>Rano</title></programme>
        <programme channel="one" start="bad"><title>Uszkodzony</title></programme>
        </tv>
        """
        let guide = try XMLTVParser.parse(Data(xml.utf8))
        let channel = Channel(id: "a", sourceID: source, name: "zolc tv 1", streamURL: base)
        #expect(guide.matchingID(for: channel) == "one")
        let ambiguous = Channel(id: "b", sourceID: source, name: "News 24", streamURL: base)
        #expect(guide.matchingID(for: ambiguous) == nil)
        let exact = Channel(id: "c", sourceID: source, name: "News 24", tvgID: "one", streamURL: base)
        #expect(guide.matchingID(for: exact) == "one")
        let partial = Channel(id: "d", sourceID: source, name: "zolc tv 1 HD", streamURL: base)
        #expect(guide.matchingID(for: partial) == nil)
        #expect(guide.programmes.count == 3)
        #expect(guide.programmes.first?.detail == "Opis & szczegóły")
        var calendar = Calendar(identifier: .gregorian); calendar.timeZone = TimeZone(secondsFromGMT: 0)!
        let day = XMLTVParser.date("20261025000000Z")!
        #expect(guide.programmes(for: channel, on: day, calendar: calendar).count == 3)
        #expect(guide.current(for: channel, at: day)?.title == "Noc")
        #expect(guide.current(for: channel, at: XMLTVParser.date("20261025013000Z")!)?.title == "Bez końca")
        #expect(guide.current(for: channel, at: XMLTVParser.date("20261025030000Z")!) == nil)
    }
    @Test func gzipGuideAndCorruption() throws {
        let data = Data("<tv><channel id='x'><display-name>X</display-name></channel><programme channel='x' start='20261030'><title>Test</title></programme></tv>".utf8)
        let gzip = try compress(data)
        #expect(try XMLTVParser.parse(gzip).programmes.count == 1)
        #expect(throws: TelePilotError.self) { try XMLTVParser.parse(gzip.dropLast(5)) }
    }
    @Test func managedCopiesPersistEncryptedAndPreserveOriginalBase() async throws {
        let root = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString)
        defer { try? FileManager.default.removeItem(at: root) }
        let originalDirectory = root.appendingPathComponent("original")
        try FileManager.default.createDirectory(at: originalDirectory, withIntermediateDirectories: true)
        let original = originalDirectory.appendingPathComponent("sample.m3u")
        let text = "#EXTM3U x-tvg-url='guide.xml'\n#EXTINF:-1,Test\nstream.ts?token=synthetic-secret\n"
        try Data(text.utf8).write(to: original)
        let directory = root.appendingPathComponent("managed")
        let key = Data(repeating: 7, count: 32)
        let repository = try PlaylistRepository(directory: directory, keyData: key)
        let added = try await repository.addFile(original)
        #expect(try await repository.load(added).channels.first?.streamURL.deletingLastPathComponent().path == originalDirectory.path)
        try FileManager.default.removeItem(at: original)
        let reopened = try PlaylistRepository(directory: directory, keyData: key)
        #expect(await reopened.sources() == [added])
        let loaded = try await reopened.load(added)
        #expect(loaded.channels.count == 1)
        #expect(loaded.epgURLs.first == originalDirectory.appendingPathComponent("guide.xml"))
        for url in try FileManager.default.contentsOfDirectory(at: directory, includingPropertiesForKeys: nil) {
            let bytes = try Data(contentsOf: url)
            #expect(bytes.range(of: Data("synthetic-secret".utf8)) == nil)
            #expect(bytes.range(of: Data(originalDirectory.path.utf8)) == nil)
        }
        try await reopened.remove(added.id)
        #expect(await reopened.sources().isEmpty)
    }
    @Test func removingSourceKeepsOriginalFile() async throws {
        let root = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString)
        try FileManager.default.createDirectory(at: root, withIntermediateDirectories: true)
        defer { try? FileManager.default.removeItem(at: root) }
        let original = root.appendingPathComponent("source.m3u")
        try Data("https://example.invalid/live".utf8).write(to: original)
        let repository = try PlaylistRepository(directory: root.appendingPathComponent("managed"), keyData: Data(repeating: 1, count: 32))
        let added = try await repository.addFile(original)
        try await repository.remove(added.id)
        #expect(FileManager.default.fileExists(atPath: original.path))
    }
    @Test func favoriteVariantsSurviveReorderTokenRotationAndTemporaryAmbiguity() throws {
        func variant(_ slot: String, _ group: String, token: String = "new") -> Channel {
            Channel(id: slot, sourceID: source, name: "TV", group: group, tvgID: "one",
                streamURL: URL(string: "https://example.invalid/live?token=\(token)")!)
        }
        let old = [variant("a", "East", token: "old"), variant("b", "West")]
        let current = [variant("a", "West"), variant("b", "East")]
        let moved = FavoriteReconciliation.reconcile(["a", "other"], source: source, previous: old, current: current)
        #expect(moved == ["b", "other"])
        #expect(FavoriteReconciliation.reconcile(["a", "b"], source: source, previous: old, current: current) == ["a", "b"])
        let ambiguous = [variant("a", "East"), variant("b", "East")]
        let unresolved = FavoriteReconciliation.reconcile(["a"], source: source, previous: old, current: ambiguous)
        #expect(unresolved.count == 1 && unresolved.isDisjoint(with: ["a", "b"]))
        #expect(FavoriteReconciliation.reconcile(unresolved, source: source, previous: ambiguous, current: current) == ["b"])
        let both = FavoriteReconciliation.reconcile(["a", "b"], source: source, previous: ambiguous, current: ambiguous)
        #expect(both.count == 2 && both.isDisjoint(with: ["a", "b"]))
        #expect(FavoriteReconciliation.reconcile(["a", "b"], source: source, previous: ambiguous, current: current) == both)
        #expect(FavoriteReconciliation.reconcile(both, source: source, previous: ambiguous, current: current) == both)
    }
    @Test func emptyImportAndTruncatedRefreshNeverReplaceAWorkingCopy() async throws {
        let root = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString)
        defer { try? FileManager.default.removeItem(at: root) }
        let key = Data(repeating: 8, count: 32)
        let repo = try PlaylistRepository(directory: root, keyData: key)
        let original = root.appendingPathComponent("original.m3u")
        try Data().write(to: original)
        await #expect(throws: TelePilotError.invalidPlaylist) { try await repo.addFile(original) }
        #expect(await repo.sources().isEmpty)
        try Data("streams/one.ts\n".utf8).write(to: original)
        let source = try await repo.addFile(original)
        for text in ["", "#EXTM3U\n", "#EXTM3U\n#EXTINF:-1,No stream\n"] {
            try Data(text.utf8).write(to: original)
            await #expect(throws: TelePilotError.invalidPlaylist) { try await repo.load(source) }
        }
        try FileManager.default.removeItem(at: original)
        let restored = try PlaylistRepository(directory: root, keyData: key)
        let cached = try await restored.loadCached(source)
        #expect(cached.channels.map(\.streamURL) == [root.appendingPathComponent("streams/one.ts")])
    }
    @Test func cachedLoadIgnoresChangedOriginalUntilRefresh() async throws {
        let root = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString)
        try FileManager.default.createDirectory(at: root, withIntermediateDirectories: true)
        defer { try? FileManager.default.removeItem(at: root) }
        let original = root.appendingPathComponent("source.m3u")
        let first = "#EXTM3U x-tvg-url='guide.xml'\n#EXTINF:-1,Cached\nstreams/first.ts\n"
        try Data(first.utf8).write(to: original)
        let directory = root.appendingPathComponent("managed")
        let key = Data(repeating: 8, count: 32)
        let repository = try PlaylistRepository(directory: directory, keyData: key)
        let imported = try await repository.importFile(original)
        let added = imported.source
        let sealedURL = directory.appendingPathComponent("\(added.id.uuidString).sealed")
        let sealedData = try Data(contentsOf: sealedURL)
        let unchanged = try await repository.refresh(added, reusing: imported.playlist)
        #expect(!unchanged.changed)
        #expect(unchanged.playlist.channels == imported.playlist.channels)
        #expect(try Data(contentsOf: sealedURL) == sealedData)
        try Data(first.replacingOccurrences(of: "Cached", with: "Refreshed").utf8).write(to: original)
        let cached = try await repository.loadCached(added)
        #expect(cached.channels.first?.name == "Cached")
        #expect(cached.channels.first?.streamURL == root.appendingPathComponent("streams/first.ts"))
        #expect(cached.epgURLs.first == root.appendingPathComponent("guide.xml"))
        let refreshed = try await repository.refresh(added, reusing: cached)
        #expect(refreshed.changed)
        #expect(refreshed.playlist.channels.first?.name == "Refreshed")
        try FileManager.default.removeItem(at: original)
        let reopened = try PlaylistRepository(directory: directory, keyData: key)
        #expect(try await reopened.loadCached(added).channels.first?.name == "Refreshed")
        try await reopened.remove(added.id)
        do { _ = try await reopened.loadCached(added); Issue.record("Removed sources must not remain loadable") }
        catch { #expect(error is TelePilotError) }
    }
    @Test(.enabled(if: ProcessInfo.processInfo.environment["TELEPILOT_TEST_HTTP_BASE"] != nil))
    func redirectedPlaylistRetainsFinalBaseAcrossCacheAndRefresh() async throws {
        let address = try #require(ProcessInfo.processInfo.environment["TELEPILOT_TEST_HTTP_BASE"])
        let base = try #require(URL(string: address))
        let root = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString)
        defer { try? FileManager.default.removeItem(at: root) }
        let key = Data(repeating: 9, count: 32)
        let repository = try PlaylistRepository(directory: root, keyData: key)
        let added = try await repository.addURL(base.appendingPathComponent("redirect/playlist.m3u"), name: "Redirected")
        let imported = try await repository.loadCached(added)
        #expect(imported.channels.first?.streamURL == base.appendingPathComponent("cdn/streams/channel.ts"))
        #expect(imported.epgURLs.first == base.appendingPathComponent("cdn/guide.xml"))
        let reopened = try PlaylistRepository(directory: root, keyData: key)
        #expect(try await reopened.loadCached(added).channels.first?.streamURL == imported.channels.first?.streamURL)
        let refreshed = try await reopened.load(added)
        #expect(refreshed.channels.first?.streamURL == base.appendingPathComponent("cdn/streams/channel.ts"))
        #expect(refreshed.epgURLs == imported.epgURLs)
    }
    @Test(.enabled(if: ProcessInfo.processInfo.environment["TELEPILOT_TEST_HTTP_BASE"] != nil))
    func httpLoaderBoundsDeclaredAndUndeclaredLengths() async throws {
        let address = try #require(ProcessInfo.processInfo.environment["TELEPILOT_TEST_HTTP_BASE"])
        let base = try #require(URL(string: address))
        let declared = base.appendingPathComponent("playlist-declared.m3u")
        let undeclared = base.appendingPathComponent("playlist-undeclared.m3u")
        let limit = 24 * 1024
        let contents = try await HTTPDataLoader.load(undeclared, maximumBytes: limit)
        #expect(contents == Data(repeating: 0x20, count: limit))
        for url in [declared, undeclared] {
            do {
                _ = try await HTTPDataLoader.load(url, maximumBytes: limit - 1)
                Issue.record("Responses larger than the limit must be rejected")
            } catch TelePilotError.tooLarge {}
        }
    }
    @Test(.enabled(if: ProcessInfo.processInfo.environment["TELEPILOT_TEST_HTTP_BASE"] != nil))
    func httpLoaderCancelsDespiteStalledResponseBody() async throws {
        let address = try #require(ProcessInfo.processInfo.environment["TELEPILOT_TEST_HTTP_BASE"])
        let base = try #require(URL(string: address))
        let url = base.appendingPathComponent("playlist-stalled.m3u")
        let download = Task { try await HTTPDataLoader.load(url) }
        try await Task.sleep(for: .milliseconds(500))
        let started = ContinuousClock.now
        download.cancel()
        await #expect(throws: CancellationError.self) { try await download.value }
        #expect(started.duration(to: .now) < .seconds(4))
    }
    @Test func orphanCleanupOnlyRemovesUnreferencedManagedCopies() async throws {
        let root = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString)
        try FileManager.default.createDirectory(at: root, withIntermediateDirectories: true)
        defer { try? FileManager.default.removeItem(at: root) }
        let orphan = root.appendingPathComponent(UUID().uuidString + ".sealed")
        let unrelated = root.appendingPathComponent("user.sealed")
        try Data("synthetic".utf8).write(to: orphan)
        try Data("keep".utf8).write(to: unrelated)
        let repository = try PlaylistRepository(directory: root, keyData: Data(repeating: 6, count: 32))
        #expect(!FileManager.default.fileExists(atPath: orphan.path))
        #expect(FileManager.default.fileExists(atPath: unrelated.path))
        // A retried removal must clean up an orphan even when its metadata is absent.
        let id = UUID(); let retry = root.appendingPathComponent(id.uuidString + ".sealed")
        try Data("synthetic".utf8).write(to: retry)
        try await repository.remove(id)
        #expect(!FileManager.default.fileExists(atPath: retry.path))
        #expect(FileManager.default.fileExists(atPath: unrelated.path))
    }
    @Test func sourceLimitsAndCancellationAreSafe() async throws {
        let oversized = Data(repeating: 0x20, count: M3UParser.maximumBytes + 1)
        #expect(throws: TelePilotError.self) { try M3UParser.parse(oversized, sourceID: source, baseURL: base) }
        do {
            _ = try await HTTPDataLoader.load(URL(string: "file:///tmp/synthetic-secret")!)
            Issue.record("A file URL must not be accepted by the HTTP loader")
        } catch {
            #expect(error is TelePilotError)
            #expect(!error.localizedDescription.contains("synthetic-secret"))
        }
        let task = Task {
            while !Task.isCancelled { await Task.yield() }
            return try M3UParser.parse(Data("https://example.invalid/live".utf8), sourceID: source, baseURL: base)
        }
        task.cancel()
        do { _ = try await task.value; Issue.record("Cancelled parsing must throw") }
        catch { #expect(error is CancellationError) }
    }
    @Test func catchupHeaderDefaultsAndExplicitOptOut() throws {
        let text = """
        #EXTM3U catchup="append" catchup-days="7" catchup-source="?utc={utc}"
        #EXTINF:-1 catchup="" catchup-days="3",Inherited
        https://example.invalid/one
        #EXTINF:-1 catchup="off",Disabled
        https://example.invalid/two
        """
        let playlist = try M3UParser.parse(Data(text.utf8), sourceID: source, baseURL: base)
        #expect(playlist.channels[0].attributes["catchup"] == "append")
        #expect(playlist.channels[0].attributes["catchup-days"] == "3")
        #expect(playlist.channels[0].attributes["catchup-source"] == "?utc={utc}")
        #expect(playlist.channels[1].attributes["catchup"] == "off")
    }
    @Test func catchupChannelAliasesOverrideHeaderDefaults() throws {
        let text = """
        #EXTM3U catchup="append" catchup-source="?utc={utc}" catchup-days="5" catchup-time="604800" timeshift="7" tvg-rec="7"
        #EXTINF:-1 catchup-type="0",Disabled mode
        https://example.invalid/disabled
        #EXTINF:-1 catchup-type="shift",Changed mode
        https://example.invalid/shift
        #EXTINF:-1 catchup-type=" ",Blank mode
        https://example.invalid/inherited
        #EXTINF:-1 catchup-type="APPEND" catchup-time="43200",Different window
        https://example.invalid/short
        #EXTINF:-1 tvg-rec="1",Archive capability
        https://example.invalid/flag
        #EXTINF:-1 catchup-enable="off",Disabled flag
        https://example.invalid/off
        """
        let playlist = try M3UParser.parse(Data(text.utf8), sourceID: source, baseURL: base)
        let byName = Dictionary(uniqueKeysWithValues: playlist.channels.map { ($0.name, $0) })
        let disabled = try #require(byName["Disabled mode"])
        let shifted = try #require(byName["Changed mode"])
        let blank = try #require(byName["Blank mode"])
        let short = try #require(byName["Different window"])
        let flag = try #require(byName["Archive capability"])
        let off = try #require(byName["Disabled flag"])

        #expect(disabled.attributes["catchup"] == nil)
        #expect(disabled.attributes["catchup-source"] == nil)
        #expect(!CatchUp.availability(channel: disabled).supported)
        #expect(shifted.attributes["catchup-source"] == nil)
        #expect(CatchUp.availability(channel: shifted).supported)
        #expect(CatchUp.availability(channel: blank).days == 5)
        #expect(short.attributes["catchup-days"] == nil)
        #expect(short.attributes["timeshift"] == nil)
        #expect(short.attributes["tvg-rec"] == nil)
        #expect(short.attributes["catchup-source"] == "?utc={utc}")
        #expect(CatchUp.availability(channel: short).days == 0.5)
        #expect(CatchUp.availability(channel: flag).days == 5)
        #expect(off.attributes["catchup-days"] == nil)
        #expect(off.attributes["catchup-time"] == nil)
        #expect(!CatchUp.availability(channel: off).supported)
    }
    private func compress(_ data: Data) throws -> Data {
        var stream = z_stream()
        #expect(deflateInit2_(&stream, Z_DEFAULT_COMPRESSION, Z_DEFLATED, 15 + 16, 8, Z_DEFAULT_STRATEGY, ZLIB_VERSION, Int32(MemoryLayout<z_stream>.size)) == Z_OK)
        defer { deflateEnd(&stream) }
        return try data.withUnsafeBytes { input in
            stream.next_in = UnsafeMutablePointer<Bytef>(mutating: input.bindMemory(to: Bytef.self).baseAddress); stream.avail_in = uInt(data.count)
            var output = [UInt8](repeating: 0, count: data.count + 256)
            let count = try output.withUnsafeMutableBytes { bytes -> Int in
                stream.next_out = bytes.bindMemory(to: Bytef.self).baseAddress; stream.avail_out = uInt(bytes.count)
                guard deflate(&stream, Z_FINISH) == Z_STREAM_END else { throw TelePilotError.invalidGuide }
                return bytes.count - Int(stream.avail_out)
            }
            return Data(output.prefix(count))
        }
    }
}
