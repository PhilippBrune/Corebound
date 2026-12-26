# Boss and stage transition effects — proposal, 2026-12-09

**Roadmap 0.6:** *"VFX für Boss- und Stage-Übergänge - Eruptionen fehlen, Atlanten ungenutzt"*
(Backlog §4; `Specs/VFX_combat_vfx_sheet_essentials.md` "Open Questions").

**Owner decisions 2026-12-09:** all four moments (boss death, phase change, enrage, stage change);
drawn from the existing sprites; the short sounds are synthesized (see STAGE_AUDIO_2026-12-09 §3).

Status: **proposal, refined for the build 2026-12-14** (code read, nothing compiled), planned for 0.4.0
(slice 18, package B).

## 1. Finding (checked in code, 2026-12-09)

- **"Atlanten ungenutzt" is out of date:** all 13 sprites in `Assets/Art/Combat/VFX/` are referenced.
- **Boss arrival** has an effect: `BossIntroDirector.Impact` → `CombatVfxSpawner.SpawnBossArrival` (gold
  ring + nova ring) and a camera kick.
- **No world effect** for: boss defeated, phase change, enrage, stage change.

## 2. Build facts (checked in code, 2026-12-14)

### 2.1 `CombatVfxSpawner` (`Gameplay/Combat/CombatVfxSpawner.cs`, one component in `SampleScene.unity`)

- `SpawnBurst(position, sprite, fallbackColor, targetSize, lifetime, sortingOrder, intensityScale[, artTint[, frames]])`
  (443-478) is **private static**. It creates one GameObject per burst (no pool) with a
  `CombatVfxBurstRuntime` (`CombatVfxBurstRuntime.cs`) that grows from 0.05 to `targetSize` (ease-out) and
  fades to 0 over the lifetime on **scaled** `Time.deltaTime` (38-62). It cannot shrink, delay or move.
- Sprites: `HitSparkSpritePath`, `DeathBurstSpritePath`, `CoreFlareSpritePath`, `BurnTick`, `FreezePulse`,
  `TowerActivationPulse` (18-23) loaded once in `EnsureSpritesLoaded` (121-139); nova ring (153-178);
  the generic ring is `DebugSpriteFactory.ResolveRingSprite()` (used by `SpawnShieldBreak` 429-433 and
  `SpawnBossArrival` 437-441).
- Sorting orders in use: 44 muzzle/status/nova/tower pulse, 45 hit spark, 46 death burst / crit spark /
  rings, 47 core flare. Player shots draw at -3, hostile shots at 2 (`CombatProjectile.cs:84-85`).
- **Effects Intensity scales only the instance handlers** (hit, death, status, muzzle) through the
  instance property `EffectsIntensityScale` (68-77, min 0.4). The static helpers (`SpawnBossArrival`,
  `SpawnNovaRing`, `SpawnShieldBreak`, `SpawnTowerActivationPulse`) pass `1f`. Correction to the first
  draft: the new effects must read the scale explicitly - `s_live != null ? s_live.EffectsIntensityScale : 1f`
  (`s_live` is set in `OnEnable`, 79-88, 93).
- Camera shake: `CameraShake.Kick(magnitude, seconds)` (`CameraShake.cs:66`), already scaled by the
  Screen Shake setting (69-77). Found the way `BossIntroDirector` does it (61-62):
  `FindFirstObjectByType<CameraFollowController>()?.GetComponent<CameraShake>()`; arrival uses
  `Kick(0.32f, 0.45f)` (`BossIntroDirector.cs:154`).
- Stage colour: `StageThemeData` has **no accent field**; tints are `GroundTint`, `GroundVeil`,
  `BoundaryTint`, `PropTint`, `SpawnGateTint` (`StageThemeData.cs:78-86`). Use `SpawnGateTint`.

### 2.2 Boss events and where they fire

`BossEvents` (`Gameplay/Bosses/BossEvents.cs`): `OnBossSpawned`, `OnBossPhaseChanged`, `OnBossHeavyAttack`,
`OnBossDefeated` take `BossEventArgs`; `OnBossEnraged` takes **nothing**. `BossEventArgs`
(`BossEventArgs.cs:7-30`) carries stage, wave, id, name, phase, label, health - **no position**.

| Event | Raised (host / offline) | On an online client |
| --- | --- | --- |
| Defeated | `WaveManager.CompleteBossEncounter` (1082-1100), after `DespawnRemainingEnemies`; the boss body is already inactive (`BossRuntimeController.OnCombatantDied` 331-340 sets it inactive) | **yes** - `FollowHost` calls `CompleteBossEncounter` (`WaveManager.cs:2320`, 2365) |
| Phase changed | `WaveManager.OnBossPhaseChanged` (1514-1519) from `BossRuntimeController.PhaseChanged`; subscribed after `Initialize` (912), so the first phase does not raise it | **no** - a follower has no `BossRuntimeController` (`StartBossEncounter` returns early, 878-883) |
| Enraged | `BossRuntimeController.TickEnrage` (266-284, raise 278) | **yes** - `NetAvatar.BossEnragedRpc` (`NetAvatar.cs:198-204`), sent at 280-283 |
| Stage change | `StageArenaArtPresenter.RebuildForNewStage(crossfade)` → `ArenaStageCrossfade.Begin` (`StageArenaArtPresenter.cs:292`) | **yes** - the follower's `AdvanceToNextStage` rebuilds the arena the same way |

Boss position: host `WaveManager._bossRuntimeController.transform` (public as `DebugBoss`, 1631); client
`NetEnemy.s_boss` (`NetEnemy.cs:55-58`, 122-125), private, gone once the host despawns the proxy.

### 2.3 Stage-change hook

`ArenaStageCrossfade.Begin(outgoingRoot, seconds, deferredCleanup, core, coreFrom, oldCore)` (35-39) runs
for 1.6 s (`StageCrossfadeSeconds`, `StageArenaArtPresenter.cs:204`) and moves the Core from `coreFrom` to
its new place (`Initialize` 64-97). The call site has everything the wave needs: put the one call right
after `ArenaStageCrossfade.Begin` at `StageArenaArtPresenter.cs:292` -
`CombatVfxSpawner.SpawnStageChangeWave(coreFrom, ArenaSize.magnitude * 0.5f, theme.SpawnGateTint)`
(`ArenaSize` is public, 173). `ArenaStageCrossfade.cs` itself stays untouched.

### 2.4 Timing against the reward screens

Bursts run on scaled time. After a boss, the relic reveal (`RelicChoicePresenter`, which freezes time
through `GameplayTimeScaleGuard`) opens only after the defeat notice and the card (`CanOpenNow`,
`RelicChoicePresenter.cs:126-134`), so a 1.2 s eruption finishes before anything freezes.

## 3. Proposal

### 3.1 Code

- `CombatVfxBurstRuntime`: an optional start size and velocity - `Initialize(startSize, targetSize,
  lifetime, frames, velocity)`; the existing overloads pass `0.05f` and `Vector2.zero`. That gives the
  contracting ring (start 4, target 1) and flung sparks without a new component.
- `CombatVfxSpawner`: four public static methods, each using the intensity from `s_live`:
  `SpawnBossEruption(Vector2)`, `SpawnBossPhaseChange(Vector2)`, `SpawnStageChangeWave(Vector2, float, Color)`,
  and the enrage loop (below). Staggered parts run as a coroutine on `s_live`.
- `CombatVfxSpawner.OnEnable` subscribes `BossEvents.OnBossDefeated`, `OnBossPhaseChanged`,
  `OnBossEnraged` (unsubscribe in `OnDisable`).
- `BossEventArgs` gets `Vector2 Position` (optional last constructor parameter, default zero; the four
  calls in `BossEncounterTests` stay valid). `WaveManager.CreateBossEventArgs` (2417-2440) fills it: host
  `_bossRuntimeController.transform.position`, follower `NetEnemy.LastBossPosition`.
- `NetEnemy`: `public static Transform BossBody` (`s_boss?.transform`) and `LastBossPosition`, updated in
  the client `Update` while `s_boss == this`.
- Phase change online: `NetAvatar.BossPhaseChangedRpc(Vector2 position)` (`[Rpc(SendTo.NotServer)]`, like
  `BossEnragedRpc`), sent from `WaveManager.OnBossPhaseChanged` when `NetSession.IsHost`; the client calls
  `CombatVfxSpawner.SpawnBossPhaseChange` directly (not `RaiseBossPhaseChanged`, which would also drive the
  client's boss HUD and phase sound - not part of this package).
- Sounds: three `AudioCueData` fields on `CombatVfxSpawner` (`_eruptionCue`, `_enrageCue`,
  `_stageChangeCue`), set in `SampleScene.unity`, played through `AudioManager.PlayCueStatic`. The phase
  change keeps its existing cue (Audio 13, `BossAudioCuePlayer`).

### 3.2 The four effects

| Moment | Effect | Length |
| --- | --- | --- |
| **Boss defeated - eruption** | three death bursts staggered 0.12 s within 0.6 units of the body (order 46), then a ring (7 → 14 units, 0.6 s) + nova ring outward, 12-16 hit sparks with velocity 4-7 units/s outward, a core flare on the body (order 47); `Kick(0.45f, 0.6f)`; `_eruptionCue` | ~1.2 s |
| **Phase change** | `BossRuntimeController.SetTintOverride(Color.white)` (299) for 0.1 s (host; the tint reaches clients through `NetEnemy`), a ring contracting 4 → 1 units, then one nova ring out | ~0.6 s |
| **Enrage** | a red ring at the boss every 1.2 s (35 % alpha, size 3) while the boss lives: a coroutine on `s_live` that follows `BossBody` (client) or the host boss; stops on `OnBossDefeated`, when the body is gone or inactive; `_enrageCue` once | until death |
| **Stage change** | at crossfade start a ring from the Core to the arena's half-diagonal in `SpawnGateTint`, 1.0 s, order 44; one core flare on the Core; `_stageChangeCue` | ~1.0 s |

- **Readability:** everything sorts under UI canvases; enrage stays at 35 % alpha so telegraphs
  (BossArenaMarks at -5/-4, world order) stay readable.

## 4. Decisions

| # | Question | Recommendation |
| --- | --- | --- |
| V1 | Slow-motion on the killing blow? | **No** - time scale is shared with co-op and pause logic (`GameplayTimeScaleGuard`) |
| V2 | A new eruption sprite sheet later? | Only if the stacked sprites look thin in the shots; prompt then, not now |

## 5. Test

No Edit Mode test for the visuals. One for the data: extend `BossEncounterTests` with
`BossEventArgsCarriesPosition`. Autopilot (each effect logs `[Vfx] <moment> at (x, y)` from the spawner,
and the autopilot shoots 0.3 s later):

- `steam boss 1`: `vfx_boss_death_stageN`, `vfx_phase_stageN`, `vfx_stage_change_N` for N = 1-5.
- `steam tough boss 1`: `vfx_enrage_stageN` (the 3-minute cap needs `tough`).
- Online: `online god 2` with a player-build client (`-netautoready -netautofire -netshots`): the
  client's follower shots show the eruption and enrage; the client's `Player.log` has the `[Vfx]` lines.

## 6. Files

`CombatVfxSpawner.cs`, `CombatVfxBurstRuntime.cs`, `BossEventArgs.cs`, `WaveManager.cs`
(`CreateBossEventArgs`, `OnBossPhaseChanged`), `NetEnemy.cs`, `NetAvatar.cs` (one RPC),
`StageArenaArtPresenter.cs` (one call at 292), `SampleScene.unity` (three cue fields),
`DebugAutopilot.cs`, `BossEncounterTests.cs`.
