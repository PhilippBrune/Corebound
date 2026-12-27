# Combat

Current as of 0.4.4 (2026-12-26).

## What it is for

Everything that happens between a shot leaving a barrel and health going down: how a hit's size is built, what a target
does with it, status effects, the player's own health and shield, and how the game shows all of it. The weapons
themselves (numbers, sets, mines) are in [Weapons.md](Weapons.md). Boss attacks are in [Bosses.md](Bosses.md), the Core's
own protection in [Towers_and_Core.md](Towers_and_Core.md), downed players and revives in [Coop.md](Coop.md).

## Rules

### The player

| Value | Number | Where |
| --- | --- | --- |
| Maximum health | 8, times skill tree and class | `PlayerCombat_Default.asset` |
| Move speed | 5, times statuses, class, cards, skills and team effects | `PlayerData_Default.asset` |
| Invulnerable after a hit | 0.35 s, also after a shield block | `CombatBalance_Default.asset` |
| Invulnerable after a revive | 1 s | `PlayerCombatController` |
| Shot hitbox | trigger circle, radius 0.15 (60 % of the drawn figure) | `PlayerController.ShotHitbox` |
| Body collider | about 0.06, much smaller than the shot hitbox | the player object |
| Off the floor | the player is put back on open floor (margin 0.4) | `KeptOnFloor` |

There is no dash and no dodge. Movement alone avoids damage.

Firing is hold-to-fire: one trigger fires every weapon at once. The run ends when the player's or the Core's health
reaches zero (in co-op a player goes down first).

### Aiming

- The mouse gets no aim help.
- The controller gets a soft aim assist: at the default setting a 25 degree cone, 9 m range and 0.65 magnetism, only
  towards living enemies and bosses, leading a moving target by at most 2 m.
- The Settings slider scales it (default 0.65). 0 turns it off; full gives 40 degrees and 11 m.
- Each weapon scales it by its profile: Low x0.8, Medium x1, High x1.2 (`WeaponAimAssistProfile`).
- Without right-stick input the player aims where they walk.

### How large a hit is

For a player's shot, worked out when the volley is fired:

`base damage x tier x damage pool x Endless Temper x held-fire ramp x crit x every-Nth double volley`

- **Damage pool:** 1 plus the sum of every "+X % damage": cards, relics, set bonuses, Arsenal, team effects, the permanent
  Damage upgrade, the skill tree and the class. These **add**; they never multiply each other. Floor 0.1. Towers use the same rule.
- Tier, crit, mark, execute and the ramp stay separate factors.
- Fire interval: base x tier x upgrade x skill x arena buff x cards and set, never below 0.03 s.

### What the target does with it

`CombatHitReceiver.ReceiveHit` works in this order for enemies, bosses and the Core:

1. A dead target ignores the hit. The Core ignores enemy hits between fights (`WaveManager.CoreSheltered`).
2. A Warden's shield swallows direct player and tower hits.
3. Incoming-damage multipliers (Core: relics and the Guard), then team cards.
4. Towers against a boss: the Ballista deals 100 %, every other tower 35 % (`BossRuntimeController`).
5. Enemy damage on the Core is scaled by Endless, Heat and co-op.
6. A staggered boss takes more.
7. Execute effects: player hits on a target below 30 % health.
8. Status amplifiers: Burn, mark, Poison on elites, frozen crits, Thermal Shock (below).
9. Core only: Core Aegis, Core Flux, the Custodian's tether.
10. Damage is applied. The Last Bastion catches the Core once per stage.
11. Event, flash, then the hit's status and on-hit effects, then death.

### Knockback

A player's direct hit pushes a Chaser, Gunner or Saboteur 0.26 along the shot (`HitReactionData`), at most once every 0.4 s per enemy. Elites, all other types and bosses are not pushed, nor is an enemy that is winding up an attack or switching off a tower. Walls stop the push. Tower hits and damage over time never push.

### What the player does with an enemy hit

`PlayerCombatController.ReceiveHit`, in order:

1. God mode, and the short beat after a cleared fight, drop the hit.
2. Incoming multiplier from cards, relics and skills; enemy damage also takes Endless, Heat and co-op factors.
3. Team effects: Shared Plating, team shield, Guardian Angel, One Heart.
4. Reactive Plating blocks the whole hit.
5. The invulnerability check, then damage.
6. Second Wind (skill) catches a killing hit once per stage.
7. Event and status, then death.

Status ticks ignore the invulnerability window and do not start it.

**Enemy bolts** deal 5 % of their damage to a player (`CombatProjectile.PlayerBoltDamageShare`), and half of that again when the
shot was aimed at the Core and the player stepped in (`InterceptDamageShare`). The Core and towers take the full amount.
Contact and boss fields are not reduced. Projectiles of attacks with a marked field spare the players, because the field already hits them.

### Healing and shield

| Source | Effect |
| --- | --- |
| Repair (`PlayerRepairService`) | Intermission, within 2.4 m of the Core, Interact: 30 % of maximum health for 10 Scrap, x1.45 per use. Core repair goes first when both are possible |
| Leech Rounds | 0.5 health per kill and copy, five healing kills a wave |
| Field Dressing | 8 % of maximum health per copy when a wave is cleared |
| Heat 8 | halves Leech Rounds, healing from team cards and the Core's own regeneration (`HeatRules.HealingMultiplier`). Field Dressing and paid repairs stay full |

**Reactive Plating** (`PlayerSupportRules`) blocks one hit completely, then recharges for 12 s. Each further copy shortens that
by a fifth (x0.8). There is always only one shield. A ring on the figure and a HUD badge show it, with countdown and copy count.
It is ready the moment the card is taken.

**Sentry Drone:** up to 4, each firing every 0.5 s at 7 m for 35 % of the first weapon's damage. No crits and no statuses.
Its shots count toward the projectile budget. **Overclock Beacon** speeds up towers within 3 m of the player.

### Crits

- Rolled once per volley, so all its shots crit together. Base chance 0, base damage x2.
- Chance adds up from cards, set bonus, weapon, skills and upgrade, from 0 to 100 %. Crit damage bonuses multiply.
- "Every Nth volley crits" effects do not stack: the smallest N counts.
- The skill Opening Volley makes the first volley of a wave crit; it waits for a weapon that can crit.
- A shot that missed its crit rolls again on a frozen target, which about doubles the chance there.
- **Status weapons never crit** (Scorcher, Cryo Lance, Shredder, Arc Caster). Effects that need a crit trigger instead when
  the hit applies the weapon's own status, on at most 35 % of hits (`RunCombatEffects.CritEffectMaxChance`). Against a frozen
  target they get the second roll as well.

### Status effects

Data: `Assets/Resources/StatusEffects/StatusEffect_*.asset`. A tick deals the larger of the flat value and the share of the hit
that applied it, then times (1 + status power).

| Status | Flat tick | Share of hit | Every | Lasts | What it does besides |
| --- | --- | --- | --- | --- | --- |
| Burn | 0.5 | 6 % | 0.5 s | 4 s | The target takes +15 % from everything. On death it jumps to the nearest enemy within 3 m as a full burn, and may jump again |
| Poison | 0.35 | 4 % | 0.5 s | 8 s | Every 5th tick adds 5 % of the base tick, up to +50 %; the growth survives a new application. The target cannot heal, and an elite's extra health counts half |
| Bleed | 0.4 | 5 % | 0.5 s | 5 ticks | Then a closing hit: 2 ticks plus 2 % of maximum health (bosses 0.5 %). A running Bleed is not restarted |
| Freeze | none | none | none | 3 s | 40 % slower, never below 20 % speed. Missed crits roll again |
| Shock | none | none | none | instant | Arcs to 2 enemies within 2.5 m for 50 % of the hit. An arc never arcs again |

Shared rules:

- A new application restarts the duration, keeps the running tick timer and keeps the stronger hit. So a target hit every
  0.09 s still ticks every 0.5 s.
- Different statuses run beside each other. A hit carries one status plus its on-hit chances.
- Ticks belong to the weapon slot or tower that started them.
- Statuses on a player deal flat ticks and never jump or spread. There a new application also restarts the tick timer.
- Spreads reach enemies only, never the Core or towers.
- Freeze from a card rolls only when the shot did not already carry a status.

**Mark** (Target Painter, Arc Caster's top set): +15 % damage taken per copy for 3 s. It is not a status and nothing spreads it.
Burn's and the mark's bonus add up.

**Permanent status upgrades** (Alloy, status weapons only, `StatusUpgrades`): Status Power +8 % per rank multiplies the tick
after the flat floor; for Freeze it strengthens the slow (40 % to 72 % at rank 10). Status Duration adds 0.25 s per rank; for Bleed one
more tick per full 0.5 s. For the Arc Caster the two mean arc damage and arc reach (+0.25 m per rank). They
apply per source weapon and per player. Relics multiply with them.

### Cards and relics that pair statuses

| Name | Effect |
| --- | --- |
| Brittle Frost | 12 % chance to Freeze; crits on frozen enemies +15 % |
| Thermal Shock | A Burn hit on a frozen enemy deals +60 % and ends the Freeze |
| Plague Conductor | Shock arcs also poison |
| Haemorrhage | Bleed runs twice as fast on a burning enemy |
| Cascade Failure | An enemy dying with 3 or more statuses passes them on within 2.5 m |
| Virulent Strain | 10 % Poison chance; a poisoned death spreads Poison within 2 m |
| Ember Heart (relic) | Burn ticks +60 %, +2 s |
| Glacier Core (relic) | 12 % Freeze chance, slow 40 % to 55 %, +1.5 s |
| Bloodletter's Reliquary (relic) | 20 % Bleed chance, closing hit x1.5 |
| Plague Censer (relic) | 15 % Poison chance, poisoned deaths spread within 2 m |
| Storm Lattice (relic) | 20 % Shock chance, arcs hit one more enemy |
| Contagion Engine (relic) | Burn, Poison and Bleed ticks +30 %; Burn, Freeze and Poison last 40 % longer; an enemy dying with 2 or more statuses passes them on within 2.5 m |

Where two spreads overlap, the wider radius wins; they do not stack. A card that needs a status is only offered when the
hand can apply it (`StatusSources`, `CardData._needsStatuses`). Everything else about cards is in
[Cards_and_Relics.md](Cards_and_Relics.md).

### What the player sees and feels

- **Statuses:** icons over the enemy (`StatusRowView`): Burn with a time bar, Poison with its growth, Bleed counting to its
  closing hit. Freeze has no icon there. Burn is orange, Poison acid yellow, Bleed crimson. Green is reserved for healing. The mark is a
  magenta ring.
- **Hits:** the target flashes for 0.1 s (`HitReaction_Default.asset`) and a spark in the weapon's colour appears. A crit gets a gold,
  1.8 times larger spark and a "CRIT n" label (at most 12 at once, 0.65 s). Other hits show no numbers.
- **Hit stop** (`HitStopDirector`): 40 ms on a crit, 60 ms on a player kill, at most every 0.3 s, scaled by a setting.
- **Screen shake** (`CameraShake`): only when a hit takes at least 8 % of the player's or the Core's remaining health, full size at 20 %,
  scaled by a setting that can turn it off.
- **Deaths:** a pooled ghost of the enemy's sprite fades out (`EnemyDeathGhosts`).
- **Enemy shots** are always red-orange with a dark rim and drawn above player shots; the player's and towers' shots are 80 %
  opaque. Mines and the Glaive stay solid.
- Lower graphics quality and the effects slider thin cosmetic bursts, never crits, deaths, enemy hits or the Core's flare.
- Splash bursts are drawn at their real damage radius.

### Projectiles

Shots are pooled, hit each target once per flight and stop at walls. Player and tower shots pass through players; there is no
friendly fire. An enemy shot's hitbox is 1.5 times its data radius (`HostileDrawScale`);
it is drawn another 1.8 times larger (`HostileVisualScale`) without a larger hitbox.

### Damage ledger

`RunDamageLedger` counts the damage each source dealt in a run: one line per player and weapon slot, one per tower, and shared lines for drones, card and
team effects and the Core. Each line splits into Hit, Crit, Burn, Poison, Bleed and Shock. The run summary shows it. Online, the
host counts and sends every player their own split. Continuing a saved run starts the sums again.

## Where it lives

| What | Where |
| --- | --- |
| Hit data | `Assets/Scripts/Gameplay/Combat/DamageContext.cs` |
| Enemies, bosses, Core taking hits and ticks | `CombatHitReceiver.cs` |
| Player firing, health, hits | `PlayerCombatController.cs`, `PlayerCombatData` |
| Crit, status, card and support constants | `CombatHitEffects.cs` (`RunCombatEffects`, `PlayerSupportRules`) |
| Status ticking and upgrades | `StatusEffectRuntime.cs`, `StatusUpgrades.cs` |
| Shots | `CombatProjectile.cs`, `ProjectileFlightRules.cs`, `ProjectilePool.cs` |
| Aim | `PlayerAimResolver.cs` |
| Events | `CombatEvents` |
| Feedback | `StatusRowView.cs`, `CriticalHitPopup.cs`, `EnemyDeathGhosts.cs`, `CameraShake.cs`, `Gameplay/Waves/HitStopDirector.cs` |
| Tests | `Assets/Editor/Tests`: `DamagePoolTests`, `StatusEffectRuleTests`, `StatusPairRuleTests`, `StatusRelicTests`, `StatusWeaponCritTests`, `StatusTrackUpgradeTests`, `DamageLedgerAttributionTests`, `AimInputTests` |

## Decisions

- Hold-to-fire; no aim help for the mouse; aim assist is one global setting plus a weapon profile.
- Statuses scale with the hit **and** change the fight, because a flat tick was worthless late in a run (2026-11-23).
- Burn jumps, Poison grows, Bleed counts to a burst, so the three play differently (2026-11-12).
- All "+X % damage" adds in one pool; multiplying gave runaway builds near x20 (2026-11-17).
- Enemy bolts hit at their drawn size and the player's hitbox is 60 % of the figure, so standing in front of the Core works (2026-11-17).
- Enemy bolts deal 5 % to players, after measuring that 15 % was too much with those hitboxes (2026-11-18).
- Only big hits shake the camera; hit stop on crits and kills only (2026-11-17).
- The Ballista deals full damage to bosses, other towers 35 %, so towers do not win boss fights alone (2026-12-14).
- Enemy shots are red-orange and drawn larger, to be readable under many own shots (2026-12-17).
- One Reactive Plating shield, more copies only recharge it faster; no shield colours (2026-12-22).
- Status weapons never crit; they get status upgrades instead (2026-12-22), and crit effects trigger from their status (2026-12-26).
- The damage split shows six damage types per row (2026-12-22).

## Limits and traps

- The player's body collider must stay smaller than the shot hitbox: a body of that size got stuck in Stage 1's maze.
- Damage pool and factor are easy to mix up: a new "+X % damage" belongs in the pool.
- A status re-application must keep the tick timer. When it did not, the Scorcher's Burn never ticked on a target under fire.
- Online, a friend's hits on the host use no status upgrade ranks (`shortcut` in `StatusUpgrades`).
- All time freezing goes through `GameplayTimeScaleGuard`, hit stop included.
- Statics in `RunCombatEffects` hold the whole team's status cards, so one player's Haemorrhage works on every player's Bleed.
