# A sound and an effect of its own for every weapon — proposal and as built, 2026-12-07

**Roadmap 0.5:** *"Eigener Klang und eigene Effekte pro Waffe - WeaponPresentationData"* (Backlog §5).
**Owner 2026-12-07:** the sounds and effects are to be made now, not only proposed.

**Owner decisions 2026-12-07:** P1 keep the synthesized clips; P2 no per-weapon muzzle shapes; P3 not
asked, stays as recommended (no online flash).

Status: **built 2026-12-07** (stand-ins, synthesized). Compiles; plays without errors in two autopilot
runs (`steam arsenal god 1`). **Not heard by anyone yet** - agents cannot hear audio.
Ships in 0.3.0 (2026-12-08).

## 1. Where it stood

`WeaponPresentationData` already existed for all nine weapons (backlog §5 still called it open), with
distinct colours and frequencies per weapon. But:

- all 18 clip fields (`_fireClip`, `_criticalClip`) were empty, so every weapon played a plain sine tone
  from `ProceduralToneFactory`;
- `MuzzleColor`, `MuzzleRadius`, `MuzzleDurationSeconds` and `ImpactColor` were **read by nothing**. Every
  player hit drew the same pale spark, whatever the weapon.

## 2. Sounds (built)

`Tools/synth_sfx.py` now also writes `Assets/Audio/SFX/sfx_weapon_<id>_fire.wav` and `_critical.wav`
for the nine weapons. Each weapon gets its own family, so six slots firing at once stay apart
(Weapons.md, Audio):

| Weapon | Fire | Character |
| --- | --- | --- |
| Rapid | 0.08 s | band-passed crack + short thump + click |
| Twin SMG | 0.06 s | light high tick |
| Spread | 0.20 s | low-passed blast + heavy thump + rattle |
| Beam | 0.16 s | falling buzzy zap over a hum |
| Cryo Lance | 0.20 s | glassy bell chime + icy hiss |
| Scatter Launcher | 0.28 s | low tube "thoonk", puff, latch click |
| Nova Pulse | 0.30 s | rising swell into a ring with a fifth |
| Railgun | 0.36 s | snap, falling zing, struck steel, deep body |
| Scorcher | 0.18 s | flame whoosh + roar + crackle |

The **critical** clip is the same shot plus a bright steel ping rising two semitones, pitched per weapon
(the shot stays recognisable, the ping is the payoff). The script asserts per weapon that the ping band
carries at least twice the energy of the plain shot (measured ×6 to ×517), plus no clipping, no edge
click and no DC. The fire centroids spread from 380 Hz (Launcher) to 10.9 kHz (SMG).

The four older synthesized clips are byte-identical after the re-run (the weapons are appended, so the
seeds of the first four did not move).

**Volumes.** The sine stand-ins were full-scale tones; the new clips are short and transient, so at the
old volume they would have been up to 19 dB quieter. Each `_fireVolume` / `_criticalVolume` was scaled
so the loudest 50 ms of the clip lands at about -12 dBFS, the level of the other SFX (e.g. SMG fire
0.035 → 0.074, Launcher fire 0.08 → 0.035). **This needs ears**: if one weapon sticks out, change only its
two volume fields.

## 3. Effects (built)

`CombatVfxSpawner` (no new component, no scene change):

- **Muzzle flash** on `WeaponEvents.WeaponFired`: the hit-spark art tinted in the weapon's `MuzzleColor`,
  sized by `MuzzleRadius` (×1.25 on a crit), lasting `MuzzleDurationSeconds`, placed 1.5 radii ahead of the
  origin along the shot, under the hit sparks (sorting 44).
  *First version drew it at full diameter on the origin; the autopilot shot showed six flashes covering
  the player, so it was shrunk and moved forward.*
- **Impact colour**: a player hit whose `DamageContext.SourceId` names a weapon draws its spark in that
  weapon's `ImpactColor` (Cryo pale blue, Scorcher orange, Nova violet …). Crits keep the gold spark,
  Core hits keep the Core flare.
- Effects Intensity (Settings) scales both, like every other burst.

## 4. Open

| # | Question | Recommendation |
| --- | --- | --- |
| P1 | Keep the synthesized clips for EA or record/commission real ones? | **Keep for 0.4/0.5**, replace when the audio pass for 0.6 ("SFX pro Waffe, Turm und Gegner") happens |
| P2 | A muzzle *shape* per weapon (cone for Spread, ring for Nova) instead of one starburst tinted? | Only with art: one small sheet of 9 muzzle cells (would be a new Asset); the data already has room (`_iconSheet` pattern) |
| P3 | Online friends' shots | they draw no muzzle flash (their fire event is not raised on this PC); add only if it is missed |

## 5. Owner check

Play any run with two or three different weapons (or `steam arsenal god 1` and watch), and listen:
is any weapon too loud, too quiet, or annoying on repeat? SMG and Rapid fire most often.

## 6. Files

`Tools/synth_sfx.py`; `Assets/Audio/SFX/sfx_weapon_*` (18 WAV + .meta);
`Assets/ScriptableObjects/Gameplay/Weapons/WeaponPresentation_*.asset` (clips, volumes);
`Assets/Scripts/Gameplay/Combat/CombatVfxSpawner.cs`.
