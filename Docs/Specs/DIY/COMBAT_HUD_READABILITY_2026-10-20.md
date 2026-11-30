# The combat screen — reading the fight at a glance, 2026-10-20

**Owner request:** *"Review den Spielscreen selbst, was kann hier noch angepasst werden? Erstelle
auch hier Vorschläge."*

**Status:** **decided and built.** Owner, 2026-10-21: every recommendation (P1-1 … P5-1). Built
2026-10-21/22; section 7 records what was built and where it differs from the proposal. Towers and
the map are a separate proposal: `TOWERS_AND_MAP_2026-10-22.md`.

Evidence: two autopilot frames from 2026-10-20 (Stage 2 wave 4, `steam` capture at 1920 × 1080,
`Temp/AutopilotShots/steam_s2_combat1/2.png`), the ten store screenshots in
`Docs/Steam/screenshots/`, and the presenters: `WaveStatePresenter` (status box), `HudHealthBars`,
`WeaponHudPresenter`, `NotificationPresenter`, `FactoryNoticePresenter`, `BossHudPresenter`,
`CoreThreatPresenter`, `AimReticlePresenter`, `HUDCanvas.unity` and `OverlayCanvas.unity`.

---

## 1 · What is on the screen in a fight

| Place | Element | Size at 1080p |
| --- | --- | --- |
| Top right | **Status box** (`HUDCanvas/HUD`, 640 × 102): Scrap · Player % · Core % · "Stage \| Wave 4/6" · "Combat \| Remaining Enemies: 6"; in an intermission also tower info and the controls in words | text 10–14 px, bars 8 px |
| Top centre | **Notification strip** (`OverlayCanvas/NotificationPanel`, 620 × 56): factory payouts, "Core untouched ×3", objectives | 22 px |
| Top centre, below | **Wave banner** (`HUDCanvas/WaveBanner`, 760 × 84): "Wave 4", "Boss Defeated" | 30 px |
| Bottom left | **Weapon strip**: six 58 px tiles with an ammo bar and a cooldown/reload fill, set-bonus pips (12 px) beside it | — |
| Bottom centre | **Boss panel** (720 × 75): name, phase, bar | 20 px |
| 20 % height | **Core voice line** (1100 × 72) | 24 px |
| World | Core threat lines and edge pulses (Core protection, 2026-10-12), floating numbers ("CRIT 33"), enemy health bars after a hit, the aim reticle | — |

![Today: Stage 2, wave 4](img/hud_today.jpg)

---

## 2 · Where it stands

| What exists | What the player gets from it |
| --- | --- |
| Player and Core health are **10–14 px text with an 8 px bar**, in a box in the **top-right corner** | The two numbers that end a run sit as far from the action as the screen allows, the same size as the Scrap count |
| Every field of the status box has the same weight; "Combat \| Remaining Enemies: 6" wraps to two lines in its cell | Nothing in the box says "look here first" |
| The wave is "Wave 4/6" and "Remaining Enemies: 6" as words; no bar | How far through the wave you are is a sum to do, not a glance |
| The Core's health has **no world-space readout**; threat lines and edge pulses (2026-10-12) say *that* it is hit, not *how bad* it is | The answer to "can I leave the Core for this objective?" is in the corner |
| The player has no own health readout near the character either | Same, for the player |
| The notification strip shows **every factory payout**: "+3 · Salvage Trickle (x1,25)" every few seconds in every Steam shot | The one centre-top message slot is permanently busy with the least urgent news; the multiplier prints with the PC's **decimal comma** ("x1,25") while the rest of the game uses a point — `FactoryNoticePresenter` formats with the OS culture |
| The notification strip covers the upper half of the wave banner whenever both show (Open Topics 3.0) | Two messages in one place |
| A reloading weapon tile fills **solid red**; three reloads at once turn half the strip red | Red reads as "damaged" — the strip looks like an alarm during a normal reload |
| A weapon copy's **tier** (Common … Legendary, `WeaponTierRules`) is not shown in combat | The cards now say Rare/Epic in colour (REWARD_SHOP_READABILITY P1-1); the strip that holds those copies does not |
| Set-bonus progress is 12 px pips with no label | The pips are hard to connect to a weapon |
| Intermission: "Intermission \| 12.3s or Confirm to continue. \| I: Weapons \| Factory T2 6/7 …" in the status box | Controls explained in 10 px prose; the reward and shop screens now have a glyph bar instead |

**The diagnosis:** the HUD has everything, in one small box, at one size. Fast reading needs three
things: **vitals large and near the action**, **one clear wave readout**, and **a quiet centre** —
the top-centre slot for what matters now, not for every payout.

---

## 3 · Mockup

Drawn over the real frame above; the numbers match section 4. The Core is shown at 72 % to show the
amber state.

![Proposed](img/hud_proposal.jpg)

---

## 4 · Suggestions

Each expands what exists (Vision §19.8): `HUDCanvas.unity`, the presenters above, the rarity palette
in `UIThemeData` (2026-10-20). No new screen, no new system.

### A — Vitals where the eyes are

1. **A vitals block top-left** (mockup ①): Player and Core as two 400 px bars, 16 px high, the number
   right-aligned in 22 px, colour by state — green, amber under 60 %, red under 30 % (the Core's own
   danger thresholds, `CoreData_Default`, so bar, ring and edge pulse agree). The hit flash
   `HudHealthBars` already has stays.
2. **A ring around the Core** (④): a thin world-space ring that drains with the Core's health, amber
   and red at the same thresholds. It answers "how bad" where the threat lines already point.
3. **A short arc under the player** (the green arc in the mockup): shown only below 100 % or for two
   seconds after a hit, so a full-health player sees nothing new.

### B — One wave readout

4. **The wave block top-centre** (②): "REACTOR DEPTHS · WAVE 4 / 6" and a progress bar of the wave's
   enemies (killed / spawned), "6 left" under it. Boss waves turn the bar into the boss bar's colour.
   The wave banner keeps its place below it; the notification strip moves (5).

### C — A quiet centre

5. **Factory payouts become a feed under the Scrap counter** (③): "+3 Salvage Trickle ×1.25" in small
   type, two lines, fading — the number flies into the counter. Repeats within two seconds merge
   ("+12 · 4 payouts"). The top-centre strip keeps what needs attention now: objectives, the Core
   streak, boss warnings, relics. This also ends the overlap with the wave banner (Open Topics 3.0).
6. **Scrap with its own icon** (`resource_primary_icon.png`, the pickup crystal) and a 36 px number,
   top-right — the same icon as the shop's price chips since 2026-10-20.
7. **Numbers in the game's language, not the PC's:** format with `CultureInfo.InvariantCulture` (or
   by `LocalizationService.IsGerman`, consistently everywhere) — today an English game on a German PC
   prints "x1,25". *A bug, fix regardless of P3.*

### D — The weapon strip and the intermission

8. **Tier colour on each tile's frame** (⑤): grey / blue / violet / amber-gold, the card colours
   (REWARD_SHOP_READABILITY suggestion 1 named the loadout slots).
9. **Reload as a neutral sweep with an "R"** instead of a red fill; red stays for "empty and not
   reloading" (which cannot happen today, so: never).
10. **Set bonuses as a labelled chip in the intermission** ("Rapid ×3 · Tier 1"), pips only in combat.
11. **The intermission controls as a glyph bar** (`CardScreenGlyphs`, as on the reward and shop):
    "A Continue · X Build · Select Weapons", with the countdown as a small ring, out of the status box.

---

## 5 · Decisions

**P1 — Vitals**
1. vitals block top-left + Core ring + player arc (1–3) — **recommended**
2. vitals block only
3. as now

**P2 — Wave readout**
1. wave block top-centre with an enemies progress bar (4) — **recommended**
2. keep the status box, add a progress bar inside it
3. as now

**P3 — Notifications and Scrap**
1. factory payouts to a feed under the Scrap counter, merged; top-centre for events only (5–6) — **recommended**
2. keep them top-centre, merge repeats and show at most one per 3 s
3. as now
*(7, the decimal comma, is a bug and is fixed in any case.)*

**P4 — Weapon strip**
1. tier frames, neutral reload sweep, set chips in the intermission (8–10) — **recommended**
2. tier frames only
3. as now

**P5 — Intermission controls**
1. glyph bar like the card screens (11) — **recommended**
2. as now

---

## 6 · How it would be built (all recommendations)

1. **`HUDCanvas.unity`**: split the status box into three authored groups — `Vitals` (top-left),
   `WaveBlock` (top-centre), `Economy` (top-right with `ScrapIcon`, `ScrapText`, `PayoutFeed`) — with an
   Editor tool like `CardScreenLayoutTool`, so the layout stays scene-driven and is edited there
   afterwards. `WaveStatePresenter` keeps feeding the same labels; it only finds the new elements.
2. **`HudHealthBars`**: bar size and the three state colours; thresholds read from
   `CoreData.DangerAmberThreshold` / `DangerRedThreshold` (the tuning the edge pulse uses).
3. **World rings**: one `SpriteRenderer` ring under the Core and one arc under the player, a
   radial-fill material or a 32-segment `LineRenderer`; drawn by a small `VitalsRingPresenter` that
   reads `CombatHitReceiver.CurrentHealthNormalized`. Scaled by *Effects Intensity*.
4. **Wave progress**: `WaveManager` already counts `RemainingAliveEnemies`; it needs the wave's total
   (spawned + still to spawn) — the one new number.
5. **Payout feed**: `FactoryNoticePresenter` sends to a `PayoutFeed` (merge window 2 s) instead of
   `NotificationPresenter.Show`; the Core pulse it already spawns stays.
6. **Culture**: `ToString("0.0#", CultureInfo.InvariantCulture)` in `FactoryNoticePresenter`, and a
   search for other `ToString("0…")` without a culture (the HUD's intermission countdown is another).
7. **Weapon strip**: `WeaponHudPresenter` tints `weapon_slot_frame.png` per copy tier with
   `CardRarityPalette`; the reload fill becomes a dark radial sweep plus an "R" label.
8. **Glyph bar**: `CardScreenGlyphs` for the intermission line; the status box loses its instructions.
9. **Verification**: autopilot `steam 2` and `core 1` (vitals at 48 % / 27 % — the `core` variant
   already lowers the Core to those values), `small god 1` for 1280 × 720, German on Profile 2.

New art: none required. Optional — a thin vitals frame matching `hud_frame_panel.png` (one prompt,
on request).

Order: 7 (bug) first, then 1–2 (vitals), 5 (feed), 4 (wave), 7–8 (strip), 11 (glyphs).

---

## 7 · As built (2026-10-21/22)

![As built: Stage 1, intermission after wave 3, Core at 58 %](img/hud_as_built_intermission.jpg)

**Layout.** `HudLayoutTool` (*Heartforge > UI > Apply Combat HUD Layout*, or `apply` in
`HudLayoutRequest.txt`) writes four groups into `HUDCanvas.unity` — `Vitals` top-left, `WaveBlock`
top-centre, `Economy` top-right, `IntermissionBar` bottom-right — and hides the old status box's
labels (WaveStatePresenter still writes them; the autopilot's probe reads them). `CombatHudPresenter`
finds the groups by name and draws them; `VitalsRingPresenter` draws the world rings. The HUD scale
setting scales each group around its own anchor, so the corners stay corners.

**P1 — vitals.** As proposed: two 404 px bars, the number right-aligned, green / amber / red at the
Core's own danger thresholds (`CoreController.Tuning`), the hit flash only on a new drop. The rings
are **sprite segments**, not a radial material or a LineRenderer (URP 2D draws the default sprite
material without setup): 48 segments around the Core, sized from its sprite, at 45 % opacity while it
is whole; an 18-segment, 130° arc under the player below 100 % or for 2 s after a hit. Both scale with
*Effects Intensity*.

**P2 — wave block.** "FOUNDRY · WAVE 3 / 6", a bar of killed ÷ (spawned + still to spawn) — the one
new number, `WaveManager.WaveEnemyTotal` — and "6 left"; in a boss fight the boss's name, phase and
health in the boss bar's colour; otherwise the state in a word. Deviations: the **wave banner stays
at the top** (its first move under the block covered the Core in Stage 1) and the **wave block steps
aside while the banner shows** (both say the same thing; added 2026-10-22 after a capture showed
them overlapping). The notification strip moved under the banner (top 251).

**P3 — economy.** Scrap with the crystal from the stat sheet's Scrap cell (Asset 118 — the pickup
file's wide margins shrank it to a speck) and a 36 px number that **swells** briefly when it rises,
instead of a number flying into it. Factory payouts go to a two-line feed under it (merge window
2 s, lifetime 4 s, "+6 Salvage Trickle · 2 payouts ×1.25"), hidden while the reward or shop is open;
the Core pulse a payout spawns is throttled to one per 4 s. The decimal comma (7) is fixed for the
whole game by `GameCulture` (see PROGRESSION_SCREEN section 7).

**P4 — weapon strip.** Each tile's frame in its copy's tier colour; a reload is a dark sweep with an
"R"; in the intermission a chip per set above the strip ("Rapid ×3 · Triad · next at ×4"), pips in
combat only.

**P5 — intermission bar.** Bottom-right rather than bottom-centre (the build card sits there): a
countdown disc, "ENTER Continue (20 s) · E Build at a slot · I Weapons" from the active device's
bindings, and the factory line under it. The tower line (TowerInfo) moved bottom-right above it —
TOWERS_AND_MAP suggestion 5 proposes removing it.

**Verified:** `steam core 1` (twice) and `steam progression 1` on Profile 2, Stage 1 and 2 at
1920 × 1080 in English — vitals at 100 / 58 / 48 %, the amber Core ring, the player arc, the wave
block, the payout feed, set chips and the intermission bar; `small core 1` at 1280 × 720 — everything
fits, the Core ring amber at 48 % and red at 28 %, and the wave block out of the banner's way at
"Wave 4" and "Wave 5 Elite" (below). **Not yet:** German, and the boss state of the wave block on
screen. **Seen, left as is:** the notification strip (top 251) can sit over the Core's ring when a
stage places the Core near the top centre; messages there last a few seconds.

![As built at 1280 × 720: Stage 1, wave 5, Core at 28 %](img/hud_as_built_720p.jpg)
