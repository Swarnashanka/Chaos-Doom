# Visual Technical Plan

**Date:** 2026-12-31  
**Target:** Polished Android release (plus iOS portability) for Chaos Doom, preserving the existing Riftyard/hero/broadcast-apocalypse identity and all current art/audio assets.  
**Constraint:** $0 tooling; free/open-source only; offline-first; no paid AI subscriptions; Android low/mid devices need a stable 30 FPS floor and 60 FPS on recommended hardware (per original TDD targets).

**Evidence labels:** **VERIFIED** = inspected in repo/artifacts; **UNVERIFIED** = not profiled/measured on device yet; **PLAN** = proposed work.

---

## 1. Current visual state (VERIFIED from code/assets)

### 1.1 Rendering pipeline and arena

- Unity `6000.6.12f1`, **built-in render pipeline** in practice: `RiftyardArt.TexturedMaterialsSupported` requires `GraphicsSettings.currentRenderPipeline is null` and Standard shader; baked arena materials are `Standard` with albedo/normal/metallic-gloss/emission maps; EditMode test `RiftyardArtTests` enforces this.
- `com.unity.render-pipelines.universal` 17.6.0 is in the manifest but no active URP pipeline asset is evidenced; current art assumes Standard/built-in.
- Single arena: **Riftyard** — octagonal scrap-rig deck over a drowned city, central crane mast/service deck, catwalk wheel, containers, tram canopy, freight gantry, outer rails, compactor pit with two ramps, void water.
- Geometry: blockout FBX with **853 mesh renderers**, bounds ~170 × 150 × 39.1 m; **22 imported prop models** baked into prefabs under `Resources/Maps/Riftyard/Models/`; mesh readable for collision.
- Materials: Standard shader; 14 arena keys include deck/steel/rust/container colors/hazard/rift/pit glow/void water/label; emissive maps for RiftCyan/PitRed/Hazard; water has drifting ripple normal.
- Lighting (`RiftyardArt.CreateLighting`): one soft-shadow directional storm sun (intensity 1.2), one unshadowed cool directional fill (0.4), two unshadowed point glow lights (orange pit 3.4/range 26, cyan rift 1.8/range 26); trilight ambient; exponential-squared fog; custom skybox shader `ChaosDoom/Riftyard Sky` with sun direction, storm clouds and cyan rift vortex; runtime reflection mode skybox, 64 px default reflection.
- Props/views in `MatchBootstrap` and `FusionMatchSession` are built at runtime with `GameObject.CreatePrimitive` for pickups, VFX flashes, tracers, projectile/zone views, weapon preview, etc. No `ParticleSystem` usage found in runtime gameplay scripts (module enabled in manifest).

### 1.2 Characters and weapons

- 10 heroes in `heroes.json`; rigged hero prefabs exist for **Rook, Kestrel, Wisp, Lumen** (`Resources/Characters/*_Rigged`), with generated rig/driver code (`CombatantHuman.cs`, `WeaponGripProfiles.cs`, Blender/Python generators under `game/ArtSource/scripts/`).
- Other heroes use fallback/primitive visuals and shared animation drivers.
- Weapon meshes/prefabs exist for catalog primaries (per `WeaponGripProfiles`), with procedural fallback for M1 Tap placeholder.
- Offline match attaches human views with mounted weapons, sidearm swap and melee/heavy/slam animation events (`CombatantHuman` + PlayMode tests).
- **Networked matches do not use these prefabs**: `FusionMatchSession.SyncViews` builds primitive capsule/cylinder/cube views. This is the largest visual parity gap (P1-4).

### 1.3 UI, HUD, menus, audio

- Active menu: IMGUI (`MainMenuBootstrap`) with custom `ChaosDoomBrand` palette/textures, key art, logo, loading screen, graphics preset page, hotspot LAN page (discovery list + manual IP), all generated in logical 720-height space using `TouchControls.UiScale`.
- In-match HUD: IMGUI `MatchBootstrap` with center-bottom health/fuel bars, transparent 3D weapon preview via RenderTexture + dedicated camera, toggled score sheet, touch controls overlay (`TouchControls`), pause/result overlays.
- Network HUD: `FusionMatchSession` now scales by `TouchControls.UiScale`; non-touch keeps the debug/status IMGUI panel, touch-visible builds draw a compact status/score/health/shield/fuel/ammo HUD with LEAVE MATCH plus the shared `TouchControls` overlay during live play. Still lacks offline parity (weapon preview, ability/cooldown cluster, score sheet, match-over/rematch); offline touch HUD rendered on physical ZTE Z2352N during P1-1 smoke, while networked touch HUD/overlays on device are **UNVERIFIED**.
- Audio: `ProceduralSfx` synthesizes fallback clips and loads imported Earshot clips; 29 WAV + 3 OGG assets; spatial/feedback hooks driven by simulation events (`MatchBootstrap.TickFeedback`). Audio settings UI not evidenced for release polish.

### 1.4 Asset budget snapshot (VERIFIED file sizes on disk)

| Asset type | Count | Size |
|---|---:|---:|
| FBX | 47 | 64.2 MB |
| GLB | 6 | 2.3 MB |
| PNG | 135 | 60.5 MB |
| JPG | 81 | 25.9 MB |
| WAV | 29 | 1.7 MB |
| OGG | 3 | 0.7 MB |
| Prefabs | 37 | 1.1 MB |
| Materials | 59 | 0.1 MB |
| Custom shaders | 1 project shader (`RiftyardSky`) + 3 Fusion plugin shaders | small |

Android APK artifact: **111,879,553 bytes (~106.7 MiB)** (2026-12-30). WebGL player `docs/play`: 17 files, ~62.2 MB on disk.

### 1.5 Quality presets (VERIFIED)

`AppSettings.Graphics` persists `Low`/`Medium`/`High` in PlayerPrefs; `GraphicsQuality.Apply` sets shadows (off/hard/all + resolution/distance/cascades), anti-aliasing (0/2/4), pixel lights (1/2/4), LOD bias (0.7/1.2/2), global texture mipmap limit (2/1/0), anisotropic filtering, realtime reflection probes, vSync, target frame rate 60. EditMode tests cover each tier's values.

---

## 2. Visual direction guardrails (PRESERVE)

- Broadcast-apocalypse sport identity: storm-lit scrap rig, warm orange compactor pit vs cyan rift energy, readable silhouettes, chunky industrial materials, broadcast HUD typography/amber-cyan brand palette.
- Do not replace existing asset pipeline or art style wholesale; improve consistency, mobile legibility and frame-time rather than restyling.
- Keep gameplay simulation independent of visuals; all hit/ability feedback must derive from core simulation events/snapshots, not from view-local authority.

---

## 3. Technical objectives and budgets (PLAN)

| Area | Objective | Budget / acceptance |
|---|---|---|
| Frame rate | Stable gameplay on target Android | 30 FPS floor on min-spec (Android 8+, ARM64), 60 FPS on recommended; measure with Unity Profiler on-device (UNVERIFIED until measured) |
| CPU | Keep simulation + view sync + UI under frame budget | Simulation tick 30 Hz in core is small; avoid per-frame allocations in `Update`/`OnGUI`/network view sync; target < 16 ms low tier, < 8 ms high tier view/UI cost |
| Draw calls / batching | Reduce 853+ renderers and 22 props overhead | Target < 400–600 draw calls in arena view (measure first); enable GPU instancing/static batching where materials allow; LODs for props and characters |
| Texture memory | Android GPU memory safe | ASTC compression for Android; max 1024–2048 px for large environment maps (WebGL already downscales to 1024 via `BuildScript.ApplyWebGLTextureBudget`); mipmaps on; reduce unused PNG/JPG imports and duplicate atlases |
| Lighting | Preserve look with mobile cost | 1 shadow-casting directional light on Medium/High; Low disables shadows; keep 2 unshadowed glow points; no additional realtime lights; bake/ambient as needed |
| UI | Readable on phones/tablets/landscape | Safe-area handling, logical 720 layout consistency, touch targets ≥ 44 px, no overlap/notch clipping; IMGUI allocation review or migrate hot HUD to retained UI/canvas if profiling shows GC spikes |
| Audio | Clean mix and feedback | Procedural fallback remains for offline/zero-asset safety; imported clips preferred; duck/limit loops; no per-frame AudioSource allocation |
| Networking visual parity | Same heroes/weapons/arena/fx online/LAN as offline | `FusionMatchSession` uses hero prefabs/weapon mounts (reuse `CombatantHuman`/view factory) and shared VFX pools; remote movement interpolation |

---

## 4. Workstreams

### 4.1 P0 — Networked mode visual & input parity (blocks Android LAN release)

1. **Shared human view factory:** extract hero prefab loading/mounting from `MatchBootstrap` into a reusable `CombatantViewFactory` used by both offline and `FusionMatchSession`; fall back to primitives only for uncatalogued heroes. Include weapon preview HUD parity or a clear network HUD.
2. **Networked touch controls + HUD (implemented in code this pass, verification pending):** `TouchControls` is owned by `FusionMatchSession`, drives `InputCommand`, and a scaled compact status/score/health/shield/fuel/ammo HUD + LEAVE MATCH is drawn on touch-visible builds. Remaining work: device verification, full offline HUD parity, and debug-panel removal.
3. **Snapshot-driven feedback:** drive muzzle flashes, tracers, hits, ability effects, pickups and weapon swap state from snapshot deltas/events. Pool primitive/particle VFX per scene; no `Instantiate`/`Destroy` per shot/event in steady state.
4. **Interpolation:** render remote combatants at interpolated snapshot timestamps (or at least smooth lerp between 20 Hz snapshots) so 20 Hz snapshot rate does not visually judder; local client prediction handles local avatar (P0-4).

### 4.2 P1 — Arena and character optimization

1. **Profile first on device:** Unity Profiler/Frame Debugger capture on a low/mid Android device at Low/Medium/High; record draw calls, batches, SetPass, triangles, GC alloc/frame, memory, thermal throttling after 10 minutes. (Currently **UNVERIFIED**.)
2. **Static batching/instancing:** mark static arena geometry appropriately; combine shared-material props; GPU instancing for repeated containers/rails; atlasing baked textures where resolution permits.
3. **LOD groups:** create LODs for high-poly imported props (22 models) and hero meshes; simple 3-step LOD + culled shadow on distant LODs. Evaluate meshoptimizer offline LOD generation only if Unity built-in simplification is insufficient.
4. **Occlusion/culling:** baked occlusion or camera frustum culling for containers/catwalk/crane; verify no missing geometry popping; don't cull gameplay-visible cover unfairly.
5. **Texture pipeline audit:** ensure Android ASTC, crunch for WebGL, power-of-two sizes, mipmaps, no uncompressed 4K textures; remove unused prototype PNG/JPG duplicates if safe; track texture memory per preset.
6. **Lighting/shadow tuning per preset:** set shadow distance/resolution/cascades already in `GraphicsQuality`; verify on actual devices; consider baking glow/emissive contributions instead of realtime point lights on Low.

### 4.3 P1 — Hero and weapon visual completeness

- Bring the remaining 6 catalog heroes from primitive placeholder to consistent readable silhouettes with either dedicated rigs or shared rig variants + color/armor language; ensure all 10 show appropriate first-person/third-person weapon mounts and swap/melee/jump/jetpack animations.
- Ensure network and offline both use the same hero prefab resolution table and fallback if a prefab is missing.
- Fix any weapon preview RenderTexture leaks/GC (current `MatchBootstrap` destroys preview rig on destroy and caches textures; verify per-match cost).

### 4.4 P1 — UI/UX technical polish

- Apply safe-area insets to IMGUI HUD/menu and touch controls across 16:9, 18:9, 19.5:9, 20:9 and tablets; verify landscape both orientations (AppSettings enforces landscape).
- Touch controls: visual pressed states, adjustable scale/opacity in settings, remapping/left-hand option eventually (P2-2); ensure buttons don't overlap on narrow aspect ratios.
- Menu: wire settings (graphics, audio, sensitivity), reduce legacy uGUI dead code, show LAN host address clearly and copyable/readable on phone.
- Accessibility: colorblind-safe team/health indicators, contrast, text scale, reduced motion option.

### 4.5 P2 — Future visuals

- Procedural noise (FastNoiseLite) only for non-authoritative cosmetic variation if needed; never affects simulation determinism.
- Optional URP migration spike: only if built-in pipeline blocks needed features or performance; cost includes re-authoring Standard materials, custom skybox shader port, and re-running RiftyardArtTests. Do not start during Release 1 stabilization.

---

## 5. Verification plan (tests/checks)

- **Automated:**
  - EditMode: `RiftyardArtTests`, `Kestrel/Lumen/Rook/WispRigTests`, `WeaponAssetTests`, `GraphicsSettingsTests` (existing 40-pass suite historically).
  - PlayMode: `Bootstrap_*` visual/animation tests (existing), network visual parity tests to add when networked views use prefabs, touch controls in network mode test.
  - Core: snapshot/view decoupling tests remain in `ChaosDoom.Core.Tests` (382 passing).
- **Manual/device (must be executed and recorded in `VALIDATION_REPORT.md` before claiming pass):**
  - Android device screenshots of menu, LAN host/join, offline match, network match, pause/result at Low/Medium/High.
  - Profiler captures + 10-minute soak for thermal/frame stability, memory, GC.
  - Multi-device hotspot playtest.
- **Current status:** no device profiling or visual-signoff evidence exists in repo → **UNVERIFIED**.

---

## 6. Performance risks and mitigations

| Risk | Impact | Mitigation |
|---|---|---|
| 853 blockout renderers + 22 imported props in camera | Draw-call/CPU overhead, low-end < 30 FPS | Batch/instancing/LOD/occlusion; profile first; reduce material variants |
| Runtime `Instantiate`/`CreatePrimitive` for VFX/pickups/pooling | GC spikes/hitches | Shared view factory, pools, destroy only on match teardown |
| IMGUI HUD per-frame allocations | GC spikes and battery drain | Measure with Profiler; cache GUIStyles/content, avoid LINQ/string alloc per frame; consider retained Canvas for hot HUD if needed |
| 20 Hz network snapshots without interpolation/prediction | Visible judder/input lag | Interpolation, prediction (P0-4), snapshot rate tuning measured on LAN |
| Large textures (PNG/JPG source sizes ~86 MB) | APK size, VRAM pressure/OOM | ASTC, resolution caps per preset, audit unused assets, strip |
| 4 lights incl. shadows | Fill-rate/GPU cost on mobile | Keep only sun shadowed; presets disable shadows/texture mips; verify with Frame Debugger |
| Playing 16 combatants + VFX on phone | CPU spikes | Pool views, limit per-shot instantiation, cull distant FX, test 16-player FFA on device |
| Network primitive views vs prefab views | Inconsistent look/quality| Unified view factory for both modes |

All performance numbers above are targets until device measurements are recorded.
