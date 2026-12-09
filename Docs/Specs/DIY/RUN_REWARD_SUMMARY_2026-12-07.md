# The reward overview after a run — proposal, 2026-12-07

**Roadmap 0.5:** *"Belohnungs-Übersicht nach dem Run"* (Backlog "Meta Progression": "Belohnungszufuhr aus
echten Post-Run- und Gameplay-Ergebnissen über die bestehenden Reward-Hooks hinaus weiter ausbauen").

**Owner decisions 2026-12-07 (for 0.3.0):** R1 yes; R2 a page in the pager; R3 yes, one line, only when
reachable.

Status: **R1-R3 built in 0.3.0** (2026-12-08, slice 17 P9-P11): news and reward totals survive Continue, Rewards page by
source, next-goal line (Alloy upgrades not counted). Boss XP outside Endless now takes Heat too (owner 2026-12-08).

## 1. Finding (checked in code, 2026-12-07)

`RunOverlayView`'s run summary already shows, after a win or a loss:

- title, stat tiles, the loadout with tier colours;
- **earnings** (Alloy, SP, Core Shards …) with their tones;
- the **XP bar** from where the run started to where it ended, ~1.5 s fill, a flash per level gained
  (playtest 2026-11-17, Q5/Q38);
- **"New this run"** (`RunNews`): quests completed, achievements, first-time cards, discovered weapons,
  newly unlocked classes, Core Logs, the second weapon slot (playtest 2026-11-18, Q11/Q22);
- a **damage page** per weapon slot and tower (`RunDamageLedger`, View / I).

So the roadmap card describes something that was built in 0.2.6-0.2.9.

## 2. What is left

1. **News lost on Continue.** `RunNews` keeps its list in memory; its own shortcut comment says a
   Continue takes a new snapshot, so everything unlocked before the quit is missing from the summary.
   Fix: keep the list in `RunSaveData` (three string lists and a counter), written when an entry is added.
2. **Where the rewards came from.** Earnings are totals. A line per source would answer "why did I get
   140 Alloy": stages cleared, bosses, Heat bonus, untouched-wave bonus, quests. The numbers already pass
   through the reward hooks; they only need to be recorded with a label (same pattern as `RunDamageLedger`).
3. **Next goal.** One line under the XP bar: the cheapest thing the player can now buy (a Progression node
   or Unlock they can afford), or the nearest quest with its progress. Turns the summary into a reason to
   start the next run.

## 3. Decisions

| # | Question | Recommendation |
| --- | --- | --- |
| R1 | Persist news across Continue? | **Yes** (it is the shortcut the code already names) |
| R2 | Source breakdown as a third page or inline? | **A page** in the existing pager (damage page pattern), so the first screen stays short |
| R3 | "Next goal" line? | **Yes, one line**, only when something is affordable or a quest is within 25 % of done |

## 4. Test

Edit Mode: `RunNews` round-trip through `RunSaveData`. Autopilot: `hints lose 1` already fills nine sample
news entries; a Continue mid-run in the autopilot (quit + Continue) then checks the list survives.

## 5. Build order

R1 (small, fixes a real loss), then R2, then R3.
