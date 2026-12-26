# Story and Tutorial

Current as of 0.4.4 (2026-12-26).

## What it is for

A light story told by the Core in one or two lines at a time, and a guided first run that teaches the controls and systems
inside a normal Stage 1. Neither may get in the way of play: a player who skips everything misses no rule.

## Rules

### The story in short

The makers built the **Works**, a buried factory, to rebuild a dead world, and put its last seed into a **Core**. The makers
are gone and the machines have forgotten their purpose. The player is a **Binder**, bound to the Core. When it breaks it
brings the Binder back, and the descent starts again: Foundry, Reactor Depths, Salvage Fields, Cryo Vaults, Core Nexus. The
bosses are machines still following old orders, and Binders the Core lost. In the end the Core takes root, and a second Core
wakes further down.

All texts are in `StoryData_Default.asset`, English and German side by side.

### When the story speaks

| Moment | What shows |
| --- | --- |
| First New Run of a profile | premise page "The Core" |
| Stage start | one line; the first enemies wait for it |
| Boss arrival | one line; the boss's landing waits for it |
| Boss defeat | Stages 1 to 4: a "boss defeated" panel with the line, which holds the stage until Confirm (at least 2 s); Stage 5: one line |
| Core at 50 % and at 25 % | one line each, once a stage |
| Run lost | one of four lines |
| Run won | the ending the first time, later one line |

- A line stays 3.2 s plus 0.045 s per character, 7 s at most. At most one line waits; a newer one replaces it.
- Confirm skips the arrival lines of stage and boss.
- After a boss the order is: card, relic, loadout, then the panel.
- The Core is silent in the guided run and in Endless.
- In the fight itself only the two hurt lines may play.

### Ending and credits

- The first won run shows the **ending** "Roots" (five lines) once per profile.
- After every won run the **credits** roll. Holding a confirm or cancel button for 1 s skips them.
- Beside the text run pictures of the run just won: up to two combat waves per stage and each boss, 15 at most
  (`RunMoments`). They live in memory only. The shipped `credits_0N.jpg` appear only if the run has none, for example after
  Continue.
- The credits name the use of AI and third-party work. They can also be read in Records.

### Core Logs

13 short texts in Records. A locked log shows its condition. Conditions are read from the save (`CoreLogRules`).

| Log id | Unlocked by |
| --- | --- |
| premise | always |
| seed | the first run |
| doors | Stage 1 boss |
| memory | level 5 |
| defences | a tower at its highest level |
| fuel | Stage 2 boss |
| blueprint | 3,000 Scrap earned in one run |
| parts | Stage 3 boss |
| marked | 50 elites defeated |
| cold | Stage 4 boss |
| why | level 30 |
| roots | the first won run |
| cycle | Temper level 1 |

### The guided run

- **How it starts:** the first New Run of a profile shows the premise and then asks once: "Guided run" or "Start directly".
  The question does not come if the profile has already finished a guided run. Cancel leaves both pages for the next New
  Run. Later it starts from Settings, Controls.
- It is a normal run on Stage 1 with the same systems. It ends after the Stage 1 boss.
- It pays no XP, Alloy or SP, counts for no quest and is not in the history. It earns only its own achievement.
- It always plays the stage's first layout, never mirrored, without barricades and with fixed gates.

Steps, in `TutorialSequence_Default.asset`:

| # | Step | Shown in | Holds the sequence |
| --- | --- | --- | --- |
| 1 | Move | combat | yes |
| 2 | Shoot | combat | yes |
| 3 | Collect Scrap | combat | yes |
| 4 | Defend the Core | combat | yes |
| 5 | Choose a card | card reward, no panel of its own | yes |
| 6 | Build a tower | Intermission | yes |
| 7 | Open the weapon loadout | Intermission | no |
| 8 | Raise the Core Guard | combat | no |
| 9 | Repair the Core | Intermission | no |

- A step opens a panel that pauses the game, then leaves a short prompt at the bottom until the action is done.
- A panel never opens over the card reward or the shop. It waits until they close.
- Finishing all steps or clearing the stage marks the tutorial as seen.

## Where it lives

| Part | Place |
| --- | --- |
| Texts | `Assets/ScriptableObjects/Story/StoryData_Default.asset`, class `StoryData` |
| When a line plays, ending, run pictures | `Scripts/Story/StoryDirector` |
| Credits and `RunMoments` | `Scripts/Story/CreditsRoll` |
| Log conditions | `Scripts/Story/CoreLogRules` |
| Voice line and ending canvas | `OverlayCanvas.unity` (`CoreVoiceCanvas`, `EndingCanvas`) |
| Hurt thresholds | `CoreData` (`_hurtLineFirstThreshold`, `_hurtLineSecondThreshold`) |
| Premise page and guided question | `MainMenuRouteTargetController`, `MainMenuCardsView` |
| Tutorial flow | `Gameplay/Tutorial/TutorialService`, `TutorialBeatPresenter` |
| Tutorial steps | `Assets/ScriptableObjects/Gameplay/Tutorial/` |
| Mark on the run | `RunSaveData.IsTutorialRun` |

## Decisions

Story:

- The Core tells the story, because it turns the thing you defend into a character (2026-09-30, S2-1).
- Premise, short lines, one ending and optional Core Logs; no companion that talks through the run (2026-09-30, S1-2, S4-1).
- Classes have no story (2026-09-30, S3-2).
- The premise shows once per profile and can be read again as the first log (2026-09-30, S5-1).
- The two hurt lines are the only exception to "no text in combat" (CORE_PROTECTION_FEEL, P2-1).
- Credits roll after every won run, with music and pictures (2026-11-30), and with the run's own pictures (2026-12-22).

Tutorial:

- It uses the normal systems in a real Stage 1, no separate mode.
- It pays nothing, so it is never the better way to earn (2026-09-22).
- Asked once on the first New Run, afterwards only in Settings; the main menu row is gone (2026-12-26, G14).

## Limits and traps

- German text is stored beside the English one. An empty German field falls back to English without a warning.
- The credits pictures are lost on Continue, because they are not saved.
- A tutorial step waits for normal game events. Tutorial code adds nothing to combat, player or tower code.
- The premise and the guided question open and close on Confirm. Whatever opens in the same press must check the frame, or
  the press goes through both pages.
- Agents cannot hear the credits music or the victory sting.
- No first-time player has been watched playing the guided run.
