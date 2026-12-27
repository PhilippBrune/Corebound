# Towers and Core

Current as of 0.4.4 (2026-12-26).

## What it is for

The Core is what the run defends: when it falls, the run is lost. Towers are bought with Scrap between waves and help the player, but do not replace them. Both compete with weapons and cards for the same Scrap ([Economy.md](Economy.md)).

## Rules: towers

### Types

Values from `Tower_*.asset`, before cards, upgrades, skills and traits. DPS is against one target.

| Tower (DE) | Cost | Range | Interval | Damage | DPS | Behaviour |
| --- | --- | --- | --- | --- | --- | --- |
| Ballista (Ballistenturm) | 14 | 4 | 1.05 s | 4.7 | 4.5 | One target. Full damage to bosses |
| Sentinel (Wachturm) | 16 | 3.6 | 0.6 s | 2 | 3.3 | Pierces, hits up to 3 |
| Support (Stützturm) | 18 | 3.6 | 1.2 s | 0.36 | 0.3 | Applies the statuses of the players' weapons; hits up to 2. Needs `unlock_tower_support` |
| Mortar (Mörserturm) | 20 | 4 | 2 s | 5 | 2.5 | Bursts in radius 1.4, 60 % damage around the target |

All but the Ballista deal 35 % to bosses. 

**Support Tower.** Each hit applies every status a weapon of any player on this PC has at that moment (Burn, Freeze, Poison, Bleed, Shock), Freeze when they have none. Cards that give a weapon a status count. It aims first at enemies that do not have all of them. Status relics work on it, weapon upgrades do not. Online it knows the host's weapons only.

### Building and upgrading

- Towers stand only on pads. How many pads a stage has, and where, is in [Waves_and_Arena.md](Waves_and_Arena.md). The Engineer has one extra pad (not online, and without effect on Stage 5).
- Build and upgrade with Interact within 1.4 of a pad, in the intermission only, with no shop, card or weapon panel open. The nearest pad is selected on its own.
- An empty pad opens the build browser with every unlocked tower, its price and its real numbers. A built one opens the upgrade card with the values before and after.
- The upgrade card sits beside its tower. Where it would cover the HUD it shrinks to name, level, price and key.
- Towers and their levels move on to the next stage's pads.
- Towers cannot be sold, moved or refunded, and nothing can damage them.

### Levels

A tower has seven levels: as built plus six upgrades. The top level reads MAX in gold.

| Upgrade | Ballista | Sentinel | Support | Mortar |
| --- | --- | --- | --- | --- |
| 1 | 17 | 19 | 40 | 24 |
| 2 | 31 | 35 | 72 | 44 |
| 3 | 91 | 104 | 117 | 130 |
| 4 | 140 | 160 | 180 | 200 |
| 5 | 210 | 240 | 270 | 300 |
| 6 | 308 | 352 | 396 | 440 |

Each upgrade multiplies on top of the ones before (`TowerLevel_*.asset`). From the third on, all towers share the same factors: range x1.16 / 1.18 / 1.2 / 1.22, interval x0.9 / 0.89 / 0.88 / 0.87, damage x1.42 / 1.48 / 1.54 / 1.6.

| At MAX | Range | Interval | Damage | DPS |
| --- | --- | --- | --- | --- |
| Ballista | 10.3 | 0.50 s | 35.6 | 72 |
| Sentinel | 8.9 | 0.27 s | 14.3 | 53 |
| Support | 9.2 | 0.62 s | 3.3 | 5 |
| Mortar | 9.3 | 1.01 s | 45.8 | 45 |

### What changes the numbers

- **Damage:** card bonuses, the tower's permanent upgrade and the skill tree add up in one pool. The level is a separate factor.
- **Price:** permanent Build Discount (build only), cards, Heat 4 (+15 %), Forward Foundations (first tower of a stage at half price), then the pad's trait. The price shown is the price charged.
- **Pad traits** (`TowerSlotTraitRules`), rolled per run and stage; about two thirds of pads have none:

| Trait (DE) | Effect | Chance |
| --- | --- | --- |
| Elevated (Erhöht) | +25 % range | 13 % |
| Overclocked (Übertaktet) | +10 % fire rate | 11 % |
| Cramped (Beengt) | -15 % build cost | 10 % |

- Stage features and Containment Breach also change towers, see [Waves_and_Arena.md](Waves_and_Arena.md).

### Targets and switching off

- A tower shoots the nearest enemy in range. The head turns with the target; the shot always flies straight at it.
- A Saboteur switches a tower off for 4 s, Tower Surge (Stage 2 boss) every tower in its ring for 4 s. The tower flickers blue. After Tower Surge, Interact within 1.8 restarts it at once.

### What the map shows

- Always: a level pill under each tower.
- In the intermission: the trait badge on the pad, and the reach circle of the pad you stand at, faint for now and gold dashed for the next level.

### Co-op

- Local: every player has their own cursor, browser and card and pays from the shared wallet. A pad serves whoever got there first.
- Online: the host owns all towers. A client pays from its own Scrap, asks the host, and gets the Scrap back if the pad is taken.

## Rules: Core

### Health and damage

- 36 health (`CombatTarget_Core.asset`). The Core does not move and cannot be upgraded. "Critical" is 35 % or less.
- It takes enemy bolts and contact in full, times the Endless, Heat and co-op damage factors. Less damage: Core Aegis, the Custodian's tether, Core Flux.
- It can only be hurt in a fight, never between waves or after a boss's death.
- On Heat 3 it starts each stage at 85 % at most.
- Last Bastion (skill) lets it survive one lethal hit per stage.

### Repair

In the intermission, Interact within 2.4 of a damaged Core restores 25 % of its maximum for 14 Scrap. Each further paid repair in the run costs x1.5; skill nodes lower the price. The first repair is free per stage with Field Repair and once per run for the Custodian; free ones do not raise the price. Core Aegis heals a little between waves. The player's own repair works the same way at the same place: 30 % health for 10 Scrap, x1.45 each time. A damaged Core goes first. The counts and used free repairs are in the run save (`RepairState`), written right after a repair.

### Core Guard

Hold Interact within 2.2 of the Core during a fight: the Core takes only 15 % damage. After 5 blocked hits the Guard releases a pulse (radius 4, 2 damage, push 6). The charge stays when the Guard is lowered.

### Rewards for protecting it

- **Intercept:** killing an enemy within 5 of the Core that was heading for it in the last 3 s pays +1 Scrap, by player or tower.
- **Untouched:** a wave without a hit on the Core pays 3 Scrap, 6 from the third in a row. Boss fights do not count.

### Warnings

Numbers in `CoreData_Default.asset`.

- An enemy draws a line to the Core for 1 s when it turns towards it, and again while it is within 4. At most 24 lines at once.
- An arrow at the screen edge shows attacks on a Core out of view.
- The Core glows amber below 60 % and red below 30 %. The screen edge pulses on a hit. The hit sound plays at most every 0.4 s.
- The Core speaks at 50 % and 25 %, once per stage.
- The setting Core Alerts turns off lines, arrow and pulse.

### Interact order

One press does one thing. From first to last (`InteractPriority`): restart a tower, tower pad, barricade, Core repair, player repair, Core Guard.

## Where it lives

- `Assets/Scripts/Gameplay/Towers/TowerService.cs` - pads, building, upgrades, prices. `.Seats.cs` - local co-op. `.Online.cs` - host and clients.
- `TowerRuntimeController.cs` - aim, fire, stats, switched-off state. `TowerSlotTrait.cs` - traits.
- `TowerBuildBrowserPresenter.cs`, `TowerUpgradePanel.cs`, `TowerMapPresenter.cs` - browser, card, circles and badges.
- `Assets/ScriptableObjects/Gameplay/Towers/` - towers, levels, `TowerCatalog_Default`.
- `Assets/Scripts/Gameplay/Combat/CoreController.cs` - the Core and its events. `CoreGuardController.cs`, `CoreRepairService.cs`, `PlayerRepairService.cs`, `CoreShockwave.cs`.
- `Assets/Scripts/Gameplay/Waves/CoreDefenseDirector.cs` - intercepts and untouched waves.
- `Assets/Scripts/UI/Gameplay/CoreThreatPresenter.cs` - warnings. `Assets/Scripts/Input/InteractRouter.cs` - who gets the press.
- Repair prices and ranges are set on the components in `SampleScene.unity`.
- Tests: `TowerDataTests`, `TowerSeatTests`, `TowerUpgradeSaveTests`, `TowerAndWeaponMenuTests`, `CoreShelterTests`, `DamagePoolTests`.

## Decisions

- 2026-09-21: The Core can be repaired, not upgraded. Repair competes for Scrap without becoming a power sink.
- 2026-09-22: Towers are built between waves only, and have seven levels. Fights stay about fighting.
- 2026-09-22: Forward Foundations is half price, not free; a free tower was too strong.
- 2026-10-08: Core protection with threat lines, Guard pulse, intercepts and untouched waves. Defending has to feel active.
- 2026-10-25: Reach circles, level pills and trait badges on the map. The trait Shielded became Overclocked, because nothing attacks towers.
- 2026-11-17: All tower damage bonuses add up in one pool.
- 2026-12-09: Every local co-op player builds with a menu of their own, from the shared wallet.
- 2026-12-14: Against bosses the Ballista deals full damage, other towers 35 %.
- 2026-12-15: Towers cannot be sold. Selling would be a design change of its own.
- 2026-12-17: Tower ranges cut by 20 %.
- 2026-12-26: The Support Tower spreads weapon statuses. A boost for towers in its range was rejected: it must do something useful alone.
- 2026-12-26: The compact upgrade card replaces the full one where it would lie over the HUD.

## Limits and traps

- `IsBuildableWaveState` still allows Combat, and comments say towers can be built in a fight. `CanHandleInteract` is the check that limits it to the intermission.
- Look up a built tower by `BuiltIndex`, not by pad index. The two differ after a stage change, and upgrades were lost that way once.
- Resolve a price once and pass it on. Resolving twice applies discounts twice.
- A press that built a tower must not raise the Guard as well: check `InteractRouter.HoldConsumed`.
- Interact restarts only towers switched off by the boss. A Saboteur's outage runs its 4 s, for online clients too.
- The untouched streak is not saved. Continue starts it at zero.
- `TowerLevel_*_03` is missing for three towers and `TowerLevel_Support_01` too. That is only naming; each tower lists its six levels itself.
- Tower base and head art are optional parts (`_base.png`, `_head.png`); without them a plain plate and the whole sprite are used.
