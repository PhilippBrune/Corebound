# Weapons

Current as of 0.4.4 (2026-12-26).

## What it is for

The player carries up to six weapons at once, all firing on one trigger. The build question is which weapons fill the slots:
several copies of one for its set bonus, or six different ones for Arsenal. How a hit is resolved, crits and statuses are in
[Combat.md](Combat.md); prices and Scrap in [Economy.md](Economy.md).

## Rules

### The thirteen weapons

Assets: `Assets/ScriptableObjects/Gameplay/Weapons/` (`Weapon_*`, `WeaponAttackPattern_*`, `WeaponPresentation_*`),
damage in `Gameplay/Combat/DamageProfile_*`. `WeaponCatalog_Default` lists all of them. DPS is one Common copy, reload included, no
bonuses, no splash, no status ticks.

| Weapon | Rarity, base price | Damage | Interval | Shots, spread | Magazine, reload | Reach | Pierce | DPS | Licence |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Rapid | Common 12 | 1.8 | 0.16 s | 1 | 24, 1.2 s | 10 m | 0 | 8.6 | none |
| Twin SMG | Common 15 | 0.585 | 0.11 s | 2, parallel | 48, 2.0 s | 9 m | 0 | 7.7 | none |
| Spread | Common 16 | 1.26 | 0.42 s | 3, 24° | 8, 1.4 s | 8.6 m | 0 | 6.4 | 20 Alloy |
| Scorcher | Common 16 | 0.45 | 0.09 s | 2, parallel | 36, 1.6 s | 2.7 m | 1 | 6.7 | none |
| Beam | Common 18 | 2.7 | 0.36 s | 1 | 12, 1.3 s | 8.1 m | 2 | 5.8 | none |
| Cryo Lance | Rare 18 | 2.52 | 0.48 s | 1 | 10, 1.4 s | 9 m | 1 | 4.1 | none |
| Arc Caster | Rare 20 | 1.8 | 0.5 s | 1 | 10, 1.4 s | 7 m | 0 | 2.8 | 40 Alloy |
| Shredder | Rare 20 | 0.6 | 0.22 s | 3, 10° | 24, 1.6 s | 4.9 m | 0 | 6.3 | 40 Alloy |
| Nova Pulse | Rare 20 | 1.17 | 0.75 s | 8, full ring | 6, 1.5 s | 3.5 m | 0 | 9.4 if all hit | 35 Alloy |
| Scatter Launcher | Rare 22 | 3.06 | 0.85 s | 1 | 4, 1.7 s | 6.8 m | 0 | 2.4 + splash | 40 Alloy |
| Glaive | Epic 24 | 3 | 0.9 s | 1 | 4, 1.6 s | turns at 7.5 m | all | 2.3 per leg | 55 Alloy, needs Arc Caster |
| Mine Layer | Epic 24 | 10 | 2.2 s | 1 mine | 6, 2.5 s | thrown 4 m | none | 3.8 | 55 Alloy, needs Shredder |
| Railgun | Epic 26 | 8.1 | 1.05 s | 1 | 3, 1.9 s | 12 m | 4 | 4.8 | 45 Alloy |

What makes them special:

- **Scorcher** burns and **Cryo Lance** freezes on every hit. **Shredder** has a 35 % Bleed chance. **Arc Caster** shocks on every hit,
  and 35 % of its hits arc to 3 enemies instead of 2. These four are the **status weapons** (`WeaponData.IsStatusWeapon`):
  they never crit and never burst on a miss.
- **Scatter Launcher** shells burst on hit or at the end of their flight: 75 % damage within 1.1 m. The struck enemy is not hit twice.
- **Glaive** flies out for half its lifetime and returns to its thrower. It hits each enemy once per leg, and a wall sends it back.
  Catching it early gives nothing. It hits at its drawn size (0.35).
- **Railgun** has +15 % crit chance of its own.

### Mines

Numbers in `ProjectileData` of the Mine Layer; rules in `CombatProjectile` and `ProjectileFlightRules.LandingPoint`.

- A mine is thrown up to 4 m along the aim in a 0.45 s arc and touches nothing in the air. It lands on the farthest free floor point on that line, or
  at the thrower's feet when there is none.
- It arms 0.4 s after landing and lies for 16 s. It bursts for its full damage within 1.6 m when an enemy touches it, when its time ends or when the cap pushes it out.
- **Cap: 6 lying mines per Mine Layer copy held** (six copies: 36). One more bursts the oldest.
- Extra mines in a volley land 18° apart. Lying mines do not count toward the projectile budget.
- Stage change and run end remove them without a burst.
- **Charges** are four cards: Toxic (Poison), Cryo (Freeze), Incendiary (Burn) and Shrapnel (Bleed). Each copy gives mines a 50 % chance for
  its status, so two copies are certain. Different charges combine. They are offered only with a Mine Layer in
  a slot, and no longer once at 100 %. The mine's tint shows what it carries.

### Volleys

`WeaponPatternResolver`:

- One shot flies on the aim line. Two fly parallel, 0.25 m apart.
- Odd counts fan with the middle shot on the line. Even counts from four up are such a fan plus one parallel shot.
- Extra shots on a weapon without spread open 9° each.
- A full ring has at least six shots.
- At most 60 live player shots (68 with Arsenal); a shot beyond that is not fired (`PlayerCombatData`).

### Magazine and reload

A volley costs one round. An empty magazine reloads by itself, and a partial one starts reloading 0.9 s after the trigger is
released. A new weapon arrives loaded. Each copy has its own magazine and cooldown; copies of the same weapon are staggered across the interval.

### Slots

Up to six slots (`RunProgressionSnapshot`): 1 from the start, +1 once any stage was ever cleared, +1 each from the skill nodes Armory and
Full Arsenal in every class tree, +1 each from two Alloy unlocks (60 and 120).

### Rarity tiers

Each copy has its own tier (`WeaponTierRules`). All tiers count toward the same set.

| Tier | Damage | Interval |
| --- | --- | --- |
| Common | x1 | x1 |
| Rare | x1.2 | x0.95 |
| Epic | x1.45 | x0.9 |
| Legendary | x1.75 | x0.85 |

- **Upgrading a copy** costs base price x 2 x 1.8 per tier already gained (Rapid 24, 43, 78 Scrap).
- **Selling** pays half of the price and upgrades put in, rounded down. The last weapon cannot be sold.
- **Reward rolls** (`CardService.WeaponRarityForRoll`): 62 % Common, 26 % Rare, 10 % Epic, 2 % Legendary. In Stage 1 the Legendary share is 0
  after the first wave and rises to 2 % over the stage; Common takes the difference.
- **Shop weapons** come at the rarity of their card and are never Legendary.

### Set bonuses

Data on each `Weapon_*` asset (`WeaponSetBonusData`). Only the tier for the current count applies, and the table shows its full effect.

| Weapon | 2 copies | 3 | 4 | 5 | 6 |
| --- | --- | --- | --- | --- | --- |
| Rapid | interval x0.91 | pierce 1 | x0.83, pierce 1 | + every 6th volley crits | interval x0.5, pierce 1, 6th crits |
| Spread | +1 shot | +1, spread x0.85 | +2, x0.85 | + misses explode | +2, full ring, misses explode |
| Twin SMG | +15 % damage | magazine +8 | +30 %, +8 | + reload x0.7 | + interval x0.85, +10 % crit |
| Beam | +15 % damage | pierce +1 | +30 %, pierce +1 | + slows on hit | + damage +25 % per second of held fire |
| Scorcher | +15 % damage | shot speed x1.2 | +30 %, x1.2 | + pierce 1 | + full ring |
| Cryo Lance | +15 % damage | pierce +1 | +30 %, pierce +1 | + interval x0.85 | + every 4th volley double damage |
| Arc Caster | +15 % damage | interval x0.85 | +30 %, x0.85 | + arc damage x1.1 | + marks targets |
| Shredder | +15 % damage | +1 shot | +30 %, +1 | + 15 % Bleed chance | + pierce 1 |
| Nova Pulse | +15 % damage | +4 shots | +30 %, +4 | + shot speed x1.3 | + misses explode |
| Scatter Launcher | +15 % damage | +1 shot | +30 %, +1 | + reload x0.75 | +30 %, +2 shots, reload x0.75, magazine +2 |
| Glaive | +15 % damage | magazine +1 | +30 %, +1 | + 1 blade | + every 3rd volley crits |
| Mine Layer | +15 % damage | magazine +1 | +30 %, +1 | + crit damage x1.25 | + freezes on hit |
| Railgun | +15 % damage | magazine +1 | +30 %, +1 | + crit damage x1.25 | + every 3rd volley crits |

**Arsenal:** six different weapons give +12 % damage and 8 more live shots.

The Vanguard counts one copy more for a set from two copies on, and with Full Kit from the first copy of the largest stack. The panel shows
this as "x2 (+1)". See [Classes.md](Classes.md).

### Weapon modifier cards

`WeaponModifierData` holds a target, a value and an optional `_requiredWeaponId`; `WeaponModifierState` adds them up per slot.
Damage goes into the damage pool. Interval, speed, crit damage, spread, reload and arc damage multiply. The rest adds.

- Without a required weapon a modifier works on every slot.
- Of several "every Nth" effects the smallest N counts.
- **Ring Discharge:** every 6th volley is a full ring; each further copy makes it one volley earlier, down to every 3rd.
- **Heat Sink:** +6 % damage per second of held fire, capped at 8 s. The Beam's set ramp has no cap. Both end when the trigger is released.
- **Fused Rounds** ("misses explode"): a shot that hit nothing bursts for 75 % within 1.1 m. Not on status weapons; the panel says so.
- The other cards and their values are in [Cards_and_Relics.md](Cards_and_Relics.md).

### Permanent upgrades

Bought per weapon with Alloy, for every copy of it (`UpgradeCatalog_Default.asset`). Rank n costs base x n. There is no refund.

| Track | Per rank | Ranks | Base cost |
| --- | --- | --- | --- |
| Damage | +6 % | 10 | 3 |
| Fire Speed | interval -8 % | 5 | 11 |
| Magazine | +1 round | 8 | 3 |
| Reload Speed | -5 % | 8 | 3 |
| Accuracy (weapons with spread only) | -5 % | 6 | 3 |
| Critical Chance, not on status weapons | +1.5 points | 10 | 3 |
| Critical Damage, not on status weapons | +8 % | 10 | 3 |
| Status Power, status weapons only | +8 % | 10 | 3 |
| Status Duration, status weapons only | +0.25 s | 10 | 3 |

Fire Speed is shown as the real gain in fire rate (+9, 19, 32, 47, 67 %). The snapshot is taken at the run's start. More in
[Progression.md](Progression.md).

### Start weapon

`StartWeaponOptions`: Rapid is always there. A weapon with a licence can be chosen once the licence is bought. One without a licence can be chosen
once it was held in a run; the tutorial and Endless do not count. A licence also lets the weapon's cards and shop offers appear.

### Getting and placing weapons

- Weapons come from wave rewards, boss rewards (one weapon is always offered) and the shop.
- A weapon that is already in a slot is offered 1.5 times as often (`CardService.OwnedWeaponOfferFactor`).
- A new weapon goes into the first free slot. With no free slot it waits, and the loadout panel opens.
- **Replace** sells the old copy for its value. **Decline** is always possible and gives back what was paid.
- After a boss the next stage waits until the weapon is placed or declined.

### Loadout panel

`WeaponLoadoutPanelPresenter`, `WeaponMenuView`. Opens with Select or I during the Intermission, not while the player's shop is open, the game is paused
or the player is down.

- Left and right pick the slot, up and down the action: Upgrade, Sell (asks once more), Move left, Move right, Close. With a waiting weapon:
  Place or Replace, and Decline. Cancel jumps to Decline.
- It shows DPS now and at the next tier, rank, stats, the status line and the progress of the set and Arsenal.
- For a waiting weapon it compares both, with the sale price and the set bonuses gained and lost.
- The numbers come from the same functions the shot uses. DPS leaves out crits, the ramp and arena buffs.
- Status weapons show status power and duration in place of crit.
- In local co-op every seat has its own panel, all paying from the shared Scrap. Only P1 can use the mouse.

### Look and sound

- Each weapon has its own icon, colours, muzzle flash, fire and crit sound (`WeaponPresentationData`).
- A crit's sound replaces the shot's. Each weapon has a shortest gap between fire sounds (0.085 to 0.3 s).
- The held weapons circle the player as small icons that glow with their set tier (`WeaponOrbitView`). This is only visual.
- The sounds are synthesized by `Tools/synth_sfx.py` (`Assets/Audio/SFX/sfx_weapon_*`).

## Where it lives

| What | Where |
| --- | --- |
| Weapon, pattern and set data | `Assets/Scripts/Gameplay/Weapons/`, `Assets/ScriptableObjects/Gameplay/Weapons/` |
| Tiers and set lookup | `WeaponSetBonusData.cs` |
| Modifiers per slot | `WeaponModifierState.cs` |
| Shot directions | `WeaponPatternResolver.cs` |
| Displayed stats | `WeaponStatSheet.cs` |
| Loadout, firing, grants | `Gameplay/Combat/PlayerCombatController.cs` |
| Shop and reward cards | `Card_Weapon_*`, `ShopOffer_Weapon_*` |
| HUD row | `UI/Gameplay/WeaponHudPresenter.cs` |
| Save | `RunSaveData.EquippedWeaponIds`, `Tiers`, `Prices` |
| Tests | `NewWeaponRuleTests`, `MineRuleTests`, `WeaponModifierCardTests`, `WeaponOfferOddsTests`, `TowerAndWeaponMenuTests`, `ReplaceSetAndShieldTextTests`, `CoopLoadoutPanelTests`, `CoopStartWeaponTests` |

## Decisions

- Up to six weapons fire together; there is no weapon switching (2026-09-21).
- Every copy is upgraded on its own, all rarities count to one set, empty slots give no bonus (2026-09-22).
- Licences widen the pool and never raise a base value (2026-09-22). New profiles start with one weapon; holding one unlocks it (2026-09-25).
- Permanent upgrades are never refunded (2026-09-22).
- Selling asks once more; upgrade prices grow geometrically (2026-11-22).
- Fire Speed has few, large steps, because small ones were invisible on fast weapons (2026-12-22).
- Two shots fly parallel, because a two-shot fan missed the aimed enemy (2026-12-22).
- No Legendary weapon after the first wave; the chance rises over Stage 1 (2026-12-22).
- Held weapons are offered x1.5 as often (2026-12-22) and may return at once on a shop reroll (2026-12-26).
- Status weapons do not burst on a miss (2026-12-22).
- Arc Caster and Shredder are Rare, Glaive and Mine Layer Epic; an early catch gives nothing (2026-12-09).
- Mines are thrown 4 m and the cap grows by 6 per copy; the four charges are cards (2026-12-26).
- No muzzle shape per weapon, the synthesized sounds stay, no pulse on Legendary slots, no friends' tiers on name plates (2026-12-07).

## Limits and traps

- A ring volley of mines larger than the cap bursts its own first mines.
- `ArsenalProjectileBudgetHeadroom` is an unused constant with value 1. The real value 8 is in `PlayerCombatData`.
- A filled slot is never locked when a run is loaded, even if the profile has fewer slots.
- Enum values of modifier targets and upgrade stats are stored by number: only append.
- A profile's old crit ranks on the four status weapons were moved to the status tracks once (`_upgradeTrackVersion`).
- Whether the weapon sounds are pleasant is unknown to agents; only the owner can judge them.
- The Glaive and the mines were tuned only in god-mode test runs (balance `(unverified)`).
