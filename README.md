# TelePilot

[Po polsku](#polski) · [English](#english) · [Pobierz / Download](https://github.com/eleganckidenis/TelePilot/releases/latest)

## Polski

TelePilot to bezpłatny odtwarzacz telewizji internetowej (IPTV) na Windows i macOS. Program obsłużysz klawiaturą. Możesz oglądać telewizję na żywo, przeglądać program TV, zapisywać ulubione kanały i nagrywać audycje. Jeśli Twój dostawca udostępnia archiwum, możesz też oglądać wcześniejsze emisje.

TelePilot nie udostępnia kanałów, list odtwarzania ani abonamentów IPTV. Do oglądania potrzebujesz własnej listy M3U lub M3U8.

### Instalacja

Pobierz pakiet odpowiedni dla swojego komputera ze [strony najnowszego wydania](https://github.com/eleganckidenis/TelePilot/releases/latest).

- **Windows 10 (22H2) lub Windows 11 na komputerze z procesorem Intel albo AMD:** uruchom instalator, którego nazwa kończy się na `win-x64-setup.exe`.
- **Windows 11 na komputerze z procesorem ARM, np. Snapdragon:** uruchom instalator, którego nazwa kończy się na `win-arm64-setup.exe`.
- **macOS 14 lub nowszy na Macu z układem Apple Silicon:** otwórz plik, którego nazwa kończy się na `Apple-Silicon.dmg`, i przeciągnij TelePilot do folderu **Programy**.

Instalacja w Windows wymaga uprawnień administratora. Instalatory Windows nie są podpisane cyfrowo. Aplikacja na macOS ma podpis ad hoc i nie przeszła notaryzacji Apple. Sumy kontrolne SHA-256 znajdziesz na stronie wydania.

### Pierwsze uruchomienie

1. Wybierz język. Domyślnie TelePilot wybiera język systemu, jeśli jest dostępny. W przeciwnym razie używa angielskiego. Język możesz później zmienić w **Ustawieniach**. Na Macu wybierz **Zapisz i uruchom ponownie**. W Windows zapisz zmianę, zamknij program i otwórz go ponownie.
2. Dodaj listę odtwarzania z pliku lub adresu internetowego. Przy pierwszym uruchomieniu **Menedżer playlist** otworzy się automatycznie. Później znajdziesz go w menu **Plik**.
3. Wybierz kanał i naciśnij **Enter**. Skróty klawiaturowe znajdziesz w menu **Pomoc**.

### Głośność

W wydaniu 2.1.8 w **ustawieniach odtwarzania w Windows** możesz zwiększyć maksymalną głośność ze 100% do 200%. Samo włączenie tej opcji nie zmienia bieżącej głośności. Zwiększaj ją stopniowo, zwłaszcza w słuchawkach.

### Buforowanie i utrata połączenia

TelePilot automatycznie dostosowuje buforowanie do połączenia. Jeśli transmisja się skończy lub sześć prób wznowienia połączenia się nie powiedzie, program wróci do listy kanałów.

### Aktualizacje

TelePilot sprawdza aktualizacje przy starcie. Możesz też wybrać **Pomoc → Sprawdź aktualizacje**. Jeśli jest dostępna nowa wersja, program pokaże jej numer i opis zmian. Wybierz **Pobierz** albo **Później**. Pobieranie możesz anulować lub ponowić. TelePilot sprawdza pobrany pakiet przed instalacją. Na Macu po pobraniu wybierz **OK**, aby zamknąć TelePilot i otworzyć obraz instalacyjny.

Starsze wersje, w tym 2.0.2, pokazują powiadomienie dopiero po pobraniu całego instalatora. Jeśli powiadomienie się nie pojawia, pobierz aktualny instalator ze [strony wydań](https://github.com/eleganckidenis/TelePilot/releases/latest).

[Historia zmian](CHANGELOG.md) · [Zgłoś błąd](https://github.com/eleganckidenis/TelePilot/issues) · [Licencja](LICENSE) · [Wesprzyj rozwój](https://revolut.me/michao077)

## English

TelePilot is a free, keyboard-friendly IPTV player for Windows and Mac. You can watch live TV, browse the programme guide, save favourites and record shows. Catch-up is available when your IPTV provider supports it.

TelePilot does not provide channels, playlists or IPTV subscriptions. You need your own M3U or M3U8 playlist to watch TV.

### Install

- **Windows 10 (22H2) or Windows 11, Intel/AMD:** Run the `win-x64-setup.exe` installer. Administrator access is required.
- **Windows 11, ARM64 (Snapdragon and other ARM processors):** Run the `win-arm64-setup.exe` installer.
- **macOS 14 or later, Apple Silicon:** Open the `Apple-Silicon.dmg` file and drag TelePilot to Applications.

The Windows installer is unsigned. The Mac app is signed ad hoc and has no Apple notarization. SHA-256 checksums are provided on the download page.

### Get started

1. On your first launch, choose a language. TelePilot uses the system language by default, with English as the fallback. To change it later, open **Settings**. On Mac, use **Save and Restart**. On Windows, save your choice and reopen TelePilot.
2. In **File → Playlist Manager**, add a playlist from a file or web address. This window opens automatically the first time you use TelePilot.
3. Choose a channel and press **Enter**. See **Help** for keyboard shortcuts.

### Volume

In release 2.1.8 on Windows, playback settings let you raise the volume limit from 100% to 200%. Enabling the option does not change the current volume. Increase it gradually, especially when using headphones.

### Buffering and connection loss

Network buffering adjusts automatically to playback conditions. When a stream ends or six reconnection retries fail, TelePilot returns to the channel list.

### Updates

TelePilot checks for a new release at startup. You can also use **Help → Check for Updates**. When an update is available, the window shows the version and release notes before you choose **Download** or **Later**. TelePilot verifies the downloaded installer and lets you cancel or retry the transfer. On Mac, click **OK** when the download is ready to open the disk image and quit TelePilot.

Older versions, including 2.0.2, show a notification only after downloading the complete installer. If no notification appears, you can install the latest version from the [download page](https://github.com/eleganckidenis/TelePilot/releases/latest).

[Changelog](CHANGELOG.md) · [Report an issue](https://github.com/eleganckidenis/TelePilot/issues) · [License](LICENSE) · [Support development](https://revolut.me/michao077)
