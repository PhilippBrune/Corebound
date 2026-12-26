# Art and VFX

Current as of 0.4.4 (2026-12-26).

## What it is for

Everything the player sees in the arena: style, sprites, sheets, stage art, effects and what each colour means. Art exists to make fights readable first and pretty second. Prompts and delivery status of every sprite live in `Docs/AI/GRAPHICS_ASSET_PROMPTS.md`; how files get generated and imported is in `Docs/AI/ART_PIPELINE_AUTOMATION.md`.

## Rules

### Style

- Flat top-down 2D, orthographic, techno-fantasy. No tilted or 3/4 view in any sprite: mixed perspectives read as broken.
- Strong silhouettes and few small details. An enemy must be recognisable at its size in play.
- No text inside a sprite, because every text exists in English and German. The logo is the only exception.
- Decoration never covers anything the player must react to.

### Delivery check for new art

1. The file is at the path the prompt names.
2. It is a PNG with real transparency: transparent corners, and a transparent centre for frames.
3. No checkerboard painted into the pixels.
4. No text, no 3/4 perspective.
5. Validate Art Pipeline reports nothing, and the prompt's `**Status:**` line is updated.

### How art is loaded

- The game reads art as raw bytes from `Assets/StreamingAssets/Art/`, a mirror of `Assets/Art/`. Only the Editor falls back to `Assets/Art/`.
- After adding or replacing art, run *Heartforge > Validate Art Pipeline* and sync. The Windows build syncs the mirror by itself.
- Only `.png`, `.jpg` and `.jpeg` are mirrored. Files starting with `be_` are the owner's backups: never mirrored, never deleted.
- The validator checks missing and stale mirror files, every path in `StageThemeData`, every `SpriteSheetData` cell, opaque corners and centres, and painted checkerboards. It goes by file name: `_frame`, `_icon`, `_badge`, `_pips` and `_indicator` must be cut out.
- A sheet with several cells gets a `SpriteSheetData` asset (`Assets/ScriptableObjects/Art/`). Code names a cell; the asset knows the path, the grid or the pixel rectangle. Grid numbers never go into code.
- Player and enemy-shot sprites are trimmed to their visible figure at load, so padding in the file does not change their size in the game.

### Stage art

Each stage has a `StageTheme_StageN` asset with texture paths and tints.

| Piece | File | Size and layout |
| --- | --- | --- |
| Ground | `stageN_ground_tileset.png` | 8 columns by 4 rows; Stage 1 1113 x 607, Stages 2-5 1408 x 768 |
| Props | `stageN_prop_set.png` | measured pixel rectangles in `SpriteSheet_StagePropsN`; Stage 1's 7 x 3 grid is only the fallback for a cell without a name |
| Wall | `stageN_wall_set.png` | 512 x 163, tiled along every wall edge |
| Landmark | `stageN_landmark.png` | the block in the middle of the arena |
| Side panel | `stageN_side_panel.png` | 1024 x 2048, beside the arena on wide screens |
| Build pad | `tower_pad_stageN.png` | under a tower slot |
| Barricade | `barricade_set.png` | left half open socket, right half raised; shared by all stages |
| Spawn gate | `stage1_spawn_gate.png` | shared, tinted per stage |
| Core | `core_main_sprite.png` | shared |

Ground tileset cells, as row and column counted from 1:

| Use | Cells |
| --- | --- |
| Corners | (1,1), (1,8), (4,1); the bottom right corner is (1,1) turned by 180° |
| Top edge | (1,2), (1,3), (1,4), (1,6), (1,7) |
| Bottom edge | (2,6), (4,2), (4,3), (4,4), (4,5) |
| Left and right edge | (2,1), (3,1) and (2,8), (3,8) |
| Plain floor | (1,5), (2,2)-(2,5), (2,7), (3,2)-(3,5) |
| Floor with detail | (3,6), (3,7), (4,6), (4,7), (4,8) |

(1,5) is plain floor although it sits in the top row.

- A dark veil (`_groundVeil`) lies over the floor, so units and shots stand out from it. Stage 2 has a stronger one.
- `stageN_boundary_set.png` is only the fallback for a stage without a layout or wall piece.
- Which layout is used and where walls stand: [Waves_and_Arena](Waves_and_Arena.md).

### Enemy, boss and player art

- Chaser, Bruiser, Ranged Pressure, Zone Denier and Relay Warden have one sprite per stage. `EnemyRuntimeController.ResolveStageSpritePath` picks it; a new stage needs five new sprites and their paths there.
- Saboteur and Splitter have one sprite for all stages. The Saboteur is drawn 1.6 times larger and turned by -45°, because its file faces diagonally.
- One sprite per boss, one per class. Towers are a base and a head that turns.
- Sprites carry the colour. Their tint stays white, except for status effects.

### Colours and their meaning

| Colour | Meaning | Where |
| --- | --- | --- |
| Gold | critical hit | `CombatVfxSpawner.CriticalSparkColor` |
| Orange | Burn | status row, flame frames |
| Pale blue | Freeze, slow | frost frames |
| Acid yellow (0.85, 0.95, 0.3) | Poison | status row, tint |
| Crimson (0.86, 0.12, 0.24) | Bleed | status row, burst |
| White-blue (0.82, 0.9, 1) | Shock arc | `CombatShockArcRuntime` |
| Pink (1, 0.35, 0.75) | Target Painter mark | `CombatHitReceiver.MarkColor` |
| Light blue (0.45, 0.85, 1) | player shield | `PlayerSupportEffects` |
| Red-orange (1, 0.4, 0.18) | every enemy and boss shot | `CombatProjectile.HostileShotTint` |
| Green | healing and repair only | not used for damage |
| Grey, blue, violet, amber | Common, Rare, Epic, Legendary | `UITheme_Default` |
| Amber, cyan, magenta | P1, P2, P3 | `CoopSession.Colours` |
| Red, cyan, yellow | low-health screen edge of P1, P2, P3 | `LowHealthVignette` |

### Shots

- Every enemy shot has the same red-orange, a dark outer rim and a thin bright edge, whatever its data says. Its hitbox is 1.5 times the data radius (`HostileDrawScale`), and the picture is another 1.8 times larger (`HostileVisualScale`) without touching the hitbox.
- Player and tower shots are drawn at 80 % opacity (`OwnShotAlpha`). Mines and the Glaive stay solid.

### Sorting order

| Order | What |
| --- | --- |
| -30, -29 | floor outside the arena, side panels |
| -25 | darkening outside the arena |
| -20 to -17 | floor tiles, veil, mask, solid mass behind walls |
| -9 to -7 | walls, gates, landmark, small cover, Core threat lines |
| -6, -5 | pickups, event discs, build pads |
| -5, -4 | boss zones and telegraph marks |
| -3 | player and tower shots |
| -2 | Core |
| -1 | glow under a boss or enemy |
| 0 | units |
| 2 | enemy shots |
| 30 to 41 | shield, drone, status icons and badges |
| 44 to 47 | hit effects; Core damage is on top (47) |
| 58 to 60 | world text, critical numbers |

A player's own shots can never hide an enemy shot or a telegraph.

### Effects

`CombatVfxSpawner` listens to the combat, weapon and boss events and draws the matching effect.

| Moment | Effect |
| --- | --- |
| Player hit | spark in the weapon's impact colour, 0.16 s |
| Critical hit | gold spark 1.8 times larger, and the damage number |
| Shot fired | muzzle flash in the weapon's colour, in front of the player |
| Core hit | red flare instead of a spark; the highest priority of all |
| Explosion | burst drawn at the real damage radius |
| Enemy death | 0.3 s: white flash, shrink and tip over, up to 6 sparks (`EnemyDeathGhosts`, pooled) |
| Boss arrival | gold ring 7 m wide, nova ring, camera kick |
| Boss phase change | white flash and a ring closing from 6 m to 1.5 m wide, then a nova ring |
| Boss enraged | red ring every 1.2 s at 35 % opacity until it dies |
| Boss death | three bursts, a ring growing from 7 to 14 m wide, 12-16 sparks, camera kick 0.45 for 0.6 s; about 1 s in all |
| Stage change | ring from the Core in the new stage's gate colour, 1 s; the old arena fades over 1.6 s |
| Salvage Cache appears | ring opening to 5 m wide |

- An area effect is drawn at the size it really hits.
- The card screen waits for these moments: 1.2 s after a wave, at least 2.5 s after a boss (`WaveManager.WaveClearBeatSeconds`, `BossClearBeatMinSeconds`).
- **Effects Intensity** (setting) scales size and opacity of effects, but never below 40 %. It reduces effects; it never removes information.
- **Graphics quality** draws 40 %, 70 % or 100 % of the frequent decorative bursts at Low, Medium and High (`SettingsManager.VfxDensity`): sparks on enemies, muzzle flashes, status puffs. Criticals, deaths, Core hits, enemy hits and boss effects always show. Death sparks: 0, 3 or 6.

## Where it lives

| Path | Role |
| --- | --- |
| `Assets/Art/`, `Assets/StreamingAssets/Art/` | source art and its shipped mirror |
| `Assets/ScriptableObjects/Art/` | sprite sheet assets |
| `Assets/ScriptableObjects/Gameplay/Waves/StageTheme_StageN.asset` | paths and tints per stage |
| `Gameplay/Shared/DebugSpriteFactory.cs` | loads, trims, slices and caches all runtime art |
| `Gameplay/Shared/StageArenaArtPresenter.cs` and `.Layout.cs` | builds the arena |
| `Gameplay/Shared/ArenaStageCrossfade.cs`, `SpawnGateVisuals.cs` | stage fade, gate glow and badges |
| `Gameplay/Combat/CombatVfxSpawner.cs`, `EnemyDeathGhosts.cs` | effects |
| `Gameplay/Bosses/BossArenaMarks.cs` | telegraph discs, rings and lanes |
| `UI/Cards/CardArt.cs`, `CardFaceBuilder` | card frames and faces |
| `Assets/Editor/StreamingArtMirrorTool.cs` | validator and mirror sync |
| `Tools/cutout_background.py`, `build_arena_layouts.py`, `build_card_frame_standins.py` | art and layout helpers |

## Decisions

- The game stays 2D (2026-09-21, confirmed 2026-12-26): all art is flat top-down, and a tilt would mean redrawing everything. Painted light, shadows and layers may suggest depth.
- Art is read from StreamingAssets, not imported sprites: a file can be replaced without touching a scene.
- Green means healing only, which is why Poison is yellow.
- Enemy shots are drawn larger but hit as before (2026-12-17): they were hard to see, not too harmless.
- Enemy and own shots must differ at a glance (2026-12-17): on Stage 5 they looked alike.
- Transition effects use existing sprites, no new art and no slow motion (2026-12-09).
- P3's screen edge is yellow although the ring is magenta (0.4.1): easier to tell from red.
- `be_*` files stay in the repository (2026-12-26): they are the owner's originals.

## Limits and traps

- **A missing mirror file looks perfect in the Editor and is blank in the build.** 39 files were missing this way once. Always validate.
- `StageThemeData` paths are plain text. A renamed file becomes a blank, not an error.
- `Texture2D.whiteTexture` is 4 x 4 pixels. `CreateSquare(100)` is 0.04 units wide; use `CreateSquare(UnitPixelsPerUnit)` for one unit.
- Runtime textures have no mipmaps unless asked for. Art drawn far below its file size flickers without them, and there is no half-size texture mode for Low quality.
- Ordinary bursts in `CombatVfxSpawner` create a new object each; only enemy deaths are pooled. Very dense effects need a pool first.
- Rebuilding the arena must rename and deactivate the old root before `Destroy()`. The old object stays findable for the rest of the frame, and the new arena would be built inside it.
- `SpriteDrawMode.Tiled` needs `SpriteMeshType.FullRect`. A tight mesh silently stretches instead.
- A burst drawn at a fixed screen size on the player hides the player. Muzzle flashes sit 1.5 radii ahead of the shot's origin for that reason.
- Whiteout's frost rings have low contrast on the Stage 4 floor. Not yet judged by the owner.
