# Closed Topics — Heartforge

Archive of finished work and session logs. Split out of `Docs/OPEN_TOPICS.md` on 2026-11-30 (owner
decision). `Docs/OPEN_TOPICS.md` now lists only what is still open; the details of finished items live
here. Entries were moved as written; only headings were tightened to `###`.

Order: newest first within each part. Previous single-list header (version 2.26, 2026-11-24): "Closed
topics are deleted, not archived". That line is superseded: this file is the archive.

Contents:
- **A · Closed work, by date** (2026-11-24 back to 2026-10-07)
- **B · Session log** (2026-11-30 back to 2026-10-20)
- **C · Snapshot of the old sections 1-5** (as they stood on 2026-11-30, before the split). Section
  numbers are kept, so older pointers such as "OPEN_TOPICS 1.7" or "section 4.4" still resolve here.
  Open parts of these sections were repeated, shortened, in `Docs/OPEN_TOPICS.md`; this copy is complete.

---

## A · Closed work, by date

### Closed 2026-12-28: release 0.4.5
The 14 bugs from the spec check (B1-B14) and the owner's picks of 2026-12-26 for D1, D2, D3, D6 and D7. The rules are in the specs.
- **D1 Support Tower:** each hit applies the statuses the players' weapons have, Freeze without one (owner's idea; the aura for towers in
  range was turned down). **D2** knockback of 0.26 on Chasers, Gunners and Saboteurs. **D3** Marksman's Trial evolves after 20 kills, Adaptive
  Plating after 18 waves. **D6** weapon tracks base 2, Fire Speed 7. **D7** three copies keep the +15 %.
- **B1** Endless Temper follows a slot swap. **B2** the Salvage Cache counts the whole wave. **B3** Splitters split in boss fights. **B4** Forge
  Charge hits as wide as its lane. **B5** repair prices and used free repairs are saved, right after the repair. **B6** relics of guests and
  friends evolve. **B7** hint for the first Skill Point. **B8** Core and boss warnings skip the shared sound budget. **B9** Burn and Poison on the
  player keep their tick timer. **B10** Splitshot's two bolts fly side by side. **B11** no gate closed for three waves. **B12** key names. **B13**
  texts. **B14** a solo start ends an open online session.
- **Also fixed:** once-per-stage skills (Second Wind, Last Bastion, Field Repair, Forward Foundations) could stay used in the next Endless
  round, because the stage numbers repeat.
- **Checked:** 509 Edit Mode tests; autopilot runs with the Engineer in Stage 2, the Stage 3 boss (2 of 2 Splitters split), three-player co-op
  in Stage 2, online with the built client (0 mismatches), leave and Continue (2 repairs kept) and a Support Tower that applied Burn, Freeze, Poison and Bleed: no exceptions. Built for
  Windows, zipped for depot 5420921.
- **Not seen in play:** B1, B6 and B14 (tests or code only), B8 (sound), B12's screens; the feel of the knockback.

### Closed 2026-12-26: bugs found while merging the docs, and the specs checked against the code
- **An online Endless run counted as solo**, also on the Steam leaderboard. The run now keeps the most players any wave had
  (`RunSaveData.MostPlayers`). Seen in an online Endless run whose client left in wave 1: the history says 2 players. The Steam upload itself
  was not run.
- **Tower restart is the same for host and client:** Interact ends a Tower Surge outage, a Saboteur's 4 s run out. The board message
  carries `:surge` or `:off`, so the next build needs a new version number.
- **Local co-op:** a guest's Pact of Signatures now strengthens P1's class power, the only one that runs; guests get no class cards, which did
  nothing for them (the real fix is D4 in `OPEN_TOPICS.md`).
- **Removed as unused:** `CoopRules.SecondBossHealthShare` (0.6 / 0.8), `ArsenalProjectileBudgetHeadroom`, three values in `InputAssistData`.
- **Comments:** 155 lines in 101 files named docs that no longer exist and now name the spec. Paper names with a point id ("PLAYTEST_2026-12-22
  U4") stay, like ticket numbers; the table in `README.md` resolves them.
- **All 18 specs and the glossary compared with assets and code.** The tables were almost all right; about 60 statements
  around them were wrong or incomplete and are corrected. Not checkable: dates and reasons under "Decisions".
- 502 Edit Mode tests passed, 1 skipped; probes `online endless endrun` and `coop3 god 1` without exceptions.

### Closed 2026-12-26: docs merged into one spec per system
- The dated proposals, slices, documents 01-09 and earlier specs became 18 specs in `Docs/Specs/`, `ROADMAP.md`, `GLOSSARY.md` and
  the index `README.md`; the design principles went into Vision §5.7. The rules were checked against code while merging.
- The old papers are deleted (owner: "Git behält sie"); the last commit with them is `e0f8b9b7`. This file still names them.
- Where paper and game disagreed, the specs describe the game; the points that need a decision are in `OPEN_TOPICS.md`.

### Closed 2026-12-26: release 0.4.4 (packages P1-P8)
- **Eight packages, one agent and one worktree each**, merged once. Plan, decisions G1-G24 and results: `Specs/DIY/RELEASE_0_4_4_2026-12-26.md`.
- **Gates:** they change at half a wave with a 3 s warning, the HUD shows the order, standing in an open gate hurts, a flanker pack from
  Stage 2, Salvage Caches at least 10 m away. **Mines** are thrown 4 m, +6 per copy, four charge cards.
- **Factory removed**; its three Scrap cards stay. The **Salvager** and "Factory tier 4" could never be reached (progress was saved only from
  tier 4, and three tiers exist); now 3,000 and 8,000 Scrap in one run.
- **Shop:** each local co-op player has an own column, prices 1.5 x income, held weapons can come back, quitting in the shop or at a card
  choice brings the same screen back and no wave is lost.
- **Menus:** Upgrades as list and detail, Records with filters and a full-size card, one menu scale on every profile, the guided run asked
  once and then in Settings. **Music** goes on where it stopped. **Online:** version check, one pause for all, damage split, drones.
- **Two code reviews before the build** found five bugs, all fixed: a co-op guest's card and weapon upgrade lost on Continue from the
  shop; a shop that could not close without a guest's pad; bought limits reset with another player count; Precision Assay never
  offered to status weapons; a third mine charge without effect.

The entries as they stood:

- **0.4.3 is built (2026-12-26; it holds 0.4.2 too).** `Specs/DIY/RELEASE_0_4_3_2026-12-26.md`. **Play it and judge:**
  - **Shop prices by income:** 0.6 x the mean of the last three waves is far below 0.4.2 early on (first shop: a normal card about
    10 Scrap with 238 in the wallet, a reroll 2). One constant, `ShopService.NormalCardIncomeShare`; the floor is
    `MinIncomePerSeat` (20).
  - **Heat on shop prices:** +5 % per level (agent default, `HeatRules.ShopPricePerLevel`) on top of Heat 4's +15 %.
  - **The Stage 4 boss** fires its Spiral 35-47 % less often, the price of a warning one can walk out of.
  - **Music by ear:** the loops stream now; listen to the loop points and the change at a boss.
  - **DX11:** whether the Editor hangs stay away shows only over days.
  (→ §A 2026-12-26 release 0.4.3)


  - **The shop prices.** C2's defaults are all bases x3 and +15 % per wave (Stage 1 wave 3 about 31-101, Stage 5 after
    the boss 66-215), measured on Profile 2 with its discounts; local co-op priced per seat like solo (E21). Not tried
    on a fresh profile.

  - **Still to decide:** what replaces the crit-only effects that are dead on status weapons now (the Arc Caster's
    "a critical hit arcs to three", Brittle Frost, Precision Assay, the Freeze crit text).

- **0.4.3 follow-ups (noticed by the package agents, left alone).** (a) Online has no version check: 0.4.2 and 0.4.3 can connect and
  then disagree. (b) A client's own run-end page has no damage split (only the host counts). (c) A client's Sentry Drones find no
  enemies online. (d) Explosions drop the Arc Caster's shock bonus. (e) Quitting inside a shop loses that shop; Continue with
  an open card reward may skip a wave (read, not tried). (f) A player slowed by Stage 2's boss needs 1.84 s out of Tower Surge's middle,
  the warning is 1.6 s. (g) Run-end and history texts still say "wave 7" for a run that ends at the boss.


- **0.4.1 C5 (D2 online): the "everyone confirms" pause is local co-op only.** Online the pause is still a panel over a
  running game that locks only the local player's input (COOP_ONLINE step 7), so it freezes no one else. D2 online needs the
  host to freeze for everyone and a confirm message from every client (new net messages): the `shortcut:` comment in
  `WaveStatePresenter`'s pause block. A real pad pulled mid-pause is not tried either (test and code only).


- **Factory misses a New Run's first WaveStarted (found 2026-12-08, slice 17 P2).** Stage 1 wave 1's `WaveStarted`
  never reaches `FactoryService.OnWaveStarted`, so that wave's tier check waits for the first kill (the ledger does not rely on it; cause not
  looked for). Older than 0.3.0. (→ §B 2026-12-08 twenty-third round)

### Closed 2026-12-26: owner decisions from the 0.4.4 question round
- **2D or 3D:** stays 2D. **Run length:** 30-40 minutes, shorter on low Heat with a strong profile is fine (the owner's last solo
  win took 23 minutes at Heat 0). **Boss-death eruption:** visible since the card delay of 0.4.1. **Editor hang entries** merged into one
  "Watch" item. The entries as they stood:

- **3D or not — Decide.** `Specs/DIY/3D_EVALUATION_2026-11-30.md`: suggestion stay 2D (plus the fake depth decided
  2026-09-21), 3D only as a source for sprites; optional 1-2 day prototype on a branch for option D.
- **Run length — Decide.** Your first full run took about 30 minutes (2026-11-30); the vision aims at 60-70. (a) Keep 30
  and change the vision, (b) lengthen the run (more waves per stage, or a sixth stage in 0.6). (→ Vision §10, §20.1)
- **Boss-death eruption behind the card screen — Decide (0.4.0, slice 18 B).** The card reward opens in the same frame
  as the boss dies and dims the arena, so the eruption plays behind the cards in every `vfx_boss_death_stageN` shot.
  Suggestion: a short delay before the card screen opens (a change to the reward flow). **Resolved 2026-12-17 by
  playtest point T16, built 2026-12-20 in 0.4.1 package B3:** the card waits 1.2 s after a wave and 2.5 s after a boss
  (at least the eruption's 0.96 s), with "Welle geschafft" / "Boss besiegt" on screen; the `vfx_boss_death_stage1..5`
  shots of `fast steam boss 1` show no card screen. Your look at the shots is still open (checkpoint B).
- **Editor hang on a D3D12 fence (again 2026-12-08, 2026-12-13 and 2026-12-15).** On 2026-12-15 it froze in Stage 3's
  pause probe of `steam quality god 1`; `profile.json` set back to 1 by hand. On 2026-12-13 it froze mid-run and left
  `profile.json` on Profile 2 (restored to 1 by hand - check it after every hang). During slice 17 P3's fourth autopilot run the Editor stopped
  (`d3d12: failed to wait for fence`), the third time since 2026-12-07 (twice that day); the owner restarted it. Driver side, not game code as far as seen;
  each time a long Play Mode run on DX12. Suggestion, if it repeats: start the Editor with `-force-d3d11`.
  (→ §B 2026-12-07 twentieth round)

### Closed 2026-12-26: release 0.4.3 (packages H1, R1-R4, N1, S1-S3)
- **Five agents in parallel**, each in its own git worktree with an offline csc compile (7 s), merged once, then tests, probes and
  one build. Two Editors for the probes: the second on a worktree with its own `-saveroot`. Results per package in
  `Specs/DIY/RELEASE_0_4_3_2026-12-26.md` §3.
- **Shop:** six offers in every new shop, prices by the mean income of three waves, +5 % per Heat level, rerolls.
- **Bosses:** Ring, Spiral and Tower Surge stay where they are announced and can be walked out of; a windup no longer carries over
  to the next stage's boss; the title says BOSS; music loops stream.
- **Online:** the Salvage Cache for clients, a friend's damage in the friend's own column.
- **DX11** for Editor and game; `capN` ends a probe early. Tests 458 / 0 / 1.

### Closed 2026-12-26: release 0.4.2 (Playtest 0.4.0, packages A1-A8, B1-B10, C1-C2, D1-D3)
- **Every point of the owner's list built**, one agent per package, a Windows build after each. Details per package in
  `Specs/DIY/PLAYTEST_2026-12-22.md` §3 (done lines), decisions E1-E21 in §1.
- **A (bugs):** no run save rewrite after a run ends; Core sheltered between fights, last boss gives no card; Engineer
  kit only for the Engineer; Burn tick timer kept on reapply, status assets in `Resources/StatusEffects`; hit-cue
  throttle and a one-shot budget; Containment Beam / Tower Surge damage and the Stage 3 volley; Legendary weapon ramp
  (0 in wave 1, 2 % from Stage 2), owned weapons x1.5, Ring Discharge copies 6/5/4/3; cursor re-applied on refocus.
- **B (status weapons, progression, clarity):** Fire Speed 5 ranks shown as the real gain (E16), Build Discount kept
  (E17); status weapons without crit and crit cards only with a crit weapon; Status Power / Duration tracks with the crit
  rank migration; no misses-explode on status weapons (E19); twin shots parallel on the aim line with the `AIM` probe
  (W1); status cards need a source (E20: Haemorrhage bleed only); set gain/loss on replace, Reactive Plating recharge
  per copy, grouped pause perks; credits from the run's own pictures, won-run damage tab; Map refusal shake and class row
  (LT / RT); uninstalled card chains hidden in the Factory. Checkpoint B: stale class save fixed (`MetaSaveFollowTests`),
  shield row in pause, "boss" past the last wave, `ArenaEventRuntime.Land` NRE, autopilot line-of-sight steering.
- **C (shop, S1):** six slots in two rows (weapons on top, `CardScreenLayoutTool`), pad and mouse over both rows; 3 + 3
  offers, one weapon and one other per seat, Market Insider one extra purchase per copy (E15), price base x3 x stage x
  (1 + 0.15 per wave), local co-op priced per seat like solo (E21). Main session: local co-op guests now read unlocks
  through P1's save (they never got unlock-gated cards or relics). Checkpoint C: `coop3 mortal boss 1` won,
  `fast coopmenu3 god 1`, `online god 1` with one client, 79 lines `mismatches=0`.
- **D (content):** six status relics (E9), five per-card legendaries (E10), damage split by hit / crit / Burn / Poison /
  Bleed / Shock with type bars (E11).
- Three Editor hangs on a D3D12 fence during this cycle's runs (A7, Checkpoint B, Checkpoint C; OPEN_TOPICS, Agents).
- Tests 439 passed, 0 failed, 1 skipped. Build 0.4.2, depot zip, patch notes EN + DE, What's new entry. Not committed,
  not uploaded.

### Closed 2026-12-22: release 0.4.1 (Playtest 0.3.1, packages A1-A5, B1-B5, C1-C8, D1, D2, D2b)
- **All 27 playtest points built**, one agent per package, a Windows build after each. Details per package in
  `Specs/DIY/PLAYTEST_2026-12-17.md` §3 (done lines) and §5 (relics).
- **A:** spread fallback narrows extra projectiles, Fused Rounds text and unique; weapon ranges (Rapid 10 m, Railgun 12,
  SMG 9) and towers -20 %; "Weapon mod" label; relic values (floor = best Epic) with the evolution line on the face;
  class text in pause, sustained DPS, "(one target)" on towers.
- **B:** procedural enemy death (`EnemyDeathGhosts`); enemy shots red, rimmed, drawn 1.8x with the same hitbox; clear
  beat 1.2 s / 2.5 s before the card reward; settings mouse rules and aim assist 40°/11 m with lead; landmark solid
  outline in the floor rule, `walltest` 0 crossings.
- **C (local co-op):** cache claimed by any player, louder with ping and edge arrow; countdown ticks, pick undo, team
  labels; a weapon panel per seat; a shop cursor per seat; pause resumes when every seat confirms; co-op zoom cap and
  edge hold; start weapon per seat in the lobby; damage split per seat and as a summary tab. Checkpoint C: `fast coop3
  mortal boss 1` won, `coopmenu3`, `online god 1` with 0 mismatches.
- **D (Scrap):** D1 measured (solo full tree earned 18521, co-op 41276, fresh 5414; Factory 66-69 %). Owner chose curve C
  and the co-op table; D2 built it as data with a fraction carry, and the run history now stores Scrap earned. D2b:
  card and relic bonuses add up, every income follows the curve, and (owner 2026-12-22) the bonus sum is capped at x2.
- Tests 347 passed, 0 failed, 1 skipped. Build 0.4.1, depot zip, patch notes EN + DE, What's new entry. Not committed,
  not uploaded.

### Closed 2026-12-16: release 0.4.0 (slice 18 E2, G, T and H)
- **E2:** Whiteout (Stage 4: Freeze on every enemy and player every 2.5 s for 12 s, frost conduits reach ×2) and Core Flux
  (Stage 5: Core damage ×0.5 for 12 s, enemies within 4 units stepped 1 unit toward the Core every 2 s through
  `EnemyRuntimeController.Displace`); all five stages have their event. `fast steam layout2 event god 4`: both ran, shots
  `event_whiteout_stage4`, `event_core_flux_stage5`. Tests 285.
- **G (online pass):** two runs with a player-build client, 0 mismatches on 317 follower lines. Fixed: each copy rolled the
  event itself, so a fresh client missed Stage 1's event; the host now sends its announced wave in `SetRunState`
  (`NetAvatar._runEventWave`) and the follower logs `(host's)`. Mirror bit, boss effects, helpers, Glaive, mines and all
  five events seen on the client. Follower line `freezesDrawn=`.
- **T (tuning, owner's three answers):** the Glaive hits at its drawn size (`ProjectileData._hitsAtDrawnSize`, 0.35 world)
  and flies at 12.5 (reach 7.5 m): 0.20 hits per throw, was 0.048. Mine Layer: interval 2.2 s, reload 2.5 s, lifetime
  16 s, damage 10 (cap 6 unchanged): 18 hits, was 5; 81 % still burst by the cap. Events start 3-6 s into a wave (was
  8-15). Tests 286.
- **H:** `ReleaseNotes.json` 0.4.0 entry (EN + DE), CLAUDE.md probe paragraph (`layoutNm`, `event`, `newarms`, the
  0.4.0 log lines), backlog, OPEN_TOPICS (0.4.0 by hand, the eruption decision, listening), patch notes
  `Docs/Steam/patch_notes/0.4.0.txt`. Both asset registers checked against the disk (Audio 51-91, Assets 153-155 and
  98b): all match. `windows 0.4.0`: `[Build] Succeeded in 28 s, 328.9 MB, 0 errors`; `UnityConnectSettings.asset`
  reverted; no `steam_appid.txt` in `Builds/Windows`. Depot `Builds/Steam/heartforge_0.4.0_depot_5420921.zip`: 365
  files, 244.9 MB (0.3.0: 352 files, 201.5 MB; 0.3.1: 365 files, 208.7 MB; likely the eight stage loops, 46 MB
  as mp3, not measured in the build). Final Edit Mode run: 286 passed, 0 failed, 1 skipped. Not committed, not uploaded (owner 2026-12-14). Not
  done: the slice's "roadmap cards" (not in the repository). Details: slice 18 §6.

### Closed 2026-12-16: slice 18 E1, arena events core, Slag Spill, Containment Breach, Scrap Rain (0.4.0)
- One event kind per stage (Stages 1-3 now), rolled per wave from the stage's gate-plan seed (stateless; old layout, gate and
  card rolls untouched), announced on the wave banner with F2's warning cue (`AudioCue_EventWarning`), cleared at wave end, boss,
  stage and run end. Whiteout and Core Flux follow in E2.
- `fast steam layout2 event god 1`: all three events started, ran and ended; 6 crates broken for Scrap; shots `event_*`. Plain
  `fast god 1`: 2 of 12 eligible waves rolled, both cut short by the wave's end (tuning for the owner). Tests: 284 passed, 0 failed,
  1 skipped. Details: slice 18 §6.

### Closed 2026-12-16: slice 18 C3, stationary projectile and Mine Layer (0.4.0)
- `ProjectileData._stationary/_armSeconds/_maxAlive/_burstRadius/_armedSheetCell`, the mine rules in `CombatProjectile` (gated on
  the data flag; the old path unchanged), `ReleaseMines()` on stage change and run end. Mine Layer: Epic, 24 Scrap, unlock 55
  Alloy after the Shredder licence; mine art (Asset 155), icon cell and the fire/crit clips (Audio 65-66) wired.
- `fast steam newarms god 1`: Mine Layer offered in the shop, equipped, `mineBursts=1901 capped=1701 peakAlive=6
  youngestTouch=1.06s`, but only 5 hits (tuning for the owner); 0 exceptions; shot `weapon_mines_armed`. Tests: 275 passed,
  0 failed, 1 skipped. Details: slice 18 §6.

### Closed 2026-12-16: slice 18 C2, returning projectile and Glaive (0.4.0)
- `ProjectileData._returnsToOwner/_spinDegreesPerSecond`, `ProjectileFlightRules`, the return rules in `CombatProjectile`
  (gated on the data flag; the old path unchanged). Glaive: Epic, 24 Scrap, unlock 55 Alloy after the Arc Caster licence;
  blade art (Asset 154), icon cell and the fire/crit clips (Audio 63-64) wired.
- `fast steam newarms god 1`: Glaive offered in the shop, equipped, `returns=2187 caught=1970 outHits=92 backHits=32`, 0
  exceptions; shot `weapon_glaive_air`. Tests: 273 passed, 0 failed, 1 skipped. Details: slice 18 §6.

### Closed 2026-12-15: slice 18 C1, Arc Caster and Shredder (0.4.0)
- Two Rare status weapons in catalog, card pool, shop and unlocks (40 Alloy each): Arc Caster (innate Shock, a crit arcs
  to three) and Shredder (innate Bleed 35 %). Icon sheet 2 (Asset 153) and the F2 fire/crit clips (Audio 59-62) are wired.
- Autopilot `newarms` and a `WEAPON` line per new weapon; `fast newarms god 1`: both offered and equipped, arcs, crit arc,
  bleed ticks and cues counted. Tests: 270 passed, 0 failed, 1 skipped. Details: slice 18 §6.

### Closed 2026-12-15: owner additions to 0.4.0 (fast autopilot, last boss relic, off-floor enemies, Asset 98b prompt)

- Autopilot `fastN` (3x game speed, `STALL ABORT` after 60 s frozen in a fight): `fast boss 1` 166 s instead of 330-390 s.
- The last boss (and the guided run's boss) offers no relic; verified `fast god 1` (relics on Stages 1-4 only).
- Enemies off the floor for 1 s are put back on open floor (`offFloorRescues=9` in `fast god 1`).
- Asset 98b prompt (Stage 3 Volley telegraph redraw), status OPEN. Details: slice 18 §6 "Owner additions".

### Closed 2026-12-15: slice 18 D, boss helpers (0.4.0)
- Every boss phase calls helpers when it engages, and reinforcements come from the open gate farthest from the player
  every 20 s (12 s enraged) while fewer than 8 of the boss's helpers live; counts scale with co-op. Twelve
  `SpawnGroup_BossHelper_*` groups, ten phases filled, `BossReinforcementRules`, `ArenaLayoutRuntime.FarthestOpenGateSpawn`,
  `BossEvents.OnBossHelpersCalled` + `NetAvatar.BossHelpersCalledRpc` (not played online yet, package G), F2's call cue as
  `AudioCue_BossHelperCall`.
- Autopilot `tough boss 1`, `strong3 tough mortal boss 1` (and once with the 0.3.0 phase assets as a baseline), `tough
  mortal boss 4`, `coop3 tough boss 4`, `boss 5`: `[Boss] HELPERS` / `REINFORCE` lines on all five bosses. Findings for
  tuning: more Core damage on Stage 1, Stage 4 Saboteurs crowd the player when no towers stand. Tests: 267 passed, 0
  failed, 1 skipped. Details: slice 18 §6.

### Closed 2026-12-15: slice 18 B, transition effects (0.4.0)
- Boss eruption, phase flash, enrage pulse and stage-change wave, from the existing sprites. They are scaled by Effects
  Intensity on the live spawner and come with three F2 cues (`AudioCue_BossEruption/BossEnrage/StageChange`).
  `BossEventArgs.Position`. An online client draws the phase effect via `NetAvatar.BossPhaseChangedRpc` (not played
  online yet, package G).
- Autopilot `steam boss 1`, `steam tough boss 1`, `steam pad tough boss 5`, `steam boss 4`: `[Vfx]` lines and
  `vfx_*` shots for all four moments. The eruption sits under the card reward screen, which opens in the same frame
  (owner decision). Tests: 260 passed, 0 failed, 1 skipped. Details: slice 18 §6.

### Closed 2026-12-15: slice 18 A, mirrored arena layouts (0.4.0)
- Every stage plays its rolled layout plain or mirrored left-right, 50 % (`ArenaLayoutVariant.Mirrored()`); the bit is
  saved (`RunSaveData._arenaLayoutMirrored`, old saves load plain), rolled online through `ArenaLayoutRuntime.RollShared`
  and part of the `NetCheck` layout field. Landmark art flips by negative x scale. Tutorial never mirrored.
- Autopilot `layoutNm` (`steam layout1m/2m/3m boss 1`): all 15 mirrored layouts drawn, 0 exceptions. Stage 3 layout 1
  waves: 1 stuck burst mirrored, 10 plain. Tests: 259 passed, 0 failed, 1 skipped. `Specs/Stages.md` corrected.
  Details: slice 18 §6.

### Closed 2026-12-15: slice 18 F1, audio plumbing and stage music (0.4.0)
- Seven `*.mp3.mp3` stage loops renamed (GUIDs kept); `MusicStateController` plays Calm / Combat per
  stage 2-5 (`MusicClipRules`), switches on a new clip even in the same state, logs `[Music] stage= state= clip=`.
- `AudioThrottle` per cue (`AudioCueData._minIntervalSeconds/_maxPerSecond`, all 0 until F2); hooks for tower
  fire / build / upgrade and enemy death / attack (cues arrive in F2). Autopilot `steam god 1` (stopped in
  stage 4 by another session) and `god 5`: Calm and Combat logged with the stage's own loop on stages 2-5.
  Tests: 252 passed, 0 failed. Details: slice 18 §6.

### Closed 2026-11-24, fourth round (owner: the fallen rule - watch until the wave is beaten, then 10 % -
and the rest of the online list; asked back in two rounds):
- **Fallen rule** in local and online co-op; online a fallen player watches a teammate (`COOP_ONLINE` 11).
- **Online steps 6-8:** pause runs on online (reward and shop still wait), Endless online with a market
  each, friends restart towers, crates block everywhere, rejoin for players of the run, a mismatch check,
  three players tested.
- **Playtest 0.2.4 (owner list, same day; MP part played over Steam):**
  - Online client: the host's enemies and boss carry their sprites (`NetEnemy._sprite`, a project path),
    the boss bar reads `NetEnemy.BossHealth`, names are the Steam persona or the profile name
    (`NetAvatar.DisplayNameOrSeat`), remote players sit in the top team strip; the white square was the
    own avatar's name badge (`NetAvatar._badge` now only for others).
  - Arenas x1.5 (`Tools/build_arena_layouts.py` `GAME_SCALE`; Stage 1 24 x 15). Spawns, Scrap and the
    player are kept on open floor (`ArenaLayoutRuntime.InsideFloor`); bosses slide around blocked floor.
  - Boss base attacks: the marked field hits (`BossRuntimeController.HitMarkedField`), its shots spare
    players (`CombatProjectile.SparePlayers`); the aim locks when the windup starts, so a lance or
    volley mark no longer follows the player (`_windupAim`). Not yet seen landing in play: the mortal
    autopilot kept out of the Stage 2 ring.
  - After a boss: a build phase in the old stage (`WaveManager.IsBuildPhaseAfterBoss`), HUD "STAGE
    CLEARED".
  - Run lost: Try Again / Main Menu / Damage Split buttons, clicks only on buttons; Progression right
    click back; New Run shows weapon slots; Pause > Player lists active set effects.
  - Status effects twice as long; Status I (Burn, Freeze) and Status II (Poison, Bleed) gate the status
    weapons and cards (`UnlockDefinition._requiresUnlockId`). Full Kit focus from one copy.
  - Enemy rework: decided 2026-11-25 (E1-E7 with the new types), built for 0.2.6 - see below.
- **0.2.5 built:** `Builds/Steam/heartforge_0.2.5_depot_5420921.zip` (rebuilt 2026-11-25 with the final release
  notes), notes `Docs/Steam/patch_notes/0.2.5.txt`. Upload: owner.

### Closed 2026-11-25 (owner: set up the 24 agent-skills; more damage for test runs; implement ENEMY_REWORK;
the 0.2.5 rebuild had not happened):
- agent-skills: phase table in `CLAUDE.md` (Plugins and skills) and a memory.
- Autopilot `strongN` (player and tower hits xN) and SUMMARY `byEnemy[...]` / `rework[...]`.
- Enemy rework E1-E7 built (`ENEMY_REWORK_2026-11-24.md` section 7), notes `Docs/Steam/patch_notes/0.2.6.txt`.
  First run `strong2 mortal 3`: lineHits=5 lunges=45 shields=3 absorbed=9 sabotages=6, no exceptions; damage to
  the player ranged=4.8 boss=33 (no Chaser/Bruiser contact landed), Core took ~475 (topped up). **Not seen in play:**
  Mortar shells (Stage 2), Bruiser stun, Splitter (Stage 4+), the marks on a friend's PC. **Open:** E7 retune
  after the owner plays it; no "before" run was made.
- **0.2.7 (same day, owner: plan and fix the four online code gaps):** Mortar aims at friends' avatars
  (`EnemyMarks.NearestPlayer`); a friend hears hits and kills (`NetShots.DrawHits` -> `AudioManager.PlayRemoteHitStatic`,
  one hit cue per 0.05 s); a friend's kill credits their own weapon quest (`DamageContext.RemoteOwner`, carried through
  status ticks, `NetAvatar.KillCreditRpc`) - seen: `[Net] kill credit 1 (last weapon_rapid)` on the client, 83/83 tests,
  mismatches=0. Built, `Builds/Steam/heartforge_0.2.7_depot_5420921.zip`. **Not seen:** a Mortar shell on a friend
  (the online run starts on Stage 1 whatever the number), the sound by ear. **Team cards online - built 2026-11-29 in 0.2.9 (phases 1+2 of the plan in one build, no separate 0.2.8):**
  `TeamPlay` (team cards active in local co-op or online with a friend), friends' avatars counted in `CoopPlayers`
  (`Friends()`, living/within/down/all-within, `NearestMate`), `NetTeamHands` (every copy sends its team-card values,
  `CardService.TeamSum` and the host's Covering Fire/Spotter/Crossfire/Core Bond read them), a host-relayed
  `NetAvatar.TeamEffect` channel (Heal, Shield, Refill, Hurt, Scrap) for Cheer, Phoenix Link, Supply Drop, Relay Ammo,
  Shared Plating, Guardian Angel and Bounty Split, `BannerRpc` for the Rally Banner, the host doing Tether (lane under
  EnemyMarks) and Last Light. Not offered online (`TeamPlay.OfferedOnline`): Swap Step, One Heart, Field Medic, Quick
  Hands, Echo Fire. Tests 85/85 (2 new, `OnlineTeamCardTests`). Online test with `-netteamcard`: the client took Cheer,
  the host logged `team totals from client 1: TeamCheer=0.05`, mismatches=0, no exceptions. **Not seen:** any effect
  firing (no elite died in Stage 1 waves 1-4), the C cards by hand, two friends. Depot
  `Builds/Steam/heartforge_0.2.9_depot_5420921.zip`, notes `Docs/Steam/patch_notes/0.2.9.txt`.
  **Online open list and decisions (2026-11-29):** `COOP_ONLINE_2026-11-23.md` section 13. Owner: no early
  stand-up by holding Interact, in local co-op either (only after the wave or boss); Echo Fire and Swap Step to be
  made online-ready, One Heart stays local-only; plan only, nothing built until asked.
  **Built 2026-11-29 evening in 0.2.10 (owner: "setze B, C und D um"):** section 13 B-D of `COOP_ONLINE`.
  - D13: no early stand-up (hold-Interact revive gone from `CoopDirector`, the autopilot's `coopN` guests, the team
    strip and the chat line). Field Medic = whoever fell stands up with +25 % (`StandUpHealth`, `TeamSum`), Quick
    Hands = whoever fell is untouchable for the first 3 s of the next wave, Rally = after a wave with a fall the team
    fires 20 % faster for the first 8 s of the next (`TeamCardDriver.OnWaveStarted`). Card assets re-valued.
  - D14: Swap Step online (`NetAvatar.TeamEffect.Swap` with a position), Echo Fire online (`NetAvatar.FiredRpc`, at
    most 10/s, `shortcut:` noted). `TeamPlay.OfferedOnline` hides only One Heart.
  - C8 tower requests of a stage that is over are refunded (`TowerService.SendOrRefundRequests`); C9 Endless catch-up
    by round (`NetAvatar.RunRound`); C10 Guardian Angel: one list on every copy (`GuardianUsedRpc`, keyed by the host's
    round and stage) - until now it was also never cleared per stage online; C11 Unity Transport disconnect timeout
    10 s (Steam's default is already 10 s, not checked in play). C12 ("(test)" off) waits for A1-A2.
  - B4: `online god N` starts the host and every client on stage N (`StartRunRpc` carries the stage).
    `-netgrant Card_A,Card_B` gives a test client cards at the run's start.
  - **Two bugs found by the B runs and fixed:** (1) `WaveManager` added `CoopDirector` (and so `TeamCardDriver`) only
    in local co-op - online **no** team effect that acts on its own ever fired in 0.2.9. (2) `RunPersistenceController`
    cleared the run save whenever this PC's player fell - in co-op and online that lost Continue, and an online
    client lost its Endless flag, seed and Heat (its Endless round-2 arenas rolled apart from the host's: 33
    `MISMATCH layout`). Now only the Core or the last player down clears it.
  - Seen in the B runs (Editor host + player-build clients, Profile 2 copies): stage 3 and 4 starts on both copies;
    enemy marks on a client (`bossMarks` up to 6 in waves, 52 in a boss); the Stage 1-5 bosses' signatures with
    two friends (FrostLanes, CoreSiphon, HammerAndSparks, ScrapGolems aimed at and hit a friend), a three-player run
    to Completed with mismatches=0 on both clients; a friend's Tether burning (940 ticks), Echo Fire (100+ echoes),
    Rally Banner, Supply Drop, Bounty Split Scrap, Cheer heal (`team Heal 0.05` on a client); Endless online to round 2
    with the market on both copies, mismatches=0 after fix (2). Tests 85/85.
  - **Not seen:** Swap Step and Guardian Angel firing online (the test client has no hands / nobody was near a
    lethal hit), Relay Ammo, Phoenix Link, the new Field Medic / Quick Hands / Rally in play, a rejoin into a later
    Endless round, the full wave-by-wave run with two friends (the three-player run skipped to the bosses).
  - **B7, fixed 2026-11-30 (owner: "analysiere plane und fixe"):** a client killed hard (Stop-Process) on localhost
    made the host stop receiving from **every** client (`flownForClients` frozen at 152); 10 s later both clients
    dropped. Cause, read in the package source: Unity Transport 2.6.0 `UDPNetworkInterface.ReceiveJob` skips a receive
    completion marked `Failed` without `ReceiveQueue.ReleaseBuffer`. On Windows every packet the host still sends to the
    dead port comes back as an ICMP "port unreachable", which fails one receive; the 128 receive buffers
    (`MaxPacketQueueSize`) leak within seconds and the host hears nobody. Unity Transport 2.7.5 (2026-11-09, changelog:
    "exhausting the receive queue, causing the server to not be able to receive anything anymore") adds the release;
    `com.unity.transport` 2.7.5 is now pinned in `Packages/manifest.json` (NGO 2.14 asks for >= 2.6.0). Rerun of
    `online3 god 1` crash: host noticed `client 2 disconnected`, stayed at 2 clients, `flownForClients` kept rising
    (429 -> 449), friend A stayed with mismatches=0. Tests 89/89. Not tested: two PCs over the LAN, the host closing
    the app (the Editor is the host), the Steam path (Steam Networking Sockets, never affected by this code).
    Drop the manifest pin when NGO itself requires >= 2.7.5.
  Earlier finding (kept for the record):
  online there are **no** team cards at all - `CoopLobby.LaunchOnline` starts no `CoopSession`, so `CoopSession.IsActive`
  is false, `CanOfferCard` never offers them and every team effect is gated off. Planned (owner approved, after the
  limit reset 2026-11-29): phase 1 (0.2.8) `TeamPlay.Active`, friends' avatars counted in `CoopPlayers`, shared hand
  totals (`NetTeamHands`), groups C/D hidden online; phase 2 (0.2.9) host-authority RPCs for group C. Card-by-card table
  and steps: `~/.claude/plans/gentle-beaming-whistle.md`.
- Online test client never connected (twice, 2026-11-24/25: "Failed to connect to server" while the Editor hosted).
  Likely cause: the player is built with `runInBackground` off, so a copy without focus stops ticking; `NetSession.Begin`
  now turns it on. Verified 2026-11-25 on the 0.2.6 build: the client joined, mismatches=0, proxies and the
  enemies' marks drawn on the client (`bossMarks=1` in a Stage 1 wave). Also: `online god boss 1` is not a valid request
  ("did not understand 'boss 1'") - use `online god 1`.

### Closed 2026-11-24, third round (owner: the remote player was drawn far too big; "what are the next
steps for online?"; asked back: the size fix into 0.2.3, a "beta pack" next):
- **Remote player size fixed** and repacked into the 0.2.3 depot.
- **Beta pack in 0.2.4** (`COOP_ONLINE` section 10): boss warnings drawn on every PC, boss attacks aimed at
  and hitting every player (local guests too), a fallen online player down-not-out until the next wave,
  a friend leaving (host plays on), the host leaving (friends back to the menu with a message).
- **0.2.4 built:** `Builds/Steam/heartforge_0.2.4_depot_5420921.zip`, notes `Docs/Steam/patch_notes/0.2.4.txt`.

### Closed 2026-11-24, second round (owner: "continue what's still open for online play"; asked back:
steps 4 and 5 fully, Scrap per player, freeze for all for now, 0.2.3 with depot and notes):
- **Online co-op steps 4-5 built** (`COOP_ONLINE` section 9): the host decides every hit, shots and hit
  feedback on every PC, Scrap per player (pickups pay whoever reaches them), towers and barricades owned
  by the host and requested by clients, the same arena on every copy (0.2.2 rolled one per copy), freeze
  for all with "Waiting for P2 ...", enemy bolts on remote players at the 5 % share (0.2.2: full).
- **Local co-op:** Scrap pickups fly to the nearest living player, not only to P1.
- **Autopilot:** the pause probe waits while the weapon menu is open (a pending weapon left the pause
  open for good).
- **0.2.3 built:** `Builds/Steam/heartforge_0.2.3_depot_5420921.zip`, notes `Docs/Steam/patch_notes/0.2.3.txt`.

### Closed 2026-11-24: the landmark in the middle of each arena reads as solid - drawn as a raised block
(owner chose mockup A, `Specs/DIY/img/landmark_solid_mockup.jpg`) until the landmark art (Assets 138-142)
is delivered. In the 0.2.2 depot.

### Closed 2026-11-23, fourth round (owner: COOP_TEAM_CARDS, the online steps for a beta test with a
friend, Steam names, progress per player, Kratossos, Steam Cloud, patch-notes files, a random class;
grilled in three rounds):
- **All 24 team cards built** (`COOP_TEAM_CARDS` section 7 lists where a card differs).
- **Online co-op steps 2-3 and the real lobby** as "Online (test)" in 0.2.2: Steam lobby, Steam names,
  chat, remote players, the host's waves and enemies on every copy (`COOP_ONLINE` section 8).
- **Local guests play from their own profile** (classes, skills, XP, class wins, Heat).
- **Random class** in New Run and the co-op lobby.
- **Company name Kratossos:** saves in `LocalLow/Kratossos/Heartforge`, a fresh start (owner); the old
  `DefaultCompany` folder stays on disk. Steam Cloud rows back to `Kratossos/Heartforge`, [Cross-Platform]
  kept (saved, not published).
- **Patch notes as a Steam event file** with every build: `Docs/Steam/patch_notes/0.2.2.txt`.

### Closed 2026-11-23, third round (owner's playtest of 0.2.0 on Steam, COOP_CARDS, COOP_ONLINE, a team
cards spec, Steamworks; grilled in two rounds):
- **Co-op cards (`COOP_CARDS`) built:** every player has their own hand, all pick at the same time (guests
  in columns beside P1's screen, 20 s), weapon cards into the picker's loadout, a relic per player after a
  boss, the nine team cards. New spec **`Specs/DIY/COOP_TEAM_CARDS_2026-11-23.md`**: 24 more co-op-only
  cards across all rarities - **for you to pick from** (T1-T5).
- **Online co-op step 1 (`COOP_ONLINE`, hidden):** Netcode for GameObjects 2.14.0, a Steam transport
  (Steam Networking Sockets) and a Steam lobby in `SteamPlatform.Networking.cs`, Unity Transport for
  development; each copy sees the other's player as a ghost. Tested on this PC: the Editor hosting a run,
  the 0.2.1 player joining - connected, the host's ghost walked on the client. **Steam path not tested**
  (needs two Steam accounts): launch option `-netsteamhost`, then invite a friend. Steps 2-8 next.
- **Co-op lobby as mockup A** (class row with a marker per player, portraits, smaller) and **teammates'
  health** (bars over the players, P2/P3 rows in the HUD's top band - not on the map).
- **Playtest 0.2.0 fixes:** the Co-op row's text no longer runs under its chip; Settings scrolls six rows
  at a time (Accessibility's last row hit the hint bar); What's new has a tab per version; the cursor hides
  and hover stops while a gamepad leads (`PointerGate`); controller latency - XInput polled at 250 Hz
  instead of 60, one frame queued instead of two, a quick second D-pad tap no longer dropped; tutorial
  steps wait for their phase (towers between waves, combat steps in combat), reordered, the loadout key
  shown for the device in use; Records and the pause menu show only the leading device's keys.
- **Dark borderless fullscreen:** the HDR output now uses Windows' SDR white (280 nits on your
  AW3425DW, read through the DisplayConfig API) as its paper white instead of Unity's own default
  (`WindowsSdrWhite`, `DisplayOutput`).
- **Steamworks (saved, not published - your call):** the Cloud rows pointed at `LocalLow/Kratossos/
  Heartforge`, but the game saves to `LocalLow/DefaultCompany/Heartforge` - all five rows corrected;
  Steam Leaderboards and HDR available ticked; store capsules, page background and library art uploaded
  (the drop needed "Update or View Base Store Assets" first, and the agent's earlier file input was the
  game manuals'); shortcut and app icon from the game icon. The launch option already reads
  `Heartforge.exe`.

### Closed 2026-11-23, second round (owner, after a grilling round: co-op menu into 0.2.0, Steamworks
Cloud / installer / Remote Play Together, Heat achievements, a co-op cards spec, this list's
recommendations):
- **Co-op in 0.2.0 as early access** - the main-menu row "Co-op" opens a lobby for 2-3 players
  (any pads, one keyboard), Remote Play Together invite, normal / Heat / Endless runs, Continue with
  the saved seats (`Specs/DIY/MULTIPLAYER_2026-11-22.md` section 8). Specs: `COOP_CARDS_2026-11-23.md`
  (picks for everyone and team cards), `COOP_ONLINE_2026-11-23.md` (real netcode, about 4-5 months).
- **Heat I-X achievements** (won on that level with every class) with drawn emblem icons; together
  with the five Endless ones entered in Steamworks (55 achievements now, saved, not published).
- **1.3 deleted:** the `Docs/AI` scaffold and `.continue/` (git), `.ollama/` and `Profile_01` (Recycle Bin).
- **1.7 done:** the build switches Unity Analytics, Insights, crash/performance reporting and engine
  diagnostics off; a start of 0.2.0 wrote no `Unity/` folder.
- **1.8 done in Steamworks:** the five Auto-Cloud rows (`meta/run/statistics/history.json` recursive,
  `profile.json` not) and Visual C++ 2022 - saved, not published.
- **3.0b done:** relic names and descriptions, wave plates and the history's "ended by" in German
  (3.0c was already done).
- **2 done:** the menu background's watermark un-blended (original `be_mainmenu_background.png`); the
  store capsules, Steam icons and the exe icon rebuilt from the delivered key art and game icon.
- **Store page:** Players now Single-player + Co-op (Local / Shared-Split Screen); Steam switched Remote
  Play Together on with it - saved, not published.

### Closed 2026-11-23 (owner: implement HEAT_LEVELS, STATUS_BALANCE, ENDLESS_SCRAP and MULTIPLAYER with
all recommendations, then build 0.2.0):
- **Status balance - built** (`Specs/DIY/STATUS_BALANCE_2026-11-22.md` section 7): ticks scale with the
  applying hit (Burn 6 %, Poison 4 %, Bleed 5 %, flat value as floor); burning enemies take +15 %,
  poisoned ones cannot heal, Bleed's closing hit adds 2 % of max health, frozen ones are crit about
  twice as often; towers the same.
- **Endless Scrap - built** (`Specs/DIY/ENDLESS_SCRAP_2026-11-22.md` section 7): the round market
  between rounds (Reforge, Overclock, Temper, Fortify) and the 4 : 1 XP bank at the run's end.
- **Heat - built** (`Specs/DIY/HEAT_LEVELS_2026-11-22.md` section 8): ten levels per class, the chip on
  New Run, HUD, summary, Records, +5 % XP a level.
- **Co-op - being built:** the whole spec over several rounds; hidden until complete, so 0.2.0 ships
  without it. Steps 1 (players) and 2 (scaling, down and revive) are built and played by the
  autopilot (`coopN`); step 3 (own economy) is next (`Specs/DIY/MULTIPLAYER_2026-11-22.md` section 8).
- **0.2.0:** the unreleased 0.1.5 became 0.2.0 (release notes with three new lines at the top).

### Closed 2026-11-22, second round (owner: implement TOWERS_AND_MAP and LOGO_INTRO as they are,
recommend on their open points; a playtest list of 16 points):
- **Towers and map - built** (`Specs/DIY/TOWERS_AND_MAP_2026-11-17.md` section 7): three hand-built
  layouts per stage (`Tools/build_arena_layouts.py`), irregular walls around a landmark, lanes the
  enemies follow, the gate plan one wave ahead ("Next wave: West + North" and glowing gates),
  barricades on fork sockets (20 Scrap, moving free, a cut gate refused), pads that never shrink from
  stage to stage (Endless Stage 5 -> 1 included), ranges 4.5-5, one feature per stage. Recommendations
  for its open points are in its section 6.
- **Logo intro - built** (`Specs/DIY/LOGO_INTRO_2026-11-22.md` section 4): 2.5 s at game start, any key
  skips it without also pressing Start; a procedural hum until Audio Asset 32 is delivered.
- **Playtest 2026-11-22:** Focused Lens / Rapid Chamber and Volatile Payload / Overdrive Core no longer
  identical (a test now forbids identical cards); "FIRST FIND" on cards this profile never took; the
  boss's arrival holds every input and the boss turns solid when it ends; selling a weapon asks once;
  bosses from Stage 2 have 5x health; New Run shows the Upgrades' and skill tree's gain beside each
  start weapon; weapon upgrades cost base x2 x1.8^tier; Endless enemies +20 % per round (capped x4);
  the run end has a damage split (View / I: every slot, every tower, drones, status); Records >
  Endless has no "ended by"; new card Hoarder's Edge (+3 % weapon damage per 100 Scrap held, Rare).
- **Already built, asked again:** every recommendation of `BOSS_ATTACKS_2026-11-04` (built 2026-11-12)
  and `OTHER_MENUS_2026-11-03` (built 2026-11-04) - each spec's section 7.

### Closed 2026-11-22 (Q13-Q23 of the 2026-11-18 round, owner: all recommendations):
- **Weapons orbit per slot, glowing by set tier** (Q2, Q13): one icon per filled slot, copies side by
  side; a copy holding a Set Bonus tier glows in its weapon's accent colour, brighter from Paired to
  Perfected (`WeaponOrbitView`). Set tiers have no colour of their own, so the accent is the one the
  HUD's set pips use.
- **Enemy and boss bolts 1.5x as big** (Q3), hitbox included (`CombatProjectile.HostileDrawScale`).
- **"New this run" on the run-end screen** (Q11, Q22): classes, discovered weapons, the second slot,
  new cards (one chip with the count), Core Logs, achievements and quests with their reward; "+N more"
  when the row is full (`RunNews`). Achievement names EN/DE are in the game now
  (`AchievementNames`, generated by `Tools/build_achievement_names.py`).
- **Profiles can be renamed** (Q8): R / Y on a profile card, typed straight in; a gamepad in a Steam
  build gets Steam's on-screen keyboard; 16 characters, empty is "Profile N" again. Names live in
  `profile.json` beside the profile folders.
- **What's new** (Q7, Q19, Q20): a button left of the profile chip with a dot while the newest version
  is unread; View / I opens it too. The notes are `StreamingAssets/ReleaseNotes.json` - **your turn:
  read and approve the texts** (0.1.0-0.1.5, reconstructed from the commits and the Steamworks guide;
  0.1.5 has no date until it is built).
- **Screen hints** (Q10, Q21): a card the first time a profile opens New Run, Progression, Records,
  Settings, Profiles, the card reward, the shop, tower building, the weapon menu or pause. Confirm,
  Cancel or a click closes it. Settings > Controls: "Screen Hints" on/off and "Show Hints Again".
  Never in the tutorial run.
- **Dark borderless fullscreen** (Q12, Q23): the player outputs HDR when Windows HDR is on, tonemapped
  to Windows' white level, and Settings > Graphics has "Brightness" 50-150 % (`DisplayOutput`, Player
  Settings "Use HDR Display Output"). Post-processing is now on for every camera (the default volume is
  neutral, the picture unchanged in SDR).
- **Two specs to read:** `Specs/DIY/TOWERS_AND_MAP_2026-11-17.md` reworked (three layouts per stage,
  irregular arenas around a landmark, the gate plan, barricades on fork sockets; new mockups) and
  `Specs/DIY/LOGO_INTRO_2026-11-22.md` (the logo intro, Q14) - both are built after your go.

### Closed 2026-11-18:
- **Enemy bolts on the player (old 1.10, Q44):** owner "erstmal die 5 %" - bolts deal 5 % to the
  player (`CombatProjectile.PlayerBoltDamageShare`); revisit after playing.
- **Endless Run - built** (`Specs/DIY/ENDLESS_RUN_2026-11-17.md` section 7, every recommendation, plus
  the Steam leaderboard of Q9): own menu row after the first won run, Stages 1-5 on a loop with the
  growth per round, round banner and HUD, its own summary, history and Records tab (your runs /
  Global / Friends), five achievements with icons. Autopilot `endless boss 1` played to round 22.

### Closed 2026-11-16:
- **Burn, Poison, Bleed - built** (old 1.6; `Specs/DIY/STATUS_EFFECTS_2026-11-12.md` section 7, every
  recommendation): Burn jumps on death, Poison grows 5 % every 5 ticks up to +50 %, Bleed (new) ticks
  five times and hits double, Serrated Rounds as its source, a status row over every enemy.
- **Boss attacks played without god mode** (new autopilot variant `mortal`): damage, slows and the
  tower restart reach the player; what is still unseen is in section 4.
- **Steam rename, the parts that need no publish** - see 1.5.

### Closed 2026-11-12:
- **New boss attacks - built** (old 1.6; `Specs/DIY/BOSS_ATTACKS_2026-11-04.md` section 7, every
  recommendation): one signature attack per boss phase beside its base pattern - Forge Charge,
  Hammer and Sparks, Containment Beam, Tower Surge, Scrap Golems, Junk Rain, Frost Lanes, Flash
  Freeze, Core Siphon, Echoes. All ten seen firing in `steam tough boss 1/4/5` (new variant `tough`:
  four times the boss's health). What god mode hides is in section 4.
- **OTHER_MENUS** (asked again 2026-11-11): already built 2026-11-04; one fix - leaving Play could
  throw in `RunOverlayView.Hide` because the overlay canvas was destroyed first.

### Closed 2026-11-09:
- **The name is Heartforge** (old 1.5; `Specs/DIY/GAME_NAME_2026-10-26.md`): namespaces, menus, data,
  tools and docs, `productName` and the exe, a stand-in logo, rebuilt store images. The saves were
  copied once to `LocalLow/DefaultCompany/Heartforge` (the Corebound folder stays as it was); no
  migration in code, because nobody outside this machine has the game. A backup of the state
  before the rename: `refs/backup/pre-heartforge`.
- **OmniRoute** installed for this project only (`.omniroute/`, `Tools/omniroute.ps1`). Keyless free
  providers connected: DuckDuckGo and AI Horde answer (Horde only as `aihorde/<model>`; `horde/` gets
  a 401); UncloseAI's server refused connections; Cloudflare Playground needs Playwright and
  Chromium. Every other free tier needs the owner's account or key.

### Closed 2026-11-04:
- **The pause menu, the end of a run, the relic reveal - built** (old 1.6;
  `Specs/DIY/OTHER_MENUS_2026-11-03.md`, all recommendations, mockups first). Pause in the
  route-panel frame with chips, perk wells and stat cards; its Settings tab is the main menu's
  Settings screen; **Confirm no longer leaves the run** - "Leave run…" asks once. A run's end is a
  summary (tiles, loadout, what it paid, the best run, the Core's last line) - a won run had no
  screen before. The relic shows as a card face; the ornate wave plate's messages live in the HUD's
  wave block.
- **Game terms renamed** (old 1.10): Overwatch → Vigil / Wache in all five trees and "Ballista Vigil
  Pulse"; Paragon → Temper / Härtung everywhere the player reads it. Paste the store texts in
  Steamworks when you next edit the page.
- **CLAUDE.md:** agents ask when a request is unclear instead of guessing (owner, 2026-11-03).

### Closed 2026-11-03:
- **Main menu and its screens, built** (old 1.6; `Specs/DIY/MAIN_MENU_2026-10-26.md`, owner: all
  recommendations P1-1 … P6-1). Continue first with its run line, weapon icons and time; the other
  routes as a quiet column with live hints ("80 things to buy", "39 / 42 cards"); one profile chip
  (◄ ► switches the profile) instead of the pill and the Paragon medallion; the glyph bar; "Press
  Start" only on the attract screen. New Run with class and weapon cards and the selected weapon's
  numbers; three profile cards with a two-second held delete; Settings in the shared frame with
  sliders, on/off chips, defaults, a reset row and **German for every option**; a small Quit dialog;
  Records as tiles and a run table.
- **The boss's arrival** (owner, 2026-10-27: "more cinematic"): inside the boss's existing 5 s spawn
  window - letterbox bars, the camera pans and zooms to the boss, a title card (stage, name), the boss
  fades in and lands with a gold ring and a shake at 3.4 s, the camera returns and the boss bar fills.
  Any button skips to the return; notifications wait; pause holds it. `BossIntroDirector`.
- **Game terms checked** for other people's names (`Specs/DIY/GAME_TERMS_2026-11-03.md`); two
  decisions are 1.10.
- **Which menus are still old-style** answered (`Specs/DIY/OTHER_MENUS_2026-11-03.md`): 1.6.

### Closed 2026-10-26:
- **Towers and the map, built** (old 1.5; `Specs/DIY/TOWERS_AND_MAP_2026-10-22.md`, owner: all
  recommendations). A level pill under every tower; in the intermission the reach of the tower or
  slot you stand at (now and after the upgrade) and the slot traits as badges; the upgrade card beside
  its tower with a Scrap chip; a calmer floor and contact shadows under everything solid; "×N to come"
  on the gates during a wave. **Shielded is now Overclocked** (+10 % fire rate) - Shielded did nothing,
  no enemy targets towers.
- **Weapon menu, built** (old 1.6; `Specs/DIY/WEAPON_MENU_2026-10-22.md`, all recommendations):
  icons and rarity frames on the slots; damage per second and six stat rows with the next rarity in
  green, from the shot's own resolvers; the upgrade as a card with price and result; the selected
  weapon's set as progress (a Vanguard's extra copy counts and shows as "(+1)"); a side-by-side view
  before replacing a weapon; scrim and glyph footer.
- **A brand-new profile offered "Continue"**: the first load of a profile without `run.json` seeded an
  *active* run from the bootstrap asset (a leftover from the scene-split pass of 2026-09-16), so every
  new player saw Continue before ever playing. Found by starting build 0.1.2 on an empty save folder;
  fixed in `LocalProfileSaveManager` and confirmed in build 0.1.3 on an empty folder (no Continue,
  default settings, Level 1, tutorial unseen). The owner's saves were moved aside and restored
  byte-identical for both tests.
- **The Quit panel told players about "the Unity Editor" and "Play Mode"** - now "This closes the game.
  Your progress is saved." (EN + DE).
- **Skills and plugins** (owner, 2026-10-25): ponytail, addyosmani agent-skills, graphify (a code graph
  in `graphify-out/`, git-ignored) and the prompt skills are installed and written into `CLAUDE.md`.
  OmniRoute is not set up (1.9).

### Closed 2026-10-22:
- **Combat HUD readability, built** (old 1.5; `Specs/DIY/COMBAT_HUD_READABILITY_2026-10-20.md`, owner:
  all recommendations). Vitals top-left with a ring around the Core and an arc under the player, a
  wave block with an enemies bar (it steps aside while the wave banner shows), Scrap with its crystal
  and factory payouts as a merged feed under it, tier frames and a neutral reload sweep on the weapon
  strip, set chips and a glyph bar with a countdown disc in the intermission. Laid out by
  `HudLayoutTool` into `HUDCanvas`. Seen at 1080p and 720p; what was not seen is under 4.
- **Progression screen, built** (old 1.6; `Specs/DIY/PROGRESSION_SCREEN_2026-10-20.md`, all
  recommendations): currency chips, buyable counts on the tabs, one details column on every tab
  (next rank, tree total, price chip), stat icons on the tree's nodes with the active branch fitted
  whole, buyable unlocks first, shorter Ascension rows, a glyph footer, the main menu's hints hidden
  behind the panel. Its three bugs are fixed: links over node labels, the SP header wrap, and the
  **decimal comma** — fixed for the whole game (`GameCulture`, invariant culture at startup).
- **The wave banner under the notification strip** (old 3.0): the strip moved under the banner and
  factory payouts left it.
- **Asset 118, the stat icon sheet**, delivered and wired: card effect lines, skill-tree nodes, the
  Progression details and the Scrap crystal in the HUD and on price chips.
- **Achievement icons published** (owner, 2026-10-21).

### Closed 2026-10-20:
- **Reward and Shop readability, built** (`Specs/DIY/REWARD_SHOP_READABILITY_2026-10-19.md`, owner:
  all recommendations P1-1 … P5-1). One `CardFace` prefab in both canvases: rarity ribbon and glow in
  grey / blue / violet / amber-gold, the main effect as a large number, up to three effect lines,
  tag chips lit by the build, NEW / ×n → ×n+1 / SET / REPLACES badges, a "your build: before → after"
  footer, a real price chip with "need N more" and a shake, a glyph bar; the panel art is off and the
  cards are a third larger. Rare and Legendary frames recoloured (stand-ins until the painted
  repaints), two reveal cues (procedural until recorded). Seen in two autopilot runs (EN 1080p,
  DE 720p, and EN again after the last fixes); what was not seen is under 4.
- **A shop weapon could arrive at another tier than its card showed** (found in the code review of the
  card faces): a reward's rolled weapon tier outlived the offer and applied to a later shop purchase of
  the same weapon. Rolls now belong to their offer.
- **All 40 achievement icons uploaded** to Steamworks (each pair replaced; the publish diff is the
  `stats` section, icons only). Publishing is yours (1.4).

### Closed 2026-10-18:
- **God mode is off in release builds.** `DebugGodMode` compiles to "always off" outside the Editor and
  development builds, so F8 and every caller are dead in what goes to Steam. Checked in the 0.1.2 build:
  its `Assembly-CSharp.dll` no longer contains the switch, the Editor's still does (the autopilot's god
  variants keep working). F9/F10 stage select was already Editor/development-only.
- **Achievement icon prompts, one per picture:** `Docs/AI/AchievementIconPrompts/` (40 files and an
  index). The single Asset 117 prompt did not give the right pictures; each file now carries the full
  frame and style of the game icon and one concrete subject. `Tools/build_achievement_icons.py` takes a
  delivered `source/<API>.png` over the draft automatically.

### Closed 2026-10-13:
- **Steamworks store checklist complete.** Release date 20 Jan 2027; languages, Early Access genre,
  system requirements, descriptions EN + DE, Early Access answers, support URL, controller and
  accessibility questionnaires, library header and logo position, content survey with published
  ratings (USK 12, Brazil 10), client icons, launch option, German depot language, Steam Cloud.
  Everything verified by re-reading the pages; the list is at the top of
  `Docs/Steam/STEAMWORKS_GUIDE.md` (v1.3). What is still open is 1.4 below.
- **Steam achievements and cloud saves.** All 40 achievements of `STEAM_PAGE.md` §1 unlock in the game
  (Steamworks.NET; `AchievementLedger`, `AchievementTracker`, `SteamPlatform`) and are set up in
  Steamworks with EN + DE text and draft icons; Steam Cloud is on for everyone. The store page ticks
  both features. Build 0.1.0 shows its version in the main menu and carries all of it.

### Closed 2026-10-12:
- **Protecting the Core (old 1.1), decided P1-1, P2-1, P3-1, P4-1 and built:** threat lines, the
  Core's danger glow, an off-screen edge alert, a hit sound, a screen-edge pulse, two hurt lines,
  a Guard that charges a counter-pulse, intercept and untouched-wave Scrap, and the Core's health on
  the next stage's first banner — with a **Core Alerts** setting. Rules in `Specs/Core.md`,
  "Protecting the Core"; what was verified in `Specs/DIY/CORE_PROTECTION_FEEL_2026-10-07.md`,
  "As built".
- **Settings that never saved:** `SettingsSaveData.Clone()` skipped `_showRunTimer` and
  `_inputDeviceIndex`, so "Show Run Timer" and "Input Device" reverted on every Apply. Fixed.
- **Banners that wrapped under the plate:** a message longer than the plate's one line (German
  ones, "Core untouched +25 XP") now shrinks its font to fit instead of wrapping.
- **Window modes:** Settings → Display Mode now has Windowed (never larger than the screen),
  Borderless Fullscreen, Exclusive Fullscreen and a new **Frameless Window** (no title bar, centred,
  at the chosen resolution). Measured in a Windows player build (Settings.md).
- **Steam:** the Steamworks pages need your sign-in, so `Docs/Steam/STEAMWORKS_GUIDE.md` walks
  through both (App 5420920, store item 1372998) with paste-ready text and the SteamPipe script;
  draft capsules at every size are in `Docs/Steam/store_art/`; *Heartforge > Build > Windows Player*
  builds what gets uploaded.

### Closed 2026-10-07 (third session; details in the commits and the linked docs):
- **Assets 110–113 and a redrawn Asset 14** delivered and wired: all five classes wear their own
  sprite through one path (trimmed to the figure, mipmapped, the same on-screen size and hitbox).
  The art register is grouped by category, and Asset 14's prompt is rewritten in the class style.
- **1.1, as suggested:** a Paragon level costs **6,500 XP** (a); every weapon-rarity roll is logged
  (b, below); boss health and Stage 1 wait for a human run.
- **Legendary weapons fire.** `rollcheck` (200,000 rolls through the game's own function): Common
  61.84%, Rare 26.13%, Epic 10.03%, Legendary 1.99% against the configured 62/26/10/2. In play,
  every roll is logged (`ROLL` lines; `rolls[...]` in SUMMARY and CAMPAIGN): three runs rolled 15,
  18 and 31 times with **1, 2 and 0 Legendary** — 3 in 64. The earlier 0 in 44 had a 41% chance (0.98^44).
- **2.2:** the tower card's baked English is gone from both card sizes (the original is kept as
  `be_tower_info_card_frame.png`); the build card draws "Strong against / Weak against" itself, in
  English and German. The validator treats the five filled panel frames as panels.
- **3.1:** the route panel (`MainMenuRoutePanelPresenter`) is on `UIThemeData` — four presenters now.
- **Section 4, closed by counters and screenshots:** the Salvager's magnet (5.8) and chain floor
  (tier 1 at the first Reward with no tower built — only the floor gives that); Overclock Beacon
  (6 → 13 tower boosts over three waves); Core Aegis (regenerated 0.014 → 0.071, Core 88% → 96%);
  Target Painter stacking (mark bonus 0.15 → 0.30 with a second copy); health bars drain and flash
  after a probe hit; all seven tutorial beats photographed in their panel; German checked on screen.
- **Tutorial beats no longer cover the reward or shop.** The probe showed beats 6 and 7 opening on
  top of the card reward; a beat now waits until the reward and shop are closed. Re-run: both opened
  over the arena in the intermission.
- **German on screen:** the check found and fixed the main menu buttons, Factory node names, the
  reward title, "Kern" in the HUD and run-end text, three weapon names, "Schrott" for Scrap, and 46
  words spelled with ae/oe/ue instead of umlauts across 18 files (the menu footer read
  "Bestaetigen"; four were in code comments quoting the specs). Boss phases had internal ids on the bar ("ReactorSentinel P1"); all ten now have
  names in both languages (English seen on the bar in the trailer run: "Opening Volley",
  "Containment Sweep", "Reclamation", "Cold Watch").
- **Section 5, all (a):** the loadout HUD shows "x3 (+1)"; the skill-tree version is stored per
  class; Records shows the ten class cards in their own row, counted apart from the collection; the
  campaign spends Skill Points and Alloy between runs (greedy: cheapest node, then cheapest upgrade —
  `spendtest` bought 26 node ranks and 48 upgrades from 32 SP and 400 Alloy); Profile 3 keeps its
  repaired save.
- **Steam:** 40 achievement proposals, store text, the capsule list, ten 1920 × 1080 screenshots
  (`Docs/Steam/screenshots/`) and a 43-second rough-cut trailer (`Builds/Steam/`, not in git;
  `Tools/build_trailer.py` rebuilds it) — `Docs/STEAM_PAGE.md`.

---

## B · Session log

### 2026-12-15 (0.3.1 round 4). Owner: quality previews from the game, mockups for the 16 px card, the relic drop.

- Online relic, a client that drops between asking and receiving (owner: its own offer, at the next break): when the host
  is lost while the client waits, its copy rolls its own three from its eligible relics and saves them
  (`CardService.RollOwnRelicOfferIfAwaiting`, called from `NetSession.OnHostLost` through `NetRelics.HostLost`); the
  rejoined run shows them at the next reward state, and the host logs the pick as "no open offer: rejoined". Compiles,
  243 tests pass; **not played** (a drop at that exact moment has no probe). Not in the 0.3.1 zip built 2026-12-14.
- Quality previews 158-160 delivered **from the game** (owner: not prompted; the same frozen frame, density simulated):
  probe `steam quality god 1` freezes a combat frame with 14+ thinned bursts, waits 2 s (a tower ring on unscaled time
  was still fading), hides the HUD, shoots High / Medium / Low with Medium and Low hiding the 30 % / 60 % of hit sparks,
  muzzle flashes and status puffs their density never spawns. Cropped to the fight (960 x 540 of 1920 x 1080) and
  scaled to 480 x 270, mirrored (`sync`). Finding: High differs by its Bloom; **Medium and Low look nearly the same** (a
  mean 0.16 of 255 per pixel) - the density only thins small sparks. The painted 2026-12-14 files are backed up outside
  the project only (session scratchpad). A first boss-start frame was empty; one run hung the Editor (D3D12 fence).
- Mockups of the 16 px step-aside card over the HUD: `Docs/Specs/DIY/img/upgrade_card_edge/` ({0_today,A_side,B_compact,C_dim}
  and `_overview.png`, drawn on a real co-op shot.

### 2026-12-14 (0.3.1 round 3). Owner: quality preview prompts, use the combat ring, fix the four leftovers.

- Owner decisions: the combat ring art is the reticle's base (mouse cursor and pad / guest canvas reticle) with a thin
  magazine arc inside, red on target, grey on reload, guests' arc and dot in seat colour (`AimReticlePresenter`, falls
  back to the drawn reticle without the file); online relics are picked by every player **at the same time** on their own
  screen, offers rolled by the host from the client's eligible relics, 30 s timeout (`NetRelics.cs`, four `NetAvatar` RPCs).
- A seat's upgrade card and another seat's build browser step clear of each other (lower seat keeps its place;
  `TowerUpgradePanel.Place(taken)`, `CoopBrowserSeparationTests`); the Endless market holds notices.
- Continue with an open guest relic offer played: `coopmenu3 resume boss 1` (new probe, `RELIC RESUME` lines) - the same
  offer comes back to P2.
- Quality previews 158-160: three new prompts (High first, Medium / Low as edits of it).
- Checked: 243 tests; `coop3 god 1`; `coopmenu3 resume boss 1`; `online god 1` with the 0.3.1 client (`mismatches=0`).
  0.3.1 rebuilt and re-zipped (365 files).

### 2026-12-14 (0.3.1 round 2). Owner: fix the three leftovers, towers "more equal", Ballista rule, art delivered.

- Owner decisions: bosses take **100 % from the Ballista, 35 % from other towers** (was 10 % for all,
  `CombatHitReceiver.BossTowerHitShare`, `BossRuntimeController`); player weapon damage **-10 %** in the nine
  `DamageProfile_Player*` assets (so every shown number matches the shot); still 0.3.1 (not uploaded).
- Guest build browsers step clear of lower seats' open browsers (`TowerBuildBrowserPresenter.SeparateCoopRow`, test
  `CoopBrowserSeparationTests`); notices wait while the shop or a build browser is open (`NotificationPresenter`).
- One reveal cue per moment: identical reveal cues within 0.05 s are dropped (`CardFaceView`, `CardRevealCueGateTests`).
- Art 156-160 (owner): scaled to target, mirrored; menu cursor 32 px (64 px from 1440 p), Fused Round burst
  (`CombatVfxSpawner.SpawnFusedRoundBurst`, expiry path in `CombatProjectile`), Common / Epic frames, quality previews.
- Autopilot: P3 stands on the slot next to P2's in the guest build probe; `GUEST BUILD` logs every open browser's rect.
- Checked: 241 tests pass; art validator clean; `coop3 god 1` (two browsers side by side, shop free of notices);
  `mortal 1` ×2 towers 16 % / 38 %. Not heard / seen: the reveal gate, the cursor, the Fused Round burst in play.

### 2026-12-14 (0.3.1 follow-up). Owner: "ist noch was offen? dann mach weiter".
- Reach rings per seat (`TowerMapPresenter`, a ring pair per seat through `ServeSeat`), no "or click" in a guest's build
  hint, the co-op card timer stands while `BlocksChoiceInput` holds; the autopilot's `RELIC CHOICE seat=` now reads the
  chooser before `Take`. Seen in `coop3 god 1`: P1 / P2 / P3 after both bosses, P2's ring at its slot (`coop_guest_browser_stage1`).
- C3 measured: `mortal 1` ×2 towers 14 / 11 %, `towers god 1` ×3 56-62 % (MAX Ballista alone 38-49 %). Into the plan; Decide in OPEN_TOPICS.
- A run with the Editor in the background crawled (Stage 1 in 471 s): `ap.sh` now refocuses Unity every 30 s.
- Rebuilt 0.3.1, re-zipped (355 files), `UnityConnectSettings.asset` reverted, two patch-note lines added (EN + DE).

### 2026-12-13 (playtest 0.3.0 on Steam -> build 0.3.1). Owner: "Plane und Analysiere" the 38-point list (2026-12-09,
grill round D1-D11, plan `Specs/DIY/PLAYTEST_2026-12-09.md`), then "implement everything in separate agents"; answers:
waves with file ownership, graphics as prompts only, build 0.3.1 with patch notes, no commit.
- **Wave 1 (ten agents, file ownership, compiled by `dotnet build`):** input (A5 alt-tab cursor, A7 pad aim keeps its
  direction, A8 assist only on enemies + strength setting, cone 25°, E1 guest reticles), menu (A3 online host pending 15 s,
  A4 lobby click-through, D-6 What's new by mouse), settings core (A6 MaxAspect 2.4, A12, D-3 three quality levels, D-4
  SDR brightness overlay), settings UI (D-1 value details, D-2 preview, D-5 scrollbar), HUD (A1 gate glow, A2 no Boss
  Incoming after the boss, A11 factory pips, B1 wave text in Vitals, B2 amber prompt, B4 stuck respawn), arena (B5 all 15
  outlines to the border, `border_problems()` check), towers (A9 auto slot, C1 Ballista/Support profiles, Mortar splash,
  C4 tower cards in CardFace style), ledger (C2 attribution), run end (C6 news page, C7 End run, C8 death malus), cards (C5
  prompts, E2 glyphs, E7 team tag + hint).
- **B3, the square behind the Core:** found with a new `CORE STACK` probe - the landmark's stand-in block (its polygon reaches
  past the round art). With art the block is hidden and the art's outline blocks; Unity gave the runtime sprite no physics
  shape, so the outline is traced from its alpha (`TraceRadialOutline`). Seen gone on Stages 2-3 (`steam_s2/s3_combat*`).
- **Wave 2 (four agents):** E3 card reward bands per seat, E4 relics P1 → P2 → P3 (+ A10: each chooser's own devices, guest
  offers saved for Continue), E5 pause for every seat (opener steers, LB/RB player, LT/RT tabs) + E8 Remote Play end,
  E6 a build menu per seat (slot claim, shared wallet). Autopilot: per-seat relic shot/line, a `GUEST BUILD` probe in coop
  runs, the pause probe turns tabs with the triggers in co-op, `endrun` variant.
- **Verified:** 235 Edit Mode tests pass (1 skipped); `hints lose 1` (+5 more chip, New this run), `heat5 lose 1` (death penalty
  -6 XP row), `endrun`, `resume god 1` (kept), `steam layout2 god 1/2`, `coop3 god 1` (bands, three relic choices, guest
  browser built from the shared wallet), `coopmenu3 god 1` (lobby), `layout1 towers god 1` (solo unchanged, TOWER MAX),
  `online god 1` with the 0.3.1 build as client (stage 2, mismatches=0). Build 0.3.1 succeeded (292.5 MB),
  `UnityConnectSettings.asset` reverted, zipped. Low quality's "half-resolution textures" text dropped (runtime art has no
  mips); default quality Medium. Not used: OmniRoute. The arena agent deleted the untracked `Tools/__pycache__/` (cache).
  An Editor D3D12 hang left Profile 2 active; restored to 1.

### 2026-12-08 (twenty-third round, release 0.3.0 = slice 17). Owner: build the 2026-12-07 decisions as 0.3.0, one
agent per package (`Docs/Slices/17_RELEASE_0_3_0_SLICE.md`, every package's "as built" note there). Not committed.
- **P1 card plumbing:** `CardData._unique` (a held unique card is refused and no longer offered), the "Installs: …" line,
  `CardEffectTarget` 55-63, `WeaponModifierTarget.FreezeChance` (21), `CardService.AnyHandHolds`; autopilot `grant` solo.
- **P2-P4 Factory:** trigger `CriticalHit`, status filters, every-Nth nodes, `RunFactoryLedger`; chains Reclamation /
  Pressure / Precision, installed by Reclaimer Rig / Pressure Manifold / Precision Assay (Rare, unique); played shares
  11-15 % of a run's Scrap (Reclamation every 2nd status kill, owner P3b). HUD counter "+N" under the Scrap feed, Factory
  page as the 5th pause tab and a run-end page. Found: the tier pips had only ever been built on the fallback HUD, so
  they never showed; they sit under the Scrap feed now.
- **P5-P7 twelve cards:** Brittle Frost (first Freeze card), Thermal Shock, Plague Conductor, Haemorrhage, Cascade Failure
  (Legendary; the Catalyst's contagion generalised); War Chest (+2 % per 100 Scrap at wave start, max 20 %, owner),
  Salvage Rights, Reinvestment; Market Insider with a fourth shop slot (`ShopSlotRow`, `CardScreenLayoutTool apply`).
- **P8 five weapon cards:** Rail Accelerator, Choke, Heat Sink (only the card's own ramp stops at 8 s, owner), Fused
  Rounds, Ring Discharge (every 6th volley); M1 = a test of the existing `_requiredWeaponId`.
- **P8b/P8c online:** friends' status, chain and economy cards count on the host (`NetTeamHands` carries 55-59, 61 and
  unique ids); Reclamation and Precision Scrap goes to the card's holder (owner), Salvage Rights through `GrantScrapRpc`,
  Reinvestment on the copy that spent. Played: `online god 1` + `-netgrant Card_ReclaimerRig`, 30 payouts forwarded.
- **P9-P11 run end:** "New this run" and the run's reward totals survive Continue (`RunSaveData._runId`; autopilot
  `resume`), Rewards page by source, next-goal line under the XP bar; boss XP outside Endless takes Heat (owner).
- **P12 art:** Saboteur (1.6×, -45° facing), Splitter and the Mortar shell (`BossMarkShell`, 1.6× → 1×) wired, tints
  white, hitboxes unchanged; Assets 150-152 "placed and wired". The Editor hung once on a D3D12 fence (P3).
- **P13:** Edit Mode tests 187 passed, 0 failed, 1 skipped (last full `run`, P12). Backlog §5/§6/§9/Meta, OPEN_TOPICS,
  the nine proposals' Status lines, slice Status, CLAUDE.md autopilot section (0.3.0 probes, `-netgrant`); `graphify
  update .`. `windows 0.3.0`: `[Build] Succeeded in 22 s, 286.9 MB, 0 errors, 12 warnings`, then once more after the
  in-game `ReleaseNotes.json` 0.3.0 entry (`Succeeded in 3 s`); `UnityConnectSettings.asset` reverted both times (this
  build flipped `m_EngineDiagnosticsEnabled`, not `m_Enabled`); no `steam_appid.txt`. Patch notes
  `Docs/Steam/patch_notes/0.3.0.txt`. Not played as a player build, not zipped, not uploaded.

### 2026-12-07 (twenty-second round, roadmap 0.4/0.5 proposals, weapon feel, ground tiles). Owner: drafts and
proposals for nine roadmap cards; the weapon sounds and effects made too; art through Gemini; tiles and roadmap fixed.
- **Nine proposals** in `Docs/Specs/DIY/*_2026-12-07.md`: FACTORY_CHAINS, FACTORY_DISPLAY, STATUS_ECONOMY_FACTORY_CARDS,
  WEAPON_MODIFIERS, WEAPON_FEEL, RUN_REWARD_SUMMARY, SABOTEUR_SPLITTER_MORTAR_ART, GROUND_TILES_PNG, WEAPON_SLOT_RARITY.
- **Docs that had drifted (checked in code):** weapon modifiers as an asset type (built 2026-09), rarity colour on the
  weapon slots (built as COMBAT_HUD P4), the run-end overview (built 0.2.6-0.2.9) and WeaponPresentationData (existed,
  but empty clip fields and no reader for muzzle/impact). Backlog §5/§6/§9/Meta and REWARD_SHOP §8 corrected.
- **Weapon feel built:** 18 synthesized cues (`Tools/synth_sfx.py`, asserts: no clipping/clicks, crit ping band ×6-×517
  over the plain shot; the four older clips byte-identical), wired with volumes matched to -12 dBFS loudest 50 ms;
  `CombatVfxSpawner` draws a muzzle flash per weapon and colours player hit sparks by weapon. Compiled; two autopilot
  runs `steam arsenal god 1` (Stage 1 to the boss, six different weapons, no exception from the game). The first run's
  shot showed six flashes covering the player; shrunk to the radius and moved 1.5 radii ahead, the second run's shots
  show the player clear. Not heard.
- **Ground tiles (W-5 closed):** Stages 2-5 re-saved as real PNG in `Assets/Art` and the mirror, pixels identical to the
  committed decode, `validate` clean.
- **Art 150-152** (Saboteur, Splitter, Mortar shell): prompts in the register; Gemini errored on every try, nothing placed.

### 2026-12-07 (twenty-first round, build 0.2.14, commit and push). Owner: "Bauen, committen, pushen".
- Editor hung a second time in the twentieth round's Endless run (d3d12 fence stall, Play Mode on Profile 2): profile.json
  set back to 1 by hand, PID 32096 killed, Editor restarted. Tests 139/139 after the Reroll Interest change.
- `windows 0.2.14`: `[Build] Succeeded in 24 s, 283,0 MB, 0 errors`; `UnityConnectSettings.asset` reverted; no
  `steam_appid.txt` in `Builds/Windows`. `Builds/Steam/heartforge_0.2.14_depot_5420921.zip` (349 files, 197.4 MB).
  Patch notes `Docs/Steam/patch_notes/0.2.14.txt`, `ReleaseNotes.json` entry. Not played as a player build.

### 2026-12-07 (owner decision: Salvager reroll price)

- Reroll Interest now takes 2 Scrap off per **100** held (was 50), floor 6 unchanged, reached at 700 held. Owner chose (b)
  after the nineteenth round's mortal run hit the floor at Stage 1's 6th reward. One constant
  (`CharacterEffects.RerollInterestStep`), the node text EN/DE in `SkillTree_Salvager.asset`, `ClassEndNodeTests`, and
  CHARACTER_CLASSES. Not yet compiled or played at the time of writing.

### 2026-12-07 (twentieth round, run screens and Endless per hit)
Editor, Profile 2 via the autopilot (backed up to `scratchpad\Profile_02_backup_2026-12-07_screens`); profile.json
`ActiveProfileIndex 1` before and after the five win runs. Tests 139/139 after the first compile. Shots in
`C:\Users\Philipp\AppData\Local\Temp\claude\a64675460cfdc2ca\84c0b3a1-1362-4e4a-8d59-a02bd2089a06\scratchpad\screens\`.
- **The 7th stat card: reachable.** `RunOverlayView.ShowStats` shows the "You" column plus two rows of three cards and moves
  that window a row with the stick or the mouse wheel (`WaveStatePresenter.OnPauseNavigate`, `_pauseStatRow`, reset on a tab
  change). The wheel also moves the perk selection a row, which the perk grid's hidden rows lacked for a mouse. The pause probe
  gets a step "D": in pad runs a D-pad tap on the virtual pad, otherwise a wheel notch from a temporary virtual mouse (removed
  again after the shot), and the shot `stageN_pause_player_more`. Seen: `steam arsenal god 5` (1080p, mouse) - six cards with
  "▲ ▼ +1 more", then Nova Pulse, Scatter Launcher, Twin SMG and Set effects with "+3 more"; `steam small pad arsenal god 5`
  (720p, pad) the same; in German at 720p (mouse) and 1080p (pad) "+1 weitere" / "+3 weitere", Set-Effekte complete.
- **Won-run tile.** "Victory / Core Nexus Warden defeated", in German "Sieg / Nexus-Wächter besiegt", from the final stage's
  `BossData.DisplayName`, which already has its German field, so no new `_xDe` field was needed. Seen in all four
  `run_summary_won` shots. The German pad label "SELECT  Schadensverteilung" ran past its 300 px button; the damage-split
  buttons are now 340 px (seen fitting at 1080p).
- **Endless per hit: not measured.** `notowers` (before `endless`) skips the build probe, but the intermission's build gate still
  places towers: in `notowers endless mortal 1` (1683 s) the towers still did 29 % of the damage. `endlessHits` held 9 keys
  (r1 s4 core chaser 1.33 x4, r2 s5 core chaser 1.37 x4) and no same-stage pair across rounds. `endlessHits` keys now carry
  the stage. `notowers` now also sets `DebugGodMode.TowersSilenced`: towers deal 0 damage, Editor only, cleared when Play
  ends. With it the player alone reached only the end of round 1 Stage 3 in 60 min. The Editor then hung (repeated
  `d3d12: failed to wait for fence (258)`) during that run's Intermission, with profile.json at `ActiveProfileIndex 2`. Next
  is in OPEN_TOPICS.

### 2026-12-07 (nineteenth round, stuck enemies and the class end nodes)
Editor, Profile 2 via the autopilot; profile.json `ActiveProfileIndex 1` before and after every run (set back to 1 by hand once,
see below). Edit Mode tests 139/139 (137 + 2 new). Shots copied to
`C:\Users\Philipp\AppData\Local\Temp\claude\a64675460cfdc2ca\84c0b3a1-1362-4e4a-8d59-a02bd2089a06\scratchpad\map\`.
- **Stuck enemies: found and fixed.** New Editor-only probe: where each stuck burst begins (`EnemyMarks.DebugStuckSpots`,
  `DebugLastStuck`), a `STUCK` line per wave state (bursts, 2 x 2 cells), and a `stageN_waveM_stuck` shot with the enemy's lane,
  target and steer when six bursts begin within 3 s or twenty in one wave state; SUMMARY `stuckOnLane=`.
  - `layout1 towers god 3` twice, barricade on socket 0 (West 16.1 -> 38.0, North 22.3 -> 31.3): `stuckBursts=9` and `5`. The
    172 of the tenth round did not come back, also with the North gate open behind the barricade (its lane doubles back at
    u1, 165°, the only U-turn among the 15 layouts' socket cases, harmless here). Layout data left as it was.
  - `class engineer node god 3`: `stuckBursts=344`, wave 1 never ended - two Chasers at about (-1, 4.3), pressed against the
    landmark's north face for 400 s with the Engineer south of it, `probeSteers=39720` (both probes hit every physics step).
    A rerun caught it in the act: `STUCK knot stage=3 wave=7 ... last: Anchor Elite Bruiser onLane=False ... desired=(-0.75,
    -0.66) damaged=True steer=1`; `stage3_wave7_stuck` showed the five burst spots on the landmark's slanted north face, the
    player south-west of it (looked at; the file was lost when the Editor was restarted).
  - Cause: `EnemyRuntimeController.ApplyObstacleAvoidance` steered square to the wanted direction, always to the same side
    per enemy. On a slanted face that side points into the obstacle (old steer · face normal = -0.97), and each burst was
    undone the next step. Now it slides along the face, to the side nearer the wanted direction, chosen once per obstacle and
    kept while it blocks; a stuck burst also flips it (for a wedge). `EnemyAvoidanceTests` (2 tests) pin the slanted-face case.
  - After: `class engineer node god 3` `stuckBursts=2 probeSteers=1902`; `layout1 towers god 3` `5 / 883`; `layout1 god 5`
    (won, 358 s) `5`; `class salvager node mortal 1` (Stages 1-2) 2. 0 exceptions in every run.
- **Class end nodes.** `class engineer node god 3`: `CLASS NODE engineer stage=3 pads=9 normalPads=8 placed=7 built=9
  oneMore=False`, `stage=4 pads=9 normalPads=8` (three runs; the class_node shots caught the pause menu, the lines are the
  proof). `class catalyst node progression god 1`: new script step `N0,5,-1` + `progression_combat_end` (and a
  `PROGRESSION node` line per `N` step): "Toxic Conduction", rank 1/1 Owned, "Arcs seek poison on", "Arc Coil's arcs jump
  to poisoned enemies in range first." above Full Arsenal. `class salvager node mortal 1` without the hoard probe's 200 Scrap
  (now skipped with `node`; it had faked the god run's 365): price 14 / 14 / 14 / 12 / 8 / 6 / 6 on Stage 1 at 160-478 held,
  6 on every Stage 2 reward (626-1409 held). Proposal in OPEN_TOPICS > Du > Decisions.
- **Editor hang.** During the first after-run the Editor stopped responding (Editor.log: repeated `d3d12: failed to wait for
  fence (258)`, a GPU driver stall), Play Mode on Profile 2; profile.json set back to 1 by hand, Editor killed (PID 25168, with
  the coordinator's go) and restarted; the next runs played normally.

### 2026-12-06 (eighteenth round, team cards online and local, a Mortar shell on a client)
Editor host / autopilot on Profile 2; `Builds/Windows` (0.2.13, with `-netgod`) as the client, not rebuilt, in
`scratchpad\netA` (`-saveroot`). profile.json `ActiveProfileIndex 1` before and after every run. Edit Mode tests 137/137.
Scripts and logs in `C:\Users\Philipp\AppData\Local\Temp\claude\a64675460cfdc2ca\84c0b3a1-1362-4e4a-8d59-a02bd2089a06\scratchpad\`:
`net_test8.ps1` (net_test7 with null-stripped log waits, `-HandsEvery N`, every client shot kept), `run_until.ps1`,
`net_r17_run1-5.txt`, `r17_lastlight.txt`, `r17_oneheart.txt`.
- **Swap Step and Relay Ammo held by a client: seen.** A test client has no Reload action to press (there is none: a reload
  starts when a magazine runs dry or fire is released on a partial one), and `-netautofire` shoots through `FireCopy`,
  which never touches the magazine. New hands instead of a rebuild: every 6 s `net_test8.ps1` brings the client to the
  front and sends a scan-code E (Interact) and a 1.2 s left-mouse burst through `SendInput`, then gives the Editor focus
  back (37 of 37 and 37 of 38 presses landed). `online god 2` and `online grant Card_TeamSwapStep god 2`, client on
  `-netgrant Card_TeamSwapStep,Card_TeamRelayAmmo -netgod`, 300 s each: client `[Net] team Swap Step swaps with a friend
  (1)` and `[Net] team Relay Ammo refills a friend (1)` (the count logs the first and every 20th); host `TEAM ...:
  received Refill 0.15=9; received Swap 1=10` (second run 8 / 10, and the host's own `Swap Step swaps with a friend=5`);
  `mismatches=0` on every follower line; no exception.
- **A Mortar shell on a client: seen in the log.** Two `-NetGod` runs logged no `aimed at` line although the Mortars
  stood within reach of the friend. Cause: a logging bug, not gameplay - `PlayerTarget` (`CoopPlayers.NearestAlive`) counts
  the online friends too, so when the friend was nearest, `player != PlayerTarget` skipped the Editor-only line. Fixed in
  `EnemyRuntimeController.PlaceShells` (logs whenever the nearest player is a friend's avatar); the ninth round's "0 aimed"
  was partly this. The Mortars (Zone Deniers) walk to their target and hold 5.2 m off, so the friend is rarely the nearest
  player; new autopilot `mortarfriend` (`online mortarfriend god 2`) keeps P1 2 m behind the friend while a Mortar lives.
  Results: run 3 `Mortar shell hit Profile 2 (online) for 0.9` x3 (before the fix, no aim line); run 4 `Mortar shells aimed
  at Profile 2 (online)` x6; run 5 both, `aimed` x6 and `hit` x2; client follower lines end in `netgod`, `mismatches=0`. The
  probe slows a run (P1 pinned: Stage 2 wave 3-6 in 240-300 s). Not caught: a shell disc on a client shot (about 80 shots
  looked at, as contact sheets in `scratchpad\net_r17_shots\`; they show gunner lanes, no disc).
- **Last Light (local): seen.** `grant Card_TeamLastLight` in local co-op now also gives P1 the card (Last Light acts for
  the living holder), and once a stage, 4 s into a fight, both guests are put down (`LAST LIGHT both guests put down, stage
  1 wave 1, living 1`, again on Stage 2). `coop3 grant Card_TeamLastLight god 1`: `TEAM ...: Last Light slows the
  enemies=2`. Shot `Temp/AutopilotShots/coop_lastlight_stage1.png`: P2 and P3 DOWN, P1 standing; the "Last Light!" notice
  is not on it (the strip showed "+81 Scrap (stage start)"), and the down badges top left draw "P2"/"P3" over "DOWN".
- **One Heart (local): seen.** `coop3 grant Card_TeamOneHeart mortal 1`, stopped once `One Heart takes a hit=11`: in wave 1
  P1 and P2 dropped to 0.91 with nobody but P3 hit; later P2 and P3 read 0.64 / 0.64 and 0.60 / 0.60 with only P3 taking
  hits (P2 `taken=0`). P1 sits at 1.00 from wave 2 because `mortal` tops P1 up. Once P3 read 0.81 against the pool's 0.91
  (damage that skips the pool, probably status ticks; open).
- Code: `Assets/Editor/DebugAutopilot.cs` (`mortarfriend`, the Last Light guest drop and P1 grant);
  `Assets/Scripts/Gameplay/Enemies/EnemyRuntimeController.cs` (the Editor-only aim log). No player rebuild needed.

### 2026-12-06 (seventeenth round, `pad` fire and the boss enrage)
Editor, Profile 2 via the autopilot (backed up first); profile.json `ActiveProfileIndex 1` before and after every run.
Edit Mode tests 137/137 (136 + 1 new). Run logs `pf_*.log` and shots `padfire\` in
`C:\Users\Philipp\AppData\Local\Temp\claude\a64675460cfdc2ca\84c0b3a1-1362-4e4a-8d59-a02bd2089a06\scratchpad\`.
- **Root cause.** `Gameplay/PrimaryFire` is a Button action without an initial state check. The reward, the shop and the
  loadout panel turn the Gameplay map off and on (`ApplyContext` + `ResetInputState`); a trigger still held when the map
  came back never performed again, so fire stayed off until a fresh press. The `pad` driver held RT for the whole run and
  also cleared the reader's fire directly, so it never pressed again. A new `FIRE` line (pad runs: trigger, `_padFire`,
  reader, action phase, focus, locks, each slot's cooldown/ammo) showed it in `pad arsenal god 1`: from wave 2 on
  `trigger=1.00 padFire=True readerFire=False action=Waiting focused=True`, magazines full. Focus was not the cause there.
- **Game fix (real players too):** `"initialStateCheck": true` on PrimaryFire in `InputSystem_Actions.inputactions` - a
  pad trigger or mouse button held through a menu fires again once the menu closes. Guard test
  `InputActionsTests.PrimaryFire_PicksUpATriggerHeldWhileTheMapWasOff`. Not yet tried in a player build (OPEN_TOPICS Du).
- **Second cause, Editor only:** on focus loss the Editor hard-resets every device (`[VirtualPad] HardReset trigger=0.00`);
  the virtual pad has no hardware to re-sync from, so the held trigger read 1.00 again but PrimaryFire stayed `Waiting`.
  Reproduced on demand with a focus steal mid-wave. `VirtualGamepadDriver.Hold` now answers a reset with one released frame;
  after that, a mid-wave focus steal left fire on.
- **Autopilot:** pad runs drive only the pad (no `DebugSetPrimaryFireHeld` / `DebugSetMove` in pad mode) and keep RT held
  through every menu, which exercises the game fix each wave.
- **Proof:** `steam small pad arsenal god 5` won in 407 s, weapons 77 % (twelfth round: stalled, no fire), fire on in
  123/127 combat samples. `steam pad arsenal cards god 2` won in 866 s (was 2266 s), weapons 77 % (was 17 %; non-pad
  67-83 %), fire on in 257/268 (the rest before the first pad push or under the boss-intro lock). The first win's ending
  reads "A Continue" with a pad (`run_completed`, 1080p; `_hasSeenEnding` set to false by hand first, true again after).
- **Boss enrage:** `steam small pad tough boss 5`: `ENRAGE Core Nexus Warden after 180 s of fight, hp 0.65`, boss dead at
  455.7 s (`enraged=True`); `stage5_enraged` shows the banner at 65 %. `tough mortal boss 5` with a new `BOSS HIT player`
  line: enrage at 180 s (hp 0.53), dead at 344 s; the same attacks hit for 2.28 (raw 2.8, 100 hits) and 0.91 (Siphon, raw
  1.1) before and 3.42 (raw 4.2) and 1.37 (raw 1.7) after - x1.5. `endless tough boss 1` (rounds 1-2) reached no enrage:
  longest boss fight 105 s; stopped at the owner's pause.

### 2026-12-06 (sixteenth round, class nodes and boss enrage)
Owner decisions of 2026-12-06, built in the Editor; Profile 2 via the autopilot (backed up first), profile.json
`ActiveProfileIndex 1` before and after every run. Edit Mode tests 136/136 (129 + 7 new). Design notes:
`Specs/DIY/CHARACTER_CLASSES_2026-09-30.md` "Trees" and `Specs/DIY/BOSS_ATTACKS_2026-11-04.md` §8. Shots copied to
`C:\Users\Philipp\AppData\Local\Temp\claude\a64675460cfdc2ca\84c0b3a1-1362-4e4a-8d59-a02bd2089a06\scratchpad\r16\`.
- **Class end nodes.** Appended after each heavy branch's last key node (cost 3, needs 26 branch SP, tree version unchanged,
  new append-only `SkillEffectTarget` 37-39): Engineer *Extra Foundation* (one more lane pad: 7 where 6 open on Stages 1-2,
  nothing on Stage 5, which opens all eight; the pad floor counts without it), Salvager *Reroll Interest* (once the free
  reward rerolls are spent, LB rerolls for 20 Scrap minus 2 per 50 held, never below 6), Catalyst *Toxic Conduction* (Arc
  Coil's arcs take poisoned enemies first). Extra pad and paid reroll are off online. New autopilot word `node` after
  `class <id>` buys the end node through `SkillTreeRules` (17 purchases, branch 29 SP) and logs `CLASS NODE` lines.
  - `class engineer node progression god 1`: `pads=7 normalPads=6 placed=5 built=7 oneMore=False` on Stage 1, Stage 2 again
    7 / 6 (no compounding); seven towers in `stage1_wave2_gates`; *Extra Foundation* bought at the end of Construction in
    `progression_map_zoom_out`.
  - `class salvager node god 1`: `price=14 (expected 14) scrap 162 -> 148 rerolled=True nextPrice=16`, then 6 at 365+ Scrap
    for every later reward; the reward footer reads "LB Reroll (16 Scrap)" with new cards after the paid reroll.
  - `class catalyst node cards god 1` (Arc Coil from `cards`): `poisonFirstArcs=39 reordered=7` - 39 arcs struck a poisoned
    enemy first, 7 of them one the physics order had put behind an unpoisoned enemy.
- **Boss heal cap and enrage.** Core Siphon heals at most back to the health at the start of its cast
  (`BossSignatureMath.SiphonHeal`; it is the only boss heal). After 180 s of fight (physics steps after the arrival) the
  boss enrages once: x1.5 damage, x1.3 attack rate (cooldowns only), banner "ENRAGED" / "RASEREI" in the boss HUD's notice,
  `BossEnragedRpc` to online clients.
  - `steam small pad tough boss 5`: `[Boss] ENRAGE Core Nexus Warden after 180 s of fight`, `stage5_enraged` shows the
    banner at 720p. The fight did not resolve: the pad player took the boss only to 0.94 in about 24 min (god mode; the open
    `pad` item); every Siphon ended at the health it began with (`hp 1.00 -> 1.00` ... `0.95 -> 0.95`).
  - `steam small pad boss 5` (normal health): boss dead in 100 s, no enrage. `boss 1`: all five bosses dead in 10.7-14.7 s,
    `enraged=False` each; the class runs' Stage 1-2 bosses 9.8-61 s, none enraged.

### 2026-12-06 (heartforge-04): crash report in the 0.2.13 player, the rest
In `Builds/Windows` 0.2.13 with its own `-saveroot`, no `-logFile`: a killed run's next start wrote `crash_*.txt` ending in
the whole previous log (same SHA256 as `Player-prev.log`); a focused clean quit (WM_CLOSE or Alt+F4) plays the quit screen
("Saved. Safe to close.") and deletes `session.lock`; Enter passes "Press Start", the notice opens with the report path, Enter
opens `CrashReports/` in Explorer and closes it, a mouse click closes it too. Learned: synthetic keys DO reach the player's
Input System when the window has focus and the SendInput key carries a scan code (`MapVirtualKey`); in the Editor they still
do not. The owner's default `Player.log`/`Player-prev.log` were restored afterwards.
Fixed the same morning: `QuitScreen.OnWantsToQuit` saves and closes at once when the window has no focus (`runInBackground`
is off, so the goodbye never ran in the background); the goodbye's clock adds at most 0.1 s a frame, so a long pause no longer
hits the 8 s timeout before the save step; `CrashReporter` writes UTC. Tests 136/136; `Builds/Windows` rebuilt (0.2.13, no
version bump); in the player an unfocused WM_CLOSE quits in 0.8 s with the lock gone, a focused one still plays the
goodbye (3.7 s).


### 2026-12-06 (owner decisions). Stage 1 on a new profile: keep as it is (closed). Salvager chain floor on the first
frame: closed. OmniRoute optional providers: not connected (closed). Class trees: option (b), the concept's three bigger
nodes. Stage 5 boss heal: (a) cap the heal, plus an enrage timer (after 3 min the boss gets stronger). The last two moved
to OPEN_TOPICS > Agents.

### 2026-12-06 (fifteenth round, build 0.2.13, commit and push). Owner: "danach bau 0.2.13", "danach commit alles und
push es" (target main, be_* backups included). Build 0.2.13: 0 errors, 282.9 MB; a 30 s boot on a copy of Profile 2
(`-saveroot`, no Steam) logged no exception. Depot `Builds/Steam/heartforge_0.2.13_depot_5420921.zip` (349 files,
197.4 MB). `UnityConnectSettings.asset` reverted, no `steam_appid.txt` in `Builds/Windows`. Patch notes
`Docs/Steam/patch_notes/0.2.13.txt` (EN + DE, with heartforge-04's lines) and a `ReleaseNotes.json` entry. Committed in
four topics (game, 3D demos, tooling and tests, docs) and pushed to main. Not verified in the player: the quit screen
fixes, online play, the `-netgod` Mortar check (command in OPEN_TOPICS > Agents).

### 2026-12-06 (fourteenth round, pre-release review)
Last check before 0.2.13. Editor, Profile 2 via the autopilot; profile.json `ActiveProfileIndex 1` before and after every run.
- **Tower upgrade save: regression test.** `Assets/Editor/Tests/TowerUpgradeSaveTests.cs` drives the real `TowerService` in
  Edit Mode (no helper extracted): three slots, two kit towers built onto slot 2 and then slot 0, upgrades through
  `TryApplyUpgradeFromShop`, an in-memory save manager, so no profile on disk is touched. Checked both ways: with the old
  `_builtTowerUpgradeLevels[_selectedSlotIndex]` it fails ("the tower on slot 0 is built entry 1"); with `occupant.BuiltIndex`
  it passes. Tests 129/129.
- **Review of the C# since 2026-11-30** (`git diff HEAD -- Assets/Scripts Assets/Editor` plus the untracked files, autopilot
  aside). Two fixes, both in `QuitScreen`: the goodbye now holds `GameplayTimeScaleGuard` (offline only), because an Alt+F4 in
  combat left the run playing for up to 3 s behind a locked player, where a falling Core could clear the run save; and a second
  window X / Alt+F4 after a failed save counts as "Quit anyway", so a mouse-only player is not held on that screen. Nothing else
  needed a change: no `UnityEditor` outside `#if UNITY_EDITOR` in `Assets/Scripts`, `-netgod` only acts with the flag and while
  following a host, the obstacle probe and status rows allocate nothing per frame, the new run-save field `_pendingRelicOfferIds`
  loads from old saves (every access goes through `??=`).
- Left as they are (low): a pending relic offer whose relics all left the pool keeps its ids in the run save, so Continue
  re-enters the boss's Reward once more; the `[Relic] choice ...` and `[Coop] team ...` lines also go to the player log; a
  Confirm in the very frame the crash notice opens would open the report folder.
- **Smoke runs.** `god 1` ended at the 420 s cap in Stage 3 (two relic choices taken), so `steam god 1` (cap lifted) played the
  full win: five bosses, credits 43 s, 940 s, 0 exceptions. `coop3 god 1`: 0 exceptions, to Stage 3 at the cap, two relic
  choices and the team-card lines; 22 `COOP STUCK` lines of the guests' bot walking into the landmark (the known autopilot
  shortcut, not the game).

### 2026-12-05 (thirteenth round, Agent item 15)
Editor, Profile 2 via the autopilot; profile.json `ActiveProfileIndex 1` before and after. Tests 128/128 after each compile.
Shots copied to `C:\Users\Philipp\AppData\Local\Temp\claude\a64675460cfdc2ca\84c0b3a1-1362-4e4a-8d59-a02bd2089a06\scratchpad\items15\`.
- **Shield badge hint: seen.** It is a once-per-profile notice kept in the meta save (`_hasSeenShieldHint`), which Profile 2 had
  already set, so `hints` alone never showed it. Fixed: `hints` now replays it (`ScreenHints.DebugReplayProfileHints`, read
  in `PlayerCombatController.ShowShieldHintOnce`; Editor only). New probe `SHIELD HINT shown` + shot `cards_shield_hint`
  (`DebugAutopilot.TickShieldHintShot`). `hints cards 1`: the strip merged it under the Core Guard notice, "Shield: blocks one
  hit completely, then recharges in 12 s - the icon by your health shows the charge.", with the badge beside the PLAYER bar.
- **FIRST FIND: seen.** Profile_02 backed up to `scratchpad\Profile_02_backup_2026-12-06_item15`, then only
  `statistics.json` `_collectedCardIds` emptied (the field `CardService.IsInCollection` reads). `cards 1`: `OFFER | Hoarder's
  Edge ... FIRST-FIND | Overclock Beacon ... | Rapid Weapon ... FIRST-FIND` (OFFER now marks cards outside the collection);
  the shot shows the gold FIRST FIND chip on Hoarder's Edge and Rapid Weapon, none on Overclock Beacon (taken by the `cards`
  set at the start of the run). Profile_02 then restored from the backup; all nine files match it by SHA-256.
- **Hoarder's Edge: it was never kept out.** Pool, Rare, no unlock, ordinary weight (5-11): the Editor.log already held 13
  `OFFER` lines with it and three picks; "never offered" was stale. `cards` now puts it in slot 0 of the first reward
  (`CardService.DebugNextOfferCard`, Editor only), and the CARDS lines carry `scrap=` and `weaponDmg=`. Card face: "+3 % damage
  per 100 Scrap held", footer "Your build: damage per 100 Scrap held +0% → +3%". Effect in the FIRST FIND run (no other damage
  card): scrap 167 → x1.00 before the pick, 186 → 1.03, 206 → 1.06, 288 → 1.06, 411 → 1.12 - +3 % per full 100 Scrap held.
- Damage split with several towers: already seen (fourth round), nothing left.

### 2026-12-05 (twelfth round, Agents items 13-14)
Editor, Profile 2 via the autopilot; profile.json `ActiveProfileIndex 1` before and after every run (once restored by hand: the
Editor was restarted at 23:07 in the middle of `steam small pad boss 5`). Profile 2 backed up first; its `meta.json`
`"_hasSeenEnding"` was set to false by hand before each win run and put back to true at the end. Tests 128/128 after every compile.
Shots copied to `C:\Users\Philipp\AppData\Local\Temp\claude\a64675460cfdc2ca\84c0b3a1-1362-4e4a-8d59-a02bd2089a06\scratchpad\`
`items14_1080pad`, `items14_1080b`, `items14_720`, `items14_720pad`, `items13_endless`.
- **Item 13, Endless, a played wave: seen.** `endless mortal 1`, 1705 s, rounds 1-3 in played waves. New `ENDLESS WAVE` line
  per wave (`DebugAutopilot.TickEndlessTest`, with `WaveManager.BurstCount`): round 1 Stage 1 wave 1 `bursts=1 (stage 1 +
  endless 0) enemyDamage x1.00 enemies=4`; round 2 `enemyDamage x1.25` on all 30 waves; round 3 Stage 1 wave 1 `bursts=2
  (stage 1 + endless 1 + heat 0) enemyDamage x1.50 enemies=9`, wave 2 `bursts=2 ... enemies=14`. `ROUND 2 ... damage x1.25
  extraBursts=0 bosses=5 t=855`, `ROUND 3 ... damage x1.50 extraBursts=1 bosses=10 t=1565`. Market: `MARKET round=2 scrap 11467
  -> 3798 fortify=8`, `round=3 scrap 42502 -> 11042 fortify=12` (Overclock bought both times). The run now ends once round 3's
  first wave is played (`ENDLESS round 3 reached`, `run failed at wave 2`, `banked 11831 Scrap as 2957 XP`). Shots:
  `endless_round3` (banner "ROUND 3 · enemies +50 % · one more burst", HUD "ROUND 3 · FOUNDRY"), `endless_market_round3`
  (Reforge/Temper greyed with their reason, Overclock 224, Fortify 3844 "now +40 %"), `run_failed` (ENDLESS · ROUND 3,
  10 bosses beaten, Scrap banked +2957 XP). New SUMMARY `endlessHits[...]` (each enemy's mean hit on Core / player per round)
  caught only 13 hits: `r1 core chaser=1.13x5`, `r1 core area_control=1.04x3`, `r1 you ranged=1.00x3`, `r2 core bruiser=4.03x1`
  - too few to compare one enemy across rounds (open). SUMMARY stage times are keyed by stage, so later rounds overwrite earlier.
- **Item 14, Run screens.** Runs: `steam pad arsenal cards god 2` (1080p, pad, 2266 s, won), `steam arsenal cards god 3` (1080p,
  771 s, won), `steam small arsenal cards god 3` (720p, 767 s, won), `steam small hints pad lose 1` (720p, pad),
  `steam small pad boss 5` and `steam small pad arsenal god 5` (both stalled, stopped). Seen:
  - Stat cards: Player tab with six weapons - You + six cards + "+1 more" (`stage4_pause_player`, 1080p pad); nothing clipped.
  - Perks: 25 perks in four columns (`stage3_pause`, 1080p), 23 (`stage4_pause`), 32 with the new row window (`stage5_pause`,
    1080p and 720p: seven rows, "▲ ▼ +4 more" / "+5 more").
  - The first win's ending (`run_completed`, 1080p and 720p: "Roots" and the ending text, "ENTER Continue"), then `ENDING
    confirmed`, `RUN END credits over after 46.4 s`, then `run_summary_won` (RUN WON, loadout, XP bar, best run).
  - Pad glyphs: `LB / RB Tab`, `B Resume`, `A Leave run...` on pause; `SELECT Damage Split`, `B Main Menu`, `A Try Again` on
    the won summary (1080p) and on `run_failed` (720p, with the nine sample "New this run" chips ending in "+5 more").
  - Fixed: (1) four-column perk cells: the RELIC chip covered the relic's first letter (`RunOverlayView.PerkCell.Show`, the
    name now starts after the chip); (2) 49 perks squeezed 13 rows of 14 px into the grid - past seven rows the grid now shows a
    window of rows that follows the selection, the rest counted beside the footer (`RunOverlayView.ShowPerks`); (3) "Scatter
    Launcher" ran past its loadout cell on the summary - names shrink to fit (`RunOverlayView.LoadoutCell`); (4) the Set effects
    card wrote each tier's whole description into a value slot, which ran over the next card at 720p - now `Twin SMG ×2/3`
    `Paired` (`WaveStatePresenter.AddSetEffectLines`); (5) the final boss's "+14 Alloy / Loadout full" toast sat on the
    ending's title - `EndingCanvas` sorts at 510, above the notifications' 500 (`OverlayCanvas.unity`,
    `OverlayCanvasSceneBaker`). All five seen fixed in the later shots.
  - Autopilot: a won run (not `campaign`) confirms the ending a second after its shot, waits out the credits and saves
    `run_summary_won` (`TickWonSummary`); the first version confirmed in the same frame as the shot, which hid the card.
  - Not seen: the ending with a pad; the 7th stat card itself; the pad runs' missing fire (OPEN_TOPICS Agents).

### 2026-12-05 (eleventh round, Agents items 11-12)
Editor, Profile 2 via the autopilot; profile.json `ActiveProfileIndex 1` before and after every run. Runs: `towers endless boss 1`
(twice), `arsenal cards god 2` (once in full, once stopped after the shot). Tests 128/128 after the last compile.
- **Item 11, Overclock: offered, bought, logged - after a fix.** The first `towers endless boss 1` raised the Ballista to MAX
  (lv 7) in Stage 1's after-boss intermission, yet the round 2 market read `Overclock=n/a` and the new line read `OVERCLOCK not
  bought: towers at top level=0`. Cause: `TowerService.ApplyUpgradedState` stored the new level at
  `_builtTowerUpgradeLevels[_selectedSlotIndex]`, but that list runs in build order (`BuiltIndex`). A tower built this stage on
  any slot other than its build position lost every upgrade at the next stage's rebuild, or wrote it over another tower's
  level (real play too, not only the autopilot). Fixed by using `occupant.BuiltIndex`, which the online path
  (`TowerService.Online.cs`) already did. Rerun: `[Endless] market round 2 scrap=787 Reforge=120 Overclock=160 ...`,
  `market bought Overclock for 160`, `OVERCLOCK round=2 tower_ballista built=1 lv=7 steps 0 -> 1 damage/shot 53.49 -> 63.01
  (x1.10)`. The ×1.178 includes the Reforge bought just before it (Reckless Circuit swapped); 63.01 / 1.10 = 57.28 is the
  shot without Overclock. New autopilot line `OVERCLOCK` (`DebugAutopilot.LogOverclock`, after every market buy). Shot
  `endless_market_round2.png`: the row reads "Ballista Tower: +10 % damage past its top level (step 1)", 160 Scrap. The round 3
  market offered it again (`Overclock=224`); the run ended before it was bought.
- **Item 12, three statuses on one enemy: seen.** New counter `StatusRowView.DebugFullRows` (Editor only; a row filling with
  Burn, Poison and Bleed), `fullStatusRows=` in the CARDS line, and a one-time `STATUS three on one enemy` line plus shot
  `status_three.png`. `arsenal cards god 2` (Scorcher burn, cards poison and Serrated Rounds bleed): `STATUS three on one
  enemy: Chaser frozen=False screen=(1627, 461)` in wave 1, `fullStatusRows=10` over the run. In the shot (cropped ×5) the three
  icons sat side by side, but Poison's two pip rows and Bleed's pips ran into one dotted line (0.04 units apart). Slot width
  0.42 -> 0.52 (`StatusRowView.SlotWidth`); rerun shot: burn bar with "4.3 s", poison pips, bleed pips with "0/5", each
  under its own icon with a visible gap. The icons are still about 15 px tall in a 2170×845 Game view, and hit VFX cover them.
  Open in OPEN_TOPICS.

### 2026-12-05 (tenth round, Agents items 9-10)
Editor, Profile 2 via the autopilot; profile.json `ActiveProfileIndex 1` before and after every run. Runs: `layout1 towers god 1`,
`layout1 towers god 3` (twice, the first stopped), `layout3 loadout god 3`, `layout1 god 5`, `layout3 god 5`, `layout1 coop3 god 4`;
0 exceptions in the logs read.
- **Towers in numbers: closed.** Forge (Stage 1, layout 1 Kiln Hall): `[Feature] Forge statusShots=16`. Magnet crane (Stage 3):
  `craneScrap=12` (layout 1), `5` (layout 3), `4` (the stopped run). Power lines (Stage 5): `powerLineShots=467` (layout 1),
  `543` (layout 3). Co-op reach: `layout1 coop3 god 4` (`COOP ... arena x1.40 enemies x2.30`): `[Feature] FrostConduits
  statusShots=326`, SUMMARY `frostLocks=128`. Frost conduits on layout 2 count as seen through heartforge-04's `layout2 god 4`
  (`frostLocks=21`, 2026-12-01 roadmap round). Barricade lanes: Stage 3 layout 1 (Scrap Mountain) West 16.1 -> 38.0, North
  22.3 -> 31.3; Stage 4 layout 1 (Long Vault, co-op) West 26.8 -> 33.2; Stage 1 layout 1, Stage 3 layout 3 (Sorting Floor),
  Stage 5 layouts 1 and 3 (Central Dais, Spire Ring): the first socket that may rise lay on no open lane, lanes unchanged.
  Second raises refused `Limit` / `CutsGate`; on Stages 4-5 one more socket answered `None` (limit 2 and 3 there, as specified).
- **Barricade shot looked at.** At 4 s into Combat no enemy had left its gate in any of five shots (`stage1/3/5_barricade`,
  "×N to come" on every gate); the raised barricade itself shows. Now taken at 10 s (`DebugAutopilot.ProbeBarricades`);
  `stage4_barricade` (co-op) at 10 s shows enemies at the raised West barricade.
- **New: enemies stuck on Stage 3 layout 1** with the barricade up: `stuckBursts=172` against 1-34 in the other runs (Agents).
- **Towers and weapon menu shots: closed.** New autopilot variant `towers` (after `layoutN`): once a run the tower just built
  is bought level by level with granted Scrap (net zero), `TOWER MAX` lines. A Stage 1 run's Scrap (184) paid every level
  (top cost 172), so before the last level the probe holds back all but half its cost and returns it after the shot.
  - Tower at MAX: `stage1_tower_max`, `stage3_tower_max` - card "Ballista Tower Lv 7 · MAX", DPS 93.8, range 16.6 m, no chip;
    the pill under the tower reads MAX. The new Ballista base and head read well at that size.
  - Red chip: `stage3_upgrade_unaffordable` - "Lv 6 -> 7 · Apex Platform", red 172 chip, "need 86 more" under it.
  - Reach circle of an empty traited slot: `stage1_wave2_browser` (Overclocked) and `stage2_wave1_browser` (Elevated,
    `BUILD BROWSER ... trait=Elevated`): the dashed circle round the selected slot, its badge beside it.
  - Build card with "Strong against / Weak against": `stage1_wave2_browser`, `stage3_wave1_browser`. **Fixed:** the probe built
    in the frame of its shot, so every earlier browser shot showed the new tower's upgrade card; the shot now comes 0.3 s
    before the build (`TickIntermissionProbes`).
  - Legendary copy: `loadoutN` now makes its first Rapid copy Legendary; `stage3_loadout_panel`: "Rapid Weapon LEGENDARY"
    in gold in the slot row and the detail, "Legendary - the top tier", set "Rapid Weapon ×3 (+2)".
- **Fixed on the build card** (`TowerBuildBrowserPresenter`): the cost line ended "... you have 212 · DPS" (DPS and range did not
  fit the plate; they are the two wells below) - now "Cost 4 · you have 235". The strength and weakness lines were dark green
  and red on the card's slate panel (about #57717F, the same art since 2026-09-22, not parchment as the comment said; contrast
  about 1.3:1) - now light green and red with a dark outline, readable in `stage3_wave1_browser`. Still cut off: each line is
  one 20 px row, so every tower's text is truncated; the tower icon in the first well is unreadable (Du > Decisions).
- Not looked at by eye: an enemy walking round a barricade in motion; the cards in German; the `towers` probe with `endless`.
- Tests 128/128 after the last compile. `CLAUDE.md` names the `towers` variant and the Legendary copy in `loadoutN`.
- **Build card bigger (owner decision 2026-12-06, "bigger selected card").** `TowerBuildBrowserPresenter`: the selected card
  230 -> 340 px (1080 reference; the three others stay 140 x 147), so each strength and weakness row is 31 px and takes two
  lines, and the icon well is 47 px. The first try at 360 hid the Intermission bar's "ENTER Continue" (the centred row's right
  end reached x 1368; at 230 it already covered it by about 70 px), so the row now sits 130 px left of centre, between the
  weapon-slot HUD (right edge ~422) and the bar (left edge ~1235): 432-1228 at 1080p. Only sizes and that one offset changed;
  selection by pad and mouse goes through the same card rects (not tried by hand). Shots (`steam`/`small`/`wide layout1
  god 1`, each stopped after the browser shots; copies in the session scratchpad `card\`): 1080p `en1080b_stage1_wave2/3_browser`
  - "Single hard targets. Reliable damage on Bruisers and bosses." and "Wasted on crowds. One target at a time." in full,
  the Ballista readable in its well, "ENTER Continue (20 s)" clear, the selected Overclocked slot and its reach circle
  uncovered (the card hides a short arc of the circle's lower left); 720p `en720_stage1_wave2_browser` and German 720p
  `de720_stage1_wave3_browser` - "Einzelne harte Ziele. Verlässlicher Schaden gegen Bruiser und Bosse." / "Verschwendet gegen
  Gruppen. Immer nur ein Ziel." in full, "Stark gegen / Schwach gegen", inside the screen; 21:9 `en219_stage1_wave2_browser`
  fits with room each side. At 720p the icon is ~31 px and still soft. Profile 2's settings were switched to German for one
  run and restored from a backup (same hash). Tests 128/128 after the change.

### 2026-12-05 (ninth round, Agents items 7-8)
Editor host (Profile 2), `Builds/Windows` 0.2.12 client from the 11:05 build (no rebuild), `net_test7.ps1`, client in
`scratchpad\netA` (`-saveroot`). profile.json was `ActiveProfileIndex 1` before and after every run.
- **Quick Hands online: seen.** `online grant Card_TeamSwapStep god 2`, client on `-netgrant Card_TeamQuickHands`, 240 s:
  client `this player stands up after wave 1` then `[Net] team Quick Hands: untouchable 3 s (1)`; also `team received Swap`,
  `received Heal 0.05`; host `Swap Step swaps with a friend=3`, `Cheer heals a friend=1`; mismatches=0. (The first try lost
  its client at 11:02 to a WM_CLOSE meant for another session's player; rerun.)
- **Item 7, a Mortar shell on a client: not seen.** The Mortar is the Stage 2+ enemy (E3); the OPEN_TOPICS line "needs the
  host to build a Mortar" mixed it up with the tower. New host lines (Editor only): `[Net] Mortar shells aimed at <friend>
  (online)` in `EnemyRuntimeController.PlaceShells` and `[Net] <what> hit <friend> (online)` in `EnemyMarks.HitPlayersWhere`
  (shells pass "Mortar shell"). Two `online god 2` runs (300 s): Mortar aimed at the friend 0, shell hits 0; gunner lines
  hit the friend 8 / 11 times through the same avatar branch; the client draws enemy marks (`bossMarks=1-4`, gunner lanes on
  `scratchpad\netA\net_client_2.png`). The client is down most of each wave (stands up at 10 %, falls on its next hit), and
  a Mortar aims only at a living player within 11 m. Kill credit on the client: `[Net] kill credit 1 (last weapon_rapid)`,
  `hitsDrawn=911` (the remote hit sound is played from that path; not heard).
- **Item 8, boss signatures.** `tough mortal boss 3` (420 s cap, Stage 3 only): Junk Rain cast 6 times in phase 2, `[Boss]
  JunkRain hit the player for 2.8: hp 1.00 -> 0.80`, two per cast on the first five (the sixth was cut by the cap) - under `tough` the first crate now falls on the target
  (`BossSignatureRunner.JunkRain`, Editor only), so this is a forced landing. Enemy pathing: new SUMMARY counters
  `probeSelf/probeSteers/crateSteers` (`EnemyMarks`, counted in `ApplyObstacleAvoidance`) read `probeSelf=7042 probeSteers=0
  crateSteers=0`: the obstacle probe starts inside the enemy's own BoxCollider2D (`queriesStartInColliders` is on) and
  only ever hits itself, so no enemy has steered round a wall, blocker or crate; the stuck watchdog alone gets them free.
  Not fixed (towers have no Rigidbody2D, so a working probe would turn enemies away from towers too) - owner call.
  `mortal boss 4`: Flash Freeze 4 casts, `froze 0 of 0 adds` each time. By data no Stage 4 phase has helper groups, so
  nothing can be frozen. Tried two phase-2 Bruisers (`SpawnGroup_S4W3_Bruiser` in `BossPhase_Stage4_P2`): they spawned
  and died before the first cast; reverted. Options in OPEN_TOPICS.
- Tests 128/128 after both compiles.
- **Owner's decisions, built the same day.**
  - **Obstacle avoidance fixed, towers excepted** (`EnemyRuntimeController.ApplyObstacleAvoidance`): a ContactFilter2D
    raycast into a 6-hit buffer (no triggers, default layers), the enemy's own body skipped, a hit on anything under a
    `TowerRuntimeController` not steered round. `queriesStartInColliders` untouched. New SUMMARY counters
    `stuckBursts` / `stuckNudges` (the watchdog). Before -> after, one run each (Profile 2):
    `layout2 god 1` stages 170.5/161.2/80.7 s -> 172.3/144.3/96.2 s, towers 28 % -> 40 %, kills 185 -> 232,
    probeSteers 0 -> 980, stuckBursts 1 -> 1;
    `layout2 mortal 1` stages 176.7/151.0/85.1 s -> 156.6/159.7/96.4 s, towers 43 % -> 34 %, Core damage 15 -> 16,
    probeSteers 0 -> 1358, stuckBursts 4 -> 1;
    `tough mortal boss 3` (Stage 3 boss, golems walking through the maze) stuckBursts 437 -> 7, probeSteers 0 -> 601.
    stuckNudges 0 in every run, no exception. Balance: the two tower shares move in opposite directions with the
    weapons rolled, so no shift shows beyond run-to-run noise; the Core still takes hits (enemies arrive), and Stage 3's
    golems no longer grind on blockers. Not looked at by eye: an enemy sliding along a wall. **crateSteers stayed 0**:
    in `strong2 tough mortal boss 3` 41 of 41 phase-2 samples had no enemy alive while Junk Rain fell 7 times (the
    golems are phase 1), so crates cannot change a path as the fight is built.
  - **Flash Freeze calls its own adds** (`BossSignatureRunner.SummonFrostAdds`): as the veil starts, the phase's
    `_signatureSpawnGroup` (`BossPhase_Stage4_P2` -> `SpawnGroup_S4W3_Bruiser`, two Bruisers) spawns 2 m round the Warden,
    clear of the vents. `tough mortal boss 4`: `froze 1 of 1`, `1 of 1`, `2 of 2`, `1 of 1`, `0 of 0`, `1 of 1`, `1 of 1`,
    `2 of 2`; `mortal boss 4`: all 10 casts froze 1-2 adds (one `1 of 2`). The Stage 4 boss took 225 s instead of 109 s in `mortal
    boss 4` (the player shoots the adds; one run each). Shot `Temp/AutopilotShots/stage4_signature_FlashFreeze.png`, now
    taken 2.3 s in (after the freeze, `DebugAutopilot`): the veil, three vents and an add beside the Warden caught by a
    hit spark with a pale frost burst - the freeze itself reads only from the log. Spec `BOSS_ATTACKS_2026-11-04.md` updated.
  - **`-netgod`** (`DebugGodMode.NetGodRequested/NetGodActive/ShouldIgnorePlayerDamage`, used by
    `PlayerCombatController.ReceiveHit` and `ApplyStatusEffect`): that copy's own player takes no damage while it follows
    a host, release builds included; `AchievementLedger.Award` records nothing in a `-netgod` process; the follower line
    ends in `netgod`. Documented in CLAUDE.md. Not built, not run: the Mortar test waits for 0.2.13 (command in OPEN_TOPICS).
  - Tests 128/128.
- **Owner's follow-ups.** Junk Rain crates are cover for the player; phase 2 gets no adds (spec updated, no code).
  Stage 4 boss length, `mortal boss 4` three times each (the "without" runs had `_signatureSpawnGroup` set to none for
  the time, then put back; `git diff` shows the asset exactly as after the Flash Freeze change):

  | Run | Adds | Stage 4 boss | Player hit, Stage 4 | Player / Core taken, Stages 4+5 | Flash Freeze casts, froze |
  | --- | --- | --- | --- | --- | --- |
  | 1 | 2 Bruisers | 216.4 s | 0 | 0 / 314 | 9: 2/2 2/2 1/2 0/0 2/2 1/1 2/2 1/1 2/2 |
  | 2 | 2 Bruisers | 174.2 s | 2 | 6 / 501 | 8: 1/1 2/2 0/0 0/0 1/1 1/1 1/1 0/0 |
  | 3 | 2 Bruisers | 135.1 s | 11 | 11 / 340 | 7: 2/2 1/1 1/1 0/0 1/1 1/1 2/2 |
  | 1 | none | 175.1 s | 8 | 26 / 144 | 7, all 0/0 |
  | 2 | none | 151.9 s | 0 | 9 / 122 | 5, all 0/0 |
  | 3 | none | 87.3 s | 52 | 69 / 243 | 4, all 0/0 |

  Mean 175 s with the adds, 138 s without: +27 %, and the ranges overlap (135-216 vs 87-175), so under the 40 % line -
  the group stays at two Bruisers. The Core takes about twice as much with them; the player takes less (cause not checked).
  No exception in any run; profile.json `ActiveProfileIndex 1` after each.


### 2026-12-05, roadmap 0.3 second round (heartforge-04). Owner: plan and build the open art, audio, relic choice, edge and German items, one subagent each; sort `pictures/` into the asset folders; build a Gemini agent
Owner answers: relic choice 3 after every boss only (skill-tree start relics stay random); edge P1 red, P2 cyan, P3 yellow;
German in the game and in Steamworks (owner saves); landscape Gemini frames rebuilt to portrait; Gemini agent through Chrome,
on command. Discord: the owner has created one (STEAMWORKS_GUIDE 2.4 notes it; the invite link is still to come).
- **Relic choice after every boss** (`Specs/DIY/RELIC_CHOICE_2026-12-05.md`, `Specs/Relics.md` updated). `RelicOfferRules.Roll`
  (pure, 4 Edit Mode tests) rolls 3 unheld relics; the offer is saved in `RunSaveData` at the boss's defeat and granted on the
  pick, so a quit can neither reroll nor duplicate. `RelicChoicePresenter` (runtime canvas, pad/keyboard/mouse, frame guard,
  time frozen through the guard) comes where the reveal came. Co-op: P1 picks, guests still get a random one; online every copy
  picks its own, `-netautoready` takes the first. Autopilot logs `RELIC CHOICE offered=[...] picked=... stage=N` and shoots
  `relic_choice_stageN`. Seen: `steam layout2 boss 1` and `coop3 mortal boss 1`, 5 choices each, all unheld, 0 exceptions.
  Not seen: continue after quitting during the choice; an online run; a real mouse.
- **Low-health edge per local player** (`LowHealthVignette`): P1 red as before, P2 cyan (its seat colour), P3 yellow; several
  low players split the top and bottom bands. COOP line gets `edge=on|off` per player. Seen: `coop3 mortal boss 1` with P2 and
  P3 `edge=on` at once, cyan left and yellow right on `coop_bosscombat_stage4_wave7`.
- **German leftovers.** Boss names get `_displayNameDe` (Kernbrecher-Wächter, Reaktorwache, Schrottaufseher, Kryo-Wächter,
  Nexus-Wächter); tower names made consistent (Wachturm, Stützturm) and tier labels translated (Präzisionsausbau, Übertaktung,
  Spitzenplattform, "-Ausbau"); two achievement names corrected; `Docs/Steam/achievements_de.md` lists all 55 for Steamworks.
  Steamworks itself: German is not yet enabled for achievements (Configure Languages needs the owner's Save; Du list).
  Not seen in German in play.
- **Audio 29-32 synthesized** (`Tools/synth_sfx.py`, WAV, wired into the three cues and `_logoIntroClip`). Not heard.
- **Art delivered and wired** (Gemini images with a baked checkerboard, cut out by subagents; raws kept as `be_*_gemini_raw.*`
  beside each target, `pictures/` empty): 120-127 tower bases and heads, 133-137 pads (`TowerService.CreatePadRoot`), 138-142
  landmarks (sprite over the polygon), 143-147 wall pieces (`CreateLayoutWalls`), 148 barricade sheet (`BarricadeSockets`),
  08b/10b card frames (landscape rebuilt to portrait, old stand-ins kept as `be_`), 119 Bleed icon (cell in sheet 2, the
  crimson tint in `StatusRowView` removed). Validator clean. Seen on Stage 1 layout 2 and the relic cards; open points: the
  card title on the new frames, the Ballista head's direction (Du).
- **`/gemini-art` and the `gemini-artist` agent** (`.claude/agents/gemini-artist.md`, `.claude/skills/gemini-art/SKILL.md`,
  `Tools/open_art_prompts.py`, `Tools/cutout_background.py`): lists open prompts, generates in Gemini in the owner's Chrome on a
  magenta background, keys it out, places it, updates the status. Test on Asset 128: generated and processed, not placed (did
  not tile top to bottom).
- **21:9 side panels (Assets 128-132)** generated by `/gemini-art`, made to tile vertically, and wired in
  `CreateBackdropTiles` (one arena-high panel per side, repeated up and down). Seen in `wide boss 1` on all five stages,
  0 exceptions. Stage 4 is softer (trimmed and upscaled). Not in `Builds/Windows` yet.
- **Owner answers, later the same day:** card title "passt nicht ganz" -> a dark title band, painted into both Gemini frames
  (`Tools/add_card_title_band.py`, preview checked, not yet seen in a running game); Ballista head "check für nun" (closed);
  sounds: the owner listens later. Steam: German enabled for achievements, all 55 German texts uploaded and saved; the
  publish confirmation is typed in, the last "Really Publish" click is the owner's (the agent's click was blocked).
- Compile clean; Edit Mode tests 128/128. `Builds/Windows` rebuilt (still 0.2.12, shared with heartforge-c9). Crash report
  in that build: a killed run's next start wrote `crash_*.txt`; the notice and the clean-quit lock removal stay open (Agents).

### 2026-12-01 (eighth round, Agents items 5-6)
- **Every team effect counts now.** `TeamCardDriver.Count(what)` keeps a count per effect for the run and logs the first
  and every 20th (`[Net] team ...` online, `[Coop] team ...` local). New counts: Tether, Relay Ammo, Swap Step, Echo Fire,
  Convergence, Last Light, Rally, Quick Hands, Supply Drop, Rally Banner, Cheer, Bounty Split, One Heart, Lockstep, Phoenix
  Link (local, `CoopDirector`). A received effect on another PC counts per effect (`received Refill 0.15`), so a Refill is no
  longer hidden behind the first three Heals (`NetAvatar.ApplyTeamEffect`).
- **Autopilot `grant <Card_A,Card_B>`** (after `coopN`/`onlineN`): every guest holds those cards from the start; online,
  where the friends use `-netgrant`, P1 does. One `TEAM` line per wave state lists the counts, and a driven holder of Swap Step
  presses Interact for 0.2 s every 10 s of a fight.
- **Local play** (`coop3 grant` Tether, Relay Ammo, Swap Step, Supply Drop, Rally Banner, Echo Fire, Convergence, Cheer, Bounty
  Split, Lockstep `god 1`, 420 s, Stages 1-3): `TEAM Reward: Bounty Split Scrap=8; Cheer heals=16; Convergence volley=34; Echo
  Fire copies a shot=1227; Lockstep on=162; Rally Banner planted=26; Relay Ammo refills a teammate=280; Supply Drop shields a
  teammate=52; Swap Step swaps with a teammate=46; Tether burns=1`. The beams are drawn (`coop_combat_stage2_wave4`), but the
  guests keep a 2 m ring round P1, so few enemies cross them. `coop3 grant` Rally, Quick Hands, Phoenix Link, Last Light
  `mortal 1` (the guests fall): `Phoenix Link heals a teammate=2; Quick Hands: untouchable 9 s=2; Rally: fire rate +40 % for 8
  s=2`. Last Light needs both guests down at once and never came round.
- **Online** (Editor host, 0.2.12 player clients, `net_test7.ps1`, clients started minimized):
  `online grant Card_TeamSwapStep,Card_TeamRelayAmmo god 1` plus a client on `-netgrant Card_TeamRally,Card_TeamQuickHands`:
  host `Swap Step swaps with a friend=8`, `Relay Ammo refills a friend=38`; client `team Swap 1`, `team Refill 0.15 (40 so
  far)`, mismatches=0. The client did not fall on Stage 1, so no Rally. `online3 grant ... god 2` with two clients (both
  connected: `host clients=3`): both stood up after waves 1-3, both got `Swap` and `Refill`, host `Rally: fire rate +40 % for
  8 s=3`, mismatches=0 - the three-player wave-by-wave run. Quick Hands acts on the fallen player's own copy (the host only
  sees friends fall), so it needs the rebuilt client to show; two runs without god mode (`online 1`, `online 2`) lost before
  the host's own player stood up.
- **Bug fixed: `coop3` Play exit threw** a `MissingReferenceException` in `CoopDirector.OnDestroy`: `HeadBack` and `HeadFill`
  now each have their own Unity null check. No exception at the end of either `coop3` run.
- Tests 124/124. The roadmap session (heartforge-04) shared the Editor; one of its runs went between ours.

### 2026-12-01, roadmap 0.3 (heartforge-04). Owner: work through the open items of roadmap 0.3 "Early-Access-Start"
(artifact "Der Weg bis 1.0", 9 of 20 ticked) by the notes written on each card; asked back: frost conduits freeze
only from conduit towers, Steamworks filled in but saved by the owner, crash report local with a notice, minimum
requirements measured while the owner plays. A second session (heartforge-c9) worked the Agents list in parallel.
- **Frost conduits freeze.** A tower beside a Frost conduit now holds an ordinary enemy in place for 1 s (then 2 s
  immune, so it never pins one for good); bosses keep the plain slow. `CombatHitEffects.FrostLock` on the tower's shot,
  `EnemyRuntimeController.FrostLock()` on the existing stun timer, a frost tint. Autopilot `layout2 god 4`: `frostLocks=21`
  on Stage 4, no exceptions. Builds on c9's reach fix of 2026-11-30 (conduits had been out of reach of every pad).
- **Crash report.** `SaveSystem/CrashReporter.cs`: a `session.lock` that a clean quit deletes; found at the next start,
  the previous `Player-prev.log` goes into `CrashReports/crash_<time>.txt` (with version, OS, GPU, RAM and where Unity's
  own dump lives), and the main menu shows "Heartforge closed unexpectedly" (A/Enter opens the folder, B/Esc closes,
  a click closes). Exceptions are written to `errors_<time>.txt` as they happen (20 per session), because a soft-lock
  ends with a clean Alt+F4. Ten newest files kept. Player builds only. Compiles; not yet seen in a player (Agents).
- **Logo.** Asset 02 is the real logo (HEART / FORGE, the crystal as the O, transparent); "stand-in" was a stale note.
- **Company name.** `companyName: Kratossos` was already set, saves live under `LocalLow/Kratossos/Heartforge`; W-9 closed.
- **Steamworks.** Launch option `Heartforge.exe` and install folder `Heartforge` are published (App Admin shows no
  uncommitted data). Tags already held Co-op, Local Co-Op, Multiplayer and Local Multiplayer; Remote Play Together and
  Local co-op were ticked. Prepared, unsaved: the EA "current state" (EN, DE), *Co-op > LAN*, and a content-survey draft
  with *Online interactivity* and *In-game chat* (OPEN_TOPICS, Du).
- **Vision 3.1.** Five classes, co-op, Endless, Heat, the EA date and price, the Steam promises for 1.0, a table of
  the build against §9's targets, the first timed run (about 30 minutes); "not a multiplayer game" became "not a
  competitive or massively multiplayer game".
- **Owner decisions on the roadmap:** boss health stays as it is ("passt Stand jetzt"); trailer moved to 0.9; ticked as
  done by the owner: store page submitted, patch notes 0.2.2-0.2.12 posted, gamepad glyphs on the HUD, the hint over the
  upgrade card, LAN with two PCs, the guest standing still, team cards in local play, run length measured.

### 2026-11-30 (seventh round, Agents items 1-4). Four Agents items, each run in the Editor.
- **Notice over the upgrade card.** The tower upgrade card is built at runtime beside its tower, so it can land anywhere,
  the notice strip's spot under the wave banner included. Moving either one would not help. The strip now waits while
  the card shows, like it already does for the weapon menu and the card reward (`TowerUpgradePanel.AnyShowing`, held in
  `NotificationPresenter.Update`). New autopilot probe: once per stage, a test notice fires while the card has been up for
  0.5 s. Its `NOTICE` lines give the strip's alpha. Seen: Stage 3 (co-op) and Stage 4 `up=True stripAlpha=0.00`, after the
  card closed `stripAlpha=1.00` / `0.49` (fading in). Shots `stage3_upgrade_notice.png` and `stage4_upgrade_notice.png`:
  the card shows and the strip does not.
- **Edit Mode test reads Play Mode statics.** `CharacterEffects.ResetToDefaults()` runs at session start
  (`SubsystemRegistration`) and, in the Editor, on `EnteredEditMode`, because Play exit does no domain reload. Seen: a
  Vanguard `layout1 god 4` run, then `run` in TestRequest.txt with no reload between them: 124/124, the
  `ReplacePreview_...` test included. The failure was not reproduced again before the fix.
- **A `coop3` guest stood still.** It never did. The fourth-round reading came from a cut log excerpt
  (`run_coop.txt` stops at wave 2). In the full Editor.log, P3 left (-3.2, 8.1) during wave 2 and the run reached the
  Stage 3 boss and a SUMMARY. The excerpt showed it standing still because the driver moved guests only in Combat, so the
  Reward, Intermission and Combat-start samples all showed the same spot. Guests now also follow P1 in the Intermission.
  New `COOP STUCK` line: a guest that has not moved for 3 s while it should. Not counted while the boss's arrival locks
  input. Seen in `layout3 coop3 god 3`: both guests move between every sample all run. Three short `STUCK` lines came from
  a guest leaning on the landmark, and each one freed itself as P1's spot came round. That limit is marked as a
  `shortcut:` in the driver (no path around the landmark).
- **Frost conduits gave 0 slowed shots.** This was Stage 4, not Stage 3. `place_feature` puts a feature 1.05 from its
  pad in authoring space, and `GAME_SCALE` 1.5 makes that 1.575 in the game. The conduit reach is 1.5, so on all three
  layouts no pad was in reach. (The Forge and crane, reach 1.6, were 0.025 inside.) `Tools/build_arena_layouts.py` now
  only uses ring radii that still reach after the scale (`FEATURE_REACH`). Rerun: only Stage 4 changed, each conduit is
  1.35 from one pad, and the other stages' assets and images are byte-identical. A second gap: co-op scales the whole
  layout by `ArenaScale` (x1.4 for three players) but not the feature reach, which put every feature out of reach in
  co-op. `StageFeatureRuntime` now scales the reach by the `ArenaScale` taken at its Start. Seen: `[Feature]
  FrostConduits statusShots=210` (layout 1) and `122` (layout 3), solo god runs. Not seen: layout 2, and the co-op reach
  in numbers.
- Tests 124/124 after every change. One run was lost to an Editor crash (D3D12 fence, device lost); the autopilot then
  could not restore `profile.json` (left at 2), so it was set back to 1 by hand. Found on the way: every `coop3` run
  ends with a `MissingReferenceException` in `CoopDirector.OnDestroy` (an Agents item now).

### 2026-11-30 (sixth round, review and build 0.2.12). A csharp-reviewer pass over the fourth round's changes: the arena
skip, German unlock text, counter hooks and the `ProceduralUIBuilder` migration are fine. Fixed: the old arena's
`OnDestroy` zeroed the `[Feature]` counters while the next stage's arena (crossfade) was already counting; each arena now
logs the change since its own Start (`StageFeatureRuntime`), the counters are never reset. Open as a decision: the
low-health edge watches P1 only. Tests 116/116. Build 0.2.12 (6 scenes, the two 3D demos are not in it), depot
`Builds/Steam/heartforge_0.2.12_depot_5420921.zip` (169.2 MB), patch notes `0.2.12.txt`, `ReleaseNotes.json` entry.
The counter fix is not seen in a play run.

### 2026-11-30 (fifth round, third-person 3D demo). Owner: "third person version ... zwischen den Wellen die Auswahlmethoden
und mindestens 2 Waffen aus dem Original".
- **Built:** `Assets/Demo3DThirdPerson/` beside the top-down `Assets/Demo3D/` (which is unchanged; its arena, visuals and
  `ArenaGeometry` are called, not edited). Chase camera behind and above the player along the aim yaw, pulled in before it
  would leave the arena; mouse / right stick turn it, the screen-centre ray sets the aim point (the Launcher lands there);
  movement is camera-relative. Billboards for player, enemies, towers and Core in Stage 1's 3D arena.
- **Real data, read only:** Rapid (start), Spread, Beam, Scatter Launcher from their `WeaponData` (fire interval, damage,
  projectile speed/lifetime/pierce, fan through the game's `WeaponPatternResolver`); Beam is continuous hitscan, the
  Launcher a lobbed shell with splash. Between waves: a card from the 25 of 88 real `CardData` whose effects the demo has
  (applied through the game's `CardModifierSnapshot`), a Scrap shop (repair, two unowned weapons, one card), and a build
  phase on the layout's pads with Sentinel / Ballista / Mortar from `TowerData`.
- **Tools:** *Heartforge > 3D Demo TP > Play / Play (auto bot) / Stop / Rebuild Assets*, `Demo3DTPRequest.txt`
  (play/auto/stop/rebuild), own URP pipeline swapped in and restored, Profile 2 during Play and back afterwards,
  shots in `Temp/Demo3DTPShots/`, log tag `[Demo3DTP]`. 7 Edit Mode tests (`TPLogicTests`); all 116 pass.
- **Bot run:** five waves won in 83 s, core 60/200; a card each break (e.g. Hair Trigger, Twin Turret Array), shop buys
  Beam and Scatter Launcher, Ballista and Sentinel built, all four weapons fired (damage Rapid 836, Spread 695, Beam 404,
  Launcher 227, towers 1243). Shortcuts: one damage factor maps weapon damage onto the Demo3D enemy health; Launcher
  and Mortar splash are fixed radii; no magazines or reloads; the Core crystal hides while it stands between camera and
  player. Not verified: real mouse and pad feel (Du > Play-checks).
- **Round 2 (owner played it, six decisions):** card choice and shop now show the game's own card faces
  (`CardFaceView` + `CardFacePresentation`, built at runtime like the Progression shelf; three side by side, keys, D-pad,
  stick and mouse hover/click; shop items are cards too: repair, the real weapon cards, one stat card, plus Continue).
  Arena x3 (`ArenaLayoutVariant.Scaled`), 4 more pads along the lanes; gate 0 is 52 m from the Core, gate 1 still 15 m
  (it is that close in the layout). Enemies and boss are voxel models built from their sprites at runtime (`TPVoxel`:
  30 cells across, columns up to 5 cubes, taller toward the middle, one cached mesh per sprite, shadows, turned to their
  heading); player and towers stay billboards (their art is drawn standing, the enemy art from above). All owned
  weapons fire together, each with its real magazine and reload (`TPMagazine`, the loop of
  `PlayerCombatController.TickSlot`, idle top-up after `IdleReloadDelaySeconds`); R / pad X reloads by hand, build moved
  to F / pad Y, next wave to G / pad Back; HUD row of weapons with ammo and reload bars. Wave 6 is the real Stage 1 boss
  (`Boss_Stage1`: health, both phases at their thresholds, each phase's fan, Forge Charge and Hammer and Sparks with
  BossSignatureRunner's numbers and floor telegraphs, the real 0.35 s hit invulnerability). Tests: 8 new
  (`TPVoxelAndMagazineTests`), 124 pass. Bot run: won in 144 s, every wave, a card each break, Spread/Beam/Launcher
  bought or picked, three towers, 89 reloads (one by hand), `BOSS phase 1`/`phase 2`, two Forge Charges (one into a
  wall, stagger), two Hammer and Sparks, `BOSS END in 29.3 s`. Shortcuts: boss health x10 over real x DamageScale (cards
  stack damage to x2.4, the boss otherwise died before phase 2's signature); the signature clock runs only while the
  player is within 14 m; voxel colours brightened x1.8 (the art is dark for a 2D floor).

### 2026-11-30 (fourth round, Agents list). Owner: "OPEN_TOPICS Agents -> gehe alle an".
- **Stale section numbers:** the 20 `.cs` comments citing "OPEN_TOPICS N.N" now point at `CLOSED_TOPICS §C` where §C holds
  the item (1.7, 2, 3.0b, 3.1) and at the 2026-09-25/28/29 OPEN_TOPICS in git history where it does not (2.2, 2.3, 3.3,
  4.4, the old 3.1 reticle, the arena-objective decisions). Docs: `Slices/16` points at *Du (Owner)* > Play-checks,
  `SKILL_TREE_NODE_GRAPH` §"What this replaces" and `Cards.md` (finding A9, commit a3120f97) name their git-history source.
  Comment-only; compiles.
- **UI theme:** the pause menu was already off the parchment (since OTHER_MENUS 2026-11-03 it is `RunOverlayView`,
  MenuKit); the old `PausePanel` only remains as the tutorial-beat fallback. All twelve remaining callers of
  `ProceduralUIFactory` (Reward, Shop, build browser, upgrade panel, HUD bars, `WaveStatePresenter`, Progression, its
  card shelf, Settings, weapon HUD, weapon menu, main menu) and `MenuKit` now build through `ProceduralUIBuilder`;
  `CreateText` took an optional `font` so views handed a font keep it. Every caller passes its own colour and every font
  was `UIFontResolver.Resolve()`, so nothing looks different (that is the point; the theme colours only reach callers
  that leave the colour out). `ProceduralUIFactory` is now used by the builder alone. Compiles, tests 109/109.
- **Windows build after the audit:** covered by the 0.2.12 build the main session makes at the end of this round.
- **Towers in numbers (instrumented):** `StageFeatureRuntime` counts what the stage's feature did and logs a
  `[Feature] <kind> statusShots= ventPulses= ventShots= craneScrap= powerLineShots=` line when the arena goes
  (Editor and development builds).
- **German at 720p** (`small progression cards god 3`, Profile 2 switched to German and back): HUD, pause menu (all
  four tabs and "Run verlassen?"), reward, shop, build browser, Progression tabs, boss bar and boss state in the wave block
  ("SCHROTTFELDER · BOSS", "Salvage Overseer · Rückgewinnung", 89 %) all German and inside the screen
  (`stage3_pause*`, `stage3_wave3_shop`, `stage3_signature_ScrapGolems`, `stage3_boss_*`). **Fixed:** the ten Unlocks
  (shelf cards, detail, "needs" line) were English only - `UnlockDefinition` got `_titleDe`/`_summaryDe` (filled in the
  asset), `TargetSystem` resolves Waffen/Türme/Karten/Startausrüstung, and four " Alloy" price labels read " Legierung";
  the shop subtitle said "Towers platzierst" (now "Türme"). Status cues at 720p: `status_poison_step`,
  `status_bleed_burst` (the row over the enemy, "×3 folgen" German); no burn jump (no Burn source in that run) and no
  enemy with three statuses at once were seen. Boss names stay English in German ("Salvage Overseer") - by design?
  (noted under Du > Decisions).
- **German fix seen, boss arrival 4-5 in German** (`small progression boss 4`): the shelf reads "Lizenz: Nova-Puls · Waffen"
  with German summaries (`progression_unlocks_moved`); `stage4_boss_intro` (KRYO-GEWÖLBE, Cryo Warden, German line) and
  `stage5_boss_intro` (KERN-NEXUS) fit 1280 x 720. BOSS END stage 4 in 142 s, stage 5 in 52 s (god). Profile 2 restored
  from its backup (English).
- **Towers in numbers.** The autopilot now builds on the free pad nearest the stage's feature (it used to take the pad
  nearest itself, which never stood beside one: all zeros on random layouts). Seen: Magnet crane +6 Scrap (layout 1,
  Stage 3), Reactor vents 30 pulses / 89 boosted shots (layout 3, Stage 2), power lines 91 longer-reach shots (layout 1,
  Stage 5), 202 on layout 3. Frost conduits (layouts 1 and 3, Stage 4) 0 slowed shots and no Forge stage was played
  (Stage 1). Barricade probe: layout 1 Stage 2 lanes West 22.6 → 26.7, North 21.7 → 25.8 (the open lanes walk around
  it); layout 3 Stage 2 the raised socket lay on no open lane (lanes unchanged); layout 3 Stage 4 West 22.7 → 27.8;
  second raises refused `Limit` / `CutsGate` as specified. The barricade shot showed the pause menu, then the weapon
  menu (intermission probes cover it): it is now taken 4 s into the next wave's Combat.
- **Bug fixed: the arena was built twice when a run starts past Stage 1** (Continue, debug stage select). Found by the
  `[Feature]` line coming twice with two instance ids on one root. `WaveManager.InitializeFromSave` rebuilds the arena
  for the saved stage; when that ran before `StageArenaArtPresenter.Awake`, Awake found the new root by name and built a
  whole second arena into it (tiles, walls, sockets, feature). Awake now skips when the root already exists.
- **Boss signatures without god mode** (`steam strong3 tough mortal boss 1`, 266 s, bosses 21-36 s each): every signature
  fired at least once (ContainmentBeam 2, FrostLanes 2, HammerAndSparks 2, CoreSiphon, FlashFreeze, ForgeCharge, JunkRain,
  ScrapGolems); hits on the player from JunkRain and unnamed boss shots (2.4-3.2 each), FrostLanes 3 and FlashFreeze 1
  slows, ForgeCharge hit a wall and staggered, CoreSiphon "ended held" (Core 0.70), FlashFreeze "froze 0 of 0 adds".
  A second pass without `strong` (`class salvager mortal boss 1`, Stages 1-4, bosses 28-118 s): ScrapGolems hit the
  player 3 times (2.4 each, a golem's hit), JunkRain 6, TowerSurge 5 with 10 towers walked to and restarted by Interact,
  FlashFreeze 3 ("froze 0 of 0 adds" every time - no adds alive when it fires; once "the player was inside a vent").
  Still not seen: the tether broken by standing in it, a crate's landing hit, Flash Freeze freezing adds, Echoes, the
  crates' effect on pathing.
- **Bug fixed: the low-health edge never showed.** New mortal probe (the first hit under the floor drops the player to
  22 % for a beat, then the top-up) logged `edge shown for 0.00 s`: `WaveManager` bound `LowHealthVignette` to a
  `CombatHitReceiver` on the player, and `PlayerRoot` has none (its health is `PlayerCombatController`), so the edge
  was bound to null since 2026-11-17. Now bound to `PlayerCombatController`; `class salvager mortal boss 1`: shown 1.58 s,
  `low_health_edge` shows the red edge at 21 %.
- **Endless without god mode** (`endless mortal boss 1`, 418 s): ROUND 2 health/damage x1.25, ROUND 3 x1.50 with one
  extra burst; market round 2 bought Fortify x2 (814 → 319 Scrap; no Overclock - no tower at its top level); the player
  took 24 damage, all from bosses (`playerHit3=16 playerHit5=8`). Waves themselves are skipped by `boss`, so extra bursts
  and enemy damage in a played wave are still unseen.
- **Salvager chain tier at wave start** (`class salvager mortal boss 1`): the CLASS line at the Combat transition says
  `chainTier=0`, the next one (BossCombat, seconds later) `chainTier=1`. So the floor is not there on the first frame of
  combat; it lands within the first seconds (the Factory evaluates after the wave starts). Hoard x1.12 seen after the
  granted 200 Scrap.
- **Core Guard tutorial beat** (`tutorial1`, 182 s, won): six beats; beat 6 is "Guard the Core" in wave 2's Combat
  (`tutorial_beat_6`, English, fits the panel). The Weapon Loadout beat did not show (the autopilot's loadout probe opens
  the panel first, which completes that step) and no Core Repair beat came up in the run.
- **Main menu rows** (`pad 1`, new `main_menu` shot and `MENU rows:` line in `pad` and capture runs): the Tutorial row
  ("a guided first run") and New Run's green chip "New class: Custodian, Catalyst" are on screen; rows NewRun, Tutorial,
  Endless, Coop, MetaProgression, Records, Settings, Profile, Quit. The footer still shows keyboard keys at that moment
  (the virtual pad had sent nothing yet), so the menu's gamepad glyphs stay with the owner.
- **Team cards in local play** (`coop3 god 3`): not settled. The run reached only wave 2 of Stage 3 in 420 s (enemies
  x2.30 for three players, every player on one Rapid); P2 took Field Dressing, P3 Salvage Protocol, Cheer was offered
  once; no `[Net] team` line, so no team effect fired. P3 stood at (-3.2, 8.1) from the first intermission to the end
  (P2 moved) - a guest stuck there (noted under Agents). No SUMMARY line at the cap this time.
- **Team cards online** (Editor host, 0.2.11 player-build client with `-netgrant` of Swap Step, Guardian Angel, Relay Ammo,
  Phoenix Link, Field Medic, Quick Hands, Rally; `online god 2`, 200 s): all seven `test grant ...: held`, the client also
  took Field Medic; the host got `team totals from client 1: TeamReviveSpeed=0.25 TeamRally=0.2 TeamQuickHands=3
  TeamRelayAmmo=0.15 TeamSwapStep=1 TeamGuardianAngel=0.5 TeamPhoenixLink=0.5 ...`; the client fell in every wave and
  `stands up after wave 1..5`; the host logged `team Heal 0.5` three times; mismatches=0 throughout, Stage 2 waves 1-6.
  No line proves Swap Step, Relay Ammo, Rally or Quick Hands acting (they log nothing of their own). The first attempt
  (`online3 mortal boss 2`, two clients) failed: both clients "Failed to connect to server" while the host listened on
  UDP 7777 - most likely the Editor lost focus to the two client windows and stopped ticking; the second attempt with one
  client connected at once.
- **Online Stage 2-5 bosses on a client** (`online boss 2`, one 0.2.11 client): the client followed every boss fight
  (BossCombat on stages 2-5, run Completed), 52 follower lines all `mismatches=0`. Host log: bosses `hit Profile 2
  (online)` 3 times, `CoreSiphon hit Profile 2 (online)`, `FlashFreeze slowed Profile 2 (online)`, `ScrapGolems aims at
  Profile 2 (online)`; also `CoreSiphon ended broken` twice and the Stage 5 echoes (`HammerAndSparks (echo)`,
  `ContainmentBeam (echo)`) - the first sight of both (host in god mode). The client "stands up after the boss" twice.
  `-netgrant` in a boss run never sends team totals (`none`): the grant lands, but no wave is played. Not seen: a Mortar
  shell on a client and the kill-credit sound (the autopilot builds Ballistas).
- **Online rejoin into a later Endless round** (`online endless boss 1`, rejoin scenario, clean rerun): a stranger was
  refused (`refused: run in progress`); the friend closed the game at Stage 5 of round 1 and started again while the host
  was in round 2 (`ROUND 2 ... t=257`): `the host lets this player back into its run`, `rejoining the run with this
  player's save of it`, `catching up with the host's stage 1 from 5`, then Stage 1-2 bosses of round 2 followed with the
  host's layouts and `mismatches=0` on all 14 follower lines.
- **Status damage share, Stage 4-5** (`cards god 4`, new SUMMARY `ledger[...]`): "Status effects and chains" 5 % of all
  damage (Scorcher 21 + 1 %, SMG 16 %, Beam 19 %, drones 5 %, nine towers 33 %); the boss fights are inside that total (not
  split out). First burn jump seen: `status_burn_jump` (the orange arc from a burning enemy to the next, Stage 4).
- **Towers and weapon menu shots:** `stage4_wave3_browser` (1080p-wide): floor veil on Stage 4, slot-trait badges on empty
  pads (Cramped -15 % cost, Overclocked +10 % rate, Elevated +25 % range). Found: the "Equipped Spread Weapon" notice is
  drawn over the upgrade card's Range and Shots rows (noted under Agents). Still the upgrade card, never the build card.
- **UI theme move, looked at:** after the `ProceduralUIBuilder` move the pause menu (`stage3_pause*`), shop
  (`stage3_wave3_shop`), Progression tabs, HUD, weapon menu (`stage4_barricade`), tower upgrade card and main menu
  (`main_menu`) look as before in this round's shots. Item closed.
- **Damage split with towers:** `layout1 god 2` towers 1221 of 3596 (34 %), `layout1 god 4` 1695 (30 %), `layout3 god 4`
  2274 (33 %), with 4-5 towers built by the end of each run.
- **Tests:** 109/109 after the code changes; once 108/109 right after a Vanguard autopilot run -
  `ReplacePreview_CountsTheSetTheOfferedWeaponWouldComplete` read the Vanguard's `CharacterEffects` focus bonus left over
  from Play Mode (no domain reload on Play exit); 109/109 again after a reload (noted under Agents).
- **Autopilot changes this round** (`DebugAutopilot.cs`): towers go on the free pad nearest the stage's feature; the
  barricade shot waits for the next Combat (+4 s); the mortal low-health probe (`low_health_edge`, shown-seconds line);
  `main_menu` shot and `MENU rows:` line in `pad` and capture runs; `ledger[...]` in SUMMARY. Runtime: `[Feature]` line
  per stage (Editor/development builds).
- **Not reached this round:** Run screens (more than six stat cards, four perk columns, the first win's ending then the
  summary, gamepad glyphs), a Mortar on a client, FIRST FIND and Hoarder's Edge, Overclock, three statuses on one enemy,
  a three-player online wave run. All stay on the Agents list with what was learned.
- **Own mistake, recorded (twice):** a compile hit a playing run - once by my Ctrl+R while `layout3 god 2` still played,
  once because the Editor recompiles by itself in Play Mode when it regains focus after a `.cs` edit (the first
  `online endless boss 1` rejoin run). Both ended in NullReferenceExceptions from the domain reload
  (`BarricadeSockets.cs:158`, `WeaponHudPresenter.cs:185`) and German decimal commas in later lines. Not game bugs; those
  runs' numbers are void. Lesson for agents: no `.cs` edit at all while a run plays (the focus keeper triggers the reload).

### 2026-11-30 (third round, 0.2.12). Owner: borderless still dark (screenshots: borderless dark, frameless bright);
four shelf columns "ja"; a 3D demo in its own subfolder; "OPEN_TOPICS Agents: gehe alle an". Grilled: borderless =
frameless full-monitor window; 3D demo = playable Stage 1 slice with sprites as billboards; order fixes, demo, agents.
- **Borderless:** `WindowModeController` mode 1 is now a frameless window at the monitor's size (held to 21:9), the
  same SDR path as Frameless Window; the third HDR fix (paper white) stays for Exclusive Fullscreen. Not seen in a build.
- **Shelf:** four columns (`ProgressionShelfLayout.Columns`); `small progression 1` shows the card lines readable at
  1280 x 720. Tests 105/105.

### 2026-11-30 (second round, 0.2.11). Owner: backlog and OPEN_TOPICS restructure, graphify, Progression as a map,
Unlocks/Upgrades concept, Ascension overlap, dark borderless HDR, nameable profiles, New Run premise page, Weapon Sets,
credits with AI info and a credits scene after the last boss, quit-screen mockups, a real opening sound, 3D evaluation;
"Alles als 0.2.11". Grilled in three rounds (all built; quit screen variant C chosen from three mockups).
- **Docs:** OPEN_TOPICS split into OPEN (Du / Agents / Wartet auf) and this file; CLAUDE.md updated. Graphify graph
  updated (9545 nodes). `Specs/DIY/3D_EVALUATION_2026-11-30.md` (suggestion: stay 2D). `Specs/DIY/QUIT_SCREEN_2026-11-30.md`.
- **Progression:** tabs Unlocks · Upgrades · Map · Ascension · Quests. The Map draws all four branches at full strength on
  one pannable/zoomable field (`ProgressionMapView`, `SkillTreeGraphPresenter`, `SkillTreeGraphLayout.CentreGap`),
  stick moves across branches, LB/RB jump regions then tabs, mouse drag/wheel/hover/click. Unlocks and Upgrades are a
  card shelf of runtime card faces (`ProgressionCardShelf`, `ProgressionShelfLayout`, `CardFacePresentation.BuildUnlock /
  BuildUpgrade`, badges Owned/Locked; rarity: unlocks by cost, upgrades by rank). Autopilot `progression` rewritten
  for it (new shots `progression_map*`, `_unlocks_moved`, `_upgrades_*`). Data fix on the way: three unlock summaries
  with an unquoted ": " were empty in `MetaProgressionDefinition_Default.asset`. Seen at 1920 x 1080 and 1280 x 720.
- **Ascension overlap:** the long explanation was the row label and so the 28 pt details title; now a short label and the
  text in the body.
- **HDR (third try):** URP draws the whole HDR frame, overlay canvases too, at the tonemapper's paper white, while the
  Brightness exposure reached only the camera. In HDR Brightness now scales the paper white (`DisplayOutput`). Not seen
  (needs an HDR display). An exploration suggested switching HDR output off instead; rejected, because the 2026-11-18
  complaint was with SDR output.
- **Profiles:** `OnScreenKeyboard` (letters, Ä Ö Ü, digits, Shift/Space/Delete/OK) drawn by `MainMenuCardsView`; a fresh
  profile asks for its name on Use, the very first start opens Profiles with the name field (never in an autopilot
  session); Steam's keyboard is no longer used for names. Tests `OnScreenKeyboardTests`.
- **New Run premise page:** its own layout (`Layout.Premise`): the three sentences as prose, no bullets, footer only
  Continue/Back.
- **Weapon Sets:** only weapons `StartWeaponOptions.IsAvailable` allows; rebuilt on every opening.
- **Opening sound:** the procedural 110 Hz tone is gone; Audio 32 rewritten as a 2.5 s logo sting (same file name).
- **Credits:** AI disclosure (the Steam text) and a third-party line in `StoryData_Default`; full notices with the MIT
  text of Steamworks.NET in `StreamingAssets/Legal/ThirdPartyNotices.txt`. `CreditsRoll` after every won run (after the
  first win's ending card), credits loop, the run's moments (`RunMoments`: 25 s into each stage, 12 s into each boss)
  plus six shipped slides, hold A/Enter 1 s to skip; the summary waits (`StoryDirector.CreditsHolding`). Seen in
  `strong5 boss 5` (first shot showed the card reward in the boss-kill moment, so that moment moved into the fight; the
  Core's last line was drawn over the roll, now hidden while it plays).
- **Quit screen (variant C):** `QuitScreen` on Quit, window X, Alt+F4 (`Application.wantsToQuit`): save first, then
  the lights go out, the Core glimmers, "Saved. Safe to close."; failed save holds it; 8 s hard timeout. Preview tool
  `QuitScreenRequest.txt`. Seen in the Editor preview only.
- Tests 105/105. Build 0.2.11, depot `Builds/Steam/heartforge_0.2.11_depot_5420921.zip`.

### 2026-11-30 (repo audit, all six findings fixed). Owner: `/ponytail-audit`, then "fix all findings".
Built: `JsonFileSaveStore.TryLoad` reads `.bak` even when the main file is gone (a failed `File.Replace`
left only the backup, and the profile reset), and keeps an unreadable file as `.broken` before the caller
writes defaults. `profile.json` goes through the same store (tmp + Replace, `.bak` fallback). Online: the
Steam socket accepts only members of the host's lobby (`SteamPlatform.IsLobbyMember`), `NetRoster.Approve`
refuses a fourth player ("session full"), `NetAvatar.TeamEffectRpc` checks the sender. Removed nine unused
packages (2D Animation, Aseprite, PSD Importer, SpriteShape, Tilemap + Extras, AI Inference, Timeline,
Visual Scripting). New `SaveSafetyTests` (level 70 = 161 SP, v2 migration pays once, `.bak` recovery,
`.broken` copy). Compiles; 89 Edit Mode tests pass. **Not yet proven:** the lobby check over real Steam
(a friend joining must still get in - watch for `[Net] refused ... not in the lobby`), and a player build
without the removed packages.
Second audit round, same day: `ProfileSelection.DeleteProfile` now deletes `*.json*` (the `.bak` left
behind would have brought a deleted profile back through the new fallback); a failed Endless-market
Reforge and the shop/tower fallback refunds go through `AddFlat` (they were scaled by Scrap-gain bonuses);
the unused `JsonFileSaveStore.Delete` is gone. 89 tests pass.

### 2026-11-23 (third round). Owner: playtest of 0.2.0 on Steam (12 points), COOP_CARDS and COOP_ONLINE
to implement, a spec for co-op-only cards, Steam Cloud, the store art, the Leaderboards/HDR ticks. Grilled:
online step 1 hidden (Netcode for GameObjects from Unity's registry), the nine team cards built and 24
more specced, the dark picture is borderless fullscreen with Windows HDR on, the pad delay everywhere;
lobby mockup A, team health off the map, Steamworks saved not published, 0.2.1 built at the end. Built:
`CoopRewardRows`, guest `CardService` hands, nine `Card_Team*` cards, `CoopTeamStrip`, head bars,
`PointerGate`, `WindowsSdrWhite`, the playtest fixes above. Steamworks: Cloud rows corrected
(Kratossos -> DefaultCompany), features ticked, art and icons uploaded (saved). 83 Edit Mode tests pass;
`coopmenu3`, `coop3` and `tutorial1` played by the autopilot (`COOP CARD` lines for every guest pick; the
tutorial's beats in their phases); online step 1 connected Editor and player; 0.2.1 built and packed.

### 2026-11-23 (second round). Owner: co-op menus (local and online) into 0.2.0, Steamworks Remote
Play Together / Cloud / installer, a co-op cards spec, the Heat achievements, OPEN_TOPICS with its
recommendations; every prompt from now on starts with a grilling round (memory `grill-first`). Grilled
in four rounds: co-op ships early with Remote Play Together, netcode as a spec; Heat I-X for every
class; co-op allows Heat (lowest ladder, the win counts for all) and Endless (own board); Continue with
saved seats; any pads plus one keyboard. Built: `CoopLobby` and the `Coop` route, co-op seats in the run
save, `ShowRemotePlayInvite` and the co-op Endless board in `SteamPlatform`, Heat I-X (`HighestHeatWon`,
`HeatId`, emblem icons), German relics / wave plates / ended-by, analytics and the exe icon in
`PlayerBuildTool`, the watermark, store art. Autopilot `coopmenuN` (the real lobby on virtual pads).
Steamworks (saved, not published): Cloud rows, Visual C++ 2022, co-op + Remote Play Together, 15
achievements. Build 0.2.0 rebuilt and packed. 83 Edit Mode tests pass.

### 2026-11-23. Owner: implement HEAT_LEVELS, STATUS_BALANCE, ENDLESS_SCRAP and MULTIPLAYER with all
recommendations, then make the build 0.2.0. Asked back once, when co-op's size came up (the spec
itself says weeks): the whole spec over several rounds, hidden until complete. Built: hit-scaled
statuses and their effects (`StatusEffectData`, `StatusEffectRuntime`, `CombatHitReceiver`, a frozen
crit roll in `PlayerCombatController`/`DamageContext`), the round market (`EndlessMarket`,
`EndlessMarketPresenter`, Reforge in `CardService`, the XP bank in `WaveManager`), Heat (`HeatRules`, the
ladder in `MetaProgressionSaveData`, the New Run chip, HUD, summary, Records, the dials in their
places). Autopilot: `heatN`, the market in `endless`. Runs on Profile 2: `heat10 boss 1`,
`endless boss 1`, `cards 1`. Build 0.2.0 (`Builds/Windows`, 278.6 MB). Then co-op steps 1-2 behind no
menu entry: `CoopSession`, `CoopPlayers`, `CoopDirector`, `CoopRules`, guests in `PlayerCombatController`
/ `PlayerController` / `HeartforgeInputReader`, P1 named explicitly in every "the player" lookup,
nearest-player targeting, the scaled layout, down and revive, no friendly fire; autopilot `coopN`
(`coop3 god 1`, `coop3 mortal boss 1`). 83 Edit Mode tests pass (12 new).

### 2026-11-22 (second round). Owner: implement TOWERS_AND_MAP and LOGO_INTRO as they are with
recommendations for their open points, a 16-point playtest list, four concepts (asked back: specs
first) and whether BOSS_ATTACKS / OTHER_MENUS are built (they are). Asked back once: boss health x5 from
Stage 2, slot count never shrinks, the Scrap card at +3 % per 100 (Rare), concepts as specs. Built: the
whole towers-and-map rework (`ArenaLayoutVariant`, `LaneGraph`, `ArenaLayoutRuntime`, the presenter's
`.Layout.cs`, `BarricadeSockets`, `StageFeatureRuntime`, lanes in `EnemyRuntimeController`, the gate
plan in `WaveManager`/`WaveSpawnPlacement`/HUD, pads in `TowerService`, `Tools/build_arena_layouts.py`
with fifteen layouts), the logo intro (`MainMenuLogoIntro`), and every playtest point (see Closed).
Found on the way: the stage's fixed player spots lay outside a slanted wall on Stage 4's Ice Gallery,
so the player could not reach the boss - the player now starts beside the Core on a layout; the lanes
drew as cyan bands (LineRenderer under the 2D renderer) - now quads; the release notes outgrew the
panel - they scroll by lines; the logo intro never showed (read the title's visibility before it was
set, and let one long loading frame run it out) - now decided in `Start` with a capped frame step.
Stage 4 and 5 bosses end on layout 2 (174 s, 188 s, god mode, one SMG). Written: HEAT_LEVELS, STATUS_BALANCE, ENDLESS_SCRAP, MULTIPLAYER, each
with a mockup; art prompts 138-148. Autopilot: `layoutN` with a barricade probe. Runs on Profile 2:
`steam layout1 lose 1`, `steam layout2 lose 1`, `steam layout3 lose 1`, `steam layout2 boss 1`,
`steam layout2 boss 4`. 71 Edit Mode tests pass (5 new).

### 2026-11-22. Owner: "continue" with Q13-Q23; asked back once, answer "all as recommended". Built:
orbit per slot with set glow, enemy bolts 1.5x, the run-end "New this run" row (`RunNews`,
`AchievementNames` and its generator), profile renaming (Steam keyboard on a gamepad), What's new
(`ReleaseNotes`, `StreamingAssets/ReleaseNotes.json`), screen hints (`ScreenHints`, `InputHold` - one
gate in the input reader holds Confirm/Cancel/Pause while a card shows), Brightness and HDR output
(`DisplayOutput`). Written: the reworked TOWERS_AND_MAP spec and the LOGO_INTRO spec with mockups.
Autopilot: variant `hints` (cards on, nine sample news entries with `lose`), a What's new step in the
menu script. Runs on Profile 2: `hints records 1`, `steam hints loadout lose 1`, `hints lose 1`,
`records 1`. 68 Edit Mode tests pass (2 new). The voice profile for player texts is still a template
(no samples of the owner's writing), so the release notes went through `anti-ai` only.

### 2026-11-18 (Endless). Owner: build the Endless spec with every recommendation, Q44 at 5 %, and a
second round of playtest points (Q1-Q12 answered, Q13-Q23 asked back). Built: Endless end to end
(`ENDLESS_RUN_2026-11-17.md` section 7) with the Steam leaderboard, the Records tab and five
achievements whose pictures came from OmniRoute's image model; bolts on the player at 5 %. Found on
the way: the menu row pointed at route 9 instead of 8, and `RunHistorySaveData.Clone` - which the
save manager runs on every save - dropped the Endless list, so no Endless run was ever written; both
fixed, the second with a test (66 Edit Mode tests pass). Autopilot variant `endless`; one run played
22 rounds in god mode (XP and boss times in the spec's section 6).

### 2026-11-17/18. Owner: a 27-point playtest list, grilled in 53 questions, then "genau so
implementieren". Built: every bug (tutorial end, Build-a-Tower timing, Press Start, class click,
relic order, weapon swap before the next stage, boss spawn at the far gate) plus a frozen start
gate after Stage 1's boss found on the way; every small feature (XP bar, low-health edge, ultrawide,
tower card cost, orbiting weapons, hit-stop and feel, bursts, turning towers, story timing, I-key
view, Sets tab, shields, shot hitboxes, 10 starting Scrap); the additive damage pool, card values x1.5,
rarity by stage. 61 Edit Mode tests. Two specs with mockups for the owner: Endless Run, towers and
map. New autopilot variants `wide`, `legacyhit`; `[Overlay]`, `LOADOUT HOLD`, `REWARD left`,
`[Waves] burst` and `NEWRUN sets` lines. Decisions back to the owner: 1.10, 1.11.

### 2026-11-16. Owner: OmniRoute first for subtasks (memory), test the boss attacks without god mode,
take over Steamworks in the open Chrome, build every STATUS_EFFECTS recommendation. Built: Bleed,
Burn jump, Poison growth, `StatusRowView`, Serrated Rounds, 8 Edit Mode tests (51 pass); autopilot
`mortal` (no god mode, top-ups, tower-restart probe) and status-rule shots in `cards`; god mode is now
set explicitly at every autopilot start. Steamworks: packages, install folder, depot, cloud path,
achievement and store texts renamed (saved, unpublished - 1.5); a Windows lock on the cloud row
declined. OmniRoute: the German texts and a review (3 of 4 findings real, fixed).

### 2026-11-11/12. Owner: Valve's name-change form text, the missing entries on Steamworks'
installer page and how to rename on Steam, a spec for Burn/Poison/Bleed, every recommendation of
BOSS_ATTACKS and OTHER_MENUS, OmniRoute "fully connected" (asked back: repair the free providers and
start the account logins). Built: `BossSignatureRunner`, `BossArenaMarks`, `BossSignatureMath` (+5
tests), signature fields on `BossPhaseData`, tower offline state, `InteractPriority.TowerRestart`,
`ApplyStatusEffect` on the player and on hit receivers, a damage-taken multiplier, the "Echo ·"
label; autopilot: a `BOSS SIGNATURE` shot per attack, the `tough` variant, boss health in the STALL
check. Found on the way: a teardown exception in `RunOverlayView`. Written:
`Specs/DIY/STATUS_EFFECTS_2026-11-12.md` with three mockups. 43 Edit Mode tests pass.

### 2026-11-09. Owner: rename the whole project to Heartforge, including Steam; install OmniRoute for
this project only. Done: 1,820 occurrences in 461 files and 7 file moves (GUIDs unchanged), the
save folder copied, a stand-in logo, the store images rebuilt, build 0.1.4 and its depot zip. The
trailer re-recording stalled behind another window and was stopped. `steam records 1` on Profile 2 (logo, quit dialog, credits; the Editor writes the new save
folder, profile 3 again after it); 38 Edit Mode tests pass. Steam itself needs the owner (1.5).

### 2026-11-04. Owner: rename the terms (Vigil, Temper), mockups and build for OTHER_MENUS (all
recommendations), an "ask when unclear" rule in CLAUDE.md, and two new attack designs per boss phase
to approve (asked back: new mechanics, not a new look). Built: `RunOverlayView`; `StatLine` with
value, bonus and icon; `CardFacePresentation.BuildRelic`; the Settings screen bindable at runtime;
`MenuKit.RouteFrame`; the autopilot's pause probe photographs Settings and the leave dialog, and a
new `lose` variant ends a run at wave 2. Found on the way: Confirm on the pause menu also ended the
intermission (fixed in `WaveManager`), notifications and the Core's voice drew over the new screens
(they wait now), the relic card was crossed by the notification strip (waits too), the run summary
listed a weapon's copies twice, and Continue said "wave 7 of 6" for a run saved on the boss reward.
Proposal: `BOSS_ATTACKS_2026-11-04` (1.6). Runs on Profile 2, profile 3 again after each:
`steam god 1` (×3), `steam lose 1`, `steam boss 5`, `steam boss 4`, `steam records 1`; 38 Edit Mode
tests pass.

### 2026-10-27 - 2026-11-03. Main menu P1-1 … P6-1 built (`MainMenuCanvasPresenter` rewritten,
`MainMenuCardsView`, `RecordsDashboardView`, `MenuKit`; Settings presenter and controller rewritten
with `SettingsText` for German; `AscensionRankBadgePresenter` and `MainMenuGlyphHintBar` deleted; the
flow reordered to Progression, Records, Settings, Profile, Quit). Boss arrival scene
(`BossIntroDirector`; the boss's fade-in now completes at the landing, `BossRuntimeController`
`MaterialiseVisibleShare`). Proposals: game terms (1.10) and the remaining menus (1.6). Captures on
Profile 2, the active profile 3 again after each: `steam records 1`, `small records 1` with Profile 2
in German and back, `steam boss 2`, `steam god 1`, `steam boss 1`, `steam boss 3`. Found on the way:
"Profil löschen: 2" and a "NIEDERLAGE" chip too wide in German, the weapon cards' name running into
the damage figure, the Continue time showing 0:00 for a run that has none, and the boss nearly
invisible while the camera showed it (its fade ran over the whole window).

### 2026-10-25/26. Towers and map (P1-1 … P5-1) and the weapon menu (P1-1 … P5-1) built. New:
`TowerMapPresenter`, `TowerUpgradePanel`, `WorldRing` (cut out of `VitalsRingPresenter`),
`WorldBadge`, `WeaponMenuView`, `WeaponStatSheet` with `PlayerCombatController.DescribeSlot` /
`DescribePendingWeapon` (the damage chain is one method now, shared by the shot, the drone and the
menu); 36 Edit Mode tests pass (5 new). Captures on Profile 2, the active profile restored to 3 after
each: `steam loadout 1` and `2` (several, English 1080p), `small loadout 2` with Profile 2 switched to
German and back. Found on the way: UI children named alike collapse in `ProceduralUIFactory` (the
first menu showed one text), trait badges overlapping on Stage 2 (they now step up), a three-digit
DPS covering its label, the Vanguard's extra copy missing from the set block. Also: the
fresh-install check (closed items; its analytics finding is 1.7), the Steam answers (1.8), proposals for a new name (1.5)
and the main menu (1.6), the plugins (closed items). Build **0.1.3** made for the check, not uploaded.

### 2026-10-21/22. Combat HUD (P1-1 … P5-1) and Progression screen (P1-1 … P5-1) built, both on the
owner's "all recommended". New: `CombatHudPresenter`, `VitalsRingPresenter`, `HudPayoutFeed`,
`HudLayoutTool` (`HudLayoutRequest.txt`), `GameCulture`, `ProgressionDetail` / `SkillEffectText`; 31
Edit Mode tests pass (8 new). Captures: `steam core 1` twice, `steam progression 1` twice,
`small core 1` and `small progression 1`, all on Profile 2, the active profile restored to 3 after each. Found and fixed on the
way: the Core bar stuck white (the hit flash restarted while the bar drained, also in
`HudHealthBars`), the wave banner and the wave block on top of each other, "EINGABE" as a key name,
the Progression description half a column below its title. Written: `TOWERS_AND_MAP` (1.5) and
`WEAPON_MENU` (1.6) proposals with mockups over real frames. The `progression` autopilot now buys
the top Unlocks row.

### 2026-10-19. 38 of 40 achievement pictures delivered and built into the 256 px icons (not uploaded
yet). `ACH_CLEAR_VANGUARD`'s prompt was refused as third-party content (a helmeted rifleman with an
amber visor) - reworded to a banner on a barricade; `ACH_FAST_CLEAR`'s picture shows the wrong subject
and is marked `redo` by its SHA-1, so the draft stays until a new file replaces it. Art inventory: 118
images, 114 referenced, the 4 others are `be_` backups. Reward/Shop readability proposal written (1.5).

### 2026-10-18. God mode gated to Editor and development builds (release build checked at the binary
level); build 0.1.2 made, started, zipped; the 0.1.0/0.1.1 zips deleted (owner's go-ahead). The 40
achievement icons got a prompt file each, with subjects in `Tools/achievements.json` and
`Tools/build_achievement_prompts.py` to regenerate them; the icon script now prefers delivered pictures.
Found: the key art and game icon (Assets 114-116) were delivered on 2026-10-16 but nothing uses them yet
- register updated, see section 2.

### 2026-10-13 (night). Steam achievements built and set up: Steamworks.NET 2025.164.1 in the
manifest; `AchievementLedger` (state rules, recorded in the meta save), `AchievementTracker` (in-run
moments, deferred a frame so no other save write drops them), `SteamPlatform` (player only, never the
Editor; retries names Steam does not know yet). Tested: the Editor runs earned 19 on Profile 2,
including `ACH_SCRAP_HOARD`, `ACH_CLEAR_VANGUARD`, `ACH_FULL_ARSENAL` and `ACH_STATUS_TRIO` live; the
player started Steam and handed over the list, which Steam does not know until it is published. All
40 entered in Steamworks from `Tools/achievements.json` with draft icons (`Tools/build_achievement_icons.py`)
and read back; store features Steam Cloud + achievements ticked; cloud developer-only off. Build
**0.1.1** (0.1.0 was already live without it) built, checked in the player ("Version 0.1.1"),
uploaded through Web-Uploads and committed as BuildID 25912619, not live.

### 2026-10-13 (evening). Build **0.1.0**: the version now shows in the main menu under the profile
badge ("Version 0.1.0", `Application.version`), and `BuildRequest.txt` takes `windows <version>`.
Built, and the label checked in the player itself on Profile 2 (profile restored to 3). Zip for the
web upload in `Builds/Steam/`. The upload itself still waits for the app-admin publish (1.4).

### 2026-10-13 (later). With the owner's go-ahead, applied the review in Steamworks (signed-in
window, every page re-read after saving): release date 20 Jan 2027 and the rest listed at the top
of `Docs/Steam/STEAMWORKS_GUIDE.md` (v1.2). Found on the way: the English "About This Game" had been
pasted into the visual editor and would have shown literal `[h2]` tags — replaced with clean BBCode.
German store texts written from the game's own German terms (Kern, Werk, Erbauer, Schrott, Fabrik,
Stage). Content survey answered from the code (no blood, all audio 2D, no text input, Xbox glyphs)
and published. Publishing the app-admin changes was blocked by the agent's own production-change
rule, which also blocks the build upload — 1.4. Build zip prepared in `Builds/Steam/`.

### 2026-10-13. Reviewed the live Steamworks pages (App 5420920, store item 1372998) in a separate
browser window the owner signed into; read only, window and profile deleted afterwards. Fourteen
findings — wrong full-audio language flags, Early Access genre unticked, achievements feature
ticked with none built, empty descriptions and support info, controller questionnaire, content
survey still a draft, library header and client icons missing, launch option, German depot
language, no build, no price — are listed with their fixes at the top of
`Docs/Steam/STEAMWORKS_GUIDE.md` (v1.1). App and shortcut icons added to `Docs/Steam/store_art/`.

### 2026-10-12 (later). Window modes (Frameless Window added, Windowed fitted to the screen),
verified in the first Windows player build on Profile 2 (the build's own profile switch restored
to 3 afterwards). The Steamworks pages could not be opened — sign-in required — so the upload is a
step-by-step guide plus draft store art and a build tool.

### 2026-10-12. Built the Core-protection decisions (P1-1, P2-1, P3-1, P4-1) and verified them with
the new autopilot variant `core N` on Profile 2: four runs with and without god mode, a `CORE` line
per wave state and a screenshot of every first. Two existing bugs found on the way (the settings
clone, the wrapping banner). The owner asked to use a newly installed "ECC" library; none was
found on this machine (not under `~/.claude/plugins`, `~/.claude/skills`, the project's `.claude/`
or `~/.codex`), so the work used the usual tools.

### 2026-10-07 (third session). Wired Assets 110–113 and the new Asset 14, regrouped the art
register, logged the weapon-rarity roll, implemented every v2.3 suggestion (Sections 1.1, 2.2, 3.1,
4 and 5), wrote the Core-protection concept and the Steam page, and cleaned the repo
(`Heartforge.slnx` and `VirtualPadRequest.txt` untracked, the umlaut sweep, the validator's panel
list). Verified on Profile 2 with new autopilot variants: `rollcheck` (Edit Mode distribution),
`spendtest` (the campaign's between-run spending), `steam N` (Game view at 1920 × 1080, debug
overlays hidden, `steam_*` combat shots) and `trailer N` (30 fps JPEG clips of combat and every boss
under `Temp/Trailer/`). Capture sessions run without the 420 s cap.

Worth knowing:
- **A second Unity project is open on this machine** (`sudoku_rouge_like`). Scripts that focus
  "the Unity window" must match the title `Heartforge*`, or a refresh lands in the other Editor.
- **`ScreenCapture` captures the Game view's render size**, not the window: setting the view to a
  fixed 1920 × 1080 is what makes the captures Steam-sized, and it is restored when Play ends.

### 2026-09-30 → 10-01 (second session). Built the five classes with their trees and ten class
cards, the story, Assets 108/109, the 1.3 deletions, all six Section 5 decisions, all five Section
3 items, the four Section 2.1 UI files, and the open Section 4 probes; rewrote this file (v2.3).
New autopilot variants `class`, `campaign`, `tutorial`, `records` and `stop`.

Three things went wrong and are worth knowing:
- **One god run played on the owner's Profile 3** (2026-09-30, `boss1`). Profile 3 was rebuilt by
  hand; two values are estimates (Scorcher kills 25, playtime ≈ 584 s). Both saves are in
  `%USERPROFILE%/AppData/LocalLow/DefaultCompany/Heartforge/Backups_2026-09-30/`. The autopilot now
  always switches to Profile 2 and restores the owner's profile when Play ends.
- **`Time.timeScale` outlives Play Mode in the Editor.** Every session now starts unfrozen.
- **The fifth real campaign run wedged** in front of a Relay Warden in a corner (the autopilot's
  wall push). Fixed.

### 2026-10-20. Achievement icons: the last two pictures delivered, all 40 pairs uploaded to
Steamworks and verified in the publish diff (publishing is the owner's). Reward/Shop readability
built with all recommendations: `CardEffectDescriber` returns structured lines (text unchanged,
proven by a test against a frozen copy for every card asset in both languages), `CardFaceModel` /
`CardFacePresentation` / `CardFaceView` and the `CardFace` prefab, `CardScreenLayoutTool` wrote both
canvases, Rare/Legendary frame stand-ins and two cue assets, 12 Edit Mode tests. New agent hooks:
`TestRequest.txt` runs the Edit Mode tests, `CardLayoutRequest.txt` re-applies the card layout, the
autopilot variant `small` plays at 1280 x 720. Reviews written for the combat HUD (1.5) and the
Progression screen (1.6).

---

## C · Snapshot of the old sections 1-5 (2026-11-30)

Verbatim copy of the old sections 1 · Decide, 2 · Art and audio, 3 · Agreed work still open, 4 · Verification
debt and 5 · Unplayed, as they stood before the split. Headings are one level lower than in the old file.
Items marked Done here are closed; the open parts are listed in `Docs/OPEN_TOPICS.md`.

### 1 · Decide

#### 1.1 Balance still waiting for a human — **Decide when you have played**

- **Boss health from Stage 3 on.** Bosses die in 6–9 s with a collected build (5.0–8.0 s for Stages
  3–5 in the two 2026-10-07 god runs, six weapons each). (a) ×2 health for Stages 3–5. (b) Scale with filled weapon slots.
- **Stage 1 for a new player.** The autopilot never beat the Stage 1 boss without god mode. (a) Wait
  for your first run. (b) Soften waves 4–7 and the boss now.
**Suggestion:** both wait for one human full run; note the boss times you see.

#### 1.2 Class trees are a first pass — **Decide**

Each class tree is the Vanguard's tree with one class keystone inserted; the concept's bigger nodes
(a fifth tower slot, reroll interest, "Shock arcs to poisoned enemies first") are not built.
(a) Play the classes first and decide per class what its tree is missing. (b) Build the three now.
**Suggestion:** (a).

#### 1.3 Files to delete — **Done 2026-11-23** (all four, on your go; see the closed list)

- **`Docs/AI/` agent scaffold, 36 files:** `agents/`, `prompts/`, `Registry/`, `workflows/`,
  `MASTER_PROMPT.md`, `BOOTSTRAP.md`, `SESSION_START.md`, `system.md`, `rules.md`, `context.md`,
  `CREATE_SPEC_PROMPT`, `README.md`, `03_PROJECT_RULES.md`, `04_CODING_GUIDELINES.md`,
  `05_AI_AGENT_GUIDE.md.md`, `AGENT_ROLE_SELECTION.md`, `AGENT_WORKFLOW.md`. They describe a
  ten-agent setup from August (last touched 2026-09-16) that `CLAUDE.md` has replaced. The two asset
  registers, `ART_PIPELINE_AUTOMATION.md` and `Reward_Screen.md` stay.
- **`.continue/`** (Continue extension config, last touched 2026-08-02) and the untracked
  `.ollama/` folder, if you no longer use them.
- **`Profile_01`**, the old test profile (last written 2026-09-29).
**Suggestion:** delete the scaffold; your call on the other two.

#### 1.5 Heartforge on Steam: publish, art, launch option — **Do** (only you)

**Done 2026-11-16 (agent, in the owner's Steamworks session):** Valve renamed the app (store Basic
Info and Steamworks name) on request; the three packages are **Heartforge**, **Heartforge for Beta
Testing**, **Heartforge Developer Comp** (saved, live); install folder `Heartforge`, depot 5420921
`Heartforge Content`, Steam Cloud path `DefaultCompany/Heartforge` (the row was set to
[Cross-Platform] after Steam asked to lock it to Windows for good; the pending diff still lists
Windows - check the row before publishing), achievement `ACH_BOSS_5` named
**Heartforge** (its German name falls back to the English one), and the short description and
"Why Early Access" in English and German say Heartforge - all **saved, not published**.
Still yours, in this order:

1. **Publish** the Steamworks settings (Publish tab; the diff lists `common`, `config`, `depots`,
   `ufs`, `stats`) and the store page (store Publish tab). The launch option still points at
   `Corebound.exe` on purpose, so publishing is safe for the builds already on Steam.
2. **Store and library art:** drag the files from `Docs/Steam/store_art/` onto "Drop images here to
   upload" (Graphical Assets → *Update or View Base Store Assets*), store and library tabs. The
   agent's uploads were accepted by the page but not processed; the beta store still shows the
   Corebound capsule.
3. **Build 0.1.4:** upload `Builds/Steam/heartforge_0.1.4_depot_5420921.zip` (guide 3.3), then change
   the launch option to `Heartforge.exe`, set the build live, publish - in one go, or Steam starts an
   exe that is not there.

**Also open:** the trailer still ends on the old logo (`Builds/Steam/corebound_trailer_roughcut.mp4`).
Re-record it with `trailer class catalyst arsenal god 1` while Unity keeps focus (`runInBackground` is
off, so the run stalls behind another window), then `python Tools/build_trailer.py`.
The logo is a stand-in (Asset 02, the old plate with new letters) - generate the real
one, then rerun `Tools/build_store_art.py`. The trademark search (EUIPO / TMview, USPTO) has not been
run. `DefaultCompany` stays in the save path until you name a company (`GAME_NAME` P3; one more copy
of the save folder then). The GitHub repository still says Corebound, and it is public.

#### 1.7 The build sends Unity analytics — **Done 2026-11-23** (`PlayerBuildTool` switches it off)

Build 0.1.2 and 0.1.3, started on an empty save folder, wrote Unity Analytics and Insights events
(`LocalLow/.../Heartforge/Unity/<cloud project id>/Analytics`, `Insights/session_end_event`): the
build flips `UnityConnectSettings` `m_Enabled` to 1 (CLAUDE.md), the project is linked to a Unity
Cloud project, and engine diagnostics are on. Players' session data goes to Unity. **Suggestion:**
(a) switch it off for release builds - `PlayerBuildTool` forces `m_Enabled = 0` and engine
diagnostics off before building, and the build is checked for the `Unity/` folder on an empty save
path; or (b) keep it and name it in a privacy notice on the store page.

#### 1.8 Steam Cloud also syncs `settings.json` — **Done 2026-11-23** (five rows saved; goes live with the next Publish)

Read on Steamworks 2026-11-16: the one Auto-Cloud row is `*.json` **recursive** (not non-recursive, as
this list said), so the saves in `Profile_0N/` do sync - but so do `settings.json` (resolution,
display mode, which Valve asks not to sync) and the old `Backups_2026-09-30` folder. The guide's five
rows (3.4) would keep those local. **Suggestion:** switch to the five rows when you next publish;
Redistributables: **Visual C++ 2022** only (3.1).

#### 1.9 OmniRoute — running, two accounts connected

Owner, 2026-11-12: bounded subtasks go to OmniRoute first, Claude checks them (memory
`omniroute-first`). Antigravity (Gemini and Claude models) and Openference are connected by login;
`antigravity/gemini-3.8-flash-*` drafted the German status texts and reviewed the status-effect diff.
Thinking models need a high `max_tokens` or they answer empty. The daemon has stopped silently
overnight twice - `Tools/omniroute.ps1 serve --no-open --daemon` starts it. Connected without
an account: DuckDuckGo, AI Horde (default model set to one with live workers), Cloudflare Playground
(through the desktop Chrome - `CLOUDFLARE_PLAYGROUND_CHROME_PATH` in `.omniroute/data/.env`, because
Playwright's own headless shell cannot be downloaded here: a TLS-intercepting program on this machine
breaks the certificate chain), UncloseAI (its server refused connections on 2026-11-09). Not
connected: Amazon Q and GitHub Copilot (dashboard *Providers*, if wanted). Left out on purpose: Kiro
(its terms forbid proxy use), Freebuff (suspends free accounts used outside its own client), Qoder
(needs a local `qodercli`). Gemini is API-key only in this version. Prompts sent to the keyless
providers go to anonymous third parties - AI Horde's to volunteers' machines.

#### 1.11 Stage 1 for a new profile after the playtest changes — **Decide when you have played**

A fresh-profile autopilot campaign (2026-11-18) lost both runs in Stage 1, waves 5 and 6: the
second half of Stage 1 now comes in two bursts (Q11) and enemy shots hit (Q28). The autopilot does
not dodge, and there is no older campaign to compare with; the campaign ran with bolts at 15 %, which
are 5 % since (closed above). **Suggestion:** play Stage 1 once on a new profile; if it is still too
hard, Stage 1 keeps one burst per wave (`WaveManager.ResolveBurstCount`).

#### 1.4 Steam release — **Do** (only you can)

Both Valve checklists are complete (you published, priced at $10.00). 0.1.1 is on Steam (you reported
it uploaded, 2026-10-18). **Build 0.1.3** (2026-10-26, `Builds/Windows/`, not uploaded) adds the
new HUD, Progression, towers, weapon menu and the fresh-profile fix. **Build 0.1.2 was the release candidate:** god mode can no longer be switched
on in it (see Closed 2026-10-18). Left, in this order:
1. **Upload 0.1.2** — `Builds/Steam/heartforge_0.1.2_depot_5420921.zip` via SteamPipe → *Web-Uploads*, and
   set it live on `default`. The agent can upload it again once you sign in to the Steamworks window.
2. ~~Publish the 40 achievement icons~~ — done (owner, 2026-10-21). Later Steamworks changes need the
   same click; the agent's safety rule stops at it.
3. **First test from Steam on Profile 3** — not Profile 2, whose god-mode achievements would unlock
   on your account.
4. **Submit the store page for review** by mid-December (two weeks of "Coming soon" before 20 Jan).
**Suggestion:** 1–2 take a few minutes. Not yet seen in any test run: the set top tier, a Legendary
weapon, four tower types, a stage without towers and a boss kill with the Core below 5 % — the rules
are there, nothing proved them.

---

### 2 · Art and audio

- **Key art and game icon - done 2026-11-23** except the upload: the capsules, Steam icons and exe icon
  are rebuilt from them (`Tools/build_store_art.py`, `PlayerBuildTool.ApplyGameIcon`). **With you:**
  drag `Docs/Steam/store_art/*.png` into Steamworks (the agent's upload is never processed).
- `stage2/3/4/5_ground_tileset.png` are JPEG data behind a `.png` name. **Suggestion:** leave until
  one needs transparency, then re-export as real PNG.
- **Steam capsules** rebuilt from the key art (2026-11-23); upload as in the first point.
- **Audio 29, the Core-hit sound** (`AUDIO_ASSET_PROMPTS`): wired as a procedural low tone until the
  file exists. **Suggestion:** generate it; add the clip to `AudioCue_CoreHit`'s Clip Variations.
- **Core crack overlays** (Core protection A3, "cracks a little more"): no art, so the danger state
  is the glow alone. **Suggestion:** only if the glow reads too weak in your playtest.
- **The main-menu background's watermark - done 2026-11-23:** un-blended from `mainmenu_background.png`
  (original kept as `be_mainmenu_background.png`).
- **Steam key art, game icon, achievement icons** (Assets 114–117): delivered and used.

---

### 3 · Agreed work still open

#### 3.0a Playtest 2026-11-17 — bugs, features, balance built; **two specs to read**

27 playtest points, decided in a grilling session (Q1-Q53, owner: "genau so implementieren"):
`Specs/DIY/PLAYTEST_2026-11-17.md`; its section 7 lists what landed (2026-11-17/18). Built: all bugs,
all small features, the additive damage pool, card values x1.5, rarity by stage.
Heat, status balance, the Endless market, co-op and its cards are built (closed above). **Still with
you - in this order:**
1. **Upload 0.2.5:** `Builds/Steam/heartforge_0.2.5_depot_5420921.zip` (built 2026-11-24; 0.2.1-0.2.4 are
   in it) on SteamPipe > Web-Uploads, depot 5420921, set it live on `default`, and post the notes not
   posted yet (`Docs/Steam/patch_notes/0.2.2.txt` ... `0.2.5.txt`) as Steam events (your voice profile is still a template - the text is plain; send me two or three of your own
   posts and I fill it).
2. **Publish** Steamworks settings and store page - the corrected Cloud rows, the two feature ticks, the
   new store and library art and the icons are saved and wait for it (owner, 2026-11-23: "save only").
3. the release-note texts (`StreamingAssets/ReleaseNotes.json`, 0.2.1 with 12 lines).
4. **Steam Cloud's last check is yours:** after the Publish, start through Steam, save once (play a wave),
   quit - Steam then marks "Files Saved to Steam Cloud" done.
- **Not done, your call:** Steam's achievement localization has English only ("Configure Languages") -
  the game shows German names, Steam's overlay English.
- **Your Steam test ran on a fresh Profile 1** (0 / 44 cards): the old `Profile_01` went to the Recycle
  Bin this morning, and `profile.json` still points at 1 - your own save is Profile 3, untouched.
**Endless on Steam, with the build that contains it:** the five `ACH_ENDLESS_*` achievements (texts
and both icons in `Docs/Steam/achievement_icons/`) are **not in Steamworks yet** on purpose - added
now they would go live with the pending publish of 1.5, before a build can earn them. The leaderboard
`ENDLESS_FURTHEST` creates itself on the first start through Steam; give it a display name then.
Art to deliver: Assets 120-127 (tower bases and heads), 128-132 (21:9 side panels), 133-137 (pads).

#### 3.0c Tutorial steps have German fields — **Done** (filled before 2026-11-23)

Since 2026-11-17 `TutorialStepData` has `_promptTextDe`, `_beatTitleDe`, `_beatBodyDe`; only the new
Core Guard step has them filled, the other eight still show English in a German run.

#### 3.0b German still missing — **Done 2026-11-23** (relics, wave plates, ended-by)

- **Wave plates** read "Wave 4", "Wave 5 Elite" in the German build: the encounter labels come from
  the wave assets with no German field.
- **Relic names and descriptions** are English-only (the relic assets have no German fields; the
  pause menu's Perks tab and the relic card show "Overdriven Barrel" in a German run).
- **Run history keeps "what ended it" in the language the run was played in** - Records shows "Kern
  zerstört" beside "Player died" (`RunHistoryEntry.EndedByLabel` is stored text).
**Suggestion:** store the cause as a key and resolve it when shown; the wave plates as a `_labelDe`
beside each label. (The Settings options are German since 2026-11-03.)

#### 3.1 UI theme unification — **four presenters done**

`ProceduralUIBuilder` resolves `UIThemeData`; the skill graph, the Factory chain indicator, Records
and the route panel are on it. Eleven presenters still build through `ProceduralUIFactory`.
The menu screens built since October draw with `MenuKit` (wells, chips, glyphs) instead.
**Suggestion:** the pause overlay next (1.6) - it is the last parchment screen in every run.

---

### 4 · Verification debt — built, compiled, not proven

- **Playtest 0.2.0 fixes (2026-11-23), not seen:** the HDR brightness in borderless fullscreen (an agent
  sees no luminance - please compare fullscreen and windowed), the controller feel after the latency
  changes, the hidden cursor with a real pad, the tutorial's order in a real guided run.
- **Online test (2026-11-23, steps 4-5 on 2026-11-24), not seen:** a friend over Steam (lobby, invite,
  Valve's relay), a client playing with hands - building a tower, raising a barricade, pausing, the chat
  by hand, the drawn shots' and proxies' look on a client, hit sounds there (the client draws hits but
  plays no hit sounds of the host's simulation). Two clients. A client's kills count towards the host's
  weapon quests (shortcut, `COOP_ONLINE` section 9). Beta pack: Containment Beam, Frost Lanes, Flash
  Freeze, Junk Rain, Core Siphon and the Stage 2-4 bosses on a client (only Stage 1's two attacks seen);
  a friend's game crashing (30 s timeout); the host quitting the app instead of leaving the run.
- **Online, open after 0.2.5:** the Steam path with real friends (lobby, invite, Valve's relay, a rejoin
  through the friends list); a friend restarting a tower and walking into a crate by hand; team cards act
  on one PC only online; a friend's kills count towards the host's weapon quests. **Team cards and guest profiles:** most team cards in play, a guest's profile paying
  out after a real run.
- **Online step 1 (2026-11-23), not seen:** the Steam path - a lobby, the invite, a friend joining
  through Valve's relay (two Steam accounts needed).
- **Co-op cards (2026-11-23), not seen:** a guest picking with a real pad, the 20 s timer by hand, Shared
  Plating / Rally / Last Stand / Core Bond in play (the autopilot takes the first card), Continue of a
  co-op run with the guests' hands.
- **Co-op lobby (2026-11-23), not seen:** with real gamepads and a keyboard, the Remote Play Together
  invite from a Steam start, Continue of a saved co-op run, co-op Endless and its leaderboard upload,
  a co-op win's Heat unlock for every class.
- **Heat, status balance, Endless market (2026-11-23), not seen:** the Heat chip on New Run by hand
  (and a class without Heat), Heat 1-9 in a played run (the autopilot ran Heat 10 with boss skips),
  the Heat unlock after a real win, the market with a controller, Overclock (no tower reached its top
  level in the autopilot runs), status damage's share of the damage split on Stage 4-5 and bosses.

- **Towers and map (2026-11-22), not seen:** a barricade raised by a player at a socket (the autopilot
  raises it through the rules, not by walking there and pressing Interact), enemies walking around a
  raised barricade in a played wave, the five features' effects in numbers (Forge burns, vent pulses,
  crane Scrap, conduit slows, power-line range), the tutorial on layout 1, Continue keeping a layout,
  layouts 1 and 3 of Stages 2-5 in play (all fifteen are checked by tests and drawn), the landmark and
  wall art (stand-ins). **Logo intro:** seen by the autopilot (`hints`); its skip by a real key and the
  hum not yet checked.
- **Playtest 2026-11-22, not seen:** the FIRST FIND chip on a real reward, the sell confirmation and the
  New Run "+X" with real Upgrades bought, the boss intro's input lock by hand, the damage split with
  towers (the autopilot runs had one tower), Hoarder's Edge in a run.

- **Q13-Q23 (2026-11-22), not seen:** the HDR output itself (needs a display in Windows HDR mode -
  please look at borderless fullscreen with HDR on and off, and at Brightness), Steam's on-screen
  keyboard for renaming (a Steam build with a gamepad), typing a name by hand (synthetic keys do not
  reach the game), the tower-building hint card (the probe stood on a built tower), the run-end row
  with real unlocks (Profile 2 has them all; it was checked with nine samples), the German texts of
  the new cards and settings on screen, the bigger enemy bolts in a busy wave.

- **Endless (2026-11-18), not seen:** the Steam leaderboard at all (the Editor never starts Steam - it
  needs a build started through Steam, on your profile, never Profile 2), Continue of a saved Endless
  run, an Endless run without god mode or boss skips (waves, extra bursts and enemy damage in play),
  the German texts on screen, the locked row on a profile without a won run.

- **Playtest 2026-11-17, not seen:** the XP bar filling on a summary (the autopilot leaves at once),
  the low-health edge (probes play god mode or top up), the shield badge and its hint (no Reactive
  Plating in a probe yet), the Core Guard tutorial beat, the I-key player view over a reward or the
  shop, "Press Start" skipped on a return from a run, a class card clicked by hand, the hit-stop's
  feel, and **a real 21:9 / 32:9 monitor** (only the Editor's 2560 x 1080 Game view was checked; the
  32:9 clamp relies on Unity pillarboxing a 21:9 size in borderless fullscreen).
- **Boss signature attacks (2026-11-12), not seen:** the Core Siphon tether broken by standing in it,
  a golem's or a crate's landing hit, Flash Freeze freezing adds, Echoes without god mode, the crates'
  effect on enemy pathing. Seen without god mode (`steam tough mortal boss 1`, 2026-11-16): the slam's
  damage, the slows, the tower restart by Interact, Forge Charge's stagger.
- **Status effects (2026-11-16), not seen:** the status row in German or at 720p, three statuses on
  one enemy at once, a burn chaining through a line of enemies.

- **Run screens (2026-11-04), not seen on screen:** gamepad glyphs, more than six stat cards, a perk list long enough for four columns, the first win's ending followed by the summary.

- **Main menu (2026-11-03), not seen on screen:** ◄ ► switching the profile on the main menu and the
  held delete running out (both need a held key the autopilot does not press), the gamepad glyphs
  (`pad`), the Tutorial row and the "New class" chip. Seen: every screen in English at 1080p and in
  German at 720p.
- **Boss arrival (2026-11-03), not seen on screen:** a skip by a key press, the pause menu opened
  during it, Stages 4-5, German. Seen: Stages 1-3 at 1080p (title card, landing, return). **Changed on
  the way:** `CameraShake` no longer moves the camera itself - `CameraFollowController` adds its
  offset; before, both wrote the camera's position in `LateUpdate` in no set order, so whether a hit
  shook the view depended on which ran last. Whether hits now shake visibly was not checked.

- **Towers, map and weapon menu (2026-10-26), not seen on screen:** a tower at MAX, the reach circle
  of an empty traited slot, Stages 3-5 with the floor veil (they use the default strength), a
  Legendary copy in the weapon menu and an unaffordable upgrade's red chip.
- **HUD and Progression (2026-10-22), not seen on screen:** both in German (every new label has its
  German; no German capture yet), the wave block's boss state (boss name, phase and bar), and the
  gamepad glyphs on the intermission bar and the Progression footer (the captures show keyboard
  keys). **One `small` capture with German on Profile 2 settles the first.**
- **Card faces (2026-10-20), not seen on screen:** a price chip in its red "need N more" state and its
  shake (every shop in the runs was affordable; the state is unit-tested), a Legendary card and its
  flash and sting (none was offered), and the keyboard labels of the glyph bar (the autopilot plays on
  a virtual pad). The two reveal cues by ear.
  **Needs your first shop with little Scrap, and your ears.**

- **Class cards being offered** (Rare/Epic; none came up in the probes) and the class unlock
  announcement on a profile that really meets a condition. **Needs your first playtest of a class.**
- **The mark ring and poison tint** on screen: at capture scale they cannot be told from the impacts
  around them. **Needs your eyes.**
- **The victory sting and credits loop** by ear. **Needs your ears.**
- **Hardware cursor:** screenshots cannot capture the OS cursor. **Needs your eyes.**
- **The build card's "Strong against / Weak against" labels** are drawn but were not photographed
  in the build browser (the probe photographed the upgrade card, which hides them on purpose).
- **Salvager chain tier at wave start:** the floor is proven, but the autopilot's first Combat line
  is sampled before wave 1 starts, so "tier 1 from the first second" is reasoned, not seen.
- **Display modes:** switching between them while the game runs (Frameless → Windowed gives the
  frame back first) and Exclusive Fullscreen were not tried in the player — the test set each mode
  in the settings file before launch. **Needs one pass through Settings in a build.**
- **Core protection:** the hit sound by ear (procedural until Audio 29), the Core Alerts toggle
  turning the lines, marker and pulse off, and the second hurt line on screen (spoken per the
  counter, not photographed). The edge alert is proven only with the probe pretending the Core
  was off-screen — the arena camera never loses it. **Needs your ears and one Settings toggle.**

---

### 5 · Unplayed

Verified to compile and, where an autopilot run reaches it, to run — but not played by a human:
- **2026-10-12:** the whole Core-protection layer — whether the lines and the pulse help or clutter,
  whether 3/6 Scrap per untouched wave and +1 per intercept are worth chasing, and whether a Guard
  that charges a pulse makes guarding feel like a counter-attack.
- **2026-10-07:** the five class sprites; the "x3 (+1)" loadout readout; Records' class row; the
  per-class tree version (and its migration from the old single version); the localized boss phases.
- **2026-09-30 / 10-01:** all five classes and their ten cards; the New Run class picker and the
  per-class Progression screen; the Core's voice, the premise, the ending, Core Logs and credits; the
  relic reveal held behind the boss notice; the tutorial beat panel; the new main-menu frames.
- **2026-09-30 (overnight):** the ten new cards; the stage crossfade; tag-weighted offers and rolled
  weapon rarities; the canvases in `OverlayCanvas`; the sheet-driven projectiles and icons.
- **2026-09-29:** Alloy quests; the quest scroll fix; XP per wave; Core placement away from gates;
  the aim-jump fixes and the hardware cursor.
- **2026-09-27/28:** the enemy stuck-watchdog, tower projectiles, the 5-second spawn delay, the
  reward layout, relic text fitting, HUD scale in the pause menu, and the second attempt at the
  profile-swap Continue fix — worth a deliberate check, because the first attempt looked correct
  and was not.
