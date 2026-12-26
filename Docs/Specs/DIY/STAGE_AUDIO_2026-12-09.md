# Music per stage, sounds for towers, enemies and transitions — proposal, 2026-12-09

**Roadmap 0.6:** *"Musik pro Stage, SFX pro Waffe, Turm und Gegner - heute 3 Musikzustände und 4
Boss-Loops"* (AUDIO_ASSET_PROMPTS).

**Owner decisions 2026-12-09:** a Combat **and** a Calm loop per stage for Stage 2-5 (8 loops; Claude
writes the prompts, the owner generates them); short sounds synthesized by Claude for towers (fire per
tower, build, upgrade, sell), enemies (death and attack per type), bosses and transitions, and the four
new weapons.

Status: **proposal, refined for the build 2026-12-14** (code and files read, nothing compiled), planned
for 0.4.0 (slice 18, packages F1-F2 and the sounds inside B, C, D, E). **The eight loops are delivered**
(Audio 51-58, files on disk since 2026-12-13); the register still says OPEN.

## 1. Finding (checked in code, 2026-12-09)

- **Music:** `MusicStateController` plays Calm / Combat / Boss from `MusicStateData`; the boss state
  already prefers a per-stage clip. Calm and Combat are the same in every stage. Stage 1's loops stay.
- **Weapons:** 18 synthesized clips since 2026-12-07 (`Tools/synth_sfx.py`, WEAPON_FEEL), not yet heard.
- **Towers:** no sound at all.
- **Enemies:** one shared hit (`AudioCue_CombatHit`) and one shared death (`AudioCue_CombatDeath`) for
  all seven types; telegraphs are silent.
- **Bosses:** warning, spawn, phase change, defeat exist (Audio 11-14).

## 2. Build facts (checked 2026-12-14)

### 2.1 The delivered loops

Seven of the eight files are misnamed with a doubled extension, `*.mp3.mp3` (and `*.mp3.mp3.meta`):
calm stage 2, 3, 4 and combat stage 2, 3, 4, 5. Only `music_calm_stage5_loop.mp3` is right. Rename file
and `.meta` together (the GUID stays, so nothing breaks):

| File (after rename) | Meta GUID | Length (header, 256 kbps) |
| --- | --- | --- |
| `music_calm_stage2_loop.mp3` | 4c7ae287cd6388846aaab0a87be16db6 | ~219 s |
| `music_calm_stage3_loop.mp3` | 202103b36449ffe4f949a127bb9b136f | ~168 s |
| `music_calm_stage4_loop.mp3` | 156d8a9f925902e4bbe61ce5eba7a872 | ~186 s |
| `music_calm_stage5_loop.mp3` (already right) | 52bb51f73947a9c44bb581a534f9de23 | ~198 s |
| `music_combat_stage2_loop.mp3` | 65a67f2bb256c3b45bfb1ed40a4be467 | ~180 s |
| `music_combat_stage3_loop.mp3` | 0c30a9b34a17fd34887a16a0da72056f | ~180 s |
| `music_combat_stage4_loop.mp3` | 4ea99b3a9b2d2d743ad640070e29040d | ~171 s |
| `music_combat_stage5_loop.mp3` | 0b76c657f1370db4abbcefabd3af6d5a | ~169 s |

The prompts asked for 40-45 s loops; these are about 3 min - longer is fine for a loop, the owner judges
the loop point by ear. Import settings match the boss loops. (No ffprobe on this machine; lengths are
from the MP3 header.)

### 2.2 Music code (`Assets/Scripts/Audio/MusicStateController.cs`)

- Boss clips `_bossStage2Clip` … `_bossStage5Clip` (26-29), chosen by `BossId` in `ResolveBossStageClip`
  (245-255) from `ResolveClip` (218-243).
- State changes: `OnWaveStarted` 154 → Combat, `OnIntermissionStarted` 159 and `OnStageCompleted` 164 →
  Calm. `WaveProgressEventArgs.StageIndex` is `WaveManager.StageIndex` (208), 1-based.
- **`SwitchToState` returns early when the state data is unchanged (192).** Stage completed → Calm, then
  the next stage's intermission → Calm again: with per-stage clips the new stage's calm loop would never
  start. The early return must compare the resolved clip, not the data.
- The component sits in `SampleScene.unity` (around lines 806-823).

### 2.3 SFX code

- `AudioManager` (`Assets/Scripts/Audio/AudioManager.cs`) has one `_sfxSource`. `OnCombatantDied` (88-91)
  plays `_combatDeathCue` for every death. `PlayCueStatic(AudioCueData)` (127-138) → `PlayCue` (140-163).
  `PlayRemoteHitStatic(killed)` (104-125) plays hits and deaths on an online client, which has no victim
  type (shared death cue there - accepted).
- `AudioCueData` (`AudioCueData.cs:13-34`): `_clipVariations`, `_frequencyVariations`, `_durationSeconds`,
  `_volume`, `_pitchRange`; script GUID 2454c4bc552c43248007165f393ed78c. Assets live in
  `Assets/ScriptableObjects/Audio/AudioCue_*.asset`; copy `AudioCue_CombatDeath.asset` as the template.
- `WeaponAudioCuePlayer` (58-90) already throttles per presentation with a `Dictionary` and
  `Time.unscaledTime` - the same pattern for the new throttle.
- **Towers have no events and cannot be sold.** Only weapons are sold (`PlayerCombatController.TrySellSlot`,
  1622). Hooks: `TowerRuntimeController.FireAt` (224-262; all four towers fire projectiles, Support too),
  `TryUpgrade` (314-329, beside the static `ReachedMaxLevel` 312), build in `TowerService.SpawnTowerAtSlot`
  (1258) when `persist` is true (called at 1028 and 1230; 557 is a save restore with `persist: false`).
  Towers: `Tower_Ballista`, `Tower_Mortar`, `Tower_Sentinel`, `Tower_Support`.
- Enemy attack starts (`EnemyRuntimeController.cs`): contact hit 928 (Chaser, Splitter), Mortar
  `PlaceShells` 985-986, Gunner windup 1406-1408, Bruiser charge 1577, Warden `GrantShield` 1245,
  Saboteur `TakeOffline` 1353. `EnemyData` new fields go after `_splitCount` (27). The enemy is reached
  from a death through `DeathEventArgs.Victim` → `EnemyRuntimeController.Data` (82).
- `Tools/synth_sfx.py`: `WEAPONS` (265-275), `SOUNDS` (328-340), `main` (350-370) with the asserts. **The
  seed is the index in `SOUNDS`** (`enumerate`), so new cues must come after the existing 22: append the
  four weapons to the end of `WEAPONS` (their entries land at 22-29) and add the other new cues after
  the weapon block. Output goes to `Assets/Audio/SFX/`; each new WAV needs a hand-written `.meta` with a
  fresh GUID (copy `sfx_core_hit.wav.meta`).

## 3. Proposal

### 3.1 Music per stage (package F1)

- `MusicStateController`: `_calmStageClips` and `_combatStageClips` (`AudioClip[5]`, index = stage − 1,
  empty = the shared loop) and `_stageIndex`, set from `eventArgs.StageIndex` in `OnWaveStarted`,
  `OnIntermissionStarted`, `OnStageCompleted`. `OnStageCompleted` keeps the finished stage; the next
  stage's first intermission switches the loop.
- `ResolveClip`: Boss as today; Calm / Combat take the stage clip when set.
- `SwitchToState`: keep a `_currentClip`; return early only when `data == _currentStateData &&
  ResolveClip(data) == _currentClip`.
- Pure part in a static `MusicClipRules.Pick(state, stageIndex, stageClips, shared)` for the tests.
- Wire the eight clips in `SampleScene.unity` (index 0 empty).

### 3.2 Sound limits (package F1)

`AudioCueData` gets `_minIntervalSeconds` (default 0) and `_maxPerSecond` (default 0 = no cap).
`AudioManager.PlayCue` skips a play inside the window, keyed by cue, on `Time.unscaledTime`; the rule is a
static `AudioThrottle.Allow(cue, now, minInterval, maxPerSecond)` for the tests. Defaults in the assets:
tower fire 0.08 s, enemy death 0.05 s with 6 per second, enemy attack 0.15 s.
`shortcut: per-cue throttling on one AudioSource, upgrade to a mixer with voice groups in the 0.8 audio pass.`

### 3.3 Hooks (package F1; the cue assets arrive in F2)

- Towers: `TowerData` gets `_fireCue`; `TowerRuntimeController.FireAt` plays it through
  `AudioManager.PlayCueStatic`. Build and upgrade are shared cues on `AudioManager` (`_towerBuildCue`,
  `_towerUpgradeCue`), raised from `SpawnTowerAtSlot` (persist) and `TryUpgrade` through two new static
  events `TowerService.TowerBuilt` / `TowerRuntimeController.Upgraded`, which `AudioManager` subscribes to.
  No new player component.
- Enemies: `EnemyData._deathCue` and `_attackCue`. `AudioManager.OnCombatantDied` plays the victim's
  `_deathCue`, falling back to the shared one. The six attack points call `EnemyEvents.RaiseAttackStarted(
  EnemyRuntimeController)`, which `AudioManager` plays as `Data._attackCue`. No `EnemyAudioCuePlayer`.
- Bosses and transitions: the cues hang where TRANSITION_VFX (`CombatVfxSpawner`), BOSS_HELPERS
  (`BossAudioCueData._helperCallClip`) and ARENA_EVENTS (`ArenaEventData._warningCue`) say.

### 3.4 Synthesized cue list (package F2, `Tools/synth_sfx.py`)

| Group | Cues | Character |
| --- | --- | --- |
| Towers (6) | Ballista fire (string snap + bolt whoosh), Mortar fire (deep tube thump), Sentinel fire (short electric zap), Support pulse (soft rising chime), build (ratchet + clamp), upgrade (rising two-note servo) | short, below weapon loudness (-18 dBFS) |
| Enemies (14) | death + attack for Chaser (light crunch / short hiss), Gunner (glass pop / charge whine), Bruiser (heavy metal collapse / low growl-rev), Mortar (hollow boom / mortar cough), Relay Warden (power-down sweep / hum swell), Saboteur (spark sputter / tool screech), Splitter (wet-metal split / clack) | deaths readable in a crowd, attacks tell which telegraph started |
| Bosses and transitions (5) | eruption (rumble + debris tail, 1.5 s), enrage (rising distorted synth), stage change (whoosh + shimmer), helper call (horn-like blast), event warning (two-tone klaxon) | under 0.8 s except the eruption |
| New weapons (8) | fire + crit for Arc Caster (crackle zap), Shredder (shrapnel rip), Glaive (spinning whir), Mine Layer (drop clunk) | as WEAPON_FEEL: crit = shot + bright ping |

**33 cues** (34 minus the tower sell - see the owner question in slice 18). File names:
`sfx_tower_<ballista|mortar|sentinel|support>_fire.wav`, `sfx_tower_build.wav`, `sfx_tower_upgrade.wav`,
`sfx_enemy_<chaser|ranged|bruiser|areacontrol|support|saboteur|splitter>_<death|attack>.wav`,
`sfx_boss_eruption.wav`, `sfx_boss_enrage.wav`, `sfx_stage_change.wav`, `sfx_boss_helper_call.wav`,
`sfx_event_warning.wav`, `sfx_weapon_<arc_caster|shredder|glaive|mine_layer>_<fire|critical>.wav`. The
script's checks stay (no clipping, no edge click, no DC, crit ping stands out). Each cue gets a line in
AUDIO_ASSET_PROMPTS with its status. **Agents cannot hear them** - the owner check stays.

## 4. Decisions

| # | Question | Answer |
| --- | --- | --- |
| S1 | Enemy *hit* sounds per type too? | **No** |
| S2 | Stage 1 calm/combat re-done to match? | **No** |
| S3 | Tower sell sound? | There is no tower sell in the game; **dropped** unless the owner wants selling (slice 18 question) |

## 5. Test

Edit Mode, `Assets/Editor/Tests/AudioThrottleTests.cs`: `CueInsideItsWindowIsSkipped`,
`MaxPerSecondHolds`, `ZeroLimitsPlayEveryTime`, `SeparateCuesDoNotThrottleEachOther`.
`Assets/Editor/Tests/MusicClipRulesTests.cs`: `StageClipWinsOverShared`, `EmptyStageSlotFallsBackToShared`,
`BossKeepsItsStageClip`, `NewStageSameStateStillSwitches`, `EveryStageLoopIsNamedRight` (the eight files
exist under their single-`.mp3` names; the scene wiring is proved by the `[Music]` log line).

Autopilot: `MusicStateController` logs `[Music] stage=N state=<s> clip=<name>` on every switch (runtime
line, every run); `AudioManager` counts plays per cue and the SUMMARY adds `AUDIO played[cue=n ...]
throttled=n`. Runs: `towers god 1` (tower cues, build, upgrade), `strong3 mortal boss 1` (enemy deaths and
attacks, boss cues), `campaign1` or `god 1` through all five stages for the ten music switches. Ears: the
owner.

## 6. Files

`Tools/synth_sfx.py`; new `Assets/Audio/SFX/sfx_*.wav` (+ `.meta`); renamed `Assets/Audio/Music/*` (7
files + metas); new `AudioCue_*.asset` for the tower, enemy and transition cues; `AudioCueData.cs`,
`AudioManager.cs`, new `AudioThrottle.cs`, `MusicStateController.cs`, new `MusicClipRules.cs`,
`TowerData.cs`, `TowerRuntimeController.cs`, `TowerService.cs`, `EnemyData.cs`, `EnemyEvents.cs`,
`EnemyRuntimeController.cs` (six calls), `Tower_*.asset`, `Enemy*.asset`, `SampleScene.unity`,
`Docs/AI/AUDIO_ASSET_PROMPTS.md`, the two new test files.
