# A Factory readout that stays — proposal, 2026-12-07

**RETIRED 2026-12-26 (0.4.4):** the Factory was removed from the game.

**Roadmap 0.5:** *"Dauerhafte Factory-Anzeige - Quellen und Multiplikatoren sichtbar"* (Backlog §9).

**Owner decisions 2026-12-07 (for 0.3.0):** D1 yes, on the existing row only; D2 per wave; D3 pause and
run end.

Status: **built in 0.3.0** (2026-12-08, slice 17 P4): counter "+N" under the Scrap feed, Factory page as the 5th pause
tab and a run-end page. The tier pips had never shown on the real HUD; they sit under the Scrap feed now. Size unchecked by the owner.

## 1. Where it stands (checked in code, 2026-12-07)

Already there:

- **`FactoryChainIndicatorPresenter`**: a small corner row in combat with one pip per chain tier and the
  live amplifier multiplier (e.g. "×1.4"). Hides when there is no tier and no bonus.
- **`FactoryNoticePresenter`**: a toast through `NotificationPresenter` when a node pays, rate-limited.
- **`FactoryService.DescribeActiveProduction()`**: one text line ("Tier 2 · Support pulse +4 / 8 s …")
  shown in the Intermission bar (`CombatHudPresenter._factoryLine`) and the wave status box.

Missing, and that is what "Quellen sichtbar" means:

- **Where the Scrap came from.** Nothing sums production by source. A player cannot tell whether the
  Factory paid 30 or 300 Scrap this stage, or which node did it.
- **During combat** only the tier pips and the multiplier show; the per-node line lives in the Intermission.

## 2. Proposal

Two additions, no new always-on panel (Vision §19 warns about clutter, the indicator's own comment too):

1. **A Scrap-from-Factory counter on the existing indicator row:** "⚙ 46" (this wave), with the run total
   in its tooltip line. It counts only what `FactoryService` paid out, so it reads as "the Factory made
   this much", next to the tier pips the player already knows.
2. **A Factory page in the pause menu and the run summary**, one row per source node, sorted by amount:

   | Source | Rate | This stage | Run |
   | --- | --- | --- | --- |
   | Support pulse (2 towers, ×1.4) | 4 / 8 s | 112 | 260 |
   | Wave clear | 12–20 | 60 | 140 |
   | Kill trickle | 1 / kill | 38 | 95 |
   | Ballista pulse — *needs tier 2* | – | – | – |

   Dormant nodes stay in the list, greyed, with the reason `FactoryService` already produces ("needs
   tier 2", "needs a Mortar"), which shows the player there is more chain to earn.

The run summary already has a damage page (`RunOverlayView`, `RunDamageLedger`, opened with View / I);
the Factory page is a second page in the same pager.

## 3. What the code needs

- **`RunFactoryLedger`**, a static ledger like `RunDamageLedger`: `Record(nodeId, amount)` from the one
  place `FactoryService` pays out, reset at run start, per stage and per run.
- The indicator reads `RunFactoryLedger.WaveTotal`; the pages read the rows.
- Localisation: node display names need `_displayNameDe` on `ProductionNodeData` (German in the C# default).
- Online: the host pays, so only the host's ledger counts; a client shows the host's number once the
  net state carries it (out of scope for the first cut: clients show "–").

## 4. Decisions

| # | Question | Recommendation |
| --- | --- | --- |
| D1 | Counter on the combat HUD at all? | **Yes, on the existing row only**, never a new panel |
| D2 | Per wave or per stage on the HUD? | **Per wave** - it resets when the player checks it at the wave's end |
| D3 | Pause page, run-end page, or both? | **Both**, same view (one builder, two hosts) |

## 5. Test

Edit Mode test for the ledger (records, resets, sorts). Autopilot: a `SUMMARY` field `factory[...]` per
node, compared with the wallet's Scrap gain, so the numbers are proven to add up.

## 6. Build order

1. Ledger + test. 2. Counter on the indicator row. 3. Pause/run-end page. 4. Chain rows for
`FACTORY_CHAINS` once those exist.
