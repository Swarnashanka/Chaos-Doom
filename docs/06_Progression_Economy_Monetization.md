# 06 — Progression, Economy & Monetization

**Version:** 1.0  
**Owner:** Economy / Live Ops  
**Depends on:** 01, 03, 05, 08  
**Status:** Approved for prototype; pricing to be validated in soft launch

---

## 1. Economy Philosophy

Chaos Doom is **cosmetic-only free-to-play**.

The player never buys:

- Hero stats, health, speed, or damage.
- Weapon power, attachments with stats, or ammo.
- Extra ability charges, shorter cooldowns, or ultimate charge.
- Ranked placement, matchmaking advantage, or bots that throw.
- Loot boxes with gameplay items.

The player can buy:

- Skins, weapon skins, emotes, banners, spawn effects, profile decorations.
- The premium Chaos Pass track.
- Cosmetic bundles.
- Optional conveniences that do not affect competition (e.g., extra loadout presets, not extra loadout power).

**Fairness promise:** A player who spends $0 has access to every hero, every weapon, every map, and every mode. A player who spends $100 has prettier hats.

---

## 2. Currencies

### 2.1 Sparks (Soft Currency)

**Purpose:** Everyday cosmetic progression and hero contracts.  
**Earned from:** Matches, daily/weekly quests, achievements, free Chaos Pass, level-ups, events.  
**Spent on:** Common/rare skins, emotes, banners, hero contracts, cosmetic color variants.  
**Daily earn target:** 600–1,200 for an engaged player.  
**Cap:** 250,000 (soft cap; excess converted to 1 Prism per 10,000? No, just cap with warning).

### 2.2 Prisms (Premium Currency)

**Purpose:** Premium cosmetics, Chaos Pass, bundles.  
**Earned from:** Purchase, small amounts from free pass and achievements.  
**Spent on:** Epic/legendary skins, pass, bundles, emotes.  
**No gameplay use.**

### 2.3 Rift Tokens (Seasonal Currency)

**Purpose:** Season-specific cosmetics and event rewards.  
**Earned from:** Chaos Pass, seasonal quests, events.  
**Spent on:** Season shop (skins, charms, banners, emotes).  
**Expires:** At season end, converted to Sparks at 1 token = 5 Sparks after a 7-day warning.  
**Cap:** 5,000.

### 2.4 Hero Contracts (Not a Currency)

A targeted unlock system. Players choose a hero, complete 3 weekly objectives, and unlock them permanently. No premium purchase.

---

## 3. Player Level & Account XP

### 3.1 Account XP Sources

| Action | Account XP |
|---|---|
| Match completion | 40 |
| Time played | 6 XP/min (cap 60) |
| Kill | 10 |
| Assist | 4 |
| Objective event (capture, deposit, return) | 20 |
| Win | 80 |
| Loss | 30 |
| First win of the day | 50 bonus |
| MVP | 40 |
| Quest completion | 50–150 |

**Average match:** 250–350 XP for a 6-minute win with 8 kills.

### 3.2 Level Curve

```
XP_to_next(L) = 200 + 30 × (L - 1)
```

- Level 1 → 2: 200 XP
- Level 10 → 11: 470 XP
- Level 50 → 51: 1,670 XP
- Level 99 → 100: 3,140 XP
- Total to level 100: **165,330 XP** (≈ 55–60 hours)

Level cap: **100**. After level 100, players enter **Prestige** (cosmetic badge, no stat gain). Prestige 1–10, each requires 50,000 XP.

### 3.3 Level Rewards

| Level | Reward |
|---|---|
| Every level | 100 Sparks |
| Every 5 levels | Cosmetic crate token (one common/rare item) |
| Level 5 | "Rookie" banner |
| Level 10 | Ranked unlocked |
| Level 15 | 500 Sparks + 1 Hero Trial token |
| Level 20 | Epic banner |
| Level 30 | All heroes unlocked (if not already) |
| Level 40 | Animated profile frame |
| Level 50 | Legendary emote |
| Level 75 | "Veteran" title |
| Level 100 | "Doomrunner" legendary skin |

No level reward grants gameplay power.

---

## 4. Hero & Weapon Mastery

### 4.1 Hero Mastery (1–20)

Hero XP:

| Action | Hero XP |
|---|---|
| Match completion with hero | 20 |
| Win | 30 |
| Kill | 15 |
| Assist | 6 |
| Objective | 20 |
| Ultimate multi-kill (3+) | 40 |
| MVP | 30 |

```
Hero_XP_to_next(L) = 400 + 200 × (L - 1)
```

Total to level 20: 41,800 XP (≈ 50–70 matches).

Rewards: hero-specific banners, titles, color variants, mastery skins at 10 and 20. No stats.

### 4.2 Weapon Mastery (1–20)

Full details in [02 — Combat & Weapons](02_Combat_Weapons.md). Rewards are cosmetic only.

### 4.3 Mastery Display

- Hero mastery badge appears on the hero card and in the pre-match lineup.
- Weapon mastery appears on the kill card and weapon inspect.
- Mastery is not shown as a power score; it is a dedication signal.

---

## 5. Quests

### 5.1 Daily Quests

- **3 active daily quests**, refreshed at 05:00 local server time.
- One free reroll per day; additional rerolls cost 50 Sparks.
- Quests are mode-agnostic where possible.
- Completing all 3 grants a **Daily Bonus** chest (100 Sparks + 50 Chaos XP).

| Example Quest | Requirement | Reward |
|---|---|---|
| Hot Streak | Get 8 kills | 150 Sparks + 60 Chaos XP |
| Sky Pirate | Deal 1,500 damage while airborne | 180 Sparks + 80 Chaos XP |
| Team Player | Get 5 assists | 120 Sparks + 50 Chaos XP |
| Objective Focus | Capture/defend 2 objectives | 200 Sparks + 100 Chaos XP |
| Boom | Get 3 explosive kills | 160 Sparks + 70 Chaos XP |
| Survivor | Finish a match with 5+ kills and no more than 1 death | 140 Sparks + 60 Chaos XP |
| Fashionista | Play 1 match wearing any cosmetic item | 100 Sparks + 40 Chaos XP |
| Squad Up | Play 1 match with a friend | 100 Sparks + 40 Chaos XP |

**Daily total:** 600–900 Sparks + 300–400 Chaos XP.

### 5.2 Weekly Quests

- **5 active weekly quests**, refreshed Monday 05:00 server time.
- Larger goals; progress across the week.
- Completing 3 grants a **Weekly Chest** (500 Sparks + 250 Chaos XP + 1 Rift Token).
- Completing all 5 grants a **Weekly Bonus** (1,000 Sparks + 500 Chaos XP + 3 Rift Tokens).

| Example Weekly Quest | Requirement | Reward |
|---|---|---|
| Chaos Champion | Win 10 matches | 800 Sparks + 400 Chaos XP |
| Master of Arms | Get 50 kills with 3 different weapons | 700 Sparks + 350 Chaos XP |
| Flag Runner | Capture 3 flags | 900 Sparks + 450 Chaos XP |
| Storm Chaser | Complete 5 Chaos Mode matches | 650 Sparks + 300 Chaos XP |
| Guild Player | Contribute 1,000 guild points | 600 Sparks + 300 Chaos XP |

**Weekly total:** 3,000–4,000 Sparks + 1,500–2,000 Chaos XP.

### 5.3 Season Quests

- 10 season-long quests, unlocked weekly.
- Reward Rift Tokens and cosmetics.
- Story vignettes expand the season lore.
- No quest requires a specific paid item.

### 5.4 Quest Rules

- Quests track server-side.
- Progress is awarded at match end; no mid-match popups that distract.
- Quests can be completed in casual and ranked; not in custom/training.
- Quests are not purchasable with Prisms.
- Re-roll pool is weighted to modes the player plays.

---

## 6. Chaos Pass (Battle Pass)

### 6.1 Structure

| Parameter | Value |
|---|---|
| Season length | 8 weeks |
| Tiers | 50 |
| Chaos XP per tier | 2,500 |
| Total Chaos XP | 125,000 |
| Free track | 20 rewards |
| Premium track | 50 rewards |
| Price | 800 Prisms (≈ $7.99) |
| Premium bundle | 1,200 Prisms (includes 10 tiers + exclusive emote) |
| Tier skip | 100 Prisms per tier (cosmetic only) |
| Pass duration | Entire season; can buy late and claim prior tiers |

### 6.2 Chaos XP Sources

| Source | Chaos XP |
|---|---|
| Match completion | 50 |
| Time played | 6 XP/min (cap 60) |
| Kill | 8 |
| Assist | 4 |
| Objective | 25 |
| Win | 120 |
| Loss | 60 |
| First win of the day | 100 |
| Daily quest | 40–100 |
| Weekly quest | 150–450 |
| Season quest | 300–600 |

**Average engaged player:** 350 Chaos XP per match + 500/day from quests. A 4-match/day player reaches tier 50 in ~7 weeks. A 1-match/day player reaches ~tier 30; catch-up quests and double-XP weekends close the gap.

### 6.3 Free Track Rewards (20)

| Tier | Reward |
|---|---|
| 1 | 100 Sparks |
| 3 | 1 Rift Token |
| 5 | Common banner |
| 8 | 150 Sparks |
| 10 | 50 Prisms |
| 13 | 2 Rift Tokens |
| 16 | Rare emote |
| 20 | Rare weapon skin |
| 23 | 200 Sparks |
| 26 | 3 Rift Tokens |
| 30 | 75 Prisms |
| 33 | Rare banner |
| 36 | 250 Sparks |
| 40 | Epic profile frame (free) |
| 43 | 4 Rift Tokens |
| 46 | 300 Sparks |
| 48 | 100 Prisms |
| 50 | Free legendary banner |

### 6.4 Premium Track Rewards (50)

| Tier | Reward |
|---|---|
| 1 | Epic skin |
| 5 | 100 Prisms |
| 10 | Rare emote |
| 15 | Epic weapon skin |
| 20 | 150 Prisms |
| 25 | Epic skin |
| 30 | Animated banner |
| 35 | 200 Prisms |
| 40 | Epic emote |
| 45 | Legendary charm |
| 50 | Legendary skin + 300 Prisms |

Plus 40 minor rewards (Sparks, Rift Tokens, sprays, titles, profile decorations) so every tier has something.

### 6.5 Pass Rules

- Buying the pass does not grant gameplay power.
- Rewards are claimed manually; "Claim All" available.
- Missed tiers can be purchased with Prisms; no exclusive power.
- Free players can earn 200–300 Prisms per season.
- Pass owners earn 600–800 Prisms back across the track, reducing the effective price of the next pass.
- No pass-exclusive heroes, weapons, or maps.

---

## 7. Achievements

### 7.1 Categories

| Category | Examples | Rewards |
|---|---|---|
| Combat | 100 kills, 25 headshots, 10 explosive multikills | Sparks, banners |
| Movement | 100 rocket-jumps, 50 wall-kicks, 10 km flown | Emotes, titles |
| Objective | 25 captures, 50 deposits, 20 returns | Sparks, profile frames |
| Hero | Mastery 10 with 5 heroes | Hero-specific skins |
| Social | Play 20 matches with friends, join a guild | Banners, emotes |
| Collection | Own 10 skins, 50 cosmetics | Prism bonus, title |
| Challenge | Win a match without dying, 20-kill streak | Legendary banner |

### 7.2 Achievement Rules

- Achievements are retroactive where possible.
- No achievement requires a paid item.
- Rewards are cosmetic/currency only.
- Achievement points contribute to profile level, not combat power.

### 7.3 Example Achievements

| Achievement | Requirement | Reward |
|---|---|---|
| First Blood | Get the first kill of a match | 50 Sparks |
| Sky King | Get 10 airborne kills | 200 Sparks + emote |
| Demolitionist | Destroy 100 destructibles | 300 Sparks + banner |
| Flag Hero | Capture 10 flags | 500 Sparks + profile frame |
| Chaos Survivor | Survive 20 Chaos events | 400 Sparks + title |
| Perfect Run | Win a match with 0 deaths | 1,000 Sparks + rare banner |
| Guild Founder | Create a guild | 200 Sparks + guild banner |
| Season Veteran | Reach tier 50 in a season | 500 Sparks + animated frame |

---

## 8. Ranked Mode

### 8.1 Tiers

| Tier | Rating Range | Divisions | Notes |
|---|---|---|---|
| Bronze | 0–799 | III, II, I | Loss protection until Bronze I |
| Silver | 800–1399 | III, II, I | |
| Gold | 1400–1999 | III, II, I | Seasonal reward at Gold |
| Platinum | 2000–2599 | III, II, I | |
| Diamond | 2600–3199 | III, II, I | Party max 2 tiers apart |
| Chaos | 3200–3699 | III, II, I | Top 1% target |
| Doom | 3700+ | Leaderboard | Top 500 per region |

### 8.2 Placement

- 5 placement matches at the start of each season.
- Placement rating is based on hidden MMR + placement performance.
- New accounts start at 1,000 hidden MMR; visible rank appears after placements.
- Placement cannot place above Platinum III in the first season.

### 8.3 Rating Changes

Use a team-based **OpenSkill/Glicko-2-style** hidden rating, with visible RP derived from it.

```
expected = 1 / (1 + 10^((opponent_rating - player_rating) / 400))
delta = K × (actual - expected)
```

- K = 32 for new players (< 20 ranked matches), 24 for standard, 16 for Diamond+.
- Team rating = average of team members, weighted 60% top player / 40% average.
- Win: +18 to +30 RP; loss: -12 to -24 RP, scaled by match quality.
- Stomp protection: if the match ends with a 2+ tier skill gap, the losing team loses 50% less RP.
- Win streak: +2 RP per consecutive win, max +8.
- Loss streak: no extra loss; avoid spiral.
- Demotion shield: 3 matches at 0 RP before demotion.
- Decay: none below Diamond; Diamond+ loses 25 RP/week after 7 days inactive (max 100).

### 8.4 Ranked Rules

- 4v4 TDM and CTF only at launch.
- No bots.
- No duplicate heroes per team.
- Party: max 3 players; Diamond+ max 2 tiers apart.
- Map pool: 7 maps, rotating each season.
- Disconnect: 120 s reconnect; loss forgiveness if server-side.
- Leaver penalty: 5 min → 30 min → 2 h → 24 h; season ban for repeated offenses.
- Hero selection: ranked uses a **full hero loaner pool** for every player, so progression and spending never affect competitive integrity. Casual uses the player's unlocked heroes and weekly trials.
- No cosmetic advantage; hitboxes and VFX are standardized.

### 8.5 Seasonal Reset

```
new_hidden = 1000 + (old_hidden - 1000) × 0.65
```

- Visible rank resets to placements.
- Top 500 Doom players are recorded in the Hall of Chaos.
- Seasonal rewards: banner at Gold, weapon skin at Platinum, hero skin at Diamond, animated frame at Chaos, top 500 trophy at Doom.

### 8.6 Anti-Smurf & Integrity

- New account MMR starts at 1,000 but accelerates after 5 dominant matches.
- Detect rapid KD/RP climbs; flag for review.
- Device/account linkage for ban evasion, subject to privacy law.
- No phone number requirement at launch (privacy); use behavioral detection.
- Replay review for top 500 leaderboard anomalies.
- Win trading detection: repeated matchups, suspicious surrender patterns.

---

## 9. Leaderboards

### 9.1 Types

| Leaderboard | Scope | Reset |
|---|---|---|
| Ranked Global | World | Seasonal |
| Ranked Regional | 6 regions | Seasonal |
| Friends | Friend list | Seasonal |
| Guild | Guild members | Weekly |
| Hero Mastery | Global per hero | Persistent |
| Chaos Mode | Global score | Weekly |
| Survival | Global waves/time | Weekly |
| Community Goals | Global | Event |

### 9.2 Rules

- Top 500 shown per board; player sees their percentile.
- Regional boards use server region, not IP country.
- Guild boards require 10+ members to qualify.
- Cheaters are removed and rewards revoked.
- Leaderboards are read-only from the client; server-authoritative.
- No pay-to-win leaderboard boosts.

### 9.3 Rewards

- Top 500 Doom: seasonal trophy, animated banner, title.
- Top 100: exclusive emote.
- Top 10: legend profile frame.
- Participation: rank badge and Sparks.
- Rewards are cosmetic; no stat advantage.

---

## 10. Seasonal Events

### 10.1 Season Cadence

- **8-week season**, 6 seasons per year.
- Week 1: launch, new hero skin, pass.
- Week 3: balance patch, limited-time mode.
- Week 4: mid-season event (2 weeks).
- Week 6: community challenge.
- Week 7: double XP / catch-up.
- Week 8: finale, rank rewards, next season tease.

### 10.2 Event Types

| Event | Duration | Example |
|---|---|---|
| Doomstorm Surge | 2 weeks | Double Chaos XP, meteor-heavy Chaos Mode |
| Hero Trial | 1 week | All heroes playable, hero-specific quests |
| Guild War | 1 week | Guilds earn points in TDM/CTF |
| Throwback | 1 week | Classic map variants, retro skins |
| Community Goal | 1 week | Server-wide kills unlock a free cosmetic |
| Ranked Cup | Weekend | Tournament-style bracket |

### 10.3 Event Rules

- Events never sell power.
- Event rewards are earnable by free players.
- Event modes are optional.
- Event currencies expire with clear warnings.
- Events are tested on a staging environment first.

---

## 11. Store & Pricing

### 11.1 Prism Packs

| Pack | Price (USD) | Prisms | Bonus |
|---|---|---|---|
| Pocket Change | $0.99 | 100 | — |
| Starter | $4.99 | 550 | +10% |
| Standard | $9.99 | 1,200 | +20% |
| Premium | $19.99 | 2,500 | +25% |
| Mega | $49.99 | 6,500 | +30% |
| Ultimate | $99.99 | 14,000 | +40% |

Regional pricing is set per storefront. First purchase bonus: +100% Prisms, once per account.

### 11.2 Cosmetic Pricing

| Rarity | Sparks | Prisms | Examples |
|---|---|---|---|
| Common | 800 | — | Color variant, basic banner |
| Rare | 2,200 | 400 | Themed skin, emote |
| Epic | 5,000 | 900 | Hero skin with VFX |
| Legendary | — | 1,600 | Full kit skin, unique VO |
| Mythic | — | 2,500 | Seasonal centerpiece, evolving VFX |

- Legendary/Mythic skins are cosmetic only.
- No skin changes hitboxes, weapon silhouette, or ability VFX readability.
- Team-color compatibility is enforced in ranked.
- Bundles discount 20–35% versus individual items.
- Sales rotate weekly; no fake scarcity.

### 11.3 Chaos Pass

- 800 Prisms or $7.99 direct (platform-dependent).
- Premium bundle: 1,200 Prisms, includes 10 tiers + emote.
- No pay-to-progress stats; tier skips only unlock cosmetics.

### 11.4 Optional Rewarded Ads

- Opt-in only; never mid-match.
- 30-second ad for +50% match Sparks, max 5/day.
- 30-second ad for 1 Rift Token, max 3/day.
- No ads for players under 13; age gate.
- Pass owners can disable ads entirely.
- No ads in ranked.

### 11.5 No Loot Boxes at Launch

- Direct purchase only.
- Free cosmetic chests from progression are not sold for money and disclose contents/odds.
- Duplicate protection: duplicate cosmetic converts to Sparks at 25% value.
- If paid random items are added later, odds must be disclosed and local regulations followed.

---

## 12. Economy Sources & Sinks

### 12.1 Sparks

| Source | Amount |
|---|---|
| Match completion | 20–40 |
| Win bonus | +20 |
| First win of day | 100 |
| Daily quests (3) | 400–600 |
| Weekly quests (5) | 2,000–3,000 |
| Level up | 100 |
| Achievements | 50–1,000 |
| Free pass | 1,500–2,000/season |
| Events | 500–2,000 |
| Duplicate cosmetic | 25% value |

**Sink:** Common/rare skins, emotes, banners, hero contracts, color variants, rerolls.

### 12.2 Prisms

| Source | Amount |
|---|---|
| Purchase | Pack-based |
| Free pass | 200–300/season |
| Premium pass | 600–800/season |
| Achievements | 50–200 |
| First purchase bonus | +100% |

**Sink:** Epic/legendary skins, pass, bundles, tier skips, emotes.

### 12.3 Rift Tokens

| Source | Amount |
|---|---|
| Pass | 15–25/season |
| Seasonal quests | 10–20 |
| Events | 5–15 |

**Sink:** Season shop cosmetics; expires to Sparks.

### 12.4 Inflation Controls

- Soft currency cap: 250,000.
- No trade between players.
- No player-to-player market.
- Prices are fixed; sales rotate.
- Duplicate protection prevents "junk" frustration.
- Free pass gives enough for one rare skin per season.
- Engaged free player can earn an epic skin every 2–3 seasons via Prisms from the pass and achievements; legendary skins are a long-term goal, not a requirement.

---

## 13. Monetization Forecast

### 13.1 Assumptions

| Metric | Conservative | Base | Optimistic |
|---|---|---|---|
| D1 retention | 28% | 33% | 38% |
| D7 retention | 14% | 18% | 22% |
| D30 retention | 5% | 7% | 9% |
| Payer conversion | 1.5% | 2.5% | 4.0% |
| ARPPU / month | $10 | $14 | $18 |
| ARPDAU | $0.035 | $0.050 | $0.070 |

### 13.2 Revenue Scenarios

| DAU | Conservative | Base | Optimistic |
|---|---|---|---|
| 10,000 | $10.5k/mo | $15k/mo | $21k/mo |
| 30,000 | $31.5k/mo | $45k/mo | $63k/mo |
| 100,000 | $105k/mo | $150k/mo | $210k/mo |
| 300,000 | $315k/mo | $450k/mo | $630k/mo |

These are gross revenue before platform fees (15–30%), server costs, and marketing.

### 13.3 Cost Reality Check

A 3-person team with contractors, servers, tools, legal, and marketing needs roughly:

- **MVP:** $30k–$60k cash (excluding founder salaries)
- **Full launch:** $350k–$700k cash over 18–24 months
- **Live ops:** $25k–$60k/month at 30k–100k DAU

At base assumptions, **break-even is around 70k–100k DAU** depending on team cost. This is why the roadmap prioritizes retention and scalable user acquisition, not launch-day revenue.

---

## 14. Live Ops & KPIs

### 14.1 North Star Metrics

| Metric | Target |
|---|---|
| D1 retention | ≥ 33% |
| D7 retention | ≥ 18% |
| D30 retention | ≥ 7% |
| Average session length | 18–25 min |
| Matches per session | 3–5 |
| Crash-free sessions | ≥ 99.5% |
| Match completion rate | ≥ 92% |
| Payer conversion | 2.0–3.0% |
| ARPDAU | $0.045–$0.060 |
| Time to first match | < 3 min |
| Queue time (peak) | < 45 s |
| Report rate | < 0.5% of matches |
| Cheater report substantiation | > 60% |

### 14.2 Live Ops Calendar

| Week | Content |
|---|---|
| 1 | Season launch, pass, new skin line |
| 2 | Balance patch, community challenge |
| 3 | Limited-time mode |
| 4 | Mid-season event, new hero skin |
| 5 | Guild war |
| 6 | Double XP weekend |
| 7 | Ranked cup, catch-up quests |
| 8 | Season finale, rewards, teaser |

### 14.3 Content Cadence for a 3-Person Team

- **Season:** 1 new hero skin line (4–6 skins), 1 pass, 2 emotes, 1 banner set.
- **Mid-season:** 1 event, 1 mode modifier, 1 free cosmetic.
- **Monthly:** balance patch, store refresh, bug fixes.
- No new hero every season with a 3-person team; target **1 new hero every 2 seasons** after launch, with a 4-hero launch buffer.

---

## 15. Monetization Ethics & Compliance

- **Age gate** at first launch; under-13 experience disables purchases, chat, voice, and ads.
- **Parental controls:** spend limits, purchase approval, chat/voice off by default for minors.
- **Odds disclosure** for any random cosmetic item.
- **Refund policy** follows platform rules.
- **Regional pricing** and local currency.
- **No dark patterns:** no fake countdowns, no "buy now or lose it" pressure except genuine event end dates.
- **No pay-to-win** in marketing or design.
- **Transparent pass progress:** show exact XP remaining.
- **Spend cap alerts** for high spenders.
- **Cool-down** after large purchases.
- **No gambling mechanics** at launch.

---

## 16. Economy Acceptance Criteria

- [ ] A free player can unlock every hero without spending money.
- [ ] No purchasable item affects health, damage, speed, cooldowns, or matchmaking.
- [ ] A free player can earn 200+ Prisms per season.
- [ ] A pass owner earns enough Prisms back to reduce next pass cost.
- [ ] Daily quests take 20–40 minutes total.
- [ ] Weekly quests take 2–4 hours total.
- [ ] Account level 100 takes 50–65 hours.
- [ ] Chaos Pass tier 50 takes 25–35 hours over 8 weeks.
- [ ] Ranked placement is transparent and cannot be bought.
- [ ] Store prices are regionalized and testable.
- [ ] Duplicate cosmetics convert fairly.
- [ ] All currency transactions are server-validated and logged.
- [ ] Under-13 accounts have purchases, chat, voice, and ads disabled.
