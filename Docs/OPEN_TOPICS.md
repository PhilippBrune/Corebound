# Open Topics — Corebound

Version 2.8 · 2026-10-22 · **The single live list.** Closed topics are deleted, not archived — git
history holds what was fixed and why. Do not start a new report file; add here.

`08_IMPLEMENTATION_BACKLOG.md` is the plan. This is the punch list. Every open point carries a
suggestion; points that need an owner decision are marked **Decide**.

**Closed 2026-10-22:**
- **Combat HUD readability, built** (old 1.5; `Specs/DIY/COMBAT_HUD_READABILITY_2026-10-20.md`, owner:
  all recommendations). Vitals top-left with a ring around the Core and an arc under the player, a
  wave block with an enemies bar (it steps aside while the wave banner shows), Scrap with its crystal
  and factory payouts as a merged feed under it, tier frames and a neutral reload sweep on the weapon
  strip, set chips and a glyph bar with a countdown disc in the intermission. Laid out by
  `HudLayoutTool` into `HUDCanvas`. Seen at 1080p and 720p; what was not seen is under 4.
- **Progression screen, built** (old 1.6; `Specs/DIY/PROGRESSION_SCREEN_2026-10-20.md`, all
  recommendations): currency chips, buyable counts on the tabs, one details column on every tab
  (next rank, tree total, price chip), stat icons on the tree's nodes with the active branch fitted
  whole, buyable unlocks first, shorter Ascension rows, a glyph footer, the main menu's hints hidden
  behind the panel. Its three bugs are fixed: links over node labels, the SP header wrap, and the
  **decimal comma** — fixed for the whole game (`GameCulture`, invariant culture at startup).
- **The wave banner under the notification strip** (old 3.0): the strip moved under the banner and
  factory payouts left it.
- **Asset 118, the stat icon sheet**, delivered and wired: card effect lines, skill-tree nodes, the
  Progression details and the Scrap crystal in the HUD and on price chips.
- **Achievement icons published** (owner, 2026-10-21).

**Closed 2026-10-20:**
- **Reward and Shop readability, built** (`Specs/DIY/REWARD_SHOP_READABILITY_2026-10-19.md`, owner:
  all recommendations P1-1 … P5-1). One `CardFace` prefab in both canvases: rarity ribbon and glow in
  grey / blue / violet / amber-gold, the main effect as a large number, up to three effect lines,
  tag chips lit by the build, NEW / ×n → ×n+1 / SET / REPLACES badges, a "your build: before → after"
  footer, a real price chip with "need N more" and a shake, a glyph bar; the panel art is off and the
  cards are a third larger. Rare and Legendary frames recoloured (stand-ins until the painted
  repaints), two reveal cues (procedural until recorded). Seen in two autopilot runs (EN 1080p,
  DE 720p, and EN again after the last fixes); what was not seen is under 4.
- **A shop weapon could arrive at another tier than its card showed** (found in the code review of the
  card faces): a reward's rolled weapon tier outlived the offer and applied to a later shop purchase of
  the same weapon. Rolls now belong to their offer.
- **All 40 achievement icons uploaded** to Steamworks (each pair replaced; the publish diff is the
  `stats` section, icons only). Publishing is yours (1.4).

**Closed 2026-10-18:**
- **God mode is off in release builds.** `DebugGodMode` compiles to "always off" outside the Editor and
  development builds, so F8 and every caller are dead in what goes to Steam. Checked in the 0.1.2 build:
  its `Assembly-CSharp.dll` no longer contains the switch, the Editor's still does (the autopilot's god
  variants keep working). F9/F10 stage select was already Editor/development-only.
- **Achievement icon prompts, one per picture:** `Docs/AI/AchievementIconPrompts/` (40 files and an
  index). The single Asset 117 prompt did not give the right pictures; each file now carries the full
  frame and style of the game icon and one concrete subject. `Tools/build_achievement_icons.py` takes a
  delivered `source/<API>.png` over the draft automatically.

**Closed 2026-10-13:**
- **Steamworks store checklist complete.** Release date 20 Jan 2027; languages, Early Access genre,
  system requirements, descriptions EN + DE, Early Access answers, support URL, controller and
  accessibility questionnaires, library header and logo position, content survey with published
  ratings (USK 12, Brazil 10), client icons, launch option, German depot language, Steam Cloud.
  Everything verified by re-reading the pages; the list is at the top of
  `Docs/Steam/STEAMWORKS_GUIDE.md` (v1.3). What is still open is 1.4 below.
- **Steam achievements and cloud saves.** All 40 achievements of `STEAM_PAGE.md` §1 unlock in the game
  (Steamworks.NET; `AchievementLedger`, `AchievementTracker`, `SteamPlatform`) and are set up in
  Steamworks with EN + DE text and draft icons; Steam Cloud is on for everyone. The store page ticks
  both features. Build 0.1.0 shows its version in the main menu and carries all of it.

**Closed 2026-10-12:**
- **Protecting the Core (old 1.1), decided P1-1, P2-1, P3-1, P4-1 and built:** threat lines, the
  Core's danger glow, an off-screen edge alert, a hit sound, a screen-edge pulse, two hurt lines,
  a Guard that charges a counter-pulse, intercept and untouched-wave Scrap, and the Core's health on
  the next stage's first banner — with a **Core Alerts** setting. Rules in `Specs/Core.md`,
  "Protecting the Core"; what was verified in `Specs/DIY/CORE_PROTECTION_FEEL_2026-10-07.md`,
  "As built".
- **Settings that never saved:** `SettingsSaveData.Clone()` skipped `_showRunTimer` and
  `_inputDeviceIndex`, so "Show Run Timer" and "Input Device" reverted on every Apply. Fixed.
- **Banners that wrapped under the plate:** a message longer than the plate's one line (German
  ones, "Core untouched +25 XP") now shrinks its font to fit instead of wrapping.
- **Window modes:** Settings → Display Mode now has Windowed (never larger than the screen),
  Borderless Fullscreen, Exclusive Fullscreen and a new **Frameless Window** (no title bar, centred,
  at the chosen resolution). Measured in a Windows player build (Settings.md).
- **Steam:** the Steamworks pages need your sign-in, so `Docs/Steam/STEAMWORKS_GUIDE.md` walks
  through both (App 5420920, store item 1372998) with paste-ready text and the SteamPipe script;
  draft capsules at every size are in `Docs/Steam/store_art/`; *Corebound > Build > Windows Player*
  builds what gets uploaded.

**Closed 2026-10-07** (third session; details in the commits and the linked docs):
- **Assets 110–113 and a redrawn Asset 14** delivered and wired: all five classes wear their own
  sprite through one path (trimmed to the figure, mipmapped, the same on-screen size and hitbox).
  The art register is grouped by category, and Asset 14's prompt is rewritten in the class style.
- **1.1, as suggested:** a Paragon level costs **6,500 XP** (a); every weapon-rarity roll is logged
  (b, below); boss health and Stage 1 wait for a human run.
- **Legendary weapons fire.** `rollcheck` (200,000 rolls through the game's own function): Common
  61.84%, Rare 26.13%, Epic 10.03%, Legendary 1.99% against the configured 62/26/10/2. In play,
  every roll is logged (`ROLL` lines; `rolls[...]` in SUMMARY and CAMPAIGN): three runs rolled 15,
  18 and 31 times with **1, 2 and 0 Legendary** — 3 in 64. The earlier 0 in 44 had a 41% chance (0.98^44).
- **2.2:** the tower card's baked English is gone from both card sizes (the original is kept as
  `be_tower_info_card_frame.png`); the build card draws "Strong against / Weak against" itself, in
  English and German. The validator treats the five filled panel frames as panels.
- **3.1:** the route panel (`MainMenuRoutePanelPresenter`) is on `UIThemeData` — four presenters now.
- **Section 4, closed by counters and screenshots:** the Salvager's magnet (5.8) and chain floor
  (tier 1 at the first Reward with no tower built — only the floor gives that); Overclock Beacon
  (6 → 13 tower boosts over three waves); Core Aegis (regenerated 0.014 → 0.071, Core 88% → 96%);
  Target Painter stacking (mark bonus 0.15 → 0.30 with a second copy); health bars drain and flash
  after a probe hit; all seven tutorial beats photographed in their panel; German checked on screen.
- **Tutorial beats no longer cover the reward or shop.** The probe showed beats 6 and 7 opening on
  top of the card reward; a beat now waits until the reward and shop are closed. Re-run: both opened
  over the arena in the intermission.
- **German on screen:** the check found and fixed the main menu buttons, Factory node names, the
  reward title, "Kern" in the HUD and run-end text, three weapon names, "Schrott" for Scrap, and 46
  words spelled with ae/oe/ue instead of umlauts across 18 files (the menu footer read
  "Bestaetigen"; four were in code comments quoting the specs). Boss phases had internal ids on the bar ("ReactorSentinel P1"); all ten now have
  names in both languages (English seen on the bar in the trailer run: "Opening Volley",
  "Containment Sweep", "Reclamation", "Cold Watch").
- **Section 5, all (a):** the loadout HUD shows "x3 (+1)"; the skill-tree version is stored per
  class; Records shows the ten class cards in their own row, counted apart from the collection; the
  campaign spends Skill Points and Alloy between runs (greedy: cheapest node, then cheapest upgrade —
  `spendtest` bought 26 node ranks and 48 upgrades from 32 SP and 400 Alloy); Profile 3 keeps its
  repaired save.
- **Steam:** 40 achievement proposals, store text, the capsule list, ten 1920 × 1080 screenshots
  (`Docs/Steam/screenshots/`) and a 43-second rough-cut trailer (`Builds/Steam/`, not in git;
  `Tools/build_trailer.py` rebuilds it) — `Docs/STEAM_PAGE.md`.

---

## 1 · Decide

### 1.1 Balance still waiting for a human — **Decide when you have played**

- **Boss health from Stage 3 on.** Bosses die in 6–9 s with a collected build (5.0–8.0 s for Stages
  3–5 in the two 2026-10-07 god runs, six weapons each). (a) ×2 health for Stages 3–5. (b) Scale with filled weapon slots.
- **Stage 1 for a new player.** The autopilot never beat the Stage 1 boss without god mode. (a) Wait
  for your first run. (b) Soften waves 4–7 and the boss now.
**Suggestion:** both wait for one human full run; note the boss times you see.

### 1.2 Class trees are a first pass — **Decide**

Each class tree is the Vanguard's tree with one class keystone inserted; the concept's bigger nodes
(a fifth tower slot, reroll interest, "Shock arcs to poisoned enemies first") are not built.
(a) Play the classes first and decide per class what its tree is missing. (b) Build the three now.
**Suggestion:** (a).

### 1.3 Files to delete — **Decide** (nothing is deleted without you)

- **`Docs/AI/` agent scaffold, 36 files:** `agents/`, `prompts/`, `Registry/`, `workflows/`,
  `MASTER_PROMPT.md`, `BOOTSTRAP.md`, `SESSION_START.md`, `system.md`, `rules.md`, `context.md`,
  `CREATE_SPEC_PROMPT`, `README.md`, `03_PROJECT_RULES.md`, `04_CODING_GUIDELINES.md`,
  `05_AI_AGENT_GUIDE.md.md`, `AGENT_ROLE_SELECTION.md`, `AGENT_WORKFLOW.md`. They describe a
  ten-agent setup from August (last touched 2026-09-16) that `CLAUDE.md` has replaced. The two asset
  registers, `ART_PIPELINE_AUTOMATION.md` and `Reward_Screen.md` stay.
- **`.continue/`** (Continue extension config, last touched 2026-08-02) and the untracked
  `.ollama/` folder, if you no longer use them.
- **`Profile_01`**, the old test profile (last written 2026-09-29).
**Suggestion:** delete the scaffold; your call on the other two.

### 1.5 Towers and the map — **Decide** P1–P5

`Specs/DIY/TOWERS_AND_MAP_2026-10-22.md`, with mockups over a Stage 1 intermission and a Stage 2
wave. A tower's level and reach are never shown; slot traits are a tint; the upgrade card is 220 px
at the bottom edge with the price in words and three control lines around it; blockers look like
décor; the floor is the loudest layer; gates go quiet once a wave runs. **Suggestion:** P1-1 … P5-1
— a level pill on every tower and reach circles in the intermission, the card beside its tower with
a Scrap chip, trait badges on the pads, a calmer floor with blocker shadows, "×N to come" on the
gates. **A design bug either way:** the *Shielded* slot trait promises "takes no damage", but towers
cannot be damaged at all — one trait in three does nothing (suggestion: Overclocked, −10 % fire
interval).

### 1.6 Weapon menu — **Decide** P1–P5

`Specs/DIY/WEAPON_MENU_2026-10-22.md`, with two mockups over the real Stage 2 loadout panel. The menu
manages six weapons without a single combat number; "Upgrade to Rare (11 Scrap)" hides what it does;
replacing a weapon with every slot full is done without a comparison. **Suggestion:** P1-1 … P5-1 —
icon and tier frame on each slot; damage per second plus six stat rows (damage, shots per second,
magazine, reload, pierce, reach) with the next tier in green; the upgrade as a card with price and
result; set bonuses as progress with their effects; a side-by-side compare view for replacing; a
glyph footer. This is also 3.1's "plain dark box".

### 1.4 Steam release — **Do** (only you can)

Both Valve checklists are complete (you published, priced at $10.00). 0.1.1 is on Steam (you reported
it uploaded, 2026-10-18). **Build 0.1.2 is the release candidate:** god mode can no longer be switched
on in it (see Closed 2026-10-18). Left, in this order:
1. **Upload 0.1.2** — `Builds/Steam/corebound_0.1.2_depot_5420921.zip` via SteamPipe → *Web-Uploads*, and
   set it live on `default`. The agent can upload it again once you sign in to the Steamworks window.
2. ~~Publish the 40 achievement icons~~ — done (owner, 2026-10-21). Later Steamworks changes need the
   same click; the agent's safety rule stops at it.
3. **First test from Steam on Profile 3** — not Profile 2, whose god-mode achievements would unlock
   on your account.
4. **Submit the store page for review** by mid-December (two weeks of "Coming soon" before 20 Jan).
**Suggestion:** 1–2 take a few minutes. Not yet seen in any test run: the set top tier, a Legendary
weapon, four tower types, a stage without towers and a boss kill with the Core below 5 % — the rules
are there, nothing proved them.

---

## 2 · Art and audio

- **Key art and game icon delivered, not used** (Assets 114-116, `Docs/Steam/store_art/source/`, since
  2026-10-16): the Steam capsules, the Steam app and shortcut icons and the exe icon still come from the
  drafts. **Suggestion:** rebuild the capsules with `Tools/build_store_art.py` from both key art files,
  cut the Steam icons from the game icon, set it as the exe icon, and upload — one sitting.
- `stage2/3/4/5_ground_tileset.png` are JPEG data behind a `.png` name. **Suggestion:** leave until
  one needs transparency, then re-export as real PNG.
- **Steam capsules** are still drafts (sizes in `STEAM_PAGE.md`); the achievement icons are done
  (2026-10-20). **Suggestion:** with the key art, as in the first point.
- **Audio 29, the Core-hit sound** (`AUDIO_ASSET_PROMPTS`): wired as a procedural low tone until the
  file exists. **Suggestion:** generate it; add the clip to `AudioCue_CoreHit`'s Clip Variations.
- **Core crack overlays** (Core protection A3, "cracks a little more"): no art, so the danger state
  is the glow alone. **Suggestion:** only if the glow reads too weak in your playtest.
- **The main-menu background carries a watermark:** a small translucent four-point star (an image
  generator's mark) at about (1256, 648) of `mainmenu_background.png`. In the menu it sits under the
  bottom-right buttons; the store-art script paints it out of the capsules. **Decide:** clean the
  game asset too (original kept as `be_mainmenu_background.png`), or regenerate it.
- **Steam key art, game icon, achievement icons** (Assets 114–117): prompts written; the capsules are
  drafts until they exist.

---

## 3 · Agreed work still open

### 3.0b German still missing

- **Wave plates** read "Wave 4", "Wave 5 Elite" in the German build: the encounter labels come from
  the wave assets with no German field.
- **The Settings screen's option names and descriptions** are English-only in
  `SettingsDefinition_Default` (only "An"/"Aus" and the buttons are translated).
**Suggestion:** a `_labelDe` beside each, as for the menu entries.

### 3.1 UI theme unification — **four presenters done**

`ProceduralUIBuilder` resolves `UIThemeData`; the skill graph, the Factory chain indicator, Records
and the route panel are on it. Eleven presenters still build through `ProceduralUIFactory`.
**Suggestion:** the weapon loadout panel next — in the Steam captures it is the one screen that is
still a plain dark box. Its redesign is proposed in 1.6.

---

## 4 · Verification debt — built, compiled, not proven

- **HUD and Progression (2026-10-22), not seen on screen:** both in German (every new label has its
  German; no German capture yet), the wave block's boss state (boss name, phase and bar), and the
  gamepad glyphs on the intermission bar and the Progression footer (the captures show keyboard
  keys). **One `small` capture with German on Profile 2 settles the first.**
- **Card faces (2026-10-20), not seen on screen:** a price chip in its red "need N more" state and its
  shake (every shop in the runs was affordable; the state is unit-tested), a Legendary card and its
  flash and sting (none was offered), and the keyboard labels of the glyph bar (the autopilot plays on
  a virtual pad). The two reveal cues by ear.
  **Needs your first shop with little Scrap, and your ears.**

- **Class cards being offered** (Rare/Epic; none came up in the probes) and the class unlock
  announcement on a profile that really meets a condition. **Needs your first playtest of a class.**
- **The mark ring and poison tint** on screen: at capture scale they cannot be told from the impacts
  around them. **Needs your eyes.**
- **The victory sting and credits loop** by ear. **Needs your ears.**
- **Hardware cursor:** screenshots cannot capture the OS cursor. **Needs your eyes.**
- **The build card's "Strong against / Weak against" labels** are drawn but were not photographed
  in the build browser (the probe photographed the upgrade card, which hides them on purpose).
- **Salvager chain tier at wave start:** the floor is proven, but the autopilot's first Combat line
  is sampled before wave 1 starts, so "tier 1 from the first second" is reasoned, not seen.
- **Display modes:** switching between them while the game runs (Frameless → Windowed gives the
  frame back first) and Exclusive Fullscreen were not tried in the player — the test set each mode
  in the settings file before launch. **Needs one pass through Settings in a build.**
- **Core protection:** the hit sound by ear (procedural until Audio 29), the Core Alerts toggle
  turning the lines, marker and pulse off, and the second hurt line on screen (spoken per the
  counter, not photographed). The edge alert is proven only with the probe pretending the Core
  was off-screen — the arena camera never loses it. **Needs your ears and one Settings toggle.**

---

## 5 · Unplayed

Verified to compile and, where an autopilot run reaches it, to run — but not played by a human:
- **2026-10-12:** the whole Core-protection layer — whether the lines and the pulse help or clutter,
  whether 3/6 Scrap per untouched wave and +1 per intercept are worth chasing, and whether a Guard
  that charges a pulse makes guarding feel like a counter-attack.
- **2026-10-07:** the five class sprites; the "x3 (+1)" loadout readout; Records' class row; the
  per-class tree version (and its migration from the old single version); the localized boss phases.
- **2026-09-30 / 10-01:** all five classes and their ten cards; the New Run class picker and the
  per-class Progression screen; the Core's voice, the premise, the ending, Core Logs and credits; the
  relic reveal held behind the boss notice; the tutorial beat panel; the new main-menu frames.
- **2026-09-30 (overnight):** the ten new cards; the stage crossfade; tag-weighted offers and rolled
  weapon rarities; the canvases in `OverlayCanvas`; the sheet-driven projectiles and icons.
- **2026-09-29:** Alloy quests; the quest scroll fix; XP per wave; Core placement away from gates;
  the aim-jump fixes and the hardware cursor.
- **2026-09-27/28:** the enemy stuck-watchdog, tower projectiles, the 5-second spawn delay, the
  reward layout, relic text fitting, HUD scale in the pause menu, and the second attempt at the
  profile-swap Continue fix — worth a deliberate check, because the first attempt looked correct
  and was not.

---

## Session log

**2026-10-21/22.** Combat HUD (P1-1 … P5-1) and Progression screen (P1-1 … P5-1) built, both on the
owner's "all recommended". New: `CombatHudPresenter`, `VitalsRingPresenter`, `HudPayoutFeed`,
`HudLayoutTool` (`HudLayoutRequest.txt`), `GameCulture`, `ProgressionDetail` / `SkillEffectText`; 31
Edit Mode tests pass (8 new). Captures: `steam core 1` twice, `steam progression 1` twice,
`small core 1` and `small progression 1`, all on Profile 2, the active profile restored to 3 after each. Found and fixed on the
way: the Core bar stuck white (the hit flash restarted while the bar drained, also in
`HudHealthBars`), the wave banner and the wave block on top of each other, "EINGABE" as a key name,
the Progression description half a column below its title. Written: `TOWERS_AND_MAP` (1.5) and
`WEAPON_MENU` (1.6) proposals with mockups over real frames. The `progression` autopilot now buys
the top Unlocks row.

**2026-10-19.** 38 of 40 achievement pictures delivered and built into the 256 px icons (not uploaded
yet). `ACH_CLEAR_VANGUARD`'s prompt was refused as third-party content (a helmeted rifleman with an
amber visor) - reworded to a banner on a barricade; `ACH_FAST_CLEAR`'s picture shows the wrong subject
and is marked `redo` by its SHA-1, so the draft stays until a new file replaces it. Art inventory: 118
images, 114 referenced, the 4 others are `be_` backups. Reward/Shop readability proposal written (1.5).

**2026-10-18.** God mode gated to Editor and development builds (release build checked at the binary
level); build 0.1.2 made, started, zipped; the 0.1.0/0.1.1 zips deleted (owner's go-ahead). The 40
achievement icons got a prompt file each, with subjects in `Tools/achievements.json` and
`Tools/build_achievement_prompts.py` to regenerate them; the icon script now prefers delivered pictures.
Found: the key art and game icon (Assets 114-116) were delivered on 2026-10-16 but nothing uses them yet
- register updated, see section 2.

**2026-10-13 (night).** Steam achievements built and set up: Steamworks.NET 2025.164.1 in the
manifest; `AchievementLedger` (state rules, recorded in the meta save), `AchievementTracker` (in-run
moments, deferred a frame so no other save write drops them), `SteamPlatform` (player only, never the
Editor; retries names Steam does not know yet). Tested: the Editor runs earned 19 on Profile 2,
including `ACH_SCRAP_HOARD`, `ACH_CLEAR_VANGUARD`, `ACH_FULL_ARSENAL` and `ACH_STATUS_TRIO` live; the
player started Steam and handed over the list, which Steam does not know until it is published. All
40 entered in Steamworks from `Tools/achievements.json` with draft icons (`Tools/build_achievement_icons.py`)
and read back; store features Steam Cloud + achievements ticked; cloud developer-only off. Build
**0.1.1** (0.1.0 was already live without it) built, checked in the player ("Version 0.1.1"),
uploaded through Web-Uploads and committed as BuildID 25912619, not live.

**2026-10-13 (evening).** Build **0.1.0**: the version now shows in the main menu under the profile
badge ("Version 0.1.0", `Application.version`), and `BuildRequest.txt` takes `windows <version>`.
Built, and the label checked in the player itself on Profile 2 (profile restored to 3). Zip for the
web upload in `Builds/Steam/`. The upload itself still waits for the app-admin publish (1.4).

**2026-10-13 (later).** With the owner's go-ahead, applied the review in Steamworks (signed-in
window, every page re-read after saving): release date 20 Jan 2027 and the rest listed at the top
of `Docs/Steam/STEAMWORKS_GUIDE.md` (v1.2). Found on the way: the English "About This Game" had been
pasted into the visual editor and would have shown literal `[h2]` tags — replaced with clean BBCode.
German store texts written from the game's own German terms (Kern, Werk, Erbauer, Schrott, Fabrik,
Stage). Content survey answered from the code (no blood, all audio 2D, no text input, Xbox glyphs)
and published. Publishing the app-admin changes was blocked by the agent's own production-change
rule, which also blocks the build upload — 1.4. Build zip prepared in `Builds/Steam/`.

**2026-10-13.** Reviewed the live Steamworks pages (App 5420920, store item 1372998) in a separate
browser window the owner signed into; read only, window and profile deleted afterwards. Fourteen
findings — wrong full-audio language flags, Early Access genre unticked, achievements feature
ticked with none built, empty descriptions and support info, controller questionnaire, content
survey still a draft, library header and client icons missing, launch option, German depot
language, no build, no price — are listed with their fixes at the top of
`Docs/Steam/STEAMWORKS_GUIDE.md` (v1.1). App and shortcut icons added to `Docs/Steam/store_art/`.

**2026-10-12 (later).** Window modes (Frameless Window added, Windowed fitted to the screen),
verified in the first Windows player build on Profile 2 (the build's own profile switch restored
to 3 afterwards). The Steamworks pages could not be opened — sign-in required — so the upload is a
step-by-step guide plus draft store art and a build tool.

**2026-10-12.** Built the Core-protection decisions (P1-1, P2-1, P3-1, P4-1) and verified them with
the new autopilot variant `core N` on Profile 2: four runs with and without god mode, a `CORE` line
per wave state and a screenshot of every first. Two existing bugs found on the way (the settings
clone, the wrapping banner). The owner asked to use a newly installed "ECC" library; none was
found on this machine (not under `~/.claude/plugins`, `~/.claude/skills`, the project's `.claude/`
or `~/.codex`), so the work used the usual tools.

**2026-10-07 (third session).** Wired Assets 110–113 and the new Asset 14, regrouped the art
register, logged the weapon-rarity roll, implemented every v2.3 suggestion (Sections 1.1, 2.2, 3.1,
4 and 5), wrote the Core-protection concept and the Steam page, and cleaned the repo
(`Corebound.slnx` and `VirtualPadRequest.txt` untracked, the umlaut sweep, the validator's panel
list). Verified on Profile 2 with new autopilot variants: `rollcheck` (Edit Mode distribution),
`spendtest` (the campaign's between-run spending), `steam N` (Game view at 1920 × 1080, debug
overlays hidden, `steam_*` combat shots) and `trailer N` (30 fps JPEG clips of combat and every boss
under `Temp/Trailer/`). Capture sessions run without the 420 s cap.

Worth knowing:
- **A second Unity project is open on this machine** (`sudoku_rouge_like`). Scripts that focus
  "the Unity window" must match the title `Corebound*`, or a refresh lands in the other Editor.
- **`ScreenCapture` captures the Game view's render size**, not the window: setting the view to a
  fixed 1920 × 1080 is what makes the captures Steam-sized, and it is restored when Play ends.

**2026-09-30 → 10-01 (second session).** Built the five classes with their trees and ten class
cards, the story, Assets 108/109, the 1.3 deletions, all six Section 5 decisions, all five Section
3 items, the four Section 2.1 UI files, and the open Section 4 probes; rewrote this file (v2.3).
New autopilot variants `class`, `campaign`, `tutorial`, `records` and `stop`.

Three things went wrong and are worth knowing:
- **One god run played on the owner's Profile 3** (2026-09-30, `boss1`). Profile 3 was rebuilt by
  hand; two values are estimates (Scorcher kills 25, playtime ≈ 584 s). Both saves are in
  `%USERPROFILE%/AppData/LocalLow/DefaultCompany/Corebound/Backups_2026-09-30/`. The autopilot now
  always switches to Profile 2 and restores the owner's profile when Play ends.
- **`Time.timeScale` outlives Play Mode in the Editor.** Every session now starts unfrozen.
- **The fifth real campaign run wedged** in front of a Relay Warden in a corner (the autopilot's
  wall push). Fixed.

**2026-10-20.** Achievement icons: the last two pictures delivered, all 40 pairs uploaded to
Steamworks and verified in the publish diff (publishing is the owner's). Reward/Shop readability
built with all recommendations: `CardEffectDescriber` returns structured lines (text unchanged,
proven by a test against a frozen copy for every card asset in both languages), `CardFaceModel` /
`CardFacePresentation` / `CardFaceView` and the `CardFace` prefab, `CardScreenLayoutTool` wrote both
canvases, Rare/Legendary frame stand-ins and two cue assets, 12 Edit Mode tests. New agent hooks:
`TestRequest.txt` runs the Edit Mode tests, `CardLayoutRequest.txt` re-applies the card layout, the
autopilot variant `small` plays at 1280 x 720. Reviews written for the combat HUD (1.5) and the
Progression screen (1.6).
