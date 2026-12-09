# Deeper status, economy and Factory cards — proposal, 2026-12-07

**Roadmap 0.5:** *"Tiefere Status-, Wirtschafts- und Factory-Karten"* (Backlog §6: "tiefere Card-Effekte
für Status, Economy und spätere Factory- oder Tower-Interaktionen").

**Owner decisions 2026-12-07 (for 0.3.0):** C1 **all twelve**; C2 wave start; C3 code (recommendation,
not asked).

Status: **all twelve built in 0.3.0** (2026-12-08, slice 17 P3/P5-P7, online P8b). War Chest as decided 2026-12-08:
+2 % per 100 Scrap at wave start, max +20 %. Numbers are starting values, unplayed by the owner.

## 1. Where it stands (counted in the card assets, 2026-12-07)

88 cards. By tag, the three families this item is about:

| Family | Cards today | What they do |
| --- | --- | --- |
| Status (Burn, Freeze, Poison, Shock, Bleed) | Toxic Rounds, Virulent Strain, Airborne Strain, Catalytic Bloom, Arc Coil, Serrated Rounds, Unstable Payload, Target Painter | mostly "chance to apply X" and "X spreads"; **no Freeze card at all** (Cryo Lance is the only freezer) |
| Economy (Resource) | Compound Interest, Deep Pockets, Endless Supply Line, Harvest Protocol, Salvage Protocol (+ Hoarder's Edge) | flat Scrap gain, interest, shop discount |
| Factory | **none** | – |

What is missing is *interaction*: status cards never reward combining two statuses, economy cards never
turn Scrap into power except through the shop, and nothing reaches the Factory.

## 2. Proposal: twelve cards in three groups

All use existing hooks (`WeaponModifierTarget`, `CardEffectTarget`, `RunCombatEffects`) except where marked **new**.

**Status — combine, do not stack (5)**

| Card | Rarity | Effect |
| --- | --- | --- |
| *Thermal Shock* | Rare | hitting a Frozen enemy with Burn deals +60 % and ends the Freeze (**new**: status pair rule) |
| *Brittle Frost* (Freeze) | Common | 12 % chance per hit to Freeze; frozen enemies take +15 % crit damage (uses the existing FrozenCritMultiplier) |
| *Plague Conductor* | Rare | Shock arcs carry Poison to every enemy they jump to |
| *Haemorrhage* | Rare | Bleed ticks twice as fast on enemies that also burn |
| *Cascade Failure* | Legendary | an enemy dying with 3+ statuses explodes, applying each of them around it |

**Economy — Scrap becomes power (4)**

| Card | Rarity | Effect |
| --- | --- | --- |
| *War Chest* | Rare | +1 % weapon damage per 100 unspent Scrap (max +15 %), read at wave start |
| *Salvage Rights* | Common | elites drop a Scrap cache (+25) |
| *Reinvestment* | Rare | 20 % of Scrap spent on towers is refunded at the end of the wave |
| *Market Insider* | Common | the shop shows one extra offer (**new**: offer count hook in `ShopService`) |

**Factory — the cards that install chains (3)**

*Reclaimer Rig*, *Pressure Manifold*, *Precision Assay*, one per new chain. Defined in
`FACTORY_CHAINS_2026-12-07.md`; each is Rare, non-stackable, tagged Resource plus its synergy tag, and
its face shows "Installs: … Line".

## 3. How they fit

- Tags drive the offer weights (`CardOfferData._tagAffinity`), so a run that has taken two Poison cards
  sees *Plague Conductor* more often, with no new weighting code.
- Every card gets an effect line through `CardEffectDescriber.DescribeLines`; new hooks need a describer
  case and a German string in the C# default.
- Class leaning: Catalyst gets the status pair cards in its leaning list, Salvager the economy cards.

## 4. Decisions

| # | Question | Recommendation |
| --- | --- | --- |
| C1 | All twelve at once? | **No:** the five status cards first (biggest gap: no Freeze card, no combos), then economy, then Factory with its chains |
| C2 | *War Chest* reads Scrap continuously or at wave start? | **Wave start** - no per-frame recalculation, and it explains itself in the wave's first second |
| C3 | Status pair rules as data or code? | **Code** in `RunCombatEffects` for the two pairs; data only if a third pair appears |

## 5. Test

Edit Mode test per new rule (pair bonus, explosion spread, War Chest cap). Autopilot `cards` already logs
per-wave effects; extend its card list with the new ids (`cardsN`, NEW_CARD_MECHANICS pattern).

## 6. Build order

1. *Brittle Frost*, *Thermal Shock*, *Plague Conductor*, *Haemorrhage*, *Cascade Failure* + tests.
2. Economy four. 3. Factory three together with `FACTORY_CHAINS` step 2.
