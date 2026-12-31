# Validation Report

**Date:** 2026-12-31  
**Scope:** Post-MVP audit + first implementation task **P0-1** (network session teardown / return-to-menu).  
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
Passed!  - Failed:     0, Passed:   382, Skipped:     0, Total:   382, Duration: 153 ms - ChaosDoom.Core.Tests.dll (net10.0)
```
(Re-run after code changes in §2.3 to confirm no core regression — see final result below.)

### 2.2 Unity EditMode / PlayMode test execution — BLOCKED (license) → UNVERIFIED

Attempted command:
```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe" -batchmode -nographics -projectPath game -runTests -testPlatform PlayMode -testResults unity-playmode-after.xml -logFile unity-playmode-after.log
```
Result:
- No test XML was produced (`unity-playmode-after.xml` absent).
- `unity-playmode-after.log` reports licensing failure:
  - `Code 10 while verifying Licensing Client signature ...`
  - `Error: Access token is unavailable; failed to update`
  - `No valid Unity Editor license found. Please activate your license.`
  - `Application will exit with return code 198`
- Therefore Unity compilation, EditMode tests, PlayMode tests, and new Unity test execution are **UNVERIFIED for this pass**. Unity Hub/license activation is required before relying on them.
- Historical pre-change Unity results in workspace (NOT current validation):
  - `unity-editmode.xml` (2026-12-28): 40 passed, 0 failed, 0 skipped.
  - `unity-playmode.xml` (2026-12-28): 9 passed, 0 failed, 3 skipped (skipped = 3 Fusion cloud `[Explicit]` tests).
  - `unity-android-build.log` / `unity-webgl-build.log` (2026-12-28): build finished successfully; artifacts timed 2026-12-30.

### 2.3 Compile verification without Unity Editor — PASSED (auxiliary, not a replacement for Unity)

Because Unity license was unavailable, a temporary .NET SDK project outside the repo was created at `C:\Users\swarn\AppData\Local\Temp\opencode\UnityCompileCheck\Check.csproj` compiling:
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

---

## 3. Code changes in this pass (P0-1)

| File | Change |
|---|---|
| `game/Assets/_Project/Scripts/Runtime/NetworkBoot.cs` | Added `NetworkBoot.StopNetworked` (`Action?`) teardown delegate alongside `StartNetworked`, preserving Runtime→Networking decoupling. |
| `game/Assets/_Project/Scripts/Networking/FusionNetworkBootstrap.cs` | Registered `StopNetworked = StopSession`; `StopSession` iterates live `FusionMatchSession` instances and calls `Shutdown()`. |
| `game/Assets/_Project/Scripts/Networking/FusionMatchSession.cs` | Added idempotent `Shutdown()` (dispose LAN transport, shutdown running Fusion runner asynchronously with exception catch, disable and destroy session GameObject), `_shutdownRequested` guard, defensive `OnDestroy` cleanup, post-`await StartGame` shutdown guard, and network HUD `LEAVE MATCH` button calling `MatchBootstrap.ExitToMenu()` (or `Shutdown()` if none). |
| `game/Assets/_Project/Scripts/Runtime/MatchBootstrap.cs` | Made `ExitToMenu()` public; added `StopNetworkedSession()` calling `NetworkBoot.StopNetworked`; called from `ExitToMenu()` and `OnDestroy()`. |
| `game/Assets/_Project/Tests/PlayMode/LanLoopbackPlayModeTests.cs` | Added 3 PlayMode tests: shutdown disposes transport + allows same-port rehost; `NetworkBoot.StopNetworked` destroys LAN session; networked `MatchBootstrap.ExitToMenu()` stops session and match. |
| `docs/POST_MVP_AUDIT.md`, `docs/LAN_NETWORKING_ARCHITECTURE.md`, `docs/DEPENDENCY_EVALUATION.md`, `docs/VISUAL_TECHNICAL_PLAN.md`, `docs/POST_MVP_PRODUCTION_ROADMAP.md`, `docs/VALIDATION_REPORT.md` | New required post-MVP documentation. |

### Review notes
- `ChaosDoom.Runtime` still does not reference `Fusion.Unity`/`ChaosDoom.Networking` (delegate bridge only).
- `FusionMatchSession.Shutdown()` is safe to call multiple times; `OnDestroy` reuses the same cleanup path without destroying recursively.
- `MatchBootstrap.OnDestroy` can call `StopNetworkedSession` after `ExitToMenu` already did; `_networkSessionActive` is cleared before invoking delegate, so it is a no-op second time.
- `MatchBootstrap.ExitToMenu` existing test used reflection; public visibility does not break it.
- `StartSessionAsync` checks `_shutdownRequested` after `await runner.StartGame` to prevent a late async completion re-enabling a closed session.
- New network HUD button uses IMGUI; it is a minimal unblock control, not the final mobile HUD (P0-2 will replace it with touch controls/full HUD).

---

## 4. What is NOT verified (explicit gaps)

| Item | Status |
|---|---|
| Unity EditMode suite after changes | **UNVERIFIED** — blocked by license |
| Unity PlayMode suite after changes, including 3 new tests | **UNVERIFIED** — blocked by license |
| Unity script import/assembly compile in actual Editor | **UNVERIFIED** — Roslyn compile check passed, Editor not run |
| Android APK rebuild after changes | **UNVERIFIED** — not built this pass |
| WebGL rebuild after changes | **UNVERIFIED** — not built this pass |
| Physical Android device offline play | **UNVERIFIED** — no device run |
| 2+ Android devices hotspot LAN discovery/manual IP/match | **UNVERIFIED** — no device run |
| 8–16 player LAN load / soak / disconnect / rejoin | **UNVERIFIED** — no test run |
| Touch controls in network mode | **UNVERIFIED / not implemented** — P0-2 |
| Client prediction/reconciliation/interpolation | **UNVERIFIED / not implemented** — P0-4 |
| iOS build/test | **UNVERIFIED** — not attempted |
| Store signing/AAB/privacy review | **UNVERIFIED** — P1-1 |
| On-device performance/FPS/thermal/memory | **UNVERIFIED** — P1-2 |
| Core `dotnet test` after final edits | See final run output below |

---

## 5. Final command log

- `dotnet test tests\ChaosDoom.Core.Tests\ChaosDoom.Core.Tests.csproj --nologo --verbosity minimal` → **382 passed, 0 failed, 0 skipped** (final re-run after edits: 382 passed, 0 failed, 0 skipped, Duration 133 ms).
- Temporary Roslyn check project build → **Build succeeded, 0 Warning(s), 0 Error(s)**.
- Unity PlayMode batch test attempt → **exit code 198, license failure, no test XML**.
- `git diff --check` / diff review → performed before commit (see commit).
