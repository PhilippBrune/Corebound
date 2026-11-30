# Enemy rework - every enemy a threat with a job, 2026-11-24

**Owner request (playtest 0.2.4):** "Create a concept for a rework of all enemy types. Some don't even do
damage and just run away."

**Status:** **built 2026-11-25 for 0.2.6** - owner: "E1-E7 inkl. neuer Typen". What was built and its numbers are in
section 7; the E7 retune is open (section 7, last bullet).

Evidence: `EnemyBehaviour_*.asset`, `EnemyAttack_*.asset`, `EnemyRuntimeController`, `CombatProjectile`
(`PlayerBoltDamageShare`), the elite modifiers `EnemyElite_*`.

---

## 1 · What is wrong today

| Enemy | What it does | Why it feels harmless |
| --- | --- | --- |
| **Chaser** (fast, 2.8) | runs at the player, short dash, contact 1.0 every 0.55 s | the only one that reliably hurts; dies before it matters in numbers |
| **Ranged** (1.9) | keeps 4.1 away, strafes, one bolt every 1.4 s, slows | **its bolts hit the player for 5 %** (`PlayerBoltDamageShare`, set 2026-11-18 when bolts got their drawn size): 1.2 × 0.05 = 0.06 of ~8 health - it strafes away and never matters |
| **Bruiser** (slow, 1.4) | walks in, short charge, contact 2.1 | slow enough to be shot before it arrives; its charge reads as a stumble |
| **AreaControl** (1.25) | ignores the player, walks to 5.2 from the Core, fires 10-bolt rings | the rings are the same 5 % bolts for the player; it only threatens the Core |
| **Support** (2.6) | **never attacks** (by design), buffs others +30 % speed / +35 % damage, keeps 3 away | reads as "runs away"; nothing tells the player it is the buffer |

The root cause is one number and one role: the 5 % bolt share made every shooting enemy harmless to the
player, and the support was built to be shot first but nothing says so.

## 2 · The proposal: five roles, each with a threat and a counter

Every enemy gets **one clear threat to the player or the Core**, **one tell** (what you see before it
hurts), and **one counter** (what you do about it).

| Enemy | New threat | Tell | Counter |
| --- | --- | --- | --- |
| **Chaser** | packs of 3-5, contact 1.0, a lunge from 2.5 away | a short crouch and glow 0.3 s before the lunge | step aside, or a spread weapon |
| **Ranged → Gunner** | aimed bolts at **full damage on a marked line** (as the boss's marked fields): a red line shows the shot 0.5 s ahead; the bolt itself stays at 5 % so missed shots don't nibble | the line | leave the line; close in - it backs off slowly (strafe 0.78 → 0.4) |
| **Bruiser** | charge with a lane telegraph like the boss's Forge Charge; **into a wall or tower it stuns itself 1.5 s** and takes +50 % | the lane | sidestep and punish; never charges through the landmark |
| **AreaControl → Mortar** | lobs 3 shells at the player's spot and 1 at the Core; each shell a marked circle that hits on landing | circles on the ground | keep moving; kill it at its post (it stands still) |
| **Support → Warden** | buffs as today **and** shields the nearest ally (absorbs 3 hits); a visible tether to the buffed ones; flees from the player at 3 | tethers and a ring | shoot it first - the shield drops when it dies |

Plus two **new** types for later stages (optional, section 4 E6):
- **Saboteur:** goes for towers, not the Core or the player; disables one for 4 s on contact.
- **Splitter:** splits into two Chasers on death.

**Health and numbers** stay on the stage tables; the rework changes behaviour and damage, not counts.

## 3 · How it fits what exists

- Marked-field damage is already built for bosses (0.2.5, `BossRuntimeController.HitMarkedField`): the
  Gunner and the Mortar reuse it with a smaller field; the 5 % bolt share stays for plain bolts.
- The Bruiser's lane and stun reuse the boss's Forge Charge code (`BossArenaMarks.Lane`, stagger).
- The Warden's shield is a status on the shielded enemy (like Vulnerable), drawn as a ring.
- Online: telegraphs of normal enemies would need the same drawing as the boss's (`NetBossMarks` reads
  only boss marks today) - one more name prefix.
- Elites (Anchor, Relentless, Splitshot) stay modifiers on top.

## 4 · Decisions

| # | Question | Recommendation |
| --- | --- | --- |
| E1 | Shooting enemies hurt through marked lines/fields at full damage, plain bolts stay 5 % | **Yes** - same rule as the bosses now |
| E2 | Bruiser charges with a lane and stuns itself on walls | **Yes** |
| E3 | AreaControl becomes the Mortar (shells at the player and the Core) | **Yes** - it should threaten you, not only the Core |
| E4 | Support becomes the Warden (shield + tethers) | **Yes** - keeps "shoot me first", makes it visible |
| E5 | Chasers come in packs of 3-5 with a telegraphed lunge | **Yes** |
| E6 | Two new types (Saboteur, Splitter) | **Later**, after E1-E5 are played |
| E7 | Retune player health/damage after the rework | **Yes**, with mortal autopilot runs before/after (damage taken per stage) |

## 5 · Build order (after the decisions)

1. Marked line/field for Gunner and Mortar (reuse), Bruiser lane + stun - 1 round.
2. Warden shield and tethers, Chaser packs and lunge tell - 1 round.
3. Online drawing of enemy telegraphs; mortal autopilot before/after; retune - 1 round.

## 6 · Open

- Art: telegraph lines and the Warden's tether/shield ring can use the existing boss-mark drawing; a
  Mortar shell sprite is new (prompt in `GRAPHICS_ASSET_PROMPTS` when decided).
- Whether the Gunner's line should also hurt towers.

## 7 · As built (2026-11-25, 0.2.6)

All marks hang under one scene object, `EnemyMarks` (`EnemyMarks.cs`), named `BossMark*`, so `NetBossMarks`
draws them on the friends' PCs too. Hits go through `EnemyMarks.HitPlayersWhere` (local players and, on the
host, the friends' avatars), the same rule as the boss's marked fields.

| # | Built | Numbers |
| --- | --- | --- |
| E1 Gunner | aim locked at windup start, red line to the first wall; on fire whoever is on the line takes the full hit (and the slow), the bolt then spares the players | windup 0.35 → 0.5 s, line ±0.35, strafe 0.78 → 0.4, damage 1.2 |
| E2 Bruiser | lane on the ground during the windup; a charge into a wall, prop, barricade or tower stuns it and it takes +50 % | trigger 1.55 → 3, windup 0.4 → 0.6 s, speed ×2.6 → ×3.2, charge 0.48 → 0.8 s, stun 1.5 s |
| E3 Mortar | stands at its post (as before), no more bolt rings: 3 shells at the player's spot (within 11) and 1 on the Core, circles r 1.05, a short flash on landing | windup 0.7 → 1.1 s, interval 2.6 → 3 s, damage 0.9 per volley |
| E4 Warden | tether to every ally in its aura; every 5 s a shield on the nearest unshielded ally (blue ring) that swallows 3 direct hits from player or towers and drops when the Warden dies | flees at 3 (was 5) |
| E5 Chaser | plain Chaser groups spawn in packs of 3-5 (0.15 s apart, the pause after a pack keeps the data's rate); lunge from 2.5 with a 0.3 s crouch and glow | lunge ×2.2 for 0.3 s, cooldown 2.6 s |
| E6 Saboteur | `Enemy_Saboteur`, role `Saboteur`: walks to the nearest running tower and takes it offline for 4 s on touch (cooldown 6 s); no tower → fights like a Chaser. Chaser art tinted green | 2 per wave in S3 W3/W5, S4 W2/W4, S5 W3 |
| E6 Splitter | `Enemy_Splitter`, role `Splitter`: Bruiser attack, walks like a Chaser, breaks into 2 Chasers where it dies (they count toward the wave). Bruiser art tinted violet | 2 per wave in S4 W3/W5, S5 W2/W4 |
| E7 | autopilot `strongN` (player and tower hits ×N, for test time) and a SUMMARY breakdown: `byEnemy[...]` (damage to the player per enemy type) and `rework[...]` (line hits, shell hits, Core shells, stuns, lunges, shields, absorbed hits, sabotages, splits) | retune: see below |

- Not built: a Mortar shell sprite (the circles carry it), Saboteur/Splitter art of their own (prompts still to write),
  Mortar shells at friends online (they aim at this PC's nearest player only).
- E7 retune: the "before" runs were skipped (weekly limit); first "after" run in OPEN_TOPICS. Retune once the owner has
  played it.
