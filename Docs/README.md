# Heartforge docs

What to read for what. Order of precedence when two disagree: the code, then the vision, then the specs.

| File | What it holds |
| --- | --- |
| [00_PROJECT_VISION.md](00_PROJECT_VISION.md) | the product and its design boundaries (section 19) |
| [ROADMAP.md](ROADMAP.md) | what each version shipped and what is planned |
| [OPEN_TOPICS.md](OPEN_TOPICS.md) | open items only: Du, Agents, Wartet auf |
| [CLOSED_TOPICS.md](CLOSED_TOPICS.md) | finished work and session logs |
| [GLOSSARY.md](GLOSSARY.md) | official game terms, English and German |
| [Specs/](Specs/) | how each system works now, one file per system |
| [AI/](AI/) | prompts and delivery status for art and audio |
| [STEAM_PAGE.md](STEAM_PAGE.md) | store page text, achievements, trailer plan |
| [Steam/](Steam/) | Steamworks guide, patch notes, store art, achievement icons |

## Specs

| System | File |
| --- | --- |
| Damage, player health, statuses, crits | [Combat.md](Specs/Combat.md) |
| The 13 weapons, slots, sets, mines | [Weapons.md](Specs/Weapons.md) |
| Cards, offers, relics | [Cards_and_Relics.md](Specs/Cards_and_Relics.md) |
| Scrap, shop, run rewards | [Economy.md](Specs/Economy.md) |
| Enemies and elites | [Enemies.md](Specs/Enemies.md) |
| Bosses, attacks, helpers | [Bosses.md](Specs/Bosses.md) |
| Stages, waves, gates, layouts, events | [Waves_and_Arena.md](Specs/Waves_and_Arena.md) |
| Towers, the Core and its protection | [Towers_and_Core.md](Specs/Towers_and_Core.md) |
| XP, Alloy, Skill Points, quests, achievements | [Progression.md](Specs/Progression.md) |
| The five classes | [Classes.md](Specs/Classes.md) |
| Endless and Heat | [Endless_and_Heat.md](Specs/Endless_and_Heat.md) |
| Story, ending, guided run | [Story_and_Tutorial.md](Specs/Story_and_Tutorial.md) |
| Menus and combat HUD | [Menus_and_HUD.md](Specs/Menus_and_HUD.md) |
| Input, settings, profiles | [Input_and_Settings.md](Specs/Input_and_Settings.md) |
| Local and online co-op | [Coop.md](Specs/Coop.md) |
| Code layout, save files, Steam class | [Save_and_Architecture.md](Specs/Save_and_Architecture.md) |
| Music and sound | [Audio.md](Specs/Audio.md) |
| Art pipeline, stage art, effects | [Art_and_VFX.md](Specs/Art_and_VFX.md) |

A new feature starts as a proposal in `Specs/Proposals/<NAME>_<date>.md`. Once it is built, its rules move into the system's spec and
the proposal is deleted.

## Where the old papers went

On 2026-12-26 the dated proposals (`Specs/DIY/`), the slices, the numbered documents 01 to 09 and the earlier specs were merged into the
files above and deleted. Code comments, `CLOSED_TOPICS.md` and old commits still name them, often with a point number such as
"PLAYTEST_2026-12-22 U4". The last commit that holds them is `e0f8b9b7`:

```
git ls-tree -r --name-only e0f8b9b7 Docs
git show e0f8b9b7:Docs/Specs/DIY/PLAYTEST_2026-12-22.md
```

| Old name in a comment | Now |
| --- | --- |
| Player, STATUS_EFFECTS, STATUS_BALANCE | Combat |
| WeaponLoadout, WEAPON_*, NEW_WEAPONS | Weapons |
| Cards, Relics, NEW_CARD_MECHANICS, RELIC_CHOICE, REWARD_SHOP_READABILITY | Cards_and_Relics |
| Resources, Shop, RUN_REWARD_SUMMARY | Economy |
| ENEMY_REWORK, SABOTEUR_SPLITTER_MORTAR_ART | Enemies |
| BOSS_ATTACKS, BOSS_HELPERS, slice 12 | Bosses |
| Waves, Stages, ARENA_*, slices 14 and 15 | Waves_and_Arena |
| Towers, Core, CORE_PROTECTION_FEEL, TOWERS_AND_MAP | Towers_and_Core, Waves_and_Arena |
| MetaProgression, SkillTree, Upgrades, LEVELLING_QUESTS_PARAGON, PROGRESSION_SCREEN, RUN_TIMER_AND_HISTORY | Progression |
| CHARACTER_CLASSES | Classes |
| ENDLESS_*, HEAT_LEVELS | Endless_and_Heat |
| Tutorial, STORY | Story_and_Tutorial |
| UI, MainMenu, MAIN_MENU, OTHER_MENUS, COMBAT_HUD_READABILITY, QUIT_SCREEN, LOGO_INTRO | Menus_and_HUD |
| Input, Settings | Input_and_Settings |
| MULTIPLAYER, COOP_* | Coop |
| SaveSystem, 02_TECHNICAL_ARCHITECTURE | Save_and_Architecture |
| STAGE_AUDIO | Audio |
| Graphics, VFX*, TRANSITION_VFX, GROUND_TILES_PNG | Art_and_VFX |
| Factory, FACTORY_* | removed from the game in 0.4.4 |
| PLAYTEST_*, RELEASE_*, slices 16 to 18 | spread over the specs; results in CLOSED_TOPICS |
