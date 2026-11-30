# What Scrap buys in Endless, 2026-11-22

**Owner request (playtest 2026-11-22):** *"Entwickel Vorschläge, was ich mit Scrap im Endless-Modus
noch machen kann."* Asked back the same day: proposals first, built after the owner's go.

**Status:** **built 2026-11-23** (owner: every recommendation - E1 proposals 1, 2 and 3, E2-E5).
Section 7 says what landed.

Evidence: `EndlessRules` (relic fallback: Scrap and XP once the relics run out), `ShopService`,
`TowerService` (seven tower levels), `ResourceWalletService`, the Endless measurement of 2026-11-18
(relics gone in round 2, Scrap piling up from round 3), the new card Hoarder's Edge.

---

## 1 · What is there

In Endless the build fills up: by round 3 every relic is taken, towers reach their top level, the
weapon slots hold their final copies. Scrap keeps coming (waves, the relic fallback of 60 per stage
index) and has nowhere to go. A resource with nothing to buy stops mattering - the same problem the
status effects have with damage.

## 2 · Proposals

1. **Round market.** Between rounds (after Stage 5's boss, before Stage 1 again) a market with three
   offers that grow in price each round: *Reforge* a relic (swap it for another), *Overclock* a tower
   past its top level (+10 % damage per step), *Temper* a weapon copy past Legendary (+8 % damage per
   step). A sink that grows with the round, so Scrap stays scarce.
2. **Fortify the Core.** Core maximum health +5 % for 150 Scrap, the price +50 % per purchase. Endless
   ends when the Core falls as often as when the player does; this gives the Scrap a defensive use.
3. **Bank it as XP.** When the run ends, unspent Scrap turns into XP at 4 Scrap = 1 XP. Nothing is
   wasted, and holding Scrap for Hoarder's Edge stays a real choice.
4. **Barricade work.** Barricades (TOWERS_AND_MAP) get a second step in Endless: spikes that deal
   damage to what walks past (80 Scrap per barricade, once).
5. **Hire a sentry.** A Sentry Drone (the card's drone) for 200 Scrap, up to three - a way to turn
   Scrap into damage once the slots are full.

## 3 · Mockup

![The round market between round 3 and 4](img/endless_scrap.jpg)

*Between rounds:* three offers with their prices, the Core's health with the Fortify button, and
"unspent Scrap becomes XP when the run ends" under them.

## 4 · Decisions

| # | Question | Recommendation |
| --- | --- | --- |
| E1 | Which of the five | **1, 2 and 3.** The market is the sink, Fortify the defensive choice, the XP bank makes leftover Scrap count. 4 waits for barricades in play; 5 overlaps the drone card. |
| E2 | Market prices | Reforge 120, Overclock 160, Temper 200 Scrap in round 2, +40 % per round (round 3: 168 / 224 / 280). |
| E3 | Fortify | +5 % Core maximum health, 150 Scrap, +50 % per purchase, no cap. |
| E4 | XP bank rate | 4 Scrap = 1 XP, after the round XP factor. |
| E5 | Normal runs | Endless only. |

## 5 · How it would be built

1. **Market:** a fourth shop kind in `ShopService` with Endless-only offers (`ShopOfferType` gets
   Reforge, Overclock, Temper - appended), opened by `WaveManager` when an Endless round loops; the
   shop screen draws it as it draws today's offers.
2. **Overclock / Temper:** a level and tier past the top in `TowerRuntimeController` and
   `WeaponTierRules`, Endless only, saved in the run.
3. **Fortify:** a Core maximum-health multiplier in `RunSaveData` (appended), applied at stage start.
4. **XP bank:** at the Endless run's end `MetaRewardLedger` converts the wallet; the summary shows it
   as an earning chip.
5. **Autopilot:** `endless boss 1` logs Scrap earned, spent and banked per round.

## 6 · Open

- Prices are measured with the autopilot in rounds 2-10 before they are fixed.

## 7 · As built (2026-11-23)

- **Market:** `EndlessMarketPresenter` opens when a round loops (after Stage 5's boss, as Stage 1
  begins), freezes time and takes the input; Up / Down, Confirm, Cancel, or the mouse. Four rows and
  Continue, the wallet at the top, the XP-bank rule at the foot.
  - **Reforge** swaps a held relic for one not held; once every relic is held (the usual state by
    round 2) it forges one that has not evolved into its evolved form instead.
  - **Overclock** goes to the tower at its top level with the fewest steps (+10 % damage a step).
  - **Temper** goes to the Legendary weapon copy with the fewest steps (+8 % damage a step); a copy
    that is sold, replaced or merged down loses it.
  - Each of the three once per visit; **Fortify** (+5 % Core maximum health) as often as the Scrap
    lasts, +50 % a purchase.
- **Rules:** `EndlessMarket` - prices (E2), steps kept in the run save by the target's identity, the
  damage and health multipliers read by towers, weapons and the Core. Outside Endless all of it is x1.
- **XP bank:** when an Endless run ends, the Scrap left becomes XP at 4 : 1, not multiplied by the
  round's XP factor; the summary shows "Scrap banked: +N XP".
- **Autopilot:** in an `endless` run the market is photographed (`endless_market_roundN`), bought out
  (Fortify last, as often as it can) and closed; a `MARKET` line logs the Scrap before and after.
- **Tests:** `EndlessRulesTests` (prices by round, Fortify, the bank, Temper keyed to its copy).
- **Seen:** `endless boss 1` (2026-11-23) - round 2's market bought Reforge, Temper and Fortify
  (588 -> 118 Scrap); the run banked 306 Scrap as 76 XP.

**Deviation:** a list panel instead of the shop's card faces - the offers have targets (a relic, a
tower, a weapon copy), not cards.
