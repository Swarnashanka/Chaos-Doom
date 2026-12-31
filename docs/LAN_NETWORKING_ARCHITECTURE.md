# LAN / Hotspot Networking Architecture

**Status:** Documents the existing implementation with the lifecycle hardening added in the 2026-12-31 pass and the follow-up build/runtime verification pass (Unity PlayMode 7/7 LAN tests, rebuilt Windows two-process LAN + broadcast discovery, 16-player loopback soak). Android-hardware hotspot/touch/perf behavior remains `UNVERIFIED`.
**Primary files**
- `packages/com.chaosdoom.core/Runtime/Networking/LanProtocol.cs`
- `packages/com.chaosdoom.core/Runtime/Replication/MatchProtocol.cs`, `SnapshotBroadcaster.cs`, `SnapshotReceiver.cs`, `InputCommandCodec.cs`
- `packages/com.chaosdoom.core/Runtime/Security/ServerValidation.cs`
- `game/Assets/_Project/Scripts/Networking/LanTransport.cs`
- `game/Assets/_Project/Scripts/Networking/FusionMatchSession.cs`
- `game/Assets/_Project/Scripts/Networking/FusionNetworkBootstrap.cs`
- `game/Assets/_Project/Scripts/Runtime/NetworkBoot.cs`
- `game/Assets/_Project/Scripts/Runtime/MatchBootstrap.cs`
- `game/Assets/_Project/Scripts/Runtime/MainMenuBootstrap.cs`
- `game/Assets/_Project/Editor/AndroidLanManifest.cs`

---

## 1. Goals and constraints

**Release requirements (from the post-MVP directive):**
- Offline bot play must work with zero internet.
- Host-authoritative hotspot/LAN multiplayer for **8–16 players** on a shared hotspot or Wi-Fi, with no internet and no paid infrastructure.
- Automatic discovery plus manual-IP fallback.
- Graceful disconnect handling.
- Android/iOS reachable; Android is the primary release target. Budget is $0.

**Design choice already in the codebase:** keep **Photon Fusion 2.1** as the online/cloud transport (host/server/client modes, explicit cloud tests), and add a **separate direct-TCP LAN transport** (`lanhost`/`lanclient`) that works offline on a local network. Both share `FusionMatchSession` for session state, authoritative simulation hosting, player assignment, input validation and view sync.

**Non-goals for LAN Release 1 (current implementation):**
- No internet matchmaking, accounts, NAT traversal, or cloud relay for hotspot play.
- No host migration, no reconnect-to-match, no spectator mode.
- No encryption or anti-cheat beyond input/shape validation and LAN trust assumptions.
- Client-side prediction is **not implemented yet** (roadmap P0-4).
- Networked touch input and a compact mobile HUD are implemented in code (P0-2) but not yet verified on devices or in Unity PlayMode in this environment; full in-match HUD parity/rematch flow remains roadmap P0-5.

---

## 2. Topology

```
                    ┌────────────────────────────────────────────┐
                    │ Host device (Android/desktop)              │
                    │ MatchBootstrap / MainMenuBootstrap         │
                    │  └─ FusionMatchSession (role = Host)       │
                    │      ├─ MatchSimulation (authoritative)    │
                    │      ├─ SnapshotBroadcaster (per peer)     │
                    │      ├─ LanTransport host                  │
                    │      │    ├─ TCP listener :47800           │
                    │      │    └─ UDP discovery responder :47801│
                    │      └─ local InputCommand + Camera/views  │
                    └───────────────▲────────────────────────────┘
                                    │ TCP frames (length-prefixed MatchProtocol)
                    ┌───────────────┴────────────────────────────┐
                    │ Client device (phone/tablet/PC)            │
                    │  └─ FusionMatchSession (role = Client)     │
                    │      ├─ LanTransport client                │
                    │      ├─ sends InputCommand @30 Hz          │
                    │      ├─ receives Welcome/keyframe/delta    │
                    │      └─ SnapshotReceiver + views + camera  │
                    └────────────────────────────────────────────┘
```

- Host is always the authority and a participating local player (host owns combatant slot 0's chosen hero; remote peers occupy slots 1..N).
- `MatchRoster` provides slot tables: **8 slots for TDM (4v4)**, **16 slots for FFA**; `maxPlayers` is clamped to `[2, slotCapacity]`.
- `LanTransport` peer IDs are 1..15 for remote clients, with `PlayerRef.FromIndex(0)` representing the host/local endpoint. Total peers including host cannot exceed 16.
- No external server process is required for hotspot play; the host device's process is the LAN server.

---

## 3. Transport and discovery

### 3.1 TCP framing (VERIFIED)

- Default TCP port: **47800** (`LanDiscoveryProtocol.DefaultTcpPort`); configurable via `network.json` or CLI `-chaosLanPort`.
- Frame format (`LanFrameBuffer`): 4-byte little-endian length + payload (`MatchProtocol` envelope), max frame 1 MiB; length 0 or oversized closes/throws. TCP guarantees ordered delivery; framing recovers message boundaries.
- Each accepted TCP connection is a peer identified by a 1-based peer ID assigned on the host; client has one server connection.
- Socket threads only move bytes and enqueue events; `FusionMatchSession.ProcessLanEvents()` drains them on the Unity main thread. This keeps simulation off socket threads (no Unity API calls there).
- Payloads are **plaintext** on the local network. Treat LAN peers as trusted; do not expose LAN ports to untrusted networks without encryption/auth (future work).

### 3.2 UDP discovery (VERIFIED)

- Default discovery port: **47801** (`DefaultDiscoveryPort`), query/response on the local link.
- Request (`EncodeRequest`): 6 bytes `"CDLA"` + version `1` + kind `1`.
- Response (`EncodeResponse`): `"CDLA"` + version `1` + kind `2` + session name + game mode + max players + current player count + TCP port + duration. Decoded with range validation (`tcpPort` 1..65535, `maxPlayers >= 1`, `playerCount >= 0`, fully consumed).
- `LanDiscoveryClient.Start/Stop` (Unity side) runs the UDP probe thread; `LanDiscoveryBridge` exposes it to the menu. Menus list hosts and update `playerCount` from advertisements.
- Android needs multicast reception for discovery: `LanTransport` acquires a `WifiManager.MulticastLock` on host listener and discovery probe; `AndroidLanManifest` injects `ACCESS_WIFI_STATE` and `CHANGE_WIFI_MULTICAST_STATE` into generated Gradle manifests. Default Unity manifest already supplies `INTERNET` and `ACCESS_NETWORK_STATE` (VERIFIED in merged manifest).
- Manual IP fallback: `LanDiscoveryProtocol.TryParseHostPort` accepts `host` or `host:port` (IPv4 or hostname; single colon; port validated). The active menu uses manual entry when discovery is blocked (e.g., hotspot AP isolation or Android multicast restrictions).

### 3.3 Failure handling (VERIFIED in code)

- Host start failure returns error status from `StartHost`; transport disposed; `_status` set; debug log.
- Client missing/invalid host address fails early with a readable status; menu applies manual address and shows messages.
- TCP socket errors/reset/malformed framing close only the affected peer connection and generate `Disconnected`/`Error` events.
- Host on peer disconnect: removes pending join/requested hero/combatant mapping and remote input, frees the roster slot, lets the shared bot take over that combatant, updates discovery player count and status.
- Host receives malformed packets inside `try/catch FormatException` → packet discarded with status message, connection retained (on reliable data handler). Player ID mismatch in `InputCommand` is rejected and counted (`RejectedInputs`).
- Client disconnect marks `_connected = false` and status "disconnected from LAN host"; no automatic reconnect yet (roadmap P0-5).
- **New this pass:** `FusionMatchSession.Shutdown()` is idempotent, sets state inactive, disposes the LAN transport (closing TCP/UDP sockets and releasing Android multicast lock), shuts down an active Fusion runner, and destroys the session GameObject. `NetworkBoot.StopNetworked` is registered by `FusionNetworkBootstrap`; `MatchBootstrap.ExitToMenu`/`OnDestroy` invoke it; the network HUD has a `LEAVE MATCH` button calling `MatchBootstrap.ExitToMenu()`.

---

## 4. Match protocol and session flow

### 4.1 Protocol (`MatchProtocol`, version 2)

Message kinds include `Welcome`, `HeroSelect`, `Input`, `Keyframe`, `Delta`, `KeyframeRequest`. Key flows:

1. **Host starts**
   - `MatchBootstrap.TryStartNetworkedMatch` resolves mode from `network.json`, launch request, or CLI:
     - `-chaosLanHost` / `-chaosLanClient` (and `-chaosHost`, `-chaosClient`, `-chaosServer`, `-chaosMode`, `-chaosSession`, `-chaosLanAddress`, `-chaosLanPort`, `-chaosLanDiscoveryPort`, `-chaosSeed`).
   - `NetworkBoot.StartNetworked(request)` → `FusionNetworkBootstrap.StartSession` creates `"Chaos Doom Network Session"` with `FusionMatchSession` and calls `Initialize`.
   - Host creates `MatchSimulation` via `MatchRoster.CreateSimulation` with requested mode/hero/duration/score limit and seed; creates `SnapshotBroadcaster` with keyframe interval = 60 snapshots (3 s at 20 Hz); starts `LanTransport` host.
   - Host immediately assigns itself a combatant slot (`HandlePlayerJoined(LocalPlayer)`), updates discovery advertisement, becomes `_connected = true`.

2. **Client joins**
   - Client transport connects to host TCP address/port. On `Connected`, client sends `HeroSelect(localHeroId)`.
   - On host `Connected` event, host registers peer in `_pendingJoins` with 1.5 s grace window for `HeroSelect`; upon HeroSelect (or grace timeout) it assigns a roster slot preferring requested hero, sends `Welcome(combatantId, tick)` and a forced keyframe.
   - Client receives `Welcome` → sets `_localCombatantId` and marks connected/local combatant ready.
   - If requested hero is already taken, host reassigns if another matching slot is free; otherwise keeps fallback hero. If session full, host responds in status and does not assign.

3. **Simulation loop (host)**
   - Fixed 30 Hz simulation ticks (accumulator, max 5 catch-up ticks/frame, delta clamped to 0.25 s).
   - For each combatant: use latest remote `InputCommand` if present; else local input for host's own combatant; else `SimpleBot.Decide(...)` (bots also fill disconnected/absent players).
   - Host broadcasts snapshots at 20 Hz (`snapshotRate` clamped 5..30) as delta/keyframe frames; per-player broadcaster maintains baseline/ack state; forced keyframe every 3 s or on request/welcome.

4. **Client loop**
   - Samples local input at 30 Hz, sends `MatchProtocol.EncodeInput(InputCommand)`; increments `InputPacketsSent`.
   - Receives keyframes/deltas via `SnapshotReceiver`; applies to `_latestSnapshot`.
   - If `Receiver.NeedsKeyframe`, requests a keyframe at most once per second.
   - No prediction: local view/camera is driven from `_localCombatantId` in the latest snapshot; camera interpolates/follows rendered snapshot position (`UpdateCamera`), not local input.

5. **View sync and input/HUD**
   - `FusionMatchSession.SyncViews()` reconstructs primitive GameObjects for combatants/weapons/zones/projectiles/pickups from snapshot deltas; dead/removed entities destroyed; weapon flash timers etc. rendered locally.
   - Non-dedicated sessions create one `TouchControls` in `Initialize`. `Update` calls `TouchControls.Update()` only while connected and not match-over, discards queued one-shots while the local combatant is dead, and `UpdateAim` consumes `TouchControls.ConsumeLook()` (mouse path remains on desktop/non-touch).
   - `LatchActionPresses` merges keyboard/touch one-shots (reload, abilities, ultimate, melee, grenade, air slam, swap) into pending flags; `ReadLocalInput` merges held touch movement/jump/jetpack/fire/melee/grenade with keyboard/mouse into the authoritative `InputCommand`. `MatchBootstrap.Update` returns early while `_networkSessionActive` so its offline touch loop does not double-process touches; `TouchControls.Dispose()` frees its circle textures on session teardown.
   - `OnGUI` scales by `TouchControls.UiScale`. Non-touch builds keep the debug/status panel; touch-visible builds draw a compact status panel (role/status/endpoint/LEAVE MATCH), top-right score+clock strip, centre-bottom health/shield/fuel/weapon/ammo/respawn box, and the `TouchControls` overlay only while connected and in-match. This is an interim mobile HUD, not full offline parity (no weapon preview/ability cluster details/score sheet/rematch).

### 4.2 Validation and authority (VERIFIED)

- Simulation runs only on host (`MatchSimulation`); clients receive snapshots and cannot advance match state.
- `ServerValidation` in core provides movement/fire-rate/range/cooldown sanity checks; `FusionMatchSession` rejects input for a `CombatantId` not owned by the sender and validates `InputCommand` decoding through bounded codecs. (Existing core tests cover validation rules and protocol codecs.)
- `InputCommand` fields are clamped by codec; host uses the parsed command for the sender's assigned combatant only.
- LAN TCP is not authenticated/encrypted; a malicious device on the hotspot could inject valid-shaped packets for peers it impersonates only at TCP level if it could hijack connections; there is no account/identity layer. This is acceptable for a private hotspot prototype but must be documented for users; encryption/token validation is future work.

---

## 5. Roster, limits and capacity

- TDM: 4v4 = 8 combatant slots; FFA: 16 slots.
- Host + up to 15 LAN peers (peer IDs 1..15) = 16 total endpoints; host occupies one slot as local player, so max remotes = `min(15, slotCapacity - 1)`.
- `NetworkConfigData.DefaultMaxPlayers = 16` in `network.json`; clamped in `FusionMatchSession.Initialize`.
- Host advertises `Math.Max(1, _playerCombatant.Count)` active players in discovery.
- **VERIFIED on loopback/desktop:** Unity PlayMode 16-player FFA soak (`LanFfa_SixteenPlayersSoakDisconnectAndRejoin`, 3.02 s: 94 host ticks ≈31 Hz, 61 snapshots, 915 packets, 1440 remote inputs, 0 rejected, disconnect→bot takeover, rejoin reclaimed freed slot); headless `MatchSim` netcode reference 34.0 kbit/s per client (8 combatants). Windows standalone host+client two-process run replicated snapshots/inputs over the Wi-Fi interface.
- **UNVERIFIED:** actual 16-player CPU/bandwidth/GC behavior on Android; TCP per-peer snapshot copy and serialization cost at 20 Hz on phone; phone hotspot capacity and Wi-Fi stability.

---

## 6. Lifecycle and shutdown (new in this pass)

Before this pass:
- `FusionNetworkBootstrap` instantiated the session on a root object separate from `MatchBootstrap`.
- `MatchBootstrap.ExitToMenu` only destroyed its own object; `FusionMatchSession` kept its TCP/UDP sockets, simulation tick, views and debug HUD alive; `NetworkBoot.StartNetworked` then returned true for the next match because a session already existed.

Now:
- `NetworkBoot.StopNetworked` delegate (Runtime) is registered by `FusionNetworkBootstrap` and stops all `FusionMatchSession` instances.
- `FusionMatchSession.Shutdown()` is idempotent; disposes transport, shuts down a running Fusion runner asynchronously with exception logging, disables itself and destroys its GameObject.
- `MatchBootstrap.ExitToMenu()` is public, calls `StopNetworkedSession()` before destroying the match object; `MatchBootstrap.OnDestroy()` also calls it defensively.
- Network HUD `LEAVE MATCH` invokes `MatchBootstrap.ExitToMenu()` (or `Shutdown()` if no match bootstrap exists), so the active `MainMenuBootstrap` sees its match object gone and rebuilds the menu.
- `OnDestroy` also disposes the LAN transport if the object is destroyed directly (e.g., tests/app quit), and `StartSessionAsync` checks `_shutdownRequested` after `await StartGame` to avoid resurrecting a session shut down during connection.

**Verification status:** verified in Unity PlayMode on 2026-12-31 — `LanLoopbackPlayModeTests` **7/7 passed**: loopback replication, shutdown/rehost, `NetworkBoot.StopNetworked`, `NetworkedMatch_ExitToMenuStopsSession`, network touch-input mapping, discovery probe reply (`LanHost_RepliesToDiscoveryProbeOnLoopback`), and 16-player FFA soak/disconnect/rejoin. Full Unity suites: EditMode 42/42, PlayMode 15 passed / 0 failed / 3 skipped (`[Explicit]` cloud tests).

Also verified on desktop: a rebuilt Windows standalone host + client (separate processes) connected via manual IP over the machine's Wi-Fi interface (`192.168.8.148`), replicated inputs/snapshots (`players 2`, 202 snapshot packets, client 4 keyframes / 197 deltas), and answered a UDP broadcast discovery probe with a valid `CDLA` advertisement. This run exposed a startup ordering bug: `FusionNetworkBootstrap.Register` at `AfterSceneLoad` could run after `MatchBootstrap.Boot` checked `NetworkBoot.StartNetworked`, causing command-line/`network.json` LAN auto-start to fall back to offline. Fixed by registering at `BeforeSceneLoad`; Windows player rebuilt and re-tested.

Physical-device hotspot LAN, Android multicast lock, and two-phone play remain **UNVERIFIED** (no Android device or emulator available in this environment).

---

## 7. Relation to online Fusion and future dedicated server

- Online path remains Photon Fusion 2.1 host/server/client (`host`, `server`, `client` modes). Same `FusionMatchSession` logic; transport selection via `_lanMode`.
- Core simulation/protocol (`ChaosDoom.Core`) is engine- and transport-independent. A future headless dedicated LAN server can reuse `MatchSimulation`, `SnapshotBroadcaster` and the `MatchProtocol` wire format; the host-only local input/view parts are already gated by `_dedicated` for Fusion server mode, and LAN has no dedicated role yet.
- Future dedicated-server reuse should:
  1. Extract transport-agnostic session host loop from `FusionMatchSession` (or add `lanServer` role) so a .NET/Unity batch process can run without local player/camera.
  2. Add auth/session tokens, optional UDP/relay or WebSocket transport for lossy networks, and matchmaking/room discovery beyond broadcast.
  3. Keep `ChaosDoom.Runtime` free of Fusion references; preserve `NetworkBoot` bridge pattern.

---

## 8. Open risks / UNVERIFIED checklist

- [ ] Android physical device host + client on hotspot: discovery with multicast lock, manual IP fallback, firewall behavior. (Desktop two-process LAN + broadcast discovery verified; Android hardware not yet.)
- [ ] 8–16 player load on phone hotspot: frame time, CPU, GC, bandwidth, TCP buffering, reconnect/disconnect stability. (Loopback 16-player FFA soak/disconnect/rejoin passes; phone hotspot not yet.)
- [ ] Touch controls and compact HUD in network mode on physical Android devices (input mapping passes Unity PlayMode; physical touch/HUD layout unverified).
- [ ] Full offline-HUD parity, match-over screen and rematch flow in network mode (roadmap P0-5).
- [ ] Client prediction/reconciliation and remote entity interpolation (not implemented).
- [ ] Host migration/reconnect-after-drop (not implemented).
- [ ] LAN wire compatibility across app versions (envelope has version 2, but no explicit reject/upgrade handshake path yet).
- [ ] Security hardening (encryption/auth/rate limiting) beyond input validation.
