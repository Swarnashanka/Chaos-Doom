# 10 — Data Appendix

**Version:** 1.0  
**Owner:** Design / Engineering  
**Purpose:** Canonical formulas, schemas, and launch defaults for implementation and QA.

---

## 1. Canonical Constants

| Constant | Value | Notes |
|---|---|---|
| Server tick | 30 Hz | Fusion simulation |
| Snapshot send | 20 Hz | Server to client |
| Player capsule height | 1.8 m | 0.95 m sliding |
| Player capsule radius | 0.35 m | |
| Player gameplay mass | 80 kg | Not Rigidbody mass |
| Base run speed | 6.2 m/s | Hero modifiers ±8–10% |
| Gravity | -20 m/s² | |
| Jump velocity | 7.1 m/s | ~1.26 m apex |
| Double jump velocity | 6.3 m/s | |
| Jetpack fuel | 100 | |
| Jetpack consumption | 50/s | 2.0 s of full burn |
| Jetpack regen ground | 14/s | After 0.8 s |
| Jetpack regen air | 5/s | After 1.5 s |
| Dodge distance | 5.0 m | 0.35 s |
| Dodge i-frames | 0.16 s | 0.12–0.28 s |
| Respawn delay | 4.0 s | CTF 5 s |
| Spawn protection | 2.0 s | Canceled by firing |
| Health regen | 12 HP/s | After 6 s |
| Headshot multiplier | 1.5× | Marksman 1.75×, sniper 2.0× |
| Limb multiplier | 0.85× | |
| Friendly fire | 0% | Knockback 50% |
| Self explosive damage | 40% | |
| Lag compensation cap | 200 ms | |
| Max client bandwidth | 40 KB/s | Target 20–30 |

---

## 2. Core Formulas

### 2.1 Movement

```
jump_height = v² / (2 × g)
jump_time = 2 × v / g
jetpack_net_accel = thrust - gravity
```

Example: `v = 7.1`, `g = 20` → height ≈ **1.26 m**, airtime ≈ **0.71 s**.

### 2.2 TTK

```
shots_to_kill = ceil(target_HP / damage_per_shot)
ttk = (shots_to_kill - 1) × (60 / RPM) + first_shot_delay
```

### 2.3 Explosion Damage

```
normalized = clamp((distance - core_radius) / (radius - core_radius), 0, 1)
falloff = (1 - normalized) ^ 1.1
damage = max_damage × max(min_damage_pct, falloff)
```

### 2.4 Explosion Impulse

```
mass_factor = sqrt(80 / max(10, object_mass))
falloff = (1 - normalized) ^ 1.2
delta_v = min(18, impulse × falloff × mass_factor)
```

### 2.5 Account Level

```
XP_to_next(L) = 200 + 30 × (L - 1)
Cumulative_XP(L) = Σ[200 + 30 × (i - 1)] for i = 1..L-1
Cumulative_XP(100) = 165,330
```

### 2.6 Hero Mastery

```
Hero_XP_to_next(L) = 400 + 200 × (L - 1)
Total_to_20 = 41,800
```

### 2.7 Weapon Mastery

```
Weapon_XP_to_next(L) = 500 + 250 × (L - 1)
Total_to_20 = 52,250
```

### 2.8 Chaos Pass

```
Tier_XP = 2,500
Total_XP = 125,000
Average_match_XP = 350
Matches_to_tier_50 ≈ 357 (before quests)
```

### 2.9 MMR / Ranked

```
expected = 1 / (1 + 10^((opponent - player) / 400))
delta = K × (actual - expected)
K = 32 (<20 ranked matches), 24 (standard), 16 (Diamond+)
Season_reset = 1000 + (old_hidden - 1000) × 0.65
```

### 2.10 Match Quality

```
quality = 1.0
        - (avg_MMR_diff / 400)
        - (max_latency / 400)
        - (party_spread / 800)
        - wait_penalty
accept if quality >= 0.65
```

---

## 3. Balance Summary Tables

### 3.1 HP and Speed

| Hero | Role | HP | Speed | Difficulty |
|---|---|---|---|---|
| Rook | Tank | 280 | 5.6 | 1 |
| Magmara | Tank | 260 | 5.9 | 2 |
| Tusk | Tank | 300 | 5.4 | 2 |
| Aegis | Tank | 250 | 6.0 | 3 |
| Kestrel | Fighter | 190 | 6.6 | 4 |
| Volt | Fighter | 200 | 6.5 | 3 |
| Sable | Fighter | 210 | 6.4 | 4 |
| Crash | Fighter | 220 | 6.5 | 3 |
| Wisp | Assassin | 175 | 6.8 | 4 |
| Shade | Assassin | 180 | 6.7 | 4 |
| Nix | Assassin | 185 | 6.6 | 3 |
| Rift | Assassin | 195 | 6.6 | 5 |
| Lumen | Support | 190 | 6.4 | 3 |
| Gear | Support | 200 | 6.2 | 3 |
| Ballad | Support | 215 | 6.1 | 4 |
| Oasis | Support | 200 | 6.3 | 2 |
| Talon | Marksman | 180 | 6.4 | 4 |
| Static | Marksman | 175 | 6.5 | 4 |
| Mara | Marksman | 185 | 6.3 | 3 |
| Vector | Marksman | 185 | 6.4 | 4 |

### 3.2 Primary Weapons

| Weapon | Type | Damage | RPM | Mag | Range | TTK vs 200 |
|---|---|---|---|---|---|---|
| Chatter | Hitscan AR | 14 | 600 | 30 | 25/45 | 1.4 s |
| Pocket Storm | Hitscan SMG | 9 | 900 | 36 | 12/24 | 1.47 s |
| Double Trouble | Hitscan shotgun | 9×12 | 80 | 6 | 7/15 | 0.75 s (2 shots) |
| Longlook | Hitscan DMR | 42 | 180 | 10 | 35/55 | 1.33 s |
| Naildriver | Hitscan LMG | 11 | 720 | 60 | 28/45 | 1.5 s |
| Whisper | Hitscan sniper | 110 | 40 | 4 | 45/70 | 1.5 s body / 1 head |
| Pulsebow | Projectile charge | 30–110 | 40 | 5 | 20/45 | 1.5 s |
| Ricochet | Projectile bounce | 68 | 90 | 5 | 18/35 | 1.33 s |
| Needler | Projectile homing | 8×3 | 270 burst | 30 | 15/30 | 1.8 s |
| Arc Coil | Projectile chain | 100 + 25 | 45 | 4 | 20/35 | 1.33 s |
| Boomtube | Explosive rocket | 80 + 70 | 35 | 1 | 4 m splash | 1.7 s (2 direct) |
| Lobber | Explosive GL | 60 (+15 direct) | 50 | 4 | 3.5 m splash | 2.4 s (3 hits) |
| M1 Tap (sidearm) | Hitscan sidearm | 22 | 300 | 12 | 20/35 | 2.0 s |

### 3.3 Status Effects

| Status | Effect | Max Duration | DR |
|---|---|---|---|
| Burn | 8–25 DPS | 5 s | Refresh, no stack |
| Slow | -20% to -40% | 3 s | Strongest, 2nd at 50% |
| Shock | Ability lockout | 1.5 s | 2nd within 8 s at 50% |
| Blind | Aim assist off | 2 s | 2nd within 6 s at 50% |
| Mark | Visible to team | 5 s | No |
| Heal Block | -50% healing | 5 s | No |
| Stagger | Reduced control | 0.6 s | Immune 2 s after |

---

## 4. Data Schemas

### 4.1 Hero Definition

```json
{
  "id": "hero.rook",
  "displayName": "Rook",
  "role": "Tank",
  "age": 37,
  "gender": "Male",
  "heightMeters": 2.08,
  "difficulty": 1,
  "health": 280,
  "speed": 5.6,
  "passive": {
    "id": "passive.rook.unbroken",
    "description": "Below 35% HP: 25% damage resistance, 20% CC reduction."
  },
  "abilities": [
    {
      "id": "ability.rook.bulwark_bash",
      "slot": 1,
      "cooldown": 8.0,
      "castType": "Cone",
      "range": 3.5,
      "damage": 35,
      "knockback": 6.0,
      "stagger": 0.4
    },
    {
      "id": "ability.rook.deploy_cover",
      "slot": 2,
      "cooldown": 18.0,
      "castType": "GroundTarget",
      "duration": 14.0,
      "barrierHealth": 400,
      "width": 2.5,
      "height": 2.2
    }
  ],
  "ultimate": {
    "id": "ability.rook.hold_the_line",
    "charge": 200,
    "duration": 6.0,
    "selfDamageResistance": 0.40,
    "allyDamageResistance": 0.20,
    "radius": 7.0,
    "ccImmune": true
  },
  "unlock": {
    "type": "starter"
  },
  "cosmetics": ["skin.rook.default", "skin.rook.construction"]
}
```

### 4.1.1 Ability Catalog (`abilities.json`)

The shipping catalog is flat so every ability has one canonical ID and the
server can validate a kit without loading a hero document. Each entry maps to
`AbilityDefinitionData` in the core.

```json
{
  "id": "ability.rook.bulwark_bash",
  "heroId": "hero.rook",
  "name": "Bulwark Bash",
  "slot": "Ability1",
  "castType": "Instant",
  "targetType": "Area",
  "cooldownSeconds": 8,
  "range": 0,
  "radius": 4.5,
  "durationSeconds": 0,
  "ultimateCost": 0,
  "maxCharges": 1,
  "requiresLineOfSight": true,
  "requiresAirborne": false,
  "createsZone": false,
  "zonePulseSeconds": 1,
  "runtimeReady": true,
  "notes": "Runtime approximation of the 3.5 m cone: a radial shield bash around Rook.",
  "effects": [
    { "kind": "Damage", "target": "AreaEnemies", "amount": 35 },
    { "kind": "Knockback", "target": "AreaEnemies", "amount": 6 },
    { "kind": "ApplyStatus", "target": "AreaEnemies", "status": "Stun", "amount": 0.4, "durationSeconds": 0.4 }
  ]
}
```

Rules:

- 20 heroes × 3 slots = 60 entries; exactly one Ability1, Ability2, and Ultimate per hero.
- `runtimeReady: true` entries must convert to `AbilitySpec` and cast in the simulation.
- `runtimeReady: false` entries document design intent and must have non-empty `notes`.
- Ultimates have `ultimateCost > 0`; other slots have `ultimateCost = 0`.
- `ApplyStatus` effects need a valid status kind and a positive duration.
- Percentage statuses (Slow/Haste/Weaken/Fortify/HealBlock) use 0..1 magnitudes.
- `createsZone: true` turns the area effect into a persistent zone that pulses
  its listed effects every `zonePulseSeconds` for `durationSeconds`. The listed
  amounts are per pulse, not totals.

### 4.1.2 Network Configuration (`network.json`)

`network.json` is the one shipped file that is environment configuration rather
than game content. The Fusion App ID is a public application identifier that is
embedded in every client build; it is not a credential.

```json
{
  "appIdFusion": "1751e3b6-4460-4f5c-a7d4-70767aedf07a",
  "playFabTitleId": "1D1E91",
  "appVersion": "0.1.0",
  "fixedRegion": "",
  "tickRate": 30,
  "mode": "offline",
  "sessionName": "chaos-doom-dev",
  "maxPlayers": 16,
  "lanPort": 47800,
  "lanDiscoveryPort": 47801,
  "lanHost": "",
  "gameMode": "mode.tdm",
  "durationSeconds": 300,
  "scoreLimit": 0,
  "hero": "hero.rook"
}
```

Rules:

- `tickRate` must equal `MatchSimulation.TickRate` (30). `NetworkConfigTests`
  and the Unity EditMode suite fail on drift.
- `mode` is `offline`, `host`, `server`, `client`, `lanhost`, or `lanclient`.
  `offline` runs the local bot match; `host` starts a Fusion session and
  simulates; `server` (alias `dedicated`) starts a headless authoritative
  session with no local player; `client` joins and renders authoritative Fusion
  snapshots. `lanhost` and `lanclient` use the direct TCP hotspot/LAN transport
  with no internet or cloud service: the host listens on `lanPort` and the
  client connects to `lanHost`. `-chaosMode`, `-chaosHost`, `-chaosServer`,
  `-chaosClient`, `-chaosLanHost`, and `-chaosLanClient` override it for a
  headless server or playtest.
- `sessionName` is the room name shared by host and client (Fusion session name
  or hotspot LAN advertisement label). `-chaosSession` overrides it. Use a
  unique name per playtest.
- `maxPlayers` is clamped to 2-16; team modes occupy 8 slots (4v4) and FFA can fill all 16.
- `lanPort` is the local TCP port for `lanhost`/`lanclient` (default 47800).
  `-chaosLanPort` overrides it.
- `lanDiscoveryPort` is the UDP port a hotspot LAN host answers discovery probes
  on (default 47801). `-chaosLanDiscoveryPort` overrides it. The menu's SCAN LAN
  broadcasts probes to the default port.
- `lanHost` is the host address a `lanclient` joins, as `host` or `host:port`
  (for example `192.168.43.1` or `192.168.43.1:47800`); empty means the host was
  not supplied. The LAN menu fills it from the host IP field or a discovered
  host, and `-chaosLanAddress` overrides it.
- `gameMode` is the catalog mode id (`mode.tdm` or `mode.ffa`; legacy `tdm`/`ffa` is normalised).
- `durationSeconds` is clamped to 60-600 seconds, and `scoreLimit` of 0 means time-based play only.
- `hero` is the local player's hero id from `heroes.json`; LAN menu selections are stored in device-local `PlayerPrefs` and applied in memory without rewriting `network.json`.
- `appIdFusion` and `playFabTitleId` are public identifiers, not secrets.
  PlayFab developer/server keys must never ship in a client build.
- `appVersion` participates in matchmaking; players on different builds must
  not share a session.
- `fixedRegion` is empty for automatic region selection; set it only for
  regional playtests.
- The file is synced to StreamingAssets with the other catalogs.
  `ChaosDoom.Editor.FusionSetup` copies the App ID into Fusion's
  `PhotonAppSettings` asset after the SDK is imported.

### 4.2 Weapon Definition

```json
{
  "id": "weapon.vk7_chatter",
  "displayName": "VK-7 Chatter",
  "category": "Hitscan",
  "role": "Assault Rifle",
  "damage": 14,
  "headshotMultiplier": 1.5,
  "rpm": 600,
  "magazine": 30,
  "reloadSeconds": 1.8,
  "rangeOptimal": 25,
  "rangeMax": 45,
  "falloffMin": 0.6,
  "spreadBase": 0.6,
  "spreadPerShot": 0.12,
  "spreadMax": 2.2,
  "spreadRecovery": 5.0,
  "recoilVertical": 0.45,
  "recoilHorizontal": 0.2,
  "adsSpreadMultiplier": 0.55,
  "adsMoveMultiplier": 0.75,
  "moveSpeedMultiplier": 1.0,
  "projectileSpeed": 0,
  "selfDamageMultiplier": 0,
  "mastery": {
    "levels": 20,
    "xpCurve": "500 + 250*(L-1)"
  }
}
```

`weapons.json` now holds **13** rows: the 12 primaries above plus the universal
M1 Tap sidearm (`weapon.m1_tap`, `"slot": "Sidearm"`, 22 damage, 300 RPM,
12-round magazine, 1.2 s reload, 20/35 m range, 0.5 degree base spread, 1.0 move
speed multiplier). Both `Assets/_Project/Data/weapons.json` and the
StreamingAssets copy stay in sync, and `docs/generated/BalanceReport.md` includes
the sidearm in the direct-fire TTK table.

### 4.3 Ability Definition

```json
{
  "id": "ability.kestrel.dive_bomb",
  "heroId": "hero.kestrel",
  "slot": 2,
  "castType": "AirDive",
  "cooldown": 9.0,
  "minHeight": 3.0,
  "diveDistance": 8.0,
  "radius": 4.0,
  "damage": 55,
  "fuelRestore": 30,
  "vulnerableSeconds": 0.4,
  "serverValidation": {
    "requiresAirborne": true,
    "maxHorizontalDrift": 2.0
  }
}
```

### 4.4 Map Definition

```json
{
  "id": "map.rift_yard",
  "displayName": "Riftyard",
  "theme": "Floating Industrial Scrapyard",
  "sizeMeters": { "x": 85, "y": 40, "z": 85 },
  "lanes": 3,
  "verticalRoutes": 2,
  "wallClimbRoutes": 2,
  "hazards": ["compactor_pit", "void", "catwalk_falls"],
  "spawns": {
    "teamA": ["spawn.rift_yard.west_a", "spawn.rift_yard.west_b", "spawn.rift_yard.west_c", "spawn.rift_yard.west_d"],
    "teamB": ["spawn.rift_yard.east_a", "spawn.rift_yard.east_b", "spawn.rift_yard.east_c", "spawn.rift_yard.east_d"],
    "ffa": ["spawn.rift_yard.ffa_ring_1", "...", "spawn.rift_yard.ffa_ring_16"]
  },
  "modes": ["tdm", "ffa", "ctf", "chaos", "koth"],
  "performanceBudget": {
    "visibleTriangles": 90000,
    "drawCalls": 120
  }
}
```

### 4.5 Mode Configuration

```json
{
  "id": "mode.tdm",
  "displayName": "Team Deathmatch",
  "teamSize": 4,
  "durationSeconds": 360,
  "scoreLimit": 30,
  "respawnSeconds": 4,
  "spawnProtectionSeconds": 2,
  "friendlyFire": false,
  "heroDuplicatesCasual": 2,
  "heroDuplicatesRanked": 0,
  "suddenDeathSeconds": 90,
  "scoring": {
    "kill": 1,
    "assist": 0,
    "selfKill": -1,
    "environmentalKill": 1
  }
}
```

Runtime launch defaults in `network.json` are `maxPlayers: 16`,
`gameMode: "mode.tdm"`, `durationSeconds: 300`, `scoreLimit: 0`, and
`hero: "hero.rook"`. The HOTSPOT LAN menu can override mode (`mode.tdm` /
`mode.ffa`), hero id, duration (60–600 seconds), session name, and (for joins)
the host address; host/join role is `lanhost`/`lanclient` over local TCP.
Fusion cloud roles remain selectable through `mode` and command-line switches.
FFA is time-based by default (`scoreLimit: 0`), supports 16 solo combatants,
and awards the match to the highest kill score at time expiry (ties are a draw).

### 4.6 Match Result Payload

```json
{
  "matchId": "8f2c1e9a-4b7d-4c2a-9f11-2d6a8e5b3c10",
  "serverId": "mps-us-east-001234",
  "serverToken": "eyJhbGciOi...",
  "mode": "tdm",
  "map": "rift_yard",
  "region": "us-east",
  "startedAt": "2026-12-08T18:00:00Z",
  "endedAt": "2026-12-08T18:06:12Z",
  "winningTeam": 0,
  "score": { "teamA": 30, "teamB": 24 },
  "players": [
    {
      "playerId": "b1e2...",
      "team": 0,
      "heroId": "hero.rook",
      "kills": 9,
      "deaths": 4,
      "assists": 7,
      "damage": 6420,
      "healing": 0,
      "objectiveScore": 0,
      "disconnected": false
    }
  ],
  "resultHash": "sha256:...",
  "buildVersion": "1.0.0+245",
  "idempotencyKey": "match:8f2c1e9a:result:v1"
}
```

### 4.7 Quest Definition

```json
{
  "id": "quest.daily.hot_streak",
  "type": "Daily",
  "displayName": "Hot Streak",
  "description": "Get 8 kills in any mode.",
  "metric": "kills",
  "target": 8,
  "rewards": {
    "sparks": 150,
    "chaosXp": 60
  },
  "rerollable": true,
  "modes": ["tdm", "ffa", "ctf", "chaos"]
}
```

### 4.8 Store Item

```json
{
  "id": "cosmetic.skin.rook.construction",
  "catalogVersion": 12,
  "type": "HeroSkin",
  "heroId": "hero.rook",
  "rarity": "Epic",
  "price": {
    "currency": "Prisms",
    "amount": 900
  },
  "bundles": ["bundle.rook.construction_set"],
  "availableFrom": "2026-12-08T00:00:00Z",
  "availableUntil": "2027-02-02T23:59:59Z",
  "cosmeticOnly": true
}
```

---

## 5. API Contracts (Internal)

### 5.1 Queue Entry

`POST /v1/queue/enter`

```json
{
  "mode": "tdm",
  "partyId": "party_123",
  "regionLatency": { "us-east": 42, "eu-west": 118 },
  "inputType": "touch",
  "crossplay": true
}
```

Response:

```json
{
  "ticketId": "ticket_456",
  "estimatedWaitSeconds": 18
}
```

### 5.2 Match Result

`POST /v1/match/result`

- Auth: server JWT (not player token).
- Idempotency: `matchId` + result version.
- Validation: signature, player list, score, tick range, build version.
- Response: `202 Accepted` or `409 Duplicate`.

### 5.3 Purchase Verification

`POST /v1/purchase/verify`

```json
{
  "store": "google",
  "productId": "prisms_1200",
  "purchaseToken": "...",
  "receipt": "...",
  "idempotencyKey": "purchase:abc123"
}
```

- Server verifies receipt with platform API.
- Grants via PlayFab Economy server API.
- Writes ledger.
- Responds with new balance.

### 5.4 Report

`POST /v1/report`

```json
{
  "category": "cheating",
  "targetId": "b1e2...",
  "matchId": "8f2c...",
  "note": "Snapping through walls",
  "evidenceClip": "reports/8f2c/clip_123.mp4"
}
```

### 5.5 Config

`GET /v1/config?build=1.0.0`

Returns:

- Feature flags.
- Mode availability.
- Store catalog version.
- Remote tuning overrides.
- Maintenance windows.
- Minimum client version.

---

## 6. Telemetry Events

### 6.1 Common Fields

```json
{
  "event": "match_end",
  "playerId": "b1e2...",
  "sessionId": "sess_...",
  "matchId": "8f2c...",
  "buildVersion": "1.0.0+245",
  "platform": "android",
  "deviceTier": "mid",
  "region": "us-east",
  "timestamp": "2026-12-08T18:06:12Z"
}
```

### 6.2 Events

| Event | Key Fields |
|---|---|
| `app_open` | loadTimeMs, coldStart |
| `login` | authType, success, error |
| `queue_start` | mode, partySize, region |
| `queue_end` | waitMs, matched, botFill |
| `match_start` | mode, map, hero, team |
| `match_end` | result, kills, deaths, assists, damage, objective, duration |
| `weapon_fire` | weaponId, shots, hits, damage |
| `ability_cast` | abilityId, target, hit, cooldown |
| `death` | killerId, weaponId, distance, headshot, hazard |
| `purchase` | productId, price, currency, status |
| `grant` | currency, amount, source, balance |
| `report` | category, targetId, matchId |
| `performance` | fps, memory, ping, packetLoss |
| `crash` | stack, device, build, scene |

### 6.3 Anti-Cheat Signals

| Signal | Threshold |
|---|---|
| Headshot rate | > 85% over 200 kills |
| Accuracy | > 70% over 50 matches |
| KD | > 8 over 30 ranked matches |
| Reaction time | < 80 ms repeated |
| Validation rejects | > 10/min |
| Report rate | > 5× average |
| Rank climb | > 2 tiers in 20 matches with > 80% win rate |

---

## 7. QA Test Matrix

### 7.1 Devices

| Tier | Device | OS | Test |
|---|---|---|---|
| Low | Snapdragon 660 / 4 GB | Android 10 | 30 FPS, 720p, 3 ragdolls |
| Low | Exynos 9611 / 4 GB | Android 11 | 30 FPS, thermal |
| Mid | Snapdragon 778G / 6 GB | Android 13 | 45–60 FPS |
| High | Snapdragon 8 Gen 2 / 12 GB | Android 14 | 60 FPS, 1080p |
| Min iOS | iPhone 8 | iOS 15 | 30 FPS |
| Mid iOS | iPhone 11 | iOS 17 | 60 FPS |
| High iOS | iPhone 15 | iOS 18 | 60 FPS, 120 Hz optional |

### 7.2 Network Conditions

| Condition | RTT | Loss | Test |
|---|---|---|---|
| Good Wi-Fi | 30 ms | 0% | Baseline |
| 4G | 80 ms | 1% | Normal |
| 4G poor | 150 ms | 2% | Prediction/reconciliation |
| 3G | 250 ms | 3% | Degraded but playable |
| Packet burst | 100 ms | 5% | No desync |
| Reconnect | — | — | 90 s window |

### 7.3 Functional Test Cases

- [ ] Login guest → link platform → restore account.
- [ ] Queue → cancel → re-queue.
- [ ] Party invite → ready → queue → match.
- [ ] Hero select lock → duplicate warning → match start.
- [ ] Movement: run, jump, double jump, jetpack, slide, wall climb, dodge.
- [ ] Weapon: fire, reload, swap, ammo pickup.
- [ ] Ability: cast, cooldown, rejected cast, ult charge.
- [ ] Explosion: damage, knockback, LOS, self-damage, chain.
- [ ] Objective: flag pickup, throw, return, capture; core deposit.
- [ ] Death: ragdoll, respawn, spawn protection.
- [ ] Match end: score, result, XP, quest, pass.
- [ ] Purchase: success, cancel, duplicate receipt, refund.
- [ ] Report: submit, evidence, confirmation.
- [ ] Settings: sensitivity, quality, left-handed, colorblind.
- [ ] Background/foreground during match → reconnect.
- [ ] Server crash → match canceled, no RP loss.
- [ ] Client crash → reconnect or loss forgiveness.

### 7.4 Performance Test Cases

- [ ] 4v4 TDM, 3 ragdolls, 60 debris, low-end 30 FPS.
- [ ] Chaos Mode, meteor shower + 8 players, low-end 30 FPS.
- [ ] 20-minute session, thermal throttling, memory stable.
- [ ] App background 5 min → resume → reconnect.
- [ ] 100 matches load test, server p95 tick < 25 ms.

---

## 8. Launch Defaults

| Setting | Default |
|---|---|
| Aim assist | On (0.35 friction, 0.25 magnetism) |
| Auto-fire | Off |
| Gyro | Off |
| Camera shake | 50% |
| Damage numbers | Off |
| Minimap rotate | On |
| Voice chat | Off (opt-in) |
| Cross-play | On |
| Region | Auto |
| Graphics | Auto (device tier) |
| FPS cap | 60 (30 on low-end) |
| Language | Device language, fallback English |
| Notifications | Match invites only |

---

## 9. Data Governance

- Content IDs are immutable after release.
- ScriptableObject changes require a design review for gameplay values.
- Remote config changes are audited with author, timestamp, and diff.
- Server and client must use the same balance catalog version; mismatch rejects match start.
- Balance changes are versioned; replays record the version.
- Economy grants require idempotency keys.
- Database migrations are forward-only and tested on staging.
- All player-facing text is localized via keys, not hardcoded.
- No PII in telemetry; use hashed player IDs.

---

## 10. Appendix Acceptance Criteria

- [ ] Every formula has a unit test.
- [ ] Every content type has a schema and validator. Heroes, weapons, maps, modes, ranks, and the 60-entry ability catalog are guarded by `ContentCatalogTests`, `AbilityCatalogTests`, and `ContentCrossReferenceTests`; every ability, including documented approximations, must cast in `MatchSimulation`.
- [ ] Every API has auth, idempotency, and error handling.
- [ ] Every telemetry event has a documented owner and retention.
- [ ] Every launch default is configurable remotely.
- [ ] Match result payload validates against schema before DB write.
- [ ] Balance catalog version mismatch blocks match start.
- [ ] Data appendix is updated with every balance patch.
- [ ] `packages/com.chaosdoom.core` is the executable form of this appendix. A formula change must update the doc, the core code, and `docs/generated/BalanceReport.md` in the same change. `dotnet test` guards the math and the catalogs.
- [ ] The authoritative simulation is deterministic: identical seeds and inputs must produce the same `MatchSimulation.StateHash()`.
- [ ] Ability effects resolve through `AbilitySpec`/`AbilityEffect`; no ability may bypass server validation, cooldown, or ultimate-charge consumption. The same runtime must pass both `dotnet test` and the Unity EditMode suite.
- [ ] Zone abilities pulse on cast and at their declared cadence, never exceed their duration, expire cleanly, and are included in `StateHash`.
- [ ] Replication is baseline-checked: a delta is applied only to the tick it was computed from, and applying it must reproduce the keyframe byte-for-byte. A recorded `InputLog` must replay to the same state hash or fail loudly.
- [ ] The Unity project can enter Play mode with no authored scene and run a 4v4 match from the shipped catalogs: `MatchBootstrap` creates eight combatants, every hero has a three-slot kit, and the simulation advances at 30 Hz. Guarded by the PlayMode suite.
