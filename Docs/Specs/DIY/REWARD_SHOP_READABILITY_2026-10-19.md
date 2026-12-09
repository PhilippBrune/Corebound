# Reward and Shop — seeing what a card is worth and does, 2026-10-19

**Owner request:** *"Analysiere alle genutzten Arts im Game und mach Vorschläge, wie Reward- und
Shop-Screen besser aussehen und implementiert werden könnten, sodass der Spieler schneller
Wertigkeiten und Effekte der Karten wahrnehmen kann."*

**Status:** **decided and built** — owner 2026-10-20: *"Nehme alle recommended aus 5 · Decisions"*,
so P1-1, P2-1, P3-1, P4-1, P5-1. What was built and where it differs from this plan is in section 8.

---

## 1 · All art in the game

118 images under `Assets/Art/`; **114 are referenced** (by GUID from a scene or asset, or by path —
stage themes, sprite sheets and the StreamingAssets mirror load by path). The four unreferenced ones
are the owner's `be_*` backups and stay.

| Area | Images | What they are |
| --- | --- | --- |
| Cards | 6 | four rarity frames (Assets 07–10), two tag icon sheets (Assets 11, 108) |
| Characters | 35 | 5 classes, 25 stage enemies, 5 bosses |
| Combat | 20 | player muzzle, 3 projectile sheets, 16 VFX (2 of them `be_` backups) |
| Environment | 19 | arena tiles, props and boundaries for five stages |
| Towers | 6 | four towers, slot marker, upgrade ring |
| Resources | 3 | Scrap, Alloy, Skill Point icons |
| UI | 29 | HUD (15, 2 of them `be_`), main menu (6), skill tree (6), tutorial (2) |

**What the Reward and Shop screens are built from:** the four card frames, the reward choice panel
(Asset 34) and the shop offer panel (Asset 41) — two near-identical three-slot panels — the price chip
(Asset 42), the 12 tag icons and the 9 weapon icons (Asset 102). Every one of them is in use; the
problem is not missing art but how little of the card's information the art carries.

---

## 2 · Where the two screens stand

Evidence: `Docs/Steam/screenshots/05_card_reward.jpg` and `09_foundry_exchange.jpg` (neither
presenter has changed since they were taken), the presenters and the card data.

| What exists | What the player gets from it |
| --- | --- |
| Rarity lives in the frame **border** only; all four frames share the same cream card face | At a glance the biggest surface of the card says nothing about its worth |
| Common and Rare are both steel; Rare has *gold* corners, Epic violet gems with gold, **Legendary is blue-violet** | Gold reads as "best" but sits on Rare; Legendary does not look like the top |
| A weapon card's rolled rarity (62/26/10/2 %) is written into the body as "Epic copy" | The rarity is read, not seen |
| Card text is authored prose, 14 px dark brown: "Slightly reduce Weapon fire interval" | The effect is a mood, not a number |
| `CardEffectDescriber` builds the exact numbers from the effect data — but shows them **only for the selected card**: in the footer (reward) or the HUD top-right (shop) | Comparing three cards means stepping through them and reading somewhere else |
| 44 of 53 cards (34 effect cards, 10 class cards) have no art; their art area is empty | Half the card is blank cream |
| One tag icon per card, ~20 px, at the bottom edge; **27 of 53 cards carry the tag "Weapon"**, 41 carry a single tag | The icon does not tell damage from fire rate from crit — it says "weapon" on half the deck. Burn and Freeze icons exist but no card uses them |
| "Every card stacks" (Vision §20) — but no card says how many you own or what changes for you | No sense of "this makes my build better" |
| Shop price: a small "Cost 10" chip on the frame's bottom edge; unaffordable = frame and text dimmed | Affordability is a slight greying, and what is missing is never said |
| Panel → slot frame → card frame: three nested frames; the card is ~250 × 330 px on a 1080p screen | The cards are small, the frames loud; text overlaps the panel edges (Open Topics 3.0) |
| `CardRewardPresenter` (1142 lines) and `ShopPresenter` (903) each build the card face themselves, with **different frame rects** (340/25/453/553, border 27 vs 335/25/465/560, border 55) | The same card looks different in the two screens; every fix has to be made twice |

**The diagnosis:** both screens show a card's *name* and *mood*; its *worth* and *effect* come one
card at a time, in small prose, far from the card. Fast reading needs three things: **rarity in colour
on the large surfaces**, **the effect as a number on the card itself**, and **context — what it
changes for this build**.

---

## 3 · Mockups

Built from the game's own frames and icons, with the real values of these cards (Critical Focus
+12 % crit chance, Hair Trigger −7 % fire interval, Rapid Chamber +15 % weapon damage, Split Barrel
+1 projectile, the Scorcher's stats). Not the final layout — the direction.

![Reward, proposed](img/reward_proposal.png)

![Shop, proposed](img/shop_proposal.png)

![Rarity today and proposed](img/rarity_language.png)

---

## 4 · Suggestions

Each one expands what exists (Vision §19.8): the card data, `CardEffectDescriber`, the frames, the
two canvases, the theme. No new screen, no new system.

### A — Rarity at a glance

1. **One rarity colour language, everywhere:** Common steel-grey, Rare blue, Epic violet,
   Legendary amber-gold — the order players know, and amber is already this game's "valuable" colour
   (the Core, the Legendary weapon trim). Used for the card's glow, a rarity ribbon, the selection
   outline, the price chip's border, the weapon loadout slots and the Records card grid.
2. **Rarity on the big surfaces:** a glow behind each card and a ribbon under the title with the
   word (RARE / SELTEN). Epic and Legendary get a slow shimmer, scaled by the *Effects Intensity*
   setting.
3. **Reveal by rarity:** the three cards land left to right; a Rare-or-better card holds a beat
   longer, Legendary with a flash and a sting. `CardRewardPresenter.TriggerRevealFlash` and the audio
   cue system exist; two new short SFX.
4. **Repaint two frames:** Rare with blue accents instead of gold, Legendary in amber-gold instead
   of blue-violet (prompts in section 7). Until then a tint can fake it.

### B — The effect as a number, on the card

5. **Hero value:** the card's main number, large, in the empty art area — "+12 %" with "crit
   chance" under it and the stat's icon beside it. For weapon cards the weapon icon stays and its three
   key stats sit below.
6. **Effect lines instead of prose:** up to three lines of *icon · stat · value*, gains green, costs
   red (risk/reward cards: "Spread — wider"). Built from the same data as the footer, so it can never
   disagree with what the card does. The authored prose becomes a one-line flavour or moves to the
   footer.
7. **A stat icon per effect, not per tag:** damage, fire rate, crit chance, crit damage, projectiles,
   pierce, reload, tower damage, tower rate, Scrap, shop cost, Core, health, shield, speed, drone —
   one new icon sheet (section 7). The tag icons stay for what tags are for: synergy.
8. **Tags as labelled chips** (icon + word), lit when the build already has that tag ("you own
   2 other Tower cards").

### C — Context: what it changes for you

9. **Stack and set badges:** "NEW", "×2 → ×3" for a card you already own, and for a weapon card
   "Rapid 2 → 3 · set bonus tier 1". `CardService` knows the stacks, the loadout knows the sets.
10. **Before → after for the selected card** in the footer: "Crit chance 5 % → 17 %", "Fire interval
    0.20 s → 0.19 s". Needs a preview of the modifier snapshot *with* the card — the one new piece of
    logic in this proposal.
11. **"Replaces a slot" on the weapon card itself** when the loadout is full, instead of a banner at
    the top of the screen.

### D — Layout and the shop

12. **One frame less:** the cards stand on the panel without slot frames, about 30 % larger; one panel
    art for both screens.
13. **A real price:** Scrap icon and number under the card, green when affordable, red with
    "need 2 more" when not; the unaffordable card desaturates; a buy attempt shakes the chip. The
    wallet sits top-right with its icon, once.
14. **One card face for both screens:** a `CardFaceView` prefab placed three times in
    `RewardCanvas` and `ShopCanvas`, used by Records too — the same card looks the same everywhere, and
    the two presenters lose their duplicated frame code.
15. **A glyph bar** (A take / B skip / ◄► compare) at the bottom, replacing the hint text that
    overlaps the panel (Open Topics 3.0).

---

## 5 · Decisions

**P1 — Rarity colour language**
1. grey / blue / violet / amber-gold on every card surface and screen, frames repainted (4) —
   **recommended**
2. ribbons and glow only, frames as they are
3. as now

**P2 — Numbers on the card**
1. hero value + up to three effect lines on every card; prose to one line or the footer (5–7) —
   **recommended**
2. one numbers line under the prose
3. as now (footer / HUD for the selected card)

**P3 — Context**
1. stack and set badges on every card, before → after for the selected one (9–11) —
   **recommended**
2. badges only
3. none

**P4 — Layout**
1. shared `CardFaceView`, no slot frames, larger cards, real price chip, glyph bar (12–15) —
   **recommended**
2. keep the layout, fix the overlaps only (Open Topics 3.0)

**P5 — New art**
1. stat icon sheet + two repainted frames + two reveal sounds (section 7) — **recommended**
2. no new art: tints for the frames, tag icons for the effect lines

---

## 6 · How it would be built (all recommendations)

1. **`CardEffectDescriber` → structured lines.** A `CardEffectLine` (stat, value, unit, gain or cost)
   per effect; `Describe()` joins them exactly as today, so the footer and Records stay unchanged.
   The hero value is the first line, or the one marked on the card asset.
2. **`CardFaceModel` + `CardFacePresentation`** (`Assets/Scripts/UI/Cards/`): pure C#, built from
   `CardData`, the offered rarity and the run (owned stacks from `CardService`, set progress from the
   loadout, tags of the build). Testable in Edit Mode with the Unity Test Runner.
3. **`CardFaceView` prefab:** frame, glow, ribbon, badge, hero, lines, chips, price slot. Placed in
   `RewardCanvas.unity` and `ShopCanvas.unity` — layout stays scene-driven (CLAUDE.md); the presenters
   only find the views and hand them models. Records' card grid can use the same view.
4. **Rarity palette in `UIThemeData`** (it fits the theme unification, Open Topics 3.1), read by the
   card face, the price chip, the loadout slot frames and Records.
5. **Shop:** `ShopService.CanAffordOffer` exists; the chip gets the three states and "need N more"
   from the wallet.
6. **Preview (P3, last):** `CardService` builds a `CardModifierSnapshot` with the candidate card added
   and reports the hero stat before and after. The largest piece, and independent of the rest.
7. **Reveal:** per-rarity delay and flash in `TriggerRevealFlash`; two cues in the audio register.
8. **German:** every new label with a `_De` sibling (Gewöhnlich / Selten / Episch / Legendär, "fehlen
   noch 2").
9. **Verification:** autopilot `cards 1` and a shop pass with shots of both screens at 1920 × 1080
   (`steam 1`) and 1280 × 720, English and German, controller and mouse.

Order: 1–3 and 13 first — that alone puts rarity and numbers on the card. Then 4, 5, 9 (badges),
then 6 and 7. The new art drops in when it is delivered; tints stand in until then.

---

## 7 · New art (drafts — into the register once P5 is decided)

**Card stat icon sheet** (would be Asset 118): *A sprite sheet of 16 small game UI icons on a
transparent background, 4 × 4 grid, each icon centred in its cell with even padding, for the
sci-fantasy defence roguelite Heartforge, in the same painted style, palette and outline weight as its
card tag icons: damage (a cracked impact burst), fire rate (a bullet with speed lines), crit chance (a
crosshair with a spark), crit damage (a shattered shield plate), projectiles (three parallel bolts),
pierce (an arrow through a plate), reload (a magazine with a circular arrow), tower damage (a small
turret with a burst), tower fire rate (a turret with speed lines), Scrap (a gear-and-bolt token), shop
cost (a price tag with a gear), Core (the amber Core crystal), health (a heart-shaped steel plate with a
green cross), shield (a riveted shield), movement speed (a boot with motion streaks), drone (a small
hovering drone). Readable at 24 × 24 pixels, no text, no numbers, no watermark.*

**Card frame, Rare — repaint** (Asset 08 again): *the existing Rare card frame, same shape, size and
canvas, with its gold corner caps and accents replaced by cool blue (#4FA3FF) gems and trim on the
steel; the inner card face unchanged; no text.*

**Card frame, Legendary — repaint** (Asset 10 again): *the existing Legendary card frame, same shape,
size and canvas, recoloured to polished amber-gold (#FFB347) metal with warm glowing corner gems
instead of blue-violet; the inner card face unchanged; no text.*

**Two reveal sounds** (audio register): a short bright metallic sting for a Rare-or-better card, and a
longer rising chime with a low impact for a Legendary.

---

## 8 · As built (2026-10-20)

![Reward, as built (autopilot, Stage 1 wave 4, four of four slots full)](img/reward_as_built.jpg)

![Shop, as built](img/shop_as_built.jpg)

![Shop in German at 1280 × 720 (before the last two fixes: Scrap icon, softer Common glow)](img/shop_as_built_de_720p.jpg)

**Code** (`Assets/Scripts/UI/Cards/` unless noted)
- `Assets/Scripts/Gameplay/Cards/CardEffectLine.cs` + `CardEffectDescriber.DescribeLines`: every effect is a line
  with a stat, a short value, a label, gain/cost and the old sentence. `Describe()` joins the
  sentences; `CardFacePresentationTests` checks it against a frozen copy of the old describer for every
  card asset, English and German. A weapon card's lines carry its offered tier (damage and interval
  scaled by `WeaponTierRules`).
- `CardFacePresentation` → `CardFaceModel` (plain C#): hero, ≤ 3 lines, ≤ 3 tag chips lit by the build,
  badge (NEW / ×n → ×n+1 / ×n → ×n+1 SET / REPLACES), the footer preview, the price.
- `CardFaceView` + `CardFaceBuilder` → **`Assets/Prefabs/UI/CardFace.prefab`**, placed in every slot of
  `RewardCanvas.unity` and `ShopCanvas.unity` by `Assets/Editor/CardScreenLayoutTool.cs`
  (*Heartforge > UI > Apply Card Screen Layout*, or `apply` / `rebuild` in `CardLayoutRequest.txt`).
  Edit the prefab once to change all six faces; the scenes keep the positions.
- `CardRewardPresenter` (1142 → ~520 lines) and `ShopPresenter` (903 → ~520) only find the scene's
  elements and hand models to the faces; the duplicated frame code is gone.
- `CardFrameArt`, `CardStatIconAtlas`, `CardRarityPalette` (`CardArt.cs`): one frame lookup for
  reward, shop, Records and the relic reveal; the rarity colours live in `UITheme_Default`.
- `CardService.CurrentTotal(key)` + `CardModifierSnapshot.Get`: the before → after totals, read from
  the snapshot combat reads.

**Where it differs from the plan**
- **Preview** (P3, step 6): the footer says "Your build: crit chance +12% → +24%" — the total of all
  cards and relics for that stat, not the absolute stat with the weapon's base (that lives per weapon
  and would need a weapon to pick). For a weapon card: "Rapid ×2 → ×3 · set bonus: Triad" or
  "next set bonus at ×N"; for a tag the build already has: "Critical cards 1 → 2".
- **Layout**: cards 360 × 440 at x ±470 (264 × 336 before), panel art switched off. The reward footer
  sits right under the cards: the band at 20 % of the screen height belongs to the Core's voice line,
  which a boss speaks while its reward is open (seen in the first run, fixed in the second). The shop's
  footer sits under the price chips.
- **Art (P5)**: the two frame repaints are **recoloured stand-ins** in new files —
  `card_frame_rare_blue.png` and `card_frame_legendary_amber.png` (Assets 08b / 10b,
  `Tools/build_card_frame_standins.py`); the originals stay as the fallback. The stat icon sheet
  (Asset 118) is not delivered: every effect line borrows the nearest tag icon until it is. Price
  chips and the wallet use the game's own Scrap crystal (`resource_primary_icon.png`), so the
  register's Asset 118 prompt now asks for that crystal in the Scrap cell instead of a gear token.
  The reveal cues (Audio 30 / 31) play procedural tones until recorded.
- **Not built here**: rarity colour on the weapon loadout slots (suggestion 1) — built as P4 of the HUD
  proposal (`COMBAT_HUD_READABILITY_2026-10-20.md`; checked 2026-12-07, `WEAPON_SLOT_RARITY_2026-12-07.md`); the Records grid uses the new frames but not the
  whole card face.

**Code review** (`csharp-reviewer`, 2026-10-20) found, and these were fixed before the commit:
- A face holds three lines, and the footer had lost the full effect text — a Scorcher's "burns" never
  showed. Now a weapon's face ranks damage, interval and its status first, and every effect that does
  not fit is listed in the footer ("Also: pierces 1 · 36 rounds, 1.6 s reload").
- **A bug older than this work:** a weapon's rolled reward tier outlived its offer, so a shop selling
  the same weapon later granted that tier while showing the authored one. A roll now applies only to
  the reward offer it was made for (`CardService.ResolveOfferedRarity`).
- Shop offers dim when they cannot be bought, not only when unaffordable (a tower upgrade with no
  tower selected); "every Nth shot crits" gets no misleading total; a reroll replays the reveal; the
  layout tool refuses to save a canvas scene with unsaved edits; the test runner names what it skips.

**Verified** — three autopilot runs on Profile 2: `steam god 1` (English, 1920 × 1080, Stages 1–3,
eleven reward and one shop screen), `small god 1` (German, 1280 × 720) and a last `steam god 1` after
the final fixes (the shots above, REPLACES badge included). Twelve Edit Mode tests pass
(`TestRequest.txt` → `[Tests]` in the log). **Not seen on screen**: the red "need N more" state and the
shake, a Legendary card with its flash and sting, and the glyph bar's keyboard labels (the autopilot
plays on a virtual pad) — Open Topics 4.
