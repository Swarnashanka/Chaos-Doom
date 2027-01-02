# CHAOS DOOM
### Production Design Bible — v1.0
**"The world ended. The party started."**

---

## 1. High Concept

**Chaos Doom** is a free-to-play, 3D, cross-platform mobile hero shooter built around fast jetpack combat, readable physics chaos, and 5–8 minute matches. The Doomstorm has shattered the world into floating arenas. Survivors strap on rift-powered jetpacks and fight for Chaos Cores in a televised apocalypse sport.

- **Genre:** Third-person hero shooter / physics party combat
- **Platforms:** Android and iOS, cross-play; optional Bluetooth/USB controller
- **Session length:** 4–8 minutes
- **Core team size:** 3 people (design/production, Unity engineering, art/animation) plus selective outsourcing
- **Engine:** Unity 6 LTS + URP
- **Networking:** Photon Fusion 2.1 dedicated server mode online, plus direct Hotspot LAN over local TCP/UDP (no internet)
- **Backend:** PlayFab (identity, economy, inventory, stats, matchmaking, leaderboards, live ops)
- **Business model:** Cosmetic-only free-to-play, seasonal Chaos Pass, direct cosmetic purchases, optional rewarded ads
- **Audience:** Ages 12–35; fans of Mini Militia, BombSquad, Brawl Stars, Stumble Guys, and battle royale shooters
- **Visual target:** Stylized "toybox apocalypse" — chunky silhouettes, saturated cyan/magenta/amber, dark navy shadows, readable at 5 inches

> **Working title note:** "Chaos Doom" is used as the product name for this bible. Before commercial launch, run trademark clearance in target territories and secure the relevant app-store names and social handles.

---

## 2. Product Promise

Every 30 seconds, something should happen that makes the player laugh, gasp, or want to clip it.

**The four experience promises:**

1. **I can move like a hero in under 10 seconds.** Touch the stick, jump, double-jump, jetpack — the character feels alive immediately.
2. **Every fight has an escape route.** Verticality, dodge, wall-kick, and jetpack create outplay moments rather than cover-camping.
3. **Chaos is legible.** Explosions throw bodies, props, and objectives in predictable directions. The player can read the joke and learn from it.
4. **Fairness is visible.** No stat boosts for sale. The player who wins is the player who aimed, moved, and used their kit better.

---

## 3. Core Pillars

| Pillar | Design meaning | Test question |
|---|---|---|
| Fast combat | TTK 0.6–1.4 s, respawns 4 s, constant movement | Is the player waiting or playing? |
| Physics chaos | Explosions, ragdolls, throwables, destructibles, hazards | Can the player create an unscripted story? |
| Jetpack freedom | Vertical routes, air combat, fuel management | Does every map have a meaningful third dimension? |
| Hero identity | 20 kits with one clear fantasy each | Can silhouettes and abilities be recognized at 20 m? |
| Competitive integrity | Server authority, cosmetic-only monetization, visible rank | Can a free player beat a paying player? |
| Mobile-first | 30 FPS low-end, 60 FPS high-end, thumb reachability | Can it be played comfortably on a 5.5-inch screen? |

---

## 4. Unique Selling Points

1. **Jetpack hero shooter with real physics.** Not just vertical movement: explosions launch players, props, flags, and each other.
2. **Chaos Mode.** A 4v4 objective mode where the arena itself becomes a player through scheduled Doomstorm events.
3. **20 heroes, five roles, no power purchases.** Every hero is earnable through play. Every weapon is available in the sandbox.
4. **Short, broadcast-style matches.** A 6-minute match with a 20-second highlight card makes mobile sessions feel complete.
5. **Fair mobile economy.** Battle pass and cosmetics only. No hero stats, weapon levels, or pay-to-win consumables.
6. **Designed for low-end devices.** 30 FPS floor, 120 draw calls, 90k triangles in match, optional effects quality.

---

## 5. Launch Scope (v1.0)

| Category | Launch content |
|---|---|
| Heroes | 20 (4 per role: Tank, Fighter, Assassin, Support, Marksman / long-range) |
| Weapons | 12 primary weapons, 4 grenades, universal melee |
| Maps | 10 |
| Launch modes | Team Deathmatch (4v4), Free For All (16), Capture the Flag (4v4), Chaos Mode (4v4) |
| Post-launch modes | King of the Hill, Survival Arena, Payload Escort, Bomb Defusal |
| Progression | Account levels 1–100, hero mastery, weapon mastery, 3 daily / 5 weekly quests, achievements |
| Ranked | 7 tiers, seasonal soft reset, regional leaderboards |
| Social | Friends, party (5), guilds (50), text chat, voice chat, spectator, replays |
| Monetization | Chaos Pass, direct skins, emotes, banners, spawn effects, optional rewarded ads |
| Live ops | 8-week seasons, mid-season event, rotating store |

---

## 6. Design Guardrails

These are non-negotiable for v1.0 unless the game is re-approved at a milestone gate.

- **No gameplay advantage for real money.** No hero purchases, weapon upgrades, stat boosts, extra ability charges, or ranked-only items.
- **All 20 heroes are earnable without premium currency.** Starter heroes plus a transparent unlock path.
- **No paid random loot boxes at launch.** Cosmetic drops, if added later, must disclose odds and include duplicate protection.
- **Server authoritative for damage, economy, progression, and match results.**
- **Friendly fire is off in ranked and casual launch modes** except where a mode explicitly states otherwise.
- **Match length target:** 5–8 minutes including hero select and results.
- **Low-end performance floor:** 30 FPS at 720p internal resolution on a Snapdragon 660-class device with effects quality low.
- **No mid-match interstitial ads.** Rewarded ads are opt-in, capped, and outside active matches.

---

## 7. Documentation Map

| Document | Contents |
|---|---|
| [01 — GDD: Core Gameplay](docs/01_GDD_Core_Gameplay.md) | Vision, loop, controls, movement, camera, health, match flow, onboarding |
| [02 — Combat & Weapons](docs/02_Combat_Weapons.md) | Damage model, 12 weapons, melee, grenades, balance, mastery |
| [03 — Hero Designs](docs/03_Hero_Designs.md) | 20 heroes with lore, appearance, kits, stats, difficulty |
| [04 — Physics System](docs/04_Physics_System.md) | Explosion model, ragdolls, throwables, destructibles, hazards, networking |
| [05 — Maps & Game Modes](docs/05_Maps_And_Modes.md) | 4 launch modes, 4 expansion modes, 10 maps, spawn rules |
| [06 — Progression, Economy & Monetization](docs/06_Progression_Economy_Monetization.md) | XP, quests, ranked, currency, pass, store, forecasts |
| [07 — UI/UX, Art & Social](docs/07_UI_UX_Art_Social.md) | Wireframes, HUD, controls, accessibility, art direction, friends/guilds/voice/replays |
| [08 — Technical Design Document](docs/08_TDD_Technical_Architecture.md) | Unity architecture, Fusion, PlayFab, database, matchmaking, anti-cheat, scaling |
| [09 — Roadmap & Production Plan](docs/09_Roadmap_Production.md) | 3-month MVP, full launch roadmap, budget, risks, KPIs |
| [10 — Data Appendix](docs/10_Data_Appendix.md) | Formulas, schemas, balance tables, launch checklist |
| [UI Wireframes (HTML)](docs/wireframes/index.html) | Visual low-fidelity prototypes of Home, HUD, Hero Select, Results, Pass, Social |
| [Mini Militia Reference Analysis](docs/MINI_MILITIA_REFERENCE_ANALYSIS.md) | Installed Mini Militia 4.2.8 mod: nature, menu/connection model, comparison and Chaos Doom change ideas |
| [Mobile UI Settings References](docs/MOBILE_UI_SETTINGS_REFERENCES.md) | BombSquad and Honor of Kings main-menu/settings UX patterns and prioritized Chaos Doom improvements |
| [Generated Balance Report](docs/generated/BalanceReport.md) | TTK, hero stats, progression, ranks, capacity — rebuilt from the catalog by code |

---

## 8. Technical Stack Decision Summary

| Layer | Decision | Why |
|---|---|---|
| Engine | Unity 6 LTS, URP | Mobile maturity, URP scalability, strong tooling |
| Netcode | Photon Fusion 2.1, Server Mode | Tick-based prediction, dedicated authority, proven mobile scale |
| Transport / relay | Photon Fusion Cloud + dedicated servers | Managed Photon cloud and room orchestration |
| Identity | PlayFab Login (device, Google Play Games, Apple Game Center, optional email) | Cross-platform account model |
| Economy | PlayFab Economy v2 + Inventory | Server-validated currencies and cosmetics |
| Progression | PlayFab Statistics + title data + Azure Functions | Flexible, auditable progression |
| Matchmaking | PlayFab Matchmaking + custom queue service | Skill, latency, party, backfill |
| Leaderboards | PlayFab Leaderboards + scheduled resets | Regional and seasonal ranking |
| Live ops | PlayFab Title Data, Remote Config, Content | No app update for tuning |
| Game servers | Fusion headless builds on PlayFab Multiplayer Servers / Azure Kubernetes Service | Autoscaling and regional deployment |
| Database | PlayFab entities + Azure SQL (match history) + Redis (queue/session cache) + Blob (replays) | Right store for each workload |
| Voice | Vivox | Mobile, cross-platform, 3D positional voice |
| Analytics | PlayFab Events + Azure Data Explorer / Power BI | Funnel, economy, balance telemetry |
| Crash/APM | Unity Cloud Diagnostics + Sentry | Mobile crash triage |
| CI/CD | GitHub Actions + Unity Build Automation + containerized server builds | 3-person team leverage |

---

## 9. Scale Assumptions ("1 Million Players")

The architecture is designed for **1,000,000 registered players**, with a realistic operating target of:

- 300,000 monthly active players
- 30,000 daily active players
- 6,000 peak concurrent users
- 1,000 concurrent 8-player TDM matches at peak, with 30% headroom (16-player FFA costs more)
- 30 Hz dedicated simulation, 20 Hz snapshot send rate
- 8-week seasons with 2 content patches per season

The same architecture can scale horizontally to 100,000 CCU by adding match-server capacity and sharding queue services. The design does **not** assume a single monolithic server.

---

## 10. Three-Month MVP Definition

The MVP is deliberately smaller than launch:

- 1 map (Riftyard), 4 heroes (one per launch-role sample: Rook, Kestrel, Wisp, Lumen), 4 weapons
- 4v4 Team Deathmatch with bots and online play
- Touch controls, jetpack, dodge, one ability per hero, ultimate
- PlayFab login, player profile, soft currency, one cosmetic set
- Server-authoritative combat and basic anti-cheat
- No ranked, battle pass, guilds, voice, spectator, or replays

This is achievable in 12 weeks by a focused 3-person team **only if** the team uses purchased/stylized placeholder art and cuts all non-essential meta systems. The detailed plan is in [09 — Roadmap](docs/09_Roadmap_Production.md).

---

## 11. What "Commercial Quality" Means Here

A commercial launch requires more than feature completeness:

- 60 FPS on recommended devices; stable 30 FPS on the minimum device
- Sub-150 ms input-to-photon feel on 4G, with regional servers
- Crash-free sessions above 99.5%
- Matchmaking under 45 seconds at peak in primary regions
- Clear onboarding, readable UI, and no dead-end screens
- Economy telemetry and fraud controls
- Moderation, reporting, privacy, and age-gate flows
- A content pipeline that can ship a season every 8 weeks

The documents that follow define the systems, numbers, and production plan to reach that bar.

---

## 12. Reading Order

1. **Product / creative leads:** README → 01 → 03 → 05 → 06 → 07
2. **Engineering:** README → 01 → 02 → 04 → 08 → 10
3. **Art / animation:** 03 → 05 → 07
4. **Production / publishing:** 06 → 09 → 10
5. **Engineers starting today:** README → 08 §5–7 → `packages/com.chaosdoom.core` → `tests/` → 10

---

## 13. Repository Layout

```
Chaos Doom/
├── docs/                         design bible + generated balance report + wireframes
├── game/                         Unity 6 project
│   ├── Assets/_Project/
│   │   ├── Data/                 machine-readable catalogs (heroes, abilities, weapons, maps, modes, ranks)
│   │   ├── Scripts/Data/         ScriptableObject authoring assets
│   │   ├── Scripts/Runtime/      playable bootstrap: catalog loader, 30 Hz match loop, primitive views
│   │   ├── Resources/Audio/      curated 32-clip sound bank (29 WAV one-shots + 3 OGG loops)
│   │   ├── Editor/               build-time catalog sync to StreamingAssets, audio import rules
│   │   ├── Tests/EditMode/       in-editor smoke tests for the core simulation and catalogs
│   │   └── Tests/PlayMode/       bootstrap smoke test (8 combatants, 30 Hz ticking, full kits)
│   ├── Packages/                 UPM manifest; Fusion/PlayFab SDKs are vendored
│   └── ProjectSettings/
├── packages/com.chaosdoom.core/  engine-independent gameplay rules (UPM package)
│   └── Runtime/                  simulation, combat, movement, abilities, status, replication, progression, economy, validation
├── src/ChaosDoom.Core/           .NET build of the same core sources
├── tests/ChaosDoom.Core.Tests/   xUnit suite + catalog validation
├── tools/BalanceReport/          generates docs/generated/BalanceReport.md
├── tools/MatchSim/               headless 4v4 TDM bot simulation
├── tools/android/                one-time Android module + SDK/NDK/JDK installer
├── tools/audio/                  Earshot sound-bank generator + pack log
└── .github/workflows/ci.yml      build, test, stale-report check, sim smoke test
```

The core is authored once in `packages/com.chaosdoom.core` and compiled twice:
Unity compiles it through the local UPM package (`noEngineReferences: true`), and
`src/ChaosDoom.Core` compiles the identical files for `dotnet test` and the
headless server. There is no duplicated gameplay logic.

## 14. Build & Test

```powershell
# Run the rules and content tests (447 tests at time of writing)
dotnet test tests/ChaosDoom.Core.Tests/ChaosDoom.Core.Tests.csproj

# Run the same core smoke tests inside Unity (EditMode)
& "C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe" `
  -batchmode -nographics -projectPath game `
  -runTests -testPlatform EditMode -testResults unity-tests.xml

# Run the playable-bootstrap smoke test inside Unity (PlayMode)
& "C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe" `
  -batchmode -nographics -projectPath game `
  -runTests -testPlatform PlayMode -testResults unity-playmode.xml

# Build a Windows player (creates the boot scene on first run)
& "C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe" `
  -batchmode -nographics -projectPath game `
  -executeMethod ChaosDoom.Editor.BuildScript.BuildWindows -logFile build.log

# Build the mobile-browser WebGL player into docs/play (served by GitHub Pages)
& "C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe" `
  -batchmode -nographics -quit -buildTarget WebGL -projectPath game `
  -executeMethod ChaosDoom.Editor.BuildScript.BuildWebGL -logFile unity-webgl-build.log

# One-time: install Unity Android Build Support plus SDK / NDK / OpenJDK.
# This needs an administrator prompt; the script re-launches itself elevated.
powershell -ExecutionPolicy Bypass -File tools/android/Install-UnityAndroidModule.ps1

# Android release builds require a release keystore kept outside this repo.
# Generate one once with Unity's bundled keytool (or Android Studio) and export
# the paths/passwords into the shell. Never commit the keystore or passwords;
# .gitignore excludes *.keystore, *.jks and *.p12.
$ks = "$env:USERPROFILE\keys\chaosdoom-release.p12"
& "C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Data\PlaybackEngines\AndroidPlayer\OpenJDK\bin\keytool.exe" `
  -genkeypair -v -keystore $ks -storetype PKCS12 -alias chaosdoom `
  -keyalg RSA -keysize 2048 -validity 10000
$env:CHAOSDOOM_ANDROID_KEYSTORE = $ks
$env:CHAOSDOOM_ANDROID_KEYSTORE_PASSWORD = "<keystore password>"
$env:CHAOSDOOM_ANDROID_KEYALIAS = "chaosdoom"
$env:CHAOSDOOM_ANDROID_KEYALIAS_PASSWORD = "<key password>"  # optional; defaults to keystore password
$env:CHAOSDOOM_VERSION = "0.1.0"       # default 0.1.0; -chaosVersion also accepted
$env:CHAOSDOOM_VERSION_CODE = "1"      # default 1; -chaosVersionCode also accepted

# Build the signed release APK into game/Builds/Android/ChaosDoom.apk
& "C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe" `
  -batchmode -nographics -quit -buildTarget Android -projectPath game `
  -executeMethod ChaosDoom.Editor.BuildScript.BuildAndroid -logFile unity-android-build.log

# Build the signed release App Bundle (AAB) into game/Builds/Android/ChaosDoom.aab
& "C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe" `
  -batchmode -nographics -quit -buildTarget Android -projectPath game `
  -executeMethod ChaosDoom.Editor.BuildScript.BuildAndroidAppBundle -logFile unity-android-aab.log

# Regenerate the balance report from the catalogs
dotnet run --project tools/BalanceReport

# Play a headless 4v4 match with bots (no Unity required)
dotnet run --project tools/MatchSim

# Run 100 simulated matches and check pacing / side bias
dotnet run --project tools/MatchSim -- --count 100

# Run a batch at a specific offline bot tier (easy | normal | hard; default normal)
dotnet run --project tools/MatchSim -- --count 100 --difficulty hard

# Measure snapshot sizes and verify an input-log replay reproduces the hash
dotnet run --project tools/MatchSim -- --netcode

# Build everything
dotnet build ChaosDoom.slnx -c Release
```

Android release builds (`BuildAndroid` / `BuildAndroidAppBundle`; also under the
Unity menu **Chaos Doom**) use IL2CPP + `arm64-v8a` only, minSdk 26, targetSdk
36, managed stripping **Medium** (`Assets/_Project/link.xml` preserves the
Newtonsoft-deserialized `ChaosDoom.Core.Content` DTOs and the
`UnityEngine.PhysicsModule` colliders, `SphereCollider`/`CapsuleCollider`/
`BoxCollider`/`MeshCollider`, that `GameObject.CreatePrimitive` adds at runtime
and that device QA showed being stripped before the fix), IL2CPP `OptimizeSize`,
and R8 minification for release. They apply the adaptive Android launcher icon
and branded splash from `game/Assets/_Project/Branding/Android/`, set
`allowBackup=false` and `usesCleartextTraffic=false` in the generated manifest,
and restore signing fields after the build so credentials are never written to
tracked `ProjectSettings.asset`. Signing env vars are
`CHAOSDOOM_ANDROID_KEYSTORE`, `CHAOSDOOM_ANDROID_KEYSTORE_PASSWORD`,
`CHAOSDOOM_ANDROID_KEYALIAS`, optional `CHAOSDOOM_ANDROID_KEYALIAS_PASSWORD`
(command-line equivalents: `-chaosAndroidKeystore`,
`-chaosAndroidKeystorePassword`, `-chaosAndroidKeyalias`,
`-chaosAndroidKeyaliasPassword`). Missing signing credentials fail the build
with an explicit error. Verify release artifacts with `aapt2 dump
badging/permissions`, `apksigner verify --verbose --print-certs --min-sdk-version
26`, `zipalign -c -v 4`, and `bundletool validate --bundle` (bundletool ships
under Unity's AndroidPlayer tools). `BuildScript.ConfigureAndroidRelease`
re-applies the saved release settings without building or signing.

The Windows player output lands in `game/Builds/Windows/ChaosDoom.exe`. To run a
two-process playtest on one machine:

```powershell
# authoritative server, no window
.\game\Builds\Windows\ChaosDoom.exe -batchmode -nographics `
  -chaosMode server -chaosSession playtest-1 -logFile host.log

# second terminal: client
.\game\Builds\Windows\ChaosDoom.exe `
  -chaosMode client -chaosSession playtest-1 -logFile client.log
```

CI (`.github/workflows/ci.yml`) always runs the `dotnet` build, the full test
suite, the balance-report stale check, and the 100-match smoke test. The Unity
EditMode/PlayMode job runs when the repository variable `UNITY_CI` is `true`
(plus `UNITY_LICENSE` and, for first activation, `UNITY_EMAIL` /
`UNITY_PASSWORD` secrets); without them it is skipped, so run the two Unity
commands above locally.

`MatchSim` drives the authoritative `MatchSimulation` from `packages/com.chaosdoom.core`:
a fixed 30 Hz loop that consumes `InputCommand` structs and produces movement,
hitscan damage, abilities, kills, respawns, status effects, and a deterministic
state hash. This is the exact loop Photon Fusion feeds once networking is
installed. Offline bots use deterministic three-tier `SimpleBot`/`BotProfile`
rules (Easy/Normal/Hard; `--difficulty` selects a tier). Beyond approach,
strafe and burst fire, bots probe `WorldGrid` obstacles and detour when
blocked, jump/re-detour when stuck, steer to needed pickups while keeping aim
on enemies, jetpack toward elevated targets or pickups, and gate abilities by
target type, range, protection and blast radius. Measured 2027-01-02 over 300
matches per tier: Easy 246.2 s average / 72.3% close, Normal 210.0 s / 77.3%
close (600-match Normal side split 49/51), Hard 154.4 s / 70.7% close, 0%
timeouts in every tier; close rates run slightly above the printed 60-70%
advisory band because symmetric bots now produce fewer blowouts.

`--netcode` captures the same loop through the replication layer. On the
reference 8-player match it reports a **583-byte keyframe** and roughly
**218-byte median deltas** (350-byte p95, 467-byte peak) per simulation tick.
The measured 20 Hz reliable-data stream, one client, with a keyframe every
three seconds, is:

- keyframe: **663-byte average** across 68 packets
- delta: **235.4-byte average, 224-byte median, 355-byte p95, 489-byte peak**
- bandwidth: **4,848 B/s (38.8 kbit/s) per client**
- 4,120 packets, **0 rejected**, receiver reassembled to the last sent tick;
  replay hash **`0x8D75E566`** matches the live run

It then replays the recorded input log against a fresh simulation and asserts
every state hash matches. Snapshots, deltas, protocol framing, and replays live
in `packages/com.chaosdoom.core/Runtime/Replication` and are covered by the same
`dotnet test` run as the rest of the core.

`MatchSim` builds its roster from the shipped JSON catalogs — heroes, weapons,
and the 60-entry `abilities.json` kit catalog — so the headless match exercises
the same content the Unity client will load. Every hero gets a complete
three-slot kit. Entries marked `runtimeReady` are faithful to the design;
design-only entries still cast their documented approximation, and their `notes`
field names the missing system (deployables, portals, invisibility, tethers,
rewinds, decoys, marks). Seven area abilities — Caldera, Plague Bloom, Dawn,
Healing Spring, Oasis, Sanctuary, and Arrow Storm — run as persistent zones that
pulse damage, healing, and statuses on the server's tick.

### Play on your phone (WebGL)

The mobile-playable demo is published from `docs/play/` with GitHub Pages:

**https://swarnashanka.github.io/Chaos-Doom/play/**

- **Phone / tablet:** open the link, rotate to landscape, tap **TAP TO PLAY**
  (asks the browser for fullscreen and landscape lock), then choose **PLAY** on
  the Chaos Doom menu. In the match, move with the
  floating left stick, drag the right side to aim, and use **FIRE**, **JUMP**,
  **JET**, **RELOAD**, **SWAP**, **MELEE**, **GRENADE**, **SLAM**, **A1**,
  **A2** and **ULT**. Hold **MELEE** for the heavy wind-up, hold **GRENADE**
  to cook and release to throw (release before the fuse or it detonates at
  your feet), and tap **SLAM** while more than 4 m above the ground. A second
  **FIRE** button sits
  just above the movement stick so the left thumb can shoot while the right
  thumb aims; holding the right-hand **FIRE** button and dragging that same
  thumb also aims. The top-left **MENU** button (or Esc on desktop) opens the
  pause overlay with Resume, Restart Match and Main Menu; the top-right
  **SCORE** button toggles the score sheet (rank or team, hero, kills, deaths,
  damage). At centre bottom, the HUD shows the numeric health and fuel bars
  with a live 3D preview of the held weapon above the health bar. No install,
  no permissions.
- **Desktop browser:** open the same link and choose **PLAY** (Enter also
  starts), or open CONTROLS / GRAPHICS from the menu; in the match use WASD +
  mouse + Q/E/F/R, V for Rift Fist melee (tap for the light combo, hold for
  the heavy strike), G held to cook and released to throw a grenade, C for the
  air slam, H (or the top-right **SCORE** button) for the score sheet, and
  1 / 2 / Tab to swap primary and M1 Tap sidearm; a Fullscreen button sits in
  the bottom-right corner. The game is landscape-only: portrait phone
  viewports get a rotate prompt.
- The WebGL player runs the offline match: PLAY uses the saved menu selection
  (4v4 TDM or 16-player FFA, selected hero and duration). The HOTSPOT LAN
  host/join buttons in the menu fall back to a local bot match with the same
  choices because the netcode assembly (Fusion and the local socket transport)
  is excluded from WebGL. Android
  Build Support is installed through `tools/android/Install-UnityAndroidModule.ps1`,
  `BuildScript.BuildAndroid` writes `game/Builds/Android/ChaosDoom.apk`, and
  `BuildScript.BuildAndroidAppBundle` writes `game/Builds/Android/ChaosDoom.aab`.
  PlayFab login is attempted in the background and never blocks play.
- Add `?touch=1` to the URL (or `-chaosTouch` to a desktop player) to force the
  touch HUD and buttons on a non-touch screen for testing.
- The 32-clip sound bank ships inside the WebGL and Android builds: menu music,
  arena ambience, weapon/combat cues and UI blips play from the first tap or
  click (browsers unlock audio on that gesture; the muted-tab / locked-audio mute
  applies as usual).

The build uses the custom template `Assets/WebGLTemplates/ChaosDoomMobile`
(full-viewport canvas, branded SVG lockup and loading screen with rotating
field notes, mobile "Tap to play" gate, branded rotate overlay and favicon) and writes
gzip-compressed files plus a JavaScript decompressor fallback
(`PlayerSettings.WebGL.decompressionFallback = true`) so the static GitHub Pages
host needs no special headers. `BuildScript.BuildWebGL` owns the WebGL player
settings and output path. Before building, `ApplyWebGLTextureBudget` applies a
WebGL-only texture budget: 2048 px maps are imported at 1024 px for WebGL and
every baked map uses Crunch compression, keeping the data archive under GitHub
Pages' 100 MB per-file limit and quick to load on a phone (desktop and Android
imports keep their original sizes). The shipped WebGL data archive is about
49 MB (62 MB total WebGL build, including the ambientCG environment PBR sets
and 22 arena models), still under GitHub Pages' 100 MB per-file limit, and
renders unchanged in the browser.

### Play it in Unity

Open `game/` in Unity 6.6, open any scene, and press Play. `MainMenuBootstrap`
auto-creates itself after the scene loads and shows the front-end menu over the
Riftyard arena; pressing **PLAY** (or Enter) spawns `MatchBootstrap`, which reads
the catalogs from `Assets/_Project/Data` and starts the selected mode
(default 4v4 TDM; 16-player FFA when chosen in HOTSPOT LAN). The local
player's selected hero is player-controlled; every other slot is a bot. Solo
PLAY shows a **BOT EASY / NORMAL / HARD** selector on the mode strip; the
choice persists in `PlayerPrefs` (`chaos.bots.difficulty`, default Normal) and
is snapshotted when a match starts.

- WASD move, Space jump, Left Shift jetpack, mouse aim/fire
- Q / E / F cast Ability 1 / Ability 2 / Ultimate
- R reload, V Rift Fist melee (tap = light combo, hold = heavy strike)
- G hold to cook and release to throw the equipped grenade (Frag / Flash / Sticky)
- C air slam while more than 4 m above the ground
- 1 / 2 / Tab swap primary and M1 Tap sidearm
- H toggles the score sheet (or click/tap the top-right **SCORE** button)
- Esc opens the pause overlay (Resume, Restart Match, Main Menu); the HUD
  top-left **MENU** button does the same with mouse or touch
- Enter or the REMATCH button starts another match on the result screen;
  MAIN MENU returns to the front-end

**In-match HUD.** The match screen keeps only the corner buttons, crosshair,
banners/respawn timer and a centre-bottom cluster: a transparent live 3D
preview of the held weapon floating over the scene (with slot, name, ammo and
reload/swap state) above a numeric HEALTH bar and a numeric FUEL bar for the
local hero. The old top-left scoring/status panel and always-on scoreboard are
gone; the score sheet is shown only while the top-right **SCORE** button (or H)
is active and closes on pause, match end or another toggle. Desktop has no
controls in that column, and touch layouts reflow SWAP/MELEE around it.

**Front-end menu, loading screens and brand identity.**
The prototype shares one visual identity built from the approved prototype art
in `Prototype Images for Chaos Doom/Menu_Logo`: the split ice-blue / orange-fire
metallic **CHAOS DOOM** logo, the cinematic hero key art and the loading key
art. Those images ship in `Resources/Branding` (Unity), in
`WebGLTemplates/ChaosDoomMobile` (web shell), and in `docs/brand/`
(`chaos-doom-logo.png`, `chaos-doom-keyart.jpg`, `chaos-doom-loading-art.jpg`).
`ChaosDoomBrand.cs` holds the deep ink palette with amber, cyan and cream
accents plus procedural glows, glossy beveled cards/buttons, rounded tiles,
grid/vignette backdrops, horizontal/vertical scrims and a single-colour SDF
icon set, with a procedural emblem fallback if a brand image is missing.

`MainMenuBootstrap.cs` draws a game-lobby landscape layout (720 logical units
tall, the same scale as the HUD): the prototype tank/fortress key art is
full-bleed on the right, faded into a dark rail scrim on the left. The top HUD
carries the prototype logo and strapline, version/graphics readout, a profile
plate (avatar, RECRUIT, LV 1, XP bar), the hotspot/offline status pill and a
gear shortcut to Settings. The left rail stacks a selected-hero plate with
previous/next arrows and stats, a MATCH SETUP strip (TDM 4v4, 16P FFA and a
TIME control cycling 2 / 5 / 10 minutes), a big glossy amber **PLAY** button
with pulsing glow and play/chevron icons, and a row of icon tiles for
SETTINGS, HOTSPOT LAN and (on desktop) Quit. A compact Match
Briefing card sits in the lower-right corner over the key art with the hero's
stats, role pill, mode, timer and SOLO VS BOTS label. The unified SETTINGS
page has a category sidebar - GRAPHICS (Low / Medium / High presets),
CONTROLS (touch look sensitivity, button size/opacity, handedness, live layout
preview and the desktop/touch bindings table), AUDIO (master/music/SFX volume
steps with TEST SOUND) and IN-MATCH (Show FPS, Keep Screen Awake, Restore
Defaults). The HOTSPOT LAN subpage keeps the mode/hero/duration/session form
and LAN host/join controls. `MatchBootstrap` shows the prototype loading art with a
bottom gameplay-tip card, a segmented ice-to-fire progress sweep and rotating
field notes while `ContentCatalog.Prepare` runs; the WebGL loading/start/rotate
overlays and favicon use the same logo, key art and loading art.
HOTSPOT LAN lets the player pick TDM or FFA, any hero from
`heroes.json`, a duration from 60 to 600 seconds (default 300), and a session
name, then **HOST HOTSPOT** or **JOIN HOTSPOT** directly over the same Wi-Fi
hotspot/local network with no internet or cloud service. Joining accepts a typed
host IP (`192.168.43.1` or `host:port`, default TCP port 47800) or picks a host
found by the local UDP discovery scan (port 47801). The host HUD shows its
local IP and port to share with clients. Hotspot LAN reuses the authoritative
host simulation and 20 Hz keyframe/delta snapshot protocol; if the network
transport is unavailable (WebGL) or a session cannot start, the match falls
back to a local bot match with the same settings. Fusion cloud host/join remains
available through `network.json` and the `-chaosHost`/`-chaosClient` flags.
Selections are stored in device-local
`PlayerPrefs` and handed to `MatchBootstrap` in memory, so runtime play never
rewrites `network.json`. The menu and the pause /
result overlays match the in-game art direction (amber, cyan, cream on dark
slate). The whole game is landscape only: `BuildScript` sets Android's default
interface orientation to landscape with portrait auto-rotate disabled,
`AppSettings.EnforceLandscape()` re-asserts it at runtime, `TouchControls` shows
an in-game rotate prompt in portrait, and the WebGL template shows a full-screen
"Rotate your device to landscape" overlay for portrait viewports.

**Audio.** The demo ships a curated 32-clip sound bank (about 2.6 MB on disk:
29 mono 44.1 kHz PCM16 WAV one-shots and 3 OGG Vorbis loops) in
`game/Assets/_Project/Resources/Audio/`, generated by
`tools/audio/generate_earshot_pack.py` from Earshot (MIT DSP code over a
CC0/public-domain source catalogue; free for commercial use, no attribution
required; commands and chosen designs are logged in
`tools/audio/earshot-pack.log`). `ProceduralSfx` is a persistent
`DontDestroyOnLoad` singleton that creates the `AudioListener` when no scene
provides one, loads clips by name with `Resources.Load<AudioClip>`, and keeps
the earlier deterministic synth tones as a fallback if any clip is missing
(the flash-bang ear-ring cue is intentionally synthesized because Earshot has
no tinnitus design).
`AudioImportSettings.cs` imports the loops as Vorbis `CompressedInMemory` and
the one-shots as Vorbis `DecompressOnLoad` at 44.1 kHz, so the WebGL/APK
payload stays small while rapid gunfire never waits on a decoder. Wired cues:
menu music (fades out on PLAY and resumes when the match returns to the menu),
arena ambience and jetpack loop (fade on pause / result / exit), per-family
weapon fire (rifle, shotgun, sniper, launcher, energy) with distance
attenuation, reload, weapon swap, jump / land / alternating footsteps, ability
casts (including enemy casts, louder for ultimates), pickup, hit, melee
light/heavy, air slam, grenade throw, explosion, flash-bang, blind ring,
victory / defeat stingers on match end, and UI hover / click / back / toggle /
open / error sounds across the menu, pause and result buttons. Regenerate the
bank with `python tools/audio/generate_earshot_pack.py` (requires the `earshot`
CLI plus Python `soundfile`, `soxr` and `numpy`; no ffmpeg needed).

Graphics preferences are **performance/quality presets only** — no mod hooks and
no runtime loading of user files. `AppSettings.Graphics` persists the choice in
`PlayerPrefs` (`chaos.graphicsPreset`, default Medium) and
`GraphicsQuality.Apply` sets shadows (disable / hard-only / cascaded),
anti-aliasing, texture mip limit, LOD bias, pixel light count, anisotropic
filtering and reflection probes. The preset applies immediately, also to an
active match, and is re-applied on every launch.

`AppSettings` also persists device-local player preferences in `PlayerPrefs`
(defaults in parentheses): master/music/effect volume `chaos.audio.*` (1.0,
0-100% steps in the menu; music only gates the menu loop, effects include
weapon/UI cues), aim sensitivity `chaos.controls.aimSensitivity` (1.0x, clamped
0.4-2.5x; scales touch drag and mouse look in offline and LAN matches), touch
button scale `chaos.controls.buttonScale` (1.0, clamped 0.75-1.35; scales all
on-screen buttons and the rematch button), touch button opacity
`chaos.controls.buttonOpacity` (1.0, clamped 0.4-1.0), left-handed layout
`chaos.controls.leftHanded` (off; mirrors buttons, stick home and the movement
stick input zone to the right edge), Show FPS `chaos.hud.showFps` (off; small
counter in offline and LAN match HUDs) and Keep Screen Awake `chaos.hud.keepAwake`
(on; maps to `Screen.sleepTimeout`). Offline matches expose the same controls
from a SETTINGS button in the pause menu (graphics, sensitivity, touch layout,
Show FPS). All values persist across launches; graphics quality is applied
once per launch by `AppSettings.Initialize()`. IN-MATCH -> RESTORE resets every
preference (plus the Medium graphics preset) to its default. `Show Ping` was
deferred because there is no RTT/ping measurement in the LAN/Fusion session
code; controller support/rebinding, look inversion,
colorblind modes, text scaling, safe-area insets and localized strings remain
future P2-2 work.

Network and headless paths bypass the menu: `-chaosSkipMenu`, `-chaosMode
host|client|server|lanhost|lanclient`, `-chaosHost`, `-chaosClient`,
`-chaosServer`, `-chaosLanHost` and `-chaosLanClient` make `MatchBootstrap`
auto-create itself directly (portrait/landscape is still locked).
`-chaosLanAddress <host[:port]>`, `-chaosLanPort <tcp>` and
`-chaosLanDiscoveryPort <udp>` configure LAN joins/discovery for headless or
two-process playtests. `AppFlow.MenuEnabled` encapsulates this decision.

On phones and tablets (or with `-chaosTouch` / `?touch=1`) the same match is
driven by `TouchControls`: a floating left stick with a second FIRE button
above it, drag-anywhere-else or right-FIRE-drag to aim, and the right-hand
button cluster. The layout honours the Settings scaling, opacity and
left-handed mirroring options. `TouchControls.cs` holds the touch state machine;
`MatchBootstrap` merges it with the keyboard/mouse path and draws the HUD and
controls in 720-unit logical space so they keep their physical proportions from
a phone to a desktop monitor.

Player builds read the same catalogs from StreamingAssets. The
`ContentBuildSync` editor preprocessor copies `Assets/_Project/Data/*.json` into
`Assets/StreamingAssets/Data` before a build; the menu item
**Chaos Doom → Sync Content to StreamingAssets** runs the same copy manually.
On Android and WebGL, StreamingAssets lives inside an archive or is served over
HTTP, so `ContentCatalog.Prepare()` fetches the catalogs with `UnityWebRequest`
and keeps their text in memory once at boot before the synchronous loader runs.
Desktop and the editor read the files directly. Combatants render as rigged
humanoids driven by the simulation (see the human character pipeline below);
a capsule primitive remains only as a fallback when the human prefab is
equivalent. Riftyard ships with photographic PBR textures, the optimized
arena object models (below), and generated emissive/sky details; the other nine
maps are still catalog entries waiting for authored levels, while the
simulation, input loop, and catalog loading are the real systems.

### Riftyard arena art

Riftyard is the **advanced** arena layout from the concept: a floating
octagonal scrap rig (35 m apothem) over the drowned city. A central sunken
**compactor pit** (apothem 9 m, floor −4.7 m) opens under a magnet-crane tower
with four diagonal booms carrying hanging containers; two ramps climb out of the
pit to the east and west. Around the pit sit the inner hub ring, four cardinal
spoke lanes, a circular outer ring lane (24.4–27.9 m), and four sector decks —
North Tram Station, South Freight Dock, West Scrapyard and East Maintenance
Yard. An upper **catwalk wheel** at y = 8.2 m links a service hub to four spoke
bridges and four outer spans, with hazard rails all round. Water, drowned
skyline ruins and distant pylons surround the rig.

The geometry is generated procedurally by
`game/ArtSource/maps/riftyard_blockout_build.py` (headless Blender, fixed
seeds) into `ArtSource/Riftyard_Blockout.blend`, UV-exports to
`Resources/Riftyard_Blockout.fbx` (853 meshes, 22.8k tris, 170 × 39.1 × 150 m
bounds including water/ruins) and writes `ArtSource/maps/riftyard_layout.json`
(colliders, ramps, spawns, pickups) used by tests and tools. Collider naming is
data-driven: `RF_SolidColumn_*` and `RF_Container_*` raise heightfield cells,
`RF_SolidBox_*` become 3D solid boxes (walkable catwalks, rails, hanging
containers, station canopy, gantry), and the octagonal crane solids plus
`RF_DiagRail_*` become convex vertical prisms extracted from their readable
mesh hulls so their collision matches the visible octagon/diagonal instead of an
oversized AABB. Catwalk spoke rails leave openings at the outer-span mouths and
the inner rails are split around the spoke openings. The deck heightfield paints
every cell whose footprint touches the visible octagon, and the playable polygon
is expanded by half a cell on the diagonal faces so supported deck never deals
out-of-bounds damage. Collision and pickups live in
`MatchBootstrap.BuildWorldGrid` and `MatchRoster`.

Its flat blockout colours were replaced by a realistic PBR art set: CC0
photographic surface maps from ambientCG (1K JPG sets, baked to 1024 px albedo,
OpenGL normal and 512 px mask maps), plus emissive/water/label generators. No
runtime downloads are needed — everything is baked into `Resources/Maps/Riftyard`:

| Material | Source set / generator | Tile |
| --- | --- | --- |
| Deck / DeckDark | MetalPlates013 / MetalPlates006 — worn industrial deck plates | 4 m |
| Steel | MetalPlates011 — painted steel panels with chips and scratches | 2 m |
| Rust | Metal064 — corroded scrapyard plating | 2 m |
| Container ×4 (orange, red, teal, yellow) | CorrugatedSteel008C, hue-shifted per colour and re-masked | 2 m |
| CraneYellow | PaintedMetal009 — worn yellow enamel | 2 m |
| Hazard | PaintedMetal016 — chipped hazard paint with a faint emissive glow | 1.5 m |
| RiftCyan | generated emissive cyan energy veins, pulsed at runtime | 1 m |
| PitRed | generated emissive hot red compactor glow, slow throb at runtime | 1 m |
| VoidWater | generated dark water with drifting ripple normals | 6 m |
| Label | flat painted off-white | — |

- **User-exported arena models:** all 22 GLB models supplied by the project owner
  (14 from `Riftyard New` and 8 from `Riftyard Old`) are integrated into the
  arena: a tram station, freight dock, scrapyard, warehouse, workshop, power
  station, control/guard towers, three cranes, a magnetic rotor, checkpoint,
  platforms, containers, compactor, rift crystal and three catwalk modules. Each
  source GLB (27–57 MB, ~50k tris, 3×4096 maps) was decimated in Blender to a
  game-ready mesh, normalized to a 1 m longest side with its base at Z=0, and
  exported to `Resources/Maps/Riftyard/Models/<Name>.fbx` with baked PBR maps
  (`T_Model_<Name>_Albedo/Normal/Mask`) at `Art/Maps/Riftyard/Textures/` and an
  `M_Model_<Name>` Standard material. `ArtSource/maps/riftyard_models.json` is the
  model manifest (22 models, 88,197 tris in total; the 140k-tri maintenance
  platform was reduced to 5k). `RiftyardProps.Build` places them at runtime
  (also for the menu backdrop): it retires the replaced blockout sector dressing,
  hides the old outer catwalk decks under the 12 catwalk modules, and
  rasterizes the actual triangles of every colliding set piece into the world
  grid (`RiftyardProps.ApplyModelCollision`): low ground-connected geometry
  becomes walkable heightfield (plinths, courtyards, the industrial ramp) and
  higher roofs/jibs become greedy-merged overhead boxes, so collision follows
  the rendered mesh instead of a full-model bounding box. Catwalk spokes overlap
  the outer spans by 0.2 m and the split inner rails leave the spoke mouths
  open. Sector models are fitted into the 3.6 m outer band at |x| = 33.1 m
  (with radial depth compressed) so the TDM spawn pads keep their full
  third-person camera boom while no platform protrudes past the deck edge; the
  pit rift crystal and compactor are sized to stay clear of the ramps and
  pit-floor gameplay probes. `MatchBootstrap.RecolorMap` resolves `RF_Model_*`
  names to the baked `M_Model_*` materials.
- **Environment textures:** the CC0 ambientCG sets above (1K JPG downloads) were
  baked to 1024 px albedo/normal JPGs and 512 px PNG masks (R metallic,
  G occlusion, A smoothness) under `Assets/_Project/Art/Maps/Riftyard/Textures/`
  with `T_ContainerOrange/Red/Teal/Yellow_Albedo.jpg` hue variants. The emissive
  rift/pit, hazard glow, water and label maps are generated by
  `game/ArtSource/maps/riftyard_textures.py` (fixed seeds; default run only
  refreshes rift/water and keeps the CC0 environment maps, with
  `--procedural-env` retaining the old procedural environment set as fallback).
- **UVs:** `game/ArtSource/maps/riftyard_uv_export.py` (Blender) rewrites every
  blockout mesh's UV map with a world-space box projection at the per-material
  tile sizes above, so tiling lines up seamlessly across objects, and re-exports
  the FBX. It can run on `ArtSource/Riftyard_Blockout.blend` or re-UV an
  existing FBX with `--from-fbx` and verify it with `--verify`.
- **Materials:** `ChaosDoom.Editor.RiftyardArtSetup.Configure` (menu
  **Chaos Doom → Riftyard Art → Configure Textures and Materials**) sets the
  texture importers (jpg/png), builds the Standard materials (including
  `M_DeckDark`, the four tinted container albedos and the 22 `M_Model_*`
  materials) and the custom storm skybox
  (`Art/Maps/Riftyard/Shaders/RiftyardSky.shader` — navy storm gradient, cold
  horizon break, layered procedural cloud deck and a spiral cyan rift vortex to
  the north) under `Resources/Maps/Riftyard/`, and keeps the
  exponential-squared fog shader variants in builds (`GraphicsSettings` fog
  stripping set to Custom).
- **Runtime:** `RiftyardArt` loads the baked materials and owns the shared
  atmosphere (storm skybox, three-band ambient, distance fog) plus the lighting
  rig (cool shadow-casting sun, blue sky fill, a red compactor glow in the pit
  and a cyan rift light over the catwalk wheel). `RiftyardAmbience` makes
  private runtime copies of the materials (stripping the `RF_` prefix so model
  materials resolve to `M_Model_*`), pulses the cyan rift and red pit emission
  at different rates and scrolls the water normal, and destroys them with the
  arena. `MatchBootstrap.RecolorMap` swaps the FBX materials for these textured
  materials and falls back to the original flat blockout colours whenever the
  assets are missing or a non-built-in pipeline is active — the arena always
  boots.

Opening `game/` in Unity resolves the local core package automatically. The
project has been verified with **Unity 6.6 (6000.6.12f1)**; the manifest pins the
package versions bundled with that editor.

### Human character pipeline

All combatants (up to 16 in FFA) share one humanoid animation stack; the simulation stays
the brain and `CombatantHuman` only projects its state onto the rig. Rook,
Kestrel, Wisp and Lumen swap in their rigged prototype hero models
(`Rook_Rigged`, `Kestrel_Rigged`, `Wisp_Rigged` and `Lumen_Rigged`, below); the
other four combatants use the shared dummy. The shared mesh, rig and animation
clips are
**CC0** (public domain) source art:

- **Body + rig:** Quaternius *Universal Base Characters* —
  `Art/Characters/Human/Human_Base.fbx` (humanoid avatar; PBR textures under
  `Textures/`, Standard-shader materials under `Materials/`, licence in
  `License.txt`).
- **Animation clips:** Quaternius *Universal Animation Library* —
  `Art/Animations/UAL/AnimationLibrary_Unity_Standard.fbx` (46 humanoid takes,
  licence in `License.txt`).
- **Held weapons:** all twelve catalog primaries, `Art/Weapons/<Name>/<Name>.fbx`,
  built into `Resources/Weapons/<Name>.prefab` (see *Prototype hero weapons*
  below).

`ChaosDoom.Editor.CharacterPipeline.BuildHuman` configures the humanoid
importers (looping clips, baked root motion, Humanoid avatars), creates the
masked upper-body `AvatarMask` and `HumanAnimator.controller`, and saves
`Resources/Characters/Human_Base.prefab`. At runtime `CombatantHuman` mounts the
weapon in the right-hand socket (grip solved against the aim pose) and feeds the
Animator from `CombatantState` every frame:

| Layer | States | Driven by |
| --- | --- | --- |
| 0 `Locomotion` | `Locomotion` 1D blend (Idle → Walk → Jog → Sprint), `JumpStart` → `Air` → `Land` | horizontal speed, `IsGrounded`, `Velocity.Y` |
| 1 `UpperBody` (masked to body, head, arms, fingers) | `Aim`, `Shoot`, `Reload`, `Melee1/2/3` | `Weapon.IsReloading`, ammo drop per shot, shoot/reload clip speed matched to the weapon's fire interval and reload time, `MeleeAttackCount` advancing the Rift Fist combo |

Each body faces its authoritative `YawDegrees` (so the held weapon lines up with
the simulated shot ray) and takes a team tint — orange vs cyan, lightened for
the local player — applied through a `MaterialPropertyBlock` so shared materials
are never mutated.

**Rook prototype rig (implemented).** The prototype Rook from
`..\Prototype Images for Chaos Doom\Heroes\Rook.glb` is now the playable Rook
model. The source is a single 50,000-tri AI-generated mesh with three packed
4096 PBR maps and no skeleton; it arrives split along UV seams (40,855 verts,
2,057 loose parts, 28,024 boundary edges). The build pipeline lives in
`game/ArtSource/scripts/`:

- `rook_rig.py` welds the seam duplicates at 1e-5 into one closed 24,980-vert /
  50,000-tri mesh, scales it to 1.8 m, fits a 24-deform-bone skeleton using the
  `Human_Base` bone names (`pelvis`, `spine_01..03`, `neck_01`, `Head`,
  `clavicle/upperarm/lowerarm/hand` and `thigh/calf/foot/ball/ball_leaf`, `_l`
  / `_r`), binds it with Blender bone-heat weights (max 4 influences,
  normalised, zero unweighted vertices) and exports
  `Art/Characters/Rook/Rook_Rigged.fbx`. Fingers are intentionally omitted;
  Unity treats them as optional and the static gloves ride the hand bones.
- `rook_textures.py` bakes the packed maps to 2048 px Unity textures:
  `T_Rook_BaseColor.jpg`, `T_Rook_Normal.png` (OpenGL +Y) and
  `T_Rook_MetallicSmoothness.png` (R = metallic, G = occlusion, A = 1 −
  roughness, repacked from the glTF G/B channels).
- `ChaosDoom.Editor.RookPipeline.BuildRook` imports the FBX as a Humanoid
  avatar (Unity maps all 22 bones — Hips, Spine, Chest, UpperChest, Neck, Head,
  both shoulders/arms/hands and legs/feet/toes), builds the Standard-shaded
  `Rook_Armor.mat`, and saves `Resources/Characters/Rook_Rigged.prefab` using
  the existing `HumanAnimator.controller` and `CombatantHuman`. The right-hand
  grip is solved against the `Pistol_Idle_Loop` aim pose (weapon origin at the
  palm, +0.13 m along the hand bone, muzzle along character forward).
  `MatchBootstrap` spawns this prefab for `hero.rook` and falls back to
  `Human_Base` if the prefab is absent.

**Kestrel prototype rig (implemented).** The prototype Kestrel from
`..\Prototype Images for Chaos Doom\Heroes\Kestrel.glb` (red jacket, goggles,
folded jet wings) is now the rigged `hero.kestrel` model. The source is one
connected 49,990-tri mesh (40,918 seam-split verts, 1 material, three packed
4096 PBR maps):

- `kestrel_rig.py` welds the seams at 1e-5 into a closed 24,911-vert /
  49,990-tri mesh, fits the same 24-deform-bone `Human_Base` skeleton to
  Kestrel's own proportions (measured from orthographic renders and vertex
  slices), binds with bone-heat weights (max 4 influences, zero unweighted
  verts), pins the 3,620 folded-wing vertices rigidly to `spine_03`, scales to
  1.8 m and exports `Art/Characters/Kestrel/Kestrel_Rigged.fbx`.
- `kestrel_textures.py` bakes `T_Kestrel_BaseColor.jpg`, `T_Kestrel_Normal.png`
  and `T_Kestrel_MetallicSmoothness.png` at 2048 px with the same Standard
  packing as Rook's maps.
- `ChaosDoom.Editor.KestrelPipeline.BuildKestrel` imports the FBX as a Humanoid
  avatar (all 22 humanoid slots mapped), builds `Kestrel_Armor.mat` and saves
  `Resources/Characters/Kestrel_Rigged.prefab` on the shared
  `HumanAnimator.controller`; `RenderPreviewSheet` renders the 11-pose sheet to
  `game/artifacts/kestrel-preview/`. Her hand bone frame differs from Rook and
  `Human_Base`, so `CombatantHuman.gripRig` (`HeroGripRig.Human` / `Rook` /
  `Kestrel`) selects the solved profile in `WeaponGripProfiles`: Kestrel uses
  position `(0, 0.13, 0.02)`, Euler `(347.61, 210.17, 282.00)`, aligning the
  shared weapon convention with character forward/up. `MatchBootstrap` spawns
  this prefab for `hero.kestrel`.

**Wisp prototype rig (implemented).** The prototype Wisp from
`..\Prototype Images for Chaos Doom\Heroes\Wisp.glb` (purple hoodie, cargo
pants, floating scarf, twin rift daggers) is now the rigged `hero.wisp` model.
The source is one connected 50,004-tri mesh (36,147 seam-split verts,
1 material, three packed 4096 PBR maps):

- `wisp_rig.py` welds the seams at 1e-5 into a closed 24,928-vert / 50,004-tri
  mesh, fits the same 24-deform-bone `Human_Base` skeleton to Wisp's own
  asymmetric A-pose and wide stance, binds with bone-heat weights (max 4
  influences, zero unweighted verts), pins the 1,623 trailing-scarf vertices
  rigidly to `spine_03`, scales to 1.8 m and exports
  `Art/Characters/Wisp/Wisp_Rigged.fbx`.
- `wisp_textures.py` bakes `T_Wisp_BaseColor.jpg`, `T_Wisp_Normal.png` and
  `T_Wisp_MetallicSmoothness.png` at 2048 px with the same Standard packing as
  Rook and Kestrel.
- `ChaosDoom.Editor.WispPipeline.BuildWisp` imports the FBX as a Humanoid
  avatar (all 22 humanoid slots mapped), builds `Wisp_Armor.mat` and saves
  `Resources/Characters/Wisp_Rigged.prefab` on the shared
  `HumanAnimator.controller`; `RenderPreviewSheet` renders the 11-pose sheet to
  `game/artifacts/wisp-preview/`. Her hand bone frame differs from all three
  earlier rigs, so `HeroGripRig.Wisp` selects position `(0, 0.13, 0.02)`, Euler
  `(346.88, 246.48, 274.90)`, aligning the shared weapon convention with
  character forward/up (`dotFwd = 1.00`, `dotUp = 1.00`). `MatchBootstrap`
  spawns this prefab for `hero.wisp`.

**Lumen prototype rig (implemented).** The prototype Lumen from
`..\Prototype Images for Chaos Doom\Heroes\Lumen.glb` (teal-and-gold ceremonial
coat with flared skirt, dark trousers, boots and twin shoulder lanterns) is now
the rigged `hero.lumen` model. The source is one connected 49,986-tri mesh
(35,242 seam-split verts, 1 material, three packed 4096 PBR maps):

- `lumen_rig.py` welds the seams at 1e-5 into a closed 24,977-vert / 49,986-tri
  mesh, fits the same 24-deform-bone `Human_Base` skeleton to Lumen's own
  symmetric A-pose and stance, binds with bone-heat weights (max 4 influences,
  zero unweighted verts), pins the 6,040 coat-skirt vertices (293 UV islands
  below the belt) rigidly to `pelvis` and the 2,947 lantern-pack vertices
  (`y > 0.080`, `z > 0.640`) rigidly to `spine_03`, scales to 1.8 m and exports
  `Art/Characters/Lumen/Lumen_Rigged.fbx`.
- `lumen_textures.py` bakes `T_Lumen_BaseColor.jpg`, `T_Lumen_Normal.png` and
  `T_Lumen_MetallicSmoothness.png` at 2048 px with the same Standard packing as
  the earlier rigs.
- `ChaosDoom.Editor.LumenPipeline.BuildLumen` imports the FBX as a Humanoid
  avatar (all 22 humanoid slots mapped), builds `Lumen_Armor.mat` and saves
  `Resources/Characters/Lumen_Rigged.prefab` on the shared
  `HumanAnimator.controller`; `RenderPreviewSheet` renders the 11-pose sheet to
  `game/artifacts/lumen-preview/`. Her hand bone frame differs from the four
  earlier rigs, so `HeroGripRig.Lumen` selects position `(0, 0.13, 0.02)`, Euler
  `(343.72, 254.53, 282.40)`, aligning the shared weapon convention with
  character forward/up (`dotFwd = 1.00`, `dotUp = 1.00`). `MatchBootstrap`
  spawns this prefab for `hero.lumen`. All four Team A launch heroes (Rook,
  Kestrel, Wisp, Lumen) now use their own prototype rigs; the four Team B
  heroes (Magmara, Volt, Shade, Oasis) remain on `Human_Base`.

**Prototype hero weapons — all 12 primaries (implemented).** Every catalog
primary now mounts its own prototype mesh from the prototype folder's
`Weapons\*.glb` set; the VK-7 Chatter replaced the old placeholder mesh and the
other eleven primaries no longer share the VK-7 stand-in. Each source is a
single ~50,000-tri AI-generated mesh (49,532–50,004 tris) with one material and
three packed 4096 PBR maps. The build pipeline lives in
`game/ArtSource/scripts/`:

- `weapon_export.py` imports each GLB, applies a per-weapon pre-rotation where
  the prototype is not modelled muzzle-first along −X (Arc Coil and Ricochet
  point along −Y and turn −90° about Z; the Pulsebow is a vertical bow shooting
  along +X and turns 180°), scales it to real-world size (VK-7 0.82 m, Lobber
  0.36 m, Pocket Storm 0.58 m, Double Trouble 0.72 m, Longlook 1.12 m,
  Naildriver 1.05 m, Whisper 1.20 m, Pulsebow 0.92 m tall, Ricochet 0.48 m,
  Needler 0.82 m, Arc Coil 1.00 m, Boomtube 1.05 m), turns it 180° about Z so
  Unity's X flip lands the muzzle at −X with the top rail at +Z, moves the
  pistol-grip palm point to the origin, strips the packed textures from the
  material and exports `Art/Weapons/<Name>/<Name>.fbx` (twelve prefabs:
  `VK7_Chatter`, `Lobber`, `Pocket_Storm`, `Double_Trouble`, `Longlook`,
  `Naildriver`, `Whisper`, `Pulsebow`, `Ricochet`, `Needler`, `Arc_Coil`,
  `Boomtube`). The Pulsebow is the one vertical weapon: its 0.92 m height runs
  along Z (grip at mid-height, limbs reaching 0.31 m along X, string behind the
  palm); ComputeMuzzle still picks −X for its bolt spawn.
- `weapon_textures.py` bakes `T_<Prefix>_BaseColor.jpg`, `T_<Prefix>_Normal.png`
  and `T_<Prefix>_MetallicSmoothness.png` maps (R metallic, G occlusion = 1,
  B = 0, A = 1 − roughness) from the packed GLB images at 1024 px for VK-7
  Chatter and Lobber and 512 px for the other ten primaries, keeping the full
  12-weapon roster inside the mobile texture budget and the WebGL data archive
  under GitHub Pages' 100 MB per-file limit.
- `ChaosDoom.Editor.WeaponPipeline.BuildWeapons` (menu **Chaos Doom → Weapons →
  Rebuild All 12 Weapon Prefabs**) configures the texture importers (max size
  matching the bake) and the FBX importers (Unity Medium mesh compression on
  the ~50k-tri prototype meshes), builds the twelve Standard-shaded armour materials
  (`VK7_Armor`, `Lobber_Armor`, `PocketStorm_Armor`, `DoubleTrouble_Armor`,
  `Longlook_Armor`, `Naildriver_Armor`, `Whisper_Armor`, `Pulsebow_Armor`,
  `Ricochet_Armor`, `Needler_Armor`, `ArcCoil_Armor`, `Boomtube_Armor` under
  `Art/Weapons/<Name>/Materials/`), remaps the FBX materials, removes the legacy
  `Resources/Weapons/VK7_Chatter.fbx` placeholder and saves
  `Resources/Weapons/<Name>.prefab` for all twelve (root → `Model` child, one
  renderer each). `RenderPreviewSheet` (without `-nographics`) renders all twelve
  weapons standalone plus mounted cells across Rook and Human_Base in
  `game/artifacts/weapon-preview/` and warns if a grip stops aiming forward.
- **Grips:** `WeaponGripProfiles` resolves every catalog primary id to its own
  prefab at unit scale (all meshes are exported real-world sized), all on the
  shared convention: muzzle −X, top rail +Z, palm at the origin. Muzzle and top
  rail are aligned with character forward/up against `Pistol_Idle_Loop`:
  `Human_Base` position `(0.005, 0, -0.09)`, Euler `(284.1, 159, 114)`; Rook's
  prefab sets `gripRig = HeroGripRig.Rook`, swapping in position
  `(0, 0.13, 0.02)`, Euler `(352.73, 177.21, 285.24)`; Kestrel's prefab sets
  `gripRig = HeroGripRig.Kestrel`, position `(0, 0.13, 0.02)`, Euler
  `(347.61, 210.17, 282.00)`; Wisp's prefab sets
  `gripRig = HeroGripRig.Wisp`, position `(0, 0.13, 0.02)`, Euler
  `(346.88, 246.48, 274.90)`; Lumen's prefab sets
  `gripRig = HeroGripRig.Lumen`, position `(0, 0.13, 0.02)`, Euler
  `(343.72, 254.53, 282.40)`. The M1 Tap sidearm stays procedural.
- **Loadouts:** `HeroLoadoutFactory.DefaultWeaponId` issues the Lobber to the
  Support role, so Lumen and Oasis carry it in the shipped 4v4 roster (Rook and
  the other Tanks/Fighters keep the VK-7, Assassins the Pocket Storm, Marksmen
  the Longlook). Lobber bombs and Boomtube rockets fire as true ballistic
  projectiles with the catalog splash fields (Lobber 60 splash / 3.5 m and two
  bounces, Boomtube 70 splash / 4 m plus 80 direct) resolved by the shared
  explosion rules.

**M3 combat depth (implemented).** Every combatant carries a primary and the
M1 Tap sidearm (`weapon.m1_tap`, the 13th `weapons.json` row with
`"slot": "Sidearm"`). `WeaponGripProfiles.cs` holds one right-hand grip profile
per catalog weapon id; all twelve primaries mount their own authored prefab
from the prototype set at unit scale, and the M1 Tap uses a lightweight
procedural pistol because no authored sidearm mesh ships yet. Swapping locks
firing and melee for
0.45 s, cancels an in-progress reload, lowers and re-raises the weapon and
remounts the new model; respawn resets to the primary. The masked upper-body
layer adds `Melee1/2/3` (UAL `Punch_Jab`, `Punch_Cross`, `Sword_Attack`), fired
from the simulation's monotonic `MeleeAttackCount` with the combo step mapped
back from `MeleeComboStep`; heavy strikes and air slams reuse the finisher
swing. Pooled `LineRenderer` tracers, sphere muzzle flashes, explosion and
flash-bang rings, pickup chimes and a local-only grenade landing arc are
spawned from the simulation events, the centre-bottom HUD shows health and
fuel bars with numeric values under a live 3D preview of the held weapon
(with slot, ammo and reload/swap state), the top-right SCORE button toggles
the score sheet, and a white-out vignette plays while Flash-blinded;
`ProceduralSfx` plays the curated Earshot sound bank
from `Resources/Audio` (see **Audio** above), falling back to synthesized tones
only when a clip is missing.

The core simulates the three-hit light combo (22 / 22 / 35 damage, 3rd-hit
knockback, +8% ultimate per hit, +15% per kill), the held heavy strike (0.2 s
wind-up, 50 damage, shield break), the airborne air slam (40 damage in 2.5 m,
1.0 s cooldown), Frag / Flash / Sticky grenades with hold-to-cook throws and
cook-off self damage, explosive Lobber / Boomtube projectiles with linear
splash falloff, knockback, rocket jumps and 40% self damage, kill / assist
attribution over a 5 s window, and respawning Ammo / Health / Fuel pickups
with a 2 s spawn lock. `MatchRoster` places the six Riftyard pickups at fixed
simulation ids so offline, host and dedicated server match; replication
protocol v4 and input-log v3 carry projectiles, pickups, heavy/slam/grenade
state and the new input flags. Still design-only: Blind diminishing returns,
folding assists / the damage ledger into the state hash, and weapon
mastery/skins.

```powershell
# Rebuild the humanoid prefab, controller and mask from the source art
& "C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe" `
  -batchmode -nographics -quit -projectPath game `
  -executeMethod ChaosDoom.Editor.CharacterPipeline.BuildHuman -logFile character-build.log

# Render a pose sheet (needs a graphics device, so no -nographics) to
# game/artifacts/character-preview/ (gitignored) for tuning the grip
& "C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe" `
  -batchmode -quit -projectPath game `
  -executeMethod ChaosDoom.Editor.CharacterPipeline.RenderPreviewSheet -logFile character-preview.log

# Rebuild the Rook rig source + textures (Blender 5.2 / Python), then the prefab
& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b `
  --python game\ArtSource\scripts\rook_rig.py
python game\ArtSource\scripts\rook_textures.py
& "C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe" `
  -batchmode -nographics -quit -projectPath game `
  -executeMethod ChaosDoom.Editor.RookPipeline.BuildRook -logFile rook-build.log

# Rook pose sheet (no -nographics) -> game/artifacts/rook-preview/
& "C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe" `
  -batchmode -quit -projectPath game `
  -executeMethod ChaosDoom.Editor.RookPipeline.RenderPreviewSheet -logFile rook-preview.log

# Rebuild the Kestrel rig source + textures (Blender 5.2 / Python), then the prefab
& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b `
  --python game\ArtSource\scripts\kestrel_rig.py
python game\ArtSource\scripts\kestrel_textures.py
& "C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe" `
  -batchmode -nographics -quit -projectPath game `
  -executeMethod ChaosDoom.Editor.KestrelPipeline.BuildKestrel -logFile kestrel-build.log

# Kestrel pose sheet (no -nographics) -> game/artifacts/kestrel-preview/
& "C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe" `
  -batchmode -quit -projectPath game `
  -executeMethod ChaosDoom.Editor.KestrelPipeline.RenderPreviewSheet -logFile kestrel-preview.log

# Rebuild the Wisp rig source + textures (Blender 5.2 / Python), then the prefab
& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b `
  --python game\ArtSource\scripts\wisp_rig.py
python game\ArtSource\scripts\wisp_textures.py
& "C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe" `
  -batchmode -nographics -quit -projectPath game `
  -executeMethod ChaosDoom.Editor.WispPipeline.BuildWisp -logFile wisp-build.log

# Wisp pose sheet (no -nographics) -> game/artifacts/wisp-preview/
& "C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe" `
  -batchmode -quit -projectPath game `
  -executeMethod ChaosDoom.Editor.WispPipeline.RenderPreviewSheet -logFile wisp-preview.log

# Rebuild the Lumen rig source + textures (Blender 5.2 / Python), then the prefab
& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b `
  --python game\ArtSource\scripts\lumen_rig.py
python game\ArtSource\scripts\lumen_textures.py
& "C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe" `
  -batchmode -nographics -quit -projectPath game `
  -executeMethod ChaosDoom.Editor.LumenPipeline.BuildLumen -logFile lumen-build.log

# Lumen pose sheet (no -nographics) -> game/artifacts/lumen-preview/
& "C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe" `
  -batchmode -quit -projectPath game `
  -executeMethod ChaosDoom.Editor.LumenPipeline.RenderPreviewSheet -logFile lumen-preview.log

# Rebuild all 12 primary weapon sources + textures (Blender 5.2 / Python)
& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b `
  --python game\ArtSource\scripts\weapon_export.py
python game\ArtSource\scripts\weapon_textures.py

# Build the Standard materials and Resource prefabs, then the held preview sheet
& "C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe" `
  -batchmode -nographics -quit -projectPath game `
  -executeMethod ChaosDoom.Editor.WeaponPipeline.BuildWeapons -logFile weapon-build.log
& "C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe" `
  -batchmode -quit -projectPath game `
  -executeMethod ChaosDoom.Editor.WeaponPipeline.RenderPreviewSheet -logFile weapon-preview.log
```

### Play online (Fusion)

The Fusion adapter is `ChaosDoom.Networking.FusionMatchSession`. It reuses the
same `MatchSimulation`, catalogs, and 30 Hz tick as offline play; Fusion only
moves bytes.

1. Set `mode` in `game/Assets/_Project/Data/network.json` to `"host"`, `"client"`,
   or `"server"` (headless authority with no local player), or pass
   `-chaosMode host` / `-chaosMode client` / `-chaosMode server` on the command
   line. `-chaosHost`, `-chaosClient`, and `-chaosServer` are shorthand flags.
2. Set `sessionName` to the same value on both peers (or pass
   `-chaosSession <name>`), then press Play.
3. The host runs the authoritative simulation, assigns join slots 0–7 for team
   modes (team A then team B) or 0–15 for 16-player free-for-all, and sends a
   `Welcome` plus a keyframe to each client. Clients announce their selected
   hero on join; the host assigns a free slot carrying that hero when available
   (otherwise the next free slot's roster hero). It streams
   20 Hz snapshots: deltas against each client's last packet, with a keyframe
   every three seconds.
4. Clients send their `InputCommand` at 30 Hz. A delta whose baseline tick is
   missing is rejected and answered with a keyframe request, so packet loss
   recovers instead of diverging. Ids in client input are checked against the
   server's assignment.
5. The client renders combatants and zones from snapshots; the host renders the
   authoritative state directly. The HUD shows role, session, snapshot counters,
   tick, the local combatant, and the raised weapon, ammo, swap/reload state and
   Rift Fist cooldown; swap/melee input is carried in the same `InputCommand`
   packets and reflected on the capsule views.

`network.json` also holds `maxPlayers` (2–16), `gameMode` (`mode.tdm` or
`mode.ffa`), `durationSeconds` (60–600), `scoreLimit` (0 = time-based only) and
`hero`, and is validated by `NetworkConfigTests` and the Unity EditMode suite.
Client prediction and
reconciliation are the next networking milestone; this adapter is deliberately
server-authoritative.

**Networking setup.** The Photon Fusion 2.1 SDK is imported under
`game/Assets/Photon`, and its App ID is stored in
`game/Assets/_Project/Data/network.json` (validated by tests).
`ChaosDoom.Editor.FusionSetup` keeps `PhotonAppSettings.asset` in sync; run
**Chaos Doom → Apply Fusion App ID** after changing the ID. Keep **Asset
Serialization** on **Force Text**.

The PlayFab Unity SDK is vendored under `game/Assets/PlayFabSDK`, and the title
ID is also in `network.json`. `PlayFabSession` logs in with a persistent custom
ID at boot without blocking the match; the HUD reports the backend state.
PlayFab disables client account creation on new titles by default — in Game
Manager open **Settings → API Features** and enable **Allow client to create new
accounts** (or pre-create the account) before custom-ID login can succeed.
Never put a PlayFab developer secret key in a client build.

Fusion connectivity is verified against the live Photon cloud. The explicit
PlayMode probes start a real host session (Fusion 2.1.4, UDP) and run a
host+client pair in one process: the client receives its assignment, applies a
keyframe, and then applies live deltas. Run them from
**Window → General → Test Runner → PlayMode**, or add the probe component with
**Chaos Doom → Networking → Add Fusion Connection Test**.

The built player has also been verified with **two OS processes** against the
live cloud: a `GameMode.Server` authority (`-chaosMode server -batchmode
-nographics`) and a separate `GameMode.Client`. In the reference run the server
ticked to ~1,190 at 30 Hz with 2 players and sent 499 snapshot packets (55 KB);
the client applied 9 keyframes and 491 deltas with **0 rejected packets**,
finishing within one tick of the server. This is the first end-to-end proof of
the shipped build path: boot scene → catalogs → Fusion session → replicated
combatants.

### Play on a hotspot or local LAN (no internet)

`FusionMatchSession` also acts as the hotspot/LAN adapter through modes
`lanhost` and `lanclient`; the core simulation and snapshot protocol are shared
with the Fusion path.

1. On the host device, connect all devices to the same phone hotspot or Wi-Fi
   LAN, open the menu's **HOTSPOT LAN** page, choose mode (TDM/FFA), hero,
   duration and session name, then tap **HOST HOTSPOT**. The HUD shows the
   host's local IPv4 address and TCP port (default `47800`).
2. On each client device, open **HOTSPOT LAN**, tap **SCAN LAN** and pick the
   discovered host, or type `host` / `host:port` into the host IP field, then
   tap **JOIN HOTSPOT**. The client announces its hero, receives its slot
   assignment and keyframe, and then streams 30 Hz inputs while applying 20 Hz
   keyframe/delta snapshots from the authoritative host.
3. Discovery is a 6-byte UDP probe (`CDLA`, version, kind) broadcast on port
   `47801`; hosts reply with session name, mode, duration, player counts and
   TCP port. There is no relay, account or cloud service in the path. If
   discovery is blocked (some hotspots isolate clients), typing the host IP is
   the fallback.
4. Headless/CLI playtests can use `-chaosLanHost` on one process and
   `-chaosLanClient -chaosLanAddress 127.0.0.1` on another, with
   `-chaosLanPort` / `-chaosLanDiscoveryPort` to avoid port collisions.

The transport lives in `ChaosDoom.Networking` (`LanTransport` +
`LanDiscoveryClient`), while framing and discovery codecs
(`LanFrameBuffer`, `LanDiscoveryProtocol`) are engine-independent in
`ChaosDoom.Core`. `LanDiscoveryBridge` lets the menu query discovery without
referencing sockets, so WebGL still compiles and simply reports discovery as
unavailable. On Android, `AndroidLanManifest` injects `ACCESS_WIFI_STATE` and
`CHANGE_WIFI_MULTICAST_STATE` into the generated Gradle manifest and
`AndroidLanSupport` holds a `WifiManager.MulticastLock` while discovery runs.
The PlayMode suite verifies the whole path offline over `127.0.0.1` in
`LanLoopbackPlayModeTests` (Welcome, keyframe, deltas and remote inputs).

---

*All numbers are v1.0 tuning targets, not immutable truth. Every value must be validated through playtests and telemetry. The design bible is a living document; changes require a recorded decision in the balance changelog.*
