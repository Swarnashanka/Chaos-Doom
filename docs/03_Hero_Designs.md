# 03 — Hero Designs

**Version:** 1.0  
**Owner:** Hero & Balance Design  
**Depends on:** 01, 02  
**Status:** Approved for prototype (4 heroes), full roster in production

---

## 1. Roster Rules

- **20 heroes, 5 roles, 4 heroes per role.**
- Every hero can equip any primary weapon. Role identity comes from stats, passives, and abilities — not weapon locks.
- All heroes are **earnable through play**. Six starters are available immediately; the rest unlock through account milestones, hero trials, and soft-currency contracts. **No hero is purchasable with premium currency.**
- No hero has a stat advantage that can be bought. Mastery is cosmetic.
- **Ranked rule:** no duplicate heroes per team. Casual allows a maximum of two duplicates per team.
- Every kit follows the same input shape: passive, Ability 1, Ability 2, Ultimate. This keeps mobile controls consistent.
- Ultimate charge is gained from damage, healing, objective play, and time. Charge rates are tuned per hero.

### 1.1 Stat Bands

| Role | HP Range | Speed Range | Difficulty |
|---|---|---|---|
| Tank | 250–300 | 5.4–6.0 m/s | 1–3 |
| Fighter | 190–220 | 6.4–6.6 m/s | 3–4 |
| Assassin | 175–195 | 6.6–6.8 m/s | 3–5 |
| Support | 190–215 | 6.1–6.4 m/s | 2–4 |
| Marksman | 175–185 | 6.3–6.5 m/s | 3–4 |

Speed is base run speed before hero passives. A 0.1 m/s difference is roughly 1.6% — noticeable in a race but not oppressive.

### 1.2 Starter Heroes

| Starter | Role | Why |
|---|---|---|
| Rook | Tank | Teaches protection and objective play |
| Kestrel | Fighter | Teaches jetpack aggression |
| Wisp | Assassin | Teaches flanking and escape |
| Lumen | Support | Teaches healing and team awareness |
| Talon | Marksman | Teaches range and information |
| Magmara | Tank | Teaches area denial and hazard play |

### 1.3 Unlock Path (No Premium Currency)

| Milestone | Unlock |
|---|---|
| Account level 1 | Rook, Kestrel, Wisp, Lumen, Talon, Magmara |
| Level 3 | Volt |
| Level 5 | Oasis |
| Level 7 | Sable |
| Level 9 | Shade |
| Level 11 | Gear |
| Level 13 | Static |
| Level 15 | Tusk |
| Level 17 | Nix |
| Level 19 | Aegis |
| Level 21 | Crash |
| Level 23 | Mara |
| Level 25 | Ballad |
| Level 28 | Vector |
| Level 30 | Rift |

Hero contracts also allow a player to target a specific hero early: complete 15 matches with a role to earn a **Hero Trial** (3 days) and then a permanent unlock token at 30 matches. This respects player choice without selling power.

---

# TANK

## 2. Rook — "The Last Wall"

| Field | Detail |
|---|---|
| **Role** | Tank |
| **Age** | 37 |
| **Gender** | Male |
| **Height** | 2.08 m |
| **Difficulty** | 1/5 (Low) |
| **HP** | 280 |
| **Speed** | 5.6 m/s |
| **Fantasy** | The immovable object in a world of unstoppable chaos |

**Backstory:**  
Rook was a bridge engineer on the day the Doomstorm cracked the sky. He held a collapsing transit span long enough for forty people to cross, then woke up in the Riftlands with a jury-rigged exo-frame fused to his spine. He does not consider himself a hero. He considers himself a load-bearing wall.

**Appearance:**  
A broad, weathered man in a slab-like orange exo-rig. His right arm ends in a hydraulic shield; his left carries a demolition mallet. His armor is patched with road signs and bridge bolts. His silhouette is a walking doorway: wide shoulders, short neck, heavy boots. Team color appears on the shield face and shoulder lamp.

**Passive — Unbroken:**  
Below 35% HP, Rook gains **25% damage resistance** and **20% crowd-control reduction**. A low-health hum and cracked shield glow warn enemies that he is not dead yet.

**Ability 1 — Bulwark Bash (8 s):**  
Rook slams his shield forward in a 3.5 m cone. Enemies take **35 damage**, are knocked back **6 m**, and are staggered for **0.4 s**. Destructible props take double force. *(MVP runtime approximates the cone as a 4.5 m radial bash so the cast is usable against ranged bots.)*

**Ability 2 — Deploy Cover (18 s):**  
Places a 2.5 m wide, 2.2 m tall energy barricade with **400 HP** for **14 s**. Enemy projectiles and bullets are blocked; allies can shoot through it. The barrier cannot be placed inside geometry or on a moving platform.

**Ultimate — Hold the Line (200 charge):**  
For **6 s**, Rook gains **40% damage resistance**, immunity to knockback and hard CC, and projects a **7 m aura** granting allies **20% damage resistance**. His shield becomes visually massive. He can still be killed; the ult buys time, not immortality.

**Balance notes:** Rook is the tutorial tank. His power is spatial, not lethal. The barrier must not block allies' movement; it is a one-way firing port. Counterplay: flank, destroy the barrier, or force him away from his team.

---

## 3. Magmara — "The Caldera"

| Field | Detail |
|---|---|
| **Role** | Tank |
| **Age** | 34 |
| **Gender** | Female |
| **Height** | 1.92 m |
| **Difficulty** | 2/5 (Low–Moderate) |
| **HP** | 260 |
| **Speed** | 5.9 m/s |
| **Fantasy** | The arena is lava, and she brought it with her |

**Backstory:**  
Magmara was a volcanologist studying the first Chaos Well when it swallowed her team. She walked out three days later, skin veined with molten glass, carrying a hammer made from the Well's cooled heart. She speaks softly. The ground does not.

**Appearance:**  
A tall, powerful woman with basalt-plated skin, glowing orange fissures, and a mane of ash-white hair. Her hammer is a chunk of obsidian on a rebar handle. She wears a heat-scarred field coat cut into a sleeveless rig. Her footsteps leave brief ember prints.

**Passive — Ember Trail:**  
While running, Magmara drops a 1 m ember patch every 0.5 s. Patches last **2 s** and deal **8 DPS**. Maximum **6 patches** active; they do not stack with each other. The trail is visible to enemies and can be avoided.

**Ability 1 — Molten Slam (9 s):**  
Slams the hammer, creating a **5 m** shockwave. Enemies take **50 damage** and are slowed **30% for 2 s**. The shockwave destroys light cover and launches loose props.

**Ability 2 — Magma Shell (12 s):**  
Grants **120 shield** for **3 s**. Attackers within 3 m take **8 DPS burn for 2 s**. The shield glows bright orange; breaking it leaves a brief steam cloud.

**Ultimate — Caldera (220 charge):**  
Creates an **8 m** zone of cracking magma for **10 s**. Enemies inside take **25 DPS**, are slowed **30%**, and cannot receive healing. The zone is a persistent hazard that reshapes the objective.

**Balance notes:** Magmara is a zone-control tank, not a burst tank. Her damage is gradual and avoidable. Counterplay: ranged pressure, cleanse/heal-block resistance, and vertical play.

---

## 4. Tusk — "The Foundation"

| Field | Detail |
|---|---|
| **Role** | Tank |
| **Age** | 41 |
| **Gender** | Male |
| **Height** | 2.15 m |
| **Difficulty** | 2/5 (Low–Moderate) |
| **HP** | 300 |
| **Speed** | 5.4 m/s |
| **Fantasy** | A one-man demolition crew with a grappling hook |

**Backstory:**  
Tusk mined asteroids before the Doomstorm turned the belt into a debris field. He survived by welding himself into a pressure suit and punching his way through a hull. He treats gravity as a rumor and property damage as a rounding error.

**Appearance:**  
A mountain of a man in a yellow mining exosuit, with a cybernetic jaw guard and two curved tusk-shaped exhaust vents. His left arm mounts a rotary grapple; his right is a piston fist. He has a slow, rolling walk and a laugh like a rockslide.

**Passive — Heavy Metal:**  
Takes **15% less explosion damage** and **50% less self-knockback** from his own explosives. He can still be launched by enemy explosions, but never more than **8 m** from a single blast.

**Ability 1 — Charge (10 s):**  
Winds up for **0.6 s**, then charges **10 m** forward. Enemies hit take **60 damage**; if Tusk collides with a wall, they are stunned for **1 s**. He cannot steer during the charge.

**Ability 2 — Grapple Hook (12 s):**  
Fires a hook up to **12 m**. On terrain, pulls Tusk to the point and resets his double jump. On an enemy, pulls them **3 m** toward him and deals **20 damage**. The hook can be broken by geometry.

**Ultimate — Ground Pound (200 charge):**  
Leaps **6 m** into the air, then slams down. Enemies within **8 m** take **90 damage** at the center, falling to **40** at the edge, and are launched upward. The impact destroys light and medium props.

**Balance notes:** Tusk is the "physical comedy" tank. His charge is telegraphed and punishable. His grapple gives him vertical presence without making him a better jetpack hero than Kestrel.

---

## 5. Aegis — "The Promise"

| Field | Detail |
|---|---|
| **Role** | Tank |
| **Age** | 29 |
| **Gender** | Female |
| **Height** | 1.88 m |
| **Difficulty** | 3/5 (Moderate) |
| **HP** | 250 |
| **Speed** | 6.0 m/s |
| **Fantasy** | A bodyguard who turns damage into a shared burden |

**Backstory:**  
Aegis was the last guard of the Rift Council. When the council fell, she kept her oath to the city instead of the politicians. Her shield is a piece of the old parliament dome, reforged into a mobile wall. She believes protection is a promise, not a product.

**Appearance:**  
A tall woman in white and teal ceramic plate, with a floating hex-shield that orbits her left arm. Her helmet has a single horizontal visor and a cracked halo crest. Her cape is short and practical, cut from an old council banner.

**Passive — Reactive Plating:**  
Every **9 s**, the next instance of damage is reduced by **40**. If the incoming hit is greater than 40, the excess is reduced by **10%** instead. A soft chime indicates the plating is ready.

**Ability 1 — Shield Projection (10 s):**  
Projects a **180° frontal shield** with **120 HP** for **3 s**. The shield moves with Aegis and blocks enemy projectiles. It does not block melee or explosions that land behind her.

**Ability 2 — Tether (15 s):**  
Links to an ally within **8 m** for **5 s**. **30%** of damage the ally takes is redirected to Aegis. Aegis gains **10% speed** while moving toward the tethered ally. The tether breaks beyond 12 m.

**Ultimate — Sanctuary (220 charge):**  
Deploys a **6 m** dome for **5 s**. Enemy projectiles cannot enter. Allies inside regenerate **20 HP/s** and gain **10% damage resistance**. Aegis can move and shoot from inside; the dome is anchored to the ground.

**Balance notes:** Aegis has the highest skill ceiling among tanks. Her tether can save a carry, but it can also kill her. Her ultimate is defensive, not a team wipe. Counterplay: melee, area denial, and forcing her to choose between the dome and her team.

---

# FIGHTER

## 6. Kestrel — "Sky Pirate"

| Field | Detail |
|---|---|
| **Role** | Fighter |
| **Age** | 24 |
| **Gender** | Female |
| **Height** | 1.75 m |
| **Difficulty** | 4/5 (High) |
| **HP** | 190 |
| **Speed** | 6.6 m/s |
| **Fantasy** | The sky is a highway, and she has no brakes |

**Backstory:**  
Kestrel grew up on a salvage glider above the Rift Sea. She learned to fly before she learned to read, and she learned to steal before either. She joined the Doom Games because the prize is a working starship — and because no one told her not to.

**Appearance:**  
A wiry young woman with wind-tangled black hair, aviator goggles, and a patched red flight jacket. Her jetpack is a pair of mechanical wings folded behind her; her boots have talon-shaped grips. She carries twin cut-down shotguns with wing-motif receivers.

**Passive — Aerialist:**  
**+15% jetpack fuel**, **15% faster horizontal jetpack acceleration**, and **15% reduced airborne spread**. Kestrel can stay in the air longer than any other hero, but she is fragile.

**Ability 1 — Skyhook (10 s):**  
Fires a grappling hook up to **18 m**. Pulls Kestrel to the surface and resets her double jump. If it hits an enemy, she pulls herself to them and gains **20% speed for 2 s** instead of damaging them.

**Ability 2 — Dive Bomb (9 s):**  
From at least 3 m in the air, dives **8 m** downward. On impact, deals **55 damage** in a **4 m** radius and restores **30 fuel**. Kestrel is briefly vulnerable during the 0.4 s dive.

**Ultimate — Strafe Run (200 charge):**  
For **6 s**, Kestrel flies freely with unlimited fuel. Twin cannons auto-fire at the nearest enemy within **25 m**, dealing **12 damage** every **0.18 s** (about 133 DPS). She can steer but cannot use other weapons or abilities. The ult ends early if she is stunned or killed.

**Balance notes:** Kestrel is the most mobile hero. Her ult is a flying damage window, not an instant team wipe. Counterplay: focus fire, hitscan marksmen, and cover. Her fuel advantage is strong but not infinite outside the ult.

---

## 7. Volt — "The Grid"

| Field | Detail |
|---|---|
| **Role** | Fighter |
| **Age** | 27 |
| **Gender** | Male |
| **Height** | 1.82 m |
| **Difficulty** | 3/5 (Moderate) |
| **HP** | 200 |
| **Speed** | 6.5 m/s |
| **Fantasy** | A walking power grid with a bad attitude |

**Backstory:**  
Volt maintained the city's last live substation during the blackout years. When the Doomstorm hit, he was electrocuted by a Chaos Core and woke up able to taste radio. He now fights to keep the lights on for the survivors who still believe in the grid.

**Appearance:**  
A lean man with dark skin, a shaved head, and glowing blue circuit scars along his arms. He wears a utility harness with copper coils and a cropped grid-worker jacket. His baton is a repurposed insulator rod that crackles with static.

**Passive — Static Charge:**  
Dealing damage builds **Static** (1 charge per 10 damage). At **100 Static**, his next melee or ability chains **30 damage** to up to **2 enemies** within 5 m. The charge is shown as a blue ring around his ult meter.

**Ability 1 — Arc Dash (8 s):**  
Dashes **6 m**, leaving a lightning trail. Enemies hit take **35 damage** and are slowed **20% for 1 s**. The dash can pass through thin gaps but not walls.

**Ability 2 — Tesla Pylon (14 s):**  
Deploys a pylon with **200 HP** for **6 s**. It zaps up to **2 enemies** within **6 m** for **12 damage every 0.8 s**. The pylon can be destroyed and does not stack with another pylon.

**Ultimate — Overload (200 charge):**  
For **6 s**, emits an **8 m** EMP aura. Enemies inside take **15 DPS**, are slowed **25%**, and have their shields drained by **40% on first entry**. The first time an enemy enters, their abilities are locked for **1.5 s**. The aura does not disable ultimates already cast.

**Balance notes:** Volt is an anti-shield, anti-group fighter. His damage is moderate; his value is disruption. Counterplay: spread out, destroy the pylon, and avoid clumping.

---

## 8. Sable — "The Red Court"

| Field | Detail |
|---|---|
| **Role** | Fighter |
| **Age** | 31 |
| **Gender** | Female |
| **Height** | 1.78 m |
| **Difficulty** | 4/5 (High) |
| **HP** | 210 |
| **Speed** | 6.4 m/s |
| **Fantasy** | A duelist who turns defense into a death sentence |

**Backstory:**  
Sable was a performer in the Red Court, a floating circus that doubled as a smuggling ring. She learned to fight with a plasma rapier because the audience paid more for blood than for juggling. When the Court burned, she kept the mask and the grudge.

**Appearance:**  
A tall woman in a crimson tailcoat, a cracked porcelain duelist's mask, and a plasma rapier with a needle-thin blade. Her hat is wide and ragged; her boots are made for dancing. Her silhouette is a sharp triangle: hat, coat, blade.

**Passive — Riposte:**  
If Sable dodges within **0.2 s** before taking damage, she reflects **30 damage** to the attacker. This effect has a **6 s** internal cooldown. A successful riposte plays a bright red flash.

**Ability 1 — Lunge (7 s):**  
Lunges **6 m** with her rapier, dealing **45 damage** to the first enemy hit. The lunge can cross small gaps and passes through light destructibles. It cannot pass through walls.

**Ability 2 — Parry Stance (12 s):**  
Enters a **0.8 s** parry stance. The first instance of damage is negated; melee attackers are stunned for **0.6 s**, and projectiles are reflected back at **50% damage**. Sable cannot move while parrying, but can turn to face the attack.

**Ultimate — Blade Tempest (190 charge):**  
For **3 s**, Sable spins in a **3 m** radius, dealing **30 damage every 0.4 s** and gaining **20% damage resistance**. She moves at **80% speed** and can steer. The spin can hit the same enemy multiple times but has a 0.4 s per-target tick rate.

**Balance notes:** Sable is a high-skill duelist. Parry is powerful but punishable if baited. Her ult is a close-range blender, not a ranged threat. Counterplay: keep distance, use explosives, and bait the parry.

---

## 9. Crash — "Momentum"

| Field | Detail |
|---|---|
| **Role** | Fighter |
| **Age** | 22 |
| **Gender** | Male |
| **Height** | 1.85 m |
| **Difficulty** | 3/5 (Moderate) |
| **HP** | 220 |
| **Speed** | 6.5 m/s |
| **Fantasy** | The faster he moves, the harder he hits |

**Backstory:**  
Crash was a stunt driver in the Riftland derbies, famous for winning races with a burning engine and no brakes. After a crash fused a kinetic core to his sternum, he discovered that hitting things at speed felt even better than winning. He is not sorry.

**Appearance:**  
A broad-shouldered young man with a split lip, a leather jacket covered in sponsor patches, and oversized kinetic gauntlets. His hair is a mess of bleach-blond spikes. His boots have tire-tread soles. He looks like a car accident that learned to smile.

**Passive — Momentum:**  
Crash deals **+1% damage per 1 m/s** of speed above his base 6.5 m/s, up to **+20%**. The bonus applies to melee, abilities, and weapons. A speedometer-style glow on his gauntlets shows the bonus.

**Ability 1 — Shoulder Rush (8 s):**  
Rushes **8 m** forward, dealing **45 damage** and **7 m knockback** to the first enemy hit. If Crash hits a wall, he stops and takes **10** self-damage. The rush can break light props.

**Ability 2 — Kinetic Absorb (13 s):**  
Enters a **1.5 s** stance, reducing incoming damage by **50%**. Damage absorbed is converted into up to **60 bonus damage** on his next melee or weapon hit within 3 s. The stance slows him by **30%**.

**Ultimate — Wrecking Ball (190 charge):**  
For **5 s**, Crash swings a tethered wrecking ball in a **4 m** radius. Collisions deal **70 damage** and heavy knockback. The ball can hit multiple enemies but has a 0.5 s per-target cooldown. Crash moves at **90% speed** and cannot use weapons during the ult.

**Balance notes:** Crash rewards aggressive movement and map knowledge. His ult is telegraphed by a long chain and a screaming metal sound. Counterplay: verticality and ranged pressure.

---

# ASSASSIN

## 10. Wisp — "The Half-Girl"

| Field | Detail |
|---|---|
| **Role** | Assassin |
| **Age** | 19 |
| **Gender** | Female |
| **Height** | 1.68 m |
| **Difficulty** | 4/5 (High) |
| **HP** | 175 |
| **Speed** | 6.8 m/s |
| **Fantasy** | A ghost with a grudge and two very real knives |

**Backstory:**  
Wisp was caught in a rift collapse as a child and came back "mostly." She flickers at the edges, forgets which room she is in, and remembers every face that left her behind. The Doom Games give her a place where disappearing is a strategy, not a symptom.

**Appearance:**  
A small, wiry young woman whose outline occasionally stutters like bad video. She wears a patched hoodie, cargo pants, and a scarf that floats a half-second behind her. Her twin rift daggers glow violet. Her eyes are solid white.

**Passive — Phase Step:**  
After dodging, Wisp gains **20% speed** and **15% damage reduction** for **0.5 s**. Her afterimage is visible, so enemies can track her general direction.

**Ability 1 — Blink (8 s):**  
Teleports **7 m** in the aim direction. Can pass through thin walls and props, but not thick geometry. After blinking, Wisp leaves a brief violet echo at her origin.

**Ability 2 — Void Daggers (9 s):**  
Throws **3 daggers** in a tight spread, each dealing **25 damage** and applying a **2 s mark** to the first enemy hit per dagger. Marks are visible to Wisp only.

**Ultimate — Umbral Hunt (200 charge):**  
For **6 s**, Wisp becomes invisible, gains **25% speed**, and her next attack deals **double damage**. Attacking, using an ability, or taking damage breaks the invisibility. A faint violet shimmer is visible within 4 m.

**Balance notes:** Wisp is the purest assassin. Her escape is strong, but her HP is the lowest in the game. Counterplay: area denial, reveals, and protecting the backline. Her invisibility is not perfect; it rewards careful pathing.

---

## 11. Shade — "The Quiet Part"

| Field | Detail |
|---|---|
| **Role** | Assassin |
| **Age** | 29 |
| **Gender** | Male |
| **Height** | 1.83 m |
| **Difficulty** | 4/5 (High) |
| **HP** | 180 |
| **Speed** | 6.7 m/s |
| **Fantasy** | The smoke does not care who you are |

**Backstory:**  
Shade was a rescue diver in the flooded undercity. He learned to move through black water without a light and to ignore the sound of people panicking. When the undercity became a Riftland arena, he became the thing people see just before the lights go out.

**Appearance:**  
A lean man in a charcoal wetsuit with a smoke-canister harness and a rebreather mask. His forearms are wrapped in dark cord; his blades are curved and matte black. He moves with a swimmer's economy, never wasting a step.

**Passive — Lingering Smoke:**  
When Shade kills an enemy, they drop a **3 m** smoke cloud for **3 s**. The cloud blocks line of sight and reduces enemy aim assist inside it.

**Ability 1 — Smoke Bomb (10 s):**  
Throws a smoke bomb that creates a **4 m** cloud for **4 s**. Enemies inside are blinded (aim assist off, screen vignette) and move **10% slower**. Allies inside gain **15% speed**. The cloud is server-simulated for line-of-sight checks.

**Ability 2 — Backstab (12 s):**  
Dashes behind an enemy within **8 m**, dealing **60 damage** and applying a **1 s** silence. Requires a valid target and line of sight. If the target moves out of range during the 0.3 s wind-up, the ability fails and goes on a 4 s cooldown.

**Ultimate — Nightfall (190 charge):**  
Creates an **8 m** smoke zone for **6 s**. Allies inside are semi-transparent and gain **20% damage reduction**; enemies inside cannot see out clearly. The zone moves slowly with Shade. It does not grant full invisibility.

**Balance notes:** Shade is a disruption assassin, not a burst assassin. His smoke creates teamfight chaos. Counterplay: AoE, scans, and fighting from outside the cloud.

---

## 12. Nix — "The Gardener"

| Field | Detail |
|---|---|
| **Role** | Assassin |
| **Age** | 26 |
| **Gender** | Female |
| **Height** | 1.72 m |
| **Difficulty** | 3/5 (Moderate) |
| **HP** | 185 |
| **Speed** | 6.6 m/s |
| **Fantasy** | A toxic gardener who treats the battlefield as a flowerbed |

**Backstory:**  
Nix kept the hydroponic gardens alive during the famine years. She also kept a private greenhouse of plants that were not supposed to exist. When the Riftlands opened, her garden escaped. She followed it, partly out of responsibility and partly out of curiosity.

**Appearance:**  
A compact woman in a stained green lab coat, a respirator mask, and elbow-length gloves. Vials of glowing green serum hang from her belt. Her hair is tied up with a cutting; her boots are caked with soil. She smells faintly of citrus and bleach.

**Passive — Toxin:**  
Damaging an enemy applies **2 DPS for 3 s**, stacking up to **3 times**. Toxin damage does not interrupt health regeneration by itself, but it prevents the 6 s regen timer from starting.

**Ability 1 — Venom Flask (10 s):**  
Throws a flask that creates a **4 m** acid pool for **8 s**. Enemies inside take **15 DPS** and receive **50% less healing**. The pool is visible and can be avoided.

**Ability 2 — Antidote (14 s):**  
Cleanses all debuffs from Nix, heals **40 HP**, and leaves a **decoy** at her position for **2 s**. The decoy has **80 HP** and explodes for **30 damage** when destroyed or when it expires.

**Ultimate — Plague Bloom (210 charge):**  
Creates a **10 m** toxic bloom for **8 s**. Enemies inside take **20 DPS** and are **heal-blocked**. The first time an enemy leaves the bloom, they carry a **3 m** spore cloud for **3 s**. Each enemy can spread spores only once.

**Balance notes:** Nix is an area-denial assassin who punishes healing compositions. Her burst is low; her value is attrition. Counterplay: cleanse, range, and mobility.

---

## 13. Rift — "The Door"

| Field | Detail |
|---|---|
| **Role** | Assassin |
| **Age** | 33 |
| **Gender** | Non-binary |
| **Height** | 1.86 m |
| **Difficulty** | 5/5 (Very High) |
| **HP** | 195 |
| **Speed** | 6.6 m/s |
| **Fantasy** | A smuggler who treats space as a suggestion |

**Backstory:**  
Rift was the best courier in the Riftlands because they never used the same route twice. They can open a door through space for exactly six seconds, which is long enough to move something valuable and short enough to avoid the consequences. They are fighting for a way out — or maybe a way back.

**Appearance:**  
A tall, angular person in a patched pressure suit with a long scarf and a cluster of floating rift rings around one arm. Their face is hidden behind a reflective visor; their silhouette shifts slightly at the edges. They carry no visible weapon, only a small folding case.

**Passive — Slipstream:**  
After using an ability, Rift gains **10% speed for 2 s**. The buff stacks only in duration, not magnitude.

**Ability 1 — Rift Gate (18 s):**  
Creates two linked portals up to **15 m** apart for **6 s**. Allies and enemies can use them. Portals cannot be placed inside geometry or outside the map. A portal hums loudly and is visible through walls.

**Ability 2 — Rewind (20 s):**  
Returns Rift to their position and health from **2 s ago**. Cooldowns, ultimate charge, and status effects are not rewound. If Rift would die during the rewind, the rewind fails and goes on cooldown.

**Ultimate — Singularity (220 charge):**  
Creates a **5 m** black hole for **2.5 s** that pulls enemies toward its center and deals **15 DPS**. When it collapses, it deals **70 damage** and launches survivors outward. Allies are slowed but not pulled.

**Balance notes:** Rift is the highest-skill hero in the game. Portals enable team plays and escapes; rewind rewards prediction. Counterplay: destroy portals with area denial, track the rewind cooldown, and avoid clumping near the singularity.

---

# SUPPORT

## 14. Lumen — "The Lantern"

| Field | Detail |
|---|---|
| **Role** | Support |
| **Age** | 28 |
| **Gender** | Female |
| **Height** | 1.70 m |
| **Difficulty** | 3/5 (Moderate) |
| **HP** | 190 |
| **Speed** | 6.4 m/s |
| **Fantasy** | A lighthouse in human form |

**Backstory:**  
Lumen was a signal keeper on the last safe harbor. When the Doomstorm swallowed the coast, she kept the lighthouse burning for nine days by feeding it her own Chaos Core. She survived, changed, and now carries a piece of that light wherever she goes.

**Appearance:**  
A slim woman with warm brown skin, close-cropped hair that glows faintly gold, and a prism staff. She wears a layered teal robe over practical trousers, with a lantern-shaped pack. Her silhouette is a soft vertical line with a bright point of light.

**Passive — Kindle:**  
Healing an ally grants both Lumen and the ally **10 shield**. This can trigger once per ally every 4 s.

**Ability 1 — Beam (10 s):**  
Channels a beam for up to **4 s**. On an ally, heals **35 HP/s**. On an enemy, deals **25 DPS**. The beam breaks beyond 12 m or if line of sight is lost. Lumen moves at **70% speed** while channeling.

**Ability 2 — Flash (12 s):**  
Emits a **6 m** cone of light. Enemies are blinded for **1.8 s** (aim assist off, screen vignette) and take **15 damage**. The flash also reveals enemies through walls for **1 s**.

**Ultimate — Dawn (200 charge):**  
Creates an **8 m** zone for **6 s**. Allies inside heal **25 HP/s** and gain **20% speed**; enemies inside take **10 DPS** and have their healing reduced by **30%**. The zone is anchored to the ground and can be destroyed by no ability; it simply expires.

**Balance notes:** Lumen is the pure healer. Her beam requires line of sight and exposes her. Counterplay: dive her, use heal block, and force her to choose between healing and damage.

---

## 15. Gear — "The Workshop"

| Field | Detail |
|---|---|
| **Role** | Support |
| **Age** | 37 |
| **Gender** | Male |
| **Height** | 1.80 m |
| **Difficulty** | 3/5 (Moderate) |
| **HP** | 200 |
| **Speed** | 6.2 m/s |
| **Fantasy** | A one-man repair shop with a drone problem |

**Backstory:**  
Gear kept the Riftland arenas running for years before he was fired for "excessive prototyping." He now fights with the prototypes. His drone, Bolt, has been rebuilt forty-one times and has opinions. Gear pretends not to listen.

**Appearance:**  
A stocky man with grease-stained overalls, a tool belt, and welding goggles pushed up on his forehead. His left arm is a modular prosthetic with three interchangeable tools. Bolt is a dented orange drone with one mismatched eye and a sticker that says "DO NOT REPAIR."

**Passive — Salvage:**  
Picking up ammo also restores **10 HP** to Gear and **5 HP** to allies within 4 m. This makes ammo control a soft support mechanic.

**Ability 1 — Repair Drone (12 s):**  
Sends Bolt to an ally within 10 m. Over **4 s**, the ally is healed for **60 HP**. If the ally is full, Bolt grants a **40 shield** instead. Bolt can be shot down (30 HP) and returns after 8 s.

**Ability 2 — Sentry (16 s):**  
Deploys a turret with **200 HP** for **10 s**. It fires at enemies within **10 m** for **10 damage every 0.5 s**. It prioritizes the enemy Gear is aiming at. Only one sentry active.

**Ultimate — Mega Mech (240 charge):**  
For **8 s**, Gear transforms into a slow mech with **200 shield**, **30% slower movement**, a **50 damage** melee, and a shoulder cannon that deals **20 damage every 0.4 s** at 15 m. The mech is a support anchor, not a tank replacement; it can be focused down.

**Balance notes:** Gear is the "engineer" support. His value is sustain and area control. Counterplay: destroy deployables, dive him, and force the ult early.

---

## 16. Ballad — "The Choir"

| Field | Detail |
|---|---|
| **Role** | Support |
| **Age** | 45 |
| **Gender** | Male |
| **Height** | 1.92 m |
| **Difficulty** | 4/5 (High) |
| **HP** | 215 |
| **Speed** | 6.1 m/s |
| **Fantasy** | A battlefield conductor who turns noise into structure |

**Backstory:**  
Ballad was a composer before the Doomstorm, and a negotiator after. He discovered that certain frequencies could calm a riot, shatter glass, or make a rift briefly forget it was open. He carries a tuning fork the size of a walking stick and a choir's worth of stubborn hope.

**Appearance:**  
A tall, broad man with a gray beard, a formal coat cut for travel, and a scarf woven with sound-wave patterns. He carries a two-pronged tuning fork staff. His silhouette is a solid rectangle with a long horizontal line.

**Passive — Resonance:**  
Allies healed or shielded by Ballad gain **8% ultimate charge**. This can trigger once per ally every 6 s.

**Ability 1 — Sonic Wave (8 s):**  
Releases an **8 m** cone of sound. Enemies take **30 damage** and are pushed **6 m** away. The wave destroys light props and interrupts channels. It does not affect allies.

**Ability 2 — Harmony (15 s):**  
Links two allies within 10 m for **6 s**. They share **20% of healing received** and gain **10% damage resistance**. The link breaks if they move more than 14 m apart. Ballad can link himself as one of the two.

**Ultimate — Crescendo (210 charge):**  
For **5 s**, creates a **10 m** aura. Allies inside are immune to crowd control; enemies inside are pulled **2 m** toward the center and slowed **20%**. The aura does not deal damage. It is a teamfight reset button.

**Balance notes:** Ballad is a high-impact support who requires coordination. His ult can break a push but not win a fight alone. Counterplay: spread out, burst his allies, and force him to ult defensively.

---

## 17. Oasis — "The Well"

| Field | Detail |
|---|---|
| **Role** | Support |
| **Age** | 30 |
| **Gender** | Female |
| **Height** | 1.75 m |
| **Difficulty** | 2/5 (Low–Moderate) |
| **HP** | 200 |
| **Speed** | 6.3 m/s |
| **Fantasy** | A mobile safe zone with a mysterious past |

**Backstory:**  
Oasis was a field medic in the desert war, the one who kept a well clean while armies poisoned everything around it. She joined the Doom Games to fund a new settlement. She does not talk about the water she carries; people who drink it sometimes dream of rain.

**Appearance:**  
A woman with sun-weathered brown skin and a long dark braid. She wears a pale cloak over practical medic gear, with a water canister on her back and a staff topped with a glass orb. Her silhouette is a flowing triangle with a bright blue center.

**Passive — Triage:**  
Healing an ally below **50% HP** is **25% stronger**. This applies to all of Oasis's healing, including her ultimate.

**Ability 1 — Healing Spring (14 s):**  
Places a **4 m** spring for **8 s**. Allies inside heal **20 HP/s**. Enemies inside are slowed **15%**. The spring can be destroyed by no attack; it expires naturally.

**Ability 2 — Mirage (12 s):**  
Creates a decoy of Oasis at her position for **6 s**. The decoy has **150 HP**, mirrors her current pose, and explodes for **30 damage** when destroyed. Oasis becomes briefly translucent for 0.5 s when casting.

**Ultimate — Oasis (210 charge):**  
Creates a **7 m** sanctuary for **6 s**. Allies inside are cleansed on entry, gain **40% damage resistance**, and heal **15 HP/s**. Enemies inside are slowed **20%**. The zone is anchored to the ground.

**Balance notes:** Oasis is the easiest support to learn. Her power is sustained zone control. Counterplay: displace her team out of the zone, use heal block, and destroy the decoy before it explodes.

---

# MARKSMAN (LONG-RANGE)

## 18. Talon — "The Eyrie"

| Field | Detail |
|---|---|
| **Role** | Marksman |
| **Age** | 30 |
| **Gender** | Male |
| **Height** | 1.85 m |
| **Difficulty** | 4/5 (High) |
| **HP** | 180 |
| **Speed** | 6.4 m/s |
| **Fantasy** | The bird's-eye view with a bullet attached |

**Backstory:**  
Talon was a cliff ranger who mapped the Riftland migration routes. He learned to read wind, distance, and the tiny hesitation before someone runs. When the games began, he became the eyes of every team that could afford him — and then the eyes of the one that couldn't.

**Appearance:**  
A lean man with sharp features, a hooked nose, and a cloak of layered gray feathers. His rifle is long and skeletal, with a scope wrapped in leather. He wears climbing claws and a single earring made from a bullet casing.

**Passive — Focus:**  
Standing still for **1 s** grants **20% accuracy** and **10% range** on his next shot. Moving cancels the buff. A subtle reticle ring indicates focus.

**Ability 1 — Recon Bolt (10 s):**  
Fires a bolt that marks the first enemy hit for **4 s**. The mark is visible through walls to Talon's team. The bolt deals **10 damage**.

**Ability 2 — Tripwire (14 s):**  
Places two tripwire mines within 6 m. Each deals **40 damage** and slows **40% for 1.5 s**. Mines are visible to enemies within 3 m and can be destroyed (20 HP).

**Ultimate — Deadeye (200 charge):**  
For **5 s**, Talon's next **3 shots** are charged: **120 damage**, pierce through enemies, and have no damage falloff. Each shot has a **0.8 s** cycle. A bright scope glint warns enemies.

**Balance notes:** Talon is the information marksman. His recon creates picks; his ult is a skill shot, not auto-aim. Counterplay: close distance, use cover, and break line of sight.

---

## 19. Static — "The Rail"

| Field | Detail |
|---|---|
| **Role** | Marksman |
| **Age** | 23 |
| **Gender** | Female |
| **Height** | 1.73 m |
| **Difficulty** | 4/5 (High) |
| **HP** | 175 |
| **Speed** | 6.5 m/s |
| **Fantasy** | A physics student with a railgun and no supervision |

**Backstory:**  
Static built her first railgun from a broken particle accelerator and a bet. The bet was about whether a grape could break the sound barrier. It could. She joined the Doom Games because the prize includes a lab, and because she wants to see what happens when a railgun hits a Chaos Core.

**Appearance:**  
A young woman with electric-blue hair shaved on one side, goggles, and a scorched lab coat cut into a jacket. Her railgun is longer than she is tall, with exposed coils and a warning label she wrote herself. She has a permanent grin and a bandaged eyebrow.

**Passive — Capacitor:**  
Not firing for **2 s** charges her next shot for **+30% damage**. The charge is visible as a blue glow along the rail.

**Ability 1 — Rail Line (9 s):**  
Fires a piercing shot up to **20 m** for **80 damage**. It penetrates up to **2 enemies** but not walls. The shot leaves a thin blue line for 0.5 s.

**Ability 2 — Jump Pad (12 s):**  
Deploys a jump pad for **10 s**. Allies or enemies who step on it are launched **8 m** upward and **4 m** forward. Static can use it to reach high ground.

**Ultimate — Thunder Rail (220 charge):**  
Charges for **1.5 s**, then fires a **40 m** beam for **140 damage**. It pierces all enemies and light cover. The beam is visible during the charge, giving enemies a chance to break line of sight.

**Balance notes:** Static is a mobility-marksman hybrid. Her jump pad creates vertical routes for the team. Counterplay: flank while she charges, use heavy cover, and punish her reload.

---

## 20. Mara — "The Last Arrow"

| Field | Detail |
|---|---|
| **Role** | Marksman |
| **Age** | 36 |
| **Gender** | Female |
| **Height** | 1.77 m |
| **Difficulty** | 3/5 (Moderate) |
| **HP** | 185 |
| **Speed** | 6.3 m/s |
| **Fantasy** | A salvage hunter who turned scrap into a siege weapon |

**Backstory:**  
Mara was a salvage hunter in the bone forests, where the only law was who could hit a target before it hit them. She lost her right arm to a rift beast and replaced it with a cable-driven bow. She fights for the settlement that took her in, and for the chance to shoot something bigger than a rift beast.

**Appearance:**  
A tall woman with sun-dark skin, a shaved head, and a mechanical right arm with a built-in compound bow. She wears layered leather and scavenged plate, with a quiver of glowing arrows. Her silhouette is a long horizontal line with a high shoulder.

**Passive — Hunter's Mark:**  
Enemies hit by Mara are revealed for **2 s**. This applies to explosive arrows and grapple arrows.

**Ability 1 — Blast Arrow (9 s):**  
Fires an explosive arrow that detonates on impact for **70 damage** in a **4 m** radius. The arrow arcs slightly and can be shot out of the air (20 HP).

**Ability 2 — Grapple Arrow (12 s):**  
Fires an arrow up to **15 m**. If it hits terrain, Mara pulls herself to the point and resets her double jump. If it hits an enemy, she pulls herself toward them and deals **20 damage**.

**Ultimate — Arrow Storm (210 charge):**  
For **8 s**, Mara fires a rain of arrows into an **8 m** zone. Each arrow deals **30 damage**; **10 arrows** fall over the duration. The zone is telegraphed by a red circle. Allies can walk through unharmed; enemies are slowed **10%** inside.

**Balance notes:** Mara is the explosive marksman. She trades precision for area pressure. Counterplay: close the distance, dodge the telegraphed rain, and destroy her grapple anchors.

---

## 21. Vector — "The Analyst"

| Field | Detail |
|---|---|
| **Role** | Marksman |
| **Age** | 25 |
| **Gender** | Male |
| **Height** | 1.80 m |
| **Difficulty** | 4/5 (High) |
| **HP** | 185 |
| **Speed** | 6.4 m/s |
| **Fantasy** | A data analyst who turned targeting into a lifestyle |

**Backstory:**  
Vector was a match analyst for a Riftland betting syndicate. He built a prediction engine that was too good, so the syndicate tried to delete him. He survived, stole the engine, and now uses it to make sure he is never surprised again. The drone is the engine's body. It has never forgiven him.

**Appearance:**  
A slim man in a dark technical jacket, fingerless gloves, and AR glasses with a cracked lens. His shoulder drone is a sleek black disc with a single red eye and a retractable antenna. He moves like someone who has already calculated the room.

**Passive — Target Lock:**  
Consecutive hits on the same enemy grant **+2% damage**, stacking up to **+20%**. The bonus resets after a **1.5 s** miss or when switching targets. A small red diamond shows the stack count.

**Ability 1 — Seeker Drone (10 s):**  
Sends a drone to reveal the nearest enemy within **20 m** for **3 s**. The drone can be shot down (25 HP). The reveal is visible to Vector only; he can ping the target for his team.

**Ability 2 — Sticky Tracker (12 s):**  
Fires a tracking dart that deals **20 damage** and marks the target for **4 s**. The mark is visible to the whole team. The dart has a 20 m range and can be blocked by shields.

**Ultimate — Overwatch (210 charge):**  
For **6 s**, Vector's shoulder drone auto-fires at marked enemies within **20 m**, dealing **15 damage every 0.4 s**. The drone prioritizes the last target hit by Vector. It can be destroyed (50 HP). Vector can still use his weapons.

**Balance notes:** Vector is the "information marksman." His damage is low without setup; his team value is vision and consistent pressure. Counterplay: destroy the drone, break line of sight, and avoid getting marked.

---

## 22. Roster Balance Matrix

| Hero | Role | HP | Speed | Range | Burst | Mobility | Utility | Difficulty |
|---|---|---|---|---|---|---|---|---|
| Rook | Tank | 280 | 5.6 | Low | Low | Low | High | 1 |
| Magmara | Tank | 260 | 5.9 | Low | Medium | Low | High | 2 |
| Tusk | Tank | 300 | 5.4 | Low | High | Medium | Medium | 2 |
| Aegis | Tank | 250 | 6.0 | Low | Low | Medium | Very High | 3 |
| Kestrel | Fighter | 190 | 6.6 | Medium | High | Very High | Medium | 4 |
| Volt | Fighter | 200 | 6.5 | Medium | Medium | High | High | 3 |
| Sable | Fighter | 210 | 6.4 | Low | High | High | Medium | 4 |
| Crash | Fighter | 220 | 6.5 | Low | High | High | Low | 3 |
| Wisp | Assassin | 175 | 6.8 | Medium | High | Very High | Low | 4 |
| Shade | Assassin | 180 | 6.7 | Low | High | High | High | 4 |
| Nix | Assassin | 185 | 6.6 | Medium | Low | High | High | 3 |
| Rift | Assassin | 195 | 6.6 | Medium | Medium | Very High | Very High | 5 |
| Lumen | Support | 190 | 6.4 | Medium | Low | Medium | Very High | 3 |
| Gear | Support | 200 | 6.2 | Medium | Medium | Low | Very High | 3 |
| Ballad | Support | 215 | 6.1 | Low | Low | Low | Very High | 4 |
| Oasis | Support | 200 | 6.3 | Low | Low | Medium | Very High | 2 |
| Talon | Marksman | 180 | 6.4 | Very High | High | Low | High | 4 |
| Static | Marksman | 175 | 6.5 | High | High | High | Medium | 4 |
| Mara | Marksman | 185 | 6.3 | High | High | Medium | Medium | 3 |
| Vector | Marksman | 185 | 6.4 | High | Medium | Medium | High | 4 |

---

## 23. Hero Design Guardrails

- **No two ultimates do the same job.** Rook protects, Magmara zones, Tusk initiates, Aegis denys space, Kestrel flies, Volt disrupts, Sable duels, Crash brawls, Wisp assassinates, Shade obscures, Nix attrits, Rift repositions, Lumen heals, Gear anchors, Ballad resets, Oasis sustains, Talon picks, Static snipes, Mara bombards, Vector tracks.
- **Every hero has a clear "wrong time to use it"** for their ultimate.
- **Every hero has at least one counterplay vector**: range, verticality, cleanse, destroy deployable, or force cooldown.
- **No hero's passive is invisible power.** Passives have VFX, audio, or HUD indicators.
- **No hero is designed around a single weapon.** Kits work with the full sandbox.
- **No hero has a "must-pick" rate above 60% in a role** after two weeks of telemetry.
- **No hero is sold for premium currency.**
- **Every hero must be readable at 20 m** by silhouette and ability color.

---

## 24. Hero Acceptance Criteria

- [ ] All 20 heroes have a unique silhouette readable at 20 m on a 5.5-inch screen.
- [ ] All 20 ultimates have a distinct, telegraphed VFX and sound.
- [ ] No hero exceeds 300 HP or 6.8 m/s base speed.
- [ ] Every hero has at least one counterplay interaction documented.
- [ ] Every hero is playable with the default touch layout without hero-specific controls.
- [ ] Four MVP heroes (Rook, Kestrel, Wisp, Lumen) are fully implemented and balanced for the vertical slice.
- [ ] Hero select shows role, difficulty, and a 5-second ability preview.
- [ ] All heroes are earnable without premium currency.
- [ ] Every hero kit exists in `abilities.json` with exactly one Ability1, Ability2, and Ultimate; every entry casts in the authoritative simulation, and design-only approximations name their missing system in `notes`.
