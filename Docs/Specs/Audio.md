# Audio

Current as of 0.4.4 (2026-12-26).

## What it is for

Music tells the player what state the run is in: calm, combat or boss. Sound effects confirm what the player did and warn of what comes next. In a full wave the mix must stay readable, so frequent sounds are limited and warnings are not. Asset prompts and delivery status live in `Docs/AI/AUDIO_ASSET_PROMPTS.md`, not here.

## Rules

### Music states

| State | Starts on | Volume | Crossfade | Clip |
| --- | --- | --- | --- | --- |
| Calm | scene start (main menu too), intermission, stage complete, boss defeated | 0.045 | 2 s | one loop per stage; Stage 1 uses the shared calm loop |
| Combat | wave started | 0.05 | 1.2 s | one loop per stage; Stage 1 uses the shared combat loop |
| Boss | boss spawned | 0.06 | 1 s | one loop per boss; the Stage 1 boss uses the shared boss loop |

Volumes and crossfades are in `MusicState_Calm`, `MusicState_Combat` and `MusicState_Boss`. The per-stage clips are arrays on `MusicStateController`; an empty slot means the shared loop.

- **Resume rule:** calm and combat go on where they last stopped. Boss music always starts at 0. The code is `MusicClipRules.ResumeSamples`. Positions are kept for the lifetime of the scene.
- A finished stage keeps its own music until the first intermission of the next stage.
- A state change to the same state with the same clip does nothing. A different clip in the same state crossfades.
- The credits replace the music through `PlayOverride` (1.5 s crossfade) and give it back with `ClearOverride` (the crossfade of the state that returns).
- Fades run on unscaled time, so they go on while the game is paused. One fade step is capped at `Time.maximumDeltaTime`, so a hitch cannot swallow a crossfade.
- Exactly one music system plays: two looping sources on `MusicStateController`, used in turn for the crossfade. Both have priority 0, so Unity never culls the music.

### Import settings

| Clip | Load type | Reason |
| --- | --- | --- |
| Music loops (15 state loops and the credits loop) | Streaming, load in background | a stage change must not hitch on a three-minute file |
| Run victory sting | Decompress on load | short, must start at once |

### Sound cues

A cue is an `AudioCueData` asset (`Assets/ScriptableObjects/Audio/AudioCue_*.asset`, 36 of them): one or more clips, a volume, a pitch range of its own (between 0.92 and 1.06, the choice timer ticks fixed at 1 and 1.25; new cues start at 0.97 to 1.03), a minimum interval and a maximum number of plays per second. An empty clip field falls back to a procedural tone.

| Cue | Minimum interval | Maximum per second |
| --- | --- | --- |
| Combat hit | 0.03 s | 15 |
| Enemy deaths (each its own cue) | 0.05 s | 6 |
| Enemy attacks | 0.15 s | none |
| Tower fire | 0.08 s | none |
| Boss helper call, arena event warning | 2 s | none |
| All others | none | none |

The assets hold these values. `AudioThrottle` applies them.

### Shared budget

- Frequent one-shot effects share `OneShotBudget(4, 24)` in `AudioManager`: at most 4 new one-shots per frame and 24 sounding at once. A play over the budget is dropped, not queued.
- These effects have priority 192 (`AudioManager.SfxPriority`). The players with their own source (`BossAudioCuePlayer`, `WaveAudioCuePlayer`) keep Unity's default of 128, so their warnings win over a hit sound. Core hit, boss helper call, enrage and event warning go through `AudioManager.PlayWarningStatic`: no budget, priority 128. Eruption and stage change share the budget and priority 192. Music has 0.
- Only direct damage and Shock play the hit cue. Damage over time never does.
- A friend's hits online play at most one hit sound every 0.05 s.

### Who plays what

| Sound | Played by |
| --- | --- |
| Weapon fire and critical | `WeaponAudioCuePlayer`, clips from `WeaponPresentationData` |
| Hits, enemy deaths, enemy attacks, tower fire, build and upgrade | `AudioManager` |
| Boss arrival, phases, attacks, warning before the last wave | `BossAudioCuePlayer` |
| Wave start and end | `WaveAudioCuePlayer` |
| Shop | `ShopAudioCuePlayer` |
| Main menu | `MainMenuAudioCuePlayer` |
| Boss eruption, enrage, stage change | `CombatVfxSpawner` through `AudioManager.PlayCueStatic` |
| Salvage Cache, arena event warning, choice timer ticks, card reveal, victory sting | the owning system, also through `PlayCueStatic` |

- A volley of six weapons is one event: identical weapons are de-duplicated in one frame and each weapon has its own minimum fire interval. Six equal weapons should sound like one heavier weapon, not six.
- A critical shot replaces the fire sound. It does not play on top of it.
- An enemy's death uses the cue on its `EnemyData`; without one it uses the shared death cue.

### Volume settings

Music, SFX and UI each have a slider (defaults 0.8, 0.85, 0.9). See [Input_and_Settings](Input_and_Settings.md).

### Making new sounds

`Tools/synth_sfx.py` (numpy, scipy) writes the synthesized effects to `Assets/Audio/SFX` as 44.1 kHz, 16-bit WAV, peak -3 dBFS.

- Each sound's random seed is its position in the `SOUNDS` list. **Append new sounds at the end**, or every later sound changes.
- The script checks its own output: length, no clipping, no click at the edges, no DC offset, and that critical and Legendary sounds stand out from the plain ones.
- It does not write `.meta` files. Unity creates them on the next import.
- The final sound can be replaced by a real recording in the same cue at any time.

## Where it lives

| Path | Role |
| --- | --- |
| `Assets/Scripts/Audio/MusicStateController.cs` | states, crossfade, per-stage and per-boss clips; in MainMenu and SampleScene |
| `Assets/Scripts/Audio/MusicClipRules.cs` | which clip, and where it resumes |
| `Assets/Scripts/Audio/AudioManager.cs` | combat cues, `PlayCueStatic`, shared budget |
| `Assets/Scripts/Audio/AudioThrottle.cs` | per-cue limits and `OneShotBudget` |
| `Assets/Scripts/Audio/ProceduralToneFactory.cs` | fallback tone for an empty clip field |
| `Assets/ScriptableObjects/Audio/` | cue and music state assets |
| `Assets/Audio/Music`, `Assets/Audio/SFX` | the clips |
| `Tools/synth_sfx.py` | the synthesizer |
| `Assets/Editor/Tests/AudioThrottleTests.cs`, `MusicClipRulesTests.cs` | tests for limits and resume |

## Decisions

- One music system only (2026-09-22): two of them once played over each other.
- Stage 1 keeps its original loops (2026-12-09): they are the game's main theme.
- No separate hit sound per enemy type (2026-12-09): it would only add noise in a full wave.
- No sound for selling a tower (2026-12-09): towers cannot be sold.
- Calm and combat music resume, boss music restarts (0.4.4, 2026-12-26): waves are short, and the player only ever heard the first seconds of each loop.
- Damage over time makes no hit sound (0.4.2): it buried the hits the player causes himself.

## Limits and traps

- **Nobody has judged the mix by ear yet.** Levels of the synthesized cues were set by measurement. Agents cannot hear; ask which sound is meant.
- `AudioListener.volume` is set to the highest of the three sliders, and each source is multiplied by its own slider on top. A slider therefore does not act linearly.
- A streaming clip cannot be moved to a position before it has loaded. The controller waits for the load, then seeks. New code that sets `timeSamples` must do the same.
- The boss, wave, shop and menu cue players do not use the shared budget. A frequent sound must go through `AudioManager`.
- A Mine Layer burst has no sound of its own.
- There is no mixer. The budget is one shared pool; a mixer with voice groups is the planned next step (see `ROADMAP.md`, 0.8).
- `AudioPlaybackProbe` is a debugging aid and is off by default (*Heartforge > Audio*).
