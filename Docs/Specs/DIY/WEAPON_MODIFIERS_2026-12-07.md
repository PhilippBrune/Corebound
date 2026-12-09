# Weapon modifiers as an asset type — proposal, 2026-12-07

**Roadmap 0.5:** *"Waffen-Modifier als eigener Asset-Typ - statt loser Werte im CardService;
Voraussetzung für mehr Waffenkarten"* (Backlog §5).

**Owner decisions 2026-12-07 (for 0.3.0):** M1 yes, `_weaponIdFilter`; M2 **all five cards**.

Status: **already built** (2026-09). The backlog line is out of date; this proposal corrects it and
names what is actually left. **M1-M2 built in 0.3.0** (2026-12-08, slice 17 P8): M1 was already there
(`_requiredWeaponId`), now tested; five cards, Heat Sink's own ramp stops after 8 s (owner 2026-12-08).

## 1. Finding (checked in code, 2026-12-07)

- `WeaponModifierData` (ScriptableObject) and `WeaponModifierState` exist in
  `Assets/Scripts/Gameplay/Weapons/`. Its own comment: *"Before this existed, modifiers were four loose
  float properties on CardService."*
- `WeaponModifierTarget` has **21 targets**: damage, interval, projectile speed, crit chance and damage,
  extra projectiles, status chance, pierce, every-Nth crit, full ring, explode on expire / impact, slow,
  held-damage ramp, spread angle, magazine, reload, poison, shock, vulnerable, bleed.
- Ten modifier assets in `ScriptableObjects/Gameplay/Weapons/WeaponModifier_*.asset`; read by `CardData`,
  `RelicData`, `WeaponLoadoutRuntime` and `PlayerCombatController`.
- `CardService.WeaponDamageMultiplier` / `WeaponFireIntervalMultiplier` remain as read-only snapshot
  properties of the resolved state, not as the storage.

So the prerequisite "for more weapon cards" is met.

## 2. What is actually left

1. **Targets no card uses yet.** `ProjectileSpeedMultiplier`, `FullRing`, `HeldDamageRamp`,
   `SpreadAngleMultiplier` and `ExplodeOnExpire` are only reached by weapon set bonuses, never by a card.
   Five cards would open them to every weapon:

   | Card | Target | Note |
   | --- | --- | --- |
   | *Rail Accelerator* | ProjectileSpeed ×1.35, +1 pierce | long-range builds |
   | *Ring Discharge* | FullRing on every 6th volley | needs `FullRing` to accept an "every Nth" count (**small new rule**) |
   | *Heat Sink* | HeldDamageRamp +6 %/s, capped | rewards holding fire |
   | *Choke* | SpreadAngle ×0.6 | makes Spread/SMG precise |
   | *Fused Rounds* | ExplodeOnExpire | misses still do something |

2. **Per-weapon scoping.** A modifier applies to every slot today. A card such as "Railgun only:
   +1 pierce" needs a `_weaponIdFilter` on `WeaponModifierData`. Small, and it makes weapon-specific
   card lines possible (the roadmap's "mehr Waffenkarten").

3. **Docs.** Backlog §5 "Noch offen" loses the modifier line; `Weapons.md`'s audit note gets a date.

## 3. Decisions

| # | Question | Recommendation |
| --- | --- | --- |
| M1 | Add `_weaponIdFilter`? | **Yes**, empty = all weapons (today's behaviour) |
| M2 | Which cards first? | *Choke* and *Rail Accelerator* (pure data, no new rule), then the rest |

## 4. Test

Edit Mode: a filtered modifier changes only its weapon's resolved stats (`WeaponModifierState` resolve,
two weapons in the loadout). Autopilot `arsenal` + `grant` shows the per-slot numbers in its loadout line.

## 5. Build order

1. Correct backlog §5 (done with this proposal). 2. `_weaponIdFilter` + test. 3. The five cards.
