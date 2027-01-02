# Chaos Doom — Post-MVP Production Roadmap

**Date:** 2027-01-02
**Source documents:** `POST_MVP_AUDIT.md`, `LAN_NETWORKING_ARCHITECTURE.md`, `DEPENDENCY_EVALUATION.md`, `VISUAL_TECHNICAL_PLAN.md`  
**Baseline:** `main` at `94580e9`; earlier passes delivered P0-1/P0-2/P0-4/P0-5/P1-1/P2-2 (settings/accessibility slice + on-device ZTE Z2352N validation), and the 2027-01-02 P1-5 slice delivers offline bot navigation/ability/pickup quality, three deterministic difficulty tiers (Easy/Normal/Hard) with a solo selector and persistence, MatchSim `--difficulty`, and bot tests. **P0-3** Android-hotspot device validation remains partially verified/UNVERIFIED. Details and evidence in `VALIDATION_REPORT.md`.
**Budget:** $0, free/open-source tools only, no paid infrastructure for offline/hotspot LAN.  
**Verification caveat:** Latest runs (after the P2-2 + P1-5 slices, 2027-01-02): core tests **447/447 passed** (10 new `BotTests`); Unity EditMode **47/47 passed** (5 `AppSettingsTests` now cover the persisted bot tier); Unity PlayMode **27 passed / 0 failed / 3 skipped** (30 total; new `Bootstrap_AllBotMatchAdvancesMovesAndFiresAtSelectedDifficulty`, 4 `TouchSettingsPlayModeTests`, 3 pre-existing `[Explicit]` Fusion cloud skips); MatchSim 300 matches per tier on seeds 20261208-20261507: Easy 246.2 s avg / 72.3% close / 53.3-46.7 A-B, Normal 210.0 s avg / 77.3% close / 47.0-53.0, Hard 154.4 s avg / 70.7% close / 49.3-50.7, all 0% timeouts; a second 300-seed Normal run (seeds 1000-1299) gave 209.0 s / 73.7% close / 51.0-49.0, i.e. 600-match Normal side split **49.0 / 51.0**; `--netcode` replay hash `0x8D75E566` MATCH (0 rejected). P1-5 did not rebuild Android/WebGL artifacts. Earlier 2027-01-02 P2-2 signed **Android APK/AAB** builds and ZTE Z2352N on-device checks (Settings hub/preview, pause SETTINGS, persistence across force-stop/relaunch, Show FPS, KeepAwake flag, Restore Defaults, touch look/stick zones, REMATCH) remain valid for that earlier source state (see `VALIDATION_REPORT.md`). **UNVERIFIED** after P1-5: on-device difficulty selector and bot behavior, Android/WebGL rebuilds, audible volume/TEST SOUND output, subjective touch feel/precision, on-device LAN/Fusion FPS overlay, controller check, two-phone hotspot LAN, min-spec Android 8/API 26 device, on-device FPS/thermal/battery profiling, iOS, production store upload key/Play Console, WebGL rebuild (`docs/play/` remains the 2026-12-31 offline-only artifact). Earlier P1-1/P0-5 device smoke remains recorded in `VALIDATION_REPORT.md`.

**Skills:** Use the installed `router` skill first for every task, then the specific skills named per task. Installed set is pinned in `skills-lock.json`; do not install Godot/Unreal skills into this Unity project.

---

## Priority legend

- **P0** — blocks a usable/polished offline + hotspot-LAN Android release.
- **P1** — required for release quality/performance/store readiness.
- **P2** — cleanup/future maintainability.

---

## P0-1 — Network session teardown & return-to-menu (DONE in this pass)

- **Objective:** A networked LAN/online match must stop cleanly when leaving to menu/destroying the match and release its TCP/UDP sockets, multicast lock and Fusion runner; the next match must start a fresh session instead of reusing a stale one.
- **Priority:** P0 (lifecycle/leak defect blocking repeated LAN sessions).
- **Dependencies:** Existing `FusionMatchSession`, `FusionNetworkBootstrap`, `NetworkBoot`, `MatchBootstrap`, LAN loopback PlayMode tests.
- **Relevant files:**
  - `game/Assets/_Project/Scripts/Runtime/NetworkBoot.cs`
  - `game/Assets/_Project/Scripts/Networking/FusionNetworkBootstrap.cs`
  - `game/Assets/_Project/Scripts/Networking/FusionMatchSession.cs`
  - `game/Assets/_Project/Scripts/Runtime/MatchBootstrap.cs`
  - `game/Assets/_Project/Tests/PlayMode/LanLoopbackPlayModeTests.cs`
- **Relevant agent skills:** `router`, `unity-csharp-scripting`, `game-ui-ux` (network HUD leave affordance), `game-loop`/`web-game-playtest` only if playtesting builds, `performance-optimization` (teardown allocation/leak check).
- **Implementation approach:** Add `NetworkBoot.StopNetworked` delegate registered by `FusionNetworkBootstrap`; add idempotent `FusionMatchSession.Shutdown()` disposing transport, shutting down runner and destroying its root object; call cleanup from `MatchBootstrap.ExitToMenu`/`OnDestroy`; expose `ExitToMenu` for a `LEAVE MATCH` button on network HUD; add PlayMode tests for shutdown/port reuse, bridge stop, and networked match exit.
- **Acceptance criteria:**
  - Calling `Shutdown`/`NetworkBoot.StopNetworked`/`MatchBootstrap.ExitToMenu` destroys the session object, sets connected false, frees TCP/UDP ports for immediate rehost.
  - No `FusionMatchSession` remains after `ExitToMenu`; `MainMenuBootstrap` reconstructs menu.
  - No duplicate shutdown errors; idempotent if called from OnDestroy after explicit shutdown.
- **Test requirements:** New PlayMode tests (`LanSession_ShutdownDisposesTransportAndAllowsRehost`, `NetworkBoot_StopNetworked_StopsLanSession`, `NetworkedMatch_ExitToMenuStopsSession`); compile check via Unity or Roslyn; core suite stays green; loopback replication regression.
- **Status:** **DONE + verified** (P0-1 pass; suite counts in this line are from that pass — see the header and `VALIDATION_REPORT.md` for latest totals). Core `dotnet test` 382/382; Roslyn compile check 0 errors/0 warnings; Unity EditMode 42/42; Unity PlayMode 15 passed / 0 failed / 3 skipped (18 total), including the 3 teardown tests. Rebuilt Windows standalone host+client also connected over a real LAN IP and the session teardown works in PlayMode. Physical-device LAN play remains UNVERIFIED (P0-3).
- **Performance risks:** Teardown only (no steady-state cost); ensure `Destroy` of session/root doesn't leave view objects or AudioSources; `ShutdownRunnerAsync` catches exceptions; avoid blocking main thread on socket close (Dispose cancels CTS/closes sockets).

---

## P0-2 — Wire TouchControls and player HUD into networked LAN mode

- **Objective:** Make hotspot LAN genuinely playable on Android phones/tablets without keyboard/mouse: movement stick, drag-aim, fire/jump/jetpack/reload/swap/melee/abilities/ultimate/air-slam/grenade drive `InputCommand`; display readable health/fuel/ammo/score HUD and leave control.
- **Priority:** P0 (previously network mode was unplayable on touch-only devices).
- **Status:** **Code + PlayMode test added and passing** (P0-2 pass; suite counts in this line are from that pass — see the header and `VALIDATION_REPORT.md` for latest totals). Roslyn compile check 0 errors/0 warnings; core tests 382/382; Unity PlayMode 15 passed / 0 failed / 3 skipped (18 total), including `NetworkSession_CreatesTouchControlsAndMapsTouchToInput`; Android APK rebuilt with LAN permissions verified in the APK. Physical-device touch/HUD layout and networked LAN play remain **UNVERIFIED** (offline touch HUD rendered on ZTE Z2352N during P1-1 smoke; networked touch/layout not device-tested). Interim compact mobile HUD is in; full offline HUD parity / result / rematch remains P0-5.
- **Dependencies:** P0-1; `TouchControls.cs`; `FusionMatchSession` input/view/OnGUI; `MatchBootstrap` offline input path (reference behavior); network session snapshots contain health/shield/ammo/ult/cooldowns/weapon slot.
- **Relevant files:**
  - `game/Assets/_Project/Scripts/Runtime/TouchControls.cs`
  - `game/Assets/_Project/Scripts/Runtime/MatchBootstrap.cs` (offline input mapping/HUD reference)
  - `game/Assets/_Project/Scripts/Networking/FusionMatchSession.cs` (input sampling, camera, OnGUI)
  - `game/Assets/_Project/Tests/PlayMode/LanLoopbackPlayModeTests.cs`, `MatchBootstrapPlayModeTests.cs`
- **Relevant agent skills:** `router`, `unity-input-system` (only if migrating from legacy Input), `input-systems`, `game-ui-ux`, `unity-csharp-scripting`, `game-feel`, `camera-systems`.
- **Implementation approach:** Reuse a single `TouchControls` instance in networked mode (either shared via `MatchBootstrap`/service or owned by `FusionMatchSession`), map touch outputs to `FusionMatchSession.ReadLocalInput` with same action latch semantics as offline; share HUD drawing where practical; keep debug diagnostics behind a toggle; ensure touch look sensitivity matches offline; keep desktop keyboard/mouse path.
- **Acceptance criteria:** On a touch device (or PlayMode simulated touch), local host and client can move, aim, fire, reload, swap, melee, use abilities/ultimate, jetpack, grenade, air slam; HUD shows health/fuel/ammo/score; touch controls don't draw under menu/debug; LEAVE MATCH remains reachable.
- **Test requirements:** PlayMode input tests for touch-to-InputCommand mapping in network mode; existing offline touch/bootstrap tests stay green; manual Android 2-device test; screenshot evidence for HUD legibility.
- **Performance risks:** IMGUI allocations per frame, extra overlay draw calls; cache styles/content and avoid per-frame string allocations; ensure touch active only when match active.

---

## P0-3 — Physical Android hotspot LAN validation & robustness

- **Objective:** Prove and harden LAN host/client on real Android devices over a phone hotspot with no internet: multicast discovery, manual IP fallback, 8–16 players, joins/leaves mid-match, host/client app background/foreground, socket errors, port conflicts, Android permissions and battery/thermal behavior.
- **Priority:** P0 (Android-hotspot behavior remains UNVERIFIED; automated loopback/desktop parts verified in the verification pass).
- **Status:** **Partially verified.** Completed: fresh P0-5 Android APK rebuilt 2027-01-01 with LAN permissions verified via `aapt2`; fresh P0-5 Windows standalone two-process protocol v4 run + classified failure logs verified 2027-01-01 (earlier run verified Wi-Fi IP join + UDP broadcast discovery); PlayMode UDP discovery request/response test; 16-player FFA loopback soak/disconnect→bot/rejoin-slot-reclaim test; Windows standalone two-process host+client over Wi-Fi LAN IP with broadcast discovery + manual IP; `FusionNetworkBootstrap` `BeforeSceneLoad` ordering fix. Remaining **UNVERIFIED** until physical Android devices are available: hotspot/multicast-lock discovery, two-phone join/match, Android firewall/permissions, background/foreground, battery/thermal, phone-hotspot 16-player soak. 2027-01-01 P1-1 QA: device `320545251032` became authorized; final release APK installed/launched on ZTE Z2352N (Android 13/API 33) and offline menu + Hotspot LAN page + offline TDM match touch HUD smoke passed; two-phone hotspot/LAN discovery/match remains **UNVERIFIED**.
- **Dependencies:** P0-1, P0-2; Android APK build (`BuildScript.BuildAndroid`), manifest permissions (`AndroidLanManifest`), `LanTransport`, `LanDiscoveryClient`, `MainMenuBootstrap` LAN page; device(s) or emulator.
- **Relevant files:**
  - `game/Assets/_Project/Scripts/Networking/LanTransport.cs`
  - `game/Assets/_Project/Scripts/Networking/FusionMatchSession.cs`
  - `game/Assets/_Project/Scripts/Runtime/MainMenuBootstrap.cs`
  - `game/Assets/_Project/Editor/AndroidLanManifest.cs`
  - `docs/VALIDATION_REPORT.md`, `docs/LAN_NETWORKING_ARCHITECTURE.md`
- **Relevant agent skills:** `router`, `unity-build-pipeline`, `web-game-playtest` (only browser), `performance-optimization`, `game-loop` (playtest/polish cadence), `create-game-assets` not relevant.
- **Implementation approach:** Build debug-capable APK; run 2-phone host/client hotspot test; capture logcat/host status IP/port; test discovery on/off and manual IP; add loopback/emulator integration test for discovery UDP request/response and 16 simulated client sockets (headless .NET or PlayMode) to exercise slot assignment, rosters, disconnect bot takeover and reconnect/rejoin behavior; fix issues found (timeouts/retries, connection refusal UI, missing host validation before launch, LAN host IP display).
- **Acceptance criteria:** Host shows reachable IP/port; second phone discovers host via UDP and joins manually; both replicate match and see each other; disconnect turns slot to bot and client sees clear message; 8+ simultaneous clients connect and stay stable in soak; no crashes; failure messages actionable; permissions verified in merged manifest.
- **Test requirements:** Automated loopback/16-peer headless or PlayMode tests; manual matrix in `VALIDATION_REPORT.md` with device model/Android version/commit; logcat excerpt; soak results. Until executed mark UNVERIFIED.
- **Performance risks:** 15 simultaneous TCP peers × 20 Hz snapshot copying/GC in `SnapshotBroadcaster`; socket threads and main-thread event queue; Android multicast lock battery cost; network thread allocation pressure. Profile/soak; batch snapshot encoding per tick; avoid per-peer full packet allocations where possible.

---

## P0-4 — Client-side prediction, reconciliation, and remote interpolation

- **Objective:** Give LAN clients responsive local movement/aim with server reconciliation and smooth remote player rendering at 20 Hz snapshots, using deterministic core rules; keep host authoritative.
- **Priority:** P0 (network feel/latency).
- **Status:** **DONE + verified in core and Unity PlayMode loopback.** Extracted the deterministic movement step into `ChaosDoom.Core.Movement.CombatantMovement` (shared by authoritative `CombatantState` and client prediction); added `ChaosDoom.Core.Prediction.ClientPrediction` (monotonic input sequence, bounded 90-input pending queue, shared-step replay from server base, ack pruning, bounded smoothing offset with 2.5 m hard-snap, death/respawn hard-snap) and `RemoteInterpolationBuffer` (4-sample history, wrapped-yaw linear interpolation, 0.15 s extrapolation cap, 8 m teleport snap). Protocol bumped to **v3** (sequenced input packets; ack sequence carried on every keyframe/delta; Welcome carries assigned hero id) and snapshots to **v5** (replicated velocity and jetpack thrust-delay timer). `FusionMatchSession` wires sequence validation/ack-after-tick on host, prediction + reconciliation + decaying visual offset on client, render clock + remote interpolation buffers, local predicted body/camera/HUD position, catalog-derived movement tuning, and an off-by-default simulated-latency/jitter/reorder test seam. Verified: core `dotnet test` **396/396 passed** (11 new `PredictionTests` including pinned deterministic replay hash `0xB94E9BDD`); Roslyn compile check 0 errors/0 warnings; Unity EditMode **42/42**; Unity PlayMode **16 passed / 0 failed / 3 skipped (19 total)** including `LanClient_PredictsReconcilesAndInterpolatesUnderLatencyJitterReorder` (passes in ~1.5 s with delayed/jittered/reordered packets); 16-player FFA soak still 0 rejected; headless `MatchSim --netcode` replay hash `0xE1973B8B` MATCH with 0 rejected. **UNVERIFIED:** device 2-phone comparison (and any physical-device prediction feel/latency), because no usable Android device/emulator is available. Superseded by the P0-5 verification pass for counts/builds: core 437/437, PlayMode 22 passed/3 skipped, fresh Android APK and Windows standalone built 2027-01-01; WebGL remains pre-P0-4.
- **Dependencies:** P0-1, P0-2; `ChaosDoom.Core` `MatchSimulation`/`InputCommand`/snapshot codecs/`InputLog`; `FusionMatchSession` client loop; existing `MatchSim` replay tools/tests.
- **Relevant files:**
  - `packages/com.chaosdoom.core/Runtime/Movement/CombatantMovement.cs` (new shared deterministic movement step + tuning)
  - `packages/com.chaosdoom.core/Runtime/Prediction/ClientPrediction.cs`, `RemoteInterpolationBuffer.cs` (new)
  - `packages/com.chaosdoom.core/Runtime/Replication/*` (`MatchProtocol` v3, `SnapshotBroadcaster`/`SnapshotReceiver` ack, snapshot v5 velocity/jetpack timer, `MatchProtocol`/`SnapshotTypes`/`SnapshotCodec`/`SnapshotDelta`/`SnapshotCapture`, `JetpackState`)
  - `game/Assets/_Project/Scripts/Networking/FusionMatchSession.cs`
  - `tests/ChaosDoom.Core.Tests/PredictionTests.cs` (new), `NetworkProtocolTests.cs`, `ReplicationTests.cs`, `WeaponStateTests.cs`; `tools/MatchSim`
- **Relevant agent skills:** `router`, `fps-shooter`, `game-feel`, `physics-tuning`, `unity-csharp-editing`/`unity-csharp-scripting`, `performance-optimization`, `camera-systems`.
- **Implementation approach:** Keep client predicted local combatant state by re-simulating pending inputs from acknowledged server snapshot; reconcile position/velocity with error smoothing; send input sequence numbers + acknowledge tick (protocol version bump or compatible fields); interpolate/extrapolate remote snapshot entities with small buffer; ensure deterministic replay tests in core (`dotnet test`) prove identical results; keep local body collision in core (not physics engine).
- **Acceptance criteria:** Local movement responds within one frame of input on LAN; server corrections bounded and visually smoothed; no divergence in deterministic headless replay; remote combatants move smoothly between 20 Hz snapshots; existing host authority/validation tests pass. **All verified in core + Unity PlayMode loopback; physical-device response/feel remains UNVERIFIED.**
- **Test requirements:** Core unit tests for input acknowledgement/replay/reconciliation; deterministic replay hash test; PlayMode loopback test with injected latency/jitter/packet reordering simulation; device 2-phone comparison (**UNVERIFIED — no device available**).
- **Performance risks:** Re-subsimulating many pending ticks per snapshot could spike CPU; cap pending queue, optimize simulation, no allocations in tick; interpolation buffers add memory (small for 16 players). Mitigations implemented: 90-input (3 s) pending cap, no-allocation core movement step, 4-sample interpolation ring per remote combatant, per-frame loop without new collections. Replay cost scales with unacknowledged inputs only; no per-tick allocations introduced in the core prediction path. On-device CPU/GC remains part of P1-2/UNVERIFIED.

---

## P0-5 - Networked match flow, failure UX, and polish

- **Objective:** Replace debug-only network experience with a shippable flow: unified/lobby HUD with host IP and share instructions, connection status/timeouts, retry/manual-IP errors, disconnect/reconnect messaging, match-over screen with rematch/leave, host graceful close notification, no orphaned session.
- **Priority:** P0 (release UX/robustness).
- **Status:** **DONE + verified in core and Unity PlayMode loopback (fresh build/device status in `VALIDATION_REPORT.md`).** Added engine-independent `ChaosDoom.Core.Networking.NetworkSessionFlow` (states Idle/Connecting/Connected/InMatch/MatchOver/Failed/Disconnected/Closed; failure reasons with title, detail, recovery hint and message) and wired `FusionMatchSession` to it for LAN and Fusion modes. Protocol bumped to **v4** (same-build only, no v3 shim) with kinds `SessionRejected` (reason + detail), `HostClosing`, `MatchRestart(seed)`, `RematchRequest`; snapshots remain v5. New UX/flow in `FusionMatchSession`: host LAN lobby overlay with share address/instructions/START MATCH/LEAVE LOBBY (first client auto-starts for quick join/tests; host does not tick while in lobby), connecting/joining overlay with countdown and cancel, failure/disconnect overlay with title/detail/hint, editable client host field, RETRY and LEAVE TO LOBBY, match-over overlay with score/winner, REMATCH/REQUEST REMATCH and LEAVE TO LOBBY. Failure classification: invalid address, host refused, 5 s connect timeout, unreachable host, host closed (graceful `HostClosing` on dispose), connection lost, full session (`LanTransport` sends framed `SessionRejected(SessionFull)` before closing extra client), host start failure, protocol mismatch, generic connect failed; host after-connect join timeout 8 s. Retry disposes the old transport before creating a new socket/listener and resets client prediction/receiver/interpolation; rematch creates a fresh simulation with deterministic new seed and resets client state; leaving after failure persists failure text + host address (`MatchLaunchSettings.SaveLanHost`/`SetLastLanFailure`) so `MainMenuBootstrap` reopens the LAN page with message/prefill; explicit LAN launches no longer silently fall back to offline bots on native platforms (abort to LAN menu with error; WebGL keeps offline fallback). `LanDiscoveryProtocol.TryParseHostPort` hardened against whitespace, malformed numeric IPv4, non-numeric ports and `host:port:extra`; IPv6 literals/hostnames/boundary IPv4 accepted. Verified: core `dotnet test` **437/437 passed** (new `NetworkSessionFlowTests`, protocol v4 lifecycle round-trip/rejection tests, IPv4 boundary cases; `MatchSim --netcode` hash `0xE1973B8B` MATCH and `--count 100` unchanged); Unity EditMode **42/42 passed**; Unity PlayMode **22 passed / 0 failed / 3 skipped (25 total; 3 pre-existing `[Explicit]` Fusion cloud skips)** including new `LanClient_InvalidAddressFailsWithRecoverableStateAndRetryJoins`, `LanClient_RefusedHostShowsRecoveryAndRetryConnects`, `LanClient_HostCloseNotifiesClientAndRetryReconnects`, `LanClient_FullSessionRejectionShowsSessionFullWithoutStayingConnected`, `LanHost_BusyPortFailsThenRetryRecovers`, `LanRematch_HostAndClientRestartFreshMatchWithNewSeed`, plus existing loopback replication, 16-player soak/disconnect/rejoin, prediction latency/jitter/reorder, discovery, teardown and touch-input tests. Fresh 2027-01-01 builds: P0-5 Android APK succeeded (111,936,177 bytes, 09:03; `aapt2` minSdk 26/targetSdk 36/`arm64-v8a`/four LAN permissions verified) after clearing stale `game/.utmp/RelWithDebInfo` CMake cache, and Windows standalone succeeded (272 MB). Fresh Windows desktop two-process protocol v4 run replicated host/client (`players 2`, host tick 12/snapshots 8/packets 9, client tick 150/2 keyframes/99 deltas/ack 149, 0 rejected) and logged classified failures for invalid address (`999.1.1.1:47850`, `host:47850:extra`), refused host (`127.0.0.1:47849`), unreachable host (`10.255.255.1:47850`), busy port (47860), and `CONNECTION LOST` after killing the host. **UNVERIFIED:** two-phone failure matrix and networked overlay layout on physical device (single device ZTE Z2352N later authorized during P1-1 QA: final release APK installed, launched, opened Hotspot LAN page and an offline TDM match with touch HUD; no two-phone run; no emulator/AVD); WebGL not rebuilt after P0-5.
- **Dependencies:** P0-1/2/3/4; `MainMenuBootstrap` LAN page; `FusionMatchSession`; `MatchBootstrap`; `NetworkBoot`.
- **Relevant files:** `packages/com.chaosdoom.core/Runtime/Networking/NetworkSessionFlow.cs` (new), `LanProtocol.cs`, `packages/com.chaosdoom.core/Runtime/Replication/MatchProtocol.cs`, `game/Assets/_Project/Scripts/Networking/LanTransport.cs`, `FusionMatchSession.cs`, `FusionNetworkBootstrap.cs`, `game/Assets/_Project/Scripts/Runtime/MatchBootstrap.cs`, `MainMenuBootstrap.cs`, `AppSettings.cs`.
- **Relevant agent skills:** `router`, `game-ui-ux`, `unity-csharp-scripting`, `game-feel`, `game-docs`.
- **Implementation approach:** Define session state machine (idle/connecting/connected/in-match/ended/disconnected); surface failure from `StartLanHost`/`StartLanClient` back to launcher instead of blindly returning true; add UI states and retry/back; on match over allow rematch via host restart or leave; make `LEAVE MATCH` confirmation optional; ensure network status not hidden by final HUD.
- **Acceptance criteria:** Invalid IP, host refused, host closes, client drops, and full session all show clear recovery actions without stuck black screen; rematch starts fresh or returns cleanly; no socket leaks; active menu flow has no dead legacy screen required. **All verified in core + Unity PlayMode loopback; physical-device failure matrix remains UNVERIFIED pending two Android devices/authorized adb device.**
- **Test requirements:** PlayMode tests for launcher failure paths/menu states where feasible; session state unit tests in core/runtime; manual device failure matrix (**UNVERIFIED on physical two-phone hotspot; loopback tests cover each failure path**).
- **Performance risks:** Low; IMGUI string allocations/status updates are bounded to overlays/status lines.

---
## P1-1 — Android release build hardening

- **Objective:** Produce a release-grade Android package: verify compiler/stripping/minification, ARM64 (and required ABI), minSdk 26 / targetSdk 36, App Bundle option, signing configuration (kept out of repo secrets), icon/splash/versioning, privacy/manifest review, and reduce APK size from ~106.7 MiB where safe.
- **Priority:** P1 (store/device distribution readiness).
- **Status:** **DONE - build/artifact + offline device smoke verified.** `BuildScript` now sets IL2CPP/ARM64, minSdk 26/targetSdk 36, managed stripping Medium + `Assets/_Project/link.xml` (`ChaosDoom.Core.Content` DTOs plus `UnityEngine.PhysicsModule` colliders used by `GameObject.CreatePrimitive`), IL2CPP `OptimizeSize`, R8 `minifyRelease`, adaptive Android icon + branded splash, env/arg versioning, and requires outside-repo release signing (restored after build). Added `BuildAndroidAppBundle` (AAB) and manifest privacy flags (`allowBackup=false`, `usesCleartextTraffic=false`). 2027-01-01 signed test-key builds: APK **101,945,337 bytes** (was 111,936,177; **-8.9%**) SHA-256 `2E818B8412118166BF6A396B6B332658BF56A2373997E7140EF7002C8AD28C49`; AAB **102,298,976 bytes** SHA-256 `9663F3997E9D844F5C4479FB7D7DB32F9BBAD1E7E04CF11CCDCCB0E6AB91616A`; `apksigner` v2 verified with non-debug test cert, `zipalign` OK, `aapt2` package/version/API/ABI/permissions/privacy/adaptive-icon verified, `bundletool validate` + universal-apks OK; core **437/437**, EditMode **42/42**, PlayMode **22 passed / 0 failed / 3 skipped**. On-device smoke on ZTE Z2352N (`320545251032`, Android 13/API 33, landscape 2400x1080): pre-fix run exposed stripped `SphereCollider`/`CapsuleCollider` errors from `GameObject.CreatePrimitive`; after the `link.xml` collider fix and rebuild, final APK installed/launched (cold `TotalTime 438 ms`), main menu, Hotspot LAN page via touch and an offline TDM match with touch HUD rendered, all 7 content catalogs loaded, 0 missing-component errors (memory snapshot PSS 618,786 KB / RSS 733,444 KB). **UNVERIFIED:** two-phone hotspot LAN, in-match touch feel, networked overlay visuals on device, min-spec Android 8/API 26 device, on-device FPS/thermal, real production upload key + Play Console upload.
- **Dependencies:** P0-2/3; `BuildScript.BuildAndroid`, `BuildScript.BuildAndroidAppBundle`, `ProjectSettings`, Android SDK/NDK, runnable Unity license.
- **Relevant files:** `game/Assets/_Project/Editor/BuildScript.cs`, `game/Assets/_Project/Editor/AndroidLanManifest.cs`, `game/Assets/_Project/link.xml`, `game/Assets/_Project/Branding/Android/`, `game/ProjectSettings/ProjectSettings.asset`, `docs/play` WebGL build, `tools/android/Install-UnityAndroidModule.ps1`.
- **Relevant agent skills:** `router`, `unity-build-pipeline`, `unity-build-size`, `performance-optimization`.
- **Implementation approach:** Enable managed stripping/minification and inspect stripped build; audit large textures/audio; compress audio/ATSC textures; build AAB and APK; test install on clean device; verify startup time, permissions, back button, orientation; fix log size reporting.
- **Acceptance criteria:** Reproducible build command documented; release build signed outside repo; APK/AAB size target set after measurement; no missing content/stripping errors; installs/launches on min-spec Android; adaptive landscape; no debug logs/cheats exposed in release.
- **Test requirements:** Unity batch build success; device install/smoke; artifact size/hash recorded; EditMode/PlayMode tests green; content catalog smoke test on device.
- **Performance risks:** Aggressive stripping may remove reflection/JSON types (test catalogs); size reduction vs startup decompression tradeoff; AAB splits ABI/density.

---

## P1-2 — Visual/performance pass from measurement (see Visual Technical Plan)

- **Objective:** Hit 30 FPS floor/60 FPS target on Android with measured profiler evidence; optimize arena/props/characters/UI/VFX and visual parity offline vs LAN.
- **Priority:** P1.
- **Dependencies:** P0-2/4; `POST_MVP_AUDIT`, `VISUAL_TECHNICAL_PLAN`; device profiling capability.
- **Relevant files:** `RiftyardArt.cs`, `RiftyardProps.cs`, `MatchBootstrap.cs`, `CombatantHuman.cs`, `FusionMatchSession.cs`, `TouchControls.cs`, art assets/pipelines (`ArtSource/scripts`, `Editor/RiftyardArtSetup.cs`, etc.).
- **Relevant agent skills:** `router`, `performance-optimization`, `game-visuals`, `shader-programming`, `create-game-assets`, `unity-build-size`.
- **Implementation approach:** Capture baseline profiler/frame debugger; pool VFX/views and remove per-frame allocations; static batch/instancing/LOD/occlusion; ASTC/texture budget; unify hero view factory; set per-preset lighting costs; fix UI safe areas and hot-path allocations; document before/after metrics.
- **Acceptance criteria:** Profiler evidence at Low/Medium/High on target device; no GC spikes > target budget in steady match; draw calls/triangles/memory tracked; visual parity between offline and network; RiftyardArtTests and related visual tests green.
- **Test requirements:** Automated asset/rig/art tests stay green; PlayMode visual smoke; manual screenshots/benchmark captures in validation report.
- **Performance risks:** Batching can increase memory; LOD popping; ASTC import time; over-culling; ensure gameplay-visible elements stay readable.

---

## P1-3 — Core & networking test expansion and hardening

- **Objective:** Expand automated coverage for replication, validation, LAN protocol edge cases, disconnect/rejoin loops, 16-player simulation, deterministic replay, and tooling regression.
- **Priority:** P1.
- **Dependencies:** Existing 382 core tests; `LanProtocol.cs`, `MatchProtocol.cs`, `ServerValidation.cs`.
- **Relevant files:** `tests/ChaosDoom.Core.Tests/*`, `packages/com.chaosdoom.core/Runtime/{Networking,Replication,Security,Simulation}/*`, `tools/MatchSim`, `.github/workflows/ci.yml`.
- **Relevant agent skills:** `router`, `unity-csharp-scripting`, `performance-optimization`, `game-ai` (bot stability), `procedural-gen` not needed.
- **Implementation approach:** Add fuzz/boundary tests for framing/discovery/input/snapshot; headless multi-client LAN simulation tests in .NET using `LanTransport` equivalent or socket loopback; stress `SimpleBot` matches for crashes/NaN; ensure CI runs balance report staleness and MatchSim smoke as already configured.
- **Acceptance criteria:** New tests fail before fixes and pass after; no non-deterministic flakes; CI green; coverage documented; no gameplay rules added to Unity-only code.
- **Test requirements:** `dotnet test`, `tools/MatchSim --count 100`, `--netcode`; Unity suites when license available.
- **Performance risks:** Test runtime; avoid slow sockets in default unit test suite; keep stress tests bounded/optional.

---

## P1-4 — Hero/weapon visual completeness and feedback parity

- **Objective:** All 10 catalog heroes have distinct readable visuals/rigs (or consistent shared variants with unique armor/color/ability feedback), weapons mount correctly, offline and LAN views match, and shot/ability feedback is readable on mobile.
- **Priority:** P1.
- **Dependencies:** P0-2/4; visual plan §4.3; art source generators.
- **Relevant files:** `CombatantHuman.cs`, `WeaponGripProfiles.cs`, `MatchBootstrap.cs`, `FusionMatchSession.cs`, `game/ArtSource/scripts/*`, prefabs/resources, `RiftyardArt.cs`.
- **Relevant agent skills:** `router`, `create-game-assets`, `game-visuals`, `shader-programming`, `game-feel`, `unity-animation`.
- **Implementation approach:** Reuse rig generators/pipeline for remaining heroes; centralize view factory and attachments; add simple VFX pool; verify readability from third-person mobile camera and LAN interpolation.
- **Acceptance criteria:** Each hero loads without fallback primitives on offline and network; weapons visible in hands/sidearm swap; no missing material/pink shader; PlayMode preview tests updated for all heroes.
- **Test requirements:** EditMode rig/asset tests for all heroes; PlayMode bootstrap test rendering each hero; manual visual check screenshots.
- **Performance risks:** Skinned mesh count/animators for 16 players; LOD/culling and limited animator update; shared materials.

---

## P1-5 — Offline bot quality and difficulty/pacing

- **Objective:** Bots feel like intentional opponents (not aimbots or wall-grinders): better navigation/steering, cover/height use, hero ability usage, difficulty tiers, predictable match pacing; keep deterministic, testable rules in core.
- **Priority:** P1 (offline bots are a core release pillar).
- **Dependencies:** `SimpleBot.cs`, `WorldGrid`, `MatchSimulation`, tools/MatchSim balance tools.
- **Relevant files:** `packages/com.chaosdoom.core/Runtime/Simulation/SimpleBot.cs`, `WorldGrid.cs`, `tools/MatchSim`, `docs/01–05` design docs, `tools/BalanceReport`.
- **Relevant agent skills:** `router`, `game-ai`, `fps-shooter`, `game-feel`, `physics-tuning`, `procedural-gen` (pathfinding/grid helpers if needed), `audio-design` not needed.
- **Implementation approach:** Add deterministic steering/path choices around WorldGrid obstacles, objective/cover behavior, difficulty parameter profiles; add core tests for stuck detection, ability/weapon usage, match completion; run MatchSim batches for side bias/pacing.
- **Acceptance criteria:** MatchSim 100-match run completes without stuck/NaN; win rates within acceptable side-bias tolerance; bots use abilities/pickups/weapons sensibly; difficulty selectable offline; tests deterministic.
- **Test requirements:** Core tests + MatchSim `--count 100`; balance report regen/stale check; Unity PlayMode bot match smoke.
- **Status:** **DONE + verified in core, MatchSim and Unity PlayMode (2027-01-02).** Added immutable `BotProfile`/`BotDifficulty` tiers (`Easy`/`Normal`/`Hard`) scaling aim wobble, burst/reposition cadence, preferred range, move/strafe speed, ability cadence/reach and pickup ranges; rewrote `SimpleBot` with a deterministic mirrored 9-direction detour fan (0..±115°) probed at 1.2/2.4/3.8 m, near/far prechecks, grounded stuck detection (`horizontalSpeed < 0.4`) with jump/wider-detour recovery, pickup steering that keeps enemy aim (health pickup urgency + climb jump/jetpack), and spec-aware ability gating (no casts when target is protected, out of `spec.Range`, no living ally for Ally abilities, outside blast radius for offensive area abilities, or grounded for `RequiresAirborne` abilities). Removed the dead low-health regroup branch that had degraded pacing. Wired the persisted solo difficulty selector into `MainMenuBootstrap`/`AppSettings` (`chaos.bots.difficulty`), snapshotted into `MatchBootstrap` when a match starts, and used by the LAN host bot loop. Added `MatchSim --difficulty easy|normal|hard` (aliases recruit/standard/veteran). Verified: core `dotnet test` **447/447 passed** (10 new `BotTests`: profile monotonicity/parse/clamp, determinism, tier aim difference, mirrored inputs, fire range/protection, ability reach/ally/ultimate gating, pickup steering/collection, obstacle detour without sticking, full catalog match completion with finite state); EditMode **47/47**; PlayMode **27 passed / 0 failed / 3 skipped** including `Bootstrap_AllBotMatchAdvancesMovesAndFiresAtSelectedDifficulty`; MatchSim 300 matches per tier: Easy 246.2 s avg / 72.3% close / 53.3-46.7 A-B, Normal 210.0 s avg / 77.3% close / 47.0-53.0 (second 300-seed run 209.0 s / 73.7% / 51.0-49.0; combined 600: 49.0/51.0), Hard 154.4 s avg / 70.7% close / 49.3-50.7, 0% timeouts in all runs; `--netcode` replay hash `0x8D75E566` MATCH; `BalanceReport` regenerated with no diff. Close-match rate is 70.7-77.3%, slightly above the MatchSim 60-70% advisory band, because improved symmetric bots produce fewer blowouts; side balance is within tolerance (Normal 600-match 49/51; individual 300-match runs 45-55/55-45 or tighter) and no runs hit the 6:00 limit. **Not implemented:** tactical cover selection beyond grid obstacle avoidance, GDD Nightmare tier, explicit reaction-delay timer (cadence periods model it), per-bot ability-cooldown inflation (shared hero rules unchanged). **UNVERIFIED:** on-device difficulty selector/bot play, Android/WebGL rebuild after P1-5, on-device bot performance/thermal/battery.
- **Performance risks:** Pathfinding per bot per tick; budget/caching (grid small, 16 bots at 30 Hz); avoid allocations in `Decide`. `SimpleBot.Decide` allocates no per-tick collections; navigation probes use static offset tables and indexed loops over existing lists.

---

## P1-6 — Optional online backend readiness (Fusion/PlayFab) or explicit deferral

- **Objective:** Decide and document online scope for release: either keep online login/matchmaking background-only and clearly separate from LAN/offline release, or prepare Fusion/PlayFab flow with quotas/privacy; no paid infrastructure required for Release 1.
- **Priority:** P1 (scope clarity).
- **Dependencies:** `PlayFabSession.cs`, `FusionMatchSession`, `FusionConnectionPlayModeTests` (Explicit), `network.json`.
- **Relevant files:** `game/Assets/_Project/Scripts/Runtime/PlayFabSession.cs`, `Networking/*`, `game/Assets/_Project/Data/network.json`, `docs/08_TDD_Technical_Architecture.md`.
- **Relevant agent skills:** `router`, `unity-csharp-scripting`, `save-systems` (profile persistence if adopting), `game-docs`.
- **Implementation approach:** Verify offline behavior when PlayFab/Fusion unavailable; ensure login cannot block gameplay; explicitly gate online UI from LAN/offline; document external services in privacy/release notes; remove dead/stale Fusion test menu if unused.
- **Acceptance criteria:** Offline launch with no network succeeds quickly; no exceptions from background login; online entitlement/terms documented; no secrets in repo; explicit test matrix.
- **Test requirements:** Offline/no-network PlayMode smoke (existing tests simulate offline); Explicit cloud tests only when App ID/internet available; log verification.
- **Performance risks:** Background login network calls, retry/backoff, no main-thread stalls.

---

## P1-7 — Save/progression/economy offline integration

- **Objective:** Wire core wallet/progression/ranked rules to visible offline/local profile persistence (unlocks, selected hero, stats, cosmetics settings) with versioned safe local saves; optional cloud sync only when online scope is enabled.
- **Priority:** P1 (retention/progression; core rules already exist and are tested).
- **Dependencies:** `ChaosDoom.Core` `Wallet`, `AccountProgression`, `Ranked`, `MatchLaunchSettings` PlayerPrefs; menu UI hooks.
- **Relevant files:** `packages/com.chaosdoom.core/Runtime/Economy/Wallet.cs`, `Progression/*`, `Matchmaking/MatchQuality.cs`, `game/Assets/_Project/Scripts/Runtime/AppSettings.cs`, `MainMenuBootstrap.cs`, core tests.
- **Relevant agent skills:** `router`, `save-systems`, `unity-scriptableobjects`, `game-ui-ux`, `unity-csharp-scripting`.
- **Implementation approach:** Local JSON save with schema version/atomic write/corruption fallback; connect match end results (kills/assists/win) to progression/wallet display; keep all calculations in core and add tests for migration/offline fallback.
- **Acceptance criteria:** Save survives restart/corruption; offline profile editable/unlocked correctly; no paid currency or pay-to-win; tests for migration/atomic write; UI shows progression/selected loadout.
- **Test requirements:** Core tests for wallet/progression; PlayMode save/restart test with temp path; manual device storage test.
- **Performance risks:** Disk I/O on main thread at match end only; avoid per-frame writes.

---

## P2-1 — Retire or migrate stale menu code

- **Objective:** Remove dead `MainMenu.cs`/`LANMultiplayerMenu.cs` uGUI path (not referenced by scenes/prefabs) or migrate it to active normalized roles if needed; reduce confusion and package surface.
- **Priority:** P2.
- **Dependencies:** Active `MainMenuBootstrap`/`MatchBootstrap` flow stable.
- **Relevant files:** `MainMenu.cs`, `LANMultiplayerMenu.cs`, `MainMenuBootstrap.cs`, `AppSettings.cs`, `game/Packages/manifest.json` (uGUI/Cinemachine if unused).
- **Relevant agent skills:** `router`, `unity-csharp-scripting`, `unity-build-size`.
- **Implementation approach:** Confirm no scene references via repo scan/test; delete or refactor to use `lanhost`/`lanclient`; migrate any wanted hero/mode/duration controls to active menu; remove unused packages if verified.
- **Acceptance criteria:** No stale role strings or dead scripts; menu tests pass; build size/import time not worse.
- **Test requirements:** Menu PlayMode test, full asset reference scan, compile check.
- **Performance risks:** None; slight build/import size reduction.

---

## P2-2 — Settings, accessibility, controller/rebinding, localization prep
- **Status:** **PARTIAL - settings/accessibility slice DONE and test-verified (2027-01-02); remaining P2-2 scope UNVERIFIED/not started.** Implemented: `AppSettings` persisted audio (master/music/SFX), aim sensitivity (0.4-2.5x), touch button scale (0.75-1.35) and opacity (0.4-1.0), left-handed layout, Show FPS and Keep Screen Awake with clamping, reload, defaults/reset and sleep policy; `ProceduralSfx` applies master x category gain to loops and one-shots; `TouchControls` applies scale, opacity, mirroring and sensitivity, and mirrors the stick input zone; `MainMenuBootstrap` now has one SETTINGS hub (Graphics / Controls with live touch preview + bindings table / Audio with TEST SOUND / In-Match with Show FPS, Keep Awake, Restore) reachable from the gear and nav tile; offline pause menu has SETTINGS (graphics, sensitivity, touch layout, Show FPS); mouse look uses sensitivity in offline and LAN sessions; offline and LAN HUDs draw the optional FPS counter. Tests: EditMode **47/47** (`AppSettingsTests.cs` added), PlayMode **26 passed / 0 failed / 3 skipped** (`TouchSettingsPlayModeTests.cs` added for mirroring, scaling, drag sensitivity and stick zone), core **437/437**; signed APK/AAB rebuilt (see `VALIDATION_REPORT.md`). Remaining P2-2 scope NOT done: controller support/glyph switching and rebindable actions, invert-look toggle, colorblind/contrast/text-size accessibility, safe-area insets, localization string extraction, and Show Ping (deferred: no RTT measurement exists in LAN/Fusion code; no fake ping added). **VERIFIED on device (2027-01-02, ZTE Z2352N, Android 13/2400x1080, final signed APK):** Settings hub all 4 categories and live touch preview mirroring, pause SETTINGS live apply, persistence across force-stop/relaunch, Restore Defaults, Show FPS toggle/offline counter (19-27 FPS readings), Keep Screen Awake `KEEP_SCREEN_ON` window flag off/on, touch look drag and right-handed/left-handed stick zones; evidence in `VALIDATION_REPORT.md` section 2.8. **UNVERIFIED:** audible volume/TEST SOUND output, subjective touch feel/precision under sensitivity/scale, on-device LAN/Fusion FPS overlay, controller check, Keep Awake over a real screen-timeout interval.

- **Objective:** Ship player-facing settings (graphics/audio/sensitivity/HUD scale/invert look), controller support/rebinding, safe-area/accessibility (contrast, colorblind, text size), localization-ready strings.
- **Priority:** P2 (post-release polish unless accessibility issues block store review).
- **Dependencies:** P0-2/5, P1-2/4; `AppSettings`, `TouchControls`, `input-systems` skill.
- **Relevant files:** `AppSettings.cs`, `TouchControls.cs`, `MainMenuBootstrap.cs`, `MatchBootstrap.cs`, `FusionMatchSession.cs`.
- **Relevant agent skills:** `router`, `input-systems`, `unity-input-system`, `game-ui-ux`, `game-feel`.
- **Implementation approach:** Centralize input actions/rebinding with deadzones/buffering in core-friendly mapping; persist settings; UI scale/opacity; controller glyphs; extract user-facing strings later.
- **Acceptance criteria:** Settings persist; controller and touch work without conflicts; accessible contrast/scaling; no regression to desktop keyboard/mouse.
- **Test requirements:** PlayMode input mapping tests; device/controller manual check; screenshot checks.
- **Performance risks:** Input polling allocation/GC; keep cached bindings.

---

## P2-3 — LAN dedicated/headless reuse and advanced networking

- **Objective:** Evaluate headless LAN server role and transport extraction for reuse; add encryption/auth token, host migration/reconnect, optional UDP-lite reliability for poor Wi-Fi; keep zero-cost for LAN.
- **Priority:** P2 (beyond first release unless LAN issues require).
- **Dependencies:** P0-4, P0-5, protocol versioning; core transport abstractions.
- **Relevant files:** `FusionMatchSession.cs`, `LanTransport.cs`, core `Networking/LanProtocol.cs`, `Replication/*`, `tools` headless host.
- **Relevant agent skills:** `router`, `physics-tuning`, `performance-optimization`, `unity-csharp-scripting`.
- **Implementation approach:** Extract host session loop from Unity view; add `lanServer` role for batch/dedicated? Add encrypted handshake/token and protocol version negotiation; tests for incompatibility.
- **Acceptance criteria:** Headless host can serve clients; version mismatch shows clear error; reconnect restores session safely; no dependency on Photon for LAN path.
- **Test requirements:** Headless multi-process tests; fuzz/protocol mismatch tests; long soak.
- **Performance risks:** Extra crypto/reliability overhead on mobile; design tunable for local LAN.

---

## Sequencing recommendation

1. **DONE:** Unity licensing restored; P0-1/P0-2 PlayMode tests and full EditMode/PlayMode suites pass.
2. Execute **P0-3** device hotspot validation with the new P0-2 touch HUD on real phones, fixing issues found.
3. ~~Implement **P0-4** prediction/interpolation with deterministic core tests~~ (**done and loopback-verified; device 2-phone comparison UNVERIFIED**), then **P0-5** network UX, **P1-4** visual parity, **P1-2** measured performance, **P1-1** Android packaging.
4. Parallelize P1-3 test expansion and P1-5 bot improvements with core-only .NET tests.
5. Defer P2 items until Release 1 quality gates pass.
