# More Factory chains, bound to cards — proposal, 2026-12-07

**RETIRED 2026-12-26 (0.4.4):** the Factory was removed from the game.

**Roadmap 0.5:** *"Weitere Produktionsketten - heute eine Kette; neue mit Karten-Synergien"* (Backlog §9).

**Owner decisions 2026-12-07 (for 0.3.0):** F1 cards; F2 **all three chains**; F3 a held card keeps its
chain; F4 the face shows "Installs: … Line".

Status: **built in 0.3.0** (2026-12-08, slice 17 P2/P3/P3b/P8c; as-built numbers in the slice: Reclamation pays on
every 2nd status kill, base 1, max 3; online a kill or crit line pays the card's holder). Shares unplayed by the owner.
Pairs with `FACTORY_CARDS` in `STATUS_ECONOMY_FACTORY_CARDS_2026-12-07.md`
(the cards that install these chains) and `FACTORY_DISPLAY_2026-12-07.md` (where the player sees them).

## 1. Where it stands (checked in code, 2026-12-07)

- One chain, `ProductionChain_Default`, seven nodes: kill trickle (1 Scrap / kill), four tower pulses
  (Support 4 / 8 s, Ballista 3 / 10 s, Sentinel 3 / 11 s, Mortar 4 / 12 s), a wave-clear bonus (12, max 20)
  and the Network Amplifier (multiplies the other nodes while its tower condition holds).
- Three triggers (`ProductionTriggerType`: EnemyKilled, TowerPulse, WaveCompleted). Tiers switch nodes on
  as towers are built; the Salvager starts at tier 1.
- **No card touches the Factory.** 88 cards, five with the Resource tag, all of them flat Scrap gain or
  shop discounts. The chain runs the same in every run, so it never becomes part of a build.

## 2. Proposal: a chain is something you install

Keep the default chain as the base everyone has. Add **three optional chains**, each installed by a
card (Rare, non-stackable). A chain only runs once its card is held, so a run that ignores the Factory
is exactly today's run (Vision §19, boundary 2: the Factory supports, it does not dominate).

| Chain | Card that installs it | What it produces from | Synergy it creates |
| --- | --- | --- | --- |
| **Reclamation Line** | *Reclaimer Rig* (Resource, Burn, Poison) | kills of enemies that carry Burn, Poison or Bleed: +2 Scrap, +1 per extra status | status builds pay twice; pushes the Catalyst and Scorcher/Toxic picks |
| **Pressure Line** | *Pressure Manifold* (Resource, Tower) | each tower **upgrade level** in play pulses 1 Scrap / 10 s; MAX towers pulse double | rewards a few big towers over many small ones (the default chain rewards count) |
| **Precision Line** | *Precision Assay* (Resource, Critical) | every 10th critical hit: +3 Scrap; a crit kill on an elite: +8 | crit builds get an economy instead of only damage |

Each new chain has two tiers, from the same tier rule as today (towers built), and its own amplifier
is *not* added: the Network Amplifier multiplies the nodes of its own chain only, so three chains do
not stack amplifiers (the anti-snowball rule in `FactoryService.ApplyAmplifiers` stays as it is).

## 3. What the code needs

The smallest change that carries all three:

1. **Two node filters, no new trigger type:** `ProductionNodeData._requiresTargetStatus` (flags: Burn,
   Poison, Bleed, Freeze, Shock) on EnemyKilled nodes, and `_countsTowerLevels` on TowerPulse nodes. The
   crit counter is a third trigger, `CriticalHit`, appended to the enum (serialized by index, so append).
2. **Chains gated by a card:** `ProductionChainData._requiredCardId`; `FactoryService` skips a chain whose
   card the run does not hold (`CardService.ContainsSelected`). The service already loops all chains.
3. **The chains as assets** next to `ProductionChain_Default`, registered in the same array on
   `CombatRuntime` (SampleScene).
4. Per-chain `MaxAmountPerTrigger` as the hard cap, like the wave bonus.

Online co-op: production is host-side Scrap today; nothing changes (the host's run owns the cards).

## 4. Numbers (starting values, to tune in E7-style autopilot runs)

Target: an installed chain adds **10-15 % of a stage's Scrap** for a build that leans into it, and
under 5 % for one that does not. The autopilot's `cards` variant already logs `scrap=` per wave, so a
`cards` run with the three cards granted shows the share directly.

## 5. Decisions

| # | Question | Recommendation |
| --- | --- | --- |
| F1 | Chains installed by cards, or unlocked in the meta tree? | **Cards** - it is the "Karten-Synergien" the roadmap asks for, and a run-level choice |
| F2 | Three chains, or start with one? | **Start with Reclamation** (status builds are the biggest card family), add the others after a playtest |
| F3 | Can a chain be lost (e.g. sold tower)? | **No** - a held card keeps its chain; only tiers fall with towers |
| F4 | Show in the reward which chain a card installs? | **Yes**, one line on the face: "Installs: Reclamation Line" |

## 6. Build order

1. Node filters + `_requiredCardId` + the `CriticalHit` trigger, with an Edit Mode test per filter.
2. Reclamation Line + *Reclaimer Rig* card; autopilot `cards` run with the card granted (`scrap=` per wave).
3. Display hook (`FACTORY_DISPLAY`): the chain shows as its own row once installed.
4. Pressure and Precision after the owner has played Reclamation.
