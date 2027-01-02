# Mini Militia Reference Analysis (4.2.8 "Neeraj" mod) vs Chaos Doom

**Date:** 2027-01-02 (device exploration on 2027-01-01)
**Purpose:** Understand the nature, main menu, settings and player-connection model of the installed Android game **"Mini Militia Simple 4.2.8 Neeraj"** (`com.minimilitia.simplemod.neeraj`) and translate the observations into concrete, prioritized ideas for Chaos Doom's Android offline-bot + hotspot-LAN release.
**Method:** Static inspection of the pulled APK (badging, manifest, zip entries, native library strings) plus on-device navigation on the attached ZTE Z2352N (`320545251032`, Android 13/API 33, 2400x1080 landscape) with `adb` tap/screencap/logcat. Screenshots and intermediate text dumps live under `C:\Users\swarn\AppData\Local\Temp\opencode\mini-militia-analysis\` (not committed). Live online play was **not** possible because the legacy servers for this build are offline (also confirmed by the user); single-device exploration could not verify LAN/Bluetooth with a second device.

**Evidence labels:** **VERIFIED** = observed on the APK/device or stated by the user; **UNVERIFIED** = not demonstrated; **RECOMMENDATION** = proposed Chaos Doom change.

---

## 1. What the game is (VERIFIED unless noted)

| Property | Observation |
|---|---|
| Label / package | `Mini Militia Simple 4.2.8 Neeraj`, `com.minimilitia.simplemod.neeraj` |
| Version | versionName `4.2.8`, versionCode `265` |
| APK | 52,403,119 bytes (~50.0 MiB), no OBB/expansion asset pack observed |
| SDK / ABI | minSdk 16, targetSdk 26, compiled with platform build 27; `native-code: armeabi-v7a` only (32-bit) |
| Engine | Cocos2d-x 2D C++ (`lib/armeabi-v7a/libcocos2dcpp.so` ~12.8 MB), plus `libjs.so`, `libmcprime.so`, `libadcolony.so`; activities are the original `com.appsomniacs.da2.DA2Activity` (launcher) and `com.appsomniacs.da2.MiniMilitiaActivity` (game). Logcat on Android 13 is full of legacy JNI warnings (`JNI WARNING: DeleteLocalRef ... failed to find entry`) from `Cocos2dxRenderer`. |
| Signing / provenance | Signed with a certificate whose DN is the AOSP-style `CN=Android, OU=Android, O=Android, L=Mountain View, ST=California, C=US` (`EMAILADDRESS=android@android.com`), not the official Appsomniacs release cert. The main menu also carries an **`ND4U.ML`** badge button (top-left). Together with the label suffix "Neeraj" and the "Simplemod" package name, this is a **modded/re-signed build** distributed outside the official Play listing. |
| Genre | 2D side-view / 2.5D arena shooter ("Doodle Army 2"): stick-figure soldiers with jetpacks, dual-wield guns, melee, grenades/proximity mines, destructible platform maps; round-based deathmatch/survival. |
| Content in APK | `assets/maps/*.tmx` (TileMap maps), `assets/configuration/weapons.json` (19 KB), `uplinkstats.json`, HD/HDR sprite atlases, `da2sound16.ckb` audio bank, plus two giant DEX files (~12.8 MB total, included old Google Play Games / billing / ads / Goliath tracking SDKs). |
| Permissions | `INTERNET`, `ACCESS_NETWORK_STATE`, `ACCESS_WIFI_STATE`, `VIBRATE`, `com.android.vending.BILLING`, `CHECK_LICENSE`, `com.google.android.c2dm.permission.RECEIVE`; no `BLUETOOTH` permission in the manifest despite the in-game "BLUETOOTH" button (likely inherited/legacy or requires Play services) — **UNVERIFIED** if Bluetooth pairing works on Android 13. |
| Account / monetization | Online requires a Google Play Games / Mini Militia account prompt (`Please sign into a Google Play account before playing online.`, `DA2_GPGStateManager`, logcat `GPGS: Last signed in account is null`), Friends shows "Access Denied - This feature requires you to be signed into a Mini Militia account." Store uses `BATTLE POINTS`, item purchases (`BUY POINTS`), and ads (`AdColony`, `mcgoliath` ad placement events). |

**Bottom line:** a legacy, heavily monetized/auth-gated online mobile shooter, here re-signed and modded, that no longer has working online services. Its still-working value is the **local/offline loop and the local LAN/Bluetooth lobby**, not its online stack.

---

## 2. Main menu and settings map (VERIFIED on device)

### 2.1 Main menu
Background: dark jungle silhouette with the Mini Militia / Doodle Army logo. Buttons are blue beveled plates; the primary action is an orange beveled plate.

| Position | Item | Observed behaviour |
|---|---|---|
| Top-left | `ND4U.ML` | Mod-site branding / link button (not in the official game). |
| Top-right | `LOGIN` | Account sign-in entry. |
| Left | `AVATAR` | Profile screen: name (`Appachchi`), `PRIVATE`, `SKILL 0`, `KILLS 0`, `DEATHS 0`, `EXP 0 / RANK PROGRESS 0/100` bar, character preview, `CUSTOMIZE`, `AWARDS`, `BACK`. |
| Left | `SETTINGS` | Menu hub: `CONFIGURE`, `CONTROLS`, `SCORES`; side column `NEWS`, `HELP`, `INFO`; version label `4.2.8` bottom. |
| Right | `STORE` | `BATTLE POINTS 12600`, vertical item list (e.g. `BOOST REGEN` - 15% faster booster recharge, `PURCHASED`, `SELL`, `BUY POINTS`). |
| Right | `FRIENDS` | Disabled with modal: "Access Denied — This feature requires you to be signed into a Mini Militia account." |
| Centre top | `QUICK PLAY` (orange, primary) | Goes to `CHOOSE A MAP`, which fails with "FAILED TO LOAD THE MAPS. CHECK YOUR INTERNET CONNECTION." even though Wi-Fi internet is up (device validated network, HTTP error logged) — the legacy matchmaking/map-list endpoint is dead. |
| Centre middle | `PLAY ONLINE` | Submenu: `FREE-FOR-ALL`, `TEAM DEATHMATCH`, `CUSTOM GAME`, `BACK`. FFA/TDM lead to the same "CHOOSE A MAP / FAILED TO LOAD THE MAPS" error. |
| Centre bottom | `PRACTICE (LOCAL)` | Submenu: `DEATHMATCH`, `SURVIVAL CO-OP`, `SURVIVAL SOLO`, `TRAINING`, `BACK` — the offline-capable part of the game. |
| — | `CUSTOM GAME` (under PLAY ONLINE) | "CUSTOM GAMES" screen pops a modal: title `List Load Failed -1`, "Failed to load the custom game list!", with `EXIT` / `RETRY`; behind it `LOADING SERVERS FAILED!` — server-list dependency. |

### 2.2 Local play path (the part that still works)
`PRACTICE (LOCAL)` → `SURVIVAL CO-OP` → connection choice screen with `LAN WIFI` and `BLUETOOTH` → `LOCAL COOP` discovery screen (`FOUND 0 GAMES (LOOKING FOR GAMES...)`, `JOIN`, `HOST`, `BACK`).

Pressing `HOST` opens a lobby screen:
- Left: host player card — rank chevron, level `0`, avatar, name `Appachchi`, red `NOT READY` status, yellow `HOST` tag, score `0` column.
- Right: lobby controls — `START`, `EXIT`, speech-bubble chat button, and a host configuration panel: map preview `BOTTLE NECK`, `PLAYERS 12` with +/- arrows, `TIME 06:30` with +/- arrows, mode `DM`, `DONE`.
- Bottom: "WAITING FOR PLAYERS TO JOIN...".

Relevant strings also found in the native library: `Join my lobby: "%s" on %s`, `In Lobby`, `JOIN`, `HOST`, `Private Room`, `Create Room`, `Please enter a room name`, `Please confirm the room password`, `LOADING ROOM LIST...`, `WAITING FOR PLAYERS TO JOIN...`, `PLAYERS ONLINE: %d`, `The LAN Server connection was lost.`, `Local Host`, `k_connectionTypeLanWifi`, `k_connectionTypeBluetooth`, `PlayerLobbyLocalCOOP`, `PlayerLobbyLAN`, `enableBlueToothMonitor`. This confirms a dedicated local LAN/Bluetooth lobby path independent of the dead internet servers (exact discovery protocol/ports **UNVERIFIED**; two-device join **UNVERIFIED**).

### 2.3 What the settings menu exposes
Observed `SETTINGS` hub has:
- `CONFIGURE` (game options, likely volume/graphics/aim settings),
- `CONTROLS` (control scheme/placement — Mini Militia is known for configurable touch layouts/sensitivity; exact options **UNVERIFIED** here because the sub-screen was not opened),
- `SCORES` (local stats/leaderboards),
- `NEWS` / `HELP` / `INFO` (links to live services; Help/News require internet per strings: "Enable your internet connection to access Mini Militia News!", "Enable your internet connection to access Mini Militia Help!").

Notably, during this exploration home-screen/status bars were hidden and the game uses clean light-blue beveled plates with white labels, one orange primary CTA, and a static illustrated background; modal errors use a translucent bordered dialog with two explicit buttons (`EXIT`/`RETRY`).

### 2.4 Online connectivity model (why it fails now)
- **Server-driven**: matched games come from a server list (`LOADING SERVER LIST...`, custom game list, rooms with names/passwords, Quick Play map list) and use version checks (`The host is using a deprecated version of the game...`). Strings include `/v1/matchmaking/game-modes`, PlayFab-like/etag messages, and Cocos socket/HTTP code (`Connect`, `ConnectionResponse`, `HTTP_ERROR` logcat event).
- **Account-gated**: Google Play Games sign-in and Mini Militia account required for online/friends; `DA2_GPGStateManager` reports no signed-in account.
- **Dead service**: the user confirmed the legacy server is offline, and on a validated Wi-Fi connection (`Dialog 4G 664`, 192.168.8.143) both Quick Play (map list fetch) and Custom Game (server list fetch) fail with network errors; `logcat` reports `EventName="HTTP_ERROR"`. Therefore the failures are backend unavailability, not local network misconfiguration.
- **Not hotspot-LAN based online**: there is no evidence of an automatic hotspot/LAN discovery flow for the main online modes. The LAN Wi-Fi option is scoped to local co-op/lobby (`Local Coop` screen) and Bluetooth co-op, separate from server matchmaking.

---

## 3. Comparison with Chaos Doom

| Dimension | Mini Militia 4.2.8 mod | Chaos Doom (current) |
|---|---|---|
| Perspective / style | 2D side-view arcade shooter, stick-figure soldiers, flip screens, destructible 2D platform maps | 3D hero shooter, stylized hero character + 3D Riftyard arena |
| Engine / build | Cocos2d-x C++, legacy 32-bit `armeabi-v7a`, targetSdk 26, 52.4 MB, JNI warnings on Android 13 | Unity 6 IL2CPP, `arm64-v8a`, minSdk 26/targetSdk 36, 101.9 MB release APK, R8 + Medium stripping |
| Offline flow | `PRACTICE (LOCAL)` → Deathmatch / Survival Solo / Survival Co-op / Training; LAN Wi-Fi & Bluetooth host/join lobby (up to 12 players, map/time/mode host settings) | Main menu → `PLAY` offline TDM 4v4 / FFA 16P vs bots, hero select, duration; HOTSPOT LAN host/join (up to 16, TCP 47800/UDP 47801 discovery + manual IP) |
| Online flow | Legacy server matchmaking (FFA, TDM, Custom Game), now offline/dead; requires GPGS/Mini Militia account | No internet/account dependency for release scope; direct hotspot LAN, no relay, no cloud. Legacy optional Fusion/PlayFab code is non-blocking and not required. |
| Primary CTA / menu | Three stacked centre buttons: orange QUICK PLAY, PLAY ONLINE, PRACTICE (LOCAL); side buttons for Avatar/Store/Settings/Friends; Login top-right; ND4U.ML mod badge | Hero showcase card (Rook) with hero selector, match setup chips (TDM 4v4 / FFA 16P / TIME), giant orange PLAY CTA, four icon tiles (CONTROLS, GRAPHICS, HOTSPOT LAN, QUIT), match briefing panel, recruit rank bar |
| Settings | `SETTINGS` hub: Configure / Controls / Scores + News / Help / Info | Direct `CONTROLS` and `GRAPHICS` buttons from main menu; in-match pause/settings; no dedicated "controls layout" customization yet |
| Lobby | Host card with ready state, chat bubble, map/players/time/mode settings, START/EXIT | Host LAN lobby overlay: share address/instructions, START MATCH, LEAVE; first client auto-starts for quick join; no player list/ready/settings or chat |
| Monetization / accounts | Ads (AdColony/Goliath), Battle Points store, BUY POINTS, IAP billing permission, GPGS login, Friends account gate | None; last store-like progression is local XP/hero unlocks; **keep it that way** for release |

---

## 4. What Chaos Doom can change, and expected impact

1. **Keep the serverless, account-free core (no change; protect it).** Mini Militia is the cautionary case: its online play is dead without legacy servers, and its Friends/Store/online modes are gated on accounts and ads. Chaos Doom's hotspot-LAN + manual-IP fallback + offline bots already avoid this failure mode. **Impact:** protects the release promise ("plays offline, no internet, no paid infrastructure"). Do **not** add PlayFab/login/ad SDKs for the release.

2. **Make the two play paths unmistakable at the top level.** Mini Militia's clearest menu idea is the centre stack: one orange primary action and an explicit `PRACTICE (LOCAL)` entry. Chaos Doom already has a stronger single focus (big orange PLAY with `SOLO VS BOTS / 4v4 TDM` sublabel and a separate HOTSPOT LAN tile). Small tune: rename/clarify the big button sublabel or add an explicit "OFFLINE" tag (e.g. `PLAY — OFFLINE BOTS`, `HOTSPOT LAN — NO INTERNET` already in tile) and keep all release-playable modes (offline + LAN) reachable in one tap. **Impact:** low effort, reduces first-time confusion about whether internet is needed. **RECOMMENDATION (P2 UI copy).**

3. **Host lobby polish: player list, ready state, and optional host settings.** Mini Militia's local lobby shows who is connected (player card, host tag, ready state, score), map/players/time/mode configuration, and a waiting message; this is useful in a living-room/hotspot setting where players ask "who's in?" and "are we ready?". Chaos Doom's lobby currently auto-starts when the first client joins (great for fast 1v1/LAN tests) but a 4–16 player hotspot session would benefit from: a visible roster of connected clients with names/slots, an explicit START MATCH button on host (keep auto-start only for 1st client? or default quick-start toggle), optional match settings (mode TDM/FFA, duration) in lobby, and a clear "WAITING FOR PLAYERS (n/16)" line. **Impact:** medium effort (UI overlay + a few replicated lifecycle messages; host remains authoritative; no new transport), high social clarity. **RECOMMENDATION (P1/P2 after release-critical items).**

4. **Make joining even easier without a server: shareable address + QR/lobby code.** Mini Militia uses lobby join strings (`Join my lobby: "%s" on %s`) via server; our offline answer is already better for privacy: UDP discovery + manual `IP:port`. Add an Android **Share** button for the host address/instructions and optionally a local QR code (generated on-device, no network) + "COPY ADDRESS" affordance. **Impact:** small–medium, cuts manual-IP typos especially if Wi-Fi multicast/broadcast is blocked on some phones. **RECOMMENDATION (P1 LAN UX).**

5. **Settings depth: control layout/sensitivity and aim options.** Mini Militia offers a `CONTROLS` submenu and `CONFIGURE`; touch shooters live or die on thumb ergonomics. Chaos Doom's touch HUD already uses the familiar left-joystick + right fire/jet/jump/ability-cluster layout (verified rendering on device), but controls are currently fixed. Add a Controls/Settings screen for stick/button scale & position, look sensitivity, fire mode (tap-to-fire vs hold), left-handed mirror, and maybe a HUD opacity slider; keep desktop key/mouse note. **Impact:** medium effort (IMGUI/touch layout state persisted in PlayerPrefs), high usability payoff on varied phone sizes; ties into P1-2 performance/QA once in-match touch feel is profiled. **RECOMMENDATION (P1 settings).**

6. **Onboarding: Training / practice range.** Mini Militia names a `TRAINING` mode and separates Survival Solo/Co-op from Deathmatch. Chaos Doom has offline TDM/FFA vs bots, which is already a full bot match; a lightweight **Training range** (static targets + prompts for move/jetpack/abilities/ultimate) would lower the learning curve for 20 heroes and complex kits without adding modes to core. **Impact:** medium–large if it needs new scene/gameplay rules; keep as post-release content, not a release blocker. **RECOMMENDATION (post-release P2).**

7. **Error recovery pattern (already largely implemented).** Mini Militia's dead-online screens use simple modals with `EXIT`/`RETRY`; Chaos Doom's P0-5 failure overlay with title/detail/hint + `RETRY` / `LEAVE TO LOBBY` / editable host covers this; keep friendly messages (never raw HTTP/socket errors) and keep error-code detail logcat-only. **Impact:** none needed beyond existing P0-5; use Mini Militia as validation that simple retry/exit dialogs are the right pattern. **RECOMMENDATION (keep).**

8. **Do not copy** the mod's provenance/branding (ND4U.ML), re-signed 32-bit APK distribution, ads/IAP/account gates, or dependency on a central matchmaking server; also note its Bluetooth co-op path is legacy and appears unverified/unusable on modern Android (no Bluetooth permission declared in manifest). **Impact:** avoids store-policy, privacy, and long-term service risk.

### Priority summary

| Change | Expected impact | Effort/risk | When |
|---|---|---|---|
| Keep offline-first, no-account, direct hotspot LAN (no server) | Protects core release promise; avoids Mini Militia's dead-server failure | — | Keep as-is |
| Host lobby roster + ready/host tags + optional mode/time settings + waiting count | Clear LAN coordination for 4–16 players | M / low-medium | P1 LAN polish after release blockers |
| Share address / copy button / local QR | Cuts join friction and manual-IP errors | S–M / low | P1 LAN UX |
| Controls/settings screen (layout, sensitivity, HUD opacity, left-handed) | Big touch playability gain | M / low-medium | P1 settings |
| Clearer offline vs LAN labels on main menu | Lowers first-run confusion | S / low | P2 UI copy |
| Training/practice range | Better onboarding to 20 heroes/kits | M–L / medium | Post-release |
| Account/ads/IAP/central server | Opposite of project constraints | — | Reject |

---

## 5. Evidence notes and limits

- **Verified on device (ZTE Z2352N, Android 13/API 33, 2400x1080 landscape):** main menu (all buttons), PLAY ONLINE submenu, QUICK PLAY map-load failure, FFA map-load failure, CUSTOM GAME list failure modal, PRACTICE (LOCAL) submenu, SURVIVAL CO-OP connection choice (LAN WIFI / BLUETOOTH), LOCAL COOP discovery screen (FOUND 0 GAMES, JOIN/HOST), LAN host lobby (player card, START/EXIT/chat, WAITING FOR PLAYERS, map/players/time/mode settings), STORE, AVATAR, SETTINGS, FRIENDS access-denied modal. Screenshots: `Temp\opencode\mini-militia-analysis\` (`mm1/mm2/mm3`, `mm_practice`, `mm_survival_coop`, `mm_lanwifi`, `mm_lan_host`, `mm_local_dm`, contact sheet, etc.).
- **Verified from APK:** package/version/label/SDK/ABI/native libraries/permissions/signer, `ND4U.ML` button, bundled maps/config JSON, connectivity/auth/ad strings and `k_connectionTypeLanWifi/k_connectionTypeBluetooth`/`PlayerLobbyLAN`/`PlayerLobbyLocalCOOP` symbols.
- **User-confirmed:** legacy online servers for Mini Militia are offline, explaining the online menu failures.
- **UNVERIFIED:** actual two-device LAN Wi-Fi/Bluetooth join and gameplay (one device only), Bluetooth button behaviour on Android 13, detailed contents of `CONFIGURE`/`CONTROLS`/`SCORES` sub-screens, exact LAN discovery protocol/ports, and live online behaviour (services offline). Mod provenance beyond the AOSP-style signing cert and ND4U.ML branding is not audited in depth.
