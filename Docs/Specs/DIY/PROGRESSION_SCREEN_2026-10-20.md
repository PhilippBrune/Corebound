# The Progression screen — what to buy next, and what it does, 2026-10-20

**Owner request:** *"Review Progression Screen, was kann hier noch angepasst werden? Erstelle auch
hier Vorschläge."*

**Status:** **decided and built.** Owner, 2026-10-21: every recommendation (P1-1 … P5-1). Built
2026-10-21/22; section 7 records what was built and where it differs from the proposal. Verified
on screen in English at 1920 × 1080 and 1280 × 720 (`steam progression 1`, `small progression 1`,
Profile 2); German not yet.

Evidence: autopilot `steam progression 1` on 2026-10-20 (Profile 2, a long-played scratch profile at
Paragon 119, 1920 × 1080; `Temp/AutopilotShots/progression_*.png`), and the code:
`MetaProgressionRouteTargetController` (1464 lines: tabs, rows, texts), `MetaProgressionRouteTargetPresenter`
(746: layout), `SkillTreeGraphPresenter` (the graph), `MainMenuRoutePanelPresenter` (the menu behind it).

---

## 1 · What the screen is

One route with eight tabs: **Unlocks · Upgrades · Combat · Construction · Industry · Command ·
Ascension · Quests**. List tabs (Unlocks, Upgrades, Ascension, Quests) are rows of *name · category ·
price/state*; the four branch tabs are the radial skill graph of the active class with a details
column on the right. A header row carries Alloy, Skill Points, Paragon level and Ascension Points; a
hint sentence runs along the bottom.

| Today | |
| --- | --- |
| ![Combat branch](img/progression_today_combat.jpg) | ![Unlocks](img/progression_today_unlocks.jpg) |
| ![Upgrades](img/progression_today_upgrades.jpg) | |

---

## 2 · Where it stands

| What exists | What the player gets from it |
| --- | --- |
| **Bug —** the skill graph draws each link *after* the node it starts from, so the line runs through that node's label: "3/3" reads "c/3", "2/2" reads "2/ᵹ", and every key node shows a white dot in its centre (`SkillTreeGraphPresenter`: `DrawLink` for sub-node *i + 1* runs after `DrawNode` for *i*) | The tree's only text, the rank, is crossed out on half the nodes |
| **Bug —** Upgrades print values with the PC's decimal comma in the English game: "Damage 3,2", "Fire Speed 0,10s", "Critical Damage x3,60" | The same culture bug as the HUD's "x1,25" (COMBAT_HUD_READABILITY suggestion 7) |
| **Bug —** "Skill Points (Vanguard): 1025" wraps onto two lines in its header cell | The header row is ragged |
| Four currencies, presented four ways: Alloy and SP with an icon and a label, "Paragon 119" and "117 AP" without either | "AP" is never spelt out on this screen |
| Eight plain-text tabs; nothing says on which tab something can be bought | Finding a purchase is a tour of eight tabs |
| Two detail patterns: list tabs explain the selected row in a summary line under the header, branch tabs in a column on the right | The eye has to learn two places |
| The details column shows name, rank, "Owned/Available" and one sentence ("+1% critical chance per rank") | Not shown: what the *next* rank gives, what it costs, what the tree adds up to for that stat |
| Graph nodes show only "rank / max"; what a node does is in the column after hovering it | "Which node is crit?" means visiting every node |
| The graph area is cramped: neighbouring branches are cut at the left edge, the Combat branch's bottom row is cut by the hint line, while the details column is two thirds empty | The tree is the screen's subject and gets less room than its caption |
| Unlocks keep their definition order, so on a profile that has played a while the top of the list is everything already owned (italic "Owned"); the buyable rows are at the bottom | The rows that matter are the ones you scroll to |
| Upgrades show ten squares and the current value, not the next one | "Is the next level worth 60 Alloy?" cannot be answered here |
| Ascension rows read "Combat: Ascension: +2% weapon damage rank 2" — "Ascension" again inside the Ascension tab | Noise in every row |
| The controls are a hint sentence in two versions ("Stick / arrows: move on the tree   Q / Tab, LB / RB: branch …") | The reward and shop screens now have a glyph bar |
| Behind the panel the main menu's own hint ("Confirm or Start opens the command routes.") and its key capsules show below the frame; the Paragon badge top-right is half under the frame | Two layers talking at once |

**The diagnosis:** the screen lists everything correctly but answers "what do I buy next and what does
it do for me" only after reading. Three things would make it a glance: **where something is
buyable** (tabs), **what the next step gives** (one details column, now → next), and **a tree you can
read** (icons on nodes, the room to show it whole).

---

## 3 · Mockup

Drawn over the real Combat-tab frame; the numbers match section 4. The node values in the details
column are an example of the format.

![Proposed](img/progression_proposal.jpg)

---

## 4 · Suggestions

Each expands what exists (Vision §19.8): the route controller's rows, the graph presenter, the
icons and glyph bar of the card screens (2026-10-20). No new screen.

### A — Header and tabs

1. **Currency chips** (mockup ①): Alloy, Skill Points (with the class name under the number),
   Paragon with its XP bar, Ascension Points spelt out — one row, one style, each with its icon.
2. **Tab badges** (②): a green count on every tab where something is buyable right now
   ("Upgrades ③"). The controller already decides affordability per row (`RowState.Available`), so
   the count is a sum it has.

### B — One details column

3. **The same column on every tab** (③): name, rank pips, **next rank: now → next** in the stat's
   own words, what the tree (or the upgrades) add up to for that stat ("Your tree: crit chance +7% →
   +8%"), the cost as a chip — green when affordable, red with "need 40 more" when not, as in the shop
   — and the button ("A Buy"). List tabs lose the summary line under the header.

### C — A readable tree

4. **An icon on every node** (④): the stat the node changes, from the card stat icon sheet (Asset
   118, REWARD_SHOP_READABILITY) — one icon language for cards and tree. The rank moves under the icon
   as pips or a small "2/3".
5. **Give the graph the room**: the graph area takes the width the details column does not need
   (about 1060 of 1500 px), the active branch is fitted whole (no clipped bottom row), the neighbours
   show as faint stubs only.
6. **Links under nodes** — *the bug in section 2, fixed in any case*: draw all links first (or give
   them a sibling index below the first node) so no line crosses a label.

### D — Lists

7. **Buyable first** on Unlocks: buyable, then locked (with what unlocks them), then one line
   "7 owned" that expands on Confirm.
8. **Upgrades show the next value**: "Damage 3.0 → 3.2 · 60 Alloy", with the game's decimal point
   (*the comma is the bug in section 2*).
9. **Shorter Ascension rows**: "+2% weapon damage · rank 2" under a "Combat" sub-header, no repeated
   "Ascension:".

### E — Chrome

10. **A glyph bar** (⑤) from `CardScreenGlyphs`: "LB / RB Branch · A Buy · Y Respec · B Back", the
    active device's real keys.
11. **Hide the menu's own hint and key capsules while a route panel is open**, and keep the Paragon
    badge clear of the frame (a 40 px lower panel top, or the badge inside the header row as chip ①).

---

## 5 · Decisions

**P1 — Details**
1. one details column on every tab, now → next, build total, cost chip, button (3) — **recommended**
2. add "next rank" to today's two patterns
3. as now

**P2 — Skill tree**
1. node icons, graph area widened, active branch fitted whole (4–5) — **recommended**
2. wider graph area only
3. as now *(the link fix, 6, happens in any case)*

**P3 — Lists**
1. buyable first, owned collapsed; upgrades show the next value; shorter Ascension rows (7–9) — **recommended**
2. next values only
3. as now

**P4 — Header and tabs**
1. currency chips and tab badges (1–2) — **recommended**
2. tab badges only
3. as now

**P5 — Chrome**
1. glyph bar, menu hint hidden behind route panels, badge clear (10–11) — **recommended**
2. as now

---

## 6 · How it would be built (all recommendations)

1. **Bugs first**: `SkillTreeGraphPresenter.DrawLink` sets each link's sibling index below the first
   node of the rebuild; the Upgrades and HUD number formats get `CultureInfo.InvariantCulture`; the
   SP header cell widens (or becomes chip ①).
2. **Controller**: a `DetailModel` for the selected row (title, rank, max, now, next, total, cost,
   affordable, missing) built by the same code that already writes the row's status text, and a
   per-tab `BuyableCount`. Plain C#, Edit Mode tests beside `CardFacePresentationTests`.
3. **Presenter**: one details column for every tab (the branch column grows its rows), currency chips
   and tab badges in the header, the glyph bar in the footer. The panel is built in code today
   (`ProceduralUIBuilder`); the new parts follow the same builder, or the route moves into an
   authored canvas like the Reward/Shop screens if the owner prefers editing it in the scene.
4. **Graph**: node icons through `CardStatIconAtlas` (stat per node from the node's effect target,
   the same mapping the card lines use); the graph rect and fit; the stub rendering of neighbours.
5. **Unlocks order**: sort rows by state (Available, Unaffordable, Locked, Owned) inside each group,
   with an expandable "owned" line.
6. **Verification**: autopilot `progression 1` and `ascension 1` (they photograph every tab), on
   Profile 2, English and German; `small progression 1` for 1280 × 720.

New art: none beyond Asset 118 (already in the register for the card faces).

Order: bugs (1), then 3 (details) and 2 (badges), then the graph (4–5), then lists and chrome.

---

## 7 · As built (2026-10-21/22)

| Combat branch | Unlocks | Upgrades |
| --- | --- | --- |
| ![Combat, as built](img/progression_as_built_combat.jpg) | ![Unlocks, as built](img/progression_as_built_unlocks.jpg) | ![Upgrades, as built](img/progression_as_built_upgrades.jpg) |

**Bugs.** Links are drawn behind every node (`SkillTreeGraphPresenter.DrawLink` →
`SetAsFirstSibling`); the ranks read "3/3" again and the key nodes lost their dot. The decimal comma
is fixed **once for the whole game** rather than per call: `GameCulture` sets the invariant culture
at startup (`RuntimeInitializeLoadType.SubsystemRegistration`), so "3.2", "0.10s" and "x3.60" print
with a point on a German PC. Safe because no gameplay code parses user text and saves go through
`JsonUtility`. The SP header cell became a chip.

**P1 — details column.** `ProgressionDetail` (title, rank, max rank, effect, now, next, tree total,
cost, balance) is built by the controller for every row; `SkillEffectText` formats each of the 37
skill effect targets in its own units ("+7%", "-6%", "+3", "on"). The column is the same on every
tab: stat icon, title, rank pips, state word, *Next rank* now → next, *Your tree* total → total,
the description, the price chip (green, or red with "need N more") and the action glyph. Deviation:
the description follows the last line that holds something (an Unlock has no rank or total — at a
fixed height its sentence sat half a column below its name; fixed after the first capture).

**P2 — tree.** Every node carries its stat icon from Asset 118 (delivered 2026-10-21) with the rank
under it; the active branch is measured (nodes, Ascension ring, key-node names) and fitted whole at
scale ≤ 1, centred on its own bounds; neighbouring branches at 16 % alpha. The graph area is the
width beside a 410 px details column (about 1060 px at 1080p).

**P3 — lists.** Unlocks: buyable rows first, then the ones short of Alloy, then the slot-source
headers, then one "▸ N owned · show" row that expands on Confirm. Ascension: a sub-header per branch,
rows "+2% weapon damage · rank 2". **Correction to section 2:** Upgrades *already* showed the next
value on every row below its top rank ("Magazine 9 → 10 · 6 Alloy"); the review saw only maxed rows
on Profile 2. The details column now repeats it with the item and track ("Rapid Weapon · Damage").

**P4 — header and tabs.** Four chips (Alloy, Skill Points · class, Paragon with its XP bar,
Ascension Points spelt out) and a green count on every tab with something buyable
(`BuyableCount`, recounted on open, on purchase and on `ProgressionChanged`).

**P5 — chrome.** The footer is a glyph line from the active device ("Q / E Tab · ◄ ► Select ·
ENTER / click Buy · ESC / right-click Back"; on a branch tab "Move on the tree"). The main menu's
status line and key capsules fade out while a route panel is open; deviation: the Paragon badge is
hidden behind route panels too, rather than moved, since the header chip now shows the same number.

**Autopilot.** The `progression` variant buys the *top* Unlocks row now (buyable rows come first);
it used to step down four rows to reach one.

**Tests.** `HudAndProgressionTests`: effect formatting, rank arithmetic against
`SkillModifierSnapshot`, a label and an icon for every target, the "need N more" sum.

**720p** (`small progression 1`): everything fits; the chip captions under the numbers ("Alloy",
"Skill Points · Vanguard") drop to about 7 px — readable, the smallest text on the screen.

**Not yet verified:** German (`SkillEffectText` has German for every label; not seen on screen),
the `ascension` variant's keystone choice with the new rows.
