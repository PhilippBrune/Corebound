# Enemies

Current as of 0.4.4 (2026-12-26).

## What it is for

Regular enemies carry the pressure of every wave. Each of the seven types asks one question (dodge, take cover, protect the towers, pick a target) and most of them walk for the Core, so the player has to stand in the way. Which types appear when is in [Waves_and_Arena.md](Waves_and_Arena.md); bosses are in [Bosses.md](Bosses.md).

## Rules

### Types

All seven share one health value: **12** (`CombatTarget_Dummy.asset`). There is no health growth per stage. Health is multiplied by the elite modifier, the Endless round, Heat 2 (x1.1) and the co-op player count (x1.4 / x1.7 for 2 / 3 players, `CoopRules`). Damage is scaled the same way by Endless, Heat 9 (x1.15) and co-op (x1.15 / x1.25). Each kill pays 1 Scrap (`EnemyReward_Default`) before the factors in [Economy.md](Economy.md).

Speed, aggro range and preferred distance come from `EnemyBehaviour_*.asset`, attack values from `EnemyAttack_*.asset`. The special moves are constants in `EnemyRuntimeController`.

| Type (role) | Speed | Aggro | Attack | Answer |
| --- | --- | --- | --- | --- |
| Chaser | 2.8 | 4 | Contact 1.0 every 0.55 s. Lunge: crouches and glows 0.3 s, then x2.2 speed for 0.3 s, every 2.6 s | Step aside after the glow |
| Gunner (Ranged Pressure) | 1.9 | 4.5 | Range 7.5, windup 0.5 s, then a 1.4 s pause, 1.2 damage and Freeze | Leave the red line or stand behind cover |
| Bruiser | 1.4 | 3.5 | Contact 2.1 every 0.95 s. Charge: marked lane 0.6 s, then x3.2 speed for 0.8 s, every 2.4 s | Let it run into a wall, prop, barricade or tower: stunned 1.5 s, takes x1.5 |
| Mortar (Zone Denier) | 1.25 | 0 | Stands 5.2 from the Core. It lobs three shells at the nearest player's spot (within 11) and one at the Core: circles of radius 1.05, 1.1 s warning, 0.9 damage, then a 3 s pause | Walk out of the circles, then go and kill it |
| Relay Warden (Support) | 2.6 | 3, retreats | No attack of its own, but touching it costs 0.35 every 1.2 s. Aura of 3.6: allies x1.3 speed, x1.35 damage. Every 5 s it shields one ally | Kill it first |
| Saboteur | 2.4 | 2.5 | Goes for the nearest running tower; within 1.4 it switches it off for 4 s, then waits 6 s. Without towers it goes for player and Core with a Chaser's contact hit, without the lunge | Guard the towers |
| Splitter | 1.6 | 3.5 | Bruiser contact values; splits into 2 Chasers when it dies | Kill it where two Chasers do no harm |

Details that matter:

- **Gunner line.** The aim is locked when the windup starts. The line has a half width of 0.35 and ends at the first wall. Everyone on it when the shot fires takes the full hit once. The bolt that follows passes through players and only hits the Core.
- **Bolts against players.** An enemy or boss bolt that does touch a player deals 5 % of its damage (`CombatProjectile.PlayerBoltDamageShare`), and half of that when it was aimed at the Core (`InterceptDamageShare`). The Core takes bolts in full. Marked fields, lines, circles and contact always hit in full.
- **Mortar.** One volley hits a player at most once, however many circles overlap. The two outer shells land 1.5 beside the target. Like the Warden, it never turns on the player.
- **Warden shield.** It swallows 3 hits of any size and goes to the nearest unshielded ally in the aura that is not a Warden. It drops when its Warden dies. At most 8 tethers are drawn. A Warden follows another Warden if there is one, else it walks to the Core.
- **Splitter.** Its two Chasers count towards the wave at once, so a wave cannot end between the death and the split. In a boss fight they come too, but do not hold up its end.

### Elites

An elite is a normal enemy with a stat package and at most one extra (`EnemyElite_*.asset`). A marker sprite shows it.

| Elite | Health | Speed | Damage | Scrap | Extra |
| --- | --- | --- | --- | --- | --- |
| Anchor | x2.2 | x0.85 | x1.6 | x2.2 | - |
| Relentless | x1.3 | x1.45 | x1.2 | x2 | - |
| Splitshot | x1.3 | x1 | x1.15 | x2 | +1 projectile; without a spread the two fly 0.4 apart |

### Targets and paths

- Chaser, Gunner, Bruiser and Splitter walk for the Core. They switch to the nearest living player inside their aggro range, and for good once they have been damaged.
- Everyone walking for the Core follows the lane waypoints of the gate they came from (radius 0.9), not a straight line.
- **Flankers** are Chasers with a red tint that hunt the nearest player from the start (`_huntsPlayers`). They still use the lanes until they are close.
- In co-op "the player" is always the nearest living one, online friends included.

### Status and displacement

- A tower standing in a frost conduit's reach locks an enemy for 1 s; it is then immune to the next lock for 2 s. The lock adds no damage.
- Core Flux (an arena event) pulls enemies towards the Core. The pull is a body cast, so it never puts an enemy through a wall.
- Status effects themselves are in [Combat.md](Combat.md).

### Getting unstuck

A wave ends only when every enemy is dead, so an enemy may never stay out of reach.

1. Progress is sampled every 0.5 s. Less than 12 % of the expected way for 1.5 s starts a push to the side for 0.55 s.
2. After 3.5 s without progress the enemy is nudged.
3. If it is still stuck 2 s after the nudge, or as soon as it is stuck with its centre inside a wall, it is put on the next lane waypoint or its gate and keeps its health.
4. An enemy off the floor for 1 s is put back on the nearest floor towards the Core.

### Looks

- Chaser, Gunner, Bruiser, Mortar and Warden have one sprite per stage; Saboteur and Splitter have one for all stages. The paths are in `EnemyRuntimeController.ResolveStageSpritePath`.
- Dying enemies leave a pooled ghost: a white flash, a short shrink and sparks in the enemy's colour (`EnemyDeathGhosts`). No dedicated art.
- Enemy bolts are red with a dark outline and are drawn larger than their hitbox.

## Where it lives

- `Assets/Scripts/Gameplay/Enemies/EnemyRuntimeController.cs` - movement, targeting, all attacks, stuck recovery.
- `EnemyData`, `EnemyBehaviourData`, `EnemyAttackData`, `EnemyEliteModifierData`, `EnemyRewardData` (same folder) - the asset types.
- `EnemyMarks.cs` - marked lines and circles, and the hit test against local and online players.
- `EnemySupportAuraRegistry.cs` - Warden auras. `EnemyPool.cs` - pooling. `EnemyRoleType.cs` - the roles.
- `Assets/Scripts/Gameplay/Combat/EnemyDeathGhosts.cs` - death animation.
- `Assets/ScriptableObjects/Gameplay/Enemies/` - all enemy assets.
- Tests: `EnemyAvoidanceTests`, `EnemyDeathGhostTests`, `StuckRecoveryTests`.

## Decisions

- 2026-07-28: Regular enemies head for the Core and switch to the player by type, distance or damage taken. This makes defending the Core the normal case.
- 2026-07-28: An elite is a stat package plus at most one reusable pattern change. More health alone is not a variant, and an elite never replaces a boss.
- 2026-11-18: Enemy bolts deal 5 % to players. With bolts at their drawn size, players took about ten times the damage of before.
- 2026-11-25: Every type telegraphs its attack and has its own counter: lunge glow, aim line, charge lane, shells, Warden shield. Saboteur and Splitter joined.
- 2026-12-17: Enemy deaths are procedural, without new art. Enemy bolts glow red with an outline and the player's bolts are slightly see-through, so the two can be told apart.
- 2026-12-26: Flankers come from the wave's own Chaser count, not on top. They end camping at a gate without making the wave bigger.

## Limits and traps

- `EnemyRoleType` is saved by index. Only add at the end.
- `InitializeRuntime` sets the body to Kinematic. It has to go back to Dynamic afterwards, or the enemy walks through walls.
- A full circle of shots divides by the count, not by count minus one; otherwise two shots share a direction and leave a gap opposite.
- Everything drawn for an attack hangs under `EnemyMarks.Root` with a name starting `BossMark`. `NetBossMarks` copies marks to online friends by that prefix; any other name stays invisible for them.
- Saboteur and Splitter keep the hitbox factor of the sheet they first borrowed (911/1354). New art must not change it by accident.
- Sprite paths are plain strings: a renamed file fails silently. Run the art pipeline validator after changes.
- The 5 % bolt share was measured with an automated player that does not dodge well. It is one factor for all enemies and bosses.
