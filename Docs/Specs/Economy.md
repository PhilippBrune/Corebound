# Economy
Current as of 0.4.4 (2026-12-26).

## What it is for

A run has one currency, Scrap. It is earned by fighting and spent on the shop, towers, weapon upgrades and repairs, so every
purchase gives something else up. Everything that lasts beyond the run (XP, Alloy, Skill Points) is earned beside it and
never mixes with it.

## Rules

### Wallet

`ResourceWalletService` has three ways in. The call decides which factors apply.

| Call | Factors | Used for |
| --- | --- | --- |
| `AddReward` | gain bonuses and the income curve | pickups, wave and boss rewards, Salvage Cache, Scrap cards |
| `AddIncome` | income curve only | Core bonuses, Magnet crane, Bounty Split, Endless relic replacement |
| `AddFlat` | none | refunds, sales, starting Scrap |

- Gain bonuses from cards and relics add up and are capped at x2 in total. The skill bonus multiplies on top.
- Fractions are carried to the next payment. The wallet has no upper limit.
- Local co-op shares one wallet; online every player has their own.

**Income curve** (`StageRewardData`, `CoopRules.ScrapMultipliers`). The two factors multiply. Endless always uses 1.

| Stage | 1 | 2 | 3 | 4 | 5 |
| --- | --- | --- | --- | --- | --- |
| Every run | 1.25 | 1 | 0.7 | 0.45 | 0.25 |
| Local, 2 players, on top | 1.25 | 1.12 | 0.9 | 0.82 | 0.8 |
| Local, 3 players, on top | 1.5 | 1.25 | 0.8 | 0.65 | 0.6 |

### Income

| Source | Scrap before factors |
| --- | --- |
| Killed enemy | a pickup worth the enemy type's reward; Salvager x1.5, a skill raises elites |
| Wave cleared | 2 (`WaveReward_Default`) |
| Boss | 6 |
| Scrap Rain crate broken | 6, as a pickup (`ArenaEvent_ScrapRain`) |
| Core untouched in a wave | 3, or 6 from the third such wave in a row (`CoreData_Default`) |
| Intercept near the Core | 1 |
| Salvage Cache | 0.4 x the Scrap of all the wave's enemies; Salvager x1.2 |
| Weapon sold or replaced | half of what was paid for the copy, tier upgrades included, rounded down |

- A run starts with 10 Scrap (`WaveManager.BaseStartingScrap`) plus skill and class bonuses. A skill also adds Scrap at each
  stage start. The guided run gets neither bonus.
- Pickups are collected within 1.8 m, farther with magnet bonuses. At the end of a wave all of them fly in. Online a pickup pays
  whoever collects it.

**Salvage Cache.** Chance 60 % per wave in Stage 1, +10 points per stage, at most 90 %. It appears at half the wave's progress, at
least 10 m from every living player where the arena allows it, and stays at least 6 s. The claimer also fires faster (interval x0.74) for
20 s. Locally the Scrap goes to the shared wallet, online to the claimer. A missed cache costs nothing.

### Scrap cards

| Card | Rule |
| --- | --- |
| Precision Assay | 4 Scrap per 10th critical hit, 8 more for an elite killed by a crit. A status weapon's crit effects count |
| Pressure Manifold | every 12 s in a fight 1 Scrap per tower level built; towers at MAX count double; at most 8 |
| Reclaimer Rig | every second kill of an enemy with Burn, Poison or Bleed pays 1 per such status, at most 3 |
| Salvage Rights | 25 Scrap per dead elite |
| War Chest | at wave start +2 % weapon damage per full 100 Scrap held, at most +20 %, fixed for the wave |
| Reinvestment | 20 % of the Scrap spent on towers since the last wave returns at wave end, without factors |
| Market Insider | one more purchase in every shop, weapon or other |

The first three are one per run: once any player holds one, it is not offered again. All four amounts paid as Scrap rewards
pass the income curve, so the wallet can receive less than the card names.

### Spending

All costs, the shop's included, go through `EconomyService.ResolveCost`: card and skill cost factors, x1.15 from Heat 4,
never below 25 % of the base.

| Sink | Cost |
| --- | --- |
| Shop and reroll | see below |
| Towers, tower levels, barricades | [Towers_and_Core](Towers_and_Core.md) |
| Weapon tier | weapon base cost x 2 x 1.8^tier |
| Core repair (25 % of its health) | 14, each further one x1.5; Intermission only |
| Player repair (30 % of health) | 10, each further one x1.45; Intermission only |
| Paid reward reroll | Salvager with Reroll Interest only, [Cards_and_Relics](Cards_and_Relics.md) |
| Endless market | [Endless_and_Heat](Endless_and_Heat.md) |

**Refunds.** A weapon sells for 50 % of what was paid for it, tier upgrades included; the last weapon cannot be sold. A
bought weapon that is declined at placement returns its full price, one from a reward nothing. Cards and towers give nothing back.

### Shop: when and what

The shop opens in the Intermission after wave 3 of every stage and after every boss that leads on. Its title is Foundry
Exchange in every stage; the other names in `Shop_Stage2` to `Shop_Stage5` are not shown.

- Solo and online: 6 offers, 3 weapons in the top row, 3 others below.
- Each buyer may take one weapon and one other offer per shop. Each Market Insider allows one more of either kind.
- A bought slot stays empty. The shop closes when every player has left or nothing is left to buy.
- A tower upgrade can only be bought while an upgradable tower is selected.

**Draw.** First from `ShopOfferTable_Stage1` (used by all five stages) by weight, then topped up from the reward
pool with the reward's weights and gates. If that is not enough, offers already shown come back, then the other kind fills the
slot. A weapon the buyer owns weighs x1.5.

| Table offer | Base price | Weight | | Table offer | Base price | Weight |
| --- | --- | --- | --- | --- | --- | --- |
| Tower upgrade | 42 | 1.5 | | Rapid | 36 | 1.4 |
| Rapid Chamber | 24 | 1.2 | | Twin SMG | 45 | 1.4 |
| Critical Focus | 30 | 1.4 | | Spread, Scorcher | 48 | 1.4 |
| Cooling Array, Reactive Plating | 36 | 1 | | Beam, Cryo Lance | 54 | 1.4 |
| Split Barrel | 42 | 0.8 | | Nova Pulse, Arc Caster, Shredder | 60 | 1.4 |
| Critical Amplifier (Stage 2+) | 42 | 0.6 | | Scatter Launcher | 66 | 1.4 |
| Unstable Payload (Stage 2+) | 36 | 0.4 | | Glaive, Mine Layer | 72 | 1.4 |
| | | | | Railgun | 78 | 1.4 |

Cards from the reward pool cost by rarity: Common 24, Rare 36, Epic 42, Legendary 60.

### Shop: price

A normal card (base 36) costs one and a half times what a player earns in one wave:

    price = base / 36 x 1.5 x income per seat x (1 + 0.05 x Heat) x cost factors
    income per seat = max(8, mean Scrap income of the last three waves that paid / seats)

- At income 8 a base-36 card costs 12; that is the lowest a normal card gets before cost factors.
- Seats is the number of local players; online it is 1.
- The income basis is fixed when the shop opens. Buying does not change the other prices.
- With no income on record the shop falls back to base x stage factor (1 / 1.1 / 1.2 / 1.3 / 1.45) x (1 + 0.15 x (wave - 1)),
  divided among the seats by the co-op share.

**Reroll** (Previous: LB / Q). The first costs 25 % of a normal card's price, each further one in the same shop x1.5. It redraws only the
offers not yet bought and keeps the number of weapons and others.

### Shop in co-op

- Local: every player has an own column at the same time, with 2 weapons over 2 other offers drawn for their hand, own cursor,
  purchases and reroll price. The wallet is shared.
- Cancel means done. The shop closes when all are done; a downed player or one without a device counts as done.
- Online: every player has their own shop and wallet.

### Rewards that outlast the run

| | Earned by |
| --- | --- |
| XP | 2 per kill, 25 x stage per wave, 250 x stage per boss, quests. +5 % per Heat level; in Endless +10 % per round from round 2 |
| Alloy | bosses 6 / 8 / 10 / 12 / 14 by stage, +10 the first time, 1 per elite. None in Endless |
| Skill Points | level-ups (2, every tenth level 5) and quests only |

- Rewards are written to the profile the moment they are earned, so a quit or crash loses nothing.
- Dying on Heat takes back 3 % of the run's XP per Heat level, at most 30 %, and never below the start of the current level.
  Ending the run voluntarily does not.
- Local guests with a profile get the run's XP at its end, no Alloy.
- The guided run pays nothing.
- The run summary's Rewards tab lists every amount by source, and one line below the XP bar names the next goal: the cheapest unlock
  that can be bought now, else unspent Skill Points, else a quest at 75 % or more.

What the currencies buy is in [Progression](Progression.md).

### Continue

| Saved | Behaviour on Continue |
| --- | --- |
| Wallet, cards, relics, reward totals | as before |
| Reward offer per hand | same cards, rarities and used rerolls |
| Relic offer per hand | same relics |
| Shop | same offers, prices, purchases and rerolls; a closed shop does not reopen |

With a different number of players the shop draws new offers, but purchases and rerolls still count.

## Where it lives

| Class, asset or scene | Role |
| --- | --- |
| `ResourceWalletService`, `Resource_Primary` | balance, factors, wave income, pickup range |
| `EconomyService` | resolves costs, buys, refunds |
| `StageRewardData`, `CoopRules` | income curve |
| `CoreDefenseDirector`, `CoreData_Default` | untouched and intercept Scrap |
| `ArenaObjectiveService`, `ArenaObjective_SalvageCache` | Salvage Cache |
| `ScrapCardRules`, `ScrapCardDriver`, `EconomyCardRules`, `EconomyCardDriver` | Scrap cards |
| `ShopService` (with `.Stock`, `.Seats`) | draw, price, limits, rerolls, seats, saving |
| `Shop_Stage1` to `Shop_Stage5`, `ShopOfferTable_Stage1` | shop names, opening waves, offers |
| `ShopPresenter`, `CoopShopColumns`, `ShopCanvas.unity` | shop screens |
| `CoreRepairService`, `PlayerRepairService` | repairs; their values are in `SampleScene.unity` |
| `MetaRewardLedger`, `MetaProgressionDefinitionData` | XP, Alloy, Skill Points by source |
| `RunOverlayView.Rewards`, `NextGoalRules` | run summary page and next goal |
| `RunSaveData` (`ShopState`, `RewardData`) | what Continue restores |

## Decisions

- One currency per run (2026-09-22): every purchase should compete with the others.
- Permanent currency never buys anything inside a run, and Scrap never leaves it (2026-09-22).
- The shop opens after wave 3 and after the boss (2026-09-22): often enough to plan for, not after every wave.
- Alloy comes only from bosses and elites (2026-09-22), Skill Points only from levels and quests (2026-09-29).
- Boss XP takes the Heat bonus (2026-12-08).
- War Chest is capped at +20 % and fixed at wave start (2026-12-08): saving should pay, not replace a build.
- Scrap income falls by stage (2026-12-17): late stages flooded the wallet.
- Scrap gain is capped at x2 (2026-12-22): stacked gain cards broke the curve.
- One weapon and one other offer per buyer and shop (2026-12-22): a rich player must still choose.
- Shop prices follow income, a normal card costs 1.5 waves of it (2026-12-26): fixed prices were too high early and meaningless late.
- The shop is always full, can be rerolled, and each Heat level adds 5 % to its prices (2026-12-26).
- Every co-op player has an own shop column (2026-12-26): taking turns made the others wait.
- The Factory was removed in 0.4.4 without a replacement; its three card effects stay as Scrap cards (2026-12-26).

## Limits and traps

- Pick the right wallet call. A refund through `AddReward` prints Scrap; an income through `AddFlat` ignores the curve.
- Resolve a price once and charge exactly that value. Resolving again at purchase can differ from what was shown.
- Asking for a price every frame must use `PeekCost`; `ResolveCost` raises `PriceModified`.
- Small payments (1 Scrap x 0.25) round to nothing without the carried fraction. Keep it when changing the wallet. The fraction itself
  is not saved.
- The shop opens from the same press that ended the screen before it. Without the opened-frame guard it closes at once and
  seems never to have appeared.
- Income earned after a fight belongs to that fight, and a wave without income makes no entry. Otherwise a pause wave would
  halve every price.
- A Reinvestment refund not yet paid is lost on Continue (known shortcut).
- `MetaRewardLedger.RewardSource` is saved by number: append only.
- Card texts name the Scrap before the income curve.
