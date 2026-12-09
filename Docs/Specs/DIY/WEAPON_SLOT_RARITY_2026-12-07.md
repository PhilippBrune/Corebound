# Rarity colour on the weapon slots — proposal, 2026-12-07

**Roadmap 0.4:** *"Seltenheitsfarbe auf Waffen-Slots"* (REWARD_SHOP_READABILITY §7/§8 "Not built: rarity
colour on the weapon loadout slots (suggestion 1) - it is P4 of the HUD proposal").

**Owner decision 2026-12-07:** S1 and S2 skipped.

Status: **built** (COMBAT_HUD_READABILITY P4). The roadmap card is out of date; close it.
Docs only; nothing changed in 0.3.0.

## 1. Finding (checked in code, 2026-12-07)

- **Combat HUD weapon strip** (`WeaponHudPresenter.ResolveTierColor`): each tile's frame in its copy's
  tier colour through `CardRarityPalette`, *"so a Rare copy is the same blue on its card and in its slot"*.
- **Loadout panel / weapon menu** (`WeaponMenuView`): slot frames and the selected weapon's chip use the
  same palette (lines 176, 469, 670), with a Rare / Epic / Legendary label.
- **Run summary loadout** (`RunOverlayView.Summary.Loadout`): name, tier and tone per slot.

REWARD_SHOP_READABILITY §8's "Not built" line predates P4 and was never updated.

## 2. What could still be added (optional)

| # | Idea | Recommendation |
| --- | --- | --- |
| S1 | A Legendary slot gets a slow glow pulse, not only the colour | **Skip** for now; the strip is read in combat and motion there competes with telegraphs |
| S2 | Online: friends' weapon tiers on their name plates | **Skip** until online leaves "(test)" |

## 3. Doc changes

- REWARD_SHOP_READABILITY §8: "Not built" line → "built as COMBAT_HUD_READABILITY P4".
- Roadmap: tick the card.
