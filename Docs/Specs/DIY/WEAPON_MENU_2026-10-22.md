# The weapon menu — what each weapon does, in numbers, 2026-10-22

**Owner request:** *"Erstelle Mockups für das Waffenmenü und die Stats, die in dem Menü stehen."*

**Status:** proposal — nothing built. Decide P1–P5 at the end; the recommendation is marked.

Evidence: autopilot frames of 2026-10-22 (`stage1_loadout_panel`, `stage2_loadout_panel`, Profile 2,
1920 × 1080), `WeaponLoadoutPanelPresenter`, `WeaponData` and the nine `Weapon_*.asset`,
`WeaponAttackPatternData`, `DamageProfileData`, `ProjectileData`, `WeaponTierRules`,
`WeaponSetBonusResolver`, `Docs/Specs/WeaponLoadout.md`.

---

## 1 · What the menu is

Opened with *Loadout* (I / Select) in an intermission, and by itself when a weapon arrives with every
slot full. Controller-first: Left/Right picks a slot, Up/Down an action, Confirm runs it.

| Part | Today |
| --- | --- |
| Slots | six flat boxes, name and tier as words ("Cryo Lance / Rare"); the selected one filled brown |
| Detail | name · tier, the weapon's one-sentence summary |
| Set bonus | one line per equipped weapon: "Scorcher x1: no Set Bonus yet (1/2 toward Paired)" |
| Budget | "Projectiles in flight: 0 / 60" |
| Actions | "Upgrade to Rare (11 Scrap)", "Sell for 8 Scrap", "Move left/right", "Close"; with a pending weapon "Replace …" / "Place here" / "Decline (refund N)" |
| Footer | "Left/Right: slot  Up/Down: action  Confirm: do it  Cancel: close" |

![Today: Stage 2, intermission, four weapons](img/weapon_menu_today.jpg)

---

## 2 · Where it stands

| What exists | What the player gets from it |
| --- | --- |
| **No combat numbers at all.** The weapons carry damage, fire interval, projectiles per shot, magazine, reload, pierce, reach and a status effect in their data; the menu shows none of them | Whether the Railgun beats the Scorcher, or what "Rare" adds, is a feeling. The only way to compare is to fight with it |
| **"Upgrade to Rare (11 Scrap)"** does not say what the upgrade does (Rare: ×1.2 damage, ×0.95 fire interval; Epic ×1.45 / ×0.9; Legendary ×1.75 / ×0.85) | A Scrap decision with the result hidden |
| Slots are **text boxes** — no weapon icon, no tier colour | The HUD strip shows the icons and (since 2026-10-21) tier frames; the cards show tier colours; the menu that manages those copies shows neither |
| Set bonuses: **one line per weapon**, mostly "no Set Bonus yet", and the next tier's **name** without its effect ("toward Paired") | Four lines of "nothing" and no reason to want Paired |
| **"Projectiles in flight: 0 / 60"** | In an intermission nothing is in flight; it is always 0. A tuning number, not a decision |
| Replace with every slot full: **the new weapon's name and the slot's name**, nothing to compare | The one decision in the menu that costs a weapon is made blind |
| Actions are a **text list**; "Sell - your last weapon cannot be sold" wraps into the next row | Prices as words; the card screens use a Scrap chip |
| The footer is **words**, not glyphs | The reward, shop, Progression screen and intermission bar use glyphs since 2026-10-20/21 |
| The notification strip and the wave banner **draw over the panel** ("Core untouched · +3 Scrap" across the title row) | Two layers fighting for the top of the panel |

**The diagnosis:** the menu manages six weapons without saying what any of them does. Every number
the player would compare already exists in the weapon data; the menu only needs to show it, and to
show what an upgrade, a sale and a replacement change.

---

## 3 · Mockups

Drawn over the Stage 2 frame above. Numbers are the weapon data × the tier multipliers, without
permanent upgrades (the built menu would show the effective values — section 4, 3).

**The loadout, Cryo Lance selected** — ① slots with icon, tier frame and copies, ② the stats,
③ the upgrade with its price and result, ④ the set bonus as progress, ⑤ glyph footer.

![Weapon menu, proposed](img/weapon_menu_proposal.jpg)

**A new weapon with every slot full** — ① the copy in the selected slot and ② the offered weapon side
by side, better / worse per stat, ③ what replacing changes (sale, set bonus, Arsenal).

![Replace, proposed](img/weapon_menu_replace.jpg)

---

## 4 · Suggestions

### A — The slots

1. **Icon, tier frame and copies on every slot** (①): the HUD strip's icon (`weapon_icon_sheet.png`)
   at 82 px, the frame in the tier colour (`CardRarityPalette`), the tier word under the name,
   "×2" in the corner when the run holds two copies. Empty slots as a dashed "+". The selected slot
   lifts and glows in its tier colour.

### B — The stats (the owner's question: which numbers belong in the menu)

2. **One headline number — damage per second** (②), large, with "at Epic 9.4 (+28 %)" under it in
   green when an upgrade is possible, and its rank among the equipped weapons ("4th of your 4 — it
   freezes"). DPS = damage per hit × projectiles per shot ÷ fire interval; it is the number that
   compares a Rapid (2 × 1 every 0.16 s) with a Nova Pulse (1.3 × 8 every 0.75 s).
3. **Six stat rows**, each with the stat icon from the card sheet (Asset 118), the value in the
   weapon's units, and the next tier's value in green where it changes:

   | Row | Source | Example (Cryo Lance, Rare) |
   | --- | --- | --- |
   | Damage per hit | `DamageProfile.BaseDamage` × tier × upgrades × cards | 3.4 → 4.1 |
   | Shots per second | 1 ÷ fire interval (× tier, upgrades, cards) | 2.2 → 2.3 |
   | Magazine | `MagazineSize` (+ upgrades) | 10 |
   | Reload | `ReloadSeconds` (× upgrades) | 1.4 s |
   | Pierces | `PierceCount` (+ cards, set bonus) | 1 enemy |
   | Reach | projectile speed × lifetime, in metres (1 unit = 1 m) | 9.0 m |

   Plus **chips** for what the weapon does beyond numbers: "Freezes on hit", "Burns", "×8 pellets",
   "crit 15 %" when a crit chance applies. The values are **effective** (permanent upgrades, skill
   tree, cards of this run included) — the stat the player fights with, not the data sheet.
4. **The summary sentence stays** under the name (it carries the role: "control, not raw damage").

### C — Actions with prices and results

5. **Upgrade as a card** (③): "Upgrade to Epic", the price as the Scrap chip (green / red with "need
   N more"), the result in one green line ("+21 % damage · 5 % faster · DPS 7.4 → 9.4"). At
   Legendary: "Legendary — the top tier" and no chip.
6. **Sell and Move as rows** with a gold "+9" chip for the sale and ◄ ► for moving; the last weapon's
   Sell row greyed with "your last weapon" instead of a sentence that wraps.

### D — Set bonuses as progress

7. **The selected weapon's set only** (④): "Cryo Lance ×1", the tiers as a list with their *effects*
   ("×2 Paired +15 % damage", "×3 Aligned pierce +1", "×4 Focused …"), reached tiers in gold, and one
   line saying what the next copy would give. The header keeps "Arsenal: 4 of 6 different".
8. **"Projectiles in flight" goes** from the menu. The budget is a tuning limit, not a choice the
   player makes here; `WeaponLoadout.md` names it as menu content, so the spec changes with it.

### E — Replacing

9. **Compare before replacing** (second mockup): the slot's copy and the offered weapon side by
   side, the same rows as 3, a green ▲ / red ▼ per row on the offered side, and a line saying what
   the replacement changes: the sale price, the set bonus counts, Arsenal.

### F — Around the menu

10. **Glyph footer** (⑤) from `CardScreenGlyphs`: "◄ ► Slot · ▲ ▼ Action · ENTER Confirm · ESC Close".
11. **The menu owns the screen while open**: the arena dims, the wave banner, the notification strip
    and the HUD's set chips hold until it closes (they repeat or cover it).

---

## 5 · Decisions

**P1 — Slots**
1. icon + tier frame + copies on each slot (1) — **recommended**
2. tier colour only
3. as now

**P2 — Stats**
1. DPS headline + six stat rows with icons + effect chips, effective values, next tier in green (2–4) — **recommended**
2. DPS headline only
3. stat rows only, no DPS
4. as now

**P3 — Actions**
1. upgrade card with price chip and result, sale chip (5–6) — **recommended**
2. keep the text list, add the result to the upgrade line
3. as now

**P4 — Set bonus and replacing**
1. the selected weapon's set as progress with effects + compare view for replacing; budget line removed (7–9) — **recommended**
2. set progress only
3. as now

**P5 — Frame**
1. glyph footer + the menu owns the screen (10–11) — **recommended**
2. glyph footer only
3. as now

---

## 6 · How it would be built (all recommendations)

1. **Layout in a scene**, like the card screens: the panel's elements authored in `OverlayCanvas`
   (or a new `LoadoutCanvas`) by an Editor tool like `CardScreenLayoutTool`, so positions live in the
   scene; `WeaponLoadoutPanelPresenter` finds them by name. Today it builds everything in code.
2. **Effective stats**: one resolver beside `WeaponTierRules` — `WeaponStatSheet.Resolve(weapon, tier,
   runModifiers)` returning damage, interval, projectiles, magazine, reload, pierce, reach, crit
   chance and effects — built from the same calls the firing code uses
   (`PlayerCombatController`'s weapon runtime), so the menu cannot disagree with the gun. An Edit
   Mode test compares its DPS with a fired volley's.
3. **Next tier**: `Resolve(weapon, tier + 1, …)`; the percentage from the two.
4. **Icons**: `CardStatIconAtlas.Resolve(CardStat.Damage / FireRate / Projectiles / Reload / Pierce)`;
   reach and magazine without an icon until the sheet has one.
5. **Set progress**: `WeaponSetBonusResolver.FindTier` already returns the tier and the next one;
   the list is `WeaponData.SetBonuses` with `RequiredCopies`.
6. **Compare view**: the same stat sheet for `loadout.PendingWeapon` at its tier; ▲ / ▼ by the
   direction each stat is better in (reload and fire interval: lower is better).
7. **Hold the overlays**: `NotificationPresenter` and the wave banner skip while
   `WeaponLoadoutPanelPresenter.IsOpen`, the way the payout feed already hides behind the reward
   and shop.
8. **Verification**: autopilot `loadout 2` and `arsenal 2` (full slots, six different weapons),
   the replace view through a weapon reward with full slots, `small god 1` for 720p, German on
   Profile 2; Edit Mode test for the DPS formula against every `Weapon_*.asset`.

New art: none required (icons exist: weapon sheet and stat sheet). Optional — two stat icons the
sheet lacks (Magazine, Reach), one prompt on request.

Order: 2 (stat resolver + test) first, then 1, 3–6, 9, 7, 10–11.
