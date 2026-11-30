# Game terms - names that belong to someone else, 2026-11-03

**Owner request:** *"Prüfe, ob es Namensverstöße gibt. Darf das Spiel so etwas wie Paragon Level
nutzen? Prüfe das für die Spielbegriffe."*

**Status:** **decided and done.** Owner, 2026-11-04: P1-1 (Overwatch → **Vigil** / *Wache*) and
P2-2 (Paragon → **Temper** / *Härtung*). Overwatch was in **all five** skill trees, not four (the
Vanguard's too). Identifiers and save fields keep their names (`construction_overwatch`,
`ParagonLevel`), so no save changes. Store texts (`STEAM_PAGE.md`, `STEAMWORKS_GUIDE.md`) say Temper -
the live Steam page changes only when you paste them. **Not legal advice** - an
assessment of how close each term sits to someone's brand, so the owner can decide where a lawyer or
a trademark search is worth it. The game's **title** is the one name that needs a real search before
release; it has its own concept (`GAME_NAME_2026-10-26`).

Evidence: every player-facing name in the data, read out of the assets on 2026-11-03 - 296 distinct
strings: five classes, nine weapons, four towers, five stages and bosses, the cards, relics and
production nodes, the five skill trees, the settings - plus the 40 achievements
(`Tools/achievements.json`) and the meta terms in code (Paragon, Ascension, Keystone, Alloy, Scrap,
Skill Points).

---

## 1 · How the risk works

A **trademark** protects a name as a sign of *who made a product*, for the kinds of goods it is
registered for (games: Nice classes 9 and 41). It is infringed when a use makes players think the
product comes from, or is endorsed by, the owner. An ordinary English word used as the name of an
in-game ability or level system is generally not that kind of use - *Overwatch* was a turn mechanic
in XCOM long before it was a Blizzard title, and "Vanguard" is a class in a dozen games. **Copyright**
does not protect single words or short phrases at all.

So the question per term is: **is it a coined or distinctive word that players link to one
franchise, and is it used as a title or brand here?** Three outcomes:

| Grade | Meaning |
| --- | --- |
| **ok** | a dictionary word or a plain description; any game may use it |
| **evokes** | an ordinary word, but players link it to one well-known game; legally low risk, a question of identity |
| **rename** | a famous game's title used as one of our names - cheap to avoid, so avoid it |

---

## 2 · The terms that touch someone else's name

| Term | Where | Whose | Grade | Note |
| --- | --- | --- | --- | --- |
| **Overwatch** | skill-tree node in four trees (Engineer, Salvager, Custodian, Catalyst; "Towers reach 30 % further during boss encounters"), the production node **Ballista Overwatch Pulse** | Blizzard's game title; Blizzard applied to register it in 2014 (the application was held up by an earlier "Overwatch" game-app filing and later settled) | **rename** | also an old military term and an XCOM mechanic, so not unlawful as such - but it is the name of one of the best-known games of the decade, appears five times, and costs two asset edits to change. Suggestion: **Vigil** / *Wache* ("Ballista Vigil Pulse") |
| **Paragon** (levels) | the post-cap levels ("Paragon 119"), the profile chip, Progression, the Steam page | Diablo III/IV's *Paragon levels* (Blizzard); *Paragon* was also Epic's MOBA (closed 2018); Mass Effect's Paragon/Renegade | **evokes** | an ordinary English word, and post-cap "Paragon levels" have become a genre convention. No trademark dispute over the word turned up. Allowed; the only reason to change it is identity - it reads as borrowed from Diablo. If renamed, something from the game's own world: **Temper** ("Temper 119" - the Core and the forge) |
| **Ascension** | the post-cap tree and its points | Slay the Spire's *Ascension* (a difficulty ladder - a different thing) | ok | dictionary word, different meaning there |
| **Keystone** | Ascension picks | Path of Exile's *Keystone passives* | ok | dictionary word, the PoE use is itself borrowed from architecture |
| **Vanguard** | class | Mass Effect class, Call of Duty: Vanguard (title), Riot Vanguard (anti-cheat) | ok | one of the most common class names in games |
| **Bastion** | relics *Bastion Protocol*, node *Last Bastion* | Supergiant's *Bastion* (title), an Overwatch hero | ok | used inside longer names, as an ordinary word |
| **Target Painter** | card | EVE Online module name | ok | the military term for laser target designation |
| **Supply Drop**, **Executioner**, **Marksman**, **Overclocked**, **Elite** | nodes, achievement, trait, enemy tier | used across many shooters | ok | genre vocabulary |

No **real product brands** were found among the names (no Kevlar, Taser, Uzi, Gatling-type names):
the weapons are generic (Rapid Weapon, Twin SMG, Railgun, Scorcher, Cryo Lance, Nova Pulse).

---

## 3 · The rest

The other names - Corebreaker Warden, Reactor Sentinel, Salvage Overseer, Cryo Warden, Core Nexus
Warden; Foundry, Reactor Depths, Salvage Fields, Cryo Vaults, Core Nexus; Engineer, Salvager,
Custodian, Catalyst; Alloy, Scrap, Skill Points; the relics, cards and production nodes; the 40
achievements ("Power-On Self Test", "Hairline Crack", "Scrap Baron", ...) - are ordinary words or the
game's own compounds: **ok**.

Inside the game a few names are used twice on purpose and read fine: *Full Arsenal* (node and
achievement), *Overclocked* (slot trait and achievement), *Heartforge* (title and the ending's
achievement).

---

## 4 · Decisions

**P1 - Overwatch**
1. rename to **Vigil** / *Wache* in the four skill trees and as "Ballista Vigil Pulse" (data only; the
   node id `construction_overwatch` stays, so saves are untouched) - **recommended**
2. keep

**P2 - Paragon**
1. keep "Paragon" - allowed, and players know what it means - **recommended**
2. rename to **Temper** / *Härtung* everywhere (UI, Progression, profile chip, Steam page; no
   achievement names it)

---

## 5 · How it would be built

- **P1-1:** `_displayName` / `_displayNameDe` of the `construction_overwatch` node in
  `SkillTree_Engineer/_Salvager/_Custodian/_Catalyst.asset`, and `ProductionNode_BallistaTowerPulse.asset`;
  the two code comments that say "Overwatch". Achievement and store texts do not mention it.
- **P2-2:** the "Paragon" strings in code (12 files) and `Docs/STEAM_PAGE.md`; save data keeps
  `ParagonLevel` as its field name.

Sources for section 2: [Paragon (video game)](https://en.wikipedia.org/wiki/Paragon_(video_game)),
[Diablo 4 keeps the Paragon system](https://www.psu.com/news/diablo-4-will-use-diablo-3s-paragon-system-but-key-changes-are-planned/),
[Blizzard runs into Overwatch trademark trouble](https://pcgamer.com/blizzard-runs-into-overwatch-trademark-trouble),
[Blizzard settles Overwatch trademark lawsuit](https://smcarthurlaw.com/blizzard-settles-overwatch-trademark-lawsuit/).
