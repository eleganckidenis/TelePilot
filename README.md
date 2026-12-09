# TelePilot

[Po polsku](#polski) · [English](#english) · [Pobierz / Download](https://github.com/eleganckidenis/TelePilot/releases/latest)

## Polski

TelePilot to bezpłatny odtwarzacz telewizji internetowej (IPTV) na Windows i macOS, przystosowany do obsługi klawiaturą i czytnikiem ekranu. Do oglądania potrzebujesz własnej playlisty IPTV w pliku M3U lub M3U8 albo pod adresem HTTP lub HTTPS. Kanały i ewentualny abonament uzyskasz od dostawcy IPTV.

Instrukcja dotyczy wersji 2.1.9.

### Instalacja

Na stronie pobierania wybierz pakiet odpowiedni dla swojego komputera.

- **Windows 10 (22H2) lub Windows 11 na komputerze z procesorem Intel lub AMD.** Uruchom instalator, którego nazwa kończy się na `-win-x64-setup.exe`.
- **Windows 11 na komputerze z procesorem ARM, np. Snapdragon.** Uruchom instalator, którego nazwa kończy się na `-win-arm64-setup.exe`.
- **macOS 14 lub nowszy na Macu z Apple Silicon.** Otwórz plik z końcówką `-Apple-Silicon.dmg`, przeciągnij TelePilot do folderu **Programy** i wysuń obraz dysku. Uruchom TelePilot z folderu **Programy**.

W Finderze możesz też zaznaczyć TelePilot w oknie obrazu i go skopiować (`Command+C`), otworzyć folder **Programy** (`Command+Shift+A`) i wkleić aplikację (`Command+V`).

Instalatory Windows są dostarczane bez podpisu cyfrowego i wymagają uprawnień administratora. Jeśli na komputerze brakuje FFmpeg, instalator pobierze go z internetu. Aplikacja na Maca ma podpis ad hoc bez notaryzacji Apple. Sumy kontrolne SHA-256 znajdziesz na stronie wydania.

Jeśli macOS zablokuje pierwsze uruchomienie kopii pobranej z GitHuba, przejdź do **Ustawienia systemowe → Prywatność i ochrona → Otwórz mimo to**, a następnie potwierdź **Otwórz**. [Instrukcja Apple](https://support.apple.com/pl-pl/102445)

### Pierwsze uruchomienie

1. Wybierz język i naciśnij **Dalej**. TelePilot automatycznie otworzy **Menedżer playlist**. Później otworzysz go z menu **Plik** albo skrótem `Ctrl+Shift+P` w Windows lub `Command+Shift+L` na Macu.
2. W Windows wybierz **Dodaj plik…** lub **Dodaj URL…**. Na Macu wybierz **Dodaj z pliku…** lub **Dodaj z URL…**. Wskaż i otwórz plik playlisty. Jeśli dodajesz adres, wklej pełny adres od dostawcy i wybierz **Dodaj**.
3. Zamknij menedżera. W zakładce **TV na żywo** przejdź do listy, zaznacz kanał strzałkami i naciśnij `Enter`. Pole **Szukaj kanałów** pozwala zawęzić listę.

Aby przełączyć playlistę, w Windows zaznacz ją w menedżerze i wybierz **Wczytaj źródło**. Na Macu użyj listy **Aktywna playlista**. W obu systemach `F5` w menedżerze odświeża wybraną playlistę.

### Odtwarzanie i obsługa klawiaturą

`Tab` i `Shift+Tab` przenoszą fokus między kontrolkami. W Windows uaktywnisz pasek menu klawiszem `Alt` lub `F10`. Na Macu z VoiceOver przejdziesz do niego skrótem `VO+M`. Domyślnie VO to `Control+Option` albo `Caps Lock`. [Nawigacja po pasku menu z VoiceOver](https://support.apple.com/pl-pl/guide/voiceover/mchlp2748/mac)

| Czynność | Windows | macOS |
| --- | --- | --- |
| Wstrzymaj lub wznów, jeśli pozwala na to transmisja | `Spacja` w odtwarzaczu | `Spacja` w odtwarzaczu |
| Zatrzymaj odtwarzanie | `Ctrl+S` | `Command+S` |
| Pokaż lub ukryj listę podczas odtwarzania | `Ctrl+L` | `Command+L` |
| Przełącz kanał w odtwarzaczu | `Page Up` lub `Page Down` | `Page Up` lub `Page Down` |
| Zmień głośność | `Ctrl` i strzałka w górę lub w dół | `Command` i strzałka w górę lub w dół |
| Wycisz lub przywróć dźwięk | `Ctrl+M` | `Command+M` |
| Wybierz ścieżkę dźwiękową | `Ctrl+T` | `Command+T` |
| Wybierz napisy | `Ctrl+Shift+T` | `Command+Shift+T` |
| Przełącz pełny ekran | `F11` | `F11` lub `Control+Command+F` |

Na pełnym ekranie w Windows naciśnij `Tab` lub `Shift+Tab`, aby pokazać kontrolki odtwarzacza. `Escape` kończy tryb pełnoekranowy na obu platformach. Więcej skrótów znajdziesz w **Pomoc → Skróty klawiszowe**.

### Ulubione

- **Windows.** Zaznacz kanał na liście, naciśnij `Shift+F10` i wybierz **Dodaj do ulubionych**. Zakładkę **Ulubione** otworzysz skrótem `Ctrl+2`.
- **macOS.** Włącz kanał i wybierz **Ulubione → Dodaj odtwarzany kanał**. Do zakładki **Ulubione** przejdziesz skrótem `Command+2`.

Aby usunąć kanał, w Windows otwórz zakładkę **Ulubione** i wybierz przycisk **Zarządzaj ulubionymi…**, odczytywany jako **Zarządzaj ulubionymi kanałami**. Na Macu wybierz **Ulubione → Zarządzaj ulubionymi…**. Zaznacz kanały i wybierz **Usuń zaznaczone**.

### Program telewizyjny i archiwum

- **Program telewizyjny (EPG).** W Windows wybierz **Widok → Program telewizyjny…** (`Ctrl+E`). Na Macu wybierz **Odtwarzanie → Program telewizyjny…** (`Command+E`). Wybierz kanał i dzień. W Windows użyj **Pokaż dzień**. `F5` odświeża dane w otwartym programie TV.
- **Osobny adres EPG.** Otwórz **Ustawienia** z menu **Plik** w Windows lub **TelePilot** na Macu. Wpisz adres XMLTV od dostawcy. Czytnik odczyta pole jako **Zewnętrzny adres EPG XMLTV, opcjonalnie** w Windows lub **Zewnętrzny adres EPG, opcjonalnie** na Macu. Zapisz ustawienia. Puste pole przywraca EPG z playlisty. Jeśli TelePilot w Windows oznaczy adres jako prywatny, wpisz go po każdym uruchomieniu programu.
- **Archiwum.** Jeśli dostawca udostępnia archiwum i program TV dla danego kanału, otwórz zakładkę **Archiwum** (`Ctrl+3` w Windows, `Command+3` na Macu). Wybierz kanał i dzień. W Windows możesz wczytać listę przyciskiem **Pokaż dzień**. Zaznacz zakończoną audycję i naciśnij `Enter` lub wybierz **Odtwórz z archiwum**.

### Nagrywanie

1. Aby nagrać oglądany kanał, w menu **Nagrywanie** wybierz **Nagraj wideo w formacie TS** lub **Nagraj audio**. Zakończ nagranie poleceniem **Zatrzymaj nagrywanie**.
2. Aby zaplanować nagranie, zaznacz kanał i wybierz **Nagrywanie → Zaplanuj nagrywanie…**. Możesz też wybrać audycję w programie TV i użyć **Zaplanuj nagranie…**. Sprawdź kanał oraz godziny rozpoczęcia i zakończenia.
3. W trybie **Wideo w oryginalnym formacie TS** w Windows lub **Oryginalny TS** na Macu TelePilot zapisuje obraz i wszystkie dostępne ścieżki audio w jednym pliku `.ts`. Jeśli planujesz nagranie audio, wybierz **Tylko audio** w Windows lub tryb **Audio** na Macu i wskaż ścieżkę dźwiękową kanału. Zapisz zadanie przyciskiem **Zaplanuj**.

Format pliku audio i folder zapisu wybierzesz w ustawieniach nagrywania. Otwórz **Nagrywanie → Zaplanowane nagrania…**, aby sprawdzić stan zadań, odczytać błędy lub anulować nagranie. TelePilot może być zamknięty. Na czas nagrania pozostań zalogowany i zostaw komputer włączony. Na Macu dopilnuj też, by system pozostał aktywny.

### Ustawienia

- **Język.** W Windows otwórz **Plik → Ustawienia…**, zapisz wybór języka, zamknij TelePilot i uruchom go ponownie. Na Macu otwórz **TelePilot → Ustawienia…** (`Command+,`), wybierz język i użyj **Zapisz i uruchom ponownie**.
- **Głośność w Windows.** W **Plik → Ustawienia… → Dźwięk odtwarzacza** możesz włączyć **Zezwalaj na głośność do 200 procent**. Domyślny limit to 100%. Opcja podnosi limit, a bieżącą głośność nadal ustawiasz suwakiem lub skrótami.
- **Jakość transmisji HLS.** W ustawieniach możesz podać limit w Mb/s. Wartość `0` oznacza brak limitu. TelePilot może przekroczyć ustawioną wartość w transmisjach z osobnymi ścieżkami dźwięku lub napisów.

### Aktualizacje

TelePilot sprawdza aktualizacje przy starcie. Możesz także wybrać **Pomoc → Sprawdź aktualizacje…**. Jeśli znajdzie nową wersję, pokaże jej numer i opis zmian. Wybierz **Pobierz** albo **Później**. Po błędzie pobierania możesz ponowić próbę lub otworzyć stronę pobierania.

- **Windows.** Po sprawdzeniu pobranego pakietu TelePilot zamknie się i pokaże się okno z postępem instalacji. Jeśli Windows poprosi o zgodę administratora, zatwierdź instalację. Po zakończeniu TelePilot uruchomi się ponownie.
- **macOS.** Po pobraniu wybierz **OK**, aby otworzyć obraz dysku i zamknąć TelePilot. Przeciągnij nową kopię do folderu **Programy**, potwierdź zastąpienie aplikacji, wysuń obraz i uruchom TelePilot ponownie.

### Gdy coś nie działa

- **Lista kanałów jest pusta lub nieaktualna.** Sprawdź adres otrzymany od dostawcy i odśwież źródło w menedżerze. Po nieudanym odświeżeniu TelePilot zachowuje ostatnią działającą kopię, jeśli jest dostępna.
- **Transmisja się urywa.** TelePilot sam dopasowuje buforowanie i próbuje wznowić połączenie po awarii. Po powrocie do listy zaznacz kanał i naciśnij `Enter`, aby spróbować ponownie.
- **Aktualizacja się nie udaje.** Pobierz właściwy pakiet instalacyjny bezpośrednio ze strony wydania. [Najnowsze wydanie](https://github.com/eleganckidenis/TelePilot/releases/latest)

[Historia wydań](https://github.com/eleganckidenis/TelePilot/releases) · [Zgłoś błąd](https://github.com/eleganckidenis/TelePilot/issues) · [Licencja](LICENSE) · [Wesprzyj rozwój](https://revolut.me/michao077)

## English

TelePilot is a free internet TV (IPTV) player for Windows and macOS with keyboard and screen reader support. To watch TV, use an M3U or M3U8 playlist supplied as a file or available at an HTTP or HTTPS address. Your IPTV provider supplies the channels and any subscription you need.

This guide covers version 2.1.9.

### Install

On the download page, choose the package for your computer.

- **Windows 10 (22H2) or Windows 11 on an Intel or AMD PC.** Run the installer whose name ends in `-win-x64-setup.exe`.
- **Windows 11 on a PC with an ARM processor such as Snapdragon.** Run the installer whose name ends in `-win-arm64-setup.exe`.
- **macOS 14 or later on an Apple Silicon Mac.** Open the file ending in `-Apple-Silicon.dmg`, drag TelePilot to **Applications**, and eject the disk image. Open TelePilot from **Applications**.

In Finder, you can also select TelePilot in the disk image and copy it (`Command+C`), open **Applications** (`Command+Shift+A`), and paste the app (`Command+V`).

The Windows installers are unsigned and require administrator access. If FFmpeg is missing, Windows Setup downloads it over the internet. The Mac app is signed ad hoc and has no Apple notarization. SHA-256 checksums are available on the release page.

If macOS blocks the copy downloaded from GitHub on the first attempt, go to **System Settings → Privacy & Security → Open Anyway**, then confirm with **Open**. [Apple instructions](https://support.apple.com/en-us/102445)

### First launch

1. Choose a language and select **Continue**. TelePilot opens **Playlist Manager** automatically. To open it again later, use the **File** menu or press `Ctrl+Shift+P` on Windows or `Command+Shift+L` on Mac.
2. On Windows, choose **Add file…** or **Add URL…**. On Mac, choose **Add from File…** or **Add from URL…**. Select and open the playlist file. If you are adding a URL, paste the full address from your provider and choose **Add**.
3. Close Playlist Manager. On the **Live TV** tab, move to the list, select a channel with the arrow keys, and press `Enter`. Use the channel search field to narrow down the list.

To switch playlists on Windows, select one in Playlist Manager and choose **Load source**. On Mac, use the **Active playlist** list. In Playlist Manager on either system, press `F5` to refresh the selected playlist.

### Playback and keyboard controls

Press `Tab` and `Shift+Tab` to move between controls. On Windows, press `Alt` or `F10` to activate the menu bar. On Mac with VoiceOver, use `VO+M` to move to the menu bar. By default, VO is `Control+Option` or `Caps Lock`. [VoiceOver navigation commands](https://support.apple.com/guide/voiceover/navigation-commands-cpvokys04/10/mac/27)

| Action | Windows | macOS |
| --- | --- | --- |
| Pause or resume if the stream allows it | `Space` in the player | `Space` in the player |
| Stop playback | `Ctrl+S` | `Command+S` |
| Show or hide the list during playback | `Ctrl+L` | `Command+L` |
| Switch channels in the player | `Page Up` or `Page Down` | `Page Up` or `Page Down` |
| Adjust volume | `Ctrl` with Up or Down Arrow | `Command` with Up or Down Arrow |
| Mute or unmute | `Ctrl+M` | `Command+M` |
| Choose an audio track | `Ctrl+T` | `Command+T` |
| Choose subtitles | `Ctrl+Shift+T` | `Command+Shift+T` |
| Toggle full screen | `F11` | `F11` or `Control+Command+F` |

In full screen on Windows, press `Tab` or `Shift+Tab` to reveal the playback controls. Press `Escape` to leave full screen on either platform. For more shortcuts, open **Help → Keyboard Shortcuts**.

### Favorites

- **Windows.** Select a channel in the list, press `Shift+F10`, and choose **Add to favorites**. Press `Ctrl+2` to open the **Favorites** tab.
- **macOS.** Play the channel and choose **Favorites → Add Current Channel**. Press `Command+2` to open the **Favorites** tab.

To remove a channel on Windows, open the **Favorites** tab and choose **Manage favorites…**, announced as **Manage favorite channels**. On Mac, choose **Favorites → Manage Favorites…**. Mark the channels and choose **Remove selected**.

### TV guide and catch-up

- **TV guide (EPG).** On Windows, choose **View → TV guide…** (`Ctrl+E`). On Mac, choose **Playback → TV Guide…** (`Command+E`). Choose a channel and a date. On Windows, use **Show day**. Press `F5` to refresh the open guide.
- **Separate guide address.** Open **Settings** from the **File** menu on Windows or the **TelePilot** menu on Mac. Enter the XMLTV address from your provider. The screen reader announces the field as **External XMLTV EPG address (optional)** on Windows or **External guide URL, optional** on Mac. Save your settings. Clear the field to use the playlist's guide again. If TelePilot identifies the address as private on Windows, enter it each time you restart the app.
- **Catch-up.** If your provider offers catch-up and guide data for the channel, open **Archive** on Windows (`Ctrl+3`) or **Catch-up** on Mac (`Command+3`). Choose a channel and a date. On Windows, you can load the list with **Show day**. Select a completed show and press `Enter` or choose **Play from archive** on Windows or **Play from Catch-up** on Mac.

### Recording

1. To record the channel you are watching, open **Recording** and choose **Record video in TS format** on Windows, **Record TS Video** on Mac, or **Record audio** on either system. Use **Stop recording** to finish.
2. To schedule a recording, select a channel and choose **Recording → Schedule Recording…**. You can also select a show in the TV guide and choose **Schedule a recording…** on Windows or **Schedule Recording…** on Mac. Check the channel and the start and end times.
3. **Video in the original TS format** on Windows and **Original TS** on Mac save video and all available audio tracks in one `.ts` file. To schedule an audio-only recording, choose **Audio only** on Windows or the **Audio** option on Mac, then select the channel's audio track. Choose **Schedule** to save the job.

Set the audio file format and save location in the recording settings. Choose **Recording → Scheduled Recordings…** to check jobs, see errors, or cancel a recording. TelePilot can be closed. Keep your computer on and stay signed in for the recording. If you're on a Mac, keep it awake.

### Settings

- **Language.** On Windows, open **File → Settings…**, save your language choice, close TelePilot, and reopen it. On Mac, open **TelePilot → Settings…** (`Command+,`), choose a language, and select **Save and Restart**.
- **Volume on Windows.** In **File → Settings… → Playback audio**, you can turn on **Allow volume up to 200 percent**. The default limit is 100%. This raises the limit, and you still control the current volume with the slider or shortcuts.
- **HLS streaming quality.** In Settings, you can set a limit in Mbps. Enter `0` for unlimited. TelePilot may exceed your limit for streams with separate audio or subtitle tracks.

### Updates

TelePilot checks for updates at startup. You can also choose **Help → Check for Updates…**. If it finds a new version, it shows the version number and release notes. Choose **Download** or **Later**. If the download fails, you can retry it or open the download page.

- **Windows.** After verifying the downloaded package, TelePilot closes and an installation progress window appears. If Windows requests administrator approval, approve the installation. TelePilot reopens when installation finishes.
- **macOS.** After downloading, choose **OK** to open the disk image and quit TelePilot. Drag the new copy to **Applications**, confirm the replacement, eject the disk image, and reopen TelePilot.

### Troubleshooting

- **The channel list is empty or out of date.** Check the address from your provider and refresh the source in Playlist Manager. If the refresh fails, TelePilot keeps the last working copy when one is available.
- **Playback cuts out.** TelePilot adjusts buffering automatically and tries to reconnect after a connection failure. If it returns to the list, select the channel and press `Enter` to try again.
- **An update fails.** Download the installation package for your system directly from the release page. [Latest release](https://github.com/eleganckidenis/TelePilot/releases/latest)

[Release history](https://github.com/eleganckidenis/TelePilot/releases) · [Report an issue](https://github.com/eleganckidenis/TelePilot/issues) · [License](LICENSE) · [Support development](https://revolut.me/michao077)
