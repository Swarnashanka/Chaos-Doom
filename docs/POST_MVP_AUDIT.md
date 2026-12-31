# Chaos Doom — Post-MVP Audit

**Date:** 2026-12-31  
**Repo baseline:** `main` at `e22b9e8` (clean before the post-MVP pass); findings updated after P0-1, P0-2 and P0-4 work (latest commit base `3efbd15`).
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
3. **VERIFIED (core + Unity PlayMode loopback) — Client-side prediction/reconciliation and remote interpolation added (P0-4):** LAN clients now send sequenced inputs, predict local movement immediately with the shared deterministic core movement step, reconcile against acknowledged 20 Hz snapshots with bounded decaying visual offset (hard snap on large error/death/respawn), and interpolate remote combatants between snapshots with a 4-sample buffer and capped extrapolation. Host remains authoritative and validates input sequence numbers (stale/duplicate/out-of-order/wrong-combatant/sequence-0 rejected); protocol v3 carries acks, snapshots v5 carry velocity/jetpack timers. Verified by 11 new core tests, 396/396 core suite, and a PlayMode loopback test with injected latency/jitter/reordering. Physical 2-phone comparison/feel remains **UNVERIFIED** (no hardware); Android/WebGL/Windows artifacts were not rebuilt after P0-4.
4. **VERIFIED (loopback + desktop LAN) — LAN runtime is now tested beyond loopback; Android hotspot remains UNVERIFIED:** Unity PlayMode now covers loopback replication, UDP discovery request/response, 16-player FFA soak (15 remotes, disconnect→bot takeover, rejoin slot reclaim), and session teardown/rehost. A rebuilt Windows standalone was also run as two separate processes over the machine's Wi-Fi LAN IP (`192.168.8.148`), including a UDP broadcast discovery probe. Android hotspot behavior, Android multicast lock, phone firewall behavior, and Android 16-player load remain **UNVERIFIED** (no device/emulator available).
5. **VERIFIED — Networked views are primitive placeholders:** offline matches instantiate rigged hero prefabs; `FusionMatchSession` builds capsule/cylinder/cube stand-ins. Visual identity is inconsistent between offline and LAN play.
6. **VERIFIED — Legacy menu code is stale:** `MainMenu.cs` and `LANMultiplayerMenu.cs` exist but are not referenced by any scene/prefab; `LANMultiplayerMenu` launches roles `"host"`/`"client"` (Fusion online) rather than `"lanhost"`/`"lanclient"` (direct LAN). The active menu is `MainMenuBootstrap.cs`.
7. **VERIFIED — Unity/core tests pass (latest after P0-4):** EditMode **42/42 passed**; PlayMode **16 passed, 0 failed, 3 skipped** (3 pre-existing `[Explicit]` Fusion cloud tests; 19 total), including discovery, 16-player soak, and the new latency/jitter/reorder prediction loopback test; core tests **396/396 passed**. Earlier verification pass rebuilt the Android APK, WebGL (`docs/play`), and Windows standalone successfully (WebGL booted to menu + offline match in headless Chrome; Windows passed a two-process LAN run) — those builds **predate P0-4** and were not rebuilt after it. Physical Android device/hotspot/touch/prediction feel and on-device performance remain **UNVERIFIED**.

---

## 2. Repository and architecture inventory

### 2.1 Project layout (VERIFIED)

| Area | Location | Notes |
|---|---|---|
| Unity project | `game/` | Unity `6000.6.12f1` |
| Engine-independent core (UPM) | `packages/com.chaosdoom.core/` | `noEngineReferences: true`; compiled again by `src/ChaosDoom.Core` for .NET tests |
| Core tests | `tests/ChaosDoom.Core.Tests/` | .NET 10 test project; **396 passed, 0 failed, 0 skipped** on 2026-12-31 (after P0-4) |
| Headless tools | `tools/MatchSim`, `tools/BalanceReport`, `tools/audio`, `tools/android` | bots, balance report, procedural SFX pack, Android setup script |
| Unity runtime scripts | `game/Assets/_Project/Scripts/Runtime/` | `MatchBootstrap.cs` (4,154 lines), `MainMenuBootstrap.cs` (2,250), `TouchControls.cs` (591), `ProceduralSfx.cs` (660), `AppSettings.cs` |
| Unity networking | `game/Assets/_Project/Scripts/Networking/` | `FusionMatchSession.cs` (~2,595 after P0-4 prediction wiring), `LanTransport.cs` (841), `FusionNetworkBootstrap.cs` |
| Unity tests | `game/Assets/_Project/Tests/EditMode`, `PlayMode` | 9 EditMode files, 3 PlayMode files |
| Art source/generators | `game/ArtSource/` | Blender/Python hero and weapon generators, Riftyard exports/renders |
| Content catalogs | `game/Assets/_Project/Data/*.json` | heroes, weapons, abilities, modes, ranks, network, maps |
| Published builds | `docs/play/`, `game/Builds/Android/ChaosDoom.apk` | WebGL player and Android APK rebuilt 2026-12-31 after P0-1/P0-2 + bootstrap fix |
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
| `dotnet test tests/ChaosDoom.Core.Tests/ChaosDoom.Core.Tests.csproj --no-restore` | **396 passed, 0 failed, 0 skipped** | Run 2026-12-31 after P0-4 in this environment (was 382 before P0-4; 11 new prediction/interpolation tests + protocol/snapshot/replay additions) |
| Roslyn compile check of `Scripts/Runtime`, `Scripts/Data`, `Scripts/Networking` plus `Tests/PlayMode` against Unity 6000.6.12f1/Fusion/PlayFab/NUnit reference DLLs | **Build succeeded, 0 errors, 0 warnings** | Re-run after P0-4 edits (temporary external check project, referencing the freshly built core Debug DLL; not a replacement for Unity compilation/import) |
| Unity EditMode test run | **42 passed, 0 failed, 0 skipped** | `game/unity-editmode-p04.xml` (re-run after P0-4) |
| Unity PlayMode test run (after P0-4) | **16 passed, 0 failed, 3 skipped** (19 total) | `game/unity-playmode-p04.xml`; 3 skips are pre-existing `[Explicit]` Fusion cloud tests |
| New P0-1 teardown tests + P0-2 touch-input test | **All 4 passed in Unity PlayMode** | `LanLoopbackPlayModeTests` now 8/8 passed |
| New P0-4 prediction/reconciliation/interpolation loopback test | **Passed in Unity PlayMode** | `LanClient_PredictsReconcilesAndInterpolatesUnderLatencyJitterReorder` (~1.5 s); injected 50 ms latency + jitter on both sides, host reorders some input packets; asserts local prediction moves before ack, replay on reconciliation, bounded smoothing, convergence to host after stop, stale reordered inputs rejected (>0 and < accepted), remote view motion between 20 Hz snapshots, keyframe+delta applied |
| New discovery + 16-player FFA soak tests | **Both passed in Unity PlayMode** | `LanHost_RepliesToDiscoveryProbeOnLoopback`; `LanFfa_SixteenPlayersSoakDisconnectAndRejoin` (3.01 s soak after P0-4: 96 host ticks, 152 frames, 61 snapshots, 915 packets, 206,790 bytes, 1440 remote inputs, 0 rejected; disconnect→bot, rejoin reclaimed slot) |
| Android APK rebuild + manifest check | **Build succeeded; permissions verified in APK** | Rebuilt 2026-12-31 09:11, 111,882,633 bytes; `aapt2` shows `INTERNET`, `ACCESS_NETWORK_STATE`, `ACCESS_WIFI_STATE`, `CHANGE_WIFI_MULTICAST_STATE`, `arm64-v8a`, targetSdk 36 |
| WebGL rebuild + browser smoke | **Build succeeded; menu + offline match loaded** | `docs/play` rebuilt; headless Chrome (Playwright) rendered menu, clicked PLAY, loaded Riftyard offline match; 0 page errors / failed requests |
| Windows standalone rebuild + two-process LAN | **Build succeeded; cross-process LAN run passed** | Host + client joined over Wi-Fi IP `192.168.8.148`; discovery UDP broadcast replied; host telemetry `players 2`, snapshots 401, packets 202; client keyframes 4 / deltas 197 |
| Offline `MainMenu_StartsSoloMatchPausesAndReturnsToMenu` | **Failed first run, fixed, then passed** | P0-1 made `ExitToMenu` public; test's `BindingFlags.NonPublic` lookup returned null. Test now calls `match.ExitToMenu()` directly. |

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
- Rebuilt APK (2026-12-31 09:11, 111,882,633 bytes) inspected with `aapt2 dump badging/permissions`: package/version/targetSdk 36/`arm64-v8a` and all four LAN permissions confirmed present in the APK. No Android device or emulator was available to install/run it (`adb devices` empty; no emulator/AVD installed; host virtualization flags off). **Note:** this APK, the WebGL output and the Windows standalone were built before P0-4 and were not rebuilt after the prediction/protocol-v3 changes.

---

## 4. Defect and gap register

Severity: **P0** blocks a usable Android/LAN release; **P1** important before release or causes visible quality/performance risk; **P2** cleanup/roadmap.

| ID | Severity | Finding | Evidence | Status |
|---|---|---|---|---|
| A-01 | P0 | Networked LAN/online match had no touch controls; Android phone players could not move/aim/fire without keyboard/mouse | `FusionMatchSession` now owns a `TouchControls` for non-dedicated sessions, merges its movement/look/buttons into `InputCommand`, scales the network HUD and draws touch controls only while connected and in-match | **Fixed in code (P0-2); Unity PlayMode visibility test passed**; physical-device touch/HUD **UNVERIFIED** |
| A-02 | P0 | Networked session leaked after returning to menu / destroyed match; next launch reused stale session | `FusionNetworkBootstrap` creates separate root GO; old `MatchBootstrap.ExitToMenu` only destroyed its own GO; `NetworkBoot.StartNetworked` returns true if any session exists | **Fixed and verified** — 3 teardown tests pass in Unity PlayMode |
| A-03 | P0 | No LAN client prediction/reconciliation; clients wait for snapshot round trip and render at 20 Hz | `ClientPrediction` replays unacked inputs using shared `CombatantMovement.Step`; sequence+ack in `MatchProtocol` v3; snapshot v5 velocity/jetpack timer; `RemoteInterpolationBuffer` per remote combatant; `FusionMatchSession` prediction/reconciliation/render clock wiring; host rejects stale/duplicate/out-of-order/wrong-combatant inputs | **Fixed and verified in core + Unity PlayMode loopback** (396/396 core, prediction PlayMode test passes with injected latency/jitter/reorder); physical 2-phone comparison **UNVERIFIED** |
| A-04 | P0 | Real Android hotspot LAN not validated (discovery, permissions, multi-device, 16 players, disconnect/reconnect) | Desktop two-process Windows LAN over Wi-Fi IP + UDP broadcast discovery+manual IP passed; PlayMode has discovery probe and 16-player FFA soak/disconnect/rejoin passing; Android APK permissions verified in APK. No device artifacts; multicast lock is `#if UNITY_ANDROID && !UNITY_EDITOR` and untested on hardware | **Partially verified (desktop/loopback); Android hotspot UNVERIFIED** — roadmap P0-3 |
| A-05 | P1 | Networked mode visuals diverge from offline (primitive capsule/cylinder/cube views vs rigged hero prefabs; no offline HUD/touch feedback) | `FusionMatchSession.SyncViews` uses `CreatePrimitive`; offline `MatchBootstrap` instantiates `Rook_Rigged` etc. | **Open** — roadmap P1-4 |
| A-06 | P1 | Networked match still lacks designed match flow: desktop debug panel, no pause, no rematch/match-over screen, no connection-failure recovery UI; touch devices now get a compact status/score HUD with LEAVE MATCH | `FusionMatchSession.OnGUI` (`DrawDebugPanel`/`DrawTouchHud`); `MatchBootstrap.OnGUI` returns early when `_networkSessionActive` | **Partially addressed** — roadmap P0-5 |
| A-07 | P1 | Legacy `MainMenu`/`LANMultiplayerMenu` stale and wrong for direct LAN | `LANMultiplayerMenu.Launch` uses `"host"`/`"client"`; only referenced by `MainMenu.cs`; no scene/prefab references | **Open** — roadmap P2-1 (delete or migrate) |
| A-08 | P1 | LAN host/client failure modes not surfaced to menu flow; `NetworkBoot.StartNetworked` returns true even if LAN client lacks host/transport failed | `FusionNetworkBootstrap.StartSession` always returns true after `Initialize`; `StartLanClient` can set error status | **Open** — roadmap P0-5 |
| A-09 | P1 | Android APK is large (~111.9 MB / 106.7 MiB) and unminified; build uses no AAB, `AndroidMinifyRelease: 0`; no device startup/frame-time benchmark | `ProjectSettings.asset`, `BuildScript.cs`, APK file size (rebuilt 111,882,633 bytes); no profiler artifacts | **UNVERIFIED/Open** — roadmap P1-1 |
| A-10 | P1 | Visual/performance risk: dense arena (853 renderers + 22 imported models) with 4 lights, shadows, no documented LOD/occlusion pass or frame-time budget measurement; UI/VFX often allocate at runtime | `RiftyardArt.CreateLighting`, `MatchBootstrap` runtime primitive creation, no profiler evidence | **UNVERIFIED/Open** — roadmap P1-2 |
| A-11 | P1 | Online Fusion is not release-ready: only explicit cloud tests; no PlayFab/menu integration for matchmaking; LAN uses TCP/plaintext trust model | `FusionConnectionPlayModeTests` all `[Explicit]`; `PlayFabSession` is background login; no auth/matchmaking UI flow | **UNVERIFIED/Open** — roadmap P1-6 |
| A-12 | P2 | Test gap: no Unity tests for menu role validation or launcher failure paths; LAN discovery UDP round-trip, 16-peer soak/disconnect/rejoin, and latency/jitter/reorder prediction loopback tests were added and pass in Unity | Existing tests listed §3.2; 3 teardown + 1 touch-input + 1 discovery + 1 16-player soak + 1 prediction/interpolation PlayMode tests added and passing; core prediction suite added | **Partially addressed** — menu/failure-path tests and real 2-device network tests remain |
| A-13 | P2 | Build log reports Android size as "1067/1136 MB" while the actual APK is 111.9 MB; minor reporting inconsistency | `unity-android-build.log` line vs file size | **Open** — low priority |
| A-14 | P2 | Static `AppFlow`/`MatchLaunchSettings` state and PlayerPrefs are shared across menus/tests; tests must restore quality/settings | `MatchBootstrapPlayModeTests` manually captures/restores quality; not a release blocker | **Open** — test hygiene |
| A-15 | P1 | Standalone command-line/`network.json` LAN auto-start fell back to offline because `FusionNetworkBootstrap.Register` ran `AfterSceneLoad` after `MatchBootstrap.Boot` had already checked `NetworkBoot.StartNetworked` | Windows player log: `A networked mode was requested but the Fusion adapter is not loaded`; discovered by two-process LAN run | **Fixed and verified** — attribute changed to `BeforeSceneLoad`; rebuilt Windows build connected host+client over LAN IP |

---

## 5. Current networking architecture summary (VERIFIED, detail in `LAN_NETWORKING_ARCHITECTURE.md`)

- Two transports behind one session class:
  1. **Fusion 2.1 host/server/client** for online/cloud host mode (needs Photon cloud + App ID; WebGL excluded; cloud tests explicit).
  2. **Direct LAN** (`lanhost`/`lanclient`) over TCP 47800 with length-prefixed `MatchProtocol` (v3) frames; UDP broadcast discovery on 47801; host runs authoritative `MatchSimulation`; clients send sequenced `InputCommand`s and receive `Welcome` (with hero id)/keyframes/deltas (with acknowledged input sequence); host assigns combatant slots (8 TDM, 16 FFA, peer IDs 1..15 plus host).
- Host is local player + authority. Remote inputs are validated for `CombatantId` ownership and monotonic sequence numbers; server validates movement/cooldowns via core `ServerValidation`; snapshots (v5, with velocity + jetpack thrust timer) broadcast at 20 Hz, keyframe every 3 s; client requests keyframe when receiver needs one.
- Client prediction: `ClientPrediction` (core) replays unacknowledged inputs from the latest server snapshot using the shared deterministic movement step; small corrections render as a decaying offset (max 1 m), large/death/respawn changes hard-snap; `RemoteInterpolationBuffer` (core) interpolates remote combatants between snapshots with capped extrapolation and teleport snap. Full design in `LAN_NETWORKING_ARCHITECTURE.md`.
- Disconnects: host removes peer mapping/input sequence state and lets a bot take over the combatant; client marks disconnected. No host migration or reconnect-to-match.
- Note: `MatchProtocol` v3 and snapshot v5 are incompatible with earlier app builds (no upgrade handshake); all LAN peers must run the same build.
- Discovery: host replies on UDP 47801; menu lists discovered hosts and supports manual IP/host:port; Android holds a `WifiManager.MulticastLock`.
- Known limitations: no encryption/authentication (LAN trust model), no internet requirement for LAN, TCP head-of-line blocking under packet loss, no bandwidth cap/rate limit beyond validation, no player name/team selection UI, max 16 total including host.

---

## 6. What is genuinely playable today (VERIFIED by code/tests, device play UNVERIFIED)

- Offline TDM 4v4 or FFA with bots, 60–600 s duration, two weapons per hero, abilities, jetpack, rift fist, grenades, air slam, pickups, score sheet, pause/resume/restart, touch or keyboard/mouse controls, graphics presets, procedural/imported audio, Riftyard arena.
- Offline solo flow via main menu (Play), hero/mode/duration selections persisted in PlayerPrefs.
- Hotspot LAN host/join flow exists in `MainMenuBootstrap` with discovery list and manual IP fallback. Networked matches now have touch controls and an interim mobile HUD in code (P0-2); phone/LAN device play remains **UNVERIFIED**.
- LAN tests pass in Unity (re-run 2026-12-31 after P0-4, `LanLoopbackPlayModeTests` 8/8 passed, including discovery, 16-player soak/disconnect/rejoin, and prediction/reconciliation/interpolation under injected latency/jitter/reordering). Desktop two-process Windows LAN over the real Wi-Fi interface also passed (manual IP + UDP broadcast discovery) on the pre-P0-4 build; WebGL (`docs/play`) boots to menu and loads the offline Riftyard match in headless Chrome; Android APK and Windows builds rebuild successfully (pre-P0-4 artifacts, not rebuilt after prediction changes).
- Still unverified: physical Android device play (offline and touch/HUD), two-phone hotspot LAN, Android 16-player load/firewall/multicast lock, on-device performance/thermal/memory, iOS build/test, store-ready signing/AAB flow.

---

## 7. Recommended immediate sequence

1. **P0-1 / P0-2 (done and Unity-tested):** network teardown/return-to-menu and networked touch controls + mobile HUD; EditMode 42/42 and PlayMode 15 pass / 3 explicit skips; build/runtime verification pass done (Android/WebGL/Windows rebuilds, two-process LAN discovery + manual IP, 16-player loopback soak). Remaining unverified items need physical hardware.
2. **P0-3:** two-phone Android hotspot validation (discovery, manual IP, 16 players, background/foreground, thermal) — requires physical Android devices; the automated desktop/loopback coverage is in place.
3. **P0-4 (done and loopback-verified):** client prediction/reconciliation and remote interpolation implemented in core + `FusionMatchSession` with deterministic replay and PlayMode latency/jitter/reorder tests; physical 2-phone comparison remains **UNVERIFIED** pending hardware.
4. **P0-5 / P1-4:** parity HUD/visuals and network error/rematch flow, replace placeholder primitive views with hero prefabs for all 10 heroes.
5. **P1-1 / P1-2:** Android build-size/minification/signing and measured performance pass before store submission; rebuild Android/WebGL/Windows artifacts from the current code and re-run device/two-process checks.

All assumptions and unverified items above must stay marked `UNVERIFIED` until device/CI evidence exists.
