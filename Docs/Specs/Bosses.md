# Bosses

Current as of 0.4.4 (2026-12-26).

## What it is for

Each stage ends with one boss after wave 6. The boss tests the player's own build: weapons first, towers second. Every boss has two phases, and each phase has its own shot pattern and its own signature attack.

## Rules

### The five bosses

Health from `CombatTarget_BossStageN.asset`, speed from `Boss_StageN.asset`.

| Stage | Boss (DE) | Health | Speed |
| --- | --- | --- | --- |
| 1 | Corebreaker Warden (Kernbrecher-Wächter) | 100 | 1.8 |
| 2 | Reactor Sentinel (Reaktorwache) | 810 | 2.05 |
| 3 | Salvage Overseer (Schrottaufseher) | 1125 | 1.9 |
| 4 | Cryo Warden (Kryo-Wächter) | 1500 | 2.0 |
| 5 | Core Nexus Warden (Nexus-Wächter) | 2000 | 2.15 |

Health is multiplied by the Endless round (+25 % each) and by Heat 5 (x1.25). Co-op does not change it. Phase 2 starts at 50 % health; on Heat 10 the Stage 5 boss starts in phase 2.

### Flow of a fight

1. The boss comes through the gate farthest from both the Core and the player.
2. For 5 s it cannot be hit and does not move. The arrival scene plays in that time: bars, camera on the boss, its name, a shockwave at 3.4 s. Any button skips it after 0.5 s; the boss then arrives earlier too. A story line still running delays the start.
3. The fight runs until the boss dies. The HUD shows name, phase and health; the wave reads BOSS.
4. On death all other enemies vanish, pickups fly in, and a beat of at least 2.5 s plays. In that time neither players nor the Core take damage.
5. Then come the card reward and after it a choice of up to three relics ([Cards_and_Relics.md](Cards_and_Relics.md)). The boss that ends the run gives neither; the guided run's boss gives a card but no relic. With every relic already held, Endless pays Scrap and XP instead.
6. A boss kill pays Alloy 6 / 8 / 10 / 12 / 14 by stage, +10 on the first kill (`MetaProgressionDefinition_Default`), and 250 XP x stage. In Endless it pays XP only. See [Progression.md](Progression.md).

### Damage from towers

The Ballista hits a boss at 100 %, every other tower at 35 % (`CombatHitReceiver.BossTowerHitShare`).

### Base attacks

Values from `BossAttackPattern_*.asset`. "Pause" is the time between two attacks.

| Phase | Name (DE) | Shape | Shots | Windup | Pause | Damage |
| --- | --- | --- | --- | --- | --- | --- |
| 1-1 | Opening Volley (Eröffnungssalve) | Fan 24° | 4 | 0.45 | 0.78 | 2.4 |
| 1-2 | Enrage Burst (Wutausbruch) | Fan 42° | 6 | 0.3 | 0.52 | 3.1 |
| 2-1 | Containment Sweep (Eindämmungsschwenk) | Ring | 10 | 0.95 | 0.95 | 2.2 |
| 2-2 | Overload (Überlast) | Ring | 14 | 0.95 | 0.45 | 2.6 |
| 3-1 | Reclamation (Rückgewinnung) | Volley | 5 | 0.7 | 1.05 | 2.4 |
| 3-2 | Scrap Storm (Schrottsturm) | Volley | 7 | 0.58 | 0.8 | 2.8 |
| 4-1 | Cold Watch (Kalte Wacht) | Spiral | 3 | 0.95 | 0.35 | 2.0 |
| 4-2 | Deep Freeze (Tiefenfrost) | Spiral | 4 | 0.95 | 0.35 | 2.4 |
| 5-1 | Nexus Lock (Nexus-Sperre) | Ring | 12 | 0.95 | 0.7 | 2.8 |
| 5-2 | Final Protocol (Letztes Protokoll) | Lance | 4 | 0.35 | 0.7 | 3.2 |

- **The marked field hits.** Ring and Spiral mark a circle of radius 3.25, Volley a wall 5.5 deep and as wide as its shots plus 0.5 on each side, Lance a line 9 long with half width 0.6. Every player inside takes the full damage once when it fires. The shots that follow pass through players and only hit the Core.
- The Fan has no marked field. Its bolts hit players with the 5 % share described in [Enemies.md](Enemies.md).
- The aim is locked when the windup starts. The boss stands still during the windup of a Ring, Spiral or Volley, and the field stays where it was drawn.
- The boss attacks the nearer of player and Core and swaps when both are about equally close. One extra shot goes at the other one.

### Signature attacks

One per phase. The first comes 3.5 s into the fight, then with the cooldown below, give or take 15 %. Heat 5 divides the cooldown by 1.2. The numbers are constants in `BossSignatureRunner`; "x damage" refers to the phase's base damage.

| Phase | Attack | Cooldown | What it does | Way out |
| --- | --- | --- | --- | --- |
| 1-1 | Forge Charge | 7.5 | 0.9 s marked lane (1.6 wide, up to 12 long), then a charge at speed 12; x1.5 damage, embers to both sides | Step aside. A charge into a wall staggers the boss 1.5 s; it takes x1.5 |
| 1-2 | Hammer and Sparks | 7 | 1.1 s, slam of radius 1.7 at the player's spot, x2; then 16 sparks (a ring of 18 without the two in the gap) | The 50° gap in the sparks faces the Core |
| 2-1 | Containment Beam | 8.5 | 0.8 s, then a beam of length 9 turns once in 4 s | It starts 120° away; circle behind it |
| 2-2 | Tower Surge | 8 | 1.9 s, ring of radius 6.5, x1; towers inside are off for 4 s; then two rings of 14 bolts for the Core | Walk out; press Interact within 1.8 of a tower to restart it |
| 3-1 | Scrap Golems | 9 | 1 s, two Anchor Bruisers land between boss and Core, x1.5 in radius 1.1 | Kill them before the Core |
| 3-2 | Junk Rain | 8 | 12 crates, one every 0.32 s, 0.9 s warning, radius 0.8, x1.2; they stay 6 s | Use the crates as cover |
| 4-1 | Frost Lanes | 6.5 | The next Spiral volley leaves freezing lanes (9 x 0.9) for 5 s | Do not stand in the lanes |
| 4-2 | Flash Freeze | 8.5 | Calls 2 Bruisers. After 2 s everything outside three vents (radius 1.5) freezes, then a 4-shot lance | Stand in a vent; adds outside freeze too |
| 5-1 | Core Siphon | 8 | 1 s, then a tether for 6 s: heals the boss 1 % per s and drains the Core by half the base damage per s | Stand on the tether (x0.4 damage) or deal 15 % of the boss's health |
| 5-2 | Echoes | 6.5 | Replays Hammer, Beam, Junk Rain and Flash Freeze in order, a third faster, in the colour of the boss it comes from | As above; it calls no adds |

The siphon never heals the boss above its health at the start of the cast.

### Helpers

| Phase | At the start of the phase | Reinforcements (one group each time, in turn) |
| --- | --- | --- |
| 1-1 | 3 Chasers | 2 Chasers |
| 1-2 | 1 Anchor Bruiser, 2 Chasers | 2 Chasers |
| 2-1 | 2 Gunners | 2 Gunners |
| 2-2 | 2 Gunners, 1 Warden | 2 Gunners |
| 3-1 | 4 Chasers, 1 Bruiser | 3 Chasers / 1 Bruiser |
| 3-2 | 2 Bruisers, 2 Splitters | 3 Chasers / 1 Bruiser |
| 4-1 | 2 Saboteurs | 2 Saboteurs |
| 4-2 | 2 Chasers | 2 Saboteurs |
| 5-1 | 1 Mortar, 2 Gunners | 1 Mortar / 2 Gunners / 1 Bruiser / 1 Splitter / 1 Saboteur |
| 5-2 | 1 Bruiser, 1 Splitter, 1 Saboteur | as 5-1 |

- Reinforcements come every 20 s, every 12 s once enraged, and never with 8 or more helpers alive. A new phase restarts the clock (`BossPhaseData`, `BossReinforcementRules`).
- Phase helpers appear around the boss; reinforcements walk in from the open gate farthest from the player. Counts grow with co-op.
- Helpers pay Scrap like normal enemies.

### Enrage

After 180 s of fight the boss enrages once: damage x1.5, attack rate x1.3, reinforcements every 12 s, banner ENRAGED / RASEREI. Windups keep their length, so every attack can still be dodged (`BossSignatureMath`).

## Where it lives

- `Assets/Scripts/Gameplay/Bosses/BossRuntimeController.cs` - movement, base attacks, phases, helpers, enrage.
- `BossSignatureRunner.cs` (+ `.Players.cs`) - all signature attacks. `BossSignatureMath.cs`, `BossReinforcementRules.cs` - pure rules, tested.
- `BossIntroDirector.cs` - arrival scene. `BossArenaMarks.cs` - marks. `BossDeathTimings.cs` - death beat.
- `BossEvents.cs`, `BossEncounterState.cs` - events and the "boss is alive" flag other systems read.
- `Assets/Scripts/UI/Gameplay/BossHudPresenter.cs` - boss bar and banners. `BossAudioCuePlayer.cs` (in `Gameplay/Bosses`) - sounds.
- `Assets/Scripts/Gameplay/Coop/Online/NetBossMarks.cs` - marks and crates for online friends.
- `Assets/ScriptableObjects/Gameplay/Bosses/` - bosses, phases, patterns; `SpawnGroup_BossHelper*` lie in `../Waves/`.
- Tests: `BossSignatureMathTests`, `BossReinforcementTests`, `BossEncounterTests`, `BossClearTests`, `BossSpawnGateTests`.

## Decisions

- 2026-07-28: One boss per stage, phases by health thresholds. Helpers are limited and never the bigger threat.
- 2026-10-27: The arrival is a short scene inside the existing 5 s window, so the fight starts no later than without it.
- 2026-11-11: The ten signature attacks were picked from two designs per phase; Stage 5 ends with echoes of the four earlier bosses.
- 2026-11-22: Boss health x5 from Stage 2. Stage 1 was left at 100.
- 2026-11-24: The marked field itself hits, with the aim locked at the windup. What is shown is what hurts.
- 2026-12-05: Junk Rain's crates are cover for the player only. Flash Freeze calls its own two Bruisers, so the freeze has something to catch.
- 2026-12-06: The siphon never heals above the cast's start, and every boss enrages after 180 s. Both stop endless fights.
- 2026-12-09: Every phase of every boss has helpers and reinforcements.
- 2026-12-14: Ballista 100 %, other towers 35 % against bosses (all towers were at 10 %). The player's build decides the fight, but choosing a boss tower counts.
- 2026-12-22: From the boss's death on the Core cannot be damaged, and the last boss shows no card. A won run cannot be lost any more.
- 2026-12-26: Boss and field stand still during Ring, Spiral and Volley; Tower Surge warns 1.9 s. A player beside the boss, even slowed, must be able to walk out (tests pin it).
- 2026-12-26: The Stage 4 boss keeps its long warning but pauses only 0.35 s, so the Spiral comes about as often as before.

## Limits and traps

- `SetSpawnDelay` must be called after `Initialize`; `Initialize` sets the engage delay back to its 2 s default.
- `BossSignatureKind` is saved by index. Only add at the end.
- Signature numbers are constants in the runner. Move them to the phase asset when a second boss reuses an attack with other numbers.
- The enrage clock is not saved. Continue starts it again.
- Reinforcements check the distance only to the player nearest the boss, not to every co-op player.
- Some `Boss_StageN.asset` sprite references are wrong. The controller loads the sprite by `BossId` from a fixed path; a new boss needs a correct reference or an entry there.
- Interact restarts only towers that Tower Surge switched off. A tower switched off by a Saboteur has to wait its 4 s, for the host and for online clients (`TowerRuntimeController.IsRestartable`).
