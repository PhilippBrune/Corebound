# Endless Run - the five stages on a loop, 2026-11-17

**Owner request (playtest 2026-11-17):** *"Endless Run Konzept mit eigenem Menüeintrag, der XP gibt."*
Decided in the grilling session (`PLAYTEST_2026-11-17.md`, Q17-Q26, Q39-Q43, Q46, Q47): *"genau so
implementieren"*.

**Status:** **built 2026-11-18** (owner: "Implementiere ... mit allen recommendations"), with the
Steam leaderboard of playtest Q9 added. Section 7 lists what landed and what is still open.

Evidence: `WaveManager` (stage completion, bursts), `StageTransitionCoordinator.ResolveNextStage`,
`StageData.IsFinalStage`, `MetaRewardLedger` (XP), `CardService` (relics, rarity by stage),
`MainMenuRoute` / `MainMenuEntryAvailability` / `MainMenuFlowData`, `RecordsPanelView`,
`StoryDirector`, `AchievementLedger`, `Tools/achievements.json`.

---

## 1 · The mode in one paragraph

Endless plays Stages 1-5 in a loop, bosses included, and ends only when the player or the Core falls.
Each pass is a **round**. The build carries from round to round; towers are rebuilt per stage as in a
normal run. Enemies grow every round, the XP grows with them, and nothing else of the main game moves:
no quests, no kills for the statistics, no class or clear achievements. It has five achievements of
its own and its own Records tab.

## 2 · What is there today

- A run ends after the last stage: `WaveManager.CompleteStage` asks `ShouldEndRunOnCompletion`
  (`StageData.IsFinalStage`), then `StageTransitionCoordinator.ResolveNextStage` (`NextStageData`).
  A loop is one more branch there, not a new system.
- Enemy and boss health already take a multiplier at spawn (`CombatHitReceiver.InitializeRuntime`
  `maxHealthMultiplier`; the boss's `DebugHealthMultiplier` for the `tough` variant).
- Bursts per wave: `WaveManager.ResolveBurstCount` (playtest Q11).
- Rarity by stage: `CardService.ResolveStageRarityWeight` (Q31/Q42).
- The run save checkpoints at every stage start (`StageTransition.CheckpointStageEntry`), which is the
  Endless save point as it is.
- Main menu entries are data (`MainMenuFlowData`); routes and availabilities are append-only enums.

## 3 · Mockups

![Main menu - Endless locked and unlocked](img/endless_menu.jpg)

*Main menu.* Left: before the first won run the row is grey, with the hint "win a run to unlock".
Right: unlocked, with the best so far ("best: round 3 · Stage 2"). It sits under New Run, the same
size as the quiet rows.

![New Run page headed Endless](img/endless_newrun.jpg)

*Start.* The New Run page with its classes, start weapons and Sets tab, headed **ENDLESS**, with one
line saying what the mode is.

![In run - round banner and HUD](img/endless_round.jpg)

*In the run.* At each new round a banner "ROUND 3" (+25 % enemy health, +1 burst from round 3); the
wave block reads "ROUND 3 · FOUNDRY · WAVE 1 / 6". No story line.

![Records - Endless tab](img/endless_records.jpg)

*Records.* A fifth tab "Endless": furthest round, stage and wave, longest run, bosses beaten, and the
table of Endless runs. Endless runs do not appear in the Runs tab.

## 4 · Decisions (owner, 2026-11-17)

| # | Rule |
| --- | --- |
| Q17 | Unlocks after the **first won run**; own main-menu entry, greyed with a hint before. |
| Q47 | The entry opens the **New Run page headed "Endless"** (classes, start weapon, Sets tab). Skill tree and Ascension apply; same starting kit. |
| Q18 | Stages 1-5 loop, bosses included; ends only at death. |
| Q21, Q39 | Per round enemy **health +25 % of base** (additive: round 3 = +50 %, round 5 = +100 %); enemy **damage the same but only up to round 10** (x3.25), health keeps growing. From **round 3, one extra burst per wave**. |
| Q19 | **XP** as in a normal run, **+10 % per round from round 2**, no cap. |
| Q25 | **Nothing else counts**: no quests, no kills, no statistics of the main game, no class or clear achievements. |
| Q20 | The build carries over; towers are rebuilt per stage. |
| Q22 | Every boss gives a relic; when every relic is taken, a large amount of Scrap and XP instead. |
| Q43 | Round 1 rarity as a normal run; **from round 2 every stage uses the Stage 5 rarity**. |
| Q23 | Saved at every stage start; Continue resumes it like a normal run. |
| Q24 | Records tab "Endless"; the menu entry shows the best. |
| Q46 | **No story lines**; a "Round N" banner at each new round; boss intros without text. |
| Q26, Q40, Q41 | Five achievements (below), own group "Endless". |

### Achievements

| API | Round | EN | DE |
| --- | --- | --- | --- |
| `ACH_ENDLESS_5` | 5 | Overtime | Überstunden |
| `ACH_ENDLESS_10` | 10 | Night Shift | Nachtschicht |
| `ACH_ENDLESS_20` | 20 | Perpetual Motion | Perpetuum mobile |
| `ACH_ENDLESS_50` | 50 | The Forge Never Cools | Die Esse wird nie kalt |
| `ACH_ENDLESS_100` | 100 | Eternal Flame | Ewige Flamme |

**Since 0.4.4 (owner, 2026-12-26):** rounds 3, 5, 10, 15, 20. `ACH_ENDLESS_3` is Pilot Light / Zündflamme (the icon drawn for 100),
`ACH_ENDLESS_15` takes over The Forge Never Cools (the icon drawn for 50).

Description: "Reach round N in an Endless Run." / "Erreiche Runde N in einem Endless Run." - earned
when round N's first stage begins. Group colour white-hot, not hidden. Texts through
`personal-voice` and `anti-ai` before they go to Steamworks. Icons: painted through an OmniRoute
image model if one is available, otherwise composed from the set's frame and the Core crystal with a
ring of 1-5 lit segments. Uploaded to Steamworks with both pictures, **published together with the
build that contains Endless**.

Rounds 50 and 100 are long-term goals: 500 stages at round 100, and with the damage cap at round 10
the late rounds are a race of damage against health, not a wall. Whether a strong build reaches them
is checked up to round 10 with the autopilot and extrapolated; round 100 itself cannot be played
through.

## 5 · How it would be built

1. **Run save:** `RunSaveData` gets `IsEndless` and `EndlessRound` (appended fields). New Run from the
   Endless entry sets them; Continue reads them.
2. **The loop:** in `WaveManager.CompleteStage`, an Endless run on its final stage does not end - the
   round goes up and `AdvanceToNextStage` takes Stage 1 (`StageProgressionData.Stages[0]`). The
   weapon swap hold (Q2) and the "boss defeated" panel work as at any other stage change.
3. **Growth:** one `EndlessRules` class with the numbers (health +25 %/round, damage +25 %/round up
   to round 10, +1 burst from round 3, XP +10 %/round from round 2) - read by enemy and boss spawn
   (`InitializeRuntime` health multiplier, contact and projectile damage), `ResolveBurstCount`,
   `MetaRewardLedger.GrantExperience`. Tested in Edit Mode like the bursts.
4. **What does not count:** the same gate the tutorial uses (`IsTutorialRun` checks in
   `MetaRewardLedger`, `GameplayQuestTracker`, `AchievementTracker`, `WaveStatisticsRecorder`,
   `RunHistoryRecorder`) gets an `IsEndless` sibling - XP passes, the rest is skipped. Endless runs go
   to their own history list for the Records tab.
5. **Relics:** `CardService.TryGrantRandomRelic` returns false when none is left; the boss grant
   then pays Scrap and XP (amounts set in the stage reward data, measured with the autopilot).
6. **Rarity:** `ResolveStageRarityWeight` takes stage 5 when the round is 2 or more.
7. **Story:** `StoryDirector.IsSilent` includes Endless; the round banner goes through the wave
   presenter's existing banner.
8. **Menu:** `MainMenuRoute.Endless` and `MainMenuEntryAvailability.RequiresFirstWin` (appended);
   the entry is drawn greyed with its hint instead of hidden; the New Run panel takes a title
   override. Records: a fifth tab in `RecordsPanelView`.
9. **Achievements:** five entries in `Tools/achievements.json` and `AchievementLedger`, icons through
   `Tools/build_achievement_icons.py`, Steamworks after the owner's go.
10. **Autopilot:** a variant `endlessN` that starts an Endless run (god mode optional) and logs a
    `ROUND` line per round with enemy health, damage and burst count, boss times and XP.

## 6 · Open

- The Scrap and XP for a boss when the relics are used up: built as 60 Scrap and 250 XP per stage
  index (`EndlessRules.RelicFallback*`, the XP times the round's factor). **Measured 2026-11-18**
  (`endless boss 1`, god mode, every stage skipped to its boss, 22 rounds in 30 min): the relics ran
  out in round 2; from then on the fallback roughly doubles a round's XP - round 1 paid 3,752 XP,
  round 2 4,127, round 3 9,002, round 21 21,756; 307,000 XP by round 22, where the road to level 70
  is 204,930. A real round plays its waves (about 25 min instead of 75 s), so this is per round, not
  per hour. **Suggestion:** keep it; halve the fallback XP if Endless levels too fast in play.
- Whether rounds 50 and 100 are reachable: in the same run the bosses of round 21 (health x6) still
  died in 6-20 s, so in god mode the build outgrows the health curve; without god mode the limit is
  surviving enemy damage at x3.25 with an extra burst. Not measured without god mode yet.

## 7 · As built (2026-11-18)

- **Rules in one place:** `Gameplay/Waves/EndlessRules.cs` - health +25 %/round, damage +25 %/round up
  to round 10, one extra burst from round 3, XP +10 %/round from round 2, Stage 5 rarity from round 2,
  the relic fallback, the achievement rounds and `Score(round, stage, wave)` / `Decode`. WaveManager
  sets the active round; enemies, bosses, the player's and the Core's incoming damage, the burst count,
  XP and rarity read it there. Edit Mode tests: `EndlessRulesTests` (5).
- **Save:** `RunSaveData` `_isEndless`, `_endlessRound`, `_endlessBossesBeaten` (appended); Continue
  resumes a round where it was saved. History: `RunHistorySaveData._endlessEntries` with its own best
  (`BestEndless`, kept past the 50-entry limit); Endless runs never enter the Runs tab.
- **Loop:** after Stage 5's boss `AdvanceToNextStage` takes `Stages[0]`, raises the round, saves it,
  awards `ACH_ENDLESS_N` at rounds 5/10/20/50/100 and logs `[Endless] round N ...` in the Editor.
- **Gates:** quests, achievement tracking, statistics, card collection, weapon discovery, kill XP
  quests, elite Alloy and story lines skip an Endless run; XP passes (scaled), bosses pay XP.
- **Menu:** `MainMenuRoute.Endless` (index 8, appended) and `MenuEntry_Endless` after the Tutorial row.
  Deviation from 5.8: no new `MainMenuEntryAvailability` value - the route itself refuses before the
  first won run (a notification) and the row shows "win a run to unlock" in grey; once open it shows
  the best ("best: round 3 · Stage 2"). Confirming opens the New Run page titled ENDLESS.
- **HUD and summary:** "ROUND N · " before the stage in the wave block; a round banner at each new
  round ("ROUND 3 · enemies +50 % · one more burst"); the run-end summary "ENDLESS · ROUND N" with
  round and stage, time, kills, bosses beaten, loadout, XP and the best Endless run.
- **Records > Endless** (fifth tab): tiles furthest round, reached there, longest run, bosses beaten,
  Endless runs, global place; Left / Right (or a click) switches the table between your runs, Global
  and Friends.
- **Steam leaderboard `ENDLESS_FURTHEST`** (`SteamPlatform`, player builds only): found or created at
  start, the score uploaded at every Endless run's end (kept best, details: active seconds, bosses),
  Global top 10 plus your own place and your friends downloaded when the tab opens (at most every
  10 s). In the Editor the tables say "Steam is not active".
- **Achievements:** five entries in `Tools/achievements.json` (group "endless", white-hot), prompt
  pages, pictures generated through OmniRoute and built into the 256 x 256 pairs. Not in Steamworks
  yet; they go up with the Endless build (owner's publish).
- **Autopilot:** `endless boss 1` - see CLAUDE.md.
