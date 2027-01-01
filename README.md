# Circle Empires — Multiplayer Mod

Host-authoritative LAN & Direct IP multiplayer mod for **Circle Empires** (Unity `2018.3`, x86, Mono `.NET 3.5`), built with **BepInEx 5 (x86)** and **Harmony**.

[![Latest Release](https://img.shields.io/github/v/release/Tukan0/CircleEmpiresMP)](https://github.com/Tukan0/CircleEmpiresMP/releases/latest)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)
![Platform](https://img.shields.io/badge/platform-Windows-0078D6?logo=windows&logoColor=white)
![Framework](https://img.shields.io/badge/framework-BepInEx%205%20(x86)%20%2B%20Harmony-blueviolet)
![Default Port](https://img.shields.io/badge/port-TCP%2025565-2ea44f)

**English** | [Polski](README.pl.md)

---

## Overview

This mod adds full real-time multiplayer to **Circle Empires** over **LAN**, **Direct IP**, or virtual LAN tools such as **Radmin VPN** and **ZeroTier**. It uses a **Host-authoritative TCP architecture** (default port `25565`) with 20 Hz delta state snapshots and client-side interpolation.

Original game files are **never modified** — everything is installed additively inside the `BepInEx` folder and can be cleanly uninstalled at any time.

---

## Game Modes

Select one of three multiplayer modes inside the in-game lobby (Main Menu or press **`F8`**) before starting a match:

| Mode | Relationship | Economy & Research | Fog of War | Goal |
| :--- | :--- | :--- | :--- | :--- |
| **Archon Co-op** | Shared empire vs AI (2–4 players) | Shared | Shared | Defeat the AI / complete map goal together |
| **Separate Empires — PvP** | Enemies (2–4 player FFA) | Independent | Per-player | Eliminate rivals or capture all circles |
| **Separate Empires — Allied Co-op** | Allies vs AI (2–4 players) | Independent | Per-player | Defeat the AI / boss together as allies |

- **Archon Co-op:** Host and Clients (up to 4 total) co-pilot the exact same kingdom — shared resources, circles, research, selection, and orders (movement, attacks, recruitment, construction, upgrades).
- **Separate Empires — PvP (2–4 players FFA):** Each player starts in a separate corner circle with their own leader, economy (wood / food / gold), unit selection, research, and Fog of War. Eliminated players enter Spectator Mode with full map visibility while the match continues.
- **Separate Empires — Allied Co-op (2–4 players):** Each player commands an independent kingdom with their own leader, economy, selection, and Fog of War. Friendly fire, splash damage, and negative status effects against allies are disabled; allies cannot capture each other's circles, and allied gates open for partner units. Defeat only triggers when **all** allied empires fall.

---

## Key Features

- **Up to 4 players simultaneously:** Host + up to 3 Clients (`P4–P7`) with per-client Fog of War, independent economy, Spectator Mode on elimination, and Host kick controls.
- **Native Main Menu Integration & uGUI Lobby:** A native **`Multiplayer`** button sits directly inside the Main Menu parchment box (below `New Game`, above `Load`) — no auto-popup overlay on launch (`F8` remains a quick toggle). The full lobby is built with native Unity uGUI using Circle Empires' own font (`Signika-Bold`), frames, buttons, hover animations, and click sound: LAN / Radmin VPN / ZeroTier auto-discovery (`UDP 25566`), saved nicknames/settings, lobby chat, Copy IP button, **19 leader portraits (including custom leader Tukan the Jungle King)**, and **floating hover tooltips**.
- **Custom Leader — Tukan the Jungle King & Flying Toucan Scout:** Unlocked out of the box with a Circle Empires-style framed portrait, `+35%` kill loot, `+20%` worker speed, `-20%` unit resource upgrade cost, and an exclusive airborne **`Toucan` → `Royal Toucan`** scout unit that flies freely outside circles to reveal Fog of War, flaps its wings visibly above its ground shadow, cannot be hit by ground melee, is ignored by towers outside circles (targeted over circles), and can be shot down by ranged units.
- **Unit Resource Upgrades (`U` / `Shift+U`):** Upgrade any owned mobile unit with Wood/Food/Gold (discounted up to `-75%` by XP progress, plus `-20%` for Tukan) via a contextual bottom bar or hotkeys `U` / `Shift+U` in both Multiplayer (Host-authoritative, toggleable in lobby) and Singleplayer.
- **Large Map Sizes (up to 225 circles):** Select **`XXL 9×9` (81 circles)**, **`Huge 12×12` (144 circles)**, or **`Epic 15×15` (225 circles)** directly in the lobby with automatic max camera zoom scaling and an `8 MB` packet limit.
- **Host-authoritative TCP networking** on default port **`25565`** with length-prefixed framing and mod version verification (`Protocol v6`).
- **Non-blocking Pause & Mid-Match Reconnect:** Opening the Escape menu or quitting never freezes other players; disconnected players can seamlessly rejoin an active match (`Wróć do gry` in HUD/Lobby).
- **Allied Co-op Teamwork:** Units pass through allied gates, allied healers/medics heal damaged allies, and players can send **resource tributes** (`Zasoby` panel in the HUD: Wood / Food / Gold).
- **Smooth synchronization:** 20 Hz delta snapshots, client-side linear interpolation for units and projectiles, walk/attack animation synchronization, and melee/ranged/particle attack visuals.
- **Multi-build support:** Clients can continuously place units and buildings without selection resets.
- **Per-player Fog of War & throttling:** Dedicated Fog of War tracking in Separate Empires modes with reduced update frequency for hidden circles on large maps.
- **In-game Lobby (`F8`) & Status HUD:** Configure Host/Join, mode, map settings, difficulty, AI count, seed, and leader. A collapsible top-right HUD displays role, ping (`ms`), active mode, synced entity count (`NetId`), pause status, and graceful disconnect notifications.
- **1-Click GUI Installer with Auto-Updater:** Automatically detects your game folder (GOG / Steam), optionally creates a Windows Firewall rule for `TCP 25565`, checks GitHub Releases for newer versions (with offline fallback), and supports clean uninstallation.

---

## Quick Installation

1. Download the latest **`CircleEmpiresMP_v*_Installer.zip`** from [GitHub Releases](https://github.com/Tukan0/CircleEmpiresMP/releases/latest).
2. Extract the archive to any folder.
3. Run **`Install_CircleEmpiresMP.bat`**.
4. Verify the detected game directory, optionally enable the **Windows Firewall rule (`TCP 25565`)**, and click **Install**.

> **Auto-updates:** The installer automatically checks GitHub Releases for newer versions when online. If offline, it falls back to the bundled files inside the archive.

### Uninstalling

Run **`Uninstall_CircleEmpiresMP.bat`** or click **Uninstall** inside the installer GUI to remove only the BepInEx and mod files while leaving original game files untouched.

---

## How to Play (LAN / Radmin VPN / ZeroTier / Localhost)

1. If playing over the internet, connect both players to the same virtual network (e.g., **Radmin VPN** or **ZeroTier**).
2. Launch **`Circle Empires.exe`** normally and click **`Multiplayer`** directly in the Main Menu (below `New Game`, above `Load`). You can also toggle the lobby anytime with **`F8`**.
3. **Host:**
   - Open the **Host (Server)** tab, keep port `25565` (ensure Windows Firewall allows inbound `TCP 25565`), and click **Start Hosting**.
   - Select the MP mode (`Archon Co-op` / `PvP` / `Allied Co-op`), map mode, map size, difficulty, AI count, seed, and your leader.
4. **Client:**
   - Open the **Join (IP:Port)** tab.
   - Enter the Host's IP (`127.0.0.1` for local testing, LAN IP, or Radmin VPN / ZeroTier IP) and port `25565`, then click **Connect**.
   - In *Separate Empires* modes, pick your leader and click **Ready**.
5. The Host clicks **START MATCH**.

---

## Architecture

| Component | Description |
| :--- | :--- |
| `CircleEmpiresMP.Protocol` | Shared networking layer: packet definitions, framing, TCP transport, alliance rules, and mode enums (`net35`). |
| `CircleEmpiresMP.Plugin` | BepInEx 5 plugin: Harmony patches, Host/Client world synchronization, Fog of War tracker, entity registry, Lobby UI, and Status HUD. |
| `CircleEmpiresMP.Tests` | Unit tests covering packet serialization, framing, and alliance logic. |
| `installer/` | WinForms GUI installer (`install_gui.ps1`) with GitHub Releases auto-updater and `.bat` launchers. |
| `scripts/` | Build, release packaging, and uninstallation automation scripts. |

---

## Building from Source & Testing

### Prerequisites
- **.NET SDK** (capable of building `net35` projects and running tests)
- A local installation of **Circle Empires** with **BepInEx 5 (x86)**

### Build & Run Unit Tests
```powershell
dotnet build CircleEmpiresMP.sln -c Release -p:GameDir="<PathToCircleEmpires>"
dotnet test CircleEmpiresMP.sln -c Release --no-build
```

### Optional CLI Flags (Local Two-Window Testing)
You can launch two game instances side by side with optional flags:
- `-popupwindow -screen-width 960 -screen-height 540` — borderless side-by-side windows
- `-logFile <path>` — separate Unity log per instance
- `-mp-log <path>` — separate mod log per instance
- `-mp-auto host|client -mp-ip <ip> -mp-port 25565 -mp-mode archon|pvp|coop -mp-race <id>` — automated quick-connect for testing

---

## Troubleshooting

- **Client cannot connect:** Confirm Host clicked **Start Hosting**, both players use the exact same mod version, and `TCP 25565` is allowed in Windows Firewall.
- **Playing over the internet:** Use the Host's virtual LAN IP (Radmin VPN / ZeroTier) rather than `127.0.0.1` or a public router IP without port forwarding.
- **Checking logs:** Runtime diagnostics are written to `<GameDir>/BepInEx/LogOutput.log`.

---

## License, Third-Party Notices & Disclaimer

- **License:** The source code of **CircleEmpiresMP** is licensed under the [MIT License](LICENSE).
- **Third-Party Components:** The distributed installer package bundles the unmodified upstream archive `BepInEx_win_x86_5.4.23.2.zip`, containing:
  - **BepInEx 5.4.23.2** (`LGPL-2.1`) — source code: https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.2
  - **UnityDoorstop** (`LGPL-2.1`) — source code: https://github.com/NeighTools/UnityDoorstop
  - **HarmonyX**, **MonoMod**, and **Mono.Cecil** (`MIT`)
  - Full copyright notices and verbatim license texts are included in [THIRD_PARTY_LICENSES.txt](THIRD_PARTY_LICENSES.txt) (and bundled inside the installer ZIP).
- **Disclaimer:** This is an unofficial fan-made modification and is **not** affiliated with, endorsed by, or sponsored by Luminous or Iceberg Interactive. *Circle Empires* and all related trademarks, names, and assets belong to their respective owners. A legitimate copy of the game is required to use this mod. No original game files, assets, or binaries are distributed in this repository or its releases.
