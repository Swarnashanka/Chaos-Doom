# 04 — Physics System

**Version:** 1.0  
**Owner:** Gameplay Engineering / Physics Design  
**Depends on:** 01, 02, 08  
**Status:** Approved for prototype

---

## 1. Physics Fantasy

Chaos Doom physics exists to create **readable, funny, skill-expressive consequences**.

The player should be able to predict:

- Where an explosion will throw them.
- Whether a crate will break.
- Whether a body will knock over a barrel.
- Whether a jetpack route is safe.
- Whether a flag can be thrown to a teammate.

The player should **not** need to predict:

- Random physics explosions.
- Unstable objects that jitter or clip.
- Network corrections that teleport them into hazards.
- Bodies that block gameplay after death.

**Rule:** Physics is chaotic in outcome, deterministic in rules.

---

## 2. Physics Stack

| Layer | Choice | Notes |
|---|---|---|
| Engine | Unity 6 PhysX | Mature mobile support |
| Fixed timestep | 1/30 s (server and client simulation) | Matches 30 Hz Fusion tick |
| Max substeps | 2 | Prevent spiral of death on low-end devices |
| Character controller | Custom kinematic capsule + sphere casts | Predictable, network-friendly |
| Props | Rigidbody, server-authoritative | Client interpolation / limited forecast |
| Ragdolls | Local cosmetic Rigidbody chain | No gameplay authority |
| Destructibles | Server HP + pooled debris | Cosmetic fracture on clients |
| Network physics | Fusion 2.1, Server Mode | Dedicated authority, no host advantage |
| Interpolation | 100 ms buffer | 80–120 ms adaptive |
| Extrapolation | 100 ms max | Then snap/fade |
| Lag compensation | 200 ms rewind for hitscan | Server-side history |

**Why 30 Hz physics:** A 60 Hz simulation doubles server CPU and bandwidth for marginal competitive benefit at mobile latencies. Character movement is predicted at render rate; physics props are 30 Hz. High-end clients interpolate to 60/120 FPS.

---

## 3. Collision Layers

| Layer | Contents | Collides with |
|---|---|---|
| 0 Default | World static | All |
| 1 Player | Character capsules | World, props, hazards, projectiles |
| 2 PlayerHitbox | Head/limb hitboxes | Hitscan/projectile casts only |
| 3 Projectile | Bullets, rockets, arrows | World, props, players, shields |
| 4 Prop | Crates, barrels, debris | World, players, props, projectiles |
| 5 Destructible | Breakable cover | World, players, projectiles |
| 6 Hazard | Lava, spikes, kill volumes | Players, props |
| 7 Trigger | Pickups, zones, spawns | Players only |
| 8 Deployable | Turrets, barriers, portals | World, players, projectiles |
| 9 Ragdoll | Cosmetic bodies | World, props only (not players) |
| 10 Camera | Camera collision | World only |
| 11 Spectator | Spectator collision | World only |

**Rules:**

- Ragdolls never collide with living players.
- Projectiles never collide with the shooter's own capsule for the first 0.15 s.
- Deployables do not block player movement unless explicitly designed (Rook's barrier blocks projectiles, not players).
- Hazards do not affect projectiles unless tagged.
- Camera layer ignores props and ragdolls to avoid camera pops.

---

## 4. Character Physics

### 4.1 Capsule

| Parameter | Value |
|---|---|
| Height | 1.8 m (0.95 m sliding) |
| Radius | 0.35 m |
| Mass | 80 kg (gameplay mass, not Rigidbody mass) |
| Step offset | 0.45 m |
| Slope limit | 48° |
| Ground snap | 0.25 m |
| Push force | 4 m/s max |
| Player-player collision | Soft capsule separation, no hard blocking |

Players can push each other gently but cannot body-block a doorway indefinitely. A hard collision would create griefing and netcode jitter.

### 4.2 Kinematic Movement

- Movement is calculated on the server from input, then predicted on the owning client.
- The controller uses capsule casts, not Rigidbody forces, for responsive movement.
- External impulses (explosions, fans, bounce pads) are applied as **velocity additions** to the kinematic controller and decay over time.
- While "launched," the player has reduced steering (35%) for 0.4 s, then full air control.
- The controller never tunnels through walls; continuous collision detection is enabled for fast impulses.

### 4.3 External Impulse Model

```
launch_velocity += impulse_direction * delta_v
launch_decay = 4.0 /s (ground), 1.2 /s (air)
steering_during_launch = 0.35 for 0.4 s, then 1.0
max_launch_speed = 22 m/s horizontal, 18 m/s vertical
```

- Impulses below 1.5 m/s are ignored to prevent jitter.
- Impulses are clamped per source and per frame.
- Falling into a kill volume bypasses launch state.

---

## 5. Explosions

### 5.1 Design Goals

- A rocket at the player's feet should launch them roughly **8–12 m** vertically, costing health.
- A grenade should create a readable "boom" that moves bodies and props.
- Explosions should not randomly one-shot through walls.
- Chain reactions should be spectacular but capped.

### 5.2 Explosion Parameters

Every explosive has:

| Parameter | Meaning |
|---|---|
| `direct_damage` | Damage on a direct hit |
| `max_damage` | Splash damage at center |
| `min_damage_pct` | Minimum splash at edge (25%) |
| `radius` | Max effect radius |
| `core_radius` | Radius of full damage (0.5–1.0 m) |
| `impulse` | Base Δv at center for an 80 kg player |
| `impulse_falloff_exp` | 1.1–1.4 |
| `vertical_bias` | 0.15–0.30 upward bias |
| `self_damage_pct` | 40% |
| `ally_damage_pct` | 0% |
| `ally_impulse_pct` | 50% |
| `los_check` | True for all gameplay explosions |
| `chain_delay` | 0.08–0.15 s |

### 5.3 Damage Formula

```
normalized = clamp((distance - core_radius) / (radius - core_radius), 0, 1)
falloff = (1 - normalized) ^ 1.1
damage = max_damage * max(min_damage_pct, falloff)

if direct_hit:
    damage = direct_damage + max_damage * falloff

if not line_of_sight(center, target):
    damage = 0
```

**Line of sight:** Ray from explosion center to target's chest/center. Static geometry blocks. Destructible cover blocks until destroyed. Deployable shields block if tagged. Other players do **not** block explosion damage (prevents "body shielding" exploits), but they do block the ray for cover? No: players do not block explosions.

### 5.4 Impulse Formula

```
mass_factor = sqrt(80 / max(10, object_mass))
falloff = (1 - normalized) ^ impulse_falloff_exp
delta_v = impulse * falloff * mass_factor * los_factor
delta_v = min(delta_v, 18 m/s)
direction = normalize(target_center - explosion_center)
direction.y += vertical_bias
direction = normalize(direction)
```

- Player mass = 80.
- Light prop mass = 15–30 (flies farther).
- Heavy prop mass = 150–300 (barely moves).
- Ragdoll mass = 60 (flies dramatically).
- `los_factor` = 1.0 with line of sight, 0.25 without (a "pressure wave" nudge), 0 for fully enclosed.

### 5.5 Explosion Sources

| Source | Direct | Splash | Radius | Impulse | Notes |
|---|---|---|---|---|---|
| Frag grenade | 0 | 85 | 5.0 m | 8.0 | 2.0 s fuse |
| Sticky grenade | 0 | 65 | 3.5 m | 7.0 | Sticks, 1.5 s fuse |
| Boomtube rocket | 80 | 70 | 4.0 m | 12.0 | Slow projectile |
| Lobber | 15 | 60 | 3.5 m | 8.5 | Bounces |
| Explosive barrel | 0 | 110 | 5.0 m | 14.0 | Chain reaction |
| Tusk Ground Pound | 0 | 90 | 8.0 m | 9.0 | Hero ult |
| Mara Blast Arrow | 0 | 70 | 4.0 m | 7.5 | Archery |
| Crash Wrecking Ball | 70 | 0 | 2.0 m | 10.0 | Direct collision |
| Doomstorm meteor | 0 | 120 | 6.0 m | 16.0 | Event hazard |

### 5.6 Rocket Jumping

- Self-damage from Boomtube at feet: ~28 HP (70 splash × 40%).
- Self-impulse: ~12 m/s, enough to reach most mid-height platforms.
- Self-knockback is **not** reduced by generic explosion resistance, except Tusk's passive.
- A player at <35 HP who rocket-jumps is gambling; this is intentional.
- Medals: "Rocketeer" for a rocket-jump kill; "Oops" for self-kill.

### 5.7 Chain Reactions

- Explosive props have a **0.1 s** chain delay.
- Max **12** chain reactions per 0.5 s window.
- Chain reactions do not recursively re-trigger the same object.
- The server owns the chain graph; clients see the VFX.
- If a chain reaction kills a player, credit the original trigger owner.

### 5.8 Explosion Network Rules

- Server calculates all damage and impulses.
- Client requests an explosion via ability/weapon fire; server validates ammo, cooldown, line of sight, and range.
- Server broadcasts an `ExplosionEvent` with position, source, radius, and a deterministic seed for VFX.
- Clients play VFX immediately on prediction for their own explosives, then reconcile if the server rejects.
- Rejected explosion: VFX fades, no damage, ammo refunded if server-side; client shows a brief "MISS" or no feedback.

---

## 6. Ragdoll System

### 6.1 Goals

- Deaths feel physical and funny.
- Ragdolls do not affect gameplay.
- Ragdolls are cheap enough for 8-16 player mobile matches.
- Network sync is robust at 150 ms ping.

### 6.2 Rig

**High-end (13 bodies):** pelvis, spine, chest, head, upper arms ×2, lower arms ×2, upper legs ×2, lower legs ×2.  
**Low-end (7 bodies):** pelvis, chest, head, arms ×2 (combined), legs ×2 (combined).

- Joints: CharacterJoint or ConfigurableJoint with limited twist/swing.
- Collision: ragdoll layer, collides with world and props only.
- Mass: total 60 kg, distributed by body part.
- Damping: linear 0.1, angular 0.5.
- Max angular velocity: 20 rad/s.
- Self-collision: off for low-end, on for high-end with reduced pairs.

### 6.3 Death Impulse

```
ragdoll_impulse = final_hit_direction * (4 + damage * 0.08)
                 + explosion_impulse
ragdoll_torque = random_on_unit_sphere * (2 + damage * 0.03)
```

- Clamp initial linear velocity to **18 m/s** and angular velocity to **18 rad/s**.
- Headshots add a small extra spin.
- Explosion deaths use the explosion direction and impulse at the ragdoll position.
- Melee deaths add a lunge direction.
- Void deaths: ragdoll is not spawned; a fade-out and "Doomstorm" effect plays.

### 6.4 Lifecycle

1. Server detects death and broadcasts `DeathEvent` with position, velocity, seed, killer, weapon.
2. Clients spawn a pooled ragdoll at the server position.
3. First **0.5 s** is fully physical and synced only by initial state.
4. After 0.5 s, ragdoll becomes cosmetic; no gameplay collisions.
5. After **3.5 s**, ragdoll fades over 0.5 s and returns to pool.
6. Maximum **6 ragdolls per client**, **8 per server**; oldest is recycled.

### 6.5 Network Strategy

- **Do not sync every bone.** Send spawn state + seed; simulate locally.
- Minor bone position divergence is acceptable because ragdolls are cosmetic.
- If a ragdoll is spawned near a wall, clients may see slight differences; use a 0.2 m spawn offset toward the killer.
- On reconnect, no historical ragdolls are replayed.
- Ragdolls are excluded from hit validation and aim assist.

### 6.6 Performance

| Budget | Low-end | High-end |
|---|---|---|
| Active ragdolls | 3 | 6 |
| Bodies per ragdoll | 7 | 13 |
| Joints per ragdoll | 6 | 12 |
| Colliders per body | 1 capsule/box | 1–2 |
| Update rate | 30 Hz | 30 Hz |
| Solver iterations | 4 | 6 |

If the ragdoll budget is exceeded, the oldest ragdoll is frozen and faded immediately.

### 6.7 Ragdoll Anti-Cheat

- Server clamps death impulse.
- Client cannot spawn ragdolls.
- Ragdoll events are rate-limited to 20 per second per client.
- Ragdolls never deal damage or block movement.

---

## 7. Throwable and Carryable Objects

### 7.1 Object Types

| Type | Mass | Carry | Throw | Gameplay |
|---|---|---|---|---|
| Light crate | 20 kg | Yes | 6–14 m/s | 15 impact damage, breaks |
| Heavy crate | 120 kg | Slow | 3–7 m/s | 40 impact damage, cover |
| Explosive barrel | 60 kg | Yes (slow) | 4–10 m/s | Explodes on impact/health 0 |
| Chaos Core (objective) | 10 kg | Yes | 8–16 m/s | Score/objective |
| Flag | 2 kg | Yes | 6–12 m/s | CTF objective |
| Prop chair | 8 kg | Yes | 8–16 m/s | 8 impact damage, comedic |
| Turret | 80 kg | No | No | Deployable |

### 7.2 Carry Rules

- Pickup range: 2.0 m; hold interact for 0.2 s.
- Carrying a heavy object reduces movement by **20%** and disables jetpack? No; jetpack allowed at **50% fuel efficiency**, creating fun risk. For objectives, flag allows jetpack at 80% efficiency.
- Carrying an object occupies the "interact" hand; the player can still use the sidearm, not the primary.
- Throwing: charge 0.3–1.0 s; release to throw. Trajectory preview is visible to the thrower.
- A thrown object inherits **50%** of the player's velocity.
- Impact damage scales with relative velocity: `damage = clamp((speed - 6) * 4, 0, 40)`.
- Objects can damage the thrower if they explode.

### 7.3 BombSquad-Style Interactions

- Crates can be stacked to reach ledges.
- Barrels can be thrown into groups and shot mid-air.
- A thrown crate can knock a player off a ledge.
- A flag can be thrown to a teammate over a gap.
- A player can catch a thrown light object by pressing interact within 0.3 s and 2 m.
- Objectives are never destroyed by physics, only dropped.

### 7.4 Network Model

- Server owns object state and physics.
- Client sees interpolated position; local thrower gets a visual prediction of the object for 0.3 s, then reconciles.
- Pickup is server-validated: distance, line of sight, object not held, player not carrying.
- Throw is server-validated: charge time, direction, object type, cooldown.
- Impact damage is server-calculated from relative velocity.
- Objects are pooled; max 24 dynamic props per map.

### 7.5 Object Health

| Object | HP | Break Effect |
|---|---|---|
| Light crate | 30 | 5 debris pieces, 10 damage in 1.5 m |
| Heavy crate | 120 | 8 debris pieces, cover removed |
| Barrel | 40 | Explodes (110 damage, 5 m) |
| Chair | 15 | 3 debris pieces |
| Glass panel | 1 | Shatters, no damage |
| Objective | Immune | Cannot be destroyed |

---

## 8. Destructible Props

### 8.1 Tiers

| Tier | HP | Examples | Gameplay Impact | Debris |
|---|---|---|---|---|
| Light | 30 | Crates, chairs, signs, thin glass | Removes soft cover | 3–6 pieces |
| Medium | 120 | Wooden walls, market stalls, fences | Opens sightlines/routes | 6–10 pieces |
| Heavy | 300 | Concrete pillars, cargo containers | Creates permanent breach | 10–14 pieces |
| Indestructible | — | Spawn walls, objective anchors | None | 0 |

### 8.2 Damage Multipliers

| Damage type | Multiplier |
|---|---|
| Bullet | 1.0× |
| Explosive | 1.5× |
| Melee | 1.2× |
| Energy/plasma | 0.8× |
| Hazard | 2.0× |

### 8.3 Destruction Rules

- Destruction is server-authoritative.
- When HP reaches 0, the prop's collider is disabled, a fractured visual spawns, and debris is launched.
- Debris is cosmetic; it does not block players after 1.5 s.
- Debris is pooled; max **120** pieces per match, **12** per prop.
- Light props respawn after **25 s**; medium/heavy do not respawn until match end.
- Destructible props never contain gameplay pickups except scripted map events.
- Destruction can change bot navmesh; bots use dynamic obstacle avoidance.

### 8.4 Fracture Visuals

- Pre-fractured meshes (5–14 chunks) authored per prop.
- Chunks use a single material atlas to reduce draw calls.
- Chunks despawn after 2.5 s.
- Dust VFX and a sound cue confirm destruction.
- On low-end, chunks are replaced by a 0.3 s particle burst and a disappearing mesh.

### 8.5 Network

- Server broadcasts `PropDamaged` and `PropDestroyed` events with prop ID, health, hit direction.
- Clients do not simulate prop destruction independently.
- Late joiners receive the current prop state via snapshot.
- Reconnect restores destroyed state.

### 8.6 Performance Budget

| Metric | Budget |
|---|---|
| Destructible props per map | 40 |
| Active dynamic props | 24 |
| Debris pieces | 120 |
| Debris lifetime | 2.5 s |
| Fracture draw calls | ≤ 6 per destroyed prop |
| Server physics bodies | ≤ 60 active |

---

## 9. Environmental Interactions

### 9.1 Movement Surfaces

| Surface | Effect |
|---|---|
| Ice | -70% friction, +20% slide speed |
| Mud | -30% speed, no slide |
| Water (shallow) | -20% speed, extinguishes burn |
| Water (deep) | Buoyancy, slow ascent, can drown after 8 s? No drowning at launch; jetpack works at 60% |
| Metal grate | Normal; bullets pass through gaps visually only |
| Bouncy gel | 1.5× jump height, no fall damage |
| Climbable vine/cable | Wall climb enabled |
| Conveyor | Adds 2–6 m/s directional force |
| Moving platform | Player inherits platform velocity; jump preserves momentum |

### 9.2 Vertical Interactions

| Object | Effect | Counterplay |
|---|---|---|
| Bounce pad | Launches 10 m up, 4 m forward | Air control; can be destroyed |
| Fan | Updraft 12 m/s, 5 m radius | Ride it; fuel-free ascent |
| Gravity zone | 0.4× gravity for 6 s | Extended airtime; projectiles arc differently |
| Zipline | 12 m/s travel, can shoot while riding | Exposed; can be cut |
| Launch rail | Fixed trajectory, 0.8 s | Predictable; dodge |
| Collapsing platform | Falls after 1.5 s | Cross quickly; jetpack out |

### 9.3 Hazard Interactions

| Hazard | Damage | Physics | Counterplay |
|---|---|---|---|
| Lava | 25 DPS + burn | Upward nudge 2 m/s | Jetpack out, cleanse burn |
| Electric rail | 20 + shock 0.8 s | Small knockback | Dodge through; time it |
| Spikes | 40 + bleed 3 DPS/3 s | Knockback 4 m | Destroy; dodge |
| Crusher | 120 | Crushes ragdoll | Read timing; roll |
| Void | Lethal | None | Stay above; jetpack recovery |
| Steam vent | 10 + launch 8 m | Upward impulse | Use as movement |
| Explosive barrel | 110 + knockback | Chain reaction | Shoot from range |
| Falling crate | 70 + stun 0.4 s | physical | Dodge; break cover |
| Tesla coil | 15/0.5 s in 4 m | Shock | Destroy; avoid |

### 9.4 Kill Volumes and Credit

- Void kill plane: y = -30 m relative to map origin; kills instantly, no ragdoll.
- Lava: kills at 0 HP; ragdoll floats and burns for 1.5 s.
- Crusher: kills instantly at center; ragdoll flattens.
- Credit: last damager within 5 s; otherwise "Doomstorm" hazard credit.
- Environmental multi-kills show a special feed icon.

---

## 10. Objective Physics

### 10.1 Flags (CTF)

- Flag is a carryable object with 2 kg mass.
- Carrier can jetpack at **80% fuel efficiency**; speed -10%.
- Flag can be thrown 6–12 m to a teammate.
- Flag drops on death; returns after **20 s** or when touched by the owning team.
- Flag cannot be destroyed.
- Flag carrier is visible through walls to the enemy team every 3 s (pulse).

### 10.2 Chaos Cores (Chaos Mode)

- Spawn at random event sites.
- Carryable; 10 kg; jetpack at 70% efficiency.
- Deposit at a team bank to score.
- Can be thrown to teammates.
- Drops on death; despawns after 30 s.
- A carried core emits a visible beam to the sky.

### 10.3 Payload (post-launch)

- Payload is a heavy moving platform, not a Rigidbody.
- Players can stand on it, push it, and shoot from it.
- It follows a spline; collision with players is soft.
- Contested state pauses movement.

### 10.4 Bomb (post-launch)

- Bomb is a carryable 15 kg object.
- Can be thrown, dropped, and planted.
- Plant takes 3 s; defuse takes 5 s.
- Bomb physics is server-authoritative; planting locks it to the site.

---

## 11. Physics Networking

### 11.1 Authority

| Object | Authority | Client Prediction | Notes |
|---|---|---|---|
| Player character | Server | Yes, full | Input-driven kinematic |
| Player hitboxes | Server | Visual only | Lag-compensated |
| Projectiles | Server | Visual tracer only | No client hit authority |
| Explosions | Server | Local VFX, no damage | Server event |
| Props | Server | Interpolation + throw preview | No client physics authority |
| Ragdolls | Client cosmetic | Local | Spawn state from server |
| Destructibles | Server | Cosmetic fracture | Server HP |
| Objectives | Server | Visual | Carry/throw server-validated |
| Deployables | Server | Visual | Server HP/cooldowns |

### 11.2 Tick and Send Rates

- Fusion simulation: **30 Hz**.
- Client input send: every tick (30 Hz).
- Server snapshot send: **20 Hz** (every 1.5 ticks; Fusion handles).
- Interpolation buffer: 100 ms adaptive (80–120 ms).
- Extrapolation: 100 ms max, then hold and fade.
- Lag compensation history: 200 ms (6 ticks).
- Hit validation: server rewinds target hitboxes to the shooter's render time, capped at 200 ms.

### 11.3 Client Prediction

- Owning client predicts movement, jump, jetpack, slide, dodge, and ability wind-ups.
- Server reconciles position and state; if error > 1.5 m, snap with a 0.2 s blend.
- Cooldowns are predicted visually but server-authoritative.
- Ammo is predicted; server rejects invalid fire and refunds/rolls back.
- Explosion VFX predicts for local player; damage waits for server.

### 11.4 Physics Props

- Server simulates all gameplay props at 30 Hz.
- Clients interpolate; prediction is limited to the object the local player is holding/throwing.
- Forecast physics is **not** used for gameplay props at launch; CPU/battery cost is too high for low-end mobile.
- Ragdolls and debris use local physics with no network correction after spawn.
- A held prop is visually attached to the player hand on the owning client; server validates the hold.

### 11.5 Bandwidth Budget

| Category | Per Client |
|---|---|
| Player states | 8–12 KB/s |
| Projectiles | 4–8 KB/s |
| Props | 4–6 KB/s |
| Events (abilities, explosions) | 2–4 KB/s |
| Voice (optional) | 2–4 KB/s |
| **Total gameplay** | **20–30 KB/s** |
| Target ceiling | 40 KB/s |

At 8-player TDM scale, server egress is roughly 160–240 KB/s per match, plus overhead. With 1,000 matches, 160–240 MB/s egress at peak; a full 16-player FFA match roughly doubles it. This is a real infrastructure cost and is included in the capacity model.

### 11.6 Physics Anti-Cheat

- Client cannot apply impulses to other players or props.
- Client cannot spawn or destroy props.
- Server validates pickup distance, throw charge, object mass, and impact speed.
- Server clamps player velocity to 22 m/s horizontal / 18 m/s vertical.
- Server validates explosion line of sight, range, and cooldown.
- Server rejects more than 2 explosions per second per player.
- Server tracks "physics kill" patterns for anomalies (e.g., impossible crate speed).
- Replay recording captures server events, not client physics claims.

---

## 12. Physics Tuning and Playtest Metrics

### 12.1 Metrics to Capture

- Average explosion launch distance by source.
- Player deaths caused by physics hazards.
- Rocket-jump success rate and self-kill rate.
- Ragdoll spawn rate and average lifetime.
- Prop destruction per match.
- "Physics jank" reports per 1,000 matches.
- Network correction magnitude (position error).
- Server physics CPU per match.

### 12.2 Target Ranges

| Metric | Target |
|---|---|
| Rocket jump height | 8–12 m |
| Frag grenade launch at 2 m | 5–8 m |
| Barrel chain reactions per match | 2–5 |
| Ragdoll deaths per match | 20–35 |
| Physics-related bug reports | < 5 per 1,000 matches |
| Server physics CPU | < 15% of one core per match |
| Client physics CPU (low-end) | < 2 ms/frame |
| Position correction > 1.5 m | < 1% of ticks |

### 12.3 Tuning Levers

1. Explosion impulse (`impulse`) — first lever for "feel."
2. Vertical bias — controls how "floaty" launches feel.
3. Mass factor — controls prop comedy.
4. Ragdoll damping — controls floppiness.
5. Prop friction/restitution — controls stacking and sliding.
6. Launch steering — controls recovery and counterplay.

---

## 13. Physics Acceptance Criteria

- [ ] A rocket at the player's feet launches them 8–12 m without killing them from full HP.
- [ ] A frag grenade at 2 m launches a player 5–8 m.
- [ ] Explosions do not damage through solid walls.
- [ ] Barrels chain-react with a visible 0.1 s delay.
- [ ] A thrown crate can knock a player off a ledge.
- [ ] Ragdolls sync acceptably at 150 ms ping and never block gameplay.
- [ ] Light, medium, and heavy destructibles behave differently.
- [ ] Void, lava, spikes, crushers, fans, and bounce pads are readable and telegraphed.
- [ ] Physics props never jitter for more than 0.5 s after coming to rest.
- [ ] Low-end device maintains 30 FPS with 3 ragdolls and 60 debris pieces.
- [ ] Server rejects invalid pickup, throw, explosion, and damage events.
- [ ] Replays reproduce physics events from server data, not client claims.
