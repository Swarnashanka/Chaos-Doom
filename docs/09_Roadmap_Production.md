# 09 — Roadmap & Production Plan

**Version:** 1.0  
**Owner:** Production  
**Team:** 3 core people + selective contractors  
**Status:** Plan approved for MVP; full production gated by milestone reviews

---

## 1. Production Reality

A 3-person team can ship a commercial mobile multiplayer game, but **not** by building all 20 heroes, 10 maps, 8 modes, voice, replays, and a battle pass at once.

The plan is built on three rules:

1. **Validate the fun before building the metagame.**
2. **Buy or outsource what does not require full-time staff.**
3. **Cut scope at gates, not quality at launch.**

### 1.1 Core Team

| Role | Responsibilities | Time |
|---|---|---|
| **Producer / Game Designer** | Vision, systems, balancing, live ops, community, QA coordination, store/compliance | Full-time |
| **Unity Engineer** | Gameplay, movement, combat, physics, networking, backend integration, build pipeline | Full-time |
| **3D Artist / Animator** | Characters, environments, VFX, UI art, animation, optimization | Full-time |

### 1.2 Contractors / Part-Time

| Role | When | Scope |
|---|---|---|
| Backend engineer | Month 2–4, then as needed | PlayFab/Azure functions, match result pipeline |
| Audio designer | Month 4–8 | SFX, music, mix, VO direction |
| UI/UX designer | Month 3–6 | Wireframes, visual polish, store art |
| Animator | Month 5–12 | Hero animations, ragdolls, emotes |
| QA tester | Month 10+ | Device matrix, network, monetization |
| Community/mod | Pre-launch | Discord, reports, moderation |
| Marketing/UA | Pre-launch | Creatives, store assets, campaigns |

**Do not hire a full-time backend engineer for MVP.** Use PlayFab + one contractor for the result pipeline.

---

# PART I — 3-MONTH MVP

## 2. MVP Goal

Prove that **jetpack physics combat is fun, readable, and technically viable online on mobile** — not that the full game is complete.

### 2.1 MVP Scope (Must Have)

| Area | MVP |
|---|---|
| Map | 1 map: Riftyard (graybox + first art pass) |
| Heroes | 4: Rook, Kestrel, Wisp, Lumen |
| Weapons | 4: Chatter AR, Double Trouble shotgun, Longlook DMR, Boomtube rocket |
| Grenades | Frag only |
| Mode | 4v4 Team Deathmatch, first to 25 kills or 6 minutes |
| Bots | Standard bots for offline/tutorial/fill |
| Online | Fusion 2.1 dedicated server, 1 region (US East or EU) |
| Controls | Touch, controller support optional |
| Meta | PlayFab login, profile, soft currency, 1 cosmetic set |
| Progression | Account XP and hero mastery (basic) |
| UI | Home, mode select, hero select, HUD, results, settings |
| Anti-cheat | Server authority, basic validation, integrity check |
| Analytics | Match start/end, FPS, crash, weapon/hero stats |

### 2.2 Explicit MVP Exclusions

- 20 heroes, 10 maps, 12 weapons.
- CTF, FFA, Chaos Mode, ranked.
- Battle pass, store, guilds, friends, voice, spectator, replays.
- Cosmetics beyond one test set.
- Full animation set; use shared locomotion + 2 abilities per hero.
- Localization beyond English.
- iOS/Android store submission (TestFlight/Internal Testing only).

### 2.3 MVP Success Criteria

- 20 external playtesters complete 3+ matches each.
- 70% say "I want to play again" (top-2 box).
- Match completion ≥ 85%.
- 30 FPS on a Snapdragon 660-class device.
- Crash-free sessions ≥ 98%.
- Average queue < 60 s in one region during test windows.
- No critical desync or economy exploit.
- At least one "clip-worthy" physics moment per match.

If these fail, **do not proceed to full production**. Iterate the core for 4–6 weeks.

---

## 3. MVP Week-by-Week Plan

### Weeks 1–2 — Foundation

| Task | Owner | Output |
|---|---|---|
| Create Unity 6 URP project, folders, asmdefs | Engineer | Clean project skeleton |
| Input System + touch prototype | Engineer | Move/look/jump on device |
| Character controller + camera | Engineer | Run, jump, double jump, slide |
| Jetpack prototype | Engineer | Fuel, thrust, regen, UI meter |
| Graybox Riftyard | Artist | Playable 1-lane blockout |
| Fusion host-mode prototype | Engineer | 2 players can see each other |
| PlayFab project + login | Engineer | Guest login, display name |
| Art style board / placeholder kit | Artist | 20 reference images, palette |

**Gate:** A player can run, jump, double-jump, jetpack, and slide in a graybox for 2 minutes without falling through the world.

### Weeks 3–4 — Core Combat

| Task | Owner | Output |
|---|---|---|
| Hitscan weapon + damage | Engineer | Chatter AR works |
| Projectile + explosion | Engineer | Boomtube works |
| Health, death, respawn | Engineer | 4v4 loop |
| Ragdoll prototype | Artist/Engineer | Deaths launch bodies |
| Dodge roll + i-frames | Engineer | Dodge works server-side |
| Hero ability framework | Engineer | Data-driven abilities |
| Rook + Kestrel kits | Designer/Engineer | Shield, bash, grapple, dive |
| HUD wireframe + first pass | Artist | Health, fuel, ammo, abilities |
| Riftyard lanes + vertical routes | Artist | 3 lanes, 2 jetpack routes |

**Gate:** Two players can fight, die, respawn, and use one ability each in a graybox. Explosions visibly launch players.

### Weeks 5–6 — Online Vertical Slice

| Task | Owner | Output |
|---|---|---|
| Fusion Server Mode + dedicated build | Engineer | Headless server runs |
| Server-authoritative hit validation | Engineer | No client damage |
| Prediction + reconciliation | Engineer | Playable at 150 ms |
| 4v4 match flow | Engineer | Lobby → hero select → match → results |
| Wisp + Lumen kits | Designer/Engineer | 4 heroes playable |
| Shotgun + DMR | Engineer | 4 weapons |
| Bots | Engineer | Fill and offline |
| PlayFab inventory + soft currency | Engineer/Contractor | Sparks grant |
| First art pass: Riftyard | Artist | Theme, lighting, props |
| 4 hero blockouts + silhouettes | Artist | Readable at 20 m |

**Gate:** 8 external testers play a 4v4 online match on Riftyard. Server stays up for 30 minutes. No game-breaking desync.

### Weeks 7–8 — Feel & Content

| Task | Owner | Output |
|---|---|---|
| Movement tuning pass | Designer/Engineer | Run/jump/jetpack feel |
| Weapon balance pass | Designer | TTK 0.6–1.4 s |
| Ragdoll polish + pooling | Artist/Engineer | 3 ragdolls, low-end |
| Destructible crates/barrels | Engineer | Physics interactions |
| Hero animations (shared + abilities) | Artist | 4 heroes readable |
| VFX pass | Artist | Muzzle, impacts, explosions, ults |
| Audio placeholder pass | Contractor | Weapon/ability/UI SFX |
| Onboarding tutorial | Designer | 3-minute tutorial |
| Settings: sensitivity, quality, aim assist | Engineer | Playable on low-end |
| Analytics events | Engineer | Funnel + match stats |

**Gate:** A new player can complete the tutorial and one online match without external help. 30 FPS on low-end.

### Weeks 9–10 — MVP Polish

| Task | Owner | Output |
|---|---|---|
| UI art pass | Artist | Home, hero select, HUD, results |
| Cosmetic set (Rook) | Artist | 1 skin, 1 banner, 1 emote |
| Account XP + hero mastery | Engineer | Basic progression |
| Daily login reward | Engineer | 1 reward |
| Anti-cheat validation | Engineer | Speed/fire/ammo checks |
| Crash/ANR fixes | Engineer | 98% crash-free |
| Device matrix test | QA contractor | 6 devices |
| Load test: 50 bot matches | Engineer | Server CPU/bandwidth |
| Store page assets (internal) | Producer | Screenshots, icon, description |
| Community Discord + feedback form | Producer | Playtest pipeline |

**Gate:** 20 external testers, 3 matches each. Collect NPS, fun rating, bug reports, clip moments.

### Weeks 11–12 — Test & Decide

| Task | Owner | Output |
|---|---|---|
| Fix top 20 bugs | All | Stable build |
| Balance pass from test data | Designer | Weapon/hero tuning |
| Performance pass | Engineer/Artist | 30 FPS stable |
| Build pipeline + signing | Engineer | Reproducible builds |
| Playtest report | Producer | Go/no-go recommendation |
| Full production plan update | Producer | Scope, budget, schedule |
| Investor/publisher deck (optional) | Producer | 10-slide deck + demo |

**Gate:** Go/no-go for full production. If no-go, iterate core for 4–6 weeks; do not add features.

---

## 4. MVP Budget

### 4.1 Cash Costs (Excluding Founder Salaries)

| Item | Low | High |
|---|---|---|
| Contractor art/animation | $8,000 | $18,000 |
| Audio | $2,000 | $5,000 |
| Backend contractor | $3,000 | $8,000 |
| QA/devices | $1,000 | $3,000 |
| Tools/assets | $1,000 | $3,000 |
| Servers/PlayFab | $500 | $1,500 |
| Legal/company | $2,000 | $5,000 |
| Marketing/playtest | $1,000 | $4,000 |
| Contingency (15%) | $3,000 | $7,000 |
| **Total cash** | **$21,500** | **$54,500** |

### 4.2 Opportunity Cost

If the 3 founders take a reduced salary of $2,500/month each for 3 months: **$22,500**. Full market salaries would be $75,000–$120,000 for 3 months. This is why MVP scope must be small.

### 4.3 MVP Server Cost

One region, 2–10 concurrent matches during test windows:

- 10 servers × 4 hours/day × $0.10/hour × 30 days ≈ **$120/month**.
- PlayFab free/dev tier + Azure Functions consumption ≈ **$50–$200/month**.
- Total: **< $500/month** during MVP.

---

# PART II — FULL PRODUCTION ROADMAP

## 5. Full Production Timeline (24 Months)

A realistic path for a 3-person core team with contractors. Global launch at **Month 24**, soft launch at **Month 17–19**.

```
Month 0–3    MVP / Core validation
Month 3–6    Vertical slice / Pre-production complete
Month 6–10   Alpha / Content production
Month 10–14  Beta / Feature complete
Month 14–17  Soft launch (2–3 countries)
Month 17–21  Soft launch iteration / Scale
Month 21–24  Global launch prep / Launch
Month 24+    Live ops
```

### 5.1 Phase 0 — MVP (Months 0–3)

**Goal:** Validate jetpack physics combat online.

**Deliverables:**

- 1 map, 4 heroes, 4 weapons, TDM, dedicated server, PlayFab login.
- 20 external playtesters.
- Go/no-go decision.

**Gate:** MVP success criteria met.

---

### 5.2 Phase 1 — Vertical Slice (Months 3–6)

**Goal:** Prove the full game fantasy in one polished slice.

**Deliverables:**

- 6 heroes (add Volt, Oasis), 6 weapons, 2 maps (Riftyard + Ember Spire).
- FFA and CTF prototypes.
- Chaos Mode prototype (1 event: Meteor Shower).
- Full HUD/UX pass.
- Account level 1–20, daily quests v1.
- 1 cosmetic set per starter hero.
- Dedicated servers in 2 regions.
- 30 FPS low-end; 60 FPS high-end.
- 100 external testers.

**Gate:** D1 retention ≥ 30% in a 2-week test; match completion ≥ 90%; "fun" score ≥ 4/5.

---

### 5.3 Phase 2 — Alpha (Months 6–10)

**Goal:** Feature-complete core game; content production at scale.

**Deliverables:**

- 10 heroes (2 per role), 8 weapons, 4 maps.
- TDM, FFA, CTF, Chaos Mode with 6 events.
- Ranked v1 (TDM only), account level 1–50.
- Chaos Pass v1 (free + premium), store v1.
- Friends, party, guilds v1.
- Reconnect, report, basic moderation.
- 3 regions; 500 external testers.
- Art pipeline: modular kits, 2 heroes/month, 1 map/6 weeks.

**Gate:** Feature complete; no critical blockers; 30 FPS on min device; economy telemetry working.

---

### 5.4 Phase 3 — Beta (Months 10–14)

**Goal:** Content-complete launch candidate; balance and monetization validation.

**Deliverables:**

- 16 heroes, 10 weapons, 6 maps.
- All 4 launch modes; ranked TDM + CTF.
- Chaos Pass 50 tiers, full store, 20+ skins.
- Guilds, voice, spectator, replays.
- 6 regions; 5,000 external testers.
- Localization: English, Spanish, Portuguese, Hindi, Indonesian, German, French.
- Anti-cheat detection pipeline; ban tools.
- Customer support and moderation workflows.
- Store compliance, privacy, age gate.

**Gate:** Content complete; D7 ≥ 15%; crash-free ≥ 99%; no P0 bugs; monetization conversion ≥ 1.5% in test.

---

### 5.5 Phase 4 — Soft Launch (Months 14–17)

**Goal:** Validate retention, monetization, and live ops in small markets.

**Markets:** Canada, Australia, Philippines (English); optionally Mexico/Brazil for Spanish/Portuguese.

**Deliverables:**

- 20 heroes, 8 maps, 12 weapons.
- Full launch modes + Chaos Mode events.
- Ranked season 0; Chaos Pass season 1.
- Live ops calendar; 2 events.
- UA creatives; store optimization.
- Server scaling to 10k CCU; load tests.
- Support SLA; refund flow; ban appeals.

**Gates:**

- D1 ≥ 33%, D7 ≥ 18%, D30 ≥ 7%.
- Payer conversion ≥ 2%.
- ARPDAU ≥ $0.04.
- Crash-free ≥ 99.5%.
- Queue < 45 s peak.
- No critical economy exploit.
- Server cost per DAU within budget.

If gates fail, **do not global launch**. Iterate retention/monetization for 8–12 weeks.

---

### 5.6 Phase 5 — Global Launch (Months 17–24)

**Goal:** Scale to 1M registered players and establish live ops.

**Deliverables:**

- 20 heroes, 10 maps, 12 weapons.
- All launch modes + 1 post-launch mode (KOTH).
- 6–8 regions; 1M registered capacity.
- Season 1 global; localized store and support.
- Creator program, community tournaments, ranked leaderboards.
- Marketing: store featuring, UA, influencer clips, launch event.
- 24/7 monitoring, on-call, incident response.

**Gate:** Launch readiness checklist complete; capacity test at 2× expected CCU.

---

## 6. Content Production Plan

### 6.1 Heroes

| Phase | Heroes | Cadence |
|---|---|---|
| MVP | 4 | Weeks 1–10 |
| Vertical slice | 6 | +2 in 8 weeks |
| Alpha | 10 | +4 in 16 weeks |
| Beta | 16 | +6 in 16 weeks |
| Soft launch | 20 | +4 in 12 weeks |
| Post-launch | +1 every 2 seasons | 3–4 months per hero with 3-person team |

**Per hero effort:** 120–180 hours (design, blockout, rig, animate, VFX, UI, balance, QA). With 3 people, 2 heroes/month is aggressive; plan 1–2.

### 6.2 Maps

| Phase | Maps |
|---|---|
| MVP | 1 (Riftyard) |
| Vertical slice | 2 (+Ember Spire) |
| Alpha | 4 |
| Beta | 6 |
| Soft launch | 8 |
| Launch | 10 |

**Per map effort:** 200–300 hours (blockout, art, lighting, collision, hazards, optimization, QA). 1 map per 6–8 weeks with one artist is realistic; outsource 2–3 maps.

### 6.3 Weapons

- 12 primaries at launch.
- 1 new weapon per season post-launch (optional; weapons are free).
- Each weapon: 40–60 hours (model, animations, VFX, audio, balance, QA).

### 6.4 Cosmetics

- 1 skin per hero at launch (20).
- 4–6 skins per season.
- 2–3 emotes per season.
- Banners, charms, spawn effects.
- Outsource 50% of skin production to keep core team on gameplay.

### 6.5 Live Ops Content

| Cadence | Content |
|---|---|
| Weekly | Store rotation, quests, leaderboard reset |
| Biweekly | Balance patch, bug fixes |
| Seasonal (8 weeks) | Pass, skins, event, mode modifier |
| Quarterly | New hero or map, major feature |

---

## 7. Staffing & Budget

### 7.1 Full Production Budget (24 Months)

| Category | Low | High |
|---|---|---|
| 3 core salaries (24 months, reduced) | $360,000 | $540,000 |
| Contract art/animation | $60,000 | $120,000 |
| Audio | $15,000 | $30,000 |
| Backend/DevOps contractor | $20,000 | $50,000 |
| QA | $20,000 | $50,000 |
| UI/UX contractor | $10,000 | $25,000 |
| Tools/licenses | $10,000 | $25,000 |
| Legal/company/accounting | $15,000 | $30,000 |
| Servers/PlayFab/Azure (24 months) | $30,000 | $80,000 |
| Marketing/UA | $100,000 | $300,000 |
| Community/events | $10,000 | $30,000 |
| Contingency (15%) | $100,000 | $190,000 |
| **Total** | **~$750,000** | **~$1,470,000** |

**If founders take no salary**, cash requirement is roughly **$300k–$600k**. If salaries are market-rate, the high end is realistic for a small studio in a high-cost region.

### 7.2 Funding Milestones

| Milestone | Use of Funds |
|---|---|
| MVP | $30k–$60k |
| Vertical slice | $100k–$150k |
| Alpha | $250k–$350k |
| Beta/soft launch | $400k–$600k |
| Global launch | $750k–$1.2M |

### 7.3 Revenue Break-Even

At base assumptions (2.5% payer conversion, $14 ARPPU, $0.05 ARPDAU):

- 30k DAU ≈ $45k/month gross
- 70k DAU ≈ $105k/month gross
- 100k DAU ≈ $150k/month gross

After platform fees (15–30%) and infrastructure, a 3-person team with contractors needs roughly **70k–100k DAU** to be sustainable. Plan for 18–24 months of runway, not 6.

---

## 8. Production Cadence

### 8.1 Sprint Structure

- **2-week sprints.**
- Monday: planning (60 min).
- Daily: 15-min standup.
- Friday: demo + retrospective (45 min).
- Sprint goals: 1 gameplay feature, 1 content piece, 1 bug/polish category.

### 8.2 Milestone Reviews

Every 6–8 weeks:

- Playable build on device.
- Metrics review.
- Scope/quality/risk review.
- Go/conditional-go/no-go decision.

### 8.3 Source Control

- Git + Git LFS for art.
- Branch strategy: `main` (stable), `dev` (integration), `feature/*`.
- PR review required for gameplay/netcode.
- Daily build from `dev`; weekly build from `main`.
- Art assets validated on import (scale, materials, LODs, collision).

### 8.4 Build Cadence

- **Daily:** internal Android dev build.
- **Weekly:** Android/iOS test build + dedicated server.
- **Per milestone:** signed release candidate.
- **Soft launch:** staged rollout 5% → 25% → 50% → 100%.

### 8.5 QA Cadence

- Automated smoke test per build (login, queue, match, result).
- Manual device matrix weekly after alpha.
- Network simulation: 3G, 150 ms, 2% loss.
- Monetization sandbox tests before each store update.
- Load test before each region/major event.

---

## 9. Launch Readiness Checklist

### 9.1 Product

- [ ] 20 heroes, 12 weapons, 10 maps, 4 launch modes.
- [ ] Tutorial, onboarding, practice range.
- [ ] Ranked, leaderboards, seasons, Chaos Pass.
- [ ] Friends, party, guilds, voice, spectator, replays.
- [ ] Store, inventory, currency, purchase restore.
- [ ] Localization for launch languages.
- [ ] Accessibility settings complete.
- [ ] Age gate, privacy, parental controls.

### 9.2 Technical

- [ ] 30 FPS on min device, 60 FPS on recommended.
- [ ] Crash-free ≥ 99.5%.
- [ ] Queue < 45 s peak.
- [ ] Match completion ≥ 92%.
- [ ] Reconnect works.
- [ ] Anti-cheat validation and ban tools.
- [ ] Server autoscaling tested at 2× expected CCU.
- [ ] Backups, disaster recovery, on-call runbook.
- [ ] No secrets in client; penetration test passed.
- [ ] Store builds signed and staged.

### 9.3 Live Ops

- [ ] Season 1 content ready.
- [ ] Store rotation scheduled.
- [ ] Community events and creator program.
- [ ] Support macros, refund flow, ban appeals.
- [ ] Analytics dashboards and alerts.
- [ ] Incident response plan.
- [ ] Marketing assets and UA campaigns.

### 9.4 Legal / Platform

- [ ] Trademark clearance for "Chaos Doom."
- [ ] Privacy policy, terms, EULA.
- [ ] Age ratings (ESRB, PEGI, IARC).
- [ ] Loot box / odds disclosure (if applicable).
- [ ] Platform compliance (Google Play, App Store).
- [ ] Music/SFX licenses.
- [ ] Voice chat consent and moderation policy.
- [ ] Data processing agreements (PlayFab, Vivox, Azure).

---

## 10. Risks & Mitigations

| Risk | Likelihood | Impact | Mitigation |
|---|---|---|---|
| Core loop not fun | Medium | Fatal | MVP gate; iterate before content |
| Netcode too complex for 3 people | High | High | Fusion, host-mode prototype, contractor review |
| Art scope too large | High | High | Modular kits, outsourcing, 1 map/6 weeks |
| 20 heroes unbalanced | High | Medium | Launch 20 but balance via telemetry; 4-hero MVP |
| Server costs | Medium | High | 8-player matches, 30 Hz, autoscaling, regional density |
| Cheating | High | High | Server authority, integrity APIs, replay review |
| Soft launch metrics fail | Medium | High | 3-month iteration budget; UA pause |
| Team burnout | High | High | Scope gates, no crunch, contractors |
| Platform rejection | Low | High | Compliance review early; age gate; privacy |
| Marketing CPI too high | High | High | Organic clips, creator program, soft launch learnings |
| Legal/IP issue | Low | Fatal | Trademark clearance, original assets, legal review |

---

## 11. KPIs & Gates

### 11.1 MVP Gate

- 20 playtesters, 3+ matches each.
- 70% "play again" top-2 box.
- 30 FPS min device.
- Crash-free ≥ 98%.
- No critical desync.

### 11.2 Vertical Slice Gate

- D1 ≥ 30% in 2-week test.
- Match completion ≥ 90%.
- Fun score ≥ 4/5.
- 100 testers.

### 11.3 Alpha Gate

- Feature complete.
- 30 FPS min device.
- Economy telemetry working.
- No P0 bugs.
- 500 testers.

### 11.4 Beta Gate

- Content complete.
- D7 ≥ 15%.
- Crash-free ≥ 99%.
- Payer conversion ≥ 1.5%.
- 5,000 testers.

### 11.5 Soft Launch Gate

- D1 ≥ 33%, D7 ≥ 18%, D30 ≥ 7%.
- Payer conversion ≥ 2%.
- ARPDAU ≥ $0.04.
- Queue < 45 s.
- Crash-free ≥ 99.5%.
- Server cost per DAU within budget.

### 11.6 Global Launch Gate

- 2× capacity load test passed.
- Season 1 content ready.
- Support and moderation staffed.
- Marketing budget approved.
- Legal/platform checklist complete.

---

## 12. Post-Launch Plan (First 12 Months)

| Month | Focus |
|---|---|
| 1 | Stability, hotfixes, queue times, first balance patch |
| 2 | Season 2, new skins, community tournament |
| 3 | New hero (21), KOTH mode |
| 4 | Season 3, map variant, creator program |
| 5 | New map, balance pass, QoL |
| 6 | Season 4, anniversary event |
| 7 | New hero (22), Survival Arena beta |
| 8 | Season 5, guild wars |
| 9 | New map, Payload beta |
| 10 | Season 6, ranked cup |
| 11 | New hero (23), performance pass |
| 12 | Year 1 finale, season 7, roadmap update |

**Content cadence:** 1 new hero every 2 seasons, 1 new map every 2 seasons, 4–6 skins per season, 1 event per season. This is sustainable for 3 people with contractors.

---

## 13. Scope Cut List (If Behind Schedule)

Cut in this order:

1. Voice chat (use pings/text).
2. Spectator free cam (keep player POV).
3. Replay sharing (keep server review).
4. Guild hall (keep guilds/quests).
5. 2 maps (launch 8).
6. 4 heroes (launch 16; add post-launch).
7. Post-launch modes (KOTH, Survival, Payload, Bomb).
8. Ranked CTF (launch TDM only).
9. Cosmetic rarity tiers (simplify store).
10. Localization beyond 3 languages.

**Do not cut:**

- Server authority.
- 30 FPS min device.
- Tutorial.
- Core 4 modes? Keep TDM, FFA, CTF, Chaos if possible; cut Chaos events before cutting the mode.
- Fair monetization.
- Anti-cheat basics.
- Privacy/age gate.

---

## 14. Final Recommendation

**Build the MVP in 3 months.** Do not start full production until 20 external players independently ask to play again.

If the MVP proves fun:

- Spend Months 3–6 on a vertical slice, not on more heroes.
- Spend Months 6–10 on content and systems in parallel.
- Soft launch in 2–3 small markets for 3 months before global.
- Keep the 3-person team focused on gameplay, netcode, and art direction; outsource skins, maps, audio, and QA.
- Treat live ops as a product, not a afterthought.

The commercial opportunity is real, but the graveyard is full of indie multiplayer games that launched with 20 heroes and no players. Chaos Doom wins by shipping a **small, excellent, fair core** first.
