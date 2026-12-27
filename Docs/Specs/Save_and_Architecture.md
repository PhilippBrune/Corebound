# Save and Architecture

Current as of 0.4.4 (2026-12-26).

## What it is for

How the project is built, how its parts talk to each other, and what is written to disk. A player must be able to quit at any moment and lose at most the current fight. Data in the saves must survive every update.

## Rules

### Structure

- Unity 6.3 LTS (6000.3.10f1), URP 2D, C#, Windows only, DirectX 11.
- One compilation unit: no `.asmdef`. `Assets/Scripts` becomes `Assembly-CSharp`, `Assets/Editor` becomes `Assembly-CSharp-Editor`.
- Numbers and texts of the game live in ScriptableObjects under `Assets/ScriptableObjects`. Code reads them.
- Systems talk through static C# event classes and do not call each other for side effects.
- Text shown to players is resolved by `LocalizationService.Resolve(en, de)`. A data field `_x` has a sibling `_xDe`; an empty German field shows English.

| Folder in `Assets/Scripts` | Holds |
| --- | --- |
| `Gameplay/Combat`, `Player`, `Weapons` | fighting, hits, statuses, projectiles, loadout |
| `Gameplay/Cards`, `Relics`, `Shop`, `Economy`, `Resources` | build choices and Scrap |
| `Gameplay/Enemies`, `Bosses`, `Waves`, `Arena` | what the player fights and where |
| `Gameplay/Towers`, `Tutorial`, `Coop`, `Coop/Online` | towers, guided run, co-op |
| `Gameplay/Shared` | arena building, art loading, layout data, helpers |
| `MetaProgression` | classes, skill trees, upgrades, quests, achievements |
| `SaveSystem`, `Settings`, `Platform`, `Input`, `Audio`, `Story`, `UI` | the systems of the same name |

### Scenes

| Scene | Role |
| --- | --- |
| `MainMenu` | menu, Progression, Records, Settings, co-op lobby |
| `SampleScene` | the run |
| `RewardCanvas`, `ShopCanvas`, `HUDCanvas`, `OverlayCanvas` | loaded on top of the run; `OverlayCanvas` holds boss HUD, notices and relic reveal |

- `AdditiveCanvasSceneLoader` loads the four canvas scenes when `SampleScene` loads. The layout in those scene files is the truth: presenters find elements and fill them, and never set positions or sizes.
- Presenters connect in `CanvasSceneReady`, not in `Start()`. While `IsScenePending` is true they wait and do not build a replacement.

### Events

| Class | Tells |
| --- | --- |
| `CombatEvents` | damage taken, status applied, something died |
| `WeaponEvents` | weapon fired |
| `EnemyEvents` | attack started |
| `BossEvents` | spawned, phase changed, heavy attack, helpers called, enraged, defeated |
| `WaveEvents`, `StageEvents` | wave started and completed, intermission, stage complete |
| `ShopEvents`, `RelicEvents` | shop opened, bought, declined, closed; relic found |

On an online client the host's hits are only drawn. No combat event is raised there, or cards, quests and the damage list would count them twice.

### Main classes of a run

- `WaveManager` is the run's state machine: wave, reward, shop, intermission, boss, next stage, end.
- `StageTransitionCoordinator` rebuilds the world for a new stage and pays the stage start bonus.
- `WaveStatePresenter` shows the state on the HUD.
- `GameplayTimeScaleGuard` is the only owner of `Time.timeScale`. A screen that freezes the game acquires it and releases it. Only one holder at a time; a refused caller must not open. An online freeze by another player is a special holder that a local screen may take over for as long as it is open.

### What survives a scene change

Of the scene services only the save manager, on a GameObject of its own. A second instance in another scene forwards to it. `UIManager` and helpers that build their own object also stay (online session, Steam, playtime, quit screen, screen hints, window and display, pointer gate). Every scene has its own audio, music, settings, rebind and Progression services.

### Save files

Folder: `%USERPROFILE%/AppData/LocalLow/Kratossos/Heartforge` (`SaveRoot.Path`), or the folder given with `-saveroot`.

| File | Version | Holds |
| --- | --- | --- |
| `profile.json` | - | active profile, the three names (up to 16 characters) |
| `Profile_0N/run.json` | 2 | the one run that can be continued |
| `Profile_0N/meta.json` | 3 | XP, currencies, trees, unlocks, upgrades, quests, Heat, achievements |
| `Profile_0N/settings.json` | 1 | settings of this profile |
| `Profile_0N/statistics.json` | 1 | kills, runs, highest stage, playtime, cards collected |
| `Profile_0N/history.json` | 1 | past runs; created by the first finished run |

- Three profiles, switched only in the main menu. Deleting one removes its JSON files with their backups, its name and its "hint seen" marks.
- A new profile keeps the settings that were in use before the switch.
- Every write goes to a `.tmp` file, then replaces the real one, and the previous version stays as `.bak`. If the file cannot be read, the backup is used and the bad file is kept as `.broken`.
- Writes are collected for 1.5 s (`WriteCoalesceSeconds`). They are written at once on scene change, profile switch, pause and quit.
- If a save fails, the quit screen does not say "Saved".
- A missing `run.json` means there is no run to continue.

### What a run save holds

Stage, wave, boss state and phase; health of players and Core; Scrap; weapons with tier; cards and relics; towers with level; barricades; arena layout, mirroring and gate seed; Heat; Endless round and market; shop and reward offers per player; run time, income per wave and rewards so far; the co-op seats with class, hand and health.

| Saved at | What |
| --- | --- |
| every hit on a player or the Core | a snapshot of the fight |
| Core or player repaired | health and repair counts |
| wave won | the next wave's number, with the open reward |
| boss beaten | the state "after boss" |
| stage entered | a clean start: no open reward or shop |

- **Continue** in the middle of a wave starts that wave again, with the health saved last.
- Quitting in a card choice, an intermission or the shop comes back to that same point, with the same offers (0.4.4). No wave is lost (`WaveManager.ResumeWaveIndex`).
- Defeat, victory and "End run" close the run save. Nothing writes to it again.
- In local co-op each guest plays with another profile. Only that profile's `meta.json` is written; everything else belongs to P1 (`GuestProfileSave`).

### Changing save data

- **Append new fields. Never insert, rename or reorder them.** An old file simply lacks a new field, so its default must mean "not known" (for example -1).
- A change of meaning needs a version step with a migration. Steps so far: run 1 to 2 (one weapon became six slots); meta 1 to 2 (Alloy), 2 to 3 (levels).
- Two smaller version numbers exist inside the meta save: one for the upgrade tracks (2) and one per class tree. A changed tree refunds its points once.
- Currencies are stored as earned and spent, never as a balance.
- Some saved ids have old names: Temper is stored as `Paragon`, and the node Vigil as `construction_overwatch`. Do not rename them.

### Run history

- Victories, defeats and ended runs are recorded. "End run" is stored as a defeat with `endedBy = "abandoned"` and has no death penalty.
- Leaving to the main menu and the guided run record nothing.
- The card collection is the union of statistics, history and the current run.

### Steam

- `SteamPlatform` is the only class that uses Steamworks.NET. It starts only in player builds, never in the Editor. AppId 5420920.
- Without Steam the game runs normally. There is no forced restart through Steam.
- Achievements are first stored in `meta.json`. On each start the class reports every stored one to Steam, so one earned offline is not lost.
- Leaderboards `ENDLESS_FURTHEST` and `ENDLESS_FURTHEST_COOP` get uploads from Endless runs.
- `SteamPlatform.Networking.cs` holds the online lobby and transport; only members of the lobby may connect. See [Coop](Coop.md).

### Crash reports

`CrashReporter` works in player builds only and sends nothing. It writes `CrashReports/crash_<time>.txt` when the last session did not end cleanly, and `errors_<time>.txt` for exceptions: at most 20 per session, 10 files kept.

### Editor tools

Most are under *Heartforge* in the menu (not `QuitScreenPreview`, `PackageRequestTool` and `WallWalkTest`). A tool with a request file starts when its command is written into that file in the project root. Commands are listed in `CLAUDE.md`.

| Tool | Request file | Does |
| --- | --- | --- |
| `DebugAutopilot` | `AutopilotRequest.txt` | plays a real run, always on Profile 2 |
| `EditModeTestRequest` | `TestRequest.txt` | runs the tests in `Assets/Editor/Tests` |
| `PlayerBuildTool` | `BuildRequest.txt` | syncs the art mirror and builds the Windows player |
| `StreamingArtMirrorTool` | `ArtPipelineRequest.txt` | checks and syncs art |
| `CardScreenLayoutTool`, `HudLayoutTool` | `CardLayoutRequest.txt`, `HudLayoutRequest.txt` | write the authored layout into the canvas scenes |
| `NetRequestTool` | `NetRequest.txt` | host, join and network prefabs |
| `VirtualGamepadDriver`, `VirtualGamepadSelfTest` | `VirtualPadRequest.txt` (the self test) | a virtual gamepad and its test |
| `QuitScreenPreview` | `QuitScreenRequest.txt` | shows the quit screen |
| `PackageRequestTool` | `PackageRequest.txt` | installs a package |
| `WallWalkTest`, `StagePreviewTool` | - (`walltest` goes into `AutopilotRequest.txt`) | wall check, arena preview |

`Tools/compile_offline.py <folder>` compiles a worktree without the Editor.

## Where it lives

| Path | Role |
| --- | --- |
| `SaveSystem/LocalProfileSaveManager.cs` | the one save manager; survives scene changes |
| `SaveSystem/JsonFileSaveStore.cs` | safe writing, backup, recovery |
| `SaveSystem/ProfileSelection.cs`, `SaveRoot.cs` | profiles and folder |
| `SaveSystem/RunSaveData.cs`, `RunPersistenceController.cs` | run save and its checkpoints |
| `SaveSystem/MetaProgressionSaveData.cs` | permanent progress and its migrations |
| `SaveSystem/RunHistoryRecorder.cs`, `StatisticsSaveData.cs` | history and statistics |
| `SaveSystem/CrashReporter.cs`, `PlaytimeTracker.cs` | crash files, time played |
| `Gameplay/Shared/AdditiveCanvasSceneLoader.cs` | canvas scenes |
| `Gameplay/Waves/GameplayTimeScaleGuard.cs` | the freeze |
| `Gameplay/Shared/ComponentUtility.cs` | `GetOrAdd<T>()` |
| `UI/LocalizationService.cs` | English and German |
| `Platform/SteamPlatform.cs` | Steam |
| `Assets/Demo3D`, `Assets/Demo3DThirdPerson` | two 3D trials, not part of the game |

## Decisions

- ScriptableObject data and event-based coupling: content can grow without touching systems.
- One compilation unit: splitting it is a project of its own, never a side effect.
- One run per profile can be continued (first scope decision, still in force).
- Three profiles, each with its own progress and settings.
- History has its own file: statistics are rewritten on every kill, and the history would be written with them.
- DirectX 11 for Editor and game (2026-12-26): the Editor hung repeatedly on DirectX 12.
- Quitting in the shop or card choice loses nothing (0.4.4): the old save skipped a wave.
- Achievements are recorded in the profile first, so playing offline is never punished.

## Limits and traps

- **Additive scene loading is not immediate.** The scene's objects exist only at the end of the frame, not when the call returns and not in the same frame's `Start()`.
- **Opening `SampleScene` directly hides bugs**, because the Editor has already opened the canvas scenes. Test through `MainMenu` and New Run.
- `Destroy()` works at the end of the frame. The object can still be found by name until then: rename and deactivate it first.
- Never write `GetComponent<T>() ?? AddComponent<T>()`. Unity's fake null counts as present. Use `gameObject.GetOrAdd<T>()`.
- Never call `DontDestroyOnLoad` on an object that carries other components. It once dragged the menu's music into the run, and two tracks played.
- Enums used in assets are stored as numbers. Append values, never insert them.
- `Time.timeScale` survives the end of Play Mode in the Editor. Freeze only through the guard.
- An input event has several listeners. What opens during an event must ignore that same frame (`Time.frameCount`), or it takes the same press as its own confirm.
- A field added to a ScriptableObject later loads empty from old assets. Put the real German text into the C# default as well.
- The Editor and a test build share the active profile. A build on Profile 2 started through Steam would unlock real achievements.
- `WaveStatePresenter` (about 3,450 lines) and `WaveManager` (about 3,000) are far too large. Split them along one rule at a time, as the guard and the coordinator were.
- Building the player rewrites `UnityConnectSettings.asset`. Revert that file.
