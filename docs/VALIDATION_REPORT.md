# Validation Report

**Date:** 2027-01-02
**Scope:** Post-MVP audit + implementation tasks **P0-1** (network session teardown / return-to-menu), **P0-2** (networked touch controls + interim mobile HUD), **P0-4** (client-side prediction, reconciliation, remote interpolation), **P0-5** (networked match flow, failure UX, rematch, host lobby), **P1-1** (Android release build hardening), **P1-5** (offline bot quality, difficulty tiers and pacing), and the build/runtime verification passes. **2027-01-02 P1-5 slice:** deterministic `SimpleBot` navigation/stuck recovery, ability range/target gating, pickup steering/collection, Easy/Normal/Hard `BotProfile` tiers, persisted solo difficulty selector (`chaos.bots.difficulty`), MatchSim `--difficulty`, new `BotTests`, Unity EditMode/PlayMode bot smoke. **2027-01-02 P2-2 slice:** persistent player settings, unified Settings hub, touch layout preview/handedness/scaling/opacity, audio volume wiring, aim sensitivity, pause-menu SETTINGS, optional FPS overlay and Keep Screen Awake, tests and Android rebuilds. **2027-01-02 on-device follow-up:** authorized ZTE Z2352N (Android 13, 2400x1080) installed/launched the final signed APK; Settings hub categories, live touch preview, pause SETTINGS, persistence across force-stop/relaunch, Show FPS toggle/overlay, Keep Screen Awake window flag, Restore Defaults, touch look drag and both right-handed/left-handed stick zones were exercised. Remaining P2-2 scope (controller/rebinding, invert look, colorblind/contrast/text size, safe-area, localization, Show Ping) is tracked in `POST_MVP_PRODUCTION_ROADMAP.md`.
**Rule:** Only record checks actually run; everything else is explicitly `UNVERIFIED`. Build/device facts are dated; see the P1-1 sections for the latest fresh release build and device limits.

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
Result (verification pass, before P0-4):
```
Passed!  - Failed:     0, Passed:   382, Skipped:     0, Total:   382, Duration: 421 ms - ChaosDoom.Core.Tests.dll (net10.0)
```
Latest result after **P0-5** (2027-01-01, command `dotnet test tests/ChaosDoom.Core.Tests --no-restore -v q`):
```
Passed!  - Failed:     0, Passed:   437, Skipped:     0, Total:   437, Duration: 350 ms - ChaosDoom.Core.Tests.dll (net10.0)
```
P0-5 added `NetworkSessionFlowTests.cs` (state transitions, sticky close, reset/retry, per-failure title/detail/recovery hint, safe None coercion, message formatting), extended `NetworkProtocolTests.cs` (protocol v4 requirement, kinds 1..10 round-trip, `SessionRejected` reason/detail/unknown fallback/trailing bytes, `HostClosing`/`RematchRequest` header-only, `MatchRestart` seed extremes/trailing/truncated), and `LanProtocolTests.cs` (malformed numeric IPv4/whitespace/non-numeric port/multi-colon rejection plus valid hostname, IPv6 and boundary IPv4 acceptance). Prior P0-4 result: 396 passed.
Re-run after **P1-1** on 2027-01-01:
```
Passed!  - Failed:     0, Passed:   437, Skipped:     0, Total:   437, Duration: 182 ms - ChaosDoom.Core.Tests.dll (net10.0)
```
Latest after **P1-5** on 2027-01-02 (command `dotnet test tests/ChaosDoom.Core.Tests/ChaosDoom.Core.Tests.csproj -c Release --logger "console;verbosity=minimal"`):
```
Passed!  - Failed:     0, Passed:   447, Skipped:     0, Total:   447, Duration: 1 s - ChaosDoom.Core.Tests.dll (net10.0)
```
P1-5 added `tests/ChaosDoom.Core.Tests/BotTests.cs` (10 tests: profile tier monotonicity/parse/clamp, deterministic identical-state and short-match hashes, tier aim difference, mirrored team inputs, fire range/spawn protection, ability range/ally/ultimate gating, pickup steering + collection, obstacle detour without sticking, full catalog match completion with finite positions/health).
Prior P0-4 result (2026-12-31):
Passed!  - Failed:     0, Passed:   396, Skipped:     0, Total:   396, Duration: 269 ms - ChaosDoom.Core.Tests.dll (net10.0)
```
P0-4 added 11 `PredictionTests` (movement parity with authoritative host over 120 ticks, replay/ack pruning, jetpack/status replay, bounded smoothed correction, death/respawn hard snap, bounded pending queue, reassign monotonic sequence, remote interpolation + wrapped yaw, extrapolation cap + teleport snap, pinned deterministic replay hash `0xB94E9BDD`) plus sequenced input/ack protocol tests, snapshot v5 velocity/jetpack-timer tests, and weapon move-speed multiplier coverage.

### 2.2 Unity EditMode / PlayMode test execution — PASSED (after license recovery)

Initial batch run in this pass failed with return code 198 (`No valid Unity Editor license found`). After the installed Unity Hub/license client reconnected, the same Editor accepted entitlement and ran tests.

Commands:
```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe" -batchmode -nographics -projectPath game -runTests -testPlatform PlayMode -testResults unity-playmode-after.xml -logFile unity-playmode-after.log
& "C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe" -batchmode -nographics -projectPath game -runTests -testPlatform EditMode -testResults unity-editmode-after.xml -logFile unity-editmode-after.log
```

Results (XML written under `game/` because Unity resolves relative paths from `projectPath`; logs written to the repo root; both `unity-*.xml` and `unity-*.log` are gitignored):
- **Latest after P0-5** (`-testResults unity-playmode-p05-final.xml` / `unity-editmode-p05-final.xml`, 2027-01-01):
  - **PlayMode:** `result=Passed total=25 passed=22 failed=0 skipped=3 duration=12.57 s`. The 3 skipped tests are the pre-existing `[Explicit]` Photon Fusion cloud tests (`Fusion_HostStartsAndShutsDown`, `Session_HostAndClientReplicateSnapshots`, `Session_HostRunsAuthoritativeSimulation`); no internet/cloud credentials used.
  - **EditMode:** `result=Passed total=42 passed=42 failed=0 skipped=0 duration=0.88 s`.
  - **Latest after P1-1** (`-testResults unity-playmode-p11-final.xml` / `unity-editmode-p11-final.xml`, 2027-01-01, with Android active build target):
    - **PlayMode:** `result=Passed total=25 passed=22 failed=0 skipped=3 duration=12.19 s` (3 pre-existing explicit Fusion cloud skips).
    - **EditMode:** `result=Passed total=42 passed=42 failed=0 skipped=0 duration=1.06 s`.
  - New P0-5 PlayMode tests in `LanLoopbackPlayModeTests` all passed: `LanClient_InvalidAddressFailsWithRecoverableStateAndRetryJoins`, `LanClient_RefusedHostShowsRecoveryAndRetryConnects`, `LanClient_HostCloseNotifiesClientAndRetryReconnects`, `LanClient_FullSessionRejectionShowsSessionFullWithoutStayingConnected`, `LanHost_BusyPortFailsThenRetryRecovers`, `LanRematch_HostAndClientRestartFreshMatchWithNewSeed`. Existing LAN/P0-4 tests also passed in the same run (loopback replication, 16-player FFA soak/disconnect/rejoin, prediction under injected latency/jitter/reorder, discovery probe, teardown/rehost, touch-input mapping, networked ExitToMenu).
  - Prior P0-4 PlayMode: `result=Passed total=19 passed=16 failed=0 skipped=3 duration=10.17 s`; the P0-4 `LanClient_PredictsReconcilesAndInterpolatesUnderLatencyJitterReorder` passed in 1.52 s at desktop frame rate. 16-player FFA soak line: `[LanLoadTest] 16-player FFA soak 3.01s: hostTicks=96 frames=152 snapshots=61 packets=915 bytes=206790 remoteInputs=1440 rejected=0`.
  - Prior P0-4 EditMode: `result=Passed total=42 passed=42 failed=0 skipped=0`.
  - The 3 skipped tests remain the pre-existing `[Explicit]` Photon Fusion cloud tests in `FusionConnectionPlayModeTests`.
- Prior verification-pass run: **EditMode** `42/42`; **PlayMode** first `total=16 passed=12 failed=1 skipped=3`; after fixing `MainMenu_StartsSoloMatchPausesAndReturnsToMenu`, `13 passed, 0 failed, 3 skipped`; after adding discovery + 16-player soak tests, `total=18 passed=15 failed=0 skipped=3 result=Passed` (7 `LanLoopbackPlayModeTests`, 8 `MatchBootstrapPlayModeTests`, 3 explicit cloud skips).
  - All 8 `LanLoopbackPlayModeTests` now pass after P0-4: loopback replication, shutdown + same-port rehost, `NetworkBoot.StopNetworked`, networked `MatchBootstrap.ExitToMenu()`, `NetworkSession_CreatesTouchControlsAndMapsTouchToInput`, `LanClient_PredictsReconcilesAndInterpolatesUnderLatencyJitterReorder`, `LanHost_RepliesToDiscoveryProbeOnLoopback`, and `LanFfa_SixteenPlayersSoakDisconnectAndRejoin`.
  - All 8 `MatchBootstrapPlayModeTests` pass (the stale reflection lookup for now-public `MatchBootstrap.ExitToMenu()` was fixed to call `match.ExitToMenu()` directly).
  - P0-4 prediction loopback test details: host + client over 127.0.0.1 with host input delay 50 ms + 30 ms jitter + reorder every 7th packet (+80 ms), client snapshot delay 50 ms + 20 ms jitter; asserts local `Prediction.Position` moves >5 cm before any post-move input is acknowledged, replays pending inputs on reconciliation, keeps `MaxSmoothedCorrection` within `MaxVisualOffset` (1 m), injects real out-of-order deliveries (`SimulatedOutOfOrderPackets > 0`) and host rejects stale sequences (`RejectedInputs > 0` while valid inputs continue), converges to host authoritative position (<0.25 m) and decays render offset (<0.15 m) after movement stops, applies both keyframes and deltas, and observes a remote combatant view moving between 20 Hz snapshots (`TryGetRenderedCombatant` changes while latest snapshot tick is unchanged).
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

Result (re-run after P0-4, with the check project's `ChaosDoom.Core.dll` reference pointed at the freshly built `src/ChaosDoom.Core/bin/Debug/netstandard2.1/ChaosDoom.Core.dll`):
```
Build succeeded.
    0 Warning(s)
    0 Error(s)
```
First P0-4 compile-check attempt caught missing `ChaosDoom.Core.Numerics`/`Replication` usings in the new PlayMode test; fixed, then build succeeded. This proves syntactically/type-wise the modified runtime/networking scripts and newly added PlayMode tests compile against the referenced Unity 6000.6.12f1/Fusion assemblies. It does **not** prove Unity serialization/import, PlayMode runtime behavior, Android build, or device behavior.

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
- Measured log line (verification pass): `[LanLoadTest] 16-player FFA soak 3.02s: hostTicks=94 frames=179 snapshots=61 packets=915 bytes=157335 remoteInputs=1440 rejected=0`. After P0-4 (protocol v3 acks + snapshot v5 velocity/jetpack timer): `[LanLoadTest] 16-player FFA soak 3.01s: hostTicks=96 frames=152 snapshots=61 packets=915 bytes=206790 remoteInputs=1440 rejected=0` — all 1440 valid sequenced inputs accepted, 0 rejected.
- Assertions passed: host ticked (~31 Hz), captured/broadcast snapshots, received remote inputs (0 rejected), every client received keyframes/deltas/own combatant, host dropped to 15 players and kept simulating after disconnect (bot takeover), and the rejoining client reclaimed the freed combatant slot and received a snapshot. Test duration 3.6 s.
- Also added `LanHost_RepliesToDiscoveryProbeOnLoopback` (sent UDP discovery request to loopback discovery port and validated the decoded advertisement: `mode.tdm`, TCP port, maxPlayers 4, players 1, session name).
- New read-only diagnostic property: `FusionMatchSession.ConnectedPlayers` (wraps existing `ConnectedPlayerCount`) used by the tests.

**Headless simulation/network reference (desktop, not on-device performance)**
- Verification-pass run (before P0-4): 7,245 ticks (241.5 s), keyframe snapshot 551 B (8 combatants), delta snapshot avg 192.1 B / median 182 B / p95 333 B / peak 522 B; at 20 Hz one client: keyframe avg 659 B, delta avg 204.8 B / median 196 B / p95 354 B / peak 525 B, bandwidth 4,246 B/s (34.0 kbit/s) per client; receiver 80 keyframes / 4,750 deltas / 0 rejected; reassembly MATCH; replay hash `0xE1973B8B` MATCH.
- Re-run after P0-4 (`dotnet run --project tools/MatchSim -c Release -- --netcode`): 7,245 ticks (241.5 s); keyframe snapshot **583 B** (8 combatants, includes velocity + jetpack thrust-delay); delta snapshot avg **257.4 B** / median 245 B / p95 397 B / peak 587 B; 4,830 network packets at 20 Hz for one client: keyframe 714 B avg over 80 packets, delta avg 271.1 B / median 263 B / p95 419 B / peak 591 B; bandwidth **5,568 B/s (44.5 kbit/s) per client**; receiver 80 keyframes / 4,750 deltas / **0 rejected**; reassembly tick 7,245 / last sent 7,245 **MATCH**; input log 1,316,951 bytes; replay hash **`0xE1973B8B` (live `0xE1973B8B`) MATCH** — movement extraction + snapshot v5 did not alter authoritative simulation results. The bandwidth increase vs the pre-P0-4 run is the replicated velocity/jetpack-timer fields and ack sequence.
- `dotnet run --project tools/MatchSim -c Release -- --count 100` (sanity): average duration 215.7 s, median 216.0 s, shortest/longest 178.0/250.5 s, close matches 61%, 0% hit 6:00 limit, team A/B/draw 53%/47%/0% — unchanged.
- These are desktop/.NET numbers; Android CPU/GC/thermal/battery, 2-device prediction feel and 16-player phone-hotspot bandwidth remain **UNVERIFIED**.

**Environment limits for remaining device checks**
- `adb devices -l` (Unity-bundled Android SDK platform-tools): no devices attached during the 2026-12-31 pass; during the later P0-5 build pass one device appeared (`320545251032`, `Z2352N`) but remained `unauthorized` (see section 2.6); the device was authorized on 2027-01-01 for P1-1 QA (section 2.7).
- Unity Android SDK has `platform-tools`, `build-tools`, `platforms` (android-34/36), `cmdline-tools`, but no `emulator` package and no AVDs (`%USERPROFILE%\.android\avd` absent); host CPU reports `VirtualizationFirmwareEnabled=False` / `VMMonitorModeExtensions=False` inside this environment, so Android emulator validation is not available here.
- No macOS/Xcode environment for iOS.

### 2.6 P0-5 build and runtime verification (2027-01-01)

**Fresh Android APK build - PASSED (after clearing stale CMake cache)**
- First attempt (`unity-android-p05.log`) failed in Gradle CMake/Ninja for `:unityLibrary:buildCMakeRelWithDebInfo[arm64-v8a]`: the cached CMake files under `game/.utmp/RelWithDebInfo/p5c3u451` referenced an old AndroidPlayer short path (`PLAYBA~1/ANDROI~1/.../CLANG_~1.EXE`) and `CreateProcess failed: The system cannot find the file specified.` This was a stale build cache, not a source/compile error.
- Removed `game/.utmp/RelWithDebInfo` and re-ran `Unity.exe -batchmode -nographics -quit -projectPath game -executeMethod ChaosDoom.Editor.BuildScript.BuildAndroid -logFile unity-android-p05b.log` -> exit 0, `Build Finished, Result: Success`, `Android APK built: game/Builds/Android/ChaosDoom.apk` (111,936,177 bytes, 2027-01-01 09:03:56).
- `aapt2 dump badging/permissions` on the fresh APK: package `com.chaosdoom.game`, versionCode 1, versionName 0.1.0, minSdkVersion 26, targetSdkVersion 36, `native-code: arm64-v8a`, permissions `ACCESS_WIFI_STATE`, `CHANGE_WIFI_MULTICAST_STATE`, `INTERNET`, `ACCESS_NETWORK_STATE` (plus AndroidX dynamic-receiver permission).
- Device install/run: **UNVERIFIED at P0-5 time** - `adb devices -l` showed a single device `320545251032` (`Z2352N`) in `unauthorized` state before and after the build; no install/launch/logcat was possible. The device later became authorized on 2027-01-01 during P1-1 QA; final-build install/launch/content smoke and touch navigation results are recorded in section 2.7.

**Fresh Windows standalone build - PASSED**
- Command: `Unity.exe -batchmode -nographics -quit -projectPath game -executeMethod ChaosDoom.Editor.BuildScript.BuildWindows -logFile unity-windows-p05.log` -> exit 0, `Build Finished, Result: Success`, `game/Builds/Windows` rebuilt (272 MB). Fresh `ChaosDoom.Core.dll` (202,240 bytes, 09:06:10) and `ChaosDoom.Networking.dll` (84,480 bytes, 09:06:09) confirmed in `ChaosDoom_Data/Managed`.

**Fresh Windows two-process LAN + failure log checks (protocol v4)**
All runs used two separate `game/Builds/Windows/ChaosDoom.exe` processes with `-batchmode -nographics -logFile` and were stopped after checking logs:
- Host + client: host `-chaosLanHost -chaosLanPort 47870` logged `Chaos Doom LAN host 'chaos-doom-dev' listening on 192.168.8.148:47870`; client `-chaosLanClient -chaosLanAddress 127.0.0.1:47870` connected over loopback TCP. Host telemetry: `tick 12 snapshots 8 packets 9 players 2 inputs 11 rejected 0 tx 2131 B`; client telemetry: `tick 150 keyframes 2 deltas 99 rejected 0 ack 149 pred 1p 49r 2s rx 25797 B`. After killing the host process, client logged `[ChaosDoom] LAN session ended: CONNECTION LOST: Connection to the host was lost.`
- Invalid addresses `999.1.1.1:47850` and `host:47850:extra` -> `[ChaosDoom] LAN session failed: INVALID HOST ADDRESS: LAN join needs a host IP ...`.
- Refused host `127.0.0.1:47849` -> `[ChaosDoom] LAN session failed: HOST REFUSED CONNECTION: LAN host at 127.0.0.1:47849 refused the connection.`
- Unreachable host `10.255.255.1:47850` (8 s wait) -> `[ChaosDoom] LAN session failed: HOST DID NOT ANSWER: LAN host at 10.255.255.1:47850 did not answer.`
- Busy host port: host A listening on 47860; host B `-chaosLanHost -chaosLanPort 47860` logged `[ChaosDoom] LAN session failed: COULD NOT START LAN HOST: LAN host could not listen on port 47860: Only one usage of each socket address ...` plus `Chaos Doom LAN host failed: ...`.
- Scope note: these batch runs verify the transport/failure classification and session logs in the fresh player; overlay rendering/layout, retry clicks, rematch flow, full-session rejection and graceful host close were verified in Unity PlayMode loopback tests, not visually on desktop/full-screen.

**Not rebuilt after P0-5:** WebGL `docs/play/` remains the 2026-12-31 artifact (offline-only; excludes networking; predates P0-4/P0-5).

### 2.7 P1-1 Android release build hardening (2027-01-01)

**Scope implemented:** `BuildScript` release configuration, outside-repo signing, APK + AAB outputs, versioning, adaptive icon + branded splash, manifest privacy flags, managed stripping preservation, size measurement; `ConfigureAndroidRelease`, `BuildAndroid`, `BuildAndroidAppBundle`.

**Signed release build — APK + AAB PASSED (test release key outside repo)**
- A temporary PKCS12 release key was generated outside the repo at `C:\Users\swarn\AppData\Local\Temp\opencode\android-signing\chaosdoom-test.p12` (`CN=Chaos Doom Test, OU=Local, O=Chaos Doom, C=US`); it is not tracked (`git status` clean of key material; `.gitignore` now excludes `*.keystore`, `*.jks`, `*.p12`). Signing credentials were supplied only through environment variables for the final builds.
- Before the first P1-1 build, removed `game/.utmp/RelWithDebInfo` to avoid the stale CMake cache issue; ran `ConfigureAndroidRelease` (`unity-android-configure.log`, exit 0) to save the release settings/branding, then built fresh. After the desktop-HUD sanitization and a fresh temporary test key were in place, the release APK and AAB were rebuilt with signing/version env vars; a first on-device offline-match run then exposed stripped `SphereCollider`/`CapsuleCollider` classes used by `GameObject.CreatePrimitive` (see on-device smoke below), so `link.xml` was extended to preserve the collider classes and both artifacts were rebuilt as the final builds (an earlier AAB run also exercised `-chaosVersion`/`-chaosVersionCode` CLI args):
  - `Unity.exe -batchmode -nographics -quit -projectPath game -buildTarget Android -executeMethod ChaosDoom.Editor.BuildScript.BuildAndroid -logFile unity-android-p11-final-apk.log` -> exit 0, `Build Finished, Result: Success`; APK **`game/Builds/Android/ChaosDoom.apk` 101,945,337 bytes (97.22 MiB)**, timestamp 2027-01-01 10:11:39, SHA-256 `2E818B8412118166BF6A396B6B332658BF56A2373997E7140EF7002C8AD28C49`.
  - `Unity.exe ... -executeMethod ChaosDoom.Editor.BuildScript.BuildAndroidAppBundle -logFile unity-android-p11-final-aab.log` -> exit 0, `Build Finished, Result: Success`; AAB **`game/Builds/Android/ChaosDoom.aab` 102,298,976 bytes (97.56 MiB)**, timestamp 2027-01-01 10:13:18, SHA-256 `9663F3997E9D844F5C4479FB7D7DB32F9BBAD1E7E04CF11CCDCCB0E6AB91616A`.
  - Baseline P0-5 APK was **111,936,177 bytes** (backup at `C:\Users\swarn\AppData\Local\Temp\opencode\android-baseline\ChaosDoom-p05-baseline.apk`); P1-1 APK is **-9,990,840 bytes / -8.9%**.
- Missing-credentials failure check: `BuildAndroid` in a shell without signing env vars -> exit 1 with `InvalidOperationException: Android release builds require signing credentials: keystore path is missing. Set the CHAOSDOOM_ANDROID_KEYSTORE environment variable (or pass -chaosAndroidKeystore)...` (`unity-android-p11-nosign.log`); no release build was produced. After the signed build, `ProjectSettings.asset` still shows `androidUseCustomKeystore: 0`, no alias/password configured, and only Unity's empty `'{inproject}: '` keystore placeholder (no credentials persisted).

**Artifact verification — PASSED**
- `apksigner verify --verbose --print-certs --min-sdk-version 26 game/Builds/Android/ChaosDoom.apk` -> `Verifies`, `Verified using v2 scheme (APK Signature Scheme v2): true` (v1/v3/v3.1/v4 false; v2 is valid for minSdk 26), one signer `CN=Chaos Doom Test, OU=Local, O=Chaos Doom, C=US`, cert SHA-256 `e05778465610768dce21a2bad8b20b37aa332d48095929fe0833917a9b1fdd6b` (not the Android debug certificate).
- `zipalign -c -v 4 game/Builds/Android/ChaosDoom.apk` -> exit 0, `Verification successful`.
- `aapt2 dump badging/permissions` and `dump xmltree AndroidManifest.xml` -> package `com.chaosdoom.game`, versionCode `1`, versionName `0.1.0`, minSdk `26`, targetSdk `36`, `native-code: arm64-v8a`; permissions `ACCESS_WIFI_STATE`, `CHANGE_WIFI_MULTICAST_STATE`, `INTERNET`, `ACCESS_NETWORK_STATE` plus AndroidX `DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION`; `allowBackup=false`, `usesCleartextTraffic=false`, `extractNativeLibs=true`, no `debuggable` attribute, launcher activity exported, AndroidX startup provider non-exported. Seven content catalogs present in APK under `assets/Data/` (`abilities`, `heroes`, `maps`, `modes`, `network`, `ranks`, `weapons`).
- Generated Gradle (`game/Library/Bee/Android/Prj/IL2CPP/Gradle/...`): release `minifyEnabled true` with `signingConfigs.release` (debug `minifyEnabled false`), `minSdk 26`, `targetSdk 36`, `abiFilters "arm64-v8a"`. ProjectSettings/IL2CPP: managed stripping `Medium`, `il2cppCompilerConfiguration: Android: 1` (Release), `il2cppCodeGeneration: Android: 1` (OptimizeSize), `AndroidMinifyRelease: 1`, `AndroidTargetSdkVersion: 36`.
- Stripping preservation: generated IL2CPP output (`game/Library/Bee/Android/Prj/IL2CPP/Il2CppBackup/il2cppOutput`) contains `HeroCatalogData`, `HeroEntryData`, `WeaponCatalogData`, `AbilityCatalogData`, `AbilityDefinitionData`, `AbilityEffectData`, `NetworkConfigData` and `JsonConvert`/`DeserializeObject`; `global-metadata.dat` contains the same catalog/namespace strings. `game/Assets/_Project/link.xml` preserves `ChaosDoom.Core.Content` alongside Newtonsoft's package `link.xml`, plus `UnityEngine.PhysicsModule` collider classes (`CapsuleCollider`, `SphereCollider`, `BoxCollider`, `MeshCollider`) that `GameObject.CreatePrimitive` creates at runtime. On-device JSON load is **VERIFIED** (see on-device smoke below).
- Adaptive icon/splash: `aapt2 dump xmltree ... --file res/Qu.xml` maps `mipmap/app_icon` to `<background>` + `<foreground>`; extracted xxxhdpi/xxhdpi PNGs verify background is opaque and foreground transparent (a first build had the two Unity adaptive layers reversed; fixed in `BuildScript`, re-ran `ConfigureAndroidRelease`, rebuilt and re-verified). Splash uses committed `Assets/_Project/Branding/Android/splash_background.jpg` and `splash_logo.png` sprites referenced by `ProjectSettings.asset` (`m_SplashScreenLogos`, `splashScreenBackgroundSourceLandscape/Portrait`).
- AAB validation: `bundletool validate --bundle game/Builds/Android/ChaosDoom.aab` succeeded (base feature module listing includes the 7 JSON catalogs); `bundletool dump manifest --bundle` confirmed package/version/minSdk 26/targetSdk 36/permissions/`allowBackup=false`/`usesCleartextTraffic=false`/adaptive icon; `keytool -printcert -jarfile` / `jarsigner -verify` -> `jar verified` with the same test cert SHA-256 (self-signed warning expected); `bundletool build-apks --mode=universal --ks=...` succeeded (temporary 101,983,517-byte universal `.apks` under temp, not committed).
- Size reductions observed: `lib/arm64-v8a/libil2cpp.so` raw 76,478,112 -> 38,335,504 bytes and compressed 20,372,847 -> 12,122,558; `global-metadata.dat` raw 15,275,852 -> 10,457,406 and compressed 5,152,764 -> 3,300,746; `classes.dex` raw 6,443,624 -> 773,100 and compressed 2,357,811 -> 354,751; APK total 785 entries, raw 235,686,222 bytes / 224.73 MiB, compressed 101,826,479 bytes / 97.10 MiB.
- Release exposure review: `BuildOptions.None` (non-development), manifest has no `debuggable`, source grep found no cheat/menu/god/noclip/unlock-all controls; the desktop/non-touch HUD was renamed `DrawDesktopHud` and its on-screen network/tick/packet/prediction diagnostics were removed, client status text now says `match live` / `re-syncing match...` instead of snapshot tick/result internals (internal diagnostics remain logcat-only `Debug.Log*` output), and `-chaos*` switches are desktop/headless test launch options. Splash/launcher assets and version fields are committed.

**On-device smoke — 2027-01-01, ZTE Z2352N (`320545251032`), Android 13 (API 33), 2400x1080 landscape — PASSED after stripping fix**
- Device became `adb` `device` (authorized) on 2027-01-01. An earlier test-key install (08:10) had a different signature; the pre-fix build was installed after `adb uninstall` + `adb install`, and the final build was installed with `adb install -r` (success). First launch: `am start -W` cold activity `TotalTime 600 ms`/`WaitTime 661 ms`; main menu rendered hero/catalog content in landscape; touch tap on PLAY started an offline match with touch HUD. Logcat showed repeated `Can't add component because class 'SphereCollider' doesn't exist!` / `'CapsuleCollider' doesn't exist!` from `MatchBootstrap.CreatePrimitiveVisual`/`CreateFlash` (`GameObject.CreatePrimitive`) - a release-stripping regression not visible in Editor/PlayMode.
- Fix: added `UnityEngine.PhysicsModule` type preserves for `CapsuleCollider`, `SphereCollider`, `BoxCollider`, `MeshCollider` to `game/Assets/_Project/link.xml`, rebuilt final APK/AAB (hashes above), reinstalled, and repeated the run: `am start -W` cold activity `TotalTime 438 ms` (a later relaunch `228 ms`); main menu rendered, Hotspot LAN page opened via touch (TDM/FFA, session name, host IP/join field, SCAN LAN, TCP 47800 / UDP 47801, HOST HOTSPOT/JOIN HOTSPOT), and an offline match launched via touch and rendered with the touch HUD. Logcat after fix had **0** missing-component/stripping errors; only Unity's non-fatal `ClassNotFoundException: com.google.android.play.core.assetpacks.AssetPackManager` probe and a non-fatal legacy `PlayFab login failed` warning (boot-time network attempt when Wi-Fi is available) appeared. Catalog smoke is therefore **VERIFIED on device** (all 7 JSON catalogs load from APK `assets/Data/` and drive menu/match). Memory snapshot after offline match: `TOTAL PSS 618,786 KB`, `TOTAL RSS 733,444 KB`, `GL mtrack 317,100 KB` (one snapshot, not an FPS/thermal benchmark). Screenshots/logs under `Temp\opencode\android-device-p11` (not repo).
- Still **UNVERIFIED**: two-phone hotspot LAN discovery/join/match (only one physical device, no emulator/AVD), in-match touch controls movement/look/fire and LAN lobby/rematch/failure overlay visuals on device, min-spec Android 8/API 26 hardware (this device is API 33, 8 cores, 7.4 GB RAM), on-device FPS/thermal/battery, production upload key and Play Console upload. Follow-up noted: gate/remove the legacy PlayFab boot login in offline-only release builds.

**Tests after P1-1 — PASSED (C# unchanged by the final link.xml-only stripping fix; tests were run after the final HUD/status code edits)**
- `dotnet test` -> 437/437; Unity EditMode -> 42/42; Unity PlayMode -> 22 passed / 0 failed / 3 skipped (details sections 2.1/2.2). Production release upload key and Play Console upload remain **UNVERIFIED** (temporary test key used for build-side verification only).

---

### 2.8 P2-2 settings/accessibility slice (2027-01-02)

Commands (Unity batchmode, Windows PowerShell):
```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe" -batchmode -nographics -projectPath "C:\My Projects\Chaos Doom\game" -runTests -testPlatform EditMode -testResults "C:\Users\swarn\AppData\Local\Temp\opencode\editmode-p22-final.xml" -logFile "C:\Users\swarn\AppData\Local\Temp\opencode\editmode-p22-final.log"
& "C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe" -batchmode -nographics -projectPath "C:\My Projects\Chaos Doom\game" -runTests -testPlatform PlayMode -testResults "C:\Users\swarn\AppData\Local\Temp\opencode\playmode-p22-final.xml" -logFile "C:\Users\swarn\AppData\Local\Temp\opencode\playmode-p22-final.log"
dotnet test tests/ChaosDoom.Core.Tests/ChaosDoom.Core.Tests.csproj --nologo --verbosity minimal
```
Results:
- **EditMode:** exit 0, `result=Passed total=47 passed=47 failed=0 skipped=0` (5 new `AppSettingsTests`: defaults, range clamping, PlayerPrefs persistence/reload, reset-to-defaults, out-of-range persisted values clamped on load; tests snapshot/restore PlayerPrefs, quality settings and `Screen.sleepTimeout`).
- **PlayMode:** exit 0, `result=Passed total=29 passed=26 failed=0 skipped=3` (the 3 skips are the pre-existing `[Explicit]` Fusion cloud tests). 4 new `TouchSettingsPlayModeTests` passed: left-handed mirroring of stick and FIRE, button-scale radius + clamp, drag look sensitivity scaling (yaw/pitch), mirrored stick input zone. All prior 22 LAN/bootstrap tests still passed.
- **Core .NET:** `Passed! - Failed: 0, Passed: 437, Skipped: 0, Total: 437` (no core files changed in this slice).
- **Signed Android release builds (temporary local test key outside repo, restored after build):**
  - APK: `game/Builds/Android/ChaosDoom.apk`, 101,958,289 bytes (97.24 MiB), 2027-01-02 07:00:58, SHA-256 `0B4B9C356E98CB7E433B8AE2DB0E040493699BEACD2E4234A44B432F987D796D`; `Build Finished, Result: Success`; `apksigner verify --min-sdk-version 26` -> `Verifies`, v2 scheme true, 1 signer; `zipalign -c 4` -> exit 0; `aapt2 dump badging` -> `com.chaosdoom.game` version 0.1.0 (code 1), minSdk 26, targetSdk 36, LAN permissions present.
  - AAB: `game/Builds/Android/ChaosDoom.aab`, 102,311,928 bytes (97.57 MiB), 2027-01-02 07:04:29, SHA-256 `A2B3AF0590CBAD51EA02818ABB5798F534962DF0656EBB7D87732C67B4DBA525`; `Build Finished, Result: Success`. AAB bundletool validation was not re-run for this pass.
- **Initial batch-time device status:** attached ZTE Z2352N `320545251032` reported `unauthorized` after reconnect at batch time; after the user authorized it, the on-device follow-up below was executed. No Windows/WebGL rebuild (WebGL `docs/play/` remains the 2026-12-31 offline-only artifact); no controller test; no two-phone hotspot LAN test.

**On-device follow-up (2027-01-02, after device was authorized):**
- **Device/build:** `adb devices -l` -> `320545251032 device product:P820F03 model:Z2352N`; Android 13 (`ro.build.version.release`); override display 2400x1080 landscape. Removed the earlier different-cert install (`adb uninstall com.chaosdoom.game` -> Success), installed the final signed APK (`adb install game/Builds/Android/ChaosDoom.apk` -> Success; 101,958,289 bytes, SHA-256 `0B4B9C35...D796D`). Launcher activity resolves to `com.chaosdoom.game/com.unity3d.player.UnityPlayerGameActivity` (the legacy `UnityPlayerActivity` name is not present in this Unity version); `am start -W` -> `Status: ok`, Activity `TotalTime 357 ms` (later `201 ms`). The Unity splash screen is shown while loading: one force-stop relaunch still showed splash at +6 s and main menu at roughly +11 s (single manual observation, not a launch-time benchmark).
- **Settings hub (main menu SETTINGS):** all four categories rendered and responded to touch. GRAPHICS showed LOW / MEDIUM (ACTIVE) / HIGH cards with descriptions. CONTROLS showed LOOK SENSITIVITY 1.0x, BUTTON SIZE 100%, BUTTON OPACITY 100%, RIGHT-HAND / LEFT-HAND, a live layout preview and the keyboard/touch bindings table; tapping LEFT-HAND changed the selected segment and mirrored the preview live (stick ring moved from bottom-left to bottom-right and the button dots mirrored). AUDIO showed Master/Music/SFX 0-25-50-75-100% step rows and TEST SOUND; setting Master 50%, Music 25% and tapping TEST SOUND updated the UI (no crash/exception; audible output was not captured). IN-MATCH showed Show FPS and Keep Screen Awake toggles plus RESTORE DEFAULTS.
- **Pause SETTINGS:** offline match MENU -> PAUSED displayed RESUME / SETTINGS / RESTART MATCH / MAIN MENU. SETTINGS showed GRAPHICS PRESET, AIM SENSITIVITY, BUTTON SIZE, BUTTON OPACITY, LEFT-HANDED LAYOUT, SHOW FPS and BACK, and applied changes without leaving pause. Show FPS OFF immediately removed the top-center counter and ON restored it; sensitivity stepped 0.8x -> 1.0x, size 105% -> 100%, opacity 80% -> 100%, handedness LEFT -> RIGHT; BACK then RESUME returned to the live right-handed 100% layout. Tapping buttons required the actual center (initial taps near the top edge did not register; no input bug found).
- **Persistence across relaunch:** changed values survived `am force-stop com.chaosdoom.game` + cold relaunch of the final APK: the offline match rendered left-handed mirrored controls, 105% size, 80% opacity and a `22 FPS` counter, and pause SETTINGS displayed 0.8x / 105% / 80% / LEFT / ON. After RESTORE DEFAULTS (audio back to 100%/100%/100%, Show FPS OFF, Keep Screen Awake ON), another force-stop + relaunch opened main menu; CONTROLS showed 1.0x / 100% / 100% / RIGHT-HAND, IN-MATCH showed Show FPS OFF / Keep Screen Awake ON, and a fresh offline match rendered right-handed default controls with no FPS counter.
- **Keep Screen Awake:** `dumpsys window windows` app window attrs included `fl=KEEP_SCREEN_ON ...` with the setting ON, omitted `KEEP_SCREEN_ON` after tapping OFF, and restored it after tapping ON (screen-timeout elapse itself was not waited out).
- **Offline match / touch:** launched TDM 4v4 via PLAY; arena and HUD rendered (HEALTH 280/280, FUEL 100/100, MENU/SCORE, touch controls). FPS overlay read 19-27 FPS at Medium across sampled screenshots (single-device reading, not a benchmark). A horizontal drag in a free screen area rotated the camera; a left-zone stick swipe moved the player; after toggling LEFT-HANDED in pause and rematching, the stick ring/buttons were mirrored on the right/left and a right-zone stick swipe moved the player off the spawn platform. The match reached the result overlay (TEAM B WINS / REMATCH / MAIN MENU) and REMATCH restarted a fresh match (HEALTH 280/280).
- **Still UNVERIFIED after this follow-up:** audible volume/TEST SOUND output, subjective touch feel/precision under scaling/mirroring/sensitivity, Keep Awake over a real timeout interval, on-device LAN/Fusion FPS overlay, controller support, Show Ping (deferred), two-phone hotspot LAN, min-spec Android 8/API 26 device, iOS, WebGL rebuild, long-session FPS/thermal/battery profiling. Evidence screenshots are under `C:\Users\swarn\AppData\Local\Temp\opencode\android-device-p22\` (01..35 PNG; not committed).

### 2.9 P1-5 offline bot quality and difficulty/pacing (2027-01-02)

Commands run from repo root on `main` at `94580e9` + working tree:
```powershell
dotnet test tests/ChaosDoom.Core.Tests/ChaosDoom.Core.Tests.csproj -c Release --logger "console;verbosity=minimal"
dotnet run --project tools/MatchSim -c Release -- --count 300 --difficulty easy
dotnet run --project tools/MatchSim -c Release -- --count 300 --difficulty normal
dotnet run --project tools/MatchSim -c Release -- --count 300 --seed 1000 --difficulty normal
dotnet run --project tools/MatchSim -c Release -- --count 300 --difficulty hard
dotnet run --project tools/MatchSim -c Release -- --netcode
dotnet run --project tools/BalanceReport/BalanceReport.csproj -c Release
git diff --exit-code docs/generated/BalanceReport.md
# Unity batchmode -runTests -testPlatform EditMode / PlayMode (-nographics, results/logs under %TEMP%)
```
Results:
- **Core .NET:** **447/447 passed**, 0 failed, 0 skipped (10 new `BotTests`; see §2.1).
- **MatchSim (300 matches each, seeds 20261208-20261507; Riftyard 4v4 TDM first to 30, 6:00 limit; Bots tier shown in header):**

  | Tier | Avg duration | Median | Shortest / longest | Close (<=5) | Hit 6:00 | Team A / B |
  |---|---|---|---|---|---|---|
  | Easy | 246.2 s (4:06) | 246.7 s | 204.3 / 286.6 s | 72.3% (217/300) | 0.0% | 53.3% / 46.7% |
  | Normal | 210.0 s (3:30) | 211.7 s | 171.4 / 234.5 s | 77.3% (232/300) | 0.0% | 47.0% / 53.0% |
  | Hard | 154.4 s (2:34) | 154.7 s | 128.9 / 172.2 s | 70.7% (212/300) | 0.0% | 49.3% / 50.7% |

  - Second Normal run on independent seeds `1000-1299`: 209.0 s avg, 209.9 s median, 175.3 / 237.6 s shortest/longest, 73.7% close (221/300), 0% timeouts, Team A/B **51.0% / 49.0%** (153/147). Combined Normal over 600 matches: **49.0% / 51.0%** side split, 209.5 s avg, 75.5% close. All runs completed without stuck rounds, timeouts or NaN.
  - Difficulty ordering is monotonic as intended: Hard finishes fastest (tightest aim + fastest cadence), Normal in the middle, Easy slowest (widest aim wobble, slower bursts/cadence), with no timeouts in any tier. Close-match rate is 70.7-77.3%, slightly above MatchSim's printed 60-70% advisory target because improved symmetric bots produce fewer blowouts; side balance is tight (Normal 600-match 49/51) and no run hit the 6:00 limit.
- **`MatchSim --netcode`:** 6,181 ticks (206.0 s); keyframe 583 B; delta avg 229.4 B / median 218 B / p95 350 B / peak 467 B; 4,120 packets at 20 Hz; keyframes 663 B avg / 68 packets; deltas avg 235.4 B / median 224 B / p95 355 B / peak 489 B; bandwidth 4,848 B/s (38.8 kbit/s) per client; receiver 68 keyframes / 4,052 deltas / 0 rejected; reassembly tick 6,180 / last sent 6,180 MATCH; input log 1,106,725 bytes; **replay hash `0x8D75E566` (live `0x8D75E566`) MATCH** (previous P0-5 hash was `0xE1973B8B`, changed by bot/gameplay tuning).
- **BalanceReport:** regenerated (`Heroes: 20, weapons: 13, abilities: 60, ranks: 7`); `git diff --exit-code docs/generated/BalanceReport.md` exit 0 (not stale).
- **Unity EditMode:** exit 0, `result=Passed total=47 passed=47 failed=0 skipped=0` (includes updated `AppSettingsTests` for `BotDifficulty` default/persist/reload/reset/clamp).
- **Unity PlayMode:** exit 0, `result=Passed total=30 passed=27 failed=0 skipped=3` (3 pre-existing `[Explicit]` Fusion cloud skips; new `Bootstrap_AllBotMatchAdvancesMovesAndFiresAtSelectedDifficulty` passed — creates a fresh match with `playerControlled=false`, `AppSettings.BotDifficulty=Hard`, verifies the bootstrap snapshots Hard into `_botDifficulty`, simulation ticks/moves/resolves with finite positions/health, then restores the previous setting and destroys the test match). Initial Unity compile exposed `AppSettings` calling `BotDifficulty.Clamp` instead of `BotProfile.Clamp`; fixed and re-ran both suites. Unity's test run re-wrote `game/ProjectSettings/QualitySettings.asset` line endings; reverted before commit.
- **Not run for P1-5:** Android APK/AAB rebuild and on-device difficulty-selector/bot behavior check; WebGL/Windows rebuilds. Last signed Android builds (2027-01-02 P2-2) and ZTE Z2352N device checks predate P1-5 code. **UNVERIFIED:** on-device bot difficulty UI/persistence/behavior, Android/WebGL/Windows rebuilds after P1-5, on-device bot performance/thermal/battery (especially 16-player FFA with grid navigation), and any subjective difficulty feel.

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

### 3.4 P0-4 — client-side prediction, reconciliation, remote interpolation

| File | Change |
|---|---|
| `packages/com.chaosdoom.core/Runtime/Movement/CombatantMovement.cs` (new + `.meta`) | Extracted the deterministic movement step (`MovementTuning`, `MovementBody`, `CombatantMovement.Step`, `CreateTuning`) shared by authoritative `CombatantState.UpdateMovement` and client prediction; no RNG/Unity/allocation. |
| `packages/com.chaosdoom.core/Runtime/Prediction/ClientPrediction.cs` (new + folder `.meta`) | Monotonic input sequence allocation/recording (90-input bounded pending queue), shared-step prediction, reconciliation from authoritative `CombatantSnapshot` (ack pruning, replay of unacked inputs, bounded visual correction offset 1 m + 12/s decay, 2.5 m hard snap, death/respawn/first-base hard snap), `Reassign` preserving sequence monotonicity, telemetry counters. |
| `packages/com.chaosdoom.core/Runtime/Prediction/RemoteInterpolationBuffer.cs` (new + `.meta`) | Per-combatant 4-sample snapshot history; strips duplicate/out-of-order ticks; linear position/velocity interpolation and wrapped yaw interpolation; max 0.15 s extrapolation; 8 m teleport/respawn snap. |
| `packages/com.chaosdoom.core/Runtime/Movement/JetpackState.cs` | Exposed `SecondsSinceThrust`; added `Restore(fuel, secondsSinceThrust)` for snapshot-backed prediction. |
| `packages/com.chaosdoom.core/Runtime/Replication/SnapshotTypes.cs`, `SnapshotCodec.cs`, `SnapshotDelta.cs`, `SnapshotCapture.cs` | Snapshot codec **v5** adds `CombatantSnapshot.Velocity` and `JetpackSecondsSinceThrust` (with `SnapshotField.Velocity = 1u<<22`, `Removed = 1u<<23`); captured, quantized, delta-encoded and applied. |
| `packages/com.chaosdoom.core/Runtime/Replication/MatchProtocol.cs` | Protocol **v3**: `EncodeInput/ReadSequencedInput` with sequence, `EncodeKeyframe/EncodeDelta` + `ReadKeyframePacket/ReadDeltaPacket` carrying server ack, `Welcome` carries hero id; legacy v2 envelopes rejected. Added `SnapshotWriter.WriteBytes`/`SnapshotReader.ReadRemainingBytes`. |
| `packages/com.chaosdoom.core/Runtime/Replication/SnapshotBroadcaster.cs`, `SnapshotReceiver.cs` | Broadcaster passes per-player ack into keyframe/delta; receiver exposes `CurrentAckSequence`, updated only when a packet is applied, reset in `Reset()`. |
| `packages/com.chaosdoom.core/Runtime/Simulation/CombatantState.cs`, `Content/HeroLoadoutFactory.cs` | `CombatantState` delegates movement to `CombatantMovement.Step` (behavior-preserving, verified by unchanged `MatchSim` replay hash `0xE1973B8B` and pinned core hash `0xB94E9BDD`); exposes default movement constants; `HeroLoadoutFactory.MoveSpeedMultiplier(WeaponEntryData)` shared with client prediction. |
| `game/Assets/_Project/Scripts/Networking/FusionMatchSession.cs` | Retains hero/weapon catalogs; host validates sequenced inputs (wrong combatant, sequence 0, duplicate/stale/out-of-order rejected + counted; cleans up on leave/reassign) and acks only sequences consumed by a completed tick; sends hero id in Welcome; client builds `ClientPrediction` from assigned hero speed, records+sends sequenced inputs and predicts immediately (first tick seeded on Welcome), reconciles only on applied snapshots using receiver ack and replicated weapon multiplier, decays render offset per frame; remote combatants fed into `RemoteInterpolationBuffer` and evaluated at an advancing render clock (~75 ms behind newest snapshot); local view/camera use predicted render position; HUD/telemetry show ack/pending/hard snaps; added `ConfigureSimulatedNetwork(latency, jitter, reorder)` test seam (default off) + `Prediction`, `RenderTick`, `SimulatedPacketsDelayed`, `SimulatedOutOfOrderPackets`, `TryGetRenderedCombatant` accessors. |
| `tests/ChaosDoom.Core.Tests/PredictionTests.cs` (new), `NetworkProtocolTests.cs`, `ReplicationTests.cs`, `WeaponStateTests.cs` | 11 new prediction/interpolation/deterministic-replay tests; sequenced input + snapshot ack round-trip, broadcaster/receiver ack propagation/stale rejection, protocol v2 rejection; snapshot velocity/jetpack-timer replication; weapon multiplier helper coverage. |
| `game/Assets/_Project/Tests/PlayMode/LanLoopbackPlayModeTests.cs` | Added `LanClient_PredictsReconcilesAndInterpolatesUnderLatencyJitterReorder` using the simulated network seam and diagnostics. |

**P0-4 review notes**
- Host authority is unchanged: `MatchSimulation` still runs only on host; prediction replays only deterministic movement/jump/jetpack/status movement; shots, abilities, damage and score come from snapshots.
- Ack semantics: host updates per-combatant applied ack only after `TickServerOnce` completes; snapshot packets carry that ack. Client `SnapshotReceiver` updates `CurrentAckSequence` only on applied keyframes/deltas (never on stale/rejected packets), and `Reconcile` ignores non-newer ticks.
- Prediction is bounded: pending queue 90 inputs, visual offset capped at 1 m and decays at 12/s, large errors (>2.5 m) and death/respawn/assignment changes hard-snap; no per-tick core allocations added.
- Remote interpolation resets history on >8 m jumps (respawn/teleport), ignores duplicate/out-of-order ticks, and caps extrapolation at 0.15 s.
- Simulated-network seam is off by default (zero added packet queue work in normal play); when enabled it delays/jitters/reorders incoming LAN data events for tests only.
- A minor test-only oddity removed during review: the PlayMode test initially asserted a tautology (`RejectedInputs - RejectedInputs == 0`), replaced with keyframe/delta/local-combatant presence assertions; stale-input rejection remains asserted explicitly (`RejectedInputs > 0` and `< RemoteInputsReceived`).
- Debug telemetry after P0-4: host logs `inputs`/`rejected`; client logs `ack`, pending/replayed/hard-snap prediction counters.
- Not done in P0-4: Android/WebGL/Windows rebuilds and desktop two-process LAN re-run (artifacts predate protocol v3 / snapshot v5 and are incompatible with the new code); physical 2-phone comparison/feel.

### 3.5 P0-5 - networked match flow, failure recovery, host lobby and rematch

| File | Change |
|---|---|
| `packages/com.chaosdoom.core/Runtime/Networking/NetworkSessionFlow.cs` (new + `.meta`) | Engine-independent session state machine (`Idle/Connecting/Connected/InMatch/MatchOver/Failed/Disconnected/Closed`), failure enum (`InvalidAddress`, `HostRefused`, `Timeout`, `HostUnreachable`, `HostClosed`, `ConnectionLost`, `SessionFull`, `HostStartFailed`, `ConnectionFailed`, `ProtocolMismatch`), title/detail/recovery hint lookup, sticky `Close`, reset/retry transitions. |
| `packages/com.chaosdoom.core/Runtime/Replication/MatchProtocol.cs` | Protocol bumped to **v4**; kinds 7-10 `SessionRejected`, `HostClosing`, `MatchRestart`, `RematchRequest`; encoders/decoders with full-consumption/trailing-byte validation and unknown-reason fallback; `ReadKind` requires version 4 and kind 1..10. |
| `packages/com.chaosdoom.core/Runtime/Networking/LanProtocol.cs` | Hardened `TryParseHostPort`: rejects whitespace, malformed dotted-numeric IPv4 (>255 octets or wrong part count), non-numeric/out-of-range ports, `host:port:extra`; accepts hostnames, IPv6 literals, boundary/valid IPv4. |
| `game/Assets/_Project/Scripts/Networking/LanTransport.cs` | Connect timeout cancellable via CTS and classified (`Timeout`, `HostRefused`, `HostUnreachable`, `ConnectionFailed`); host busy-port error carries `HostStartFailed`; full-session extra TCP client receives framed `SessionRejected(SessionFull)` before close; host `Dispose` best-effort sends `HostClosing` to all peers. |
| `game/Assets/_Project/Scripts/Networking/FusionMatchSession.cs` | Wires `NetworkSessionFlow` to LAN and Fusion modes; host LAN lobby (`InLobby`, share address/START/LEAVE overlay, no simulation tick in lobby, manual/auto start); connecting/join overlays with timeouts (5 s connect, 8 s join); failure/disconnect overlay with editable client host + RETRY + LEAVE TO LOBBY; match-over overlay with results/REMATCH/REQUEST REMATCH/LEAVE; `Retry()` disposes old transport and resets client state; `StartHostRematch()`/`RequestRematch()`/`OnHostMatchRestart()` fresh-seed rematch resetting broadcaster/inputs/receiver/prediction/interpolation; graceful host-close and rejection handling; protocol mismatch rejection; persistence of host/failure on leave; accessibility properties `Flow`/`SessionState`/`Failure`/`CanRetry`/`RematchRequested`/`InLobby`. |
| `game/Assets/_Project/Scripts/Networking/FusionNetworkBootstrap.cs` | `StartSession` keeps the created LAN session alive so its failure overlay/recovery UI is shown (returns true after creating session). |
| `game/Assets/_Project/Scripts/Runtime/AppSettings.cs` | `MatchLaunchSettings.SaveLanHost`, `SetLastLanFailure`/`ConsumeLastLanFailure`/`ClearLastLanFailure` for failure return-to-menu and host prefill. |
| `game/Assets/_Project/Scripts/Runtime/MatchBootstrap.cs` | Explicit LAN launches abort to menu with a recorded LAN failure if adapter missing/fails on native platforms instead of starting offline bots; clears failure on normal start; `_scoreLimit` stored for rematch. |
| `game/Assets/_Project/Scripts/Runtime/MainMenuBootstrap.cs` | On returning from a match with a consumed LAN failure, opens the LAN page with failure message/prefilled host; resets failure state on scan/select/host/join/begin. |
| `tests/ChaosDoom.Core.Tests/NetworkSessionFlowTests.cs` (new), `NetworkProtocolTests.cs`, `LanProtocolTests.cs` | 437 core tests pass: flow state/failure/messaging tests, v4/lifecycle protocol round-trips and malformed payload rejection, address parser edge cases. |
| `game/Assets/_Project/Tests/PlayMode/LanLoopbackPlayModeTests.cs` | Added 6 P0-5 PlayMode loopback tests covering invalid address, refused host, host close notification, full-session rejection, busy-port host retry, and host+client rematch with new seed. PlayMode suite 22 passed / 3 skipped (25 total). |

**P0-5 review notes**
- No legacy v3 compatibility shim: `MatchProtocol.Version` is 4 and packets with other versions are rejected (`SessionRejected(ProtocolMismatch)` from host or client `ProtocolMismatch` failure). All devices in a match must run the same build.
- Host lobby auto-starts the match on the first client `Connected` event; a host can also start manually before anyone joins. Host simulation does not tick while in the lobby.
- `Retry()` closes/nulls the previous transport before creating a new one; terminal transition clears delayed test packets, touch input and pending presses; `Shutdown()` is sticky via `NetworkSessionFlow.Close`.
- Host `StartHostMatchInternal()` resets accumulators/timers; rematch resets sequences, broadcaster, receiver, prediction and interpolation on both sides and sends the new seed in `MatchRestart`.
- The active menu flow remains `MainMenuBootstrap`; legacy `MainMenu.cs`/`LANMultiplayerMenu.cs` are still unreferenced and untouched.
---

### 3.6 P1-1 - Android release build hardening

| File | Change |
|---|---|
| `game/Assets/_Project/Editor/BuildScript.cs` | Added Android release configuration (IL2CPP + ARM64 only, minSdk 26/targetSdk 36, managed stripping Medium, IL2CPP Release/OptimizeSize, R8 `minifyRelease`, strip engine code); env/arg settings parsing (`CHAOSDOOM_VERSION`/`-chaosVersion`, `CHAOSDOOM_VERSION_CODE`/`-chaosVersionCode`, signing credentials `CHAOSDOOM_ANDROID_KEYSTORE*`/`-chaosAndroid*`); signing fields set only during build and restored in `finally`; new `BuildAndroidAppBundle` (AAB) and `ConfigureAndroidRelease`; adaptive Android icon layer setup from `Branding/Android` sizes 81-432; splash background/logo Sprite setup; actual artifact byte/MiB logging. |
| `game/Assets/_Project/Editor/AndroidLanManifest.cs` | Manifest post-processor now also sets `android:allowBackup="false"` and `android:usesCleartextTraffic="false"` on `<application>`; generalized attribute helper and logging. |
| `game/Assets/_Project/link.xml` (new + `.meta`) | Preserves all `ChaosDoom.Core.Content` types for Newtonsoft reflection under IL2CPP managed stripping. |
| `game/Assets/_Project/Branding/Android/` (new + `.meta`s), `Branding.meta` | Committed adaptive icon foreground/background PNGs for 432/324/216/162/108/81, splash background JPG (1280x720 crop of existing loading art) and splash logo PNG; importer settings controlled by `BuildScript`. |
| `game/ProjectSettings/ProjectSettings.asset` | Persisted Android release settings: targetSdk 36, `AndroidMinifyRelease: 1`, managed stripping Medium, IL2CPP Release/OptimizeSize, adaptive icon texture refs, splash background/logo refs, version 0.1.0/code 1. Signing fields remain default/empty. |
| `.gitignore` | Excludes `*.keystore`, `*.jks`, `*.p12` so signing material stays outside the repo. |
| `README.md` | Documented Android release keystore/version env vars, APK/AAB build commands, release settings and artifact verification commands. |
| `game/Assets/_Project/Scripts/Networking/FusionMatchSession.cs` | Renamed `DrawDebugPanel` to `DrawDesktopHud`, removed internal tick/sequence/ack/packet/prediction telemetry from the player-visible desktop LAN HUD, and replaced client status text `snapshot tick N`/snapshot-result internals with `match live`/`re-syncing match...` so release builds expose no debug panel/overlay. |

**P1-1 review notes**
- Build scripts accept env vars (preferred) or command-line options; secrets are never logged by `BuildScript`. Command-line password options can appear in process lists, so use env vars on shared machines.
- `BuildScript` requires `-buildTarget Android` in batch mode and fails clearly if the active target is not Android or signing/version input is invalid.
- Adaptive icon layer order in Unity's API maps layer 0 to Android `<background>` and layer 1 to `<foreground>`; the first QA build revealed the reversed order and was fixed before the final APK/AAB hashes above.
- `BuildReport.summary.totalSize` is the full build output (symbols/intermediates) and is logged separately as `buildReportSize`; the user-facing size is the actual `.apk`/`.aab` file size (fixes A-13).
- Release builds remain non-development (`BuildOptions.None`); diagnostic logs are not surfaced in UI. Production release keystore creation/backup and Play Console upload are owner actions outside the repository.

---

### 3.7 P2-2 - settings/accessibility slice (2027-01-02)

| File | Change |
|---|---|
| `game/Assets/_Project/Scripts/Runtime/AppSettings.cs` | Added persisted keys/constants/properties for master/music/SFX volume, aim sensitivity (0.4-2.5x), touch button scale (0.75-1.35) and opacity (0.4-1.0), left-handed layout, Show FPS and Keep Screen Awake; clamping, `EnsureLoaded`/`ReloadFromPlayerPrefs`, sleep-policy application, `ResetToDefaults` restoring graphics too; `Initialize` loads prefs and applies sleep policy. |
| `game/Assets/_Project/Scripts/Runtime/ProceduralSfx.cs` | Loop voices store `Kind` and `BaseTarget`; loop targets and one-shot gains apply `MasterVolume` x (`MusicVolume` for menu music, `SfxVolume` for everything else); target updates live when settings change; `StopLoop` clears `BaseTarget`. |
| `game/Assets/_Project/Scripts/Runtime/TouchControls.cs` | Layout scales every button (and rematch radius) by `TouchButtonScale`, mirrors all buttons/stick home horizontally for `LeftHanded`, re-layouts when scale/handedness changes, mirrors the movement stick input zone to the right edge in left-handed mode, scales drag look by `AimSensitivity`, and multiplies stick/button draw opacity by `TouchButtonOpacity`. |
| `game/Assets/_Project/Scripts/Runtime/MainMenuBootstrap.cs` | Replaced separate Controls/Graphics pages with one Settings hub (`MenuPage.Settings`, categories Graphics / Controls / Audio / In-Match): graphics preset cards, touch tuning steppers + handedness segmented control + live touch layout preview, desktop/touch bindings table, audio volume steps + TEST SOUND, Show FPS/Keep Awake toggles, RESTORE DEFAULTS; main nav reduced to SETTINGS / HOTSPOT LAN / QUIT; gear and Escape navigation updated; offline caption says OFFLINE BOTS. |
| `game/Assets/_Project/Scripts/Runtime/MatchBootstrap.cs` | Added pause-menu SETTINGS panel (graphics preset via deferred apply, sensitivity, button size/opacity, left-handed, Show FPS, BACK; Escape backs out one level); mouse look scaled by `AimSensitivity`; smoothed unscaled FPS counter drawn when Show FPS is on; `_pauseSettings` reset on pause/restart. |
| `game/Assets/_Project/Scripts/Networking/FusionMatchSession.cs` | Mouse look in LAN/Fusion session scaled by `AimSensitivity`; smoothed FPS counter drawn in the networked OnGUI HUD when Show FPS is on (no ping measurement exists; Show Ping deferred). |
| `game/Assets/_Project/Tests/EditMode/AppSettingsTests.cs` (+ `.meta`) | 5 EditMode tests for defaults, clamping, PlayerPrefs persistence/reload, reset-to-defaults and out-of-range load clamping; snapshots/restores all quality fields and sleep timeout. |
| `game/Assets/_Project/Tests/PlayMode/TouchSettingsPlayModeTests.cs` (+ `.meta`) | 4 PlayMode tests for left-handed mirroring, button scaling + clamp, look sensitivity scaling and mirrored stick zone; snapshots/restores AppSettings. |
| `README.md`, `docs/POST_MVP_PRODUCTION_ROADMAP.md`, `docs/VALIDATION_REPORT.md` | Documented the settings keys/ranges/behavior, UI changes, P2-2 partial status, test/build results and remaining UNVERIFIED items. |

**P2-2 review notes**
- `Show Ping` was intentionally deferred rather than faked: neither the LAN transport nor the Fusion session computes RTT, and no ping UI exists.
- Pause SETTINGS are available in offline matches; LAN/Fusion sessions show the networked overlay and apply sensitivity/FPS settings, but do not have an in-session pause menu. Graphics changes are queued in `_pendingPauseGraphics` and applied in `Update`; main-menu graphics changes use the existing `_pendingGraphics` pattern.
- Audio volume changes re-target active loops in the next `ProceduralSfx.Update`; one-shots use the current master/SFX gain at play time. Settings persistence uses `PlayerPrefs.Save()` on each change.
- `MatchBootstrap` pause panel intentionally shows only the core fields listed above; Keep Awake and Restore Defaults live in the main Settings hub. No changes were made to `packages/com.chaosdoom.core`.
- Modified/new C# files normalized to LF; new test files received Unity-generated `.meta` files; `game/ProjectSettings/ProjectSettings.asset` and `QualitySettings.asset` changes from test/build runs were reverted before commit.

---

### 3.8 P1-5 - offline bot quality, difficulty tiers and pacing (2027-01-02)

| File | Change |
|---|---|
| `packages/com.chaosdoom.core/Runtime/Simulation/BotDifficulty.cs` (+ `.meta`) | New `BotDifficulty` enum (`Easy=0`, `Normal=1`, `Hard=2`), immutable `BotProfile` struct with `For(difficulty)`, `DisplayName` (`EASY`/`NORMAL`/`HARD`), `Describe`, `TryParseId`, `Clamp`. Tiers scale aim wobble (5.0/3.0/2.5°), burst period/active ticks (56/16, 60/14, 58/15), reposition window (36/30/26), preferred range factor (0.60/0.55/0.52), move/strafe scales (0.95/0.90, 1.00/1.00, 1.00/1.05), ability cadence periods (85/120/100, 75/110/90, 70/100/82 ticks), ability range gate (21/22/24 m) and pickup ranges (health/non-health 14/22, 16/22, 18/24 m). |
| `packages/com.chaosdoom.core/Runtime/Simulation/SimpleBot.cs` | Rewrote steering/decision logic: 9-direction mirrored detour fan (0..±115°) probed at 1.2/2.4/3.8 m, near/far blocked prechecks, grounded stuck detection (`horizontalSpeed < 0.4`) with jump + wider-detour recovery, pickup steering that keeps enemy aim (health below max-restore, half-empty magazine/missing grenade, low fuel; low-health widens health pickup range), climb jump/jetpack for elevated pickups, jetpack when target is higher, spec-aware `CanUseAbility`/`HasAllyInRange` gating (protected target, `spec.Range` for Enemy, living ally in range for Ally, blast radius + 0.75 m for offensive area abilities, airborne requirement, `profile.AbilityRange`), resets `mirrorSign` yaw wobble for symmetry. Removed the dead low-health regroup branch. `Decide(..., BotDifficulty difficulty = BotDifficulty.Normal)` keeps source compatibility. No new per-tick collections. |
| `tools/MatchSim/Program.cs` | Added `--difficulty easy|normal|hard` (aliases `recruit`/`standard`/`veteran`, unknown values fail clearly), prints `Bots: <tier>` in single/batch headers, threads the tier through `RunMatch`/`RunBatch`; `--netcode` remains default Normal. |
| `game/Assets/_Project/Scripts/Runtime/AppSettings.cs` | Added `chaos.bots.difficulty` key, `DefaultBotDifficulty = Normal`, clamped `BotDifficulty` property with `PlayerPrefs.Save()`, load on `EnsureLoaded`, reset in `ResetToDefaults`; uses `BotProfile.Clamp` (fixed from an initial `BotDifficulty.Clamp` compile error caught by Unity). |
| `game/Assets/_Project/Scripts/Runtime/MainMenuBootstrap.cs` | Solo mode strip grows to 124 px with a BOT EASY/NORMAL/HARD selector row (tier buttons write `AppSettings.BotDifficulty`); mode plate shows `BOTS <tier>`; added `ChaosDoom.Core.Simulation` using. |
| `game/Assets/_Project/Scripts/Runtime/MatchBootstrap.cs` | Snapshots `AppSettings.BotDifficulty` into `_botDifficulty` in `StartMatch`; offline/FFA bot loop passes `_botDifficulty` to `SimpleBot.Decide`. |
| `game/Assets/_Project/Scripts/Networking/FusionMatchSession.cs` | Host-authoritative LAN bot loop passes `AppSettings.BotDifficulty` to `SimpleBot.Decide` (same selector/persistence). |
| `tests/ChaosDoom.Core.Tests/BotTests.cs` (new) | 10 tests covering bot profile monotonicity/parse/clamp, deterministic `Decide` and match hashes, difficulty aim difference, mirrored team inputs, fire range/spawn protection, ability range/ally/ultimate/area gating, pickup steering/collection, obstacle detour without sticking on a `WorldGrid`, and full catalog 4v4 match completion with finite state. |
| `game/Assets/_Project/Tests/EditMode/AppSettingsTests.cs` | Added `chaos.bots.difficulty` key snapshot/restore and assertions for default Normal, Hard persistence/readback after reload, reset to Normal, and out-of-range persisted value clamped to Hard. |
| `game/Assets/_Project/Tests/PlayMode/MatchBootstrapPlayModeTests.cs` | Added `Bootstrap_AllBotMatchAdvancesMovesAndFiresAtSelectedDifficulty`: fresh match with `playerControlled=false` and `AppSettings.BotDifficulty=Hard`; checks `_botDifficulty` snapshot, ticking/movement/damage, finite positions/health, and restores setting/destroys root. |
| `README.md`, `docs/01_GDD_Core_Gameplay.md`, `docs/08_TDD_Technical_Architecture.md`, `docs/POST_MVP_PRODUCTION_ROADMAP.md`, `docs/VALIDATION_REPORT.md` | Documented bot tiers, solo selector, MatchSim `--difficulty`, measured pacing/side-bias, netcode replay numbers/hash, and GDD implementation deviations/UNVERIFIED items. |

**P1-5 review notes**
- GDD §11 describes four design tiers (Recruit/Standard/Veteran/Nightmare), 3-8° aim error and 180-450 ms reaction delay. Release 1 ships three selectable offline tiers (**Easy/Normal/Hard** covering Recruit/Standard/Veteran; Nightmare unimplemented), aim wobble **2.5-5.0°**, and models reaction/human pacing through burst/reposition/ability cadence rather than a separate input-latency timer. Ability cooldown inflation (+15% design) is not applied so bots obey the same shared hero rules as players.
- Tactical cover selection is not implemented; bots use `WorldGrid` obstacle probes/detours, height-aware jetpacking/climb jumps, ability range/target gating and pickup steering. Close-match rate is above MatchSim's advisory 60-70% band (Normal 75.5% over 600 matches) but side balance is 49.0/51.0 and timeouts are 0%; the advisory text in MatchSim was left unchanged.
- A temporary tuning sweep set Normal `strafeScale=1.3`; it was reverted to `1.0` so tier ordering stays monotonic (`Easy 0.90 < Normal 1.00 <= Hard 1.05`) before the final 300-match runs and tests.
- `SimpleBot.Decide` remains deterministic for identical seed/state/tick/tier; deterministic wobble uses tick + slot phase and is mirrored by team. No per-tick list/array allocations were added (static offset tables, indexed loops). `BotProfile` is immutable; defaults stay `Normal`.
- MatchSim still does not attach a `WorldGrid`/pickups to its reference Riftyard match; grid detour and pickup tests exercise explicit `WorldGrid`/`PickupState` setups in `BotTests`. Unity PlayMode exercises the baked Riftyard grid through the all-bot smoke.
- LAN/Fusion rules stay host-authoritative: the host's bot loop uses the host's selected difficulty for vacant/offline slots; no protocol/snapshot change. `MatchSim --netcode` replay hash legitimately changed from `0xE1973B8B` to `0x8D75E566` because bot decisions changed; both live and replay match.
- Not rebuilt/validated for P1-5: Android APK/AAB, WebGL, Windows standalone, on-device solo difficulty selector/bot behavior, on-device performance/thermal/battery with the new steering. Listed as UNVERIFIED in §4.

## 4. What is NOT verified (explicit gaps)

| Item | Status |
|---|---|
| Unity EditMode suite after changes | **VERIFIED - 42 passed, 0 failed, 0 skipped** (`game/unity-editmode-p11-final.xml`, re-run after P1-1, 2027-01-01; prior `unity-editmode-p05-final.xml`) |
| Unity PlayMode suite after changes (14 LAN + 8 bootstrap + 3 explicit cloud skips) | **VERIFIED - 22 passed, 0 failed, 3 skipped** (25 total; 3 pre-existing `[Explicit]` Fusion cloud tests; `game/unity-playmode-p11-final.xml`, re-run after P1-1, 2027-01-01; prior `unity-playmode-p05-final.xml`) |
| Unity script import/assembly compile in actual Editor | **VERIFIED** — Unity compiled and ran all EditMode/PlayMode assemblies; logs had nullable/obsolete-API warnings, 0 errors |
| Touch input mapping in network mode (`InputCommand`) | **VERIFIED in PlayMode test** `NetworkSession_CreatesTouchControlsAndMapsTouchToInput`; offline touch HUD rendered on device; physical networked touchscreen/HUD layout still unverified |
| Android release APK + AAB build after P1-1 | **VERIFIED (build/artifact + device smoke) - succeeded 2027-01-01**: signed release APK `101,945,337 bytes` (SHA-256 `2E818B84...8C49`, -8.9% from P0-5 111,936,177 B), AAB `102,298,976 bytes` (SHA-256 `9663F399...616A`); temporary local test release key outside repo; `apksigner` v2 verified, `zipalign` OK, generated Gradle release minify + ARM64 + minSdk 26/targetSdk 36, `aapt2` manifest privacy/permissions/adaptive icon verified, `bundletool validate`/universal APK OK, seven JSON catalogs present; final APK installed/launched on physical device `ZTE Z2352N` (`320545251032`, Android 13/API 33) and passed menu/LAN-page/offline-match/content-catalog smoke with 0 stripping errors. **UNVERIFIED:** two-phone LAN, networked overlays on device, min-spec Android 8/API 26 device, production upload key/Play upload. |
| WebGL rebuild after changes | **VERIFIED for 2026-12-31 artifacts only** - `docs/play` updated and headless-Chrome menu/offline-match smoke test passed (section 2.5). **Not rebuilt after P0-4/P0-5**; WebGL is offline-only and excludes `ChaosDoom.Networking`. |
| Windows standalone rebuild + two-process LAN | **VERIFIED (fresh P0-5 build, 2027-01-01)** - `Build Finished, Result: Success`; fresh `ChaosDoom.Core.dll`/`ChaosDoom.Networking.dll`; two processes connected with protocol v4 and replicated snapshots/inputs; host kill -> client logged `CONNECTION LOST`; invalid/refused/unreachable/busy-port failure logs checked (section 2.6). Desktop overlays/buttons were not visually inspected; those are PlayMode-verified. |
| Physical Android device offline play | **Partially VERIFIED** - final signed release APK installed/launched on `320545251032` (`ZTE Z2352N`, Android 13/API 33, 8 cores/7.4 GB RAM) in landscape 2400x1080; cold launch, main menu, Hotspot LAN page via touch, and an offline TDM match rendered with touch HUD (0 missing-component/stripping errors after `link.xml` fix). In-match movement/look/fire input not exercised; min-spec Android 8/API 26 device still unverified. |
| 2+ Android devices hotspot LAN discovery/manual IP/match | **UNVERIFIED (device)** - only one physical device available (authorized; final APK installed); no two-device hotspot run. Desktop two-process LAN (fresh P0-5 Windows build) + PlayMode loopback verified protocol/session behavior. |
| Touch controls + compact mobile HUD + P0-5 overlays in network mode on device | **Partially verified** - PlayMode input mapping and overlay state flow pass; offline touch HUD rendered on device; physical networked touch, overlay layout/readability, lobby/rematch/failure dialogs remain **UNVERIFIED**. |
| Client prediction/reconciliation/interpolation | **VERIFIED in core + Unity PlayMode loopback** - P0-4: core `PredictionTests` + 396/396 suite; `LanClient_PredictsReconcilesAndInterpolatesUnderLatencyJitterReorder` passes with injected latency/jitter/reorder; headless replay hash `0xE1973B8B` MATCH and pinned core hash `0xB94E9BDD` MATCH |
| Device 2-phone comparison (P0-4 test requirement: local response, correction feel, remote smoothness) | **UNVERIFIED** - only one physical Android device available (device authorized, final release APK installed; no second device, no emulator/AVD, host virtualization disabled). |
| iOS build/test | **UNVERIFIED** - not attempted; no macOS/Xcode in this environment |
| Store signing/AAB/privacy review | **Build-side VERIFIED (P1-1)** - APK/AAB signed with temporary local release test key outside repo, credentials required and restored, R8 minify + stripping, `allowBackup=false`, `usesCleartextTraffic=false`, no `debuggable` manifest flag, adaptive icon/splash; **production upload key and Play Console upload UNVERIFIED** |
| Content catalog smoke on device | **VERIFIED on ZTE Z2352N (Android 13/API 33), 2027-01-01** - final signed release APK installed and launched; all 7 JSON catalogs load from APK `assets/Data/` and drive main menu hero card + match setup (Rook, TDM 4v4, Riftyard) and offline match; 0 catalog/JSON errors in logcat |
| On-device performance/FPS/thermal/memory | **FPS/thermal UNVERIFIED (P1-2)**; one device memory snapshot after offline match: TOTAL PSS 618,786 KB, TOTAL RSS 733,444 KB, GL mtrack 317,100 KB (not a benchmark). P1-1 APK size measured at 101,945,337 bytes |
| P2-2 persistent settings API (`AppSettings`) | **VERIFIED in EditMode tests + on device (2027-01-02)** - defaults, clamping, PlayerPrefs persistence/reload, out-of-range load clamping, reset-to-defaults (47/47 EditMode); on ZTE Z2352N changed values survived force-stop/relaunch and Restore Defaults persisted defaults across another relaunch |
| P2-2 touch layout/sensitivity wiring | **VERIFIED in PlayMode tests + on device (layout/interaction)** - left-handed mirroring, button scaling/clamp, drag sensitivity scaling, mirrored stick zone (PlayMode 26 passed / 0 failed / 3 skipped); Settings live preview mirrored; offline HUD rendered scaled/mirrored controls with 100% opacity; touch look drag rotated camera; left-zone stick moved player right-handed and right-zone stick moved player left-handed. **UNVERIFIED:** subjective touch feel/precision under sensitivity/scale settings |
| P2-2 audio/FPS/Keep Awake wiring | **VERIFIED on device for UI/FPS/KeepAwake (2027-01-02)** - Settings hub all 4 categories rendered and responded; Show FPS OFF/ON immediately removed/restored offline counter (19-27 FPS readings); Keep Screen Awake OFF/ON removed/restored `KEEP_SCREEN_ON` window flag; Restore Defaults reset Master/Music/SFX 50/25/100 -> 100/100/100, Show FPS OFF, Keep Awake ON; pause SETTINGS applied values live. **UNVERIFIED:** audible volume/TEST SOUND output and automated audio-gain test, on-device LAN FPS overlay |
| P2-2 Android APK/AAB builds | **Build-side + device install/launch VERIFIED (2027-01-02)** - APK 101,958,289 bytes SHA-256 `0B4B9C35...D796D` (v2 signed, zipaligned, aapt2 checked); installed/launched on authorized ZTE Z2352N (Android 13, 2400x1080) and passed Settings/offline-match/persistence/KeepAwake/touch checks; AAB 102,311,928 bytes SHA-256 `A2B3AF05...A525` build-verified only (bundletool not re-run; no Play upload) |
| Core `dotnet test` after final edits | **VERIFIED - 447 passed, 0 failed, 0 skipped** (10 new P1-5 `BotTests`; latest release run 2027-01-02; P2-2 run was 437/437 before P1-5 core changes) |
| P1-5 bot quality and difficulty tiers (`BotDifficulty`, `SimpleBot`, `MatchSim --difficulty`, solo selector, `AppSettings.BotDifficulty`) | **VERIFIED in core, MatchSim and Unity PlayMode (2027-01-02)** - 447/447 core tests; 10 `BotTests`; MatchSim 300 matches per tier (Easy 246.2 s/72.3% close/53.3-46.7, Normal 210.0 s/77.3%/47.0-53.0, Hard 154.4 s/70.7%/49.3-50.7), 0% timeouts; second Normal 300-seed run 209.0 s/73.7%/51.0-49.0 (combined 600: 49.0/51.0); `--netcode` replay hash `0x8D75E566` MATCH; BalanceReport diff clean; EditMode 47/47; PlayMode 27 passed/0 failed/3 skipped including `Bootstrap_AllBotMatchAdvancesMovesAndFiresAtSelectedDifficulty`. **UNVERIFIED:** on-device difficulty UI/persistence/bot behavior, Android/WebGL/Windows rebuild after P1-5, on-device bot performance/thermal/battery; tactical cover selection, GDD Nightmare tier and explicit reaction-delay timer not implemented. |
| P1-5 Android APK/AAB rebuild | **NOT RUN / UNVERIFIED after P1-5** - last signed Android artifacts are the 2027-01-02 P2-2 builds, which predate `BotDifficulty`/`SimpleBot` changes. Unity Editor compiled and tested the P1-5 scripts; IL2CPP/device result remains unverified. |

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

**P0-4 commands/results (2026-12-31, on top of `3efbd15`):**
- `dotnet test tests/ChaosDoom.Core.Tests --no-restore` → **396 passed, 0 failed, 0 skipped** (269 ms) after adding `PredictionTests` (11 tests incl. `Prediction_ReassignKeepsInputSequenceMonotonic`), protocol v3 sequence/ack tests, snapshot v5 tests, and weapon multiplier test coverage.
- Temporary Roslyn check `dotnet build C:\Users\swarn\AppData\Local\Temp\opencode\UnityCompileCheck\Check.csproj --no-restore` (Core DLL reference updated to fresh Debug netstandard2.1 build): first attempt failed on missing `ChaosDoom.Core.Numerics`/`Replication` usings in `LanLoopbackPlayModeTests.cs`; fixed; re-run → **Build succeeded, 0 Warning(s), 0 Error(s)**.
- Unity PlayMode batch run: `Unity.exe -batchmode -nographics -projectPath game -runTests -testPlatform PlayMode -testResults unity-playmode-p04.xml -logFile unity-playmode-p04.log` → **result=Passed total=19 passed=16 failed=0 skipped=3**, including `LanClient_PredictsReconcilesAndInterpolatesUnderLatencyJitterReorder` (Passed, 1.522 s) and 16-player soak `hostTicks=96 frames=152 snapshots=61 packets=915 bytes=206790 remoteInputs=1440 rejected=0`.
- Unity EditMode batch run: `... -testPlatform EditMode -testResults unity-editmode-p04.xml -logFile unity-editmode-p04.log` → **result=Passed total=42 passed=42 failed=0 skipped=0**.
- `dotnet run --project tools/MatchSim -c Release -- --netcode` → replay hash **`0xE1973B8B` (live `0xE1973B8B`) MATCH**, reassembly tick 7,245 / last sent 7,245 MATCH, 0 rejected, 44.5 kbit/s per client; keyframe 583 B, delta avg 257.4 B.
- `dotnet run --project tools/MatchSim -c Release -- --count 100` → balance report unchanged (close 61%, 0% timeout, A/B 53/47).
- Not run after P0-4: Android/WebGL/Windows rebuilds, two-process desktop LAN re-run, Android device/two-phone tests (`UNVERIFIED`).
- New run artifacts: `game/unity-editmode-p04.xml`, `game/unity-playmode-p04.xml` (gitignored); logs `unity-editmode-p04.log`, `unity-playmode-p04.log` at repo root (gitignored).


**P0-5 commands/results (2027-01-01, working tree on top of `0ff953b`):**
- `dotnet test tests/ChaosDoom.Core.Tests --no-restore -v q` -> **Passed! Failed: 0, Passed: 437, Skipped: 0, Total: 437, Duration: 350 ms**.
- `dotnet run --project tools/MatchSim -c Release -- --netcode` -> 7,245 ticks (241.5 s); keyframe 583 B; delta avg 257.4 B / median 245 B / p95 397 B / peak 587 B; 4,830 packets; bandwidth 5,568 B/s (44.5 kbit/s) per client; receiver 80 keyframes / 4,750 deltas / 0 rejected; reassembly 7,245 / 7,245 MATCH; replay hash `0xE1973B8B` (live `0xE1973B8B`) MATCH.
- `dotnet run --project tools/MatchSim -c Release -- --count 100` -> average 215.7 s, median 216.0 s, shortest/longest 178.0/250.5 s, close matches 61%, 0% hit limit, Team A/B/draw 53%/47%/0%.
- Unity EditMode batch run (`-testResults unity-editmode-p05-final.xml`) -> **result=Passed total=42 passed=42 failed=0 skipped=0**.
- Unity PlayMode batch run (`-testResults unity-playmode-p05-final.xml`) -> **result=Passed total=25 passed=22 failed=0 skipped=3** (3 pre-existing `[Explicit]` Fusion cloud skips). New P0-5 loopback tests passed: invalid address -> recoverable Failed state + Retry; refused host -> recovery + Retry connects; host close -> client HostClosed notification + Retry reconnects; full session -> SessionRejected(SessionFull) without staying connected; busy port -> HostStartFailed then Retry recovers; host+client rematch -> fresh simulation/seed and client reset.
- `git status`/diff review confirmed temporary test outputs are gitignored; `game/ProjectSettings/ProjectSettings.asset` modifications from test/build runs were reverted.
- Fresh builds: Android first attempt failed on stale `game/.utmp/RelWithDebInfo` CMake cache; cleared it and `BuildAndroid` succeeded (`unity-android-p05b.log`, APK 111,936,177 bytes, 2027-01-01 09:03:56; `aapt2` targetSdk 36/`arm64-v8a`/LAN permissions verified). `BuildWindows` succeeded (`unity-windows-p05.log`, 272 MB, fresh Core/Networking DLLs). WebGL not rebuilt after P0-5.
- Fresh Windows desktop two-process (P0-5 build): host+client protocol v4 connection replicated (`players 2`, host tick 12/snapshots 8/packets 9, client tick 150/keyframes 2/deltas 99/ack 149/pred 1p 49r 2s, 0 rejected), host kill produced client `CONNECTION LOST`; invalid address (`999.1.1.1:47850`, `host:47850:extra`), refused host (`127.0.0.1:47849`), unreachable (`10.255.255.1:47850`) and busy host port (47860) each logged the expected classified failure. Detailed in section 2.6.
- Device install/run remains `UNVERIFIED` (at P0-5 time): attached device `320545251032` stayed `unauthorized`; no emulator/AVD available. The device was later authorized on 2027-01-01 during P1-1 QA and final-build install/launch/content smoke passed (see P1-1 on-device smoke in section 2.7).
- `game/ProjectSettings/ProjectSettings.asset` modifications after test/build runs were reverted.

**P1-1 commands/results (2027-01-01, working tree on top of `ffde7e5`):**
- `ConfigureAndroidRelease` batch run (`unity-android-configure.log`) -> exit 0: IL2CPP/ARM64, minSdk 26/targetSdk 36, managed stripping Medium, R8 minify, IL2CPP OptimizeSize, version 0.1.0 (1), adaptive icon + splash configured.
- Temporary release test key generated outside repo: `keytool -genkeypair -keystore C:\Users\swarn\AppData\Local\Temp\opencode\android-signing\chaosdoom-test.p12 -storetype PKCS12 -alias chaosdoom-test -keyalg RSA -keysize 2048 -validity 10000 -dname "CN=Chaos Doom Test, OU=Local, O=Chaos Doom, C=US"` (test password not recorded in repo).
- Removed stale `game/.utmp/RelWithDebInfo`; signed `BuildAndroid` batch run (`unity-android-p11-final-apk.log`) -> exit 0, `Build Finished, Result: Success`, APK `101,945,337` bytes (97.22 MiB), SHA-256 `2E818B8412118166BF6A396B6B332658BF56A2373997E7140EF7002C8AD28C49` (final rebuild after adding `UnityEngine.PhysicsModule` collider preserves to `link.xml`).
- Signed `BuildAndroidAppBundle` batch run with env signing/version (`unity-android-p11-final-aab.log`) -> exit 0, `Build Finished, Result: Success`, AAB `102,298,976` bytes (97.56 MiB), SHA-256 `9663F3997E9D844F5C4479FB7D7DB32F9BBAD1E7E04CF11CCDCCB0E6AB91616A`; an earlier AAB run also verified `-chaosVersion 0.1.0 -chaosVersionCode 1`.
- Missing signing env test (`unity-android-p11-nosign.log`) -> exit 1 with explicit `Android release builds require signing credentials: keystore path is missing` exception; no artifact overwritten.
- `apksigner verify --verbose --print-certs --min-sdk-version 26 game/Builds/Android/ChaosDoom.apk` -> `Verifies`, v2 scheme true, signer `CN=Chaos Doom Test, OU=Local, O=Chaos Doom, C=US`, cert SHA-256 `e05778465610768dce21a2bad8b20b37aa332d48095929fe0833917a9b1fdd6b`; `zipalign -c -v 4` -> `Verification successful` (exit 0).
- `aapt2 dump badging/permissions/xmltree` -> package `com.chaosdoom.game`, versionCode 1/versionName 0.1.0, minSdk 26/targetSdk 36, `arm64-v8a`, 4 LAN permissions + AndroidX permission, `allowBackup=false`, `usesCleartextTraffic=false`, no `debuggable`, exported launcher only; 7 JSON catalogs under `assets/Data/`; adaptive icon background opaque / foreground transparent confirmed via extracted PNG alpha.
- `bundletool validate --bundle game/Builds/Android/ChaosDoom.aab` -> App Bundle information/base feature module OK; `bundletool dump manifest --bundle` confirmed package/version/API/permissions/privacy/icon; `bundletool build-apks --mode=universal` -> 101,983,517-byte temp `.apks` built at 10:14:47 (SHA-256 `662CE4C9025B8A0E99DE68F419523819ECBC2B156F00ADCBB47BF5E4BD3FB24B`, under temp, not committed).
- Stripping inspection: `Il2CppBackup/il2cppOutput` contains `HeroCatalogData`/`NetworkConfigData`/`AbilityDefinitionData`/`JsonConvert`/`DeserializeObject`; `global-metadata.dat` contains the DTO/namespace strings.
- `dotnet test tests/ChaosDoom.Core.Tests/ChaosDoom.Core.Tests.csproj --nologo --verbosity minimal` -> **437 passed, 0 failed, 0 skipped** (182 ms).
- Unity EditMode/PlayMode runs (`game/unity-editmode-p11-final.xml`, `game/unity-playmode-p11-final.xml`, logs in `game/`) -> **EditMode 42/42 passed; PlayMode 22 passed / 0 failed / 3 skipped (25 total)**.
- `adb devices -l` -> device `320545251032` (`ZTE Z2352N`, Android 13/API 33) became `device` (authorized); uninstalled an earlier test-key install (different cert), installed the final signed release APK (`adb install`, success; final build reinstalled with `adb install -r`, success). Cold launch `am start -W` -> `TotalTime 600 ms` (first), `438 ms` after the collider rebuild, later relaunch `228 ms`; landscape 2400x1080. On-device smoke: main menu rendered (Rook hero card, recruit/XP bar, TDM 4v4 / FFA 16P / TIME 5:00, PLAY); touch opened the HOTSPOT LAN page (TDM/FFA, hero, duration, session name, host IP/join field, SCAN LAN, TCP 47800 / UDP 47801, HOST HOTSPOT / JOIN HOTSPOT); touch on PLAY launched an offline TDM match rendering the arena and touch HUD (FIRE/JET/JUMP/ULT/A1/A2/SLAM/GRENADE/RELOAD/SWAP/MELEE, HEALTH 280/280, FUEL 100/100, MENU/SCORE). Pre-fix logcat showed 27x `SphereCollider` + 14x `CapsuleCollider` `Can't add component because class ... doesn't exist!` from `GameObject.CreatePrimitive`; after the `link.xml` fix logcat had 0 missing-component/stripping errors, only the non-fatal Unity `ClassNotFoundException: com.google.android.play.core.assetpacks.AssetPackManager` probe and a non-fatal legacy `PlayFab login failed` warning. Memory after offline match: TOTAL PSS 618,786 KB / TOTAL RSS 733,444 KB / GL mtrack 317,100 KB. Screenshots/logs under `Temp\opencode\android-device-p11` (not repo).
- Remaining **UNVERIFIED**: two-phone hotspot LAN, in-match touch movement/look/fire feel, networked overlay visuals on device, min-spec Android 8/API 26 device, on-device FPS/thermal/battery, production upload key/Play Console upload (sections 2.7 and 4).
- Artifacts under `game/Builds/Android/` and logs `unity-android-p11-*.log` / `unity-android-configure.log` are gitignored; test keystore stays under `Temp\opencode\android-signing` (not repo).

**P2-2 commands/results (2027-01-02, working tree on top of `f668902`):**
- `dotnet test tests/ChaosDoom.Core.Tests/ChaosDoom.Core.Tests.csproj --nologo --verbosity minimal` -> **Passed! Failed: 0, Passed: 437, Skipped: 0, Total: 437** (927 ms).
- First P2-2 EditMode run -> 47/47 passed; first PlayMode run -> 23 passed / 3 failed / 3 skipped; `TouchSettingsPlayModeTests` reflection lookup used `BindingFlags.NonPublic` only and missed public `TouchButton` fields (`X`); fixed `GetField`/`SetField` to include `BindingFlags.Public`. A subsequent quality-snapshot test-side gap (restoring only shadows/AA/mip/pixel-lights) was fixed to restore all fields set by `GraphicsQuality.Apply` (shadow resolution/distance/cascades, LOD bias, anisotropic filtering, reflection probes, vSync, targetFrameRate).
- Final Unity EditMode run (`editmode-p22-final.xml`) -> **result=Passed total=47 passed=47 failed=0 skipped=0**.
- Final Unity PlayMode run (`playmode-p22-final.xml`) -> **result=Passed total=29 passed=26 failed=0 skipped=3** (3 pre-existing explicit Fusion cloud skips).
- Signed Android final builds with temporary key outside repo (test key path/password not committed): APK `BuildAndroid` -> exit 0, `Build Finished, Result: Success`, 101,958,289 bytes, SHA-256 `0B4B9C356E98CB7E433B8AE2DB0E040493699BEACD2E4234A44B432F987D796D`; AAB `BuildAndroidAppBundle` -> exit 0, `Build Finished, Result: Success`, 102,311,928 bytes, SHA-256 `A2B3AF0590CBAD51EA02818ABB5798F534962DF0656EBB7D87732C67B4DBA525`. An earlier P2-2 APK/AAB attempt was cancelled before completion so the final artifacts were rebuilt from the final source state before commit.
- APK checks: `apksigner verify --verbose --min-sdk-version 26` -> `Verifies`, v2 true, 1 signer; `zipalign -c 4` -> exit 0; `aapt2 dump badging` -> `com.chaosdoom.game` 0.1.0 (1), minSdk 26, targetSdk 36, LAN permissions.
- At initial batch time `adb devices -l` -> `320545251032 unauthorized`; after the user authorized the device, on-device validation was run:
  - `adb install game/Builds/Android/ChaosDoom.apk` -> Success (after uninstalling the earlier different-cert install); activity `com.chaosdoom.game/com.unity3d.player.UnityPlayerGameActivity` launched (`am start -W` -> `Status: ok`, TotalTime 357 ms first / 201 ms later). Splash visible before main menu (manual sample: splash at +6 s, main menu ~+11 s on one cold relaunch).
  - Settings hub touch checks: SETTINGS -> GRAPHICS (LOW/MEDIUM active/HIGH), CONTROLS (1.0x, 100%, 100%, LEFT-HAND toggled and live preview mirrored), AUDIO (Master 50%, Music 25%, TEST SOUND tapped; UI updated), IN-MATCH (Show FPS, Keep Screen Awake, RESTORE). Evidence screenshots 15-25 under `Temp\opencode\android-device-p22`.
  - Pause SETTINGS: MENU -> PAUSED -> SETTINGS; Show FPS OFF/ON removed/restored counter; sensitivity 0.8x->1.0x, size 105%->100%, opacity 80%->100%, LEFT->RIGHT; BACK/RESUME returned to live match (screenshots 10-14, 29-35).
  - Persistence: changed prefs survived force-stop/relaunch (left-handed 105% 80% layout + `22 FPS` overlay; pause SETTINGS showed 0.8x/105%/80%/LEFT/ON); after RESTORE + force-stop/relaunch main menu showed RIGHT-HAND 1.0x/100%/100% and Show FPS OFF / KeepAwake ON; new offline match had no FPS and default layout (screenshots 26-28).
  - KeepAwake: `dumpsys window windows` app attrs had `fl=KEEP_SCREEN_ON ...` ON -> OFF removed flag -> ON restored it.
  - Offline match touch: camera drag rotated view; left-zone stick moved player; LEFT-HAND + rematch mirrored layout and right-zone stick moved player; result overlay TEAM B WINS and REMATCH restarted match (screenshots 29-35).
  - All screenshots/logs remain under `Temp\opencode\android-device-p22\` (not committed); repo artifacts `game/Builds/Android/` are gitignored.

**P1-5 commands/results (2027-01-02, working tree on top of `94580e9`):**
- `dotnet test tests/ChaosDoom.Core.Tests/ChaosDoom.Core.Tests.csproj -c Release --logger "console;verbosity=minimal"` -> **Passed! Failed: 0, Passed: 447, Skipped: 0, Total: 447** (10 new `BotTests`).
- `dotnet run --project tools/MatchSim -c Release -- --count 300 --difficulty easy` -> 246.2 s avg (4:06), 246.7 s median, 204.3/286.6 s shortest/longest, close 72.3% (217/300), hit limit 0.0%, Team A/B 53.3%/46.7%.
- `dotnet run --project tools/MatchSim -c Release -- --count 300 --difficulty normal` -> 210.0 s avg (3:30), 211.7 s median, 171.4/234.5 s, close 77.3% (232/300), 0.0% limit, A/B 47.0%/53.0%.
- `dotnet run --project tools/MatchSim -c Release -- --count 300 --seed 1000 --difficulty normal` -> 209.0 s avg, 209.9 s median, 175.3/237.6 s, close 73.7% (221/300), 0.0% limit, A/B 51.0%/49.0%; combined Normal 600 matches A/B 49.0%/51.0%.
- `dotnet run --project tools/MatchSim -c Release -- --count 300 --difficulty hard` -> 154.4 s avg (2:34), 154.7 s median, 128.9/172.2 s, close 70.7% (212/300), 0.0% limit, A/B 49.3%/50.7%.
- `dotnet run --project tools/MatchSim -c Release -- --netcode` -> 6,181 ticks (206.0 s); keyframe 583 B; delta avg 229.4 B/median 218 B/p95 350 B/peak 467 B; 4,120 packets; bandwidth 4,848 B/s (38.8 kbit/s) per client; receiver 68 keyframes/4,052 deltas/0 rejected; reassembly 6,180/6,180 MATCH; replay hash `0x8D75E566` (live `0x8D75E566`) MATCH.
- `dotnet run --project tools/BalanceReport/BalanceReport.csproj -c Release` -> `Heroes: 20, weapons: 13, abilities: 60, ranks: 7`; `git diff --exit-code docs/generated/BalanceReport.md` -> exit 0.
- Unity EditMode batch run -> exit 0, **total=47 passed=47 failed=0 skipped=0**.
- Unity PlayMode batch run -> exit 0, **total=30 passed=27 failed=0 skipped=3** (3 pre-existing explicit Fusion cloud skips); new `Bootstrap_AllBotMatchAdvancesMovesAndFiresAtSelectedDifficulty` passed. Initial Unity compile failed with `CS0117: 'BotDifficulty' does not contain a definition for 'Clamp'` in `AppSettings.cs`; fixed to `BotProfile.Clamp`, rebuilt and both Unity suites passed.
- `git checkout -- game/ProjectSettings/QualitySettings.asset` reverted line-ending-only churn from the Unity test run; no Android/WebGL/Windows rebuilds were run for P1-5, and on-device checks remain UNVERIFIED.
