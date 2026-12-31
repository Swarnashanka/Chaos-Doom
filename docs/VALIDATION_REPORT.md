# Validation Report

**Date:** 2026-12-31  
**Scope:** Post-MVP audit + implementation tasks **P0-1** (network session teardown / return-to-menu), **P0-2** (networked touch controls + interim mobile HUD), and the follow-up verification pass (Android/WebGL/Windows rebuilds, two-process LAN, discovery broadcast, 16-player loopback soak).
**Rule:** Only record checks actually run; everything else is explicitly `UNVERIFIED`.

---

## 1. Environment / baseline

- Repo: `C:\My Projects\Chaos Doom`, branch `main`, baseline commit `e22b9e8` (working tree clean at start).
- Unity Editor installed: `C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe`.
- .NET SDKs available: `10.0.404`, `11.0.101`.
- Existing builds on disk (pre-change, not produced by this pass): `game/Builds/Android/ChaosDoom.apk` (111,879,553 bytes, 2026-12-30 10:31), `docs/play/` WebGL output (2026-12-30).

---

## 2. Checks run in this pass

### 2.1 Core .NET test suite — PASSED

Command:
```powershell
dotnet test tests\ChaosDoom.Core.Tests\ChaosDoom.Core.Tests.csproj --nologo --verbosity minimal
```
Result:
```
Passed!  - Failed:     0, Passed:   382, Skipped:     0, Total:   382, Duration: 421 ms - ChaosDoom.Core.Tests.dll (net10.0)
```
(Re-run after all code changes in the verification pass; no core files were modified, 382/382 passed.)

### 2.2 Unity EditMode / PlayMode test execution — PASSED (after license recovery)

Initial batch run in this pass failed with return code 198 (`No valid Unity Editor license found`). After the installed Unity Hub/license client reconnected, the same Editor accepted entitlement and ran tests.

Commands:
```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe" -batchmode -nographics -projectPath game -runTests -testPlatform PlayMode -testResults unity-playmode-after.xml -logFile unity-playmode-after.log
& "C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe" -batchmode -nographics -projectPath game -runTests -testPlatform EditMode -testResults unity-editmode-after.xml -logFile unity-editmode-after.log
```

Results (XML written under `game/` because Unity resolves relative paths from `projectPath`; logs written to the repo root; both `unity-*.xml` and `unity-*.log` are gitignored):
- **EditMode:** `total=42 passed=42 failed=0 skipped=0 result=Passed` (re-run after verification-pass changes, same result).
- **PlayMode:** first full run `total=16 passed=12 failed=1 skipped=3`; after fixing the test below, `total=16 passed=13 failed=0 skipped=3 result=Passed`. After the verification pass added 2 tests and the `FusionNetworkBootstrap` bootstrap-ordering fix below, final run: `total=18 passed=15 failed=0 skipped=3 result=Passed`.
  - The 3 skipped tests are the pre-existing `[Explicit]` Photon Fusion cloud tests in `FusionConnectionPlayModeTests`.
  - All 7 `LanLoopbackPlayModeTests` passed: loopback replication, shutdown + same-port rehost, `NetworkBoot.StopNetworked`, networked `MatchBootstrap.ExitToMenu()`, `NetworkSession_CreatesTouchControlsAndMapsTouchToInput`, `LanHost_RepliesToDiscoveryProbeOnLoopback`, and `LanFfa_SixteenPlayersSoakDisconnectAndRejoin`.
  - All 8 `MatchBootstrapPlayModeTests` passed after fixing `MainMenu_StartsSoloMatchPausesAndReturnsToMenu`: P0-1 made `MatchBootstrap.ExitToMenu()` public, while that test still looked it up with `BindingFlags.NonPublic` and asserted non-null. The test now calls `match.ExitToMenu()` directly.
- Historical pre-change Unity results (now superseded by the runs above):
  - `unity-editmode.xml` (2026-12-28): 40 passed, 0 failed, 0 skipped.
  - `unity-playmode.xml` (2026-12-28): 9 passed, 0 failed, 3 skipped.
  - `unity-android-build.log` / `unity-webgl-build.log` (2026-12-28): build finished successfully; artifacts timed 2026-12-30.
- Note: Unity's project test run logged two `MissingReferenceException`s from `ProceduralSfx.StopLoop` during post-test teardown (`AudioSource` already destroyed). They did not fail any test but are a real teardown-noise defect to fix separately.

### 2.3 Compile verification without Unity Editor — PASSED (auxiliary)

While Unity licensing was blocked, a temporary .NET SDK project outside the repo was created at `C:\Users\swarn\AppData\Local\Temp\opencode\UnityCompileCheck\Check.csproj` compiling:
- `game/Assets/_Project/Scripts/Runtime/**/*.cs`
- `game/Assets/_Project/Scripts/Data/**/*.cs`
- `game/Assets/_Project/Scripts/Networking/**/*.cs`
- `game/Assets/_Project/Tests/PlayMode/**/*.cs`

against Unity `6000.6.12f1` managed assemblies, `ChaosDoom.Core.dll`, Fusion DLLs, PlayFab, Newtonsoft.Json, uGUI, NUnit and `UnityEngine.TestRunner`.

Result:
```
Build succeeded.
    0 Warning(s)
    0 Error(s)
```
This proves syntactically/type-wise the modified runtime/networking scripts and newly added PlayMode tests compile against the referenced Unity 6000.6.12f1/Fusion assemblies. It does **not** prove Unity serialization/import, PlayMode runtime behavior, Android build, or device behavior.

### 2.4 Static/evidence checks — PASSED (observed)

- `rg` inspection confirmed active LAN menu uses `lanhost`/`lanclient` and passes host address for clients (`MainMenuBootstrap.cs`).
- Legacy `MainMenu.cs`/`LANMultiplayerMenu.cs` confirmed unreferenced by scenes/prefabs (`rg` found only `MainMenu.cs` field + class itself).
- Generated Android merged manifest verified contains `INTERNET`, `ACCESS_NETWORK_STATE`, `ACCESS_WIFI_STATE`, `CHANGE_WIFI_MULTICAST_STATE`; `minSdkVersion=26`, `targetSdkVersion=36`, package `com.chaosdoom.game`, versionName `0.1.0`.
- Source inspection verified pre-change defect: `FusionMatchSession` created on separate root object, `MatchBootstrap.ExitToMenu` only destroyed own game object, `MatchBootstrap.OnGUI` returns early in network mode, network HUD had no leave button.

### 2.5 Build and runtime verification (follow-up verification pass)

**Android APK rebuild — PASSED**
- Command (Unity 6000.6.12f1 batchmode, from repo root):
  `Unity.exe -batchmode -nographics -projectPath game -executeMethod ChaosDoom.Editor.BuildScript.BuildAndroid -logFile unity-android-rebuild.log`
- Result: `Build Finished, Result: Success`; `Android APK built: game/Builds/Android/ChaosDoom.apk` (111,882,633 bytes, 2026-12-31 09:11).
- `aapt2 dump badging/permissions` on the rebuilt APK verified: package `com.chaosdoom.game`, versionName `0.1.0` (code 1), targetSdk 36, `native-code: arm64-v8a`, permissions `ACCESS_WIFI_STATE`, `CHANGE_WIFI_MULTICAST_STATE`, `INTERNET`, `ACCESS_NETWORK_STATE` (plus AndroidX dynamic-receiver permission).
- Note: the build log's human-readable size line still reports the pre-existing "1136 MB" formatting bug (actual file is ~106.7 MiB; audit item A-13).

**WebGL rebuild + browser smoke test — PASSED**
- Command: `Unity.exe -batchmode -nographics -projectPath game -executeMethod ChaosDoom.Editor.BuildScript.BuildWebGL -logFile unity-webgl-rebuild.log` → `Build Finished, Result: Success`; `docs/play/` build files (`play.data.unityweb`, `play.framework.js.unityweb`, `play.loader.js`, `play.wasm.unityweb`) were rewritten.
- Served `docs/play/` over local HTTP (with `Content-Encoding: gzip` for `.unityweb`) and loaded it in headless Chrome (Playwright, 1280x720, SwiftShader WebGL): main menu rendered after ~6-7 s; clicking **PLAY** showed the game's loading screen and then loaded the offline Riftyard match with HUD (screenshots captured locally at `C:\Users\swarn\AppData\Local\Temp\opencode\webgl-menu2.png` and `webgl-match2.png`; not committed). Play smoke run reported 0 page errors, 0 failed requests, 0 console errors.
- WebGL still excludes `ChaosDoom.Networking` (offline/WebGL build only); networking was verified on Windows player and Unity PlayMode below.

**Windows standalone rebuild + two-process LAN test — PASSED (found and fixed one bug)**
- Command: `Unity.exe -batchmode -nographics -projectPath game -executeMethod ChaosDoom.Editor.BuildScript.BuildWindows -logFile unity-windows-rebuild.log` → `Build Finished, Result: Success`; `game/Builds/Windows` rebuilt (272 MB).
- First two-process launch exposed a real ordering bug: the standalone player logged `A networked mode was requested but the Fusion adapter is not loaded; starting an offline match instead.` `FusionNetworkBootstrap.Register` ran at `RuntimeInitializeLoadType.AfterSceneLoad` and could race `MatchBootstrap.Boot`'s immediate network auto-start (command-line/network.json modes). Fixed by registering at `BeforeSceneLoad`; Windows player was rebuilt and the test re-run.
- Re-run with two separate `ChaosDoom.exe` processes on this machine's Wi-Fi interface (`192.168.8.148`), ports 47830/47831:
  - Host: `-batchmode -nographics -chaosLanHost -chaosLanPort 47830 -chaosLanDiscoveryPort 47831 -chaosSession win-lan-verify` → logged `Chaos Doom LAN host 'win-lan-verify' listening on 192.168.8.148:47830`.
  - UDP discovery probe sent from a separate Node process to broadcast (`255.255.255.255`, `192.168.8.255`) and loopback on UDP 47831 → received valid `CDLA` response (`version=1 kind=2`, session `win-lan-verify`, mode `mode.tdm`, len 40) from `192.168.8.148` (and `127.0.0.1`).
  - Client: `-batchmode -nographics -chaosLanClient -chaosLanAddress 192.168.8.148 -chaosLanPort 47830 -chaosLanDiscoveryPort 47831 -chaosSession win-lan-verify` → joined the host over the non-loopback LAN IP (manual-IP path).
  - Host telemetry progressed from `tick 151 snapshots 100 packets 0 players 1` to `tick 451 snapshots 300 packets 101 players 2 tx 29123 B` and `tick 601 snapshots 401 packets 202 players 2 tx 53729 B`; client telemetry reached `tick 451 keyframes 2 deltas 99 rx 29348 B` / `tick 601 keyframes 4 deltas 197 rx 53724 B`. Both processes stayed alive until stopped.
- This verifies real cross-process TCP + same-host LAN-interface connect, manual TCP/plaintext path, UDP broadcast discovery response, and server tick/snapshot/input replication on desktop. It does **not** replace two-phone hotspot/Android validation.

**16-player FFA loopback soak, disconnect/bot takeover, rejoin — PASSED (PlayMode)**
- New `LanFfa_SixteenPlayersSoakDisconnectAndRejoin` test: host + 15 loopback LAN clients all connect in `mode.ffa` `MaxPlayers=16`; every client receives a unique combatant slot; 3 s soak; then one client disconnects and a fresh client rejoins on the same port.
- Measured log line: `[LanLoadTest] 16-player FFA soak 3.02s: hostTicks=94 frames=179 snapshots=61 packets=915 bytes=157335 remoteInputs=1440 rejected=0`.
- Assertions passed: host ticked (~31 Hz), captured/broadcast snapshots, received remote inputs (0 rejected), every client received keyframes/deltas/own combatant, host dropped to 15 players and kept simulating after disconnect (bot takeover), and the rejoining client reclaimed the freed combatant slot and received a snapshot. Test duration 3.6 s.
- Also added `LanHost_RepliesToDiscoveryProbeOnLoopback` (sent UDP discovery request to loopback discovery port and validated the decoded advertisement: `mode.tdm`, TCP port, maxPlayers 4, players 1, session name).
- New read-only diagnostic property: `FusionMatchSession.ConnectedPlayers` (wraps existing `ConnectedPlayerCount`) used by the tests.

**Headless simulation/network reference (desktop, not on-device performance)**
- `dotnet run --project tools/MatchSim -c Release -- --netcode` output: 7,245 ticks (241.5 s), keyframe snapshot 551 B (8 combatants), delta snapshot avg 192.1 B / median 182 B / p95 333 B / peak 522 B; at 20 Hz one client: keyframe avg 659 B, delta avg 204.8 B / median 196 B / p95 354 B / peak 525 B, bandwidth 4,246 B/s (34.0 kbit/s) per client; receiver 80 keyframes / 4,750 deltas / 0 rejected; reassembly MATCH; replay hash `0xE1973B8B` MATCH.
- These are desktop/.NET numbers; Android CPU/GC/thermal/battery and 16-player phone-hotspot bandwidth remain **UNVERIFIED**.

**Environment limits for remaining device checks**
- `adb devices -l` (Unity-bundled Android SDK platform-tools): no devices attached.
- Unity Android SDK has `platform-tools`, `build-tools`, `platforms` (android-34/36), `cmdline-tools`, but no `emulator` package and no AVDs (`%USERPROFILE%\.android\avd` absent); host CPU reports `VirtualizationFirmwareEnabled=False` / `VMMonitorModeExtensions=False` inside this environment, so Android emulator validation is not available here.
- No macOS/Xcode environment for iOS.

---

## 3. Code changes in this pass

### 3.1 P0-1 — network session teardown / return-to-menu

| File | Change |
|---|---|
| `game/Assets/_Project/Scripts/Runtime/NetworkBoot.cs` | Added `NetworkBoot.StopNetworked` (`Action?`) teardown delegate alongside `StartNetworked`, preserving Runtime→Networking decoupling. |
| `game/Assets/_Project/Scripts/Networking/FusionNetworkBootstrap.cs` | Registered `StopNetworked = StopSession`; `StopSession` iterates live `FusionMatchSession` instances and calls `Shutdown()`. |
| `game/Assets/_Project/Scripts/Networking/FusionMatchSession.cs` | Added idempotent `Shutdown()` (dispose LAN transport, shutdown running Fusion runner asynchronously with exception catch, disable and destroy session GameObject), `_shutdownRequested` guard, defensive `OnDestroy` cleanup, post-`await StartGame` shutdown guard, and network HUD `LEAVE MATCH` button calling `MatchBootstrap.ExitToMenu()` (or `Shutdown()` if none). |
| `game/Assets/_Project/Scripts/Runtime/MatchBootstrap.cs` | Made `ExitToMenu()` public; added `StopNetworkedSession()` calling `NetworkBoot.StopNetworked`; called from `ExitToMenu()` and `OnDestroy()`. |
| `game/Assets/_Project/Tests/PlayMode/LanLoopbackPlayModeTests.cs` | Added 3 PlayMode tests: shutdown disposes transport + allows same-port rehost; `NetworkBoot.StopNetworked` destroys LAN session; networked `MatchBootstrap.ExitToMenu()` stops session and match. |
| `docs/POST_MVP_AUDIT.md`, `docs/LAN_NETWORKING_ARCHITECTURE.md`, `docs/DEPENDENCY_EVALUATION.md`, `docs/VISUAL_TECHNICAL_PLAN.md`, `docs/POST_MVP_PRODUCTION_ROADMAP.md`, `docs/VALIDATION_REPORT.md` | New required post-MVP documentation. |

### 3.2 P0-2 — networked touch controls + mobile HUD

| File | Change |
|---|---|
| `game/Assets/_Project/Scripts/Networking/FusionMatchSession.cs` | Non-dedicated sessions create a `TouchControls` (`Input.multiTouchEnabled = true`), expose `Touch`, dispose it on shutdown/destroy, update it while connected/in-match, discard presses while dead, consume touch look in `UpdateAim`, latch touch one-shots alongside keyboard in `LatchActionPresses` (reload, abilities, ultimate, melee, grenade, air slam, swap), merge held touch movement/jump/jetpack/fire/melee/grenade into `ReadLocalInput`, and clear pending presses on death. `OnGUI` scales by `TouchControls.UiScale`; non-touch keeps scaled `DrawDebugPanel`; touch-visible builds draw `DrawTouchHud` (status panel + endpoint + LEAVE MATCH, top-right score/clock, bottom-centre health/shield/fuel/weapon/ammo/respawn box) and `TouchControls.Draw()` only while connected and not match-over. |
| `game/Assets/_Project/Scripts/Runtime/TouchControls.cs` | Added idempotent `Dispose()` destroying the procedural disc/ring textures. |
| `game/Assets/_Project/Scripts/Runtime/MatchBootstrap.cs` | `Update()` returns while `_networkSessionActive` so its offline touch loop does not run alongside the session's controls. |
| `game/Assets/_Project/Tests/PlayMode/LanLoopbackPlayModeTests.cs` | Added `NetworkSession_CreatesTouchControlsAndMapsTouchToInput` (verifies touch controls exist and reflection-driven touch state maps into `InputCommand` movement/jump/jetpack/fire/one-shot/held fields). Added reflection helpers. |

### Review notes (P0-1 + P0-2)
- `ChaosDoom.Runtime` still does not reference `Fusion.Unity`/`ChaosDoom.Networking` (delegate bridge only).
- Network touch path mirrors offline semantics: touch look consumed once per frame before simulation ticks; one-shot presses latched once per frame and consumed by the first tick; dead local combatant discards queued touch presses; `TouchControls.Update` runs only while connected and not match-over.
- Temporary Roslyn compile check was re-run after P0-2 changes: **Build succeeded, 0 Warning(s), 0 Error(s)** including the new PlayMode test. Unity Editor later compiled and ran the same scripts/tests successfully (see §2.2).
- `TouchControls` in network sessions is gated by `UiVisible` (mobile platform/forced flag); desktop editors continue to show the scaled debug panel unless `-chaosTouch`/`?touch=1` is used.
- `FusionMatchSession.Shutdown()` is safe to call multiple times; `OnDestroy` reuses the same cleanup path without destroying recursively.
- `MatchBootstrap.OnDestroy` can call `StopNetworkedSession` after `ExitToMenu` already did; `_networkSessionActive` is cleared before invoking delegate, so it is a no-op second time.
- `MatchBootstrap.ExitToMenu` became public in P0-1; the existing `MainMenu_StartsSoloMatchPausesAndReturnsToMenu` test was updated because its `BindingFlags.NonPublic` reflection lookup failed. It now calls `match.ExitToMenu()` directly, and the full PlayMode suite passes.
- `StartSessionAsync` checks `_shutdownRequested` after `await runner.StartGame` to prevent a late async completion re-enabling a closed session.
- New network HUD button uses IMGUI; touch-visible builds now get the interim compact mobile HUD + touch overlay, while full offline HUD parity remains P0-5.

### 3.3 Verification-pass fixes and tests

| File | Change |
|---|---|
| `game/Assets/_Project/Scripts/Networking/FusionNetworkBootstrap.cs` | Changed `[RuntimeInitializeOnLoadMethod]` from `AfterSceneLoad` to `BeforeSceneLoad` so `NetworkBoot.StartNetworked`/`StopNetworked` and discovery delegates are registered before `MatchBootstrap`/`MainMenuBootstrap` scene-load callbacks. Fixes command-line/`network.json` auto-start of LAN/Fusion in standalone players (found by two-process Windows LAN run). |
| `game/Assets/_Project/Scripts/Networking/FusionMatchSession.cs` | Added read-only `ConnectedPlayers` diagnostic property (wraps existing `ConnectedPlayerCount`). |
| `game/Assets/_Project/Tests/PlayMode/LanLoopbackPlayModeTests.cs` | Added `LanHost_RepliesToDiscoveryProbeOnLoopback` and `LanFfa_SixteenPlayersSoakDisconnectAndRejoin`; extended `CreateRequest` with `ffaMode`/`maxPlayers`; added `System.Collections.Generic` using. |

- No core files changed in the verification pass; `ChaosDoom.Runtime` still does not reference `Fusion.Unity`/`ChaosDoom.Networking`.
- `LanLoopbackPlayModeTests` file changes were compile-verified by Unity batchmode (the first attempt had `UdpClient.Send(byte[], int, IPAddress, int)` overload error; fixed to `Send(request, length, "127.0.0.1", port)` before tests ran).

---

## 4. What is NOT verified (explicit gaps)

| Item | Status |
|---|---|
| Unity EditMode suite after changes | **VERIFIED — 42 passed, 0 failed, 0 skipped** (`game/unity-editmode-after.xml`, re-run after verification fixes) |
| Unity PlayMode suite after changes (7 LAN + 8 bootstrap + 3 explicit cloud skips) | **VERIFIED — 15 passed, 0 failed, 3 skipped** (18 total; 3 pre-existing `[Explicit]` Fusion cloud tests; `game/unity-playmode-after.xml`) |
| Unity script import/assembly compile in actual Editor | **VERIFIED** — Unity compiled and ran all EditMode/PlayMode assemblies; logs had nullable/obsolete-API warnings, 0 errors |
| Touch input mapping in network mode (`InputCommand`) | **VERIFIED in PlayMode test** `NetworkSession_CreatesTouchControlsAndMapsTouchToInput`; physical touchscreen/HUD layout still unverified |
| Android APK rebuild after changes | **VERIFIED** — `Build Finished, Result: Success`; APK rebuilt 2026-12-31 09:11 (111,882,633 bytes); permissions/targetSdk/ABI verified via `aapt2` (§2.5) |
| WebGL rebuild after changes | **VERIFIED** — `Build Finished, Result: Success`; `docs/play` updated; headless-Chrome smoke test booted menu and loaded offline match (§2.5) |
| Windows standalone rebuild + two-process LAN | **VERIFIED (desktop)** — rebuilt; separate host/client processes joined over Wi-Fi IP `192.168.8.148` manual IP; UDP broadcast discovery replied; snapshots/inputs replicated (§2.5) |
| Physical Android device offline play | **UNVERIFIED** — no Android device attached and no emulator/AVD installed in this environment |
| 2+ Android devices hotspot LAN discovery/manual IP/match | **UNVERIFIED (device)** — desktop two-process LAN + broadcast discovery verified, but no Android hotspot / multicast-lock / firewall test possible without devices |
| 8–16 player LAN load / soak / disconnect / rejoin | **VERIFIED on loopback (Unity PlayMode)** — 16-player FFA 3 s soak, 0 rejected inputs, disconnect bot takeover, rejoin slot reclaim (§2.5). Android hotspot/phone load remains **UNVERIFIED** |
| Touch controls + compact mobile HUD in network mode on device | **Partially verified** — PlayMode input mapping passed; physical-device touch, HUD layout/readability and LAN play remain **UNVERIFIED**; full HUD parity remains P0-5 |
| Client prediction/reconciliation/interpolation | **UNVERIFIED / not implemented** — P0-4 |
| iOS build/test | **UNVERIFIED** — not attempted; no macOS/Xcode in this environment |
| Store signing/AAB/privacy review | **UNVERIFIED** — P1-1 (APK debug/non-AAB build remains) |
| On-device performance/FPS/thermal/memory | **UNVERIFIED** — P1-2; only desktop MatchSim/PlayMode reference numbers collected (§2.5) |
| Core `dotnet test` after final edits | **VERIFIED — 382 passed, 0 failed, 0 skipped** (421 ms) |

---

## 5. Final command log

- `dotnet test tests\ChaosDoom.Core.Tests\ChaosDoom.Core.Tests.csproj --nologo --verbosity minimal` → **382 passed, 0 failed, 0 skipped** (re-run after P0-1; P0-2 touched no core files).
- Final re-run after P0-2 edits → **382 passed, 0 failed, 0 skipped, Duration 201 ms**; re-run after verification pass → **382 passed, 0 failed, 0 skipped, Duration 421 ms**.
- Temporary Roslyn check project build → **Build succeeded, 0 Warning(s), 0 Error(s)** (run after P0-1 and re-run after P0-2 + new PlayMode test).
- Unity PlayMode batch run (after license client reconnected) → first run **12 passed, 1 failed, 3 skipped**; failure was the stale reflection lookup for now-public `ExitToMenu` in `MainMenu_StartsSoloMatchPausesAndReturnsToMenu`.
- Fixed the test to call `match.ExitToMenu()` directly.
- Unity PlayMode full re-run → **13 passed, 0 failed, 3 skipped (16 total), result=Passed**.
- Unity EditMode full run → **42 passed, 0 failed, 0 skipped, result=Passed**.
- Verification-pass commands:
  - Android rebuild → `Build Finished, Result: Success`; `aapt2` badging/permissions verified.
  - WebGL rebuild → `Build Finished, Result: Success`; Playwright headless-Chrome menu + PLAY smoke test passed (0 errors/failed requests).
  - Windows rebuild → `Build Finished, Result: Success`; first two-process run exposed `FusionNetworkBootstrap` `AfterSceneLoad` ordering bug (fell back to offline). Attribute changed to `BeforeSceneLoad`, Windows player rebuilt, two-process LAN test re-run successfully (host `players 2`, snapshots/inputs flowing; discovery probe got valid `CDLA` response from `192.168.8.148`).
  - First PlayMode run after adding tests → compile error `CS1503` on `UdpClient.Send(..., IPAddress, ...)`; fixed to string host overload.
  - Unity PlayMode full re-run after fixes → **15 passed, 0 failed, 3 skipped (18 total), result=Passed**; `LanFfa_SixteenPlayersSoakDisconnectAndRejoin` logged `hostTicks=94 frames=179 snapshots=61 packets=915 bytes=157335 remoteInputs=1440 rejected=0`.
  - Unity EditMode full re-run → **42 passed, 0 failed, 0 skipped, result=Passed**.
  - `dotnet run --project tools/MatchSim -c Release -- --netcode` → bandwidth 34.0 kbit/s per client, 0 rejected, reassembly MATCH, replay hash MATCH.
- `git diff --check` / diff review → performed before commit (see commit).
- Unity run artifacts: `game/unity-editmode-after.xml`, `game/unity-playmode-after.xml` (gitignored), logs `unity-editmode-after.log`, `unity-playmode-after.log`, `unity-android-rebuild.log`, `unity-webgl-rebuild.log`, `unity-windows-rebuild.log` at repo root (gitignored).
