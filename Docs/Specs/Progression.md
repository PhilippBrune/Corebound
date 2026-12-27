# Progression

Current as of 0.4.4 (2026-12-26).

## What it is for

Everything a profile keeps between runs: level and Skill Points, Alloy, unlocks, permanent upgrades, the skill tree,
Ascension, quests, achievements, statistics and the run history. A lost run keeps what it earned, because every reward is
written to the save at the moment it is earned. The class rules are in [Classes](Classes.md), the difficulty ladders in
[Endless_and_Heat](Endless_and_Heat.md).

## Rules

### The currencies

| Currency | Scope | Earned by | Spent on |
| --- | --- | --- | --- |
| Skill Points (SP) | earned per profile, spent per class | levels, SP quests | the class's skill tree |
| Alloy | profile | bosses, elites, Alloy quests | unlocks, upgrades, paid respecs |
| Ascension Points (AP) | profile | Temper levels (past level 70) | the Ascension ring |

- A balance is always earned minus spent and is never stored.
- Scrap belongs to one run only, see [Economy](Economy.md).
- SP buys starting conditions and rule changes, never something the run itself sells.
- The first Alloy from a boss or elite and the first SP from a level each show a hint, once per profile.

### Levels and XP

Numbers: constants in `MetaProgressionSaveData` and `MetaRewardLedger`.

| Rule | Value |
| --- | --- |
| Level cap | 70 |
| XP for a level-up | 250 for the first, 80 more for each following one (the 69th costs 5,690; 204,930 in total) |
| SP per level | 2, level 1 included; every tenth level pays 3 more. 161 SP at the cap |
| XP per kill | 2 |
| XP per cleared wave | 25 x stage |
| XP per boss | 250 x stage, every kill |
| Full clear | about 6,550 XP (measured 2026-10-01) |

- Heat adds 5 % per level to all of it, Endless 10 % per round from round 2.
- The level is shared by all classes.
- Guests in local co-op who play with their own profile are paid the run's XP when the run ends (`PayCoopGuests`).

### Temper and Ascension

- Past level 70, XP fills **Temper** levels (called Paragon in code). Each costs 6,500 XP and pays 1 AP.
- The **Ascension ring** opens at level 70: eight repeatable bonuses, two per branch, drawn around the skill tree. A rank
  costs 1 AP, plus 1 for every ten ranks already bought.

| Branch | Bonus per rank |
| --- | --- |
| Combat | weapon damage +2 %; critical chance +0.5 % |
| Construction | tower damage +2 %; Core health +1 % |
| Industry | Scrap +2 %; +2 Scrap at each stage start |
| Command | move speed +1 %; prices -1 % |

- Every tenth Temper level gives a **Keystone**: a free choice of three bonuses from the same pool, applied five times
  (`_keystoneStrength`). The offer is saved and changes only after a pick.
- Ascension is numbers only. Rule changes belong in the tree, which is finite.

### Alloy

Numbers: `MetaProgressionDefinition_Default.asset`.

| Source | Alloy |
| --- | --- |
| Boss of Stage 1 / 2 / 3 / 4 / 5 | 6 / 8 / 10 / 12 / 14 |
| First kill of each boss | +10 |
| Elite kill | 1 |
| Alloy quests | 4,000 in total |

### Unlocks

An unlock only makes something available, it never raises a value. 14 unlocks, 730 Alloy.

| Unlock | Alloy | Needs |
| --- | --- | --- |
| Spread Weapon | 20 | |
| Support Tower | 20 | |
| Status I (Scorcher, Cryo Lance) | 40 | |
| Status II (Toxic Rounds, Serrated Rounds, Virulent Strain) | 80 | Status I |
| Engineer Start Package | 80 | |
| Weapon slot 5 | 60 | |
| Weapon slot 6 | 120 | |
| Nova Pulse | 35 | |
| Scatter Launcher | 40 | |
| Railgun | 45 | |
| Arc Caster | 40 | |
| Shredder | 40 | |
| Glaive | 55 | Arc Caster |
| Mine Layer | 55 | Shredder |

- A weapon licence adds the weapon to rewards and the shop, and makes it a possible start weapon.
- The Engineer Start Package works only in Engineer runs: a Support Tower already built, Salvage Protocol in hand, and the
  Spread Weapon if no start weapon was picked (`StartLoadout_Engineer.asset`).
- **Start weapon:** the Rapid Weapon always; a licensed weapon once the licence is bought; an unlicensed weapon once it was
  held in a run. The choice is saved per profile (`StartWeaponOptions`, `PreferredStartWeaponId`).
- **Weapon slots:** 1, plus 1 after the first stage ever cleared, plus the key nodes Armory and Full Arsenal, plus the two
  slot unlocks. Six at most (`RunProgressionSnapshot`). See [Weapons](Weapons.md).

### Upgrades

Permanent, per weapon or tower, bought with Alloy. Rank n costs base x n. No refund. A locked item cannot be upgraded.
Numbers: `UpgradeCatalog_Default.asset`.

| Weapon track | Per rank | Ranks | Base | Offered for |
| --- | --- | --- | --- | --- |
| Damage | +6 % | 10 | 2 | all |
| Fire Speed | -8 % interval | 5 | 7 | all |
| Magazine | +1 round | 8 | 2 | all |
| Reload Speed | -5 % time | 8 | 2 | all |
| Accuracy | -5 % spread | 6 | 2 | weapons with spread |
| Critical Chance | +1.5 points | 10 | 2 | weapons without a status |
| Critical Damage | +8 % | 10 | 2 | weapons without a status |
| Status Power | +8 % | 10 | 2 | status weapons |
| Status Duration | +0.25 s | 10 | 2 | status weapons |

| Tower track | Per rank | Ranks | Base |
| --- | --- | --- | --- |
| Damage | +6 % | 10 | 6 |
| Fire Speed | -4 % interval | 10 | 6 |
| Range | +4 % | 8 | 6 |
| Build Discount | -6 % build cost | 3 | 21 |

- Status weapons are Scorcher, Cryo Lance, Shredder and Arc Caster. They never crit. On the Arc Caster, Status Power raises
  the arcs' damage and Status Duration their reach (+0.25 m per rank). On the Shredder, 0.5 s is one more bleed tick.
- Upgrades apply to every copy of a weapon.
- One weapon costs 579 to 621 Alloy for all its tracks, all 13 cost 7,737.
- Weapon damage is base x tier x (1 + the sum of upgrades, skill tree, class, set bonuses, cards and relics). Fire interval
  and reload time multiply instead.

### Skill tree

- Each class has its own tree with the branches **Combat, Construction, Industry, Command** (`SkillTree_<Class>.asset`).
- A **key node** costs 3 SP and changes a rule. It needs the key node before it and a number of SP spent in its branch:
  0, 4, 10, 18. A class's longer branch uses 0, 4, 8, 14, 22, 26 (Custodian's Command
  0, 4, 8, 14, 22; Vanguard's Combat 0, 4, 10, 18, 22).
- A **sub node** costs 1 SP per rank, has 1 to 3 ranks and needs its key node. One exception: the Engineer's Second Shift
  costs 2.
- **Supply:** 161 SP from levels and 71 from quests make 232. The trees cost 221 (Vanguard) to 230 (Catalyst), so any one
  tree can be filled completely.
- **Respec** returns all SP of the class's tree at once. The first per tree version is free, later ones cost 30 Alloy
  (`_paidRespecAlloyCost`). Raising a tree's version in the asset refunds that class's tree at once and gives a
  new free respec. Ascension is not
  refunded.

The key nodes every class has:

| Branch | Key nodes |
| --- | --- |
| Combat | **Opening Volley** (each wave's first volley crits); **Armory** (weapon slot); **Second Wind** (once a stage a lethal hit leaves 30 % health); **Full Arsenal** (weapon slot) |
| Construction | **Forward Foundations** (the stage's first tower at half price); **Field Repair** (the stage's first Core repair is free); **Vigil** (towers +30 % range in boss fights); **Last Bastion** (once a stage the Core survives a lethal hit at 25 %) |
| Industry | **Salvage Instinct** (elites drop double Scrap); **Dividend** (+15 Scrap a stage); **Magnetise** (Scrap flies in from the whole arena); **Deep Reserves** (+25 Scrap a stage) |
| Command | **Bargain Struck** (prices -10 %); **Veteran's Cache** (start with a random relic); **Wider Draft** (one reward reroll); **Relic Hunter** (a second start relic) |

Class nodes are in [Classes](Classes.md).

### Quests

One-time, shared by all classes. A completion shows a notice and never pauses. No quest counts in the guided run or in
Endless. Numbers: `QuestLedger`.

| Skill Point quest | Count | SP each |
| --- | --- | --- |
| Defeat 1,000 enemies with one weapon | 13 | 1 |
| Clear the game carrying six copies of one weapon | 13 | 1 |
| Buy every upgrade track of one weapon | 13 | 3 |
| Collect every card | 1 | 1 |
| Defeat each stage's boss | 5 | 1 |
| **Total** | **45** | **71 SP** |

| Alloy quest | Count | Alloy each |
| --- | --- | --- |
| Raise a tower type to its highest level in one run | 4 | 150 |
| Defeat 300 enemies with a tower type | 4 | 100 |
| Defeat 1,000 of an enemy type (Chaser, Bruiser, Ranged, Support, Area Control) | 5 | 150 |
| Defeat 50 elites of an affix (Anchor, Relentless, Splitshot) | 3 | 100 |
| Earn 8,000 Scrap in one run | 1 | 200 |
| Collect every Common / Rare / Epic / Legendary card | 4 | 100 / 150 / 200 / 300 |
| Clear a stage without the Core taking damage | 5 | 100 |
| Clear a stage with only one weapon type | 5 | 100 |
| **Total** | **31** | **4,000 Alloy** |

- A kill belongs to the weapon or tower whose shot or status finished the enemy.
- Carrying a second weapon type at any moment spoils the one-weapon quest of that stage.
- Class cards and co-op-only team cards do not count towards the collection.

### Achievements

55, defined in `Tools/achievements.json` (Steam id, English and German name and text). Groups:

| Group | Count | Covers |
| --- | --- | --- |
| story | 9 | guided run, five bosses, ending, all Core Logs, first relic |
| classes | 10 | four class unlocks, a clear with each class, all class cards |
| builds | 9 | loadouts, set bonus, towers, statuses, relics, Scrap (`ACH_CHAIN_TIER4` is now "Scrap Rush": 8,000 Scrap in one run) |
| mastery | 7 | kills, cards, elites, level 70, a full tree, first Ascension rank |
| challenges | 5 | untouched Core, one weapon type, no towers, Core below 5 %, a clear under 20 minutes of active time |
| endless | 5 | rounds 3, 5, 10, 15, 20 |
| heat | 10 | a win on Heat 1 to 10 with every class |

- An achievement is recorded in the profile first and sent to Steam by the player build. The Editor never talks to Steam.
- The guided run earns only its own achievement, Endless only its five.

### Run timer, history and run end

- Two clocks: **active** time stops in pause, rewards and tutorial panels and runs in the shop and build browser; **real**
  time never stops. Both continue after Continue. A clock on the HUD is off by default (Settings).
- `RunHistorySaveData` is its own file per profile: the last 50 runs plus the best run per stage reached. Endless runs have
  their own list with the same limit.
- A run is recorded when it ends. "End run" in the pause menu records it as abandoned. Leaving to the menu for a later
  Continue, and the guided run, record nothing.
- An entry holds the result, stage, wave, both times, weapons and tiers, cards, relics, towers, earnings, kills, Heat,
  Ascension rank and number of players.
- The run end has a **Rewards** page that lists XP, Alloy and SP by source (`RewardSource`), a "New this run" row (`RunNews`),
  and one next-goal line: the cheapest unlock that can be bought, else unspent SP, else a quest at 75 % or more
  (`NextGoalRules`). All of it survives Continue.

### The Progression screen

Tabs: **Unlocks, Upgrades, Map, Ascension, Quests**. A tab shows how many things can be bought on it.

- **Unlocks:** buyable first, owned ones folded into one row.
- **Upgrades:** items on the left, the item's tracks in the middle, the detail on the right, no scrolling.
- **Map:** all four branches on one map, with a row to switch between the unlocked classes. LB / RB step through the
  branches. A refused purchase shakes the panel and shows the reason in red.

## Where it lives

| Part | Place |
| --- | --- |
| Saved values, levels | `Scripts/SaveSystem/MetaProgressionSaveData.cs` |
| Paying rewards | `Scripts/MetaProgression/MetaRewardLedger.cs` |
| Service for menus | `MetaProgressionService` |
| Values frozen for a run | `RunProgressionSnapshot`, `SkillModifierSnapshot`, `UpgradeSnapshot` |
| Tree rules and data | `SkillTree/SkillTreeRules`, `SkillTreeDefinitionData`, `SkillEffectTarget` |
| Upgrade rules | `Upgrades/UpgradeRules`; status tracks also `Gameplay/Combat/StatusUpgrades` |
| Quests | `Quests/QuestLedger`, `Gameplay/Waves/GameplayQuestTracker` |
| Achievements | `Achievements/AchievementLedger`, `Gameplay/Waves/AchievementTracker`, `SteamPlatform` |
| Timer and history | `Gameplay/Waves/RunTimerService`, `SaveSystem/RunHistoryRecorder`, `SaveSystem/RunHistorySaveData` |
| Screen | `MetaProgressionRouteTargetController`, `MetaProgressionRouteTargetPresenter`, `ProgressionUpgradesView`, `ProgressionMapView`, `SkillTreeGraphPresenter` |
| Records screen | `UI/MainMenu/RecordsPanelView` |
| Data | `Assets/ScriptableObjects/MetaProgression/` |
| Tests | `HudAndProgressionTests`, `NextGoalRulesTests`, `RewardSourceTests`, `ProgressionShelfTests`, `ProgressionMapClassTests`, `StatusTrackUpgradeTests`, `UpgradeTrackRetuneTests` |

## Decisions

- Unlocks widen the pool; only upgrades raise values, and each track has a ceiling, so permanent progress never outweighs
  the build of a run (2026-09-21).
- Upgrades have no refund (2026-09-22).
- Respec is all or nothing: free once per tree version, then 30 Alloy (2026-09-22).
- Alloy comes only from bosses, elites and quests, not from finishing a run (2026-09-22).
- XP per wave and extra per boss, so that a run lost at the Stage 1 boss still pays (2026-09-29).
- Bosses pay no SP; SP comes from levels and one-time quests (2026-09-29).
- Quests are one-time, because a singleplayer game needs no rotating chores (2026-09-29).
- Weapon tracks cost base 2 and Fire Speed 7, a third less than before, so that mastering the weapons is in reach (2026-12-26).
- Ascension opens at the level cap, not when the tree is full (2026-09-29).
- Level and earned SP are shared, the tree is per class (2026-09-30).
- The history holds finished runs only (2026-09-28); an ended run counts as finished (2026-12-09).
- The live run timer is off by default, so the game does not feel like a speedrun (2026-09-28).
- Status weapons get status tracks instead of crit tracks and keep Damage (2026-12-22).
- Fire Speed and Build Discount have fewer, larger ranks at the same total, because the old steps could not be seen
  (2026-12-22).
- Co-op-only cards do not count towards the collection (2026-12-26).
- 8,000 Scrap in one run replaced the quest and the achievement of the removed Factory (2026-12-26).

## Limits and traps

- `SkillEffectTarget`, the upgrade stat enum, `RewardSource` and the unlock enums are saved by index. Only append.
- Nothing bought or earned during a run changes that run: read `RunProgressionSnapshot`, never the save.
- The ledgers, New Run and `MetaProgressionService` all write the same meta save. Take the save manager's current copy
  before a change and never keep an old one, or a purchase overwrites what another writer saved. Achievements are awarded a
  frame later for this reason.
- Old names stay in ids: `ParagonLevel` is Temper, `ACH_CHAIN_TIER4` is Scrap Rush, quests are stored under `vanguard`.
- Code comments still call 212 SP the exact tree cost. That was true for nine weapons; with thirteen, 232 SP can be earned
  and a full tree leaves 2 to 11 SP over.
- Adding a weapon adds three quests and 5 SP.
- A friend's status upgrades do not work online on the host's enemies yet (`shortcut` in `StatusUpgrades`).
- Save versions and migrations are in [Save_and_Architecture](Save_and_Architecture.md).
