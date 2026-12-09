# TelePilot

[English](README.md#english) · [Pobierz](https://github.com/eleganckidenis/TelePilot/releases/latest)

TelePilot to bezpłatny odtwarzacz telewizji internetowej (IPTV) na Windows i macOS, przystosowany do obsługi klawiaturą i czytnikiem ekranu. Do oglądania potrzebujesz własnej playlisty IPTV w pliku M3U lub M3U8 albo pod adresem HTTP lub HTTPS. Kanały i ewentualny abonament uzyskasz od dostawcy IPTV.

Instrukcja dotyczy wersji 2.1.9.

## Instalacja

Na stronie pobierania wybierz pakiet odpowiedni dla swojego komputera.

- **Windows 10 (22H2) lub Windows 11 na komputerze z procesorem Intel lub AMD.** Uruchom instalator, którego nazwa kończy się na `-win-x64-setup.exe`.
- **Windows 11 na komputerze z procesorem ARM, np. Snapdragon.** Uruchom instalator, którego nazwa kończy się na `-win-arm64-setup.exe`.
- **macOS 14 lub nowszy na Macu z Apple Silicon.** Otwórz plik z końcówką `-Apple-Silicon.dmg`, przeciągnij TelePilot do folderu **Programy** i wysuń obraz dysku. Uruchom TelePilot z folderu **Programy**.

W Finderze możesz też zaznaczyć TelePilot w oknie obrazu i go skopiować (`Command+C`), otworzyć folder **Programy** (`Command+Shift+A`) i wkleić aplikację (`Command+V`).

Instalatory Windows są dostarczane bez podpisu cyfrowego i wymagają uprawnień administratora. Jeśli na komputerze brakuje FFmpeg, instalator pobierze go z internetu. Aplikacja na Maca ma podpis ad hoc bez notaryzacji Apple. Sumy kontrolne SHA-256 znajdziesz na stronie wydania.

Jeśli macOS zablokuje pierwsze uruchomienie kopii pobranej z GitHuba, przejdź do **Ustawienia systemowe → Prywatność i ochrona → Otwórz mimo to**, a następnie potwierdź **Otwórz**. [Instrukcja Apple](https://support.apple.com/pl-pl/102445)

## Pierwsze uruchomienie

1. Wybierz język i naciśnij **Dalej**. TelePilot automatycznie otworzy **Menedżer playlist**. Później otworzysz go z menu **Plik** albo skrótem `Ctrl+Shift+P` w Windows lub `Command+Shift+L` na Macu.
2. W Windows wybierz **Dodaj plik…** lub **Dodaj URL…**. Na Macu wybierz **Dodaj z pliku…** lub **Dodaj z URL…**. Wskaż i otwórz plik playlisty. Jeśli dodajesz adres, wklej pełny adres od dostawcy i wybierz **Dodaj**.
3. Zamknij menedżera. W zakładce **TV na żywo** przejdź do listy, zaznacz kanał strzałkami i naciśnij `Enter`. Pole **Szukaj kanałów** pozwala zawęzić listę.

Aby przełączyć playlistę, w Windows zaznacz ją w menedżerze i wybierz **Wczytaj źródło**. Na Macu użyj listy **Aktywna playlista**. W obu systemach `F5` w menedżerze odświeża wybraną playlistę.

## Odtwarzanie i obsługa klawiaturą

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

## Ulubione

- **Windows.** Zaznacz kanał na liście, naciśnij `Shift+F10` i wybierz **Dodaj do ulubionych**. Zakładkę **Ulubione** otworzysz skrótem `Ctrl+2`.
- **macOS.** Włącz kanał i wybierz **Ulubione → Dodaj odtwarzany kanał**. Do zakładki **Ulubione** przejdziesz skrótem `Command+2`.

Aby usunąć kanał, w Windows otwórz zakładkę **Ulubione** i wybierz przycisk **Zarządzaj ulubionymi…**, odczytywany jako **Zarządzaj ulubionymi kanałami**. Na Macu wybierz **Ulubione → Zarządzaj ulubionymi…**. Zaznacz kanały i wybierz **Usuń zaznaczone**.

## Program telewizyjny i archiwum

- **Program telewizyjny (EPG).** W Windows wybierz **Widok → Program telewizyjny…** (`Ctrl+E`). Na Macu wybierz **Odtwarzanie → Program telewizyjny…** (`Command+E`). Wybierz kanał i dzień. W Windows użyj **Pokaż dzień**. `F5` odświeża dane w otwartym programie TV.
- **Osobny adres EPG.** Otwórz **Ustawienia** z menu **Plik** w Windows lub **TelePilot** na Macu. Wpisz adres XMLTV od dostawcy. Czytnik odczyta pole jako **Zewnętrzny adres EPG XMLTV, opcjonalnie** w Windows lub **Zewnętrzny adres EPG, opcjonalnie** na Macu. Zapisz ustawienia. Puste pole przywraca EPG z playlisty. Jeśli TelePilot w Windows oznaczy adres jako prywatny, wpisz go po każdym uruchomieniu programu.
- **Archiwum.** Jeśli dostawca udostępnia archiwum i program TV dla danego kanału, otwórz zakładkę **Archiwum** (`Ctrl+3` w Windows, `Command+3` na Macu). Wybierz kanał i dzień. W Windows możesz wczytać listę przyciskiem **Pokaż dzień**. Zaznacz zakończoną audycję i naciśnij `Enter` lub wybierz **Odtwórz z archiwum**.

## Nagrywanie

1. Aby nagrać oglądany kanał, w menu **Nagrywanie** wybierz **Nagraj wideo w formacie TS** lub **Nagraj audio**. Zakończ nagranie poleceniem **Zatrzymaj nagrywanie**.
2. Aby zaplanować nagranie, zaznacz kanał i wybierz **Nagrywanie → Zaplanuj nagrywanie…**. Możesz też wybrać audycję w programie TV i użyć **Zaplanuj nagranie…**. Sprawdź kanał oraz godziny rozpoczęcia i zakończenia.
3. W trybie **Wideo w oryginalnym formacie TS** w Windows lub **Oryginalny TS** na Macu TelePilot zapisuje obraz i wszystkie dostępne ścieżki audio w jednym pliku `.ts`. Jeśli planujesz nagranie audio, wybierz **Tylko audio** w Windows lub tryb **Audio** na Macu i wskaż ścieżkę dźwiękową kanału. Zapisz zadanie przyciskiem **Zaplanuj**.

Format pliku audio i folder zapisu wybierzesz w ustawieniach nagrywania. Otwórz **Nagrywanie → Zaplanowane nagrania…**, aby sprawdzić stan zadań, odczytać błędy lub anulować nagranie. TelePilot może być zamknięty. Na czas nagrania pozostań zalogowany i zostaw komputer włączony. Na Macu dopilnuj też, by system pozostał aktywny.

## Ustawienia

- **Język.** W Windows otwórz **Plik → Ustawienia…**, zapisz wybór języka, zamknij TelePilot i uruchom go ponownie. Na Macu otwórz **TelePilot → Ustawienia…** (`Command+,`), wybierz język i użyj **Zapisz i uruchom ponownie**.
- **Głośność w Windows.** W **Plik → Ustawienia… → Dźwięk odtwarzacza** możesz włączyć **Zezwalaj na głośność do 200 procent**. Domyślny limit to 100%. Opcja podnosi limit, a bieżącą głośność nadal ustawiasz suwakiem lub skrótami.
- **Jakość transmisji HLS.** W ustawieniach możesz podać limit w Mb/s. Wartość `0` oznacza brak limitu. TelePilot może przekroczyć ustawioną wartość w transmisjach z osobnymi ścieżkami dźwięku lub napisów.

## Aktualizacje

TelePilot sprawdza aktualizacje przy starcie. Możesz także wybrać **Pomoc → Sprawdź aktualizacje…**. Jeśli znajdzie nową wersję, pokaże jej numer i opis zmian. Wybierz **Pobierz** albo **Później**. Po błędzie pobierania możesz ponowić próbę lub otworzyć stronę pobierania.

- **Windows.** Po sprawdzeniu pobranego pakietu TelePilot zamknie się i pokaże się okno z postępem instalacji. Jeśli Windows poprosi o zgodę administratora, zatwierdź instalację. Po zakończeniu TelePilot uruchomi się ponownie.
- **macOS.** Po pobraniu wybierz **OK**, aby otworzyć obraz dysku i zamknąć TelePilot. Przeciągnij nową kopię do folderu **Programy**, potwierdź zastąpienie aplikacji, wysuń obraz i uruchom TelePilot ponownie.

## Gdy coś nie działa

- **Lista kanałów jest pusta lub nieaktualna.** Sprawdź adres otrzymany od dostawcy i odśwież źródło w menedżerze. Po nieudanym odświeżeniu TelePilot zachowuje ostatnią działającą kopię, jeśli jest dostępna.
- **Transmisja się urywa.** TelePilot sam dopasowuje buforowanie i próbuje wznowić połączenie po awarii. Po powrocie do listy zaznacz kanał i naciśnij `Enter`, aby spróbować ponownie.
- **Aktualizacja się nie udaje.** Pobierz właściwy pakiet instalacyjny bezpośrednio ze strony wydania. [Najnowsze wydanie](https://github.com/eleganckidenis/TelePilot/releases/latest)

[Historia wydań](https://github.com/eleganckidenis/TelePilot/releases) · [Zgłoś błąd](https://github.com/eleganckidenis/TelePilot/issues) · [Licencja](LICENSE) · [Wesprzyj rozwój](https://revolut.me/michao077)
