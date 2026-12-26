# Four new weapons — proposal, 2026-12-09

**Roadmap 0.6:** *"Weitere Waffen - Vision §16: EA-Updates bringen Waffen."*

**Owner decisions 2026-12-09:** two status weapons (**Shock**, **Bleed**) and two with a new behaviour
(**Glaive** - out and back, **Mine Layer** - mines behind the player). Fire and crit sounds synthesized
like the nine existing ones; icons and projectile sprites as Gemini prompts.

Status: **proposal, refined for the build 2026-12-14** (code and assets read, nothing compiled), planned
for 0.4.0 (slice 18, packages C1-C3).

## 1. Finding (checked in code, 2026-12-09)

- Nine weapons (Rapid, Twin SMG, Spread, Beam, Cryo Lance, Scatter Launcher, Nova Pulse, Railgun,
  Scorcher). Two carry a status (Cryo: Freeze, Scorcher: Burn). **Poison, Shock, Bleed and Vulnerable
  exist as rules** (`WeaponModifierTarget` ShockChance 18, VulnerableOnHit 19, BleedChance 20,
  PoisonChance 17) but no weapon is built around them.
- `ProjectileData` knows speed, lifetime, radius, pierce. **No projectile returns and none stands still**,
  so Glaive and Mine Layer need new rules in `CombatProjectile`.
- Icons: `weapon_icon_sheet.png` (Asset 102) is a 3 × 3 sheet, full.

## 2. Build facts (checked 2026-12-14)

### 2.1 What one weapon is (traced from Railgun by GUID)

All under `Assets/ScriptableObjects/Gameplay/`; copy the Railgun file, give it a fresh 32-hex GUID in a
new `.meta`, and change the fields below.

| Asset | Script GUID | Holds |
| --- | --- | --- |
| `Combat/Weapon_X.asset` | 866988846fbcee94db9b2e315b27225c | id, names (+`De`), refs to pattern, presentation, projectile, damage profile; **set bonuses and innate effects inline** (no separate assets) |
| `Combat/WeaponAttackPattern_X.asset` | 545a0ced82788134089574082d80d4fd | fire interval, projectiles per shot, spread, spawn distance, magazine, reload |
| `Combat/WeaponPresentation_X.asset` | 7a083ffac7218a849b14893fa3084ff4 | `_iconSheet` + `_iconCell`, colours, **`_fireClip` / `_criticalClip` AudioClips** and `_minFireCueIntervalSeconds` - weapon sounds are wired here, not as `AudioCueData` |
| `Combat/Projectile_PlayerX.asset` | c23467e541d3df7429768d96d4ab5f2c | speed, lifetime, radius, pierce; sprite from `_sprite`, `_projectSpritePath` or `_sheet` + `_sheetCell` |
| `Combat/DamageProfile_PlayerX.asset` | 7ea970fe7a7e3ec4eb30195f74436acd | base damage, `_applyStatusEffect`, `_statusEffectType` |
| `Cards/Card_Weapon_X.asset` | 04b43e4f37ab4f7ba068087eaf824db0 | `_rarity`, `_requiredUnlockId`, `_tags: [0]`, `_stackable: 1`, `_grantedWeapon` |
| `Shop/ShopOffer_Weapon_X.asset` | 8e73449cbad910a4ebf651b49747641c | `_offerType: 0`, `_cardData`, `_cost`, `_minStageIndex: 1`, `_maxStageIndex: 99`, `_selectionWeight` |

Entries in existing assets: `ShopOfferTable_Stage1.asset` (shared by `Shop_Stage1-5`),
`WeaponCatalog_Default._weapons`, `CardPool_Default._cards`, and one unlock in
`MetaProgressionDefinition_Default` (`_unlockId`, `_title`/`_titleDe`, `_summary`/`_summaryDe`, `_cost`,
`_targetSystem: Weapons`, `_requiresUnlockId`). The unlock id must be `"unlock_" + weaponId`
(`StartWeaponOptions.cs:65`, `FindUnlockFor`). No achievement or records list names weapon ids; only the
autopilot arsenal list does (`DebugAutopilot.cs:4741`).

Icon sheet 2: copy `SpriteSheet_WeaponIcons.asset` (script 5b1e0c7a9d2f4e6b8a3c1d0e9f7a6b52; `_sheetPath`,
`_columns 3`, `_rows 3`, cells `_name/_column/_row/_pixelRect`, all-zero rect = grid cell) as
`SpriteSheet_WeaponIcons2.asset`, `_columns 2`, `_rows 2`, path `weapon_icon_sheet_2.png`, four cells
`arc_caster` (0,0), `shredder` (1,0), `glaive` (0,1), `mine_layer` (1,1). The image has ~116 px gaps
between cells (x 452-568, y 444-588) - grid cells of 512 px include a strip of gap, which is transparent,
so the grid works; check the icons read centred in the loadout shot.

### 2.2 Rarity

`CardRarity` is Common 0, Rare 1, Epic 2, Legendary 3 - **there is no Uncommon**. Today: Rapid, SMG,
Spread, Scorcher, Beam Common; Cryo, Launcher, Nova Rare; Railgun Epic. W3 maps to **Arc Caster and
Shredder Rare, Glaive and Mine Layer Epic** (the same step apart the owner chose).

### 2.3 Status mechanics

- Freeze and Burn come from the damage profile (`_applyStatusEffect: 1`, `_statusEffectType` 1 / 0).
- **Shock and Bleed are modifier chances**, so the two weapons get **innate effects** on `Weapon_X`:
  Arc Caster `_target: 18` (ShockChance) `_value: 1.0`; Shredder `_target: 20` (BleedChance) `_value: 0.35`.
  Innate effects are added at `PlayerCombatController.cs:830-840`; the rolls happen in
  `CreateDamageContext` (850-901; Shock 877, Bleed 882).
- Shock chain: `CombatHitReceiver.cs:427-430` → `ChainShock` (441-490) with `RunCombatEffects.ShockTargets
  = 2`, `ShockRadius = 2.5`, `ShockDamageFraction = 0.5` (`CombatHitEffects.cs:40-42`). "Crit arcs to 3"
  is **one code change**: a `ShockTargetsFor(DamageContext)` that adds 1 when `IsCritical &&
  SourceId == "weapon_arc_caster"`, used in `ChainShock`.

`WeaponModifierTarget` (`WeaponModifierData.cs:10-45`), for the set bonuses: 0 Damage, 1 FireInterval,
2 ProjectileSpeed, 3 CritChance, 4 CritDamage, 5 AddProjectiles, 6 StatusChance, 7 Pierce, 8 CritEveryNth,
9 FullRing, 10 ExplodeOnExpire, 11 SlowOnHit, 12 HeldRamp, 13 SpreadMultiplier, 14 Magazine,
15 ReloadMultiplier, 16 ExplodeOnImpact, 17 Poison, 18 Shock, 19 Vulnerable, 20 Bleed, 21 FreezeChance.

### 2.4 Numbers today (working tree, 2026-12-14)

| Weapon | Interval s | Proj. | Spread ° | Mag / reload s | Base dmg | Speed / life / radius / pierce | Shop cost |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Rapid | 0.16 | 1 | 0 | 24 / 1.2 | 1.8 | 11 / 1.4 / 0.2 / 0 | 12 |
| SMG | 0.11 | 2 | 6 | 48 / 2.0 | 0.585 | 13 / 0.85 / 0.15 / 0 | 15 |
| Spread | 0.42 | 3 | 24 | 8 / 1.4 | 1.26 | 9 / 0.95 / 0.17 / 0 | 16 |
| Scorcher | 0.09 | 2 | 16 | 36 / 1.6 | 0.45 | 7.5 / 0.36 / 0.22 / 1 | 16 |
| Beam | 0.36 | 1 | 0 | 12 / 1.3 | 2.7 | 18 / 0.45 / 0.28 / 2 | 18 |
| Cryo | 0.48 | 1 | 0 | 10 / 1.4 | 2.52 | 15 / 0.6 / 0.22 / 1 | 18 |
| Nova | 0.75 | 8 | 0 | 6 / 1.5 | 1.17 | 7 / 0.5 / 0.18 / 0 | 20 |
| Launcher | 0.85 | 1 | 14 | 4 / 1.7 | 3.06 | 8.5 / 0.8 / 0.24 / 0 | 22 |
| Railgun | 1.05 | 1 | 0 | 3 / 1.9 | 8.1 | 32 / 0.55 / 0.2 / 4 | 26 |

Unlock costs: Nova 35, Launcher 40, Railgun 45.

### 2.5 `CombatProjectile` today (`Gameplay/Combat/CombatProjectile.cs`, 459 lines)

Pooled; fields 9-21; player-shot budget `ActivePlayerProjectileCount` (95, `PlayerCombatData.ProjectileBudget`
60). `FixedUpdate` 103-128 moves by `MovePosition`, counts lifetime, explodes on expiry if nothing was hit;
`OnDisable` 130-137; `Explode(fusedRound)` 143-197 (OverlapCircle with `_explosionRadius` and
`_explosionDamageScale`, skips `_hitTargets`); `OnTriggerEnter2D` 207-303 - a wall (no receiver, not a
trigger) releases at 224-230, `_hitTargets.Add` 235, the drawn (remote) branch 245-260, ExplodeOnImpact
then Release 287-293, pierce 296-302. `LaunchAs` 335-409 resets every field and calls `NetShots.OnLaunched`
(405). `SetSplash` 412-416, `Release` = `SetActive(false)` 418-421.

### 2.6 Online

A client's own shots fly locally and harmless, and go to the host (`NetShots.FireForRemote` →
`LaunchForRemotePlayer`, owner = the client's avatar), where they deal the damage. The host's shots are
drawn on clients (`LaunchDrawn`, owner null). So: a host-side Glaive returns to the client's **avatar**; a
drawn Glaive has no owner and returns to its launch point. Mines: the host's copy decides the burst; the
drawn copy only shows it. W1 ("host owns every mine") is what this path already does - no new sync.

## 3. Proposal

### 3.1 The four weapons (starting numbers, tune in play)

| | Arc Caster / Bogenwerfer | Shredder / Reißer | Glaive / Gleve | Mine Layer / Minenleger |
| --- | --- | --- | --- | --- |
| id | `weapon_arc_caster` | `weapon_shredder` | `weapon_glaive` | `weapon_mine_layer` |
| Interval / proj. / spread | 0.5 / 1 / 0 | 0.22 / 3 / 10 | 0.9 / 1 / 0 | **2.2** (was 0.8) / 1 / 0 (spawn distance 0) |
| Mag / reload | 10 / 1.4 | 24 / 1.6 | 4 / 1.6 | 6 / **2.5** (was 2.0) |
| Base damage | 1.8 | 0.6 | 3.0 | **10** (was 4.5) (burst share 1.0) |
| Speed / life / radius / pierce | 14 / 0.5 / 0.2 / 0 | 14 / 0.35 / 0.12 / 0 | **12.5** (was 9) / 1.2 (turns at 0.6) / 0.35 **hit at drawn size** / 99, spin 900 °/s | 0 / **16** (was 12) / 0.3, burst radius 1.6, arm 0.4, max alive 6 |
| Rule | innate Shock 1.0; crit arcs to 3 | innate Bleed 0.35 | returns | stationary |
| Rarity / shop cost / unlock | Rare / 20 / 40 | Rare / 20 / 40 | Epic / 24 / 55, requires `unlock_weapon_arc_caster` | Epic / 24 / 55, requires `unlock_weapon_shredder` |
| Projectile art | tinted Rapid bolt | tinted SMG splinter | `player_glaive_blade.png` | `player_mine.png`, cell 0 unarmed, cell 1 armed |

**Tuned 2026-12-16 (slice 18 T, owner):** Glaive reach 9 × 0.6 = 5.4 m → 12.5 × 0.6 = 7.5 m (Spread 8.6, Arc Caster 7,
Launcher 6.8), and `ProjectileData._hitsAtDrawnSize` (only the Glaive) makes its hitbox the drawn 0.35 radius instead of
the sprite-local one (~0.024 world); C2 had 104 hits from 2187 throws. Mine Layer: one magazine took 5 × 0.8 + 2.0 = 6 s
for 6 mines, so the cap of 6 burst each after ~6 s (C3: 89 % capped, 5 hits from 1909). Now 5 × 2.2 + 2.5 = 13.5 s per
magazine = ~13.5 s on the floor before the cap (lifetime 16 so the cap, not expiry, decides); damage per mine ×2.2 so the
nominal rate stays 4.5 → 4.4 per second. Cap unchanged (6), so the projectile budget is unchanged.

Set bonuses (five tiers, existing kinds):

| Weapon | 1 | 2 | 3 | 4 | 5 |
| --- | --- | --- | --- | --- | --- |
| Arc Caster | Damage +15 % | FireInterval ×0.85 | Damage +30 %, FireInterval ×0.85 | CritChance +0.1 | Vulnerable |
| Shredder | Damage +15 % | +1 projectile | Damage +30 %, +1 projectile | Bleed +0.15 | Pierce +1 |
| Glaive | Damage +15 % | Magazine +1 | Damage +30 %, Magazine +1 | +1 projectile | CritEveryNth 3 |
| Mine Layer | Damage +15 % | Magazine +1 | Damage +30 %, Magazine +1 | CritDamage ×1.25 | SlowOnHit |

### 3.2 New `ProjectileData` fields (all default off, so the nine existing projectiles are unchanged)

`_returnsToOwner` (bool), `_spinDegreesPerSecond` (float), `_stationary` (bool), `_armSeconds` (0.4),
`_maxAlive` (6), `_burstRadius` (float), `_armedSheetCell` (string).

### 3.3 `CombatProjectile` rules

Reset every new field in `LaunchAs`. Put the pure decisions in a static `ProjectileFlightRules` so tests
reach them without a scene.

**Returning (Glaive):**

- At half the lifetime it turns: clear `_hitTargets`, reset the pierce count, steer toward `_owner`
  (`_launchOrigin` when the owner is null - drawn shots).
- The return leg gets a fresh lifetime budget; it is caught when the distance is under
  `max(0.4, radius)` and released without exploding (W2).
- A wall hit on the way out starts the return instead of releasing.
- ExplodeOnImpact on a returning projectile explodes but does not release.
- Spin: rotate the sprite transform by `_spinDegreesPerSecond`.

**Stationary (Mine Layer):**

- Speed 0; the collider is off until `_armSeconds`, then on and the sprite switches to `_armedSheetCell`.
- An enemy touching an armed mine → `SetSplash(_burstRadius, 1f)` + `Explode`, then release; at the end of
  the lifetime it bursts the same way (no "nothing hit" condition).
- A drawn mine only plays `CombatVfxSpawner.SpawnSplashBurst` before release.
- A static list of live stationary projectiles per owner and data: at `_maxAlive` the oldest bursts;
  entries leave in `OnDisable`.
- Mines count toward the player projectile budget (95); 6 per Mine Layer is far below it.
- Known limit: Ring Discharge (FullRing) on mines lays a ring that bursts all at once - accepted, write it
  as a `shortcut:` comment.

### 3.4 Art and sound

- Asset 153 `weapon_icon_sheet_2.png`, Asset 154 `player_glaive_blade.png`, Asset 155 `player_mine.png`
  are **delivered** (checked 2026-12-14): RGBA with real alpha, no checkerboard, already mirrored
  byte-identical into `Assets/StreamingAssets/Art/`, `.meta` files present. Sheet 2 is 1024², all four
  cells filled; the blade is 1024² (bbox 71-838 × 100-908); the mine is 1408 × 704 as two 704 cells (left
  grey unarmed, right red armed). No processing needed. Their register status lines (153-155) still say
  OPEN - set them to delivered and wired in package C.
- Fire and crit clips: 8 new WAVs from `Tools/synth_sfx.py` (STAGE_AUDIO §3), set as `_fireClip` /
  `_criticalClip` on the four presentations.

## 4. Decisions

| # | Question | Answer |
| --- | --- | --- |
| W1 | Mines also on friends' side online? | **Yes**, the host owns every mine (already how shots work, §2.6) |
| W2 | Glaive caught early (player walks into it)? | Released, no bonus |
| W3 | Rarity | Arc Caster, Shredder **Rare**; Glaive, Mine Layer **Epic** (there is no Uncommon, §2.2) |

## 5. Test

Edit Mode, `Assets/Editor/Tests/NewWeaponRuleTests.cs`:

- `ReturningBladeTurnsAtHalfLifetime`
- `ReturningBladeIsCaughtNearItsOwner`
- `TurnClearsTheHitList`
- `MineDoesNotCollideBeforeArming`
- `SeventhMineBurstsTheOldest`
- `ArcCasterCritArcsToThree`
- `ShredderBleedChanceComesFromItsInnateEffect`
- `NewWeaponsAreCompleteData` (each of the four ids: catalog entry, card, shop offer, unlock with the
  `unlock_` id, icon cell present, fire clip set)

Autopilot: a new token `newarms` in the place of `arsenal` (parsed at `DebugAutopilot.cs:541-548`, loadout
at 4739-4741) fills the slots with the four new weapons plus Rapid and Spread: `newarms god 1`, and for
mines on a boss `newarms strong3 mortal boss 2`. Proof: a `WEAPON <id> hits= arcs= bleeds= returns=
mineBursts= dmg=` line per weapon in the SUMMARY (beside `OnSummaryDamage`, 4806) and `steam newarms god 1`
shots `weapon_glaive_air`, `weapon_mines_armed`. Online: `online newarms god 2` (host) and a player-build
client with `-netautoready -netautofire -netshots`; the client's follower shots show the host's blade and
mines drawn.

## 6. Build order

1. Arc Caster + Shredder (data, the innate effects, the crit-arc line, icon sheet 2).
2. Returning projectile + Glaive.
3. Stationary projectile + Mine Layer.
4. Register status lines 153-155.

## 7. Files

New per weapon: `Weapon_`, `WeaponAttackPattern_`, `WeaponPresentation_`, `Projectile_Player`,
`DamageProfile_Player`, `Card_Weapon_`, `ShopOffer_Weapon_` (+ `.meta`); `SpriteSheet_WeaponIcons2.asset`.
Edited: `ProjectileData.cs`, `CombatProjectile.cs`, new `ProjectileFlightRules.cs`, `CombatHitReceiver.cs`
(crit arc), `MetaProgressionDefinition_Default.asset`, `WeaponCatalog_Default.asset`,
`CardPool_Default.asset`, `ShopOfferTable_Stage1.asset`, `DebugAutopilot.cs`, new `NewWeaponRuleTests.cs`,
`Docs/AI/GRAPHICS_ASSET_PROMPTS.md` (status lines only).
