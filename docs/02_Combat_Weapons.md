# 02 — Combat & Weapons

**Version:** 1.0  
**Owner:** Combat Design  
**Depends on:** 01, 04  
**Status:** Approved for prototype

---

## 1. Combat Philosophy

Chaos Doom combat is **mobile-first, movement-led, and readable**. The player should always understand:

1. What hit them.
2. Where it came from.
3. What they can do about it.
4. Why they died.

The combat system rewards **tracking, positioning, cooldown discipline, and physics creativity** — not loadout rarity or account power.

### 1.1 Combat Rules

- **No weapon rarity stats.** A common skin and a legendary skin have identical damage.
- **No weapon levels that increase power.** Mastery is cosmetic and status-only.
- **No hero stat progression.** All heroes are balanced at their base stats.
- **No purchasable ammo, armor, or damage.**
- **Server-authoritative hit validation.** The client sends inputs; the server resolves damage.
- **Readable TTK.** Most fights last 0.6–1.4 seconds; reaction and aim matter, but there is time to respond.
- **Explosions are telegraphed.** Audio, VFX, and a brief pre-fire glow precede high-damage explosives.

---

## 2. Damage Model

### 2.1 Hit Zones

| Zone | Multiplier | Notes |
|---|---|---|
| Head | 1.5× (1.75× marksman, 2.0× sniper) | Smaller hitbox; not a one-shot for most weapons |
| Torso | 1.0× | Default |
| Limbs | 0.85× | Prevents "toe-shot" frustration |
| Shield / deployable | 1.0× | Separate HP pool |
| Behind (assassination) | 1.5× melee only | Specific heroes/abilities |

### 2.2 Range Falloff

- **Hitscan:** full damage within optimal range; linear falloff from optimal to maximum; minimum 60% damage.
- **Projectile:** full damage within optimal range; linear falloff to 70%; no minimum below 50%.
- **Explosive:** direct hit full; splash linear falloff from center to radius, minimum 25%.
- **Shotgun:** per-pellet falloff; at max range each pellet deals 35% damage.

### 2.3 Shots-to-Kill and TTK Formula

```
shots_to_kill = ceil(target_HP / damage_per_shot)
ttk_seconds = (shots_to_kill - 1) × (60 / RPM) + first_shot_delay
```

For burst weapons, add burst recovery time. For charge weapons, add charge time. For projectiles, add travel time at the engagement range.

### 2.4 TTK Bands vs 200 HP

| Band | TTK | Weapons |
|---|---|---|
| Fast | 0.6–0.9 s | Shotgun (close), sniper headshot, SMG (close), DMR headshots |
| Standard | 0.9–1.3 s | Assault rifle, DMR body, needler, arc coil |
| Slow | 1.3–1.8 s | LMG, ricochet, grenade launcher |
| Burst | 1.0–1.5 s | Rocket direct + splash, pulsebow full charge |

No primary weapon should kill a full-HP tank in under 1.0 s without a headshot or setup. No weapon should require more than 3.0 s of sustained fire against a 200 HP target.

### 2.5 Accuracy Model

Each weapon has:

- **Base spread** (degrees).
- **Bloom per shot** (degrees).
- **Max bloom** (degrees).
- **Bloom recovery** (degrees/second).
- **Movement penalty** (multiplier).
- **Air penalty** (multiplier).
- **ADS multiplier** (usually 0.35–0.7).

```
final_spread = (base_spread + current_bloom) × movement_multiplier × air_multiplier × ads_multiplier
```

- Hip-fire is viable but less accurate.
- ADS reduces spread and movement speed.
- Airborne firing increases spread by 10–30%.
- Aim assist is strongest at close range and weak at long range.

### 2.6 Recoil

- Vertical recoil per shot: 0.2–1.2°.
- Horizontal recoil: random within ±0.4°.
- Recoil recovery: 8–14°/s after 0.25 s.
- Visual recoil is separate from aim recoil; the reticle reflects the true aim point.
- Controller/touch players can compensate by pulling down; no "perfect" pattern memorization required.

### 2.7 Friendly Fire and Self-Damage

| Source | Enemy | Ally | Self |
|---|---|---|---|
| Bullets / melee | 100% | 0% | 0% |
| Direct explosive | 100% | 0% damage, 50% knockback | 40% damage |
| Splash explosive | 100% | 0% damage, 50% knockback | 40% damage |
| Environmental hazard | 100% | 100% | 100% |
| Fall / void | Lethal | Lethal | Lethal |

Friendly fire is off to reduce griefing and make chaotic AoE fun. Knockback still applies to allies at half force, enabling saves and accidental comedy.

### 2.8 Damage Attribution

- Last damaging player within **5 seconds** gets the kill.
- If a hazard kills, the last player who damaged the victim within 5 s gets credit; otherwise the hazard gets credit.
- Assists: any player who dealt ≥20% of the victim's max HP or applied a crowd-control effect within 5 s.
- Self-kills count as a death and grant no score; they do not grant enemy score except in FFA, where they subtract 1 point (minimum 0).

---

## 3. Loadout

### 3.1 Slots

| Slot | Options | Notes |
|---|---|---|
| Primary | 12 weapons | 1 equipped |
| Sidearm | M1 Tap pistol | Universal, always available |
| Melee | Rift Fist (cosmetic variants) | Universal |
| Grenade | Frag, Flash, Sticky | 1 equipped |
| Ability 1 | Hero-specific | |
| Ability 2 | Hero-specific | |
| Ultimate | Hero-specific | Charges over time and combat |

### 3.2 Loadout Rules

- Players can change loadout **before matchmaking** and during hero select.
- No loadout changes mid-match except weapon swap between primary and sidearm.
- Two identical primaries are not allowed.
- All weapons are unlocked at account level 1 for fairness; mastery is cosmetic.
- Grenade choice is a tactical trade-off, not a power upgrade.

### 3.3 Ammo and Pickups

- Reserve ammo: infinite.
- Magazine reload only; no ammo count management beyond reloads.
- Ammo pickups restore one magazine for primary and sidearm, plus one grenade.
- Ammo pickup respawn: 25 s.
- Health pickup: 50 HP, 20 s respawn.
- Fuel pickup: 50 fuel, 18 s respawn, placed on vertical routes.
- Pickups are not contestable by enemies in the first 2 s after spawn (visual lock).

---

## 4. Primary Weapons

### 4.1 Weapon Roster Overview

| # | Weapon | Type | Role | Damage | RPM | Mag | Reload | Optimal / Max Range | Move |
|---|---|---|---|---|---|---|---|---|---|
| 1 | VK-7 Chatter | Hitscan AR | All-round | 14 | 600 | 30 | 1.8 s | 25 / 45 m | 100% |
| 2 | Pocket Storm | Hitscan SMG | Aggressive | 9 | 900 | 36 | 1.5 s | 12 / 24 m | 105% |
| 3 | Double Trouble | Hitscan shotgun | Close burst | 12×9 | 80 | 6 | 2.2 s | 7 / 15 m | 95% |
| 4 | Longlook | Hitscan DMR | Mid-long | 42 | 180 | 10 | 2.0 s | 35 / 55 m | 95% |
| 5 | Naildriver | Hitscan LMG | Suppression | 11 | 720 | 60 | 3.6 s | 28 / 45 m | 85% |
| 6 | Whisper | Hitscan sniper | Long pick | 110 | 40 | 4 | 2.8 s | 45 / 70 m | 78% |
| 7 | Pulsebow | Projectile charge | Skill shot | 30–110 | 40 charge | 5 | 2.0 s | 20 / 45 m | 95% |
| 8 | Ricochet | Projectile bounce | Area control | 68 | 90 | 5 | 1.8 s | 18 / 35 m | 100% |
| 9 | Needler | Projectile homing | Mobile pressure | 8×3 burst | 270 burst | 30 | 1.9 s | 15 / 30 m | 102% |
| 10 | Arc Coil | Projectile chain | Anti-group | 100 + 25 chain | 45 | 4 | 2.2 s | 20 / 35 m | 98% |
| 11 | Boomtube | Explosive rocket | Burst / mobility | 80 + 70 splash | 35 | 1 | 2.6 s | 4 m splash / 40 m | 90% |
| 12 | Lobber | Explosive GL | Zone denial | 60 splash | 50 | 4 | 2.4 s | 3.5 m splash / 30 m | 92% |

**Note:** "RPM" for charge/burst weapons is the effective cycle rate. See individual entries.

---

### 4.2 VK-7 "Chatter" Assault Rifle

**Fantasy:** The dependable chaos stick.  
**Appearance:** Boxy, scarred rifle with a glowing ammo window and a wire stock. Fires amber tracers.

| Stat | Value |
|---|---|
| Damage | 14 (21 head) |
| RPM | 600 |
| Magazine | 30 |
| Reload | 1.8 s |
| Range | 25 m optimal, 45 m max |
| Falloff | 100% → 60% |
| Spread | 0.6° base, +0.12° per shot, max 2.2°, recovery 5°/s |
| Recoil | 0.45° vertical, ±0.2° horizontal |
| ADS | 0.55× spread, 75% move speed |
| Move speed | 100% |
| TTK vs 200 HP | 1.4 s body, 0.9 s with headshots |
| Shots to kill | 15 body, 10 head |

**Balance:** The baseline. If a weapon feels unfair, compare it to Chatter's TTK and effective range. Strong but not dominant at any single range.

---

### 4.3 Pocket Storm SMG

**Fantasy:** A caffeinated wasp.  
**Appearance:** Folded PDW with a storm-cloud paint job and a side-mounted magazine.

| Stat | Value |
|---|---|
| Damage | 9 (12.6 head) |
| RPM | 900 |
| Magazine | 36 |
| Reload | 1.5 s |
| Range | 12 m optimal, 24 m max |
| Falloff | 100% → 55% |
| Spread | 1.1° base, +0.10° per shot, max 3.0°, recovery 7°/s |
| Recoil | 0.25° vertical, ±0.25° horizontal |
| ADS | 0.7× spread, 85% move speed |
| Move speed | 105% |
| TTK vs 200 HP | 1.47 s body, 1.0 s head |
| Shots to kill | 23 body, 16 head |

**Balance:** Best in close quarters and while moving. Falls off hard beyond 18 m. Rewards flanking and aggressive jetpack play.

---

### 4.4 Double Trouble Shotgun

**Fantasy:** A double-barreled argument ender.  
**Appearance:** Two fat barrels wrapped in duct tape and a hazard-striped stock.

| Stat | Value |
|---|---|
| Damage | 9 × 12 pellets (108 max) |
| RPM | 80 |
| Magazine | 6 |
| Reload | 2.2 s (shell-by-shell, can fire during reload after 0.4 s) |
| Range | 7 m optimal, 15 m max |
| Falloff | Pellet damage 100% → 35% |
| Spread | 6° cone, tighter 4° while ADS |
| Recoil | 2.2° vertical |
| ADS | 0.8× spread, 80% move speed |
| Move speed | 95% |
| TTK vs 200 HP | 0.75 s with 2 clean close-range shots |
| Shots to kill | 2 at ≤8 m, 3 at 12 m |

**Balance:** Devastating in a phone booth, useless in the open. The slug-like range makes it a skill check for jetpack duels. Firing both barrels? No; single trigger, 0.75 s cycle.

---

### 4.5 Longlook DMR

**Fantasy:** A precision instrument with a grudge.  
**Appearance:** Long, slim rifle with a floating scope and a wooden thumbhole stock.

| Stat | Value |
|---|---|
| Damage | 42 (73.5 head) |
| RPM | 180 |
| Magazine | 10 |
| Reload | 2.0 s |
| Range | 35 m optimal, 55 m max |
| Falloff | 100% → 65% |
| Spread | 0.25° base, +0.5° per shot, max 2.0°, recovery 4°/s |
| Recoil | 1.1° vertical |
| ADS | 0.3× spread, 65% move speed |
| Move speed | 95% |
| TTK vs 200 HP | 1.33 s body, 0.67 s head |
| Shots to kill | 5 body, 3 head |

**Balance:** Punishes exposed players at mid-long range. Weak against jetpack rushers who close distance; requires support from teammates.

---

### 4.6 Naildriver LMG

**Fantasy:** "Suppressing fire" as a personality.  
**Appearance:** Boxy industrial gun with a chain of glowing nails and a carry handle.

| Stat | Value |
|---|---|
| Damage | 11 (15.4 head) |
| RPM | 720 |
| Magazine | 60 |
| Reload | 3.6 s |
| Range | 28 m optimal, 45 m max |
| Falloff | 100% → 60% |
| Spread | 1.3° base, +0.08° per shot, max 2.8°, recovery 4°/s |
| Recoil | 0.35° vertical, ±0.3° horizontal |
| ADS | 0.5× spread, 55% move speed |
| Move speed | 85% |
| TTK vs 200 HP | 1.58 s body, 1.17 s head |
| Shots to kill | 19 body, 13 head |

**Balance:** Good for locking down a lane or covering an objective. Slow reload and movement make it a commitment. The 60-round magazine allows sustained pressure but not infinite suppression.

---

### 4.7 Whisper Sniper

**Fantasy:** One breath. One shot. One very confused ragdoll.  
**Appearance:** A rail-thin rifle with a folding tripod and a whisper-quiet muzzle brake.

| Stat | Value |
|---|---|
| Damage | 110 (220 head) |
| RPM | 40 |
| Magazine | 4 |
| Reload | 2.8 s |
| Range | 45 m optimal, 70 m max |
| Falloff | 100% → 75% |
| Spread | 0.05° base, 1.5° max bloom while moving |
| Recoil | 2.8° vertical |
| ADS | 0.15× spread, 45% move speed; scope 4× |
| Move speed | 78% |
| TTK vs 200 HP | 1.5 s body (2 shots), instant headshot on 175–200 HP |
| Shots to kill | 2 body, 1 head |

**Balance:** Headshots are lethal but require precision. Body shots are slow to follow up. The scope glint is visible to enemies within 40 m, giving counterplay. No quickscoping exploit: 0.25 s scope-in time.

---

### 4.8 Pulsebow

**Fantasy:** A charged energy bow that turns patience into a rail of light.  
**Appearance:** A curved rift-metal bow with a string of blue plasma; arrows are solid light.

| Stat | Value |
|---|---|
| Damage | 30 (uncharged) → 110 (fully charged) |
| Charge time | 0.65 s to full |
| Fire rate | 40 effective RPM |
| Magazine | 5 cells |
| Reload | 2.0 s |
| Range | 20 m optimal, 45 m max |
| Projectile speed | 60 m/s |
| Headshot | 1.75× |
| Move speed | 95% while charging |
| TTK vs 200 HP | 2 full-charge body shots (≈1.5 s), 2 headshots (≈1.5 s) |

**Balance:** High skill, high reward. The charge glow and hum reveal the player. Projectile travel requires leading. Reward: charged headshots can delete squishy heroes.

---

### 4.9 Ricochet Disc Launcher

**Fantasy:** Bank shots are a personality.  
**Appearance:** A chunky disc gun with a spinning gyro and neon edge lights.

| Stat | Value |
|---|---|
| Damage | 68 (102 head) |
| RPM | 90 |
| Magazine | 5 discs |
| Reload | 1.8 s |
| Range | 18 m optimal, 35 m max |
| Projectile speed | 32 m/s |
| Bounces | 3 surfaces, 15% damage loss per bounce |
| Move speed | 100% |
| TTK vs 200 HP | 1.33 s body (3 hits), 0.67 s head (2 hits) |

**Balance:** Excels in tight corridors and around objectives. Bounces make it unpredictable but skill-testing. Not a sniper; projectiles are dodgeable.

---

### 4.10 Needler

**Fantasy:** A swarm of angry neon wasps.  
**Appearance:** A pod-style launcher with three glowing needles and a humming targeting lens.

| Stat | Value |
|---|---|
| Damage | 8 × 3 needles per burst (24) |
| Burst rate | 270 RPM (0.222 s between bursts) |
| Magazine | 30 needles (10 bursts) |
| Reload | 1.9 s |
| Range | 15 m optimal, 30 m max |
| Lock-on | 1.2 s within 30° cone and 30 m; homing turn rate 90°/s |
| Projectile speed | 28 m/s |
| Headshot | 1.3× |
| Move speed | 102% |
| TTK vs 200 HP | 1.8 s body (9 bursts), 1.3 s head (7 bursts) |

**Balance:** Strong against jetpack players due to homing, weak against cover. Lock-on is broken by line-of-sight loss. The needles are visible and can be dodged at range.

---

### 4.11 Arc Coil

**Fantasy:** A chain reaction in a barrel.  
**Appearance:** A tesla-coil rifle with exposed copper rings and a blue arc between prongs.

| Stat | Value |
|---|---|
| Damage | 100 direct; 25 chain to up to 2 targets within 6 m |
| RPM | 45 |
| Magazine | 4 |
| Reload | 2.2 s |
| Range | 20 m optimal, 35 m max |
| Projectile speed | 30 m/s |
| Chain | 25 damage, 40% falloff per jump, no chain off deployables |
| Headshot | 1.25× |
| Move speed | 98% |
| TTK vs 200 HP | 1.33 s body (2 direct hits); chain accelerates multi-target fights |

**Balance:** Anti-group weapon. Excellent against supports and clustered teams. Weak in 1v1. Chain lightning is a clear visual arc, so enemies can spread.

---

### 4.12 Boomtube Rocket Launcher

**Fantasy:** The reason ragdolls exist.  
**Appearance:** A fat tube with a hazard-yellow muzzle and a hand-painted "OOPS" sticker.

| Stat | Value |
|---|---|
| Direct damage | 80 |
| Splash damage | 70 max, 4 m radius, min 25% |
| Fire rate | 35 RPM |
| Magazine | 1 |
| Reload | 2.6 s |
| Projectile speed | 26 m/s |
| Self-damage | 40% |
| Self-knockback | 100% (reduced by Tusk passive) |
| Move speed | 90% |
| TTK vs 200 HP | 1.7 s (2 direct hits); one direct + splash (150) kills ≤150 HP |

**Balance:** High burst, low uptime. The projectile is slow and visible; dodging is possible. Rocket jumping is intentional but costs ~28 HP and leaves the player vulnerable.

---

### 4.13 Lobber Grenade Launcher

**Fantasy:** The floor is a suggestion.  
**Appearance:** A break-action launcher with a drum of round, smiling bombs.

| Stat | Value |
|---|---|
| Splash damage | 60 max, 3.5 m radius, min 25% |
| Direct hit | +15 impact damage |
| Fire rate | 50 RPM |
| Magazine | 4 |
| Reload | 2.4 s |
| Projectile speed | 22 m/s |
| Bounce | 2 surfaces |
| Self-damage | 40% |
| Move speed | 92% |
| TTK vs 200 HP | 2.4 s (3 direct/splash hits) |

**Balance:** Area denial and objective pressure. Slow projectiles reward prediction. Strong against grouped enemies and deployables, weak against airborne targets.

---

## 5. Sidearm, Melee, and Grenades

### 5.1 M1 Tap Pistol

Universal sidearm. Reliable, accurate, and always available.

| Stat | Value |
|---|---|
| Damage | 22 (35 head) |
| RPM | 300 |
| Magazine | 12 |
| Reload | 1.2 s |
| Range | 20 m optimal, 35 m max |
| Spread | 0.5° base, 1.8° max |
| Move speed | 100% |
| TTK vs 200 HP | 2.0 s body, 1.3 s head |

The sidearm is intentionally weaker than primaries but provides a fighting chance during reloads and lets players finish kills without reloading a sniper.

### 5.2 Rift Fist Melee

| Attack | Damage | Range | Cooldown | Notes |
|---|---|---|---|---|
| Light 1 | 22 | 1.8 m | 0.35 s | Small lunge |
| Light 2 | 22 | 1.8 m | 0.35 s | Chain combo |
| Light 3 | 35 | 2.0 m | 0.6 s | Knockback finisher |
| Heavy | 50 | 2.2 m | 1.2 s | Hold melee; breaks shields; 0.2 s wind-up |
| Air slam | 40 | 2.5 m radius | 1.0 s | Downward spike; only from >4 m height |

Melee hits grant **8% ultimate charge**; melee kills grant **15%**. Melee cannot one-shot a full-health hero.

### 5.3 Grenades

| Grenade | Damage | Radius | Fuse | Effect | Cooldown |
|---|---|---|---|---|---|
| Frag | 85 max (25 min) | 5 m | 2.0 s | Knockback | 18 s |
| Flash | 0 | 6 m cone | 1.2 s | Blind 1.8 s, aim assist off | 20 s |
| Sticky | 65 max | 3.5 m | 1.5 s after stick | Sticks to players/props; 15% slow | 20 s |

Grenade throws are charged: tap for 8 m, hold for 20 m. The arc preview is visible to the player only. Grenades can be cooked; cooking beyond fuse causes a self-hit.

---

## 6. Environmental Hazards in Combat

| Hazard | Damage | Effect | Counterplay |
|---|---|---|---|
| Lava / magma | 25 DPS | Burn, 20% slow | Jetpack out; avoid low ground |
| Electric rail | 20 instant + shock 0.8 s | Ability lockout | Time traversal; dodge through |
| Spike wall | 40 | Knockback + bleed 3 DPS for 3 s | Dodge; destroy with explosives |
| Crusher | 120 | Lethal if caught at center | Read timing; roll |
| Void | Lethal | Instant death, no ragdoll | Stay above; jetpack recovery |
| Explosive barrel | 110 | 5 m radius, chain reaction | Shoot from range |
| Steam vent | 10 + launch | Vertical boost / knockback | Use as a movement tool |
| Fan | 0 | Pushes players/props | Ride or resist; fuel management |
| Falling crate | 70 | Stun 0.4 s | Dodge; break cover |

Hazards are **telegraphed** with sound, light, and animation at least 0.5 s before activation. One-shot hazard kills are reserved for clearly marked void/lethal zones.

---

## 7. Weapon Balance Framework

### 7.1 Power Budget (100 points)

Every primary gets a budget across five axes. No weapon should exceed 115 points total.

| Axis | Weight | Description |
|---|---|---|
| Damage / TTK | 30 | Raw lethality at optimal range |
| Range | 20 | Effective engagement distance |
| Ease of use | 20 | Spread, recoil, projectile speed, aim assist |
| Mobility | 15 | Move speed and handling |
| Utility | 15 | Explosion, chain, bounce, homing, area denial |

Example budgets:

| Weapon | Damage | Range | Ease | Mobility | Utility | Total |
|---|---|---|---|---|---|---|
| Chatter AR | 25 | 22 | 25 | 20 | 10 | 102 |
| Pocket Storm | 24 | 10 | 18 | 25 | 10 | 87 |
| Double Trouble | 35 | 5 | 12 | 18 | 15 | 85 |
| Longlook | 28 | 26 | 18 | 18 | 10 | 100 |
| Naildriver | 22 | 24 | 22 | 10 | 15 | 93 |
| Whisper | 38 | 30 | 8 | 8 | 10 | 94 |
| Pulsebow | 30 | 20 | 12 | 18 | 20 | 100 |
| Ricochet | 24 | 14 | 16 | 20 | 24 | 98 |
| Needler | 20 | 14 | 22 | 22 | 20 | 98 |
| Arc Coil | 26 | 16 | 16 | 20 | 22 | 100 |
| Boomtube | 34 | 12 | 14 | 12 | 28 | 100 |
| Lobber | 26 | 12 | 16 | 14 | 30 | 98 |

### 7.2 Balance Levers (in order of preference)

1. **Cooldown / reload / fire rate** — changes DPS without changing feel.
2. **Spread / projectile speed** — changes effective range and skill.
3. **Damage falloff** — changes range identity.
4. **Magazine size** — changes uptime.
5. **Base damage** — last resort; changes TTK breakpoints.
6. **Utility strength** — last resort for explosive/chain weapons.

### 7.3 Balance Cadence

- **Weekly:** review telemetry for pick rate, win rate, damage per life, TTK distribution.
- **Biweekly:** tune one or two outliers via remote config if possible; otherwise patch.
- **Seasonal:** larger reworks with clear patch notes.
- **Emergency:** disable a game-breaking weapon/hero via remote kill switch, then fix.

### 7.4 Telemetry to Track

- Pick rate by mode, map, rank, and input type.
- Win rate adjusted for player skill.
- Average damage per match and per life.
- Average TTK and shots-to-kill.
- Headshot rate.
- Self-kill rate (explosives).
- Weapon mastery distribution.
- Player reports for "unfair" weapons.

No balance decision is made from win rate alone; pick rate and skill curve matter.

---

## 8. Weapon Progression

### 8.1 Mastery Levels

Each weapon has 20 mastery levels. XP is earned by using the weapon:

| Action | Weapon XP |
|---|---|
| Damage dealt | 1 XP per 10 damage |
| Kill | 25 XP |
| Assist | 10 XP |
| Headshot kill | +15 XP |
| Objective capture/defend | 20 XP |
| Match completion | 20 XP |
| Winner bonus | 20 XP |

Mastery XP requirements:

```
XP_to_next(L) = 500 + 250 × (L - 1)
```

Total to level 20: 52,250 XP (roughly 60–80 matches with focused use).

### 8.2 Mastery Rewards (Cosmetic Only)

| Level | Reward |
|---|---|
| 2 | Weapon charm |
| 5 | Common skin |
| 8 | Kill counter banner |
| 10 | Rare skin |
| 12 | Emote (weapon inspect) |
| 15 | Epic skin |
| 18 | Animated weapon charm |
| 20 | Legendary "Mastery" skin + profile badge |

No stat bonuses. Mastery is visible prestige.

### 8.3 Weapon Skins

- Skins change materials, VFX color, and sound pitch, but not silhouette.
- Competitive readability rule: no skin can make a weapon look like a different weapon class.
- Tracer colors are team-friendly: ally tracers are cyan/white; enemy tracers are orange/red.
- Skin rarity is cosmetic; no gameplay effect.

---

## 9. Combat Acceptance Criteria

- [ ] All 12 primaries have a distinct range/role identity.
- [ ] No primary kills a 300 HP tank in under 1.0 s without a headshot or setup.
- [ ] TTK vs 200 HP falls within 0.6–1.8 s for all primaries at optimal range.
- [ ] Shotgun is dominant inside 8 m and weak beyond 15 m.
- [ ] Sniper headshot kills 175–200 HP heroes; body shots require two hits.
- [ ] Explosive self-damage enables rocket jumps without self-deleting from full HP.
- [ ] Friendly fire is off, but ally knockback works.
- [ ] Aim assist does not lock onto enemies through walls.
- [ ] Every weapon has a clear audio signature.
- [ ] Mastery rewards are cosmetic only.
- [ ] Damage, reloads, and hit validation are server-authoritative in online play.

---

## 10. Implemented Weapon Handling (M2)

The Unity demo and the engine-independent core now implement the M2 weapon-handling
slice of this document:

- **Primary / sidearm slots:** every combatant carries a primary weapon and the
  M1 Tap sidearm (`weapon.m1_tap`, the 13th row in `weapons.json` with
  `"slot": "Sidearm"`). Swapping takes 0.45 s, cancels an in-progress reload and
  locks firing and melee until the raise completes; respawn resets to the primary
  with full magazines.
- **Controls:** desktop uses `1` / `2` to select primary / sidearm, `Tab` to
  toggle, `V` for Rift Fist (tap = light, hold = heavy wind-up), `G` held to
  cook / released to throw the grenade, and `C` for the airborne air slam;
  touch adds `SWAP`, `MELEE`, `GRENADE` and `SLAM` buttons beside the existing
  movement, fire, reload and ability cluster.
- **Rift Fist:** the three light attacks (22 / 22 / 35 damage,
  1.8 / 1.8 / 2.0 m, 0.35 / 0.35 / 0.6 s cooldown, 0.7 s combo window, 55 degree
  cone, 0.35 m lunge, 2.5 m step-3 knockback) are simulated in `MatchSimulation`,
  plus the heavy strike (0.2 s hold wind-up, 50 damage, 2.2 m, 1.2 s cooldown,
  breaks shields, 0.5 m lunge) and the air slam (C while more than 4 m above
  support, spikes down on landing for 40 damage in a 2.5 m radius, 1.0 s
  cooldown). Hits grant +8% ultimate and kills +15%, and damage dealt feeds
  ultimate charge.
- **Grenades, explosives and pickups:** every loadout carries one of Frag,
  Flash or Sticky (assigned by roster index). Lobber bombs and Boomtube rockets
  are simulated as true ballistic projectiles with 25%-floor linear splash
  falloff, 40% self damage, full self knockback (rocket jumps), friendly fire
  off / half ally knockback, Flash cone blindness, Sticky slow, and 5 s kill /
  20% assist attribution. Ammo, health and fuel pickups respawn on timed pads
  with a 2 s spawn-lock; advanced Riftyard places six of them at fixed
  simulation ids shared by offline, host and dedicated server (Health and Ammo
  on the four diagonal corners outside the compactor pit, Fuel on the north and
  south spoke lanes).
- **Loadouts:** `HeroLoadoutFactory.DefaultWeaponId` gives Supports the Lobber
  (Lumen and Oasis in the MVP roster), Assassins the Pocket Storm, Marksmen the
  Longlook, and Tanks/Fighters the VK-7 (or Longlook on every third slot).
- **Replication:** snapshots and deltas (protocol v4, input log v3) carry the
  full combat-depth state: active slot, weapon id, swap lock, light / heavy /
  air-slam cooldowns and counters, grenade kind, count, cook charge and
  cooldown, over-shield and statuses, plus the live projectile and pickup lists;
  client input packets carry `melee`, `swap`, `airSlam` and `grenade` flags and
  reject unknown bits; input logs replay to identical state hashes.
- **Presentation:** the humanoid mounts a per-weapon grip profile. All twelve
  primaries use their own baked prototype prefabs (`Resources/Weapons/`,
  authority: `ArtSource/scripts/weapon_export.py` + `weapon_textures.py`,
  `Editor/WeaponPipeline.cs`), each exported at real-world size on the shared
  muzzle -X / top rail +Z / palm-origin convention and mounted at unit scale;
  the M1 Tap uses a procedural sidearm placeholder. It
  lowers the weapon during swaps, punches, plays masked `Melee1/2/3` clips on
  the upper-body layer (heavy and air slam reuse the finisher swing),
  renders projectile and pickup views, and spawns pooled tracer, muzzle-flash,
  explosion, flash-bang, heavy/air-slam ring and pickup effects plus a
  local-only grenade landing arc and blind vignette. Audio comes from the
  curated `Resources/Audio` Earshot bank with `ProceduralSfx` synthesis as a
  deterministic fallback. The in-match HUD shows a live 3D preview of the held
  weapon (slot, name, ammo, reload/swap state) above numeric health and fuel
  bars at centre bottom, a top-left **MENU** button, a top-right **SCORE**
  toggle for the score sheet, and a Flash blind overlay; the Fusion panel
  lists the full combat state and syncs projectile/pickup views.
- **Fusion path:** input packets forward melee (tap or hold), grenade cook
  and air slam; host and client views sync projectiles and pickups alongside
  combatants and zones.

Still design-only in this slice: CC diminishing returns for Blind (Slow, Stun,
Root, Silence already use the shared DR tracker), assists and the damage ledger
are not yet folded into the snapshot state hash, and weapon mastery/skins.
