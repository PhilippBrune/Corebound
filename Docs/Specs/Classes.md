# Classes

Current as of 0.4.4 (2026-12-26).

## What it is for

Five classes that change what the player does from second to second. Each has a passive rule (its signature), starting
values, a leaning in the card offers, two own cards, its own sprite and its own skill tree.

## Rules

### The five classes

Numbers: `Character_<Class>.asset` for kit and stats, `CharacterEffects` for the signatures.

| Class | Role | Unlocked by | Kit and stats | Favoured card tags |
| --- | --- | --- | --- | --- |
| **Vanguard** | gunner | available from the start | none | Weapon, Critical |
| **Engineer** | tower conductor | any tower at its highest level in one run | weapon damage x0.8; starts with a Sentinel in the slot nearest the Core | Tower, Support |
| **Salvager** | economy | 3,000 Scrap earned in one run | +60 starting Scrap | Resource |
| **Custodian** | Core anchor | any stage cleared without the Core taking damage | health x1.25; speed x0.9; one free Core repair per run | Support, Status Effect |
| **Catalyst** | plague doctor | the Stage 3 boss | weapon damage x0.85 | Poison, Shock, Burn, Freeze, Status Effect |

- Unlocks are free and hold for the whole profile. Any class can meet any condition. The main menu announces a new class
  once.
- Every class starts with 10 Scrap (`WaveManager.BaseStartingScrap`) plus its bonus and the tree's.
- A card with a favoured tag is offered 1.6 times as often. The bonus for tags already in the hand is 0.35 for every class.

### Signatures

| Class | Rule |
| --- | --- |
| **Vanguard** | From two copies on, a set counts one copy more, so every tier from three copies up needs one fewer. +3 % weapon damage per active set bonus tier. |
| **Engineer** | Towers within 3 m fire 30 % faster. Holding Interact for 2 s within 1.8 m of a tower in combat overcharges it: double damage for 5 s, once per tower and wave. |
| **Salvager** | Enemies drop 50 % more Scrap, pickup range +4. At each wave start, every 10 Scrap above 150 give +1 % weapon damage for that wave. Salvage Caches pay 20 % more. |
| **Custodian** | Within 5 m of the Core: the Core takes 30 % less damage (60 % at most) and shots pierce one more enemy. Leaving sends a shockwave from the Core: radius 4 m, 2 damage, knockback, every 8 s at most. |
| **Catalyst** | Statuses on enemies last 50 % longer. An enemy that dies with two or more statuses passes them all to enemies within 2 m. Every hit has a 10 % chance to poison. |

**Signature power** is one factor from tree nodes and class cards. It scales each class's main number: the Vanguard's damage
per tier, the Engineer's fire rate aura, the Salvager's hoard bonus, the Custodian's Core protection and shockwave, the
Catalyst's status duration.

### Class cards

Offered only to their class, and not to local co-op guests. They do not count towards the card collection.

| Class | Rare | Epic (signature power +50 %) |
| --- | --- | --- |
| Vanguard | Full Kit: the largest stack counts one more copy | Drill Sergeant |
| Engineer | Double Shift: one more overcharge per tower and wave | Resonant Coils |
| Salvager | Deep Pockets: the hoard counts from 100 Scrap | Compound Interest |
| Custodian | Long Leash: tether radius +1.5 m | Bulwark Protocol |
| Catalyst | Airborne Strain: spread radius +1.5 m | Catalytic Bloom |

### Class trees

All trees share the sixteen key nodes in [Progression](Progression.md). Four classes have one class key node placed second
in their main branch. Three of them also have an end node, which costs 3 SP and needs 26 SP in the branch. The Vanguard's
class node stands at the end of Combat and needs 22 SP.

| Class | Tree cost | Class key node | Its sub nodes (per rank) | End node |
| --- | --- | --- | --- | --- |
| Vanguard | 221 SP | **Full Kit** (Combat): the largest stack counts one more copy | Drill: signature +15 %; Sidearm: damage +3 % | |
| Engineer | 229 SP | **Conductor** (Construction): signature +25 % | Second Shift: one more overcharge; Long Cables: tower range +4 %; Quick Wiring: tower interval -3 %; Tuned Signal: signature +10 % | **Extra Foundation**: one more tower pad on every stage |
| Salvager | 229 SP | **Hoarder's Instinct** (Industry): signature +25 % | Deep Pockets: hoard threshold -20; Strip Faster: Scrap +3 %; Long Reach: pickup range +0.5; Appraisal: signature +10 % | **Reroll Interest**: after the free rerolls, reroll a card reward for Scrap |
| Custodian | 227 SP | **Anchor Point** (Command): signature +25 % | Long Tether: radius +0.5 m; Core Plating: Core health +5 %; Steady Stance: health +4 %; Resonance: signature +10 % | |
| Catalyst | 230 SP | **Virulence** (Combat): signature +25 % | Airborne: spread radius +0.5 m; Reagent Stock: fire interval -2 %; Culture Medium: Scrap +3 %; Incubation: signature +10 % | **Toxic Conduction**: Arc Coil arcs take poisoned enemies first |

- **Extra Foundation** opens the layout's next unused pad. Stage 5 already opens every pad, so it adds nothing there. It is
  off online, because every copy of the game must show the same pads.
- **Reroll Interest** costs 20 Scrap, 2 less for every 100 Scrap held, never below 6. It is off online and for local guests.

### Choosing a class

- The New Run page shows the class above the start weapons. A locked class shows its condition and cannot be started.
- The Map on the Progression screen has a row that switches between the unlocked classes.
- In co-op every seat picks its own class, see [Coop](Coop.md).
- The Player tab of the pause menu shows the class with its role and rule.

## Where it lives

| Part | Place |
| --- | --- |
| Class data | `Scripts/MetaProgression/Characters/CharacterData.cs`; assets in `ScriptableObjects/MetaProgression/Characters/` |
| Unlock conditions | `CharacterUnlockRules`, read from the quest ledger |
| Signature numbers | `Gameplay/Combat/CharacterEffects` |
| Signature behaviour (aura, overcharge, tether, hoard) | `Gameplay/Combat/CharacterSignatureRuntime` |
| Trees | `ScriptableObjects/MetaProgression/SkillTree_<Class>.asset` |
| Offer leaning, class card gate | `CardService.ResolveOfferWeight`, `CardService.CanOfferCard`, `CardData._requiredCharacterId` |
| Sprites | `Assets/Art/Characters/Player/player_<class>_topdown.png` (the Vanguard uses the base sprite) |
| Tests | `ClassEndNodeTests`, `StartLoadoutClassTests`, `ProgressionMapClassTests` |

## Decisions

- All five classes came at once, with strong signatures: a mild one would make a class a reskin until its tree is filled
  (2026-09-30).
- Level and earned SP are shared by all classes, only the tree is per class (2026-09-30).
- Classes are unlocked by a condition and cost nothing, because a price would punish trying one (2026-09-30).
- Each class leans the card offers through tags and has its own sprite (2026-09-30).
- Classes carry no story of their own (2026-09-30, S3-2).
- Upgrades bought with Alloy hold for every class, because they belong to the equipment (2026-09-30).
- End nodes are appended to a branch, so no saved rank moves and no respec is forced (2026-12-06).
- Reroll Interest starts at 20 Scrap instead of 50 (2026-12-07).
- The Salvager is unlocked by 3,000 Scrap in one run, since the Factory is gone (2026-12-26). The 20 % on Salvage Caches
  that replaced its Factory start is an agent default the owner has not confirmed yet.

## Limits and traps

- `CharacterEffects` keeps static values that outlive Play Mode in the Editor. They are cleared by `ResetToDefaults`; a new
  value must be reset there too.
- A profile that reached Factory tier 3 before 0.4.4 keeps the Salvager through its old quest progress.
- The hitbox is the same for every class; the sprite does not change it.
- Holding Interact near a tower charges the tower; the Core Guard does not rise at the same time.
- Inserting a node into a tree moves the requirements behind it. Append, or raise the tree version to give a free respec.
- The Custodian has no end node.
