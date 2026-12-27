# Endless and Heat

Current as of 0.4.4 (2026-12-26).

## What it is for

Two ways to go on after the first won run. **Endless** loops the five stages until the player or the Core falls. **Heat**
makes a normal run harder in ten steps, per class. They never combine.

## Rules

### Endless

Numbers: `EndlessRules`.

- Unlocked by the first won run. Before that the menu row is grey and says so. The row opens the New Run page, headed
  Endless.
- Stages 1 to 5 repeat, bosses included. The round goes up after the Stage 5 boss. The build stays; towers are built anew
  on each stage as in a normal run.

| Per round | Value |
| --- | --- |
| Enemy and boss health | +25 % of the base value, no limit |
| Enemy damage | +25 % of the base value, up to round 10 |
| Enemy count | +20 %, at most x4 (round 16) |
| Bursts | one more per wave from round 3 |
| XP | +10 % from round 2 |
| Card rarity | the Stage 5 chances on every stage from round 2 |

- Every boss gives a relic. When all are held, it pays 60 x stage Scrap and 250 x stage XP instead.
- Scrap income has no stage factor in Endless.
- Endless pays XP and nothing else: no Alloy, quests, class or clear achievements, card collection or statistics of the
  normal game. The Core does not speak.
- Five achievements of its own: rounds 3, 5, 10, 15 and 20, earned when the round begins.
- The run is saved at every stage start and can be continued.
- **Score:** round, then stage, then wave. The best shows on the menu row, in Records and on the Steam leaderboard
  `ENDLESS_FURTHEST` (global and friends). Co-op runs go to `ENDLESS_FURTHEST_COOP`, which no screen shows yet.

### The round market

Opens between two rounds with the game paused. Numbers: `EndlessMarket`.

| Offer | Price | Effect | Per visit |
| --- | --- | --- | --- |
| Reforge | 120 Scrap | swaps a held relic for a new one; when all are held, evolves one | once |
| Overclock | 160 | +10 % damage on the top-level tower with the fewest steps | once |
| Temper | 200 | +8 % damage on the Legendary weapon copy with the fewest steps | once |
| Fortify | 150 | Core maximum health +5 % | any number |

- Reforge, Overclock and Temper cost 40 % more with each round after round 2. Fortify costs 50 % more after each purchase.
- Temper steps belong to the slot and weapon and follow the copy when two slots swap. They are lost when it is sold or merged.
- Scrap left when the run ends becomes XP at 4 to 1, without the round bonus.
- This Temper has nothing to do with the Temper levels past level 70 ([Progression](Progression.md)).

### Heat

Numbers: `HeatRules`. Each class has its own ladder. The first win with a class opens Heat 1, a win on Heat N opens N + 1,
up to 10. A lower level can always be picked. Each level keeps the rules of the levels below it.

| Heat | Adds |
| --- | --- |
| 1 | One more elite wave a stage: the first wave without an elite, from wave 2 |
| 2 | Enemies +10 % health |
| 3 | The Core starts each stage with at most 85 % health |
| 4 | Shop, tower, weapon upgrade and repair prices +15 % |
| 5 | Bosses +25 % health, signature attacks 20 % more often |
| 6 | Card rewards offer two cards |
| 7 | One more burst per wave from Stage 3 |
| 8 | Healing is halved: Field Dressing, Leech Rounds and the Core's regeneration, not the paid repair |
| 9 | Enemies +15 % damage |
| 10 | The Stage 5 boss opens in its second phase |

On every level:

- **XP** +5 % per level on everything the run pays.
- **Shop prices and rerolls** +5 % per level (`ShopPricePerLevel`), on top of the 15 % of Heat 4. Tower, upgrade and repair
  prices only take the 15 %.
- **Death costs XP:** 3 % of the run's XP per level, at most 30 %. A level is never lost, because the loss stops at the start
  of the current level. "End run" in the pause menu costs nothing. The loss is its own row on the Rewards page.

A co-op win counts for every class in the run. The HUD, the run end and the Runs table show the Heat. Ten achievements: a
win on each Heat with every class.

## Where it lives

| Part | Place |
| --- | --- |
| Endless numbers, score | `Gameplay/Waves/EndlessRules` |
| Market prices and steps | `Gameplay/Waves/EndlessMarket` |
| Market screen | `UI/Gameplay/EndlessMarketPresenter` |
| Heat numbers, death cost, rule texts | `Gameplay/Waves/HeatRules` |
| Loop, bursts, elite wave, Core cap | `WaveManager` |
| Highest Heat per class | `MetaProgressionSaveData` |
| Round, Heat and market steps of a run | `RunSaveData` |
| Endless history, best run | `RunHistorySaveData` |
| Leaderboard | `SteamPlatform` |
| Tests | `EndlessRulesTests`, `HeatRulesTests` |

## Decisions

Endless:

- Its own menu row after the first win; it ends only by death (2026-11-17).
- Damage stops growing at round 10 and health goes on, so late rounds are a race against health and not one-hit deaths
  (2026-11-17).
- XP only, so that Endless does not replace normal runs for quests and Alloy (2026-11-17).
- The market, Fortify and the XP bank give late Scrap a use; Endless only (2026-11-22).
- Achievement rounds 3, 5, 10, 15 and 20, because 50 and 100 were out of reach (2026-12-26).

Heat:

- The name is Heat, because Ascension already means the bonuses past level 70 (2026-11-22).
- Per class, so that each class is a new climb (2026-11-22).
- No Heat in Endless or in the guided run (2026-11-22).
- The only reward is XP; Heat is for players who want it (2026-11-22).
- Dying costs XP by Heat level, ending a run on purpose does not (2026-12-09).
- Shop prices rise with Heat (2026-12-26). The 5 % per level is a starting value the owner still has to judge.

## Limits and traps

- Endless multipliers count from the base value and do not compound: round 5 is +100 % health.
- The enemy count is limited at x4 to keep the frame rate (`shortcut` in `EndlessRules`).
- The Heat level is 0 in Endless and in the guided run. Ask `HeatRules` for a rule, do not compare the saved number.
- The market is a list and not card faces, because its offers have targets (a relic, a tower, a weapon copy).
- New per-run steps must be stored in `RunSaveData`, or Continue loses them.
- Whether Heat 10 can be won, and how far a real player gets in Endless, has not been measured.
