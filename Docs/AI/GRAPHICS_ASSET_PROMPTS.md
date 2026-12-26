# Graphics Asset Prompts

Diese Datei enthält vollständige Einzelprompts für die grafischen Assets des ersten Vertical Slice.

Globaler Stilrahmen für alle Prompts:

- Top-down 2D gameplay view for a Unity 6 URP 2D game
- optional 2.5D look only through painted volume, lighting response, shadow language and layered sprite depth
- stylized sci-fantasy defense aesthetic
- readable silhouettes, strong contrast, clean shapes, no photorealism
- controller-first readability, no tiny noisy details
- output as clean production-ready game asset with transparent background unless explicitly noted otherwise
- no baked text unless the prompt explicitly asks for logo lettering

Korrektur (2026-09-08): Ein früherer Eintrag hier behauptete, mehrere Assets (u. a. `card_frame_common.png`, `vfx_hit_spark.png`, `player_base_topdown.png`, `projectile_sheet_core.png`) hätten opakes Weiß statt echter Alpha-Transparenz. Das war ein Fehlschluss aus einer Bildvorschau, die transparente Bereiche als Weiß rendert statt als Schachbrettmuster. Eine direkte Pixel-Prüfung (PNG-Alphakanal-Histogramm) zeigt: alle betroffenen Dateien haben tatsächlich einen korrekten, substantiellen Alpha-0-Anteil (61–97 % der Fläche, passend zum jeweiligen Freistellungs-Motiv) — es gibt kein systemisches Transparenz-Problem. Nur `combat_vfx_sheet_essentials.png` (veraltet, wird nicht mehr genutzt), `stage1_ground_tileset.png` und `mainmenu_background.png` haben 0 % Alpha-0-Fläche, was für diese drei korrekt ist (bewusst voll deckende Assets). Tatsächlich real: 3 Dateien (`vfx_burn_status_tick.png`, `vfx_freeze_status_pulse.png`, `shop_tower_upgrade_icon.png`) kamen mit einer nicht-quadratischen Leinwand (1354×738 statt der angeforderten 1:1) zurück — das ist ein reines Seitenverhältnis-Problem, kein Transparenz-Problem. Die betroffenen Prompts (24e, 24f, 43) haben trotzdem eine verstärkte "1:1 square aspect ratio" Formulierung erhalten, das schadet nicht und hilft gegen das echte Seitenverhältnis-Problem.

## Asset audit - 2026-09-21

Every `Target:` path in this file was checked against disk. Each asset now carries a
`**Status:**` line directly under its target, so this never has to be re-derived by hand.

| Result | Count |
| --- | --- |
| Present | 76 |
| Present but misnamed | 2 |
| Only in the StreamingAssets mirror | 1 |
| Not created yet | 11 |
| **Total** | **90** |

### Needs attention

**Re-checked 2026-10-01: nothing.** Every item the 2026-09-21 audit listed here is resolved - the
two doubled-extension files carry their target names, all eleven "not created" sprites (the
glyph hint capsule and the ten zone denier and relay warden sprites) exist and are wired, and the
ranged pressure telegraph (Asset 37) was superseded by design on 2026-09-16. Per-asset status
lines below are the current truth.

**Recovered 2026-09-21:** all 15 `enemy_*_topdown.png` sprites were missing from
`Assets/Art/Characters/Enemies/` when this audit ran - deleted from the working tree with
nothing put in their place. They were still in git and still in the StreamingAssets mirror, so
nothing was lost, and they have been restored with `git checkout`. Worth knowing why they went:
the runtime reads the mirror first, so the game kept rendering enemies correctly and the
deletion was invisible in play.

---
## Main Menu Review Note

- Die Task-Formulierung verweist auf `Assets/Arts`; die aktuelle Unity-Implementierung nutzt die vorhandenen Main-Menu-Dateien unter `Assets/Art/UI/MainMenu`.
- Bereits vorhanden und durch die erste Main-Menu-Implementierung genutzt: Background, Logo, Primary Button Frame und Focus Marker.
- Zusätzliche dedizierte Main-Menu-Art, die im aktuellen Slice noch durch das generische Button-Frame ersetzt wird, ist unten als neue Prompt-Ergänzung dokumentiert.

## Open art, ready to generate (2026-12-05)

**All three DONE 2026-12-05:** generated in Gemini, cut out, the frames rebuilt to portrait and the
icon placed on the sheet; see the Status lines of Assets 08b, 10b and 119. Nothing here is open any
more. The prompts below stay for reference.

These three pieces of art were stand-ins: the Rare and Legendary card frames (recoloured
copies of the old frames) and the Bleed icon (the Status icon tinted red). Their full entries stay
where they are (Assets 08b, 10b and 119, in the Cards sections). This section puts everything needed
to generate each one in one place. After saving a file, write `sync` into `ArtPipelineRequest.txt`
(or run Heartforge > Validate Art Pipeline) so the StreamingAssets mirror carries it, and set the
status line in the full entry to DELIVERED.

### Done 1: Asset 08b, Card Frame Rare in blue

Target: `Assets/Art/Cards/Frames/card_frame_rare_blue.png`, a 1113 x 607 transparent canvas with the
portrait frame in the middle. Save it over the stand-in (`Tools/build_card_frame_standins.py` can
rebuild that at any time). The game cuts out `CardFrameArt.ContentRect` (x 340, y 25, 453 x 553), so
the frame has to sit where it sits now: visible pixels from x 340 to 790 and y 32 to 581. Image tools
usually return 1024 x 1024 or 1536 x 1024; then scale the frame to about 450 x 549 and place it on a
1113 x 607 transparent canvas at those bounds.

Input image: upload the original Asset 08, `Assets/Art/Cards/Frames/card_frame_rare.png`, not the
stand-in. The prompt describes the original (gold caps and accents to be replaced), and the original
is clean painted art. The stand-in is a script recolour: its thin trim lines are still gold and its
corner caps mix gold and blue, and an edit model would copy those flaws.

Edit prompt (needs the input image):

The existing Rare card frame of the sci-fantasy roguelite Heartforge, same shape, size and canvas (1113 x 607, frame centred, transparent around it), with its gold corner caps and accents replaced by cool blue (#4FA3FF) gems and trim on the steel; the inner cream card face unchanged; no text, no icon, no card art.

Without the input image this prompt fails, because "the existing frame" means nothing to a model
that has not seen it. Self-contained variant, which describes the frame's shape (place the result
the same way):

A 2D card frame for the Rare rarity of a sci-fantasy top-down roguelite, painted game UI art seen straight on, on a transparent background. A portrait card about 4.5 wide by 5.5 tall, centred, with empty transparent space around it. The frame is brushed blue-grey steel with chamfered outer corners. A wide steel plate runs across the top and a matching one across the bottom. Each of the four corners carries a cross-shaped steel bracket held by small screw heads, and each bracket holds one faceted cool blue (#4FA3FF) gem. In the middle of each long side a riveted steel clamp plate sticks out slightly past the frame edge. Thin cool blue circuit-trace lines run along the inside of the steel border. The inner card face fills most of the frame: plain warm cream parchment with a thin inset line and chamfered top corners. Clean shapes, readable at small size, soft painted light from the top left. No gold, no text, no icon, no card art.

### Done 2: Asset 10b, Card Frame Legendary in amber-gold

Target: `Assets/Art/Cards/Frames/card_frame_legendary_amber.png`, a 1113 x 607 transparent canvas,
saved over the stand-in. Same placement rule as 08b: visible pixels from x 341 to 789 and y 35 to
581, so the frame lands inside `CardFrameArt.ContentRect`.

Input image: upload the original Asset 10, `Assets/Art/Cards/Frames/card_frame_legendary.png`, not
the stand-in. The prompt says "instead of blue-violet", which matches the original. The stand-in
still has a lilac line round the card face and orange smudges on the top plate from the recolour.

Edit prompt (needs the input image):

The existing Legendary card frame of the sci-fantasy roguelite Heartforge, same shape, size and canvas (1113 x 607, frame centred, transparent around it), recoloured to polished amber-gold (#FFB347) metal with warm glowing corner gems instead of blue-violet; the dark steel and the inner cream card face unchanged; no text, no icon, no card art.

Self-contained variant (no input image; place the result the same way):

A 2D card frame for the Legendary rarity of a sci-fantasy top-down roguelite, painted game UI art seen straight on, on a transparent background. A portrait card about 4.5 wide by 5.5 tall, centred, with empty transparent space around it. The frame is dark gunmetal steel with chamfered outer corners, with fine engraved arcane lines like a star chart on the top and bottom plates and on the side clamp plates. Each of the four corners holds a cluster of two long faceted crystal shards pointing outward, glowing amber-gold (#FFB347), set in dark steel brackets with screw heads. In the middle of each long side an engraved, riveted clamp plate sticks out slightly. Short angular amber-gold energy lines glow inside the steel border. The inner card face fills most of the frame: plain warm cream parchment inside a thin bright double line with notched, chamfered corners. Ceremonial and valuable, but clean and readable at small size. No blue, no violet, no text, no icon, no card art.

### Done 3: Asset 119, Card Tag Icon Bleed

Target: a new named cell `bleed` on `Assets/Art/Cards/Icons/card_tag_icon_sheet_2.png` (911 x 911)
and the same cell in `Assets/ScriptableObjects/Art/SpriteSheet_CardTagIcons2.asset`. The four icons
already on that sheet fill one row across its width (visible pixels x 57 to 874, y 363 to 547 from
the top), so there is no room to the right of Summon; the free space is above and below the row.

Input image: none needed, the prompt stands on its own. Optionally upload the current
`card_tag_icon_sheet_2.png` as a style reference and add "match the style of the attached icons and
draw only the new one".

Putting it on the sheet: generate on any square canvas, cut the icon tight and scale it to about
190 px (Poison, Shock and Support are 190 to 192 px cells, Summon 235). Keep the old sheet as
`be_card_tag_icon_sheet_2.png`, then paste the icon centred below the row, for example into the box
x 360 to 550, y 620 to 810 counted from the top. Add a cell `_name: bleed` with that box as
`_pixelRect`; the rect's y counts from the bottom edge (Unity `Sprite.Create`), so the example box is
x 360, y 101, width 190, height 190. `CardTagIconAtlas` then finds the cell by name. The enemy status
row still tints the Bleed icon crimson; remove that tint in `StatusRowView` (marked "Asset 119"),
since the new icon is crimson already.

Prompt:

Create a single 2D UI icon centered in a 303x303 pixel square cell, for the card tag of a sci-fantasy defense roguelite, matching an existing icon set that uses a shared line and shape language, bold simple silhouettes, and a restrained palette. The icon: Bleed - a short serrated blade edge with one falling droplet, deep crimson (#DB1F3D), clearly darker and redder than the orange-red used for Burn, stylized and clean, not a gore image. The icon must read at 32 pixels and stay consistent in stroke weight and lighting with the set. Transparent background, no text, no frames, no labels.

---

## Contents

Grouped by what the art is (since 2026-10-07; before that the file ran in delivery order). Asset
numbers are unchanged, so every reference to "Asset NN" elsewhere still holds.

| Category | Assets |
| --- | --- |
| [Player and companions](#player-and-companions) | 14, 110, 111, 112, 113, 109 |
| [Enemies](#enemies) | 16, 17, 18, 40, 63, 64, 65, 66, 67, 68, 69, 70, 71, 72, 73, 74, 75, 76, 77, 78, 79, 80, 81, 82, 83, 84 |
| [Bosses and boss telegraphs](#bosses-and-boss-telegraphs) | 19, 50, 54, 58, 62, 96, 97, 98, 98b |
| [Towers](#towers) | 13, 31, 32, 38, 44, 45 |
| [Arena, stages and the Core](#arena-stages-and-the-core) | 15, 25, 26, 35, 36, 46, 47, 48, 49, 51, 52, 53, 55, 56, 57, 59, 60, 61, 106, 107 |
| [Weapons and projectiles](#weapons-and-projectiles) | 20, 21, 22, 23, 39, 101, 102 |
| [Combat VFX](#combat-vfx) | 24, 24a, 24b, 24c, 24d, 24e, 24f, 24g, 37, 103, 104, 105 |
| [Cards](#cards) | 7, 8, 9, 10, 11, 34, 108 |
| [In-run HUD and panels](#in-run-hud-and-panels) | 5, 12, 27, 33, 41, 42, 43, 90, 91, 92, 93, 94, 95, 99 |
| [Main menu and progression](#main-menu-and-progression) | 1, 2, 3, 4, 29, 30, 85, 86, 87, 88, 89, 100 |
| [Tutorial](#tutorial) | 6, 28 |
| [Steam store and library](#steam-store-and-library) | 114, 115, 116, 117 |

---

## Player and companions

*Notes from the "Character classes 2026-09-30 (Assets 110-113)" batch:*

All five player sprites are delivered (2026-10-06) and wired. They are drawn by one code path
(`PlayerController.ApplyPlayerSprite`): each PNG is cropped to its visible figure and drawn with
the figure's longer side at 0.5 world units, at a constant transform scale and hitbox, with a mip
chain so the downscale stays clean. A redraw therefore only has to match the style, not the canvas.

Shared rules for all five, so they read as one cast: same camera (directly above); same facing (the
weapon or tool pointing to the bottom edge, because the game rotates the sprite by that
assumption); the same steel-blue and cyan friendly palette with pale metallic edges; the class colour
as the *accent*, not the whole body. The silhouette is what must differ: a player has to tell the
five apart at 40 pixels in a busy arena (Vision 19.6). No weapon effects, no text, transparent
background. After replacing one, mirror it into `Assets/StreamingAssets/Art/` and run
**Heartforge > Validate Art Pipeline**.

### Asset 14 - Vanguard (Player Base Sprite)

Target: Assets/Art/Characters/Player/player_base_topdown.png

**Status:** DELIVERED and wired (redrawn 2026-10-06 in the class style; trimmed to its figure at
runtime since 2026-10-07, so the padding of a later redraw does not change its size or hitbox).

Needed because:

The Vanguard is the default class and the frontline gunner: the class that teaches the game, built
around its weapon loadout. It is also the sprite every other class is measured against.

Prompt:

Create the playable Vanguard character sprite for a top-down sci-fantasy action roguelite, seen from directly above, facing down (the rifle pointing to the bottom edge). A frontline gunner in compact combat armour: a rounded helmet with a narrow amber visor, layered shoulder plates, a short split cape behind the shoulders, and a heavy two-handed rifle held forward and low. The most balanced, upright silhouette of the five classes - the reference the Engineer's pack, the Salvager's sack, the Custodian's shield and the Catalyst's coat are read against. Steel-blue armour with pale metallic edges, cyan energy seams, warm amber (#FFB347) as the accent on the visor, the chest light and the rifle's power cell. Stylised, light 2.5D shading, flat sprite for Unity 2D, same canvas and framing as the four class sprites (Assets 110-113). Transparent background, no effects, no text.

### Asset 110 - Engineer

Target: Assets/Art/Characters/Player/player_engineer_topdown.png

**Status:** DELIVERED and wired (2026-10-07). Drawn as a heavy pack-frame with a tool arm; reads apart from the Vanguard by its square shoulders and antennas.

Needed because:

The Engineer runs between towers and overcharges them; it must read as a technician, not a soldier.

Prompt:

Create the playable Engineer character sprite for a top-down sci-fantasy action roguelite, seen from directly above, facing down (its tool arm pointing to the bottom edge). A compact technician in a work harness: a broad tool-pack on the back with two short antenna masts, one arm ending in a stubby multi-tool emitter instead of a rifle, heavy gloves, a round welding visor. Silhouette must be clearly different from a soldier: wider at the shoulders because of the pack, the antennas breaking the outline. Steel-blue armour and pale metallic edges like the rest of the cast, amber (#FFCC59) as the accent on the visor, the pack's status lights and the emitter tip. Stylised, light 2.5D shading, flat sprite for Unity 2D. Same canvas size and framing as the existing player sprite. Transparent background, no effects, no text.

### Asset 111 - Salvager

Target: Assets/Art/Characters/Player/player_salvager_topdown.png

**Status:** DELIVERED and wired (2026-10-07). The salvage sack and the coil read clearly at arena scale.

Needed because:

The Salvager hoards Scrap and pulls pickups to itself; it should look like a scavenger who carries its wealth.

Prompt:

Create the playable Salvager character sprite for a top-down sci-fantasy action roguelite, seen from directly above, facing down (the weapon pointing to the bottom edge). A lean scavenger with a bulging salvage sack or crate strapped to the back, a magnet coil on one shoulder, mismatched armour plates bolted together from different machines, a short sawn-off gun. The silhouette is asymmetric - the sack on one side, the coil on the other - so it is never mistaken for the tidy Vanguard. Steel-blue and rust-grey plates with pale metallic edges, scrap-green (#8CF28C) as the accent on the magnet coil and sack straps. Stylised, light 2.5D shading, flat sprite for Unity 2D. Same canvas size and framing as the existing player sprite. Transparent background, no effects, no text.

### Asset 112 - Custodian

Target: Assets/Art/Characters/Player/player_custodian_topdown.png

**Status:** DELIVERED and wired (2026-10-07). The shield is the widest shape of the cast, as asked.

Needed because:

The Custodian anchors the Core behind a tether; it is the tank of the cast and should look heavy.

Prompt:

Create the playable Custodian character sprite for a top-down sci-fantasy action roguelite, seen from directly above, facing down (the weapon pointing to the bottom edge). A heavily armoured guardian: broad rounded pauldrons, a tower shield or shield-plate carried on one arm, a short heavy rifle in the other, a small glowing tether node on the back where the beam to the Core attaches. The widest and roundest silhouette of the five classes. Steel-blue plate with pale metallic edges, ice-blue (#8CCCFF) as the accent on the tether node and shield rim. Stylised, light 2.5D shading, flat sprite for Unity 2D. Same canvas size and framing as the existing player sprite. Transparent background, no effects, no text.

### Asset 113 - Catalyst

Target: Assets/Art/Characters/Player/player_catalyst_topdown.png

**Status:** DELIVERED and wired (2026-10-07). The coat tails fan out behind; the vials carry the violet accent.

Needed because:

The Catalyst spreads poison and every other status; it is the late, strange class and should look like it.

Prompt:

Create the playable Catalyst character sprite for a top-down sci-fantasy action roguelite, seen from directly above, facing down (the weapon pointing to the bottom edge). A plague-doctor technician: a long hooded coat whose tails fan out behind, a beaked respirator mask, a back rack of three glass vials, and a slim sprayer-gun connected to the vials by a hose. The narrowest silhouette of the five, with the coat tails as its signature shape. Steel-blue coat panels with pale metallic edges, violet (#CC8CFF) as the accent on the vials and the mask lenses, a hint of acid yellow-green inside one vial. Stylised, light 2.5D shading, flat sprite for Unity 2D. Same canvas size and framing as the existing player sprite. Transparent background, no effects, no text.

### Asset 109 - Sentry Drone

Target: Assets/Art/Combat/Player/sentry_drone.png

**Status:** DELIVERED and wired (2026-09-30). `PlayerSupportEffects` loads it, fits it by its
opaque area (the drone fills about 580 of the 911 px canvas) and turns it towards its target; it is
drawn gun-down like the player, so the rotation offset is +90°.

Needed because:

The Legendary card Sentry Drone puts a drone in orbit around the player that fires at the nearest
enemy. At the moment it is a flat square, which reads as a pickup rather than as something that is
shooting on the player's side.

Prompt:

Create a 2D top-down sprite of a small combat drone for a sci-fantasy defense roguelite, seen from directly above and pointing up: a compact armoured body with two short rotor arms, a single forward-facing cyan sensor eye and a tiny gun barrel at the front. It orbits the player at roughly 40 pixels across, so the silhouette must stay clear at that size and read as friendly - use the player's steel-blue and cyan palette, never the red and orange of enemies. Match the established Heartforge language: steel-blue structure, pale metallic edges, cyan energy accents, industrial sci-fantasy. Transparent background, no text.

---

## Enemies

*Notes from the "Stage 2-5 Enemy Role Reskins (2026-09-15)" batch:*

Playtest request: "create Enemy Assets for the other stages" now that Assets 47-62 gave Stages 2-5 their own ground/prop/boundary/boss art, leaving the regular enemy roster as the last stage-agnostic piece. Per [Stages.md](../Specs/Stages.md)'s Rules section ("Eine Stage darf... keine neue Kernmechanik exklusiv für sich einführen") and its Enemy-Pool-Akzent column, later stages deliberately reuse the same three enemy roles - Chaser, Ranged Pressure, Bruiser - at different pool weights rather than introducing new roles (Stage 2: Ranged-Pressure-Schwerpunkt; Stage 3: Bruiser-lastig; Stage 4: same roles with a stronger Frost elite-modifier accent; Stage 5: a full mix of all of the above). So these 12 prompts are palette/material reskins of the existing three role silhouettes, not new enemy types - exactly the same relationship each stage's boss already has to a shared design language, just applied one level down.

Needed because (wiring gap, not just missing art): unlike `StageThemeData`/`BossData`, which already had a dedicated per-stage asset slot that Assets 47-62 could drop straight into, `EnemyData` (`Assets/Scripts/Gameplay/Enemies/EnemyData.cs`) has exactly one shared `_sprite` field per role today, and every stage referenced those same three role assets - there was no per-stage sprite variant slot. Wiring these new sprites in needed a short follow-up beyond generating the art: either new per-stage `EnemyData` variants (e.g. `EnemyData_Chaser_Stage2.asset`) referenced by each stage's own wave set, or a sprite-override field added to `StageThemeData`. (`StageEnemyPoolData`, which this note originally named, was deleted on 2026-09-30.) That is a small data/code task for later, not a blocker for generating the art now.

*Notes from the "Zone Denier and Relay Warden (2026-09-20)" batch:*

Two new enemy roles shipped on 2026-09-20 and close the Vision Section 9 target of five distinct
enemy types. Both names come from [Enemies.md](../Specs/Enemies.md)'s own list of example roles
("Flaechenkontrolle" and "Support fuer andere Enemies") rather than being invented, so they
extend the roster along an axis the spec already anticipated instead of adding a new kind of
thing.

Unlike the Stage 2-5 reskins above, these are **new silhouettes, not palette swaps** - there is no
base sprite to preserve, because neither role existed when Assets 16-18 were written. Asset 75 and
Asset 80 define the two base designs; the eight that follow are stage reskins of those two in the
established per-stage palettes, exactly the relationship Assets 63-74 have to the original three
roles.

**Why each silhouette is specified the way it is:** both roles are read positionally rather than
by their attack, so the shape has to carry the behaviour. The Zone Denier has no front because it
has no facing - it fires in every direction at once, and a player who reads it as "aimed" will
dodge the wrong way. The Relay Warden must never look armed, because the whole decision it forces
is "ignore the thing shooting at me and kill the thing that is not".

**Current state (placeholder):** `Enemy_AreaControl.asset` and `Enemy_Support.asset` reference the
ranged and chaser sheets respectively and are separated only by `EnemyData.SpriteTint` (green and
violet). That is deliberate and temporary; it lets both roles ship and be balanced before the art
exists, and it is why they currently read as recolored versions of other enemies.

**Wiring once generated:** `EnemyRuntimeController.ResolveStageSpritePath()` resolves per-stage art
by enemy id. Add `case "enemy_area_control":` and `case "enemy_support":` blocks following the
exact pattern the three existing roles use, with the five paths below, and clear the placeholder
`_spriteTint` on both `EnemyData` assets back to white so the real art is not tinted on top of.

### Asset 16 - Enemy Chaser Sprite

Target: Assets/Art/Characters/Enemies/enemy_chaser_topdown.png

**Status:** DELIVERED and wired.

Prompt:

Create a top-down enemy sprite for the Chaser role in a sci-fantasy action roguelite. This enemy should look fast, aggressive and uncomplicated, with a sharp silhouette that communicates direct pursuit behavior. Use hostile color language that contrasts with the Player and friendly towers. Keep the design readable at small to medium gameplay scale, with transparent background and no baked shadow.

### Asset 17 - Enemy Ranged Pressure Sprite

Target: Assets/Art/Characters/Enemies/enemy_ranged_pressure_topdown.png

**Status:** DELIVERED and wired.

Prompt:

Create a top-down enemy sprite for the Ranged Pressure role in a sci-fantasy defense roguelite. The design should communicate a ranged attack threat through silhouette, posture and integrated weapon or casting structure. Make it visually distinct from the Chaser through shape balance and head or body language. Transparent background, stylized hostile design, clear gameplay readability.

### Asset 18 - Enemy Bruiser Sprite

Target: Assets/Art/Characters/Enemies/enemy_bruiser_topdown.png

**Status:** DELIVERED and wired.

Prompt:

Create a top-down enemy sprite for the Bruiser role in a sci-fantasy defense roguelite. The enemy should read as heavier, slower and more forceful than the Chaser and Ranged Pressure roles, with broad shapes and visible mass. Keep the sprite readable from a distance and compatible with Unity 2D. Transparent background, no baked environment.

### Asset 40 - Elite Enemy Marker

Target: Assets/Art/Combat/VFX/elite_enemy_marker.png

**Status:** DELIVERED and wired.

Prompt:

Create a top-down elite-enemy marker for a sci-fantasy defense roguelite. The asset should make elite variants immediately distinguishable in crowded waves without hiding the base enemy silhouette. It should work as an overhead or underfoot accent, using a sharp, readable shape language with amber-gold or heated orange emphasis that communicates elevated danger. Transparent background, no text, optimized for clear visibility at gameplay scale.

### Asset 63 - Stage 2 Enemy Chaser (Reactor Depths)

Target: Assets/Art/Characters/Enemies/enemy_chaser_stage2_topdown.png

**Status:** DELIVERED and wired.

Prompt:

Create a top-down enemy sprite for the Chaser role, reskinned for a reactor-depths stage of a sci-fantasy defense roguelite. Keep the same fast, aggressive, direct-pursuit silhouette established by the base Chaser design so the role still reads instantly, but rebuild its materials and color language in the stage's cool blue-violet and cyan palette, with faint pulsing containment-field seams instead of the base version's accents, as if the creature were assembled from or exposed to reactor coolant technology. Transparent background, no baked shadow, readable at small to medium gameplay scale.

### Asset 64 - Stage 2 Enemy Ranged Pressure (Reactor Depths)

Target: Assets/Art/Characters/Enemies/enemy_ranged_pressure_stage2_topdown.png

**Status:** DELIVERED and wired.

Prompt:

Create a top-down enemy sprite for the Ranged Pressure role, reskinned for a reactor-depths stage of a sci-fantasy defense roguelite - this is the dominant role of the stage's enemy pool, so it should feel like the signature threat here. Keep the base role's ranged-attack silhouette (integrated weapon or casting structure, posture distinct from the Chaser and Bruiser) but rebuild it in the stage's cool blue-violet and cyan palette with a visibly charged, containment-field emitter motif befitting a higher elite density. Transparent background, no baked shadow, clear gameplay readability.

### Asset 65 - Stage 2 Enemy Bruiser (Reactor Depths)

Target: Assets/Art/Characters/Enemies/enemy_bruiser_stage2_topdown.png

**Status:** DELIVERED and wired.

Prompt:

Create a top-down enemy sprite for the Bruiser role, reskinned for a reactor-depths stage of a sci-fantasy defense roguelite. Preserve the base Bruiser's heavier, slower, broad-mass silhouette relative to the Chaser and Ranged Pressure roles, but rebuild its materials in the stage's cool blue-violet and cyan palette with reinforced containment-plating details. Transparent background, no baked shadow, readable from a distance.

### Asset 66 - Stage 3 Enemy Chaser (Salvage Fields)

Target: Assets/Art/Characters/Enemies/enemy_chaser_stage3_topdown.png

**Status:** DELIVERED and wired.

Prompt:

Create a top-down enemy sprite for the Chaser role, reskinned for a salvage-fields stage of a sci-fantasy defense roguelite. Keep the base Chaser's fast, aggressive, direct-pursuit silhouette, but rebuild it in the stage's rusty orange and verdigris-green palette, looking cobbled together from scavenged mech plating and exposed rebar rather than clean factory-issue armor. Transparent background, no baked shadow, readable at small to medium gameplay scale.

### Asset 67 - Stage 3 Enemy Ranged Pressure (Salvage Fields)

Target: Assets/Art/Characters/Enemies/enemy_ranged_pressure_stage3_topdown.png

**Status:** DELIVERED and wired.

Prompt:

Create a top-down enemy sprite for the Ranged Pressure role, reskinned for a salvage-fields stage of a sci-fantasy defense roguelite. Keep the base role's ranged-attack silhouette and weapon/casting structure distinct from the Chaser and Bruiser, but rebuild it in the stage's rusty orange and verdigris-green palette using scavenged, jury-rigged scrap-weapon detailing. Transparent background, no baked shadow, clear gameplay readability.

### Asset 68 - Stage 3 Enemy Bruiser (Salvage Fields)

Target: Assets/Art/Characters/Enemies/enemy_bruiser_stage3_topdown.png

**Status:** DELIVERED and wired.

Prompt:

Create a top-down enemy sprite for the Bruiser role, reskinned for a salvage-fields stage of a sci-fantasy defense roguelite - this is the dominant role of the stage's enemy pool, appearing in multiple simultaneous elite variants, so it needs to read clearly as a heavy threat at a glance even when several are on screen. Keep the base Bruiser's heavier, slower, broad-mass silhouette, but rebuild it in the stage's rusty orange and verdigris-green palette out of salvaged mech-husk plating and reinforced scrap armor. Transparent background, no baked shadow, readable from a distance.

### Asset 69 - Stage 4 Enemy Chaser (Cryo Vaults)

Target: Assets/Art/Characters/Enemies/enemy_chaser_stage4_topdown.png

**Status:** DELIVERED and wired.

Prompt:

Create a top-down enemy sprite for the Chaser role, reskinned for a cryo-vaults stage of a sci-fantasy defense roguelite. Keep the base Chaser's fast, aggressive, direct-pursuit silhouette, but rebuild it in the stage's icy white-blue and pale cyan palette, with frost-rimed plating and faint crystalline edges that read as compatible with an on-hit freeze-pulse overlay (`vfx_freeze_status_pulse.png`) without the base sprite itself looking frozen solid. Transparent background, no baked shadow, readable at small to medium gameplay scale.

### Asset 70 - Stage 4 Enemy Ranged Pressure (Cryo Vaults)

Target: Assets/Art/Characters/Enemies/enemy_ranged_pressure_stage4_topdown.png

**Status:** DELIVERED and wired.

Prompt:

Create a top-down enemy sprite for the Ranged Pressure role, reskinned for a cryo-vaults stage of a sci-fantasy defense roguelite. Keep the base role's ranged-attack silhouette and weapon/casting structure distinct from the Chaser and Bruiser, but rebuild it in the stage's icy white-blue and pale cyan palette with frost-rimed plating and faint crystalline edges. Transparent background, no baked shadow, clear gameplay readability.

### Asset 71 - Stage 4 Enemy Bruiser (Cryo Vaults)

Target: Assets/Art/Characters/Enemies/enemy_bruiser_stage4_topdown.png

**Status:** DELIVERED and wired.

Prompt:

Create a top-down enemy sprite for the Bruiser role, reskinned for a cryo-vaults stage of a sci-fantasy defense roguelite. Keep the base Bruiser's heavier, slower, broad-mass silhouette, but rebuild it in the stage's icy white-blue and pale cyan palette with frost-rimed plating and faint crystalline edges, feeling like the stage's coldest, most armored threat. Transparent background, no baked shadow, readable from a distance.

### Asset 72 - Stage 5 Enemy Chaser (Core Nexus, Final)

Target: Assets/Art/Characters/Enemies/enemy_chaser_stage5_topdown.png

**Status:** DELIVERED and wired.

Prompt:

Create a top-down enemy sprite for the Chaser role, reskinned for the final Core Nexus stage of a sci-fantasy defense roguelite - this stage mixes every earlier role and elite variant at once, so it should read as the culmination of the previous three Chaser reskins. Keep the base Chaser's fast, aggressive, direct-pursuit silhouette, but rebuild it in the stage's high-contrast white-gold-against-near-black palette, with the faintest material echoes of the three earlier stages (a hint of steel, coolant-blue, rust-orange or frost) bleeding subtly into an otherwise unified finale look. Transparent background, no baked shadow, readable at small to medium gameplay scale.

### Asset 73 - Stage 5 Enemy Ranged Pressure (Core Nexus, Final)

Target: Assets/Art/Characters/Enemies/enemy_ranged_pressure_stage5_topdown.png

**Status:** DELIVERED and wired.

Prompt:

Create a top-down enemy sprite for the Ranged Pressure role, reskinned for the final Core Nexus stage of a sci-fantasy defense roguelite. Keep the base role's ranged-attack silhouette and weapon/casting structure distinct from the Chaser and Bruiser, but rebuild it in the stage's high-contrast white-gold-against-near-black palette, with the faintest material echoes of the three earlier stages bleeding subtly into an otherwise unified finale look. Transparent background, no baked shadow, clear gameplay readability.

### Asset 74 - Stage 5 Enemy Bruiser (Core Nexus, Final)

Target: Assets/Art/Characters/Enemies/enemy_bruiser_stage5_topdown.png

**Status:** DELIVERED and wired.

Prompt:

Create a top-down enemy sprite for the Bruiser role, reskinned for the final Core Nexus stage of a sci-fantasy defense roguelite - the most imposing regular-enemy variant in the game, appearing alongside every other role and elite variant at once. Keep the base Bruiser's heavier, slower, broad-mass silhouette, but rebuild it in the stage's high-contrast white-gold-against-near-black palette, with the faintest material echoes of the three earlier stages bleeding subtly into an otherwise unified finale look. Transparent background, no baked shadow, readable from a distance.

### Asset 75 - Zone Denier (Stage 1, Foundry)

Target: Assets/Art/Characters/Enemies/enemy_zone_denier_topdown.png

**Status:** DELIVERED and wired.

Prompt:

1:1 square aspect ratio, exactly equal width and height, do not output a wide or landscape canvas, and do not add a white or colored page background - the canvas outside the creature silhouette must be fully transparent (alpha 0), not white. Create a top-down enemy sprite for the Zone Denier role in a sci-fantasy defense roguelite. This enemy never chases anyone: it advances on the defended Core, anchors itself, and fires full 360-degree rings of projectiles on a long, clearly telegraphed windup. The silhouette must communicate that at a glance - a wide, low, planted stance with visible ground anchors or splayed bracing legs, built around a raised central emitter crown ringed with evenly spaced ports that read as firing outward in every direction at once. It must be instantly distinguishable from the three existing roles: not sharp and forward-leaning like the Chaser, not posed around a single directional weapon like the Ranged Pressure, and not a mass of forward armor like the Bruiser. Radial symmetry is the key read - this thing has no front. Leave clear space around the emitter crown so a charge-up glow can be tinted over it at runtime without hiding the silhouette. Palette for this stage: steel-blue structural plating, dark slate and warm amber energy accents, matching the base enemy roster. Transparent background, no baked shadow, no text, readable at small to medium gameplay scale, flat top-down orthographic view consistent with the existing enemy roster.

### Asset 76 - Zone Denier (Stage 2, Reactor Depths)

Target: Assets/Art/Characters/Enemies/enemy_zone_denier_stage2_topdown.png

**Status:** DELIVERED and wired.

Prompt:

1:1 square aspect ratio, exactly equal width and height, do not output a wide or landscape canvas, and do not add a white or colored page background - the canvas outside the creature silhouette must be fully transparent (alpha 0), not white. Create a top-down enemy sprite for the Zone Denier role in a sci-fantasy defense roguelite. This enemy never chases anyone: it advances on the defended Core, anchors itself, and fires full 360-degree rings of projectiles on a long, clearly telegraphed windup. The silhouette must communicate that at a glance - a wide, low, planted stance with visible ground anchors or splayed bracing legs, built around a raised central emitter crown ringed with evenly spaced ports that read as firing outward in every direction at once. It must be instantly distinguishable from the three existing roles: not sharp and forward-leaning like the Chaser, not posed around a single directional weapon like the Ranged Pressure, and not a mass of forward armor like the Bruiser. Radial symmetry is the key read - this thing has no front. Leave clear space around the emitter crown so a charge-up glow can be tinted over it at runtime without hiding the silhouette. Palette for this stage: cool blue-violet and cyan, with faint pulsing containment-field seams. Transparent background, no baked shadow, no text, readable at small to medium gameplay scale, flat top-down orthographic view consistent with the existing enemy roster.

### Asset 77 - Zone Denier (Stage 3, Salvage Fields)

Target: Assets/Art/Characters/Enemies/enemy_zone_denier_stage3_topdown.png

**Status:** DELIVERED and wired.

Prompt:

1:1 square aspect ratio, exactly equal width and height, do not output a wide or landscape canvas, and do not add a white or colored page background - the canvas outside the creature silhouette must be fully transparent (alpha 0), not white. Create a top-down enemy sprite for the Zone Denier role in a sci-fantasy defense roguelite. This enemy never chases anyone: it advances on the defended Core, anchors itself, and fires full 360-degree rings of projectiles on a long, clearly telegraphed windup. The silhouette must communicate that at a glance - a wide, low, planted stance with visible ground anchors or splayed bracing legs, built around a raised central emitter crown ringed with evenly spaced ports that read as firing outward in every direction at once. It must be instantly distinguishable from the three existing roles: not sharp and forward-leaning like the Chaser, not posed around a single directional weapon like the Ranged Pressure, and not a mass of forward armor like the Bruiser. Radial symmetry is the key read - this thing has no front. Leave clear space around the emitter crown so a charge-up glow can be tinted over it at runtime without hiding the silhouette. Palette for this stage: rusty orange and verdigris-green, cobbled together from scavenged mech plating and exposed rebar. Transparent background, no baked shadow, no text, readable at small to medium gameplay scale, flat top-down orthographic view consistent with the existing enemy roster.

### Asset 78 - Zone Denier (Stage 4, Cryo Vaults)

Target: Assets/Art/Characters/Enemies/enemy_zone_denier_stage4_topdown.png

**Status:** DELIVERED and wired.

Prompt:

1:1 square aspect ratio, exactly equal width and height, do not output a wide or landscape canvas, and do not add a white or colored page background - the canvas outside the creature silhouette must be fully transparent (alpha 0), not white. Create a top-down enemy sprite for the Zone Denier role in a sci-fantasy defense roguelite. This enemy never chases anyone: it advances on the defended Core, anchors itself, and fires full 360-degree rings of projectiles on a long, clearly telegraphed windup. The silhouette must communicate that at a glance - a wide, low, planted stance with visible ground anchors or splayed bracing legs, built around a raised central emitter crown ringed with evenly spaced ports that read as firing outward in every direction at once. It must be instantly distinguishable from the three existing roles: not sharp and forward-leaning like the Chaser, not posed around a single directional weapon like the Ranged Pressure, and not a mass of forward armor like the Bruiser. Radial symmetry is the key read - this thing has no front. Leave clear space around the emitter crown so a charge-up glow can be tinted over it at runtime without hiding the silhouette. Palette for this stage: icy white-blue and pale cyan, with frost-rimed plating and faint crystalline edges. Transparent background, no baked shadow, no text, readable at small to medium gameplay scale, flat top-down orthographic view consistent with the existing enemy roster.

### Asset 79 - Zone Denier (Stage 5, Core Nexus, Final)

Target: Assets/Art/Characters/Enemies/enemy_zone_denier_stage5_topdown.png

**Status:** DELIVERED and wired.

Prompt:

1:1 square aspect ratio, exactly equal width and height, do not output a wide or landscape canvas, and do not add a white or colored page background - the canvas outside the creature silhouette must be fully transparent (alpha 0), not white. Create a top-down enemy sprite for the Zone Denier role in a sci-fantasy defense roguelite. This enemy never chases anyone: it advances on the defended Core, anchors itself, and fires full 360-degree rings of projectiles on a long, clearly telegraphed windup. The silhouette must communicate that at a glance - a wide, low, planted stance with visible ground anchors or splayed bracing legs, built around a raised central emitter crown ringed with evenly spaced ports that read as firing outward in every direction at once. It must be instantly distinguishable from the three existing roles: not sharp and forward-leaning like the Chaser, not posed around a single directional weapon like the Ranged Pressure, and not a mass of forward armor like the Bruiser. Radial symmetry is the key read - this thing has no front. Leave clear space around the emitter crown so a charge-up glow can be tinted over it at runtime without hiding the silhouette. Palette for this stage: high-contrast white-gold against a near-black body, with the faintest material echoes of the three earlier stages bleeding subtly into an otherwise unified finale look. Transparent background, no baked shadow, no text, readable at small to medium gameplay scale, flat top-down orthographic view consistent with the existing enemy roster.

### Asset 80 - Relay Warden (Stage 1, Foundry)

Target: Assets/Art/Characters/Enemies/enemy_relay_warden_topdown.png

**Status:** DELIVERED and wired.

Prompt:

1:1 square aspect ratio, exactly equal width and height, do not output a wide or landscape canvas, and do not add a white or colored page background - the canvas outside the creature silhouette must be fully transparent (alpha 0), not white. Create a top-down enemy sprite for the Relay Warden role in a sci-fantasy defense roguelite. This enemy barely attacks. It shadows the enemies around it and strengthens them, and it backs away when the player closes, so it has to read as a priority target rather than a threat: lighter and more fragile than every other role, with a tall slender mast or antenna array, visible link nodes or tethering emitters along its upper body, and an obviously unarmed front. Nothing on it should look like a gun. It must be instantly distinguishable from the three existing roles by being the least armored and least aggressive shape in the roster. Leave a clean ring of empty space around its base so a support-aura effect can be drawn beneath it at runtime without fighting the sprite. Palette for this stage: steel-blue structural plating, dark slate and warm amber energy accents, matching the base enemy roster. Transparent background, no baked shadow, no text, readable at small to medium gameplay scale, flat top-down orthographic view consistent with the existing enemy roster.

### Asset 81 - Relay Warden (Stage 2, Reactor Depths)

Target: Assets/Art/Characters/Enemies/enemy_relay_warden_stage2_topdown.png

**Status:** DELIVERED and wired.

Prompt:

1:1 square aspect ratio, exactly equal width and height, do not output a wide or landscape canvas, and do not add a white or colored page background - the canvas outside the creature silhouette must be fully transparent (alpha 0), not white. Create a top-down enemy sprite for the Relay Warden role in a sci-fantasy defense roguelite. This enemy barely attacks. It shadows the enemies around it and strengthens them, and it backs away when the player closes, so it has to read as a priority target rather than a threat: lighter and more fragile than every other role, with a tall slender mast or antenna array, visible link nodes or tethering emitters along its upper body, and an obviously unarmed front. Nothing on it should look like a gun. It must be instantly distinguishable from the three existing roles by being the least armored and least aggressive shape in the roster. Leave a clean ring of empty space around its base so a support-aura effect can be drawn beneath it at runtime without fighting the sprite. Palette for this stage: cool blue-violet and cyan, with faint pulsing containment-field seams. Transparent background, no baked shadow, no text, readable at small to medium gameplay scale, flat top-down orthographic view consistent with the existing enemy roster.

### Asset 82 - Relay Warden (Stage 3, Salvage Fields)

Target: Assets/Art/Characters/Enemies/enemy_relay_warden_stage3_topdown.png

**Status:** DELIVERED and wired.

Prompt:

1:1 square aspect ratio, exactly equal width and height, do not output a wide or landscape canvas, and do not add a white or colored page background - the canvas outside the creature silhouette must be fully transparent (alpha 0), not white. Create a top-down enemy sprite for the Relay Warden role in a sci-fantasy defense roguelite. This enemy barely attacks. It shadows the enemies around it and strengthens them, and it backs away when the player closes, so it has to read as a priority target rather than a threat: lighter and more fragile than every other role, with a tall slender mast or antenna array, visible link nodes or tethering emitters along its upper body, and an obviously unarmed front. Nothing on it should look like a gun. It must be instantly distinguishable from the three existing roles by being the least armored and least aggressive shape in the roster. Leave a clean ring of empty space around its base so a support-aura effect can be drawn beneath it at runtime without fighting the sprite. Palette for this stage: rusty orange and verdigris-green, cobbled together from scavenged mech plating and exposed rebar. Transparent background, no baked shadow, no text, readable at small to medium gameplay scale, flat top-down orthographic view consistent with the existing enemy roster.

### Asset 83 - Relay Warden (Stage 4, Cryo Vaults)

Target: Assets/Art/Characters/Enemies/enemy_relay_warden_stage4_topdown.png

**Status:** DELIVERED and wired.

Prompt:

1:1 square aspect ratio, exactly equal width and height, do not output a wide or landscape canvas, and do not add a white or colored page background - the canvas outside the creature silhouette must be fully transparent (alpha 0), not white. Create a top-down enemy sprite for the Relay Warden role in a sci-fantasy defense roguelite. This enemy barely attacks. It shadows the enemies around it and strengthens them, and it backs away when the player closes, so it has to read as a priority target rather than a threat: lighter and more fragile than every other role, with a tall slender mast or antenna array, visible link nodes or tethering emitters along its upper body, and an obviously unarmed front. Nothing on it should look like a gun. It must be instantly distinguishable from the three existing roles by being the least armored and least aggressive shape in the roster. Leave a clean ring of empty space around its base so a support-aura effect can be drawn beneath it at runtime without fighting the sprite. Palette for this stage: icy white-blue and pale cyan, with frost-rimed plating and faint crystalline edges. Transparent background, no baked shadow, no text, readable at small to medium gameplay scale, flat top-down orthographic view consistent with the existing enemy roster.

### Asset 84 - Relay Warden (Stage 5, Core Nexus, Final)

Target: Assets/Art/Characters/Enemies/enemy_relay_warden_stage5_topdown.png

**Status:** DELIVERED and wired.

Prompt:

1:1 square aspect ratio, exactly equal width and height, do not output a wide or landscape canvas, and do not add a white or colored page background - the canvas outside the creature silhouette must be fully transparent (alpha 0), not white. Create a top-down enemy sprite for the Relay Warden role in a sci-fantasy defense roguelite. This enemy barely attacks. It shadows the enemies around it and strengthens them, and it backs away when the player closes, so it has to read as a priority target rather than a threat: lighter and more fragile than every other role, with a tall slender mast or antenna array, visible link nodes or tethering emitters along its upper body, and an obviously unarmed front. Nothing on it should look like a gun. It must be instantly distinguishable from the three existing roles by being the least armored and least aggressive shape in the roster. Leave a clean ring of empty space around its base so a support-aura effect can be drawn beneath it at runtime without fighting the sprite. Palette for this stage: high-contrast white-gold against a near-black body, with the faintest material echoes of the three earlier stages bleeding subtly into an otherwise unified finale look. Transparent background, no baked shadow, no text, readable at small to medium gameplay scale, flat top-down orthographic view consistent with the existing enemy roster.

---

## Bosses and boss telegraphs

*Notes from the "Boss Telegraphs, Tower Info and Character Select (2026-09-21)" batch:*

Three systems shipped on 2026-09-21 that need art to be fully legible.

**The boss telegraphs are the highest-priority set in this file.** Boss attack shapes now differ per
stage, which is what finally makes the five bosses play differently - but the existing telegraph is
a single ghost projectile that flies toward the target, and that only describes a Fan. A Ring, a
Volley and a Lance warned by a Fan telegraph are worse than no warning, because the player reads a
direction that is not there. Until these exist, three of the five bosses telegraph a lie.

Fan and Spiral are covered by the existing ghost-projectile telegraph and need no new art: Fan is
what it was designed for, and Spiral is a Fan that rotates.

### Asset 19 - Stage 1 Boss Sprite

Target: Assets/Art/Characters/Bosses/boss_stage1_topdown.png

**Status:** DELIVERED and wired.

Prompt:

Create a Stage 1 boss sprite for a top-down sci-fantasy action-defense roguelite. The boss must feel visually dominant, memorable and threatening from the gameplay camera, with a strong top-down silhouette, readable front orientation and clear attack-read zones built into the design. Use layered shading to suggest 2.5D volume, but keep it fully usable as a Unity 2D sprite. Transparent background, no environment, no text.

### Asset 50 - Reactor Sentinel Boss Sprite (Stage 2)

Target: Assets/Art/Characters/Bosses/boss_stage2_topdown.png

**Status:** DELIVERED and wired.

Needed because: `Boss_Stage2.asset` names this boss "Reactor Sentinel" but has no sprite assigned yet.

Prompt:

Create a Stage 2 boss sprite for a top-down sci-fantasy defense roguelite: the "Reactor Sentinel", a heavy containment-core guardian construct. It should read as an area-denial threat - a broad, anchored silhouette built around a glowing central containment core, with vented emitter arms that telegraph an expanding hazard-zone attack. Cool blue-violet/cyan energy accents matching the stage palette, contrasting with Stage 1's boss. Strong top-down silhouette, readable front orientation, clear attack-read zones built into the design, layered shading for 2.5D volume while staying a usable Unity 2D sprite. Transparent background, no environment, no text.

### Asset 54 - Salvage Fields Boss Sprite (Stage 3)

Target: Assets/Art/Characters/Bosses/boss_stage3_topdown.png

**Status:** DELIVERED and wired.

Prompt:

Create a Stage 3 boss sprite for a top-down sci-fantasy defense roguelite: a scrapyard overseer construct built from salvaged mech parts, designed around a summon/add-phase fight - visible drone-launch ports or a wreckage-crane arm silhouette that reads as "calls in reinforcements" rather than pure melee threat. Rusty orange/verdigris-green energy accents matching the stage palette. Strong top-down silhouette, readable front orientation, clear attack-read zones, layered shading for 2.5D volume while staying a usable Unity 2D sprite. Transparent background, no environment, no text.

### Asset 58 - Cryo Warden Boss Sprite (Stage 4)

Target: Assets/Art/Characters/Bosses/boss_stage4_topdown.png

**Status:** DELIVERED and wired.

Prompt:

Create a Stage 4 boss sprite for a top-down sci-fantasy defense roguelite: the "Cryo Warden", a frost-sealed guardian construct built around a freeze-pulse attack. It should read as a control/status threat rather than raw damage - a crystalline ice-core chest emitter and frost-vented shoulder mounts that telegraph an outward freeze pulse. Icy white-blue/pale cyan energy accents matching the stage palette. Strong top-down silhouette, readable front orientation, clear attack-read zones, layered shading for 2.5D volume while staying a usable Unity 2D sprite. Transparent background, no environment, no text.

### Asset 62 - Final Boss Sprite (Stage 5, Core Nexus)

Target: Assets/Art/Characters/Bosses/boss_stage5_topdown.png

**Status:** DELIVERED and wired.

Needed because: Stage 5 is the run's Final Boss (`IsFinalStage`), combining Stage 2's area-denial, Stage 3's summon-phase and Stage 4's freeze-pulse mechanics into one multi-phase fight - the sprite should read as the culmination of the previous three bosses' visual languages, not a fourth unrelated design.

Prompt:

Create the Final Boss sprite for a top-down sci-fantasy defense roguelite: a towering core-guardian construct that visually unifies the run's three earlier bosses - a broad area-denial-ready core chamber (Reactor Sentinel), drone-launch mounts (Salvage overseer) and a crystalline freeze-emitter (Cryo Warden) - fused into one imposing, clearly-the-final-fight silhouette. High-contrast white-gold energy against a near-black body, the most visually dominant and threatening design in the game. Strong top-down silhouette, readable front orientation, clear attack-read zones for each of its three inherited phase types, layered shading for 2.5D volume while staying a usable Unity 2D sprite. Transparent background, no environment, no text.

### Asset 96 - Boss Telegraph - Ring

Target: Assets/Art/Combat/VFX/vfx_boss_telegraph_ring.png

**Status:** DELIVERED and wired.

Needed because:

Each boss now fires a different shape (Fan, Ring, Spiral, Volley, Lance). A shape the player cannot read before it fires is a memorisation test, not a dodge. Ring needs its own warning because it has no direction to read off the boss's facing.

Prompt:

1:1 square aspect ratio, exactly equal width and height, do not output a wide or landscape canvas, and do not add a white or colored page background - the canvas outside the artwork must be fully transparent (alpha 0), not white. Create a 2D attack telegraph for a top-down sci-fantasy defense roguelite, warning that a boss is about to fire projectiles outward in every direction at once. An expanding concentric warning ring with a bright leading edge and evenly spaced outward tick marks around its circumference, communicating 'this goes everywhere, find a gap' rather than 'this goes that way'. It is drawn under the boss and must stay readable over a busy arena floor. Match the established Heartforge language: steel-blue structure, pale metallic edges, restrained amber-gold energy accents, clean industrial framing, strong silhouette. Transparent background, no text.

### Asset 97 - Boss Telegraph - Lance

Target: Assets/Art/Combat/VFX/vfx_boss_telegraph_lance.png

**Status:** DELIVERED and wired.

Needed because:

Lance fires every projectile along one bearing. Its whole counterplay is 'do not stand in that line', which needs a warning that draws the line.

Prompt:

Create a 2D attack telegraph for a top-down sci-fantasy defense roguelite, warning that a boss is about to fire a concentrated stream along a single bearing. A long narrow tapering beam-path marker, brightest at the origin and fading along its length, with hard parallel edges so the danger line is unambiguous. Designed to be stretched to any length at runtime, so it must tile or stretch cleanly along its long axis. Match the established Heartforge language: steel-blue structure, pale metallic edges, restrained amber-gold energy accents, clean industrial framing, strong silhouette. Transparent background, no text.

### Asset 98 - Boss Telegraph - Volley

Target: Assets/Art/Combat/VFX/vfx_boss_telegraph_volley.png

**Status:** DELIVERED and wired; to be replaced by Asset 98b (owner 2026-12-15): the delivered art is an opaque steel panel with eight fixed lanes and large circles, so it reads as an object and as a Ring, and its lane count matches neither phase (5 and 7 shots).

Needed because:

Volley fires parallel shots abreast, a wall rather than a cone. The player dodges around an end, which only works if the wall's extent is visible before it fires.

Prompt:

Create a 2D attack telegraph for a top-down sci-fantasy defense roguelite, warning that a boss is about to fire a wall of parallel projectiles. A broad rectangular warning band made of several distinct parallel lanes, so the player can see both how wide the wall is and where its ends are. Designed to be stretched horizontally at runtime. Match the established Heartforge language: steel-blue structure, pale metallic edges, restrained amber-gold energy accents, clean industrial framing, strong silhouette. Transparent background, no text.


---

### Asset 98b - Boss Telegraph - Volley, redraw (Stage 3 boss)

Target: Assets/Art/Combat/VFX/vfx_boss_telegraph_volley.png (replaces Asset 98; keep the old file as `be_vfx_boss_telegraph_volley.png`)

**Status:** DELIVERED 2026-12-15 by the owner, mirrored to StreamingAssets; the old art is kept as
`be_vfx_boss_telegraph_volley.png`. Deviations from the prompt: 1344 x 756 (16:9, not square), five fixed lanes in an opaque
steel frame, and the chevrons point inward from both ends instead of away from the boss. The lanes themselves are
see-through (alpha about 35). Wiring: the game scales the art uniformly by its width, so at 16:9 it would show a 3.1-unit
wall for a 5.2 / 6.7-unit one, so `BossRuntimeController` (Volley case) now stretches its height to the real wall
width (wired 2026-12-15, shots `stage3_boss_telegraph1/2` of `fast steam boss 3`: the band runs from the boss towards
the player, readable over the floor).

Needed because: the Stage 3 boss (Salvage overseer) fires Volleys in both phases - 5 shots 1.05 apart, then 7 shots
0.95 apart - and Asset 98 does not read as "a wall is coming from the boss towards you". How the game draws it
(`BossRuntimeController`, Volley): the square art is scaled uniformly to 5.5 x 5.5 world units, the boss sits at
the art's **left edge**, the shots fly **left to right** along the art's x axis, and the art's height is the
wall's width. The lane count varies by phase, so the art must not show a fixed number of lanes.

Prompt:

1:1 square aspect ratio, exactly equal width and height, do not output a wide or landscape canvas, and do not add a white or colored page background - the canvas outside the artwork must be fully transparent (alpha 0), not white. Create a 2D attack-warning decal for a top-down sci-fantasy defense roguelite, seen from straight above, warning that a boss standing at the left edge is about to fire a wall of shots that travels from left to right across the whole image. The decal is a translucent energy band that fills almost the full height of the square: its inside is mostly see-through, a faint amber-orange haze at about 25 percent opacity with fine horizontal motion streaks, so the arena floor stays readable underneath. Its top and bottom edges are the important part - two crisp, bright, solid amber-gold boundary lines with small hazard notches, marking exactly where the wall ends so the player knows where to step out. Along the band, three or four rows of hollow chevron arrows point to the right, fading from bright at the left edge to faint at the right edge, showing the direction of travel. At the left edge a short bright vertical launch line shows where the wall starts. Rusty orange and verdigris-green accents to match the scrapyard stage, warm amber-gold for the warning itself. No circles, no rings, no round shapes, no solid metal plates or panels, no frame around the outside, no individual projectile dots, no numbers or text. Flat, clean, high contrast, readable at small size over a busy dark floor.
---

## Towers

### Asset 13 - Tower Slot Marker

Target: Assets/Art/Towers/tower_slot_marker.png

**Status:** DELIVERED and wired.

Prompt:

Create a top-down tower-slot marker for a controller-first tower defense roguelite. The marker should clearly indicate a valid build position in the arena without overwhelming combat readability. Use a clean circular or geometric pad language with subtle energy insets and clear contrast against ground tiles. The asset should support visible idle and highlighted states later through tinting or overlays. Transparent background, no text.

### Asset 31 - Ballista Tower Sprite

Target: Assets/Art/Towers/tower_ballista_topdown.png

**Status:** DELIVERED and wired.

Prompt:

Create a top-down tower sprite for the Ballista Tower in a sci-fantasy defense roguelite. The tower should read as a precise single-target support weapon with a compact mechanical footprint, a stable base silhouette and a clear forward-facing firing head. Match the established industrial-energy language of Heartforge with steel-blue materials, pale metallic edges and warm amber energy accents. Keep the design highly readable at gameplay scale, compatible with Unity 2D, transparent background, no baked shadow, no text.

### Asset 32 - Support Tower Sprite

Target: Assets/Art/Towers/tower_support_topdown.png

**Status:** DELIVERED and wired.

Prompt:

Create a top-down tower sprite for the Support Tower in a sci-fantasy defense roguelite. This tower should feel more utility-oriented than the Ballista Tower, with a silhouette that suggests relay, field projection or pulse support rather than pure damage output. Use the same Heartforge industrial-energy language with disciplined shapes, readable top-down forms, steel-blue structural materials and subtle cyan or amber power accents. Transparent background, no baked shadow, no text, optimized for Unity 2D gameplay scale.

### Asset 38 - Tower Upgrade Indicator Ring

Target: Assets/Art/Towers/tower_upgrade_ring.png

**Status:** DELIVERED and wired.

Prompt:

Create a top-down upgrade indicator ring for towers in a controller-first sci-fantasy defense roguelite. The asset should sit underneath or around a selected tower to communicate that the tower can be upgraded, without obscuring nearby enemies or projectiles. Match the existing industrial-energy visual language with clear concentric geometry, restrained amber or pale gold emphasis, and clean readability at small to medium scale. Transparent background, no text, no baked arrows.

### Asset 44 - Mortar Tower Sprite

Target: Assets/Art/Towers/tower_mortar_topdown.png

**Status:** DELIVERED and wired.

Needed because:

Only 2 towers exist (Ballista: single-target precision, Support: utility pulse) against the Project Vision's "mehreren Türmen" Early Access goal, and neither covers area-of-effect damage, which is a real Build Diversity gap against grouped/swarm enemies. A third tower fills that gap. `TowerData`/`CombatDamageProfileData`/upgrade-level assets will be authored once this sprite exists (same deferred pattern as Asset 43), since `TowerData._sprite` needs a real imported Sprite GUID and cannot be wired against a file that doesn't exist yet.

Prompt:

1:1 square aspect ratio, exactly equal width and height, do not output a wide or landscape canvas, and do not add a white or colored page background — the canvas outside the tower silhouette must be fully transparent (alpha 0), not white. Create a top-down tower sprite for the Mortar Tower in a sci-fantasy defense roguelite. This tower should read as a heavier area-damage support weapon with a wider, lower stance than the Ballista Tower, a visible barrel or launcher angled slightly upward, and a stable tripod-like base silhouette. Match the established Heartforge industrial-energy language with steel-blue structural materials, pale metallic edges and warm amber energy accents, but give it a heavier, blunter silhouette than the Ballista and Support towers so all three read as distinct at a glance. Keep the design highly readable at gameplay scale, compatible with Unity 2D, no baked shadow, no text.

### Asset 45 - Sentinel Tower Sprite

Target: Assets/Art/Towers/tower_sentinel_topdown.png

**Status:** DELIVERED and wired.

Needed because:

`Tower_Sentinel.asset` (`_sprite` is unassigned, `_towerId: tower_sentinel`) has no art at all and no code-level fallback either (`TowerRuntimeController.ResolveSprite()`'s switch only covers `tower_ballista`, `tower_support` and `tower_mortar`) - it renders as a ~0.09-unit debug square tinted its DebugColor, effectively invisible at gameplay scale. Sentinel is a fully-designed, buildable tower from Wave 1 (`TowerCatalog_Default`, `_buildCost: 16`, `_range`/`_fireIntervalSeconds` already authored) with no distinguishing visual identity of its own. Once this sprite exists, add a matching `case "tower_sentinel":` fallback in `ResolveSprite()` (same pattern as Ballista/Support/Mortar) and/or wire `Tower_Sentinel.asset._sprite` directly, following whichever import outcome (Single vs Multiple sprite mode) actually resolves cleanly - Mortar's own `_sprite` reference silently broke this same way after a Sprite Editor re-slice, so verify the assigned reference actually resolves at runtime rather than trusting the Inspector alone.

Prompt:

1:1 square aspect ratio, exactly equal width and height, do not output a wide or landscape canvas, and do not add a white or colored page background — the canvas outside the tower silhouette must be fully transparent (alpha 0), not white. Create a top-down tower sprite for the Sentinel Tower in a sci-fantasy defense roguelite. This tower should read as a fast, precise anti-personnel turret: a slim, elevated targeting head on a narrow rotating mount, with a twin-lens or sensor-array motif suggesting rapid target acquisition rather than raw damage. Give it a leaner, taller-proportioned silhouette than the Ballista (compact single-target support), the Mortar (heavy, blunt, tripod-based) and the Support (radially symmetric utility relay), so all four towers read as instantly distinct from each other at a glance even in a crowded build. Match the established Heartforge industrial-energy language: steel-blue structural materials, pale metallic edges, warm amber energy accents. Keep the design highly readable at gameplay scale, compatible with Unity 2D, no baked shadow, no text.

---

## Arena, stages and the Core

*Notes from the "5-Stage Concept Art (2026-09-14)" batch:*

Playtest asked for a full visual concept covering up to 5 stages (see [Stages.md](../Specs/Stages.md) for the accompanying enemy-pool/map/boss/music design per stage). Stage 1 already has full art; Stage 2 has data (`Stage_02`, `StageTheme_Stage2`, `Boss_Stage2`) but no dedicated art yet ("Reactor Sentinel" boss, cool blue-violet theme). Stages 3-5 are new. Each stage below gets the same four asset types Stage 1 has: ground tileset, prop set, boundary set and a boss sprite - loaded the same way (`StageThemeData.GroundTexture`/`PropTexture`/`BoundaryTexture`, `BossData.Sprite`), so no new code is needed to wire them in once generated, only new `StageThemeData`/`BossData` asset values pointing at the files. Asymmetric layouts (per Stages.md's "Technical Design" note) are a placement-data/code concern, not an art concern - these prompts only need to read as flat top-down tiles/props/walls/a boss sprite in the stage's own palette, the same way Stage 1's do.

### Asset 15 - Core Sprite

Target: Assets/Art/Environment/Arena/core_main_sprite.png

**Status:** DELIVERED and wired.

Prompt:

Create the central Core sprite for a top-down defense roguelite. The Core must feel important, powerful and worth defending, combining arcane-energy and industrial machinery motifs. It should be readable from the gameplay camera, with a stable silhouette, visible energy center and optional layered 2.5D shading cues. Transparent background, no environment baked around it, no text.

### Asset 25 - Stage 1 Arena Ground Tile Set

Target: Assets/Art/Environment/Arena/stage1_ground_tileset.png

**Status:** DELIVERED and wired.

Prompt:

Create a seamless top-down 2D ground tile set for Stage 1 of a sci-fantasy defense roguelite. The arena should feel like a defended industrial ritual platform: modular metal plates, subtle energy seams, worn surfaces and clean gameplay readability. Avoid overly busy contrast patterns that would fight projectiles or pickups. Deliver a tile set suitable for Unity 2D tilemaps, no text, no characters.

### Asset 26 - Stage 1 Arena Prop Set

Target: Assets/Art/Environment/Arena/stage1_prop_set.png

**Status:** DELIVERED and wired.

Prompt:

Create a top-down prop set for Stage 1 of a sci-fantasy defense roguelite, including edge pylons, broken machinery, energy relays, pipe clusters and small structural blockers. Props should support a slight 2.5D feel through layered shading and shadow hints while remaining readable in a 2D orthographic game. Transparent background for each prop element inside the sheet, consistent palette, no text.

### Asset 35 - Stage 1 Arena Boundary Set

Target: Assets/Art/Environment/Arena/stage1_boundary_set.png

**Status:** DELIVERED and wired.

Prompt:

Create a top-down 2D arena boundary set for Stage 1 of a sci-fantasy defense roguelite. The set should clearly define the playable combat space with readable edge walls, rail segments, barricade corners, hazard-stripe trims and optional gateway pieces that fit an industrial ritual platform. Prioritize gameplay readability over decorative density: the player should immediately understand where movement stops and where enemies approach. Match the Stage 1 ground and prop palette with modular steel-blue and dark slate materials plus restrained amber energy elements. Transparent background for each piece inside the sheet, no text, optimized for Unity 2D placement.

### Asset 36 - Stage 1 Spawn Gate Marker

Target: Assets/Art/Environment/Arena/stage1_spawn_gate.png

**Status:** DELIVERED and wired.

Prompt:

Create a top-down Stage 1 enemy spawn gate marker for a sci-fantasy defense roguelite. The marker should communicate a dangerous enemy entry point at the far edge of the arena using industrial ritual technology, restrained warning lights and clear directional framing toward the playable space. It should be readable at gameplay scale, fit the same steel-blue, dark slate and amber accent palette as the Stage 1 arena, and work both as a static map element and as a base for future spawn VFX. Transparent background outside the gate structure, no text.

### Asset 46 - Arena Boundary Set Rework (flat top-down)

Target: Assets/Art/Environment/Arena/stage1_boundary_set.png

**Status:** DELIVERED and wired.

Needed because:

Playtest feedback (2026-09-14): the arena boundary walls "look weird" at the arena edges. Cropping the exact pixel rects `StageArenaArtPresenter` uses confirms why: the straight wall segment (`BoundaryWallPixelRect`, the widest plain barricade run) is a flat, near-orthographic panel design that sits reasonably well next to `stage1_ground_tileset.png`'s flat top-down floor - but the sheet's dedicated corner piece (formerly `BoundaryCornerPixelRect`) is drawn from a 3/4 perspective as two faces meeting at a visible V, unlike anything else in the arena. Mixing that angled corner into an otherwise flat boundary made corners visibly pop out relative to the straight runs. As an interim code fix (this pass), corners now reuse the flat wall crop instead of the angled corner piece, which resolves the style clash but loses the sheet's dedicated corner geometry (an actual mitered/rounded corner shape) - a purpose-built flat corner tile would look better than a stretched wall-segment square once art time is available. Also worth re-checking once regenerated: the four straight-run variants (2/4/5-panel) and the two gate pieces on the same sheet share the flat style and were not part of this complaint, so only the corner needs replacing, not the whole sheet.

Prompt:

Flat top-down (orthographic, camera looking straight down) sci-fi industrial barrier corner piece for a 2D top-down arena boundary, matching an already-flat straight wall segment (steel-blue paneled barricade with a black-and-amber hazard-stripe top edge and a thin dark base trim) - NOT an isometric or 3/4-perspective piece, no visible depth/side faces, no angled V-shape. Design it as a single continuous barrier that turns a 90-degree corner while staying flat/orthographic, like a rounded or mitered outer corner of the same paneled barricade, with the hazard stripe continuing around the bend. Square canvas, transparent background (alpha 0) outside the barrier silhouette, no text, no baked shadow, matching the steel-blue/amber industrial-energy palette used elsewhere in the arena set.

### Asset 47 - Stage 2 Ground Tile Set (Reactor Depths)

Target: Assets/Art/Environment/Arena/stage2_ground_tileset.png

**Status:** DELIVERED and wired.

Prompt:

Create a seamless top-down 2D ground tile set for a reactor-depths stage of a sci-fantasy defense roguelite - a vertical, energy-charged industrial chamber deep inside a facility. Modular metal floor plates with exposed conduit seams, faint pulsing containment-field lines and grated maintenance panels, in a cool blue-violet and cyan palette (cooler and more saturated than Stage 1's warm steel-blue/amber floor). Avoid overly busy contrast patterns that would fight projectiles or pickups. Deliver a tile set suitable for Unity 2D tilemaps, no text, no characters.

### Asset 48 - Stage 2 Prop Set (Reactor Depths)

Target: Assets/Art/Environment/Arena/stage2_prop_set.png

**Status:** DELIVERED and wired.

Prompt:

Create a top-down prop set for a reactor-depths stage of a sci-fantasy defense roguelite: coolant pipe clusters, pulsing containment-field emitters, exposed conduit relays and reactor-core support pylons. Cool blue-violet and cyan palette matching Asset 47's floor. Props should support a slight 2.5D feel through layered shading and shadow hints while remaining readable in a 2D orthographic game. Transparent background for each prop element inside the sheet, consistent palette, no text.

### Asset 49 - Stage 2 Boundary Set (Reactor Depths)

Target: Assets/Art/Environment/Arena/stage2_boundary_set.png

**Status:** DELIVERED and wired.

Prompt:

Flat top-down (orthographic) arena boundary set for a reactor-depths stage: containment-field wall segments, rail barricades and hazard-striped corners, in the same cool blue-violet/cyan palette as Assets 47-48. Match Asset 46's flat, non-isometric construction (no 3/4-perspective corner pieces) so it stays visually consistent with the flat ground tileset. Transparent background per piece, no text, optimized for Unity 2D placement.

### Asset 51 - Stage 3 Ground Tile Set (Salvage Fields)

Target: Assets/Art/Environment/Arena/stage3_ground_tileset.png

**Status:** DELIVERED and wired.

Prompt:

Create a seamless top-down 2D ground tile set for a salvage-fields stage of a sci-fantasy defense roguelite - an open, sun-worn scrapyard of downed mech wreckage. Cracked ferrocrete and packed dirt patches, embedded scrap plating and rust streaks, in a rusty orange and verdigris-green palette (warmer and grittier than Stage 1's clean steel floor). Avoid overly busy contrast patterns that would fight projectiles or pickups. Deliver a tile set suitable for Unity 2D tilemaps, no text, no characters.

### Asset 52 - Stage 3 Prop Set (Salvage Fields)

Target: Assets/Art/Environment/Arena/stage3_prop_set.png

**Status:** DELIVERED and wired.

Prompt:

Create a top-down prop set for a salvage-fields stage of a sci-fantasy defense roguelite: downed mech husk fragments, stacked scrap-metal piles, exposed rebar clusters and broken cargo crates. Rusty orange and verdigris-green palette matching Asset 51's floor. Props should read as larger, fewer, more open obstacle clusters than Stage 1's props (an open field, not a dense maze), with layered shading for a slight 2.5D feel. Transparent background for each prop element inside the sheet, consistent palette, no text.

### Asset 53 - Stage 3 Boundary Set (Salvage Fields)

Target: Assets/Art/Environment/Arena/stage3_boundary_set.png

**Status:** DELIVERED and wired.

Prompt:

Flat top-down (orthographic) arena boundary set for a salvage-fields stage: makeshift scrap-barricade wall segments, chain-link rail sections and hazard-striped corners, in the same rusty orange/verdigris-green palette as Assets 51-52. Match Asset 46's flat, non-isometric construction. Transparent background per piece, no text, optimized for Unity 2D placement.

### Asset 55 - Stage 4 Ground Tile Set (Cryo Vaults)

Target: Assets/Art/Environment/Arena/stage4_ground_tileset.png

**Status:** DELIVERED and wired.

Prompt:

Create a seamless top-down 2D ground tile set for a cryo-vaults stage of a sci-fantasy defense roguelite - a frozen coolant storage facility. Frost-rimed metal floor plates, cracked ice sheet overlays and pale condensation streaks, in an icy white-blue and pale cyan palette (colder and lower-saturation than Stage 2's blue-violet). Avoid overly busy contrast patterns that would fight projectiles or pickups. Deliver a tile set suitable for Unity 2D tilemaps, no text, no characters.

### Asset 56 - Stage 4 Prop Set (Cryo Vaults)

Target: Assets/Art/Environment/Arena/stage4_prop_set.png

**Status:** DELIVERED and wired.

Prompt:

Create a top-down prop set for a cryo-vaults stage of a sci-fantasy defense roguelite: frost-crusted coolant tanks, cracked stasis-pod fragments, icicle-hung pipe clusters and frozen vent stacks. Icy white-blue and pale cyan palette matching Asset 55's floor. Props should support a slight 2.5D feel through layered shading and shadow hints while remaining readable in a 2D orthographic game. Transparent background for each prop element inside the sheet, consistent palette, no text.

### Asset 57 - Stage 4 Boundary Set (Cryo Vaults)

Target: Assets/Art/Environment/Arena/stage4_boundary_set.png

**Status:** DELIVERED and wired.

Prompt:

Flat top-down (orthographic) arena boundary set for a cryo-vaults stage: frost-rimed barrier wall segments, frozen rail sections and hazard-striped corners, in the same icy white-blue/pale cyan palette as Assets 55-56. Match Asset 46's flat, non-isometric construction. Transparent background per piece, no text, optimized for Unity 2D placement.

### Asset 59 - Stage 5 Ground Tile Set (Core Nexus, Final)

Target: Assets/Art/Environment/Arena/stage5_ground_tileset.png

**Status:** DELIVERED and wired.

Prompt:

Create a seamless top-down 2D ground tile set for the final Core Nexus stage of a sci-fantasy defense roguelite - a climactic core chamber whose architecture echoes fragments of the run's four earlier stages. Polished dark floor plating inlaid with white-gold energy seams, with subtle regional color hints (warm amber, blue-violet, rust-orange, icy cyan) bleeding faintly into the otherwise high-contrast white-gold-on-black palette, as if the chamber were built from salvaged fragments of the previous four stages. Avoid overly busy contrast patterns that would fight projectiles or pickups. Deliver a tile set suitable for Unity 2D tilemaps, no text, no characters.

### Asset 60 - Stage 5 Prop Set (Core Nexus, Final)

Target: Assets/Art/Environment/Arena/stage5_prop_set.png

**Status:** DELIVERED and wired.

Prompt:

Create a top-down prop set for the final Core Nexus stage of a sci-fantasy defense roguelite: monumental white-gold energy pylons, fused terrain-fragment obstacles that hint at the previous four stages' materials (industrial steel, reactor conduit, scrap wreckage, frost crystal) unified under one high-contrast finale palette. Props should read as fewer, larger, more monumental set-pieces than earlier stages' clutter. Transparent background for each prop element inside the sheet, consistent palette, no text.

### Asset 61 - Stage 5 Boundary Set (Core Nexus, Final)

Target: Assets/Art/Environment/Arena/stage5_boundary_set.png

**Status:** DELIVERED and wired.

Prompt:

Flat top-down (orthographic) arena boundary set for the final Core Nexus stage: monumental white-gold energy-barrier wall segments and hazard-striped corners, the most imposing boundary set of the run. Match Asset 46's flat, non-isometric construction. Transparent background per piece, no text, optimized for Unity 2D placement.

### Asset 106 - Salvage Cache

Target: Assets/Art/Environment/Arena/arena_salvage_cache.png

**Status:** DELIVERED and wired.

units as a stand-in, which reads as "a lot of Scrap" but not as a container worth crossing the arena
for.

Needed because:

Timed arena objectives (owner decisions 2026-09-25, `Docs/OPEN_TOPICS.md`)
put a cache at a random spot mid-wave that expires if nobody walks over it. It has to be spotted
instantly from anywhere in the arena and read as a prize rather than as another enemy drop, since
the whole mechanic is the player deciding to leave a safe position for it.

Prompt:

Create a 2D top-down sprite of a sealed salvage container for a sci-fantasy defense roguelite: a squat armoured crate seen from directly above, with a lid seam, two heavy clamps, and a small amber status light. It must read as openable and valuable at roughly 96 pixels across, and must stay distinct in silhouette from the game's hexagonal tower pads and from small round resource pickups. Match the established Heartforge language: steel-blue structure, pale metallic edges, amber-gold energy, industrial sci-fantasy. Transparent background, no text.

### Asset 107 - Objective Claim Ring

Target: Assets/Art/Environment/Arena/arena_objective_ring.png

**Status:** DELIVERED and wired.

drains, which works but is visibly a placeholder.

Needed because:

The ring is the countdown. It closes in toward the cache as the timer runs out, so the player reads
"how long have I got" from its radius at arena scale, where digits are unreadable.

Prompt:

Create a 2D top-down ring sprite for a sci-fantasy defense roguelite: a single thin amber circle with a soft inner falloff and a crisp outer edge, drawn centred so it can be scaled from large to small over its lifetime. The interior must be almost fully transparent so the arena floor, props and enemies stay visible through it. Match the established Heartforge language: restrained, readable, industrial sci-fantasy. Transparent background, no text.

---

## Weapons and projectiles

*Notes from the "Weapon set 2026-09-22 (Assets 101-105)" batch:*

Six new weapons shipped on 2026-09-22 (see [Weapons.md](../Specs/Weapons.md), "Weapon set
2026-09-22"). All six reuse tinted cells of the old three-row projectile sheet and have no icon at
all - the HUD tile falls back to a one- or two-letter label. These five assets close that gap.

Every prompt must produce a **PNG with real transparency**: transparent corners, no painted
checkerboard, no page background, no text baked into the image (Graphics.md, "Abnahmekriterien
für geliefertes Artwork").

### Asset 20 - Rapid Weapon Sprite

Target: Assets/Art/Combat/Projectiles/weapon_rapid_sprite.png

**Status:** DELETED 2026-09-30 with the owner's OK - superseded by `projectile_sheet_core.png` and `projectile_sheet_weapons_02.png`; git history has the file.

Prompt:

Create a weapon sprite or top-down held-device visual for the rapid projectile starter weapon of a sci-fantasy roguelite. The design should feel agile, precise and compact, readable from above and visually compatible with the Player sprite. Use a stylized technological look with controlled energy accents. Transparent background, no muzzle flash baked in.

### Asset 21 - Spread Weapon Sprite

Target: Assets/Art/Combat/Projectiles/weapon_spread_sprite.png

**Status:** DELETED 2026-09-30 with the owner's OK - superseded by `projectile_sheet_core.png` and `projectile_sheet_weapons_02.png`; git history has the file.

Prompt:

Create a weapon sprite or top-down held-device visual for a spread-shot starter weapon in a sci-fantasy roguelite. The design should feel wider, heavier and more explosive than the rapid weapon while remaining readable from the top-down camera. Keep it stylized, clean and compatible with a Unity 2D pipeline. Transparent background, no projectile effects baked in.

### Asset 22 - Beam Weapon Sprite

Target: Assets/Art/Combat/Projectiles/weapon_beam_sprite.png

**Status:** DELETED 2026-09-30 with the owner's OK - superseded by `projectile_sheet_core.png` and `projectile_sheet_weapons_02.png`; git history has the file.

Prompt:

Create a weapon sprite or top-down held-device visual for a short piercing or beam-style starter weapon in a sci-fantasy roguelite. The design should feel focused, energy-driven and more advanced than the baseline projectile weapon. Use a clean silhouette, layered material shading and strong centerline readability. Transparent background, no active beam baked in.

### Asset 23 - Projectile Sheet

Target: Assets/Art/Combat/Projectiles/projectile_sheet_core.png

**Status:** DELIVERED and wired.

Prompt:

Create a 2D projectile sprite sheet for a top-down sci-fantasy roguelite containing a basic fast projectile, a spread projectile variant and a short beam-hit segment or piercing pulse variant. The assets should be compact, highly readable, color-disciplined and suitable for pooling-heavy combat. Use transparent background, shared art style, no trailing VFX larger than the projectiles themselves.

### Asset 39 - Enemy Bolt Projectile

Target: Assets/Art/Combat/Projectiles/enemy_bolt_projectile.png

**Status:** DELIVERED and wired.

Prompt:

Create a compact top-down projectile sprite for ranged enemy attacks in a sci-fantasy defense roguelite. The bolt should feel hostile, fast and readable, with a silhouette that clearly differs from player-fired projectiles. Use disciplined red-orange or crimson energy with a compact mechanical or arcane tech framing, but avoid oversized trails that would clutter the arena. Transparent background, no text, suitable for pooling-heavy combat and repeated burst use.

### Asset 101 - Weapon Projectile Sheet, Second Wave

Target: Assets/Art/Combat/Projectiles/projectile_sheet_weapons_02.png

**Status:** DELIVERED and wired.

Needed because:

Scorcher, Cryo Lance, Railgun, Nova Pulse, Scatter Launcher and Twin SMG currently fire the old
Rapid, Spread and Beam projectiles with a colour tint, so two weapons on screen can look identical.
Each row is one weapon, read as a 6-row by 4-column grid, all cells the same size, projectiles
pointing right.

Prompt:

Create a 2D top-down projectile sprite sheet on a 6-row by 4-column grid, every cell exactly the same size, each projectile pointing to the right, for a sci-fantasy defense roguelite. Row 1: a short flame jet tongue, orange-red, soft and turbulent, four frames of flicker. Row 2: a slim ice lance, pale cyan with a crystalline core, four frames of a faint sparkle. Row 3: a heavy railgun slug, white-hot with a compressed energy body and a hard leading edge, four frames of an intensifying trail. Row 4: a small violet energy shard with a faceted body, four frames of rotation. Row 5: a stubby launcher shell with a metal casing and an amber warhead, four frames of a tumbling spin. Row 6: a tiny brass submachine-gun round, four frames of a subtle muzzle-hot shimmer. Every projectile must be readable at roughly 24 pixels and must read as clearly different from the other five rows by silhouette alone, not only by colour. Match the established Heartforge language: steel-blue structure, pale metallic edges, restrained amber-gold energy accents, industrial sci-fantasy. Transparent background, no text, no grid lines, no labels.

### Asset 102 - Weapon Icon Sheet

Target: Assets/Art/UI/HUD/weapon_icon_sheet.png

**Status:** DELIVERED and wired.

Needed because:

`WeaponPresentationData._iconSpritePath` exists and is empty for every weapon, so the HUD slot tiles
and the loadout panel show a letter instead of an icon. Nine weapons need nine icons in one sheet,
read as a 3-row by 3-column grid.

Prompt:

Create a 2D icon sheet on a 3-row by 3-column grid, every cell exactly the same size, for the weapon slots of a sci-fantasy defense roguelite HUD. The nine icons, in reading order: a compact rapid-fire autocannon; a wide-mouthed spread cannon; a focused beam emitter with a lens; a short flamethrower nozzle with a pilot flame; a slim cryo lance with a frosted tip; a long-barrelled railgun with coil rings; a circular pulse emitter radiating short spokes; a stubby grenade launcher with a drum; twin small submachine guns crossed. Each icon must be a strong silhouette readable at roughly 32 pixels, front-facing or three-quarter, with no background plate and no frame around it. Match the established Heartforge language: steel-blue structure, pale metallic edges, restrained amber-gold energy accents, industrial sci-fantasy. Transparent background, no text, no grid lines.

---

## Combat VFX

### Asset 24 - Combat VFX Essentials (Einzelbilder)

(`combat_vfx_sheet_essentials.png` wurde am 2026-09-30 mit dem OK des Owners gelöscht.) Der ursprüngliche Sammel-Prompt für ein einziges `combat_vfx_sheet_essentials.png`-Sheet erzeugte in der Praxis ein unregelmäßiges Layout (unterschiedliche Effektgrößen, keine gleichmäßigen Zellen), das sich nicht zuverlässig automatisch in Unity zuschneiden lässt (`DebugSpriteFactory.LoadProjectAtlasCellSprite` setzt ein gleichmäßiges Spalten/Zeilen-Raster voraus). Die folgenden sieben Prompts erzeugen daher je ein einzelnes, freistehendes Effektbild statt eines Sheets. Jedes Bild wird einzeln in Unitys Sprite-Modus (kein Multiple/Grid-Slicing nötig) importiert und direkt referenziert.

#### Asset 24a - Hit Spark

Target: Assets/Art/Combat/VFX/vfx_hit_spark.png

**Status:** DELIVERED and wired.

Prompt:

Create a single 2D impact hit-spark effect frame for a top-down sci-fantasy action roguelite, as it would appear at the moment a projectile strikes an enemy. Small, punchy, radial burst of bright energy shards with a bright white-hot core fading to the weapon's accent color at the edges. Square canvas, effect centered, transparent background, no motion blur baked in, no other elements, readable at small HUD-adjacent size during heavy combat.

#### Asset 24b - Enemy Death Burst

Target: Assets/Art/Combat/VFX/vfx_enemy_death_burst.png

**Status:** DELIVERED and wired.

Prompt:

Create a single 2D enemy-death burst effect frame for a top-down sci-fantasy action roguelite. A slightly larger radial dissolve/burst than a hit spark, suggesting an enemy dissipating into fragments and energy motes, using cool desaturated tones with one accent highlight color. Square canvas, effect centered, transparent background, no character silhouette included, no text.

#### Asset 24c - Core Damage Flare

Target: Assets/Art/Combat/VFX/vfx_core_damage_flare.png

**Status:** DELIVERED and wired.

Prompt:

Create a single 2D warning flare effect frame for a top-down sci-fantasy action roguelite, used when the defended Core takes damage. Sharp radial flash in an alarming red-orange tone with a thin bright rim, communicating urgency without being visually overwhelming. Square canvas, effect centered, transparent background, no text, no UI frame.

#### Asset 24d - Card Reward Reveal Flash

Target: Assets/Art/Combat/VFX/vfx_card_reveal_flash.png

**Status:** DELIVERED and wired.

Prompt:

Create a single 2D reveal-flash effect frame for a top-down sci-fantasy roguelite, used behind a card the instant it is revealed in the post-wave reward screen. Soft radial glow with a bright core and elegant light rays, in a warm inviting gold-white tone that reads as a reward rather than a threat. Square canvas, effect centered, transparent background, no card shape included, no text.

#### Asset 24e - Burn Status Tick

Target: Assets/Art/Combat/VFX/vfx_burn_status_tick.png

**Status:** DELIVERED and wired.

Regenerate note (2026-09-08): the first generation came back as 1354x738 (wide) instead of square. Lead the prompt explicitly with the aspect-ratio constraint below.

Prompt:

1:1 square aspect ratio, exactly equal width and height, do not output a wide or landscape canvas. Create a single small 2D status-effect tick icon/effect frame for a top-down sci-fantasy roguelite, representing an ongoing burn/fire damage-over-time tick on an affected unit. Compact upward-licking flame wisp in warm orange-red tones with a bright ember core, simple enough to read clearly when tiled repeatedly above a small enemy sprite. Square canvas, effect centered, transparent background, no text.

#### Asset 24f - Freeze Status Pulse

Target: Assets/Art/Combat/VFX/vfx_freeze_status_pulse.png

**Status:** DELIVERED and wired.

Regenerate note (2026-09-08): the first generation came back as 1354x738 (wide) instead of square. Lead the prompt explicitly with the aspect-ratio constraint below.

Prompt:

1:1 square aspect ratio, exactly equal width and height, do not output a wide or landscape canvas. Create a single small 2D status-effect pulse frame for a top-down sci-fantasy roguelite, representing an ongoing freeze/slow effect on an affected unit. Compact radiating cold-blue frost pulse with sharp crystalline edges and a pale icy core, simple enough to read clearly above a small enemy sprite. Square canvas, effect centered, transparent background, no text.

#### Asset 24g - Tower Activation Pulse

Target: Assets/Art/Combat/VFX/vfx_tower_activation_pulse.png

**Status:** DELIVERED and wired.

Prompt:

Create a single 2D activation-pulse effect frame for a top-down sci-fantasy defense roguelite, used the moment a placed tower fires or activates. Outward radial energy ring in the tower's steel-blue/amber accent palette, industrial and mechanical rather than organic, with a bright thin leading edge. Square canvas, effect centered, transparent background, no tower silhouette included, no text.

### Asset 37 - Ranged Pressure Telegraph

Target: Assets/Art/Combat/VFX/ranged_pressure_telegraph.png

**Status:** SUPERSEDED (2026-09-16 playtest): the ranged telegraph flies the enemy bolt sprite itself, so
the warning looks like the shot that follows. The file is gone and nothing needs it.

Prompt:

Create a 2D telegraph marker for ranged enemy attacks in a top-down sci-fantasy roguelite. The asset should warn the player about an incoming ranged pressure shot with a clear, fast-to-read silhouette that can sit beneath or in front of the attacking enemy. Use hostile but disciplined color language that contrasts with the arena floor and friendly UI, favoring readable angular energy cues over noisy particles. Transparent background, no text, suitable for pooling and short repeated use in combat.

### Asset 103 - Flame and Frost Impact Sheet

Target: Assets/Art/Combat/VFX/vfx_impact_flame_frost.png

**Status:** DELIVERED and wired.

Needed because:

Scorcher applies Burn on every hit and Cryo Lance applies Freeze, but both reuse the generic hit
spark, so a burning enemy and a frozen one look the same at the moment of impact.

Prompt:

Create a 2D effect sprite sheet on a 2-row by 4-column grid, every cell exactly the same size, for a top-down sci-fantasy roguelite. Row 1 is a flame impact over four frames: a small orange-red bloom that spreads into curling tongues and fades to smoke-free embers. Row 2 is a frost impact over four frames: a pale cyan burst that forms short angular ice shards and fades to a faint crystalline haze. Both rows must read at roughly 48 pixels, must be clearly distinguishable from each other by shape as well as colour, and must never be brighter than a boss telegraph. Match the established Heartforge language: restrained, readable, industrial sci-fantasy. Transparent background, no text, no grid lines.

### Asset 104 - Splash Burst

Target: Assets/Art/Combat/VFX/vfx_impact_splash_burst.png

**Status:** DELIVERED and wired.

Needed because:

The Scatter Launcher's shells burst for splash damage in a 1.1 unit radius (`ExplodeOnImpact`), and
nothing on screen shows that radius, so the player cannot learn its reach.

Prompt:

Create a 2D top-down explosion sprite sheet on a single row of five frames, every cell exactly the same size, for a sci-fantasy defense roguelite. The burst starts as a compact amber flash, expands into a ring of debris and pressure, and fades into a thin dissipating shockwave ring. The outer edge of frame three must clearly mark the damage radius, since the player learns the weapon's reach from it. Keep the centre readable rather than a white blowout, so enemies inside the blast stay visible. Match the established Heartforge language: steel-blue structure, pale metallic edges, amber-gold energy, industrial sci-fantasy. Transparent background, no text, no grid lines.

### Asset 105 - Nova Ring Telegraph

Target: Assets/Art/Combat/VFX/vfx_nova_ring_pulse.png

**Status:** DELIVERED and wired.

Needed because:

Nova Pulse fires a full ring of shards in every direction. Without a pulse at the player's position
the volley reads as random shards rather than as one deliberate ring.

Prompt:

Create a 2D top-down energy pulse sprite for a sci-fantasy defense roguelite: a thin violet ring with a soft inner glow and a slightly brighter leading edge, drawn as a single centred circle that can be scaled up over its short lifetime. The ring must stay readable over a busy arena floor without hiding what is under it, so keep the fill nearly transparent and the edge crisp. Match the established Heartforge language: restrained, readable, industrial sci-fantasy. Transparent background, no text.

---

## Cards

*Notes from the "Card mechanics 2026-09-30 (Assets 108-109)" batch:*

The ten repurposed cards now carry mechanics the game did not have before: Poison, Shock, four
support effects and a summoned drone (`Docs/Specs/DIY/NEW_CARD_MECHANICS_2026-09-29.md`, owner
decision C4-1). Both assets below are already looked for by code, which falls back to a placeholder
until the file exists. After adding either, mirror it into `Assets/StreamingAssets/Art/` and run
**Heartforge > Validate Art Pipeline**.

### Asset 07 - Card Frame Common

Target: Assets/Art/Cards/Frames/card_frame_common.png

**Status:** DELIVERED and wired.

Prompt:

Create a 2D card frame for a passive upgrade card in a sci-fantasy top-down roguelite. This is the Common rarity version. The frame should look readable, clean and modular, with a large center area for illustration and a distinct region for icon and title overlays. Use restrained industrial ornament, low-intensity energy accents and neutral metal tones. Transparent background, no text, no icon, no card art inside the frame.

### Asset 08 - Card Frame Rare

Target: Assets/Art/Cards/Frames/card_frame_rare.png

**Status:** DELIVERED; since 2026-10-20 the fallback only - every card screen draws Asset 08b (Rare in
blue), and `CardFrameArt` falls back to this file if 08b is missing.

Prompt:

Create a 2D card frame for the Rare rarity of a passive upgrade card in a sci-fantasy top-down roguelite. The structure should match a shared family with the Common frame but feel more valuable through stronger energy detailing, cleaner lines and a richer accent color. Keep the illustration window and UI overlay zones highly readable. Transparent background, no text, no icon, no embedded card art.

### Asset 09 - Card Frame Epic

Target: Assets/Art/Cards/Frames/card_frame_epic.png

**Status:** DELIVERED and wired.

Prompt:

Create a 2D card frame for the Epic rarity of a passive upgrade card in a stylized sci-fantasy roguelite. The frame should feel powerful and aspirational without becoming visually noisy. Use higher-contrast materials, richer glow accents and a distinct silhouette from lower rarities while preserving the same layout family. Transparent background, no text, no icon, no illustration inside the frame.

### Asset 10 - Card Frame Legendary

Target: Assets/Art/Cards/Frames/card_frame_legendary.png

**Status:** DELIVERED; since 2026-10-20 the fallback only - every card screen and the relic reveal draw
Asset 10b (Legendary in amber-gold), and `CardFrameArt` falls back to this file if 10b is missing.

Prompt:

Create a 2D card frame for the Legendary rarity of a passive upgrade card in a top-down sci-fantasy roguelite. The frame should feel extremely important, rare and build-defining, with strong contrast, luminous energy architecture and a ceremonial but still readable structure. Maintain a clean illustration area and clear UI overlay zones. Transparent background, no text, no icon, no embedded artwork.

### Asset 11 - Card Tag Icon Sheet

Target: Assets/Art/Cards/Icons/card_tag_icon_sheet.png

**Status:** DELIVERED and wired. Rows 1-2 of the 4 x 3 sheet in Asset 108, which adds a third row.

Unity Import Note:

Die Datei bleibt als ein gemeinsames Sheet erhalten und wird in Unity als Multiple Sprite importiert und dort in einzelne Icons gesliced. Physisch getrennte Einzeldateien sind dafür nicht erforderlich.

Prompt:

Create a unified 2D icon sheet for the core card tags of a sci-fantasy defense roguelite: Weapon, Projectile, Tower, Resource, Status Effect, Burn, Freeze and Critical. Each icon must be readable at small size, visually consistent, simple in silhouette and optimized for UI use. Use transparent background, even spacing, and a shared line and shape language. Avoid text labels inside the asset.

### Asset 34 - Card Reward Choice Panel

Target: Assets/Art/UI/HUD/card_reward_choice_panel.png

**Status:** DELIVERED and wired.

Prompt:

Create a wide 2D reward-selection panel for a controller-first sci-fantasy roguelite. The asset should support a title row, resource summary, three side-by-side card choices and a footer description area, with enough inner contrast that white or pale text remains readable. It should feel more like a deliberate reward or drafting surface than a generic menu frame. Use the existing Heartforge language of steel-blue structure, subtle industrial wear and warm energy accents. Deliver it as a scalable 9-slice-compatible UI panel with transparent background outside the panel and no baked text.

### Asset 108 - Card Tag Icon Sheet, Third Row

Target: Assets/Art/Cards/Icons/card_tag_icon_sheet_2.png (delivered as its own file)

**Status:** DELIVERED and wired (2026-09-30). It arrived as a separate 911 x 911 file with the four
icons in one row rather than as a third row of the first sheet, so it has its own sheet asset,
`SpriteSheet_CardTagIcons2`, with a square named cell per icon; `CardTagIconAtlas` takes Poison,
Shock, Support and Summon from it. The first sheet is unchanged.

Delivery note: generate only the four new icons as one 4 x 1 strip, then paste it under the current
sheet so rows 1 and 2 stay exactly as they are. The current sheet is 1088 x 606 (cells 272 x 303),
so the strip should be 1088 x 303 and the finished sheet 1088 x 909. Keep the old file as
`be_card_tag_icon_sheet.png` when replacing it. The order must stay Poison, Shock, Support, Summon,
matching `CardTagType`.

Needed because:

A Poison card under the generic Status Effect icon reads as a Burn or Freeze card, and the four
support cards and the drone had no icon of their own at all. The icons are how a player reads a
card before its text (C4, recommendation 1).

Prompt:

Create a 2D UI icon strip of four icons in a single row with even spacing, for the card tags of a sci-fantasy defense roguelite, matching an existing icon set that uses a shared line and shape language, bold simple silhouettes and a restrained palette. The four icons, left to right: Poison - a single droplet inside a small hazard ring, acid yellow-green (clearly yellower than the healing green used elsewhere); Shock - a short forked lightning bolt between two small nodes, pale electric blue; Support - a shield outline with a small plus inside it, warm teal; Summon - a small hovering drone seen from above with two rotor arms, cool steel with a cyan eye. Each icon must read at 32 pixels, sit centred in its own square cell, and stay consistent in stroke weight and lighting with the others. Transparent background, no text, no frames, no labels.

### Asset 119 - Card Tag Icon, Bleed

Target: a fifth named cell `bleed` in Assets/Art/Cards/Icons/card_tag_icon_sheet_2.png, plus that cell
on `SpriteSheet_CardTagIcons2`. Corrected 2026-12-05: the sheet is 911 x 911 with the four icons in one
row across its full width (cells 190 to 235 px), so there is no 303 x 303 space right of Summon; the
icon goes into the empty band below the row (placement in "Open art, ready to generate").

Prompt also in 'Open art, ready to generate'.

**Status:** DELIVERED 2026-12-05 from Gemini and wired. The source is
`pictures/asset119_card_tag_bleed_gemini.jpg` (a red serrated knife and a drop on a baked checkerboard).
Cut out, scaled to 151 x 182 and placed centred in the box x 360 to 550, y 620 to 810 (from the top)
of `card_tag_icon_sheet_2.png`, mirrored to StreamingAssets. `SpriteSheet_CardTagIcons2` has the cell
`bleed` (`_pixelRect` x 360, y 101, 190 x 190, y from the bottom), which `CardTagIconAtlas` finds by
name. The crimson tint in `StatusRowView` is gone. The old sheet is kept as
`be_card_tag_icon_sheet_2.png`.

Needed because: Bleed is the fourth status (`Specs/DIY/STATUS_EFFECTS_2026-11-12.md`), and the
status row over every enemy shows Burn, Poison and Bleed side by side - a borrowed icon is the one
that does not read.

Prompt:

Create a single 2D UI icon centered in a 303x303 pixel square cell, for the card tag of a sci-fantasy defense roguelite, matching an existing icon set that uses a shared line and shape language, bold simple silhouettes, and a restrained palette. The icon: Bleed - a short serrated blade edge with one falling droplet, deep crimson (#DB1F3D), clearly darker and redder than the orange-red used for Burn, stylized and clean, not a gore image. The icon must read at 32 pixels and stay consistent in stroke weight and lighting with the set. Transparent background, no text, no frames, no labels.

---

## In-run HUD and panels

### Asset 05 - HUD Frame Panel

Target: Assets/Art/UI/HUD/hud_frame_panel.png

**Status:** DELIVERED and wired.

Prompt:

Create a modular 2D HUD frame panel for a top-down action-defense roguelite. It should support health, Core status, wave status and resource display, using a clean industrial sci-fantasy interface language that feels purposeful and readable during heavy combat. The frame must work as a scalable panel with transparent inner area and minimal visual noise. Use subtle metallic structure, faint energy accents, and strong edge readability. No text, no icons, transparent background.

### Asset 12 - Primary Resource Icon

Target: Assets/Art/Resources/resource_primary_icon.png

**Status:** DELIVERED and wired.

Prompt:

Create a primary run-resource icon for a top-down sci-fantasy roguelite. The icon should look collectible, valuable and immediately distinct from health, ammo or generic coins. Combine industrial energy-core language with a compact readable silhouette suitable for HUD, pickups and shop pricing. Transparent background, no text, no number overlays.

### Asset 27 - Wave Banner UI

Target: Assets/Art/UI/HUD/wave_banner.png

**Status:** DELIVERED and wired.

Prompt:

Create a 2D UI banner for wave start, elite warning and boss warning in a controller-first top-down roguelite. The asset should feel urgent and ceremonial without taking too much screen space. Design it as a scalable UI piece with room for dynamic text overlays. Use strong contrast and a sci-fantasy industrial language. Transparent background outside the banner shape, no baked words.

### Asset 33 - Gameplay Modal Frame

Target: Assets/Art/UI/HUD/gameplay_modal_frame.png

**Status:** DELIVERED and wired.

Prompt:

Create a medium-sized modular 2D modal frame for gameplay overlays in a sci-fantasy defense roguelite. This frame is used for pause, run failed and start-of-wave confirmation overlays, so it must fit centered title text and two to four short lines of instructions without crowding. Match the established Heartforge industrial-energy language with clean steel-blue paneling, pale metallic edges, restrained amber energy seams and strong contrast for dark text over a bright inner surface. Support 9-slice scaling, transparent background outside the frame, no baked text, no icons.

### Asset 41 - Shop Offer Panel

Target: Assets/Art/UI/HUD/shop_offer_panel.png

**Status:** DELIVERED and wired.

Prompt:

Create a wide 2D shop panel for a controller-first sci-fantasy defense roguelite. The panel should feel like a controlled purchase space distinct from the reward screen, with room for a title, wallet summary, three horizontally arranged offers and a short footer hint. Use the existing Heartforge industrial-energy language with steel-blue framing, restrained amber accents, readable inner contrast and low visual noise. Deliver it as a scalable 9-slice-compatible UI panel with transparent background outside the panel shape and no baked text.

### Asset 42 - Shop Price Chip

Target: Assets/Art/UI/HUD/shop_price_chip.png

**Status:** DELIVERED and wired.

Prompt:

Create a compact 2D price chip for shop offers in a top-down sci-fantasy roguelite. It should frame a short cost label or icon cleanly, remain readable at small UI scale and visually communicate value without overpowering the offer card itself. Match the Heartforge UI language with industrial framing, subtle metallic structure and a warm accent seam suited for pricing. Transparent background, no baked numbers, scalable for UI reuse.

### Asset 43 - Shop Tower Upgrade Icon

Target: Assets/Art/UI/HUD/shop_tower_upgrade_icon.png

**Status:** DELIVERED and wired.

Needed because:

`ShopOfferType.TowerUpgrade` (2026-09-07) reuses the same Common/Rare/Epic/Legendary card-rarity frame as Card offers for its shop slot, since `ShopPresenter` currently has no distinct visual identity for a non-Card offer type. Without this icon, a Tower Upgrade offer is visually indistinguishable from a plain Common card in the shop, which risks reading as a weak card rather than a tower purchase. This icon is meant to sit in the slot's existing frame corner (matching Asset 42's chip scale) as a small type badge, not replace the frame.

Regenerate note (2026-09-08): the first generation came back as 1354x738 (wide) instead of square; code now sets `preserveAspect` on the badge as a safety net, but a square source still reads cleaner at 40x40 UI scale. Lead the prompt explicitly with the aspect-ratio constraint below.

Prompt:

1:1 square aspect ratio, exactly equal width and height, do not output a wide or landscape canvas. Create a small 2D badge icon representing a "Tower Upgrade" shop offer in a top-down sci-fantasy defense roguelite, distinct from a card icon. Combine a compact tower silhouette with a clear upward arrow or ascending-chevron motif to read as "upgrade" at a glance, even at small UI scale. Match the Heartforge UI language: steel-blue structure, restrained amber-gold energy accent, clean industrial framing, strong silhouette. Transparent background, no text, no card-frame shape, optimized to sit as a small corner badge over a shop offer slot.

### Asset 90 - Weapon Loadout Slot Frame

Target: Assets/Art/UI/HUD/weapon_slot_frame.png

**Status:** DELIVERED and wired.

Needed because:

WeaponLoadout.md puts six weapon slots on screen during combat. Each needs a compact frame that supports a cooldown sweep drawn over it and reads clearly as empty when it holds nothing.

Prompt:

1:1 square aspect ratio, exactly equal width and height, do not output a wide or landscape canvas, and do not add a white or colored page background - the canvas outside the artwork must be fully transparent (alpha 0), not white. Create a compact square 2D UI slot frame for a weapon loadout bar in a top-down sci-fantasy roguelite. Thin bevelled border with a flat, dark, empty interior, designed so a weapon icon sits inside it and a radial cooldown sweep can be drawn over the whole slot without fighting the frame. An empty slot must look deliberately empty rather than broken, so keep the interior clean and evenly toned. Match the established Heartforge UI language: steel-blue structure, pale metallic edges, restrained amber-gold energy accents, clean industrial framing, strong silhouette. Transparent background, no text, readable at small UI scale.

### Asset 91 - Weapon Set Bonus Tier Pips

Target: Assets/Art/UI/HUD/weapon_set_tier_pips.png

**Status:** DELIVERED and wired.

Needed because:

Set bonuses run through five named tiers (Paired, Aligned, Focused, Synchronised, Perfected). The combat HUD shows them as pips rather than text, so they need five escalating states.

Prompt:

Create a 2D icon sheet containing exactly five small pip shapes in a single row, escalating in visual weight from the first to the fifth, for a weapon set-bonus indicator in a sci-fantasy roguelite. The first should read as a faint mark and the fifth as a fully charged emblem, with the three between forming an obvious progression. Each pip must be legible at roughly 16 pixels and must read as a rank rather than as a quantity. Match the established Heartforge UI language: steel-blue structure, pale metallic edges, restrained amber-gold energy accents, clean industrial framing, strong silhouette. Transparent background, no text, readable at small UI scale.

### Asset 92 - Alloy Currency Icon

Target: Assets/Art/Resources/resource_alloy_icon.png

**Status:** DELIVERED and wired.

Needed because:

Upgrades.md introduces Alloy as the third currency. It must be instantly distinguishable from Scrap (the in-run currency) and from Skill Points, because all three can appear in the same menu.

Prompt:

1:1 square aspect ratio, exactly equal width and height, do not output a wide or landscape canvas, and do not add a white or colored page background - the canvas outside the artwork must be fully transparent (alpha 0), not white. Create a 2D currency icon for a permanent between-runs upgrade currency called Alloy in a sci-fantasy defense roguelite. A refined ingot or layered plate motif with a cool metallic sheen and a single warm energy seam. It must be immediately distinguishable in silhouette from a scrap-salvage icon and from a crystalline skill-point icon, since all three can appear in one menu at once. Compact, collectible-looking, readable at HUD scale. Match the established Heartforge UI language: steel-blue structure, pale metallic edges, restrained amber-gold energy accents, clean industrial framing, strong silhouette. Transparent background, no text, readable at small UI scale.

### Asset 93 - Skill Point Icon

Target: Assets/Art/Resources/resource_skill_point_icon.png

**Status:** DELIVERED and wired.

Needed because:

The second currency needs its own icon, distinct from both Scrap and Alloy.

Prompt:

1:1 square aspect ratio, exactly equal width and height, do not output a wide or landscape canvas, and do not add a white or colored page background - the canvas outside the artwork must be fully transparent (alpha 0), not white. Create a 2D currency icon for a permanent character-progression currency called Skill Points in a sci-fantasy defense roguelite. A faceted crystalline shard with an inner glow, cool and arcane rather than industrial, so it contrasts with a metallic alloy ingot and a rough scrap salvage icon. Compact silhouette, readable at HUD scale. Match the established Heartforge UI language: steel-blue structure, pale metallic edges, restrained amber-gold energy accents, clean industrial framing, strong silhouette. Transparent background, no text, readable at small UI scale.

### Asset 94 - Core Repair Prompt Icon

Target: Assets/Art/UI/HUD/core_repair_icon.png

**Status:** DELIVERED and wired.

Needed because:

The Core is repairable by standing near it and pressing Interact during an Intermission. That affordance needs an icon that appears above the Core, distinct from the tower-build prompt.

Prompt:

1:1 square aspect ratio, exactly equal width and height, do not output a wide or landscape canvas, and do not add a white or colored page background - the canvas outside the artwork must be fully transparent (alpha 0), not white. Create a 2D interaction prompt icon for repairing a damaged energy core in a top-down sci-fantasy defense roguelite. A wrench or weld-spark motif fused with a core-energy glyph, reading unmistakably as restore rather than as build or upgrade. It will float above the Core in the world, so it needs a strong silhouette against a busy arena floor. Match the established Heartforge UI language: steel-blue structure, pale metallic edges, restrained amber-gold energy accents, clean industrial framing, strong silhouette. Transparent background, no text, readable at small UI scale.

### Asset 95 - Factory Chain Tier Indicator

Target: Assets/Art/UI/HUD/factory_chain_tier_indicator.png

**Status:** DELIVERED and wired - FactoryChainIndicatorPresenter. Re-audited 2026-09-30; the old 'not wired' line predated the node graph (2026-09-28/29).

Needed because:

Vision Section 5.5 requires the player be able to recognise that a system is working. Production chains now climb tiers, and the Amplifier currently pays out invisibly. This indicator is what makes the chain's state legible during an Intermission.

Prompt:

Create a horizontal 2D UI indicator for a production-chain tier in a sci-fantasy defense roguelite: a short row of four linked conduit segments that fill progressively from left to right as the chain advances. Unfilled segments must read as dormant-but-present rather than absent, so the player can see how much chain is still to be earned. Designed to be tinted at runtime for filled and unfilled states from the same art. Match the established Heartforge UI language: steel-blue structure, pale metallic edges, restrained amber-gold energy accents, clean industrial framing, strong silhouette. Transparent background, no text, readable at small UI scale.

### Asset 99 - Tower Info Card Frame

Target: Assets/Art/UI/HUD/tower_info_card_frame.png

**Status:** DELIVERED, **no longer referenced** since 0.3.1 (playtest 2026-12-09, C4): the build browser now
builds its tower cards with `CardFaceBuilder` like the reward and shop cards, so nothing loads this frame. Kept
on disk (with `be_tower_info_card_frame.png`, the hand-cleaned original of 2026-10-07); no re-render needed.

Needed because:

Choosing between four towers previously meant remembering their stats. The build selection now shows cost, damage per second, range, and what each tower is strong and weak against. That needs a frame that holds a heading, a stat row and two short lines without crowding.

Prompt:

Create a compact 2D UI info card frame for a top-down sci-fantasy defense roguelite, used to describe a buildable tower during a planning phase. It must hold a title row, a short row of numeric stats, and two short body lines, with clear internal separation between those three zones so the eye lands on the stats first. Support 9-slice scaling, keep the inner surface bright enough for dark text, and keep the whole thing small enough to sit near the bottom of the screen without covering the arena. Match the established Heartforge language: steel-blue structure, pale metallic edges, restrained amber-gold energy accents, clean industrial framing, strong silhouette. Transparent background, no text.

---

## Main menu and progression

*Notes from the "Skill Tree, Weapon Loadout, Currencies and Factory Tiers (2026-09-21)" batch:*

These cover the systems added by the owner decisions of 2026-09-21, specified in
[SkillTree.md](../Specs/SkillTree.md), [WeaponLoadout.md](../Specs/WeaponLoadout.md) and
[Upgrades.md](../Specs/Upgrades.md).

Two things separate this batch from every earlier one. First, it is almost entirely **UI art**,
so the global "flat top-down gameplay view" framing does not apply - these are interface pieces
and should be judged on legibility at small scale. Second, several of them are **state-bearing**:
one piece of art has to read correctly when tinted for three or four different states, because
drawing separate art per state multiplies the asset count for no gain.

The three currency icons are the highest-risk set in the whole project for a readability mistake.
Scrap, Skill Points and Alloy can appear in a single menu, and if two of them are confusable the
player cannot tell what they are spending. They must differ in silhouette, not only in colour.

### Asset 01 - MainMenu Background

Target: Assets/Art/UI/MainMenu/mainmenu_background.png

**Status:** DELIVERED and wired.

Prompt:

Create a wide 2D title-screen background for a top-down sci-fantasy action roguelite that blends deck builder, tower defense and factory themes. The scene should show a defended central Core platform in the distance, modular towers, subtle production-chain pipes or energy conduits, and a surrounding arena silhouette. Keep it clearly readable behind menu UI, with the visual focus centered slightly below the logo area. Use a stylized painterly look with optional 2.5D depth cues through layered foreground and background elements, soft atmospheric fog, and URP-friendly lighting logic. Color palette: steel blue, warm amber energy, dark slate, muted copper. No characters in close-up, no readable text, no photorealism, transparent UI-safe negative space in the middle-left area.

### Asset 02 - MainMenu Logo

Target: Assets/Art/UI/MainMenu/heartforge_logo.png

**Status:** DONE, wired (checked 2026-12-01: HEART / FORGE stacked, the amber crystal in a segmented
ring as the O, transparent background, 1088 × 606, mirrored in StreamingAssets). The "stand-in" note of
2026-11-09 was stale; the owner confirmed no logo is missing.

Prompt:

Design a logo for the game title "Heartforge", set as two stacked words HEART and FORGE with a glowing amber energy crystal in a segmented metal ring as the O of FORGE, for a stylized top-down sci-fantasy defense roguelite. The logo should feel bold, memorable and slightly industrial, combining energy-core motifs with modular mechanical framing. Use clean shapes, strong readability at large and medium sizes, and subtle depth through layered 2D shading rather than true 3D extrusion. Palette should coordinate with steel blue, ember orange and pale metallic highlights. Deliver a transparent-background logo asset only, no mockup, no background scene, no extra subtitle.

### Asset 03 - MainMenu Primary Button Frame

Target: Assets/Art/UI/MainMenu/button_primary_frame.png

**Status:** DELIVERED and wired.

Prompt:

Create a modular 2D UI button frame for the main menu of a controller-first sci-fantasy Unity game. The frame should support 9-slice scaling, have a clear central content area, and communicate interactive weight without looking bulky. Style: clean industrial fantasy panel with soft energy seams and subtle metallic wear. The silhouette should be easy to distinguish when focused or idle. Use transparent background, no text, no icon, no decorative clutter that would hurt readability.

### Asset 04 - MainMenu Focus Marker

Target: Assets/Art/UI/MainMenu/focus_marker.png

**Status:** DELIVERED and wired.

Prompt:

Create a 2D controller-focus marker for menu navigation in a top-down sci-fantasy roguelite. The asset should feel precise, energetic and readable from a distance, working as a highlight around or beside a selected menu entry. Use a bright accent color that contrasts with dark menu panels, with a subtle animated-ready energy motif but no baked motion blur. Transparent background, clean silhouette, no text.

### Asset 29 - MainMenu Route Panel Frame

Target: Assets/Art/UI/MainMenu/route_panel_frame.png

**Status:** DELIVERED and wired (2026-10-01). Every main-menu route panel (New Run, Records, Profile,
Quit) uses it through `MainMenuSkinData._routePanelFrameTexture`, tinted darker so the light
labels keep their contrast on its steel-blue body.

Prompt:

Create a large modular 2D overlay panel frame for the main menu of a controller-first sci-fantasy roguelite. This frame is used for New Run confirmation, Quit confirmation, Settings overlay content and Meta Progression overview panels. It must support 9-slice scaling, preserve a strong readable inner content area for multiple text blocks, and feel more substantial than a standard button frame without becoming heavy or ornate. Use the same industrial-energy visual language as the existing main menu art: steel blue structure, pale metallic edges, restrained amber energy seams, subtle wear, high readability, transparent background outside the panel shape, no text, no icon.

### Asset 30 - MainMenu Glyph Hint Capsule

Target: Assets/Art/UI/MainMenu/glyph_hint_capsule.png

**Status:** DELIVERED and wired (2026-10-01). The sheet holds one large and three small capsules; the
main-menu glyph hints use the first small one (`MainMenuSkinData._glyphHintCapsuleRect`).

Prompt:

Create a compact modular 2D UI capsule panel for main menu controller hints in a top-down sci-fantasy roguelite. The asset should support short glyph-and-label pairs like Confirm, Cancel and Navigate, work well in a horizontal hint bar, and remain highly legible at small to medium UI scale. Match the established Heartforge menu language with clean industrial framing, subtle energy accents, low visual noise and strong contrast against darker backgrounds. The asset must support 9-slice scaling, have a transparent background, and contain no baked text or symbols.

### Asset 85 - Skill Tree Key Node Frame

Target: Assets/Art/UI/SkillTree/skill_node_key_frame.png

**Status:** DELIVERED and wired - SkillTreeGraphPresenter (key nodes). Re-audited 2026-09-30; the old 'not wired' line predated the node graph (2026-09-28/29).

Needed because:

SkillTree.md's Key Nodes are the large, build-defining entries in each branch. They need a frame that reads as substantially more important than a Sub Node at a glance, and that supports three states through tinting alone: locked, affordable, purchased.

Prompt:

1:1 square aspect ratio, exactly equal width and height, do not output a wide or landscape canvas, and do not add a white or colored page background - the canvas outside the artwork must be fully transparent (alpha 0), not white. Create a large hexagonal 2D UI node frame for a skill tree in a sci-fantasy defense roguelite. It must read as the anchor of a cluster: a heavy outer rim with a deep inset centre that leaves room for an icon, and small connector nubs at the six vertices where links to sub-nodes attach. Keep the interior flat and low-contrast so an icon placed inside stays readable, and keep the rim distinctive enough that the same shape tinted three different ways still reads as locked, available and owned. Match the established Heartforge UI language: steel-blue structure, pale metallic edges, restrained amber-gold energy accents, clean industrial framing, strong silhouette. Transparent background, no text, readable at small UI scale.

### Asset 86 - Skill Tree Sub Node Frame

Target: Assets/Art/UI/SkillTree/skill_node_sub_frame.png

**Status:** DELIVERED and wired - SkillTreeGraphPresenter (sub nodes). Re-audited 2026-09-30; the old 'not wired' line predated the node graph (2026-09-28/29).

Needed because:

Sub Nodes are the small, rankable modifiers that fan around a Key Node. They must be instantly subordinate to the Key Node frame and must not compete with it for attention.

Prompt:

1:1 square aspect ratio, exactly equal width and height, do not output a wide or landscape canvas, and do not add a white or colored page background - the canvas outside the artwork must be fully transparent (alpha 0), not white. Create a small circular 2D UI node frame for a skill tree in a sci-fantasy defense roguelite, designed to sit around a larger hexagonal key node. Simple ring with a shallow inset centre and a single connector nub. It must read as clearly smaller and lighter than the key node frame even when both are scaled to the same size on screen - the difference has to be in the shape language, not just the dimensions. Match the established Heartforge UI language: steel-blue structure, pale metallic edges, restrained amber-gold energy accents, clean industrial framing, strong silhouette. Transparent background, no text, readable at small UI scale.

### Asset 87 - Skill Tree Link Segment

Target: Assets/Art/UI/SkillTree/skill_link_segment.png

**Status:** DELIVERED and wired - SkillTreeGraphPresenter (links). Re-audited 2026-09-30; the old 'not wired' line predated the node graph (2026-09-28/29).

Needed because:

The tree draws links between a Key Node and its Sub Nodes, and between prerequisite Key Nodes. A single tileable segment lets any link length be drawn without per-link art.

Prompt:

Create a short horizontal 2D UI connector segment for a skill tree, designed to tile end-to-end along a straight line of any length without visible seams. A slim conduit with a faint energy channel running down its centre, flat ends so repeats butt together cleanly. It must read as inert when tinted dark and as energised when tinted bright, since the same art is used for both an unearned and an earned link. Match the established Heartforge UI language: steel-blue structure, pale metallic edges, restrained amber-gold energy accents, clean industrial framing, strong silhouette. Transparent background, no text, readable at small UI scale.

### Asset 88 - Ascension Rank Badge

Target: Assets/Art/UI/SkillTree/ascension_rank_badge.png

**Status:** DELIVERED and wired.

Needed because:

Ascension is the endless track past a completed skill tree. It needs one badge that can carry a rank number and that reads as prestige rather than as another purchasable node.

Prompt:

1:1 square aspect ratio, exactly equal width and height, do not output a wide or landscape canvas, and do not add a white or colored page background - the canvas outside the artwork must be fully transparent (alpha 0), not white. Create a 2D prestige badge for the endless post-completion progression track of a sci-fantasy defense roguelite. A radiant layered medallion with a clear flat centre for a rank number to be drawn over at runtime. It should feel earned and ceremonial, distinctly more valuable than any skill node frame, without becoming so busy that a two- or three-digit number placed on it stops being readable. Match the established Heartforge UI language: steel-blue structure, pale metallic edges, restrained amber-gold energy accents, clean industrial framing, strong silhouette. Transparent background, no text, readable at small UI scale.

### Asset 89 - Skill Branch Icon Sheet

Target: Assets/Art/UI/SkillTree/skill_branch_icon_sheet.png

**Status:** DELIVERED and wired.

Needed because:

Four branches (Combat, Construction, Industry, Command) each need an identifying icon for the branch selector. One sheet keeps them visually consistent.

Prompt:

Create a unified 2D icon sheet containing exactly four icons in a single row, evenly spaced, for the four skill branches of a sci-fantasy defense roguelite: Combat (a weapon or strike motif), Construction (a tower or scaffold motif), Industry (a gear or conduit motif) and Command (a banner or command-node motif). Each icon must be readable at small size, share one line and shape language, and be distinguishable from the other three in silhouette alone. Match the established Heartforge UI language: steel-blue structure, pale metallic edges, restrained amber-gold energy accents, clean industrial framing, strong silhouette. Transparent background, no text, readable at small UI scale.

### Asset 100 - Character Select Portrait Frame

Target: Assets/Art/UI/SkillTree/character_portrait_frame.png

**Status:** DELIVERED and wired - SkillTreeGraphPresenter (the portrait beside the graph). Re-audited 2026-09-30; the old 'not wired' line predated the node graph (2026-09-28/29).

Needed because:

Each playable character now has its own skill tree and is levelled separately, so the skill tree route needs a character selector. One frame, reused per character, with room for a level number.

Prompt:

1:1 square aspect ratio, exactly equal width and height, do not output a wide or landscape canvas, and do not add a white or colored page background - the canvas outside the artwork must be fully transparent (alpha 0), not white. Create a 2D portrait frame for a character selector in a sci-fantasy defense roguelite. A rounded-square frame with a heavy lower band where a character name and level number can be drawn over it at runtime, and a clean inner window for the portrait. It must read as selected or unselected purely through tinting, since one piece of art serves both states. Match the established Heartforge language: steel-blue structure, pale metallic edges, restrained amber-gold energy accents, clean industrial framing, strong silhouette. Transparent background, no text.

---

---

## Tutorial

### Asset 06 - Tutorial Prompt Panel

Target: Assets/Art/UI/Tutorial/tutorial_prompt_panel.png

**Status:** DELIVERED and wired (2026-10-01). The tutorial beat panel (`TutorialBeatCanvas` in the
`OverlayCanvas` scene) draws with it, nine-sliced from its opaque area; `TutorialBeatPresenter`.

Prompt:

Create a tutorial prompt panel for a controller-first top-down Unity roguelite. The panel should be compact, highly readable and non-intrusive, designed to float over gameplay without blocking the arena. Use a stylized sci-fantasy UI treatment with clean corners, soft glow accents and obvious content hierarchy. The asset must support 9-slice scaling and localized text. Transparent background outside the panel shape, no baked words or icons.

### Asset 28 - Tutorial Glyph Strip

Target: Assets/Art/UI/Tutorial/tutorial_glyph_strip.png

**Status:** DELIVERED and wired (2026-10-01). Five tiles - Move, Confirm, Cancel, Fire, Interact - each
with the pad and the keyboard glyph, sliced by `SpriteSheet_TutorialGlyphs`; the beat panel shows
the Confirm tile.

Prompt:

Create a clean icon strip for controller and keyboard hints used in a Unity top-down roguelite tutorial. Include a neutral presentation style that matches a sci-fantasy interface and supports later mapping to Confirm, Cancel, Move, Fire and Interact actions. The asset should be highly legible at small size, use transparent background and avoid decorative clutter.

## Steam store and library

*Notes from the "Steam page (2026-10-12)" batch:*

Art for Steam, not for the game: it lives in `Docs/Steam/store_art/`, and
`Tools/build_store_art.py` crops and sizes it into every capsule (`Docs/Steam/STEAMWORKS_GUIDE.md`,
2.8). Until these exist, the capsules are drafts built from the main-menu background and the logo. Steam's rules: capsules show artwork and the game's name only - no
quotes, awards or banners; the library hero carries no text or logo. So the key art itself must
have **no text and no logo** - the script adds the logo where Steam wants it.

### Asset 114 - Key Art, Landscape

Target: Docs/Steam/store_art/source/key_art_landscape.png

**Status:** DELIVERED 2026-10-16 (1376 x 768, not the 3840 x 2160 asked for) · **NOT YET USED** - the
capsules on Steam are still built from `mainmenu_background.png`. Next: `python Tools/build_store_art.py
Docs/Steam/store_art/source/key_art_landscape.png Docs/Steam/store_art/source/key_art_portrait.png`,
then upload the capsules again. At this size the 3840 x 1240 library hero stays upscaled (~2.8x).

Prompt:

Create a wide, high-resolution key art illustration (3840 x 2160) for a sci-fantasy industrial defense roguelite called Heartforge, in the same painted, slightly stylized look as its main menu: a glowing amber Core crystal standing on a circular steel-blue platform in a vast, foggy industrial chasm, ringed by four defensive towers (a ballista turret, a mortar, a sentinel post, a relay pylon), amber energy conduits running across the platform. A lone armored defender figure stands in front of the Core, weapon raised toward a wave of rusted machines climbing out of the fog at the edges of the platform; amber muzzle light and sparks, cold blue-grey fog, strong silhouette, the Core the brightest point. Keep the Core and the defender in the right-centre two thirds and leave calm fog or sky in the left third and the top fifth for a logo. No text, no logo, no watermark, no UI.

### Asset 115 - Key Art, Portrait

Target: Docs/Steam/store_art/source/key_art_portrait.png

**Status:** DELIVERED 2026-10-16 (848 x 1264) · **NOT YET USED** - the vertical and library capsules
are still portrait crops of the menu art; the build_store_art.py call under Asset 114 uses both.

Prompt:

Create a tall key art illustration (1800 x 2700) of the same scene as Heartforge's landscape key art: the glowing amber Core crystal on its steel-blue platform with towers around it, the armored defender in the foreground with weapon raised, rusted machines climbing out of the fog below, painted and slightly stylized, cold blue-grey fog and amber light. Compose vertically: the Core in the middle third, the defender in the lower-middle, and clear fog or dark sky across the top quarter for a logo. No text, no logo, no watermark, no UI.

### Asset 116 - Game Icon

Target: Docs/Steam/store_art/source/game_icon_1024.png

**Status:** DELIVERED 2026-10-16 (1024 x 1024) · **NOT YET USED** - the exe still shows Unity's icon,
and the Steam app icon and shortcut icon are cut from the logo's crystal. Next: Unity *Player Settings >
Icon*, the 184 x 184 app icon and the 256 px `.ico` for Steam from this file, and upload both. It is
also the frame every achievement icon prompt (Asset 117) copies.

Prompt:

Create a square app icon (1024 x 1024) for a game called Heartforge: the amber Core crystal from its logo inside an octagonal steel-blue frame with copper rivets, a soft amber glow, a dark slate background, bold and readable at 32 x 32 pixels. No text, no letters, no watermark.

### Asset 117 - Achievement Icon Set

Target: Docs/Steam/achievement_icons/source/<API name>.png (1024 x 1024 each, 45 pictures)

**Status:** **45 of 45 DELIVERED**. The first 40 (2026-10-18/20) are **UPLOADED** to Steamworks
(2026-10-20; the publish diff showed only the `stats` section, icons only) - live once the owner
publishes. The five Endless icons (`ACH_ENDLESS_5/10/20/50/100`, 2026-11-18) were generated from their
prompt pages through OmniRoute (`antigravity/gemini-3.1-flash-image`) and checked at 64 px; they are
built into the 256 x 256 pairs and **not in Steamworks yet** - they go up with the Endless build. `ACH_CLEAR_VANGUARD`'s first prompt was refused as third-party content and reworded without
any figure; `ACH_FAST_CLEAR` was redone (the first picture showed an elite head). `Tools/build_achievement_icons.py`
uses a delivered picture instead of the draft as soon as `source/<API>.png` exists, and makes both
256 x 256 JPGs from it - so only the unlocked picture has to be generated.

**Prompts: one file per icon in [`Docs/AI/AchievementIconPrompts/`](AchievementIconPrompts/README.md)**
(owner 2026-10-18: the earlier single prompt with a `[SUBJECT]` slot and a subject list per group did
not give the right pictures). Each file is a complete prompt: the octagonal steel-blue frame with copper
rivets of the game icon (Asset 116), the painted style of the key art (Assets 114/115), a thin glow in
the group's colour inside the frame, and exactly one concrete subject - no text and no numbers in any of
them. The README there tracks which of the 40 are delivered. The subjects live in
`Tools/achievements.json`; `Tools/build_achievement_prompts.py` rewrites the files from it.

## Reward and Shop readability (2026-10-20)

`Specs/DIY/REWARD_SHOP_READABILITY_2026-10-19.md`, decision P5-1 (owner 2026-10-20: all
recommendations). One rarity colour language - grey, blue, violet, amber-gold - and one icon per
effect on the card face. All three are read through `Assets/Scripts/UI/Cards/CardArt.cs`.

### Asset 118 - Card Stat Icon Sheet

Target: Assets/Art/Cards/Icons/card_stat_icon_sheet.png (4 x 4 grid, square cells)

**Status:** DELIVERED 2026-10-21 (911 × 911, mirrored to `StreamingAssets/Art/Cards/Icons/`) and
used in four places through `CardStatIconAtlas`: the effect lines of every card face, the skill-tree
nodes and the Progression details column (PROGRESSION_SCREEN P1/P2), and the Scrap crystal — cell 9 —
in the HUD's Economy block and every price chip (`CardStatIconAtlas.CurrencyIcon`). Seen on screen in
the autopilot captures of 2026-10-22.

Prompt:

A sprite sheet of 16 small game UI icons on a transparent background, 4 x 4 grid, each icon centred in its cell with even padding, for the sci-fantasy defence roguelite Heartforge, in the same painted style, palette and outline weight as its card tag icons. Row 1: damage (a cracked impact burst), fire rate (a bullet with speed lines), crit chance (a crosshair with a spark), crit damage (a shattered shield plate). Row 2: projectiles (three parallel bolts), pierce (an arrow through a plate), reload (a magazine with a circular arrow), tower damage (a small turret with a burst). Row 3: tower fire rate (a turret with speed lines), Scrap (the game's violet Scrap crystal, as in its resource icon), shop cost (a price tag with a gear), Core (the amber Core crystal). Row 4: health (a heart-shaped steel plate with a green cross), shield (a riveted shield), movement speed (a boot with motion streaks), drone (a small hovering drone). Readable at 24 x 24 pixels, no text, no numbers, no watermark.

### Asset 08b - Card Frame Rare, blue

Target: Assets/Art/Cards/Frames/card_frame_rare_blue.png (same 1113 x 607 canvas as Asset 08)

**Status:** DELIVERED 2026-12-05 from Gemini and wired. The source is
`pictures/asset08b_card_frame_rare_blue_gemini.jpg`, a landscape frame on a baked checkerboard. It was
cut out and rebuilt into the portrait card shape: corner caps, the top and bottom filigree plates and
the side gem plates keep one scale (0.6), only the bar segments between them were shortened (top and
bottom) or stretched (sides), and the parchment was resized to fill. Saved over the stand-in on the
same 1113 x 607 canvas (frame x 340 to 789, y 33 to 579) and in the StreamingAssets mirror. The old
recoloured stand-in is kept as `be_card_frame_rare_blue.png`. `Tools/build_card_frame_standins.py`
never overwrites it without `--force`. The frame's top band is thinner than the stand-in's, so the card
title (`CardFaceBuilder`, y 0.85 to 0.955) sat partly on the parchment; owner 2026-12-05: a dark title band.
`Tools/add_card_title_band.py` paints it over the parchment rows 80-106 only (plate and bars untouched), with
an accent line in the rarity colour, on this frame and on 10b; it reads `be_*_gemini_build.png`, so a re-run
never stacks bands.

Prompt also in 'Open art, ready to generate'.

Prompt:

The existing Rare card frame of the sci-fantasy roguelite Heartforge, same shape, size and canvas (1113 x 607, frame centred, transparent around it), with its gold corner caps and accents replaced by cool blue (#4FA3FF) gems and trim on the steel; the inner cream card face unchanged; no text, no icon, no card art.

### Asset 10b - Card Frame Legendary, amber-gold

Target: Assets/Art/Cards/Frames/card_frame_legendary_amber.png (same 1113 x 607 canvas as Asset 10)

**Status:** DELIVERED 2026-12-05 from Gemini and wired, rebuilt to portrait exactly like 08b (same
scale and placement). The source is `pictures/asset10b_card_frame_legendary_amber_gemini.jpg`. Its
orange glow outside the frame was dropped, because `CardFrameArt.ContentRect` crops at the frame edge
anyway; the glow on the parchment near the corners stays. The old stand-in is kept as
`be_card_frame_legendary_amber.png`.

Prompt also in 'Open art, ready to generate'.

Prompt:

The existing Legendary card frame of the sci-fantasy roguelite Heartforge, same shape, size and canvas (1113 x 607, frame centred, transparent around it), recoloured to polished amber-gold (#FFB347) metal with warm glowing corner gems instead of blue-violet; the dark steel and the inner cream card face unchanged; no text, no icon, no card art.

---

## Turning towers and ultrawide sides (playtest 2026-11-17)

Owner, Q13: every tower is split into a base that stays put and a head that turns to its target.
`TowerRuntimeController` looks for `tower_<name>_base.png` and `tower_<name>_head.png` beside the
existing `_topdown.png`; while they are missing the base is a plain plate and the head is the whole
`_topdown` sprite. Rules for all eight files: 1024 x 1024, transparent, top-down, the **centre of the
canvas is the pivot** the head turns around, the head's barrel points to the **right** (0 degrees),
the base has nothing that implies a direction. Same style and palette as Assets 31, 32, 44 and the
Sentinel. After delivery run `Heartforge > Validate Art Pipeline`.

### Asset 120 - Ballista Base

Target: Assets/Art/Towers/tower_ballista_base.png

**Status:** DELIVERED 2026-12-05 (Gemini, checkerboard baked in; cut out to RGBA 1024 x 1024) and wired: `TowerRuntimeController.LoadPart` finds it beside `_topdown.png`. Raw download kept as `be_<name>_gemini_raw.png` in the same folder.

Prompt:

Create the static base of the Ballista Tower for a top-down sci-fantasy defense roguelite, seen straight from above: a round, heavy steel-blue foundation plate with bolted segments, a central bearing ring where a turret will sit, and small amber status lights on its rim. Rotationally neutral - no barrel, no arrow, nothing that points. Centred on a 1024 x 1024 transparent canvas, filling about 70 percent of it, clean dark outlines, soft cel shading, no baked shadow, no text.

### Asset 121 - Ballista Head

Target: Assets/Art/Towers/tower_ballista_head.png

**Status:** DELIVERED 2026-12-05 (Gemini, checkerboard baked in; cut out to RGBA 1024 x 1024, body re-centred on the pivot) and wired: `TowerRuntimeController.LoadPart` turns it. Raw download kept as `be_<name>_gemini_raw.png`. The lamp and muzzle glow was dropped in the cut-out. Ballista: its drum sits about 2 % left of the pivot (the prongs reach the edge), and the limbs read like a crossbow pointing left; owner to judge in play.

Prompt:

Create the turning head of the Ballista Tower for a top-down sci-fantasy defense roguelite, seen straight from above: a compact crossbow-like turret with a long precise bolt rail and tensioned arms, its barrel pointing to the right. The turret's turning point is exactly the centre of a 1024 x 1024 transparent canvas, the body about 45 percent of the canvas wide; nothing below the turret (no base, no ground). Steel-blue metal, pale edges, warm amber energy in the rail, clean dark outlines, no baked shadow, no text.

### Asset 122 - Sentinel Base

Target: Assets/Art/Towers/tower_sentinel_base.png

**Status:** DELIVERED 2026-12-05 (Gemini, checkerboard baked in; cut out to RGBA 1024 x 1024) and wired: `TowerRuntimeController.LoadPart` finds it beside `_topdown.png`. Raw download kept as `be_<name>_gemini_raw.png` in the same folder.

Prompt:

Create the static base of the Sentinel Tower (a fast-firing defensive gun) for a top-down sci-fantasy defense roguelite, seen straight from above: an octagonal armoured plinth with ammunition feed housings on its sides and a central bearing ring. Rotationally neutral, nothing that points. Centred on a 1024 x 1024 transparent canvas, about 70 percent of it, steel-blue with cyan status lights, clean dark outlines, soft cel shading, no baked shadow, no text.

### Asset 123 - Sentinel Head

Target: Assets/Art/Towers/tower_sentinel_head.png

**Status:** DELIVERED 2026-12-05 (Gemini, checkerboard baked in; cut out to RGBA 1024 x 1024, body re-centred on the pivot) and wired: `TowerRuntimeController.LoadPart` turns it. Raw download kept as `be_<name>_gemini_raw.png`. The lamp and muzzle glow was dropped in the cut-out. Ballista: its drum sits about 2 % left of the pivot (the prongs reach the edge), and the limbs read like a crossbow pointing left; owner to judge in play.

Prompt:

Create the turning head of the Sentinel Tower for a top-down sci-fantasy defense roguelite, seen straight from above: a squat rotary gun turret with twin short barrels pointing to the right and a small sensor eye. Its turning point is exactly the centre of a 1024 x 1024 transparent canvas, the body about 45 percent of the canvas wide, no base. Steel-blue metal, cyan glow at the muzzles, clean dark outlines, no baked shadow, no text.

### Asset 124 - Support Base

Target: Assets/Art/Towers/tower_support_base.png

**Status:** DELIVERED 2026-12-05 (Gemini, checkerboard baked in; cut out to RGBA 1024 x 1024) and wired: `TowerRuntimeController.LoadPart` finds it beside `_topdown.png`. Raw download kept as `be_<name>_gemini_raw.png` in the same folder.

Prompt:

Create the static base of the Support Tower (a relay that strengthens nearby defences) for a top-down sci-fantasy defense roguelite, seen straight from above: a round plinth with four small emitter pylons at even angles, power conduits running to a central bearing ring. Rotationally neutral. Centred on a 1024 x 1024 transparent canvas, about 70 percent of it, steel-blue with soft cyan and amber light, clean dark outlines, no baked shadow, no text.

### Asset 125 - Support Head

Target: Assets/Art/Towers/tower_support_head.png

**Status:** DELIVERED 2026-12-05 (Gemini, checkerboard baked in; cut out to RGBA 1024 x 1024, body re-centred on the pivot) and wired: `TowerRuntimeController.LoadPart` turns it. Raw download kept as `be_<name>_gemini_raw.png`. The lamp and muzzle glow was dropped in the cut-out. Ballista: its drum sits about 2 % left of the pivot (the prongs reach the edge), and the limbs read like a crossbow pointing left; owner to judge in play.

Prompt:

Create the turning head of the Support Tower for a top-down sci-fantasy defense roguelite, seen straight from above: a dish-like projector with a single focusing lens pointing to the right, framed by two small fins. Its turning point is exactly the centre of a 1024 x 1024 transparent canvas, the body about 40 percent of the canvas wide, no base. Steel-blue metal, a cyan lens glow, clean dark outlines, no baked shadow, no text.

### Asset 126 - Mortar Base

Target: Assets/Art/Towers/tower_mortar_base.png

**Status:** DELIVERED 2026-12-05 (Gemini, checkerboard baked in; cut out to RGBA 1024 x 1024) and wired: `TowerRuntimeController.LoadPart` finds it beside `_topdown.png`. Raw download kept as `be_<name>_gemini_raw.png` in the same folder.

Prompt:

Create the static base of the Mortar Tower (slow, heavy area damage) for a top-down sci-fantasy defense roguelite, seen straight from above: a wide, low reinforced emplacement with shell racks around its edge and a big central bearing ring. Rotationally neutral. Centred on a 1024 x 1024 transparent canvas, about 75 percent of it, dark steel with orange heat accents, clean dark outlines, no baked shadow, no text.

### Asset 127 - Mortar Head

Target: Assets/Art/Towers/tower_mortar_head.png

**Status:** DELIVERED 2026-12-05 (Gemini, checkerboard baked in; cut out to RGBA 1024 x 1024, body re-centred on the pivot) and wired: `TowerRuntimeController.LoadPart` turns it. Raw download kept as `be_<name>_gemini_raw.png`. The lamp and muzzle glow was dropped in the cut-out. Ballista: its drum sits about 2 % left of the pivot (the prongs reach the edge), and the limbs read like a crossbow pointing left; owner to judge in play.

Prompt:

Create the turning head of the Mortar Tower for a top-down sci-fantasy defense roguelite, seen straight from above: a short, thick mortar tube on a swivel cradle, the tube's mouth pointing to the right, with recoil springs on both sides. Its turning point is exactly the centre of a 1024 x 1024 transparent canvas, the body about 45 percent of the canvas wide, no base. Dark steel with orange heat at the muzzle, clean dark outlines, no baked shadow, no text.

### Assets 128-132 - Stage Side Panels for 21:9

Targets: Assets/Art/Environment/Arena/stage1_side_panel.png ... stage5_side_panel.png

**Status:** DELIVERED 2026-12-05 from Gemini via /gemini-art, all five (opaque 1024 x 2048, with
StreamingAssets mirror) and wired the same day: `CreateBackdropTiles` puts one arena-high panel on each side of the
arena, repeated once up and down, over the darkened floor (seen in `wide boss 1`, all five stages). Each raw was made to tile vertically after
download (bottom 12 % cross-faded into the top, centre-cropped to 1:2, resized with wrap-around; seam
checked stacked twice); Stage 4 also had its framed top (doorway) and bottom grate band trimmed off first,
since Gemini drew a closed room twice. Raws kept as `be_stageN_side_panel_gemini_raw*.jpg` beside the
targets (Stage 1: `_v3` is the placed one). Without the file the old stand-in shows (2026-11-17, Q45): the
stage's own floor tiles beyond the walls, darkened to 60 %; they also stay beyond the panels on wider screens.

Needed because: owner Q33 - on 21:9 the sides should show the stage's surroundings, not a dark copy
of its floor.

Prompt (one per stage, swap the bracket):

A tall top-down environment strip for the sci-fantasy defense roguelite Heartforge, 1024 x 2048,
seen straight from above in the painted style of the arena tiles: the surroundings just outside an
arena wall in [Stage 1: a foundry - cooling ingot racks, chain hoists, glowing slag channels /
Stage 2: reactor depths - coolant pipes, vented housings, blue-violet glow / Stage 3: salvage fields -
scrap heaps, wrecked haulers, rust and oil / Stage 4: cryo vaults - frozen machinery, ice-crusted
crates, frost mist / Stage 5: the Core nexus - cracked energy conduits, floating debris, amber light].
Darker and lower in contrast than the playable floor so it reads as scenery, no walls at the edges,
seamless top to bottom so it can repeat vertically, no characters, no text, no UI.

### Assets 133-137 - Tower Pad Foundations, one per stage

Targets: Assets/Art/Towers/tower_pad_stage1.png ... tower_pad_stage5.png

**Status:** DELIVERED 2026-12-05 (Gemini, checkerboard baked in; cut out and clipped to the disc, RGBA
512 x 512) and wired: `TowerService.CreatePadRoot` puts one pad (1.4 units, sorting -6) under every tower
slot of the stage; no file means no pad, as before. (The old note about "a plate cut from the boundary
set" was wrong: there was no pad before, only the slot marker and the tower's stand-in base plate.)
Raw downloads: `Assets/Art/Towers/be_tower_pad_stageN_gemini_raw.png`.

Needed because: the playtest said towers look "thrown down"; a pad drawn as a real foundation that
belongs to the stage makes a built tower look placed.

Prompt (one per stage, swap the bracket):

A top-down tower foundation pad for the sci-fantasy defense roguelite Heartforge, 1024 x 1024,
transparent background, seen straight from above in the painted style of the arena: a round,
heavy plinth set into the floor with a central mounting ring where a tower base sits, built from
[Stage 1: foundry iron with soot and a warm ember glow in the seams / Stage 2: reactor steel with
coolant channels and a blue-violet glow / Stage 3: welded salvage plates and rust / Stage 4:
frost-rimmed steel with ice in the bolt holes / Stage 5: dark alloy with amber energy inlays].
Rotationally neutral, about 80 percent of the canvas, readable under a tower at gameplay scale,
clean dark outlines, no baked shadow, no text.

## Arena layouts, landmarks and barricades (TOWERS_AND_MAP, reworked 2026-11-22)

### Assets 138-142 - Stage Landmarks, one per stage

Targets: Assets/Art/Environment/Arena/stage1_landmark.png ... stage5_landmark.png

**Status:** DELIVERED 2026-12-05 (Gemini, checkerboard baked in; cut out, cropped to the art) and wired:
`StageArenaArtPresenter.CreateLandmark` keeps the raised block, its shadow and the polygon collider, and
draws the sprite as a child `LandmarkArt` over the polygon's bounds (scaled per axis, so a long sliver
such as Stage 1 layout 2's "pour line" squashes the round art; uniform fit is a one-line change if it
looks wrong). Raw downloads: `Assets/Art/Environment/Arena/be_stageN_landmark_gemini_raw.png`.

Prompt:

Create a top-down landmark for a sci-fantasy industrial arena, seen straight from above, that blocks the floor and that enemies and the player walk around:
 [Stage 1: a sunken casting pit of glowing molten iron inside a riveted steel rim  Fills about 85 percent of a 1024 x 1024 transparent canvas, irregular silhouette, readable as "solid, walk around it" at gameplay scale, clean dark outlines, no baked shadow, no text.

Create a top-down landmark for a sci-fantasy industrial arena, seen straight from above, that blocks the floor and that enemies and the player walk around:
Stage 2: an open reactor shaft with a violet-lit core far below and a heavy safety railing  Fills about 85 percent of a 1024 x 1024 transparent canvas, irregular silhouette, readable as "solid, walk around it" at gameplay scale, clean dark outlines, no baked shadow, no text.

Create a top-down landmark for a sci-fantasy industrial arena, seen straight from above, that blocks the floor and that enemies and the player walk around:
 Stage 3: a mountain of salvaged scrap - girders, plates, a broken crane arm - with rust and oil stains  Fills about 85 percent of a 1024 x 1024 transparent canvas, irregular silhouette, readable as "solid, walk around it" at gameplay scale, clean dark outlines, no baked shadow, no text.

Create a top-down landmark for a sci-fantasy industrial arena, seen straight from above, that blocks the floor and that enemies and the player walk around:
 Stage 4: a frozen coolant column of blue ice around a cracked steel pillar, frost spreading across the base  Fills about 85 percent of a 1024 x 1024 transparent canvas, irregular silhouette, readable as "solid, walk around it" at gameplay scale, clean dark outlines, no baked shadow, no text.

Create a top-down landmark for a sci-fantasy industrial arena, seen straight from above, that blocks the floor and that enemies and the player walk around:
 Stage 5: a conduit spire of dark alloy with amber energy lines feeding into its top].  Fills about 85 percent of a 1024 x 1024 transparent canvas, irregular silhouette, readable as "solid, walk around it" at gameplay scale, clean dark outlines, no baked shadow, no text.

### Assets 143-147 - Arena Wall Pieces, one set per stage

Targets: Assets/Art/Environment/Arena/stage1_wall_set.png ... stage5_wall_set.png

**Status:** DELIVERED 2026-12-05 (Gemini, opaque, no checkerboard; seam cross-faded, 512 x 163) and wired:
`CreateLayoutWalls` tiles `stageN_wall_set.png` untinted along every layout edge (the theme tint would
turn it almost black), falling back to the boundary-strip crop. Raw downloads:
`Assets/Art/Environment/Arena/be_stageN_wall_set_gemini_raw.png`.

Prompt:

Create a seamless, horizontally tiling wall segment for the edge of a top-down sci-fantasy industrial arena, seen straight from above: 
[Stage 1: soot-black foundry brick with riveted iron caps The outer side (top of the image) darker, the inner side (bottom) with a lit rim. 1024 x 320 pixels, tiles left to right without a seam, works when laid along a diagonal, clean dark outlines, no baked shadow, no text.

Create a seamless, horizontally tiling wall segment for the edge of a top-down sci-fantasy industrial arena, seen straight from above: 
/ Stage 2: reactor bulkhead plates with coolant pipes The outer side (top of the image) darker, the inner side (bottom) with a lit rim. 1024 x 320 pixels, tiles left to right without a seam, works when laid along a diagonal, clean dark outlines, no baked shadow, no text.

Create a seamless, horizontally tiling wall segment for the edge of a top-down sci-fantasy industrial arena, seen straight from above: 
/ Stage 3: welded salvage sheets and chain-linkThe outer side (top of the image) darker, the inner side (bottom) with a lit rim. 1024 x 320 pixels, tiles left to right without a seam, works when laid along a diagonal, clean dark outlines, no baked shadow, no text.

Create a seamless, horizontally tiling wall segment for the edge of a top-down sci-fantasy industrial arena, seen straight from above: 
/ Stage 4: frost-covered steel with ice crusts The outer side (top of the image) darker, the inner side (bottom) with a lit rim. 1024 x 320 pixels, tiles left to right without a seam, works when laid along a diagonal, clean dark outlines, no baked shadow, no text.

Create a seamless, horizontally tiling wall segment for the edge of a top-down sci-fantasy industrial arena, seen straight from above: 
/ Stage 5: dark alloy panels with amber inlays]. The outer side (top of the image) darker, the inner side (bottom) with a lit rim. 1024 x 320 pixels, tiles left to right without a seam, works when laid along a diagonal, clean dark outlines, no baked shadow, no text.

### Asset 148 - Barricade and Socket

Target: Assets/Art/Environment/Arena/barricade_set.png

**Status:** DELIVERED 2026-12-05 (Gemini, checkerboard baked in; cut out to a 1024 x 512 sheet, socket
left, barricade right, posts at the same place in both cells) and wired: `BarricadeSockets.SocketView`
draws each cell at 240 px per unit; a missing cell falls back to the drawn posts or slab. The raised
barricade's collider is unchanged (1.7 x 0.42). Raw download: `be_barricade_set_gemini_raw.png`.

Prompt:

Create a two-part sprite sheet on a transparent 1024 x 512 canvas for a top-down sci-fantasy defense game, seen straight from above: left half, an open barricade socket - two short steel posts with cyan status lights and a floor rail between them; right half, the raised barricade - a heavy steel barrier slab spanning the posts, hazard stripes along its face and the cyan lights now solid. Both centred in their half, readable at gameplay scale, clean dark outlines, no baked shadow, no text.

### Asset 149 - Class End Node Icons (Engineer, Salvager, Catalyst)

Target: none yet (the skill tree draws every node with a card stat icon, Asset 118)

**Status:** NOT DRAWN - no own art; the three end nodes added 2026-12-06 (CHARACTER_CLASSES "Trees")
reuse Asset 118 cells through `SkillEffectText.Stat`: *Extra Foundation* (Engineer) the tower icon,
*Reroll Interest* (Salvager) the shop-cost icon, *Toxic Conduction* (Catalyst) the shock icon. Nothing
references a dedicated file; draw this only if the end nodes should stand out from the stat nodes, and
then wire it through `SkillKeyNodeData._iconSpritePath` (still unread by the presenter).

Prompt:

1:1 square aspect ratio, exactly equal width and height, transparent background (alpha 0), no text. Create
three 2D skill-node icons in one row, evenly spaced, for a sci-fantasy defense roguelite, readable at
small UI scale: a tower foundation pad with a second pad lighting up beside it (Engineer: one more tower
pad), a stack of scrap with a die and a small upward interest arrow (Salvager: rerolls paid with hoarded
scrap), and a lightning arc bending toward a green toxic droplet (Catalyst: arcs seek poisoned enemies).
Match the established Heartforge UI language: steel-blue structure, pale metallic edges, restrained
amber-gold energy accents, clean industrial framing, strong silhouette.

## Saboteur, Splitter and the Mortar shell (ENEMY_REWORK §6, 2026-12-07)

Until these exist the Saboteur is the Chaser's art tinted green, the Splitter the Bruiser's tinted
violet, and a Mortar shell only its landing circle (`EnemyRuntimeController.ResolveStageSpritePath`,
`EnemyMarks`). One sprite each, used on every stage: both enemies only appear from Stage 3 on.
Proposal: `Docs/Specs/DIY/SABOTEUR_SPLITTER_MORTAR_ART_2026-12-07.md`.

### Asset 150 - Saboteur

Target: Assets/Art/Characters/Enemies/enemy_saboteur_topdown.png

**Status:** DELIVERED 2026-12-07 (Gemini, generated by the owner by hand; it painted a checkerboard, keyed with `Tools/cutout_background.py --mode checker`, 911 × 911, mirrored to `StreamingAssets/Art/Characters/Enemies/`) and placed · **placed and wired** 2026-12-08 (slice 17 P12): `EnemyRuntimeController.SaboteurSpritePath` for every stage, tint white, drawn 1.6× the other 911 × 911 enemies with a -45° facing offset (the art reaches down-left); hitbox unchanged. Shot `Temp/AutopilotShots/P12/p12_s3_saboteur.png`. Drawn in a three-quarter view, not strictly top-down. Raw: `Pictures/raw_150_saboteur.jpg`. (Earlier the same day /gemini-art failed three times with Gemini's "I encountered an error".)

Prompt:

1:1 square aspect ratio, exactly equal width and height, do not output a wide or landscape canvas, and do not add a white or colored page background - the canvas outside the creature silhouette must be fully transparent (alpha 0), not white. Create a top-down enemy sprite for the Saboteur role in a sci-fantasy defense roguelite. This enemy ignores the player and runs for the nearest defense tower to shut it down by touch, so it has to read as a fast, light infiltrator with tools instead of guns: a low, narrow, forward-leaning body, two long jointed manipulator arms ending in a forked clamp and a spark-gap prong held out in front, a small hunched sensor head, and a backpack coil with a toxic-green glowing core. Nothing on it should look like a gun. It must be clearly distinguishable from the existing Chaser (compact runner) by its reaching tool arms and its green coil. Palette: steel-blue structural plating, dark slate, warm amber trim like the base enemy roster, with acid-green (#7CFF6B) as its only energy colour. Transparent background, no baked shadow, no text, readable at small to medium gameplay scale, flat top-down orthographic view consistent with the existing enemy roster, the body centred and filling about 75 percent of the canvas.

### Asset 151 - Splitter

Target: Assets/Art/Characters/Enemies/enemy_splitter_topdown.png

**Status:** DELIVERED 2026-12-07 (Gemini, generated by the owner by hand; it painted a checkerboard, keyed with `Tools/cutout_background.py --mode checker`, 911 × 911, mirrored to `StreamingAssets/Art/Characters/Enemies/`) and placed · **placed and wired** 2026-12-08 (slice 17 P12): `EnemyRuntimeController.SplitterSpritePath` for every stage, tint white, scaled like the other 911 × 911 enemies; hitbox unchanged. Shot `Temp/AutopilotShots/P12/p12_s4_splitter.png`. Raw: `Pictures/raw_151_splitter.jpg`.

Prompt:

1:1 square aspect ratio, exactly equal width and height, do not output a wide or landscape canvas, and do not add a white or colored page background - the canvas outside the creature silhouette must be fully transparent (alpha 0), not white. Create a top-down enemy sprite for the Splitter role in a sci-fantasy defense roguelite. This heavy enemy breaks into two small fast runners when it dies, so the player must see at a glance that it is two bodies held together: a broad, Bruiser-sized armoured shell split down the middle by a deep glowing violet seam, the two halves clamped together by three heavy steel brackets across the seam, each half with its own small sensor eye, and short thick arms on either side. The two halves should be mirror images, so the split reads instantly. It must be clearly distinguishable from the existing Bruiser (one solid charging bulk) by the seam and the brackets. Palette: steel-blue structural plating, dark slate, warm amber trim like the base enemy roster, with violet (#B070FF) as its only energy colour, glowing from the seam. Transparent background, no baked shadow, no text, readable at small to medium gameplay scale, flat top-down orthographic view consistent with the existing enemy roster, the body centred and filling about 80 percent of the canvas.

### Asset 152 - Mortar Shell

Target: Assets/Art/Combat/Projectiles/enemy_mortar_shell.png

**Status:** DELIVERED 2026-12-07 (Gemini, generated by the owner by hand; it painted a checkerboard, keyed with `Tools/cutout_background.py --mode checker`, 911 × 911, mirrored to `StreamingAssets/Art/Combat/Projectiles/`) and placed · **placed and wired** 2026-12-08 (slice 17 P12): `BossMarkShell` on each Mortar landing circle, shrinking 1.6× → 1× over the windup (~40 px at 1080p), removed with the circles, synced online by `NetBossMarks`. Shot `Temp/AutopilotShots/P12/p12_s4_shell.png`. Eight fins, not the four the prompt asked for. Raw: `Pictures/raw_152_mortar_shell.jpg`.

Prompt:

1:1 square aspect ratio, exactly equal width and height, transparent background (alpha 0), no white or colored page background. Create a single top-down projectile sprite for an enemy mortar shell in a sci-fantasy defense roguelite, seen straight from above as it falls toward the ground: a stubby round shell with four short stabiliser fins in a plus shape, a dark steel casing, a hot orange-red glowing nose cap in the centre and a thin bright orange rim light around the edge so it reads against dark floors. Rotationally neutral, centred, about 70 percent of the canvas. Clean dark outline, no motion trail, no baked shadow, no text, readable at very small gameplay scale (about 40 pixels across).

## New weapons (2026-12-09, NEW_WEAPONS)

Four weapons planned for 0.4.0 (`Docs/Specs/DIY/NEW_WEAPONS_2026-12-09.md`): Arc Caster (Shock), Shredder
(Bleed), Glaive (returning blade), Mine Layer (stationary mines). Until the art exists they draw tinted
stand-ins.

### Asset 153 - Weapon Icon Sheet 2

Target: Assets/Art/UI/HUD/weapon_icon_sheet_2.png

**Status:** DELIVERED (owner, 2x2, real alpha, mirrored into StreamingAssets) and wired 2026-12-15 (slice 18 C1):
`SpriteSheet_WeaponIcons2.asset` (cells `arc_caster`, `shredder`, `glaive`, `mine_layer`); `arc_caster` and `shredder` are on
`WeaponPresentation_ArcCaster/_Shredder._iconSheet`, `glaive` on `WeaponPresentation_Glaive` (C2), `mine_layer` on
`WeaponPresentation_MineLayer` (C3, 2026-12-16). All four cells are used.

Prompt:

1:1 square aspect ratio, exactly equal width and height, transparent background (alpha 0), no white or colored page background. Create a 2D icon sheet on a 2-row by 2-column grid, every cell exactly the same size, for the weapon slots of a sci-fantasy defense roguelite HUD. The four icons, in reading order: an arc caster - a short stubby emitter with two forked prongs and a crackling cyan electric arc between them; a shredder - a compact boxy gun with a wide slotted muzzle spitting three thin jagged metal splinters, crimson accents; a glaive - a single curved crescent blade with a central grip ring, seen flat, pale steel with an amber edge glow; a mine layer - a squat drum-fed launcher with a round disc mine half pushed out of its hatch, a small red light on the mine. Each icon must be a strong silhouette readable at roughly 32 pixels, front-facing or three-quarter, centred in its cell with margin, no background plate and no frame. Match the established Heartforge weapon icons: steel-blue structure, pale metallic edges, restrained amber-gold accents, industrial sci-fantasy. No text, no grid lines.

### Asset 154 - Glaive Blade

Target: Assets/Art/Combat/Projectiles/player_glaive_blade.png

**Status:** DELIVERED (owner, 1024², real alpha, mirrored into StreamingAssets byte-identical) and wired 2026-12-15
(slice 18 C2): `Projectile_PlayerGlaive._projectSpritePath`, drawn white (no tint) at 0.7 units and spun 900 °/s. Seen in
the autopilot shot `weapon_glaive_air`.

Prompt:

1:1 square aspect ratio, exactly equal width and height, transparent background (alpha 0), no white or colored page background. Create a single top-down projectile sprite for a spinning throwing blade in a sci-fantasy defense roguelite, seen straight from above: a three-pointed curved crescent blade (like a stylised shuriken with long swept arms) around a small round hub, pale polished steel with a thin bright amber-gold edge glow so it reads against dark floors. Rotationally balanced so it can spin, centred, about 80 percent of the canvas. Clean dark outline, no motion blur, no trail, no baked shadow, no text, readable at small gameplay scale (about 48 pixels across).

### Asset 155 - Player Mine

Target: Assets/Art/Combat/Projectiles/player_mine.png

**Status:** DELIVERED (owner, 1408 × 704, two 704 cells, real alpha, mirrored into StreamingAssets) and wired 2026-12-16
(slice 18 C3): `SpriteSheet_PlayerMine.asset` (2 × 1, cells `unarmed` and `armed`) on `Projectile_PlayerMine._sheet`,
`_sheetCell: unarmed`, `_armedSheetCell: armed` (the mine switches cells when it arms after 0.4 s); drawn white at 0.6 units.
Validate Art Pipeline: 20 sheets resolve.

Prompt:

2:1 wide aspect ratio, exactly twice as wide as high, transparent background (alpha 0), no white or colored page background. Create two top-down sprites side by side, each in its own square half of the canvas, for a small proximity mine dropped by the player in a sci-fantasy defense roguelite, seen straight from above. Left: the mine unarmed - a flat round steel disc with a hexagonal centre plate and four short clamp feet, a dim grey centre light. Right: the same mine armed - identical shape, the centre light glowing bright red with a thin red ring around the plate. Steel-blue and dark slate casing with amber trim, matching the player's equipment. Centred in each half, about 70 percent of the half. Clean dark outline, no baked shadow, no text, readable at very small gameplay scale (about 32 pixels across).

## Playtest 0.3.1 (2026-12-09, PLAYTEST_2026-12-09 F1)

Prompts written 2026-12-09; the owner generated all of them on 2026-12-14 (status lines below). After saving any of these, write
`sync` into `ArtPipelineRequest.txt` (or run Heartforge > Validate Art Pipeline) and set its status line.

### Asset 156 - Game Cursor (menu arrow and combat ring)

Target: Assets/Art/UI/Cursor/cursor_menu.png (32 x 32) and cursor_menu_64.png (64 x 64); the combat
ring as cursor_combat.png (32 x 32) and cursor_combat_64.png (64 x 64)

**Status:** DELIVERED and wired (2026-12-14) - one 1024 px generator file, cut and scaled (premultiplied
LANCZOS) into the four targets, all mirrored in StreamingAssets/Art/UI/Cursor/. `PointerGate.MenuCursorPath`
reads cursor_menu.png (32 x 32) as the menu cursor, and `MenuCursorPathLarge` cursor_menu_64.png on screens
1440 px tall and up, hotspot on the arrow tip. `AimReticlePresenter` reads the combat ring (2026-12-14, S2):
`RingArtPath` cursor_combat.png as the base of the mouse's hardware cursor (`RingArtPathLarge` cursor_combat_64.png
from 1440 px tall), and cursor_combat_64.png as the canvas reticle of pad players and co-op guests; the magazine
arc and dot are drawn over it, and without the files the old drawn reticle stays. Hotspots: arrow tip at (1, 1) in the 32 px file and (2, 2) in
the 64 px file; the ring at its centre, (16, 16) and (32, 32).

Prompt:

1:1 square aspect ratio, exactly equal width and height, transparent background (alpha 0), no white or colored page background. Create two mouse cursor sprites side by side, each in its own square half of the canvas, for the sci-fantasy defense roguelite Heartforge, to be scaled down to 32 and 64 pixels. Left: a menu pointer - a classic arrow, its tip exactly in the top-left corner of its half, a body of dark gunmetal steel with a pale metallic bevel on the upper edge, a thin amber-gold inner line along the shaft and a crisp dark outline so it reads on both the dark menus and the cream card faces. Right: a combat aiming ring - a thin pale-steel circle broken into four arcs, a small amber-gold centre dot, four short tick marks pointing inward at north, east, south and west, centred exactly in its half, with a dark outline that keeps it visible on bright explosions. Industrial forge style: riveted steel, amber-gold accents, no glow halo wider than two pixels. Hard pixel-clean edges, no text, no drop shadow, no grid lines.

### Asset 157 - Fused Round Detonation

Target: Assets/Art/Combat/VFX/vfx_fused_round_burst.png (one row of five equal square cells)

**Status:** DELIVERED and wired (2026-12-14) - 1280 x 256 (five 256 px cells, cut from a 1493 x 640
generator row), mirrored in StreamingAssets. `CombatVfxSpawner.SpawnFusedRoundBurst` plays it for the expiry
burst (`CombatProjectile.Explode(fusedRound: true)` - Fused Rounds, Spread Synchronised), one unit per cell and
sized radius * 2 / 0.9 so frame three's ring is the 1.1 unit damage radius. Launcher and Mortar shells, Cascade
and boss slams keep `SpawnSplashBurst` with Asset 104; without this file the Fused Round falls back to it too.

Prompt:

5:1 wide aspect ratio, exactly five times as wide as high, transparent background (alpha 0), no white or colored page background. Create a 2D top-down detonation sprite sheet on a single row of five frames, every cell exactly the same square size, for a fused bullet that pops in a sci-fantasy defense roguelite. Smaller and sharper than a shell explosion: frame one a tight white-hot fuse spark with four short needle rays; frame two a crisp amber-gold pop with jagged spark shards flying outward; frame three the pop at its widest, its outer edge marked by a thin bright ring with eight small notch marks, the ring touching about 90 percent of the cell, because that edge shows the 1.1 unit damage radius; frame four the shards and ring thinning; frame five a few fading embers and a faint broken ring. Keep the centre see-through after frame two so enemies inside stay visible, no smoke clouds, no white blowout. Steel-blue debris flecks, pale metallic sparks, amber-gold energy, industrial sci-fantasy. No text, no grid lines.

### Asset 07b - Card Frame Common, steel

Target: Assets/Art/Cards/Frames/card_frame_common_steel.png (same 1113 x 607 canvas as Asset 07)

**Status:** DELIVERED and wired (2026-12-14) - 1113 x 607, mirrored in StreamingAssets; read by
`CardFrameArt.CommonRepaintPath` for every Common card face (reward, shop, Records, relic reveal), falling back
to `card_frame_common.png` without it. The 1349 x 736 generator frame was narrower and taller than 08b, so it
was scaled to 08b's frame box (x 340 to 789, y 33 to 579; about 4 % wider, 9 % shorter) and given the dark
title band with `Tools/add_card_title_band.py`'s mask and rows (applied by the R4 script; the tool's own
`JOBS` still lists only Rare and Legendary).
**Content rect:** `CardFrameArt.ContentRect` (x 340 to 793, y 25 to 578) is shared by all four frames, so
this frame must sit exactly where 08b sits: frame x 340 to 789, y 33 to 579, the cream parchment about
x 375 to 725 and y 106 to 540. The old Common frame's parchment is narrower (about x 420 to 703, y 137 to
453); drawn like that, the card face's text would run over the steel. Lay it over
`card_frame_rare_blue.png` and match the outer edge and the parchment edges, then run
`Tools/add_card_title_band.py` (extended to this file) for the dark title band 08b and 10b carry.

Prompt:

The card frame of the sci-fantasy roguelite Heartforge in exactly the shape, proportions and layout of its blue Rare frame (same 1113 x 607 canvas, portrait frame centred, transparent around it; same corner caps, top and bottom filigree plates, side plates and the same large inner cream parchment), but plain: brushed steel-grey (#B0B8C2) trim and corner caps, small unlit grey-steel studs where the Rare frame has blue gems, no coloured glow. The common tier of a set of four, clearly humbler than blue Rare, violet Epic and amber Legendary. The inner cream card face empty; no text, no icon, no card art.

### Asset 09b - Card Frame Epic, violet

Target: Assets/Art/Cards/Frames/card_frame_epic_violet.png (same 1113 x 607 canvas as Asset 09)

**Status:** DELIVERED and wired (2026-12-14) - 1113 x 607, mirrored in StreamingAssets; read by
`CardFrameArt.EpicRepaintPath` for every Epic card face, falling back to `card_frame_epic.png` without it.
Fitted to 08b's frame box and banded exactly as 07b (violet accent line).
**Content rect:** identical to 07b - drawn to the Rare repaint's frame and parchment (the old Epic
parchment is about x 427 to 704, y 135 to 453, too small for the one `ContentRect`); title band as 07b.

Prompt:

The card frame of the sci-fantasy roguelite Heartforge in exactly the shape, proportions and layout of its blue Rare frame (same 1113 x 607 canvas, portrait frame centred, transparent around it; same corner caps, top and bottom filigree plates, side plates and the same large inner cream parchment), recoloured to violet: dark steel with violet (#B06CFF) gems and trim, a soft violet glow in the corner gems, a little richer than the blue Rare and clearly below the amber-gold Legendary. The inner cream card face empty; no text, no icon, no card art.

### Assets 158-160 - Quality Preview Crops (Low, Medium, High)

Target: Assets/Art/UI/Settings/quality_preview_low.png, quality_preview_medium.png, quality_preview_high.png
(the same 16:9 crop, 480 x 270)

**Status:** DELIVERED from the game (2026-12-15, owner: not prompted) - autopilot `steam quality god 1` shoots one
frozen combat frame at each level; cropped to the fight and scaled to 480 x 270, mirrored in StreamingAssets. Medium
and Low look nearly alike because the presets differ only in a few small sparks. The prompts below are kept for the
record only. History of the first, painted delivery:
DELIVERED and wired (2026-12-14) - three 480 x 270 files (scaled from 1344 x 756 generator
images), mirrored in StreamingAssets/Art/UI/Settings/. `SettingsRouteTargetPresenter.QualityPreviewPath`
shows the selected preset's file under the Quality option's description (preserveAspect in a 465 x 126 slot,
so about 224 x 126 on a 1080p screen; the files are about twice that). Screenshots of the real presets (D-3)
can still replace them later at the same size.

**Rework 2026-12-14 (owner):** the first delivery's three images differ by a mean 1.5-2.7 of 255 per pixel, so
at 224 x 126 on screen Low, Medium and High look the same. The three prompts below replace the single one. The
presets change only glow and effect density (Low: no glow, 40 % of effects; Medium: no glow, 70 %; High: glow on
bright effects, all effects; `SettingsText`), not textures, so the images must show exactly that, exaggerated so it
reads at thumbnail size. Generate High first; then make Medium and Low as **edits of the High image** ("take this
image and ..."), so framing and content stay identical. Save as 1344 x 756 or larger; the lead scales to 480 x 270.

Prompt 160 (High, quality_preview_high.png):

16:9 image, a top-down view of one combat moment in the sci-fantasy defense roguelite Heartforge, painted game art, no text, no UI, no labels. A dark steel foundry arena floor with blue-grey tiles and glowing seams. In the centre a large amber Core crystal on a round steel base. Left of it a small steel player ship firing a long stream of bright amber bolts to the right into a tight group of six dark mechanical enemies. Two steel towers on the floor firing cyan bolts at the same group. One big orange-white explosion in the middle of the enemy group. HIGH QUALITY GRAPHICS: every bright thing has a strong soft bloom halo spreading well beyond its edges - the amber bolts leave glowing trails, the Core radiates a wide warm glow onto the floor around it, the cyan tower bolts glow, the explosion has a large bright halo and lights the floor orange. Dense effects: dozens of sparks, embers and small debris flying from the explosion and from every bolt impact, smoke wisps, hit flashes on several enemies. The image should feel bright, hot and busy, with light spilling everywhere.

Prompt 159 (Medium, quality_preview_medium.png) - an edit of the High image:

Take this image and keep the framing, the arena, the Core, the ship, the towers, the six enemies and the explosion exactly where they are, same sharp textures. Remove every bloom and glow halo: the bolts, the Core, the tower shots and the explosion keep their bright colours but end at hard clean edges, with no light spilling onto the floor and no glowing trails. Remove about a third of the effects: fewer sparks and embers (roughly two thirds of before), no smoke wisps, hit flashes on only two enemies. The explosion is the same size but flat, without a halo. No text, no UI, no labels.

Prompt 158 (Low, quality_preview_low.png) - an edit of the High image:

Take this image and keep the framing, the arena, the Core, the ship, the towers, the six enemies and the explosion exactly where they are, same sharp textures. Remove every bloom and glow halo: the bolts, the Core, the tower shots and the explosion end at hard clean edges, with no light on the floor and no trails. Remove most of the effects: only a handful of sparks (about a third of the High image), no embers, no smoke, no debris, no hit flashes. The bolt stream is shorter and sparser, every second bolt gone. The explosion is a small, flat orange burst about half its size. The image should look clean, calm and sparse next to the High version. No text, no UI, no labels.

## Credits slides (2026-11-30)

Not AI prompts: six store screenshots (`Docs/Steam/screenshots/` 06, 02, 01, 03, 07, 04), scaled to 1280 x 720.

### Credits fallback slides

Target: Assets/Art/UI/Credits/credits_01.jpg ... credits_06.jpg (mirrored in StreamingAssets/Art/UI/Credits/)

**Status:** DELIVERED and wired (2026-11-30) - `CreditsRoll.FallbackSlides`; the credits after a won run show the
run's own moments first (`RunMoments`) and fill up to six with these. Replace them when the store screenshots change.
