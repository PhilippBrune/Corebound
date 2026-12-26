# Menus and HUD

Current as of 0.4.4 (2026-12-26).

## What it is for

The menus lead a player from the title to a run and back, and show what the profile has earned. The combat HUD
answers four questions without a look away from the fight: how am I, how is the Core, how far is the wave, how much
Scrap do I have. What the screens offer is described in the other specs; this one covers their form and flow.

## Rules

### Start of the game

- Logo intro (`MainMenuLogoIntro`): 2.5 s, once per session, skippable after 0.15 s with any press. The press does not
  also count as "Press Start".
- "Press Start" shows once per session, not after coming back from a run.
- The very first start asks for a profile name.
- After a session that crashed, a notice says so (`CrashReporter`).

### Main menu

One column. Up and Down walk it, Left and Right switch the profile. Order from `MainMenuFlow_Default`:

| Row | Note |
| --- | --- |
| Continue | only with a saved run; shows stage, wave, class, weapons and time |
| New Run | says when a new class was unlocked |
| Endless | grey until the first won run, then shows the best result |
| Co-op | opens the lobby, see [Coop](Coop.md) |
| Progression | shows how many things can be bought |
| Records | shows how many cards were collected |
| Settings | see [Input and Settings](Input_and_Settings.md) |
| Profile | three profiles |
| Quit | asks once and says whether the run is saved |

- Top right: the profile's class portrait, name and level (or Temper), with the version under it. A click opens Profiles.
- I or View opens "What's new" (`ReleaseNotes`); a dot marks unread notes.
- F9 and F10 pick the start stage in the Editor and in development builds only.

### New Run

- Five class cards and a Random card. LB / RB or Q / E change the class. A locked class shows how to unlock it and
  cannot start.
- Weapon grid with three columns. The stat block already includes the profile's upgrades and skills.
- I or View shows the weapon sets. Up from the top row reaches the Heat chip, once the class has unlocked Heat 1.
- If a run is saved, the header warns that it will be replaced.
- A profile's first New Run shows the premise, then asks once: "Guided" or "Start directly". Endless does not ask.

### Progression and Records

| Screen | Tabs |
| --- | --- |
| Progression | Unlocks, Upgrades, Map, Ascension, Quests |
| Records | Runs, Cards, Core Logs, Credits, Endless |

- Upgrades: list on the left, tracks in the middle, detail on the right.
- Runs: six tiles, the last six runs, the best run.
- Cards: a grid with 11 columns, filters for rarity and group. Uncollected cards are blurred. A click or A opens a card at
  full size; Left and Right step through. Team cards do not count for the total.
- Endless: own results and the Steam board, global and friends.
- Contents: [Progression](Progression.md), [Endless and Heat](Endless_and_Heat.md),
  [Story and Tutorial](Story_and_Tutorial.md).

### First-open hints

The first time a profile opens one of 11 screens, a short card explains it (`ScreenHints`): New Run, Progression, Records,
Settings, Profiles, reward, shop, tower building, loadout, team cards, pause. Confirm, Cancel or a click closes it.

### Combat HUD

`CombatHudPresenter`, places for 1920 x 1080. HUD Scale grows each group from its own corner.

| Group | Place | Shows |
| --- | --- | --- |
| Vitals | top left | player and Core bar with percent, stage, wave, Heat or Endless round |
| Wave block | top centre | enemies left, boss state, announcements, the next gates |
| Economy | top right | Scrap; under it the payouts of Scrap cards |
| Intermission bar | bottom right | countdown ring and the keys for Continue, Build and Weapons |
| Weapons | bottom left | six slots with tier frame, ammunition, reload sweep, set marks |
| Notifications | under the wave banner | one line for 3 s |

- The Core bar is amber below 60 % and red below 30 % (`CoreData_Default`).
- Scrap payouts: at most two lines. Equal ones within 2 s are merged; a line lasts 4 s. Hidden during reward and shop.
- The shield badge beside the vitals shows its recharge ring, the seconds and the number of copies.
- Rings in the world (`VitalsRingPresenter`): 48 segments around the Core; an arc at the player below full health or for
  2 s after a hit.
- Below 25 % health the screen edge pulses red once a second (`LowHealthVignette`). In local co-op each player has an edge colour
  (P1 red, P2 cyan, P3 yellow), and the edge is split when several players are low.
- Notifications wait while another screen is open (reward, shop, weapon panel, build browser, tower card, relic, boss intro,
  pause, run end, Endless market). Afterwards up to four waiting lines show together, with "+N more", for 4 s.

### Pause

Pause freezes the game. In co-op it ends only when everyone has confirmed, see [Coop](Coop.md).

| Tab | Shows |
| --- | --- |
| Perks | cards by type with their count, relics last; seven rows, scrollable |
| Player | class, its passive, current values |
| Towers | built towers |
| Settings | the main menu's Settings screen |

- "Leave run…" keeps the save for Continue.
- "End run…" sits in the same dialog. It ends the run as finished, without the death penalty.
- I or View over a reward or shop opens the Player tab and goes back to the choice.

### Run end

Tabs: Summary, Damage Split, New this run, Rewards. LB / RB or a click changes them. Buttons: Try Again (same class,
Heat and mode, at once) and Main Menu.

- The XP bar fills in 1.5 s and flashes at each level. A line names the next goal.
- Damage Split: one row per source with a thin bar for hit, critical, burn, poison, bleed and shock. Local co-op shows one
  column per player.

### Quitting

`QuitScreen` runs for the menu, the window's X and Alt+F4.

- First frame: "Saving your Works ...". Second frame: all saves are written. Then "Saved. Safe to close." for a moment.
- If a save fails, A tries again and B quits anyway. A second window X also quits anyway.
- After 8 s the game closes in any case, except while a failed save waits for an answer. A window without focus saves and closes at once.

### Layers and canvases

| Layer | Base order | | Single canvases | Order |
| --- | --- | --- | --- | --- |
| Background | 0 | | low health edge | 89 |
| HUD | 100 | | Core alerts | 90 |
| Overlay | 200 | | reticle | 400 |
| Blocking overlay | 300 | | quit screen | 1000 |
| Menu | 400 | | first-open hints | 5000 |
| System | 500 | | brightness | highest possible |

- Every canvas scales from 1920 x 1080 with match 0.5. Main menu panels shrink to fit 96 % of the canvas (`UIPanelFit`).
- HUDCanvas, RewardCanvas, ShopCanvas and OverlayCanvas are scenes loaded on top of `SampleScene`. The scene file owns
  positions, anchors and sizes. Presenters only find elements and fill in missing sprites.
- Lists, grids, tooltips, world prompts, the main menu, the run overlay and the relic choice are built in code, because
  their content is counted at runtime.
- Colours, wells, chips and text styles come from `MenuKit`. Numbers follow the game's language, not the PC's (`GameCulture`).

## Where it lives

| Class or asset | Role |
| --- | --- |
| `MainMenu.unity`, `MainMenuFlow_Default` | scene and row order |
| `MainMenuCanvasPresenter`, `MainMenuRouteTargetController` | draws the menu; routes and starts runs |
| `MainMenuCardsView`, `RecordsDashboardView`, `RecordsCardOverlay` | New Run; Records |
| `MetaProgressionRouteTargetController` | Progression |
| `UIManager`, `UIManagedPanel`, `UIPanelLayer` | layers and open panels |
| `AdditiveCanvasSceneLoader` | loads the canvas scenes and says when they are ready |
| `CombatHudPresenter`, `WeaponHudPresenter`, `VitalsRingPresenter`, `HudPayoutFeed` | HUD |
| `NotificationPresenter`, `NotificationStyle_Default` | messages |
| `WaveStatePresenter`, `RunOverlayView` | pause and run end: state and input; drawing |
| `GameplayTimeScaleGuard` | the only place that stops time |
| `RelicChoicePresenter`, `BossHudPresenter` | relic choice; boss bar |
| `Editor/HudLayoutTool`, `CardScreenLayoutTool`, `OverlayCanvasSceneBaker` | write layouts into the canvas scenes |

## Decisions

- Every screen can be used with a gamepad alone and tells the current device's keys.
- One settings screen in the game; the pause menu shows the same one.
- Canvas layout belongs to the scene files, so it can be edited by hand and code never moves it back.
- 2026-10-21: the HUD is four groups at the edges, so the middle stays free for the fight.
- 2026-12-26: the tutorial has no menu row; a new profile is asked once, later it is in Settings > Controls.
- 2026-12-26: the menu column keeps one size with and without Continue.
- 2026-12-26: Upgrades is a list, and Records opens a card at full size.

## Limits and traps

- Additive scenes are not there when `LoadScene` returns, nor in that frame's `Start()`. Bind in `CanvasSceneReady`.
- `Destroy()` waits until the end of the frame. Rename or switch off the old object before building a new one with
  the same name.
- A HUD image without a sprite in the scene is on purpose; it gets one at runtime. A partial re-init shows it white.
- Running a layout tool again replaces hand edits in that canvas scene.
- `MenuKit` panels let clicks through. The main menu therefore ignores clicks while a route, notes, a notice, the intro
  or the lobby is open. A new full-screen panel must join that check.
- Hidden old status labels stay in the HUD scene because `WaveStatePresenter` still writes them and the autopilot reads them.
- Anything that freezes time must go through `GameplayTimeScaleGuard`; hit stop is ignored while it holds.
- The quit screen has not been seen in a player build with Alt+F4 or in frameless mode.
