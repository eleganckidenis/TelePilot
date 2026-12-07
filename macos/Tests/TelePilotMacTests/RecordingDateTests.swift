import Foundation
import Testing
import TelePilotCore
@testable import TelePilotMac

@MainActor struct RecordingDateTests {
    private let now = Date(timeIntervalSince1970: 1_800_000_000)

    private func programme(_ start: TimeInterval, end: TimeInterval? = nil, channel: String = "one") -> Programme {
        Programme(id: "\(channel)-\(start)", channelID: channel, start: now.addingTimeInterval(start),
                  end: end.map { now.addingTimeInterval($0) }, title: "Programme")
    }

    @Test func missingStopUsesTheNextProgrammeOnTheSameChannel() throws {
        let current = programme(-60)
        let guide = TVGuide(programmes: [current, programme(45, channel: "two"), programme(600)])
        let dates = try #require(MainController.proposedRecordingDates(for: current, guide: guide, now: now))
        #expect(dates.end == now.addingTimeInterval(600))
        #expect(dates.start > now.addingTimeInterval(12))
        #expect(dates.start < dates.end)
    }

    @Test func anExpiredProgrammeCannotBecomeANewRecording() {
        for item in [programme(-86400), programme(-60, end: -1), programme(-60, end: 8)] {
            let guide = TVGuide(programmes: [item])
            #expect(MainController.proposedRecordingDates(for: item, guide: guide, now: now) == nil)
        }
        let older = programme(-120)
        let guide = TVGuide(programmes: [older, programme(-10)])
        #expect(MainController.proposedRecordingDates(for: older, guide: guide, now: now) == nil)
    }

    @Test func futureProgrammeTimesAndManualDefaultsArePreserved() throws {
        let future = programme(600, end: 1800)
        let guide = TVGuide(programmes: [future])
        let dates = try #require(MainController.proposedRecordingDates(for: future, guide: guide, now: now))
        #expect(dates.start == future.start)
        #expect(dates.end == future.end)
        let manual = try #require(MainController.proposedRecordingDates(for: nil, guide: guide, now: now))
        #expect(manual.start == now.addingTimeInterval(60))
        #expect(manual.end.timeIntervalSince(manual.start) == 3600)
    }
}
