# HommV1.0.0 Refactor & Stabilization Progress

## Phase 1 — Read-Only Audit & Blueprint
- **Status:** Complete (saved in `phase1_audit.md` artifact).
- **Protected Systems:** Core gameplay & combat (`CreatureStack`, `TurnManager`, spells, damage/morale math) remain strictly untouched.

## Phase 2, Step 1 — Transport Hygiene
- **Status:** Implemented; ready for user verification in Unity Editor & Play Mode.

### Verified Findings (Direct File Inspection)
1. **`Assets/Scripts/Network/GameNetManager.cs`**
   - **M1 (Out-of-order sends):** Per-packet `Task.Run` + `SemaphoreSlim` did not guarantee FIFO ordering across rapid sends.
   - **Duplicate `OnDestroy()`:** Destroying a duplicate singleton instance unconditionally called `StopNetworking()`, killing the active singleton's socket; active singleton never cleared `Instance = null`.
   - **M8 (Host socket overwrite & missing disconnect lifecycle):** `ServerListenLoop` kept accepting TCP clients and overwrote `_socketClient`/`_netStream`. `SocketReadLoop` lacked session guarding and disconnect event/state. `StopNetworking()` did not dispose `_cancelSource` or drain stale queued work.
2. **`Assets/Scripts/UI/TurnWaitingOverlayUI.cs`**
   - Unused `using Unity.Netcode;` directive on line 6.
3. **`Assets/Scripts/World/WorldMapManager.cs`**
   - **M11 + ESC Conflict:** `Escape` jumped directly to `SceneManager.LoadScene(0)` without stopping networking and conflicted with `WorldInGameMenuUI`. `F9` quickload and `QuitGame()` also skipped network teardown.
4. **`Assets/Scripts/UI/WorldInGameMenuUI.cs`**
   - **M11:** Load Save and Quit to Main Menu skipped network teardown.
5. **`Assets/Scripts/UI/MatchResultUI.cs`**
   - **M11:** `RestartMatch()` and `ReturnToMainMenu()` skipped network teardown.

### Changes Applied
- **Created `Assets/Scripts/Network/Framing/HommClone.Network.Framing.asmdef`** (`autoReferenced: true`, `noEngineReferences: true`) and **`Assets/Scripts/Network/Framing/NetPacketFramer.cs`** in their own dedicated subfolder (pure 5-byte header + payload encode/decode/stream framing, max 10 MB validation).
- **Created `Assets/Tests/EditMode/HommClone.EditModeTests.asmdef`** and **`Assets/Tests/EditMode/NetPacketFramerTests.cs`** (6 NUnit EditMode tests covering round-trip framing, empty/null payloads, chunked multi-packet FIFO reads, oversized/negative length rejection, and truncated EOF).
- **Updated `Assets/Scripts/Network/GameNetManager.cs`**:
  - Replaced per-packet `Task.Run` with a single FIFO `ConcurrentQueue<OutboundPacket>` drained sequentially by `SocketWriteLoop` using async `SemaphoreSlim.WaitAsync(token)` (zero polling/busy-waiting, clean cancellation exit).
  - Guarded `OnDestroy()` with `if (Instance == this) { StopNetworking(); Instance = null; }`.
  - Added connection session IDs and `_connectionLock`: `ServerListenLoop` now rejects and closes extra incoming clients while a peer is connected; stale loops can no longer clobber newer connections; added `LastDisconnectReason` and main-thread `event Action<string> OnDisconnected`.
  - Updated `StopNetworking()` to cancel and dispose both peer and mode `CancellationTokenSource`s, close sockets/listener, drain outbound queues, and clear stale `_mainThreadQueue` actions.
  - Updated `SocketReadLoop` and `SendPacket` to use `NetPacketFramer`.
- **Updated `Assets/Scripts/World/WorldMapManager.cs`**:
  - Removed conflicting `Escape -> SceneManager.LoadScene(0)` handler so `WorldInGameMenuUI` owns `Esc`.
  - Added `GameNetManager.Instance?.SetModeHotseat()` before `F9` quickload and `GameNetManager.Instance?.StopNetworking()` in `QuitGame()`.
- **Updated `Assets/Scripts/UI/WorldInGameMenuUI.cs`**:
  - Added `GameNetManager.Instance?.SetModeHotseat()` before `SaveSystem.LoadGame(sName)` and before `SceneManager.LoadScene(0)` in `OnQuitToMainMenuClicked()`.
- **Updated `Assets/Scripts/UI/MatchResultUI.cs`**:
  - Added `GameNetManager.Instance?.SetModeHotseat()` in `RestartMatch()` and `ReturnToMainMenu()`.
- **Updated `Assets/Scripts/UI/TurnWaitingOverlayUI.cs`**:
  - Removed unused `using Unity.Netcode;`.

### Verification Checklist (Manual in Unity)
1. **Compile & EditMode Tests:**
   - Focus Unity Editor and confirm zero Console compile errors/warnings.
   - Open **Window -> General -> Test Runner -> EditMode** and run `NetPacketFramerTests` — all 6 tests should pass.
2. **ESC & In-Game Menu (Hotseat / Online):**
   - Enter the World Map in Play Mode and press `Esc`: confirm the **In-Game Pause/Save/Load Menu** toggles open/closed cleanly instead of jumping straight to the Main Menu.
3. **Host + Client Connect & FIFO Traffic:**
   - Launch two instances (Editor + Build, or two builds): start **Host** on port `7777`, connect **Client** to `127.0.0.1:7777`.
   - Confirm initial state sync, hero movement, chat messages (send several rapidly), and End Turn work cleanly and arrive in exact send order with no Console errors.
4. **Reject Extra Client (M8):**
   - While Host and Client 1 are connected, attempt a second TCP connection to `127.0.0.1:7777` (a 3rd instance or PowerShell `Test-NetConnection 127.0.0.1 -Port 7777`).
   - Confirm Host logs `Rejecting extra client connection ...: a peer is already connected.` and Client 1 stays connected and responsive.
5. **Clean Disconnect Event & Re-Host (M8 & M11):**
   - On Client, press `Esc` -> **Quit to Main Menu** (or close the Client window): confirm Host shows a **DISCONNECTED** notification cleanly and sets `IsConnected = false` without exceptions.
   - On Host, press `Esc` -> **Quit to Main Menu**, then immediately start **Host** on port `7777` again: confirm port `7777` was cleanly released (no `SocketException: Address already in use`) and no duplicate-singleton teardown warning occurs.
   - Also verify **Load Save** (in-game menu or `F9`) and **Match Result** Return to Main Menu / Restart cleanly tear down networking before loading.

## Phase 2, Step 2 — Turn Authority & Income Fix
- **Status:** Implemented; ready for user verification in Unity Editor & Play Mode.
- **Note:** `phase1_audit.md` was not present in the workspace root; all targets were verified directly against the 5 targeted `.cs` files.

### Verified Findings (Direct File Inspection)
1. **M2 (Blind full-state overwrite on `RequestEndTurn`):**
   - `Assets/Scripts/Network/GameNetManager.cs` (`ProcessIncomingPacket`, lines 608–642): `NetPacketType.RequestEndTurn` did not verify `_currentMode == NetGameMode.Host` or `gdm.activePlayerIndex == 2`, and called `SaveSystem.ApplyGameStateFromJson(clientJson)` which blindly overwrote P1 resources, P1 hero, P1 towns, P1 fog, map seed/preset, and calendar/turn state.
   - `NetPacketType.SyncGameState` (lines 598–606) also lacked a `_currentMode == NetGameMode.Client` guard, and `BroadcastTurnToAll()` (lines 846–856) lacked a guard preventing Client from sending `SyncGameState`.
2. **M3 ("Claim Turn / Force Pass" exploit):**
   - `Assets/Scripts/UI/TurnWaitingOverlayUI.cs` (lines 27, 166–212): Created runtime button `BtnForceTurn` (`[ CLAIM TURN / FORCE PASS ]`) wired to `OnForcePassClicked()`, which set `gdm.activePlayerIndex = net.LocalPlayerIndex`, called `net.BroadcastTurnToAll()`, and hid the waiting overlay on either peer.
3. **M10 (Double daily income):**
   - `Assets/Scripts/World/GameDataManager.cs` (`ProcessDaySkip`, lines 760–791): Already called `ProcessDailyIncome()` on line 767.
   - `Assets/Scripts/World/WorldMapManager.cs` (`OnEndTurnClicked`, lines 1109–1110) and `Assets/Scripts/Network/GameNetManager.cs` (`RequestEndTurn` handler, lines 622–623) both called `ProcessDaySkip()` followed immediately by a redundant `ProcessDailyIncome()`, doubling daily mine + town income every day transition.
4. **Premature client turn flip & missing turn guard:**
   - `Assets/Scripts/Network/GameNetManager.cs` (`RequestEndTurn`, lines 868–882): Client immediately set `gdm.activePlayerIndex = 1` and locked into `TurnWaitingOverlayUI` before Host confirmed via `SyncGameState`, with no connection check, duplicate-request guard, or timeout recovery.
   - `Assets/Scripts/World/WorldMapManager.cs` (`OnEndTurnClicked`, lines 1062–1086): Missing `!net.IsMyTurn()` guard and `endTurnButton.interactable` was not disabled while waiting/pending confirmation.
5. **Pure calendar & daily-income extraction:**
   - `GameDataManager.ProcessDaySkip()` and `ProcessDailyIncome()` mixed pure day/week/month rollover and per-player resource aggregation with scene lookups.

### Changes Applied
- **Created `Assets/Scripts/World/TurnLogic/HommClone.World.TurnLogic.asmdef`** (`autoReferenced: true`, `noEngineReferences: true`) and **`Assets/Scripts/World/TurnLogic/TurnEconomyRules.cs`** (pure calendar advancement `AdvanceCalendar`, per-player `CalculateDailyIncome`, and single-application `AdvanceDayOnce`).
- **Updated `Assets/Tests/EditMode/HommClone.EditModeTests.asmdef`** to reference `HommClone.World.TurnLogic` and created **`Assets/Tests/EditMode/TurnEconomyRulesTests.cs`** (6 NUnit EditMode tests covering single-day advance, Day 7 -> Day 8 week rollover, Day 28 -> Day 29 month rollover, owner-scoped mine/town income ignoring neutral, and no double-income regression).
- **Updated `Assets/Scripts/World/GameDataManager.cs`**:
  - Delegated `ProcessDaySkip()` calendar math & `IsNewWeek` check to `TurnEconomyRules.AdvanceCalendar(...)`.
  - Delegated `ProcessDailyIncome()` resource aggregation to `TurnEconomyRules.CalculateDailyIncome(...)`.
- **Updated `Assets/Scripts/World/SaveSystem.cs`**:
  - Added `MergeClientTurnStateFromJson(string json, int clientPlayerIndex = 2)` + `SynchronizeClientTurnEntities(...)`: merges only P2 resources, P2 hero (+ P2 `WorldHero` position), P2-owned or P2-claimed neutral towns, P2 fog of war, and monotonic world deltas (union of collected chests/pickables/defeated monsters, and mines claimed by P2). Host calendar, map seed/preset, P1 resources, P1 hero, P1 towns, and P1 fog are never overwritten.
  - Added null guards on `HeroSaveData` collection loops in `RestoreHeroFromSave`.
- **Updated `Assets/Scripts/Network/GameNetManager.cs`**:
  - **M2 + M10:** Guarded `RequestEndTurn` handler with `_currentMode == NetGameMode.Host` and `gdm.activePlayerIndex == 2` (out-of-turn requests are rejected and trigger an authoritative state re-sync without advancing the day); switched to `SaveSystem.MergeClientTurnStateFromJson(clientJson, 2)`; removed duplicate `gdm.ProcessDailyIncome()` call.
  - Added role guards so Host ignores `SyncGameState` packets and Client cannot invoke `BroadcastTurnToAll()`.
  - **Premature client turn flip fix:** Added `_isEndTurnRequestPending` (`IsEndTurnRequestPending`) with an 8-second unscaled timeout. Client `RequestEndTurn()` now validates connection, non-pending state, and `activePlayerIndex == 2`, sends `RequestEndTurn`, and waits for Host's `SyncGameState` without locally mutating `activePlayerIndex`. Clears pending state on `SyncGameState`, disconnect, `StopNetworking()`, mode switch, or timeout (restoring client control with a toast notification).
- **Updated `Assets/Scripts/World/WorldMapManager.cs`**:
  - **M10:** Removed duplicate `manager.ProcessDailyIncome()` call after `manager.ProcessDaySkip()` in `OnEndTurnClicked()`.
  - Added `!net.IsMyTurn()` and Host `activePlayerIndex == 1` guards in `OnEndTurnClicked()`, and kept `endTurnButton.interactable` disabled whenever `!isMyTurn` or hero is moving.
- **Updated `Assets/Scripts/UI/TurnWaitingOverlayUI.cs`**:
  - **M3:** Removed `_btnForcePass`, `BtnForceTurn`, and `OnForcePassClicked()` cleanly.
  - Added `ShowPendingTurnConfirmation(int day, int week, int month)` and ensured `ShowWaiting(...)` restores the `WAITING FOR OPPONENT` header.

### Verification Checklist (Manual in Unity)
1. **Compile & EditMode Tests:**
   - Focus Unity Editor and verify zero Console compile errors/warnings.
   - Open **Window -> General -> Test Runner -> EditMode** and run all tests — confirm all 6 tests in `TurnEconomyRulesTests` (plus existing `NetPacketFramerTests`) pass.
2. **M10 (No Double Daily Income — Hotseat & Online):**
   - Start a new match (Hotseat or Online Host+Client). Record P1 and P2 starting Gold/Wood/Ore/Gems and check each player's owned town daily income (e.g. Town Hall `+500` Gold) and any claimed mines.
   - End Turn for P1, then End Turn for P2 to advance from Day 1 to Day 2.
   - Confirm each player received **exactly 1x** their daily town + mine income (not 2x).
   - Optionally advance to Day 8 (Week 2) and confirm weekly town creature growth triggers once on Day 8.
3. **M3 (Force Pass / Claim Turn Exploit Removed):**
   - In Online Host+Client Play Mode, inspect the waiting overlay on the inactive peer (Client during P1's turn, Host during P2's turn).
   - Confirm the `[ CLAIM TURN / FORCE PASS ]` button is completely gone and neither peer can steal the turn.
4. **M2 (Host-Authoritative P2 Merge):**
   - On Host (P1's turn): spend/gain resources, move P1's hero, build in P1's town, then End Turn.
   - On Client (P2's turn): move P2's hero, collect a pickable/chest or claim a mine, build in P2's town, then End Turn.
   - Confirm Host advances to Day 2 / Player 1's turn with:
     - **P1 intact:** P1's exact resources (+1x daily income), P1's hero position/stats, and P1's town buildings preserved.
     - **P2 merged:** P2's hero new position, P2's updated resources (+1x daily income), P2's town buildings, and P2's collected pickup/claimed mine reflected on Host and synced back cleanly to Client.
5. **Client Turn-Flip & Timeout Safety:**
   - While it is P2's turn on Client, click End Turn and verify Client shows **ENDING TURN — Waiting for Host (Player 1) to confirm turn transition...** briefly, then transitions to **WAITING FOR OPPONENT** once Host's `SyncGameState` arrives (no premature flip or double-click).
   - Disconnect test: while on P2's turn, stop Host (or close Host) before Client clicks End Turn -> clicking End Turn shows `NOT CONNECTED` toast and does not deadlock Client. If Host pauses/freezes mid-request (>8s without replying), Client shows `END TURN TIMEOUT` toast and unlocks control while staying on Day/P2.


## Phase 2, Step 3 — Save/Sync Completeness & World State Hygiene
- **Status:** Implemented; ready for user verification in Unity Editor & Play Mode.
- **Note:** `phase1_audit.md` is not in the workspace root; all targets were verified directly against `SaveSystem.cs`, `GameDataManager.cs`, `TownData.cs`, `WorldTown.cs`, `WorldMapManager.cs`, `WorldMapGenerator.cs`, `ResourceBarUI.cs`, and `GameNetManager.cs`.
- **Minor Follow-Up (Out of Scope for Step 3):** Adventure-map `WorldAdventureDwelling.availableCount` is not yet persisted in `GameDataManager`/`SaveSystem` (only town `TownData.dwellingReserves` is persisted in Step 3); track as a minor follow-up if desired.

### Verified Findings (Direct File Inspection)
1. **M9 — Incomplete Hero & Town/Dwelling Serialization (`SaveSystem.cs`, `GameDataManager.cs`, `TownData.cs`):**
   - `HeroSaveData` omits `backpack` (unequipped artifacts), `adventureSkillTokens`, `isDead`, and `xpToNextLevel` (all present on `HeroData`).
   - `TownSaveData.dwellingReserves` uses shallow list copies of `DwellingReserveEntry` (which lacks a parameterless constructor and aliases live objects), wipes `TownData`'s 14 default Tier 1–7 entries when legacy JSON has null/empty `dwellingReserves`, and is never re-bound to scene `WorldTown._townData` instances in `SynchronizeWorldEntities` or `SynchronizeClientTurnEntities`.
   - `LoadGame`, `ConvertHeroToSave`, `RestoreHeroFromSave`, and `WorldMapGenerator.GenerateFromSaveData` miss null guards on several lists, and legacy saves missing `xpToNextLevel` would leave `xpToNextLevel == 0` (risking an infinite loop in `HeroData.GainXP`).
   - `GameDataManager.InitializeStarterArmies()` overwrites `heroName`, `faction`, and `nativeTownId` before the `_hasInitializedArmiesOnce` early return on every `GetOrCreateInstance()` call.
2. **Volatile Siege Capture Callback (`WorldTown.cs`, `WorldMapManager.cs`, `GameDataManager.cs`):**
   - `WorldTown.Interact()` invokes `WorldMapManager.TriggerCustomBattle(..., () => ClaimTown(activePlayer))`, storing the delegate in scene-local `_onCustomBattleWonCallback`, which is destroyed on `SceneManager.LoadScene(battleSceneName)` and never invoked in `CheckPostBattleCleanup()`.
   - `TriggerCustomBattle` also skips saving the attacker hero's `worldPosition` and copies empty garrison slots without filtering; defeated enemy garrison is not cleared upon capture.
3. **World Initialization Races & Throwaway Client Map (`WorldMapManager.cs`, `WorldMapGenerator.cs`, `WorldTown.cs`, `GameNetManager.cs`):**
   - Both `WorldMapManager.Start()` and `WorldMapGenerator.Start()` run in undefined Unity execution order; if `WorldMapManager.Start()` runs first, it spawns fallback entities and runs `CheckPostBattleCleanup()` before `WorldMapGenerator` generates the real map.
   - `WorldTown` runs `InitializeTown()`, `SyncWorldPosition()`, and `CreateVisuals()` redundantly in both `Awake()` and `Start()` (and again in `SetPositionAndOwner()`), pushing premature default `TownData` into `GameDataManager.worldTowns` on `AddComponent<WorldTown>()`.
   - `WorldMapGenerator.SpawnTowns()` clears `gdm.worldTowns` whenever `!gdm.isGameLoadedFromSave`, wiping synced towns when `SaveSystem.ApplyGameStateFromJson` regenerates the map or when returning from a battle scene.
   - `WorldMapGenerator.GenerateFromSaveData()` leaves `gdm.isGameLoadedFromSave = true` and `gdm.loadedSaveData` populated, so returning from a later battle would reload the old save.
   - Multiplayer Clients generate a throwaway map from their local menu seed/preset on scene entry before receiving Host's initial `SyncGameState` (and if `SyncGameState` arrived while still in `MainMenuScene`, `mapGen` was null so the map was never built from it).
4. **Dead Code, Singleton Teardown & Per-Frame `FindObjectsByType` (`GameDataManager.cs`, `WorldMapManager.cs`, `WorldMapGenerator.cs`, `ResourceBarUI.cs`):**
   - `GameDataManager.AdvanceDay()` (lines 808–828) has zero references across `Assets/Scripts/` and conflicts with `ProcessDaySkip()`.
   - `GameDataManager`, `WorldMapManager`, and `WorldMapGenerator` lack `if (Instance == this) Instance = null;` in `OnDestroy()`, and `WorldMapManager` / `WorldMapGenerator` lack duplicate-instance guards in `Awake()`.
   - `WorldMapManager.Update()` calls `UpdateUI()` every frame -> `ResourceBarUI.UpdateUI()` calls `FindObjectsByType<WorldMine>(FindObjectsSortMode.None)` every frame; `WorldMapManager.Update()` also calls `GetActiveWorldHero()` -> `FindObjectsByType<WorldHero>()` every frame.

### Changes Applied
- **Created `Assets/Scripts/World/SaveSerialization/HommClone.World.SaveSerialization.asmdef`** (`autoReferenced: true`, `noEngineReferences: true`) and **`Assets/Scripts/World/SaveSerialization/SaveSerializationDtos.cs`**:
  - Pure C# DTOs (`DwellingReserveDto`, `ArmySlotDto`, `SecondarySkillDto`, `HeroStateDto`, `TownStateDto`) and `SaveSerializationRules` (XP curve calculation, backward-compatible legacy defaults/clamping, deep-copy & 14-slot Tier 1–7 `dwellingReserves` normalization).
- **Updated `Assets/Tests/EditMode/HommClone.EditModeTests.asmdef`** to reference `HommClone.World.SaveSerialization` and created **`Assets/Tests/EditMode/SaveSerializationTests.cs`** (6 NUnit EditMode tests covering JSON round-trip equality for M9 hero/town fields, deep-copy isolation, legacy JSON missing M9 fields, invalid/zero clamping, and missing/partial `dwellingReserves`).
- **Updated `Assets/Scripts/Towns/TownData.cs`**:
  - Added parameterless constructor to `DwellingReserveEntry`.
- **Updated `Assets/Scripts/World/GameDataManager.cs`**:
  - Added persistent siege fields (`pendingSiegeTownId`, `pendingSiegeTownPosition`, `pendingSiegeAttackerPlayerIndex`, `HasPendingSiege`, `ClearPendingSiege()`) cleared in `ResetToNewGame()` and `ResetSavedState()`.
  - Removed unused `AdvanceDay()`.
  - Added `OnDestroy()` singleton teardown (`if (Instance == this) Instance = null;`).
  - Moved hardcoded default hero name/faction/nativeTownId assignments in `InitializeStarterArmies()` below the `_hasInitializedArmiesOnce` guard so loaded/synced hero data is not overwritten.
- **Updated `Assets/Scripts/World/SaveSystem.cs`**:
  - Added `xpToNextLevel`, `isDead`, `adventureSkillTokens`, and `backpackArtifactIds` to `HeroSaveData` and full save/restore support in `ConvertHeroToSave` / `RestoreHeroFromSave` (matching `ArtifactData.id` lookup convention used by `equippedArtifacts`, with `SaveSerializationRules` legacy defaults & clamping).
  - Switched `TownSaveData.dwellingReserves` to `List<DwellingReserveDto>` with deep-copy conversion and default Tier 1–7 preservation in `CreateSaveDataSnapshot`, `LoadGame`, `ApplyGameStateFromJson`, and `MergeClientTurnStateFromJson`.
  - Added null guards across all save/load/sync/merge lists and cloned `PlayerResources`.
  - Updated `ApplyGameStateFromJson` to call `mapGen.GenerateMap(data.mapPreset, data.seed, preserveExistingTownData: true)` when `!mapGen.HasGeneratedMap` or seed/preset differs; updated `SynchronizeWorldEntities` and `SynchronizeClientTurnEntities` to re-bind scene `WorldTown` components via `RefreshFromGameData()`, remove dead `WorldHero` objects, refresh Fog of War, and invalidate `ResourceBarUI` mine cache.
- **Updated `Assets/Scripts/Towns/WorldTown.cs`**:
  - Removed redundant `Awake()` initialization and guarded `Start()` with `_isInitialized` so `AddComponent<WorldTown>()` + `SetPositionAndOwner(...)` initializes once without pushing premature default `TownData`.
  - Added `RefreshFromGameData()` and updated `Interact()` siege branch to call `WorldMapManager.TriggerSiegeBattle(...)`.
- **Updated `Assets/Scripts/World/WorldMapGenerator.cs`**:
  - Removed `Start()`; added `HasGeneratedMap`, `InitializeWorldMap(bool preserveExistingState = false)`, and `ApplyPersistedWorldState(GameDataManager gdm)`.
  - Added `preserveExistingTownData` flag to `GenerateMap(...)` / `SpawnTowns(...)` so synced towns and post-battle town ownership/buildings/dwellings are preserved; cleared `gdm.isGameLoadedFromSave` and `gdm.loadedSaveData` after `GenerateFromSaveData`.
  - Added duplicate-instance guard in `Awake()`, `OnDestroy()` singleton cleanup, and `ResourceBarUI.Instance?.InvalidateMineCache()` after map generation/clear.
- **Updated `Assets/Scripts/World/WorldMapManager.cs`**:
  - Replaced volatile `_onCustomBattleWonCallback` / `TriggerCustomBattle` with `TriggerSiegeBattle(...)` writing persistent siege state to `GameDataManager` (saving hero position, filtering valid garrison slots); cleared pending siege state in `TriggerBattleEncounter` / `TriggerPvPBattleEncounter`.
  - Updated `CheckPostBattleCleanup()` to ALWAYS call `ClearPendingSiege()` on return (both win and loss/retreat) and capture the town + clear defeated enemy garrison ONLY when the attacker won.
  - Sequenced `WorldMapManager.Start()` -> `WorldMapGenerator.InitializeWorldMap(...)` explicitly, skipping local map generation for a Multiplayer Client ONLY when `!HasReceivedInitialHostSync` (applying buffered Host state immediately if pending, or regenerating with `preserveExistingState: true` when `HasReceivedInitialHostSync == true` such as after returning from battle).
  - Added duplicate-instance guard in `Awake()` and `OnDestroy()` singleton cleanup.
  - Eliminated per-frame `FindObjectsByType` calls by caching `_activeHero` and gating per-frame `UpdateUI()` on movement or tracked UI state changes.
- **Updated `Assets/Scripts/UI/ResourceBarUI.cs`**:
  - Cached scene `WorldMine` references (`_cachedMines`) with `InvalidateMineCache()` and graceful rebuild if any cached entry is Unity-null (`== null`), plus `OnDestroy()` singleton cleanup.
- **Updated `Assets/Scripts/Network/GameNetManager.cs`**:
  - Added `HasReceivedInitialHostSync` and `HasPendingHostStateSync` buffering Host's initial `SyncGameState` if it arrives before `WorldMapScene` finishes loading and applying it immediately in `NotifyClientSceneReady()`, reset cleanly in `StopNetworking()`.

### Verification Checklist (Manual in Unity)
1. **Compile & EditMode Tests:**
   - Focus Unity Editor and confirm zero Console compile errors or warnings.
   - Open **Window -> General -> Test Runner -> EditMode** and run all tests — confirm all 6 tests in `SaveSerializationTests` (plus existing `NetPacketFramerTests` and `TurnEconomyRulesTests`) pass.
2. **M9 Round-Trip Save/Load & Online Merge:**
   - Start a match (Hotseat or Online Host+Client). Verify Hero has backpack artifacts (e.g., `boots_speed`, `lion_blade`, `lion_armor`), check `adventureSkillTokens`, gain XP or level up, and build a creature dwelling in a town so its `availableCount` is non-zero (recruit a few units so it is a partial count, e.g. 12 instead of 0).
   - Press `F5` (QuickSave) and then `F9` (QuickLoad) — confirm backpack artifacts, `adventureSkillTokens`, `xpToNextLevel`, `isDead`, and town dwelling `availableCount` match exact pre-save values.
   - In Online Host+Client: on P2's turn, unequip an artifact into P2's backpack, recruit partially from a P2 town dwelling, and End Turn -> confirm Host and synced Client both preserve P1's state and reflect P2's exact backpack, tokens, XP threshold, and town dwelling reserves.
3. **Legacy Save Backward Compatibility:**
   - Take an older `.json` save (or edit a test save in `Application.persistentDataPath/Saves/` to remove `backpackArtifactIds`, `adventureSkillTokens`, `isDead`, `xpToNextLevel`, and `dwellingReserves`) and load it via In-Game Menu -> Load Save.
   - Confirm zero Console exceptions, hero loads alive with valid non-zero `xpToNextLevel` (gaining XP afterwards does not freeze), and town dwellings initialize cleanly with 0 reserves.
4. **Siege Capture Persistence Across Battle Scene:**
   - Put at least one creature stack inside an enemy town's garrison, attack the enemy town with the active hero, and **win** the battle -> upon returning to `WorldMapScene`, confirm the town banner flips to the attacker's color, `TownData.ownerPlayerIndex` updates, the defeated enemy garrison is cleared, and no stale siege state triggers on subsequent normal monster battles.
   - Repeat a siege against a strong garrison and **lose/retreat** -> confirm upon returning to `WorldMapScene` the town remains enemy-owned and winning a later normal monster battle does NOT capture that town.
5. **World Init Order & No Throwaway Client Map:**
   - Start **Host** on one instance (e.g., Large map, seed `99999`), then join as **Client** from a second instance whose Main Menu has a different preset/seed (e.g., Small map, seed `12345`).
   - Check Client's Console log: confirm `[WorldMapManager] Client awaiting initial Host SyncGameState; skipping throwaway local map generation.` (or buffered apply on scene ready) and that `[WorldMapGenerator] Generating Procedural Map` runs **only once** with Host's exact preset & seed (`Large`, `99999`), with towns/buildings intact.
   - Have Client fight a neutral monster battle and return to `WorldMapScene` -> confirm Client immediately rebuilds Host's map with `preserveExistingState: true` (keeping towns, mines, and previously defeated monsters/chests intact).
6. **Per-Frame Performance & Singleton Teardown:**
   - Open Unity Profiler (or watch frame timing) while idle on `WorldMapScene` — confirm `ResourceBarUI.UpdateUI` / `FindObjectsByType<WorldMine>` no longer spikes every frame, and mine daily income still updates immediately after claiming a mine.
   - Transition back to Main Menu and start a fresh match — confirm zero duplicate-singleton warnings or stale `Instance` references.


## Phase 2, Steps 4 & 5 — World Movement Sync, Pre-PvP Sync & Battle Scene Handshake
- **Status:** Implemented; ready for user verification in Unity Editor & Play Mode.
- **Note:** Verified directly against `GameNetManager.cs`, `WorldMapManager.cs`, `WorldGridManager.cs`, `WorldHero.cs`, `WorldFogOfWarManager.cs`, `BattleSetupManager.cs`, `BattleInteractionManager.cs`, and `SaveSystem.cs`.

### Verified Findings (Direct File Inspection)
1. **M7 — Target-Only Hero Movement Desync & Missing Authority Check (`GameNetManager.cs`, `WorldMapManager.cs`, `WorldHero.cs`, `WorldGridManager.cs`):**
   - `WorldMapManager.Update()` called `BroadcastHeroMove(_activeHero.PlayerIndex, targetPos)` with only the clicked target coordinate while passing the full un-truncated A* `_selectedPath` into `WorldHero.MoveAlongPathCoroutine`.
   - `GameNetManager` (`NetPacketType.HeroMove`) encoded only `(playerIndex, targetX, targetY)`, performed **no validation** that `pIndex` was the remote peer or matched `GameDataManager.activePlayerIndex`, and called `WorldHero.MoveTo(targetPos)` -> `WorldGridManager.FindPath(...)` to recompute A* locally using unsynced local scene state, `GetActiveHero().GetPathfindingDiscount()`, and local MP.
   - If the mover stopped mid-path due to MP exhaustion, an encounter/pickup/mine/chest/town tile (`CheckTileEncounter`), or a right-click interrupt (`StopMovement()`), or issued a rapid second move while the remote lerp was still finishing (`if (_isMoving) yield break;`), the remote hero desynced or dropped the move.
2. **M6 — Missing Pre-PvP Battle State Sync (`WorldMapManager.cs`, `GameNetManager.cs`, `SaveSystem.cs`, `BattleSetupManager.cs`):**
   - `WorldMapManager.TriggerPvPBattleEncounter()` sent an empty `NetPacketType.StartPvPBattle` packet and immediately loaded `battleSceneName`.
   - `GameNetManager` (`NetPacketType.StartPvPBattle`) set `gdm.isPvPBattle = true` and loaded `SampleScene` without syncing mid-turn changes (recruited units, garrison swaps, neutral-battle casualties/XP/level-ups, unlocked perks like `tactics`, learned spells, or equipped/backpack artifact changes), causing `BattleSetupManager.Start()` to initialize divergent armies and hero stats on Host vs Client.
3. **M5 — Missing Scene-Transition Handshake & Dropped Battle/World Packets (`GameNetManager.cs`, `BattleSetupManager.cs`, `BattleInteractionManager.cs`, `WorldMapManager.cs`):**
   - `GameNetManager` (`NetPacketType.DeploymentSync` and `NetPacketType.BattleAction`) looked up `FindFirstObjectByType<BattleSetupManager>()` / `FindFirstObjectByType<BattleInteractionManager>()` and **silently dropped** the packet if `null`.
   - If `DeploymentSync` arrived after `SampleScene` loaded `Awake()` but before `BattleSetupManager.Start()` -> `StartDeployment()` ran, `StartDeployment()` destroyed all scene `CreatureStack`s and wiped the prematurely applied remote deployment, soft-locking deployment.
   - `NotifyClientSceneReady()` only flushed initial `_pendingHostStateJson` for Client without sending a real `SceneReady` ack packet or buffering early `HeroMove` packets arriving while a peer transitioned back from `SampleScene` to `WorldMapScene`.

### Changes Applied
- **Created `Assets/Scripts/Network/Sync/HommClone.Network.Sync.asmdef`** (`autoReferenced: true`, `noEngineReferences: true`), **`HeroMoveCodec.cs`**, and **`SceneHandshakeStateMachine.cs`**:
  - `HeroMoveCodec`: Binary encode/decode for `(playerIndex, remainingMovementPoints, ordered GridStep[] path)` (`1..1024` steps, finite non-negative MP validation) + `IsAuthorizedMover(packetPlayerIndex, localPlayerIndex, activeTurnPlayerIndex)`.
  - `SceneReadyCodec` & `SceneHandshakeStateMachine<TWorldPacket, TBattlePacket>`: Binary `SceneReady` (`playerIndex`, `NetSceneId`) codec, dual-controller Battle readiness gate (`IsBattleSetupReady && IsBattleInteractionReady`), single-controller World readiness gate, bounded FIFO queues (`256` max), duplicate `SceneReady` suppression per scene load, immediate flush halt if a dispatched packet triggers scene unload/transition (e.g., `ReturnToWorld`), destination-safe transition clearing, and `ResetAll()` on disconnect/`StopNetworking()`.
- **Updated `Assets/Tests/EditMode/HommClone.EditModeTests.asmdef`** to reference `HommClone.Network.Sync` and created **`Assets/Tests/EditMode/WorldBattleSyncTests.cs`** (6 NUnit EditMode tests covering `HeroMoveCodec` round-trip, malformed/unauthorized move rejection, `SceneReadyCodec` round-trip, dual-controller Battle buffering + FIFO flush + duplicate `SceneReady` suppression, immediate stop-on-unload mid-flush, and transition/disconnect buffer hygiene).
- **Updated `Assets/Scripts/World/SaveSystem.cs`**:
  - Factored `MergeClientTurnDataOnly(...)` and added `ApplyPreBattleSyncFromJson(string json, bool isFromClient, int clientPlayerIndex = 2)` so pre-PvP state applies directly into `GameDataManager` memory before `SceneManager.LoadScene` (full Host state on Client; Host-authoritative P2-only merge on Host) without wasted World Map tile regeneration right before unloading `WorldMapScene`.
- **Updated `Assets/Scripts/Network/GameNetManager.cs`**:
  - Added `NetPacketType.SceneReady = 10` and `NetStartPvPBattleData`.
  - Updated `BroadcastHeroMove(...)` and `NetPacketType.HeroMove` handler to use `HeroMoveCodec`, validate remote active-turn authority, buffer via `_sceneHandshake` if `WorldMapScene` is not yet ready, and replay via `WorldHero.ReplayRemotePath(...)`.
  - Updated `BroadcastStartPvPBattle()` and `NetPacketType.StartPvPBattle` handler to snapshot and apply `ApplyPreBattleSyncFromJson(...)` atomically before loading the battle scene, and call `_sceneHandshake.BeginTransitionToBattle()`.
  - Routed `DeploymentSync` and `BattleAction` (including `ReturnToWorld`) through a single unified Battle FIFO queue in `_sceneHandshake`, halting flush immediately on `ReturnToWorld` (`BeginTransitionToWorld()`).
  - Added `NotifyWorldSceneReady` / `NotifyWorldSceneUnloaded`, `NotifyBattleSetupReady` / `NotifyBattleSetupUnloaded`, and `NotifyBattleInteractionReady` / `NotifyBattleInteractionUnloaded` emitting `NetPacketType.SceneReady` once per scene load and flushing buffered packets in FIFO order; cleared stale queues on disconnect and `StopNetworking()`.
- **Updated `Assets/Scripts/World/WorldFogOfWarManager.cs`**:
  - Added `RefreshRemoteHeroVisibility(WorldHero remoteHero)` updating only the opponent hero's renderer/collider visibility against the local player's sight sources without ever revealing or mutating local Fog of War tiles around the remote hero; fixed `localPlayer` resolution in non-Hotseat modes so Host never falls back to `activePlayerIndex == 2` if disconnected.
- **Updated `Assets/Scripts/World/WorldHero.cs`**:
  - Added `ReplayRemotePath(List<Vector2Int> authoritativePath, float finalRemainingMp)` stepping strictly through the authoritative path without A* recomputation, interrupting any trailing lerp cleanly so consecutive moves are never dropped, calling `RefreshRemoteHeroVisibility(this)` on each step, and setting authoritative `currentMovementPoints`.
  - Added a 1-tile authoritative stop/snap `BroadcastHeroMove` when the active local player interrupts movement mid-walk via right-click (`StopMovement()`).
- **Updated `Assets/Scripts/World/WorldMapManager.cs`**:
  - Added `BuildExecutableMovePath(...)` and `WillTileStopMovement(...)` so `BroadcastHeroMove` sends the exact MP-bounded, encounter-stopped path and remaining MP before starting movement (skipping 0-step moves).
  - Synced `_activeHero.GridPosition` into `HeroData.worldPosition` in `TriggerPvPBattleEncounter` before `BroadcastStartPvPBattle()`.
  - Wired `NotifyWorldSceneReady(this)` in `Start()` and `NotifyWorldSceneUnloaded(this)` in `OnDestroy()`.
- **Updated `Assets/Scripts/Turns/BattleSetupManager.cs` & `Assets/Scripts/Interaction/BattleInteractionManager.cs`** *(registration hooks only)*:
  - Added duplicate-instance guards in `Awake()`, `NotifyBattleSetupReady(this)` / `NotifyBattleInteractionReady(this)` at the end of `Start()`, and `NotifyBattleSetupUnloaded(this)` / `NotifyBattleInteractionUnloaded(this)` + `Instance = null` in `OnDestroy()`.

### Verification Checklist (Manual in Unity)
1. **Compile & EditMode Tests:**
   - Focus Unity Editor and verify zero Console compile errors/warnings.
   - Open **Window -> General -> Test Runner -> EditMode** and run all tests — confirm all 6 tests in `WorldBattleSyncTests` pass alongside existing EditMode suites (24/24 total).
2. **M7 — Full-Path Movement, Mid-Path Stops & Fog Privacy (Host + Client):**
   - Connect **Host (P1)** and **Client (P2)**.
   - On P1's turn, move P1's hero along a multi-tile path inside P2's fog of war: confirm P2's fog does **not** reveal around P1's hero, and when P1 walks into P2's sight radius, P1 appears smoothly along the exact road/detour tiles P1 took.
   - Click a distant target beyond P1's remaining MP (grey preview tail) or a path ending on a pickup/chest/mine: confirm P1 stops at the exact MP-limit/interaction tile on **both** Host and Client.
   - Start a long move and right-click mid-walk to interrupt (`StopMovement()`): confirm the remote peer snaps/stops on the exact interrupted tile with matching MP.
3. **M6 — Pre-PvP Mid-Turn State Sync (Both Initiator Directions):**
   - **Host initiates PvP:** On P1's turn, recruit extra units in P1's town (or equip/unequip artifacts in P1's Hero Sheet, or fight a neutral stack to gain XP/casualties), then attack P2's hero on the same turn without ending turn first. Confirm **both** Host and Client enter `SampleScene` with identical P1 & P2 unit counts, hero Attack/Defense/Morale/Luck stats, spells, and `tactics` deployment rows.
   - **Client initiates PvP:** Repeat on P2's turn (P2 recruits units / swaps artifacts mid-turn, then attacks P1's hero). Confirm Host merges P2's updated army/hero stats (while keeping P1 intact) and both peers see identical armies and stats in Deployment and Combat.
4. **M5 — Battle Scene Handshake & Early Packet Buffering:**
   - Enter a PvP battle between Editor and Standalone Build (where one instance loads `SampleScene` faster). Check Console logs on both peers for `[GameNetManager] Sent SceneReady (Battle)` and `[GameNetManager] Handshake ACK: Remote Player X is ready in scene 'Battle'`.
   - On the faster-loading Host (P1), immediately place troops and click **CONFIRM PLACEMENT** as fast as possible before/while Client finishes loading `SampleScene`: confirm Client does **not** drop `DeploymentSync` or get stuck on `WAITING FOR PLAYER 1 TO DEPLOY...`, sees P1 transition cleanly into **PLAYER 2 DEPLOYMENT PHASE**, deploys P2, and enters Combat cleanly on both peers.
   - Finish the PvP battle and click **Return to World Map**: confirm both peers transition cleanly back to `WorldMapScene`, exchange `SceneReady (WorldMap)` once (no duplicate `SceneReady` spam), and resume turn play without dropped moves.


## Phase 2, Step 6 — Battle Sync, Deterministic Combat RNG & Action Validation
- **Status:** Implemented; ready for user verification in Unity Editor & Play Mode (Phase 2 complete).
- **Note:** `phase1_audit.md` is not present in the workspace root; all targets were verified directly against `GameNetManager.cs`, `BattleSetupManager.cs`, `BattleInteractionManager.cs`, `TurnManager.cs`, `CreatureStack.cs`, `GameDataManager.cs`, and `BattleUIManager.cs` (read-only check for `Wait`/`Defend`/`ReturnToWorld` action payloads).

### Verified Findings (Direct File Inspection)
1. **M4 — Unseeded Global `UnityEngine.Random` Desync in PvP Combat (`CreatureStack.cs`, `TurnManager.cs`, `GameNetManager.cs`, `BattleSetupManager.cs`, `GameDataManager.cs`):**
   - `NetStartPvPBattleData` (`GameNetManager.cs`, lines 98–102) carries only `initiatorPlayerIndex` and `gameStateJson` with no `battleRngSeed`, and neither `GameDataManager` nor `BattleSetupManager.StartCombatPhase()` seeds an isolated combat RNG stream before `_turnManager.StartBattle()`.
   - Because each peer replays `NetBattleActionData` locally (`MeleeAttackCoroutine`, `RangedAttackCoroutine`, `Retaliate`), Host and Client roll damage, Luck, and `vanguard_valor` retaliation morale independently against unsynchronized `UnityEngine.Random`, causing immediate HP/stack-count/ATB divergence in PvP.
   - **Complete Inventory of `UnityEngine.Random` Call Sites in Combat Files:**
     - `CreatureStack.cs:403` (`CalculateRawDamage`): `Random.Range(MinDamage * count, (MaxDamage * count) + 1)` — **Gameplay-affecting** (base stack damage roll) -> **route to `BattleRng`**.
     - `CreatureStack.cs:409` (`CalculateRawDamage`): `Random.value < luckChance` — **Gameplay-affecting** (Good Luck 2x damage proc) -> **route to `BattleRng`**.
     - `CreatureStack.cs:423` (`CalculateRawDamage`): `Random.value < badLuckChance` — **Gameplay-affecting** (Bad Luck 0.5x damage proc) -> **route to `BattleRng`**.
     - `CreatureStack.cs:1059` (`MeleeAttackCoroutine`): `UnityEngine.Random.value < 0.5f` — **Cosmetic camera** (`_useCinematicCameraForCurrentAttack` when already adjacent) -> **keep on `UnityEngine.Random`**.
     - `CreatureStack.cs:1192` (`RangedAttackCoroutine`): `UnityEngine.Random.value < 0.5f` — **Cosmetic camera** (`_useCinematicCameraForCurrentAttack`) -> **keep on `UnityEngine.Random`**.
     - `CreatureStack.cs:1294` (`Retaliate`): `Random.value` vs `moraleChance` — **Gameplay-affecting** (`vanguard_valor` perk +33 ATB & `fervent_strike` +3 Attack proc on retaliation; active in PvP as well as PvE) -> **route to `BattleRng`**.
     - `CreatureStack.cs:1369` (`MoveAlongPathCoroutine`): `UnityEngine.Random.value < 0.5f` — **Cosmetic camera** (`_useCinematicCameraForCurrentAttack` on move-and-attack) -> **keep on `UnityEngine.Random`**.
     - `TurnManager.cs:389` (`AdvanceTimeToNextTurn`): `Random.value < badMoraleChance` — **Gameplay-affecting** (Bad Morale turn skip, gated by `!isPvP`) -> **route to `BattleRng`**.
     - `TurnManager.cs:432` (`ExecuteAction`): `Random.value < moraleChance` — **Gameplay-affecting** (Good Morale extra-turn ATB=50 + perks, gated by `!isPvP`) -> **route to `BattleRng`**.
     - `TurnManager.cs:512` (`ExecuteDefend`): `Random.value < moraleChance` — **Gameplay-affecting** (Good Morale on Defend ATB=50 + `rallying_defense`, **missing `!isPvP` gate**) -> **add `!isPvP` gate & route to `BattleRng`**.
     - `BattleSetupManager.cs:1272` (`DeployBotAI`): `Random.Range(i, validTiles.Count)` — **PvE-only bot setup** (`if (!_isPVP)`), never runs in PvP -> **keep on `UnityEngine.Random`**.
     - `BattleInteractionManager.cs`: **0** `Random` calls.
     - `BattleUIManager.cs:454` (`SpawnDamageText`, read-only check): `Random.Range(...)` floating text offset — **Cosmetic UI** -> **keep on `UnityEngine.Random`**.
2. **M12 — Unsequenced, Unvalidated Remote Battle Actions & Concurrent Execution While Busy (`GameNetManager.cs`, `BattleInteractionManager.cs`):**
   - `NetBattleActionData` (`GameNetManager.cs`, lines 86–95) has no `sequenceId`.
   - `BattleInteractionManager.ExecuteRemoteBattleAction` (lines 942–1118) executes immediately without checking `_isBusy`, sequence ordering, `action.sourcePlayerIndex != localPlayerIndex`, or `_turnManager.ActiveUnit.PlayerIndex == action.sourcePlayerIndex`. Because cosmetic cinematic camera rolls (`+0.8s` `WaitForSeconds` on `StopCinematicStrike`) can differ per peer, a peer that skipped the cinematic zoom can finish its turn and send the next `BattleAction` while the receiving peer is still `_isBusy == true` in its previous attack coroutine—causing concurrent coroutines and corrupted turn state.
   - Fallback lookups in `ExecuteRemoteBattleAction` (`Move`/`MeleeAttack`/`RangedAttack` falling back to `_turnManager.ActiveUnit` when `unitPos` lookup fails, and `HeroAttack`/`CastSpell` calling `EndTurn()` when target/hero/spell is null on lines 1048 & 1085) allow invalid packets to mutate state or skip the active turn.
   - Payload details confirmed via `BattleUIManager.cs` (read-only): `Wait` and `Defend` omit `unitPos` (relying on `_turnManager.ActiveUnit` + `sourcePlayerIndex`), and `ReturnToWorld` fires after victory (`_turnManager.ActiveUnit == null`, `!p1Alive || !p2Alive`) and currently re-broadcasts `ReturnToWorld` back to the sender when `ui.ReturnToWorldMap()` runs on the receiver.
3. **M13 & Missing `ExecuteDefend` PvP Morale Gate (`TurnManager.cs`):**
   - `TurnManager.Update()` (lines 99–142) listens unconditionally for `T` (`ExecuteAction`), `Y` (`ExecuteWait`), `U` (`ExecuteDefend`), and `P` (`HighlightActiveReachableTiles`) in all builds, during online PvP matches, and even while typing in chat/UI `TMP_InputField` / `InputField` controls.
   - `TurnManager.ExecuteDefend()` computes `bool isPvP = gdm != null && gdm.isPvPBattle;` on line 499, but line 509 (`if (stack.Morale > 0 && !stack.HasHadGoodMoraleExtraTurn)`) omits `!isPvP &&`, unlike `AdvanceTimeToNextTurn()` (line 386) and `ExecuteAction()` (line 429).

### Changes Applied
- **Created `Assets/Scripts/Combat/Sync/HommClone.Combat.Sync.asmdef`** (`autoReferenced: true`, `noEngineReferences: true`), **`BattleRng.cs`**, and **`BattleActionStateMachine.cs`**:
  - `BattleRng`: Pure `System.Random` wrapper (`BattleRng.Shared` + `InitializeShared(seed)` + instance `Reseed(seed)` / `Reset()` / `RollCount` / `CurrentSeed`), exact `[minInclusive, maxExclusive)` semantics matching `UnityEngine.Random.Range(int, int)`, strict `[0f, 1f)` 24-bit mantissa `NextFloat()`, and safe non-throwing `min >= max` / `maxExclusive <= 0` handling.
  - `BattleActionStateMachine<TPayload>`: Monotonic outbound/inbound `sequenceId` tracking, immediate ingress rejection of invalid senders, non-positive IDs, duplicates/stale IDs, and out-of-order gaps, FIFO buffering while `IsBusy` is active, deferred domain validation at dequeue/execution time, re-entrancy-safe sequential draining that pauses whenever an async coroutine re-acquires `IsBusy`, and `Reset()` / `ClearPendingQueue()`.
- **Updated `Assets/Tests/EditMode/HommClone.EditModeTests.asmdef`** to reference `HommClone.Combat.Sync` and created **`Assets/Tests/EditMode/CombatSyncTests.cs`** (7 NUnit EditMode tests covering `BattleRng` determinism, `Reset`/`Reseed`, `[min, max)` & degenerate `min >= max` safe bounds, in-order action execution, duplicate/stale/out-of-order/invalid-sender/wrong-turn rejection, FIFO busy-lock queuing & sequential drain, and battle-end/disconnect reset).
- **Updated `Assets/Scripts/World/GameDataManager.cs`**:
  - Added transient `[System.NonSerialized]` runtime handoff helpers (`SetPendingBattleRngSeed`, `TryConsumePendingBattleRngSeed`, `ClearPendingBattleRngSeed`) cleared in `ResetToNewGame()` and `ResetSavedState()`.
- **Updated `Assets/Scripts/Network/GameNetManager.cs`**:
  - Added `battleRngSeed` to `NetStartPvPBattleData` and `sequenceId` to `NetBattleActionData`.
  - Generated and applied synchronized `battleRngSeed` in `BroadcastStartPvPBattle()` and `NetPacketType.StartPvPBattle` (supporting both Host-initiated and Client-initiated PvP) and reset `_outboundBattleSequenceId = 0`.
  - Stamped monotonic `action.sequenceId = ++_outboundBattleSequenceId` in `BroadcastBattleAction`, reset on battle start/disconnect/`StopNetworking()`, and added `SetSuppressReturnToWorldBroadcast` to prevent `BattleUIManager.ReturnToWorldMap()` from echoing a redundant `ReturnToWorld` packet back to the sender.
- **Updated `Assets/Scripts/Turns/BattleSetupManager.cs`**:
  - In `StartCombatPhase()` (immediately before `_turnManager.StartBattle()`), reset battle action sequencing state and initialized `BattleRng.Shared` from `TryConsumePendingBattleRngSeed` so both peers start combat at roll 0 with the exact same seed.
- **Updated `Assets/Scripts/Creatures/CreatureStack.cs`**:
  - Routed the 4 gameplay-affecting rolls (`CalculateRawDamage` damage range, Good Luck, Bad Luck, and `Retaliate` `vanguard_valor` morale roll) through `BattleRng.Shared`, leaving the 3 cosmetic cinematic camera `UnityEngine.Random.value` rolls untouched on `UnityEngine.Random`.
- **Updated `Assets/Scripts/Turns/TurnManager.cs`**:
  - Routed the 3 morale rolls (`AdvanceTimeToNextTurn`, `ExecuteAction`, `ExecuteDefend`) through `BattleRng.Shared`.
  - Added the missing `!isPvP &&` gate to `ExecuteDefend()`'s Good Morale check (matching `AdvanceTimeToNextTurn()` and `ExecuteAction()`).
  - Gated debug hotkeys (`T`, `Y`, `U`, `P`) behind `#if UNITY_EDITOR`, disabled them whenever online networking is active (`CurrentMode != NetGameMode.Hotseat || IsConnected` or `GameMode.OnlineLan`), and blocked them whenever any `TMP_InputField` or `UnityEngine.UI.InputField` is focused.
- **Updated `Assets/Scripts/Interaction/BattleInteractionManager.cs`**:
  - Integrated `BattleActionStateMachine<NetBattleActionData>`, synchronizing `IsBusy` across all local and remote actions.
  - Added full remote action validation before execution: `SetupState == Combat`, `ActiveUnit != null && !ActiveUnit.IsDead && ActiveUnit.PlayerIndex == action.sourcePlayerIndex` (`unitPos`-free validation for `Wait` and `Defend`), exact `unitPos` & destination footprint check for `Move`, living enemy target & `CanShoot()` checks for `MeleeAttack`/`RangedAttack`/`HeroAttack`, spell lookup + mana + buff/debuff target allegiance check for `CastSpell`, and post-combat completion check (`!p1Alive || !p2Alive || ActiveUnit == null`) for `ReturnToWorld`. Removed turn-skipping `EndTurn()` fallbacks on invalid `HeroAttack`/`CastSpell` packets.
  - Wired FIFO queued remote-action draining across **all** turn/action completion paths: `EndTurn()` coroutine completion, `IsBusy` `true -> false` transitions, `TurnManager.OnTurnChanged` (covering `ExecuteWait`, `ExecuteDefend`, `ExecuteAction`, and `StartBattle`), and synchronous loop continuation inside `DrainReadyActions`.
  - Cleared/reset the queue on combat start, `ReturnToWorld`, `GameNetManager.OnDisconnected`, and `OnDestroy()`.

### Step 6 Verification Checklist (Manual in Unity)
1. **Compile & All EditMode Tests (31/31):**
   - Focus Unity Editor and confirm zero Console compile errors or warnings.
   - Open **Window -> General -> Test Runner -> EditMode** and run **Run All**: confirm all 7 new tests in `CombatSyncTests` pass alongside `NetPacketFramerTests`, `TurnEconomyRulesTests`, `SaveSerializationTests`, and `WorldBattleSyncTests` (**31/31 green**).
2. **M4 — Deterministic PvP Combat RNG (Damage, Luck & Retaliation):**
   - Connect **Host (P1)** and **Client (P2)** (Editor + Standalone Build) and start a PvP battle (test once initiated by Host on P1's turn, and once initiated by Client on P2's turn).
   - Check Console logs on both peers at battle start: confirm `[BattleSetupManager] Seeded BattleRng with synchronized PvP seed: <SEED>` logs the **exact same `<SEED>`** on both Host and Client.
   - Exchange multiple Melee Attacks (with Retaliations), Ranged Attacks, Hero Strikes, and Spells (and equip Luck / `vanguard_valor` perks if available). Confirm after every single strike and retaliation that **exact damage numbers, Good/Bad Luck procs, top-unit remaining HP, and stack counts stay 100% identical** on both screens—even when one peer triggers a cinematic camera zoom and the other does not.
3. **M12 — Sequencing, Busy-Lock FIFO Queuing & `Wait`/`Defend`/`ReturnToWorld` Sync:**
   - During PvP combat, when one player has two back-to-back turns (e.g., high-initiative troop followed by Hero, or after a `WAIT` action), issue the second action immediately as fast as possible after the first finishes locally (while the remote peer may still be finishing a `+0.8s` cinematic camera zoom-out).
   - Confirm the remote peer logs sequential `Executing remote BattleAction: ... (seq 1)`, `(seq 2)`, etc., **never** runs two animations concurrently, **never** drops the second action, and executes `WAIT` and `DEFEND` buttons cleanly on both peers.
   - Finish the PvP battle and click **RETURN TO WORLD MAP** on either peer: confirm both peers return to `WorldMapScene` cleanly with identical surviving armies and no echoed duplicate `ReturnToWorld` warning.
4. **M13 & `ExecuteDefend` PvP Morale Gate:**
   - During an online PvP battle (in both Editor and Build), press `T`, `Y`, `U`, and `P` directly and also type `"test you up"` into the Multiplayer Chat input box: confirm **zero** debug turn skips/waits/defends/highlights trigger.
   - Equip positive Morale artifacts (e.g., `lion_helm` `+2 Morale` / `amulet_life` `+1 Morale`) in an online PvP battle and click **DEFEND** repeatedly across turns: confirm `ExecuteDefend` applies the `+5` defense bonus and sets ATB to `0` deterministically on both peers without rolling unsynced PvE Good Morale extra turns.
   - *(Editor Hotseat sanity check)*: Run a local non-networked Hotseat/PvE battle in Unity Editor with no input field focused -> confirm `T`/`Y`/`U`/`P` still work for Editor-only local testing and are blocked if an input field is focused.

---

## Full Phase 2 End-to-End Verification Checklist (Host + Client Master Pass)
Run one complete two-instance session (**Unity Editor as Host P1** + **Standalone Build as Client P2**, then swap or test Client-initiated flows) through this end-to-end checklist before closing Phase 2:

1. **EditMode Test Suite Gate:**
   - Run all EditMode tests in Unity Test Runner -> confirm **31/31** pass (`NetPacketFramerTests`, `TurnEconomyRulesTests`, `SaveSerializationTests`, `WorldBattleSyncTests`, `CombatSyncTests`).
2. **Lobby Connect, Map Sync & Extra-Client Rejection (Steps 1 & 3):**
   - Host starts an Online match on port `7777` (e.g., Medium/Large map, custom seed); Client joins `127.0.0.1:7777` (even with different menu defaults).
   - Confirm Client skips throwaway map generation, generates the map **once** from Host's authoritative `SyncGameState`, exchanges `SceneReady (WorldMap)`, and rejects any 3rd TCP connection attempt without disrupting Client.
   - Send 3–4 rapid chat messages from each peer -> confirm strict FIFO arrival and that typing `T`/`Y`/`U`/`P`/`Esc` in chat causes no side effects.
3. **World Movement, Fog Privacy & Mid-Path Interrupts (Step 4):**
   - Move P1 along curved multi-tile paths, stop at MP limits or pickups/chests/mines, and right-click mid-walk to interrupt movement: confirm P2's fog of war never reveals around P1, and once P1 enters P2's sight radius, P1 follows the exact tiles and stops on the exact coordinate with matching MP.
4. **Turn Authority, No Force-Pass & Single Daily Income (Step 2):**
   - Verify the waiting overlay on the inactive peer has **no** `Claim Turn / Force Pass` button and `End Turn` is disabled when it is not your turn.
   - Have P1 spend/collect resources, build in Haven town, equip/unequip backpack artifacts; End Turn to P2.
   - Have P2 claim a mine/chest, build & partially recruit from a Necropolis town dwelling, swap artifacts; click End Turn -> confirm Client briefly displays pending confirmation until Host's authoritative `SyncGameState` advances to **Day 2 / P1** with **P1 untouched**, **P2 merged** (including backpack, tokens, XP threshold, dwelling reserves), and **exactly 1x** daily town + mine income awarded to each player.
5. **PvE & Siege Persistence Mid-Multiplayer (Step 3):**
   - Fight a neutral monster stack (and/or siege a garrisoned neutral/enemy town) and return to `WorldMapScene`: confirm map towns/mines/defeated monsters persist cleanly and winning a siege captures the town and clears its defeated garrison (while losing/retreating does not capture).
6. **Pre-PvP Sync, Battle Handshake, Deterministic Combat & Return (Steps 5 & 6):**
   - Mid-turn (after recruiting units or swapping artifacts without ending turn), attack the opposing hero to trigger PvP (test **Host-initiated** on P1's turn, and in a second match/turn **Client-initiated** on P2's turn).
   - Confirm fast deployment confirmation on P1 never drops `DeploymentSync` while P2 loads `SampleScene`, both peers log identical `BattleRng` seeds, all attacks/luck/retaliations/spells/waits/defends stay 100% synchronized across rapid inputs and cinematic camera zooms, and clicking **RETURN TO WORLD MAP** returns both peers cleanly to `WorldMapScene` with matching casualties/winner state.
7. **Clean Disconnect, Menu Teardown & Port Re-Host (Step 1):**
   - Press `Esc` on Client -> **Quit to Main Menu**: confirm Host receives an immediate `DISCONNECTED` toast without exceptions.
   - Press `Esc` on Host -> **Quit to Main Menu**, then immediately Host again on port `7777` (and test Save/Load `F5`/`F9` round-trip): confirm port `7777` rebinds cleanly with zero `Address already in use` errors or duplicate-singleton warnings.




## Phase 3 — World Map Visuals, Fog of War, Camera & QoL Bugfix Pass
- **Status:** Implemented; ready for user verification in Unity Editor & Play Mode.

### Verified Findings & Changes Applied
1. **Uniform Fog of War Shroud & Border Pickable Hygiene (`MaterialUtils.cs`, `WorldTile.cs`, `WorldFogOfWarManager.cs`):**
   - Added cached Unlit solid dark shroud material `MaterialUtils.GetUnexploredFogMaterial()` (`Universal Render Pipeline/Unlit` with fallback to `Unlit/Color` / `Sprites/Default`, no texture, uniform color `(0.03, 0.03, 0.05, 1)`).
   - Updated `WorldTile.SetFogState`: `Unexplored` swaps to `GetUnexploredFogMaterial()` and clears `MaterialPropertyBlock` (eliminating road/grass albedo & lighting leaks); `Visible` restores the terrain material and clears `MaterialPropertyBlock`; `Explored` reads `_BaseColor` (fallback `_Color`) from `sharedMaterial` and multiplies by a clean dim factor `(0.55, 0.55, 0.62)`.
   - Extended `WorldFogOfWarManager.SetObjectRenderersEnabled` to also toggle child `Canvas` components so entities on the fog border stay completely hidden until their tile is explored/visible.
2. **Hotseat Player 2 Initial Vision & Turn-Switch Fog Refresh (`WorldFogOfWarManager.cs`, `WorldMapManager.cs`, `WorldMapGenerator.cs`):**
   - Added `GetLocalPlayerIndex()` in `WorldFogOfWarManager` and fixed `LateUpdate()` so Hotseat tracks `GameDataManager.activePlayerIndex` instead of hardcoding Player 1.
   - Added `RevealInitialVisionForAllPlayers()` to seed both Player 1 and Player 2 explored fog arrays from starting heroes, owned towns, and owned mines during `WorldMapGenerator.GenerateMap()` and `WorldMapManager.Start()`.
   - Added `WorldFogOfWarManager.GetOrCreateInstance().RefreshFogOfWar()` on both P1 → P2 and P2 → P1 turn switches in `WorldMapManager.OnEndTurnClicked()`.
3. **Dark Rocky Outer Border Walls (`MaterialUtils.cs`, `WorldTile.cs`):**
   - Updated `MaterialUtils.GetTerrainMaterial(WorldTileType.Mountain)` to apply a dark matte stone tone `(0.26, 0.25, 0.28, 1)` with low smoothness (`0.1f`) and clear any inherited texture when no rock/dirt texture is found.
   - Clearing `MaterialPropertyBlock` in `WorldTile.SetFogState(TileFogState.Visible)` prevents `Color.white` from overwriting `Mat_Terrain_Mountain`'s `_BaseColor`, while unexplored border walls swap to the uniform dark shroud.
4. **World Camera Initial Snap, Turn Switch & Smooth Follow (`WorldCameraController.cs`, `WorldMapManager.cs`):**
   - Tracked `_currentZoomHeight` in `WorldCameraController` so scroll zoom works cleanly both while following and while manually panned.
   - Updated `SetTargetHero(Transform, bool snap = true)` to set both position and rotation (`Euler(55, 0, 0)`), and added `FollowHeroSmooth(Transform)` triggered when hero movement starts in `WorldMapManager` without locking out WASD pan or scroll zoom.
   - Ensured `WorldMapManager.FocusCameraOnActiveHero()` attaches `WorldCameraController` to `Camera.main` if missing and snaps to the active hero at match start and on Hotseat turn switches.
5. **QoL & Audit Leftovers (`MultiplayerChatUI.cs`, `TownRecruitmentUI.cs`, `MainMenuUI.cs`, `WorldAdventureDwelling.cs`, `GameDataManager.cs`, `SaveSystem.cs`, `WorldMapGenerator.cs`):**
   - **Multiplayer Chat:** Lowered canvas `sortingOrder` from `9000` to `50` (below `TownScreenUI`'s `95`), subscribed/unsubscribed `SceneManager.sceneLoaded` (`OnDestroy`), and hid chat (and blocked Enter shortcut) on `MainMenu`, in Hotseat/offline mode, and while `TownScreenUI` or `TownRecruitmentUI` is open.
   - **`TownRecruitmentUI` right-click crash:** Replaced legacy `Input.mousePosition` with `UnityEngine.InputSystem.Mouse.current.position.ReadValue()` (with `pData.position` fallback) and exposed `IsOpen`.
   - **Quick Duel armies (`MainMenuUI.cs`):** Replaced `Resources.FindObjectsOfTypeAll<CreatureData>()` with `SaveSystem.GetAllCreatures()`, implemented all 3 duel presets with faction/tier fallbacks, and mirrored `pendingBattleEnemyArmy` into `player2Hero.army`.
   - **`WorldAdventureDwelling.availableCount` persistence:** Added `SavedDwellingData` + `savedDwellings` to `GameDataManager` and `GameSaveData` (empty-list default = backward-compatible), added `SetAvailableCount` & live banner text refresh in `WorldAdventureDwelling`, wired save/load/battle-return/network sync in `SaveSystem` and `WorldMapGenerator`, and monotonically clamped/lowered synced counts (`>= 0`) in `MergeClientTurnDataOnly`.

### Verification Checklist (Manual in Unity Play Mode)
1. **Compile Check:**
   - Focus Unity Editor and confirm zero Console compile errors or warnings.
2. **Uniform Fog of War & Dark Border Walls:**
   - Start a new Hotseat match from Main Menu and enter `WorldMapScene`.
   - Confirm all unexplored tiles (grass, cobblestone roads, water, outer border walls) render as a single uniform dark shroud with **zero** road layout bleeding through.
   - Confirm visible outer border walls render as dark matte stone/rock (not bright white), and border gold/resource pickables remain hidden until their tile is revealed.
   - Move hero away from an explored area and confirm explored-but-out-of-sight tiles dim cleanly without leaking unexplored tiles.
3. **Hotseat Player 2 Vision & Camera Snap/Follow:**
   - Confirm the camera snaps directly onto Player 1's hero on entering `WorldMapScene` (before any input).
   - Pan with `WASD`, zoom with Mouse Scroll, and command Player 1's hero to move — confirm camera smoothly follows hero movement while preserving zoom level, and `WASD` still pans freely.
   - Click **End Turn** to switch to Player 2: confirm camera snaps to Player 2's hero AND Player 2's starting hero + town vision radius is immediately visible (no full-map fog).
   - Click **End Turn** again to return to Player 1: confirm camera snaps back and Player 1's explored map is restored.
4. **Multiplayer Chat Visibility & Layering:**
   - On `MainMenuScene` and in Hotseat mode on `WorldMapScene`, confirm Multiplayer Chat is completely hidden and pressing `Enter` does not open it.
   - Enter a Town and open Recruitment Barracks (and test in Online Host/Client mode too): confirm Chat hides while Town/Recruitment modals are open and never overlaps them.
5. **Town Recruitment Right-Click Tooltip:**
   - Enter a Town, open Recruitment Barracks, and **right-click** a creature row: confirm the creature stat tooltip displays cleanly with zero New Input System exceptions.
6. **Quick Duel Army Presets:**
   - From `MainMenuScene` -> **Quick Duel**, test each of the 3 presets and start the duel: confirm the battle spawns the selected preset armies (not 20 default Skeletons).
7. **Adventure Dwelling Persistence:**
   - Visit an adventure map dwelling (e.g., Peasant Hut / Ancient Crypt), recruit troops, and confirm its floating banner updates to `0 Available`.
   - Press `F5` (QuickSave) and `F9` (QuickLoad) — or fight a battle and return to `WorldMapScene` — and confirm the dwelling remains at `0 Available`. Load an older save without `savedDwellings` and confirm it loads cleanly with default dwelling counts.


## Phase 3b — Classic HoMM V Fog Shroud & Post-Battle Fog Persistence
- **Status:** Implemented; ready for user verification in Unity Play Mode.

### Changes Applied
1. **Classic HoMM V Full-Brightness Explored Terrain (`WorldTile.cs`):**
   - Updated `WorldTile.SetFogState` so both `TileFogState.Explored` and `TileFogState.Visible` restore `MaterialUtils.GetTerrainMaterial(tileType)` and clear `MaterialPropertyBlock` (`SetPropertyBlock(null)`), eliminating muddy darkening on visited tiles while keeping `TileFogState.Unexplored` on the uniform Unlit dark shroud.
2. **Persist Explored Fog Across Battle Transitions & Save Loads (`GameDataManager.cs`, `WorldFogOfWarManager.cs`, `WorldMapGenerator.cs`):**
   - Added `p1ExploredFog` and `p2ExploredFog` to `GameDataManager` (cleared in `ResetToNewGame`, `ResetSavedState`, and explicit `ClearEntireWorldMap`).
   - Added `SyncExploredToGameData()`, `RestoreExploredFromGameData()`, `ResetFogData()`, and `OnDestroy()` (guarding `GameDataManager.Instance != null && _p1Explored != null && _p2Explored != null`) in `WorldFogOfWarManager`.
   - Updated `WorldMapGenerator.GenerateMap` to only clear/reset persisted fog when `!preserveExistingTownData` (brand-new map), and to restore persisted fog when `preserveExistingTownData == true` (battle return / save load / sync). Also restored `saveData.p1ExploredFog` / `p2ExploredFog` in `GenerateFromSaveData`.

### Verification Checklist (Manual in Unity Play Mode)
1. **Visited Tiles Stay Full Brightness:** Move hero away from starting town/roads and confirm previously explored grass/roads remain full brightness (no dark brown dimming) while unexplored tiles remain a uniform dark shroud.
2. **Post-Battle Fog Persistence:** Explore a path away from town, trigger and finish a battle (`SampleScene`), and return to `WorldMapScene` — confirm the entire previously explored path between town and hero remains revealed.
3. **New Game & Save/Load Fog Hygiene:** Start a brand-new game from Main Menu (or regenerate with F1–F4) and confirm fog resets cleanly; QuickSave (`F5`) / QuickLoad (`F9`) and confirm explored fog is preserved.


## Phase 3c — Fix Player 2 Disconnected Fog of War Leak
- **Status:** Implemented; ready for user verification in Unity Play Mode.

### Changes Applied
1. **Immediate Deactivation & Orphan `WorldHero` Cleanup (`WorldMapGenerator.cs`):**
   - Deactivated old category containers/children and stray orphan scene entities (`SetActive(false)`) before `Destroy(...)` in `GetOrCreateCategory`, `ClearCategory`, and `ClearExistingWorldEntities` so deferred end-of-frame `Destroy()` objects cannot be picked up by same-frame `FindObjectsByType` during `RevealInitialVisionForAllPlayers()`.
   - Added missing orphan `WorldHero` cleanup to `ClearExistingWorldEntities()`.
2. **Strict Player-Index & `activeInHierarchy` Vision Guards (`WorldFogOfWarManager.cs`):**
   - Added `GetExploredGrid(int playerIndex)` returning `_p1Explored` only for `1`, `_p2Explored` only for `2`, and `null` otherwise (preventing neutral/invalid player indices from falling through to `_p2Explored` in `RefreshFogOfWar`, `GetExploredString`, and `LoadExploredString`).
   - Required `playerIndex == 1 || playerIndex == 2` and `activeInHierarchy` on `WorldTown` and `WorldMine` (in addition to `WorldHero`) inside `GatherVisionSources`.

### Verification Checklist (Manual in Unity Play Mode)
1. Start a fresh Hotseat match (e.g., Medium 26×26 or Large 36×36), end Player 1's turn, and inspect Player 2's Day 1 map.
2. Confirm Player 2 ONLY sees the vision radius around P2's Necropolis hero and P2's town, with **zero** disconnected circular patches of grass/road elsewhere on the map.


## Phase 4 — HoMM V UI Visual & Layout Overhaul (Theme, Main Menu, Town Screens & World HUD)
- **Status:** Implemented; ready for manual Play Mode visual verification in Unity Editor.
- **Protected Systems:** Zero `.unity`, `.prefab`, `.asset`, `.meta` (manual), or core gameplay/network/save scripts (`CreatureStack`, `TurnManager`, `GameNetManager`, `SaveSystem`) were edited. All `[SerializeField]` bindings and callbacks on `MainMenuUI` remain intact.

### Changes Applied
1. **StreamingAssets Main Menu Video (`Assets/StreamingAssets/MainMenuBg.mp4`):**
   - Created `Assets/StreamingAssets/` and moved the root `.mp4` video to `Assets/StreamingAssets/MainMenuBg.mp4` for runtime `VideoPlayer` loading.
2. **Centralized HoMM V uGUI Stylesheet & Procedural Art Generator (`Assets/Scripts/UI/MedievalUITheme.cs`):**
   - Centralized medieval-fantasy palette (weathered parchment `#DEC9A4`/`#C8AE80`, beveled dark iron `#1C1814`, recessed charcoal inner wells `#16120F`, tarnished bronze/gold `#B8924A`/`#F5D378`, crimson wax-seal `#8C2626`, dark ink `#1F160E`, warm ivory `#F2E6CE`).
   - Built runtime-cached procedural 9-slice chrome (`SpriteMeshType.FullRect`, `TextureWrapMode.Clamp`, Unity `!= null` cache validation) and 64x64 anti-aliased RGBA mini-icons (Gold, Wood, Ore, Gems, Calendar, Close `X`, Left/Right Chevrons, Lock, Checkmark, Build Hammer, Recruit Swords/Shield, Exit Gate, Menu Gear, Chat Scroll, Building Category icons, Faction Crests, and Tier 1–7 Creature Silhouettes).
   - Added automatic `Resources.Load<Sprite>("UI/<AssetName>")` override lookup before every procedural fallback so custom painted art dropped into `Assets/Resources/UI/` replaces procedural assets with zero code changes, plus `SanitizeAscii` to eliminate all `□` missing-glyph boxes.
3. **Main Menu Overhaul (`Assets/Scripts/UI/MainMenuUI.cs`):**
   - Wired full-screen looping muted `VideoPlayer` + `RenderTexture` + `RawImage` (`AspectMode.EnvelopeParent`), verifying `File.Exists` before prepare, keeping the procedural dark-fantasy sunset backdrop visible (`RawImage` alpha `0`) until the first decoded video frame arrives, and releasing/destroying the `RenderTexture` in `OnDestroy()`.
   - Added a soft edge vignette overlay, moved the gilded `HEROES V / OF MIGHT & MAGIC` title crest to top-left, docked a compact weathered parchment scroll menu in bottom-left (`X: 56..446, Y: 48..488`) so the central knight-vs-demon clash remains completely unobstructed, placed a subtle `Version` label in bottom-right, and themed all 5 sub-panels (Hotseat, Online Multiplayer, Quick Duel, Load Saved Game, Settings).
4. **Town Screen, Building Tree & Creature Recruitment Overhaul (`TownScreenUI.cs`, `TownBuildingTreeUI.cs`, `TownRecruitmentUI.cs`):**
   - Added `Resources.Load<Sprite>("UI/TownBg_" + factionName)` custom town backdrop hook (falling back to a subtle edge vignette over the live 3D town/world view).
   - Docked both Building Tree and Creature Recruitment as compact left-side weathered parchment scrolls (`anchorMin=(0,0), anchorMax=(0.45,1), offsetMin=(24,208), offsetMax=(0,-68)`), guaranteeing zero overlap with the Top Town Header (`Y >= 1022`), Bottom 7-Slot Garrison/Visiting Hero Army Bar (`Y <= 196`), and Bottom-Right Town Action Panel (`X: 1520..1900, Y: 12..196`).
   - Restyled Building Tree with crimson wax-seal `X` button, construction status pill, scrollable/masked dark inner well displaying 4 vertical Civic/Arcane chains (downward bronze connector arrows) alongside Tier 1–7 Dwelling upgrade pairs (rightward bronze connector arrows), Built/Buildable/Locked borders + procedural badges, and a pinned bottom building inspector with procedural resource cost icons.
   - Restyled Creature Recruitment (`Hire Creatures`) with non-blocking layout, scrollable/masked 7-tier dwelling rows (silhouette badge, `Available / +Weekly` growth, gold coin cost, `-` / `+` / `Max` / `Recruit` controls), top-right-anchored Stat & Ability Preview Card (`anchor=(0.45,1), pivot=(0,1), pos=(14,-68)`), and a framed parchment empty state with a direct **Open Building Tree** button.
5. **World Top Resource Ribbon, `MENU` Badge & Chat Glyph Cleanup (`ResourceBarUI.cs`, `WorldInGameMenuUI.cs`, `MultiplayerChatUI.cs`):**
   - Configured `ScaleWithScreenSize` (`1920x1080`, `matchWidthOrHeight = 0.5f`) on `ResourceBarUI` (fixing off-screen left clipping), replaced the flat grey bar and redundant red `EXIT GAME (ESC)` strip with a centered dark-iron + bronze HoMM V resource ribbon showing active player faction crest, Gold, Wood, Ore, Gems (+ daily income) with procedural icons, and Day/Week/Month.
   - Kept the ornate bottom-right radial wheel untouched and docked a compact dark-iron/bronze `MENU` badge with procedural gear icon neatly to its left (`anchoredPosition=(-385, 18)`), themed the Pause/Save/Load modals, and replaced `💬` in `MultiplayerChatUI` with a procedural chat scroll icon.

### Manual Play Mode Visual Verification Steps
1. **Compile & Asset Refresh:**
   - Focus Unity Editor, let Unity import `Assets/StreamingAssets/MainMenuBg.mp4` and compile scripts, and confirm **zero** Console compile errors or warnings.
2. **Main Menu (`Assets/Scenes/MainMenuScene.unity`):**
   - Enter Play Mode on `MainMenuScene`.
   - Confirm `MainMenuBg.mp4` plays smoothly full-screen, loops seamlessly, plays **muted** (`VideoAudioOutputMode.None`), and transitions in cleanly over the sunset backdrop with **no** initial white/black decode flash.
   - Confirm the gilded `HEROES V / OF MIGHT & MAGIC` title crest sits cleanly in the top-left sky, the weathered parchment scroll menu sits compactly in the bottom-left with dark-ink buttons, bronze dividers, and amber hover highlights (leaving the central knight-vs-demon fight unobstructed), and the `Version` label sits in the bottom-right.
   - Click each menu item (`New Campaign (Hotseat)`, `Online Multiplayer`, `Quick Duel Arena`, `Load Saved Game`, `Settings`) and confirm every sub-panel renders in matching dark-iron + bronze + recessed inner wells with all navigation/back callbacks working.
3. **World Top Resource Ribbon & Bottom-Right `MENU` Badge (`WorldMapScene`):**
   - Start a New Campaign (Hotseat) to enter `WorldMapScene`.
   - Test both `16:9` (`1920x1080`) and resized `Free Aspect` Game View windows: confirm the centered top dark-iron resource ribbon displays Player Faction Crest, **Gold, Wood, Ore, Gems** (+ daily income), and **Day / Week / Month** with procedural icons and **zero** off-screen clipping, and that the old bright-red top-right `EXIT GAME (ESC)` strip is gone.
   - Inspect the bottom-right corner: confirm the ornate radial wheel is completely intact and the restyled dark-iron/bronze `MENU` badge (with gear icon, zero `[*]`) sits cleanly to the left of the wheel with **zero** overlap. Press `ESC` and click `MENU` to verify Save, Quick Save, Load, and Resume work cleanly with zero `□` glyphs.
4. **Town Screen, Building Tree & Creature Recruitment:**
   - Enter the starting town on `WorldMapScene` to open `TownScreenUI`.
   - Confirm the Top Town Header, Bottom 7-Slot Garrison & Visiting Hero Army Bar, and Bottom-Right Action Panel (`Build`, `Recruit`, `Prev Town`, `Next Town`, `Exit Town`) all display procedural icons with **zero** `□` missing-glyph boxes.
   - **Building Tree:** Confirm the weathered parchment scroll docks cleanly on the left (`~44%` width) with **zero** overlap against the top header or bottom 7-slot army bar, leaving the right half of the screen open. Hover and construct buildings (e.g., `Fort`, `Peasant Hut`) and verify procedural downward/rightward bronze connector arrows, Checkmark/Lock badges, and the pinned bottom inspector card (with procedural Gold/Wood/Ore/Gems cost chips) update immediately.
   - **Creature Recruitment:** Click **Recruit** before building dwellings (or on a town without dwellings) to verify the framed parchment empty state and its **Open Building Tree** button; once dwellings are built, verify tier rows show silhouette badges, `Reserve / +Weekly`, Gold coin cost, `-` / `+` / `Max` / `Recruit` stepper controls, and that clicking any row opens the non-overlapping Stat & Ability Preview Card flush beside the top-right edge of the parchment panel while all 7 bottom Garrison/Hero slots remain visible and interactive.


## Phase 4b — Town Screen Refinement (HoMM V 8x5 Icon-Only Building Tree, Solid Backdrop & World HUD Isolation)
- **Status:** Implemented; ready for manual Play Mode visual verification in Unity Editor.
- **Scope:** Strictly limited to 5 UI scripts (`MedievalUITheme.cs`, `WorldInGameMenuUI.cs`, `TownScreenUI.cs`, `TownBuildingTreeUI.cs`, `TownRecruitmentUI.cs`) + `PROGRESS.md`. Zero `.unity`, `.prefab`, `.asset`, `.meta`, combat, network, or save files modified.

### Changes Applied
1. **Per-Building 96x96 Procedural Icons & HoMM V Tile State Frames (`Assets/Scripts/UI/MedievalUITheme.cs`):**
   - Added distinct 96x96 procedural medieval icons via `GetSpecificBuildingIcon(building, faction)` (checking `Resources/UI/Icon_Bldg_<Faction>_<Type>` and `Resources/UI/Icon_Bldg_<Type>` first) for every building: `VillageHall`, `TownHall`, `CityHall`, `Capitol`, `Fort`, `Citadel`, `Castle`, `MageGuild1`–`MageGuild5` (with distinct level rune pips), `Tavern`, `Blacksmith`, `Marketplace`, `ResourceSilo`, `FactionSpecial1` (`Necromancy Amplifier`), plus faction-specific Haven & Necropolis Tier 1–7 creature dwelling icons with gilded double-chevron upgrade crests.
   - Added thin 5–6px bordered HoMM V tile state frames (`TileFrameBuilt` emerald, `TileFrameBuildable` royal-blue/gilded glow, `TileFrameLocked` muted sepia stone) and chunky parchment-gold connector arrows (`ArrowDownChunky`, `ArrowRightChunky`).
2. **World HUD Hiding & Clean Town Entry (`Assets/Scripts/UI/WorldInGameMenuUI.cs`, `Assets/Scripts/Towns/UI/TownScreenUI.cs`):**
   - Added `WorldInGameMenuUI.SetHudVisible(bool)` and suppressed World `Esc` menu toggle while `TownScreenUI.IsOpen`.
   - Added an opaque 100% solid full-screen dark medieval backdrop (`#151210` with subtle Haven/Necropolis tint) covering the entire Town canvas behind all panels (preserving the optional `Resources/UI/TownBg_<Faction>` painted/animated art layer above it).
   - Added safe ScreenSpace World HUD hiding in `TownScreenUI`: disables only active non-`WorldSpace` scene canvases (explicitly excluding `TownScreenUI`, `TownBuildingTreeUI`, `TownRecruitmentUI`, `WorldNotificationUI`, `TurnAnnouncementUI`, `TurnWaitingOverlayUI`, `ResourceBarUI`, `WorldInGameMenuUI`, and `MultiplayerChatUI`) alongside hiding `ResourceBarUI` and `WorldInGameMenuUI`, and restores all hidden canvases on `CloseTownScreen()` and `OnDestroy()`.
   - Removed auto-opening of Building Tree / Recruitment on Town entry: entering Town now shows the clean Town stronghold view, top header bar, streamlined `136px` bottom 7-slot Garrison/Hero bar, and compact `400x136` bottom-right action panel (`Build`, `Recruit`, `< Prev`, `Next >`, `Exit Town`). Enforced strict mutual exclusivity between `Build` and `Recruit`, plus `Esc` handling inside Town.
3. **Full-Height 80%-Width 8x5 Icon-Only Building Tree (`Assets/Scripts/Towns/UI/TownBuildingTreeUI.cs`):**
   - Replaced the split text-heavy layout and bulky bottom inspector box with a centered `80%`-width (`1536x858`) weathered parchment scroll cleanly inset between Top Header (`Y >= 1024`) and Bottom Bar (`Y <= 148`).
   - Built an `8x5` grid of **`116x116 px` pure icon-only square tiles** (with `104x104` ~88% icon fill inside thin 6px borders, zero text clutter inside tiles) spanning the full `772px` height (`5*116 + 4*40px` chunky arrow gaps + `32px` pad = `772px`, zero dead space, `ScrollRect` + `RectMask2D` overflow safety).
   - Connected prerequisite upgrades with chunky parchment-gold downward and rightward arrows, emerald/royal-blue/stone state borders, and a floating dark-iron/bronze hover tooltip (matching top of `ref_homm5_town_tree.jpg`) clamped cleanly within screen bounds.
4. **Centered `Hire Creatures` Panel (`Assets/Scripts/Towns/UI/TownRecruitmentUI.cs`):**
   - Redesigned as a clean centered `72%`-width (`1382x858`) parchment panel opened **only** when clicking `Recruit`, featuring large `74x74` creature portraits, `Available / +Weekly` growth, gold cost with coin icon, `- / + / Max / Recruit` controls, a self-contained right-side stat & ability preview pane (`118x118` portrait), and a clean centered empty state with an **Open Building Tree** button.

### Manual Play Mode Visual Verification Steps
1. **Compile Check:** Focus Unity Editor and verify zero Console compile errors or warnings.
2. **Clean Town Entry & Zero World Bleed-Through:**
   - Enter a Town from `WorldMapScene` (test both Haven and Necropolis if desired).
   - Confirm the raw 3D World Map is 100% hidden behind the opaque dark medieval backdrop, the World radial wheel and `MENU` badge do **not** poke through anywhere, and neither Building Tree nor Recruitment auto-opens on entry.
   - Confirm the streamlined `136px` bottom 7-slot Garrison/Hero bar and `400x136` bottom-right `Build / Recruit / Prev / Next / Exit Town` panel have clean spacing and zero overlap.
   - Exit Town (via `Exit Town` button or `Esc`) and confirm the World Map radial wheel, `MENU` badge, and top `ResourceBarUI` restore cleanly.
3. **8x5 Icon-Only Building Tree & Hover Tooltip:**
   - Inside Town, click **Build**: confirm ONLY the `80%`-width weathered parchment Building Tree opens (zero Recruitment UI visible).
   - Verify all 5 rows of `116x116` icon-only square tiles fill the parchment well top-to-bottom cleanly on `1920x1080` with distinct procedural icons (zero text inside tiles), chunky gold downward & rightward arrows, emerald Built frames + checkmark badge, bright royal-blue Buildable glow, and muted stone Locked tiles + lock badge.
   - Hover tiles in top, middle, and bottom rows: confirm the dark-iron floating tooltip flips cleanly above/below without clipping off-screen and shows Building Name, Description, procedural Resource Cost icons, Required Town Level / Prerequisites, and Build Status.
   - Click a buildable tile (e.g., `Fort` or `Peasant Hut`) and confirm it constructs immediately, deducts resources, and refreshes tile states + top header.
4. **Strict Mutual Exclusivity & `Hire Creatures` Panel:**
   - Click **Recruit** while Building Tree is open: confirm Building Tree closes and ONLY the centered `Hire Creatures` parchment panel opens.
   - If no dwellings are built, confirm the clean empty state card and **Open Building Tree** button switch cleanly back to Build.
   - After constructing a dwelling, click **Recruit** and confirm the `74x74` creature portrait rows, `- / + / Max / Recruit` controls, integrated right-side stat preview pane, and garrison/visiting hero unit delivery all work cleanly with zero `□` glyphs.


## Phase 4c — Town Left-Half Layout Polish (5x6 Progressive Building Tree & 7-Tier Base/Upgraded Hire Creatures)
- **Status:** Implemented; ready for manual Play Mode visual verification in Unity Editor.
- **Scope:** Strictly 3 UI scripts (`TownScreenUI.cs`, `TownBuildingTreeUI.cs`, `TownRecruitmentUI.cs`) + `PROGRESS.md`. Zero `.unity`, `.prefab`, `.asset`, `.meta`, combat, network, or save scripts touched.

### Changes Applied
1. **Bottom Army Bar Auto-Hide During Left-Half Modals (`Assets/Scripts/Towns/UI/TownScreenUI.cs`):**
   - Cached `_bottomArmyPanelObj` and updated `UpdateCenterEmblemVisibility()` so the bottom Garrison/Hero Army Bar hides whenever `TownBuildingTreeUI` or `TownRecruitmentUI` is open (allowing both left parchment scrolls to extend cleanly to the bottom edge of the screen without collision) and restores immediately when closed, while the bottom-right Town Action Panel remains always visible and clickable.
2. **Responsive 5×6 Progressive Icon-Only Building Tree (`Assets/Scripts/Towns/UI/TownBuildingTreeUI.cs`):**
   - Anchored strictly to the left side (`anchorMin=(0,0), anchorMax=(0.43,1), offsetMin=(16,10), offsetMax=(0,-60)`), leaving the entire right `57%` open.
   - Packed all 30 Haven / 31 Necropolis buildings into **5 columns × 6 rows** using **1 progressive in-place tile per dwelling tier (T1–T7)**:
     - Col 0: `VillageHall -> TownHall -> CityHall -> Capitol`, `Tavern`, `Blacksmith`
     - Col 1: `Fort -> Citadel -> Castle`, `Marketplace -> ResourceSilo`, `FactionSpecial1` (Necropolis)
     - Col 2: `MageGuild1 -> MageGuild2 -> MageGuild3 -> MageGuild4 -> MageGuild5`
     - Col 3: Dwellings `T1 -> T2 -> T3 -> T4` (progressive Base → Upgraded → Built)
     - Col 4: Dwellings `T5 -> T6 -> T7` (progressive Base → Upgraded → Built)
   - Computed tile size (capped at `122px`) and chunky downward arrow gaps responsively from the actual inner-well viewport rect (re-fitting on viewport resize) so all 6 rows fit top-to-bottom with zero clipping at any aspect ratio, drawing downward arrows strictly for real same-column prerequisites.
3. **Left-Half 7-Tier Base/Upgraded `Hire Creatures` & Null-Safe Fallback (`Assets/Scripts/Towns/UI/TownRecruitmentUI.cs`):**
   - Anchored strictly to the left half (`anchorMin=(0,0), anchorMax=(0.47,1), offsetMin=(16,10), offsetMax=(0,-60)`), leaving the right `53%` completely open.
   - Stacked all 7 creature tiers (`T1`–`T7`) vertically with responsive row heights computed from viewport height, each row showing **Base (Left)** and **Upgraded (Right)** cards sharing the tier's growth pool when upgraded (`DeductSharedTierReserve`).
   - Added deterministic null-safe `ResolveUpgradedCreature(town, tier, baseCreature)` guarded against null/empty `SaveSystem.GetAllCreatures()` so clicking Recruit or inspecting stats on a fallback upgraded slot never throws `NullReferenceException`.
   - Replaced the permanent right-side panel with a compact **Pinned Recruit Footer** (`- / Qty / + / Max / Gold / Recruit`, or `Open Building Tree` notice when 0 dwellings are built) inside the left scroll and a sleek floating dark-iron stat/ability tooltip on right-click or `[?]` badge hover.

### Manual Play Mode Visual Verification Steps
1. **Compile Check:** Focus Unity Editor and verify zero Console errors/warnings.
2. **Left-Half Alignment & Bottom Army Bar Toggle:**
   - Enter a Town: confirm the bottom Garrison/Hero Army Bar is visible on clean Town entry.
   - Click **Build** (and then **Recruit**): confirm the bottom Garrison/Hero Army Bar hides cleanly while either left-half parchment scroll is open, both scrolls reach from the bottom edge to the Top Header Bar leaving the entire right half open, the bottom-right Action Panel stays visible and clickable, and closing the scroll restores the bottom Army Bar immediately.
3. **5×6 Progressive Building Tree (Responsive Fit & In-Place Upgrades):**
   - Test both `1920x1080` (`16:9`) and resized `Free Aspect` Game View windows: confirm all 6 rows × 5 columns fit cleanly top-to-bottom with **zero** clipped bottom row and chunky downward arrows only on true same-column prerequisites.
   - Construct a Base dwelling (e.g., `Peasant Hut` / `Graveyard`): confirm the tile switches in-place to show the Upgraded dwelling with a small top-right emerald Base-built check badge, and building the Upgrade turns the tile fully emerald Built.
4. **Left-Half 7-Tier `Hire Creatures` & Fallback Safety:**
   - Click **Recruit** and verify all 7 tier rows (`T1`–`T7`) display side-by-side Base (Left) and Upgraded (Right) cards inside the left scroll with zero permanent right-side panel.
   - Right-click or hover `[?]` on both Base and Upgraded cards to verify the floating dark-iron stat tooltip appears beside the scroll and hides on exit.
   - Click Base (and Upgraded once upgraded dwelling is built), adjust `- / + / Max` in the compact bottom Recruit Footer, and click **Recruit**: confirm zero `NullReferenceException` even for tiers using fallback upgraded `CreatureData`, Gold deducts properly, shared reserves update, and troops enter the Visiting Hero or Town Garrison.


## Phase 4d — Hero Level-Up UI, Right-Click Hero Sheet, Adventure Skill Tree & `Logistics` Cleanup
- **Status:** Implemented; ready for manual Play Mode visual verification in Unity Editor.
- **Protected Systems:** Zero `.unity`, `.prefab`, `.asset`, `.meta`, combat math, networking, or save scripts touched. All existing variable names, serialized enum values (`SecondarySkillType.Logistics = 0`), and enemy inspection / stealth / scouting rules preserved intact.

### Changes Applied
1. **Safe `Logistics` Exclusion & Spaced Skill Naming (`Assets/Scripts/Heroes/SecondarySkill.cs`):**
   - Kept `SecondarySkillType.Logistics = 0` untouched for serialization compatibility and added `SecondarySkillSlot.IsSelectableSkill(SecondarySkillType)` (`type != SecondarySkillType.Logistics`) plus `FormatSkillType(SecondarySkillType)` (formatting `DestructiveMagic` → `Destructive Magic`, `LightMagic` → `Light Magic`, `DarkMagic` → `Dark Magic`).
   - Kept `AdventureSkillTree.cs`'s movement/pathfinding/scouting token branches intact.
2. **64×64 Procedural Stat, Button, Skill, Perk & Adventure Node Icons + Escape Guard (`Assets/Scripts/UI/MedievalUITheme.cs`):**
   - Added cached 64×64 `FullRect`/`Clamp` RGBA procedural sprites (with `Resources/UI/<Name>` override lookup first) for all 6 Hero Stats (`Attack`, `Defense`, `Spell Power`, `Knowledge`, `Morale`, `Luck`), `Movement`, header buttons (`Artifacts`, `Skills`, `Skill Tree`), all Secondary Skills, Perks (`GetPerkIcon`), and Adventure Skill Tree nodes (`GetAdventureSkillIcon`).
   - Added same-frame Escape consumption helpers (`ConsumeEscapeThisFrame()` / `WasEscapeConsumedThisFrame`) for deterministic modal close ordering.
3. **Hero Level-Up UI Overhaul (`Assets/Scripts/UI/HeroLevelUpUI.cs`):**
   - Excluded `SecondarySkillType.Logistics` from `GeneratePrimarySkillChoices` and perk rolls.
   - Configured `ScaleWithScreenSize` (`1920×1080`, `matchWidthOrHeight = 0.5f`) and rebuilt as a centered HoMM V weathered-parchment & dark-iron dialog (`860×620`) with `HorizontalLayoutGroup`/`VerticalLayoutGroup` inner wells (eliminating left-border card overflow).
   - Replaced blank yellow portraits and `"BA"` placeholder boxes with hero portrait / procedural faction crest fallback and distinct procedural skill/perk icons, added a styled empty-abilities notice card when 0 perks are eligible, styled the `+1 Stat` ribbon with procedural stat icon, golden selected-card border, and centered `CONFIRM` button.
4. **Right-Click Hero Character Sheet Overhaul & `Skill Tree` Button (`Assets/Scripts/World/HeroCharacterSheetUI.cs`):**
   - Configured `ScaleWithScreenSize` (`1920×1080`, `match 0.5`) and restyled into a centered HoMM V dark-iron, weathered-parchment, and tarnished-bronze Hero Sheet (`860×600`).
   - Added a dedicated **`Skill Tree`** header button with procedural tree icon wired directly to `AdventureSkillTreeUI.GetOrCreateInstance().Show(_cachedHeroData)` alongside restyled `Artifacts`, `Skills`, and crimson wax-seal `X` buttons (all action buttons remain hidden on enemy hero inspection).
   - Replaced rainbow `[ATK]`/`[DEF]`/`[SP]`/`[KNOW]`/`[MORALE]`/`[LUCK]` text tags with a 2×3 primary stat grid using procedural mini-icons, added a Level & XP progress bar, styled bronze-framed Movement Points bar, procedural faction crest portrait fallback, and 7 framed Town-style army slots with procedural creature fallback portraits.
5. **Adventure Skill Tree, Hero Skills & Abilities & Same-Frame `Esc` Guard (`AdventureSkillTreeUI.cs`, `HeroSkillsAbilitiesUI.cs`, `WorldInGameMenuUI.cs`):**
   - Upgraded `AdventureSkillTreeUI` from legacy `UI.Text` / `ConstantPixelSize` to `MedievalUITheme` + `TextMeshProUGUI` + `ScaleWithScreenSize` + procedural node icons, chunky prerequisite arrows, Roman cost badges, and crimson wax-seal `X` / `Esc` close.
   - Updated `HeroSkillsAbilitiesUI` to filter out `SecondarySkillType.Logistics`, replace Unicode `➔` with procedural `ArrowRightSprite`, and apply `MedievalUITheme` + `ScaleWithScreenSize` + `Esc` close.
   - Added a same-frame modal check in `WorldInGameMenuUI.Update()` so pressing `Esc` to close `AdventureSkillTreeUI`, `HeroSkillsAbilitiesUI`, or `HeroCharacterSheetUI` never opens the World Pause Menu on the same frame.

### Manual Play Mode Visual Verification Steps
1. **Compile Check:** Focus Unity Editor and confirm zero Console compile errors or warnings.
2. **Right-Click Hero Sheet & New `Skill Tree` Button (`WorldMapScene`):**
   - Right-click your Hero on the World Map (or click the bottom-left Hero HUD portrait) to open `HeroCharacterSheetUI`.
   - Confirm HoMM V dark-iron/parchment styling, real portrait or procedural Faction Crest (no black box), 6 procedural stat mini-icons (no rainbow `[ATK]` tags), Level & XP bar, bronze-framed Movement bar, and 7 framed army slots with portraits.
   - Click **`Artifacts`**, **`Skills`**, and **`Skill Tree`** in the header: confirm `Skill Tree` opens the restyled `AdventureSkillTreeUI` (TMP, procedural icons, prerequisite arrows, token counter, wax-seal `X`) and `Skills` opens the restyled `HeroSkillsAbilitiesUI` with zero `□` glyphs or `Logistics`.
   - Press `Esc` while inside `AdventureSkillTreeUI`, `HeroSkillsAbilitiesUI`, or `HeroCharacterSheetUI`: confirm ONLY that active modal closes and the World Pause Menu does **not** pop open on the same frame.
3. **Hero Level-Up UI & `Logistics` Exclusion:**
   - Collect a Treasure Chest (choose XP) or win a neutral battle to trigger a Hero Level-Up.
   - Confirm the Level-Up modal is perfectly centered with **zero** left-edge card overflow, hero portrait / faction crest displays cleanly, skill/ability cards display distinct procedural icons (zero `"BA"` boxes), skill names are spaced cleanly (e.g. `Basic Destructive Magic`), **`Logistics` never appears** in skill choices, empty abilities show the styled notice card instead of a blank void, and selecting a choice + clicking `CONFIRM` (or double-clicking) applies the skill/perk cleanly.
4. **Enemy Hero Inspection Sanity Check:**
   - Right-click an enemy hero on the World Map and confirm `Artifacts`, `Skills`, and `Skill Tree` buttons stay hidden and existing Scouting/Stealth/Vague army descriptors remain intact.


## Phase 4e — Modal Camera Lock, Sub-Modal Back Navigation, Equipment & Chest Overhaul & `HeroSerge` Defaults
- **Status:** Implemented; ready for manual Play Mode visual verification in Unity Editor.
- **Protected Systems:** Zero `.unity`, `.prefab`, `.asset`, `.meta`, combat math, networking, or save core scripts edited. All existing variable names, serialized fields, equip/unequip logic, and chest reward callbacks preserved intact.

### Changes Applied
1. **`HeroSerge` Default Assets (`Assets/Resources/Heroes/HeroSerge.glb`, `Assets/Resources/UI/HeroSergeIcon.png`, `MedievalUITheme.cs`, `WorldHero.cs`, `HeroCharacterSheetUI.cs`, `HeroLevelUpUI.cs`):**
   - Copied `Assets/Models/HeroSerge.glb` to `Assets/Resources/Heroes/HeroSerge.glb` and `Assets/UI/Sprites/Heroes/HeroSergeIcon.png` to `Assets/Resources/UI/HeroSergeIcon.png` (preserving original GUIDs; Unity auto-generates `.meta` on refresh).
   - Added cached `MedievalUITheme.DefaultHeroPortrait` (loads `Sprite` or wraps `Texture2D`, with `#if UNITY_EDITOR AssetDatabase` fallback), `MedievalUITheme.GetHeroPortraitOrDefault(...)`, and `MedievalUITheme.LoadDefaultHeroModelPrefab()`.
   - Updated `WorldHero.CreateHeroVisuals()` to instantiate `HeroSerge.glb` as the default 3D hero model when `Data.heroPrefab == null` (normalized to ~1.85 units height, feet grounded on tile, nested child colliders disabled, root `CapsuleCollider` guaranteed for map raycast picking, plus subtle P1 blue / P2 crimson ground ring), and defaulted unassigned hero portraits to `HeroSergeIcon` across `WorldHero`, `HeroCharacterSheetUI`, `HeroLevelUpUI`, and `HeroEquipmentUI`.
2. **Full World Camera Lock While Modals Are Open (`MedievalUITheme.cs`, `WorldCameraController.cs`, `WorldInGameMenuUI.cs`):**
   - Added `MedievalUITheme.IsAnyModalOpen()` covering `HeroCharacterSheetUI`, `AdventureSkillTreeUI`, `HeroSkillsAbilitiesUI`, `HeroEquipmentUI`, `TreasureChestUI`, `HeroLevelUpUI`, `TownScreenUI`, `WorldInGameMenuUI.IsMenuOpen`, and `MultiplayerChatUI.IsChatFocused`.
   - Gated both `WorldCameraController.LateUpdate()` and `HandleInputs()` on `MedievalUITheme.IsAnyModalOpen()` so WASD/arrow panning, `F`/`Space` hero-snap, smooth-follow sliding, and mouse-wheel zoom are completely blocked whenever any modal or hero UI is open.
   - Added `HeroEquipmentUI.IsOpen` and `TreasureChestUI.IsOpen` guards to `WorldInGameMenuUI.Update()`.
3. **Sub-Modal Back Navigation & Same-Frame `Esc` Protection (`HeroCharacterSheetUI.cs`, `AdventureSkillTreeUI.cs`, `HeroSkillsAbilitiesUI.cs`, `HeroEquipmentUI.cs`):**
   - Added optional `bool returnToHeroSheet = false` parameter to `Show(...)` on `AdventureSkillTreeUI`, `HeroSkillsAbilitiesUI`, and `HeroEquipmentUI`; `HeroCharacterSheetUI` passes `returnToHeroSheet: true` for all three header buttons.
   - Closing any sub-modal via `X`, outside backdrop click, or `Esc` re-opens `HeroCharacterSheetUI` for the same hero cleanly; `MedievalUITheme.ConsumeEscapeThisFrame()` + `HeroCharacterSheetUI.Update()`'s `!MedievalUITheme.WasEscapeConsumedThisFrame` check prevent a single `Esc` press from closing both the sub-modal and Hero Sheet (or opening World Pause Menu) on the same frame.
4. **HoMM V Equipment & Artifact Inventory Overhaul (`Assets/Scripts/UI/HeroEquipmentUI.cs`, `MedievalUITheme.cs`):**
   - Added 10 cached 64×64 procedural slot silhouette icons (`GetArtifactSlotIcon` for `Head`, `Neck`, `Body`, `RightHand`, `LeftHand`, `RingLeft`, `RingRight`, `Cape`, `Feet`, `Pocket`) overrideable via `Resources/UI/Icon_Slot_<SlotType>`.
   - Rebuilt `HeroEquipmentUI` with `ScaleWithScreenSize` (`1920×1080`, `match 0.5`), `sortingOrder = 101`, centered `1140×740` weathered-parchment & dark-iron layout (safe height for short Editor viewports), hero portrait badge (`HeroSergeIcon`), dark-iron Attributes strip with 7 procedural stat icons, 10 framed paperdoll slot cards (procedural silhouettes when empty, rarity-trimmed borders when equipped), scrollable `RectMask2D` + `GridLayoutGroup` backpack (fixing the left-clipped `CKPACK]` header and replacing flat green `[EQUIP]` boxes), and a screen-clamped pure-ASCII tooltip force-hidden on close/refresh.
5. **HoMM V Treasure Chest Choice UI Overhaul (`Assets/Scripts/UI/TreasureChestUI.cs`, `MedievalUITheme.cs`):**
   - Added cached 64×64 procedural `IconTreasureChest` and `IconExpStar` emblems in `MedievalUITheme.cs`.
   - Upgraded `TreasureChestUI` from legacy `UI.Text` / `ConstantPixelSize` to `TextMeshProUGUI`, `ScaleWithScreenSize` (`1920×1080`, `match 0.5`), `sortingOrder = 101`, `IsOpen`, centered `660×390` parchment & dark-iron dialog with Treasure Chest header emblem, and two framed Gold (`IconGold`) & EXP (`IconExpStar`) choice cards replacing the flat yellow/blue Bootstrap buttons.

### Manual Play Mode Visual Verification Steps
1. **Compile & Asset Refresh:** Focus Unity Editor so Unity imports `Assets/Resources/Heroes/HeroSerge.glb` and `Assets/Resources/UI/HeroSergeIcon.png` and verify zero Console errors or warnings.
2. **`HeroSerge` Default Visuals & Raycast Picking:**
   - Launch `WorldMapScene`: confirm the Hero avatar spawns as the 3D `HeroSerge` model (grounded cleanly with P1 blue / P2 crimson ring, no cylinder/sphere) and both left-click selection and right-click Hero Sheet inspection work cleanly on the hero.
   - Verify `HeroSergeIcon` appears as the default portrait in `HeroCharacterSheetUI`, `HeroEquipmentUI`, and `HeroLevelUpUI` (with zero black/blank portrait boxes).
3. **Camera Lock While Modals Are Open:**
   - Open `HeroCharacterSheetUI`, `HeroEquipmentUI`, `HeroSkillsAbilitiesUI`, `AdventureSkillTreeUI`, `TreasureChestUI`, `HeroLevelUpUI`, and `TownScreenUI` one by one.
   - Try WASD, Arrow keys, `F`/`Space`, and Mouse Wheel scroll while each is open: confirm the World Map camera does **not** pan, slide, or zoom until all modals are closed.
4. **Sub-Modal Back Navigation & `Esc` Behavior:**
   - Right-click Hero -> click **Artifacts** (then close with `X` or `Esc`) -> confirm `HeroCharacterSheetUI` immediately re-opens and does **not** close on the same `Esc` press (nor does World Pause Menu open).
   - Repeat for **Skills** and **Skill Tree** (both `X` and `Esc`). Press `Esc` once more on `HeroCharacterSheetUI` to return to the map.
5. **Equipment & Treasure Chest UI Polish:**
   - Inside **Artifacts**, confirm `HERO BACKPACK` header is unclipped, all 10 paperdoll slots display procedural silhouettes when empty and rarity-trimmed frames when equipped, equipping/unequipping updates the procedural Attributes strip cleanly, hovering shows a clamped pure-ASCII tooltip that disappears immediately on close, and bottom backpack scrolls cleanly even in a short Editor viewport.
   - Walk onto a Treasure Chest on the World Map: confirm the centered parchment/iron dialog renders with the procedural Chest emblem and Gold / EXP choice cards, and both choices grant Gold or EXP (+ trigger Level-Up cleanly).
