# Cards and Relics
Current as of 0.4.4 (2026-12-26).

## What it is for

Cards are the main way a run becomes a build: one card after every won fight, more from the shop. Relics are the rare,
strong step: one after each boss that leads on. Both change a hand (weapons, player, towers, Scrap, statuses) for the
rest of the run and are gone when it ends. Prices, the shop and every reward outside the hand are in
[Economy](Economy.md).

## Rules

### Reward offer

- 3 cards, 2 from Heat 6 on (`HeatRules.CardChoices`). Drawn by weight, without repeats, from `CardPool_Default`
  (117 cards).
- A card must be taken. Cancel does not skip the reward.
- The first reward after a boss always holds at least one weapon card.
- Every card stacks unless it is marked unique (U below).

**Rarity weight (non-weapon cards).** Common 10 and Rare 5 are constant. Epic and Legendary follow the stage
(`CardOfferData`); Endless uses the Stage 5 row from round 2.

| Stage | 1 | 2 | 3 | 4 | 5 |
| --- | --- | --- | --- | --- | --- |
| Epic | 0 | 0.75 | 1.2 | 1.6 | 2 |
| Legendary | 0 | 0 | 1 | 1 | 1 |

A Legendary also needs at least 3 cards in the hand.

**Weapon cards** are weighted by their authored rarity, without the stage curve or tag weighting. The copy's tier is then
rolled for that offer: Common 62 %, Rare 26 %, Epic 10 %, Legendary 2 %. In Stage 1 the Legendary share ramps up:
2 % x (completed wave - 1) / waves, so 0 % after wave 1 and 1.67 % after wave 6; the missing share goes to Common. Shop
weapons keep their authored rarity, and none is authored Legendary.

**Steering.** All factors multiply the weight:

| Factor | Rule |
| --- | --- |
| Tag affinity | max(0.05, 1 + affinity x (2 x overlap - 1)); affinity 0.35 for every class. Overlap is the mean over the card's tags of min(1, cards held with that tag / 3). An empty build gives 1. |
| Class favoured tags | x (1 + the class's bonus, 0.6 for every class) when the card has a favoured tag |
| Weapon already owned | x 1.5, in reward and shop |
| Team cards | scaled so about 1 in 6 offers holds one with 2 players, 1 in 5 with 3 |

### What may be offered

`CardService.CanOfferCard` decides for reward and shop alike. A card is offered only if all of these hold:

| Gate | Rule |
| --- | --- |
| Unlock | its unlock id is owned (table below) |
| Unique | not already held |
| Weapon card | the hand has a loadout and no weapon is waiting to be placed |
| Critical tag | the hand holds a weapon that can crit; status weapons cannot. Precision Assay is exempt |
| Status need | the hand can apply the statuses the card names (`_needsStatuses`, `_needsStatusCount`). Weapons, modifiers, set bonuses, innates and slow-on-hit count as sources |
| Weapon need | mine charges need the Mine Layer in the hand, at most 2 copies each |
| Scrap cards | no hand in the run, online friends included, holds that Scrap card |
| Class card | the player's own class; never a local co-op guest |
| Team card | co-op only; One Heart in local co-op only |

| Unlock id | Cards |
| --- | --- |
| `unlock_card_status` | Scorcher, Cryo Lance |
| `unlock_card_status_2` | Serrated Rounds, Toxic Rounds, Virulent Strain |
| `unlock_weapon_spread`, `_launcher`, `_nova`, `_railgun`, `_arc_caster`, `_shredder`, `_glaive`, `_mine_layer` | that weapon; `_mine_layer` also the four mine charges |

### How effects combine

- "+X %" weapon damage, tower damage and Scrap gain each add up in one pool.
- Fire interval, damage taken, projectile speed and move speed multiply.
- Status weapons have no crit. Effects that need a crit trigger when their hit applies the weapon's own status, on at most
  35 % of hits (`RunCombatEffects.CritEffectMaxChance`).
- Status effects that change how enemies suffer (Thermal Shock, Cascade Failure, status relics) come from every hand in
  the run together.

### Card groups

C / R / E / L is the rarity. Weapon stats are in [Weapons](Weapons.md).

**Weapon cards.** C Rapid, Twin SMG, Spread, Beam, Scorcher. R Arc Caster, Cryo Lance, Scatter Launcher, Nova Pulse,
Shredder. E Glaive, Mine Layer, Railgun. With a full loadout the new weapon waits until a slot is chosen.

**Weapon mods.**

| | Card and effect |
| --- | --- |
| C | Hair Trigger: interval x0.93. Rapid Chamber: damage +12 %, projectile speed x1.2. Choke: spread x0.6. Fused Rounds (U): shots that hit nothing explode for 75 % of the hit in 1.1 m, not on status weapons |
| R | Ceasefire Protocol: +25 %, interval x1.05. Focused Lens: +25 %. Overdrive Injector: +45 %, damage taken x1.08. Rapid Cycler: interval x0.85. Cooling Array: reload x0.75, magazine +3. Rail Accelerator: projectile speed x1.35, pierce +1. Skirmisher's Kit: projectile speed x1.2. Critical Focus: crit chance +12 % |
| R | Heat Sink: +6 % per second of held fire, up to +48 %, reset on release. Hoarder's Edge: +3 % per full 100 Scrap held, live, no cap. Ring Discharge: every 6th volley is a full ring, one volley sooner per copy, at best every 3rd. Target Painter: marks for 3 s, marked enemies take +15 % per copy from every source |
| E | Glass Cannon Matrix: +55 %, interval x1.12. Volatile Payload: +50 %, damage taken x1.1. Critical Amplifier: crit damage x1.25. Unstable Payload: crit damage x1.25, status chance -35 % (needs Burn or Freeze). Split Barrel: +1 projectile |
| L | Overdrive Core: +60 % |

**Status cards.**

| | Card and effect |
| --- | --- |
| C | Brittle Frost: 12 % Freeze, +15 % crit damage on frozen enemies. Toxic Rounds: 15 % Poison |
| R | Serrated Rounds: 20 % Bleed. Haemorrhage (U, needs Bleed): Bleed runs twice as fast on burning enemies. Thermal Shock (needs Burn and Freeze): a Burn hit on a frozen enemy deals +60 % and ends the Freeze. Plague Conductor (U, needs Shock): shock arcs carry Poison |
| R | Mine charges, Mine Layer only, 50 % each: Shrapnel (Bleed), Incendiary (Burn), Cryo (Freeze), Toxic (Poison) |
| E | Virulent Strain: +10 % Poison, a poisoned enemy's death spreads it 2 m |
| L | Cascade Failure (needs two of Burn, Freeze, Poison, Bleed): an enemy dying with 3 or more statuses spreads them all 2.5 m |

Shock arcs to 2 enemies within 2.5 m for 50 % of the hit.

**Tower cards.** C Redundant Capacitors +10 %. R Reinforced Emitters +35 %, Overclock Beacon (towers within 3 m of the
player fire 20 % faster). E Twin Turret Array +60 %. L Apex Overload: weapons and towers +45 %.

**Scrap cards.** C Salvage Protocol +15 % gain, Salvage Rights (25 Scrap per elite), Market Insider (U, one more purchase
per shop). R Harvest Protocol +25 %, Reinvestment, War Chest, and the three Scrap cards Precision Assay, Pressure Manifold
and Reclaimer Rig (U). E Endless Supply Line +45 %. Their exact rules are in [Economy](Economy.md).

**Support.** C Field Dressing (heal 8 % after each cleared wave), Brace for Impact (damage taken x0.92), Sure Footing
(move x1.12). R Reactive Plating (a shield blocks one hit and recharges in 12 s, x0.8 per further copy; there is only ever
one shield). E Leech Rounds (0.5 health per kill, 5 healing kills a wave), Core Aegis (Core +1 % per second in the
Intermission, Core damage taken x0.9). L Sentry Drone (orbits and fires for 35 % of the primary weapon's damage every
0.5 s, range 7 m).

**Doctrine Legendaries** (U, count at most 10). Each pays per held card with its tag, copies included; these five never
count.

| Card | Per card | Counts |
| --- | --- | --- |
| Dividend Engine | weapon damage +6 % | Resource |
| Foundry Doctrine | tower damage +5 % | Tower |
| Arsenal Doctrine | weapon damage +4 % | Weapon |
| Plague Doctrine (needs Burn, Poison or Bleed) | tick damage +8 % | any status tag |
| Precision Doctrine | crit chance +3 % | Critical |

**Class cards.** One Rare and one Epic per class, offered only to it; the Epic makes the signature 50 % stronger. See
[Classes](Classes.md). **Team cards** (33) are in [Coop](Coop.md).

### Reward flow

1. The fight ends, a clear beat runs (1.2 s, at least 2.5 s after a boss), then the offer opens and time stands still.
2. After a wave: reward, then the Intermission (with the shop when due).
3. After a boss that leads on: card, relic choice, placing a waiting weapon, story panel, build phase with shop, next stage.
4. After the last boss of the run there is no card and no relic; the run ends.

**Rerolls.** The skill Wider Draft gives free rerolls per offer (input Previous: LB / Q). A Salvager with
the key node Reroll Interest and no free ones left pays
max(6, 20 - 2 per full 100 Scrap held); this paid reroll is off online.

**Saved offer.** Cards, rarities and used rerolls are saved per hand. Continue shows the same offer; only a card that no
longer exists forces a redraw.

**Local co-op.** One band per player, 20 s to pick, a tick sounds for the last 5 s. A pick is held until everyone has
picked, then all are applied; Cancel takes a held pick back until then. Online each player picks on their own copy. See
[Coop](Coop.md).

**Collection.** The first time a card is taken it is recorded for Records and the face carries a first-find mark. Endless,
class and Team cards do not count.

### Card face

One prefab, `CardFace.prefab` (360 x 440), draws every card in reward, shop and Records.

| Part | Rule |
| --- | --- |
| Hero value | the first effect that has a number; weapon cards show the weapon |
| Effect lines | at most 3. Weapon cards: damage, interval, status, then pierce or innate, then magazine |
| Tag chips | at most 3, lit when the build already has the tag. The Weapon tag on a card that gives no weapon reads "Weapon mod" |
| Badge | NEW, x n to x n+1, set progress, or REPLACES when the loadout is full |
| Rarity | frame, ribbon and name: Common steel, Rare blue, Epic violet, Legendary amber. Never colour alone |
| Footer | the selected card's before and after total for this build, effects that did not fit ("Also:"), then prose |
| Shop chip | Scrap icon and price: green when affordable, red with "need N more", shakes on a refused buy |
| Relic | Legendary frame with a "Relic" ribbon; the evolution condition is always on the face |

Reward cards stand 470 apart; shop cards use scale 0.56 in two rows. All numbers on a face come from the card's data through
`CardEffectDescriber`, never from written text.

### Relics

`RelicPool_Default` holds 18. No relic needs an unlock. "Taken" is damage taken by player and Core.

| Relic | Effect |
| --- | --- |
| Overcharged Core | weapon +55 %, tower +30 % |
| Adrenal Surge | interval x0.8, weapon +38 % |
| Bastion Protocol | interval x0.85, tower +45 % |
| Foundry Bond | Scrap +50 %, tower +25 % |
| Kinetic Reserve | weapon +40 %, Scrap +22 % |
| Momentum Cycler | interval x0.72, Scrap +25 % |
| Singularity Core | weapon +30 %, tower +30 %, Scrap +20 % |
| Reckless Circuit | weapon +60 %, Scrap +35 %, taken x1.1 |
| Exposed Core | tower +76 %, taken x1.18 |
| Overdriven Barrel | interval x0.57, taken x1.12 |
| Marksman's Trial | weapon +62 %; evolves after 20 ranged-enemy kills to +68 % and projectile speed x1.25 |
| Adaptive Plating | move x0.9; evolves after 18 waves to move x1.15, taken x0.75, weapon +40 % |
| Ember Heart (needs Burn) | Burn ticks +60 %, Burn +2 s |
| Glacier Core | 12 % Freeze, slow 40 to 55 %, Freeze +1.5 s |
| Bloodletter's Reliquary | 20 % Bleed, closing hit x1.5 |
| Plague Censer | 15 % Poison, a poisoned death spreads 2 m |
| Storm Lattice | 20 % Shock, one more arc target |
| Contagion Engine (needs Burn, Freeze, Poison or Bleed) | ticks +30 %, Burn, Freeze and Poison last 40 % longer, a death with 2 or more statuses spreads them 2.5 m |

- A boss that leads on offers up to 3 relics the hand does not hold, all equally likely. The offer is rolled once and saved;
  Continue shows the same three. It cannot be cancelled. A standard run therefore gives at most 4 boss relics.
- Local co-op: each player gets an own offer, in the order P1, P2, P3, and only the chooser's device counts.
- Online: the host rolls for each client, all choose at the same time. Once the host has chosen, a client has 30 s, then its
  first offer is taken. If the host leaves, the client rolls its own.
- Nothing left to offer: in Endless the player gets 60 Scrap x stage and 250 XP x stage instead; otherwise no screen appears.
- The skill nodes Veteran's Cache and Relic Hunter start the run with a random relic, not in the guided run.
- Evolution counts are per run and saved. They start with the run, also before the relic is held; the relic evolves at the
  next counted event. The counts are shared: they evolve the relics of local guests and online friends too. Bosses do not count as
  waves; ranged boss helpers count as ranged kills.
- The Endless market can Reforge: a random held relic becomes one not held, or, when all are held, one evolves.
  See [Endless_and_Heat](Endless_and_Heat.md).

## Where it lives

| Class, asset or scene | Role |
| --- | --- |
| `CardService` | one hand: offers, gates, weights, rerolls, relic offers, saving |
| `CardOfferData`, `CardOffer_Default` | offer size, weights, stage curve, weapon tier roll, affinity |
| `CardPool_Default`, `RelicPool_Default` | what can appear at all |
| `CardData`, `RelicData` | one card or relic with its effects, tags, needs |
| `CardModifierSnapshot`, `WeaponModifierData` | summed effects that weapons, towers and wallet read |
| `RunCombatEffects` | effects that act on enemies or the Core, from all hands |
| `StatusSources` | which statuses a hand can apply |
| `ScrapCardRules`, `ScrapCardDriver`, `EconomyCardDriver` | Scrap card payouts |
| `CardRewardController`, `CardRewardPresenter`, `RewardCanvas.unity` | reward flow and screen |
| `CoopRewardRows` | reward bands in local co-op |
| `RelicOfferRules`, `RelicChoicePresenter`, `NetRelics` | relic draw, choice screen, online choice |
| `RelicRevealPresenter` | shows start relics, evolutions and Reforge |
| `CardFacePresentation`, `CardFaceView`, `CardFaceBuilder`, `CardFace.prefab` | the card face |
| `CardEffectDescriber`, `CardRarityPalette`, `CardFrameArt` | effect text, colours, frames |
| `CardScreenLayoutTool` | writes slot positions into the reward and shop scenes |

## Decisions

- Every card stacks unless marked unique (2026-09-21): a second copy must never be a dead pick.
- Tags steer the offer (2026-09-30): a build should find its own cards more often without closing off others.
- Damage bonuses add in one pool and rarity follows the stage (2026-11-17): multiplying them ran away in late stages.
- The player chooses the boss relic from three (2026-12-05): a random relic could miss the build.
- Every co-op player picks their own relic (2026-12-09), online at the same time (2026-12-14).
- No relic after the last boss (2026-12-15): it could never be used.
- Relic strength lies between the best Epic card and Apex Overload (2026-12-17): a relic must beat a card but not decide the run.
- Cards that change weapons read "Weapon mod" (2026-12-17): players took them for weapons.
- Status and crit cards appear only when the hand can use them (2026-12-22): dead offers wasted a reward.
- Legendary weapons ramp up over Stage 1 (2026-12-22): one after the first wave decided the run.
- Owned weapons weigh x1.5 (2026-12-22): set bonuses must be reachable.
- One shield only; further copies recharge it faster (2026-12-22).
- Five Legendaries count cards in the hand; permanent currencies are not a payoff inside a run (2026-12-22).
- Status weapons never explode through Fused Rounds (2026-12-22): it multiplied their status.
- Mine charges are tied to the Mine Layer (2026-12-26).
- Crit effects work on status weapons, capped at 35 % of hits (2026-12-26): otherwise a crit build cannot use them.
- The Factory was removed in 0.4.4 and not replaced; Precision Assay, Pressure Manifold and Reclaimer Rig stay as plain Scrap
  cards (2026-12-26).

## Limits and traps

- Asset names differ from shown names, because ids are in saves and collections: `Card_OverchargedRounds` is Toxic Rounds,
  `ScrapMagnet` Field Dressing, `AssemblyLine` Target Painter, `RelayOverclock` Reactive Plating, `FortifiedRelay` Overclock
  Beacon, `StatusArchive` Virulent Strain, `BulkSalvage` Leech Rounds, `SiegeBattery` Core Aegis, `ReactorBleed` Sentry Drone.
  Do not rename ids.
- `Card_TwinBarrel.asset` exists but is not in the pool.
- `CardEffectTarget`, `CardTagType` and rarity are saved by number: append only. A new target's name must not begin with "Team"
  unless it is synced online.
- `CardEffectDescriber` prints nothing for a target it does not know, so the card face loses that line without an error.
  `CardFacePresentationTests` guards this.
- A weapon's rolled tier belongs to the offer. Rolling again when it is shown or taken gives a different weapon than promised.
- A weapon waiting to be placed must block further weapon offers, or it is overwritten.
- Reward, relic and shop screens open from input or state events. Each needs a frame guard, or the press that led there also
  confirms the first card.
- Presenters find scene elements and never set their position. Run *Heartforge > UI > Apply Card Screen Layout* to
  change it; that replaces hand edits in `RewardCanvas.unity` and `ShopCanvas.unity`.
- Guests check unlocks through P1's save, and their favoured tags are still those of P1's class (known shortcut).
- `PurchaseCostMultiplier` exists as an effect target, but no card or relic uses it.
