# Circle Empires — Mod Multiplayer

Mod multiplayer (LAN / bezpośrednie IP) z autorytatywnym modelem **Host–Klient** do gry **Circle Empires** (Unity `2018.3`, x86, Mono `.NET 3.5`), zbudowany w oparciu o **BepInEx 5 (x86)** i **Harmony**.

[![Najnowsze wydanie](https://img.shields.io/github/v/release/Tukan0/CircleEmpiresMP)](https://github.com/Tukan0/CircleEmpiresMP/releases/latest)
[![Licencja: MIT](https://img.shields.io/badge/licencja-MIT-blue.svg)](LICENSE)
![Platforma](https://img.shields.io/badge/platform-Windows-0078D6?logo=windows&logoColor=white)
![Framework](https://img.shields.io/badge/framework-BepInEx%205%20(x86)%20%2B%20Harmony-blueviolet)
![Domyślny port](https://img.shields.io/badge/port-TCP%2025565-2ea44f)

[English](README.md) | **Polski**

---

## O projekcie

Mod dodaje pełnoprawny tryb wieloosobowy w czasie rzeczywistym do gry **Circle Empires** przez **LAN**, **bezpośrednie IP** lub sieci wirtualne takie jak **Radmin VPN** i **ZeroTier**. Wykorzystuje **autorytatywną architekturę Host–Klient (TCP, domyślny port `25565`)**, snapshoty deltowe 20 Hz oraz interpolację pozycji po stronie klienta.

Oryginalne pliki gry **nie są modyfikowane** — wszystkie komponenty instalują się addytywnie w katalogu `BepInEx` i można je w każdej chwili czysto odinstalować.

---

## Tryby gry

Przed rozpoczęciem meczu w lobby moda (Menu Główne lub klawisz **`F8`**) Host wybiera jeden z trzech trybów:

| Tryb | Relacja między graczami | Ekonomia i badania | Mgła wojny | Cel rozgrywki |
| :--- | :--- | :--- | :--- | :--- |
| **Archon Co-op** | Wspólne imperium vs AI (2–4 graczy) | Wspólna | Wspólna | Wspólne pokonanie AI / realizacja celu mapy |
| **Osobne Imperia — PvP** | Wrogowie (FFA 2–4 graczy) | Osobna | Osobna dla gracza | Eliminacja rywali lub zdobycie wszystkich kół |
| **Osobne Imperia — Sojusz (Co-op)** | Sojusznicy vs AI (2–4 graczy) | Osobna | Osobna dla gracza | Wspólne pokonanie AI / bossa |

- **Archon Co-op:** Host i Klienci (do 4 osób łącznie) wspólnie sterują tym samym królestwem — współdzielą zasoby, koła, badania, selekcję i rozkazy (ruch, atak, rekrutacja, budowa, ulepszenia).
- **Osobne Imperia — PvP (FFA 2–4 graczy):** Każdy gracz startuje w osobnym narożnym kole z własnym liderem, ekonomią (drewno / jedzenie / złoto), selekcją, badaniami i mgłą wojny. Wyeliminowani gracze przechodzą w tryb obserwatora bez mgły wojny.
- **Osobne Imperia — Sojusz (Co-op, 2–4 graczy):** Każdy gracz prowadzi niezależne królestwo z własnym liderem, ekonomią, selekcją i mgłą wojny. Friendly fire, obrażenia obszarowe (splash) i negatywne statusy wobec sojusznika są wyłączone; sojusznicy nie przejmują nawzajem swoich kół, a bramy sojusznika otwierają się dla jednostek partnera. Porażka następuje dopiero po upadku **wszystkich** imperiów.

---

## Najważniejsze funkcje

- **Do 4 graczy jednocześnie:** Host + do 3 Klientów (`P4–P7`) z niezależną mgłą wojny, osobną ekonomią, trybem obserwatora po eliminacji oraz możliwością wyrzucenia gracza przez Hosta.
- **Natywny przycisk w menu głównym i lobby Unity uGUI:** Natywny przycisk **`Multiplayer`** znajduje się bezpośrednio w pergaminowej ramce menu głównego (pod `New Game`, przed `Load`) — bez automatycznej nakładki przy starcie gry (`F8` nadal działa jako szybki przełącznik). Całe lobby jest zbudowane w natywnym Unity uGUI z oryginalną czcionką gry (`Signika-Bold`), ramkami, przyciskami, animacjami hover i dźwiękiem kliknięcia: wyszukiwarka LAN / Radmin VPN / ZeroTier (`UDP 25566`), zapisywane nicki i ustawienia, czat w lobby, Kopiuj IP, **portrety 19 liderów (w tym nowego lidera Tukana Króla Dżungli)** i **pływające opisy z bonusami**.
- **Nowy lider — Tukan Król Dżungli i latający zwiadowca:** Odblokowany od razu, z ramkowanym portretem w stylu Circle Empires, `+35%` łupu za zabójstwa, `+20%` szybkości robotników, `-20%` kosztu ulepszania jednostek za zasoby oraz unikalną latającą jednostką **`Toucan` → `Royal Toucan`** — swobodnie lata poza kołami i zdejmuje mgłę wojny, macha skrzydłami wyraźnie nad cieniem na ziemi, jest odporna na ataki wręcz, wieże ignorują ją poza kołem (strzelają nad kołem), a jednostki dystansowe mogą ją zestrzelić w zasięgu.
- **Ulepszanie jednostek za zasoby (`U` / `Shift+U`):** Ulepszaj dowolną własną jednostkę mobilną za Drewno/Jedzenie/Złoto (rabat do `-75%` za postęp XP oraz dodatkowe `-20%` dla Tukana) z paska kontekstowego na dole ekranu lub skrótem `U` / `Shift+U` zarówno w Multiplayer (autorytet Hosta, przełącznik w lobby), jak i w Singleplayer.
- **Duże mapy (aż do 225 kół):** Nowe rozmiary w lobby — **`XXL 9×9` (81 kół)**, **`Huge 12×12` (144 koła)** i **`Epic 15×15` (225 kół)** — z automatycznym skalowaniem maksymalnego zoomu kamery oraz limitem pakietu `8 MB`.
- **Autorytatywny transport TCP** na domyślnym porcie **`25565`** z ramkowaniem pakietów i sprawdzaniem wersji moda (`Protokół v6`).
- **Nieblokująca pauza i powrót do meczu:** otwarcie menu `ESC` lub wyjście z gry nie zatrzymuje pozostałych graczy; rozłączony gracz może wrócić do trwającej rozgrywki (`Wróć do gry` w HUD/Lobby).
- **Współpraca w trybie Sojusz (Co-op):** jednostki przechodzą przez bramy sojusznika, medycy leczą rannych sojuszników, a gracze mogą przekazywać sobie **zasoby** (panel `Zasoby` w HUD: Drewno / Jedzenie / Złoto).
- **Płynna synchronizacja:** snapshoty deltowe 20 Hz, liniowa interpolacja ruchu jednostek i pocisków po stronie klienta, synchronizacja animacji chodzenia/ataku oraz wizualizacji ataków wręcz, dystansowych i cząsteczkowych.
- **Obsługa multi-build:** Klient może stawiać kolejne jednostki i budynki bez resetowania zaznaczenia.
- **Osobna mgła wojny i throttling:** dedykowane śledzenie mgły wojny w trybach *Osobne Imperia* oraz ograniczenie częstotliwości aktualizacji ukrytych kół na dużych mapach.
- **Lobby w grze (`F8`) i pasek statusu HUD:** wybór roli Host/Join, trybu, ustawień mapy, trudności, liczby AI, seedu i lidera. Zwijany HUD w prawym górnym rogu pokazuje rolę, ping (`ms`), aktywny tryb, liczbę zsynchronizowanych encji (`NetId`), status pauzy oraz obsługuje rozłączenie bez crashowania gry.
- **Instalator GUI 1-click z auto-aktualizacją:** automatycznie wykrywa folder gry (GOG / Steam), opcjonalnie dodaje regułę zapory Windows dla `TCP 25565`, pobiera nowsze wersje z GitHub Releases (z fallbackiem offline) i pozwala czysto odinstalować moda.

---

## Szybka instalacja

1. Pobierz najnowszy plik **`CircleEmpiresMP_v*_Installer.zip`** ze strony [GitHub Releases](https://github.com/Tukan0/CircleEmpiresMP/releases/latest).
2. Rozpakuj archiwum do dowolnego folderu.
3. Uruchom **`Install_CircleEmpiresMP.bat`**.
4. Sprawdź wykryty folder gry, opcjonalnie zaznacz **dodanie reguły zapory Windows (`TCP 25565`)** i kliknij **Instaluj**.

> **Automatyczne aktualizacje:** Przy dostępie do internetu instalator automatycznie sprawdza GitHub Releases i pobiera nowszą wersję. Bez internetu korzysta z plików wbudowanych w archiwum.

### Odinstalowanie

Uruchom **`Uninstall_CircleEmpiresMP.bat`** lub wybierz przycisk **Odinstaluj** w oknie instalatora — usuwane są wyłącznie pliki BepInEx oraz moda, bez ingerencji w oryginalne pliki gry.

---

## Jak zagrać (LAN / Radmin VPN / ZeroTier / Localhost)

1. Jeśli gracie przez internet, połączcie się w jedną sieć wirtualną (np. **Radmin VPN** lub **ZeroTier**).
2. Uruchom grę normalnie przez **`Circle Empires.exe`** i kliknij **`Multiplayer`** w menu głównym (pod `New Game`, przed `Load`). W każdej chwili możesz też przełączać lobby klawiszem **`F8`**.
3. **Host:**
   - Wybierz zakładkę **Host (Server)**, zostaw port `25565` (upewnij się, że zapora Windows przepuszcza ruch przychodzący `TCP 25565`) i kliknij **Start Hosting**.
   - Wybierz tryb MP (`Archon Co-op` / `PvP` / `Sojusz`), tryb mapy, rozmiar mapy, poziom trudności, liczbę AI, seed oraz własnego lidera.
4. **Klient:**
   - Wybierz zakładkę **Join (IP:Port)**.
   - Wpisz adres IP Hosta (`127.0.0.1` lokalnie, IP w sieci LAN albo IP z Radmin VPN / ZeroTier) oraz port `25565`, a następnie kliknij **Connect**.
   - W trybach *Osobne Imperia* wybierz własnego lidera i kliknij **Ready**.
5. Host klika **START MATCH**.

---

## Architektura projektu

| Komponent | Opis |
| :--- | :--- |
| `CircleEmpiresMP.Protocol` | Wspólna warstwa sieciowa: definicje pakietów, ramkowanie, transport TCP, reguły sojuszy i trybów (`net35`). |
| `CircleEmpiresMP.Plugin` | Plugin BepInEx 5: patche Harmony, synchronizacja świata Host/Klient, śledzenie mgły wojny, rejestr encji, UI lobby oraz HUD statusu. |
| `CircleEmpiresMP.Tests` | Testy jednostkowe serializacji pakietów, ramkowania i logiki sojuszy. |
| `installer/` | Instalator WinForms (`install_gui.ps1`) z auto-aktualizacją z GitHub Releases oraz skryptami `.bat`. |
| `scripts/` | Skrypty automatyzujące budowanie, pakowanie wydań i odinstalowywanie. |

---

## Budowanie ze źródeł i testy

### Wymagania
- **.NET SDK** (obsługujący projekty `net35` oraz uruchamianie testów)
- Lokalna instalacja **Circle Empires** z **BepInEx 5 (x86)**

### Kompilacja i testy jednostkowe
```powershell
dotnet build CircleEmpiresMP.sln -c Release -p:GameDir="<SciezkaDoCircleEmpires>"
dotnet test CircleEmpiresMP.sln -c Release --no-build
```

### Opcjonalne flagi CLI (testy w 2 oknach lokalnie)
Do uruchomienia dwóch instancji gry obok siebie możesz użyć opcjonalnych flag:
- `-popupwindow -screen-width 960 -screen-height 540` — mniejsze okna obok siebie bez ramek
- `-logFile <sciezka>` — osobny log Unity dla każdego procesu
- `-mp-log <sciezka>` — osobny log moda dla każdego procesu
- `-mp-auto host|client -mp-ip <ip> -mp-port 25565 -mp-mode archon|pvp|coop -mp-race <id>` — automatyczne szybkie łączenie testowe

---

## Rozwiązywanie problemów

- **Klient nie może się połączyć:** upewnij się, że Host kliknął **Start Hosting**, obie strony mają dokładnie tę samą wersję moda, a port `TCP 25565` jest odblokowany w zaporze Windows.
- **Gra przez internet:** użyj IP Hosta z sieci wirtualnej (Radmin VPN / ZeroTier), zamiast `127.0.0.1` lub publicznego IP bez przekierowania portów.
- **Logi diagnostyczne:** szczegóły działania moda zapisywane są w `<FolderGry>/BepInEx/LogOutput.log`.

---

## Licencja, komponenty firm trzecich i zastrzeżenie prawne

- **Licencja:** kod źródłowy **CircleEmpiresMP** jest udostępniany na licencji [MIT License](LICENSE).
- **Komponenty firm trzecich:** paczka instalatora dołącza niezmodyfikowane oryginalne archiwum `BepInEx_win_x86_5.4.23.2.zip`, zawierające:
  - **BepInEx 5.4.23.2** (`LGPL-2.1`) — kod źródłowy: https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.2
  - **UnityDoorstop** (`LGPL-2.1`) — kod źródłowy: https://github.com/NeighTools/UnityDoorstop
  - **HarmonyX**, **MonoMod** oraz **Mono.Cecil** (`MIT`)
  - Pełne notki praw autorskich i oryginalne teksty licencji znajdują się w pliku [THIRD_PARTY_LICENSES.txt](THIRD_PARTY_LICENSES.txt) (oraz wewnątrz archiwum ZIP instalatora).
- **Zastrzeżenie prawne:** to jest nieoficjalny mod fanowski — **nie** jest powiązany z twórcami ani wydawcą gry (*Luminous* / *Iceberg Interactive*), ani przez nich wspierany. *Circle Empires* oraz wszelkie powiązane znaki towarowe, nazwy i zasoby należą do ich właścicieli. Do korzystania z moda wymagana jest legalna kopia gry. Repozytorium ani wydania nie zawierają oryginalnych plików ani zasobów gry.
