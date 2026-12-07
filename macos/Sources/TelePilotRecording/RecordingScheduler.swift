import Foundation
import Security
import Darwin

public enum ScheduledRecordingFailure: String, Codable, Sendable, Error {
    case expired, endedEarly, recording, cleanup, audioTrackUnavailable
}

public struct ScheduledRecording: Codable, Identifiable, Sendable {
    public let id: UUID
    public let channelName: String
    public let start: Date
    public let end: Date
    public let mode: RecordingMode
    // Only the display number is public. The original selector stays in the Keychain.
    public let audioTrackNumber: Int?
    public let failure: ScheduledRecordingFailure?
    public init(id: UUID = UUID(), channelName: String, start: Date, end: Date, mode: RecordingMode = .video,
                audioTrackNumber: Int? = nil, failure: ScheduledRecordingFailure? = nil) {
        self.id = id; self.channelName = channelName; self.start = start; self.end = end; self.mode = mode
        self.audioTrackNumber = audioTrackNumber; self.failure = failure
    }
}

protocol ScheduleSecrets: Sendable {
    func save(_ data: Data, id: UUID) throws
    func load(id: UUID) throws -> Data
    func delete(id: UUID) throws
}
struct KeychainScheduleSecrets: ScheduleSecrets {
    private func query(_ id: UUID) -> [String: Any] {
        [kSecClass as String: kSecClassGenericPassword, kSecAttrService as String: "pl.telepilot.native.recording",
         kSecAttrAccount as String: id.uuidString]
    }
    func save(_ data: Data, id: UUID) throws {
        var item = query(id); item[kSecValueData as String] = data
        item[kSecAttrAccessible as String] = kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly
        let status = SecItemAdd(item as CFDictionary, nil)
        guard status == errSecSuccess else { throw RecordingError.keychain(status) }
    }
    func load(id: UUID) throws -> Data {
        var item = query(id); item[kSecReturnData as String] = true; item[kSecMatchLimit as String] = kSecMatchLimitOne
        var result: CFTypeRef?
        let status = SecItemCopyMatching(item as CFDictionary, &result)
        guard status == errSecSuccess, let data = result as? Data else { throw RecordingError.keychain(status) }
        return data
    }
    func delete(id: UUID) throws {
        let status = SecItemDelete(query(id) as CFDictionary)
        guard status == errSecSuccess || status == errSecItemNotFound else { throw RecordingError.keychain(status) }
    }
}

protocol LaunchAgentControl: Sendable {
    func register(plist: URL) async throws
    func unregister(id: UUID) async throws
}
struct SystemLaunchAgentControl: LaunchAgentControl {
    static func label(_ id: UUID) -> String { "pl.telepilot.native.recording.\(id.uuidString)" }
    func register(plist: URL) async throws {
        try await command(["bootstrap", "gui/\(getuid())", plist.path], ignoreFailure: false)
    }
    func unregister(id: UUID) async throws {
        try await command(["bootout", "gui/\(getuid())/\(Self.label(id))"], ignoreFailure: true)
    }
    private func command(_ arguments: [String], ignoreFailure: Bool) async throws {
        let task = try ProcessSession(executable: URL(fileURLWithPath: "/bin/launchctl"), arguments: arguments)
        defer { task.close() }
        try await task.wait(timeout: 10)
        let status = task.process.terminationStatus
        // launchctl reports an absent job as ESRCH (3) or its legacy 113 status.
        // Permission, I/O and other failures must remain visible to the caller.
        if status != 0 && !(ignoreFailure && [Int32(3), Int32(113)].contains(status)) {
            throw RecordingError.schedulerFailed
        }
    }
}

public actor RecordingScheduler {
    private struct Payload: Codable { let request: RecordingRequest; let ffmpegPath: String? }
    private let directory: URL
    private let executableURL: URL
    private let agentsDirectory: URL
    private let secrets: any ScheduleSecrets
    private let control: any LaunchAgentControl
    private var running: [UUID: Recorder] = [:]
    private var busy: Set<UUID> = []
    public init(directory: URL, executableURL: URL) throws {
        guard directory.isFileURL, executableURL.isFileURL else { throw RecordingError.invalidRequest }
        self.directory = directory; self.executableURL = executableURL
        agentsDirectory = FileManager.default.homeDirectoryForCurrentUser.appendingPathComponent("Library/LaunchAgents")
        secrets = KeychainScheduleSecrets(); control = SystemLaunchAgentControl()
        try Self.prepare(directory)
    }
    init(directory: URL, executableURL: URL, agentsDirectory: URL, secrets: any ScheduleSecrets, control: any LaunchAgentControl) throws {
        self.directory = directory; self.executableURL = executableURL; self.agentsDirectory = agentsDirectory
        self.secrets = secrets; self.control = control
        try Self.prepare(directory)
    }
    private static func prepare(_ directory: URL) throws {
        try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true, attributes: [.posixPermissions: 0o700])
    }
    private func metadataURL(_ id: UUID) -> URL { directory.appendingPathComponent(id.uuidString + ".json") }
    private func plistURL(_ id: UUID) -> URL { agentsDirectory.appendingPathComponent(SystemLaunchAgentControl.label(id) + ".plist") }
    public func list() throws -> [ScheduledRecording] {
        try FileManager.default.contentsOfDirectory(at: directory, includingPropertiesForKeys: nil)
            .filter { $0.pathExtension == "json" && UUID(uuidString: $0.deletingPathExtension().lastPathComponent) != nil }
            .compactMap { url -> ScheduledRecording? in
                // One damaged or concurrently removed job must not hide the other jobs.
                guard let item = try? JSONDecoder().decode(ScheduledRecording.self, from: Data(contentsOf: url)),
                      item.id == UUID(uuidString: url.deletingPathExtension().lastPathComponent) else { return nil }
                return item
            }
            .sorted { $0.start < $1.start }
    }
    static func launchAgentData(_ recording: ScheduledRecording, executableURL: URL) throws -> Data {
        let components = Calendar(identifier: .gregorian).dateComponents([.month, .day, .hour, .minute], from: recording.start)
        let plist: [String: Any] = [
            "Label": SystemLaunchAgentControl.label(recording.id),
            "ProgramArguments": [executableURL.path, "--record", recording.id.uuidString],
            "StartCalendarInterval": ["Month": components.month!, "Day": components.day!, "Hour": components.hour!, "Minute": components.minute!],
            // Bootstrap can cross a minute boundary. A near-term runner waits for
            // the exact start and keeps its exclusive claim across both triggers.
            "RunAtLoad": recording.start.timeIntervalSinceNow <= 60,
            "KeepAlive": false, "ProcessType": "Background",
            "StandardOutPath": "/dev/null", "StandardErrorPath": "/dev/null"
        ]
        return try PropertyListSerialization.data(fromPropertyList: plist, format: .xml, options: 0)
    }
    public func schedule(_ request: RecordingRequest, start: Date, end: Date, ffmpegPath: String? = nil) async throws -> ScheduledRecording {
        try request.validate()
        guard start.timeIntervalSince1970.isFinite, end.timeIntervalSince1970.isFinite, start > Date(), end > start else { throw RecordingError.invalidSchedule }
        let item = ScheduledRecording(channelName: request.channelName, start: start, end: end, mode: request.mode,
                                      audioTrackNumber: request.audioTrack.map { $0.ordinal + 1 })
        busy.insert(item.id); defer { busy.remove(item.id) }
        try secrets.save(JSONEncoder().encode(Payload(request: request, ffmpegPath: ffmpegPath)), id: item.id)
        do {
            try persist(item)
            try FileManager.default.createDirectory(at: agentsDirectory, withIntermediateDirectories: true)
            try Self.launchAgentData(item, executableURL: executableURL).write(to: plistURL(item.id), options: .atomic)
            try FileManager.default.setAttributes([.posixPermissions: 0o600], ofItemAtPath: plistURL(item.id).path)
            try await control.register(plist: plistURL(item.id))
            return item
        } catch {
            try? await remove(item.id)
            throw error
        }
    }
    public func cancel(_ id: UUID) async throws {
        guard !busy.contains(id) else { throw RecordingError.alreadyRecording }
        busy.insert(id); defer { busy.remove(id) }
        if let recorder = running[id] { _ = try? await recorder.stop(); running[id] = nil }
        try await remove(id)
    }
    private func persist(_ item: ScheduledRecording) throws {
        let url = metadataURL(item.id)
        try JSONEncoder().encode(item).write(to: url, options: [.atomic, .completeFileProtectionUnlessOpen])
        try FileManager.default.setAttributes([.posixPermissions: 0o600], ofItemAtPath: url.path)
    }

    // The GUI and launchd use separate processes. Serialize just the transition to
    // a non-runnable row, never Keychain access, FFmpeg, or a launchctl invocation.
    private func retire(_ id: UUID, failure: ScheduledRecordingFailure?, runner: Bool) throws -> Bool {
        let lock = Darwin.open(directory.path, O_RDONLY | O_DIRECTORY | O_CLOEXEC)
        guard lock >= 0 else { throw RecordingError.schedulerFailed }
        defer { Darwin.close(lock) }
        guard flock(lock, LOCK_EX) == 0 else { throw RecordingError.schedulerFailed }
        let url = metadataURL(id)
        guard FileManager.default.fileExists(atPath: url.path) else { return !runner }
        let item = try JSONDecoder().decode(ScheduledRecording.self, from: Data(contentsOf: url))
        guard item.id == id else { throw RecordingError.scheduleMissing }
        // A cancelling GUI owns cleanup and must never have its row resurrected.
        if runner && item.failure != nil { return false }
        try persist(ScheduledRecording(id: id, channelName: item.channelName, start: item.start, end: item.end,
                                       mode: item.mode, audioTrackNumber: item.audioTrackNumber, failure: failure ?? .cleanup))
        return true
    }

    private func remove(_ id: UUID, failure: ScheduledRecordingFailure? = nil, runner: Bool = false) async throws {
        var firstError: (any Error)?
        do {
            guard try retire(id, failure: failure, runner: runner) else { return }
        } catch {
            // A full disk may prevent writing a failure marker. Still revoke
            // the secret and launch agent so a failed job cannot run again.
            firstError = error
        }
        do { try secrets.delete(id: id) } catch { if firstError == nil { firstError = error } }
        let plist = plistURL(id)
        do { if FileManager.default.fileExists(atPath: plist.path) { try FileManager.default.removeItem(at: plist) } }
        catch { if firstError == nil { firstError = error } }
        // Booting out our own agent delivers SIGTERM. Finish cleanup even when
        // the headless entry point cancels the parent task in response.
        do { try await Task.detached { [control] in try await control.unregister(id: id) }.value }
        catch { if firstError == nil { firstError = error } }
        if let firstError { throw firstError }
        if failure == nil {
            let url = metadataURL(id)
            if FileManager.default.fileExists(atPath: url.path) { try FileManager.default.removeItem(at: url) }
        }
    }

    private static func checkClaim(_ descriptor: Int32) throws {
        try Task.checkCancellation()
        var info = stat()
        // An atomic replacement by cancel() invalidates the old descriptor.
        guard fstat(descriptor, &info) == 0, info.st_nlink > 0 else { throw CancellationError() }
    }

    public func run(_ id: UUID) async throws {
        guard !busy.contains(id), running[id] == nil else { throw RecordingError.alreadyRecording }
        let url = metadataURL(id)
        let claim = Darwin.open(url.path, O_RDONLY | O_NOFOLLOW | O_CLOEXEC)
        guard claim >= 0 else { throw RecordingError.scheduleMissing }
        defer { Darwin.close(claim) }
        guard flock(claim, LOCK_EX | LOCK_NB) == 0 else { throw RecordingError.alreadyRecording }
        let item = try JSONDecoder().decode(ScheduledRecording.self, from: Data(contentsOf: url))
        guard item.id == id, item.failure == nil else { throw RecordingError.scheduleMissing }
        let recorder = Recorder(); running[id] = recorder
        defer { running[id] = nil }
        do {
            guard item.end > Date(), item.end > item.start else { throw RecordingError.invalidSchedule }
            // launchd calendar precision is one minute. Never begin before the requested second.
            while Date() < item.start {
                try Self.checkClaim(claim)
                try await Task.sleep(for: .milliseconds(100))
            }
            try Self.checkClaim(claim)
            let payload = try JSONDecoder().decode(Payload.self, from: secrets.load(id: id))
            let original = payload.request
            let end = min(item.end, original.duration.map { Date().addingTimeInterval($0) } ?? item.end)
            guard end > Date() else { throw RecordingError.invalidSchedule }
            // A buffered HLS source can deliver minutes of media in seconds.
            // Live recordings stop at the scheduled wall time, not at a media timestamp.
            let request = RecordingRequest(streamURL: original.streamURL, channelName: original.channelName,
                programmeTitle: original.programmeTitle, directory: original.directory, mode: original.mode,
                bitrate: original.bitrate, duration: original.streamURL.isFileURL ? end.timeIntervalSinceNow : nil,
                filenameTemplate: original.filenameTemplate, audioTrack: original.audioTrack)
            try await withThrowingTaskGroup(of: Void.self) { group in
                group.addTask {
                    try Self.checkClaim(claim)
                    _ = try await recorder.start(request, ffmpegPath: payload.ffmpegPath)
                    try await recorder.waitUntilFinished()
                    if !original.streamURL.isFileURL && Date() < end { throw ScheduledRecordingFailure.endedEarly }
                }
                group.addTask {
                    while end > Date() {
                        try Self.checkClaim(claim)
                        try await Task.sleep(for: .seconds(min(0.25, max(0, end.timeIntervalSinceNow))))
                    }
                    try Self.checkClaim(claim)
                    guard try await recorder.stop() else { throw RecordingError.invalidSchedule }
                }
                _ = try await group.next()
                group.cancelAll()
            }
        } catch {
            _ = try? await recorder.stop()
            let failure: ScheduledRecordingFailure
            switch error {
            case RecordingError.invalidSchedule: failure = .expired
            case ScheduledRecordingFailure.endedEarly: failure = .endedEarly
            case RecordingError.noAudioTracks, RecordingError.audioTrackUnavailable: failure = .audioTrackUnavailable
            default: failure = .recording
            }
            try? await remove(id, failure: failure, runner: true)
            throw error
        }
        try await remove(id, runner: true)
    }
}
