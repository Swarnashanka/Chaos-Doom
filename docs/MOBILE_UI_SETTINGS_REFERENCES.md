# Mobile UI References: Good Main Menu & Settings Patterns (BombSquad, Honor of Kings, Mini Militia)

**Date:** 2027-01-02
**Purpose:** Use three real Android games already installed on the test device to identify what a *good* main menu and settings experience looks like for a mobile landscape action game, then turn that into concrete, prioritized improvements for Chaos Doom.
**Method:** Launched each game on the attached ZTE Z2352N (`320545251032`, Android 13/API 33, 2400x1080 landscape) and navigated main menu, settings categories and selected sub-screens with `adb` tap/screencap. Screenshots live under `C:\Users\swarn\AppData\Local\Temp\opencode\ui-reference-games\` and `...\mini-militia-analysis\` (not committed). This is UI/UX inspection only — no gameplay balance testing and no account sign-in.

Games inspected:

| Game | Package / version | Notes |
|---|---|---|
| BombSquad | `net.froemling.bombsquad` v1.8.11 (build 23104), minSdk 32 / targetSdk 37 | Indie 3D physics party brawler (1–8 players, local + online), Eric Froemling. Closest in spirit to a small-team LAN/party game. |
| Honor of Kings (Global) | `com.levelinfinite.sgameGlobal` v12.2.1.1 (versionCode 970201012), minSdk 22 / targetSdk 36 | Huge live-service 5v5 MOBA (Tencent/Level Infinite). Mature settings UX, heavy live-service meta around the menu. |
| Mini Militia 4.2.8 "Neeraj" mod | `com.minimilitia.simplemod.neeraj` v4.2.8 (265) | See `docs/MINI_MILITIA_REFERENCE_ANALYSIS.md` for full menu map/connectivity analysis. |

---

## 1. BombSquad — best small-team reference

### 1.1 Main menu (screenshot `bs_main`)
- **Layout:** single landscape screen. Large illustrated logo/title top-center over a 3D wooden table scene. **One giant green primary button `Play` in the center** with four smaller clay-styled buttons aligned around it: `How to Play`, `Gather`, `Play`, `Watch`, `Credits`.
- **Identity is unobtrusive:** top-left shows `not signed in` + trophy rank `#860`; top-right shows ticket/coin/character icons. The game is fully playable without signing in; the status is visible but not blocking.
- **Persistent bottom nav (4–5 icon buttons):** news/scroll, character/head, **Settings gear (active highlighted)**, shop stall, inventory barrel/character. Top-left back arrow on every sub-screen keeps navigation predictable.
- **Visual language:** everything is chunky, rounded, textured "clay" green on a muted slate background; large touch targets; white friendly labels with a hand-made font. No clutter, no red-dot notification storms.
- **Mode selection (after `Play`, screenshot `bs_play`):** three huge cards with character illustrations, a plain mode name and a player count: `Single Player / Co-op — 1-4 players`, `Teams — 2-8 players`, `Free-for-All — 2-8 players`.
- **Playlist selection (after `Teams`, screenshot `bs_teams`):** three green cards (`Default Teams Playlist`, `Just Capture the Flag`, `Just Sports`) each showing thumbnails of the maps included, plus a `Customize...` button at bottom-left — content is visible before committing.

### 1.2 Settings (screenshots `bs_settings`, `bs_graphics`, `bs_advanced`, `bs_controllers`)
- **Hub:** four big icon tiles on a textured slate panel — `Controllers`, `Graphics`, `Audio`, `Advanced` (`E=MC²` icon). Consistent with menu style; persistent bottom nav; circular back/close button top-left.
- **Sub-screens use a simple two-column form:** left-aligned label, right-aligned green pill dropdown or single toggle. Example `Graphics`: `Visuals [Auto]`, `Asset Quality [Regular]`, `Resolution [Auto]`, `Show FPS [toggle]`, `Screen Insets [Automatic]`, `Custom Screen Insets [disabled 0%]`.
- **`Advanced`:** `Language [Auto (English)]`, `Help Improve Translations [Feedback]` with a short explanatory paragraph, toggles `Kick idle players`, `Show in-game ping`, `Show demos when idle`. Notably includes **multiplayer housekeeping** toggles.
- **`Controllers`:** three full-width green buttons — `Configure Touchscreen`, `Configure Game Controllers`, `Mobile Devices as Game Controllers`.
- **Good things to borrow:** one-sentence labels, dropdown/toggle controls sized for fingers, clear active/disabled states, settings grouped into 4 memorable categories, visible player-facing housekeeping options (idle kick, ping), and never hiding the exit/back control.

### 1.3 Limits
BombSquad's style is purposefully toy-like and its menu is information-light because it has few modes and no meta progression; Chaos Doom has more content (20 heroes, kits, modes, LAN) and needs a slightly richer hero/menu hero card, which it already has.

---

## 2. Honor of Kings (Global) — mature settings taxonomy

### 2.1 Main menu (screenshot `hok_main`, `hok_settings`)
- **Layout:** full-screen rotating hero splash art as the background. Top-left: avatar frame with level badge, player name (`H1 Anisit`), rank banner (`Rank #45`), `Shop` / `Pass` shortcuts, and stacked event cards with artwork (`Events`, `Draw`, `Monthly Cache` — some with red notification badges). Top-right: icon cluster (currency/tickets with `+`, bar-chart/rankings, mail, **Settings gear**, Wi-Fi/ping indicator). Far right: a vertical party/friends rail with avatars, level badges, a collapse arrow and a `+` slot to invite. Bottom-left: chat bar (`Tap to chat`) and flag button. Bottom center-left: mode navigation icons (`Heroes`, `Loadout`, `Inventory`). Bottom-right: large gold mode button with rank emblem and **`START`**, plus a task/reward callout above it.
- **Good things to borrow:** hero/content art as the living background; clear primary **START** action in a consistent bottom-right corner; party/friend rail concept (useful visually for LAN lobby/squad, though our party is the hotspot lobby); mode + rank context right next to start; compact top-right utility cluster; settings reachable from a single gear.
- **What NOT to copy:** live-service density — multiple currencies, event/gacha/battle-pass cards, red-dot badges, login/account linking, download manager, secondary password. For Chaos Doom's offline-first release this would add clutter, privacy/compliance burden and service dependencies.

### 2.2 Settings (screenshots `hok_settings2`, `hok_layout`, `hok_controls`, `hok_graphics`, `hok_layout2`, `hok_inmatch`)
- **Frame:** `Settings` title top-left, circular back arrow, and a **left vertical category sidebar** with the active category highlighted in bright white with a glowing marker. Categories: `Basic`, `Graphics`, `In-Match`, `Controls`, `Layout`, `Sound`, `Features & Privacy`, `Secondary Password`.
- **Basic:** profile header with avatar, name and `Current Account: Google`; `Account Linking` cards (mobile number, social account); `Player Support` buttons (`Tools`, `Player Support`, `Feedback`); `Permission Management` (`Privacy Permissions`); footer row: `Language: English`, `Download Manager`, `Log Out`.
- **Graphics:** `FPS` segmented control `Standard / High`; `Resolution` segmented `Standard / High / Ultra`; `Graphics Mode` cards `Performance / Quality / Ultra Quality / Custom` (selected card highlighted, preview image below showing the scene, `Test` and `Default` buttons top-right). Preset + custom with live preview.
- **Controls:** `HUD` toggle `Simple / Advanced`; `Apply to All Heroes` checkbox; `Basic Controls` choice between `Recommended` and `Advanced` **visual cards** showing where the attack buttons appear, with short captions ("Attack the priority target", "Extra attack buttons for minions and towers").
- **Layout:** `In-Match Button Layout` `Custom / Recommended`; `Layout` checkboxes `Left-Hand Mode`, `Right-Hand Mode` (selected), `Custom`; and a **live HUD preview screenshot** with inline toggles like `Recommended Equipment [Left/Right]`, `Enlarged Minimap [Left/Right]`.
- **In-Match:** preview screenshot annotated with actual HUD positions and FPS/ping/score examples; below: `Display FPS [Enable]`, `Show Target Info [Enable]`, `Show Name [Enable]`, `Show Skill Labels [Enable]` — every toggle is shown against the screen it changes.
- **Good things to borrow:** category sidebar for many settings; segmented controls for 2–4 options; presets (`Performance/Quality/Ultra/Custom`, plus `Default`/`Test`); **visual previews for controls and HUD layout**; left/right-hand and custom layout options; toggles for FPS/ping/target info/names/skill labels; clear separation of Basic/Support/Privacy from gameplay settings.

---

## 3. Mini Militia (see dedicated doc)

Quick cross-reference from `docs/MINI_MILITIA_REFERENCE_ANALYSIS.md`: main menu has one orange primary CTA (`QUICK PLAY`) plus `PLAY ONLINE` and `PRACTICE (LOCAL)` centre stack, with side utilities (`AVATAR`, `STORE`, `SETTINGS`, `FRIENDS`, `LOGIN`) and a mod badge `ND4U.ML`. `SETTINGS` is a small hub: `CONFIGURE`, `CONTROLS`, `SCORES`, plus `NEWS`/`HELP`/`INFO`. Its local LAN/Co-op lobby shows host card/ready state/chat and host settings (map, players up to 12, time, mode). Its online stack is dead (legacy servers offline) — a strong argument for Chaos Doom staying serverless/offline-first.

---

## 4. What "good" looks like — synthesis checklist

### Main menu
1. **One obvious primary CTA**, large, high-contrast, verb-labelled (`Play` / `START` / Chaos Doom's `PLAY`) above the fold, with the main variation context right next to it (mode, player count, hero).
2. **Hero/content art as identity** (BombSquad drawn board, HoK live hero art, Chaos Doom's Rook card). It makes the menu feel like the game, not a form.
3. **Secondary actions limited to 3–5 labelled buttons/icons**, grouped logically (modes / progression / settings / exit). Chaos Doom's current `CONTROLS`, `GRAPHICS`, `HOTSPOT LAN`, `QUIT` tiles already work; replacing the two separate setting tiles with one `SETTINGS` hub is the natural next step.
4. **Mode cards with plain names, player counts and offline/online availability** (BombSquad `Teams — 2-8 players`; Chaos Doom `TDM 4v4 / FFA 16P / TIME` chips). Add a small `OFFLINE` / `LAN` tag so nobody wonders whether internet/account is needed.
5. **Identity/status shown without blocking play.** BombSquad shows `not signed in` yet lets you press Play. Chaos Doom should keep online-account-free play and show local profile/rank/XP (already `RECRUIT LV 1 XP` bar).
6. **Persistent, predictable navigation:** a back arrow top-left on every sub-screen and, if there are multiple top-level sections, a persistent bottom nav with the active section highlighted (BombSquad). Chaos Doom's single-screen menu + modal subpages already has `BACK`; keep it consistent.
7. **Utility cluster top-right:** settings gear (+ optionally ping/status). Keep it minimal; avoid HoK-style event/gacha/currency badges.
8. **No login wall, no ads/IAP/store clutter** for Chaos Doom's release scope (HoK and Mini Militia show the cost of that model: accounts, currencies, stale service dependencies).

### Settings
1. **Grouped hub with a few memorable categories**, not a flat list. For Chaos Doom: `Gameplay` / `Controls & Layout` / `Graphics` / `Audio` / `Advanced` (BombSquad's 4 cards or HoK's sidebar; with 4–5 groups, big cards or top/left tabs both work on landscape).
2. **Simple two-column rows:** label left, control right — segmented buttons for 2–4 choices (HoK FPS/Resolution), pill dropdown for long lists (BombSquad), single green/blue switch for booleans. Show active state clearly.
3. **Presets + Custom with Reset/Test:** `Performance / Balanced / Quality / Custom`, `Recommended / Custom`, `Default` and `Test` (HoK) where the setting has a visible effect.
4. **Visual previews for touch controls/HUD:** diagram or screenshot showing button positions, left/right-hand mode, joystick size/opacity, aim sensitivity, HUD scale/opacity (HoK Controls/Layout/In-Match). This is the highest-value settings improvement for a mobile shooter.
5. **In-match info toggles:** `Show FPS`, `Show ping`, `Show target/health info`, `Show names`, `Safe area/screen insets` (BombSquad Screen Insets; HoK In-Match). Keep diagnostics out of the default competitive HUD, available behind settings.
6. **Multiplayer housekeeping in Advanced:** `Kick idle players`, `Show in-game ping` (BombSquad Advanced); relevant for Chaos Doom's LAN host (also lobby options like mode/duration/player cap).
7. **Audio sliders** (Master/Music/SFX, optional voice) with immediate preview; graphics presets already exist in Chaos Doom.
8. **Reach settings from both main menu and pause:** pause menu → `SETTINGS` without losing match; persist in `PlayerPrefs`.
9. **Advanced bucket for rare/support items:** language, privacy/tracking info, support/feedback, reset local progress/log out-equivalent. Keep it collapsed or at the bottom, not mixed into every screen.
10. **Accessibility/ergonomics:** large touch targets, readable contrast, mirror/left-handed layout, safe-area insets, no reliance on hover or tiny arrows.

---

## 5. Concrete recommendations for Chaos Doom (priority + impact)

| # | Recommendation | Based on | Expected impact | Effort / risk | Priority |
|---|---|---|---|---|---|
| 1 | **Unify settings into one hub** with categories (`Gameplay`, `Controls & Layout`, `Graphics`, `Audio`, `Advanced`) opened from the main menu and pause menu; keep existing graphics presets/controls mapping. | BombSquad settings hub; HoK sidebar | Cleaner menu, fewer main-menu tiles, one place to find everything | S–M / low | P1 |
| 2 | **Touch Controls & Layout screen:** left/right-hand mirror, joystick/button scale & opacity, look sensitivity, tap/hold fire toggle, with a live touch-HUD preview; store in PlayerPrefs. | HoK Controls/Layout/In-Match; BombSquad `Configure Touchscreen` | Large touch-playability gain, addresses varied phone sizes and handedness | M / low-medium | P1 |
| 3 | **In-Match settings:** `Show FPS`, `Show ping`, `Safe area / screen insets`, optional target/name labels; move diagnostic toggles out of `Advanced` or keep default off. | HoK In-Match; BombSquad Graphics Advanced | Better self-diagnosis on device and safer arena HUD | S–M / low | P1 (pairs with P1-2 performance) |
| 4 | **LAN host lobby options + roster:** connected players list with host tag/ready state, optional mode/duration settings, waiting count (`n/16`), optional idle-kick toggle; keep quick auto-start. | Mini Militia LAN lobby; BombSquad `Kick idle players` | Clear 4–16 player LAN coordination, fewer "who's in?" moments | M / low-medium | P1/P2 |
| 5 | **Share address affordance:** copy button + Android share sheet (and optionally offline QR) for host IP/instructions. | Mini Militia lobby share; general LAN UX | Cuts manual-IP friction; robust when UDP discovery is blocked | S–M / low | P1 |
| 6 | **Main menu polish:** keep one dominant `PLAY`; add explicit `OFFLINE BOTS` / `HOTSPOT LAN · NO INTERNET` sublabels (already partially present); mode chips show player count and offline tag; keep top-right gear + profile pill. | BombSquad main menu/Play cards; HoK primary START + utility cluster | Lower first-run confusion about needing internet/account | S / low | P2 |
| 7 | **Audio + Gameplay settings:** master/music/SFX sliders with preview; FOV/aim sensitivity/auto-fire options (desktop + touch). | BombSquad Audio; HoK Sound/Basic | Standard player-expected controls; low-risk | S–M / low | P1/P2 |
| 8 | **Training range** entry under offline play later. | Mini Militia `TRAINING` | Better onboarding to 20 heroes/kits | M–L / medium | Post-release |
| 9 | **Do NOT copy:** live-service event/gacha/battle-pass cards, currencies, notification badges, account linking/login walls, download manager, secondary password, ad/IAP SDKs. | HoK complexity; Mini Militia dead online/ads/account gates | Protects offline-first scope, privacy, store policy, size | — | Reject |

---

## 6. Evidence index and limits

- BombSquad screenshots: `Temp\opencode\ui-reference-games\bs_main-small.jpg`, `bs_settings-small.jpg`, `bs_graphics-small.jpg`, `bs_advanced-small.jpg`, `bs_controllers-small.jpg`, `bs_play-small.jpg`, `bs_teams-small.jpg` (full PNGs alongside). Version info from `dumpsys package net.froemling.bombsquad`.
- Honor of Kings screenshots: `Temp\opencode\ui-reference-games\hok_main-small.jpg`, `hok_settings2-small.jpg` (Basic), `hok_graphics-small.jpg` / `hok_layout-small.jpg` (Graphics), `hok_controls-small.jpg` (Controls), `hok_layout2-small.jpg` (Layout), `hok_inmatch-small.jpg` (In-Match), `hok_settings-small.jpg` (main menu, rotated art). Version info from `dumpsys package com.levelinfinite.sgameGlobal`.
- Mini Militia screenshots and analysis: `Temp\opencode\mini-militia-analysis\*` and `docs/MINI_MILITIA_REFERENCE_ANALYSIS.md`.
- **Limits:** only UI surfaces were explored; no full matches were played, no purchases/sign-ins performed, and the Honor of Kings screenshots reflect the tester's existing account (`H1 Anisit`) on the global client. BombSquad `Configure Touchscreen`/`Audio`/`Gather` sub-screens and HoK `Sound`/`Features & Privacy`/`Secondary Password` were not opened. These are qualitative UX references, not measurements or legal/licensing endorsements of any third-party UI.
