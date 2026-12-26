# Circle Empires — Mod Multiplayer (LAN / Direct IP)

Kompletny mod multiplayer dla gry **Circle Empires** (wersja GOG, Unity `2018.3.0f2`, x86, Mono legacy `.NET 3.5`), oparty o **BepInEx 5.4.23.2 (x86)** i **Harmony** z autorytatywnym modelem **Host–Klient** (TCP, domyślny port `25565`, snapshoty deltowe 20 Hz + interpolacja pozycji po stronie klienta).

Oryginalne pliki gry **nie zostały zmodyfikowane** — całość jest zainstalowana addytywnie w katalogu `BepInEx\`.

---

## Obsługiwane tryby gry

Przed startem meczu w lobby moda (`Menu Główne` lub klawisz **`F8`**) Host wybiera jeden z trzech wariantów:

1. **Archon Co-op (Wspólne Imperium vs AI)**
   - Host i Klient wspólnie kontrolują to samo imperium (te same zasoby, koła, badania i jednostki).
   - Oboje mogą wydawać rozkazy ruchu, ataku, rekrutacji, budowy i ulepszeń.
   - Wspólne warunki zwycięstwa (Full Conquest / Monster Hunt / Imperial Conflict) oraz porażki.

2. **Osobne Imperia — PvP (1v1)**
   - Każdy gracz startuje w osobnym narożnym kole, wybiera **własnego lidera**, ma **własną ekonomię** (drewno/jedzenie/złoto), **własną selekcję**, **własne badania** oraz **własną mgłę wojny**.
   - Gracze są względem siebie wrogami: jednostki się atakują i mogą przejmować swoje koła.
   - Zwycięstwo następuje po eliminacji przeciwnika lub zdobyciu wszystkich kół.

3. **Osobne Imperia — Sojusz (Co-op vs AI)**
   - Każdy gracz zaczyna w osobnym kole z własnym liderem, ekonomią, selekcją i mgłą wojny.
   - Gracze są sojusznikami: **brak friendly fire**, **brak obrażeń obszarowych (splash/statusów) na sojusznikach**, **sojusznik nie przejmuje kół partnera**, a sojusznicze bramy otwierają się dla jednostek partnera.
   - Porażka następuje dopiero, gdy **oba** sojusznicze imperia zostaną zniszczone; zwycięstwo przy pokonaniu bossa (Monster Hunt) lub przejęciu wszystkich kół przez sojusz.

---

## Jak zagrać ze znajomym (LAN / Radmin VPN / ZeroTier / 127.0.0.1)

1. **Najszybsza instalacja (instalator offline 1-click):**
   - Wyślij znajomemu pojedynczy plik `d:\AI\CircleEmpiresMP\dist\CircleEmpiresMP_v0.1.2_Installer.zip` (ok. 676 KB — zawiera już BepInEx 5.4.23.2 x86 i oba pliki DLL moda, nie wymaga internetu ani .NET SDK).
   - Rozpakuj archiwum i uruchom **`Install_CircleEmpiresMP.bat`**.
   - Instalator sam wykryje folder gry (GOG / Steam), sprawdzi brak konfliktów, opcjonalnie doda regułę zapory Windows dla portu TCP `25565` i zainstaluje mod jednym kliknięciem.
   - Do usunięcia moda służy **`Uninstall_CircleEmpiresMP.bat`** (lub przycisk *Odinstaluj mod* w tym samym oknie).
2. Jeśli gracie przez internet, połączcie się w jedną sieć wirtualną (np. **Radmin VPN** lub **ZeroTier**).
3. Uruchom grę normalnie przez `Circle Empires.exe`. Okno **Circle Empires MP Lobby [F8]** pojawi się automatycznie w menu głównym (możesz je ukryć/pokazać w dowolnym momencie klawiszem **`F8`**).
4. **Host**:
   - Wybierz zakładkę **Host (Server)**, zostaw port `25565` (upewnij się, że zapora Windows przepuszcza ruch TCP na porcie `25565`) i kliknij **Start Hosting**.
   - Wybierz tryb MP (`Archon Co-op` / `PvP` / `Sojusz`), tryb mapy, rozmiar mapy, poziom trudności, liczbę AI, seed oraz własnego lidera.
5. **Klient**:
   - Wybierz zakładkę **Join (IP:Port)**.
   - Wpisz adres IP Hosta (np. `127.0.0.1` lokalnie na jednym PC, lokalne IP w LAN albo IP z Radmin VPN / ZeroTier) i port `25565`, a następnie kliknij **Connect**.
   - W trybach *Osobne Imperia* wybierz własnego lidera i kliknij **Oznacz jako READY**.
6. Host klika **START MATCH**.

---

## HUD w trakcie gry

W prawym górnym rogu ekranu wyświetlany jest kompaktowy pasek statusu MP (można go zwinąć przyciskiem `-`):
- Rola (`Host` / `Client`) i aktualny **ping** (`ms`)
- Aktywny tryb (`Archon Co-op` / `Separate Empires PvP` / `Separate Empires Co-op`)
- Liczba zsynchronizowanych encji (`NetId`), status pauzy i skrót `[F8] Lobby`
- W przypadku rozłączenia pojawia się czytelny komunikat bez crashowania gry.

---

## Testy lokalne (2 okna na jednym PC)

Mod obsługuje opcjonalne flagi wiersza poleceń do testów lub szybkiego startu lokalnego:
- `-popupwindow -screen-width 960 -screen-height 540` — uruchomienie mniejszych okien obok siebie
- `-logFile <sciezka>` — osobny log Unity dla każdego procesu
- `-mp-log <sciezka>` — osobny log moda dla każdego procesu
- `-mp-auto host|client -mp-ip 127.0.0.1 -mp-port 25565 -mp-mode archon|pvp|coop -mp-race <id>`

---

## Budowanie i testy jednostkowe

Projekt źródłowy znajduje się w `d:\AI\CircleEmpiresMP\`:
```powershell
dotnet build d:\AI\CircleEmpiresMP\CircleEmpiresMP.sln -c Debug
dotnet test d:\AI\CircleEmpiresMP\CircleEmpiresMP.sln -c Debug --no-build
```
Po zbudowaniu `CircleEmpiresMP.Plugin.dll` i `CircleEmpiresMP.Protocol.dll` są automatycznie kopiowane do `F:\GOG Galaxy\Games\Circle Empires\BepInEx\plugins\CircleEmpiresMP\`.

---

## Czyste odinstalowanie moda

Skrypt sprawdza kopię zapasową listy oryginalnych plików (`game_files_backup.txt`) i usuwa **wyłącznie** pliki dodane przez BepInEx oraz mod multiplayer:

- Podgląd (dry-run, bez usuwania):
  ```powershell
  powershell -ExecutionPolicy Bypass -File d:\AI\CircleEmpiresMP\scripts\uninstall_mod.ps1 -WhatIf
  ```
- Faktyczne odinstalowanie:
  ```powershell
  powershell -ExecutionPolicy Bypass -File d:\AI\CircleEmpiresMP\scripts\uninstall_mod.ps1
  ```

---

## Repozytorium GitHub i automatyczne aktualizacje w instalatorze

Instalator (`Install_CircleEmpiresMP.bat` / `install_gui.ps1`) ma wbudowane sprawdzanie najnowszych wydań z GitHub Releases repozytorium **`Tukan0/CircleEmpiresMP`**:
- Domyślnie zaznaczona jest opcja **„Pobierz nowszą wersję z GitHuba”**.
- Gdy na GitHubie pojawi się nowszy Release (np. `v0.1.3`) z załączonym archiwum `*Installer*.zip`, instalator automatycznie je pobierze i zainstaluje zamiast starszej paczki lokalnej.
- Jeśli brakuje internetu lub repozytorium nie ma jeszcze wydań, instalator bezbłędnie użyje lokalnej paczki z archiwum.

### Publikacja nowej wersji na GitHubie
```powershell
powershell -ExecutionPolicy Bypass -File d:\AI\CircleEmpiresMP\scripts\publish_release.ps1 -Version 0.1.3
```
Skrypt zaktualizuje numer wersji we wszystkich plikach, zbuduje Release, odpali testy, spakuje `CircleEmpiresMP_v0.1.3_Installer.zip`, zrobi commit + tag `v0.1.3` i wypchnie na GitHub (lub poda gotowy link do utworzenia Release, jeśli nie ma zainstalowanego `gh`).
