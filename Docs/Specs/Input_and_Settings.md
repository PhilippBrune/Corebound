# Input and Settings

Current as of 0.4.4 (2026-12-26).

## What it is for

The whole game can be played with a gamepad: fighting, building, every menu, naming a profile. Mouse and keyboard
are a full second way, not a fallback. The game follows whichever device was used last and shows that device's
keys. Settings and saves belong to one of three profiles.

## Rules

### Bindings

From `Assets/InputSystem_Actions.inputactions`.

| Map | Action | Gamepad | Keyboard and mouse |
| --- | --- | --- | --- |
| Gameplay | Move | left stick | WASD |
| Gameplay | Aim | right stick | mouse position |
| Gameplay | Primary fire (hold) | RT | left mouse button |
| Gameplay | Interact | Y | E |
| Build | Navigate | left stick, d-pad | arrows, WASD |
| Build | Confirm / Cancel | A / B | Enter / Esc |
| Build | Previous / next slot | LB / RB | Q / Tab |
| Build | Previous / next tower type | LT / RT | Z / X |
| UI | Navigate | left stick, d-pad | arrows, WASD |
| UI | Confirm / Cancel | A / B | Enter / Esc |
| UI | Previous / Next | LB / RB | Q / E or Tab |
| System | Pause | Start | Esc |
| System | Loadout | Select (View) | I |

Maps that are active together (`InputContext_*.asset`):

| Context | Maps |
| --- | --- |
| Gameplay | Gameplay, Build, System |
| Main menu | UI, System |
| Reward, shop | Build, System |

`Gameplay.Pause` and `System.Submit` exist in the asset but are deliberately not read.

### Device switching

- A stick takes over at 0.25 deflection, the mouse after 4 pixels of movement (`HeartforgeInputReader`).
- The Input Device setting can pin the game to Controller or to Mouse and Keyboard. Co-op guests ignore it.
- Menu navigation: a new direction beyond 0.5 steps at once, repeats after 0.32 s, then every 0.11 s.
- Gamepads are polled at 250 Hz, and at most one frame is queued, to keep input delay low.
- Key labels come from the live bindings and the active device (`CardScreenGlyphs`). When co-op seats use
  different devices, both labels are shown. German key names are used in German.

### Interact

One press goes to one handler per frame, the highest priority in reach (`InteractRouter`):

| Priority | What |
| --- | --- |
| 35 | restart a shut-down tower |
| 30 | tower slot |
| 25 | barricade |
| 20 | Core repair |
| 15 | player repair |
| 10 | Core guard |

### Aim

- Mouse: the shot goes toward the pointer.
- Pad: the shot goes along the right stick. A released stick keeps the last direction. Without any aim input the
  player aims where they move.
- Aim assist is for the pad only (`PlayerAimResolver`). It pulls toward living enemies and bosses and leads moving
  targets by flight time, 2 m at most. The weapon's Low, Medium or High profile scales it.

| Setting | Cone | Range |
| --- | --- | --- |
| 0 % | off | off |
| 65 % (default) | 25 degrees | 9 m |
| 100 % | 40 degrees | 11 m |

- Reticle: on the mouse it is the hardware cursor, with the magazine drawn in 12 steps and states for ready, on
  target and reloading. On the pad it is a canvas image circling the player at 1.35 units. Co-op guests always get
  the canvas version in their seat colour. It hides while a menu is open.

### Cursor

- While the pad leads, the cursor is hidden and hover does nothing (`PointerGate`).
- Menus use `Assets/Art/UI/Cursor/cursor_menu.png`, combat uses `cursor_combat.png`. From 1440 pixels of screen
  height the 64 px versions are used.
- The cursor is never locked to the window.
- When the window gets focus back, the cursor's image and state are written again after 0.1 s and once more on
  the first mouse move.

### Control profiles

Gamepad only (`InputRebindManager`). There is no free rebinding.

| Profile | Change |
| --- | --- |
| Default | as in the table above |
| Shoulder Fire | fire on RB |
| Swap Confirm/Cancel | A and B swapped in menus and building |
| Southpaw | left and right stick swapped |

### Virtual keyboard

`OnScreenKeyboard`: letters A to Z with Ä Ö Ü and a hyphen, digits, Shift, Space, Del, OK. Pad: A types, X deletes,
B deletes and cancels when the field is empty, Y changes case, Start saves. A real keyboard types straight in.

### Settings

`SettingsDefinition_Default.asset` holds options, defaults and ranges; `SettingsText` holds the German.

| Tab | Option | Default | Values |
| --- | --- | --- | --- |
| Audio | Music / SFX / UI volume | 80 / 85 / 90 % | 0-100, steps of 10 |
| Graphics | Quality Preset | Medium | Low, Medium, High |
| Graphics | Resolution | native | the monitor's sizes from 720 lines up |
| Graphics | Display Mode | Borderless Fullscreen | Windowed, Borderless Fullscreen, Exclusive Fullscreen, Frameless Window |
| Graphics | VSync | on | on, off |
| Graphics | Brightness | 100 % | 50-150, steps of 10 |
| Accessibility | Screen Shake | 50 % | 0-100 |
| Accessibility | Effects Intensity | 75 % | 0-100 |
| Accessibility | HUD Scale | 1.0 | 0.8-1.4, steps of 0.1 |
| Accessibility | Show Run Timer | off | on, off |
| Accessibility | Core Alerts | on | on, off |
| Accessibility | Low Health Warning | on | on, off |
| Accessibility | Hit Stop | 100 % | steps of 25 |
| Accessibility | Language | English | English, Deutsch |
| Controls | Input Device | Automatic | Automatic, Controller, Mouse and Keyboard |
| Controls | Controller Aim Assist | 65 % | 0-100 |
| Controls | Control Profile | Default | the four above |
| Controls | Screen Hints | on | on, off |
| Controls | Show Hints Again | - | shows all first-open hints again after Apply |
| Controls | Play tutorial | - | starts the guided run; main menu only |

- Every change shows at once. Apply saves it, Cancel goes back to the state the screen opened with. A row under the
  last option resets the tab.
- Mouse: arrows step, a click on a bar sets the value, On and Off are chips, a click elsewhere only selects.
- The pause menu's Settings tab is the same screen.
- Settings belong to the profile. A profile switch loads the other profile's settings; the window changes only when
  its mode or size differs.

Quality presets:

| Preset | Glow | Effect density | Textures |
| --- | --- | --- | --- |
| Low | off | 40 % | half size where mipmapped |
| Medium | off | 70 % | full |
| High | on (intensity 0.6, threshold 0.9) | 100 % | full |

Display:

- Borderless Fullscreen is a frameless window over the whole monitor. It ignores the chosen resolution.
- Windowed has a title bar and steps down to a size that fits the monitor with 96 px to spare.
- Frameless Window is centred at the chosen size.
- The picture is at most 21:9 wide. Wider screens show it centred.
- Brightness is a full-screen overlay in SDR and scales paper white in HDR.

### Profiles

Three profiles, saved in `Profile_01` to `Profile_03`; `profile.json` beside them holds the active one and the names
(`ProfileSelection`). See [Save and Architecture](Save_and_Architecture.md).

- Names have up to 16 characters without `<` and `>`. An empty name shows as "Profile N".
- The very first start and the first use of an empty profile ask for a name.
- Rename with Y or R. Delete by holding the row for 2 s; it removes the profile's saves with their backups, its
  hints and its name.
- The list shows level (or Temper), Alloy, Skill Points, the running run and the playtime.

## Where it lives

| Class or asset | Role |
| --- | --- |
| `InputSystem_Actions.inputactions`, `InputContext_*.asset` | bindings and active maps |
| `Input/HeartforgeInputReader` | reads devices, raises events, one per local player |
| `InputHold`, `InteractRouter` | who may read input now; who gets an Interact press |
| `InputRebindManager` | control profiles |
| `PlayerAimResolver`, `UI/Gameplay/AimReticlePresenter`, `PointerGate` | aim, reticle, cursor |
| `UI/Cards/CardScreenGlyphs` | key labels |
| `OnScreenKeyboard` | text entry |
| `SettingsDefinition_Default.asset`, `SettingsText` | options in English, German texts |
| `SettingsManager`, `SettingsSaveData` | apply and save |
| `SettingsRouteTargetController`, `SettingsRouteTargetPresenter` | the screen |
| `DisplayOutput`, `WindowModeController` | brightness; window modes through Win32 |
| `ProfileSelection` | active profile, names, deletion |

## Decisions

- Controller first is binding for play, menus and building.
- 2026-12-09: a released aim stick keeps its direction, so a pad player does not lose the aim between shots.
- 0.2.12: borderless is an own frameless window, because Unity's fullscreen looked dark on HDR monitors.
- 2026-12-20: resting the mouse on a settings row only selects it; values change by a click on arrow, bar or chip.
- 2026-12-26: settings follow the profile when it is switched.
- 2026-12-26: the tutorial starts from Settings > Controls and has no main menu row.

## Limits and traps

- One key bound in two active maps fires twice. That once made Esc open and close the pause in one press, which is
  why only `System.Pause` is read.
- `Aim` is a direction on the pad but a screen position on the mouse. Always go through the reader's device state.
- Several handlers can hear one `Confirm`. Anything opened inside an input handler needs a `Time.frameCount` guard.
- `SettingsOptionKey` is saved by index: append new keys only at the end.
- `SettingsSaveData.Clone()` must copy every field, or Cancel and Apply lose the new one.
- Avoid `[`, `]` and other keys that move with the layout. On a German keyboard they are different characters.
- The frameless window code compiles and runs only in the Windows player, never in the Editor.
- `ControllerGlyphData` (it says Interact is X) and the deadzones and strength in `InputAssistData` are left over;
  only its menu threshold of 0.5 is used.
- Hint state is in PlayerPrefs (`Heartforge.ScreenHints.Profile_0N`), not in the profile folder.
- Why the cursor could vanish after a focus change was never proven; the rewrite above is a remedy and still needs
  a check by hand.
