# 05 ΓÇö Maps & Game Modes

**Version:** 1.0  
**Owner:** Level Design / Mode Design  
**Depends on:** 01, 04  
**Status:** Launch modes approved; expansion modes in backlog

---

## 1. Mode Design Principles

- **5ΓÇô8 minute matches.** Mobile sessions must feel complete.
- **Comeback viable.** No mode should be decided in the first 60 seconds.
- **Objective clarity.** The player always knows where to go and why.
- **Physics matters.** Objectives, hazards, and map geometry should interact with the physics system.
- **No dead waiting.** Respawns are short, spectating is skippable, and the next fight is never more than 15 seconds away.
- **Bots fill, never deceive.** Casual backfill is labeled. Ranked has no bots.
- **Ranked integrity.** No duplicate heroes, fixed rules, server-authoritative scoring.

---

# PART I ΓÇö LAUNCH MODES

## 2. Team Deathmatch (TDM)

**Players:** 4v4  
**Length:** 6 minutes  
**Win condition:** First team to **30 kills**, or highest score at time.  
**Tiebreaker:** 90-second sudden death; first kill wins. If still tied, draw.  
**Respawn:** 4 seconds; 2 seconds spawn protection.  
**Map pool:** All 10 maps.

### Rules

- Each kill = **1 team point**.
- Assists = no team point, but full XP and ultimate charge credit.
- Self-kill = -1 point to the player's team (minimum 0).
- Environmental kill = point to the last damager's team.
- Friendly fire off.
- Hero duplicates: max 2 per team in casual; 0 in ranked.
- Score limit can be tuned by playlist (e.g., 25 for ranked to shorten matches).

### Scoring Table

| Event | Team Score | Player XP |
|---|---|---|
| Kill | +1 | 25 |
| Assist | 0 | 10 |
| Headshot kill | +1 | +5 bonus |
| Environmental kill | +1 | 30 |
| Self-kill | -1 | 0 |
| Objective? | ΓÇö | ΓÇö |

### Flow

- Opening 60 seconds: teams contest a central power position.
- Mid-match: spawns push toward the losing team's side to prevent spawn traps.
- Final 90 seconds: announcer warns; scoreboard highlights the leading team.
- Sudden death: respawns remain, but the first kill ends the match.

### Design Notes

TDM is the onboarding competitive mode. It must be simple, loud, and fast. The score limit should produce a close match 60ΓÇô70% of the time. If one team reaches 20 kills before the other reaches 8, apply a soft spawn shift and increase respawn protection to 3 seconds.

---

## 3. Free For All (FFA)

**Players:** 16 solo players (hero selected per player from `heroes.json`)  
**Length:** 5 minutes default, configurable 60–600 seconds in the LAN menu  
**Win condition:** Highest kill score when the match timer expires. An optional score limit can end the match early (`scoreLimit > 0`).  
**Tiebreaker:** Tied scores at time expiry (including 0–0) are a draw.  
**Respawn:** 4 seconds; 2 seconds spawn protection.  
**Map pool:** Riftyard, Ember Spire, Sky Bazaar, Neon Undercity, Orbital Junkyard, Doomheart.

### Rules

- Each kill = **1 point**.
- Assist = no point (solo mode).
- Self-kill = **-1 point** (minimum 0).
- Spawn selection: farthest valid spawn from the nearest living enemy; never within 15 m.
- No teams, no revives; each combatant gets a distinct hero from `heroes.json` by default.
- The top 3 players are shown on the podium; only first place gets the "Victory" result.
- Bots fill empty slots after 30 seconds; bots are labeled.

### Scoring Table

| Event | Score | XP |
|---|---|---|
| Kill | +1 | 25 |
| Headshot kill | +1 | +5 bonus |
| Environmental kill | 0 (no team credited) | 30 |
| Self-kill | -1 | 0 |
| Assist | 0 | 10 |

### Design Notes

FFA is the chaos sandbox. Spawn logic is critical: players should never spawn in the crossfire of two enemies. The mode favors assassins and fighters; marksmen need vertical power positions. Use "hot zone" weighting to spawn players away from the current leader.

**In the demo:** the menu's **HOTSPOT LAN** page can host or join either FFA (16
slots) or 4v4 TDM with a chosen hero and a 60-600 second duration. Devices on
the same phone hotspot or Wi-Fi LAN use direct local TCP (host port 47800) and
UDP discovery (port 47801) with no internet or cloud service; the host is
authoritative and streams the same 20 Hz keyframe/delta snapshots as the Fusion
path. If discovery is blocked, join by typing the host's IP (or `host:port`).
WebGL builds exclude the socket assembly and fall back to the local bot match
with the selected settings.

---

## 4. Capture the Flag (CTF)

**Players:** 4v4  
**Length:** 8 minutes  
**Win condition:** First team to **3 captures**, or highest captures at time.  
**Tiebreaker:** 90-second sudden death; first capture wins. If no capture, the team with the most flag returns wins; if tied, draw.  
**Respawn:** 5 seconds; 2 seconds spawn protection.  
**Map pool:** Riftyard, Sky Bazaar, Glacier Fault, Verdant Ruin, Sandstorm Foundry, Mirror Gardens, Doomheart.

### Rules

- Each team has a flag base.
- Touch the enemy flag to pick it up.
- Carry the flag to your base while your own flag is at home to score.
- If your flag is stolen, you must return it before you can capture.
- Flag carrier: **-10% speed**, **80% jetpack efficiency**, visible through walls to enemies every 3 seconds.
- Flag can be thrown **6ΓÇô12 m** to a teammate.
- Dropped flag returns after **20 seconds** or when touched by the owning team.
- Flag carrier cannot use their ultimate (prevents "invincible flag run").
- Flag cannot be destroyed.
- Friendly fire off.
- Sudden death: respawns remain; first capture wins.

### Scoring Table

| Event | Team Score | XP |
|---|---|---|
| Capture | +1 | 150 |
| Flag return | 0 | 40 |
| Flag assist (throw to scorer) | 0 | 60 |
| Kill | 0 | 25 |
| Assist | 0 | 10 |
| Flag carry per 10 s | 0 | 5 |

### Flow

- 0:00ΓÇô1:00: teams establish map control; fast heroes contest enemy flag.
- 1:00ΓÇô5:00: capture attempts and returns.
- 5:00ΓÇô8:00: score pressure; losing team can stack offense.
- Sudden death: no score limit, first capture.

### Design Notes

CTF is the mode that most rewards jetpack routes and team coordination. The flag must never be spawn-camped; flag bases have **three exits**, one of which is vertical. Carriers should feel powerful but exposed. The throw mechanic enables advanced plays and prevents "carrier runs into a 1v4 and dies" frustration.

---

## 5. Chaos Mode

**Players:** 4v4  
**Length:** 7 minutes  
**Win condition:** First team to **35 Chaos Points**, or highest score at time.  
**Tiebreaker:** 60-second "Final Storm"; first kill or core deposit wins.  
**Respawn:** 4 seconds; 2 seconds spawn protection.  
**Map pool:** All 10 maps, with map-specific event pools.

### The Fantasy

Chaos Mode is the signature mode: a televised apocalypse game show where the arena itself is a contestant. The Doomstorm meter fills as players fight, and when it maxes out, the arena changes the rules.

### Rules

- Teams earn Chaos Points from kills, assists, core deposits, and event objectives.
- **Chaos Cores** spawn every 60 seconds at one of three announced sites. Carry a core to your team's **Rift Bank** to deposit it for **5 points**.
- The **Doomstorm Meter** fills from kills, damage, objective play, and time. At 100, a **Chaos Event** triggers. The meter then resets.
- Events are announced **10 seconds** in advance with an announcer line and a HUD banner.
- Events last **30ΓÇô45 seconds**.
- No event can trigger in the final 30 seconds; the final 30 seconds is "Final Storm" with double kill points.
- Events never damage spawn rooms.
- Friendly fire off, except during the "Friendly Fire Frenzy" event (25% damage, announced).

### Scoring

| Event | Chaos Points | XP |
|---|---|---|
| Kill | +2 | 25 |
| Assist | +1 | 10 |
| Core deposit | +5 | 100 |
| Event objective | +3 | 75 |
| Survive an event (per event, once) | +1 | 30 |
| Self-kill | -1 | 0 |
| Environmental kill | +2 | 30 |

### Chaos Events

| Event | Effect | Counterplay |
|---|---|---|
| **Meteor Shower** | 6 telegraphed meteors fall over 20 s, 120 damage, 6 m radius | Watch ground markers; use cover |
| **Low Gravity** | Gravity 40%, jump height +40%, projectile arcs change | Adjust aim; extended airtime |
| **Weapon Rain** | Random primaries spawn on pads; players can swap temporarily | Contest pads; temporary power |
| **Giant Bomb** | A huge bomb drops at center; carrying it to the enemy bank scores 10 but it explodes after 20 s | Fight for control; throw it away |
| **Floor Is Lava** | Ground-level surfaces burn for 25 DPS; elevated routes safe | Jetpack; vertical traversal |
| **Friendly Fire Frenzy** | 25% friendly fire for 30 s | Spread out; use voice/pings |
| **Gravity Flip** | Gravity reverses for 8 s; players fall upward, ceiling routes open | Use ceiling cover; avoid open sky |
| **Core Rush** | Three cores spawn at once; deposits worth double | Split teams; defend bank |

### Flow

- 0:00ΓÇô1:00: normal play, meter fills.
- 1:00: first event announced.
- 1:10ΓÇô1:40: event active; core spawns.
- 1:40ΓÇô2:00: recover, reposition.
- Repeat every 75ΓÇô90 seconds.
- Final 30 seconds: double kill points, no new event.

### Design Notes

Chaos Mode is the marketing mode. It must be understandable in one match: meter, event, points. The HUD must always show the next event timer and the current event objective. Events should create **new decisions**, not just damage. The best events change movement or objectives; the worst are pure random deaths. No event should kill a player without a 0.5 s telegraph.

---

# PART II ΓÇö POST-LAUNCH MODES

These modes are designed and scoped for seasonal updates, not launch. They reuse the same maps, heroes, weapons, and networking.

## 6. King of the Hill (KOTH)

**Players:** 4v4  
**Length:** 5 minutes  
**Win condition:** First team to **250 points**.  
**Scoring:** 1 point per second per living player on the hill, capped at 4 points/s.  
**Hill:** Rotates every 60 seconds between three predetermined zones.  
**Respawn:** 4 seconds.  
**Tiebreaker:** 60-second sudden death on the final hill.

**Rules:**

- The hill is a 6ΓÇô8 m radius zone, marked by a beam.
- Contested hill (both teams present) pauses scoring.
- Players on the hill gain 10% ultimate charge per second.
- No friendly fire.
- Hill rotation is announced 10 seconds early.

**Design notes:** KOTH is the simplest objective mode and a strong second competitive mode. It forces map control and vertical play.

---

## 7. Survival Arena

**Players:** 1ΓÇô4 co-op  
**Length:** 12ΓÇô15 minutes  
**Win condition:** Survive **12 waves** and defeat the Wave 12 boss.  
**Lose condition:** All players downed at once, or objective destroyed.  
**Revive:** Downed players can be revived by a teammate in 3 seconds; each player has 2 self-revives.  
**Difficulty:** Scales with player count and selected tier.

**Waves:**

| Wave | Content |
|---|---|
| 1ΓÇô3 | Melee and ranged drones |
| 4ΓÇô6 | Shielded enemies, environmental hazards |
| 7ΓÇô9 | Elite hunters, destructible cover |
| 10ΓÇô11 | Mini-bosses, hazard storms |
| 12 | Doomstorm Colossus boss |

**Rules:**

- Shared team lives: 6.
- Ammo and health pickups spawn between waves.
- Heroes keep their kits; ultimates charge faster (1.5├ù).
- No PvP.
- Score = waves cleared, time, damage, revives.

**Design notes:** Survival is the PvE retention mode. It reuses maps with blocked-off sections and spawn portals. It should be playable solo with bots, but balanced for 2ΓÇô4.

---

## 8. Payload Escort

**Players:** 4v4 (attack vs. defend)  
**Length:** 8 minutes  
**Win condition:** Attackers push the payload through 3 checkpoints to the final gate before time; defenders stop them.  
**Checkpoints:** 3; each grants 90 seconds of extra time.  
**Payload:** A heavy hover-cart that moves along a spline when at least one attacker is within 5 m and no defender is within 5 m.  
**Respawn:** Attackers 5 s, defenders 6 s.  
**Overtime:** If the payload is contested at 0:00, overtime continues until it is uncontested or reaches the next checkpoint.

**Rules:**

- Payload moves at 1.2 m/s.
- Payload heals attackers within 4 m for 10 HP/s? No; it is a mobile cover, not a health station.
- Defenders can destroy payload shields at checkpoints (300 HP) to stall.
- Friendly fire off.
- No hero duplicates in ranked.

**Design notes:** Payload is a post-launch mode for players who want longer tactical sessions. It requires longer maps or map variants.

---

## 9. Bomb Defusal

**Players:** 4v4  
**Format:** Best of 9 rounds; first to 5 round wins.  
**Round length:** 1:30; bomb timer 45 s; plant 3 s; defuse 5 s.  
**Win condition:** Attackers plant and detonate, or eliminate defenders; defenders defuse or eliminate attackers.  
**Loadout:** Fixed per round; no economy. Players choose hero + weapon before the round.

**Rules:**

- One bomb site per map variant at launch; two sites in ranked.
- Bomb is a carryable 15 kg object; can be thrown.
- Plant locks the bomb; defuser must hold for 5 s.
- No respawns within a round.
- Ultimate charge carries over at 50% between rounds.
- Friendly fire off.

**Design notes:** Bomb Defusal is a stretch mode for the competitive audience. It requires a different map style and a longer attention span than the core mobile session. Treat it as a seasonal "Hardcore" playlist, not a launch pillar.

---

## 10. Mode Rotation and Playlists

### 10.1 Launch Playlists

| Playlist | Modes | Notes |
|---|---|---|
| Quick Play | TDM, Chaos Mode | Default; bots allowed |
| Party Chaos | TDM, FFA, CTF, Chaos | Party up to 5; mixed |
| Ranked | TDM, CTF | Seasonal; no bots |
| Custom | All launch modes | Private lobbies, password optional |
| Training | Tutorial, bot TDM | No rewards beyond first-win |

### 10.2 Rotation Rules

- Quick Play rotates maps and modes every match; no immediate repeat.
- Ranked map pool: 7 maps per season, rotating 3 out.
- Chaos Mode has a dedicated playlist during its featured weeks.
- New modes get a limited-time playlist and a reward track.
- Mode selection is never hidden behind a paywall.

### 10.3 Matchmaking by Mode

| Mode | Team Size | Skill Weight | Latency Weight | Party Constraint |
|---|---|---|---|---|
| TDM | 4v4 | High | High | Max 5 (one waits/spectates) |
| FFA | 16 solo | Medium | High | Solo queue; party members queue individually |
| CTF | 4v4 | High | High | Max 5 (one waits/spectates) |
| Chaos | 4v4 | Medium | High | Max 5 (one waits/spectates) |
| Ranked | 4v4 | Very High | Very High | Max 3, within 2 tiers |

---

# PART III ΓÇö MAPS

## 11. Map Design Rules

- **Size:** 70ΓÇô90 m across, 30ΓÇô45 m vertical.
- **Traversal:** 18ΓÇô25 seconds from spawn to center; 8ΓÇô12 seconds between major fight zones.
- **Lanes:** 3 ground lanes + 2 vertical routes minimum.
- **Sightlines:** Maximum 45 m uninterrupted; no spawn-to-spawn sightlines.
- **Cover:** Every 8ΓÇô12 m; waist-high and full-height options.
- **Verticality:** At least two jetpack-only routes and one wall-climb route.
- **Hazards:** Every map has at least two hazard types; all are telegraphed.
- **Spawns:** 3 spawn points per team, 2 exits each, no direct line of sight to objectives.
- **Destructibles:** 30ΓÇô40 per map; enough to change a fight, not enough to flatten the map.
- **Performance:** Γëñ 90k triangles visible, Γëñ 120 draw calls, Γëñ 2 real-time shadow casters on low-end.
- **Readability:** Team-colored lights, clear objective markers, consistent hazard language.
- **No dead ends** longer than 6 m without a vertical escape.
- **No "head glitch"** cover that hides the entire body while allowing fire.

---

## 12. Riftyard

**Theme:** A floating industrial scrap rig moored over the drowned bones of a ruined cargo city: a central magnet-crane tower, stacked shipping containers, maintenance yards and a permanent storm with a cyan rift vortex overhead.  
**Mood:** Industrial playground; the tactical core map; rusted orange and teal containers, hot red compactor glow below the deck, cyan rift lights, storm-soaked gray.

**Layout:**  
The rig is an octagon (35 m apothem) over the water, built around a sunken **Compactor Pit** (9 m apothem, floor at −4.7 m). A central **Magnet Crane Tower** rises out of the pit with four diagonal booms and hanging containers; two ramps climb out of the pit to the east and west. Around the pit sit an inner hub ring, four cardinal spoke lanes and a circular **outer ring lane** (24.4–27.9 m) that links four sector decks: **North Tram Station**, **South Freight Dock**, **West Scrapyard** and **East Maintenance Yard**. An elevated **catwalk wheel** (8.2 m) connects a service hub to four spoke bridges and four outer spans, with hazard rails along every edge. The four diagonal corners outside the octagon are open water.

`
                 NORTH TRAM STATION
                    /  catwalks  \
      WEST SCRAPYARD --  RING  --  EAST MAINTENANCE
          (spawn)      \  PIT   /       (spawn)
                 SOUTH FREIGHT DOCK
     upper catwalk wheel at y = 8.2 m over ring + spokes
`

**Tactical features:**

- **Compactor Pit**: Low central arena around the crane plinth with cover crates, two ramps up to the east/west ring and the red glow marking the drop. Contested risk/reward space.
- **Magnet Crane Tower**: The central mast and plinth block sightlines through the middle; four diagonal booms hang containers over the diagonals at 10–12.6 m, breaking up lines from the ring.
- **Hub and Spokes**: Four cardinal lanes cross between the ring and the pit rim with crates and containers for cover.
- **Sector Decks**: Each sector has its own silhouette and cover — tram canopy, freight gantry and hoppers, scrapyard stacks and scrap piles, maintenance tanks, pipes and crates.
- **Catwalk Wheel**: Four elevated bridges and four outer spans at 8.2 m reachable by jetpack; strong sightlines with exposed rails.
- **Exposed Void Edges**: chamfered outer edges and corners drop into the drowned city; leaving the octagon drains health.

**Hazards:**

- **Compactor / Pit Drop**: falling off the deck into the pit is survivable via the ramps, but the pit floor is in the open under the crane.
- **Exposed Void Edges**: stepping off the octagonal deck into the water is out of bounds (50 HP/s).
- **Crane and Catwalk Geometry**: solid boxes at height; landing on them is possible, bumping their undersides or rails stops movement.
- Design-only for now: timed crusher cycles in the pit and periodic magnet container drops from the booms.

**Spawns:**

- West: x = −27 m at z = −9, −3, 3, 9 (4 TDM points).
- East: x = +27 m at z = −9, −3, 3, 9 (4 TDM points).
- FFA: 16 spawn pads evenly spaced around the outer ring at radius 25.5 m.

**Modes:** TDM, FFA, CTF, Chaos, KOTH.

**Why it works:** Riftyard teaches the core verbs: shoot, jump, jetpack, use cover, avoid the void. The ring-and-spokes deck keeps lanes readable, the sunken pit and crane tower create a contested centre, the sector decks offer flanking cover, and the catwalk wheel rewards vertical play while punishing predictable positioning.

**Implemented in the demo:** the advanced Riftyard arena is generated by `game/ArtSource/maps/riftyard_blockout_build.py` (853 meshes, 22.8k tris) and dressed with photographic PBR materials (ambientCG CC0 sets for deck, steel, rust, crane, hazard and containers) and all 22 optimized user-exported arena models (Riftyard New + Riftyard Old: sector facilities, corner landmarks, pit rift crystal and compactor, mast-top magnetic rotor and rebuilt catwalk module spans — placed at runtime by `RiftyardProps.Build` with triangle-rasterized model collision), a custom storm skybox with cloud deck and cyan rift vortex, trilight ambient, exponential-squared fog, a cool shadow-casting sun, a red compactor glow in the pit and a cyan rift light over the catwalk wheel. Collision is baked from the rendered blockout and model meshes: the octagonal deck heightfield paints every cell intersecting the visible deck (and the playable polygon is expanded half a cell on the diagonal faces so supported deck never deals out-of-bounds damage), the compactor pit floor uses only fully inside cells, both pit ramps are walkable at their real slope in both directions, container and cover columns are heightfield columns, placed models rasterize their actual triangles (low geometry as walkable heightfield, high roofs/jibs as merged overhead boxes), octagonal crane solids and diagonal perimeter rails use convex vertical prisms from their mesh hulls, and the catwalk wheel uses connected boxes with spoke openings cut into the outer-span inner rails; the playable polygon clips the square grid corners so falling off a chamfered edge is out of bounds. Six timed pickups (two Ammo, two Health, two Fuel with a 2 s spawn lock) sit on fixed simulation ids: Health at (−9.8, 0, 9.8) and (9.8, 0, −9.8), Ammo at (−9.8, 0, −9.8) and (9.8, 0, 9.8), Fuel at (0, 0, 20.5) and (0, 0, −20.5). The timed crusher/magnet drop hazards are not simulated yet.

## 13. Ember Spire

**Theme:** A volcanic refinery wrapped around a living caldera. Pipes, molten falls, heat exchangers, and a central drill.  
**Mood:** Orange and black, sparks, steam, industrial drums.

**Layout:**  
A central **Caldera** (low, lethal) surrounded by a ring of catwalks and refinery buildings. East and west spawns are on opposite gantries. A vertical **Drill Tower** in the north provides a high route.

**Tactical features:**

- Caldera rim: narrow ring route with lava on both sides; jetpack saves are possible.
- Drill Tower: 3 levels, strong vertical control, exposed to crossfire.
- Steam vents: launch players 8 m; can be used to rotate.
- Pipe bridges: breakable medium cover; create new sightlines.
- Molten falls: visual hazard that damages if touched.

**Hazards:**

- Lava: 25 DPS + burn.
- Steam vents: 10 damage + launch.
- Drill shockwave: 40 damage + knockback every 20 s.
- Falling slag: telegraphed 1 s, 50 damage.

**Spawns:**

- East: Control Room A/B/C.
- West: Pump Station A/B/C.
- FFA: outer catwalk pads.

**Modes:** TDM, FFA, Chaos, KOTH, Survival.

**Why it works:** It is the "vertical danger" map. Lava punishes sloppy jetpack use, while steam vents reward map knowledge.

---

## 14. Sky Bazaar

**Theme:** A floating market built on tethered airships and awnings. Rope bridges, fabric roofs, cargo balloons, and a central clock tower.  
**Mood:** Teal sky, warm lanterns, flapping cloth, vertigo.

**Layout:**  
Three islands connected by rope bridges: **West Market**, **Clock Tower**, **East Docks**. Below is open sky; above are balloon platforms. Spawns are on the two outer islands.

**Tactical features:**

- Clock Tower: central high ground with a bell that rings before a wind gust.
- Rope bridges: narrow, exposed, can be cut with explosives (respawn after 30 s).
- Awnings: bounce/soft landing surfaces; breakable.
- Cargo balloons: moving platforms that rise/fall on a 15 s cycle.
- Ziplines between islands; one one-way zipline into the enemy spawn area (with a safe landing).

**Hazards:**

- Open sky/void: lethal fall.
- Wind gusts: push players 3 m sideways every 20 s; announced by bell.
- Falling cargo: 60 damage; telegraphed shadow.
- Cut ropes: bridge collapses for 30 s.

**Spawns:**

- West: Market Gate A/B/C.
- East: Dock Crane A/B/C.
- FFA: balloon pads.

**Modes:** CTF, TDM, FFA, Chaos, KOTH.

**Why it works:** The best map for jetpack expression. CTF flags are separated by sky routes, creating dramatic carrier runs.

---

## 15. Glacier Fault

**Theme:** A climate research station split by a glacial rift. Ice caves, shattered domes, frozen waterfalls, and a collapsed bridge.  
**Mood:** White-blue, aurora, breath fog, cracking ice.

**Layout:**  
Two research complexes on either side of a **Glacial Rift**. A central **Frozen Bridge** connects them; lower ice caves provide a flank. A vertical **Aurora Dome** provides high ground.

**Tactical features:**

- Frozen Bridge: wide but slippery; can be broken in sections (150 HP each).
- Ice caves: low route with breakable ice floor over a void.
- Aurora Dome: glass roof; can be shattered to open a vertical route.
- Snowdrifts: soft cover that slows movement.
- Ice slides: fast one-way routes.

**Hazards:**

- Breakable ice: falls into void after 1.5 s.
- Avalanche: 60 damage + push every 45 s in the east lane.
- Blizzard: reduces visibility to 25 m for 20 s; announced.
- Frozen waterfalls: slippery climbable surfaces.

**Spawns:**

- North: Research Dome A/B/C.
- South: Generator Hall A/B/C.
- FFA: ice cave pads.

**Modes:** TDM, CTF, KOTH, Survival.

**Why it works:** Movement friction changes the feel of the same mechanics. The breakable bridge creates strategic destruction.

---

## 16. Neon Undercity

**Theme:** A cyberpunk subway swallowed by the Riftlands. Moving trains, electric rails, holographic ads, and a night market built on the platform.  
**Mood:** Magenta/cyan neon, rain, sparks, reflective floors.

**Layout:**  
Three parallel transit lines: **North Platform**, **Central Tracks**, **South Platform**, connected by overhead walkways and a maintenance tunnel. Trains pass through the central tracks every 30 s.

**Tactical features:**

- Moving trains: instant kill if hit; players can ride the roof for a fast rotation.
- Electric rails: shock hazard; can be disabled for 10 s at a breaker.
- Holographic signs: block line of sight but not movement.
- Maintenance tunnel: low route with tight corners; good for shotguns.
- Overhead walkways: marksman lanes with glass floors (breakable).

**Hazards:**

- Train: lethal; 3 s warning horn and lights.
- Electric rail: 20 damage + shock 0.8 s.
- Collapsing walkway: 40 damage + fall.
- Steam pipe: 10 damage + launch.

**Spawns:**

- North: Platform 1/2/3.
- South: Market Stair A/B/C.
- FFA: track-side alcoves (safe from trains).

**Modes:** TDM, FFA, Chaos, Bomb Defusal.

**Why it works:** The train is a map-wide rhythm. It creates timing windows and dramatic near-misses.

---

## 17. Verdant Ruin

**Theme:** An overgrown temple complex reclaimed by a jungle. Vines, waterfalls, collapsed stone, and glowing relic trees.  
**Mood:** Emerald green, gold light, mist, birds, ancient stone.

**Layout:**  
Three terraces around a central **Sunken Courtyard**. Two side temples provide high ground; a waterfall feeds a lower grotto. Spawns are in the outer courtyards.

**Tactical features:**

- Vine walls: climbable; create vertical routes.
- Collapsing stone: medium destructible; opens new paths.
- Waterfall: blocks vision, extinguishes burn, slows movement.
- Relic trees: pulse healing fruit (20 HP, 30 s respawn) when a player stands in their root circle.
- Sunken courtyard: central objective with two elevated overlooks.

**Hazards:**

- Razor vines: 15 damage + slow.
- Collapsing floor: 40 damage; telegraphed cracks.
- Water current: pushes players toward a waterfall drop.
- Relic pulse: 20 damage AoE every 25 s if the relic is contested.

**Spawns:**

- North: Upper Temple A/B/C.
- South: Grotto Mouth A/B/C.
- FFA: terrace pads.

**Modes:** CTF, KOTH, Survival, TDM.

**Why it works:** It is the "organic" map: verticality comes from vines and trees rather than metal. Supports close-quarters brawls and flanking.

---

## 18. Orbital Junkyard

**Theme:** A debris field around a broken orbital station. Solar panels, cargo pods, and a slowly rotating ring.  
**Mood:** Deep blue, starlight, warning beacons, low gravity.

**Layout:**  
A central **Ring Station** with four spokes, surrounded by floating debris islands. Spawns are in two opposing airlocks. Low gravity changes jump and projectile arcs.

**Tactical features:**

- Low gravity: jump height +40%, fuel regen +20%; projectile arcs flatten.
- Solar panels: breakable cover; reflect laser hazard.
- Cargo pods: moving platforms; can be pushed.
- Ring rotation: the central ring rotates slowly, carrying players on it.
- Void gaps: jetpack required.

**Hazards:**

- Solar flare: 30 damage + blind 1 s every 30 s; warning lights.
- Debris shower: 50 damage; telegraphed.
- Vacuum: no oxygen? Avoid; jetpack works. Void kills.
- Rotating ring: crushing at the spokes.

**Spawns:**

- East Airlock A/B/C.
- West Airlock A/B/C.
- FFA: debris pads.

**Modes:** FFA, TDM, Chaos, KOTH.

**Why it works:** Low gravity is a mode-like modifier baked into a map. It rewards projectile prediction and fuel management.

---

## 19. Sandstorm Foundry

**Theme:** A desert factory built around a colossal mining drill. Conveyors, crucibles, sand vents, and a collapsing smokestack.  
**Mood:** Amber, heat haze, rust, sandstorms.

**Layout:**  
Three production halls around a central **Crucible**. Conveyor belts move players and props. A tall **Smokestack** provides a sniper perch. Spawns are in the loading bays.

**Tactical features:**

- Conveyors: move players 2ΓÇô6 m/s; can be reversed at a control panel.
- Crucible: central hazard; platforms above it.
- Smokestack: 20 m high; exposed ladder and jetpack route.
- Sand vents: launch players upward; obscure vision.
- Crates: light/medium destructible; can be stacked.

**Hazards:**

- Molten metal: 30 DPS + burn.
- Crusher: 120 damage; 12 s cycle.
- Sandstorm: visibility 20 m for 20 s; movement -10%.
- Collapsing smokestack: 80 damage in a line; once per match.

**Spawns:**

- North: Loading Bay A/B/C.
- South: Foundry Gate A/B/C.
- FFA: conveyor alcoves.

**Modes:** TDM, CTF, Payload, KOTH.

**Why it works:** It is the "industrial flow" map. Conveyors and crushers create timing-based combat.

---

## 20. Mirror Gardens

**Theme:** A crystalline garden grown from a shattered observatory. Reflective floors, laser lattices, floating prisms, and teleporters.  
**Mood:** Violet/white, refracted light, glass, hum.

**Layout:**  
A central **Prism Plaza** surrounded by four garden pavilions. Laser beams crisscross the plaza on a cycle. Teleporters connect opposite pavilions.

**Tactical features:**

- Reflective floors: visual only; no actual ray bouncing.
- Laser lattice: 25 damage + burn; can be disabled at a prism.
- Teleporters: two-way, 4 s cooldown, visible destination.
- Prism towers: high ground; breakable glass.
- Floating platforms: move on a 10 s cycle.

**Hazards:**

- Laser beam: 25 damage + burn 2 s.
- Glass shards: 15 damage + slow.
- Prism burst: 40 damage AoE when a tower is destroyed.
- Teleporter instability: 10 damage if used while overloaded.

**Spawns:**

- North: Rose Pavilion A/B/C.
- South: Iris Pavilion A/B/C.
- FFA: outer garden pads.

**Modes:** CTF, KOTH, Chaos, TDM.

**Why it works:** It is the "laser timing" map. Teleporters create flank routes and escape options, but are telegraphed.

---

## 21. Doomheart

**Theme:** The final arena at the center of the Doomstorm. A shattered planet core orbited by floating islands, ringed by a permanent meteor storm.  
**Mood:** Apocalyptic spectacle; black rock, orange core, purple lightning, ash.

**Layout:**  
A central **Doomheart** (giant glowing core) surrounded by five floating islands at different heights. Bridges of debris connect some islands; others require jetpack. Spawns are on two outer ring platforms.

**Tactical features:**

- Moving islands: drift on a 30 s cycle; routes open and close.
- Doomheart pulse: pushes players outward every 15 s; can be used for mobility.
- Meteor storm: telegraphed impacts; creates temporary craters/cover.
- Collapsing bridges: medium destructible; reform after 40 s.
- Gravity wells: small zones that pull players toward the core.

**Hazards:**

- Void: lethal.
- Meteor impact: 120 damage, 6 m radius, 1 s telegraph.
- Doomheart pulse: 20 damage + 10 m knockback.
- Gravity well: pulls players into the core (instant death at center).
- Lightning arc: 30 damage + shock.

**Spawns:**

- Outer Ring A/B/C.
- Lower Ring A/B/C.
- FFA: five island pads.

**Modes:** All modes, including ranked finals.

**Why it works:** Doomheart is the "everything" map: verticality, physics, hazards, and spectacle. It should be the last map in the tutorial campaign and the ranked season finale.

---

## 22. Map Support Matrix

| Map | TDM | FFA | CTF | Chaos | KOTH | Survival | Payload | Bomb |
|---|---|---|---|---|---|---|---|---|
| Riftyard | Γ£ô | Γ£ô | Γ£ô | Γ£ô | Γ£ô | ΓÇö | ΓÇö | ΓÇö |
| Ember Spire | Γ£ô | Γ£ô | ΓÇö | Γ£ô | Γ£ô | Γ£ô | ΓÇö | ΓÇö |
| Sky Bazaar | Γ£ô | Γ£ô | Γ£ô | Γ£ô | Γ£ô | ΓÇö | ΓÇö | ΓÇö |
| Glacier Fault | Γ£ô | ΓÇö | Γ£ô | ΓÇö | Γ£ô | Γ£ô | ΓÇö | ΓÇö |
| Neon Undercity | Γ£ô | Γ£ô | ΓÇö | Γ£ô | ΓÇö | ΓÇö | ΓÇö | Γ£ô |
| Verdant Ruin | Γ£ô | ΓÇö | Γ£ô | ΓÇö | Γ£ô | Γ£ô | ΓÇö | ΓÇö |
| Orbital Junkyard | Γ£ô | Γ£ô | ΓÇö | Γ£ô | Γ£ô | ΓÇö | ΓÇö | ΓÇö |
| Sandstorm Foundry | Γ£ô | ΓÇö | Γ£ô | ΓÇö | Γ£ô | ΓÇö | Γ£ô | ΓÇö |
| Mirror Gardens | Γ£ô | ΓÇö | Γ£ô | Γ£ô | Γ£ô | ΓÇö | ΓÇö | ΓÇö |
| Doomheart | Γ£ô | Γ£ô | Γ£ô | Γ£ô | Γ£ô | Γ£ô | Γ£ô | Γ£ô |

---

## 23. Spawn System

### 23.1 Spawn Point Rules

- Each team has **3 spawn points** per map, each with **2 exits**.
- Spawn rooms are safe zones: no enemy damage for 2 s after spawn, canceled by firing.
- No spawn within **18 m** of a living enemy.
- No spawn with direct line of sight to an objective or enemy spawn.
- Spawn selection weights:
  - 50% nearest to team's contested objective.
  - 30% safest from enemies.
  - 20% random for variety.
- If all spawns are contested, choose the safest and extend protection to **3 s**.

### 23.2 Spawn Flip

- TDM/FFA: spawns shift away from the winning team to prevent spawn traps.
- CTF: spawns shift based on flag ownership; if your flag is stolen, spawn closer to your base.
- Chaos: spawns rotate around the outer ring; never inside an active event zone.

### 23.3 FFA Spawns

- 16 spawn pads distributed around the arena perimeter.
- The local player's selected hero spawns first; the remaining slots cycle through distinct heroes from `heroes.json`.
- Spawn selection excludes any pad within 15 m of an enemy or 10 m of the current leader.
- If no valid pad exists, spawn at the safest pad with 3 s protection.

---

## 24. Map Production Standards

### 24.1 Blockout

- Graybox with correct scale and traversal times.
- Three lanes, two vertical routes, one wall-climb route.
- Test with all movement mechanics, including slide-jump and wall-kick.
- Mark hazard zones and spawn points.

### 24.2 Art Pass

- Modular kits: 4ΓÇô6 wall/floor/roof modules per theme.
- Vertex-colored trims, 2ΓÇô3 tiling materials, emissive accents.
- Team-color lights at spawns and objectives.
- Background skybox/atmosphere card; no expensive volumetric fog on low-end.
- Destructible props authored with pre-fractured meshes.

### 24.3 Lighting

- Baked lightmaps for static geometry.
- 1 real-time directional light maximum on low-end.
- No real-time point lights except hero abilities and projectiles (pooled).
- Emissive materials for neon/hazard readability.
- Fog/atmosphere as a cheap depth cue, not a visibility blocker except scripted events.

### 24.4 Performance

| Metric | Low-end | High-end |
|---|---|---|
| Visible triangles | Γëñ 90k | Γëñ 250k |
| Draw calls | Γëñ 120 | Γëñ 250 |
| Materials | Γëñ 40 | Γëñ 80 |
| Real-time shadow casters | 0ΓÇô1 | 2ΓÇô4 |
| Dynamic props | 12 | 24 |
| Destructibles | 30 | 40 |
| Particle systems | 20 | 40 |
| Texture memory | Γëñ 180 MB | Γëñ 400 MB |

### 24.5 Collision

- Simple collision meshes, never render meshes.
- No collision on decorative foliage.
- Climbable surfaces marked with a `Climbable` tag and visual seam.
- Hazard volumes use triggers, not mesh colliders.
- Moving platforms use kinematic Rigidbodies with server sync.

---

## 25. Mode & Map Acceptance Criteria

- [ ] All 4 launch modes are playable on at least 6 maps.
- [ ] TDM matches end in 6 minutes with a score limit of 30 (runtime launch defaults: 5 minutes, time-based `scoreLimit: 0`).
- [ ] FFA matches support 16 players, use unique hero spawns, and declare the highest kill score at time expiry.
- [ ] CTF flag can be picked up, thrown, returned, and captured.
- [ ] Chaos Mode runs at least 4 events per match without breaking the map.
- [ ] All 10 maps have 3 lanes, 2 vertical routes, and 3 spawn points per team.
- [ ] No spawn has line of sight to an enemy spawn.
- [ ] Every hazard has a 0.5 s telegraph and a counterplay.
- [ ] Every map runs at 30 FPS on the minimum device in a 4v4 bot match.
- [ ] Ranked map pool is 7 maps and rotates each season.
- [ ] Post-launch modes can be added without changing the core netcode.

