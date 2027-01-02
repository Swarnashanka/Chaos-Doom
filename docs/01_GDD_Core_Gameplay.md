# 01 — Game Design Document: Core Gameplay

**Version:** 1.0  
**Owner:** Game Design  
**Depends on:** README, 02, 04  
**Status:** Approved for prototype

---

## 1. Player Fantasy

You are a **Doomrunner**: a survivor who has bonded with a Chaos Core, strapped on a salvaged rift-jetpack, and turned the end of the world into a spectator sport. You are not a soldier. You are a stunt performer with a gun, a jetpack, and terrible impulse control.

The moment-to-moment fantasy is:

> *"I launched myself off a collapsing crane, dodged a rocket in mid-air, slammed into the enemy flag carrier, stole the flag, and escaped on a jetpack while the arena exploded behind me."*

The game must deliver that story in a 6-minute mobile session, with controls that fit two thumbs.

---

## 2. Design Pillars Applied

### 2.1 Fast-Paced Combat

- Average time-to-kill (TTK): **0.6–1.4 seconds** against a 200 HP target, depending on weapon and range.
- Respawn: **4 seconds** plus **2 seconds** spawn protection.
- No long death cams, no loot screens, no downtime between deaths.
- Matches end at 6–8 minutes, not 15.

### 2.2 Physics-Based Chaos

- Explosions impart force, not just damage.
- Corpses ragdoll and can knock over props.
- Objectives, crates, barrels, and even players are throwable or launchable.
- Environmental hazards create emergent kills.

### 2.3 Jetpack Movement

- Every map has at least **three vertical layers** and **two jetpack-only routes**.
- Fuel is a real resource: flight is powerful but exposes the player.
- Air combat is viable but less accurate than grounded combat.

### 2.4 Hero Identity

- Each hero has one **clear fantasy**, one **signature mechanic**, and one **recognizable silhouette**.
- No two heroes share the same ultimate function.
- Kits are readable at a glance: color, shape, ability VFX, and sound.

### 2.5 Competitive Multiplayer

- Server-authoritative simulation.
- Skill-based matchmaking with latency and party constraints.
- Ranked mode uses standardized rules and no cosmetic stat advantages.
- All heroes and weapons are earnable through play.

### 2.6 Mobile-Friendly Controls

- Default HUD reachable by thumbs on a 5.5–6.7-inch screen.
- Auto-fire, aim assist, and simplified ability targeting are options, not requirements.
- Controller support from launch.
- One-handed and left-handed layouts.

---

## 3. Core Game Loop

### 3.1 Session Loop

```
Open app
  → Daily login / inbox
  → Home hub
  → Party / friends
  → Select mode
  → Matchmaking
  → Hero select (20 s)
  → Map load + 3 s countdown
  → 5–8 minute match
  → Scoreboard + highlight card (20 s)
  → XP / quests / pass progress
  → Rematch or home
```

### 3.2 Minute-to-Minute Loop

```
Spawn
  → Choose route (ground / vertical / flank)
  → Engage or evade
  → Use ability to create advantage
  → Secure kill / objective
  → Manage health, fuel, ammo
  → Reposition before third party arrives
  → Repeat
```

### 3.3 Meta Loop

```
Play matches
  → Earn Sparks and season XP
  → Complete daily/weekly quests
  → Unlock cosmetics and heroes
  → Improve mastery and rank
  → Return for seasonal story and events
```

### 3.4 "Something Happens" Rule

Every 20–30 seconds, at least one of these should occur:

- A physics object is launched.
- An ability is used.
- A player takes a vertical route.
- A hazard or destructible changes the arena.
- A near-death escape happens.

If a match has 30 seconds of static cover shooting, the map or mode is failing.

---

## 4. Camera

### 4.1 Third-Person Camera

| Parameter | Value |
|---|---|
| Default FOV | 65° vertical |
| Aim-down-sights FOV | 55° |
| Camera distance | 4.2 m |
| Aim camera distance | 3.0 m |
| Shoulder offset | 0.55 m right |
| Aim shoulder offset | 0.65 m right |
| Pitch range | -60° to +55° |
| Camera collision | Spherecast, 0.2 m radius |
| Camera lag | 12 Hz smoothing for position, 18 Hz for rotation |
| Screen shake | 0.08–0.25 s, capped at 0.35° amplitude |
| Motion blur | Off by default on mobile |

### 4.2 Camera Rules

- The camera never clips through geometry. If obstructed, it moves forward and fades the player silhouette.
- Aiming shifts to an over-the-shoulder view with a reticle; hip-fire uses a wider reticle.
- The player can swap shoulder with a dedicated button or double-tap the aim button.
- Camera shake is reduced or disabled in accessibility settings.
- Vertical recoil is partially visual; the actual aim point follows the reticle, not the camera shake.

### 4.3 Aim Assist (Mobile)

Aim assist has three independent layers, all configurable:

| Layer | Default | Range | Notes |
|---|---|---|---|
| Reticle friction | 0.35 strength | 8° cone | Slows reticle near target |
| Bullet magnetism | 0.25 strength | 1.2 m at 20 m | Curves hitscan toward target |
| Auto-fire | Off | 12° cone | Optional accessibility feature; reduced damage? No, full damage, but only within 18 m |

Aim assist is disabled in spectator mode and in ranked above Diamond if the player disables it. It is never sold as an advantage.

**Target selection priority:** nearest screen-space target inside the cone, with a penalty for targets behind cover or already targeted by another assist.

---

## 5. Controls

### 5.1 Default Touch Layout (Landscape)

```
┌──────────────────────────────────────────────────────────────┐
│  [PING]                                      [SCORE] [MAP]  │
│                                                              │
│  [TEAM A]                                        [TEAM B]   │
│                                                              │
│                                                              │
│                                         [ULT]                │
│                              [A1]  [A2]                      │
│                       [JUMP/JET]                             │
│  (LEFT STICK)         [DODGE]      [FIRE]                    │
│                                                              │
│  [HEALTH] [FUEL] [AMMO]                          [GRENADE]  │
└──────────────────────────────────────────────────────────────┘
```

- **Left thumb:** virtual joystick, movement.
- **Right thumb:** drag anywhere on the right half to aim; fire button; jump/jetpack; dodge; abilities.
- **Fire button:** tap to fire; hold for automatic weapons; drag to aim while firing. Optional "tap-to-fire" mode.
- **Jump/Jetpack:** tap = jump; tap again = double jump; hold while airborne = jetpack.
- **Dodge:** directional based on stick; tap with no stick input rolls backward.
- **Abilities:** A1 and A2 buttons; tap to cast at reticle or self, depending on ability. Drag from button to aim ground-targeted abilities.
- **Ultimate:** separate button with charge ring. Hold to preview range/area.
- **Grenade:** tap to throw at reticle; hold to cook.
- **Weapon swap:** tap the ammo panel or swipe up on it.
- **Reload:** automatic when empty; manual reload by tapping ammo panel.
- **Ping:** tap the minimap or ping button; contextual "enemy here," "going here," "need help."

**Implemented in the v0.3 demo:** the touch HUD uses dedicated **SWAP**, **RELOAD**, **MELEE**, **GRENADE** and **SLAM** buttons (hold **MELEE** for the heavy wind-up, hold **GRENADE** to cook and release to throw with a landing arc preview), both **FIRE** buttons shoot, and a **MENU** button in the top-left corner opens the pause overlay. The match HUD puts a live 3D preview of the held weapon above numeric health and fuel bars at centre bottom, while a top-right **SCORE** button (or **H** on desktop) toggles the score sheet; the old always-on scoreboard and status panel are removed. The whole game (menu, match and results) is landscape only: Android portrait auto-rotate is disabled in build settings and re-asserted at runtime, and portrait viewports get a rotate prompt. Minimap, ping, dodge and double jump are not in the demo yet.

### 5.2 Input Rules

- Dead zone: 0.12 inner, 0.92 outer.
- Stick sensitivity: 1.0 default, 0.5–2.0 range.
- Aim sensitivity: 1.0 default, 0.3–2.5 range.
- Gyroscope aiming: off by default; optional for fine aim.
- Controller: full parity, with separate sensitivity and button remapping.
- Input buffering: jump 0.15 s, ability 0.12 s, fire 0.10 s.
- No quick-time events in combat.
- All touch targets minimum 44 × 44 dp; critical buttons 56 × 56 dp.

### 5.3 Control Presets

1. **Standard (default):** as above.
2. **Left-handed:** mirror HUD.
3. **Two-finger claw:** ability buttons moved to upper corners; for advanced players.
4. **Controller:** right stick aim, triggers fire/aim, bumpers abilities.
5. **Accessibility:** auto-fire, auto-sprint, tap-to-jump, reduced camera motion, hold-to-aim toggle.

---

## 6. Movement System

### 6.1 Base Locomotion

| Parameter | Value | Notes |
|---|---|---|
| Walk speed | 3.6 m/s | Analog stick below 55% |
| Run speed | 6.2 m/s | Base; hero modifiers ±8% |
| Ground acceleration | 30 m/s² | 0-to-run in ~0.21 s |
| Ground deceleration | 38 m/s² | Snappy stop |
| Air acceleration | 14 m/s² | 55% air control |
| Air max speed | 7.4 m/s | Jetpack can exceed |
| Gravity | -20 m/s² | Enhanced fall for game feel |
| Terminal velocity | -32 m/s | |
| Jump velocity | 7.1 m/s | ~1.26 m apex, ~0.71 s airtime |
| Double jump velocity | 6.3 m/s | ~0.99 m apex |
| Coyote time | 0.15 s | Grace after leaving ledge |
| Jump buffer | 0.15 s | Early jump input remembered |
| Mantle height | 1.2 m | 0.35 s animation; can be canceled by damage |
| Step height | 0.45 m | Stairs/curbs |
| Slope limit | 48° | Steep surfaces slide |
| Heavy landing | >20 m/s downward | 0.2 s slow, camera dip, no damage |
| Fall damage | None | Falling out of map = death |
| Collision push | 0.35 m radius capsule | Pushing props/players |

### 6.2 Hero Speed Modifiers

Speed is expressed as a multiplier on the base run speed, not a separate stat:

- Tanks: 0.87–0.95×
- Fighters: 1.00–1.06×
- Assassins: 1.06–1.10×
- Supports: 0.98–1.03×
- Marksmen: 1.02–1.06×

A 0.1× difference is noticeable but not oppressive. No hero is slower than 5.4 m/s or faster than 6.8 m/s at base.

### 6.3 Jumping

- First jump: grounded or within coyote time.
- Double jump: one air jump; resets on landing, wall kick, or mantle.
- Double jump cannot be used while jetpack fuel is being consumed.
- Jump input while sliding performs a **slide-jump** with 15% horizontal boost and 85% jump height.
- Jumping while against a climbable wall triggers **wall kick**.
- Jumping while carrying a flag is allowed, but the carrier becomes visible to the enemy team.

### 6.4 Jetpack

| Parameter | Value |
|---|---|
| Fuel capacity | 100 |
| Fuel consumption | 50/s |
| Base thrust acceleration | 34 m/s² upward (net +14 after gravity) |
| Max ascent speed | 7.5 m/s |
| Horizontal thrust | 12 m/s² |
| Max jetpack horizontal speed | 8.5 m/s |
| Fuel regen (grounded) | 14/s after 0.8 s |
| Fuel regen (airborne) | 5/s after 1.5 s |
| Empty lockout | 1.5 s |
| Minimum fuel to start | 12 |
| Overheat | No; fuel is the limiter |
| Landing impact | No damage; small dust VFX |

**Jetpack feel rules:**

- Holding jump after the double jump engages the jetpack after 0.12 s. This avoids accidental flight during double-jump taps.
- Jetpack has a distinct ignition sound and a 0.1 s ramp-up, so it is readable to enemies.
- While jetpacking, the player's weapon spread increases by 30% and aim assist is reduced by 25%.
- Flying consumes fuel even when pressing against a ceiling.
- Fuel pickups restore 50 fuel and are placed on vertical routes, not next to health.
- Heroes may modify jetpack parameters, but no hero has infinite flight.

### 6.5 Sliding

- Trigger: hold crouch/slide while running, or press slide at >4.5 m/s.
- Initial speed: 9.8 m/s; decays to 5.5 m/s over 0.8 s.
- Hitbox height reduced from 1.8 m to 0.95 m.
- Can fire hip-fire only, with 20% increased spread.
- Cannot aim down sights.
- Slide down slopes accelerates up to 12 m/s.
- Slide cooldown: 1.5 s after standing.
- Slide-jump preserves 65% of slide speed.
- Sliding into a low obstacle stops the slide and deals no damage.

### 6.6 Wall Climbing

- Only **climbable surfaces** (marked with subtle glowing seams, ivy, cables, or grip textures).
- Trigger: hold toward wall + jump while airborne or grounded near wall.
- Climb speed: 3.2 m/s.
- Stamina: 2.5 s of climbing; regenerates in 2.0 s after leaving wall.
- Can climb sideways at 2.0 m/s.
- Cannot fire or use abilities while climbing, except a wall-kick jump.
- Wall kick: jump away from wall at 6.5 m/s; resets double jump.
- Taking >25 damage while climbing dislodges the player.
- Wall climb is a route tool, not a safe perch. Enemies can shoot climbers.

### 6.7 Dodge Roll

| Parameter | Value |
|---|---|
| Distance | 5.0 m |
| Duration | 0.35 s |
| Invulnerability | 0.12–0.28 s (0.16 s window) |
| Cooldown | 5.0 s |
| Direction | Stick direction, or backward if neutral |
| Endlag | 0.12 s |
| Can cancel reload? | Yes, but reload restarts |
| Can dodge while airborne? | Yes, once per airtime; consumes double jump if used |
| Carrying flag? | Yes, but i-frames reduced to 0.08 s and trail is brighter |

**Dodge rules:**

- Dodge does not grant immunity to environmental kill volumes or fall-out.
- Dodge cannot pass through solid geometry; it is a fast movement with a capsule sweep.
- Getting hit during i-frames plays a "phase" sound and shows a small "DODGED" callout.
- Dodge is intentionally strong but readable; it has a bright trail and a 5 s cooldown.

### 6.8 Mid-Air Combat

- Hip-fire while airborne: 25% spread penalty; jetpack: 30%.
- Aim-down-sights while airborne: 10% spread penalty, but movement speed is reduced to 4.2 m/s.
- Projectile weapons inherit **25%** of the player's horizontal velocity, rewarding momentum.
- Hitscan weapons use bloom, not full inaccuracy, so skilled tracking is possible.
- Melee has a small aerial lunge (1.2 m) and can spike airborne enemies downward.
- Air-to-air combat is a core skill expression; tutorials teach "jump, double-jump, jetpack, shoot."

### 6.9 Movement Tech (Intentional)

These are allowed and taught in advanced tutorials:

1. **Slide-jump:** slide then jump for a long, low trajectory.
2. **Wall-kick chain:** wall-kick, double-jump, jetpack to cross gaps.
3. **Jetpack strafe:** tap jetpack in bursts to change direction without burning full fuel.
4. **Dodge-jump:** dodge off a ledge, then jump/double-jump for extra distance.
5. **Explosion jump:** use a rocket or barrel to gain height at the cost of health.
6. **Mantle-cancel:** cancel the mantle animation with a jump to preserve speed (0.15 s window).
7. **Flag toss:** flags can be thrown a short distance to a teammate (CTF only).

These are not bugs. They are the skill ceiling.

### 6.10 Movement State Machine

```
Grounded
 ├─ Idle / Walk / Run
 ├─ Slide
 ├─ Jump → Airborne
 └─ Wall Climb (near climbable)

Airborne
 ├─ Double Jump
 ├─ Jetpack
 ├─ Dodge (air)
 ├─ Wall Climb
 └─ Land → Grounded

Staggered
 ├─ Recover → Grounded
 └─ Ragdoll (death or massive impact)

Dead
 └─ Respawn → Spawn Protection
```

State transitions are server-authoritative for combat-relevant states (dodge i-frames, stagger, death). Animation is client-predicted and blended.

---

## 7. Health, Damage, and Survivability

### 7.1 Health Model

- Heroes have **175–300 HP** at level 1. There is no power progression.
- No separate armor stat at launch; shields are temporary abilities.
- Headshot multiplier: **1.5×** for most weapons, **1.75×** for marksman rifles, **2.0×** for sniper.
- Limb shots: **0.85×**.
- Explosive splash: linear falloff to 25% at max radius.
- Self-damage from own explosives: **40%** of listed damage; this enables rocket jumps without instant self-deletion.
- Friendly fire: **off** in TDM, FFA, CTF, and Chaos Mode. AoE still applies knockback to allies at 50% force (comedic, not damaging).

### 7.2 Health Regeneration

- Regeneration delay: **6 seconds** after last damage.
- Regeneration rate: **12 HP/s**.
- Regeneration stops when taking damage, while carrying the flag, or while using a channeled ability.
- Supports can heal through the delay; their healing is not blocked by the 6 s rule.
- Health pickups: **50 HP**, 20 s respawn, cannot over-heal.

### 7.3 Shields

- Temporary shields absorb damage before health.
- Shield cap varies by source; multiple shields do not stack beyond the highest value unless explicitly allowed.
- Shields decay after their duration; damage does not refresh duration unless stated.
- Shield break has a distinct sound and a 0.2 s stagger for the shielded player? **No stagger** — that would be too punishing. Visual/sound only.

### 7.4 Death and Respawn

| Parameter | Value |
|---|---|
| Respawn delay | 4.0 s |
| Spawn selection | 3 s countdown, choose one of 3 spawn points |
| Spawn protection | 2.0 s or until firing/ability |
| Respawn health | 100% |
| Respawn fuel | 100% |
| Respawn ammo | Full magazines, no reserve reload cost |
| Death cam | 2.0 s orbit of killer, skippable |
| Ragdoll | 2.5–4.0 s, local cosmetic after 0.5 s |

**Spawn logic:**

- Never spawn within 18 m of a living enemy or their line of sight.
- Prefer spawns near the player's team, but not inside a firefight.
- If all spawns are contested, spawn at the safest point with 3 s protection.
- In CTF, spawns shift based on flag ownership.

### 7.5 Status Effects

| Status | Effect | Stacking / DR |
|---|---|---|
| Burn | 8–25 DPS, 2–5 s | Refreshes duration, does not stack unless stated |
| Slow | -20% to -40% speed | Strongest applies; 2nd within 5 s at 50% |
| Shock | Ability lockout 0.5–1.5 s | 2nd within 8 s at 50% duration |
| Blind | Screen vignette + aim assist disabled | 2 s max; 2nd within 6 s at 50% |
| Mark | Visible through walls to team | 2–5 s |
| Heal Block | -50% healing received | 3–5 s |
| Knockback | Physics impulse | Diminishing after 3 rapid impulses |
| Stagger | 0.2–0.6 s reduced control | Immune for 2 s after recovery |

**Crowd-control diminishing returns:** Any hard CC (stun, root, shock, blind) applied to the same target within 5 seconds has its duration reduced by 50%; a third application within 5 seconds is immune. This prevents chain-lock frustration.

---

## 8. Combat Model (Summary)

Full weapon stats are in [02 — Combat & Weapons](02_Combat_Weapons.md). Summary rules:

- **Loadout:** 1 primary weapon, 1 sidearm (pistol), 1 grenade, universal melee. Two primary slots are not allowed at launch; this keeps weapon identity clear.
- **Ammo:** infinite reserve, magazine reloads. Ammo pickups restore 1 magazine of each weapon and 1 grenade.
- **Weapon swap:** 0.45 s, can be canceled by dodge.
- **Reload:** 1.2–3.6 s depending on weapon; reload can be canceled by dodge, ability, or weapon swap.
- **Aim down sights:** increases accuracy, reduces movement speed by 25–40%, tightens spread.
- **Hip-fire:** full movement, wider spread.
- **Recoil:** vertical kick with horizontal randomness; recoil resets after 0.3 s.
- **Bloom:** sustained fire increases spread; releasing fire recovers in 0.4 s.
- **Projectile speed:** 24–60 m/s; projectiles are server-simulated with client visual prediction.
- **Explosions:** 3–5 m radius, line-of-sight checks, falloff, knockback.
- **Melee:** 3-hit combo, lunge, 50 heavy attack; no one-shot except assassination from behind with specific hero ability.
- **Grenades:** frag, flash, sticky, healing (support-only via ability; grenade slot is frag/flash/sticky).
- **Environmental kills:** credit the last damager within 5 s; otherwise "Doomstorm" credit.

---

## 9. Roles

### 9.1 Tank

**Fantasy:** "I am the objective."  
**Job:** Create space, absorb attention, protect allies, control chokes.  
**Strengths:** High HP, crowd control, shields, disruption.  
**Weaknesses:** Large hitbox, lower speed, limited range, vulnerable to focus fire and marksmen.

### 9.2 Fighter

**Fantasy:** "I pick the fight and win it."  
**Job:** Duel, brawl, contest objectives, push with sustain.  
**Strengths:** Balanced HP/damage/mobility, strong 1v1, flexible.  
**Weaknesses:** No extreme specialization; can be outranged or outplayed.

### 9.3 Assassin

**Fantasy:** "You never saw me."  
**Job:** Flank, pick off marksmen/supports, disrupt backlines, finish low-HP targets.  
**Strengths:** Mobility, burst, escape, information denial.  
**Weaknesses:** Low HP, high skill floor, punished by grouped enemies and reveals.

### 9.4 Support

**Fantasy:** "The team does not die on my watch."  
**Job:** Heal, shield, revive, zone control, enable allies.  
**Strengths:** Sustain, utility, teamfight impact.  
**Weaknesses:** Lower solo kill pressure, priority target, requires positioning.

### 9.5 Marksman

**Fantasy:** "I own that sightline."  
**Job:** Long-range pressure, area denial, information, pick-offs.  
**Strengths:** Range, precision, vision, traps.  
**Weaknesses:** Close-range vulnerability, immobile while scoped, punished by flankers.

### 9.6 Team Composition Guidance

- Recommended: 1 Tank, 1 Support, 1 Marksman/Fighter, 1 flex.
- No hard role queue at launch; players pick heroes in hero select.
- Ranked: no duplicate heroes per team.
- Casual: maximum 2 duplicates per team.
- Team composition is surfaced as a hint, never enforced outside ranked.

---

## 10. Match Flow

### 10.1 Pre-Match

1. Player selects mode.
2. Party leader confirms queue.
3. Matchmaker finds a server and lobby.
4. **Hero select: 20 seconds.** Players see team picks; can swap until 5 s remain.
5. Map is revealed with a 2 s flythrough (skippable).
6. Load screen with tips; loading is hidden behind hero select where possible.
7. **3-second countdown.** Players can move during the last 1 second but cannot fire until "FIGHT."

### 10.2 In-Match

- Scoreboard accessible via hold on score panel.
- Match timer visible at top center.
- First to score limit or highest score at time ends wins.
- Tiebreaker rules per mode.
- Sudden death: 90 seconds, respawns disabled in CTF only; TDM/FFA use first kill or highest score after 60 s.

### 10.3 Post-Match

- 8-second scoreboard with MVP, top damage, top objective.
- 12-second progression reveal: XP bar, quest completions, pass tiers, drops.
- "Play Again" keeps party; "Home" returns to hub.
- Highlight card shows one physics/ragdoll moment from the match.
- Report/block accessible from scoreboard.

### 10.4 Disconnect and Reconnect

- A disconnected player has **90 seconds** to reconnect in casual, **120 seconds** in ranked.
- The hero remains in the world, AI-controlled defensively, for 20 seconds; then despawns.
- Ranked loss forgiveness if the disconnect is server-side or the player reconnects and the team wins.
- Leaver penalty: escalating queue lockouts (5 min → 30 min → 2 h → 24 h) after repeated quits; not applied to crashes verified by telemetry.

---

## 11. Bots and Backfill

- Bots fill casual matches after **35 seconds** in queue or when a player leaves.
- Bots use the same abilities and physics; they are not aimbots.
- Bot difficulty tiers: Recruit (tutorial), Standard (casual fill), Veteran (hard), Nightmare (event only).
- Bots have human-like reaction delays: 180–450 ms, aim error 3–8°, and ability cooldowns increased by 15%.
- Bots never appear in ranked. Ranked matches shrink from 4v4 to 3v3 only if a player disconnects and does not return; the match is scored with a 25% RP reduction for the shorthanded team if they lose.
- Bots are labeled with a small icon; no deceptive bot accounts.

**Release 1 implementation notes (2027-01-02):** Offline play ships three deterministic selectable tiers — **Easy**, **Normal** and **Hard** — covering Recruit/Standard/Veteran; **Nightmare is not implemented**. `BotDifficulty`/`BotProfile` and `SimpleBot` scale aim wobble (5.0°/3.0°/2.5°), burst and reposition cadence, preferred engagement range, move/strafe scale, ability cadence/reach (ability periods 85/120/100, 75/110/90, 70/100/82 ticks; range gate 21/22/24 m) and pickup search range (health/non-health 14/22, 16/22, 18/24 m). Reaction delay is approximated through burst/reposition/ability cadence windows instead of a separate 180–450 ms input-delay timer; aim wobble is 2.5–5.0° (narrower than the 3–8° design band above); the +15% ability cooldown inflation is not applied because bots use the same shared hero rules and cooldowns as players. Bots navigate `WorldGrid` with deterministic detour probes and stuck recovery, use jetpack/climb jumps for height and elevated pickups, steer to needed pickups while keeping aim on enemies, and gate casts by target type, range, spawn protection and blast radius. Tactical cover selection is not implemented. The selected solo tier is persisted locally (`chaos.bots.difficulty`, default Normal); `MatchSim --difficulty easy|normal|hard` runs the same rules headlessly.

---

## 12. Onboarding

### 12.1 First 8 Minutes

| Time | Experience |
|---|---|
| 0:00 | Cinematic: the Doomstorm tears the sky; a jetpack lands at the player's feet |
| 0:25 | Movement tutorial: run, jump, double jump |
| 0:55 | Jetpack tutorial: fly through three rings |
| 1:25 | Combat tutorial: shoot 5 target drones |
| 2:00 | Ability tutorial: use hero ability on a group of targets |
| 2:45 | Physics tutorial: shoot a barrel to launch a crate and a dummy |
| 3:30 | First bot match: 2v2, 3 minutes, generous aim assist |
| 6:30 | Results, hero unlock choice, home screen |
| 7:30 | Daily reward, first quest, "Play" button pulses |

### 12.2 Teaching Rules

- Teach one verb at a time.
- Never put the player in a real PvP match before they have jumped, flown, fired, and used an ability.
- Use ghost replays and rings rather than text walls.
- All tutorial steps are skippable after the first completion.
- Re-offer advanced movement tutorial at account level 5.

---

## 13. Difficulty and Skill Curve

### 13.1 Easy to Learn

- Auto-fire and aim assist defaults.
- Forgiving coyote time, jump buffer, generous hitboxes.
- Heroes have one clear "press this when in trouble" ability.
- Movement has a low floor: run + jump + jetpack is enough to participate.

### 13.2 Difficult to Master

- Fuel management and burst-jetpack strafing.
- Projectile leads and explosion jumps.
- Ability combos and hero matchups.
- Map verticality and spawn reading.
- Ranked team coordination and ultimate economy.

### 13.3 Skill Expression Checklist

- Aim: tracking, flicking, leading projectiles.
- Movement: slide-jump, wall-kick, dodge timing, jetpack fuel.
- Gamesense: spawns, flanks, objective timing, ultimate tracking.
- Teamplay: combo ultimates, support positioning, focus fire.
- Adaptation: swapping heroes to counter composition.

---

## 14. Accessibility (Core Gameplay)

- Auto-fire, aim assist strength slider, gyro aim.
- Remappable touch controls, left-handed layout, button size/opacity.
- Colorblind palettes for team, rarity, hazards, and status effects.
- Subtitles and captions for ability callouts and announcer.
- Reduced camera shake, motion blur off, FOV slider (60–80°).
- Hold-to-aim toggle, toggle sprint, toggle jetpack.
- Screen reader support for menus (not gameplay).
- Minimum contrast 4.5:1 for critical HUD.
- No color-only information: status icons have shapes.
- Haptics optional; no haptic-only cues.

Full UI/UX detail is in [07 — UI/UX, Art & Social](07_UI_UX_Art_Social.md).

---

## 15. Gameplay Acceptance Criteria

The core gameplay is "prototype complete" when:

- [ ] A player can run, jump, double jump, jetpack, slide, wall-climb, and dodge within 60 seconds of first input.
- [ ] Fuel management creates a meaningful risk/reward decision in every vertical route.
- [ ] A 4v4 TDM match on Riftyard completes in 6 minutes without a blocker.
- [ ] Explosions visibly and predictably launch players and props.
- [ ] Ragdolls sync acceptably at 150 ms ping.
- [ ] TTK for all four MVP weapons falls within 0.6–1.4 s against a 200 HP dummy.
- [ ] Touch controls are playable on a 5.5-inch device without overlapping critical buttons.
- [ ] A player can identify all four MVP heroes by silhouette and ability VFX at 20 m.
- [ ] 30 FPS low-end target is met in a 4v4 bot match with effects on low.
