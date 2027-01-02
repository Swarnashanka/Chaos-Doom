# LAN / Hotspot Networking Architecture

**Status:** Documents the existing implementation with the lifecycle hardening added in the 2026-12-31 pass, the follow-up build/runtime verification pass (rebuilt Windows two-process LAN + broadcast discovery, 16-player loopback soak), **P0-4** client-side prediction, reconciliation and remote interpolation (snapshot v5), and **P0-5** networked match flow / failure UX / rematch (protocol **v4**, `NetworkSessionFlow`; Unity PlayMode 22 passed / 3 skipped of 25, EditMode 42/42, core tests 437/437). Current artifacts and device checks are recorded in `VALIDATION_REPORT.md`; physical-device offline release install/launch/menu/LAN-page/match/touch-HUD smoke passed on ZTE Z2352N (Android 13/API 33, 2027-01-01), while Android-hardware two-phone hotspot discovery/join, networked overlay visuals and touch/prediction feel remain `UNVERIFIED`.
**Primary files**
- `packages/com.chaosdoom.core/Runtime/Networking/NetworkSessionFlow.cs`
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
- Client-side prediction/reconciliation and remote interpolation are implemented (P0-4) and loopback-verified; physical-device feel (2-phone comparison) is **UNVERIFIED**.
- Networked touch input and a compact mobile HUD are implemented in code (P0-2) and their input mapping/visibility is Unity PlayMode-verified; physical-device touch/HUD layout is **UNVERIFIED**.
- Networked match flow (P0-5) now includes a host LAN lobby/share overlay, connecting/timeout overlay, failure/disconnect recovery overlay with retry + editable manual host, match-over overlay with rematch/leave, graceful host-close notification, full-session rejection, and LAN failure return-to-menu messaging. Same-build requirement applies (protocol v4 has no legacy shim). Full offline HUD visual parity (weapon preview/ability cluster/score sheet) remains a later visual/UI task; offline touch HUD rendering was verified on ZTE Z2352N during P1-1 smoke, while physical-device verification of the networked overlays is **UNVERIFIED**.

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
                    │      ├─ sends sequenced InputCommand @30 Hz          │
                    │      ├─ receives Welcome/keyframe/delta    │
                    │      └─ SnapshotReceiver + prediction + interpolation + views  │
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
- Android needs multicast reception for discovery: `LanTransport` acquires a `WifiManager.MulticastLock` on host listener and discovery probe; `AndroidLanManifest` injects `ACCESS_WIFI_STATE` and `CHANGE_WIFI_MULTICAST_STATE` into generated Gradle manifests. Default Unity manifest already supplies `INTERNET` and `ACCESS_NETWORK_STATE` (VERIFIED in merged manifest). P1-1 also sets `allowBackup=false` and `usesCleartextTraffic=false` on `<application>` (the latter affects Android HTTP stacks, not the raw TCP/UDP LAN sockets, which remain unchanged and require no internet).
- Manual IP fallback: `LanDiscoveryProtocol.TryParseHostPort` accepts `host` or `host:port` (IPv4 or hostname; single colon; port validated). P0-5 hardened it: whitespace, malformed dotted-numeric IPv4 (for example `999.1.1.1`, `1.2.3`, `1.2.3.4.5`), non-numeric port syntax, and `host:port:extra` junk are rejected; hostnames, IPv6 literals (`::1`, `FE80::1`), and boundary-valid IPv4 values remain accepted. The active menu uses manual entry when discovery is blocked (e.g., hotspot AP isolation or Android multicast restrictions), validates the address before launch, and prefills the last tried host after failures.

### 3.3 Failure handling and session flow (VERIFIED in code + tests)

- Engine-independent `NetworkSessionFlow` (core) is the single session state machine: `Idle -> Connecting -> Connected -> InMatch -> MatchOver`, with terminal `Failed`, `Disconnected`, `Closed` exits. It owns `Failure` reasons (`InvalidAddress`, `HostRefused`, `Timeout`, `HostUnreachable`, `HostClosed`, `ConnectionLost`, `SessionFull`, `HostStartFailed`, `ConnectionFailed`, `ProtocolMismatch`), detail text, player-facing title, and recovery hint. `FusionMatchSession.Flow`/`SessionState`/`Failure`/`CanRetry` expose it to the runtime overlay and tests; `Close` is sticky so late socket events cannot overwrite a deliberate shutdown.
- Host start failure: `StartHost` error is drained for detail, transport disposed, state `Failed(HostStartFailed)` with log `Chaos Doom LAN host failed: ...`; retry rebinds a fresh transport/listener after the old one is disposed.
- Client connect classification: missing/malformed address -> immediate `InvalidAddress`; TCP connect timeout (5 s, cancellable via transport CTS) -> `Timeout`; `ConnectionRefused` -> `HostRefused`; host/network unreachable or down -> `HostUnreachable`; other socket errors -> `ConnectionFailed`. After TCP connect, failure to receive match state within 8 s -> `Timeout`.
- Failure/disconnect overlay shows title, detail, recovery hint, editable host field (client), and RETRY / LEAVE TO LOBBY. Retry disposes the old transport before creating a new one (no socket leak/duplicate bind), resets client prediction/receiver/interpolation state, preserves edited host, and restarts the connection attempt. Leaving after a failure saves the host address and failure message (`MatchLaunchSettings.SaveLanHost`/`SetLastLanFailure`) so `MainMenuBootstrap` reopens the LAN page with the error text and prefilled address rather than dropping to an empty menu.
- Invalid address / refused host / timeout / unreachable / host start failure all leave the app on a live overlay or return to the LAN menu with status; no black-screen path.
- TCP socket errors/reset/malformed framing close only the affected peer connection and generate `Disconnected`/`Error` events.
- Host on peer disconnect: removes pending join/requested hero/combatant mapping and remote input, frees the roster slot, lets the shared bot take over that combatant, updates discovery player count and status.
- Full session: host `LanTransport` sends a framed `SessionRejected(SessionFull, detail)` to the extra TCP client before closing it; client enters `Failed(SessionFull)` with recovery actions instead of staying connected or silently dropping.
- Host graceful close: `LanTransport.Dispose` best-effort sends `HostClosing` to all host peers before closing sockets; client receives it and enters `Disconnected(HostClosed)` with retry/leave actions. Ungraceful peer loss also produces `Disconnected(ConnectionLost)`.
- Protocol/version mismatch: host checks client packet version and sends `SessionRejected(ProtocolMismatch)` then disconnects that peer; client seeing a wrong-version packet fails with `ProtocolMismatch` (both devices must run the same build/protocol v4).
- Host receives malformed packets inside `try/catch FormatException` — packet discarded with status message, connection retained (on reliable data handler). Input packets are validated against the sender's assigned combatant id **and** their input sequence number: wrong combatant id, sequence 0, duplicate/out-of-order/stale sequences (`<= last received` for that combatant) are rejected and counted in `RejectedInputs`; valid inputs advance `RemoteInputsReceived`. Sequence tracking is cleared when the peer leaves or is reassigned. The server acknowledges only sequences whose input was actually consumed by a completed `MatchSimulation.Tick`, not merely received.
- Session teardown: `FusionMatchSession.Shutdown()` is idempotent, sets state inactive/Closed, disposes the LAN transport (closing TCP/UDP sockets and releasing Android multicast lock), shuts down an active Fusion runner, and destroys the session GameObject. `NetworkBoot.StopNetworked` is registered by `FusionNetworkBootstrap`; `MatchBootstrap.ExitToMenu`/`OnDestroy` invoke it; the network HUD and error/lobby/match-over overlays route `LEAVE` through `MatchBootstrap.ExitToMenu()`.
- Explicit LAN launches never silently fall back to offline bots on native platforms: if the networking adapter is missing or declines/fails to create a session, `MatchBootstrap` records a LAN failure with `MatchLaunchSettings.SetLastLanFailure`, aborts the match boot, and calls `ExitToMenu()` so the LAN page explains the problem. (WebGL keeps its offline fallback because it has no sockets.)
---

## 4. Match protocol and session flow

### 4.1 Protocol (`MatchProtocol`, version 4; snapshots v5)

Message kinds: `Welcome` (1), `HeroSelect` (2), `Input` (3), `Keyframe` (4), `Delta` (5), `KeyframeRequest` (6), and P0-5 lifecycle kinds `SessionRejected` (7), `HostClosing` (8), `MatchRestart` (9), `RematchRequest` (10). The envelope requires **version 4** on every packet (`ReadKind` rejects other versions and kinds outside 1..10); there is no v3 compatibility shim, so all LAN peers must run the same build. Envelope v3 features remain: monotonic **input sequence** on `Input` and server **acknowledged input sequence** at the front of every `Keyframe`/`Delta`; `Welcome` carries the assigned hero id. Snapshot codec version 5 adds replicated combatant velocity and jetpack thrust-delay (`JetpackSecondsSinceThrust`) for prediction replay and remote interpolation. P0-5 payloads: `SessionRejected` = reason byte (`NetworkSessionFailure`, `None`/unknown coerced to `ConnectionFailed`) + string detail, fully consumed; `HostClosing` and `RematchRequest` are header-only; `MatchRestart` = varint seed, fully consumed.

Key flows:

1. **Host starts / LAN lobby**
   - `MatchBootstrap.TryStartNetworkedMatch` resolves mode from `network.json`, launch request, or CLI:
     - `-chaosLanHost` / `-chaosLanClient` (and `-chaosHost`, `-chaosClient`, `-chaosServer`, `-chaosMode`, `-chaosSession`, `-chaosLanAddress`, `-chaosLanPort`, `-chaosLanDiscoveryPort`, `-chaosSeed`).
   - `NetworkBoot.StartNetworked(request)` -> `FusionNetworkBootstrap.StartSession` creates `"Chaos Doom Network Session"` with `FusionMatchSession` and calls `Initialize`. For explicit LAN launches, the session object stays alive on failure so its recovery overlay is shown; if the adapter is missing or declines to start, `MatchBootstrap` records a LAN failure and aborts to the menu instead of starting offline bots (WebGL keeps offline fallback).
   - Host creates `MatchSimulation` via `MatchRoster.CreateSimulation` with requested mode/hero/duration/score limit and seed; creates `SnapshotBroadcaster` with keyframe interval = 60 snapshots (3 s at 20 Hz); starts `LanTransport` host. Host immediately assigns itself a combatant slot (`HandlePlayerJoined(LocalPlayer)`), updates discovery advertisement, becomes connected, and enters the **LAN host lobby** (`InLobby` = LAN host + state `Connected`).
   - Host lobby overlay shows `_lanLocalAddress:_lanPort`, connected/max players, session name, share instructions, `START MATCH`, and `LEAVE LOBBY`. Simulation does not tick while in the lobby. `StartHostMatch()` begins the match manually; the first client TCP `Connected` event also auto-starts the match (used by automated tests and keeps quick-join simple). Later joining clients during a live match do not restart it.

2. **Client joins**
   - Client validates the manual host address in `MainMenuBootstrap` before launch and again in `FusionMatchSession.StartLanClient`; valid address is saved with `MatchLaunchSettings.SaveLanHost`. Client transport connects to host TCP address/port with a 5 s timeout.
   - On `Connected`, client sends `HeroSelect(localHeroId)` and shows the joining overlay with countdown; host registers the peer in `_pendingJoins` with 1.5 s grace window for `HeroSelect`.
   - Upon HeroSelect (or grace timeout) host assigns a roster slot preferring requested hero, sends `Welcome(combatantId, tick, heroId)` and a forced keyframe. Client receives `Welcome` -> sets `_localCombatantId`, builds/resets `ClientPrediction` from the assigned hero's catalog speed, seeds the 30 Hz input accumulator so the first input tick/prediction runs on the next frame, and marks connected/local combatant ready. If match state does not arrive within 8 s after connect, client fails with `Timeout`.
   - If requested hero is already taken, host reassigns if another matching slot is free; otherwise keeps fallback hero. If the session is full, host transport sends `SessionRejected(SessionFull)` to the extra TCP client and closes it; host status notes the full rejection.

3. **Simulation loop (host)**
   - Fixed 30 Hz simulation ticks (accumulator, max 5 catch-up ticks/frame, delta clamped to 0.25 s).
   - For each combatant: use latest remote `InputCommand` if present; else local input for host's own combatant; else `SimpleBot.Decide(...)` (bots also fill disconnected/absent players).
   - Host broadcasts snapshots at 20 Hz (`snapshotRate` clamped 5..30) as delta/keyframe frames; per-player broadcaster maintains baseline/ack state; each packet carries the highest input sequence applied for that peer's combatant (updated only after the simulation tick that consumed it completes); forced keyframe every 3 s or on request/welcome.

4. **Client loop**
   - Samples local input at 30 Hz, records a monotonic sequence and queues it in `ClientPrediction`, sends `MatchProtocol.EncodeInput(InputCommand, sequence)`; increments `InputPacketsSent`; immediately advances local prediction one fixed tick using the shared deterministic `CombatantMovement.Step` (same tuning/weapon move speed as host). While dead it still sends fresh sequenced input so the host does not replay stale movement on respawn, but does not queue predicted movement.
   - Receives keyframes/deltas via `SnapshotReceiver`; applies to `_latestSnapshot`; ack sequence is only updated by applied keyframes/deltas (stale/rejected packets never move it).
   - On each applied snapshot, `ClientPrediction.Reconcile` adopts the authoritative base, drops pending inputs with `Sequence <= ack`, replays remaining pending inputs from the snapshot base, and keeps the difference as a bounded decaying `RenderOffset` (max 1 m visual offset, exponential decay rate 12/s, immediate hard snap above 2.5 m or on death/respawn/assignment change). Pending queue capped at 90 inputs (3 s at 30 Hz).
   - Remote combatants are pushed into per-id `RemoteInterpolationBuffer`s (4 samples, 0.15 s max velocity extrapolation, teleport snap above 8 m, wrapped-yaw interpolation); views evaluate them at an advancing render clock held ~1.5 ticks (~75 ms) behind the newest snapshot.
   - If `Receiver.NeedsKeyframe`, requests a keyframe at most once per second.
   - Local view/camera use the predicted render position (`Position + RenderOffset`) and local aim yaw; remote views use interpolated positions/yaw. `Debug` HUD/telemetry expose pending count, replayed ticks, hard snaps and ack; `[ChaosDoom] client` telemetry log includes `ack`, `pred ...p ...r ...s`.

5. **Match over, rematch, leave**
   - `UpdateFlowTransitions` marks the session `MatchOver` when the authoritative match ends on either side. Input/touch gameplay controls stop; results overlay shows score/winner plus `REMATCH` (host) / `REQUEST REMATCH` (client) and `LEAVE TO LOBBY`.
   - Host `RequestRematch()`/`StartHostRematch()` creates a fresh `MatchSimulation` with deterministic new seed `unchecked(_seed + 7919 * _matchNumber)`, resets broadcaster/inputs/sequences/interpolation/views, re-adds remote players, sends `MatchRestart(seed)` to every peer, force-sends keyframes, and returns to `InMatch`. Client `RequestRematch()` sends `RematchRequest` once and waits (`WAITING FOR HOST...`); host handles `RematchRequest` only when match-over. Client `OnHostMatchRestart(seed)` resets receiver/prediction/interpolation/render state and returns to `InMatch`; the match restarts fresh for everyone still connected.
   - `RequestLeaveMatch()` on a failed/disconnected client persists the failure message and host address before `MatchBootstrap.ExitToMenu()` tears down the session; `MainMenuBootstrap` consumes the failure, reopens the LAN page with the message, and prefills the saved host. Leaving normally returns to the menu with no leftover socket; host shutdown best-effort sends `HostClosing` so connected clients show `HOST CLOSED THE MATCH` with retry/leave instead of hanging.

6. **View sync, HUD, and overlays**
   - `FusionMatchSession.SyncViews()` reconstructs primitive GameObjects for combatants/weapons/zones/projectiles/pickups from snapshot deltas; dead/removed entities destroyed; weapon flash timers etc. rendered locally.
   - Non-dedicated sessions create one `TouchControls` in `Initialize`. `Update` calls `TouchControls.Update()` only while connected and in active play (not lobby/match-over), discards queued one-shots while the local combatant is dead, and `UpdateAim` consumes `TouchControls.ConsumeLook()` (mouse path remains on desktop/non-touch).
   - `LatchActionPresses` merges keyboard/touch one-shots (reload, abilities, ultimate, melee, grenade, air slam, swap) into pending flags; `ReadLocalInput` merges held touch movement/jump/jetpack/fire/melee/grenade with keyboard/mouse into the authoritative `InputCommand`. `MatchBootstrap.Update` returns early while `_networkSessionActive` so its offline touch loop does not double-process touches; `TouchControls.Dispose()` frees its circle textures on session teardown.
   - `OnGUI` scales by `TouchControls.UiScale` and renders: host lobby overlay; connecting/joining overlay with countdown/cancel; failure/disconnect overlay (title/detail/recovery hint, editable client host, RETRY/LEAVE TO LOBBY); match-over overlay (score/winner, rematch/leave); otherwise compact touch HUD or desktop debug panel. The touch HUD keeps LEAVE MATCH and status visible; gameplay touch controls only draw during active `InMatch`. Full offline HUD visual parity (weapon preview/ability cluster/score sheet) remains a later polish task.

### 4.2 Validation and authority (VERIFIED)

- Simulation runs only on host (`MatchSimulation`); clients receive snapshots and cannot advance match state.
- `ServerValidation` in core provides movement/fire-rate/range/cooldown sanity checks; `FusionMatchSession` rejects input for a `CombatantId` not owned by the sender, sequences that are 0/duplicate/out-of-order/stale, and validates `InputCommand` decoding through bounded codecs. (Core tests cover validation rules and protocol codecs.)
- `InputCommand` fields are clamped by codec; host uses the parsed command for the sender's assigned combatant only. Sequence/ack bookkeeping does not change simulation rules: `MatchSimulation` remains the sole authority, and client prediction replays only the deterministic movement subset (movement/jump/jetpack/status movement) — shots, abilities, damage and score come only from snapshots.
- Test seam: `FusionMatchSession.ConfigureSimulatedNetwork(latencySeconds, jitterSeconds, reorder)` delays/jitters/reorders incoming LAN Data events on the local session clock (default off, zero cost in normal play) and exposes `SimulatedPacketsDelayed`/`SimulatedOutOfOrderPackets`, `Prediction`, `RenderTick`, `TryGetRenderedCombatant` for deterministic loopback tests.
- LAN TCP is not authenticated/encrypted; a malicious device on the hotspot could inject valid-shaped packets for peers it impersonates only at TCP level if it could hijack connections; there is no account/identity layer. This is acceptable for a private hotspot prototype but must be documented for users; encryption/token validation is future work.

---

## 5. Roster, limits and capacity

- TDM: 4v4 = 8 combatant slots; FFA: 16 slots.
- Host + up to 15 LAN peers (peer IDs 1..15) = 16 total endpoints; host occupies one slot as local player, so max remotes = `min(15, slotCapacity - 1)`.
- `NetworkConfigData.DefaultMaxPlayers = 16` in `network.json`; clamped in `FusionMatchSession.Initialize`.
- Host advertises `Math.Max(1, _playerCombatant.Count)` active players in discovery.
- **VERIFIED on loopback (latest runs after P0-5):** Unity PlayMode 16-player FFA soak (`LanFfa_SixteenPlayersSoakDisconnectAndRejoin`, 3.5 s: 96 host ticks, 61 snapshots, 915 packets, 0 rejected, disconnect+bot takeover, rejoin reclaimed freed slot) still passes with protocol v4. Headless `MatchSim --netcode` reference remains 44.5 kbit/s per client (8 combatants, keyframe 583 B, delta avg 257.4 B, 0 rejected, replay hash `0xE1973B8B` MATCH). P0-5 full-session rejection, rematch, host close, refused/invalid connect and busy-port retry are covered by PlayMode loopback tests (22 passed / 3 cloud skips of 25 total); desktop two-process LAN evidence is recorded in `VALIDATION_REPORT.md`.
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

**Verification status (P0-5, 2027-01-01):** Unity PlayMode suite 22 passed / 0 failed / 3 skipped (25 total; skipped are pre-existing `[Explicit]` Fusion cloud tests), including the P0-5 failure/recovery/rematch tests: invalid address, refused host, host close notification, full-session rejection, busy-port host retry, and host+client rematch with fresh seed. Unity EditMode 42/42 passed; core tests 437/437 passed (new `NetworkSessionFlowTests`, protocol v4 lifecycle kinds, hardened `TryParseHostPort` cases). `FusionMatchSession.Shutdown()` closes transport (which best-effort broadcasts `HostClosing` on host), clears queued packets/touch state, and destroys the session object; `NetworkBoot.StopNetworked` stops all live sessions; no orphaned session on leave. Fresh Android APK (111,936,177 bytes, 09:03; minSdk 26/targetSdk 36/`arm64-v8a`/LAN permissions via `aapt2`) and fresh Windows standalone (272 MB, 09:06) were built from current source; attached Android device `320545251032` stayed `unauthorized` at P0-5 time, so on-device install/run was not possible then (device was later authorized during P1-1 QA and the final release APK install/launch/offline smoke passed; see P1-1 section below).

**P1-1 release build (2027-01-01):** signed test-key release APK **101,945,337 bytes** and AAB **102,298,976 bytes** built with IL2CPP `arm64-v8a`, minSdk 26/targetSdk 36, R8 release minify, stripping Medium + `link.xml` (catalog DTOs + `UnityEngine.PhysicsModule` colliders used by `GameObject.CreatePrimitive`), adaptive icon/splash and manifest privacy flags; four LAN permissions remain present in APK/AAB manifests; core 437/437, EditMode 42/42, PlayMode 22 passed / 3 skipped re-run after P1-1. Final APK installed and launched on physical ZTE Z2352N (`320545251032`, Android 13/API 33, landscape 2400x1080): pre-fix QA found stripped `SphereCollider`/`CapsuleCollider` errors in offline match effects/pickups, fixed via `link.xml`; after rebuild the main menu, Hotspot LAN page (TDM/FFA, session name, host IP/join field, SCAN LAN, TCP 47800 / UDP 47801, HOST HOTSPOT / JOIN HOTSPOT) and an offline TDM match with touch HUD rendered with 0 stripping errors. Two-phone hotspot LAN host/join/match on device remains **UNVERIFIED** (one physical device, no emulator/AVD).

Fresh desktop verification (2027-01-01, P0-5 Windows build, protocol v4): two `ChaosDoom.exe -batchmode -nographics` processes — host on port 47870 and client `127.0.0.1:47870` — replicated (`players 2`, host tick 12/snapshots 8/packets 9/inputs 11/rejected 0, client tick 150/keyframes 2/deltas 99/ack 149/pred 1p 49r 2s, 0 rejected); killing the host produced client log `LAN session ended: CONNECTION LOST`. Client failure logs matched classification for invalid address (`999.1.1.1:47850`, `host:47850:extra` -> INVALID HOST ADDRESS), refused host (`127.0.0.1:47849` -> HOST REFUSED CONNECTION), unreachable host (`10.255.255.1:47850` -> HOST DID NOT ANSWER), and host busy port (47860 -> COULD NOT START LAN HOST with `Chaos Doom LAN host failed` log). Overlay layout/button interaction was not visually inspected on desktop (PlayMode loopback covers those flows).


On-device APK install/launch/offline menu + Hotspot LAN page + offline match touch HUD smoke is **VERIFIED** on ZTE Z2352N (`320545251032`, Android 13/API 33, 2027-01-01). Physical-device hotspot LAN discovery/two-phone play, Android multicast lock, and two-phone prediction feel remain **UNVERIFIED** (only one physical device; no emulator/AVD available in this environment).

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

- [ ] Android physical device host + client on hotspot: discovery with multicast lock, manual IP fallback, firewall behavior. (Fresh Windows desktop two-process protocol v4 + earlier broadcast discovery verified; fresh APK built and permissions verified; Android hardware install/run not yet.)
- [ ] 8–16 player load on phone hotspot: frame time, CPU, GC, bandwidth, TCP buffering, reconnect/disconnect stability. (Loopback 16-player FFA soak/disconnect/rejoin passes; phone hotspot not yet.)
- [ ] Touch controls, overlay HUD, lobby/match-over/failure screens on physical Android devices (state flow and input mapping pass Unity PlayMode; offline touch HUD rendered on ZTE Z2352N; networked touch/layout/readability and overlay screens remain unverified on device).
- [x] Match-over screen with rematch/leave, host lobby/share overlay, connecting/timeout overlay, and failure/disconnect recovery UI - implemented in P0-5 and verified in Unity PlayMode loopback (22 pass / 3 skipped); physical-device visual check remains UNVERIFIED. Full offline HUD parity (weapon preview/ability cluster/score sheet) is still later polish.
- [x] Client prediction/reconciliation and remote entity interpolation - implemented (protocol v4, snapshot v5), core `PredictionTests` + PlayMode loopback test with injected latency/jitter/reorder pass. **UNVERIFIED:** physical 2-phone comparison/feel, and prediction behavior under real Android Wi-Fi/hotspot timing.
- [ ] Host migration/reconnect into a live match (not implemented; failure recovery offers retry from scratch and rematch after match-over starts a fresh match).
- [ ] LAN wire compatibility across app versions (envelope version 4, snapshot v5; incompatible versions are rejected with `SessionRejected(ProtocolMismatch)` or a client `ProtocolMismatch` failure, but there is no upgrade handshake; all peers must run the same app build).
- [ ] Security hardening (encryption/auth/rate limiting) beyond input validation.
