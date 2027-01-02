# Dependency Evaluation

**Date:** 2026-12-31  
**Budget constraint:** $0 / free-open-source only; no paid AI/cloud subscriptions; do not expose secrets; do not install Godot/Unreal skills or plugins into Unity.  
**Scope:** Every external reference/package in or requested by the post-MVP directive, plus the current Unity package set and skill set.

Evidence labels: **VERIFIED** (inspected in repo/license fetched), **UNVERIFIED** (not confirmed in this environment), **RECOMMENDATION**.

---

## 1. Engine and installed Unity packages (VERIFIED from `game/Packages/manifest.json` and `ProjectSettings/`)

| Package / component | Version / state | Used by | Evaluation / recommendation |
|---|---|---|---|
| Unity Editor | `6000.6.12f1` | Project | Current target; CI/Unity tests need an activated license (this pass blocked by licensing). **Keep.** |
| `com.chaosdoom.core` | local `file:../../packages/com.chaosdoom.core` | Runtime + Unity + .NET | Engine-independent rules package; no external deps; keep as single source of truth. **Keep.** |
| `com.unity.render-pipelines.universal` | `17.6.0` | Package present; active code expects built-in Standard (`RiftyardArt.TexturedMaterialsSupported`) and project has no assigned URP pipeline asset evidence | Visuals currently built-in pipeline with custom skybox shader. **Do not migrate mid-release** unless profiler proves need; either assign/configure URP deliberately in a measured spike (P1-2) or remove unused package later to reduce import surface. |
| `com.unity.inputsystem` | `1.20.1` | Package present; current code uses legacy `UnityEngine.Input` (`Input.GetKey`, `Input.GetAxisRaw`, `Input.touches`, `Input.multiTouchEnabled`) | Works today. For controller/touch rebind work (P2-2), migrate deliberately; don't mix both input paths silently. **Keep for now.** |
| `com.unity.cinemachine` | `6.6.0` | Package present; active camera is custom `MatchBootstrap`/`FusionMatchSession` boom code | Not required by current gameplay. **Optional for P0-4 camera polish; remove if unused after release.** |
| `com.unity.ugui` | `2.6.0` | Legacy `MainMenu`/`LANMultiplayerMenu` only; active UI is IMGUI | Keep while legacy files exist; remove with stale-menu cleanup (P2-1) if confirmed unused. |
| `com.unity.nuget.newtonsoft-json` | `3.2.2` | JSON catalog loading | Keep; standard, license compatible (MIT). P1-1 release stripping: package `link.xml` plus `game/Assets/_Project/link.xml` preserve `ChaosDoom.Core.Content` DTOs under IL2CPP Medium stripping; generated IL2CPP output verified to retain catalog types and `JsonConvert`/`DeserializeObject`; on-device catalog smoke **VERIFIED** on ZTE Z2352N (Android 13/API 33, 2027-01-01). P1-1 device QA also found `UnityEngine.PhysicsModule` colliders (`SphereCollider`, `CapsuleCollider`, `BoxCollider`, `MeshCollider`) are added at runtime by `GameObject.CreatePrimitive` and were stripped; all four are now preserved in `link.xml` and the final release rebuild ran with 0 missing-component errors. |
| `com.unity.nuget.mono-cecil` | `1.10.2` | Tooling/CEcil dependency | Keep if tooling uses it; not a runtime feature. |
| `com.unity.test-framework` | `1.8.0` | EditMode/PlayMode tests | Keep; required for release verification. |
| Unity modules (`androidjni`, `animation`, `audio`, `imgui`, `jsonserialize`, `particlesystem`, `physics`, `ui`, `uielements`, `unitywebrequest`) | `1.0.0` | Build/runtime | Built-in modules; keep. Note particlesystem module is enabled but project VFX currently uses runtime primitives rather than ParticleSystems. |
| Photon Fusion 2.1 | Local `game/Assets/Photon/Fusion` (assemblies `Fusion.*.dll`, asmdef refs) | Online host/server/client | License/EULA not vendored in repo; requires free Photon App ID and cloud service for online tests. Hotspot LAN does **not** use Photon. **Keep optional for online; not required for offline/LAN.** |
| PlayFab SDK | `PlayFab.dll` in Unity package cache/assemblies | `PlayFabSession` non-blocking background login | Free tier external service; game is playable offline if unreachable. **Keep optional; verify title config and privacy policy before release.** |
| `com.chaosdoom.core` .NET tests | net10.0 | CI/local | Runs without Unity; fastest regression loop. **Keep.** |

**Secrets check (VERIFIED):** `game/Assets/_Project/Data/network.json` contains a Fusion App ID and PlayFab Title ID. These are public client identifiers embedded in builds, as documented in `NetworkConfigData.cs`; no private secret key was found in repo inspection. Do not add PlayFab developer secret keys or Photon webhook secrets to the repo.

---

## 2. Requested third-party references

### 2.1 `gamedev-skills/awesome-gamedev-agent-skills`

- **Status:** **ADOPTED** in repo at commit `87a50afff22be42be0deb8f60c85fac1189794e4` (pinned in `skills-lock.json`, 27 skills copied under `.agents/skills/`, `AGENTS.md` requires router-first workflow).
- **License (VERIFIED via upstream `LICENSE`):** Apache License 2.0, Copyright 2026 Abhishek Barali and contributors. Redistribution/derivative notices must be preserved if `.agents/skills` content is redistributed; repository currently copies skill files without a vendored `LICENSE`/`NOTICE` under `.agents/` — **add upstream license/attribution file when convenient** (P2 docs compliance).
- **Maintenance/quality:** Markdown workflow skills, no runtime dependencies, zero cost; commit pinned so updates are deliberate via `npx skills update`.
- **Relevance to Chaos Doom:** high for Unity workflow guidance (router, unity-csharp-scripting, unity-build-pipeline, performance-optimization, game-ui-ux, etc.).
- **Risks:** skills are guidance, not code; some are Godot/Unreal/other-engine oriented — only read applicable sections and do not install Godot/Unreal skills into Unity (as already enforced). No runtime/build impact.

### 2.2 `meshoptimizer` (zeux/meshoptimizer)

- **License (VERIFIED via upstream `LICENSE.md`):** MIT License, Copyright 2016–2026 Arseny Kapoulkine.
- **What it solves:** mesh simplification/LOD generation, vertex cache/fetch optimization, overdraw reduction, compression.
- **Unity/Android relevance:** available as C++ source/library and community C# bindings; can be used offline in the asset pipeline to generate LOD meshes for the 22 imported Riftyard props and hero/weapon meshes, or as a native plugin for runtime compression (not needed initially).
- **Upstream agent skill:** none found; no skill to install.
- **Recommendation:** **EVALUATE LATER / pipeline-only (P1-2).** Do not add a runtime native plugin until profiler evidence shows vertex/draw-call pressure on target Android devices. If adopted, use offline LOD generation and commit generated assets with attribution/license file; prefer Unity's built-in LOD/import settings first.

### 2.3 `FastNoiseLite` (Auburn/FastNoiseLite)

- **License (VERIFIED via upstream `LICENSE`):** MIT License, Copyright 2020 Jordan Peck and contributors.
- **What it solves:** lightweight deterministic noise for procedural textures, sky/water variation, terrain decoration.
- **Unity/Android relevance:** small C# code, easy integration; but Chaos Doom's arena art is authorization-designed and baked; simulation determinism does **not** need noise, and procedural noise at runtime adds cost/variation risk.
- **Upstream agent skill:** none found.
- **Recommendation:** **DEFER / not adopted.** Use only if future maps require procedural variation; keep out of authoritative simulation to preserve deterministic replays. If adopted, vendor single-file C# with MIT notice and no network/telemetry.

### 2.4 "claude-skills" inspiration link

- **Status:** URL not present in this workspace snapshot and web search was unavailable (`HTTP 402` payment requirement in this environment). **UNVERIFIED** upstream identity/license/content.
- **Evaluation:** Treat as workflow inspiration only. Do not copy text/code into the repository without verifying license and adding attribution. The project already has a pinned, licensed skill set via `gamedev-skills/awesome-gamedev-agent-skills`; no runtime dependency is needed.
- **Recommendation:** **DO NOT VENDOR**, reference-only until license/content verified.

### 2.5 OpenJarvis

- **Status:** No repository reference, URL, or pinned version in workspace; web search unavailable. **UNVERIFIED** what project/version is intended.
- **Evaluation:** If this refers to a local AI/agent assistant/tooling project, it is **not a game runtime or Android dependency** and is not needed for offline/LAN release. Any integration would need security/privacy review, licensing review, and must not require paid AI subscriptions or embed credentials. Do not add to Unity project or build.
- **Recommendation:** **REJECT for Runtime 1 / evaluate only as optional developer tooling after review.** Mark UNVERIFIED until exact upstream URL/commit is supplied.

### 2.6 Godot (engine, skills, plugins)

- **Constraint:** Directive explicitly forbids installing Godot/Unreal skills or Godot plugins into this Unity project (and `AGENTS.md` preserves that). **VERIFIED compliance:** `.agents/skills` contains engine-neutral + Unity/other references, but no Godot runtime/plugin is referenced by Unity code; project is Unity 6000.6.12f1.
- **Why referenced:** `ChaosDoom.Core` is engine-independent and could target Godot in a future portability experiment, and some vendored skills include Godot examples (e.g., input/audio/camera mappings). Reading those examples is fine; copying Godot APIs into Unity scripts is not.
- **Recommendation:** **NO Godot adoption for Release 1.** Keep core engine-neutral; only consider a separate experimental Godot project outside `game/` if explicitly requested. Never install Godot packages/plugins in `game/`.

---

## 3. Other potential dependencies (not required now)

| Candidate | Need | Decision |
|---|---|---|
| Photon Fusion cloud | Online scalable matches | Optional existing path; costs/limits depend on Photon plan; not used for LAN/offline. Keep LAN as zero-cost release path. |
| PlayFab | Accounts/leaderboards/economy backend | Optional existing login; offline first. No paid infra required for Release 1. |
| Unity Addressables / AssetBundles | Content updates | Not needed; adds complexity; defer. |
| ECS/DOTS | Large-scale simulation/render perf | Core simulation is small-scale (16 combatants at 30 Hz); no evidence needed; defer. |
| Native mesh/LOD plugins | Android visual performance | Use Unity built-in LOD/importer/stripping first; meshoptimizer only if profiled. |

---

## 4. Dependency hygiene actions

1. Keep `skills-lock.json` pinned; add upstream Apache-2.0 license text/attribution for the vendored skills (P2 docs/compliance).
2. Document/verify Fusion/PlayFab terms before any paid or public online launch; do not commit secret keys.
3. Remove or explicitly justify unused Unity packages (`Cinemachine`, legacy uGUI, URP) during P1 cleanup after checking for hidden dependencies.
4. Any new third-party asset/library must record: license text, source URL/commit, offline availability, Unity/Android compatibility, and whether it adds a runtime plugin; prefer MIT/Apache-2.0 and vendored source with notice.
5. Keep `ChaosDoom.Core` dependency-free; keep `ChaosDoom.Runtime` free of Fusion references via `NetworkBoot`.
6. Release signing material (keystore/passwords) is not a dependency to vendor; keep it outside the repository and inject through `CHAOSDOOM_ANDROID_*` env vars/args. `.gitignore` excludes `*.keystore`, `*.jks`, `*.p12`; `BuildScript` restores signing fields after each build (P1-1 verified).
