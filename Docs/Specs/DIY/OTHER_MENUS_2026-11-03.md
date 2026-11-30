# The menus still in the old style, 2026-11-03

**Owner request:** *"Gibt es andere Menüs, die noch überarbeitet werden sollen?"*

**Status:** **decided and built.** Owner, 2026-11-04: every recommendation (P1-1, P2-1, P3-1), with
mockups first (section 3b). Section 7 records what was built and where it differs.

Since October the reward and shop cards, the combat HUD, the Progression screen, the weapon menu, the
tower upgrade panel and now the main menu with its screens share one look: dark wells, chips, icons,
gold for focus, a glyph bar. What is left in the old look is everything drawn by
`WaveStatePresenter`'s **overlay** - one parchment panel that serves as the pause menu, "Run Failed",
"Stage Complete", the tutorial beats and the premise - plus the relic reveal and the old wave banner.

Evidence: autopilot `steam god 1`, `steam boss 2` and `steam boss 3` on 2026-11-03 (Profile 2,
1920 × 1080).

---

## 1 · What is there

| Screen | Today |
| --- | --- |
| **Pause** | the parchment panel, "Paused"; tabs as a text line `[Perks]  Player  Towers  Settings` and "(Q / Tab or LB / RB)"; Perks as "* Overcharged Core" bullets; Player and Towers as label: value lines with the run's bonus in faint green brackets ("Damage per shot: 0.65 (+0.76, +117%)"); Settings as a text list; "Resume (Pause / Cancel)" and "Main Menu (Confirm)" |
| **Run Failed / Stage Complete** | the same panel: a title, the cause ("Core destroyed."), the earnings line, "Confirm returns to the Main Menu." |
| **Tutorial beats, premise** | the same panel with a paragraph of text |
| **Relic reveal** | a parchment card in an ornate frame at the top centre, "Relic Gained", the name, the description |
| **Wave banner** | the ornate "Intermission" plate at the top centre, shown on state changes |

| Pause | Pause, Player tab |
| --- | --- |
| ![Today: pause](img/menus_pause_today.jpg) | ![Today: pause, player tab](img/menus_pause_player_today.jpg) |

![Today: relic reveal (under the boss intro's letterbox)](img/menus_relic_reveal_today.jpg)

---

## 2 · Where it stands

| What exists | What the player gets from it |
| --- | --- |
| **Confirm on the pause menu leaves the run** ("Main Menu (Confirm)") | the button that confirms everything else in the game ends the session; the run is saved, but the player is in the main menu after one press too many |
| The bonus numbers are **pale green on parchment**, in brackets, two of them per line ("(+3.2, +40%)") | the numbers the Player and Towers tabs exist for are the hardest text in the game to read |
| Tabs as a text line with brackets and an instruction in parentheses | the Progression screen and Settings have chips and a glyph bar since October |
| The **notification strip draws over the pause panel** ("Core untouched · +3 Scrap" across "Paused") | the panel the player opened is covered by a message they cannot dismiss |
| The pause Settings tab is a **second, older settings list** | the main menu's Settings got sliders, chips, German and a reset row (2026-11-03); the pause tab did not |
| **Run Failed** is a sentence and an earnings line | the end of a run - the moment a roguelite explains itself - says less than the Records table row for the same run (stage, time, kills, cause, loadout) |
| The **relic reveal's description runs under its frame** (cut at both sides, Stage 1-3 captures) | the one sentence that says what the relic does is partly hidden |
| The **ornate "Intermission" plate** returns on state changes, above the HUD's wave block that says the same | two headers for one fact; the plate is grey text on grey |

**The diagnosis:** the screens the player sees in every run - pause, the end of a run, the relic -
are the last ones in the old parchment style, and the pause menu has one binding that can cost a
session.

---

## 3b · Mockups (2026-11-04)

Drawn over the same frames; numbers in the pause mockups are the capture's own.

| Pause, Player tab | Pause, Perks tab |
| --- | --- |
| ![Pause, proposed](img/menus_pause_proposal.jpg) | ![Perks, proposed](img/menus_pause_perks_proposal.jpg) |
| **Leave the run?** | **End of a run** |
| ![Leave, proposed](img/menus_leave_proposal.jpg) | ![Run end, proposed](img/menus_run_end_proposal.jpg) |

![Relic as a card, the wave plate gone (proposed)](img/menus_relic_proposal.jpg)

---

## 3 · Suggestions

1. **Pause in the shared route-panel frame** (the one Settings, New Run, Profiles and Records use):
   tabs as chips; **Perks** as small cards with the relic and perk icons; **Player** as the weapon
   menu's stat rows (icon, value, the run's bonus as a green chip) per weapon; **Towers** as one card
   per built tower with its level pill and DPS; **Settings** as the main menu's Settings rows (same
   controller, so one settings screen in the game); Resume and **Leave run** as glyph buttons, and
   Leave run asks once ("Leave the run? It is saved at Stage 2, wave 3.") - Confirm alone never
   leaves.
2. **Notifications wait while the pause menu is open**, as they already do for the weapon menu and the
   boss's arrival.
3. **Run end as a summary**: "Run lost - the Core was destroyed" / "Stage 2 cleared" as the title, then
   the Records row as tiles (stage and wave, time, kills, what ended it), the loadout as icons, the
   run's earnings as currency chips (XP, Alloy, Skill Points), the best run beside it when this one
   beat it; Continue / Main Menu as glyph buttons.
4. **Relic reveal as a card**: the card face of the reward screen (`CardFace.prefab`, rarity frame,
   icon, the effect lines) instead of the parchment, so the text fits; it stays for its 3 s and
   then slides to the relic row.
5. **The ornate wave plate goes**: the HUD's wave block (COMBAT_HUD P2) already says the state; the
   plate's moments (wave start, intermission, boss incoming) become the wave block's pulse.
6. **Tutorial beats and premise**: same frame as 1, text width limited to 65 characters, a glyph for
   the one action. *Not captured this time - `tutorial1` first.*

---

## 4 · Decisions

**P1 - Pause menu**
1. shared frame, chips, icon cards and stat rows, the main menu's Settings, "Leave run" with a confirm; notifications wait (1-2) - **recommended**
2. only the binding: Confirm no longer leaves, "Leave run" asks once
3. as now

**P2 - End of a run**
1. summary screen with tiles, loadout and earnings chips (3) - **recommended**
2. as now, larger text

**P3 - Relic reveal and wave plate**
1. relic as a card face, the ornate plate removed (4-5) - **recommended**
2. relic only
3. as now

---

## 5 · How it would be built

- The overlay modes (`OverlayMode.Start / Pause / Failed / Tutorial`, and the Stage Complete state text) move out of
  `WaveStatePresenter` (2,638 lines) into a `RunOverlayPresenter` that draws with `MenuKit` and the
  route-panel frame - the "move the UI out" half of Open Topics 2.3 (its invariant half,
  `GameplayTimeScaleGuard`, is done).
- Pause Settings: the main menu's `SettingsRouteTargetController` / `SettingsRouteTargetPresenter`
  need a `SettingsManager` and an input reader, both present in the run scene; the pause tab hosts
  them instead of its own list.
- Player / Towers tabs: `PlayerCombatController.DescribeSlot` (WEAPON_MENU) and the tower runtime's
  DPS / range already compute every value shown.
- Run end: `RunHistoryEntry` is written at that moment and holds everything the summary shows.
- Relic reveal: `RelicRevealPresenter` builds a `CardFaceView` instead of its parchment card.
- Verification: autopilot `steam god 1` (pause tabs, stage complete), a lost run (the autopilot has no
  variant that loses yet - `core` only lowers the Core; one that lets it fall is a small addition),
  `tutorial1`, German and `small` for 720p.

New art: none required.

---

## 7 · As built (2026-11-04)

| Pause, Player tab | Pause, Perks tab |
| --- | --- |
| ![As built: pause](img/menus_as_built_pause.jpg) | ![As built: perks](img/menus_as_built_perks.jpg) |
| **Pause → Settings** | **Leave the run?** |
| ![As built: settings in a run](img/menus_as_built_settings.jpg) | ![As built: leave](img/menus_as_built_leave.jpg) |
| **Run lost** | **Run won** |
| ![As built: run lost](img/menus_as_built_run_lost.jpg) | ![As built: run won](img/menus_as_built_run_won.jpg) |

![As built: the relic as a card face](img/menus_as_built_relic.jpg)

**Look and behaviour split**, as for the weapon menu: `RunOverlayView` (new) draws the pause menu, the
leave dialog, the stage-start dialog and the run's end in the route-panel frame
(`MenuKit.RouteFrame`, the same file and border as the main menu's skin); `WaveStatePresenter` keeps
the overlay state, the time freeze and the input guards, and lost about 900 lines of parchment layout.
The view registers as a blocking overlay, so it sorts above the boss bar and the notification strip,
which the parchment panel sat under. Deviation from section 5: no separate `RunOverlayPresenter` -
the state stayed where its guards are.

**P1 - pause.** Tabs as chips (Q / E); **Perks** as wells (relics with a RELIC chip and a faint amber
edge) and the selected one's prose and effect lines; **Player** and **Towers** as cards: a "You" /
"All towers" column, then one card per weapon (icon, ×copies · tier, damage per second) or tower
(sprite, level, DPS), each row the effective value with the run's bonus as a green or red chip
(`StatLine` carries the parts now). **Settings** is the main menu's Settings screen itself
(`SettingsRouteTargetController` / `Presenter`, bound at runtime to the run's `SettingsManager`):
choosing the tab opens it, Apply or Cancel returns to Perks - so the whole settings list is
reachable mid-run now (resolution and display mode included; they preview as in the main menu).
Buttons: **ESC Resume** and **ENTER Leave run…**; Confirm opens "Leave the run? It is saved -
Continue in the main menu picks it up at Foundry, wave 1." with **ENTER Leave / ESC Stay**.
Notifications and the Core's voice wait while it is open. **Found and fixed on the way:**
`WaveManager` ended the intermission on the same Confirm that opened the leave dialog (it used to
leave the scene, so nobody saw it) - a frozen game now belongs to the screen that froze it.

**P2 - run end.** "RUN LOST" (red) or "RUN WON" (green), the cause and place; four tiles (reached,
time, enemies defeated, ended by) from the run's history entry; the loadout as cells (copies merged:
"Twin SMG ×2"); what the run paid as chips (XP, levels, Skill Points, Alloy); the best run ("- this
run" when it was); runs and wins in total; and the Core's last line quoted - its own panel waits
while the summary is up. A won run used to have no screen at all (only Pause led out); on the first
win the ending card comes first, with "ENTER Continue" under it, then the summary.

**P3 - relic and wave plate.** The relic is the reward screen's card face (Legendary frame, "RELIC"
ribbon, the strongest effect as the hero number, the effects as lines) with a "RELIC GAINED" chip,
added under the scene's panel at runtime (the panel keeps its place and fade); notifications wait
while it shows. Deviation: it fades out rather than sliding to a relic row - the HUD has none. The
ornate wave plate is gone with the new HUD: its message ("Wave 4", "Wave Clear +25 XP", "Boss
Incoming") is the wave block's line for the same 1.85 s, in gold with a short swell.

**Also:** the stage-start "Confirm begins the encounter" uses the same dialog. Tutorial beats keep
their own panel (suggestion 6 was not part of the decisions).

**Verified:** `steam god 1` (pause tabs, settings, leave dialog, relic), `steam lose 1` (new variant:
one overwhelming hit on the Core at wave 2) for the lost run, `steam boss 5` for the won run; all on
Profile 2 at 1920 × 1080 in English, and `small lose 1` with Profile 2 in German at 1280 × 720 (pause
tabs, leave dialog, the lost run) - the active profile 3 again after each. Relic names have no German
yet ("Overdriven Barrel" in a German run; Open Topics 3.0b). **Not seen:** the gamepad glyphs, more than six weapon or tower cards ("+N more"), a perk list long enough
for four columns, the first-win ending followed by the summary (Profile 2 has seen its ending).

