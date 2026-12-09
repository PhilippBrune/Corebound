# Art for the Saboteur, the Splitter and the Mortar shell — proposal, 2026-12-07

**Roadmap 0.4:** *"Saboteur, Splitter, Mortar-Geschoss - heute eingefärbte Chaser/Bruiser und Kreise"*
(ENEMY_REWORK §6-7). **Owner 2026-12-07:** prompts into the register and generate them in Gemini.

**Owner 2026-12-07:** generated the three images by hand in Gemini (checkerboard painted, not alpha); A1
911 × 911; A2 one sprite each; wiring in 0.3.0.

Status: **placed and wired 2026-12-08** (slice 17 P12). The owner generated all three by hand on 2026-12-07
after `/gemini-art` failed; §3 steps 1-4 are built: own sprites for every stage, tints white, the shell
shrinking 1.6× → 1× on each landing circle (`BossMarkShell`, synced online by `NetBossMarks`), mirror
validated. The Saboteur is drawn 1.6× the other 911 × 911 enemies (1.4 still read thin) and turned -45°
so its down-left arms lead; both keep the hitbox the borrowed Chaser/Bruiser sheets gave them; boss XP
outside Endless now takes the Heat bonus too (owner 2026-12-08). Shots: `Temp/AutopilotShots/P12/`.

## 1. Where it stands

- `EnemyRuntimeController.ResolveStageSpritePath`: `enemy_saboteur` returns the Chaser's stage sprite,
  `enemy_splitter` the Bruiser's; `Enemy_Saboteur.asset` / `Enemy_Splitter.asset` tint them green / violet.
- A Mortar shell is only its landing circle (`EnemyMarks`, r 1.05) and a short flash on landing.
- Both enemies appear from Stage 3 on only, so **one sprite each** for every stage is enough.

## 2. The art (register: `Docs/AI/GRAPHICS_ASSET_PROMPTS.md`, Assets 150-152)

| Asset | Target | Reads as |
| --- | --- | --- |
| 150 Saboteur | `Assets/Art/Characters/Enemies/enemy_saboteur_topdown.png` | lean infiltrator with two reaching tool arms (clamp, spark prong), green coil, no gun |
| 151 Splitter | `Assets/Art/Characters/Enemies/enemy_splitter_topdown.png` | Bruiser-sized shell split by a glowing violet seam, held by three brackets, two mirrored halves |
| 152 Mortar shell | `Assets/Art/Combat/Projectiles/enemy_mortar_shell.png` | finned shell seen from above, hot orange nose, orange rim light; ~40 px in game |

## 3. Wiring, once the files exist

1. `ResolveStageSpritePath`: `enemy_saboteur` → `SaboteurSpritePath`, `enemy_splitter` →
   `SplitterSpritePath` (one path each, every stage).
2. `_spriteTint` in both enemy assets back to white (the identity is in the art now).
3. Mortar shell: during the windup, draw the shell sprite shrinking from 1.6× to 1× onto the centre of
   each landing circle, so the circle says *where* and the shell says *when*. Same `EnemyMarks` object,
   so `NetBossMarks` shows it online too.
4. Mirror + `validate` in `ArtPipelineRequest.txt`; autopilot `steam strong3 mortal boss 3` for shots of
   all three (S3 has Saboteurs, Mortars from S2).

## 4. Decisions

| # | Question | Recommendation |
| --- | --- | --- |
| A1 | Canvas size: the Chaser/Bruiser sheets are 1113 × 607 (not square), the newer enemies 911 × 911 | **911 × 911**, like Relay Warden and Zone Denier; the prompts ask for 1:1 |
| A2 | Per-stage variants like the older roles? | **No** - Stage 3-5 only, one sprite is enough |
| A3 | Retry Gemini, or another generator? | **Retry `/gemini-art 150 151 152`** in a day; if it fails again, the owner generates by hand |

## 5. Build order

Retry generation → check (no gun on the Saboteur, seam visible on the Splitter, alpha real) → wiring
steps 1-4.
