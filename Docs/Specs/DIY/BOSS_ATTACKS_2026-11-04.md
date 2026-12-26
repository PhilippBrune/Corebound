# New boss attacks - two designs per boss and phase, 2026-11-04

**Owner request:** *"Erstelle passende Mockups für die Boss-Angriffe, 2 Stück pro Boss und Attacke,
welche ich dann approve."* Asked back on 2026-11-04: **new attack designs** (not a new look for
today's patterns).

**Status:** **decided and built.** Owner, 2026-11-11: every recommendation (S1 B/B, S2 A/B, S3 B/A,
S4 A/B, S5 A/A). Section 7 records what was built and where it differs.

Evidence: autopilot `steam boss 1` … `steam boss 5` on 2026-11-03/04 (Profile 2, 1920 × 1080); the
ten `BossAttackPattern_*` and `BossPhase_*` assets; `BossRuntimeController`; `Bosses.md`; Vision §19
(design boundaries) and §20.1 ("boss attack-pattern variety" is the open item).

---

## 1 · What is there

Every boss has two phases, and each phase is one `BossAttackPatternData`: a burst of the same generic
projectile, arranged by `BossAttackShape`, with the shape telegraph before it.

| Stage | Boss | Phase 1 | Phase 2 |
| --- | --- | --- | --- |
| 1 Foundry | Corebreaker Warden | Opening Volley - aimed fan, 4 shots | Enrage Burst - aimed fan, 6 shots |
| 2 Reactor Depths | Reactor Sentinel | Containment Sweep - ring, 10 | Overload - ring, 14 |
| 3 Salvage Fields | Salvage Overseer | Reclamation - volley wall, 5 | Scrap Storm - volley wall, 7 |
| 4 Cryo Vaults | Cryo Warden | Cold Watch - spiral, 3 | Deep Freeze - spiral, 4 |
| 5 Core Nexus | Core Nexus Warden | Nexus Lock - ring, 12 | Final Protocol - lance, 4 |

## 2 · Where it stands

| What exists | What the player gets from it |
| --- | --- |
| One generic projectile for all ten attacks; only the arrangement and numbers differ | A boss fight is "dodge the bullets" five times; the Foundry and the Cryo Vaults fight the same |
| Phase 2 is phase 1 with more shots (four of five bosses) | The phase change is a number, not a new problem |
| No boss uses the Core, the towers, the arena or the status effects | The three systems that make this game (towers, Core, build) sit out the fights that close each stage |
| Helper spawns exist (Stage 3's design) but no phase carries any | Vision §20.1's second open item |

**The diagnosis:** the bosses differ in their art, not in what they ask of the player. Each design
below gives one boss phase one new question - a lane, a gap, a safe spot, a target to kill first, the
Core or the towers to protect - built from what the game already has.

---

## 3 · Mockups

Drawn over the real arenas; ① telegraph, ② attack, ③ the counter. Sizes: S = data and small code,
M = one new building block, L = depends on others.

### Stage 1 - Corebreaker Warden

| Phase 1 · A · Slag Lob (M) | Phase 1 · B · Forge Charge (M) |
| --- | --- |
| ![](img/boss_s1_p1_a.jpg) | ![](img/boss_s1_p1_b.jpg) |
| **Phase 2 · A · Crucible Spill (M)** | **Phase 2 · B · Hammer and Sparks (S)** |
| ![](img/boss_s1_p2_a.jpg) | ![](img/boss_s1_p2_b.jpg) |

### Stage 2 - Reactor Sentinel

| Phase 1 · A · Containment Beam (S) | Phase 1 · B · Pulse Nodes (M) |
| --- | --- |
| ![](img/boss_s2_p1_a.jpg) | ![](img/boss_s2_p1_b.jpg) |
| **Phase 2 · A · Overload Grid (M)** | **Phase 2 · B · Tower Surge (M)** |
| ![](img/boss_s2_p2_a.jpg) | ![](img/boss_s2_p2_b.jpg) |

### Stage 3 - Salvage Overseer

| Phase 1 · A · Magnet Pull (M) | Phase 1 · B · Scrap Golems (S) |
| --- | --- |
| ![](img/boss_s3_p1_a.jpg) | ![](img/boss_s3_p1_b.jpg) |
| **Phase 2 · A · Junk Rain (M)** | **Phase 2 · B · Grinder Sweep (S)** |
| ![](img/boss_s3_p2_a.jpg) | ![](img/boss_s3_p2_b.jpg) |

### Stage 4 - Cryo Warden

| Phase 1 · A · Frost Lanes (M) | Phase 1 · B · Ice Mirrors (M) |
| --- | --- |
| ![](img/boss_s4_p1_a.jpg) | ![](img/boss_s4_p1_b.jpg) |
| **Phase 2 · A · Glacier Spikes (S)** | **Phase 2 · B · Flash Freeze (M)** |
| ![](img/boss_s4_p2_a.jpg) | ![](img/boss_s4_p2_b.jpg) |

### Stage 5 - Core Nexus Warden

| Phase 1 · A · Core Siphon (M) | Phase 1 · B · Lock Grid (M) |
| --- | --- |
| ![](img/boss_s5_p1_a.jpg) | ![](img/boss_s5_p1_b.jpg) |
| **Phase 2 · A · Echoes (L)** | **Phase 2 · B · Overclocked Lances (S)** |
| ![](img/boss_s5_p2_a.jpg) | ![](img/boss_s5_p2_b.jpg) |

---

## 4 · The designs in one line each

The phase's current attack stays underneath unless the line says otherwise; the new design is its
signature move, every 6-9 s.

| Boss · phase | A | B |
| --- | --- | --- |
| **1 · Opening Volley** | **Slag Lob** - globs land on marked circles and leave burning slag for 4 s | **Forge Charge** - a lit lane, then a charge; into a wall it is staggered and takes +50 % |
| **1 · Enrage Burst** | **Crucible Spill** - molten lanes in a +, then an x, three turns | **Hammer and Sparks** - a slam at your spot, a ring of sparks with one gap pointing at the Core |
| **2 · Containment Sweep** | **Containment Beam** - one rotating stream, the next 90° drawn ahead; blockers stop it | **Pulse Nodes** - three nodes that ring-pulse and halve its damage taken while two stand |
| **2 · Overload** | **Overload Grid** - half the floor tiles discharge (Shock), then the other half | **Tower Surge** - towers inside a marked ring shut down 4 s; Interact restarts one |
| **3 · Reclamation** | **Magnet Pull** - pulls you (and the floor's Scrap) toward it while a wall comes | **Scrap Golems** - two golems drop on marked spots and walk for the Core |
| **3 · Scrap Storm** | **Junk Rain** - crates fall on marked spots, burst into shrapnel, stay 6 s as cover | **Grinder Sweep** - a band of large slow shots moves down the arena, one gap behind a blocker |
| **4 · Cold Watch** | **Frost Lanes** - the spiral's shots leave chill lanes (-40 % speed) for 5 s | **Ice Mirrors** - two pillars that turn a spiral shot into a fan at you |
| **4 · Deep Freeze** | **Glacier Spikes** - three spike rings, each with its gap further round | **Flash Freeze** - the arena freezes in 2 s except three heated vents; the Warden calls two adds as it starts, and they freeze too |
| **5 · Nexus Lock** | **Core Siphon** - a tether drains the Core and heals it; you break it by standing in it | **Lock Grid** - two slow walls cut the arena into quadrants, a helper in each |
| **5 · Final Protocol** | **Echoes** - one signature attack of each earlier boss, in stage order | **Overclocked Lances** - three lances that follow you with a lag, a ring, a telegraphed jump |

Every design keeps to `Bosses.md`'s rules: telegraphed, learnable, dodgeable or plannable; one boss
core enemy; helpers only through the spawn system; the same damage and status logic.

---

## 5 · Decisions

One per phase. **A**, **B**, or **C** (keep today's pattern).

**S1-P1 · Corebreaker Warden · Opening Volley** - 1. A Slag Lob · 2. B Forge Charge - **recommended** (the first boss teaches "dodge the lane, punish the stagger") · 3. keep

**S1-P2 · Corebreaker Warden · Enrage Burst** - 1. A Crucible Spill · 2. B Hammer and Sparks - **recommended** (S; reading a gap) · 3. keep

**S2-P1 · Reactor Sentinel · Containment Sweep** - 1. A Containment Beam - **recommended** (S; uses the blockers) · 2. B Pulse Nodes · 3. keep

**S2-P2 · Reactor Sentinel · Overload** - 1. A Overload Grid · 2. B Tower Surge - **recommended** (the only boss that plays against the tower layer) · 3. keep

**S3-P1 · Salvage Overseer · Reclamation** - 1. A Magnet Pull · 2. B Scrap Golems - **recommended** (S; Stage 3's summoning design, Vision §20.1's helper item) · 3. keep

**S3-P2 · Salvage Overseer · Scrap Storm** - 1. A Junk Rain - **recommended** (cover that comes and goes) · 2. B Grinder Sweep · 3. keep

**S4-P1 · Cryo Warden · Cold Watch** - 1. A Frost Lanes - **recommended** (the ice boss changes how you move) · 2. B Ice Mirrors · 3. keep

**S4-P2 · Cryo Warden · Deep Freeze** - 1. A Glacier Spikes · 2. B Flash Freeze - **recommended** (a safe spot to reach; freezes its own adds) · 3. keep

**S5-P1 · Core Nexus Warden · Nexus Lock** - 1. A Core Siphon - **recommended** (the final boss goes for the Core) · 2. B Lock Grid · 3. keep

**S5-P2 · Core Nexus Warden · Final Protocol** - 1. A Echoes - **recommended**, built last from the approved Stage 1-4 attacks · 2. B Overclocked Lances · 3. keep

---

## 6 · How it would be built

The designs share a handful of building blocks; the recommended set needs six of them.

| Block | What it is | Used by |
| --- | --- | --- |
| **Ring with a gap** | one field on `BossAttackPatternData` (gap angle, aimed at the Core or the player) | 1-P2 B, 4-P2 A |
| **Lane telegraph + boss move** | the Lance telegraph stretched into a lane; the boss moves along it at a set speed; a wall hit opens a damage-taken window | 1-P1 B, 5-P2 B |
| **Lingering hazard zone** | a circle or lane that applies damage or a status (Burn, Freeze, slow) for N s; a world sprite like `WorldRing` | 1-P1 A, 1-P2 A, 3-P2 B, 4-P1 A |
| **Safe zones** | the reverse of a hazard: everything outside takes the effect when the timer ends | 4-P2 B |
| **Helpers per phase** | `BossPhaseData._helperSpawnGroups` already exists and is empty; the attack names a spawn group | 2-P1 B, 3-P1 B, 4-P1 B, 5-P1 B |
| **Tower disable** | `TowerRuntimeController` gets a timed "offline" state; Interact on it ends it | 2-P2 B |
| **Core tether** | a line from boss to Core (the `WorldRing` segment renderer as a line), healing the boss and damaging the Core while it holds | 5-P1 A |
| **Temporary blockers** | the stage's maze blocker prop with a lifetime | 3-P2 A |
| **Beam from a stream** | Spiral and Lance combined: a step angle per shot inside one burst | 2-P1 A |

`BossAttackPatternData` becomes a list: the phase's base pattern plus its signature attack with its
own cooldown. Every new block is data on that asset, so a later boss is a new combination, not new
code (`Bosses.md`: "Neue Bosses sollen primär bestehende Pattern neu kombinieren").

Order once approved: the blocks the recommended set shares first (ring gap, lane + move, hazard zone,
helpers), then per stage 1 → 5; Echoes last. Verification per boss with `steam boss N`, which
photographs the intro, the telegraphs and the phase change; an Edit Mode test for each block's
timing. New art: none required for the mechanics; optional per-boss projectile sprites (one prompt
per boss) once the designs are chosen.

---

## 7 · As built (2026-11-12)

![As built: the ten signature attacks, autopilot `steam tough boss 1/4/5`](img/boss_attacks_as_built.jpg)

**Shape.** One component, `BossSignatureRunner`, beside `BossRuntimeController`: each phase names its
signature in `BossPhaseData` (`_signatureAttack`, `_signatureCooldownSeconds`, and for the golems
`_signatureSpawnGroup` = `SpawnGroup_BossHelperAnchor`), and the runner plays it as one coroutine -
telegraph, attack, clean-up - on its cooldown, ±15 %, after the arrival and a first 3.5 s. The base
pattern keeps firing, except during Forge Charge and Containment Beam, which hold the boss. The marks
are one-unit quads and a hard-rimmed disc (`BossArenaMarks`), drawn under every projectile; the
geometry (ring with a gap, lane, distance to the tether) is `BossSignatureMath`, with five Edit Mode
tests. A boss that dies or is disabled takes every mark, crate, offline tower and stagger with it.

**Deviation from section 6:** the attacks are a kind per phase with their numbers as constants in the
runner (the mockups' values), not a list of data blocks on `BossAttackPatternData` - one boss per
attack today, so the generic version would be speculative. Marked `shortcut:` in the code; the
numbers move onto the phase asset once a second boss reuses an attack.

| Attack | As built |
| --- | --- |
| Forge Charge | the lane ends at the first wall, blocker, tower or the arena edge; 0.9 s wind-up, charge at 12 m/s with embers off both sides, contact hit; a charge that ends at a wall (or is stopped) staggers 1.5 s at +50 % damage taken (`CombatHitReceiver.SetDamageTakenMultiplier`), shown by a dashed amber ring and a warm tint |
| Hammer and Sparks | 1.1 s disc at the player's spot, slam ×2 damage, 18 sparks with a 50° gap toward the Core |
| Containment Beam | starts 120° away from the player, line plus a 90° arc ahead, one turn in 4 s; the maze blockers stop it (they already stop every projectile) |
| Tower Surge | a dashed 6.5 m ring drawn where the boss stands for 1.6 s (0.4.3; until then it followed the boss for 1.2 s); towers inside go offline 4 s (blue flicker, `TowerRuntimeController.TakeOffline`), a notification says what to do, two rings follow; **Interact** at an offline tower restarts it (`InteractPriority.TowerRestart`, above the tower slot) |
| Scrap Golems | two marked circles either side of the boss-Core line, 1 s, landing damage, then two Anchor Bruisers that walk for the Core |
| Junk Rain | 12 circles, one every 0.32 s, 0.9 s each; landing hit, four shrapnel shots, then a solid crate (the stage's maze prop) for 6 s. The crates are there to hit the player and to give the player cover; phase 2 has no adds, so no enemy walks round them (owner 2026-12-05) |
| Frost Lanes | the next spiral volley after the cooldown leaves one 9 m lane per shot for 5 s; inside, Freeze (-40 %) |
| Flash Freeze | 2 s frost veil over the arena, three heated vents; as the veil starts the Warden calls its own adds beside it, clear of the vents - the phase's signature spawn group, two Bruisers (`SpawnGroup_S4W3_Bruiser`, owner 2026-12-05: the Warden had no adds, so nothing was ever frozen); everything outside a vent - the player and those adds - gets Freeze, then a four-shot lance volley. As an Echo (Stage 5) it calls none |
| Core Siphon | 1 s flicker, then a 6 s tether: the boss heals 1 %/s, the Core loses half a base hit per second; standing on the line (chip damage) or bursting the boss for 15 % breaks it |
| Echoes | Hammer and Sparks → Containment Beam → Junk Rain → Flash Freeze, two thirds of the timings; the boss bar and the HUD's boss line read "Echo · …" (`BossRuntimeController.CurrentPhaseLabel`), the Warden wears that boss's colour |

**Freeze** is the status as it exists: -40 % speed for 1.5 s, not a full stop ("frozen" in the
mockups).

**Verified:** autopilot `steam tough boss 1` (all five bosses with four times their health - the new
`tough` variant, so a god-mode fight lasts long enough for each signature to come round), then
`steam tough boss 4` and `steam tough boss 5`: every one of the ten attacks fired, repeatedly, in the
right phase; every boss reached both phases and died; no exception from this code; each attack
photographed mid-telegraph (`BOSS SIGNATURE` lines, `stageN_signature_*.png`). The autopilot's STALL
check now counts the boss's health - every boss fight over 12 s without helpers used to report a
false STALL. Edit Mode: 43 passed.

**Without god mode (2026-11-16):** the new variant `mortal` (`steam tough mortal boss 1`) leaves the
player and the Core vulnerable and tops them up (player below 85 %, Core below 50 %), so damage and
statuses run through the real pipeline. Seen: the slam hit the player for 6.2 and 6.4 (health 1.00 ->
0.52 / 0.45); Frost Lanes and Flash Freeze slowed the player to x0.64; Tower Surge took the tower
offline four times, and walking to it and pressing Interact restarted it every time
(`offline=False`); Forge Charge hit a wall and staggered three times; Core Siphon broke once to the
15 % burst; every boss reached both phases and died, 824 damage taken in all, no exception. **Still
not seen:** the tether broken by standing in it, a golem's or a crate's landing hit, Flash Freeze
freezing adds (Stage 4 has none - since 2026-12-05 Flash Freeze calls its own two), Echoes without god mode.

## 8 · Heal cap and enrage (owner 2026-12-06; design note)

A weak build in the twelfth round's `steam small pad boss 5` never ended the Stage 5 fight: the Core
Siphon healed back whatever the player and the towers took off.

- **Heal cap.** Core Siphon never heals the boss above the health it had when the cast began (before
  the 1 s flicker): each 0.5 s tick heals `min(0.5 %, castStart - now)` (`BossSignatureMath.SiphonHeal`).
  It is the only boss heal: the Warden (E4) shields allies but never heals, and bosses are not its
  allies.
- **Enrage.** After **180 s of fight** the boss enrages, once: **+50 % damage** (base volleys, marked
  fields, every signature hit) and **+30 % attack rate** (the base cooldown and the signature cooldown
  run 1.3 times as fast; wind-ups and telegraphs keep their length, so every attack stays readable).
  One step - `shortcut:` in `BossSignatureMath`, escalate (say +25 % per further minute) if fights
  still stall. The banner "ENRAGED" / "RASEREI" is the boss HUD's notice (`BossEvents.OnBossEnraged`
  → `BossHudPresenter`).
- **Fight time** counts in the boss's own physics step after its arrival (the engage delay and the
  arrival scene do not count); a pause, the relic or reward screen stop time and so the count. A
  Continue starts the count again (shortcut: not saved).
- **Online:** only the host runs the boss; it decides and sends the banner to the clients
  (`NetAvatar.BossEnragedRpc`). Endless bosses and the Stage 5 Echoes use the same controller and the
  same rule.
- Edit Mode tests in `BossSignatureMathTests` (heal cap, enrage threshold). Autopilot: an `ENRAGE` line
  and a `stageN_enraged` shot; `BOSS END` says `enraged=` so a normal `boss 1` shows how often it fires.
