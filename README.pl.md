# TelePilot

[English](README.md) · [Pobierz](https://github.com/eleganckidenis/TelePilot/releases/latest)

TelePilot to bezpłatny odtwarzacz IPTV na Windows i macOS, przystosowany do obsługi klawiaturą. Dodaj własną playlistę M3U lub M3U8, aby oglądać telewizję na żywo, sprawdzać program, zapisywać ulubione kanały i nagrywać audycje. Archiwum działa, jeśli udostępnia je dostawca IPTV.

## Instalacja

- **Windows 10 (22H2) lub Windows 11, Intel/AMD:** Uruchom instalator `win-x64-setup.exe`. Wymagane są uprawnienia administratora.
- **Windows 11, ARM64 (Snapdragon i inne procesory ARM):** Uruchom instalator `win-arm64-setup.exe`.
- **macOS 14 lub nowszy, Apple Silicon:** Otwórz plik `Apple-Silicon.dmg` i przeciągnij TelePilot do folderu Programy.

Instalator Windows nie jest podpisany cyfrowo. Aplikacja na Maca ma podpis ad-hoc bez notaryzacji Apple. Sumy SHA-256 są dostępne na stronie pobierania.

## Pierwsze uruchomienie

1. Wybierz język. Domyślnie TelePilot korzysta z języka systemu, a dla pozostałych języków używa angielskiego. Wybór możesz zmienić w **Ustawieniach**. Na Macu wybierz **Zapisz i uruchom ponownie**. Na Windows zapisz wybór i otwórz TelePilot ponownie.
2. W **Plik → Menedżer playlist** dodaj playlistę z pliku lub adresu internetowego. To okno otwiera się automatycznie przy pierwszym uruchomieniu.
3. Wybierz kanał i naciśnij **Enter**. Listę skrótów znajdziesz w menu **Pomoc**.

**Oryginalny TS** zapisuje wszystkie dostępne ścieżki audio w jednym pliku. W planerze wybierz **Oryginalny TS** lub **Audio**. W trybie audio wskaż ścieżkę kanału. Format pliku audio możesz zmienić w **Ustawieniach**.

TelePilot sprawdza aktualizacje przy uruchomieniu. Możesz też wybrać **Pomoc → Sprawdź aktualizacje**. Gdy aktualizacja jest dostępna, okno podaje numer wersji i opis zmian przed wyborem **Pobierz** lub **Później**. Pobieranie można anulować lub ponowić, a TelePilot weryfikuje pobraną paczkę.

Na Windows po pobraniu aktualizacji TelePilot się zamknie. Windows może poprosić o zgodę administratora. Okno pokaże postęp instalacji, po której TelePilot uruchomi się ponownie. Aktualizacja z wersji 2.1.3 lub starszej korzysta jednorazowo z jej dotychczasowego instalatora. Na Macu kliknij **OK** po pobraniu, aby otworzyć obraz instalacyjny i zamknąć TelePilota.

Starsze wersje, w tym 2.0.2, pokazują komunikat dopiero po pobraniu całego instalatora. Jeśli komunikat się nie pojawia, możesz zainstalować bieżącą wersję ze [strony pobierania](https://github.com/eleganckidenis/TelePilot/releases/latest).

Na Windows w ustawieniach odtwarzania możesz zwiększyć limit głośności do 200%. Samo włączenie opcji nie podnosi głośności. Zwiększaj ją stopniowo, zwłaszcza w słuchawkach.

Buforowanie sieciowe dopasowuje się automatycznie do warunków odtwarzania. Gdy strumień się zakończy lub sześć prób ponownego połączenia nie powiedzie się, TelePilot wraca do listy kanałów.

TelePilot nie dostarcza kanałów, playlist ani abonamentu IPTV.

[Historia zmian](CHANGELOG.md) · [Zgłoś błąd](https://github.com/eleganckidenis/TelePilot/issues) · [Licencja](LICENSE) · [Wesprzyj rozwój](https://revolut.me/michao077)
