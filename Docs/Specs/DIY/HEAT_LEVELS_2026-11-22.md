# Heat - harder runs after a win, 2026-11-22

**Owner request (playtest 2026-11-22):** *"Entwickel einen 'Slay the Spire 2 Ascension Levels'-ähnlichen
Schwierigkeitsmodus. Also nach erfolgreichem Durchspielen gibt es neue schwierige Runs."*
Asked back the same day: a spec first, built after the owner's go.

**Status:** **built 2026-11-23** (owner: every recommendation, H1-H8). Section 8 says what landed.

Evidence: `MetaProgressionSaveData` (per-class records, `AscensionRank` - the Paragon track's name),
`CharacterUnlockRules`, `RunSaveData`, `WaveManager` (bursts, elites), `EconomyService` (prices),
`CardRewardController` (three cards), `StageData` (Core health), Vision section 7 (runs are 45-60 min).

---

## 1 · What is there

- A won run ends the climb: the next run is the same five stages at the same strength. Only the
  permanent progression (skill tree, Upgrades, the Paragon track) makes the second win easier.
- The word **Ascension** is taken: it is the endless Paragon track past the level cap (Vision 13).
  A difficulty ladder needs its own name, or two different things share one word.
- Per class the save already keeps whether the class has won (`ACH_CLEAR_*`, the class records), so a
  ladder per class has a place to live.

## 2 · The idea in one paragraph

After the first won run with a class, that class unlocks **Heat 1**. Winning on Heat N unlocks Heat
N+1, up to **Heat 10**. Each level adds one rule and keeps every rule below it, so Heat 10 is all ten
at once. The New Run page picks the level (Left/Right on a Heat chip, like the class); the run shows it
in the HUD and the summary, the Records list it per run, and each level pays a little more XP.

## 3 · Mockup

![New Run with the Heat chip, and the summary of a Heat 4 run](img/heat_levels.jpg)

*New Run:* the Heat chip under the class, with the level's new rule spelled out and the ones below it
listed small. *Run end:* "RUN WON · HEAT 4" and "Heat 5 unlocked for the Vanguard".

## 4 · The ten levels (proposal)

Each rule uses a dial the game already has; none needs a new system.

| Heat | Adds | Dial |
| --- | --- | --- |
| 1 | Elite waves come earlier: every stage has one more elite wave | wave data, `WaveManager` elite flag |
| 2 | Enemies have +10 % health | the spawn health multiplier Endless uses |
| 3 | The Core starts every stage at 85 % | `RunPersistenceController` stage entry |
| 4 | Shop and tower prices +15 % | `EconomyService` price multiplier |
| 5 | Bosses have +25 % health and use their signature 20 % more often | `BossSignatureRunner` cooldown |
| 6 | Card rewards offer two cards instead of three | `CardRewardController` |
| 7 | One more burst per wave from Stage 3 on | `WaveManager.ResolveBurstCount` |
| 8 | Healing is halved (Field Dressing, Leech Rounds, Core regen between waves) | `PlayerSupportRules` |
| 9 | Enemies deal +15 % damage | the damage multiplier Endless uses |
| 10 | The Stage 5 boss opens in its second phase | `BossRuntimeController` start phase |

Reward: **+5 % XP per Heat level** on everything the run pays (Heat 10: +50 %), and a Heat column in
Records. Two achievements, **Heat 5** and **Heat 10** with any class - only with the owner's go, and
published with the build that has Heat, like Endless.

## 5 · Decisions

| # | Question | Recommendation |
| --- | --- | --- |
| H1 | Name | **Heat** ("Hitze") - fits the forge, is short on a chip, and does not clash with Ascension (the Paragon track). |
| H2 | Per class or for the whole profile | **Per class**, like Slay the Spire: every class climbs its own ten levels, so a new class is a new climb. |
| H3 | How many levels | **10**, the ten rules above. |
| H4 | Which rules | the table in section 4, in that order. |
| H5 | Reward | **+5 % XP per level**, nothing else - Heat is the reward for players who want it, not a requirement. **Changed 2026-12-09 (owner, PLAYTEST_2026-12-09 D1):** a death now costs XP too - it takes back 3 % of the run's XP per Heat level, at most 30 %, XP only, never below the start of the current level (no level lost); Heat 0 none. "End run" from the pause menu pays no malus. Built in 0.3.1: `HeatRules.ApplyDeathMalus`, Rewards-page row `RewardSource.DeathMalus`. Endless has no Heat (H7), so it has no malus. |
| H6 | Unlock | Heat 1 after the class's first win; Heat N+1 after a win on Heat N. A lower level can always be picked again. |
| H7 | Endless | **No Heat in Endless** - Endless has its own climb (rounds); one at a time keeps both readable. |
| H8 | Tutorial and Steam | Not in the tutorial run. Achievements Heat 5 / Heat 10 only after your go. |

## 6 · How it would be built

1. **Save:** `MetaProgressionSaveData` gets a per-class "highest Heat unlocked" list (appended, like the
   seen classes); `RunSaveData` gets the run's Heat level (appended).
2. **Rules in one place:** a `HeatRules` class like `EndlessRules` - `IsActive(level, rule)`, the
   numbers above - read where each dial already lives. Edit Mode tests for the ladder (each level
   includes the ones below, unlocks step by one).
3. **New Run:** a Heat chip under the class (Left/Right while it is focused), locked levels shown with
   "win Heat N to unlock"; the premise and the guided-run row unchanged.
4. **HUD and summary:** "HEAT 4" beside the stage name; the summary title and the "Heat 5 unlocked"
   line in the "New this run" row.
5. **Records:** a Heat column in the Runs table and the best Heat per class on the Records tiles.
6. **Autopilot:** a `heatN` variant that plays at that level and logs every rule as it applies;
   `campaign` runs at Heat 0, 5 and 10 to see whether 10 is winnable with a strong build.

## 7 · Open

- Whether Heat 10 is beatable at all with a full skill tree is measured with the autopilot before the
  numbers are fixed.
- Heat 10's "boss opens in phase two" depends on the boss fights staying as they are (BOSS_ATTACKS).

## 8 · As built (2026-11-23)

- **Rules:** `HeatRules` - the ten dials of section 4, `Has(rule)` keeps every level below, +5 % XP a
  level on everything the run pays. Heat is 0 in the guided run and in Endless.
  - 1: the stage's first wave without an elite (wave 2 at the earliest) gets one: the first enemy of
    its last burst wears the stage's elite modifier.
  - 3: a stage starts with the Core at no more than 85 % (a new run too).
  - 4: every price through `EconomyService` (shop, towers).
  - 8: the player's heals (Field Dressing, Leech Rounds) and the Core's regeneration between waves;
    a paid Core repair is unchanged.
  - 10: the Stage 5 boss starts in its second phase, at full health.
- **Ladder:** `MetaProgressionSaveData` keeps the highest Heat per class; a win on Heat N unlocks
  N + 1 (`RecordHeatWin`), the run end's "New this run" row says "HEAT 5 unlocked for the Vanguard".
- **New Run:** the Heat chip under the class - Up from the top row of weapons, Left / Right, Down
  back, Confirm starts; a click steps it. The level's rule on the chip, the ones below it small, and
  the XP bonus. Only a class with Heat 1 unlocked shows it.
- **In the run:** "HEAT 4" before the stage name in the HUD, "RUN WON · HEAT 4" on the summary; the
  run save keeps the level, so Continue plays on.
- **Records:** the Runs table's result chip reads "WON · H4"; the "deepest stage" tile shows the best
  Heat won once there is one.
- **Autopilot:** `heatN` starts the run on Heat N whatever the ladder says; a `HEAT` line a stage
  lists every dial.
- **Tests:** `HeatRulesTests` (each level keeps the ones below, Heat 10, the ladder per class).
- **Seen:** `heat10 boss 1` (2026-11-23) - the Stage 5 boss opened in "Final Protocol" at full health.

**Deviations:** the Heat column is the result chip's "· H4" rather than a column of its own, and the
Records tile shows the best Heat won with any class - the run history keeps no class, so a best per
class needs that first.

**Achievements (owner, 2026-11-23):** not Heat 5 / 10 but **Heat I-X** - one per level, earned when
**every class** (all five) has won a run on that level (`AchievementLedger.HeatId`,
`MetaProgressionSaveData.HighestHeatWon`). Drawn emblem icons - a crucible heating from ember red (I)
to white-hot (X) - by `Tools/build_achievement_icons.py`; prompts for painted versions in
`Docs/AI/AchievementIconPrompts/ACH_HEAT_*.md`. In co-op, a win counts for every class in the run.
