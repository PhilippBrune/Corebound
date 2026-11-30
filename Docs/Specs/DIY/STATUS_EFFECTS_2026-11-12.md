# Burn, Poison and Bleed - three rules the player can see, 2026-11-12

**Owner request (2026-11-11):** *"Burn soll nach dem Tod auf einen nahen Gegner überspringen. Gift soll
alle 5 Ticks 5 % mehr Schaden machen. Bleed soll 5-mal ticken und dann einen doppelten Proc an Schaden
machen. Diese sollen für den Nutzer auch erkennbar im Run sein."*

**Status:** **decided and built.** Owner, 2026-11-12: every recommendation (S1-S5 option 1). Section 7
records what was built and where it differs.

Evidence: `StatusEffectRuntime`, `StatusEffectData` and the three `StatusEffect_*` assets,
`CombatHitReceiver` (statuses, the two death spreads, the poison tint), `CombatVfxSpawner` (status
bursts), `PlayerCombatController` (poison chance per shot), `DamageProfile_PlayerScorcher` /
`_PlayerCryo` (the only damage profiles that apply a status); mockups drawn over the Steam capture
`06_salvage_fields_combat.png` (Stage 3).

---

## 1 · What is there

| Status | Numbers (asset) | Who applies it | What the player sees |
| --- | --- | --- | --- |
| **Burn** | 0.5 every 0.5 s for 2 s (4 ticks, 2.0) | the Scorcher weapon; the Catalyst's contagion passes it on | the flame impact burst once, when it is applied |
| **Poison** | 0.35 every 0.5 s for 4 s (8 ticks, 2.8) | cards with a poison chance, the Catalyst from the start; Virulent Strain passes it on at death | the burst (frost frames in acid yellow) and an acid tint on the enemy while it lasts |
| **Freeze** | -40 % speed for 1.5 s | the Cryo weapon | the frost burst |
| **Bleed** | - | - | - |

Rules all three share: one instance per status per enemy; hitting again **restarts** the clock; ticks
are credited to the weapon that last hit (kill quests); Target Painter's mark raises ticks too; the
Catalyst's statuses last longer.

## 2 · Where it stands

| What exists | What the player gets from it |
| --- | --- |
| A status is visible only at the moment it lands (one burst), Poison also as a tint | the player cannot tell whether an enemy is still burning, or how much a status still has to do |
| Burn ends with its target | a burning kill does nothing more; Burn has no identity beside "a bit of damage over time" |
| Poison is flat, and re-poisoning only restarts it | keeping an enemy poisoned is worth no more than poisoning it once |
| No Bleed | the owner's third status has no source, no rule and no look |
| Two death spreads already exist: Virulent Strain (Poison, card) and the Catalyst's contagion (all statuses, at two or more) | the "jump on death" for Burn reuses a search the code already does |

**The diagnosis:** the statuses differ in numbers, not in rules the player can learn by watching.
Each of the three below gets one rule and one cue that makes it visible.

---

## 3 · Mockups

| Burn · jumps on death | Poison · grows every 5 ticks |
| --- | --- |
| ![Burn](img/status_burn_proposal.jpg) | ![Poison](img/status_poison_proposal.jpg) |

![Bleed](img/status_bleed_proposal.jpg)

---

## 3b · The proposals

**Shared: a status row over each enemy (recommended for all three).** Up to three small icons
(Burn flame, Poison drop, Bleed blade) above the enemy's sprite while the status lasts, each with
its own count: Burn its seconds left, Poison its growth (+5 %, +10 % ...), Bleed its ticks (3 / 5).
It replaces nothing (the tint and the bursts stay) and is what makes the three rules readable in a
fight; bosses show the same row under the boss bar's name.

**Burn - jumps on death.** When a burning enemy dies, the burn passes to the **nearest** enemy
within **3 m** (the Catalyst's contagion radius is the yardstick). A flame arc - the shock arc,
tinted orange - draws the jump, the burn burst plays on arrival. The new burn is a full one (2 s), so
a pack that dies in a line burns down in a chain; it dies out by itself because a burn alone rarely
kills.

**Poison - grows every 5 ticks.** Each 5th tick adds **5 % of the base tick** to every later tick,
up to **+50 %** (ten steps, 50 ticks, 25 s of uninterrupted poison). Re-poisoning restarts the clock
but **keeps the growth** - that is the point: keeping an enemy poisoned is now worth more than
poisoning it once. The acid tint deepens with the steps, a pip row under the enemy fills, and
"+5 %" rises off the enemy at each step.

**Bleed - five ticks, then a double hit.** A new fourth status: **0.4 every 0.5 s, five times,
then one hit worth two ticks (0.8)** - 2.8 in total over 2.5 s, the same budget as Poison. While a
bleed runs, a new hit **does not restart it** (or the burst would never come); once it has burst the
enemy can bleed again. Five pips fill one per tick; the burst is a red splash with "×2". Colour:
deep crimson - VFX.md keeps orange-red for Burn and green for healing.

**Where Bleed comes from** (it has no source today): one new card, **Serrated Rounds** (Rare):
"20 % of your hits cause Bleed" - the same per-shot roll that Poison uses
(`PlayerCombatController`), so it works for every weapon and stacks with the Catalyst's poison.

---

## 4 · Decisions

**S1 - Burn on death**
1. jumps to the nearest enemy within 3 m, full 2 s, may chain - **recommended**
2. jumps once only (the jumped burn does not jump again)
3. jumps with the time it had left (dies out faster)

**S2 - Poison growth**
1. +5 % of the base every 5th tick, capped at +50 %, kept when re-poisoned - **recommended**
2. the same, but lost when it runs out *and* when re-poisoned (only one long poison grows)
3. +5 % compounding (×1.05 per step), no cap

**S3 - Bleed**
1. five ticks of 0.4, then one hit of 0.8; a running bleed is not restarted - **recommended**
2. the closing hit doubles everything the five ticks did (2.0 + 2.0)
3. every new hit restarts the count (the burst only lands if the player stops hitting)

**S4 - Bleed's source**
1. one new card, Serrated Rounds (Rare, 20 % of hits) - **recommended**
2. a weapon: the Rapid's crits cause Bleed
3. a class trait (a sixth class's signature)

**S5 - Making it visible**
1. the status row over every enemy (icons with their counts) plus each status's own cue (arc,
   pips, "+5 %", "×2") - **recommended**
2. only the per-status cues, no row
3. only the card texts and the weapon menu explain it

**Scope:** the rules apply to enemies and bosses. Statuses on the player (enemy Burn, the bosses'
Freeze) stay as they are - a Burn that jumps off a dying *player* has nowhere to go.

---

## 5 · How it would be built

| Piece | Where | Size |
| --- | --- | --- |
| Tick counter on a status | `StatusEffectRuntime` counts ticks; `Advance` returns the tick's damage with Poison's growth and Bleed's closing hit | S |
| Poison growth kept across re-poisoning | `CombatHitReceiver.TryApplyStatus` carries the old instance's step count into the new one | S |
| Bleed | `StatusEffectType.Bleed` (appended - the enum is serialized by index), `DamageKind.Bleed`, `StatusEffect_Bleed.asset` (0.4 / 0.5 s / 2.5 s), added to the three `_statusDefinitions` lists (enemies, bosses, the player's stays without it) | S |
| Burn jump | `CombatHitReceiver.HandleDeath` - next to `SpreadPoisonOnDeath`, the same overlap search, nearest only; `CombatVfxSpawner.SpawnShockArc` with a colour | S |
| Serrated Rounds | `CardEffectTarget.BleedChance`, the roll beside the poison roll, a card asset and its art prompt in `GRAPHICS_ASSET_PROMPTS.md` | M |
| Status row | a small world-space row under `CombatHitReceiver` like the Target Painter mark (sprites, not UI), three icons from `CardTagIconAtlas` (Burn, Poison exist; Bleed needs one cell) | M |
| Texts | `CardEffectDescriber`, the weapon menu's status line, the card tags - English and German | S |

Verification: an Edit Mode test per rule (growth steps and cap, five ticks then the double hit, the
jump picks the nearest live enemy and never the Core or a tower); then autopilot `cards1` (it already
applies the poison cards) and `class catalyst 1` for the contagion interplay, with screenshots of the
row. New art: one Bleed icon cell and the Serrated Rounds card art.

---

## 7 · As built (2026-11-16)

| Rule | As built |
| --- | --- |
| **S1 Burn jump** | `CombatHitReceiver.JumpBurnOnDeath`: the nearest living enemy or boss within 3 m (`PickNearest`, over the same hostile filter the Poison and contagion spreads use - never the Core or a tower) gets a full burn; an orange arc (`CombatVfxSpawner.SpawnBurnJump`, the shock bolt in flame orange, 0.35 s). A burn whose killing tick ran its clock out still jumps. |
| **S2 Poison growth** | `StatusEffectRuntime`: every 5th tick +5 % of the base tick for the ticks after it, ten steps at most (+50 %). Re-poisoning carries the steps *and* the progress towards the next step (a target re-poisoned every few ticks would otherwise never reach a fifth tick); a poison that has run out carries nothing. "+5 %" rises at each step, the acid tint deepens with the steps. |
| **S3 Bleed** | `StatusEffectType.Bleed` / `DamageKind.Bleed` / `CombatHitEffects.Bleed` (all appended), `StatusEffect_Bleed.asset` 0.4 every 0.5 s; after the fifth tick one hit of 0.8 with its own damage event, a red splash and "×2"; a running bleed is not restarted; it ends with that hit, not with its clock. On every enemy and boss, not the player. A crimson burst on apply. |
| **S4 Source** | Serrated Rounds / Gezackte Munition (Rare, tag Bleed): `WeaponModifierTarget.BleedChance` +20 %, rolled per shot beside the poison roll; in `CardPool_Default`. |
| **S5 Visible** | `StatusRowView`: over each enemy's sprite, per status an icon, a bar or pips and a count - Burn its seconds, Poison "+N %" with ten pips, Bleed "N/5" with five pips. Weapon menu and codex: "Burns on hit, jumps on death", "Poisons on hit, grows stronger over time", "Makes enemies bleed on hit". |

**Deviations:** bosses carry the row over their sprite like everyone else, not under the boss bar's
name (one place to look, no HUD change); Bleed has no icon cell yet - it borrows the Status icon,
tinted crimson in the row (Asset 119 in the register). The German texts were drafted through
OmniRoute (Antigravity) and corrected by hand ("Lässt bei Treffer bluten", "wird mit der Zeit stärker").

**Verified:** Edit Mode, 51 tests pass - 5 for the rules (growth per step, cap, carry across
re-poisoning, five ticks then the double hit once, a bleed not cut short by its clock) and 3 for the
jump target. Autopilot `class catalyst arsenal cards god 2` (Scorcher for Burn, the Catalyst and
Toxic Rounds for Poison, Serrated Rounds for Bleed): `burnJumps=1 poisonSteps=10 bleedBursts=8
bleedDmg=49.9`, no exception, a screenshot at the first of each (`status_*.png`): the arc, the "+5 %"
and the pips and counts over the enemies. **Not seen:** the row in German or at 720p, more than two
statuses on one enemy at once, the jump chaining through a line of enemies (one jump happened).
