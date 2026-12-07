import Foundation
import Testing
@testable import TelePilotRecording

struct RecordingAudioTrackTests {
    @Test func parsesOnlyUniqueAudioStreamsFromTheInput() throws {
        let tracks = RecordingAudioTrack.parse("""
        Input #0, hls, from 'https://example.invalid/master.m3u8':
          Program 0
          Stream #0:0[0x0](pol): Audio: aac (LC), 48000 Hz, stereo, fltp
              Metadata:
                comment         : Narrator
          Stream #0:1[0x1](eng): Audio: aac (LC), 44100 Hz, mono, fltp
              Metadata:
                title           : English
          Stream #0:2: Video: h264, yuv420p, 1280x720
          Program 1
          Stream #0:0[0x0](pol): Audio: aac (LC), 48000 Hz, stereo, fltp
          Stream #0:1[0x1](eng): Audio: aac (LC), 44100 Hz, mono, fltp
          Stream #0:3: Video: h264, yuv420p, 1920x1080
        Output #0, mpegts, to 'ignored.ts':
          Stream #0:4: Audio: aac, 48000 Hz, mono, fltp
        """)
        #expect(tracks.map(\.language) == ["pol", "eng"])
        #expect(tracks.map(\.title) == ["Narrator", "English"])
        #expect(tracks.map(\.map) == ["0:a:0", "0:a:1"])

        let reordered = RecordingAudioTrack.parse("""
        Input #0, hls, from 'https://example.invalid/master.m3u8':
          Stream #0:0[0x0](eng): Audio: aac (LC), 44100 Hz, mono, fltp
              Metadata:
                title           : English
          Stream #0:1[0x1](pol): Audio: aac (LC), 48000 Hz, stereo, fltp
              Metadata:
                comment         : Narrator
        """)
        let selected = try #require(tracks.last)
        #expect(try selected.resolve(in: reordered).map == "0:a:0")
        #expect(throws: RecordingError.self) { try selected.resolve(in: Array(reordered.dropFirst())) }
    }

    @Test func oldRecordingRequestsDecodeWithTheirDefaultAudioTrack() throws {
        let legacy = Data("""
        {
          "streamURL":"http://example.invalid/live", "channelName":"TV", "directory":"file:///tmp/",
          "mode":{"audio":{"_0":"m4a"}}, "bitrate":192, "filenameTemplate":"{channel}"
        }
        """.utf8)
        let request = try JSONDecoder().decode(RecordingRequest.self, from: legacy)
        #expect(request.audioTrack == nil)
        #expect(request.arguments(output: URL(fileURLWithPath: "/tmp/audio.m4a")).contains("0:a:0"))
    }

    @Test func equivalentTracksCanBeChosenByPositionWhileTheListingIsStable() throws {
        let trackLines = """
        Input #0, hls, from 'https://example.invalid/master.m3u8':
          Stream #0:1(eng): Audio: aac, 48000 Hz, stereo, fltp
          Stream #0:2(eng): Audio: aac, 48000 Hz, stereo, fltp
        """
        let tracks = RecordingAudioTrack.parse(trackLines)
        let chosen = try #require(tracks.last)
        #expect(try chosen.resolve(in: tracks).map == "0:a:1")
        #expect(throws: RecordingError.self) { try chosen.resolve(in: Array(tracks.dropFirst())) }
    }

    @Test(.enabled(if: ProcessInfo.processInfo.environment["TELEPILOT_RUN_SYSTEM_INTEGRATION"] == "1"))
    func recordsAllOriginalAudioInOneTSAndExportsOnlyTheSelectedTrack() async throws {
        let ffmpeg = try #require(Recorder.locateFFmpeg())
        let root = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString)
        try FileManager.default.createDirectory(at: root, withIntermediateDirectories: true)
        defer { try? FileManager.default.removeItem(at: root) }
        let source = root.appendingPathComponent("source.ts")
        let recordings = root.appendingPathComponent("recordings")
        let generate = try ProcessSession(executable: ffmpeg, arguments: ["-hide_banner", "-loglevel", "error",
            "-f", "lavfi", "-i", "testsrc2=size=128x72:rate=25", "-f", "lavfi", "-i", "sine=frequency=440:sample_rate=48000",
            "-f", "lavfi", "-i", "sine=frequency=880:sample_rate=44100,aformat=channel_layouts=stereo",
            "-t", "1.5", "-map", "0:v", "-map", "1:a", "-map", "2:a", "-c:v", "mpeg2video", "-c:a", "aac",
            "-metadata:s:a:0", "language=pol", "-metadata:s:a:1", "language=eng", "-streamid", "1:450", "-streamid", "2:300",
            "-f", "mpegts", source.path])
        defer { generate.close() }
        try await generate.wait(timeout: 10)
        try #require(generate.process.terminationStatus == 0)

        let tracks = try await Recorder.audioTracks(in: source, ffmpegPath: ffmpeg.path)
        #expect(tracks.map(\.language) == ["pol", "eng"])
        #expect(tracks.map(\.packetID) == [450, 300])
        let chosen = try #require(tracks.last)
        let recorder = Recorder()
        let ts = try await recorder.start(RecordingRequest(streamURL: source, channelName: "TV", programmeTitle: nil,
            directory: recordings, mode: .video), ffmpegPath: ffmpeg.path)
        try await recorder.waitUntilFinished()
        #expect(try FileManager.default.contentsOfDirectory(atPath: recordings.path) == [ts.lastPathComponent])
        let savedTracks = try await Recorder.audioTracks(in: ts, ffmpegPath: ffmpeg.path)
        #expect(savedTracks.map(\.language) == ["pol", "eng"])

        let audio = try await recorder.start(RecordingRequest(streamURL: source, channelName: "TV", programmeTitle: nil,
            directory: recordings, mode: .audio(.m4a), audioTrack: chosen), ffmpegPath: ffmpeg.path)
        try await recorder.waitUntilFinished()
        let exportedTracks = try await Recorder.audioTracks(in: audio, ffmpegPath: ffmpeg.path)
        #expect(exportedTracks.map(\.language) == ["eng"])
        #expect(exportedTracks.map(\.channelLayout) == ["stereo"])
    }
}
