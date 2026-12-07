# Changelog / Historia zmian

## 2.1.9

### Polski

- Oryginalny TS zapisuje obraz i wszystkie dostępne ścieżki audio w jednym pliku. W planerze można wybrać TS lub audio, a w trybie audio wskazać konkretną ścieżkę kanału.
- Planer zachowuje wybór ścieżki do chwili nagrania. Jeśli transmisja skończy się przed czasem albo wybrana ścieżka zniknie, na liście zaplanowanych nagrań pojawi się informacja o błędzie.
- Odświeżanie playlisty zachowuje ostatnią działającą kopię po pustej lub błędnej odpowiedzi. Program TV zachowuje ostatnie dane od dostawcy, który chwilowo nie odpowiada.
- Odtwarzanie HLS zachowuje osobne ścieżki audio i napisów. Przy takich transmisjach odtwarzacz może przekroczyć ustawiony limit jakości. Poprawiono też wybór kanału, filtrowanie, ulubione i nawigację klawiaturą.
- Aktualizator pokazuje 100% po sprawdzeniu i zapisaniu paczki. Na Macu ręczne sprawdzenie aktualizacji ogłasza wynik w oknie głównym.

### English

- Original TS records video and all available audio tracks in a single file. Scheduled recordings offer TS or audio, with a choice of channel track in audio mode.
- Scheduled recordings remember the selected track. The schedule list reports a failure if the stream ends early or the chosen track becomes unavailable.
- Playlist refresh keeps the last working copy after an empty or invalid response. The guide keeps the latest data from providers that are temporarily unreachable.
- HLS playback preserves separate audio and subtitle tracks. The player may exceed the quality limit for these streams. Channel selection, filtering, favorites and keyboard navigation also received fixes.
- The updater shows 100% after verifying and saving the package. On Mac, manual update checks announce the result in the main window.

## 2.1.8

### Polski

- W ustawieniach odtwarzania można włączyć dodatkowe wzmocnienie do 200%. Włączenie opcji nie podnosi bieżącej głośności. Domyślny limit nadal wynosi 100%.
- Zmiana kanału nie czeka na zakończenie poprzedniego polecenia w interfejsie. Spóźnione zdarzenia i ponowne połączenia starej transmisji nie powinny przejmować sterowania po wybraniu nowego kanału.
- Program TV nie blokuje się na zawieszonym pobieraniu danych i zachowuje ostatni program z niedostępnego źródła. Polecenie Dzisiaj/Teraz nie zmienia wyboru po przełączeniu kanału.
- W Menedżerze playlist zakończenie dodawania źródła nie odbiera fokusu kontrolce wybranej w trakcie zapisu.
- Sprawdzanie FFmpeg kończy się również wtedy, gdy program nie odpowiada. Brak wybranej ścieżki audio jest zgłaszany zamiast zapisania nagrania bez dźwięku. Anulowane zadanie nie ruszy z opóźnieniem, a dwa procesy nie rozpoczną tego samego nagrania.
- Na macOS program TV i archiwum rozróżniają kanały o tej samej nazwie. Grupa z nazwą „Wszystkie grupy” nie zastępuje widoku wszystkich grup. Polecenie Stop nie ogłasza zapisu, gdy niczego nie zapisano.

### English

- Playback settings now offer optional volume boost up to 200%. Enabling it does not raise the current volume. The default limit remains 100%.
- Channel switching no longer waits for the previous command to finish in the interface. Late events and reconnects from an old stream cannot take over a newer channel selection.
- The TV guide times out when a download stalls and retains the last guide from unavailable sources. Today/Now no longer changes the selection after a channel switch.
- Finishing a playlist import no longer steals keyboard focus from a control selected while the import was running.
- FFmpeg detection times out if the executable stalls. Missing selected audio tracks now report an error rather than saving a silent recording. Canceled scheduled recordings cannot start later, and two processes cannot start the same recording.
- On macOS, the Guide and Catch-up can distinguish channels with identical names. A real “All Groups” group no longer replaces the option to show every group. Stop no longer announces a saved recording when nothing was saved.

## 2.1.7

### Polski

- Na Windows suwak i skróty głośności reagują płynniej, także podczas szybkich naciśnięć. TelePilot przywraca ostatnią głośność i wyciszenie po ponownym uruchomieniu.
- Ponowne naciśnięcie Alt zamyka rozwinięte menu i przywraca fokus klawiatury.
- Na Windows TelePilot poprawnie rozpoznaje adresy względne kanałów, logotypów i programu TV w playlistach HTTP i HTTPS.
- Program TV czyści wybór audycji przy zmianie kanału, aby planowanie nagrań dotyczyło właściwego kanału.
- W Windows TelePilot pomija spóźnione aktualizacje odtwarzacza po zamknięciu okna.

### English

- On Windows, the volume slider and shortcuts respond more smoothly, including during rapid input. TelePilot restores the last volume and mute state after restarting.
- Pressing Alt again closes the expanded menu and restores keyboard focus.
- On Windows, TelePilot resolves relative channel, logo and TV guide addresses correctly in HTTP and HTTPS playlists.
- The TV guide clears the selected programme when switching channels so recordings are scheduled for the right channel.
- On Windows, pending playback updates are discarded when the window closes.

## 2.1.6

### Polski

- Na Windows pełny ekran zaczyna od samego obrazu. Tab lub Shift+Tab pokazuje przyciski odtwarzacza i suwak głośności. Kolejne naciśnięcia przechodzą cyklicznie po kontrolkach dostępnych dla NVDA.
- Escape przywraca poprzedni widok i fokus klawiatury. Można od razu przejść Tabem do kolejnej kontrolki. Gdy pełny ekran kończy się otwarciem menu przez F10, fokus wraca po zamknięciu menu.

### English

- On Windows, full screen starts with edge-to-edge video. Tab or Shift+Tab reveals the playback buttons and volume slider. Further presses cycle through the controls exposed to NVDA.
- Escape restores the previous layout and keyboard focus. Press Tab to continue navigating. When F10 opens the menu from full screen, focus returns after the menu closes.

## 2.1.5

### Polski

- TelePilot przywraca ostatnią głośność i stan wyciszenia po ponownym uruchomieniu oraz przy przełączaniu kanałów. Ściszanie suwakiem i klawiaturą działa łagodniej.
- Kanały na Windows pojawiają się przed wczytaniem programu TV. Przyspieszono odczyt dużych playlist i dopasowywanie kanałów do programu.
- Na macOS wybrana playlista otwiera się w pierwszej kolejności z zapisanej kopii. Przyspieszono pobieranie i odczyt list oraz odświeżanie widoku kanałów.
- Na Windows szybkie przesunięcie suwaka w obie strony zachowuje ostatnią wartość. Komunikat o błędzie odtwarzania lub rozpoczęciu kolejnego wczytywania zastępuje wcześniejszy oczekujący komunikat.

### English

- TelePilot restores the last volume and mute state after restarting and when switching channels. The slider and keyboard shortcuts lower the volume more gradually.
- On Windows, channels appear while the TV guide loads. Large playlists load faster and guide entries are matched more quickly.
- On macOS, the selected playlist opens first from its saved copy. Playlist downloads, parsing and channel list updates are faster.
- On Windows, the volume slider keeps the final value when moved quickly in both directions. Playback errors and new playlist loads replace older queued status announcements.

## 2.1.4

### Polski

- Windows: okno z wersją i historią zmian przejmuje fokus po wykryciu aktualizacji przy starcie. Wybierz **Pobierz** albo **Później**.
- Windows: po pobraniu i sprawdzeniu paczki TelePilot zamyka się, pokazuje postęp instalacji i uruchamia się ponownie. Windows może poprosić o zgodę administratora. Przejście ze starszej wersji korzysta jednorazowo ze zwykłego instalatora.

### English

- Windows: when an update is detected at startup, the window takes focus and displays the version and release notes. Choose **Download** or **Later**.
- Windows: after downloading and verifying the package, TelePilot closes, shows installation progress, and reopens. Windows may request administrator approval. Upgrading from an older version uses the regular installer once.

## 2.1.3

### Polski

- Pełny ekran pokazuje sam obraz od krawędzi do krawędzi, bez menu, pasków ani kontrolek. Jeśli proporcje filmu i ekranu się różnią, TelePilot wyśrodkowuje i przycina obraz bez rozciągania. Escape przywraca poprzedni układ i fokus.

### English

- Full screen shows edge-to-edge video and hides menus, bars and controls. When the video and screen have different proportions, TelePilot crops from the center without stretching. Escape restores the previous layout and keyboard focus.

## 2.1.2

### Polski

- Pełny ekran rozszerza obraz odtwarzacza także przy wejściu z widoku dzielonego. Po wyjściu wraca poprzedni układ.
- W Windows nazwa kanału jest wyróżniona, a audycja i grupa są w osobnym wierszu. Przyciski odtwarzania oraz głośność są widoczne pod obrazem także w małym oknie.
- Naprawiono przechodzenie klawiszem Tab między odtwarzaczem a pustą listą kanałów lub Archiwum w widoku dzielonym Windows. W macOS poprawiono odświeżanie osadzonego obrazu VLC i powrót fokusu po pełnym ekranie.
- W macOS TelePilot rysuje obraz programowo, gdy system nie może uruchomić przyspieszanego renderera VLC.
- Aktualizator pokazuje numer wersji i opis zmian przed pobraniem. Wybierz **Pobierz** albo **Później**.
- Po zamknięciu Menedżera playlist lub innego okna modalnego macOS ogłasza oczekującą ofertę aktualizacji, gdy może ją pokazać.

### English

- Full screen expands the video even when entered from the split view. Exiting restores the previous layout.
- On Windows, channel names stand out and the programme and group appear on a separate line. Playback buttons and volume stay below the picture, even in a small window.
- Fixed Tab navigation between the player and an empty channel list or the archive in Windows split view. On macOS, the embedded VLC view refreshes and keyboard focus is restored after full screen.
- On macOS, TelePilot uses software video rendering when the system cannot start VLC's accelerated renderer.
- The updater shows the version and release notes before downloading. Choose **Download** or **Later**.
- On macOS, the app announces a pending update when it can display the offer after Playlist Manager or another modal window closes.

## 2.1.1

### Polski

- Aktualizator informuje o znalezionej wersji i pokazuje postęp automatycznego pobierania. Okno można anulować bez blokowania odtwarzania.
- Dodano **Pomoc → Sprawdź aktualizacje**, możliwość ponowienia próby oraz otwarcia oficjalnej strony pobierania.
- Błędy połączenia, odpowiedzi serwera, zapisu i weryfikacji paczki nie kończą się już bez informacji. Przejściowe problemy podczas sprawdzania mają ograniczone ponowienia.
- Uporządkowano równoczesne wywołania, anulowanie, zamykanie programu i przywracanie fokusu.
- Sprawdzono także oryginalny aktualizator 2.0.2: jego komunikat pojawia się dopiero po pobraniu całego instalatora i uaktywnieniu okna. Starszą aplikację można jednorazowo uaktualnić ze strony wydań.

### English

- The updater announces an available version and displays automatic download progress. You can cancel the update window while continuing playback.
- Added **Help → Check for Updates**, retry and the official download-page action.
- Connection, server, file and verification failures now show a useful message. Transient update-check failures receive bounded retries.
- Fixed coordination of repeated checks, cancellation, shutdown and focus restoration.
- Also checked the original 2.0.2 updater: it displays its notice after downloading the complete installer and activating the app window. Older installations can receive a one-time update from the release download page.

## 2.1.0

### Polski

- Buforowanie dobiera się automatycznie: reaguje na przerwy w dostarczaniu danych i stabilną pracę. Usunięto ręczne ustawienia czasu bufora i maksimum; opcjonalny limit jakości HLS pozostaje dostępny.
- Ochrona przed przycięciami rozróżnia brak danych od zatrzymania obrazu lub dźwięku, uwzględnia pauzę, przewijanie i ukryte okno. Sam stan „odtwarzanie” nie odnawia już limitu ponowień.
- Koniec strumienia oraz wyczerpanie sześciu prób ponownego połączenia zamykają odtwarzacz i przywracają listę kanałów z zaznaczeniem i fokusem.
- Poprawiono anulowanie spóźnionych operacji odtwarzania, przywracanie ścieżek i pozycji archiwum oraz obsługę niepełnych statystyk silnika.
- Windows x64, Windows ARM64 i macOS Apple Silicon przechodzą osobną weryfikację. [Zakres audytu i ograniczenia](docs/AUDIT_2.1.0.md).

### English

- Network buffering adjusts automatically to interruptions and sustained stable playback. Manual buffer-time and maximum-time settings have been removed; the optional HLS quality limit remains available.
- Stall protection distinguishes missing input from stopped video or audio output and accounts for pause, seeking and hidden windows. A “playing” state alone no longer replenishes the retry budget.
- When a stream ends or six reconnection retries fail, the player closes and restores the channel list, selection and keyboard focus.
- Fixed cancellation of late playback operations, restoration of tracks and archive position, and handling of incomplete engine statistics.
- Windows x64, Windows ARM64 and macOS Apple Silicon receive independent verification. [Audit scope and limits](docs/AUDIT_2.1.0.md).

## 2.0.3

### Polski

- Windows: anulowanie pobierania EPG przerywa również zatrzymany transfer XML lub gzip. Kolejne wczytywanie może ruszyć bez oczekiwania na poprzednie.
- Windows: zamknięcie okna programu telewizyjnego anuluje jego trwające odświeżanie.
- macOS: poprawiono odtwarzanie HLS oraz import i odświeżanie playlist z względnymi adresami po przekierowaniu serwera. Zapisana kopia playlisty zachowuje poprawne adresy po restarcie.
- macOS: umożliwiono nagrywanie strumieni RTMPS.
- macOS: ponowne wybranie zakończenia aplikacji podczas zamykania nie przerywa już rozpoczętego zamykania. Po anulowaniu można ponowić próbę.

### English

- Windows: cancelling a TV guide download also interrupts a stalled XML or gzip transfer, allowing the next guide load to proceed.
- Windows: closing the TV guide window cancels its pending refresh.
- macOS: fixed HLS playback and playlist import/refresh when a server redirects a playlist containing relative addresses. Saved playlist copies retain the correct addresses after restarting.
- macOS: enabled recording RTMPS streams.
- macOS: repeated quit requests no longer interrupt an ongoing shutdown. Cancelling quit still allows another attempt.

## 2.0.2

### Polski

- Na macOS po wyborze języka w Ustawieniach przycisk **Zapisz i uruchom ponownie** zapisuje wybór i otwiera aplikację w nowym języku. Zapis działa również klawiszem Enter.
- Po pobraniu i zweryfikowaniu aktualizacji na macOS TelePilot pokazuje komunikat w aplikacji. **OK** otwiera obraz instalacyjny i zamyka TelePilota.
- Naprawiono zapisywanie zewnętrznego adresu EPG i stan nagrywania po szybkim zatrzymaniu na macOS.
- Uzupełniono tłumaczenia przycisków wyciszenia i nagrywania w angielskim odtwarzaczu Windows.

### English

- On macOS, **Save and Restart** in Settings saves your language choice and reopens the app in the selected language. You can also press Enter to save.
- On macOS, TelePilot confirms when an update has downloaded and passed verification. **OK** opens the installer disk image and quits TelePilot.
- Fixed saving the external TV guide URL and the status shown when a recording is stopped immediately after starting on macOS.
- Fixed the English labels for the mute and recording controls in the Windows player.

## 2.0.1

### Polski

- Naprawiono zapisywanie języka wybranego w Ustawieniach. Po ponownym uruchomieniu aplikacja używa zapisanego wyboru.
- Dodano natywny instalator Windows 11 ARM64. Aktualizator dobiera paczkę do architektury zainstalowanej aplikacji.
- Usunięcie nieaktywnej playlisty na Windows nie przełącza źródła ani nie czyści bieżącej listy kanałów. Błędy dodawania playlist są wyświetlane w aplikacji.
- Zaktualizowano silnik odtwarzania VLC do 3.0.24, który zawiera [poprawki bezpieczeństwa VideoLAN](https://images.videolan.org/security/sb-vlc3024.html).

### English

- Fixed language selection in Settings. The app uses the saved choice after restarting.
- Added a native Windows 11 ARM64 installer. The updater selects the package for the architecture of the installed app.
- Removing an inactive playlist on Windows keeps the current source and its channel list. Playlist import failures now show a message in the app.
- Updated the VLC playback engine to 3.0.24, which includes [VideoLAN's security fixes](https://images.videolan.org/security/sb-vlc3024.html).

## 2.0.0

### Polski

- Przeniesiono wybór, dodawanie, odświeżanie i usuwanie playlist do **Plik → Menedżer playlist**. Okno otwiera się automatycznie przy pierwszym uruchomieniu.
- Dodano angielski interfejs na Windows i macOS oraz wybór języka przy pierwszym uruchomieniu i w ustawieniach. Instalator Windows proponuje język systemu i pozwala wybrać polski lub angielski.
- TelePilot sprawdza dostępność nowej stabilnej wersji przy każdym uruchomieniu, pobiera odpowiednią paczkę z GitHub Releases i weryfikuje jej sumę SHA-256 przed zaproponowaniem instalacji.

### English

- Playlist selection, import, refresh and removal now live in **File → Playlist Manager**. The manager opens automatically on first launch.
- The Windows and macOS apps are available in English and Polish, with a language choice at first launch and in Settings. The Windows installer suggests the system language and lets you choose English or Polish.
- TelePilot checks for a new stable version on every launch, downloads the right package from GitHub Releases and verifies its SHA-256 checksum before offering installation.

## 1.2.0 — 2026-11-02

- Wspólne wydanie dla Windows x64 oraz macOS 14+ na Apple Silicon. Mac używa natywnego Swift/AppKit i ma dołączone VLC oraz FFmpeg; źródła i testy są w `macos/`.
- Buforowanie sieciowe wzorowane na Accessible IPTV Client: cache startowy TV 0,5 s, pełny bufor 25 s, maksimum 30 s, wzrost o 1 s przy problemach oraz dostępne ustawienia bufora i limitu HLS.
- Ograniczone ponowienia z odstępami, wykrywanie zatrzymanego obrazu i dźwięku, częstego/długiego buforowania, braków danych i zwykłych końców segmentów TV. Stop i zmiana kanału unieważniają stare operacje.
- Odtwarzanie zachowuje normalną prędkość 1×. Bufor sieciowy nie wymaga timeshiftu u dostawcy; lokalny DVR na dysku pozostaje poza zakresem.
- Wersja Mac zawiera także strumieniowe wczytywanie dużego EPG XMLTV/gzip i zachowuje dotychczasowe źródła, ulubione oraz ustawienia.
- Uzupełniono dokumentację, licencję MIT zasad buforowania, źródła zależności i procesy testowania Windows/macOS. Szczegóły i ograniczenia w `docs/RELEASE_NOTES_1.2.0.md`.

## 1.1.1 — 2026-10-26

- Naprawione pobieranie FFmpeg podczas instalacji na komputerze bez tego narzędzia: niedostępny adres zwracający 404 zastąpiono przypiętym adresem tej samej paczki w oficjalnym archiwum wydawcy na GitHubie.
- Zachowane FFmpeg 9.0.1, kontrola SHA-256, automatyczne rozpakowanie oraz pomijanie pobierania, gdy FFmpeg jest już dostępny.
- Dodany test pobierania i rozpakowania przez rzeczywisty Inno Setup w izolowanym katalogu, niezależnie od FFmpeg zainstalowanego na komputerze.

## 1.1.0 — 2026-10-26

- Trzy zakładki: TV na żywo, Ulubione i Archiwum, ze skrótami Ctrl+Tab oraz Ctrl+1/2/3.
- Archiwum audycji catch-up dla obsługiwanych deklaracji M3U dostawcy, wybór kanału i dnia z EPG oraz kontrola limitu dostępności.
- Poprawione rozpoznawanie archiwum z pola `catchup-type` (m.in. Tvoe), pierwszeństwo ustawień kanału nad nagłówkiem listy i adresy zakończonych audycji Flussonic z zachowaniem wariantu video/mono.
- Profile archiwum osobno dla każdej playlisty: tryb, liczba dni, korekta czasu i jawne zastępowanie danych listy; dodatkowy format Flussonic index HLS oraz bezpośredni TS.
- Przewijanie przez ponowne otwarcie adresu archiwum, gdy silnik zgłasza brak bezpośredniego przewijania i udostępnia bieżącą pozycję.
- Przewijanie audycji archiwalnej o 30 sekund przez Ctrl+strzałka w lewo/prawo w odtwarzaczu, także podczas pauzy, z komunikatem o pozycji dla czytnika ekranu.
- Poprawiona obsługa strzałek i synchronizacji fokusu w natywnym selektorze daty Windows.
- W archiwum lista dostępnych dni zastępuje pole kalendarza; strzałki wybierają dzień i automatycznie wczytują audycje. Widok wyjaśnia liczbę kanałów z archiwum i pozwala pokazać całą playlistę.
- Archiwum domyślnie pokazuje tylko kanały ze skonfigurowanym archiwum; opcjonalnie pokazuje pozostałe z konkretną przyczyną braku obsługi. Rozróżnia konfigurację ręczną od danych playlisty.
- Zarządzanie playlistami jest widoczne w zakładce TV na żywo. Wyszukiwarki mają osobne etykiety: Szukaj kanałów i Szukaj ulubionych. Archiwum zaczyna się od wyboru kanału i daty, bez pola wyszukiwania.
- Poprawione dziedziczenie pustego trybu archiwum, respektowanie wyłączeń `timeshift` i odtwarzanie jawnego archiwum HTTP przy transmisji na żywo w innym protokole.
- Uruchomienie archiwum jest potwierdzane dopiero po rozpoczęciu odtwarzania; przedwczesne zakończenie, błąd i brak odpowiedzi zwracają czytelny komunikat. Anulowana próba jest zatrzymywana.
- Osobne okno zarządzania ulubionymi z dostępnymi polami wyboru i usuwaniem wielu kanałów naraz; zakładka ulubionych obejmuje zapisane źródła.

- Przygotowywanie silnika LibVLC w tle po otwarciu okna, zamiast blokowania uruchomienia aplikacji skanowaniem wtyczek.
- Aktywowanie głównego okna i ustawianie dostępnego fokusu przy starcie, bez czekania na playlistę i EPG oraz bez cofania późniejszego wyboru użytkownika.
- Opcjonalny adres zewnętrznego EPG XMLTV/gzip w ustawieniach, również dla playlist bez własnego programu. Podany adres zastępuje EPG playlisty; puste pole przywraca źródła playlisty.
- Natychmiastowe przeładowanie EPG po zmianie ustawienia, bez ponownego pobierania playlisty.
- Poprawione uruchamianie ulubionych po zmianie wyboru źródła oraz nagrywanie i dodawanie odtwarzanego kanału do ulubionych po wczytaniu innej playlisty.
- Poprawione nazwy nagrań zawierające zastrzeżone nazwy urządzeń Windows z dodatkowym rozszerzeniem.

Archiwum wymaga obsługi po stronie dostawcy oraz poprawnych danych playlisty lub profilu ręcznego. Sam program EPG nie potwierdza dostępności nagrań. Szczegóły weryfikacji: [raport 1.1.0](docs/development/TEST_1.1.0.md).

## 1.0.0 — 2026-09-10

- Playlisty M3U/M3U8 z pliku i adresu URL, wiele źródeł i własne kopie lokalnych playlist.
- Wyszukiwanie, filtrowanie, sortowanie kanałów i trwałe ulubione.
- Odtwarzanie, pełny ekran, głośność, ścieżki audio i napisy.
- Program telewizyjny XMLTV/gzip z wyszukiwaniem audycji i wyborem dnia.
- Nagrywanie wideo do TS oraz audio do MP3, M4A/AAC, Opus, FLAC i WAV.
- Planowanie i anulowanie nagrań przez Harmonogram zadań Windows, także przy zamkniętym oknie aplikacji.
- Ustawienia folderu nagrań, formatu audio, bitrate, nazw plików i wybudzania.
- Samodzielny instalator Windows z .NET, LibVLC i pobieraniem zweryfikowanego FFmpeg.
- Licencja GNU GPL w wersji 3 lub nowszej, dołączone informacje prawne zależności i sumy SHA-256 instalatorów.

Publiczna numeracja zaczyna się od 1.0.0. Wcześniejsze lokalne numery 1.0–2.0.1 dotyczyły wersji roboczych. Ich historię zachowano w [archiwum](docs/development/CHANGELOG_INTERNAL.md).
