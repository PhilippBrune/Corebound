# Towers and the map — what the arena tells you, 2026-10-22

> **Replaced placement rules (2026-11-22):** where towers stand, how many slots a stage has, the arena's shape, the gates per wave and the barricades now follow `Specs/DIY/TOWERS_AND_MAP_2026-11-17.md` (reworked 2026-11-22, section 7). Its rules win where this document says otherwise.

**Owner request:** *"Hier fehlen mir noch Vorschläge für Tower und die Map, erstelle hier auch
Vorschläge."* (on COMBAT_HUD_READABILITY_2026-10-20)

**Status:** **decided and built.** Owner, 2026-10-25: every recommendation (P1-1 … P5-1). Built
2026-10-25/26; section 7 records what was built and where it differs from the proposal.

Evidence: autopilot frames of 2026-10-22 (`steam progression 1` on Profile 2, Stage 1 and Stage 2 at
1920 × 1080: `stage1_wave3_browser`, `stage1_pause_towers`, `stage2_wave3_gates`), and the code:
`TowerService`, `TowerRuntimeController`, `TowerSlotTrait`, `TowerBuildBrowserPresenter`,
`StageArenaArtPresenter`, `SpawnGateVisuals`, `ArenaLayout_Stage1–5`, the four `Tower_*.asset`.

Scale used throughout: Stage 1's arena is 16 × 10 units and fills 1530 × 960 px of a 1080p frame —
**about 96 px per unit**. A Ballista's base range of 7 units is 670 px.

---

## 1 · What is on the map

| Thing | How it shows today |
| --- | --- |
| **Tower slots** | `tower_slot_marker.png` pads, lit only in the build phase; the slot's trait (Elevated, Shielded, Cramped — rolled per run, about one pad in three) is a **tint** plus a word in the bottom-right TowerInfo line |
| **Built towers** | the tower sprite on its pad; Overcharge (Engineer) glows gold; nothing else |
| **Build / upgrade card** | `TowerBuildBrowserPresenter`, bottom centre, 220 px for an upgrade: "Ballista Tower Lv 1 → 2 · Precision Upgrade · Cost 10", two stat squares, a before → after row, "E upgrade · I weapons" under it |
| **TowerInfo line** | bottom right: "Tower Placement \| Slot 4: Ballista Tower \| Precision Upgrade \| Cost 10 \| Press E to upgrade" — on an empty slot four lines (cost, DPS, range, trait, strengths, weaknesses, keys) |
| **Spawn gates** | the round hatches; `SpawnGateVisuals` lights the gates the next wave will use for the spawn delay, then they go idle |
| **Maze blockers** | props from the stage's prop sheet (terminals, gears, barricades, crates, pipes, pillars) with colliders — they block movement |
| **Floor** | the stage's ground sheet: lit and unlit tiles in a strong checkerboard (Stage 2: saturated blue with glowing seams) |

![Today: Stage 1, intermission, the player beside slot 4](img/towers_today.jpg)

![Today: Stage 2, wave 3 starting](img/map_today.jpg)

---

## 2 · Where it stands

| What exists | What the player gets from it |
| --- | --- |
| A tower's **level** is not on the map; a Lv 1 and a Lv 4 Ballista look the same | "Which tower did I upgrade?" is answered by walking to each one |
| A tower's **range** is never drawn — not when building, not when upgrading, not in the Pause → Towers tab | "Range 9 → 10.1" is a number with no unit and no picture. Whether the upgrade brings the far gate into reach is a guess, and so is the Elevated trait's "+25 % range" |
| Slot traits are a **tint** (pale green, blue, orange) on a pad that is already blue and gold | The difference is hard to see on the floor. The word is only in the bottom-right line, and only once you stand on the pad |
| **"Shielded — the tower here takes no damage"** | **Towers cannot take damage at all**: a built tower is a `SpriteRenderer` and a `TowerRuntimeController`, no hit receiver, and no enemy or boss targets towers. One trait in three is an empty promise. *A bug in the design, independent of everything below* |
| The upgrade card is **220 px with 10–12 px numbers**; the green before → after line washes out on the card's dark band; "0.78s →" is cut off | The decision to spend Scrap is made on the least readable text on the screen |
| The price is **"Cost 10" in words**; the card screens and the new weapon menu (proposal) use a price chip with the Scrap crystal, green when affordable | Two price languages in one run |
| **Three control lines** in the intermission: the card's "E upgrade · I weapons", the TowerInfo sentence ending "Press E to upgrade", and the glyph bar (P5 of the HUD, built) | The same instruction three times, in three styles |
| The card sits at the **bottom centre**, the tower it describes may be anywhere | Nothing links card and tower except standing next to it |
| **Blockers look like the décor** beside them: same palette, no shadow, no edge | You learn which props are solid by walking into them |
| The **floor checkerboard** has the strongest contrast in the frame | Enemies, projectiles and pickups compete with the ground; Stage 2's blue grid is the loudest layer |
| Spawn gates light up **before** a wave and go idle once it runs | During the wave the map does not say where the rest is coming from; the wave block (HUD P2, built) says "4 left", the gates do not say where |

**The diagnosis:** the arena shows *where things are* well and *what state they are in* not at all.
Towers carry no level or reach, traits are tint-only, the floor is louder than the fight, and the
upgrade decision happens on a small card away from the tower it is about.

---

## 3 · Mockups

**Towers** — the Stage 1 frame above. ① level on every tower, ② the selected tower's reach now
(blue) and after the upgrade (gold dashes) — level 2 brings the west gate into reach, ③ the slot
trait as a badge on the pad, ④ the upgrade card beside its tower, ⑤ one control line.

![Towers, proposed](img/towers_proposal.jpg)

**Map** — the Stage 2 frame above. ① the floor with a third less colour and contrast (every
gameplay object untouched), ② blockers with a contact shadow, ③ what is still to come out of each
gate (3 + 1 = the wave block's "4 left"), ④ tower levels in combat as well.

![Map, proposed](img/map_proposal.jpg)

---

## 4 · Suggestions

Each expands what exists (Vision §19.8): `TowerService`, `TowerRuntimeController`,
`TowerBuildBrowserPresenter`, `StageThemeData`, `SpawnGateVisuals`. No new system.

### A — Towers say what they are

1. **Level on every built tower** (①): a small "Lv 2" pill under the pad, "MAX" in gold at the top
   level. Shown always — it is the one tower fact that matters in combat as well ("my strong tower
   is on the left").
2. **Reach as a circle** (②), only for the tower or slot the player stands at in the intermission:
   today's reach as a faint filled circle, the next level's as a gold dashed ring, clipped to the
   arena. On an empty slot: the selected tower type's reach *on this slot* (Elevated included).
   In combat nothing is drawn.
3. **Slot traits as a badge** (③) on the pad — "▲ Elevated +25 % range", "Cramped −15 %" —
   readable before you walk there, and kept under a built tower (Elevated still matters then).

### B — The upgrade decision

4. **The card beside its tower** (④), on the side away from the nearest screen edge, with a thin
   leader line; 340 × 270 px, 18–24 px type. Rows: DPS before → after with the percentage, reach
   before → after in metres, fire interval. The price as the **Scrap chip** (green when affordable,
   red with "need N more" when not — the card screens' language).
5. **One control line**: the card keeps its own glyph ("E Upgrade"); the TowerInfo sentence goes;
   the intermission bar keeps Continue / Build / Weapons. On an empty slot the roster browser
   (unchanged) is the explanation, so the four-line TowerInfo text goes as well.

### C — Slot traits that do something

6. **Replace Shielded** — towers cannot be damaged, so "takes no damage" changes nothing. Options:
   *Overclocked* (fire interval −10 %), the cheapest real effect and a third stat beside reach
   (Elevated) and price (Cramped); or remove it from the roll (then one pad in four carries a
   trait instead of one in three); or make towers damageable, which is a design change (enemy
   targeting, repair, losing a tower) far beyond readability.

### D — A calmer arena

7. **Calm the floor** (①): per stage theme, the ground layer's colour and contrast down by about a
   third (`StageThemeData` already tints the ground; this is a darker, less saturated tint plus a
   lower-contrast lit tile). Stage 2 first — its blue grid is the loudest.
8. **Blockers read as solid** (②): a soft contact shadow under every maze blocker, offset down-right
   like the light in the tile art. Décor that is not solid gets none, so "has a shadow" means "in
   the way".
9. **Gate counters** (③): each gate the running wave uses shows "×3 to come" until its last enemy
   is out, then fades. Together they add up to the wave block's "N left" (HUD P2). It answers
   "where do I stand for the rest of the wave".

---

## 5 · Decisions

**P1 — Tower state on the map**
1. level pill on every tower + reach circles for the selected tower or slot in the intermission (1–2) — **recommended**
2. level pills only
3. as now

**P2 — Upgrade card**
1. card beside its tower, larger, before → after rows, Scrap price chip; TowerInfo sentence removed (4–5) — **recommended**
2. keep the card at the bottom centre, only larger with the price chip
3. as now

**P3 — Slot traits**
1. badges on the pads + Shielded replaced by Overclocked (−10 % fire interval) (3, 6) — **recommended**
2. badges + Shielded removed from the roll
3. badges + towers become damageable (design change, its own spec)
4. as now *(Shielded stays a trait without effect)*

**P4 — Arena readability**
1. calmer floor + blocker shadows (7–8) — **recommended**
2. calmer floor only
3. as now

**P5 — Gate counters**
1. "×N to come" on each active gate (9) — **recommended**
2. as now

---

## 6 · How it would be built (all recommendations)

1. **Level pill**: `TowerRuntimeController` gets a world-space label child (TextMesh or a small
   sprite + text, sorting above the pad), updated in `ApplyUpgrade`. Hidden while a modal is open.
2. **Reach circle**: one ring renderer owned by `TowerService` — the segment-sprite ring
   `VitalsRingPresenter` already draws (2026-10-21) — sized from `RangeAtLevel(level)` and
   `RangeAtLevel(level + 1)`; for an empty slot `TowerData.Range` × the slot's
   `TowerSlotTraitRules.RangeMultiplier`. Clipped by drawing only the segments inside the arena
   rectangle.
3. **Trait badge**: `TowerService.CreateSlotRuntimes` adds a label under each traited pad, text from
   `TowerSlotTraitRules.DisplayName` plus the short effect.
4. **Card beside its tower**: `TowerBuildBrowserPresenter.LayoutCards` positions the upgrade card from
   the tower's screen position (`Camera.WorldToScreenPoint`), flipped to the side with more room;
   the price chip reuses `CardFaceSprites.Plate` and `CardStatIconAtlas.CurrencyIcon` as the shop
   does. The roster browser for empty slots keeps its bottom-centre place.
5. **TowerInfo**: `WaveStatePresenter` stops writing the tower line in the new HUD layout (the
   hidden label stays for the autopilot's probe, as the other old labels do).
6. **Overclocked**: `TowerSlotTrait.Shielded = 2` keeps its index (serialized saves) and is renamed
   in display only, or a new value 4 replaces it in `Roll`; `TowerRuntimeController` applies
   `FireIntervalMultiplier(trait)` beside `RangeMultiplier`. German in the field defaults.
7. **Floor**: `StageThemeData` gains `GroundContrast` (0–1, default 1) used where the ground sheet is
   tiled; values per stage tuned on a capture. Blocker shadows: one shared soft-ellipse sprite
   under each `MazeBlocker_*`, sorting just above the ground.
8. **Gate counters**: `WaveManager` already knows both halves — each spawn group's
   `RemainingCount`, and the gates the groups use (`CollectUpcomingGateIndices`, which drives
   today's pulse). Kept per gate while the wave runs, summed, and handed to a new
   `SpawnGateVisuals.SetPending(int)` that draws the badge.
9. **Verification**: autopilot `steam 1` and `steam 2` (intermission and combat shots), `small god 1`
   for 720p, German on Profile 2; the reach circle checked against a tower's actual targeting by a
   `[TowerRange]` probe line in the autopilot (enemy distance at first shot).

New art: none required. Optional — three small trait icons (Elevated, Cramped, Overclocked) in the
stat icon style (Asset 118), one prompt on request.

Order: 6 (the empty trait) first, then 1–3, 4–5, 9, 7–8.

---

## 7 · As built (2026-10-25/26)

| Upgrade beside the tower (Stage 2, intermission) | Gate counters, calmer floor (Stage 2, wave 2) |
| --- | --- |
| ![As built: upgrade panel](img/towers_as_built_upgrade.jpg) | ![As built: gate counters](img/map_as_built_gates.jpg) |

**P1 - tower state.** `TowerMapPresenter` (beside `TowerBuildBrowserPresenter`, bound by
`TowerService`): a "Lv N" pill under every built tower, "MAX" in gold at the top level, always shown;
the reach circles - now as a faint blue dashed ring, after the upgrade as a gold dashed one - for the
tower or the empty slot the player stands at. Deviations: the circles and the trait badges show in
the **intermission only** (towers can be built in combat as well, but these are planning
information); no filled disc, only rings, clipped to the arena half a dash inside the wall. The
empty-slot circle is the reach the selected tower would have there
(`TowerRuntimeController.ResolveRange(data, level, trait)`, now static and shared with the built
tower). Rings are `WorldRing` segments, cut out of `VitalsRingPresenter`; pills and badges are
`WorldBadge` (TextMesh on a sliced plate).

**P2 - upgrade card.** `TowerUpgradePanel`: beside the tower on the side with more room, kept clear
of the HUD, with a thin gold leader line; title and "Lv 1 → 2", the upgrade's name, slot and trait;
DPS, range and fire interval before → after (green where they change); the Scrap chip, green or red
with "need N more"; "E Upgrade" from the active device; a click on the panel upgrades. The old
parchment card's upgrade mode is removed; the roster browser for empty slots is unchanged. The
TowerInfo line is hidden under the new HUD layout and still written for the autopilot's probe.

**P3 - traits.** Badges on the pads with short labels ("Elevated +25 % range", "Overclocked +10 %
rate", "Cramped -15 % cost"); where two pads sit closer than two badges are wide (Stage 2: 1.25
units), the later badge steps up above the earlier one. **Shielded is now Overclocked**: the same enum
index (nothing re-rolls), +10 % shots per second (`OverclockedFireIntervalMultiplier = 1 / 1.1`), and
the code that disabled a tower's hit receiver is gone with it.

**P4 - arena.** A veil over the floor tiles (`StageThemeData.GroundVeil`, default dark blue at 22 %,
Stage 2 a neutral 38 %; sorting -19, above the tiles at -20 and below everything else) and a soft
contact shadow under every prop that blocks movement - the maze blockers and the solid stage props
(sorting -18). Stages 3-5 use the default and were not tuned by eye.

**P5 - gate counters.** "×N to come" on every gate that still has enemies to let out
(`WaveManager.UpdateGateCounters` sums the remaining spawns of the groups mapped to each gate by
`ResolveGateForGroup`; `SpawnGateVisuals.SetPending`). **Correction to section 4:** the gates show
what has not spawned yet; the wave block's "N left" adds the enemies already on the field, so the two
match only at the start of a wave.

**Verified:** `steam loadout 1` and `steam loadout 2` on Profile 2 at 1920 × 1080 in English (Stage 1
and 2 intermissions and combat), and the run described in Open Topics' session log for German and
1280 × 720. **Not seen:** a tower at MAX, the empty-slot reach circle on a traited slot.

