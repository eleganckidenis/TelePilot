import Foundation

public struct RecordingAudioTrack: Codable, Equatable, Sendable {
    public let ordinal: Int
    let inputIndex: Int
    let packetID: Int?
    public let language: String?
    public let title: String?
    public let codec: String
    public let channelLayout: String?
    private let equivalentIndices: [Int]?

    private var identity: Identity {
        Identity(language: language, title: title, codec: codec, layout: channelLayout)
    }

    var map: String {
        if let packetID { return "0:a:i:0x\(String(packetID, radix: 16))" }
        return "0:a:\(ordinal)"
    }

    func resolve(in tracks: [Self]) throws -> Self {
        if let packetID {
            let matches = tracks.filter { $0.packetID == packetID }
            if matches.count == 1, let track = matches.first,
               language == nil || language == track.language,
               title == nil || title == track.title { return track }
        } else {
            let matches = tracks.filter { $0.identity == identity }
            // If tracks have identical descriptions, their positions distinguish
            // them only while the matching indices stay the same.
            if let equivalentIndices {
                if matches.map(\.inputIndex) == equivalentIndices,
                   let track = matches.first(where: { $0.inputIndex == inputIndex }) { return track }
            } else if matches.count == 1, let track = matches.first {
                return track
            }
        }
        throw RecordingError.audioTrackUnavailable
    }

    static func parse(_ diagnostics: String) -> [Self] {
        let streamLine = #/^Stream #0:(\d+)(?:\[0x([\da-fA-F]+)\])?(?:\(([\w-]+)\))?: Audio:\s+([^,\s]+)(.*)$/#
        var isInput = false
        var usesPacketIDs = false
        var currentIndex: Int?
        var streams: [Int: Stream] = [:]

        for rawLine in diagnostics.split(whereSeparator: \.isNewline) {
            let line = rawLine.trimmingCharacters(in: .whitespaces)
            if line.hasPrefix("Input #") {
                isInput = line.hasPrefix("Input #0,")
                usesPacketIDs = line.hasPrefix("Input #0, mpegts,")
                currentIndex = nil
                continue
            }
            if line.hasPrefix("Output #") || line.hasPrefix("Stream mapping:") { break }
            guard isInput else { continue }
            if let match = line.wholeMatch(of: streamLine), let index = Int(match.1) {
                currentIndex = index
                guard streams[index] == nil else { continue }
                let id = usesPacketIDs ? match.2.flatMap { Int($0, radix: 16) } : nil
                let fields = match.5.split(separator: ",").map { $0.trimmingCharacters(in: .whitespaces) }
                let rate = fields.firstIndex { $0.hasSuffix(" Hz") }
                let layout = rate.flatMap { fields.indices.contains($0 + 1) ? fields[$0 + 1] : nil }
                streams[index] = Stream(packetID: id, language: match.3.map { $0.lowercased() },
                                        codec: match.4.lowercased(), layout: layout)
            } else if line.hasPrefix("Stream #") || line.hasPrefix("Program ") {
                currentIndex = nil
            } else if let index = currentIndex {
                let fields = line.split(separator: ":", maxSplits: 1)
                guard fields.count == 2, let value = readableMetadata(fields[1]) else { continue }
                switch fields[0].trimmingCharacters(in: .whitespaces).lowercased() {
                case "title": streams[index]?.title = value
                case "comment": streams[index]?.comment = value
                default: break
                }
            }
        }

        let ordered = streams.sorted { $0.key < $1.key }
        let byIdentity = Dictionary(grouping: ordered, by: { $0.value.identity })
        return ordered.enumerated().map { ordinal, entry in
            let (index, stream) = entry
            let equivalent = byIdentity[stream.identity]?.map(\.key) ?? []
            return Self(ordinal: ordinal, inputIndex: index, packetID: stream.packetID, language: stream.language,
                        title: stream.title ?? stream.comment, codec: stream.codec, channelLayout: stream.layout,
                        equivalentIndices: equivalent.count > 1 ? equivalent : nil)
        }
    }

    private static func readableMetadata(_ field: Substring) -> String? {
        let value = String(field.unicodeScalars.filter { !CharacterSet.controlCharacters.contains($0) })
            .trimmingCharacters(in: .whitespaces)
        return value.isEmpty ? nil : String(value.prefix(100))
    }

    private struct Stream {
        let packetID: Int?
        let language: String?
        let codec: String
        let layout: String?
        var title: String?
        var comment: String?
        var identity: Identity { Identity(language: language, title: title ?? comment, codec: codec, layout: layout) }
    }

    private struct Identity: Hashable {
        let language: String?
        let title: String?
        let codec: String
        let layout: String?
    }
}

extension Recorder {
    public static func audioTracks(in url: URL, ffmpegPath: String? = nil) async throws -> [RecordingAudioTrack] {
        guard RecordingRequest.supports(url) else { throw RecordingError.invalidRequest }
        guard let executable = locateFFmpeg(preferred: ffmpegPath) else { throw RecordingError.ffmpegMissing }
        return try await probeAudioTracks(in: url, using: executable)
    }

    static func probeAudioTracks(in url: URL, using executable: URL) async throws -> [RecordingAudioTrack] {
        let source = url.isFileURL ? url.path : url.absoluteString
        // FFmpeg describes its input on stderr and exits because no output was requested.
        let task = try ProcessSession(executable: executable, arguments: ["-hide_banner", "-nostdin", "-loglevel", "info",
            "-rw_timeout", "10000000", "-i", source], captureError: true)
        defer { task.close() }
        try await task.wait(timeout: 12, gracefullyOnCancellation: false)
        let tracks = try await RecordingAudioTrack.parse(task.errorText())
        guard !tracks.isEmpty else { throw RecordingError.noAudioTracks }
        return tracks
    }
}
