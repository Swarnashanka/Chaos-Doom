# 08 — Technical Design Document (TDD)

**Version:** 1.0  
**Owner:** Technical Director  
**Stack:** Unity 6 LTS + URP, Photon Fusion 2.1 (Server Mode), PlayFab, Azure  
**Status:** Architecture approved for MVP

---

## 1. Technical Goals

1. **Server-authoritative** combat, economy, progression, and match results.
2. **Mobile-first performance:** 30 FPS floor on low-end Android, 60 FPS on recommended devices.
3. **Predictable netcode:** responsive local movement at 100–180 ms ping, with server reconciliation.
4. **Scalable to 1M registered players** without re-architecting.
5. **Lean 3-person team workflow:** data-driven content, automated builds, managed services.
6. **Fair monetization:** no client authority over entitlements or currency.
7. **Fast iteration:** remote config, feature flags, hotfixable balance, staged rollouts.

## 2. Non-Goals for v1.0

- 16v16 or battle royale.
- Cross-session persistent open world.
- User-generated maps.
- Real-time destructible terrain (pre-fractured props only).
- Full physics prediction for every prop.
- Kernel-level anti-cheat.
- PC/console launch (architecture is portable, but mobile is the target).

---

## 3. Platform Targets

| Platform | Minimum | Recommended | Notes |
|---|---|---|---|
| Android | API 26 (8.0), 3 GB RAM, Snapdragon 660 / Exynos 9611 class | API 31+, 6 GB RAM, Snapdragon 778G+ | ARM64 IL2CPP only |
| iOS | iPhone 8 / iOS 15 | iPhone 12+ / iOS 17 | Metal, ARM64 |
| Graphics | Vulkan 1.0 or GLES 3.1 | Vulkan 1.1+ | GLES fallback on old devices |
| Storage | 2.5 GB install | 4 GB after content | Addressables downloads |
| Network | 3G / 4G, 150 ms RTT | Wi-Fi / 5G, <80 ms | Region-based servers |
| Input | Touch | Touch + controller | Bluetooth/USB controller |

### 3.1 Render Pipeline

- **URP Forward renderer** on mobile (Forward+ is not used on low-end devices); 1 directional light, baked GI, no real-time GI.
- Render scale: 0.75–1.0 dynamic resolution; 720p internal on low-end, 1080p on high-end.
- MSAA off on low-end; 2× on high-end.
- HDR off on low-end; on high-end.
- Shadows: blob/contact shadows on low-end; 1 cascade on high-end.
- Post-processing: color grading, vignette, bloom (quality tiers); no SSAO on low-end.

### 3.2 Build Configuration

- **Android:** IL2CPP, ARM64, Vulkan primary, GLES3 fallback, ASTC, target API 35+, min API 26, AAB.
- **iOS:** IL2CPP, Metal, ARM64, iOS 15+, bitcode off (deprecated), App Store.
- **Server:** Linux Dedicated Server build, headless, no graphics, 64-bit.
- **Scripting backend:** IL2CPP for all release builds.
- **Managed stripping:** High + link.xml for reflection-used types.
- **Development builds:** never shipped; separate package IDs.

### 3.3 Unity Packages

| Package | Purpose |
|---|---|
| Universal Render Pipeline | Rendering, quality tiers |
| Input System | Touch, controller, remapping |
| Addressables | Maps, cosmetics, remote content |
| Localization | 7 launch languages |
| Cinemachine | Camera rigs, spectator free cam |
| Unity Test Framework | EditMode/PlayMode tests |
| Unity Mathematics / Collections | Hot-path math, native containers |
| Unity Profiling Core / Memory Profiler | Performance validation |
| Photon Fusion 2.1 | Netcode |
| PlayFab SDK | Auth, economy, stats, leaderboards |
| Vivox SDK | Voice chat |
| Unity Cloud Diagnostics / Sentry | Crash and error reporting |
| Facebook/Google/Apple SDKs | Platform auth and billing only |

### 3.4 External Services

- Azure Functions, Azure SQL, Azure Redis, Azure Blob, Azure Service Bus, Azure Data Explorer, Azure CDN, Azure Front Door.
- PlayFab Multiplayer Servers for dedicated game-server allocation.
- GitHub Actions + Unity Build Automation for CI.
- Steam? No. PC is out of scope for v1.0.

---

## 4. System Architecture

### 4.1 Layered Architecture

```
┌─────────────────────────────────────────────────────────────┐
│ Presentation: UI, HUD, Camera, Audio, VFX                    │
├─────────────────────────────────────────────────────────────┤
│ Meta: Home, Heroes, Loadout, Store, Pass, Social, Profile    │
├─────────────────────────────────────────────────────────────┤
│ Networking: Fusion Runner, NetInput, Prediction, Validation  │
├─────────────────────────────────────────────────────────────┤
│ Gameplay: Movement, Combat, Abilities, Physics, Modes        │
├─────────────────────────────────────────────────────────────┤
│ Data: ScriptableObjects, Catalogs, Remote Config, Save       │
├─────────────────────────────────────────────────────────────┤
│ Core: Events, State Machine, Services, Utilities, Pooling    │
├─────────────────────────────────────────────────────────────┤
│ Backend: PlayFab, Azure Functions, Matchmaker, Telemetry     │
└─────────────────────────────────────────────────────────────┘
```

**Dependency rule:** lower layers never reference upper layers. Gameplay never references UI. Networking references Gameplay for authoritative simulation, not the reverse. UI reads state through interfaces/events.

### 4.2 Assembly Definitions

| Assembly | Depends on | Contents |
|---|---|---|
| `ChaosDoom.Core` | — | Events, service locator, state machine, pooling, math, extensions |
| `ChaosDoom.Data` | Core | ScriptableObject definitions, IDs, catalogs, serialization |
| `ChaosDoom.Gameplay` | Core, Data | Movement, combat, abilities, physics, modes, bots |
| `ChaosDoom.Networking` | Core, Data, Gameplay | Fusion behaviours, input, prediction, validation, match flow |
| `ChaosDoom.Meta` | Core, Data | Profile, progression, store, pass, quests, social |
| `ChaosDoom.Backend` | Core, Data | PlayFab client, Azure Functions client, auth, telemetry |
| `ChaosDoom.UI` | Core, Data, Meta, Networking | UGUI HUD, UI Toolkit menus, binding |
| `ChaosDoom.Bootstrap` | All | Scene bootstrap, service registration |
| `ChaosDoom.Editor` | All | Custom inspectors, validators, build tools |
| `ChaosDoom.Tests.EditMode` | All | Unit tests (implemented as `ChaosDoom.EditMode.Tests`) |
| `ChaosDoom.Tests.PlayMode` | All | Play mode and network tests (implemented as `ChaosDoom.PlayMode.Tests`) |

**Rule:** `Gameplay` must compile without Fusion. The server simulation can run in a local test harness. Fusion is an adapter around gameplay.

### 4.3 Bootstrap and Services

`Bootstrap.unity` is the first scene. It creates persistent services:

- `GameBootstrapper`
- `ServiceRegistry` (lightweight, explicit; no reflection-heavy DI)
- `AuthService` (PlayFab)
- `ConfigService` (title data + remote config)
- `ContentService` (Addressables)
- `AudioService`
- `UIManager`
- `TelemetryService`
- `MatchFlowService`
- `FeatureFlagService`
- `LocalizationService`
- `NetworkLauncher`

`Bootstrap` never unloads. `MainMenu` and `Match` are additive.

### 4.4 Game State Machine

```
Boot
 → Login
 → Home
 → Queue
 → HeroSelect
 → Loading
 → Match
 → Results
 → Home
```

- States are explicit; transitions are guarded.
- Match state is server-owned; client mirrors with prediction and reconciliation.
- App backgrounding pauses UI/meta, not the match; reconnect flow handles interruptions.

---

## 5. Unity Project Structure

```
ChaosDoom/
├── Assets/
│   └── _Project/
│       ├── Art/
│       │   ├── Characters/
│       │   │   ├── Rook/
│       │   │   ├── Kestrel/
│       │   │   └── ...
│       │   ├── Environments/
│       │   │   ├── Riftyard/
│       │   │   ├── EmberSpire/
│       │   │   └── ...
│       │   ├── Props/
│       │   ├── VFX/
│       │   ├── UI/
│       │   ├── Materials/
│       │   └── Textures/
│       ├── Audio/
│       │   ├── Music/
│       │   ├── SFX/
│       │   ├── VO/
│       │   └── Mixers/
│       ├── Data/
│       │   ├── Heroes/
│       │   ├── Weapons/
│       │   ├── Abilities/
│       │   ├── Grenades/
│       │   ├── Maps/
│       │   ├── Modes/
│       │   ├── Cosmetics/
│       │   ├── Quests/
│       │   ├── Pass/
│       │   └── Progression/
│       ├── Prefabs/
│       │   ├── Core/
│       │   ├── Gameplay/
│       │   ├── Network/
│       │   ├── UI/
│       │   └── VFX/
│       ├── Scenes/
│       │   ├── Bootstrap.unity
│       │   ├── MainMenu.unity
│       │   ├── Match.unity
│       │   └── Maps/ (additive)
│       ├── Scripts/
│       │   ├── Core/
│       │   ├── Data/
│       │   ├── Gameplay/
│       │   │   ├── Movement/
│       │   │   ├── Combat/
│       │   │   ├── Abilities/
│       │   │   ├── Physics/
│       │   │   ├── Modes/
│       │   │   └── Bots/
│       │   ├── Networking/
│       │   │   ├── Fusion/
│       │   │   ├── Prediction/
│       │   │   ├── Validation/
│       │   │   └── MatchFlow/
│       │   ├── Meta/
│       │   ├── Backend/
│       │   ├── UI/
│       │   ├── Social/
│       │   ├── Editor/
│       │   └── Tests/
│       ├── Settings/
│       │   ├── URP/
│       │   ├── Input/
│       │   ├── Addressables/
│       │   └── Quality/
│       └── UI/
│           ├── Layouts/
│           ├── Styles/
│           └── Sprites/
├── Packages/
├── ProjectSettings/
├── Server/
│   ├── ChaosDoom.Server/
│   ├── Dockerfile
│   └── server-config.json
├── Tools/
│   ├── BalanceExporter/
│   ├── ContentValidator/
│   └── LoadTestBots/
├── Docs/
└── .github/
    └── workflows/
```

### 5.1 Scene Responsibilities

| Scene | Loaded | Contents |
|---|---|---|
| `Bootstrap` | Always | Services, UI root, audio, config |
| `MainMenu` | Additive | Home, heroes, store, social |
| `Match` | Additive | Network runner, match manager, HUD |
| `Maps/<Map>` | Additive | Geometry, spawns, hazards, props |
| `Tutorial` | Standalone | Scripted onboarding |

- Maps are Addressable scenes loaded additively on client and server.
- Match scene contains no map-specific references; map data comes from a `MapDefinition`.
- Cosmetic skins are Addressable variants loaded at runtime.

### 5.2 Data-Driven Content

Every gameplay object has a stable **content ID**:

```
hero.rook
weapon.vk7_chatter
ability.rook.bulwark_bash
map.rift_yard
mode.tdm
cosmetic.skin.rook.construction
```

- ScriptableObjects author data in the editor.
- A build step exports JSON catalogs for server and backend validation.
- The server loads the same catalogs (or a signed subset) to validate damage/cooldowns.
- Remote config can override tuning values, not content IDs.
- Content IDs never change after release; deprecate, don't reuse.

### 5.3 Addressables

- Groups: `Core`, `Maps`, `Heroes`, `Cosmetics`, `Audio`, `Localization`.
- Remote catalog on CDN; cached locally.
- Preload core UI/heroes at boot; stream map/cosmetics during hero select.
- Memory budget: 400 MB high-end, 220 MB low-end.
- Unload unused map assets after results.

---

## 6. Networking Architecture

### 6.1 Topology Decision

**Photon Fusion 2.1, Server Mode, dedicated headless servers.**

Why:

- Full server authority for competitive integrity.
- No host advantage or host migration.
- Client-side prediction for responsive movement.
- Tick-based simulation and lag compensation.
- Fits 4v4 team (8-player) and 16-player FFA matches within the 30 Hz mobile budget.
- Horizontal scaling via match-server orchestration.

Fusion is the online/dedicated-server topology. It is not using shared mode
(client authority) or peer-to-peer region relays for online play. The separate
hotspot/LAN demo path uses a direct authoritative host over local TCP when all
devices share one hotspot or Wi-Fi network with no internet (see 6.3).

### 6.2 Network Flow

```
1. Client logs into PlayFab.
2. Client requests queue entry (mode, region, party, MMR).
3. Matchmaker forms a match and reserves a dedicated server.
4. Coordinator sends server connection info + Fusion session name.
5. Client starts Fusion in Client Mode and joins the session.
6. Server runs Fusion in Server Mode, validates players, starts hero select.
7. Match simulation runs at 30 Hz; server sends snapshots at 20 Hz.
8. Server posts authoritative result to backend.
9. Clients receive result + rewards; server shuts down.
```

### 6.3 Fusion Configuration

| Setting | Value | Notes |
|---|---|---|
| Topology | Server Mode | Dedicated authority |
| Simulation tick | 30 Hz | Mobile CPU/battery balance |
| Client input send | 30 Hz | Every tick |
| Server send | 20 Hz | Snapshot interval 1.5 ticks |
| Interpolation | 100 ms adaptive | 80–120 ms |
| Extrapolation | 100 ms max | Then hold/fade |
| Lag compensation | 200 ms | 6 ticks |
| Input delay | 0 ms (tune 0–2 ticks) | Fusion 2.1 input delay for resim cost |
| Physics forecast | Off for gameplay props | Mobile CPU |
| Reconnect | Enabled | Fusion 2.1 reconnect support |
| Player count | 16 | 4v4 (8 slots) TDM; 16 solo FFA |
| Session | Unique per match | Coordinator-generated |

**Project setup (implemented).** `Assets/_Project/Data/network.json` holds the
Fusion App ID, the PlayFab title ID, app version, optional fixed region, the
expected tick rate, and the session defaults (`mode`, `sessionName`,
`maxPlayers`, `lanPort`, `lanDiscoveryPort`, `lanHost`, `gameMode`,
`durationSeconds`, `scoreLimit`, `hero`). Runtime
menu choices are passed through device-local `PlayerPrefs` launch settings and
applied to the loaded config without rewriting `network.json`.
`ContentCatalog.LoadNetwork()` reads it, `NetworkConfigTests`
and the Unity EditMode suite validate it, and `ChaosDoom.Editor.FusionSetup`
writes the App ID into Fusion's `PhotonAppSettings.asset` after the SDK is
imported (menu: **Chaos Doom → Apply Fusion App ID**). `PlayFabSession` performs a
non-blocking custom-ID login at boot and reports status in the HUD. Both IDs are
public; never store Photon credentials, PlayFab developer keys, or PlayFab server
secrets in this file. Fusion and PlayFab are vendored SDKs; the core package
stays free of either reference, and the core test suite runs without them.

**PlayFab account creation.** New titles reject `LoginWithCustomID` with
"Player creations have been disabled for this API" until **Settings → API
Features → Allow client to create new accounts** is enabled in Game Manager.
The client treats this as an offline state, not a crash.

**Fusion verification (2026-12-11).** The explicit PlayMode probes cover three
levels: `Fusion_HostStartsAndShutsDown` starts a real host session through the
Photon cloud (SDK 2.1.4, region `asia`, UDP, clean `ShutdownReason=Ok`);
`Session_HostRunsAuthoritativeSimulation` starts the game adapter and proves it
ticks and captures snapshots; and `Session_HostAndClientReplicateSnapshots`
runs a host and client in one process, where the client receives its assignment
and keyframe and then applies live deltas. All three are `[Explicit]`, so the
offline PlayMode suite never depends on network access.

**Hotspot LAN transport (2026-12-27).** For devices on the same phone hotspot
or Wi-Fi LAN with no internet or cloud service, `FusionMatchSession` also runs
`lanhost`/`lanclient` modes over the direct TCP transport in
`ChaosDoom.Networking.LanTransport`:

- The host listens for TCP peers on `lanPort` (default 47800) and gives each
  accepted peer a synthetic `PlayerRef` index 1-15 (its own player is index 0),
  mirroring the Fusion slot/player mapping. Clients connect to the host's
  IPv4 address and optional port from `lanHost` (or the menu's discovered host
  / typed IP field).
- Messages use the same `MatchProtocol` packets and `SnapshotBroadcaster` /
  `SnapshotReceiver` as the Fusion path, framed by `LanFrameBuffer`: a 4-byte
  little-endian payload length followed by the packet. Socket threads only move
  bytes and enqueue events; the Unity main thread drains them and ticks the
  authoritative simulation, sends 20 Hz snapshots, requests keyframes on gaps
  and applies 30 Hz client inputs.
- UDP discovery (`LanDiscoveryProtocol`) uses a 6-byte probe (`CDLA` magic,
  version, request kind) broadcast to port 47801, plus directed subnet
  broadcasts. A host replies with a `LanAdvertisement` (session name, game
  mode, duration, max/current players, TCP port). The LAN menu lists discovered
  hosts for one-tap selection while keeping manual IP entry as the fallback.
- `LanDiscoveryProtocol` and `LanFrameBuffer` live in `ChaosDoom.Core` and are
  covered by Core unit tests. Sockets and the Android `WifiManager` multicast
  lock live in `ChaosDoom.Networking`; `ChaosDoom.Runtime` only calls the
  optional `LanDiscoveryBridge` delegates filled by `FusionNetworkBootstrap`.
  WebGL excludes `ChaosDoom.Networking`, so the menu builds without socket
  references, reports LAN discovery as unavailable, and LAN host/join falls
  back to the local bot match.
- Android builds get `ACCESS_WIFI_STATE` and `CHANGE_WIFI_MULTICAST_STATE`
  injected into the generated Gradle manifests by
  `ChaosDoom.Editor.AndroidLanManifest` (an
  `IPostGenerateGradleAndroidProject` callback); `INTERNET` and
  `ACCESS_NETWORK_STATE` are already in the default manifest.
- CLI/headless playtests use `-chaosLanHost`, `-chaosLanClient`,
  `-chaosLanAddress <host[:port]>`, `-chaosLanPort` and
  `-chaosLanDiscoveryPort`. `LanLoopbackPlayModeTests` in the offline PlayMode
  suite starts a host and client over `127.0.0.1` on ephemeral ports and
  verifies Welcome assignment, keyframe/delta application, authoritative ticks
  and remote input consumption without internet or Fusion.

### 6.4 Network Object Model

| Object | Component | Authority | Prediction |
|---|---|---|---|
| Player | `NetworkCharacter` + `NetworkTRSP` | Server | Full owning-client prediction |
| Player hitboxes | `HitboxProxy` (no NetworkObject) | Server | Lag-compensated |
| Projectile | `NetworkProjectile` | Server | Visual tracer only |
| Explosion | Event (no persistent object) | Server | Local VFX |
| Prop | `NetworkTransform` (Forecast disabled) | Server | Interpolation; throw preview |
| Destructible | `NetworkDestructible` | Server | Cosmetic fracture |
| Deployable | `NetworkDeployable` | Server | Visual placement |
| Objective | `NetworkObjective` | Server | Visual |
| Ragdoll | Local prefab | Client | None |
| Pickup | `NetworkPickup` | Server | Visual |

**Physics Addon decision:** the Fusion 2.1 Physics Addon (predicted/resimulated rigidbodies) is **not used at launch**. It is CPU-expensive on low-end mobile and unnecessary for 8-16 player matches. Gameplay props are server-simulated with `NetworkTransform` forecast disabled; proxies interpolate. The addon may be evaluated post-launch for a payload/vehicle mode.

### 6.5 Network Input

```csharp
public struct NetInput : INetworkInput
{
    public Vector2 Move;
    public Vector2 Look;
    public NetworkButtons Buttons; // jump, jet, fire, aim, dodge, ability1, ability2, ult, grenade, interact
    public byte WeaponSlot;
    public byte GrenadeSlot;
    public Vector3 AimOrigin;
    public Vector3 AimDirection;
    public uint ShotId;
    public byte AbilityId;
    public Vector3 AbilityTarget;
    public uint ClientTick;
}
```

Rules:

- Input is polled at render rate, consumed at tick rate.
- Input history is kept for 1 second for reconciliation.
- `ShotId` is monotonic per player; server rejects duplicates.
- Aim direction is validated against camera/character orientation limits.
- Input packets are rate-limited and size-capped.

### 6.6 Player Prediction and Reconciliation

- The owning client predicts movement and ability wind-ups in `FixedUpdateNetwork`.
- The server runs the same deterministic movement code from the input.
- The client reconciles to the server state; position error > 1.5 m triggers a 0.2 s blend.
- Cooldowns are predicted visually but server-authoritative; a rejected cast refunds the client cooldown.
- Fire is predicted (muzzle, recoil, tracer); hitmarker/damage waits for server confirmation.
- The server sends a `CorrectionEvent` only when error exceeds threshold; normal reconciliation is silent.

### 6.7 Hit Validation

| Attack | Server Method | Lag Compensation |
|---|---|---|
| Hitscan | Raycast against historical hitboxes | 200 ms rewind |
| Projectile | Server-simulated projectile + sweep | No rewind, server time |
| Explosive | Server sphere overlap + LOS | Server time |
| Melee | Server spherecast + cone | 100 ms rewind |
| Ability | Server validation per ability | Case-by-case |

**Hitscan validation flow:**

```
Client fires at tick T with aim ray.
Server receives input for tick T.
Server rewinds target hitboxes to T (capped 200 ms).
Server raycasts; if hit, applies damage.
Server broadcasts HitEvent (attacker, victim, damage, hit zone, weapon).
Client shows hitmarker only on confirmation (or predicted then corrected).
```

### 6.8 Projectiles

- Server spawns projectile on validated fire.
- Projectile moves at fixed speed, with server sweep tests each tick.
- Clients receive spawn event and simulate a visual projectile locally; no client hit authority.
- Projectile ownership, lifetime, and collision layer are server-set.
- Max 64 active projectiles per match; oldest visual-only projectile is culled if exceeded.

### 6.9 Abilities

- Ability definitions are data-driven: cast type, range, radius, cooldown, charges, targeting, validation.
- Client sends ability ID + target; server validates:
  - Ability owned by hero.
  - Cooldown/charges.
  - Range and line of sight.
  - Valid target type.
  - Not silenced/stunned.
  - Map bounds.
- Server applies effect and broadcasts event.
- Client predicts wind-up/VFX; if rejected, VFX is canceled and cooldown restored.
- Ultimate charge is server-authoritative; client displays a predicted meter with a small smoothing delay.

### 6.10 Match Flow (Server)

```
ServerStart
 → WaitForPlayers (max 30 s)
 → HeroSelect (20 s)
 → LoadMap
 → Countdown (3 s)
 → Playing
 → SuddenDeath (if tie)
 → Results (10 s)
 → PostResult
 → Shutdown
```

- Server has a hard timeout: 30 minutes.
- If fewer than 2 players join in 60 s, cancel and release server.
- If all players disconnect, wait 90 s for reconnect, then shut down.
- Results are posted once with an idempotency key; retry until acknowledged.

### 6.11 Reconnect

- Fusion 2.1 reconnect support; server keeps the player entity for 90 s (casual) / 120 s (ranked).
- Client receives a reconnect token from the coordinator.
- On reconnect, server restores hero state, cooldowns, and score.
- If the match ended, client receives the result.
- Ranked disconnect loss forgiveness if server-side and verified.

### 6.12 Interest Management and Bandwidth

- Matches of up to 16 players are small enough to replicate all players.
- Props use Fusion object priority: objectives > deployables > destructibles > cosmetic props.
- Cull particles/ragdolls beyond 60 m on clients.
- Bandwidth target: 20–30 KB/s per client; cap 40 KB/s.
- Compression: quantized positions/rotations, delta snapshots, no per-bone ragdoll sync.

---

## 7. Gameplay Architecture

### 7.1 Player Composition

`PlayerAvatar` is composed, not a monolithic class:

```
PlayerAvatar
 ├─ PlayerMotor (movement state machine)
 ├─ PlayerHealth
 ├─ PlayerInventory (weapons, grenades)
 ├─ AbilityController
 ├─ HeroPassiveController
 ├─ PlayerCameraRig
 ├─ PlayerAnimation
 ├─ PlayerAudio
 └─ PlayerInputAdapter
```

- `PlayerMotor` is deterministic and shared by client/server.
- `PlayerHealth` raises events; UI subscribes, never polls.
- `AbilityController` uses `AbilityDefinition` ScriptableObjects.
- `HeroPassiveController` applies stat modifiers and event hooks.

### 7.2 Movement State Machine

States: `Grounded`, `Airborne`, `Jetpack`, `Sliding`, `WallClimb`, `Dodging`, `Staggered`, `Dead`.

- Transitions are explicit; no `if` soup in `Update`.
- Each state has `Enter`, `Tick`, `Exit`, and network-relevant flags.
- Dodge i-frames and stagger are server-authoritative.
- Animation is a separate layer driven by state + velocity.

### 7.3 Combat Architecture

```
WeaponController
 ├─ WeaponDefinition (data)
 ├─ FireBehavior (hitscan/projectile/explosive/melee)
 ├─ AmmoModule
 ├─ RecoilModule
 ├─ SpreadModule
 └─ Presentation (VFX/SFX)
```

- `FireBehavior` is a strategy; adding a weapon does not require modifying the controller.
- Server and client share damage/cooldown formulas via `CombatMath`.
- The server calls `DamageResolver`; the client only plays presentation.
- Weapon state is networked: ammo, reload end tick, current slot.

### 7.4 Ability Architecture

```
AbilityDefinition (SO)
 ├─ CastType (Instant, Projectile, GroundTarget, AllyTarget, Channel, Toggle)
 ├─ TargetingRule
 ├─ Cooldown / Charges
 ├─ ServerEffect
 ├─ ClientPresentation
 └─ Validation
```

- Server effects are pure C# (no VFX dependencies).
- Client presentation is separate; a rejected cast cancels gracefully.
- Hero passives subscribe to gameplay events (`OnDamageDealt`, `OnKill`, `OnDodge`, etc.).
- Ultimates use the same pipeline with a charge requirement.

### 7.5 Damage Pipeline

```
Input → Server hit validation → DamageRequest
 → Modifiers (DR, shields, status)
 → Health.ApplyDamage
 → Events (damage, shield break, death, assist)
 → Score/Ultimate/Quest telemetry
 → HitEvent broadcast
```

- Damage is calculated once, on the server.
- Client-predicted damage numbers are cosmetic and reconciled.
- Death is authoritative; ragdoll spawn is cosmetic.

### 7.6 Bots

- Bots use the same `PlayerMotor`, weapons, and abilities.
- **Implemented Release 1 (`SimpleBot`):** deterministic rule-based engagement (nearest enemy, preferred range, strafe, burst fire, ability/pickup/weapon-swap decisions), `WorldGrid` detour/stuck navigation, height/pickup jetpacking, and spec-aware ability gating. Runs inside the authoritative simulation on offline client or LAN host; clients never simulate bots.
- Difficulty tiers `BotDifficulty`/`BotProfile` (`Easy`/`Normal`/`Hard`) change aim wobble, cadence, range/targeting and pickup ranges, not hero stats or shared hero cooldowns. The offline/LAN host's persisted `AppSettings.BotDifficulty` (or `MatchSim --difficulty`) selects the tier.
- The GDD behavior tree / reaction-delay timer is designed intent; Release 1 approximates reaction timing with burst/reposition/ability cadence and does not implement tactical cover selection or a Nightmare tier.
- Bots are labeled and never used in ranked.

### 7.7 Match Modes

- `GameModeDefinition` (SO) defines scoring, win conditions, respawn rules, hero restrictions.
- `MatchDirector` runs the mode state machine.
- Mode-specific components: `TdmScore`, `CtfFlags`, `ChaosEvents`, `KothHill`.
- Modes are additive; launch modes share the same base.

### 7.8 Authoritative Simulation Core (implemented)

`packages/com.chaosdoom.core` now contains the fixed-timestep simulation the
Unity layer will drive rather than the Unity layer owning the rules.

| Type | Responsibility |
|---|---|
| `MatchSimulation` | 30 Hz loop, action-order shuffle, shot resolution, respawns, match timer, deterministic `StateHash()` |
| `CombatantState` | position/velocity, health, jetpack, weapon, statuses, ultimate charge, score |
| `InputCommand` | the only client→server payload: clamped move axes, aim, and action bits |
| `WeaponState` | ammo, reload, fire cadence, spread, range falloff inputs |
| `StatusEffectSet` | slow/haste/stun/silence/root/burn/regen/weaken/fortify with deterministic stacking |
| `Vec3` | engine-independent vector math so the same loop runs headless |

Rules enforced by tests:

- Identical seed + identical inputs produce an identical state hash.
- Movement, jetpack, slow, stun, damage resistance, and weaken change the
  resulting state as specified.
- Kills update score, deaths, and respawn timing; spawn protection blocks damage.
- Action order is shuffled per tick, so mirrored teams do not gain a
  first-mover advantage (measured side split 51.2 / 48.8 over 2,000 matches).

Fusion's role is transport and prediction only: it carries `InputCommand`s to
the server, replicates the resulting snapshots, and reconciles the local player.
The simulation itself stays in the core package and can be replayed offline.

### 7.9 Ability Runtime (implemented)

Hero abilities are data, not bespoke code. `AbilitySpec` holds the immutable
definition; `AbilityState` holds the per-combatant charges; `MatchSimulation`
validates and resolves casts from the ability bits in `InputCommand`.

| Type | Responsibility |
|---|---|
| `AbilitySpec` | slot, cast type, target type, cooldown, charges, range, radius, ultimate cost, effect list |
| `AbilityEffect` | composable primitives: damage, heal, shield, dash, knockback, cleanse, apply-status, restore-fuel, ultimate-charge |
| `AbilityLoadout` | the three equipped slots and their cooldowns |
| `AbilityValidator` | deterministic reject order: stunned → silenced → invalid target → out of range → no line of sight |
| `ZoneState` | persistent ground zone: owner, team, center, radius, duration, pulse cadence, and effect list |
| `MatchSimulation` | selects the nearest valid target, consumes cooldown and ultimate charge, applies effects or spawns a zone, emits `AbilityCastEvent` |

Effect targeting is explicit, so one ability can combine self buffs, a primary
target, and area effects: `Self`, `Primary`, `AreaEnemies`, `AreaAllies`.

Abilities with `createsZone` do not resolve once. The cast spawns a `ZoneState`
that immediately pulses and then re-applies its area effects every
`zonePulseSeconds` for the duration. `HealBlock` is a percentage status that
scales all incoming healing, so Caldera and Plague Bloom can shut down sustain
without a separate damage pipeline. Zones are deterministic authoritative state
and are mixed into `StateHash`. They also travel in the snapshot wire format as
match-level entities, so a late joiner receives every active zone with its
owner, radius, remaining time, pulse cadence, and effect list.

Rules enforced by tests:

- A cast consumes exactly one charge and cannot repeat until the cooldown ticks.
- Ultimate casts require full charge, consume it, and refund the cooldown if the
  charge check ever fails.
- Silence, stun, range, and airborne requirements reject casts without spending
  resources.
- Ability damage uses the same mitigation, event, ultimate-charge, and kill path
  as weapon damage.
- Area effects hit only the intended team inside the radius.
- A cleanse removes debuffs but leaves buffs.
- A zone pulses on cast and on every interval, stops at duration, and heals or
  damages only combatants inside its radius.

All 20 launch kits live in `game/Assets/_Project/Data/abilities.json` — 60
entries, three per hero. `AbilityCatalogData` and `AbilityDefinitionData` parse
the catalog in the core, and `AbilityCatalogLoader` builds a three-slot loadout.
Entries marked `runtimeReady` are faithful to the design. Design-only entries
keep the intended numbers, cast their documented approximation through the same
effect primitives, and name the missing system in `notes` (deployables, portals,
invisibility, tethers, rewinds, decoys, marks). Calling
`ToSpec()` without `allowApproximate` still rejects them, so a future system must
opt in explicitly when it replaces the approximation. Persistent zones are now
exact for Caldera, Plague Bloom, Dawn, Healing Spring, Oasis, Sanctuary, and
Arrow Storm. Catalog tests enforce one
of each slot per hero, valid hero references, valid effect and status enums,
positive damage/heal/shield values, and that every ability — exact or
approximate — casts in `MatchSimulation`.

`Shield` effects fill the hero's baseline shield pool first, then overflow into a
capped, expiring overshield (`CombatantState.MaxOvershield`, 150). Damage is
absorbed by the overshield before health, and death or respawn clears it. This
keeps barrier abilities useful on heroes with no native shield stat without
allowing repeated casts to stack into permanent invulnerability.

The Unity `AbilityDefinition` ScriptableObject is the authoring surface; its
values are exported to `AbilitySpec` at match start. No gameplay effect lives in
the presentation layer.

### 7.10 Snapshot Replication and Replay (implemented)

Fusion carries bytes; the core defines them. `Runtime/Replication` owns the wire
format so the same code can drive Fusion, a dedicated server, a spectating tool,
or an offline replay viewer.

| Type | Responsibility |
|---|---|
| `MatchSnapshot` / `CombatantSnapshot` | engine-independent view of one tick: position, aim, health, shield, ammo, reload, score, ultimate, jetpack, protection, statuses, cooldowns |
| `ZoneSnapshot` | match-level zone list: owner, team, center, radius, remaining time, pulse cadence, and effect list |
| `SnapshotCapture` | maps authoritative `CombatantState` and `ZoneState` into a transfer snapshot without exposing mutable internals |
| `SnapshotCodec` | varint keyframe encoding with quantization and an FNV-1a checksum |
| `SnapshotDelta` | per-field bitmask diff, encode/decode, and baseline-checked apply |
| `InputLog` | seed + tuning + every tick's `InputCommand`s + the resulting state hash |
| `MatchRecorder` / `ReplayRunner` | record a live match and replay it against a freshly built roster, failing on the first hash mismatch |

Quantization is deliberately explicit: centimetres for position, quarter hit
points for health/shield, 1/256 turn for yaw, 8-bit normalized bars for ultimate
and jetpack, 30 Hz ticks for combat timers, and 100 ms steps for zone timers so a
pulsing zone does not retransmit every tick. The delta encoder compares quantized
integers, so applying a delta reconstructs a keyframe byte-for-byte rather than
approximately. Zones are sent only when their quantized state changes; an
unchanged zone costs one flag byte per delta.

Measured on the reference 8-player TDM `MatchSim --netcode` run:

- keyframe: **285 bytes**
- delta: **116-byte median, 228-byte p95, 350-byte peak** per simulation tick
- 20 Hz reliable stream, one client, keyframe every three seconds:
  **362-byte average keyframe**, **141.8-byte average delta** (136-byte median,
  250-byte p95, 404-byte peak), **2,908 B/s (23.3 kbit/s) per client**, 6,662
  packets, 0 rejected, receiver reassembled to the last sent tick
- replay: recorded input log reproduces the live state hash exactly

A client that receives a delta for a tick it does not hold requests a keyframe;
`SnapshotDelta.Apply` throws instead of silently applying a stale diff. The
roster is rebuilt from the same content catalog version, so an input log does
not embed hero or weapon definitions.

The transport envelope is `MatchProtocol`: a message-kind byte, a protocol
version byte, then the payload. It defines `Keyframe`, `Delta`, `Welcome`,
`Input`, and `KeyframeRequest` packets. `SnapshotBroadcaster` owns one baseline
per client, sends a keyframe on join or resync, and otherwise emits a delta
against the packet that client last received; it forces a keyframe after a
configurable number of deltas (60 at 20 Hz, i.e. every three seconds).
`SnapshotReceiver` applies a keyframe outright, applies a delta only when its
baseline tick matches exactly, refuses stale deltas, and flips `NeedsKeyframe`
on any gap or corruption so the session can request a fresh keyframe. The
broadcaster, receiver, and input packet codec are engine-independent and covered
by the `dotnet` suite; the Fusion adapter only moves their bytes over the
reliable channel.

Rules enforced by tests:

- A keyframe survives encode/decode and re-encodes to the same bytes.
- Corrupted checksums and unknown versions are rejected.
- Applying a delta produces the same bytes as the full keyframe.
- A delta computed against a different baseline tick is refused.
- Removed combatants disappear when the delta is applied.
- Active zones survive a keyframe round-trip, are carried by deltas, and vanish when they expire.
- A recorded log replays to the identical hash; a tampered input diverges.
- An input packet round-trips every axis, aim angle, and action bit.
- A broadcaster/receiver chain applies a keyframe and every following delta byte-exactly.
- A missing packet produces `BaselineMismatch` and a forced keyframe recovers the receiver.

### 7.11 Playable Unity Bootstrap (implemented)

`ChaosDoom.Runtime.MatchBootstrap` is the first end-to-end client loop. It is
deliberately asset-free: a `[RuntimeInitializeOnLoadMethod]` hook creates it in
any scene, so the project is playable before an authored level exists.

| Piece | Responsibility |
|---|---|
| `ContentCatalog` | loads the shipped catalogs from `Assets/_Project/Data` in the editor or StreamingAssets in a player build; `Prepare()` copies archived StreamingAssets (Android/WebGL) to `persistentDataPath` with `UnityWebRequest` |
| `HeroLoadoutFactory` | shared core factory that turns catalog rows into `CombatantState` with the role's weapon and full three-slot kit |
| `MatchBootstrap` | builds a 4v4 TDM, reads local input for the first team-A hero, snapshots `AppSettings.BotDifficulty`, drives the other slots with `SimpleBot`, and ticks the authoritative simulation at 30 Hz |
| `SimpleBot` / `BotDifficulty` | engine-independent deterministic bot decision function and immutable `BotProfile` tiers shared by `MatchSim`, offline play and LAN host |
| `ContentBuildSync` | editor preprocessor that copies the authoring catalogs into StreamingAssets for player builds |

The presentation layer only reads `MatchSimulation`: capsule position/rotation,
alive state, health, shield, fuel, ultimate charge, cooldowns, scores, and the
match timer. It never mutates combatant state. Replacing the capsules with
hero prefabs and the follow camera with Cinemachine is an art/level task, not a
gameplay rewrite.

The in-match IMGUI HUD lives in `MatchBootstrap.OnGUI` and scales to the
720-unit logical height shared with `TouchControls`. It draws only corner
buttons (**MENU** top-left, **SCORE**/**CLOSE** top-right), the score sheet
while toggled open, banners/respawn/result/pause overlays, and the
centre-bottom player column. That column has a transparent floating weapon
preview (caption: slot, name, ammo, reload/swap state) over numeric HEALTH and
FUEL bars; its width shrinks on touch to fit between the MELEE and A1 buttons.
The weapon preview is a dedicated `RenderTexture` (480x200, ARGB32, MSAA 2)
rendered by a preview camera at y = -2000 on layer 30 with three layer-culled
lights, placed beyond the main camera's 400 m far clip. The model is loaded from
`WeaponGripProfiles.Resolve(weaponId).ResourcePath` (or
`CombatantHuman.BuildProceduralSidearm()` for M1 Tap), auto-fitted by mesh
bounds, recreated on weapon change, given no colliders/shadows, and all RT,
camera and rig objects are released in `OnDestroy`. Mouse/pad clicks over HUD
rects are ignored by the fire latch. The old `DrawHud` info panel,
`DrawScoreboard` always-on panel, `Cooldown` helper and desktop hint line are
removed.

Verified in batch mode:

- Prototype front-end identity: `ChaosDoomBrand.cs` loads the approved
  prototype logo, hero key art and loading art from `Resources/Branding` and
  generates glows, glossy beveled cards/buttons (`MakeGlossyRounded`), rounded
  tiles, horizontal/vertical scrims, grid, hazard stripes, gradients and a white
  SDF icon set (`MakeIcon`, tinted with `GUI.color`) as runtime textures shared
  by `MainMenuBootstrap` (game-lobby main page, Controls, Graphics, Hotspot LAN
  pages) and `MatchBootstrap` (pre-ready loading and error screen); the
  procedural segmented-ring/star emblem remains as a fallback if an image is
  missing. The same logo, key art and loading art ship in
  `Assets/WebGLTemplates/ChaosDoomMobile` for `index.html` and `favicon.png`,
  and are published in `docs/brand/`. The web template remains macro-compatible
  with Unity's build placeholders; loading progress still drives `#bar-fill`
  and `#status`, and all existing element IDs and handlers are preserved.
- Core: 382/382 tests (rules, advanced Riftyard world grid polygon bounds,
  prism solids, ramp stepping and collision queries, combat depth, replication,
  catalog loading).
- EditMode: 42/42 tests (core simulation, Riftyard materials/sky/blockout
  bounds, readable blockout/model meshes, all 22 imported arena models baked
  with PBR materials plus prop placement and mesh-rasterized collision, combat
  depth, replication, catalog loading and resolution, loadout construction,
  weapon assets).
- PlayMode: 9 offline tests pass every run (auto-bootstrap creates eight
  combatants and resolves every kit, human views and mounted weapons, advanced
  Riftyard collision baking with playable deck alignment, pit ramps, octagonal
  prisms, connected catwalk ring and diagonal rail hulls, sidearm swap/melee
  animation, touch buttons, menu flow). Three
  `[Explicit]` live-cloud probes cover plain Fusion connectivity, the
  authoritative host session, and a host+client snapshot replication run; they
  skip unless invoked from the Test Runner or by test filter.

The bootstrap starts as a coroutine: it awaits `ContentCatalog.Prepare()` (a
no-op on desktop and iOS) before building the match, so the same code path runs
on Android without `File.ReadAllText` on a `jar:` URL.

### 7.12 Fusion Host/Client Adapter (implemented)

`ChaosDoom.Networking.FusionMatchSession` is the transport layer over the core
simulation. It is registered with `NetworkBoot` through
`FusionNetworkBootstrap`, so `ChaosDoom.Runtime` never references Fusion and an
offline match still starts when the SDK is absent.

| Piece | Responsibility |
|---|---|
| `FusionMatchSession` | creates the `NetworkRunner`, starts `Host` or `Client`, owns the match loop, and implements `INetworkRunnerCallbacks` |
| `MatchRoster` | builds the deterministic 4v4 roster and maps join slot 0–7 to combatant ids (`team * 100 + index`) |
| `MatchProtocol` | reliable-data framing for keyframe, delta, welcome, input, and keyframe-request packets |
| `SnapshotBroadcaster` / `SnapshotReceiver` | per-client baselines and baseline-checked apply |
| `FusionNetworkBootstrap` | sets `NetworkBoot.StartNetworked` after scene load |

Host flow:

1. Build the simulation from the same catalogs as offline play.
2. On a player join, assign the first free slot, send `Welcome(combatantId,
   tick)`, then a forced keyframe on the same reliable stream.
3. Every 30 Hz tick, take the latest accepted input for each remote combatant
   (bot input for unassigned slots) and advance the simulation.
4. At 20 Hz, capture a snapshot and send a delta to every client; force a
   keyframe every three seconds or when a client requests one.
5. Reject input whose `CombatantId` does not match the sender's assignment.

Client flow:

1. Send local `InputCommand` packets at 30 Hz once `Welcome` assigns an id.
2. Apply keyframes and matching-baseline deltas to `SnapshotReceiver`.
3. Request a keyframe when a gap or corrupt packet sets `NeedsKeyframe`.
4. Render combatants and zones from the latest snapshot; the HUD reports
   keyframe/delta counts, received bytes, rejected packets, tick, and score.

Selection is data-driven: `network.json` `mode` (`offline`, `host`, `server`,
`client`) plus `sessionName` and `maxPlayers`; command-line `-chaosMode`,
`-chaosHost`/`-chaosServer`/`-chaosClient`, `-chaosSession`, and `-chaosSeed`
override it for headless servers and playtests. `server` starts a Fusion
`GameMode.Server` with no local combatant, camera, or HUD, so the same binary
can bootstrap a dedicated authority in `-batchmode -nographics`.

Verified on 2026-12-11 with the live Photon cloud:

- Host session starts and shuts down cleanly (Fusion 2.1.4, UDP).
- The authoritative host session ticks and captures snapshots.
- A second `FusionMatchSession` in the same process joins the host's session,
  receives its combatant assignment and keyframe, then applies live deltas.
- A Windows player built from `BuildScript.BuildWindows` (`GameMode.Server`,
  `-batchmode -nographics`) and a second OS process running `GameMode.Client`
  completed a real session: server ~1,190 ticks, 2 players, 499 snapshot
  packets / 55 KB sent; client 9 keyframes + 491 deltas, 0 rejected, within one
  tick of the server. This exercises the shipped boot scene, StreamingAssets
  catalogs, CLI role selection, and reliable-data framing end to end.

The build script creates `Assets/_Project/Scenes/Boot.unity` on first run
because the project has no authored scene; `MatchBootstrap` builds the match,
camera, and light after load. Headless roles (`server`/`dedicated`) skip the
local combatant, input, camera, and HUD, and log a telemetry line every five
seconds for server and playtest observability.

Not yet implemented: client-side prediction/reconciliation, dedicated-server
build automation beyond the Windows script, reconnect grace, and on-device
mobile network testing.

### 7.13 Prototype Audio Bank (implemented)

`ProceduralSfx` is the game's audio host. It is a persistent
`DontDestroyOnLoad` singleton (`ProceduralSfx.Instance`) shared by
`MainMenuBootstrap` and `MatchBootstrap`; on creation it adds an
`AudioListener` if the scene has none, one non-spatial `AudioSource` for
one-shots, and a dedicated fading `AudioSource` per looping bed. The 32 clips
in `Assets/_Project/Resources/Audio/` are generated by
`tools/audio/generate_earshot_pack.py` using Earshot (MIT DSP code over a
CC0/public-domain source catalogue; free for commercial use, no attribution
required; the generator log in `tools/audio/earshot-pack.log` records every
command and selected design). The pack is 29 mono 44.1 kHz PCM16 WAV one-shots
plus 3 seamless OGG Vorbis loops (`sfx_jetpack_loop`, `amb_arena`,
`music_menu`), ~2.6 MB on disk.

| Piece | Responsibility |
|---|---|
| `ProceduralSfx` | `SfxKind` catalogue (9 original combat cues kept at indices 0-8, 23 sound-bank cues), `Resources.Load<AudioClip>("Audio/<name>")` lookup with deterministic runtime synth fallback, `Play` / `PlayAt` (distance attenuation via `Camera.main`), `PlayLoop` / `StopLoop` with unscaled fade ticks, alternating two-step footstep rotation, per-kind retrigger guard |
| `AudioImportSettings` | `AssetPostprocessor` for `Assets/_Project/Resources/Audio/`: preserve 44.1 kHz, Vorbis `CompressedInMemory` for loops (`amb_*`, `music_*`, `sfx_jetpack_loop`, quality 0.45-0.6) and Vorbis `DecompressOnLoad` (quality 0.72) with preload for one-shots |
| `MainMenuBootstrap` | Menu-music loop across the lobby, UI hover / click / back / toggle / open / error cues via button helpers, music stop on match start and resume when the match root is destroyed |
| `MatchBootstrap` | Ambience loop and jetpack loop tied to match lifecycle/pause/end, weapon-family fire mapping, reload/swap state transitions, jump / land / distance-accumulated footsteps, ability casts, victory/defeat detection (`WinningTeam` vs local team), HUD/pause/result UI cues |

The old `ProceduralSfx` synth generators remain in the file solely as a
fallback: if a resource is stripped from a build, that cue plays the procedural
tone instead of failing. The flash-bang ear-ring cue (`sfx_blind_ring`) is
intentionally synthesized only, because Earshot has no tinnitus design. WebGL and Android need no extra decoder because the
clips are imported with Unity's Vorbis codec; the WebGL build keeps the bank
inside the compressed data archive.

---

## 8. Backend Architecture

### 8.1 Services

| Service | Responsibility |
|---|---|
| **PlayFab Authentication** | Guest/device login, platform linking, account recovery |
| **PlayFab Profiles** | Display name, avatar, stats, title data |
| **PlayFab Economy v2** | Catalogs, stores, inventory, virtual currency |
| **PlayFab Statistics** | MMR, season stats, achievements |
| **PlayFab Leaderboards** | Global/regional/friends/guild boards |
| **PlayFab Matchmaking** | Queue tickets, skill/latency rules |
| **PlayFab Groups** | Guild membership and roles |
| **Azure Functions** | Match result validation, quests, rewards, purchases, reports |
| **Azure SQL** | Match history, economy ledger, ranked history |
| **Azure Redis** | Queue state, session registry, presence, rate limits |
| **Azure Blob** | Replays, reports, content, telemetry exports |
| **Azure Service Bus** | Async result processing, ban events, telemetry |
| **Vivox** | Voice chat |
| **Azure CDN** | Addressables, remote config, assets |
| **Azure Data Explorer** | Telemetry and anti-cheat analytics |

### 8.2 Authentication Flow

```
App launch
 → PlayFab LoginWithCustomID (guest) or platform auth
 → Link Google Play Games / Apple Game Center (optional)
 → GetEntityToken
 → Fetch title data, player data, inventory, config
 → Enter home
```

- Guest accounts can be upgraded to platform-linked accounts.
- Account recovery via platform link or one-time code.
- No passwords stored by the game.
- Tokens are short-lived; refresh on expiry.
- Under-13 accounts are flagged and restricted.

### 8.3 Economy Flow

```
Purchase initiated
 → Store SDK (Google Play Billing / Apple StoreKit)
 → Receipt sent to Azure Function
 → Validate receipt with platform API
 → PlayFab Economy grant (server API)
 → Ledger write (idempotency key)
 → Client inventory refresh
```

- Client never grants currency or items.
- Every grant has an idempotency key.
- Catalog versions are immutable; prices are server-side.
- Refunds/chargebacks revoke items if not consumed; negative balance handling.
- Fraud rules: velocity, device, receipt reuse, country mismatch.

### 8.4 Match Result Flow

```
Server finishes match
 → POST /v1/match/result with server JWT + idempotency key
 → Azure Function validates signature, match ID, server ID, player list
 → Write matches/match_players
 → Update MMR, season stats, quests, pass XP, achievements
 → Grant rewards via PlayFab Economy
 → Publish result to Service Bus for analytics
 → Return 200; server retries on failure
```

- Results are immutable after acceptance.
- Corrections are separate admin events, never silent edits.
- Rewards are granted once; idempotency key prevents duplicates.
- Server-to-server auth uses a rotated secret + mTLS or signed JWT.

### 8.5 Matchmaking Flow

```
Party leader queues
 → Client sends ticket (mode, region, party, MMR, latency map)
 → PlayFab Matchmaking (or Rift Queue service) matches
 → Coordinator reserves dedicated server
 → Server starts Fusion session
 → Clients receive connection info
 → Join, hero select, match
```

### 8.6 Content and Live Ops

- **Title Data:** static config (mode rules, store IDs, feature flags).
- **Remote Config:** tuning values (damage, cooldowns, XP multipliers) with allowlist.
- **Addressables Catalog:** cosmetics/maps; versioned; CDN.
- **Feature flags:** mode enable/disable, hero disable, store rollout, region rollout.
- **Kill switches:** disable a hero/weapon/map without a client patch.
- **A/B tests:** onboarding, store placement, quest difficulty (never matchmaking fairness).

---

## 9. Matchmaking Design

### 9.1 Inputs

| Attribute | Source | Weight |
|---|---|---|
| Mode | Player selection | Required |
| Region | Client latency probe | High |
| MMR | Hidden rating | High |
| Uncertainty | Rating deviation | Medium |
| Party size | Party service | Required |
| Party MMR spread | Party members | High |
| Input type | Touch/controller | Low (controller pool separate optional) |
| Platform | Client | Low (cross-play on) |
| Language | Client | Low |
| Recent opponents | Match history | Low (avoid repeats) |
| Wait time | Ticket | Dynamic |

### 9.2 Rules

- Team size: 4v4 / 8 slots (TDM), 16 solo (FFA).
- Initial skill window: **±100 MMR**.
- Expand **+50 MMR every 5 s**, max **±400**.
- Latency preference: **< 80 ms**; acceptable **< 150 ms**; hard cap **200 ms** (casual), **150 ms** (ranked).
- Party MMR: **70% highest + 30% average**; wide parties get a +100 MMR penalty.
- Ranked party: max 3; Diamond+ within 2 tiers.
- Avoid same opponent within 2 matches where possible.
- Backfill casual within 30 s; no ranked backfill.
- Bots fill casual at 35 s (TDM/FFA).
- Queue cancel is immediate; party leader cancel removes all.

### 9.3 Match Quality Score

```
quality = 1.0
        - (avg_MMR_diff / 400)
        - (max_latency / 400)
        - (party_spread / 800)
        - (wait_time_penalty)
```

Accept if `quality ≥ 0.65`; prefer highest quality among candidates. Do not sacrifice latency below 200 ms for skill.

### 9.4 Queue Times (Targets)

| Region | Peak | Off-Peak |
|---|---|---|
| US East | < 20 s | < 60 s |
| US West | < 25 s | < 75 s |
| EU | < 20 s | < 60 s |
| India | < 35 s | < 90 s |
| SEA | < 35 s | < 90 s |
| South America | < 40 s | < 120 s |

If queue time exceeds 90 s, expand region and relax skill; if still no match in casual, fill with bots.

### 9.5 Backfill

- Casual only.
- Server exposes open slots via session registry.
- Matchmaker fills at next death/respawn.
- New player joins the losing team if the score gap is > 10; otherwise randomized.
- Backfill player gets a "Joined in Progress" label and full rewards.
- Ranked: no backfill; 3v4 continues with reduced RP loss for the short team.

### 9.6 Anti-Abuse

- Queue dodging penalty: 5 min.
- Repeated party manipulation for easier matches: MMR penalty.
- Win trading detection: repeated matchups + surrender patterns.
- Region spoofing: latency validation.
- Bot accounts: behavioral and device signals.

---

## 10. Database Design

### 10.1 Source of Truth

| Data | Source of Truth | Notes |
|---|---|---|
| Account identity | PlayFab | Entity ID |
| Entitlements / inventory | PlayFab Economy/Inventory | Server-only grants |
| Currency | PlayFab | Ledger in Azure SQL |
| MMR / rank | Azure SQL + PlayFab stats | SQL is authoritative history |
| Match history | Azure SQL | Immutable results |
| Replays | Blob Storage | 7-day expiry |
| Guild membership | PlayFab Groups | Stats in SQL |
| Leaderboards | PlayFab Leaderboards | Rebuilt from SQL if needed |
| Feature flags | PlayFab Title Data | Cached client-side |

### 10.2 Core Tables

```sql
CREATE TABLE players (
    player_id           UNIQUEIDENTIFIER PRIMARY KEY,
    playfab_id          NVARCHAR(64) NOT NULL UNIQUE,
    entity_id           NVARCHAR(64) NOT NULL UNIQUE,
    display_name        NVARCHAR(32) NOT NULL,
    platform            NVARCHAR(16) NOT NULL,
    country             NVARCHAR(2) NULL,
    age_band            NVARCHAR(8) NOT NULL, -- under13, 13-17, 18+
    created_at          DATETIME2 NOT NULL,
    last_seen_at        DATETIME2 NOT NULL,
    status              NVARCHAR(16) NOT NULL, -- active, banned, deleted
    INDEX IX_players_last_seen (last_seen_at),
    INDEX IX_players_status (status)
);

CREATE TABLE matches (
    match_id            UNIQUEIDENTIFIER PRIMARY KEY,
    mode                NVARCHAR(16) NOT NULL,
    map_id              NVARCHAR(32) NOT NULL,
    region              NVARCHAR(16) NOT NULL,
    server_id           NVARCHAR(64) NOT NULL,
    started_at          DATETIME2 NOT NULL,
    ended_at            DATETIME2 NULL,
    winning_team        TINYINT NULL,
    score_a             INT NOT NULL DEFAULT 0,
    score_b             INT NOT NULL DEFAULT 0,
    status              NVARCHAR(16) NOT NULL, -- running, completed, aborted
    build_version       NVARCHAR(16) NOT NULL,
    result_hash         NVARCHAR(64) NULL,
    INDEX IX_matches_ended (ended_at),
    INDEX IX_matches_mode_region (mode, region)
);

CREATE TABLE match_players (
    match_id            UNIQUEIDENTIFIER NOT NULL,
    player_id           UNIQUEIDENTIFIER NOT NULL,
    team                TINYINT NOT NULL,
    hero_id             NVARCHAR(32) NOT NULL,
    kills               INT NOT NULL DEFAULT 0,
    deaths              INT NOT NULL DEFAULT 0,
    assists             INT NOT NULL DEFAULT 0,
    damage              INT NOT NULL DEFAULT 0,
    healing             INT NOT NULL DEFAULT 0,
    objective_score     INT NOT NULL DEFAULT 0,
    mmr_before          INT NULL,
    mmr_after           INT NULL,
    xp_earned           INT NOT NULL DEFAULT 0,
    disconnected        BIT NOT NULL DEFAULT 0,
    PRIMARY KEY (match_id, player_id)
);

CREATE TABLE match_events (
    event_id            BIGINT IDENTITY PRIMARY KEY,
    match_id            UNIQUEIDENTIFIER NOT NULL,
    tick                INT NOT NULL,
    event_type          NVARCHAR(32) NOT NULL,
    actor_id            UNIQUEIDENTIFIER NULL,
    target_id           UNIQUEIDENTIFIER NULL,
    payload_json        NVARCHAR(MAX) NOT NULL,
    created_at          DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
);

CREATE TABLE ranked_history (
    id                  BIGINT IDENTITY PRIMARY KEY,
    player_id           UNIQUEIDENTIFIER NOT NULL,
    season_id           INT NOT NULL,
    match_id            UNIQUEIDENTIFIER NULL,
    mmr                 INT NOT NULL,
    rank_tier           NVARCHAR(16) NOT NULL,
    rank_division       TINYINT NULL,
    delta               INT NOT NULL,
    placement           BIT NOT NULL DEFAULT 0,
    created_at          DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    INDEX IX_ranked_player_season (player_id, season_id, created_at)
);

CREATE TABLE economy_ledger (
    ledger_id           BIGINT IDENTITY PRIMARY KEY,
    player_id           UNIQUEIDENTIFIER NOT NULL,
    currency            NVARCHAR(16) NOT NULL,
    delta               INT NOT NULL,
    balance_after       INT NOT NULL,
    source              NVARCHAR(32) NOT NULL,
    reference_id        NVARCHAR(64) NOT NULL,
    created_at          DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    CONSTRAINT UQ_ledger_ref UNIQUE (reference_id, currency)
);

CREATE TABLE purchases (
    purchase_id         UNIQUEIDENTIFIER PRIMARY KEY,
    player_id           UNIQUEIDENTIFIER NOT NULL,
    store               NVARCHAR(16) NOT NULL,
    product_id          NVARCHAR(64) NOT NULL,
    price_usd_cents     INT NOT NULL,
    currency            NVARCHAR(8) NOT NULL,
    receipt_hash        NVARCHAR(128) NOT NULL,
    status              NVARCHAR(16) NOT NULL, -- pending, granted, refunded, fraud
    created_at          DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    INDEX IX_purchases_player (player_id, created_at)
);

CREATE TABLE guild_stats (
    guild_id            UNIQUEIDENTIFIER NOT NULL,
    week_id             INT NOT NULL,
    points              INT NOT NULL DEFAULT 0,
    level               INT NOT NULL DEFAULT 1,
    member_count        INT NOT NULL DEFAULT 0,
    PRIMARY KEY (guild_id, week_id)
);

CREATE TABLE reports (
    report_id           UNIQUEIDENTIFIER PRIMARY KEY,
    reporter_id         UNIQUEIDENTIFIER NOT NULL,
    target_id           UNIQUEIDENTIFIER NOT NULL,
    match_id            UNIQUEIDENTIFIER NULL,
    category            NVARCHAR(32) NOT NULL,
    note                NVARCHAR(500) NULL,
    evidence_url        NVARCHAR(512) NULL,
    status              NVARCHAR(16) NOT NULL, -- open, reviewing, actioned, dismissed
    created_at          DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
    INDEX IX_reports_target (target_id, created_at)
);
```

### 10.3 Redis Keys

| Key | Type | TTL | Purpose |
|---|---|---|---|
| `queue:{mode}:{region}` | Sorted set | 10 min | Queue order |
| `ticket:{ticketId}` | Hash | 10 min | Ticket state |
| `session:{matchId}` | Hash | 2 h | Server/session registry |
| `presence:{playerId}` | String | 5 min | Online/party state |
| `party:{partyId}` | Hash | 2 h | Party membership |
| `ratelimit:{playerId}:{action}` | Counter | 1 min | Abuse prevention |
| `lock:{matchId}` | String | 30 s | Result idempotency |

### 10.4 Blob Containers

| Container | Contents | Retention |
|---|---|---|
| `replays` | Compressed match replays | 7 days |
| `reports` | Voice/evidence clips | 7 days |
| `content` | Addressables catalogs/builds | Permanent versions |
| `telemetry` | Batched events | 30–90 days |
| `builds` | Server/client artifacts | 1 year |

### 10.5 Data Retention & Privacy

- Account deletion: 30-day soft delete, then purge; legal holds excepted.
- Match history: 13 months.
- Economy ledger: 7 years (financial).
- Replays: 7 days (30 days for top 500/anti-cheat).
- Voice evidence: 7 days.
- Telemetry: 90 days raw, aggregated longer.
- No sale of personal data.

---

## 11. Server Infrastructure

### 11.1 Topology

```
                    ┌──────────────────────────────┐
                    │        Azure Front Door       │
                    │   CDN · WAF · rate limiting   │
                    └──────────────┬───────────────┘
                                   │
              ┌────────────────────┼────────────────────┐
              │                    │                    │
       ┌──────▼──────┐      ┌──────▼──────┐      ┌──────▼──────┐
       │  PlayFab    │      │ Azure       │      │  Vivox      │
       │  APIs       │      │ Functions   │      │  Voice      │
       └──────┬──────┘      └──────┬──────┘      └─────────────┘
              │                    │
       ┌──────▼──────┐      ┌──────▼──────┐
       │  Redis      │      │ Azure SQL   │
       │  Queue      │      │ History     │
       └──────┬──────┘      └──────┬──────┘
              │                    │
       ┌──────▼────────────────────▼──────┐
       │   Match Coordinator (Functions)   │
       │   Server allocation + sessions    │
       └──────────────┬───────────────────┘
                      │
       ┌──────────────▼───────────────────┐
       │ PlayFab Multiplayer Servers       │
       │ Fusion headless builds by region  │
       └──────────────┬───────────────────┘
                      │
       ┌──────────────▼───────────────────┐
       │  Photon Fusion Cloud / Relay      │
       │  Session + NAT traversal          │
       └──────────────────────────────────┘
```

### 11.2 Regions

Launch: **US East, US West, EU West, South America, India, Southeast Asia**.  
Season 2: Japan, Australia, Middle East.  
Region selection: client latency probes; matchmaker chooses lowest-latency healthy region with queue supply.

### 11.3 Server Specification

| Resource | Value |
|---|---|
| CPU | 2 vCPU |
| RAM | 4 GB |
| Disk | 20 GB ephemeral |
| Network | 10 Mbps per match, 25 KB/s/client |
| Build | Linux headless, ~250 MB |
| Startup | < 20 s (warm pool) |
| Match capacity | 1 match per server process |
| Tick rate | 30 Hz |
| Max players | 16 (8 in 4v4 team modes, 16 solo in FFA) |
| Shutdown | On result + 30 s |

**Why 2 vCPU:** 30 Hz physics, 8-player TDM / 16-player FFA, server-authoritative projectiles/props, and headroom for anti-cheat logging. Profile in load tests; target 60% CPU at 16 FFA players.

### 11.4 Autoscaling

- Target utilization: **70%**.
- Min warm servers per region: **2**.
- Scale-out: add capacity when queue wait > 20 s or utilization > 70% for 2 min.
- Scale-in: remove idle servers after 10 min; never below 2.
- Pre-warm for scheduled events (season launch, weekends) using historical curves.
- Graceful drain: no new matches; finish existing; shut down.

### 11.5 Capacity Model (1M Registered)

Assumptions:

- 1M registered
- 300k MAU
- 30k DAU
- 6k peak CCU (20% of DAU)
- 750 concurrent 8-player TDM matches (or fewer 16-player FFA matches)
- 30% headroom → **975 servers**

Bandwidth:

- 25 KB/s per client × 8 = 200 KB/s per match
- 750 matches = 150 MB/s ≈ 1.2 Gbps egress
- 30% headroom ≈ 1.6 Gbps

Cost estimate:

- 975 servers × $0.08–$0.15/hour ≈ $78–$146/hour at peak
- 12 peak hours/day ≈ $28k–$53k/month
- Plus PlayFab, SQL, Redis, Blob, CDN, voice, support: **$40k–$80k/month** at this scale

At 100k CCU, the same architecture scales to ~12,500 matches and ~16,000 servers, but requires regional sharding of the coordinator and queue. That is a later stage; the architecture supports it.

### 11.6 DDoS and Abuse

- Azure DDoS Protection on public endpoints.
- Photon Fusion Cloud protection for game sessions.
- Rate limits on PlayFab/Azure Functions.
- No direct client-to-database access.
- Server ports restricted to match traffic; no admin ports exposed.
- WAF rules for obvious bots/scrapers.

### 11.7 Server Lifecycle

1. Coordinator requests server from MPS with region/mode/map.
2. Server starts, reads match config, connects to Fusion Cloud.
3. Server registers session in Redis (`session:{matchId}`).
4. Coordinator returns connection info to clients.
5. Server waits for players; cancels if insufficient.
6. Match runs; server writes events to local buffer; posts result.
7. Server acknowledges result; shuts down; MPS recycles.

### 11.8 Failure Handling

- Server crash: match marked aborted; clients get "match canceled"; no RP loss; rewards based on participation.
- Result post failure: retry with exponential backoff; local durable spool.
- PlayFab outage: queue paused; clients see status; no duplicate grants.
- Region outage: matchmaker drains region; new matches go to nearest healthy region.
- Redis outage: queue falls back to PlayFab Matchmaking; sessions rebuilt from server heartbeats.

---

## 12. Anti-Cheat Design

### 12.1 Principles

- **Server authority is the primary anti-cheat.**
- Detection is layered: prevention, validation, anomaly detection, review.
- No kernel-level anti-cheat on mobile.
- Privacy and platform rules respected.
- False positives are costly; bans require evidence.

### 12.2 Validation Matrix

| Cheat | Prevention | Detection |
|---|---|---|
| Speed hack | Server movement simulation; speed cap | Position delta vs. max speed |
| Teleport | Server capsule sweep; max delta/tick | Sudden displacement, collision bypass |
| Fly / infinite jetpack | Server fuel/state | Fuel consumption vs. position |
| Rapid fire | Server fire rate | Shot intervals below weapon minimum |
| Infinite ammo | Server ammo | Mismatch between client fire and server ammo |
| Damage hack | Server damage only | Damage events vs. weapon/range/LOS |
| Range hack | Server range check | Hit distance > weapon max |
| Wallhack | Server LOS; no client enemy positions beyond AOI | Pre-aim statistics, report clustering |
| Aim snap | Server hit validation; aim assist server-bounded | Headshot rate, snap angle, reaction time |
| Ability spam | Server cooldowns/charges | Cast timestamps |
| Economy hack | Server grants only | Ledger reconciliation, receipt fraud |
| Match result hack | Signed server result | Signature/idempotency validation |
| Client tamper | Play Integrity / App Attest, obfuscation, pinning | Integrity verdicts, crash patterns |
| Botting | Behavioral analysis | Input entropy, timing patterns, progression curves |

### 12.3 Server Validation Rules

```
max_horizontal_speed = 8.5 m/s (movement) or 22 m/s (launched)
max_vertical_speed = 18 m/s
max_position_delta_per_tick = speed * tick_delta * 1.25
max_fire_rate = weapon.rpm * 1.05
max_ability_rate = 1 / cooldown * 1.02
max_hitscan_range = weapon.max_range + 1 m
max_projectile_range = weapon.max_range + 2 m
max_explosion_radius = ability.radius + 0.25 m
lag_compensation_cap = 200 ms
```

- Reject and log, never crash.
- Repeated rejections trigger a review flag.
- Do not ban on a single anomaly; use rolling windows.

### 12.4 Detection Pipeline

```
Server events → Service Bus → Data Explorer
  → rules (headshot %, accuracy, speed, damage, reports)
  → risk score
  → review queue / auto-action for high-confidence
  → ban wave + appeal
```

**Signals:**

- Headshot rate > 85% over 200 kills.
- Accuracy > 70% with marksman weapons over 50 matches.
- KD > 8 in ranked over 30 matches.
- Damage per shot above weapon maximum.
- Impossible reaction time (< 80 ms) repeated.
- Report rate > 5× average.
- New account with rapid rank climb.
- Device integrity failures.

### 12.5 Client Integrity

- **Android:** Play Integrity API; verify verdict server-side.
- **iOS:** App Attest; verify on backend.
- Root/jailbreak detection: risk signal, not automatic ban.
- Obfuscation: IL2CPP, code stripping, string encryption for sensitive constants.
- Certificate pinning for backend calls.
- No secrets in client; all server APIs authenticated.
- Tamper detection: hash checks, debugger checks (risk signal).

### 12.6 Economy Anti-Fraud

- Receipt validation with Google/Apple.
- Idempotency keys on all grants.
- Velocity limits: max 20 purchases/day/account; review high spend.
- Refund/chargeback handling.
- Device/account graph for fraud rings.
- Currency ledger reconciliation daily.

### 12.7 Ban Policy

| Offense | First | Second | Repeat |
|---|---|---|---|
| Cheating | 30 days | Permanent | Device/account ban |
| Boosting/win trading | Rank reset | Season ban | Permanent |
| Hate speech | 7 days chat mute | 30 days | Permanent |
| Griefing | Warning | 7 days | 30 days |
| Exploit abuse | Rollback + 7 days | 30 days | Permanent |

- Bans are applied via PlayFab + game server.
- Appeals within 72 hours.
- Evidence retained 90 days.

---

## 13. Client Performance

### 13.1 Budgets

| Metric | Low-end | High-end |
|---|---|---|
| Frame rate | 30 FPS | 60 FPS |
| CPU main thread | < 20 ms | < 12 ms |
| GPU | < 28 ms | < 14 ms |
| Draw calls | ≤ 120 | ≤ 250 |
| Visible triangles | ≤ 90k | ≤ 250k |
| Physics active bodies | ≤ 60 | ≤ 100 |
| Ragdolls | 3 | 6 |
| Particle systems | 20 | 40 |
| Memory | ≤ 220 MB | ≤ 400 MB |
| Texture memory | ≤ 180 MB | ≤ 400 MB |
| Network | 20–40 KB/s | 20–40 KB/s |

### 13.2 Optimizations

- Object pooling for projectiles, VFX, damage numbers, ragdolls, debris, UI cells.
- Addressables + asset unloading.
- LOD groups for heroes/props; impostors for distant props.
- GPU instancing for debris/foliage.
- Occlusion culling baked per map; no real-time occlusion.
- Physics layers and `Physics.IgnoreCollision` for cosmetic objects.
- Fixed 30 Hz simulation; render interpolation.
- Avoid per-frame allocations in gameplay; use structs and pools.
- Use `Unity.Mathematics` where helpful; avoid LINQ in hot paths.
- Batch UI canvas rebuilds; separate HUD/menu canvases.
- Shader variants stripped per quality tier.

### 13.3 Device Matrix

| Tier | Examples | Target |
|---|---|---|
| Low | Snapdragon 660, Exynos 9611, 3 GB RAM | 30 FPS, 720p, low effects |
| Mid | Snapdragon 778G, Dimensity 900 | 45–60 FPS, 900p |
| High | Snapdragon 8 Gen 1+, A15+ | 60 FPS, 1080p |
| Min iOS | iPhone 8 | 30 FPS, 720p |
| Recommended iOS | iPhone 12+ | 60 FPS |

---

## 14. CI/CD and Testing

### 14.1 Build Pipeline

```
Push to main
 → Unity Cloud Build / GitHub Actions
 → EditMode tests
 → PlayMode tests
 → Android/iOS build
 → Addressables build
 → Server Linux build
 → Artifact upload
 → Staging deploy
 → Smoke test (bot match)
 → Manual QA gate
 → Production staged rollout
```

### 14.2 Test Strategy

| Layer | Tests |
|---|---|
| Unit | Damage formulas, XP, economy, cooldowns, MMR |
| PlayMode | Movement, abilities, weapons, UI flows |
| Network | 2-client prediction, lag simulation, reconnect, result validation |
| Load | 1,000 bot matches; server CPU/bandwidth |
| Device | 12-device matrix, thermal throttling, low battery |
| Security | Auth, receipt replay, tampered results, rate limits |
| Localization | 6 languages, text expansion, RTL? (Arabic later) |
| Compliance | Privacy, age gate, purchases, ads |

### 14.3 Load Testing

- Bot clients simulate real input at 30 Hz.
- Scenarios: 100, 500, 1,000 concurrent matches.
- Measure: server CPU, memory, tick time, bandwidth, match completion, result post success.
- Failure gates: tick time > 25 ms at p95, packet loss > 2%, result failure > 0.1%.

### 14.4 Telemetry

- Client: FPS, memory, crash, load time, UI flow, matchmaking time.
- Server: tick duration, player count, disconnects, validation rejects, result time.
- Gameplay: kills, deaths, weapon/hero pick/win rates, TTK, damage, objectives.
- Economy: sources/sinks, purchases, grants, refunds, currency balance.
- Anti-cheat: validation rejects, anomaly scores, reports.

---

## 15. Security & Compliance

- TLS 1.2+ for all traffic; certificate pinning.
- No secrets in client; server APIs use short-lived tokens.
- PlayFab server APIs restricted to Azure Functions with managed identity.
- Database encrypted at rest and in transit.
- PII minimized; no precise location, contacts, or photos.
- Age gate; under-13 restrictions (no purchases, chat, voice, ads).
- GDPR/CCPA data export/delete flows.
- COPPA-compliant parental consent where required.
- Terms of service, privacy policy, EULA.
- Loot box odds disclosure if added.
- Accessibility and store compliance.
- Incident response plan and security contact.

---

## 16. Technical Risks & Mitigations

| Risk | Impact | Mitigation |
|---|---|---|
| Mobile thermal throttling | FPS drops, battery drain | 30 Hz sim, quality tiers, thermal API, cap 60 FPS |
| Netcode complexity | Delays MVP | Use Fusion prediction, start with host mode prototype, dedicated later |
| Server cost | Unsustainable at scale | 8-16 player matches, 30 Hz, autoscaling, regional density |
| Physics jitter | Bad feel | Server authority, clamps, cosmetic ragdolls, no client prop authority |
| Cheating | Reputation damage | Server authority, integrity APIs, replay review |
| Content pipeline | Slow seasons | Data-driven SOs, modular art kits, outsourcing |
| Matchmaking dead regions | Long queues | Bots, region expansion, time-of-day playlists |
| Backend outages | No login/rewards | Offline tutorial, retries, graceful degradation |
| 3-person team burnout | Missed milestones | Ruthless scope, contractor art, MVP gates |

---

## 17. Architecture Acceptance Criteria

- [ ] Server runs headless in Fusion Server Mode and completes a 4v4 match.
- [ ] Client predicts movement and reconciles without visible rubber-banding at 150 ms.
- [ ] Hitscan, projectile, explosive, melee, and ability damage are server-validated.
- [ ] Match results are posted with idempotency and cannot be forged by clients.
- [ ] PlayFab login, inventory, currency, and match rewards work end-to-end.
- [ ] Matchmaker forms a 4v4 match within 45 s at peak in primary regions.
- [ ] Dedicated servers autoscale and drain gracefully.
- [ ] 1,000 bot matches run at p95 tick < 25 ms in load test.
- [ ] Reconnect works within 90 s in casual and 120 s in ranked.
- [ ] Anti-cheat rejects speed, fire-rate, ammo, cooldown, and range violations.
- [ ] Store purchases validate receipts server-side and ledger every grant.
- [ ] Low-end device meets 30 FPS target with 3 ragdolls and 60 debris pieces.
- [ ] No client secret or server key is present in the mobile build.
