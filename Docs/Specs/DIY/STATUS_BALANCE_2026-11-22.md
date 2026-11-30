# Status effects that keep up with the damage, 2026-11-22

**Owner request (playtest 2026-11-22):** *"Schaden explodiert in Zahlen so schnell, sodass die
Status-Effekte irrelevant sich anfühlen. Mach Vorschläge, das zu balancen."*
Asked back the same day: proposals first, built after the owner's go.

**Status:** **built 2026-11-23** (owner: "implement with all recommendations" - A + B, S1-S4, the
open point as recommended). Section 7 says what landed.

Evidence: `StatusEffect_*.asset` (flat tick damage), `CombatHitReceiver` status ticks,
`PlayerCombatController.ResolveDamageMultiplier` (the damage pool), `WeaponTierRules` (x1.2 to x1.75),
the set bonuses, the run-end damage split (`RunDamageLedger`, since 2026-11-22).

---

## 1 · What is there

Every status deals a **fixed** amount per tick, whatever hit applied it:

| Status | Tick | Every | Lasts | Damage per application |
| --- | --- | --- | --- | --- |
| Burn | 0.5 | 0.5 s | 2 s | 2 (jumps on death) |
| Poison | 0.35 | 0.5 s | 4 s | 2.8 (+5 % every 5 ticks, up to +50 %) |
| Bleed | 0.4 | 0.5 s | 2.5 s | 2, the 5th tick doubled |
| Freeze | - | - | 1.5 s | -40 % speed |

A weapon's hit grows with everything: its tier (up to x1.75), the damage pool (cards, skill tree,
Upgrades, class), crits and set bonuses. The weapon menu of a Stage 3 loadout showed a Rapid copy at
**95 damage per second**; the Burn it applies adds about **1 per second**. By the middle of a run a
status is a rounding error, which is what the playtest felt.

## 2 · Four ways to fix it

**A · Ticks scale with the hit that applied them.** A Burn tick is 6 % of the applying hit instead of
0.5; Poison 4 %, Bleed 5 %. Status damage then grows with the build exactly as the hit does. One
change in the status apply path; every status card keeps working.

**B · Each status changes the fight, not only the numbers.**
- **Burn:** a burning enemy takes +15 % damage from everything.
- **Poison:** a poisoned enemy heals no more and its armour (elites) is halved.
- **Bleed:** its doubled 5th tick deals 2 % of the enemy's maximum health (capped on bosses).
- **Freeze:** a frozen enemy is crit on every hit (crit chance x2 while frozen).
These make a status worth applying for what it opens up, at any point of a run.

**C · Percent of maximum health.** Poison deals 1 % of maximum health per tick (0.25 % on bosses).
Strong against the tough late enemies and bosses where flat damage fails worst; weak early, where the
flat numbers already work.

**D · Slow the damage growth instead.** Lower the weapon tiers (x1.2 / 1.4 / 1.6) and the set-bonus
damage, so the hits grow less and the flat statuses stay relevant for longer. Touches every weapon's
feel; does not make status interesting, only less irrelevant.

## 3 · Mockup

![The damage split of a Stage 3 run, today and with A + B](img/status_balance.jpg)

*Today:* "Status effects and chains" is a thin sliver of the damage split. *With A + B:* Burn and
Poison take a real share, and the Burn amplifier shows on the weapons' own bars.

## 4 · Decisions

| # | Question | Recommendation |
| --- | --- | --- |
| S1 | Which way | **A + B together**: A keeps status damage in step with the build, B gives each status a reason beyond its number. C only for Poison if A is not enough on bosses; D not - it takes away what the build feels like. |
| S2 | Numbers for A | Burn 6 %, Poison 4 % (grows as today), Bleed 5 % per tick of the applying hit, measured with the damage split. |
| S3 | The amplifier in B | +15 % damage taken while burning; frozen = crit chance x2; poisoned = no healing, elite armour halved; Bleed's 5th tick 2 % of max health (bosses 0.5 %). |
| S4 | Towers | Towers that apply a status (and the Forge's Burn) follow the same rule - their status scales with the tower's hit. |

## 5 · How it would be built

1. **A:** `CombatHitReceiver` records the applying hit's damage with the status; `StatusEffectData`
   gets a "share of the hit" per tick beside the flat value (flat stays as the floor).
2. **B:** a damage-taken multiplier while burning (the hook `SetDamageTakenMultiplier` exists since the
   boss stagger), crit doubling in `PlayerCombatController` while the target is frozen, healing blocked
   on poisoned enemies (support healers), Bleed's 5th tick as a share of max health.
3. **Card texts:** the describer gets the new lines ("Burning enemies take +15 % damage").
4. **Measured** with the run-end damage split and the autopilot's `cards` variant (it already logs
   status damage per wave), before and after, Stage 1-5.

## 6 · Open

- Whether the Burn amplifier stacks with the Vulnerable card (recommendation: it does, additively in
  the damage-taken multiplier).

## 7 · As built (2026-11-23)

- **A:** `StatusEffectData` has a hit share beside its flat tick - Burn 6 %, Poison 4 %, Bleed 5 % -
  and `StatusEffectRuntime` ticks at the larger of the two (`TickFor`). The applying hit's damage
  travels with the status: a burn that jumps, a poison that spreads and the Catalyst's contagion pass
  it on; re-poisoning keeps the stronger hit. A status from the arena (Flash Freeze) ticks at the floor.
- **B:** a burning enemy takes +15 % from every source, added to Vulnerable's bonus (the open point);
  a poisoned enemy cannot heal (the Stage 3 boss's Siphon); Bleed's closing hit adds 2 % of the
  enemy's maximum health (bosses 0.5 %); a frozen enemy is crit about twice as often.
- **S4:** towers apply statuses through the same hit path, so their statuses scale with the tower's
  hit; the Forge's Burn too.
- **Card texts:** the long lines say it ("burns (burning enemies take +15 % damage)", "poisoned
  enemies cannot heal", "its closing hit takes 2 % of max health", "frozen enemies are crit twice as
  often"); the face labels are unchanged.
- **Tests:** `StatusEffectRuleTests` (the share and the floor, re-poisoning keeps the stronger hit,
  the poisoned elite).

**Deviations:** elites have no armour - their toughness is ×1.8 health - so "armour halved" is the
extra health counting half: a poisoned elite takes 1.8 / 1.4 = +29 % damage. The frozen crit is a
second roll made when the volley fires and counted only on a frozen target (chance 2c - c², about ×2
for the chances in play), because the crit is rolled per volley before anything is hit.

**Not measured yet:** the before/after damage split per stage. In the autopilot `cards` run (Stages
1-4) enemies die within a tick or two, so status damage stays a small share there; the bosses and
Stage 4-5 are where the scaling should show.
