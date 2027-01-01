# Chaos Doom — Post-MVP Audit

**Date:** 2026-12-31  
**Repo baseline:** `main` at `e22b9e8` (clean before the post-MVP pass); findings updated after P0-1, P0-2, P0-4 and P0-5 work (base commit `0ff953b`; P0-5 verified on 2027-01-01).
**Audit scope:** Unity 6 mobile hero shooter in `game/`, engine-independent rules in `packages/com.chaosdoom.core/`, headless .NET tests/tools, Android/WebGL build pipeline, LAN/online networking, visuals, audio, UI and release readiness for an offline-bot + hotspot-LAN Android release.

**Evidence convention**
- **VERIFIED** — directly observed in source, files on disk, test output, or build logs in this repository.
- **UNVERIFIED** — not demonstrated by an available test, build, or device run; must not be treated as passed.
- **ASSUMPTION** — reasonable inference that still needs confirmation.

---

## 1. Executive summary

Chaos Doom is a working prototype with a substantial engine-independent gameplay core, a complete offline match loop with bots, a front-end menu, good-looking single-map art (Riftyard), procedural/imported audio, an Android APK build artifact, a WebGL build artifact, and an existing direct-TCP LAN mode for hotspot play.

It is **not yet a polished Android release**:

1. **VERIFIED in Unity PlayMode; physical phone UNVERIFIED — Android LAN input/HUD gap addressed in code:** networked matches previously read keyboard/mouse only. The follow-up pass wires `TouchControls` into `FusionMatchSession` (movement, drag-look, fire, jump, jetpack, reload, swap, melee, grenade, air slam, abilities, ultimate), adds a scaled mobile HUD with health/shield/fuel/ammo/score/status/LEAVE MATCH, and suppresses the offline bootstrap's duplicate touch loop while networked. `NetworkSession_CreatesTouchControlsAndMapsTouchToInput` passes in Unity; physical-phone touch/HUD validation remains **UNVERIFIED**.
2. **VERIFIED (source audit) — Networked match lifecycle defect:** a networked match's `FusionMatchSession` lives on a separate root GameObject. Returning to the menu previously destroyed only `MatchBootstrap`, leaving the session alive. This audit pass adds explicit teardown (`FusionMatchSession.Shutdown`, `NetworkBoot.StopNetworked`, `MatchBootstrap.ExitToMenu`/`OnDestroy` cleanup) and a `LEAVE MATCH` button on the network HUD.
3. **VERIFIED (core + Unity PlayMode loopback) - Client-side prediction/reconciliation and remote interpolation added (P0-4):** LAN clients now send sequenced inputs, predict local movement immediately with the shared deterministic core movement step, reconcile against acknowledged 20 Hz snapshots with bounded decaying visual offset (hard snap on large error/death/respawn), and interpolate remote combatants between snapshots with a 4-sample buffer and capped extrapolation. Host remains authoritative and validates input sequence numbers (stale/duplicate/out-of-order/wrong-combatant/sequence-0 rejected); protocol v4 (v3 introduced sequenced inputs/acks) carries acks, snapshots v5 carry velocity/jetpack timers. Verified by 11 new core tests, 437/437 core suite after P0-5, and a PlayMode loopback test with injected latency/jitter/reordering. Physical 2-phone comparison/feel remains **UNVERIFIED** (no usable hardware). Fresh Android APK and Windows standalone were rebuilt after P0-5 on 2027-01-01; WebGL artifacts remain pre-P0-4/5.
4. **VERIFIED (loopback + fresh desktop LAN) - LAN runtime tested beyond loopback; Android hotspot remains UNVERIFIED:** Unity PlayMode covers loopback replication, UDP discovery request/response, 16-player FFA soak (15 remotes, disconnect->bot takeover, rejoin slot reclaim), 16-player soak, and session teardown/rehost. A fresh Windows standalone (built after P0-5) was run as two separate processes on 2027-01-01: host+client joined with protocol v4 (`127.0.0.1:47870`; host `players 2`, client 2 keyframes/99 deltas, 0 rejected), host kill produced client `CONNECTION LOST`, and invalid/refused/unreachable/busy-port failure logs matched the expected classified failures. Earlier (pre-P0-4) desktop run also verified UDP broadcast discovery and non-loopback Wi-Fi IP join (`192.168.8.148`). Android hotspot behavior, Android multicast lock, phone firewall, and Android 16-player load remain **UNVERIFIED** (attached device was `unauthorized`; no emulator/AVD).
5. **VERIFIED — Networked views are primitive placeholders:** offline matches instantiate rigged hero prefabs; `FusionMatchSession` builds capsule/cylinder/cube stand-ins. Visual identity is inconsistent between offline and LAN play.
6. **VERIFIED — Legacy menu code is stale:** `MainMenu.cs` and `LANMultiplayerMenu.cs` exist but are not referenced by any scene/prefab; `LANMultiplayerMenu` launches roles `"host"`/`"client"` (Fusion online) rather than `"lanhost"`/`"lanclient"` (direct LAN). The active menu is `MainMenuBootstrap.cs`.
7. **VERIFIED - P0-5 networked flow / failure UX / rematch implemented and loopback-tested:** engine-independent `NetworkSessionFlow` plus protocol v4 lifecycle messages (`SessionRejected`, `HostClosing`, `MatchRestart`, `RematchRequest`) drive a host LAN lobby overlay (share address/instructions, START MATCH/LEAVE), connecting/join timeout overlay, failure/disconnect overlay (title/detail/hint, editable client host, RETRY/LEAVE TO LOBBY), graceful host-close and full-session rejection, and match-over results with rematch/leave. Leaving after failure persists the failure/host so the LAN page reopens with context; retry disposes the old socket before reconnecting; rematch creates a fresh simulation for host and clients. Core tests **437/437**, Unity EditMode **42/42**, PlayMode **22 passed / 0 failed / 3 skipped** (25 total; 3 pre-existing explicit Fusion cloud skips) on 2027-01-01. Fresh Android APK (111,936,177 bytes, 2027-01-01 09:03) and Windows standalone builds succeeded; fresh desktop two-process LAN verified protocol v4 replication + classified failure logs (host kill -> connection lost; invalid/refused/unreachable/busy port). **UNVERIFIED:** physical two-phone failure matrix, on-device install/run/overlay/touch layout (attached device `320545251032` stayed `unauthorized`).

---

## 2. Repository and architecture inventory

### 2.1 Project layout (VERIFIED)

| Area | Location | Notes |
|---|---|---|
| Unity project | `game/` | Unity `6000.6.12f1` |
| Engine-independent core (UPM) | `packages/com.chaosdoom.core/` | `noEngineReferences: true`; compiled again by `src/ChaosDoom.Core` for .NET tests |
| Core tests | `tests/ChaosDoom.Core.Tests/` | .NET 10 test project; **437 passed, 0 failed, 0 skipped** on 2027-01-01 (after P0-5) |
| Headless tools | `tools/MatchSim`, `tools/BalanceReport`, `tools/audio`, `tools/android` | bots, balance report, procedural SFX pack, Android setup script |
| Unity runtime scripts | `game/Assets/_Project/Scripts/Runtime/` | `MatchBootstrap.cs` (4,154 lines), `MainMenuBootstrap.cs` (2,250), `TouchControls.cs` (591), `ProceduralSfx.cs` (660), `AppSettings.cs` |
| Unity networking | `game/Assets/_Project/Scripts/Networking/` | `FusionMatchSession.cs`, `LanTransport.cs`, `FusionNetworkBootstrap.cs`; core `NetworkSessionFlow.cs` owns session state/messaging |
| Unity tests | `game/Assets/_Project/Tests/EditMode`, `PlayMode` | 9 EditMode files, 3 PlayMode files |
| Art source/generators | `game/ArtSource/` | Blender/Python hero and weapon generators, Riftyard exports/renders |
| Content catalogs | `game/Assets/_Project/Data/*.json` | heroes, weapons, abilities, modes, ranks, network, maps |
| Published builds | `docs/play/`, `game/Builds/Android/ChaosDoom.apk`, `game/Builds/Windows/` | Android APK and Windows standalone rebuilt 2027-01-01 after P0-5; WebGL `docs/play/` remains the 2026-12-31 offline-only build (predates P0-4/P0-5) |
| Design bible | `docs/01_*` … `docs/10_*` | Original MVP design documents |

### 2.2 Separation of concerns (VERIFIED)

- `ChaosDoom.Core` owns simulation, combat math, movement (`CombatantMovement` shared step used by both host simulation and client prediction), abilities, status effects, modes, replication codecs, validation, prediction/reconciliation (`Prediction.ClientPrediction`, `Prediction.RemoteInterpolationBuffer`), economy/progression, matchmaking, LAN protocol codec, and `SimpleBot`. It has no Unity dependency.
- `ChaosDoom.Runtime` owns Unity bootstrap, rendering/views, HUD, touch controls, procedural SFX, menu, saved settings. It references `ChaosDoom.Core`, `ChaosDoom.Data`, `PlayFab`.
- `ChaosDoom.Networking` references `ChaosDoom.Core`, `ChaosDoom.Runtime`, `Fusion.Unity`. It is excluded from WebGL.
- Handoff between runtime and networking is a delegate-based bridge in `NetworkBoot` (`StartNetworked`; this pass adds `StopNetworked`), so `ChaosDoom.Runtime` never references Fusion.
- `NetworkBoot.StartNetworked` is registered at runtime by `FusionNetworkBootstrap` via `[RuntimeInitializeOnLoadMethod]` (`BeforeSceneLoad` after the verification-pass fix, so command-line/`network.json` auto-start sees the delegates). On WebGL it is never registered, so the game falls back to offline play.
- `LanTransport` (Unity C#) uses TCP 47800 and UDP discovery 47801; core `LanDiscoveryProtocol`/`LanFrameBuffer` define framing and discovery payloads and are unit-tested under .NET.

### 2.3 Content and scene state (VERIFIED)

- Active screens are code-generated in `MainMenuBootstrap` (IMGUI) and `MatchBootstrap`; there is no authored scene content beyond boot scaffolding.
- `MainMenu.cs` (uGUI) and `LANMultiplayerMenu.cs` are legacy components with no scene/prefab references.
- Riftyard is the single arena: 853 blockout renderers, 22 imported object models with baked prefabs/materials, a custom skybox shader, Standard materials with albedo/normal/mask/emission maps.
- 10 heroes in catalog; 4 rigged hero prefabs exist (`Rook`, `Kestrel`, `Wisp`, `Lumen`); other heroes use generated/fallback visuals.
- 47 FBX (64.2 MB), 6 GLB (2.3 MB), 135 PNG (60.5 MB), 81 JPG (25.9 MB), 29 WAV (1.7 MB), 3 OGG (0.7 MB), 37 prefabs, 1 custom project shader.
- Graphics presets Low/Medium/High exist and are covered by 4 EditMode tests.

---

## 3. Verification evidence (VERIFIED artifacts vs gaps)

### 3.1 Tests run in this audit pass

| Check | Result | Evidence |
|---|---|---|
| `dotnet test tests/ChaosDoom.Core.Tests --no-restore -v q` | **437 passed, 0 failed, 0 skipped** | Run 2027-01-01 after P0-5 (was 396 after P0-4; new `NetworkSessionFlowTests`, protocol v4 lifecycle tests, hardened address parser tests) |
| Roslyn compile check of `Scripts/Runtime`, `Scripts/Data`, `Scripts/Networking` plus `Tests/PlayMode` | **Build succeeded, 0 errors, 0 warnings after P0-4** | Temporary external check project referencing fresh core Debug DLL. P0-5 scripts/tests compile and run in Unity Editor (EditMode 42/42, PlayMode 22 passed/3 skipped); no separate Roslyn re-run after P0-5. |
| Unity EditMode test run | **42 passed, 0 failed, 0 skipped** | `game/unity-editmode-p05-final.xml` (re-run after P0-5, 2027-01-01) |
| Unity PlayMode test run (after P0-5) | **22 passed, 0 failed, 3 skipped** (25 total) | `game/unity-playmode-p05-final.xml` (2027-01-01); 3 skips are pre-existing `[Explicit]` Fusion cloud tests |
| New P0-1 teardown tests + P0-2 touch-input test | **All passed in Unity PlayMode** | Existing `LanLoopbackPlayModeTests` teardown/touch cases still pass after P0-5 |
| New P0-4 prediction/reconciliation/interpolation loopback test | **Passed in Unity PlayMode** | Still passes in the 25-test PlayMode run after protocol v4 |
| New discovery + 16-player FFA soak tests | **Both passed in Unity PlayMode** | Still pass after P0-5; 16-player soak 3.5 s with 0 rejected inputs, disconnect+bot takeover, rejoin reclaimed slot |
| Android APK rebuild + manifest check | **Fresh build succeeded 2027-01-01; on-device install/run UNVERIFIED** | First attempt failed on stale `game/.utmp/RelWithDebInfo` CMake cache; cleared cache, `BuildAndroid` succeeded (`unity-android-p05b.log`), `game/Builds/Android/ChaosDoom.apk` 111,936,177 bytes (2027-01-01 09:03:56). `aapt2`: package `com.chaosdoom.game`, versionCode 1, versionName 0.1.0, minSdk 26, targetSdk 36, `arm64-v8a`, four LAN permissions present. Device `320545251032` stayed `unauthorized`; no install/run. |
| WebGL rebuild + browser smoke | **Build succeeded 2026-12-31; not rebuilt after P0-5** | `docs/play` artifact predates P0-4/P0-5; WebGL is offline-only and excludes `ChaosDoom.Networking`. Headless Chrome smoke test passed for that artifact. |
| Windows standalone rebuild + two-process LAN | **Fresh P0-5 build + protocol v4 run verified 2027-01-01** | `BuildWindows` succeeded (`unity-windows-p05.log`, 272 MB, fresh Core 202,240 B / Networking 84,480 B DLLs). Two processes: host `players 2`, 8 snapshots, 9 packets, 11 inputs, 0 rejected; client 150 ticks, 2 keyframes, 99 deltas, ack 149, pred 1p 49r 2s, 0 rejected; host kill -> client `CONNECTION LOST`; invalid (`999.1.1.1:47850`, `host:47850:extra`), refused (`127.0.0.1:47849`), unreachable (`10.255.255.1:47850`) and busy port (`47860`) logged expected classified failures. Earlier pre-P0-4 run verified UDP broadcast discovery + non-loopback Wi-Fi IP join. |
| Offline `MainMenu_StartsSoloMatchPausesAndReturnsToMenu` | **Failed first run, fixed, then passed** | P0-1 made `ExitToMenu` public; test's `BindingFlags.NonPublic` lookup returned null. Test now calls `match.ExitToMenu()` directly. |
| New P0-5 failure/recovery/rematch PlayMode tests | **All 6 passed in Unity PlayMode** | `LanClient_InvalidAddressFailsWithRecoverableStateAndRetryJoins`, `LanClient_RefusedHostShowsRecoveryAndRetryConnects`, `LanClient_HostCloseNotifiesClientAndRetryReconnects`, `LanClient_FullSessionRejectionShowsSessionFullWithoutStayingConnected`, `LanHost_BusyPortFailsThenRetryRecovers`, `LanRematch_HostAndClientRestartFreshMatchWithNewSeed` |

### 3.2 Earlier Unity results present in workspace (superseded by §3.1 runs)

- `unity-editmode.xml` (2026-12-28): **40 passed, 0 failed, 0 skipped**.
- `unity-playmode.xml` (2026-12-28): **9 passed, 0 failed, 3 skipped** — the 3 skipped cases are Fusion cloud `[Explicit]` tests requiring internet + Fusion App ID.
  - Passed: LAN loopback (snapshots + inputs), bootstrap 8 combatants/ticks, every hero kit, human views/weapons, Kestrel/Wisp/Lumen/Rook rig swaps, pit ramps/crane/close camera, main menu solo match/pause/return, touch controls expose swap/melee.
- `unity-android-build.log` (2026-12-28): `Build Finished, Result: Success`; APK exists at `game/Builds/Android/ChaosDoom.apk` (111,879,553 bytes, timestamp 2026-12-30 10:31).
- `unity-webgl-build.log` (2026-12-28): `Build Finished, Result: Success`; `docs/play` exists (17 files, ~62.2 MB on disk; build log reported 46 MB at build time).
- Old test logs `unity-tests.xml`, `unity-e2e-test.xml`, `unity-session-test.xml`, `unity-fusion-test.xml` exist from 2026-12-09/11 and are **not** current validation.

### 3.3 Android manifest/build facts (VERIFIED from generated merged manifest)

- Package `com.chaosdoom.game`, versionName `0.1.0`, versionCode `1`.
- minSdk `26`, targetSdk `36`, ARM64 only (build script sets `AndroidArchitecture.ARM64`, IL2CPP).
- Merged manifest contains `INTERNET`, `ACCESS_NETWORK_STATE`, plus `ACCESS_WIFI_STATE` and `CHANGE_WIFI_MULTICAST_STATE` injected by `AndroidLanManifest`.
- Build script output: APK `game/Builds/Android/ChaosDoom.apk`; `EditorUserBuildSettings.buildAppBundle = false`.
- Fresh APK (2027-01-01 09:03:56, 111,936,177 bytes) inspected with `aapt2 dump badging/permissions`: package `com.chaosdoom.game`, versionCode 1, versionName 0.1.0, minSdk 26, targetSdk 36, `arm64-v8a`, and `ACCESS_WIFI_STATE`, `CHANGE_WIFI_MULTICAST_STATE`, `INTERNET`, `ACCESS_NETWORK_STATE` confirmed present. A previous 2026-12-31 09:11 APK (111,882,633 bytes) predated P0-4/P0-5. No Android device (attached `320545251032` was `unauthorized`) or emulator was available to install/run the fresh APK.

---

## 4. Defect and gap register

Severity: **P0** blocks a usable Android/LAN release; **P1** important before release or causes visible quality/performance risk; **P2** cleanup/roadmap.

| ID | Severity | Finding | Evidence | Status |
|---|---|---|---|---|
| A-01 | P0 | Networked LAN/online match had no touch controls; Android phone players could not move/aim/fire without keyboard/mouse | `FusionMatchSession` now owns a `TouchControls` for non-dedicated sessions, merges its movement/look/buttons into `InputCommand`, scales the network HUD and draws touch controls only while connected and in-match | **Fixed in code (P0-2); Unity PlayMode visibility test passed**; physical-device touch/HUD **UNVERIFIED** |
| A-02 | P0 | Networked session leaked after returning to menu / destroyed match; next launch reused stale session | `FusionNetworkBootstrap` creates separate root GO; old `MatchBootstrap.ExitToMenu` only destroyed its own GO; `NetworkBoot.StartNetworked` returns true if any session exists | **Fixed and verified** — 3 teardown tests pass in Unity PlayMode |
| A-03 | P0 | No LAN client prediction/reconciliation; clients wait for snapshot round trip and render at 20 Hz | `ClientPrediction` replays unacked inputs using shared `CombatantMovement.Step`; sequence+ack in `MatchProtocol` (v3, now v4); snapshot v5 velocity/jetpack timer; `RemoteInterpolationBuffer` per remote combatant; `FusionMatchSession` prediction/reconciliation/render clock wiring; host rejects stale/duplicate/out-of-order/wrong-combatant inputs | **Fixed and verified in core + Unity PlayMode loopback** (437/437 core after P0-5, prediction PlayMode test passes with injected latency/jitter/reorder); physical 2-phone comparison **UNVERIFIED** |
| A-04 | P0 | Real Android hotspot LAN not validated (discovery, permissions, multi-device, 16 players, disconnect/reconnect) | Fresh P0-5 Windows standalone two-process LAN over loopback + earlier non-loopback Wi-Fi IP `192.168.8.148` with UDP broadcast discovery + manual IP passed; PlayMode has discovery probe and 16-player FFA soak/disconnect/rejoin passing; fresh Android APK (2027-01-01) has LAN permissions/layout verified via `aapt2`. No device artifacts; multicast lock is `#if UNITY_ANDROID && !UNITY_EDITOR` and untested on hardware | **Partially verified (desktop/loopback); Android hotspot UNVERIFIED** - roadmap P0-3 |
| A-05 | P1 | Networked mode visuals diverge from offline (primitive capsule/cylinder/cube views vs rigged hero prefabs; no offline HUD/touch feedback) | `FusionMatchSession.SyncViews` uses `CreatePrimitive`; offline `MatchBootstrap` instantiates `Rook_Rigged` etc. | **Open** — roadmap P1-4 |
| A-06 | P1 | Networked match lacked designed match flow/failure recovery/rematch/lobby | P0-5 adds host lobby/share overlay, connecting timeout overlay, failure/disconnect overlay with retry + editable host, match-over results with rematch/leave, failure persistence to LAN menu | **Fixed in code; verified in core + Unity PlayMode loopback**; physical-device visual/layout check **UNVERIFIED** |
| A-07 | P1 | Legacy `MainMenu`/`LANMultiplayerMenu` stale and wrong for direct LAN | `LANMultiplayerMenu.Launch` uses `"host"`/`"client"`; only referenced by `MainMenu.cs`; no scene/prefab references | **Open** — roadmap P2-1 (delete or migrate) |
| A-08 | P1 | LAN host/client failure modes not surfaced to menu flow | `NetworkSessionFlow` + overlay catches invalid address/refused/timeout/unreachable/host-start/full-session/host-closed/lost; explicit LAN launch aborts to LAN page with failure on missing adapter instead of offline fallback; PlayMode tests cover each failure path; fresh Windows desktop logs confirmed classified invalid/refused/unreachable/busy-port failure messages and connection-lost on host kill | **Fixed and verified in PlayMode loopback + fresh desktop failure logs**; two-phone failure matrix remains **UNVERIFIED** |
| A-09 | P1 | Android APK is large (~111.9 MB / 106.7 MiB) and unminified; build uses no AAB, `AndroidMinifyRelease: 0`; no device startup/frame-time benchmark | `ProjectSettings.asset`, `BuildScript.cs`, fresh APK 111,936,177 bytes (2027-01-01); no profiler artifacts | **UNVERIFIED/Open** - roadmap P1-1 |
| A-10 | P1 | Visual/performance risk: dense arena (853 renderers + 22 imported models) with 4 lights, shadows, no documented LOD/occlusion pass or frame-time budget measurement; UI/VFX often allocate at runtime | `RiftyardArt.CreateLighting`, `MatchBootstrap` runtime primitive creation, no profiler evidence | **UNVERIFIED/Open** — roadmap P1-2 |
| A-11 | P1 | Online Fusion is not release-ready: only explicit cloud tests; no PlayFab/menu integration for matchmaking; LAN uses TCP/plaintext trust model | `FusionConnectionPlayModeTests` all `[Explicit]`; `PlayFabSession` is background login; no auth/matchmaking UI flow | **UNVERIFIED/Open** — roadmap P1-6 |
| A-12 | P2 | Test gap for menu/failure paths and real 2-device LAN | P0-5 adds 6 PlayMode failure/recovery/rematch tests + `NetworkSessionFlowTests` + protocol v4/address parser tests; total core 437, PlayMode 22 pass / 3 skipped | **Partially addressed** - physical two-phone failure matrix remains **UNVERIFIED** |
| A-13 | P2 | Build log reports Android size as "1067/1136 MB" while the actual APK is 111.9 MB; minor reporting inconsistency | `unity-android-build.log` line vs file size | **Open** — low priority |
| A-14 | P2 | Static `AppFlow`/`MatchLaunchSettings` state and PlayerPrefs are shared across menus/tests; tests must restore quality/settings | `MatchBootstrapPlayModeTests` manually captures/restores quality; not a release blocker | **Open** — test hygiene |
| A-15 | P1 | Standalone command-line/`network.json` LAN auto-start fell back to offline because `FusionNetworkBootstrap.Register` ran `AfterSceneLoad` after `MatchBootstrap.Boot` had already checked `NetworkBoot.StartNetworked` | Windows player log: `A networked mode was requested but the Fusion adapter is not loaded`; discovered by two-process LAN run | **Fixed and verified** — attribute changed to `BeforeSceneLoad`; rebuilt Windows build connected host+client over LAN IP |

---

## 5. Current networking architecture summary (VERIFIED, detail in `LAN_NETWORKING_ARCHITECTURE.md`)

- Two transports behind one session class:
  1. **Fusion 2.1 host/server/client** for online/cloud host mode (needs Photon cloud + App ID; WebGL excluded; cloud tests explicit).
  2. **Direct LAN** (`lanhost`/`lanclient`) over TCP 47800 with length-prefixed `MatchProtocol` (v4, kinds 1-10 including `SessionRejected`/`HostClosing`/`MatchRestart`/`RematchRequest`) frames; UDP broadcast discovery on 47801; host runs authoritative `MatchSimulation`; clients send sequenced `InputCommand`s and receive `Welcome` (with hero id)/keyframes/deltas (with acknowledged input sequence); host lobby/share overlay, retry/leave failure recovery, graceful host close, full-session rejection and fresh-seed rematch are wired through `NetworkSessionFlow`. Host assigns combatant slots (8 TDM, 16 FFA, peer IDs 1..15 plus host).
- Host is local player + authority. Remote inputs are validated for `CombatantId` ownership and monotonic sequence numbers; server validates movement/cooldowns via core `ServerValidation`; snapshots (v5, with velocity + jetpack thrust timer) broadcast at 20 Hz, keyframe every 3 s; client requests keyframe when receiver needs one.
- Client prediction: `ClientPrediction` (core) replays unacknowledged inputs from the latest server snapshot using the shared deterministic movement step; small corrections render as a decaying offset (max 1 m), large/death/respawn changes hard-snap; `RemoteInterpolationBuffer` (core) interpolates remote combatants between snapshots with capped extrapolation and teleport snap. Full design in `LAN_NETWORKING_ARCHITECTURE.md`.
- Disconnects: host removes peer mapping/input sequence state and lets a bot take over the combatant; client enters `Disconnected` with retry/leave recovery UI; host graceful close sends `HostClosing`; full sessions receive framed `SessionRejected(SessionFull)`. No host migration or reconnect-to-live-match.
- Note: `MatchProtocol` v4 and snapshot v5 are incompatible with earlier app builds (no upgrade handshake; wrong-version packets fail with `ProtocolMismatch`); all LAN peers must run the same build.
- Discovery: host replies on UDP 47801; menu lists discovered hosts and supports manual IP/host:port; Android holds a `WifiManager.MulticastLock`.
- Known limitations: no encryption/authentication (LAN trust model), no internet requirement for LAN, TCP head-of-line blocking under packet loss, no bandwidth cap/rate limit beyond validation, no player name/team selection UI, max 16 total including host.

---

## 6. What is genuinely playable today (VERIFIED by code/tests, device play UNVERIFIED)

- Offline TDM 4v4 or FFA with bots, 60–600 s duration, two weapons per hero, abilities, jetpack, rift fist, grenades, air slam, pickups, score sheet, pause/resume/restart, touch or keyboard/mouse controls, graphics presets, procedural/imported audio, Riftyard arena.
- Offline solo flow via main menu (Play), hero/mode/duration selections persisted in PlayerPrefs.
- Hotspot LAN host/join flow exists in `MainMenuBootstrap` with discovery list and manual IP fallback. Networked matches now have touch controls, an interim mobile HUD, host lobby/share overlay, connecting/timeout overlay, failure/disconnect recovery with retry/editable host, graceful host close, full-session rejection, match-over results and rematch/leave (P0-2/P0-5). Phone/device play remains **UNVERIFIED**.
- LAN tests pass in Unity (re-run 2027-01-01 after P0-5): `LanLoopbackPlayModeTests` 14/14 passed, PlayMode total 22 passed / 0 failed / 3 skipped (25 total; 3 explicit cloud skips), including discovery, 16-player soak/disconnect/rejoin, prediction/reconciliation/interpolation under injected latency/jitter/reorder, and 6 P0-5 failure/recovery/rematch tests.
- Still unverified: physical Android device play (offline and touch/HUD), two-phone hotspot LAN, Android 16-player load/firewall/multicast lock, on-device performance/thermal/memory, iOS build/test, store-ready signing/AAB flow.

---

## 7. Recommended immediate sequence

1. **P0-1 / P0-2 (done and Unity-tested):** network teardown/return-to-menu and networked touch controls + mobile HUD; EditMode 42/42 and PlayMode 15 pass / 3 explicit skips; build/runtime verification pass done (Android/WebGL/Windows rebuilds, two-process LAN discovery + manual IP, 16-player loopback soak). Remaining unverified items need physical hardware.
2. **P0-3:** two-phone Android hotspot validation (discovery, manual IP, 16 players, background/foreground, thermal) — requires physical Android devices; the automated desktop/loopback coverage is in place.
3. **P0-4 (done and loopback-verified):** client prediction/reconciliation and remote interpolation implemented in core + `FusionMatchSession` with deterministic replay and PlayMode latency/jitter/reorder tests; physical 2-phone comparison remains **UNVERIFIED** pending hardware.
4. **P0-5 (done and loopback-verified):** host lobby, failure/disconnect recovery, retry, full-session/host-close handling, match-over results and rematch/leave; physical two-phone failure matrix remains **UNVERIFIED**. **P1-4:** replace placeholder primitive views with hero prefabs for all 10 heroes.
5. **P1-1 / P1-2:** Android build-size/minification/signing and measured performance pass before store submission; rebuild Android/WebGL/Windows artifacts from the current code and re-run device/two-process checks.

All assumptions and unverified items above must stay marked `UNVERIFIED` until device/CI evidence exists.
