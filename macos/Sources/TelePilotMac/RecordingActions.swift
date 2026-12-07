import AppKit
import TelePilotCore
import TelePilotRecording

extension MainController {
    var recordingActions: [(String, Selector)] { [
        (l("Nagraj wideo w formacie TS", "Record TS Video"), #selector(recordVideo)), (l("Nagraj audio", "Record Audio"), #selector(recordAudio)),
        (l("Zatrzymaj nagrywanie", "Stop Recording"), #selector(stopRecording)), (l("Zaplanuj nagrywanie…", "Schedule Recording…"), #selector(scheduleSelected)),
        (l("Zaplanowane nagrania…", "Scheduled Recordings…"), #selector(showJobs))
    ] }
    func request(for channel: Channel, mode: RecordingMode, programmeTitle: String?, url: URL? = nil,
                 audioTrack: RecordingAudioTrack? = nil) -> RecordingRequest {
        RecordingRequest(streamURL: url ?? channel.streamURL, channelName: channel.name, programmeTitle: programmeTitle,
                         directory: URL(fileURLWithPath: preferences.recordingsDirectory), mode: mode,
                         bitrate: preferences.bitrate, filenameTemplate: preferences.filenameTemplate, audioTrack: audioTrack)
    }
    @objc func recordVideo() { startRecording(mode: .video) }
    @objc func recordAudio() { startRecording(mode: .audio(preferences.audioFormat)) }
    func startRecording(mode: RecordingMode) {
        guard let channel = activeChannel else { setStatus(l("Najpierw wybierz kanał.", "Select a channel first.")); return }
        let title = archiveProgramme?.title ?? guide(for: channel).current(for: channel)?.title
        let request = request(for: channel, mode: mode, programmeTitle: title, url: playing == nil ? nil : playingURL)
        Task {
            guard !terminating else { return }
            do { recordingURL = try await recorder.start(request, ffmpegPath: preferences.ffmpegPath.isEmpty ? nil : preferences.ffmpegPath)
                recordingActive = true; recordingLabel.stringValue = l("Nagrywanie: \(channel.name)", "Recording: \(channel.name)"); setStatus(l("Rozpoczęto nagrywanie: \(channel.name).", "Recording started: \(channel.name)."))
            } catch is CancellationError {
                // Stop already owns the outcome of this recording.
            } catch { alert(l("Nie rozpoczęto nagrywania", "Could Not Start Recording"), recordingErrorMessage(error), window: window) }
        }
    }
    @objc func stopRecording() {
        Task {
            do {
                guard try await recorder.stop() else { return }
                recordingActive = false
                recordingLabel.stringValue = l("Nagranie zapisane.", "Recording saved.")
                setStatus(l("Zakończono nagrywanie.", "Recording finished."))
            } catch {
                recordingActive = false
                recordingLabel.stringValue = l("Nagrywanie przerwane błędem.", "Recording interrupted by an error.")
                alert(l("Błąd zakończenia nagrania", "Could Not Finish Recording"), recordingErrorMessage(error), window: window)
            }
        }
    }
    @objc func scheduleSelected() {
        let channel = window?.firstResponder === table ? tableActionChannel() : activeChannel
        if let channel { scheduleRecording(channel: channel) }
    }
    static func proposedRecordingDates(for programme: Programme?, guide: TVGuide, now: Date) -> (start: Date, end: Date)? {
        guard let programme else {
            let start = now.addingTimeInterval(60)
            return (start, start.addingTimeInterval(3600))
        }
        // A missing XMLTV stop time does not mean an old programme starts again now.
        let end = programme.end ?? guide.programmes.first {
            $0.channelID == programme.channelID && $0.start > programme.start
        }?.start ?? programme.start.addingTimeInterval(3600)
        // Allow time for the 12-second audio probe on a programme already in progress.
        let lead: TimeInterval = programme.start <= now ? min(30, max(10, end.timeIntervalSince(now) / 2)) : 10
        let start = max(programme.start, now.addingTimeInterval(lead))
        return end > start ? (start, end) : nil
    }
    func scheduleRecording(channel: Channel, programme: Programme? = nil) {
        guard let parent = NSApp.keyWindow ?? window, parent.sheetParent == nil, parent.attachedSheet == nil else { return }
        guard let dates = Self.proposedRecordingDates(for: programme, guide: guide(for: channel), now: Date()) else {
            alert(l("Audycja już się kończy", "Programme Is Ending"),
                  l("Nie ma już czasu, by zaplanować nagranie tej audycji.", "There is no longer time to schedule this programme."), window: parent)
            return
        }
        let ffmpegPath = preferences.ffmpegPath.isEmpty ? nil : preferences.ffmpegPath
        let form = RecordingScheduleForm(channelName: channel.name, startDate: dates.start, endDate: dates.end,
                                         audioFormat: preferences.audioFormat) {
            try await Recorder.audioTracks(in: channel.streamURL, ffmpegPath: ffmpegPath)
        }
        Task {
            while await form.run(in: parent) {
                let startDate = form.start.dateValue
                let endDate = form.end.dateValue
                guard startDate > Date(), endDate > startDate else {
                    alert(l("Nieprawidłowy termin", "Invalid Schedule"), recordingErrorMessage(RecordingError.invalidSchedule), window: parent)
                    continue
                }
                let req = request(for: channel, mode: form.selectedMode, programmeTitle: programme?.title,
                                  audioTrack: form.selectedAudioTrack)
                do {
                    _ = try await scheduler.schedule(req, start: startDate, end: endDate, ffmpegPath: ffmpegPath)
                    setStatus(l("Zaplanowano nagranie: \(channel.name).", "Recording scheduled: \(channel.name)."))
                } catch {
                    alert(l("Nie zapisano zadania", "Could Not Schedule Recording"), recordingErrorMessage(error), window: parent)
                }
                break
            }
        }
    }
    @objc func showJobs() { let w = JobsWindow(appController: self); jobsWindow = w; w.showWindow(nil); w.refresh() }
    func prepareToTerminate() async -> Bool {
        guard !terminating else { return false }
        terminating = true
        if await recorder.isRecording() {
            let a = NSAlert(); a.messageText = l("Zakończyć nagrywanie i zamknąć TelePilota?", "Finish recording and quit TelePilot?")
            a.addButton(withTitle: l("Zakończ nagranie i zamknij", "Finish Recording and Quit")); a.addButton(withTitle: l("Anuluj", "Cancel"))
            if a.runModal() != .alertFirstButtonReturn { terminating = false; return false }
            do { try await recorder.stop() } catch { alert(l("Nie domknięto nagrania", "Could Not Finalize Recording"), recordingErrorMessage(error), window: window); terminating = false; return false }
        }
        await UpdateStartup.shutdown()
        playbackGeneration += 1; playbackTask?.cancel(); loadingTask?.cancel(); epgTask?.cancel(); pollTask?.cancel()
        clearSoftwareVideo()
        await player.shutdown(); savePreferences()
        return true
    }
}

@MainActor final class JobsWindow: NSWindowController, NSTableViewDataSource, NSTableViewDelegate, NSWindowDelegate {
    weak var appController: MainController?
    var rows: [ScheduledRecording] = []
    let table = NSTableView()
    private var cancelButton: NSButton!
    init(appController: MainController) {
        self.appController = appController
        let w = NSWindow(contentRect: NSRect(x:0,y:0,width:800,height:470),styleMask:[.titled,.closable,.resizable],backing:.buffered,defer:false)
        w.title = l("Zaplanowane nagrania", "Scheduled Recordings"); w.isReleasedWhenClosed = false; w.center()
        super.init(window:w); w.delegate = self
        let c = NSTableColumn(identifier:.init("job")); c.title = l("Kanał, termin i tryb", "Channel, schedule, and mode"); c.resizingMask = .autoresizingMask
        table.addTableColumn(c); table.dataSource = self; table.delegate = self; table.rowHeight = 32
        table.setAccessibilityLabel(l("Zaplanowane nagrania", "Scheduled Recordings"))
        let s = NSScrollView(); s.documentView = table; s.hasVerticalScroller = true
        cancelButton = button(l("Anuluj wybrane zadanie", "Cancel Selected Recording"), self, #selector(cancelJob))
        cancelButton.isEnabled = false
        let body = stack([s,stack([cancelButton,button(l("Odśwież", "Refresh"),self,#selector(refresh)),button(l("Zamknij", "Close"),self,#selector(closeWindow))])],vertical:true)
        s.widthAnchor.constraint(equalTo:body.widthAnchor).isActive = true; s.heightAnchor.constraint(greaterThanOrEqualToConstant:300).isActive = true
        fill(body,in:w.contentView!,margin:16); w.makeFirstResponder(table)
    }
    required init?(coder:NSCoder){fatalError("init(coder:) unavailable")}
    func windowWillClose(_ notification: Notification) { appController?.restoreActiveFocus() }
    override func cancelOperation(_ sender: Any?) { closeWindow() }
    @objc func closeWindow() { close(); appController?.restoreActiveFocus() }
    @objc func refresh() {
        Task {
            do {
                let previousID = rows.indices.contains(table.selectedRow) ? rows[table.selectedRow].id : nil
                rows = try await appController?.scheduler.list() ?? []
                table.reloadData()
                if !rows.isEmpty {
                    let row = rows.firstIndex { $0.id == previousID } ?? 0
                    table.selectRowIndexes(IndexSet(integer: row), byExtendingSelection: false)
                }
                updateCancelButton()
            } catch {
                alert(l("Nie odczytano zadań", "Could Not Load Scheduled Recordings"),
                      l("Sprawdź katalog danych aplikacji.", "Check the app’s data folder."), window: window)
            }
        }
    }
    @objc func cancelJob() { guard rows.indices.contains(table.selectedRow),let appController else{return};let job = rows[table.selectedRow]
        Task { do { try await appController.scheduler.cancel(job.id); refresh(); window?.makeFirstResponder(table) } catch { alert(l("Nie anulowano zadania", "Could Not Cancel Scheduled Recording"),recordingErrorMessage(error),window:window) } }
    }
    func numberOfRows(in tableView:NSTableView)->Int {rows.count}
    func tableViewSelectionDidChange(_ notification: Notification) { updateCancelButton() }
    private func updateCancelButton() {
        let row = table.selectedRow
        let title = rows.indices.contains(row) && rows[row].failure != nil
            ? l("Usuń z listy", "Remove From List") : l("Anuluj wybrane zadanie", "Cancel Selected Recording")
        cancelButton.title = title
        cancelButton.setAccessibilityLabel(title)
        cancelButton.isEnabled = rows.indices.contains(row)
    }
    func tableView(_ tableView:NSTableView,viewFor tableColumn:NSTableColumn?,row:Int)->NSView? {
        let r = rows[row]; let f = DateFormatter(); f.dateStyle = .short; f.timeStyle = .short; f.locale = Localization.locale
        let dates = "\(f.string(from: r.start)) – \(f.string(from: r.end))"
        let track = r.audioTrackNumber.map { l("Ścieżka \($0)", "Track \($0)") }
        let failure = r.failure.map { failure in
            switch failure {
            case .expired: l("Termin minął", "Schedule expired")
            case .endedEarly: l("Transmisja zakończyła się przed czasem", "Stream ended early")
            case .recording: l("Błąd nagrywania", "Recording failed")
            case .cleanup: l("Nie domknięto zadania", "Could not finalize the schedule")
            case .audioTrackUnavailable: l("Brak wybranej ścieżki audio", "Selected audio track unavailable")
            }
        }
        return label(([r.channelName, dates, r.mode.description] + [track, failure].compactMap { $0 }).joined(separator: " — "))
    }
}

func recordingErrorMessage(_ error: Error) -> String {
    guard let error = error as? RecordingError else {
        return l("Sprawdź dostęp do folderu nagrań i katalogu danych aplikacji.",
                 "Check access to the recordings folder and the app’s data folder.")
    }
    if Localization.language == .polish, let message = error.errorDescription { return message }
    switch error {
    case .invalidRequest: return "Invalid recording parameters."
    case .alreadyRecording: return "A recording is already in progress."
    case .ffmpegMissing: return "FFmpeg was not found. Select the executable in Settings."
    case .launchFailed: return "Could not start the recording process."
    case .processFailed(let code): return "FFmpeg exited with error code \(code)."
    case .timedOut: return "The process did not respond in time."
    case .scheduleMissing: return "The scheduled recording could not be found."
    case .invalidSchedule: return "Start time must be in the future and end time must be after start time."
    case .keychain: return "Could not access the Keychain."
    case .schedulerFailed: return "Could not register the scheduled recording with launchd."
    case .noAudioTracks: return "No audio tracks were found in the stream."
    case .audioTrackUnavailable: return "The selected audio track is missing or could not be identified."
    }
}
