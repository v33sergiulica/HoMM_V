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

