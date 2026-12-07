import AppKit
import TelePilotCore
import TelePilotRecording

extension MainController {
    func runPlaylistTask(cancellable: Bool = true, _ operation: @escaping @MainActor () async -> Void) {
        guard loadingTask == nil else { return }
        playlistTaskCancellable = cancellable
        loadingTask = Task {
            await operation()
            loadingTask = nil
            playlistTaskCancellable = false
            playlistManager?.updateButtons()
            runQueuedImports()
        }
        playlistManager?.updateButtons()
    }
    func queueFileImports(_ urls: [URL]) {
        guard !urls.isEmpty else { return }
        pendingFileImports += urls
        showPlaylistManager()
        runQueuedImports()
    }
    func runQueuedImports() {
        guard loadingTask == nil, !pendingFileImports.isEmpty, !terminating else { return }
        let urls = pendingFileImports
        pendingFileImports.removeAll()
        runPlaylistTask {
            self.setPlaylistStatus(l("Importowanie playlist…", "Importing playlists…"))
            var failures = 0
            var last: UUID?
            for url in urls {
                do {
                    let imported = try await self.repository.importFile(url)
                    last = imported.source.id
                    self.playlists[imported.source.id] = imported.playlist
                } catch is CancellationError { break }
                catch { failures += 1 }
            }
            await self.finishImport(select: last)
            if Task.isCancelled { self.reportCancelledPlaylistTask() }
            else if failures > 0 {
                self.setPlaylistStatus(l("Nie udało się zaimportować wszystkich plików (błędy: \(failures)).",
                                         "Some files could not be imported (errors: \(failures))."))
            } else { self.setPlaylistStatus(l("Zaimportowano playlisty.", "Playlists imported.")) }
        }
    }
    func importPlaylist(from url: URL, name: String) {
        runPlaylistTask {
            self.setPlaylistStatus(l("Pobieranie playlisty…", "Downloading playlist…"))
            var id: UUID?
            do {
                let imported = try await self.repository.importURL(url, name: name)
                id = imported.source.id
                self.playlists[imported.source.id] = imported.playlist
                await self.finishImport(select: id)
                self.setPlaylistStatus(l("Dodano playlistę.", "Playlist added."))
            } catch is CancellationError {
                await self.finishImport(select: id)
                self.reportCancelledPlaylistTask()
            } catch {
                await self.finishImport(select: id)
                self.setPlaylistStatus(l("Nie udało się dodać playlisty. Sprawdź połączenie i adres.",
                                         "Could not add the playlist. Check your connection and the address."))
            }
        }
    }
    func finishImport(select id: UUID?) async {
        sources = await repository.sources()
        if let id { selectPlaylist(id) }
        else { libraryDidChange() }
        refreshEPG()
    }
    func selectPlaylist(_ id: UUID) {
        guard sources.contains(where: { $0.id == id }) else { return }
        if preferences.selectedPlaylistID != id {
            preferences.selectedPlaylistID = id
            savePreferences()
        }
        libraryDidChange()
    }
    func refreshPlaylist() {
        guard let source = selectedSource else { return }
        runPlaylistTask {
            self.setPlaylistStatus(l("Wczytywanie playlisty…", "Loading playlist…"))
            do {
                let update = try await self.repository.refresh(source, reusing: self.playlists[source.id])
                if update.changed {
                    self.applyRefreshedPlaylist(update.playlist, source: source.id)
                    self.libraryDidChange()
                }
                self.refreshEPG()
                self.setPlaylistStatus(l("Odświeżono playlistę.", "Playlist refreshed."))
            } catch is CancellationError { self.reportCancelledPlaylistTask() }
            catch { self.setPlaylistStatus(l("Nie udało się odświeżyć playlisty. Zachowano poprzednią listę.",
                                             "Could not refresh the playlist. The previous list is still available.")) }
        }
    }
    func applyRefreshedPlaylist(_ playlist: Playlist, source: UUID) {
        let reconciled = FavoriteReconciliation.reconcile(preferences.favorites, source: source,
            previous: playlists[source]?.channels ?? [], current: playlist.channels)
        playlists[source] = playlist
        if preferences.favorites != reconciled {
            preferences.favorites = reconciled
            savePreferences()
        }
    }
    func reportCancelledPlaylistTask() {
        setPlaylistStatus(l("Anulowano wczytywanie playlisty.", "Playlist loading canceled."))
    }
    func removePlaylist(_ source: PlaylistSource) {
        runPlaylistTask(cancellable: false) {
            var removedCleanly = false
            do {
                try await self.repository.remove(source.id)
                removedCleanly = true
            } catch {
                self.setPlaylistStatus(l("Nie udało się całkowicie usunąć playlisty. Sprawdź dostęp do katalogu danych.",
                                         "Could not completely remove the playlist. Check access to the data folder."))
            }
            self.sources = await self.repository.sources()
            guard !self.sources.contains(where: { $0.id == source.id }) else { return }
            let ids = Set(self.playlists.removeValue(forKey: source.id)?.channels.map(\.id) ?? [])
            self.preferences.favorites.subtract(ids)
            self.preferences.favorites = self.preferences.favorites.filter { !$0.hasPrefix(source.id.uuidString + ":") }
            self.preferences.catchUpProfiles[source.id.uuidString] = nil
            self.preferences.selectedPlaylistID = self.selectedSource?.id
            self.savePreferences()
            self.guides[source.id] = nil
            self.guideDocuments[source.id] = nil
            self.libraryDidChange()
            self.refreshEPG()
            if removedCleanly { self.setPlaylistStatus(l("Usunięto playlistę.", "Playlist removed.")) }
        }
    }
    func setPlaylistStatus(_ text: String) {
        playlistStatus = text
        if let playlistManager, playlistManager.window?.isVisible == true {
            playlistManager.updateStatus(announceChange: true)
        } else {
            setStatus(text)
        }
    }
    func refreshEPG() {
        epgTask?.cancel()
        epgGeneration += 1
        let generation = epgGeneration
        let playlists = playlists
        let external = preferences.externalEPG.flatMap { URL(string: $0) }
        let configuration = sources.map { source in
            (id: source.id, urls: external.map { [$0] } ?? playlists[source.id]?.epgURLs ?? [])
        }
        let configuredURLs = Dictionary(uniqueKeysWithValues: configuration.map { ($0.id, $0.urls) })
        var removedDocuments = false
        for (id, documents) in guideDocuments {
            let urls = configuredURLs[id] ?? []
            let activeURLs = Set(urls)
            let retained = documents.filter { activeURLs.contains($0.key) }
            guard retained.count != documents.count else { continue }
            guideDocuments[id] = retained.isEmpty ? nil : retained
            guides[id] = Self.mergeGuideDocuments(urls.compactMap { retained[$0] })
            removedDocuments = true
        }
        if removedDocuments { reloadGuideViews() }
        guard configuration.contains(where: { !$0.urls.isEmpty }) else {
            epgTask = nil
            return
        }
        epgTask = Task {
            var updatedGuides = guides
            var updatedDocuments = guideDocuments
            var failures = 0; var loaded = 0; var programmeCount = 0
            var oversized = false
            setStatus(l("Wczytywanie programu TV…", "Loading TV Guide…"))
            for (id, urls) in configuration {
                guard !Task.isCancelled, generation == epgGeneration else { return }
                var documents = updatedDocuments[id] ?? [:]
                var refreshed = false
                for url in urls {
                    do {
                        let guide = try await EPGLoader.load(from: url, matching: playlists[id]?.channels ?? [])
                        try Task.checkCancellation()
                        guard generation == epgGeneration else { return }
                        documents[url] = guide
                        refreshed = true; loaded += 1
                    } catch is CancellationError { return }
                    catch {
                        failures += 1
                        if case TelePilotError.tooLarge = error { oversized = true }
                    }
                }
                guard !Task.isCancelled, generation == epgGeneration else { return }
                if refreshed {
                    updatedDocuments[id] = documents
                    updatedGuides[id] = Self.mergeGuideDocuments(urls.compactMap { documents[$0] })
                }
                programmeCount += updatedGuides[id]?.programmes.count ?? 0
            }
            guard !Task.isCancelled, generation == epgGeneration else { return }
            guides = updatedGuides
            guideDocuments = updatedDocuments
            reloadGuideViews()
            if failures > 0 {
                let retained = programmeCount > 0 ? l(" Zachowano ostatni dostępny program.", " The last available guide was kept.") : ""
                if loaded > 0 { setStatus(l("Wczytano program TV: \(programmeCount) audycji. Część źródeł EPG jest niedostępna.", "TV guide loaded with \(programmeCount) programmes. Some guide sources are unavailable.")) }
                else if oversized { setStatus(l("Plik EPG przekracza bezpieczny limit rozmiaru.", "The guide file exceeds the size limit.") + retained) }
                else { setStatus(l("Nie udało się wczytać EPG.", "Could not load the TV guide.") + retained + l(" Możesz ponowić odświeżanie.", " You can try refreshing again.")) }
            } else if loaded > 0 { setStatus(l("Wczytano program TV: \(programmeCount) audycji.", "TV guide loaded. Programmes: \(programmeCount).")) }
        }
    }
    private static func mergeGuideDocuments(_ documents: [TVGuide]) -> TVGuide? {
        guard let first = documents.first else { return nil }
        guard documents.count > 1 else { return first }
        var programmes: [Programme] = []
        var names: [String: [String]] = [:]
        for document in documents {
            programmes.append(contentsOf: document.programmes)
            names.merge(document.channelNames, uniquingKeysWith: { Array(Set($0 + $1)) })
        }
        return TVGuide(programmes: programmes, channelNames: names)
    }
    private func reloadGuideViews() {
        table.reloadData(); archiveBrowser.reloadProgrammes()
        (guideWindow?.contentViewController as? GuideBrowser)?.reloadProgrammes()
    }
    @objc func showGuide() {
        if listShown && section != 2 && window?.firstResponder === table {
            showSelectedGuide()
        } else { presentGuide(selecting: activeChannel?.id) }
    }
    @objc func showSelectedGuide() {
        guard let channel = tableActionChannel() else { return }
        presentGuide(selecting: channel.id)
    }
    private func presentGuide(selecting id: String?) {
        let g = GuideBrowser(owner: self, archive: false)
        let w = NSWindow(contentViewController: g); w.title = l("Program telewizyjny", "TV Guide"); w.setContentSize(NSSize(width: 900,height: 650))
        w.styleMask.insert([.resizable,.closable]); w.center()
        guideWindow = NSWindowController(window: w); guideWindow?.showWindow(nil); g.reloadChannels(select: id)
        w.makeFirstResponder(g.channelPopup)
    }
    @objc func toggleFavorite() {
        guard let c = tableActionChannel() else { return }
        if preferences.favorites.contains(c.id) { preferences.favorites.remove(c.id) } else { preferences.favorites.insert(c.id) }
        savePreferences(); applyFilter(); updateFavoritesMenu()
        setStatus(preferences.favorites.contains(c.id) ? l("Dodano do ulubionych: \(c.name).", "Added to favorites: \(c.name).") : l("Usunięto z ulubionych: \(c.name).", "Removed from favorites: \(c.name)."))
    }
    @objc func favoritePlaying() {
        guard let c = playing else { return }
        preferences.favorites.insert(c.id); savePreferences()
        if section == 1 { applyFilter() }
        updateFavoritesMenu(); setStatus(l("Dodano do ulubionych: \(c.name).", "Added to favorites: \(c.name)."))
    }
    @objc func manageFavorites() {
        let channels = favoriteChannels
        guard !channels.isEmpty else { alert(l("Ulubione", "Favorites"), l("Nie masz jeszcze ulubionych kanałów.", "You do not have any favorite channels yet."), window: window); return }
        let checks = channels.map { c -> NSButton in let b = NSButton(checkboxWithTitle: c.name, target: nil, action: nil); b.setAccessibilityLabel(l("Usuń z ulubionych: \(c.name)", "Remove from favorites: \(c.name)")); return b }
        let body = stack(checks, vertical: true)
        let scroll = NSScrollView(frame: NSRect(x:0,y:0,width:490,height:min(350,channels.count*30))); scroll.documentView = body; scroll.hasVerticalScroller = true
        body.frame = NSRect(x:0,y:0,width:470,height:channels.count*30)
        if form(l("Zaznacz kanały do usunięcia z ulubionych", "Select Channels to Remove from Favorites"), views: [scroll], confirm: l("Usuń zaznaczone", "Remove Selected")) {
            for (index,c) in channels.enumerated() where checks[index].state == .on { preferences.favorites.remove(c.id) }
            savePreferences(); applyFilter(); updateFavoritesMenu()
        }
        window?.makeFirstResponder(table)
    }
    func profile(for channel: Channel) -> CatchUpProfile? { preferences.catchUpProfiles[channel.sourceID.uuidString] }
    func playArchive(_ channel: Channel, programme: Programme, offset: TimeInterval = 0, preservePause: Bool = false) {
        do { let url = try CatchUp.url(channel: channel, programme: programme, profile: profile(for: channel), offset: offset)
            play(channel, url: url, programme: programme, offset: offset, preservePause: preservePause)
        } catch { alert(l("Archiwum niedostępne", "Catch-up Unavailable"), l("Audycja jest poza okresem archiwum lub dostawca nie udostępnia poprawnej konfiguracji.", "The programme falls outside the catch-up period or the provider has not supplied a valid configuration."), window: window) }
    }
}
