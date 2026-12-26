# Circle Empires Multiplayer Mod — Phase 1 Reconnaissance Report

**Date:** 2026-12-26  
**Game Path:** `F:\GOG Galaxy\Games\Circle Empires` (read-only during Phase 1; 0 files modified)  
**Original File Inventory Backup:** `d:\AI\CircleEmpiresMP\game_files_backup.txt` (198 files)  
**Decompiled Source:** `d:\AI\CircleEmpiresMP\decompiled\Assembly-CSharp\` (123 `.cs` files)

---

## 1. Runtime & Binary Environment

| Property | Value |
|---|---|
| Architecture | **x86 (32-bit)** (`PE Machine 0x014C`, `UnityCrashHandler32.exe`) |
| Unity Version | **`2018.3.0f2`** (`globalgamemanagers`, `UnityPlayer.dll`) |
| Scripting Backend | **Mono legacy (`.NET 3.5` / `mscorlib 2.0.0.0`, `scripting-runtime-version=legacy`)** |
| Primary Gameplay DLL | `Circle Empires_Data\Managed\Assembly-CSharp.dll` (685,056 bytes, 126 types, unobfuscated) |
| Secondary DLL | `Assembly-CSharp-firstpass.dll` (403 types: 402 `Steamworks` + 1 `Popup`; no gameplay logic) |
| Command-line flags | Only `debug` substring parsed in `General.GetCommandLineArguments()` (`General.cs:3002-3012`), enabling `debugModeCE = 1` (suppresses missing GOG/Steam warning, enables FPS/debug UI) |
| Existing Mod Loader | None (`BepInEx\` and `winhttp.dll` absent) |

**Implication for BepInEx:** Must use **BepInEx 5.x (x86 / 32-bit)** (`BepInEx_x86_5.4.x`), targeting **`net35`** (`.NET Framework 3.5`) referencing DLLs from `Circle Empires_Data\Managed\`.

---

## 2. Executive Summary of Architectural Discoveries

Circle Empires **already has a partially built deterministic lockstep multiplayer architecture** hidden behind `general.limitNetworkGameAccess = 1` (`General.cs:382`):
1. **Deterministic integer simulation core:** Positions use `V2Int` (×1000 scaled integers), RNG uses custom `RandomMT` (`General.rnd`, `General.playerScriptRnd`), and `GenerateMap.GenerationProcess()` uses zero `UnityEngine.Random` / `Time` / `DateTime` / `Guid` calls.
2. **All player commands ALREADY route through `Order` (`General.cs:2392-2515`):** Even singleplayer routes buy (`0`), select (`1`), move/attack-move (`2`), right-click target (`3`), and action button (`4`) through `myListOfOrders -> orders -> ApplyTurnsOrders`.
3. **Built-in `players` layout already supports 2+ human slots:** `passivePlayersNr = 4` (`0`=Monsters, `1`=Kingdom, `2`=Barbarians, `3`=Bandits); active empire slots start at `firstPlayerIdThatsHumanOrAI = 4` (`4`=You, `5`=Invaders, `6`=Cult, `7`=Rebels). `ManageUI` already defines colors for all 8 players (`0..7`).
4. **Built-in `Net.cs` / `PlayerNet.cs` uses deprecated UNet (`NetworkBehaviour`) and has serious bugs** — we should **replace the UNet transport** with our own clean Host-Client TCP/UDP layer (with framing, packet versioning, main-thread queueing) rather than fighting UNet.

### Critical Architectural Choice for Plan Review: Lockstep vs. Host-Authoritative Snapshot Sync

| Dimension | Deterministic Lockstep (Custom Transport + Patched `Order` Pipeline) | Host-Authoritative Snapshot Sync (Full State Deltas + Client Interpolation) |
|---|---|---|
| Bandwidth for large Circle Empires armies (hundreds–thousands of units) | Very low (only orders + compact checksums) | High (requires delta compression, quantization, spatial culling) |
| Code reuse from game | Reuses `GenerationProcess`, `Order`, `ApplyTurnsOrders`, `AI`, `Thing`, `Arrow` | Must disable/split sim logic inside `Thing.CustomUpdate`, `Arrow.CustomFixedUpdate`, `Circle.CustomUpdate`, `DeadThing.CustomUpdate`, `AI.CustomUpdate`, `LateInit` on Client |
| Determinism hazards to fix | Fix `Invoke("LateInit", 0.1f)`, `SelectOneMore` / `SelectRemoveOneWithoutSendingOrder` local side-effects, `ApplyActionButtonOrder` UI reads, `DeadThing` float alpha spawn, DLC check parity, `ManageDeitys` arrow bypass, `List.Sort` tie-breaker, `RandomMT.ReloadMT` quirk | None (Host is single source of truth; Client renders snapshots) |
| Archon Co-op (Mode 1) | Both humans map to `players[4]`, per-netId selection lists (`Dictionary<int, List<Thing>>`), shared orders & resources natively | Client sends actions as commands; Host broadcasts deltas/snapshots (15–20 Hz + interpolation) |
| Separate Empires PvP & Allied Co-op (Mode 2) | Same `Order` pipeline; add `teamId`/`AreAllies` helper, patch ~15 `player == / !=` checks, per-player fog-of-war visibility array, generalized win/loss | Host simulates both empires, validates client orders against client faction/resources, syncs per-player resources/HUD & fog-of-war |
| Reconnect / Desync immunity | Vulnerable if any overlooked non-deterministic call fires; requires checksum verification + optional full resync | Immune to desync; matches user prompt description ("15–20 Hz snapshoty/delty + interpolacja" & "autorytatywna symulacja na Hoście") |

> **Important Note on User Prompt:** The user explicitly described Host-Authoritative simulation with `NetId`s, 15–20 Hz snapshots/deltas + client position interpolation, and disabling conflicting local sim on the Client — **however** both architectures share almost identical fixes for Factions/Alliances (`AreAllies`), Fog-of-War, Victory/Loss, Lobby UI, and `Order` interception. The planner should decide whether to implement **Host-Authoritative** (matching the prompt literally with `NetId` = `Thing.permaId` + delta snapshots + interpolation) or **Hybrid / Lockstep-with-Host-Authority** (deterministic map gen + Host-validated `Order` commands + authoritative state/position corrections/snapshots at 15–20 Hz so bandwidth stays tiny while guaranteeing zero desync!).

---

## 3. Module 1 — Map Generation, Fog of War & Serialization

### 3.1 Seeding & `RandomMT`
- `General.ResetSetSeed()` (`General.cs:2628-2637`): randomizes `multiplayerSeed` only when `isNetworkGame <= 0`; always sets `seed = multiplayerSeed`, `rnd = new RandomMT(seed)`, `playerScriptRnd = new RandomMT(seed)`.
- `RandomMT` (`RandomMT.cs:3-176`): deterministic Mersenne-Twister-like PRNG (`state[625]`, `next`, `seedValue`).
  - **Quirk (`RandomMT.cs:127`):** `ReloadMT()` calls `SeedMT(seedValue)` when `next + 1 > 624` (periodic every 624 draws, still 100% deterministic).
- `General.StartGame(int resetSeed)` (`General.cs:514-590`): calls `CreatePlayers()`, `GiveAIBonusResources()`, `AssignRandomRacesToActiveAIPlayers()`, sets `locallyControlledPlayer.race = selectedRace`, then if `isNetworkGame > 0` overwrites **all** `players[i].race = manageContent.races[otherPlayerSelectedRaceIds[i]]` (bug: overwrites passive players `0..3` too!), applies `startResourceBonuses`, runs `generateMap.GenerationProcess()`, retries up to 8× on `ValidatePathing() == 0`.

### 3.2 `GenerateMap.GenerationProcess()` (`GenerateMap.cs:56-220`)
- Grid spacing: `circleSizeInNodes + 2 * halfConnectionLength` (`10000 + 2*500 = 11000`). Grid size `mapWidth = mapHeight = general.mapSize` (`mapSizeSizes = [2, 3, 4, 5, 7]`, max `18`).
- `CreateCircle` receives `id = j` (row index, NOT globally unique across columns).
- **Start circles (`GenerateMap.cs:70-159`):**
  - When `isNetworkGame > 0`, inset `num2 = 0` (outer corners).
  - Player 4 gets random corner from `list[0..3]`. **Bug (`GenerateMap.cs:112`):** writes `general.startPositions[1] = circle.currentPos;` instead of `startPositions[player.id]`.
  - Remaining players with `canDiscover == 1 && id != 4` get shuffled corners from `list2` (**max 3 remaining corners -> max 4 corner players total**).
- **Boss circle (`GenerateMap.cs:160-195`):** Only when `gameMode == gameModes[0]` (Monster Hunt).
- **Connections (`GenerateMap.cs:738-864`):** Strictly 4-connected orthogonal grid, stored in `general.connections`, `circle.connections`, `connectedCircles`, `connectedCircleDirections`, `connectedCircleRects`, `connectedCircleNarrowRects`.
- **Starting units (`GenerateMap.cs:209-216, 222-254`):** Runs `CreateActivePlayersStartingThings` for player 4, then ascending `id >= 5` with `canDiscover == 1`. Side effect: `Thing.Init()` (`Thing.cs:545`) calls `DiscoverMyCircle()`, generating content & props for start circles and their connected neighbors during `GenerationProcess()`.
  - **Bug (`GenerateMap.cs:229-238`):** Computes local `player = monstersId` for dummy start things, then passes `p` instead of `player` to `CreateThing`.
- **Determinism verdict:** **100% deterministic** given identical `seed`, `isNetworkGame`, `mapSize`, `difficulty`, `gameMode`, `selectedMonsterHuntType`, `activePlayersNr`, `otherPlayerSelectedRaceIds`, and **installed DLC set** (`CheckTerrainTypeDLCRequirements` at `:352`, `CheckThingTypeDLCRequirements` at `:447` — DLC mismatch WILL diverge generation!).

### 3.3 Fog of War (`Circle.cs`)
- `Circle.isVisible` (`Circle.cs:164`), `Circle.hasEverBeenDiscovered` (`Circle.cs:184`), `Circle.contentIsCreated` (`Circle.cs:166`), and `Circle.reUnDiscoverTimer` (`Circle.cs:168`) are **single global ints**, NOT per-player!
- `Circle.Discover(int becomesVisible)` (`Circle.cs:597-651`):
  - If `contentIsCreated == 0`, scales `difficulty` using `general.levelDuration / 600` (so discovery timing permanently alters content + RNG!), spawns natural content, AI garrison (`barbarians`/`bandits`/`kingdom`), monster hunt boss, sleeping flags, sets `contentIsCreated = 1`.
  - If `isVisible == 0 && becomesVisible > 0`, sets `isVisible = 1`, `hasEverBeenDiscovered = 1`, `reUnDiscoverTimer = timeBeforeCircleUnDiscoversItself`, shows visuals, creates `circleBadge`.
  - Always runs `CreateProps()` if `propsGroup.transform.childCount <= 1` (consumes `general.rnd`).
  - **Critical PvP / Separate-FoW hazard:** `hasEverBeenDiscovered` is read by AI helpers (`Circle.cs:1555-1595`). If we hide remote player's circles visually, we MUST separate **simulation discovery (`hasEverBeenDiscovered`, `contentIsCreated`)** from **local visual visibility (`isVisible` / `ShowVisuals` / `UnDiscover` / `circleBadge`)**!
- `Circle.CustomUpdate()` (`Circle.cs:331-362`): `reUnDiscoverTimer` checks `ContainsPlayerThingsThatAreVisible()` (`Circle.cs:1145-1155`, tests `thing.player.isVisible == 1`).

### 3.4 `Saving.cs` & `GameState` DTOs
- Uses `BinaryFormatter` to serialize `[Serializable]` `GameState` containing `thingDatas`, `circleDatas`, `arrowDatas`, `connectionDatas`, `playerDatas`.
- **Cannot be reused as-is for full resync** because:
  1. `RandomMT` state (`rnd`, `playerScriptRnd`) is NOT saved.
  2. `PlayerData` omits `race`, `isHumanPlayer`, `isVisible`, `canDiscover`, `strategyId`, `netPlayerNetid`, `thingTypeHasBeenBuilt`, `thingTypeIsLocked`, `techTypeIsLocked`.
  3. `arrowDatas` are never loaded; `connection.thing` is never re-linked; `bossCircleId == 0` is dropped (`Saving.cs:398`).
  4. `deadThings`, `props`, `orbs`, `isPaused`, `levelIsFinished`, `otherPlayerSelectedRaceIds` are missing.
  5. `ReCreateEverythingFromLoad()` calls `Thing.Init()` which consumes `rnd` and triggers `DiscoverMyCircle()`.
  6. `*Data.Refresh()` does `GameObject.Find("Manager")` and aliases live `List` instances directly.

---

## 4. Module 2 — Factions, Players, AI, Hostility & Victory/Loss

### 4.1 `general.players` Layout
- `passivePlayersNr = 4`, `firstPlayerIdThatsHumanOrAI = 4`, `maxAllowedPlayersNumberEver = 8`, `defaultActivePlayersNr = 2`.
- `RefreshPlayersNr()`: `playersNr = passivePlayersNr + activePlayersNr`.
- **Bug (`General.cs:3055`):** `ResetSettingsWithIsNetworkGame()` checks `if (isNetworkGame >= 0)` (matches `0` = SP!), forcing `activePlayersNr = 2`.
- `0` = Monsters, `1` = Kingdom, `2` = Barbarians, `3` = Bandits (all `canDiscover = 0`, `isVisible = 0`, `isHumanPlayer = 0`).
- `4` = You (`netPlayerNetid = 1`, `isHumanPlayer = 1`, `isVisible = 1`, `canDiscover = 1`).
- `5` = Invaders (`netPlayerNetid = 2`, `isHumanPlayer = 1` in MP if `activePlayersNr > 1`, `isVisible = 1` in MP if `activePlayersNr > 1`, `canDiscover = 1`).
- `6` = Cult, `7` = Rebels (`netPlayerNetid = 3, 4`, AI by default, `canDiscover = 1`).
- **`Player` has NO `teamId` / `alliance` field.**

### 4.2 Complete Hostility / Alliance Touchpoints (`player == / !=` checks)
1. **`Thing.CanBeFoughtByPlayer(Player tplayer)` (`Thing.cs:2920-2931`)**: `if (tplayer == player) return 0;` → must check `AreAllies(tplayer, player)`.
2. **`Thing.IsHostileForPlayer(Player tplayer)` (`Thing.cs:2933-2946`)**: `if (player != tplayer)` → must check `!AreAllies(player, tplayer)`.
3. **`Thing.ThingCanTargetOtherThing` (`Thing.cs:1194-1231`)**: healer checks `otherThing.player == myThing.player` (`:1209`).
4. **`Thing.ApplyRightClickingAction` (`Thing.cs:991-1029`)**: healer doesn't check owner at all.
5. **`Thing.SeekFightTargetInCircle` (`Thing.cs:2792-2860`)**: hardcoded `fightableThings[i].player != player` at lines `2809, 2819, 2830, 2841, 2852`.
6. **`Thing.TakeDamage` retaliation (`Thing.cs:3022-3031`)**: `dealingThing.player == this.player`, wakes `thing.player == this.player`.
7. **`Thing.WakeAlliesInCircle` (`Thing.cs:4502-4511`)**: `thing.player == player`.
8. **`Thing.MoveThePositions` wall blocking (`Thing.cs:1095`)**: `wallPoint.thing.player != player` (would attack allied walls!).
9. **`Thing.SeekStealTarget` (`Thing.cs:2189-2205`)**: `item.player != player`.
10. **`Thing.DealSplashDamage` (`Thing.cs:2456-2490`)**: **BUG at `:2475`** — checks `tsplashRadius > 0` instead of `thingType.splashDealsDamagesAllies > 0`, causing melee/death splash to damage **self and allies** in connected circles! Also guard against hitting allies when `AreAllies` is true.
11. **`Arrow.HitTargetPoint` (`Arrow.cs:461`)**: `targetThing.player != player`. (Line/splash at `Arrow.cs:316, 329, 490, 503` call `CanBeFoughtByPlayer`.)
12. **`Thing.SeekHealTarget` / `HealAtTarget` (`Thing.cs:2126-2156, 2262-2289`)**: strict `player ==`.
13. **`Thing.SeekNecromancyTarget` / `NecromancyAtTarget` (`Thing.cs:2158-2187, 2776-2789`)**: **NO player check at all** (consumes even own/ally units!).
14. **`Thing.TriggerAltar` (`Thing.cs:4233-4287`)**: XP altar (`altarType == 0`) grants XP to ALL units in circle regardless of owner.
15. **`Circle.AddThing` (`Circle.cs:1303-1306`) & `Circle.RemoveThing` (`Circle.cs:1352-1364`)**: capture check uses `owner != tthing.player` — **an ally entering an undefended allied circle would steal it!** Must check `!AreAllies`.
16. **`Circle.HostileMobilesAndBuildingsNearConnection` (`Circle.cs:729`)**: `thing.player != myPlayer`.
17. **`Circle.ConnectedHostileEverDiscoveredCircle*` (`Circle.cs:1537, 1549`) & `ConnectedFriendlyEverDiscoveredCircle*` (`Circle.cs:1562, 1574`)**: strict `owner != / ==`.
18. **`Circle.RefreshOwnerAndTheAIValue` (`Circle.cs:1241-1261`)**: moves `ownerIsCircleOwner` things without updating `player.thingsOfType[]`.
19. **`Thing.ChangePlayerTo` (`Thing.cs:4924-4935`)**: doesn't update `circle.circlePlayerLists` or `RefreshAIValue()`.
20. **`Thing.CheckToCancelSeekTargetsInConnectedCircle` (`Thing.cs:4912`)**: `seekTargetsInConnectedCircle.owner != player`.
21. **`General.DistanceToClosestHumanPlayerStartCircle` (`General.cs:2658`)**: bug `if (player.isHumanPlayer < 0)` (never true, includes AI).
22. **`AI.cs`**: `BasicAgressiveUpdate` (`:212-246`), `RefreshTargetableCircles` (`:402-423`), `SelectMainGatherCircle` (`:425-439`), `CircleIsSafe` (`:697-712`), `SendCircleToAttackCircle` (`:367-390`).

### 4.3 Victory & Loss (`General.cs`)
- `CheckLossCondition()` (`General.cs:1115-1136`): **disabled entirely when `isNetworkGame > 0`!**
- `CheckVictoryCondition()` (`General.cs:1153-1177`): hardcodes `players[4]` vs `players[5]` when `isNetworkGame > 0 && activePlayersNr == 2`.
- `CheckIfPlayerIsDead(Player p)` (`General.cs:3025-3041`): returns `1` iff 0 circles AND 0 things with `canBeAttacked > 0 || canAttack > 0`.
- `DeclareVictory()` (`General.cs:1179-1350`) / `LoseLevel()` (`General.cs:1138-1151`): pause game and call `manageUI.ShowGameFinished()`.
- Monster Hunt boss kill (`Thing.cs:1592-1597`): calls `DeclareVictoryWithDelay()`.

---

## 5. Module 3 — Simulation Loop, `Order` System, Entities & Bugs

### 5.1 Main Loop (`General.cs:629-820`)
- `General.Update()`:
  - When `isNetworkGame <= 0`: `dTime = RoundToInt(Time.deltaTime * 1000f)`; calls `CustomUpdate()` once per frame; `Thing.Update()` and `Arrow.Update()` self-tick.
  - When `isNetworkGame > 0`: fixed `dTime = 1000 * RoundToInt(Time.timeScale) / Clamp(fps, 1, 240)` (`16` ms at 60 FPS); `accumulatedTime += dTime; while (accumulatedTime > gameFrameTurnLength) { CustomUpdate(); accumulatedTime -= gameFrameTurnLength; }`.
    - **Bug:** Strict `>` with `dTime = 16` and `gameFrameTurnLength = 16` runs at **half speed (every 2nd frame)**!
- `General.CustomUpdate()`: calls `UpdatePlayerScrips()`, checks `gameStepId % gameStepsPerLockstep == 0` -> `net.LockStepTurn()` -> `SendLocalPlayersOrders()` / `TakeMySinglePlayerOrders()`, then `RefreshWorld()`, `gameStepId++`, checksum.
- `General.RefreshWorld()` order: `arrows` (MP only) -> `circles` -> `deadThings` -> `allThings` (MP only) -> `upgradeThings` (never cleared!) -> `destroyThings` (never cleared!) -> `createThingRequests` (forward `RemoveAt` bug skips every 2nd request!) -> `inGameActionButtons` -> `creatingThing` -> `ai.CustomUpdate()` -> `levelDuration`/`slowTimer` (5s win/loss check)/`certainVictoryDelay`/`RefreshPlayerCircles()`.
- `Orb.Update()` runs outside `RefreshWorld()` (visual only).
- **No in-game game-speed control exists** (only `General.isPaused`).

### 5.2 Existing `Order` Protocol (`Order.cs`, `General.cs:2278-2614`)
| `orderType` | Method | Fields |
|---:|---|---|
| `0` | `AddOrderBuy(xx, yy, thingType, circle, wallPoint, player)` | `i1 = thingType.id`, `i2 = circles.IndexOf(circle)`, `b = wallPoint.circleAreaToSplit` (`99` if null), `xTimesK = xx`, `yTimesK = yy` |
| `1` | `AddOrderSelect(tthings, player, addToSelection)` | `i1 = addToSelection`, `ids = int[]` of `Thing.permaId` (`-1` for null) |
| `2` | `AddOrderMoveAllSelected(xx, yy, player, attackMove)` | `i1 = attackMove`, `xTimesK = xx`, `yTimesK = yy` |
| `3` | `AddOrderRightClickAThing(tthing, clickingPlayer)` | `i1 = tthing.permaId`, `i2 = tthing.player.id` |
| `4` | `AddOrderActionButton(tbuttonType, furtherType, owningThing, owningPlayer)` | `i1 = owningThing.permaId` (`-1` if null), `i2 = furtherType` (techId / cargo permaId), `b = tbuttonType` (`1`=unload, `2`=select cargo, `3`=drop extra lives [no-op!], `4`=deconstruct, `5`=repair, `6`=upgrade, `7`=research tech) |

### 5.3 Entity IDs & Lifecycle
- `Thing.permaId`: assigned in `Thing.Awake()` (`Thing.cs:465-466`) via `++general.lastAssignedThingPermaId` (reset to `1` in `StartGame`, so first thing is `2`). Monotonically increasing, never recycled!
- `General.FindPlayerThing(Player tplayer, int tpermaId)` (`General.cs:2616-2626`): linear O(N) scan of `tplayer.things` (we should maintain our own fast `Dictionary<int, Thing>` lookup!).
- `Arrow` has NO `permaId` (we'll need a `uint` NetId/counter if syncing projectiles).
- `DeadThing.CustomUpdate()` (`DeadThing.cs:74-99`): **gameplay-critical** (spawns `killingThingType.fragCreateThingType` when `fragCreateThingDelay <= 0` or `alpha <= 0.01`; initialized to `4f` ms vs `dTime = 16` ms!).
- `Thing.Init()` (`Thing.cs:583`): calls `Invoke("LateInit", 0.1f)` (wall-clock timer!).

### 5.4 Bugs in Existing `Net.cs` / `PlayerNet.cs` / `General.cs`
1. `PlayerNet.Start()` hardcodes `myPlayerNetid = 1` (server) / `2` (every client).
2. `PlayerNet.SendOurOrdersForThisTurn()` only sends `myListOfOrders[0]` per lockstep turn (severe input lag!).
3. `ApplyTurnsOrders()` never removes processed orders from `orders` (`General.cs:2287-2297`) and never clears `ordersBacklog` (`General.cs:2301-2308`).
4. `RefreshWorld()` never clears `upgradeThings` / `destroyThings`, and `createThingRequests` skips every 2nd entry (`RemoveAt` in forward loop).
5. `CheckSum` indexing in `Net.ReceivePlayersOrders()` guarantees `IndexOutOfRangeException` after `checkSumHistoryLength`.
6. `ApplyActionButtonOrder` case `1` ignores `o.i2`, case `2` calls `manageUI.SelectOne` on ALL peers!
7. `InGameActionButton.cs:296-299` mutates `netSelectedThings` locally before sending upgrade order.
8. `GenerateMap.CreateThingFromRequest` calls `manageUI.SelectOneMore` -> injects asymmetric `Order(1)`.
9. `ManageDeitys.cs:38,82,95,108,128,136` spawns arrows directly bypassing `Order`.
10. `MainMenuButtons.cs:778-782` calls `Application.Quit()` on quit in MP.

---

## 6. Module 4 — UI, Input, Game Modes & Races

### 6.1 Game Modes (`ManageContent.cs:3851-3867`)
| ID | `technicalName` | Display `name` |
|---:|---|---|
| `0` | `monster_hunt` | Monster Hunt |
| `1` | `full_conquest` | Full Conquest |
| `2` | `vs_computers` | Imperial Conflict |

### 6.2 Key Selectable Races (`ManageContent.cs:3232-3726`)
- `0`: GhostRace (not selectable)
- Unlocked base game starters:
  - `1`: `king` — **Wolfam the Warlord**
  - `2`: `mage` — **Wilberforce the Wizard**
  - `3`: `barbarian` — **Barg the Barbarian**
- Other base game leaders (`4..18`, default `locked = 1` in SP, usable in MP lobby!):
  - `4` Ephius the Economist, `5` Barandur the Builder, `6` Sentia the Spellbound, `7` Harold the Hardy, `8` Laura the Lifegiver, `9` Xot and Xess the Demon Couple, `10` Morgoth and the Daughters, `11` Swifty the Scavenger Lord, `12` Puck the Pumpkin King, `13` Darius the Druid, `14` Mindy the Mushroom Mage, `15` Wyona the Water Queen, `16` Angie the Adventurer, `17` Tenebria the Tribal King, `18` Demian the Dragon.
- DLC leaders (`19..24`, require `dlcsAll[0]`): `19` Darkness Dominion (unlocked), `20` Melee Mercs (unlocked), `21` Nature Nurturists, `22` Arcane Alliance, `23` Greedy Guild, `24` Science Society.

### 6.3 Required State Before `General.StartGame(int resetSeed)`
- `gameMode`, `selectedRace`, `otherPlayerSelectedRaceIds` (length ≥ `playersNr`)
- `mapSize` (`2, 3, 4, 5, 7`), `difficulty` (`1000, 1600, 2200, 4000, 6000, 12000`)
- `activePlayersNr` + `RefreshPlayersNr()`, `activeAIStrength`, `activeAIDifficultyIndex`
- `victoryCondition` (`0` = boss, `1` = conquest)
- `isNetworkGame` (`1` for MP), `net.myPlayerNetid` (`1` = P1/Host, `2` = P2/Client)
- `gameStepsPerLockstep`, `multiplayerSeed`, `seed`, `selectedMonsterHuntType` (for mode `0`)
- `noMoreIntro = 1` (skip intro pause dialog), `isInMainMenu = 0`

### 6.4 Key Input Entry Points & `locallyControlledPlayer` Assumptions
- **Selection:** `Thing.MouseOverActions` (`Thing.cs:935-969`), `ManageUI.BoxSelect` (`ManageUI.cs:2081-2155`), `ManageUI.SelectOne/SelectOneMore/SelectList/SelectRemoveOneOrder/SelectRemoveAllOrder` (`ManageUI.cs:1525-1588`), Control groups `0–9` (`ManageUI.cs:2291-2538`).
- **Move / Attack-Move:** `Thing.MouseMovement` (`Thing.cs:1231-1297`) -> `AddOrderMoveAllSelected`. (`Q` toggles attack-move; `Ctrl`/`Alt` + left-click.)
- **Right-click Target:** `Thing.MouseOverActions` (`Thing.cs:967-988`) -> `AddOrderRightClickAThing`.
- **Buy / Build:** `ThingButton.Click` -> `CreatingThing.Click` (`CreatingThing.cs:114-169`) -> `AddOrderBuy`.
- **Action Buttons:** `InGameActionButton.Click` (`InGameActionButton.cs:227-313`) -> `AddOrderActionButton`.
- **HUD Resources:** `ManageUI.UpdateResourceShowing()` (`ManageUI.cs:2991-3019`) reads `locallyControlledPlayer` (workers, circles, wood `[0]`, food `[1]`, gold `[2]`).
- **Owner Colors:** `ManageUI.playerColors`, `playerColorsOpaque`, `playerColorsHealthBar`, `playerColorsText` (indices `0..7`).
  - `Circle.flagFlag` uses `playerColorsOpaque[owner.id]`.
  - `Thing.ownerSpriteRenderer` hidden for `locallyControlledPlayer`.
  - `Thing.healthBarFrontRenderer` uses `playerColorsHealthBar[player.id]`.
  - `CircleBadge.RefreshInfo()` (`CircleBadge.cs:113-120`) hardcodes `players[4]` / `players[5]` in MP (must patch to use `circle.owner.playerType.name`).
- **End Screen:** `ManageUI.UpdateFinished()` (`ManageUI.cs:1766`) reads `general.selectedRace.name` instead of `locallyControlledPlayer.race.name`.
- **Pause / Escape:** `ManageUI.Update()` (`ManageUI.cs:1183-1252`). `Escape` cancels build/selection or toggles pause menu; `P`/`F10` pauses.

---

## 7. Verification Status of Phase 1
- `d:\AI\CircleEmpiresMP\game_files_backup.txt` created (198 files).
- `d:\AI\CircleEmpiresMP\decompiled\Assembly-CSharp\` populated (123 `.cs` files).
- `F:\GOG Galaxy\Games\Circle Empires` remains 100% unmodified.
- All 4 parallel modules analyzed with exact class, method, field names, and line numbers.
