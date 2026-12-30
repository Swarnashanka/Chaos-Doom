# 07 — UI/UX, Art Direction & Social Systems

**Version:** 1.0  
**Owner:** UX / Art Direction / Social Design  
**Depends on:** 01, 03, 05, 06  
**Status:** Approved for prototype; final visual identity in production

---

# PART I — UX PRINCIPLES

## 1. Mobile-First UX Rules

1. **Thumb zone first.** Every combat-critical action is reachable by the thumb holding the device.
2. **One screen, one job.** No nested menus during matchmaking or hero select.
3. **No dead ends.** Every screen has a clear primary action and a back path.
4. **Readable in 3 seconds.** The player should understand a screen while walking, on a bus, or in bright sunlight.
5. **No pay-to-win prompts.** Store prompts never interrupt combat or ranked queue.
6. **Fast re-entry.** From app open to match queue: under 3 taps.
7. **Interruptible flows.** A phone call or notification should not lose party, loadout, or purchase state.
8. **Large touch targets.** 44 × 44 dp minimum; 56 × 56 dp for combat controls.
9. **Safe areas.** Respect notches, rounded corners, and gesture bars.
10. **Battery-aware.** UI animations pause when the app is backgrounded.

## 2. Accessibility Principles

- Color is never the only signal.
- All critical text meets 4.5:1 contrast.
- Every icon has a text label or tooltip.
- Subtitles for announcer and ability callouts.
- Remappable controls, left-handed layout, adjustable button size/opacity.
- Reduced motion mode: no camera shake, no screen flash, simplified VFX.
- Aim assist and auto-fire are options, not hidden "easy mode."
- Menus support screen readers; gameplay supports controller.
- No flashing above 3 Hz.

---

# PART II — SCREEN FLOW

## 3. Navigation Map

```
Boot
  → Login / Age Gate
  → Home Hub
      → Play
          → Mode Select
          → Party Lobby
          → Matchmaking
          → Hero Select
          → Match
              → Scoreboard
              → Results
              → Rematch / Home
      → Heroes
          → Hero Detail
          → Mastery
          → Skins
      → Loadout
          → Weapon Detail
          → Grenade
      → Chaos Pass
      → Store
      → Social
          → Friends
          → Guild
          → Party
          → Mail
      → Profile
          → Stats
          → Achievements
          → Leaderboards
          → Settings
      → Settings
          → Controls
          → Audio/Video
          → Accessibility
          → Privacy
```

**Primary bottom navigation:** Play | Heroes | Pass | Store | Social.  
**Profile/settings** live in the top-right avatar menu to keep the bottom bar to 5 items.

---

# PART III — WIREFRAMES

## 4. Home Hub

```
┌──────────────────────────────────────────────────────────────┐
│ [AVATAR]  LV 27  [XP BAR──────────]  [SPARKS 12,400] [PRISMS 340] │
│                                                  [MAIL 2] [SETTINGS] │
│                                                              │
│   ┌──────────────────────┐        ┌───────────────────────┐  │
│   │                      │        │  DAILY QUESTS  2/3    │  │
│   │   3D HERO PREVIEW    │        │  □ Get 8 kills  120   │  │
│   │   (selected hero)    │        │  □ Win 1 match  150   │  │
│   │                      │        │  □ 3 assists    100   │  │
│   │                      │        │  [VIEW ALL]           │  │
│   └──────────────────────┘        └───────────────────────┘  │
│                                                              │
│   ┌────────────┐ ┌────────────┐ ┌────────────┐ ┌──────────┐ │
│   │  QUICK     │ │  RANKED    │ │  CHAOS     │ │  CUSTOM  │ │
│   │  PLAY      │ │  (Gold II) │ │  MODE      │ │  ROOM    │ │
│   │  [PLAY]    │ │  [PLAY]    │ │  [PLAY]    │ │  [CREATE]│ │
│   └────────────┘ └────────────┘ └────────────┘ └──────────┘ │
│                                                              │
│   [FRIENDS 4 ONLINE]   [GUILD: RIFT JACKS]   [SEASON 2: 23d] │
│                                                              │
│   PLAY        HEROES       PASS        STORE       SOCIAL    │
└──────────────────────────────────────────────────────────────┘
```

**Primary action:** big Play card, pulsing once per session.  
**Secondary:** party invite, daily quests, pass progress.  
**No**: store pop-up on launch. Store promotion lives in the Store tab and a small rotating card on Home.

---

## 5. Mode Select & Party Lobby

```
┌──────────────────────────────────────────────────────────────┐
│ ← MODE SELECT                          [REGION: AUTO] [LATENCY]│
│                                                              │
│  ┌─────────────┐  ┌─────────────┐  ┌─────────────┐          │
│  │ TEAM DEATH  │  │ FREE FOR ALL│  │ CAPTURE THE │          │
│  │ MATCH       │  │             │  │ FLAG        │          │
│  │ 4v4 · 6 min │  │ 16 players  │  │ 4v4 · 8 min │          │
│  │ [SELECTED]  │  │             │  │             │          │
│  └─────────────┘  └─────────────┘  └─────────────┘          │
│  ┌─────────────┐  ┌─────────────┐                            │
│  │ CHAOS MODE  │  │ RANKED      │                            │
│  │ 4v4 · 7 min │  │ Gold II     │                            │
│  └─────────────┘  └─────────────┘                            │
│                                                              │
│  PARTY (2/5)                                                 │
│  [YOU] [NOVA] [ + INVITE ]                     [VOICE ON]    │
│                                                              │
│  [ BACK ]                                      [ FIND MATCH ]│
└──────────────────────────────────────────────────────────────┘
```

**Rules:**

- Mode cards show team size, length, and one-line win condition.
- Locked modes show requirement, not a purchase button.
- Party members can see leader's selected mode; only leader can queue.
- Voice toggle is visible but never auto-joins public voice.

---

## 6. Hero Select

```
┌──────────────────────────────────────────────────────────────┐
│  MAP: RIFTYARD          MODE: TEAM DEATHMATCH      0:18      │
│                                                              │
│  YOUR TEAM                         ENEMY TEAM                │
│  [ROOK]  [KESTREL]  [WISP]  [OPEN]  [???] [???] [???] [???]  │
│                                                              │
│  ┌────────────┐   ROOK — TANK                                │
│  │            │   "The Last Wall"                             │
│  │  3D HERO   │   HP 280 · SPEED 5.6 · DIFFICULTY 1/5         │
│  │  PREVIEW   │                                               │
│  │            │   PASSIVE  Unbroken                           │
│  │            │   A1  Bulwark Bash                            │
│  │            │   A2  Deploy Cover                            │
│  │            │   ULT Hold the Line                           │
│  └────────────┘                                               │
│                                                              │
│  [SKINS] [MASTERY] [ABILITY PREVIEW]                          │
│                                                              │
│  HERO GRID: [20 hero portraits, filtered by role]             │
│                                                              │
│  [ LOCK IN ]                                   [ CHAT ] [MUTE]│
└──────────────────────────────────────────────────────────────┘
```

**Rules:**

- Hero grid shows role icon, mastery, and locked/unlocked state.
- Tap portrait to preview; tap "Lock In" to confirm.
- Team can see picks; duplicates show a warning in casual and are blocked in ranked.
- Timer ends: auto-lock the highlighted hero.
- "Ability Preview" plays a 5-second looping clip.
- No skin purchase prompt on this screen; store is separate.

---

## 7. In-Match HUD

```
┌──────────────────────────────────────────────────────────────┐
│ [PING]                    12:34                    [SETTINGS]│
│  TEAM 18                 [SCORE]                  TEAM 21     │
│  ███████░░░                                       ████████░  │
│                                                              │
│  [ALLY1] [ALLY2] [ALLY3]                    [ENEMY PINGS]    │
│                                                              │
│                                                   [ULT 72%]   │
│                                      [A1]  [A2]              │
│                           [JUMP/JET]                          │
│   (STICK)                 [DODGE]       [FIRE]                │
│                                                              │
│  [HP 180/280] [FUEL ███░] [AMMO 24/30]          [GRENADE 1]   │
└──────────────────────────────────────────────────────────────┘
```

### 7.1 HUD Zones

| Zone | Contents | Rules |
|---|---|---|
| Top center | Score, timer, mode objective | Always visible; high contrast |
| Top left | Minimap / ping | Toggleable; shows team and objectives |
| Top right | Settings, ping, connection | Ping icon only on poor connection |
| Bottom left | Health, fuel, ammo | Health is largest; fuel under it |
| Bottom right | Fire, jump/jet, dodge, abilities | Thumb arc; 56 dp minimum |
| Center | Reticle, hitmarker, damage numbers | No damage numbers by default; option |
| Edges | Damage direction, status effects | Directional arcs with icons |
| Above head | Hero name, health bar (enemies) | Only when aiming or damaged |
| Feed | Kill feed, objective events | Top right, 4 lines max |

### 7.2 HUD States

- **Low health:** red vignette + heartbeat; no full-screen blood.
- **Low fuel:** fuel bar flashes; jetpack ignition coughs.
- **No ammo:** ammo panel pulses; auto-reload begins.
- **Ability ready:** icon brightens; subtle ring.
- **Ultimate ready:** button glows; announcer line; no screen takeover.
- **Dead:** spectate killer, respawn timer, loadout preview.
- **Spectating:** no crosshair; team comms only; no enemy voice.

### 7.3 Damage Feedback

- Directional arc shows source.
- Hitmarker: white for body, red for head, gold for kill.
- Damage numbers optional.
- "DODGED" / "PARRY" / "IMMUNE" callouts.
- Screen shake capped and optional.
- Kill feed icons for weapon, ability, hazard, melee.

### 7.4 Minimap

- Shows teammates, objectives, pinged enemies, hazards.
- Does not show enemies unless revealed by an ability or ping.
- Rotates with camera or fixed north (setting).
- Tap to ping; hold to open full map (not available in ranked? Available, but no enemy reveal).

---

## 8. Scoreboard & Results

```
┌──────────────────────────────────────────────────────────────┐
│                      VICTORY 18 — 21?                        │
│                         DEFEAT                               │
│                                                              │
│  MVP  [KESTREL]  24/6/9   8,420 DMG   4,100 SCORE            │
│                                                              │
│  YOU  [ROOK]     14/8/12  6,100 DMG   2,900 SCORE            │
│  ...                                                         │
│                                                              │
│  ┌────────────────────────────────────────────────────────┐  │
│  │  XP  +320   ███████████░░░░   LEVEL 27 → 28             │  │
│  │  CHAOS PASS  +350   TIER 23 → 24                        │  │
│  │  QUEST COMPLETE: "Get 8 kills"  +150 Sparks             │  │
│  └────────────────────────────────────────────────────────┘  │
│                                                              │
│  [ HIGHLIGHT ]   [ REPORT ]   [ PLAY AGAIN ]   [ HOME ]      │
└──────────────────────────────────────────────────────────────┘
```

**Rules:**

- Result is emotionally clear: Victory/Defeat/Draw.
- MVP and personal contribution are shown, not just score.
- Progression reveals sequentially, skippable.
- Report/block accessible from each player row.
- "Play Again" keeps party and loadout.
- No store prompt on the result screen; optional pass progress link.

---

## 9. Chaos Pass Screen

```
┌──────────────────────────────────────────────────────────────┐
│ ← CHAOS PASS: SEASON 2                 [TIER 23/50] [23d]    │
│  [FREE TRACK] [PREMIUM — 800 PRISMS]                          │
│                                                              │
│  TIER 21   TIER 22   TIER 23   TIER 24   TIER 25             │
│  [reward]  [reward]  [CLAIM]   [locked]  [reward]            │
│                                                              │
│  ┌────────────────────────────────────────────────────────┐  │
│  │  REWARD DETAIL                                         │  │
│  │  [SKIN PREVIEW]  "Neon Wraith" — Epic Wisp Skin        │  │
│  │  Tier 25 · Premium Track                               │  │
│  │  [CLAIM]  [PREVIEW IN GAME]                            │  │
│  └────────────────────────────────────────────────────────┘  │
│                                                              │
│  CHAOS XP  ███████████░░░░  1,840 / 2,500                    │
│  [ EARN XP ]                    [ BUY PREMIUM PASS ]         │
└──────────────────────────────────────────────────────────────┘
```

**Rules:**

- Free and premium tracks side by side; no hidden rewards.
- "Buy Pass" shows exact price and what is included.
- Claim all available button.
- Tier skip is secondary, not the default action.
- No countdown pressure beyond the actual season end.

---

## 10. Social Hub

```
┌──────────────────────────────────────────────────────────────┐
│ ← SOCIAL        [FRIENDS] [GUILD] [PARTY] [MAIL]              │
│                                                              │
│  FRIENDS ONLINE (4)                          [ADD FRIEND]     │
│  [NOVA]     In lobby · TDM          [INVITE] [MESSAGE]       │
│  [BRICK]    In match · 3 min        [SPECTATE]               │
│  [ECHO]     Online · Home           [INVITE]                 │
│  [JUNO]     Offline · 2h ago        [PROFILE]                │
│                                                              │
│  RECENT PLAYERS                                               │
│  [VEX]      Played 12 min ago       [ADD] [REPORT]           │
│                                                              │
│  GUILD: RIFT JACKS [LV 8]      MEMBERS 34/50      [OPEN]     │
│  Weekly points 12,400 / 20,000  ██████████░░░░                │
│                                                              │
│  PARTY (2/5)  [YOU] [NOVA] [ + ]                 [VOICE ON]   │
│  [ LEAVE PARTY ]                              [ INVITE FRIEND]│
└──────────────────────────────────────────────────────────────┘
```

---

## 11. Guild Screen

```
┌──────────────────────────────────────────────────────────────┐
│ ← GUILD: RIFT JACKS                         [SETTINGS]        │
│  [BANNER]  Level 8 · 34/50 members · Rank #142 regional      │
│                                                              │
│  [MEMBERS] [QUESTS] [LEADERBOARD] [CHAT] [HALL]              │
│                                                              │
│  WEEKLY GUILD QUEST: Win 30 matches                          │
│  Progress 18/30  █████████░░░░  Reward: 1,000 Sparks + 5 Tokens│
│                                                              │
│  MEMBERS                                                      │
│  [LEADER] Nova       1,240 pts    [PROMOTE] [KICK]           │
│  [OFFICER] Brick      980 pts                                │
│  [MEMBER] You         720 pts                                │
│                                                              │
│  [INVITE] [LEAVE GUILD]                                      │
└──────────────────────────────────────────────────────────────┘
```

---

## 12. Spectator & Replay UI

```
┌──────────────────────────────────────────────────────────────┐
│  SPECTATING · RANKED · 120s DELAY                    [EXIT]  │
│                                                              │
│  [TEAM A] 18   —   21 [TEAM B]                               │
│                                                              │
│  [FREE CAM] [POV: KESTREL] [FOLLOW FLAG] [REPLAY]             │
│                                                              │
│  ┌────────────────────────────────────────────────────────┐  │
│  │                  GAME VIEW                             │  │
│  └────────────────────────────────────────────────────────┘  │
│                                                              │
│  TIMELINE  ├──●───────────────────────────────┤  03:12/06:00 │
│  [PLAY/PAUSE] [SPEED 1x] [HIDE UI] [CLIP LAST 30s] [SHARE]   │
└──────────────────────────────────────────────────────────────┘
```

**Rules:**

- Ranked spectator delay: **120 seconds**.
- Casual spectator delay: **15 seconds** (anti-ghosting).
- Spectators cannot chat with active players.
- No player names/health bars for enemies beyond what the spectated POV sees? Free cam sees all; that is why delay exists.
- Replay controls: pause, 0.5×/1×/2×, free cam, player POV, hide UI.
- Clip last 30 seconds and share via OS share sheet.
- Replays expire after **7 days**; saved clips count against a small local cap.

---

# PART IV — ART DIRECTION

## 13. Visual Identity

**Style:** Stylized 3D "toybox apocalypse." Chunky shapes, exaggerated proportions, hand-painted materials, bold emissive accents, dark navy shadows, saturated cyan/magenta/amber highlights.

**References for tone, not imitation:** Saturday-morning action cartoons, arcade arena shooters, designer toy packaging, comic-book halftones, neon apocalypse posters.

**What it is not:** photoreal military, gritty brown shooter, chibi, voxel, flat low-poly with no lighting.

### 13.1 Shape Language

| Role | Shape | Silhouette |
|---|---|---|
| Tank | Wide rectangles, low center of gravity | Doorway / wall |
| Fighter | Triangles, forward lean | Blade / arrow |
| Assassin | Thin diagonals, sharp points | Needle / shadow |
| Support | Rounded verticals, circles | Lantern / staff |
| Marksman | Long horizontal line, high shoulder | Rifle / bow |

- Silhouettes must read at **20 m** and at **5 inches**.
- Team color appears in 2–3 clear places per hero: shoulder, back, weapon accent.
- Enemy outlines are optional; default is a subtle red rim on damaged enemies, not a full outline.

### 13.2 Palette

| Purpose | Color | Hex |
|---|---|---|
| Primary UI | Rift cyan | `#25D9E8` |
| Secondary UI | Magenta | `#FF3D9A` |
| Warning / hazard | Amber | `#FFB020` |
| Danger | Red-orange | `#FF4D3D` |
| Deep shadow | Navy | `#11152A` |
| Neutral light | Bone | `#F2E9D8` |
| Success / heal | Mint | `#4DFFB8` |
| Premium | Violet | `#A66CFF` |

- Team A: cyan/white. Team B: orange/red. Colorblind palettes: blue/yellow and magenta/green.
- Skin colors cannot override team-color accents in ranked.

#### 13.2.1 Prototype Brand and Menu Identity

The current prototype uses a focused layer of the palette above so the front-end
reads as one product without waiting for final production art:

| Role | Color | Hex |
|---|---|---|
| Backdrop ink | Deep ink | `#06080E` |
| Raised glass / cards | Ink lift | `#0E1320` |
| Primary accent | Amber | `#FF7A1A` |
| Accent highlight | Amber hot | `#FFC25C` |
| Secondary / interactive | Cyan | `#33B8FF` |
| Body text | Cream | `#F6F1E8` |
| Secondary text | Muted slate | `#A3B4CA` |
| Errors only | Danger | `#FF544D` |

- **Logo mark:** the approved prototype logo (`docs/brand/chaos-doom-logo.png`,
  derived from `Prototype Images for Chaos Doom/Menu_Logo/Logo (2).jpg`) - a
  cracked metallic **CHAOS DOOM** wordmark split ice-blue on the left and
  orange-fire on the right, with a shattered circular star ring and cyan diamond
  core. The tagline reads "THE WORLD ENDED. THE PARTY STARTED."
- **Key art:** a clean crop of the prototype tank/fortress key art from
  `Cover Menu.jpg` (`docs/brand/chaos-doom-keyart.jpg`) is full-bleed on the
  right side of the main menu behind a left rail scrim and sits behind the web
  start overlay; the top crop of the prototype loading screen
  (`docs/brand/chaos-doom-loading-art.jpg`) fills the match loading screen and
  web loading overlay. All three ship in
  `game/Assets/_Project/Resources/Branding` and
  `game/Assets/WebGLTemplates/ChaosDoomMobile`.
- **Runtime rendering:** `ChaosDoomBrand.cs` loads the prototype images and
  bakes radial glows, glossy beveled rounded cards/buttons (`MakeGlossyRounded`),
  tiles, horizontal/vertical scrims, grid, hazard stripes, gradients and a
  procedural single-colour SDF icon set (`MakeIcon`: play, user, crosshair,
  gamepad, sliders, wifi, power, gear, chevrons, clock, shield, star, check)
  at runtime for IMGUI; `MainMenuBootstrap` and `MatchBootstrap` use them for
  the lobby menu, subpages, match briefing card and loading/error screen. If a
  brand image is unavailable, a procedural segmented-ring/star emblem is
  generated as a fallback. The WebGL shell references the same local image
  files for its loading, start and rotate overlays and favicon, so no web
  request is needed for the logo.
- **Motion:** slow glow pulse behind PLAY, panel scanline, segmented ice-to-fire
  loading sweep and rotating gameplay tips. Nothing blocks input or delays loading;
  reduced motion stops CSS pulse/tilt animations on the web shell.
- **Favicon:** a 64 px crop of the prototype logo (`favicon.png`) in both the
  WebGL template and published `docs/play/` output.

### 13.3 Materials

- Stylized PBR: broad roughness contrast, painted highlights, minimal micro-detail.
- 2–4 materials per hero; one atlas per hero where possible.
- Emissive used for abilities, hazards, and rare skins only.
- No screen-space reflections on mobile; fake reflections with cubemap or gradient.
- Dirt/grunge via vertex color or decals, not unique 4K textures.

**Implemented demo arena art — advanced Riftyard.** The advanced Riftyard arena
(octagonal scrap rig, sunken compactor pit and ramps, central magnet crane with
hanging containers, ring/spoke lanes, four sector decks and an elevated catwalk
wheel) is generated procedurally by `game/ArtSource/maps/riftyard_blockout_build.py`
and dressed with realistic PBR art rather than flat colours, baked entirely into
`Resources/Maps/Riftyard` (no downloads, no user-replaceable art):

- **Photographic environment PBR:** CC0 1K-JPG sets from ambientCG — MetalPlates013
  (Deck), MetalPlates006 (DeckDark), MetalPlates011 (Steel), Metal064 (Rust),
  PaintedMetal009 (CraneYellow), PaintedMetal016 (Hazard) and CorrugatedSteel008C
  (Container, with four hue-shifted orange/red/teal/yellow albedos) — baked to
  1024 px JPG albedo, OpenGL normal and 512 px PNG mask (R metallic, G occlusion,
  A smoothness). Emissive rift/pit, water and label maps remain generated.
- **User-exported arena models:** all 22 GLB models supplied for Riftyard New (14)
  and Riftyard Old (8) ship as decimated, normalized FBX prefabs under
  `Resources/Maps/Riftyard/Models/` (88,197 tris total, 1 m longest side, base at
  Z=0) with baked 1024/512 px PBR maps (`T_Model_<Name>_*`) and `M_Model_<Name>`
  Standard materials. `RiftyardProps.Build` places them at runtime as sector set
  pieces (Tram Station, Freight Dock, Scrapyard, Warehouse, Workshop, Power
  Station, Control/Guard Towers, Giant Magnet Crane, Loading Crane, freight
  containers, industrial ramp), corner landmarks (Checkpoint, Maintenance
  Platform, Metal Platform, Catwalk Bridge), pit landmarks (Rift Crystal,
  Compactor) and the Magnetic Crane rotor on the mast, rebuilds the four outer
  catwalk spans with 12 Elevated/Straight Catwalk modules, retires the replaced
  blockout dressing, and rasterizes each model's real triangles into the world
  grid (walkable low heightfield plus merged overhead boxes) so collision
  follows the rendered mesh rather than a bounding box. The original blockout
  prefab stays untouched as the collision/layout authoring source, and its
  readable meshes also supply convex prism hulls for the octagonal crane solids
  and diagonal rails.
- **Look:** 15 environment materials (including `M_DeckDark`) plus the 22 model
  materials, world-space box-projected UVs at fixed per-material tile sizes, a
  custom storm skybox with a layered cloud deck and a spiral cyan rift vortex to
  the north, three-band storm ambient light, exponential-squared fog, a cool
  shadow-casting sun plus blue sky fill, a red compactor glow under the pit and
  a cyan rift light over the catwalk wheel. The cyan rift and red pit emissions
  pulse at different rates and the water normal scrolls at runtime. The original
  flat colours remain as an automatic fallback if the baked assets or the
  built-in Standard pipeline are unavailable.
- **Sources and wiring:** `game/ArtSource/maps/` (`riftyard_blockout_build.py`,
  `riftyard_textures.py`, `riftyard_uv_export.py`, `riftyard_models.json`);
  `Scripts/Runtime/RiftyardProps.cs` (model placement and triangle-rasterized collision);
  `Editor/RiftyardArtSetup.cs` (menu **Chaos Doom → Riftyard Art → Configure
  Textures and Materials**).

### 13.4 Character Art

- Proportions: 6.5–7 heads tall; hands and weapons slightly oversized for readability.
- Faces: simple, expressive, 2D-style eyes or sculpted stylized features; no photoreal skin.
- Animation: snappy, exaggerated, 12–24 fps feel for combat; 30 fps for ultimates.
- Gear: chunky, readable, toy-like; no thin fragile details that alias on mobile.
- Skins: silhouette-safe; no skin can make a hero look like another role.

#### 13.4.1 Implemented hero asset — Rook (realistic base)

The first shipped hero asset deliberately goes further than the line above: Rook
is built on a **realistic human base mesh** with photoreal skin, and the
"toybox" reading comes from his armour instead of his anatomy. This is an
approved exception, and the direction every later hero should follow once the
match HUD is in place: real proportions up close, chunky gear for silhouette.

| Item | Value |
|---|---|
| Path | `game/Assets/_Project/Art/Characters/Rook/Rook.fbx` |
| Source | `game/ArtSource/work/rook_hero.blend` (full res, 250.2 k tris), `rook_game.blend` (shipped LOD) |
| Built with | MakeHuman / MPFB 2.0.18 → Blender 5.2 → FBX (Y-up, metre scale) |
| Height | 1.99 m body, 2.02 m including helmet crown; 0.89 × 2.02 × 0.93 m overall (arms bent, weapons held) |
| Mesh | 1 object, 85,113 tris in Unity (85,670 in Blender), 18 materials, single LOD |
| Renders | `game/ArtSource/renders/Rook_hero_3q.png`, `Rook_hero_front.png`, `Rook_closeup_head.png`, `Rook_closeup_shield.png`, `Rook_closeup_mallet_grip.png`, `Rook_closeup_mallet_head.png`, `Rook_clay_mallet_hand.png`, `Rook_clay_mallet_grip_back.png`, `Rook_clay_shield_hand.png`, `Rook_clay_shield_side.png`, `Rook_clay_full.png` (untextured clay views of the shipped LOD), `Rook_body_pose.png` |

Construction notes:

- **Body:** MPFB macros plus 52 character targets (heavy-set, 0.95 muscle),
  rigged with the default MakeHuman skeleton, posed out of the A-pose and baked,
  so the delivered mesh is in the stance the hero stands in. The body carries the
  dark undersuit; every other material is armour laid over it, so a gap between
  two plates always shows dark suit and reads as a real seam.
- **Pose and held weapons:** both arms are posed on the real MakeHuman rig
  before the body is baked — elbows bent, left forearm forward across the hip,
  right fist raised in front of the right flank. A gripped shaft runs along the
  **knuckle row**, not along the fingers, so each wrist is rolled until the
  knuckles face the handle (`roll_to`) and the fingers are first closed together
  (`adduct`, so all four curl in parallel planes instead of fanning like a rake).
  The fist is then **solved**, not guessed: the handle axis is the circle
  least-squares fitted to the inside of the four curled fingers (PIP, DIP and
  tip of each), and the curl is bisected until that circle is exactly the
  handle's radius, so the fingers wrap the shaft and the shaft sits in the palm
  (`grip_hand`). Fixed curl angles could never do this: the shaft always came
  out either floating outside the fingers or punching through the last two. The
  thumb is **not** turned about the finger axis: its hinge plane is rotated 90°
  from the fingers', so that motion swung it out of the palm like a peg. It is
  solved with three clamped CCD steps aimed at a point on the **far side of the
  handle** just past the index knuckle fold, across the wrapped fingers. The rig
  is removed after baking and its measured joints, palm normals and the solved
  handle axis through each closed fist are written to `rook_pose.json`, which
  the armour stage reads. The mallet haft therefore runs through the left fist
  with the head up by the shoulder, and the shield hangs from the right fist: a
  steel bar through the closed hand, bolted to the slab's inner face by a
  backing plate and two brackets. The earlier forearm straps belonged to a
  hanging arm with a horizontal strap axis, which the bent forearm could never
  enter. The palm normal of a vertical bar points straight out to the side, so
  the shield face is yawed 28° about the bar toward the front — edge-on to the
  front camera it read as a narrow plank.
- **Mallet grip and head:** the haft was 66 mm thick — a log no hand can close
  on — and that alone kept the fingers fanned around it; it is now a 32–36 mm
  haft with a leather grip (18 mm radius, ferrules at 20.5 mm) that the solved
  fist closes on. The head is lofted in the **haft's own frame** (long axis =
  world X projected square to the haft, cross-section = the haft frame): built
  along world X it stayed level while the 11°-leaning haft passed diagonally
  through it, and the haft ran 18 mm out of the top as a stub. The haft now
  stops inside the head, and the socket collar is coaxial with it, its top
  10 mm buried in the head. Round "end rings" on a rounded-square head only
  emerged as small raised ribs on each flat face and were dropped; the dark
  forged collars at the ends come from the head's material split, and the
  painted band is its own collar (recolouring loft faces by centre position
  turned every long side face orange, since their centres all sit on the head's
  axis).
- **Face:** eye centres are read from MakeHuman's helper groups, then rebuilt as
  sclera spheres with flush iris and pupil caps. Beard, moustache and brows are
  *tapered geometry shells* displaced along the head normals (`mask × thickness`)
  so the rim feathers into the skull instead of ending in a hard line. The brows
  are arched and tapered toward the temple, 2.4 mm thick, and sit on the brow
  ridge just above the eyes; the first pair was a straight 4.5 mm bar floating
  3 cm higher. The sideburn is held **in front of the ear** (y < −0.06 above the
  jaw): a beard mask that reached the temple wrapped a 12 mm inflated copy of the
  ear and read as a dark chunk bolted to the side of the head.
- **Helmet:** a shell of the *real* skull — the head surface above a slanted brow
  line, pushed 32 mm out along its normals and solidified. An ellipsoid cap built
  from nominal head radii left the forehead bulging 3–4 cm in front of the rim;
  fitting to the skull made that class of error impossible. The brim is gone:
  every version crossed the face at eyebrow height and read as a bar. The cut
  line is not straight: it sits at z 1.826 at the brow, arches **+70 mm over the
  ears** (the ear reaches z 1.885, and the old straight line cut through its top
  half, so the shell copied the upper ear and turned it into a crumpled lump at
  the temple) and drops to the nape at the back. The shell's cutoff is 0.30
  rather than 0.10, which drops the sliver faces that solidified into spikes
  around the ears, and it is decimated 0.50 before the solidify rather than
  0.35 — any harder and the reduced ear region grew spikes of its own.
- **Armour:** the cuirass, back plate, leather midriff, hip lames and thigh plates
  are shells boolean-cut from the body surface, so they follow the anatomy and can
  never be pierced by it. The breastplate is narrower than the ribcage on purpose:
  the dark suit shows on the flanks, which is what stops the torso reading as an
  orange jumpsuit. Two dark steel **trap plates** form a yoke over the shoulders:
  without them the whole band between the breastplate and the collar was bare dark
  suit and read as a hood, and painting the yoke orange instead merged it with the
  cuirass into one soft garment whose curved front edge looked like a sweatshirt
  neckline. The yoke stands 32 mm proud against the breastplate's 16 mm — at 18 mm
  the two surfaces dithered along their shared boundary into a ragged tooth line.
  The tassets are three front and two rear lames per hip, not one apron across
  both legs. The gorget and collar are hollow bands, in satin steel rather than
  polished: a mirror band this wide threw the key light back as a chrome smile
  under the chin.
- **Boots:** a lofted last sized from the measured foot bounds (world x
  0.167…0.279, y −0.238…0.061): 34 mm rubber sole, a rubber rand, a dark leather
  upper with a steel toe cap and heel counter, a raised heel block, and an ankle
  stack ordered by radius (greave rim 80 mm, steel cuff 73 mm, leather strap
  60 mm with a steel buckle on its outer face). The earlier pair was leather with
  an orange welt and an orange toe cap and read as trainers; a bare steel rand
  then caught the rim light as a glowing light bar around the sole.
- **Shield:** one 58 mm dark slab whose bevelled edge is the only frame, a warm
  hide face with two orange hazard bands, eight rivets, a steel boss with a spike,
  and a vertical steel handle bar with a backing plate and two brackets, held in
  the right fist. The whole assembly is built in one local frame about the grip
  (outward normal = palm normal yawed 28° toward the front) and rotated as a
  rigid body: rotating each plate on its own left the rim 7 cm out of line. Two
  dead ends are worth recording — an orange face disappeared into the orange
  armour, and any grey face on a surface this large and flat just mirrors the
  cyan rim light and reads as blue steel.
- **Tassets and legs — fitted to the mesh, not to guessed landmarks:** every
  limb landmark used to be a number read off an earlier pose. They had drifted:
  the shin axis was written as x 0.135 at the knee and 0.155 at the ankle while
  the posed leg actually runs 0.167 → 0.220, so the greaves, boot cuffs and straps
  hung up to 6.5 cm inboard of the leg and the boot last beneath them started
  outside the greave. The build now **ray-casts the posed body at start-up** and
  fits the armour to what it finds: 16 horizontal slices per leg give the centre,
  width and depth at every greave section, and four rings per arm give the
  shoulder, elbow and wrist. Sleeves, elbow rings, bracers, cuffs and bracer ribs
  follow the posed bent upper-arm and forearm axes (the bracer rib's "outside" is
  rebuilt from the forearm axis, because on a forearm held forward +X is no
  longer the outside).
  The cuisse is a body-cut shell wide enough to wrap the outer thigh (at 0.200
  wide its cutter clipped the outer 2.5 cm and left a bare strip of suit); the
  tassets are three front and two rear lames per hip that stop 2 cm short of the
  centre line; the greave is two lames lofted through the measured calf rather
  than cones, with a dark seam band where they overlap — non-overlapping lames
  left the band floating on bare shin as a bright shard; and the poleyn is a
  body-cut plate standing 36 mm proud, the most proud piece on the leg, because a
  half-ellipsoid parked in front of the knee floated 7 cm off the sides of the
  shin as a grey pebble. A body-cut plate grows radially from a hint point, and
  that hint was the torso axis for every plate; for a thigh it pointed sideways
  and tore the rim, so each limb plate now passes its own axis.
  Fitting the greave exactly to the calf also showed the opposite failure — at a
  16 mm standoff it read as a sock — so it carries 16–24 mm of standoff and
  chamfered rims.
- **Arms:** a taper-lofted bracer from elbow to wrist sized from the measured
  forearm radii, an elbow ring, a wrist cuff and a rib aligned to the forearm
  axis (a vertical strip on a forearm that leans 19° pokes out at both ends).
- **Mallet:** a 32 cm forged sledge head (lofted superellipse, flat striking
  faces, forged end collars) in steel with one narrow painted band, a socket
  collar, a 32–36 mm haft with a leather grip (18 mm radius) capped by two steel
  ferrules and a pommel, carried upright in the closed left fist — the haft axis
  is the solved grip axis of the pose, the head sits up by the shoulder. A plain
  box read as a suitcase, a plain cylinder as a barrel, and a wide dark centre
  band made it read as a suitcase again; the painted band is its own collar
  between the dark end collars.
- **Jetpack:** twin tanks on a back plate with steel caps, nozzles and emissive
  thruster rings.
- **LOD policy:** the full-resolution hero is 250.2 k tris and is what the renders
  and any future cinematic use. The shipped mesh is decimated *per part before
  merging* — collapse decimation of the merged multi-island mesh welds vertices
  between islands and z-fights between materials, which reads as camo blotches.
  The body is split at the collar and decimated unevenly (head 0.235, armour-
  covered torso 0.12); the helmet takes 0.20, the beard and moustache 0.15, other
  armour 0.27, and parts under 900 faces are left intact because a hard ratio
  shreds thin rings into slats. Splitting the body for the LOD copies the mesh,
  and the material slots must be copied with it: clearing and rebuilding the slot
  list rewrites every polygon's material index to 0, which shipped a head painted
  in the suit colour. Result: 85.7 k tris in Blender, 85.1 k after import, inside
  the 90 k hero budget.
- **Known follow-ups:** 18 separate materials means 18 draw calls per hero — the
  next art task is a 2–3 atlas bake. There is no gameplay rig yet (the mesh is
  baked in its held-weapon stance, with no skeleton exported), the fingers are
  curled by bone rotation rather than sculpted around the grip so the knuckles
  are soft at close range, and the face reads stylised rather than photoreal at
  extreme close range, which is a sculpting job and not a procedural one.

#### 13.4.2 Prototype Rook rig — in-game hero model

The prototype folder's `Heroes/Rook.glb` (orange exo-armour, exposed head) is
now the rigged, animated Rook that appears in matches, replacing the generic
humanoid dummy for `hero.rook` only.

| Item | Value |
|---|---|
| Source | `..\Prototype Images for Chaos Doom\Heroes\Rook.glb` (read-only reference; single mesh, 50,000 tris, 1 material, three packed 4096 PBR maps) |
| Rigged FBX | `game/Assets/_Project/Art/Characters/Rook/Rook_Rigged.fbx` (1.8 m rest height, 24 deform bones) |
| Blender source | `game/ArtSource/work/Rook_Rigged.blend` |
| Build scripts | `game/ArtSource/scripts/rook_rig.py`, `game/ArtSource/scripts/rook_textures.py` |
| Unity import | `game/Assets/_Project/Editor/RookPipeline.cs` → `Resources/Characters/Rook_Rigged.prefab` |
| Material | `Art/Characters/Rook/Materials/Rook_Armor.mat` (Standard; 2048 base, normal, metallic/smoothness) |

Construction notes:

- **Mesh cleanup:** the AI-generated GLB arrives with every seam split (40,855
  verts, 2,057 loose parts, 28,024 boundary edges). Welding at 1e-5 yields one
  closed 24,980-vert / 50,000-tri mesh with the single UV map and material
  intact; this is what makes bone-heat binding possible.
- **Skeleton:** 24 deform bones reusing the Quaternius `Human_Base` names so the
  existing `HumanAnimator.controller` drives Rook unchanged — root, pelvis,
  spine_01..03, neck_01, Head, clavicle/upperarm/lowerarm/hand and
  thigh/calf/foot/ball/ball_leaf for `_l`/`_r`. Unity's auto-mapper lands all
  22 humanoid slots, including optional Chest, UpperChest and Toes. Fingers are
  not present; the prototype gloves are static A-pose hands that ride the hand
  bones.
- **Skinning:** Blender bone-heat automatic weights, limited to 4 influences
  per vertex and normalised, zero unweighted vertices. Armour plates bend at
  the joints without the rigid-piece detaching seen with envelope weights.
  The armature and mesh are rotated 180° about Z and scaled to 1.80 m before
  FBX export so Unity sees the same facing as `Human_Base`.
- **Textures:** the GLB's 4096 maps are downsampled to 2048. Base colour becomes
  `T_Rook_BaseColor.jpg`; the normal map stays OpenGL +Y as
  `T_Rook_Normal.png`; the glTF metallic-roughness map (G roughness, B metallic)
  is repacked to Unity Standard as `T_Rook_MetallicSmoothness.png` (R metallic,
  G occlusion = 1, A smoothness = 1 − roughness). The source has almost no
  metalness (max 0.13) and high roughness (~0.84), so the Standard material
  relies on the normal map and the painted base colour for its read.
- **Animation and grip:** the prefab uses the shared `HumanAnimator.controller`
  and `CombatantHuman` timings. Rook's wider glove needed its own right-hand
  grip solved against the `Pistol_Idle_Loop` aim pose: position `(0, 0.13,
  0.02)` (from wrist toward the palm), Euler `(352.73, 177.21, 285.24)` (the
  `gripRig` prefab field, `HeroGripRig.Rook`), which puts the shared weapon
  convention (muzzle −X, top rail +Z) in the palm, muzzle along character
  forward and top rail up. Team tint and the swap/raise dip flow through the
  same `CombatantHuman` code.
- **Known follow-ups:** static open/relaxed glove pose (no finger bones yet),
  single LOD, and the hammer/shield prototypes in the folder are not rigged or
  socketed. Kestrel, Wisp and Lumen have their own rigs (13.4.4–13.4.6); the
  four Team B heroes still use the shared dummy.

#### 13.4.3 Prototype hero weapons - all 12 primaries

The prototype folder's `Weapons/*.glb` set now supplies every catalog primary.
The VK-7 Chatter replaced the earlier 3-part placeholder FBX, the Lobber has
its own compact one-handed launcher pistol (even though the design bible
illustrates a break-action drum launcher), and the other ten primaries each
replaced the VK-7 stand-in with their own authored prototype mesh, material and
prefab. All twelve ship at real-world size on the shared held-weapon stack.

| Weapon | Source GLB | FBX / prefab suffix | Size X × Y × Z (m) | Tris | Material (Standard) |
|---|---|---|---|---|---|
| VK-7 Chatter | `VK-7 Chatter.glb` | `VK7_Chatter` | 0.82 × 0.077 × 0.299 | 50,000 | `VK7_Armor.mat` (1024 maps) |
| Lobber | `Lobber.glb` | `Lobber` | 0.36 × 0.073 × 0.264 | 50,000 | `Lobber_Armor.mat` (1024 maps) |
| Pocket Storm | `Pocket Storm.glb` | `Pocket_Storm` | 0.58 × 0.053 × 0.189 | 50,000 | `PocketStorm_Armor.mat` (512 maps) |
| Double Trouble | `Double Trouble.glb` | `Double_Trouble` | 0.72 × 0.324 × 0.392 | 49,532 | `DoubleTrouble_Armor.mat` (512 maps) |
| Longlook | `Longlook.glb` | `Longlook` | 1.12 × 0.101 × 0.256 | 49,880 | `Longlook_Armor.mat` (512 maps) |
| Naildriver | `NailDriver.glb` | `Naildriver` | 1.05 × 0.259 × 0.371 | 50,000 | `Naildriver_Armor.mat` (512 maps) |
| Whisper | `Whisper.glb` | `Whisper` | 1.20 × 0.093 × 0.251 | 50,004 | `Whisper_Armor.mat` (512 maps) |
| Pulsebow | `Pulsebow.glb` | `Pulsebow` | 0.306 × 0.062 × 0.920 | 50,000 | `Pulsebow_Armor.mat` (512 maps) |
| Ricochet | `Ricochet.glb` | `Ricochet` | 0.48 × 0.125 × 0.229 | 49,874 | `Ricochet_Armor.mat` (512 maps) |
| Needler | `Needler.glb` | `Needler` | 0.82 × 0.109 × 0.232 | 49,988 | `Needler_Armor.mat` (512 maps) |
| Arc Coil | `Arc Coil.glb` | `Arc_Coil` | 1.00 × 0.231 × 0.384 | 49,874 | `ArcCoil_Armor.mat` (512 maps) |
| Boomtube | `Boomtube.glb` | `Boomtube` | 1.05 × 0.241 × 0.434 | 49,874 | `Boomtube_Armor.mat` (512 maps) |

Every row reads from `..\Prototype Images for Chaos Doom\Weapons\`, exports to
`game/Assets/_Project/Art/Weapons/<Suffix>/<Suffix>.fbx`, builds
`Art/Weapons/<Suffix>/Materials/<Material>` and saves
`Resources/Weapons/<Suffix>.prefab`. Build scripts:
`game/ArtSource/scripts/weapon_export.py` + `weapon_textures.py` and
`game/Assets/_Project/Editor/WeaponPipeline.cs` (`BuildWeapons`).

Construction notes:

- **Axes:** most prototypes import upright in Blender (+Z up) with the muzzle
  at −X. Three do not: Arc Coil and Ricochet are modelled pointing along −Y
  (the gold rotor face and the purple triple barrels) and get a −90° Z
  pre-rotation, while the Pulsebow is a vertical bow whose limbs bulge toward
  +X (arrow travel) and gets a 180° Z pre-rotation. `weapon_export.py` then
  turns every mesh 180° about Z before export because Unity's FBX import flips
  X, so Unity lands muzzle −X, top rail +Z, thickness Y, with the pistol-grip
  palm point at the prefab origin - matching `CombatantHuman.ComputeMuzzle` and
  the procedural sidearm. The Pulsebow keeps its vertical stance after import
  (grip at mid-height on the origin, 0.92 m along Z, string behind the palm at
  +X, limbs forward at −X); the engine still places its muzzle at −X.
- **Meshes and materials:** each source is one ~50,000-triangle mesh (see
  table) with one material and three packed 4096 maps. The FBX carries no
  textures; `weapon_textures.py` bakes 1024 px base/normal/metallic-smoothness
  maps for VK-7 Chatter and Lobber and 512 px maps for the other ten
  primaries (R metallic, G occlusion = 1, B = 0, A = 1 − roughness), which
  keeps the WebGL data archive under GitHub Pages' 100 MB per-file limit.
  `WeaponPipeline.BuildWeapons` configures the importers to the matching
  max size, enables Unity Medium mesh compression on the FBX models, builds
  the twelve Standard materials, remaps the FBX material by name, deletes the
  legacy placeholder FBX and saves each prefab with one `Model` child and one
  renderer.
- **Grips:** all twelve prefabs mount at unit scale through the shared grip
  solved against `Pistol_Idle_Loop` so muzzle and top rail match the
  character's forward/up. `Human_Base`: position `(0.005, 0, -0.09)`, Euler
  `(284.1, 159, 114)`. Rook: position `(0, 0.13, 0.02)`, Euler `(352.73,
  177.21, 285.24)`. Kestrel: position `(0, 0.13, 0.02)`, Euler `(347.61,
  210.17, 282.00)`. Wisp: position `(0, 0.13, 0.02)`, Euler `(346.88, 246.48,
  274.90)`. Lumen: position `(0, 0.13, 0.02)`, Euler `(343.72, 254.53, 282.40)`.
  Each hero prefab selects its frame through
  `CombatantHuman.gripRig` (`HeroGripRig.Human` / `Rook` / `Kestrel` / `Wisp` /
  `Lumen`), and `WeaponGripProfiles` resolves each catalog id to its own
  prefab. The M1 Tap sidearm remains procedural.
  `WeaponPipeline.RenderPreviewSheet` renders all twelve weapons standalone
  (12 cells) plus mounted cells across Rook and Human_Base (14 cells, covering
  every primary) and warns if a grip stops aiming forward.
- **Loadouts and known follow-ups:** `HeroLoadoutFactory.DefaultWeaponId` gives
  the Lobber to Supports (Lumen, Oasis), the Pocket Storm to Assassins, the
  Longlook to Marksmen and the VK-7 to Tanks/Fighters. Lobber bombs and
  Boomtube rockets now fire as ballistic projectiles with full splash resolution
  (see `docs/02_Combat_Weapons.md` section 10); the prototype primaries inherit
  the shared Pistol idle/shoot/reload clips, and the sidearm has no authored
  mesh yet.

#### 13.4.4 Prototype Kestrel rig — in-game hero model

The prototype folder's `Heroes/Kestrel.glb` (red-jacketed fighter with goggles
and folded mechanical jet wings) is rigged to the same Humanoid stack and now
replaces the generic dummy for `hero.kestrel`, the second rigged hero model in
matches.

| Item | Value |
|---|---|
| Source | `..\Prototype Images for Chaos Doom\Heroes\Kestrel.glb` (read-only reference; single connected 49,990-tri mesh, 1 material, three packed 4096 PBR maps) |
| Rigged FBX | `game/Assets/_Project/Art/Characters/Kestrel/Kestrel_Rigged.fbx` (24,911 verts, 24 deform bones) |
| Blender source | `game/ArtSource/work/Kestrel_Rigged.blend` |
| Build scripts | `game/ArtSource/scripts/kestrel_rig.py`, `game/ArtSource/scripts/kestrel_textures.py` |
| Unity import | `game/Assets/_Project/Editor/KestrelPipeline.cs` → `Resources/Characters/Kestrel_Rigged.prefab` |
| Material | `Art/Characters/Kestrel/Materials/Kestrel_Armor.mat` (Standard; 2048 `T_Kestrel_*` base/normal/metallic-smoothness) |
| Preview sheet | `game/artifacts/kestrel-preview/` (gitignored; 11 poses) |

Construction notes:

- **Mesh cleanup:** the GLB arrives split along UV seams (40,918 verts) but is
  one connected component; welding at 1e-5 yields a closed 24,911-vert /
  49,990-tri mesh with its UV map and material intact.
- **Skeleton:** the same 24 deform bones and `Human_Base` names as Rook
  (`root` non-deforming, pelvis, spine_01..03, neck_01, Head,
  clavicle/upperarm/lowerarm/hand and thigh/calf/foot/ball/ball_leaf for
  `_l`/`_r`). Joint centres were fitted to Kestrel's own proportions from
  orthographic renders and vertex slices: shorter torso, narrower shoulders and
  a wider A-pose stance than Rook. Unity's auto-mapper fills all 22 humanoid
  slots; the folded jet wings bind mostly to `spine_03`/`clavicle`/`upperarm`
  through bone-heat weights and stay folded through the aim and melee clips.
- **Skinning:** Blender bone-heat automatic weights after pinning the 3,620
  wing vertices (`y > 0.042`, `|x| > 0.10`, `z > 0.66` in prototype space)
  rigidly to `spine_03`, limited to 4 influences and normalised with zero
  unweighted vertices. The mesh is rotated 180° about Z and scaled to 1.80 m
  before FBX export, matching Rook and `Human_Base`.
- **Textures:** `kestrel_textures.py` downsamples the packed 4096 maps to 2048
  and repacks them exactly like Rook: `T_Kestrel_BaseColor.jpg`,
  `T_Kestrel_Normal.png` (OpenGL +Y) and `T_Kestrel_MetallicSmoothness.png`
  (R metallic, G occlusion = 1, A smoothness = 1 − roughness).
- **Animation and grip:** shared `HumanAnimator.controller` and
  `CombatantHuman` timings. Kestrel's hand bone frame differs from both
  `Human_Base` and Rook, so `WeaponGripProfiles` gained a `HeroGripRig` enum
  and her own solved profile: position `(0, 0.13, 0.02)`, Euler `(347.61,
  210.17, 282.00)`, verified to put the shared weapon convention (muzzle −X,
  top rail +Z) at `dotFwd = 1.00`, `dotUp = 1.00` in `Pistol_Idle_Loop`.
  `MatchBootstrap` spawns `Kestrel_Rigged.prefab` for `hero.kestrel` (with the
  same fallback to `Human_Base` if the prefab is missing).
- **Known follow-ups:** static glove hands (no finger bones), single LOD, and
  the prototype shotguns in `Hero_Weapons/` not yet rigged or socketed.

#### 13.4.5 Prototype Wisp rig — in-game hero model

The prototype folder's `Heroes/Wisp.glb` (purple-and-black hoodie, cargo pants,
trailing scarf) is rigged to the same Humanoid stack and now replaces the
generic dummy for `hero.wisp`, the third rigged hero model in matches.

| Item | Value |
|---|---|
| Source | `..\Prototype Images for Chaos Doom\Heroes\Wisp.glb` (read-only reference; single connected 50,004-tri mesh, 1 material, three packed 4096 PBR maps) |
| Rigged FBX | `game/Assets/_Project/Art/Characters/Wisp/Wisp_Rigged.fbx` (24,928 verts, 24 deform bones) |
| Blender source | `game/ArtSource/work/Wisp_Rigged.blend` |
| Build scripts | `game/ArtSource/scripts/wisp_rig.py`, `game/ArtSource/scripts/wisp_textures.py` |
| Unity import | `game/Assets/_Project/Editor/WispPipeline.cs` → `Resources/Characters/Wisp_Rigged.prefab` |
| Material | `Art/Characters/Wisp/Materials/Wisp_Armor.mat` (Standard; 2048 `T_Wisp_*` base/normal/metallic-smoothness) |
| Preview sheet | `game/artifacts/wisp-preview/` (gitignored; 11 poses) |

Construction notes:

- **Mesh cleanup:** the GLB arrives split along UV seams but is one connected
  component; welding at 1e-5 yields a closed 24,928-vert / 50,004-tri mesh
  with its UV map and material intact.
- **Skeleton:** the same 24 deform bones and `Human_Base` names as Rook and
  Kestrel. Joint centres were fitted to Wisp's own proportions from
  orthographic renders and vertex slices: slimmer 1.68 m frame, asymmetric
  A-pose (the right sleeve sits wider than the left) and a wide stance with the
  left foot further in. Unity's auto-mapper fills all 22 humanoid slots.
- **Skinning:** Blender bone-heat automatic weights after pinning the 1,623
  trailing-scarf vertices (`y > 0.086`, `z > 0.70` in prototype space) rigidly
  to `spine_03`, limited to 4 influences and normalised with zero unweighted
  vertices. The mesh is rotated 180° about Z and scaled to 1.80 m before FBX
  export, matching Rook, Kestrel and `Human_Base`.
- **Textures:** `wisp_textures.py` downsamples the packed 4096 maps to 2048 and
  repacks them exactly like Rook and Kestrel: `T_Wisp_BaseColor.jpg`,
  `T_Wisp_Normal.png` (OpenGL +Y) and `T_Wisp_MetallicSmoothness.png`
  (R metallic, G occlusion = 1, A smoothness = 1 − roughness).
- **Animation and grip:** shared `HumanAnimator.controller` and
  `CombatantHuman` timings. Wisp's hand bone frame differs from all three
  earlier rigs, so `WeaponGripProfiles` gained `HeroGripRig.Wisp` and her own
  solved profile: position `(0, 0.13, 0.02)`, Euler `(346.88, 246.48, 274.90)`,
  verified to put the shared weapon convention (muzzle −X, top rail +Z) at
  `dotFwd = 1.00`, `dotUp = 1.00` in `Pistol_Idle_Loop`. `MatchBootstrap`
  spawns `Wisp_Rigged.prefab` for `hero.wisp` (with the same fallback to
  `Human_Base` if the prefab is missing).
- **Known follow-ups:** static relaxed hands (no finger bones), single LOD,
  and the twin rift daggers are not yet separate meshes.

#### 13.4.6 Prototype Lumen rig — in-game hero model

The prototype folder's `Heroes/Lumen.glb` (teal-and-gold ceremonial coat, dark
trousers and boots, twin brass shoulder lanterns) is rigged to the same
Humanoid stack and replaces the generic dummy for `hero.lumen`, the fourth
rigged hero model in matches. With her all four Team A launch heroes have their
own prototype rigs; the four Team B heroes remain on `Human_Base`.

| Item | Value |
|---|---|
| Source | `..\Prototype Images for Chaos Doom\Heroes\Lumen.glb` (read-only reference; single connected 49,986-tri mesh, 1 material, three packed 4096 PBR maps) |
| Rigged FBX | `game/Assets/_Project/Art/Characters/Lumen/Lumen_Rigged.fbx` (24,977 verts, 24 deform bones) |
| Blender source | `game/ArtSource/work/Lumen_Rigged.blend` |
| Build scripts | `game/ArtSource/scripts/lumen_rig.py`, `game/ArtSource/scripts/lumen_textures.py` |
| Unity import | `game/Assets/_Project/Editor/LumenPipeline.cs` → `Resources/Characters/Lumen_Rigged.prefab` |
| Material | `Art/Characters/Lumen/Materials/Lumen_Armor.mat` (Standard; 2048 `T_Lumen_*` base/normal/metallic-smoothness) |
| Preview sheet | `game/artifacts/lumen-preview/` (gitignored; 11 poses) |

Construction notes:

- **Mesh cleanup:** the GLB arrives split along UV seams (35,242 verts) but is
  one connected component; welding at 1e-5 yields a closed 24,977-vert /
  49,986-tri mesh with its UV map and material intact.
- **Skeleton:** the same 24 deform bones and `Human_Base` names as Rook,
  Kestrel and Wisp (`root` non-deforming, pelvis, spine_01..03, neck_01, Head,
  clavicle/upperarm/lowerarm/hand and thigh/calf/foot/ball/ball_leaf for
  `_l`/`_r`). Joint centres were fitted to Lumen's own 1.70 m proportions from
  orthographic renders and vertex slices: symmetric A-pose, narrower shoulders
  and a straight-legged stance. Unity's auto-mapper fills all 22 humanoid slots.
- **Skinning:** Blender bone-heat automatic weights with two pinned accessory
  regions, limited to 4 influences and normalised with zero unweighted
  vertices. The flared coat skirt (293 UV islands wholly below the belt, z
  0.395–0.735 in prototype space; 6,040 vertices) is pinned rigidly to
  `pelvis` so thigh motion cannot split or stretch it. The twin-lantern pack
  behind the shoulders (`y > 0.080`, `z > 0.640`; 2,947 vertices) is pinned
  rigidly to `spine_03` so arm and head motion cannot drag it. The mesh is
  rotated 180° about Z and scaled to 1.80 m before FBX export, matching the
  earlier rigs and `Human_Base`.
- **Textures:** `lumen_textures.py` downsamples the packed 4096 maps to 2048
  and repacks them exactly like Rook, Kestrel and Wisp:
  `T_Lumen_BaseColor.jpg`, `T_Lumen_Normal.png` (OpenGL +Y) and
  `T_Lumen_MetallicSmoothness.png` (R metallic, G occlusion = 1, A smoothness =
  1 − roughness).
- **Animation and grip:** shared `HumanAnimator.controller` and
  `CombatantHuman` timings. Lumen's hand bone frame differs from the four
  earlier rigs, so `WeaponGripProfiles` gained `HeroGripRig.Lumen` and her own
  solved profile: position `(0, 0.13, 0.02)`, Euler
  `(343.72, 254.53, 282.40)`, verified to put the shared weapon convention
  (muzzle −X, top rail +Z) at `dotFwd = 1.00`, `dotUp = 1.00` in
  `Pistol_Idle_Loop`. `MatchBootstrap` spawns `Lumen_Rigged.prefab` for
  `hero.lumen` (with the same fallback to `Human_Base` if the prefab is
  missing).
- **Known follow-ups:** static relaxed hands (no finger bones), single LOD,
  and the coat skirt is pinned rigidly rather than cloth-simulated or given
  dedicated skirt bones, so extreme leg raises can clip through the hem.


### 13.5 Environment Art

- Modular kits: 4–6 wall/floor/roof pieces per theme.
- Verticality is visual: towers, cables, catwalks, balloons, cliffs.
- Hazard language: amber/red emissive + moving parts + sound.
- Team-color lights at spawns and objectives.
- Background: painted skybox + 1–2 parallax layers; no heavy volumetrics on low-end.
- Destruction: pre-fractured chunks with vertex-color dust.

### 13.6 VFX

- Ability VFX are color-coded by role:
  - Tank: amber/white
  - Fighter: orange/red
  - Assassin: violet/magenta
  - Support: mint/gold
  - Marksman: cyan/blue
- Ultimate VFX are large, unique, and audible; they must be visible from 30 m.
- VFX budget: 20 particle systems on low-end, 40 on high-end; max 2 transparent overdraw layers.
- No full-screen flashes except accessibility-safe, capped at 0.1 s.
- Hit effects: short, bright, pooled; no persistent smoke.

### 13.7 UI Art

- "Rift Network broadcast" aesthetic: chunky panels, angled cuts, scanline accents, sticker-like labels.
- Typography: a bold geometric display face for headers, a highly legible humanist sans for body. Avoid thin weights.
- Buttons: high contrast, 3 states (normal/pressed/disabled), clear icon + label.
- Rarity: color + shape + label, not color alone.
- Icons: thick strokes, 2 px minimum at 1×; tested at 24 px.

**Implemented demo front-end (v0.2).** `MainMenuBootstrap` draws the front-end in the
same 720-unit-tall landscape logical space as the HUD as a game-lobby page: full-bleed
prototype key art on the right blended into a dark left rail scrim, a top HUD
(logo/strapline, version + graphics readout, profile plate with avatar / RECRUIT /
LV 1 / XP bar, hotspot-or-offline status pill, gear shortcut to Graphics), a left rail
with the selected-hero plate (arrow buttons, role, health/speed/difficulty), the
MATCH SETUP strip (TDM 4v4, FFA 16P, TIME cycling 2 / 5 / 10 minutes), a large glossy
amber **PLAY** button with pulsing glow and play/chevron icons, icon tiles for
CONTROLS (desktop and touch reference), GRAPHICS (Low / Medium / High) and HOTSPOT LAN,
plus desktop QUIT, and a compact lower-right Match Briefing card over the key art.
Controls use glossy amber/cyan/cream surfaces on dark slate translucent panels matching
the in-match HUD palette, with icons baked as white SDF textures and tinted per state.
During a match, **Esc** or the HUD **MENU** button opens a pause overlay (Resume,
Restart Match, Main Menu), and the result screen offers Rematch / Main Menu. Returning
to the menu destroys the match root so all match-spawned objects are cleaned up.

**Implemented demo in-match HUD (v0.3).** The match screen drops the old top-left
scoring/status panel and always-on scoreboard. It keeps a glossy top-left **MENU**
pill and a top-right **SCORE** pill (amber normally, cyan **CLOSE** while open;
**H** on desktop toggles too) that reveals the score sheet with rank/team, hero,
kills, deaths and damage, highlighting the local player. Centre bottom holds the
player readout: a transparent, floating live 3D preview of the held weapon rendered
to a RenderTexture by an isolated preview camera/layer (no panel behind it),
captioned with slot, weapon name, ammo and reload/swap state, above a rounded
HEALTH bar and FUEL bar with numeric values drawn inside each bar. Health
colour shifts from green through
amber to red with a low-health pulse; fuel is cyan. The sheet closes on pause or
match end. On touch layouts the centre-bottom column stays clear of the main
clusters (MELEE sits left of centre on 18:9+ phones, SWAP moves to the
bottom-right corner on 16:9), and the desktop control-hint line is removed so
nothing overlaps the bars. Banners, respawn timer, crosshair/hitmarker and
Flash blind overlay remain.

The whole game is landscape only. The front-end, pause overlay, touch controls and
result screen all adapt to the logical viewport; portrait viewports show a rotate
prompt (WebGL template overlay and in-game touch HUD).

**Graphics prefs are performance/quality presets only.** Players pick Low, Medium or
High; the choice is stored in local `PlayerPrefs` and only changes visual cost
(shadows, shadow distance/cascades, anti-aliasing, texture mip limit, LOD bias, pixel
light count, anisotropic filtering, reflection probes, frame target). Every player
sees the same arena, heroes, weapons and animations. There are no mod hooks, no
user-replaceable art packs and no runtime loading of visuals from user folders or
StreamingAssets. Network/headless launch switches bypass the menu and start a match
directly.

### 13.8 Audio Direction

**Implemented demo bank (v0.2).** `game/Assets/_Project/Resources/Audio/` holds 32
curated clips generated by `tools/audio/generate_earshot_pack.py` from Earshot
(MIT DSP code over a CC0/public-domain catalogue; free for commercial use with
no attribution required): 29 mono 44.1 kHz WAV one-shots — explosion, flash-bang,
throw whoosh, melee swing / heavy, air slam, pickup, hit tick, per-family weapon
shots (rifle, shotgun, sniper, launcher, energy), reload, swap, jump, land, two
alternating metal footsteps, shield-burst ability, victory fanfare, defeat
descend, and hover / click / back / toggle / open / success / error UI blips — plus
three seamless OGG Vorbis loops (12 s jetpack `fire/large`, 20 s stereo
`factory/workshop` arena ambience, 22.86 s stereo electric-piano `bed/warm` menu
music). `ProceduralSfx` is a persistent `DontDestroyOnLoad` singleton (it adds
the `AudioListener` if the scene has none) that loads clips by name and keeps
the original synthesized cues as a fallback when a resource is absent (the
flash-bang ear-ring cue is intentionally synthesized: Earshot has no tinnitus
design);
`AudioImportSettings.cs` imports the loops as Vorbis `CompressedInMemory` and
one-shots as Vorbis `DecompressOnLoad` at 44.1 kHz (total bank ~2.6 MB on disk).

- Music and beds: menu music fades out on PLAY and back in when a match returns
  to the menu; arena ambience and the jetpack thrust loop fade on start, pause,
  result and exit.
- Combat: weapon shots are mapped by family (VK-7 / Pocket Storm / Naildriver /
  M1 Tap → rifle, Double Trouble → shotgun, Longlook / Whisper → sniper,
  Pulsebow / Ricochet / Needler / Arc Coil → energy, Boomtube / Lobber →
  launcher) and attenuated by camera distance; reload and swap trigger on state
  transitions, jump/land/footsteps follow the local combatant, ability casts play
  positionally (ultimates louder), and victory/defeat stingers fire once when
  the match ends.
- UI: the menu and pause/result overlays play hover (on pointer change), click,
  back, toggle, open and error cues (invalid LAN JOIN buzzes).

**Target (v1.0):**

- Adaptive music: menu lo-fi broadcast, match percussion layered by score difference, final 30 seconds intensifies.
- Weapon audio: distinct per family; suppressed vs. unsuppressed variants for skins (cosmetic only).
- Ability audio: unique cue for each ultimate; enemy ultimates are louder and directionally mixed.
- Physics audio: ragdoll thuds, crate breaks, barrel chains, whooshes.
- Voice: short, punchy announcer; hero VO in matches limited to intros, ultimates, and a few callouts.
- Accessibility: mono audio option, separate SFX/music/voice sliders, visual cues for important sounds.

### 13.9 Performance Art Budgets

| Asset | Low-end | High-end |
|---|---|---|
| Hero triangles | 12k | 25k |
| Weapon triangles | 3k | 6k |
| Map visible triangles | 90k | 250k |
| Texture size | 512–1024 | 1024–2048 |
| Materials per hero | 2 | 4 |
| Draw calls | 120 | 250 |
| Particle systems | 20 | 40 |
| Real-time lights | 1 directional | 2–4 |
| Shadow casters | 0–1 | 4 |
| Ragdolls | 3 | 6 |

- Use ASTC compression, mipmaps, texture atlases.
- LODs for heroes at 15/30/50 m; low-end may use 2 LODs.
- GPU instancing for props and debris.
- No 4K textures on mobile.

---

# PART V — SOCIAL SYSTEMS

## 14. Friends System

### 14.1 Features

- Add by **Player ID**, recent players, QR code, or invite link.
- Cross-platform friends via PlayFab account linking.
- Presence: online, in lobby, in match, offline.
- Invite to party, join lobby, spectate (if enabled), message.
- Friend limit: **200**.
- Block list: **100**.
- Nicknames: local only, client-side.

### 14.2 Rules

- Friend requests require acceptance; no auto-add.
- Recent players list expires after 30 days.
- No friend request from a blocked player.
- Under-13 accounts cannot use social features; they can play with bots and curated co-op only.
- Reporting a friend removes them and blocks future requests.

---

## 15. Guilds / Clans

### 15.1 Structure

| Parameter | Value |
|---|---|
| Guild size | 50 |
| Creation cost | 500 Sparks or free at level 10 |
| Roles | Leader, Officer, Member |
| Guild level | 1–20 |
| Weekly quests | 3 |
| Guild currency | Guild Points (not spendable on power) |
| Guild hall | Cosmetic lobby with banner, trophy shelf, practice targets |
| Name change | 300 Prisms, moderated |

### 15.2 Guild Progression

- Guild XP from member matches, quests, and events.
- Guild level unlocks cosmetics, banner patterns, and hall decorations.
- No guild level grants combat stats.
- Weekly guild leaderboard by points; top guilds get cosmetic trophies.

### 15.3 Guild Quests

| Quest | Requirement | Reward |
|---|---|---|
| United Front | Members win 30 matches | 1,000 Sparks + 5 Rift Tokens |
| Chaos Contenders | Members play 50 Chaos matches | 800 Sparks + 4 Rift Tokens |
| Flag Bearers | Members capture 15 flags | 900 Sparks + 4 Rift Tokens |

### 15.4 Guild Permissions

- Leader: invite, kick, promote, edit banner, start guild events, disband.
- Officer: invite, kick members below officer, moderate chat.
- Member: chat, contribute, view.
- Inactive leader: auto-transfer after 30 days to the highest-contributing officer.

### 15.5 Moderation

- Guild names and tags filtered.
- Guild chat reportable; officers can mute.
- No guild trading or gifting at launch (fraud risk).
- Guild invites rate-limited to prevent spam.

---

## 16. Party System

- Party size: **5** (matches are 4v4; 5th player spectates or waits).
- Leader controls mode, region, and queue.
- Members can ready/unready; leader cannot queue until all ready.
- Party chat and voice toggle.
- Invite via friends list, recent players, or link.
- Party persists through matches and app backgrounding (up to 5 minutes).
- Party members can be in different platforms; cross-play is on by default.
- If a party member disconnects, the party waits 90 seconds.
- Party MMR uses the highest member's MMR with a penalty for wide skill gaps.

---

## 17. Voice Chat

### 17.1 Technology

- **Vivox** for cross-platform, low-latency, 3D positional voice.
- Channels: party, team, guild (opt-in), spectator (disabled).
- Push-to-talk default on mobile; open mic optional.
- Voice activation threshold adjustable.

### 17.2 Rules

- Voice is **opt-in**; never auto-join public team voice.
- Under-13 accounts: voice disabled.
- Mute individual players, mute all, or leave channel.
- Voice indicators show who is speaking.
- Report voice with a 30-second buffer (privacy-disclosed).
- Moderation: automated toxicity detection on reported clips; human review for bans.
- No voice recording without consent; clips stored 7 days for reports only.
- Data retention and privacy policy in settings.

### 17.3 Fallback

- Text chat with quick phrases and pings.
- Ping wheel: "Enemy here," "Going here," "Need help," "Ultimate ready," "Push," "Retreat."
- Pings are contextual and localized.
- No free-text chat for under-13 accounts.

---

## 18. Spectator Mode

### 18.1 Access

- Friends can spectate casual matches with a **15-second delay**.
- Ranked spectating: **120-second delay**, no live chat with players.
- Custom lobbies: host can enable/disable live spectators.
- Tournaments: dedicated spectator slots, 2-minute delay.

### 18.2 Controls

- Free camera with collision and bounds.
- Player POV (first-person or third-person).
- Follow objective (flag, payload, core).
- Play/pause, 0.5×/1×/2× speed.
- Hide UI, show scoreboard, toggle X-ray? **No X-ray**; spectator sees only what the camera sees.
- Clip last 30 seconds; share.

### 18.3 Anti-Ghosting

- Delay is mandatory in ranked.
- Spectators cannot message active players.
- Spectator count is hidden from players.
- Streamer mode hides names and adds a delay.
- No spectator API that exposes live positions.

---

## 19. Replay System

### 19.1 What Is Recorded

Server-side compact event log + periodic snapshots:

- Player positions, rotations, states (10 Hz).
- Ability casts, hits, damage, deaths.
- Physics events (explosions, prop breaks, objective moves).
- Score events.
- Not recorded: voice, chat, personal data.

### 19.2 Access

- Last **20 matches** per player, stored **7 days**.
- "Share replay" creates a 2-minute clip with camera controls.
- Clips can be saved locally and shared via OS share sheet.
- No replay download of other players' full matches without consent.
- Ranked top 500 replays retained for 30 days for anti-cheat review.

### 19.3 Technical Notes

- Replays are server-authoritative; client cannot alter outcomes.
- Replay format is versioned; old replays may expire after a patch.
- Storage: Blob Storage, compressed (≈ 200–500 KB per match).
- Playback uses the same simulation code with a replay input source.
- Anti-cheat can review flagged matches.

---

## 20. Reporting & Moderation

### 20.1 Report Categories

- Cheating
- Harassment / hate speech
- Voice abuse
- Inappropriate name/guild name
- Griefing / team killing (where applicable)
- AFK / leaver
- Bug exploitation
- Real-world threats (escalated)

### 20.2 Flow

1. Player taps report on scoreboard or profile.
2. Select category and optional note.
3. Attach last 30 s of replay/voice (privacy-disclosed).
4. Confirmation; no retaliation visibility.
5. Review queue; automated triage; human review for severe cases.
6. Outcome notification (without revealing reporter).

### 20.3 Penalties

- Warning
- 24-hour chat mute
- 7-day ranked ban
- 30-day account suspension
- Permanent ban (severe/repeat)
- Device/account ban for cheating (subject to law)

### 20.4 Appeals

- Appeal link in penalty email/in-game.
- Human review within 72 hours.
- One appeal per penalty.
- False reports penalized after review.

---

## 21. UX & Social Acceptance Criteria

- [ ] App opens to playable home in under 4 seconds on mid-range device (cached login).
- [ ] From home to match queue: ≤ 3 taps.
- [ ] All combat controls reachable by thumbs on a 5.5-inch screen.
- [ ] HUD respects safe areas on notched devices.
- [ ] Every critical UI element has a 44 dp minimum target.
- [ ] Colorblind palettes work for team, rarity, hazards, and status.
- [ ] Friends, party, guild, voice, spectator, and replay flows are testable end-to-end.
- [ ] Voice is opt-in and disabled for under-13 accounts.
- [ ] Ranked spectator delay is 120 seconds.
- [ ] Replays are server-authoritative and expire after 7 days.
- [ ] Reporting is available from scoreboard and profile.
- [ ] No store prompt interrupts matchmaking, hero select, or gameplay.
- [ ] All 20 heroes are recognizable by silhouette at 20 m.
- [ ] Low-end art budget is met in a 4v4 match.
