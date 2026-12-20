# Balance Report (generated)

> Generated from `game/Assets/_Project/Data/*.json` by `tools/BalanceReport`.
> Do not edit by hand. Re-run after any balance change: `dotnet run --project tools/BalanceReport`.

## 1. Hero Stats

| Hero | Role | HP | Speed (m/s) | Difficulty | Effective HP vs 200 dmg* |
|---|---|---:|---:|---:|---:|
| Rook | Tank | 280 | 5.6 | 1 | 1.40× |
| Magmara | Tank | 260 | 5.9 | 2 | 1.30× |
| Tusk | Tank | 300 | 5.4 | 2 | 1.50× |
| Aegis | Tank | 250 | 6.0 | 3 | 1.25× |
| Kestrel | Fighter | 190 | 6.6 | 4 | 0.95× |
| Volt | Fighter | 200 | 6.5 | 3 | 1.00× |
| Sable | Fighter | 210 | 6.4 | 4 | 1.05× |
| Crash | Fighter | 220 | 6.5 | 3 | 1.10× |
| Wisp | Assassin | 175 | 6.8 | 4 | 0.88× |
| Shade | Assassin | 180 | 6.7 | 4 | 0.90× |
| Nix | Assassin | 185 | 6.6 | 3 | 0.93× |
| Rift | Assassin | 195 | 6.6 | 5 | 0.98× |
| Lumen | Support | 190 | 6.4 | 3 | 0.95× |
| Gear | Support | 200 | 6.2 | 3 | 1.00× |
| Ballad | Support | 215 | 6.1 | 4 | 1.08× |
| Oasis | Support | 200 | 6.3 | 2 | 1.00× |
| Talon | Marksman | 180 | 6.4 | 4 | 0.90× |
| Static | Marksman | 175 | 6.5 | 4 | 0.88× |
| Mara | Marksman | 185 | 6.3 | 3 | 0.93× |
| Vector | Marksman | 185 | 6.4 | 4 | 0.93× |

## 2. Role Summary

| Role | Count | Avg HP | Avg Speed | HP Range |
|---|---:|---:|---:|---|
| Assassin | 4 | 183.8 | 6.68 | 175–195 |
| Fighter | 4 | 205.0 | 6.50 | 190–220 |
| Marksman | 4 | 181.3 | 6.40 | 175–185 |
| Support | 4 | 201.3 | 6.25 | 190–215 |
| Tank | 4 | 272.5 | 5.73 | 250–300 |

## 3. Weapon TTK vs 200 HP

TTK assumes every pellet hits, no reload, and no damage falloff. Headshot TTK applies the weapon's headshot multiplier. The design target for most primaries is 0.6–1.4 s; slower weapons trade TTK for range, suppression, or burst.

### 3.1 Direct-fire weapons

| Weapon | Category | Damage/Shot | RPM | Body TTK | Headshot TTK | Range (opt/max) |
|---|---|---:|---:|---:|---:|---|
| VK-7 Chatter | Hitscan | 14 | 600 | 1.40 s | 0.90 s | 25/45 m |
| Pocket Storm | Hitscan | 9 | 900 | 1.47 s | 0.93 s | 12/24 m |
| Double Trouble | Hitscan | 108 | 80 | 0.75 s | 0.75 s | 7/15 m |
| Longlook | Hitscan | 42 | 180 | 1.33 s | 0.67 s | 35/55 m |
| Naildriver | Hitscan | 11 | 720 | 1.50 s | 1.00 s | 28/45 m |
| Whisper | Hitscan | 110 | 40 | 1.50 s | 1 shot | 45/70 m |
| Pulsebow | Projectile | 110 | 40 | 1.50 s | 1.50 s | 20/45 m |
| Ricochet | Projectile | 68 | 90 | 1.33 s | 0.67 s | 18/35 m |
| Needler | Projectile | 24 | 270 | 1.78 s | 1.33 s | 15/30 m |
| Arc Coil | Projectile | 100 | 45 | 1.33 s | 1.33 s | 20/35 m |
| M1 Tap | Hitscan | 22 | 300 | 1.80 s | 1.00 s | 20/35 m |

### 3.2 Explosive weapons

Burst TTK assumes one direct hit plus full splash and excludes projectile travel time. Real TTK depends on range, arc, and whether the target is in the blast.

| Weapon | Direct | Splash | Burst | RPM | Burst TTK | Radius |
|---|---:|---:|---:|---:|---:|---:|
| Boomtube | 80 | 70 | 150 | 35 | 1.71 s | 4 m |
| Lobber | 15 | 60 | 75 | 50 | 2.40 s | 3.5 m |

## 4. Account Progression

| Level | XP to next | Cumulative XP |
|---:|---:|---:|
| 1 | 200 | 0 |
| 10 | 470 | 2,880 |
| 25 | 920 | 13,080 |
| 50 | 1,670 | 45,080 |
| 75 | 2,420 | 95,830 |
| 99 | 3,140 | 162,190 |
| 100 | 0 | 165,330 |

- Total XP to level 100: **165,330**
- Hero mastery XP to 20: **41,800**
- Weapon mastery XP to 20: **52,250**
- Chaos Pass total XP: **125,000** (50 tiers × 2,500)

## 5. Ranked Tiers

| Tier | MMR Range | Divisions |
|---|---|---:|
| Bronze | 0–799 | 3 |
| Silver | 800–1,399 | 3 |
| Gold | 1,400–1,999 | 3 |
| Platinum | 2,000–2,599 | 3 |
| Diamond | 2,600–3,199 | 3 |
| Chaos | 3,200–3,699 | 3 |
| Doom | 3,700+ | 0 |

## 6. Capacity Model (1M registered)

- Peak CCU: **6,000**
- Concurrent 8-player matches: **750**
- Servers at 30% headroom: **975**
- Match egress: **146.5 MB/s** (190.4 MB/s with headroom)
- At 30k DAU this is a 20% peak ratio; queue supply should be modeled per region.

## 7. Ability Kits

- Entries: **60** (20 heroes × 3 slots)
- Runtime-exact: **44**; documented approximations: **16**
- Average ultimate cost: **207** charge

| Hero | Ability 1 | Ability 2 | Ultimate | Ult cost | Fidelity |
|---|---|---|---|---:|---|
| Rook | Bulwark Bash | Deploy Cover | Hold the Line | 200 | 2/3 exact |
| Magmara | Molten Slam | Magma Shell | Caldera | 220 | exact |
| Tusk | Charge | Grapple Hook | Ground Pound | 200 | 2/3 exact |
| Aegis | Shield Projection | Tether | Sanctuary | 220 | 2/3 exact |
| Kestrel | Skyhook | Dive Bomb | Strafe Run | 200 | exact |
| Volt | Arc Dash | Tesla Pylon | Overload | 200 | 2/3 exact |
| Sable | Lunge | Parry Stance | Blade Tempest | 190 | exact |
| Crash | Shoulder Rush | Kinetic Absorb | Wrecking Ball | 190 | exact |
| Wisp | Blink | Void Daggers | Umbral Hunt | 200 | exact |
| Shade | Smoke Bomb | Backstab | Nightfall | 190 | exact |
| Nix | Venom Flask | Antidote | Plague Bloom | 210 | exact |
| Rift | Rift Gate | Rewind | Singularity | 220 | 0/3 exact |
| Lumen | Beam | Flash | Dawn | 200 | exact |
| Gear | Repair Drone | Sentry | Mega Mech | 240 | 2/3 exact |
| Ballad | Sonic Wave | Harmony | Crescendo | 210 | 2/3 exact |
| Oasis | Healing Spring | Mirage | Oasis | 210 | 2/3 exact |
| Talon | Recon Bolt | Tripwire | Deadeye | 200 | 1/3 exact |
| Static | Rail Line | Jump Pad | Thunder Rail | 220 | 2/3 exact |
| Mara | Blast Arrow | Grapple Arrow | Arrow Storm | 210 | 2/3 exact |
| Vector | Seeker Drone | Sticky Tracker | Overwatch | 210 | 1/3 exact |

*"Documented approximation" means the ability uses the current effect primitives (damage, heal, shield, dash, knockback, cleanse, status, fuel, ultimate charge) and names the missing system in `notes`. It is playable and server-validated, but not yet fully faithful to the hero design.*

*"Effective HP vs 200 dmg" is a readability metric only: how many 200-damage bursts a hero survives. It is not used in the damage pipeline.
