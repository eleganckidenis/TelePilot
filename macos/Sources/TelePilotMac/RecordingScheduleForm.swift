import AppKit
import TelePilotRecording

@MainActor final class RecordingScheduleForm: NSObject {
    let start = NSDatePicker()
    let end = NSDatePicker()
    let mode: NSPopUpButton
    let track = popup(l("Ścieżka audio", "Audio track"), items: [], target: nil, action: nil)
    let status = label("")
    let alert = NSAlert()
    private let audioFormat: AudioFormat
    private let load: () async throws -> [RecordingAudioTrack]
    private let trackControls = NSStackView()
    private(set) var reload: NSButton!
    private var tracks: [RecordingAudioTrack] = []
    private var probe: Task<Void, Never>?

    init(channelName: String, startDate: Date, endDate: Date, audioFormat: AudioFormat,
         load: @escaping () async throws -> [RecordingAudioTrack]) {
        self.audioFormat = audioFormat
        self.load = load
        mode = popup(l("Format nagrania", "Recording format"),
                     items: [l("Oryginalny TS", "Original TS"), "Audio (\(audioFormat.rawValue.uppercased()))"],
                     target: nil, action: nil)
        super.init()

        configure(start, date: startDate, name: l("Początek nagrania", "Recording start"))
        configure(end, date: endDate, name: l("Koniec nagrania", "Recording end"))
        mode.target = self
        mode.action = #selector(modeChanged)
        track.target = self
        track.action = #selector(updateConfirmation)
        track.setContentCompressionResistancePriority(.defaultLow, for: .horizontal)
        status.maximumNumberOfLines = 0
        status.lineBreakMode = .byWordWrapping
        reload = button(l("Odśwież ścieżki audio", "Refresh audio tracks"), self, #selector(loadTracks))

        trackControls.orientation = .vertical
        trackControls.alignment = .leading
        trackControls.spacing = 6
        let trackRow = stack([track, reload])
        trackControls.addArrangedSubview(trackRow)
        trackControls.addArrangedSubview(status)
        trackRow.widthAnchor.constraint(equalTo: trackControls.widthAnchor).isActive = true
        status.widthAnchor.constraint(equalTo: trackControls.widthAnchor).isActive = true
        status.heightAnchor.constraint(greaterThanOrEqualToConstant: 36).isActive = true

        let body = stack([label(l("Początek", "Start")), start, label(l("Koniec", "End")), end,
                          label(l("Format nagrania", "Recording format")), mode, trackControls], vertical: true)
        // Reserve the audio row before the sheet opens. NSAlert sizes its accessory
        // once and otherwise clips controls revealed after a mode change.
        body.detachesHiddenViews = false
        body.widthAnchor.constraint(equalToConstant: 530).isActive = true
        trackControls.widthAnchor.constraint(equalTo: body.widthAnchor).isActive = true
        body.frame = NSRect(x: 0, y: 0, width: 530, height: max(245, body.fittingSize.height))
        trackControls.isHidden = true

        alert.messageText = l("Zaplanuj: \(channelName)", "Schedule: \(channelName)")
        alert.informativeText = l("Komputer musi być włączony, a konto zalogowane. macOS nie wybudzi go automatycznie.",
                                  "Keep your Mac on and your account logged in. macOS does not wake your Mac automatically for recordings.")
        alert.addButton(withTitle: l("Zaplanuj", "Schedule")).keyEquivalent = "\r"
        alert.addButton(withTitle: l("Anuluj", "Cancel")).keyEquivalent = "\u{1b}"
        alert.accessoryView = body
        alert.layout()
        alert.window.initialFirstResponder = start
        alert.window.autorecalculatesKeyViewLoop = false
        updateConfirmation()
    }

    var selectedMode: RecordingMode { mode.indexOfSelectedItem == 0 ? .video : .audio(audioFormat) }
    var selectedAudioTrack: RecordingAudioTrack? {
        let index = track.indexOfSelectedItem - 1
        return mode.indexOfSelectedItem == 1 && tracks.indices.contains(index) ? tracks[index] : nil
    }

    func run(in parent: NSWindow) async -> Bool {
        guard parent.sheetParent == nil, parent.attachedSheet == nil else { return false }
        let result = await alert.beginSheetModal(for: parent)
        probe?.cancel()
        probe = nil
        return result == .alertFirstButtonReturn && (mode.indexOfSelectedItem == 0 || selectedAudioTrack != nil)
    }

    private func configure(_ picker: NSDatePicker, date: Date, name: String) {
        picker.datePickerStyle = .textFieldAndStepper
        picker.datePickerElements = [.yearMonthDay, .hourMinuteSecond]
        picker.locale = Localization.locale
        picker.dateValue = date
        picker.setAccessibilityLabel(name)
    }

    @objc func modeChanged() {
        let audio = mode.indexOfSelectedItem == 1
        trackControls.isHidden = !audio
        if audio {
            if tracks.isEmpty { loadTracks() }
            else { updateConfirmation() }
        } else {
            probe?.cancel()
            probe = nil
            updateConfirmation()
        }
    }

    @objc func loadTracks() {
        guard mode.indexOfSelectedItem == 1 else { return }
        if alert.window.firstResponder === reload || alert.window.firstResponder === track {
            alert.window.makeFirstResponder(mode)
        }
        probe?.cancel()
        tracks = []
        track.removeAllItems()
        track.addItem(withTitle: l("Wybierz ścieżkę audio", "Choose an audio track"))
        track.menu?.autoenablesItems = false
        track.item(at: 0)?.isEnabled = false
        track.isEnabled = false
        reload.isEnabled = false
        setStatus(l("Odczytywanie ścieżek audio…", "Reading audio tracks…"))
        updateConfirmation()
        let load = self.load
        probe = Task { [weak self] in
            guard !Task.isCancelled else { return }
            do {
                let result = try await load()
                guard !Task.isCancelled, let self else { return }
                tracks = result
                for entry in result { track.addItem(withTitle: trackTitle(entry)) }
                track.isEnabled = !result.isEmpty
                track.selectItem(at: result.count == 1 ? 1 : 0)
                setStatus(result.isEmpty ? l("Brak dostępnych ścieżek audio.", "No audio tracks available.") : "")
                if result.count == 1, let selected = result.first {
                    let name = trackTitle(selected)
                    announce(l("Wybrano: \(name).", "Selected: \(name)."), window: alert.window)
                } else if result.count > 1 {
                    announce(l("Wybierz ścieżkę audio.", "Choose an audio track."), window: alert.window)
                }
            } catch {
                guard !Task.isCancelled, let self else { return }
                setStatus(recordingErrorMessage(error))
            }
            guard !Task.isCancelled, let self else { return }
            reload.isEnabled = true
            updateConfirmation()
        }
    }

    @objc private func updateConfirmation() {
        alert.buttons[0].isEnabled = mode.indexOfSelectedItem == 0 || selectedAudioTrack != nil
        // Keep Tab and Shift+Tab in the sheet, skipping every hidden or disabled control.
        var order: [NSView] = [start, end, mode]
        if mode.indexOfSelectedItem == 1 {
            if track.isEnabled { order.append(track) }
            if reload.isEnabled { order.append(reload) }
        }
        order += alert.buttons.reversed().filter(\.isEnabled)
        for index in order.indices { order[index].nextKeyView = order[(index + 1) % order.count] }
    }

    private func setStatus(_ message: String) {
        status.stringValue = message
        if !message.isEmpty { announce(message, window: alert.window) }
    }

    private func trackTitle(_ track: RecordingAudioTrack) -> String {
        let number = track.ordinal + 1
        let name = l("Ścieżka \(number)", "Track \(number)")
        let language = track.language.map { Localization.locale.localizedString(forLanguageCode: $0) ?? $0 }
        let details = [language, track.title, track.codec.uppercased(), track.channelLayout].compactMap { $0 }
        return ([name] + details).joined(separator: " · ")
    }
}
