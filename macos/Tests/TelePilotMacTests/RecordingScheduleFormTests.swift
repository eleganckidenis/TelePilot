import AppKit
import Testing
@testable import TelePilotMac
@testable import TelePilotRecording

struct RecordingScheduleFormTests {
    @MainActor
    @Test(.enabled(if: ProcessInfo.processInfo.environment["TELEPILOT_RUN_APPKIT_INTEGRATION"] == "1"))
    func audioTrackIsReachableInTheSheetAndRequiredForConfirmation() async throws {
        await NativePlaybackTestGate.shared.acquire()
        defer { Task { await NativePlaybackTestGate.shared.release() } }
        let tracks = RecordingAudioTrack.parse("""
        Input #0, mpegts, from 'https://example.invalid/channel':
          Stream #0:1[0x101](pol): Audio: aac, 48000 Hz, stereo, fltp
          Stream #0:2[0x102](eng): Audio: aac, 44100 Hz, mono, fltp
        """)
        let form = RecordingScheduleForm(channelName: "TelePilot Fixture", startDate: Date().addingTimeInterval(60),
                                         endDate: Date().addingTimeInterval(600), audioFormat: .m4a) { tracks }
        let parent = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 650, height: 480),
                              styleMask: [.titled, .closable], backing: .buffered, defer: false)
        parent.isReleasedWhenClosed = false
        parent.makeKeyAndOrderFront(nil)
        let presented = Task { await form.run(in: parent) }
        defer {
            if let sheet = parent.attachedSheet { parent.endSheet(sheet, returnCode: .alertSecondButtonReturn) }
            parent.orderOut(nil)
        }
        for _ in 0..<50 where parent.attachedSheet == nil { try await Task.sleep(for: .milliseconds(20)) }
        let sheet = try #require(parent.attachedSheet)
        let confirm = try #require(form.alert.buttons.first)
        let cancel = try #require(form.alert.buttons.last)
        #expect(form.track.isHiddenOrHasHiddenAncestor)
        #expect(form.mode.nextKeyView === cancel)
        #expect(cancel.nextKeyView === confirm)
        #expect(confirm.isEnabled)

        form.mode.selectItem(at: 1)
        form.modeChanged()
        for _ in 0..<50 where !form.track.isEnabled { try await Task.sleep(for: .milliseconds(20)) }
        #expect(form.track.accessibilityLabel() == l("Ścieżka audio", "Audio track"))
        #expect(!form.track.isHiddenOrHasHiddenAncestor)
        #expect(form.track.numberOfItems == 3)
        #expect(form.mode.nextKeyView === form.track)
        #expect(form.track.nextKeyView === form.reload)
        #expect(form.reload.nextKeyView === cancel)
        #expect(!confirm.isEnabled)

        form.track.selectItem(at: 2)
        let action = try #require(form.track.action)
        #expect(NSApp.sendAction(action, to: form.track.target, from: form.track))
        #expect(confirm.isEnabled)
        #expect(form.reload.nextKeyView === cancel)
        #expect(cancel.nextKeyView === confirm)
        #expect(confirm.nextKeyView === form.start)
        #expect(form.selectedAudioTrack?.language == "eng")
        parent.endSheet(sheet, returnCode: .alertFirstButtonReturn)
        #expect(await presented.value)
    }
}
