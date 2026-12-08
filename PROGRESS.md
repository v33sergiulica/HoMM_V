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
