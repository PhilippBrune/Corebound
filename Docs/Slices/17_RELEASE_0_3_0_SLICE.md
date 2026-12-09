# Slice 17 — Release 0.3.0 build plan

Status: **done 2026-12-08** - P1-P13 built (incl. P3b, P8b, P8c), build `windows 0.3.0` succeeded, patch notes
`Docs/Steam/patch_notes/0.3.0.txt`; not committed, not uploaded. Owner checks in OPEN_TOPICS ("0.3.0 by hand").
Planned 2026-12-07; packages ran one after another, one agent each, each compiled and tested in the Editor.

Implements the owner decisions of 2026-12-07 in: `Docs/Specs/DIY/FACTORY_CHAINS_2026-12-07.md`,
`FACTORY_DISPLAY_2026-12-07.md`, `STATUS_ECONOMY_FACTORY_CARDS_2026-12-07.md`, `WEAPON_MODIFIERS_2026-12-07.md`,
`RUN_REWARD_SUMMARY_2026-12-07.md`, `SABOTEUR_SPLITTER_MORTAR_ART_2026-12-07.md` (decisions at the top of each).
Docs only: `WEAPON_FEEL`, `GROUND_TILES_PNG`, `WEAPON_SLOT_RARITY` (all 2026-12-07).

Plan written by reading the code (Grep/Read, no graphify, nothing compiled). Rules for every package
(CLAUDE.md): Profile 2 only, test from `MainMenu.unity`; no `.cs` edit while an autopilot run plays
(wait for `restored the active profile`); focus the Heartforge window before a run; Edit Mode tests via
`run <part of class name>` in `TestRequest.txt` (`[Tests]` lines); new strings get `_xDe` /
`LocalizationService.Resolve(en, de)` with real German in the C# default; no commit; `graphify update .`
after adding classes.

---

## 0. Corrections to the proposals (checked in code)

| Proposal claim | Code |
| --- | --- |
| "`CardService.ContainsSelected`" | It is **private** (`CardService.cs:1345`); the public one is `CountSelected(cardId)` (`:191`). |
| chain cards "non-stackable" | `CardData.Stackable => true` is hard-wired (owner 2026-09-21); `_stackable` is authored on 88 assets but read nowhere. Needs a **new** field (`_unique`); do not revive `_stackable`. |
| node names need `_displayNameDe` | Already exists (`ProductionNodeData.cs:21`). Missing: `ProductionChainData._displayNameDe`. |
| Describe line "Tier 2 · Support pulse +4 / 8 s" | `DescribeActiveProduction()` prints "Factory T2 5/7 amplified (+1 towers)"; no per-node rate text exists. |
| counter with "run total in its tooltip" | The combat HUD has no tooltips (controller-first). The run total goes on the pages. |
| "the pager" | `RunOverlayView` only toggles summary ↔ damage (`ToggleDamagePage`, `:499`). Pause is the same view with 4 fixed tabs (`_tabs = new Chip[4]`, `WaveStatePresenter` `% 4` at `:982`). Built in code (MenuKit); new pages need no scene edit. |
| M1 "add `_weaponIdFilter`" | **Already built**: `WeaponModifierData._requiredWeaponId` + `AppliesTo()`, honoured in `WeaponModifierState.Rebuild` (`:148`); describer appends "(beam only)" (`WeaponModifier_BeamPierceDamage`). M1 = one Edit Mode test. |
| Heat Sink "capped" | `HeldDamageRamp` is uncapped (`PlayerCombatController.cs:595`); Beam set bonus "Beam Perfected" uses 0.25/s uncapped (`Weapon_Beam.asset:78`). A cap is new and changes Beam too. |
| FullRing "every Nth" | `FullRing` is a bool (`value > 0`); set bonuses author it as 1, so value ≥ 2 can mean "every Nth volley". |
| Market Insider "offer count hook" | The count is one line (`ShopService.cs:248`, `_maxOfferCount: 3`), but the UI has exactly 3 slots (`ShopPresenter._slotRoots[3]`, `ShopSlot0..2`, `CardScreenLayoutTool` loops `< 3`). That is the real work. |
| War Chest | `Card_HoardersEdge` (Rare, `WeaponDamagePerHundredScrap` 0.03, live, uncapped) already does "damage per 100 Scrap held"; War Chest as proposed is strictly weaker (Risks). |
| Cascade Failure "new" | It is the Catalyst's `SpreadContagionOnDeath` (`CombatHitReceiver.cs:519`, 2+ statuses) with threshold 3 and a card radius. Reuse it. |
| "Catalyst gets the cards in its leaning list" | No per-card list; classes favour **tags** (`CharacterData._favouredTags`). Tagging is enough. |
| Brittle Frost "12 % chance to Freeze" | No freeze-chance hook; needs a new `WeaponModifierTarget`. |
| R1 "three string lists and a counter" | Not enough: classes, Core Logs and the second slot compare against a snapshot taken in `RunNews.Begin` (`WaveManager.Awake:266`, also on Continue). Persist the start snapshot too. |
| R2 "untouched-wave bonus" as a source | It pays in-run **Scrap** (`CoreDefenseDirector.cs:118`). `MetaRewardLedger` totals also reset on Continue (`WaveManager.cs:257`). |
| autopilot "quit + Continue" | No such path in `DebugAutopilot.cs`. |
| `NetBossMarks` shows the shell online | Yes, without code change, if the object's name starts with `BossMark`, sits under `EnemyMarks.Root`, and its sprite comes from `DebugSpriteFactory.LoadProjectSprite`. |
| Card count | 88 `Card_*.asset`; `CardPool_Default._cards` lists ~87. Records read the pool via `MetaProgressionDefinitionData._cardCollection`; offers via `CardService._cardPoolData`. |

## 1. As is

- **Factory:** `FactoryService.cs` on SampleScene `CombatRuntime` (GameObject `100002000`, component `&100002023`, `_chains:` one GUID `88e6c6ed…`). One payout point: `HandleTrigger` (`:167`): tier gate → `ApplyAmplifiers` → `_resourceWalletService.AddReward(raw)` → `RecordProduction`. Triggers: `OnCombatantDied`, `Update`/`TriggerTowerPulse` (Combat/BossCombat only), `OnWaveCompleted`, all through `ForEachNodeOfType`. Tier: `ResolveChainTier`. Readouts `HighestChainTier`, `ActiveAmplifierMultiplier` across all chains. Production state is not saved.
- **Factory data:** `ProductionChainData` (`_chainId`, `_displayName`, `_nodes`, `_modifierData`, `_tiers[]`; script GUID `97c08d45d85342549271f4e0d9051fe1`). `ProductionNodeData` (`_nodeId`, `_displayName(De)`, `_triggerType`, `_baseAmount`, `_maxAmountPerTrigger`, `_requiredChainTier`, amplifier fields, `_pulseIntervalSeconds`, `_requiredTowerId`; script GUID `a13cf76f9b32423faa689941acf2f147`). `ProductionTriggerType { EnemyKilled, TowerPulse, WaveCompleted }` by index. Assets in `Assets/ScriptableObjects/Gameplay/Factory/`.
- **Readouts:** `FactoryChainIndicatorPresenter.cs` built in code (`Build(parent, font)`): 4 pips + `_bonusText`, root 170×22 at (18,18), refresh 0.35 s, hidden at tier 0 without bonus. `TowerService.BuiltTowerUpgradeLevels` / `BuiltTowerIds` (`:70-72`); tower spending through `TryCommitPurchase` (`:1150`).
- **Cards:** `CardData` (script GUID `04b43e4f37ab4f7ba068087eaf824db0`): `_cardId`, `_displayName(De)`, `_description(De)`, `_rarity` (0 Common, 1 Rare, 2 Epic, 3 Legendary), `_tags`, `_effects`, `_weaponModifiers`, `_stackable` (ignored), `_grantedWeapon`, `_requiredCharacterId`. `CardEffectData` script GUID `3be5cfef780948cc97a6ae34ba3be9db` (`_target`, `_operation` 0 Add / 1 Multiply, `_value`). `CardEffectTarget` up to **54** (`TeamConvergence`); targets without a field land in `CardModifierSnapshot._open`, read via `CardService.Total(target)`. **Never start a new target name with `Team`** (`NetTeamHands.ResolveTargets` `:32` syncs every `Team*`). `CardTagType`: Weapon 0, Projectile 1, Tower 2, Resource 3, StatusEffect 4, Burn 5, Freeze 6, Critical 7, Poison 8, Shock 9, Bleed 12. Offers: `BuildRewardOffer` → `CanOfferCard` (`:746`) → `ResolveOfferWeight`. Statics for hit receivers: `CardService.PublishTeamStatics` (`:927`) → `RunCombatEffects.Set(...)`; guest hands `CardService.GuestHands`, P1 `PrimaryHand`.
- **Card text:** `CardEffectDescriber.DescribeLines` / `TryDescribeMechanic` / `DescribeWeaponTargetCore`. Guard test `CardFacePresentationTests.Describe_ReproducesTheFrozenText_ForEveryCardAsset_InBothLanguages` vs `Assets/Editor/Tests/FrozenCardEffectDescriber.cs`: every new sentence must exist in **both** (frozen `default:` delegates to `CardEffectDescriber.TeamSentence`). `EveryCardAsset_GetsAFaceWithAHeroAndAtMostThreeLines`; `CardDistinctnessTests` (no two non-class, non-weapon cards share `_effects`).
- **Status:** `CombatHitEffects.cs` (`RunCombatEffects`, `PlayerSupportRules`). `CombatHitReceiver.cs`: `ReceiveHit` → `ApplyStatusAmplifiers` (`:1084`) → `TryApplyStatus` → `ApplyHitEffects` (`:388`) → `ChainShock` (`:426`); `UpdateStatuses` (`:826`); `HandleDeath` (`:775`): `SpreadPoisonOnDeath`, `SpreadContagionOnDeath`, `JumpBurnOnDeath`, then `RaiseCombatantDied` (statuses still present). Player shots: `PlayerCombatController.CreateDamageContext` (`:845`); `NetShots` forwards `Status`, `HitEffects`, `FrozenCrit`.
- **Weapons:** `WeaponModifierTarget` up to 20 (`BleedChance`); `WeaponModifierState.Rebuild` / `Apply` / `RuleSignature` (script GUID `8e9908ec259842c40a906a89b66d0667`); assets `WeaponModifier_*.asset`. Volley code `PlayerCombatController.cs:572-622`; FullRing stat lines `:800`, `:996`.
- **Shop:** `ShopService.BuildOffers` (`:227`); `ShopPresenter` finds `ShopSlot{i}` under `ShopCanvas/ShopScreen/ShopOfferPanel`, deactivates empty slots (`:302`); `CardScreenLayoutTool.cs` lays out 0-2, `CardSpacing = 470`.
- **Run end / pause:** `WaveStatePresenter.cs`: `ShowPauseScreen` (`:1181`, Perks/Player/Towers/Settings), `OnInventoryPressed` (`:772`) and `Hit.Damage` click (`:1104`) → `ToggleDamagePage`; `BuildRunSummary` (~`:1430`), `BuildEndlessSummary` (`:1502`), `AddExperienceBar` (`:1613`), `AddNews` (`:1575`), `AddDamageSplit` (`:1558`). `RunOverlayView.cs` (sealed, not partial): `Summary`, `BuildDamagePage`, `ShowDamage`, `Open(page)`.
- **News / rewards / save:** `RunNews.cs` static in memory; `RunDamageLedger.cs` pattern; `MetaRewardLedger.cs` callers `WaveManager.cs:207/1697` (kills), `:1006` (wave XP), `:1066` (boss), `:1089` (Endless relic XP), `:1768` (Endless bank), `:1955` (elite Alloy); `QuestLedger.cs:589/595`. `RunSaveData.cs` JsonUtility, append with `??=`, `_runStartedUtcTicks` exists. `WaveManager.Awake` (`:251`) runs on New Run and Continue. Next-goal inputs: `MetaProgressionSaveData.AlloyBalance`, `TryPurchase`, `UnlockDefinition.Cost` (Alloy) / `RequiresUnlockId`, `QuestLedger.ResolveProgress(...)`; `MetaProgressionService` only in MainMenu → the rule is a static reading the save.
- **Enemy art:** `EnemyRuntimeController.ResolveStageSpritePath` (`:1661`, saboteur → Chaser, splitter → Bruiser); tints `Enemy_Saboteur {0.55,1,0.6}`, `Enemy_Splitter {0.85,0.55,1}`. Mortar `PlaceShells` (`:861`, `BossArenaMarks.Disc` under `EnemyMarks.Root`), `FadeShells` (`:898`), `LandShells` (`:906`).
- **Autopilot:** `grant` parsed `:458`, but `ApplyGrantOnce` (`:2343`) **returns in solo runs**. `cards` uses `NewMechanicCards` (`:4027`), logs `CARDS <state>: … scrap= weaponDmg=` (`LogCardsWave` `:4094`). `SUMMARY` in `LogRunSummary` (`:4487`, has `ledger[...]`); `lose` sample news `:2678`.
- **Asset YAML by hand:** copy an asset of the same type, change `m_Name`, ids, values. `.meta` = the 8-line `NativeFormatImporter` block of `Card_HoardersEdge.asset.meta` (`mainObjectFileID: 11400000`) with a new unique 32-hex `guid` (grep `Assets/` first). References `{fileID: 11400000, guid: <guid>, type: 2}`. The watcher ignores same-size rewrites: change the file length to force a refresh.

---

## 2. Packages in build order

### P1 — Card plumbing shared by all new cards
- `CardData.cs`: `[SerializeField] bool _unique;`, `Stackable => !_unique`; `_installsLine` / `_installsLineDe` + `InstallsLine` (Resolve).
- `CardEffectTarget.cs` append, fixed indices: 55 `FrozenCritDamageBonus`, 56 `ThermalShockBonus`, 57 `PlagueConductor`, 58 `HaemorrhageTickRate`, 59 `CascadeRadius`, 60 `WarChestPerHundred`, 61 `EliteScrapCache`, 62 `TowerSpendRefund`, 63 `ShopExtraOffers`. None start with `Team`.
- `WeaponModifierTarget`: append `FreezeChance = 21`.
- `CardEffectDescriber.cs`: `public static string ReleaseSentence(CardEffectTarget, float)` (null when unknown), called from `TryDescribeMechanic`'s `default` before `TeamSentence`; cases filled by P5-P7. `DescribeLines` (non-weapon) appends `TextLine(CardStat.Scrap, "Installs: …" / "Installiert: …")` when `InstallsLine` is set.
- `FrozenCardEffectDescriber.cs`: `default:` → `TeamSentence(...) ?? ReleaseSentence(...)` (check `Append` handles null); same Installs sentence in `Describe`.
- `CardService.cs`: `public static bool AnyHandHolds(string cardId)` (PrimaryHand + GuestHands, `CountSelected > 0`).
- `DebugAutopilot.cs`: solo branch in `ApplyGrantOnce` (holders = `_playerCombat`); `LogCardsWave` also when a grant is set. Report the parser's token order (`:430-610`), e.g. `grant Card_X,Card_Y god 1`.
- Tests `Assets/Editor/Tests/ReleaseCardTests.cs`: a `_unique` card refused on second `TryApplyCard` and not offered; Installs sentence in both languages; `run CardFace`, `run CardDistinct` green.
- Autopilot `grant Card_HoardersEdge god 1`: `GRANT P1 Card_HoardersEdge: held`, `CARDS` with `weaponDmg=` > 1.00 at Scrap ≥ 100.

### P2 — Factory core: filters, chain gating, CriticalHit, ledger
- `ProductionTriggerType`: append `CriticalHit` (3).
- New `ProductionStatusFilter.cs`: `[Flags] { None 0, Burn 1, Poison 2, Bleed 4, Freeze 8 }` (no Shock: no lasting state).
- `ProductionNodeData`: append `_requiresTargetStatus`, `_amountPerExtraStatus`, `_countsTowerLevels`, `_triggerEveryNth` (0 = every), `_requiresCriticalEliteKill`.
- `ProductionChainData`: `_requiredCardId` (empty = always, Default unchanged), `_displayNameDe` (Default: "Schrott-Produktionskette").
- New pure `ProductionRules.cs`: `KillAmount(node, statusCount)`, `IsDue(ref counter, everyNth)`, `LevelWeight(levels, maxLevels)` (MAX counts double).
- `FactoryService`: `IsInstalled(chain)` (empty id or `CardService.AnyHandHolds`), skipped in `ForEachNodeOfType`, `Update` pulses, `EvaluateAllChainTiers`, `HighestChainTier`, `ActiveAmplifierMultiplier`, `DescribeActiveProduction`. `OnCombatantDied` passes victim statuses, `IsCritical`, `IsElite` through the filter (filtered kills return silently). Subscribe `CombatEvents.DamageTaken` (Player, crit, enemy/boss) → CriticalHit nodes with a per-node counter. `TriggerTowerPulse` with `CountsTowerLevels` → `_towerService.SumBuiltTowerLevels()`. After `AddReward` in `HandleTrigger`: `RunFactoryLedger.Record(chainId, nodeId, gained)`.
- `CombatHitReceiver.HasStatus(t) => _activeStatuses.ContainsKey(t)` (not `TryGetStatus`: a killing tick's status is already expired).
- `TowerService.SumBuiltTowerLevels()` (MAX = level == `UpgradeLevels.Length`).
- New static `RunFactoryLedger.cs`: `Record`, `BeginRun/BeginWave/BeginStage`, `WaveTotal/StageTotal/RunTotal`, `Rows()` sorted by run. Begin in `WaveManager.Awake` beside `RunDamageLedger.Begin()` (`:265`); wave/stage from `FactoryService.OnWaveStarted`. `// shortcut: a Continue starts the sums again, like RunDamageLedger`.
- Tests `FactoryChainTests.cs`: KillAmount 0/1/3 + cap, IsDue 9 vs 10, LevelWeight, IsInstalled, ledger reset and sort.
- Autopilot `god 1` without chain cards: default chain pays as in 0.2.14 (`scrap=`).

### P3 — The three chains and their cards
Tiers per chain: T1 at `_requiredTowersBuilt: 1`, T2 at 3; `_modifierData: {fileID: 0}`.

| Chain (`_chainId`, `_requiredCardId`) | Nodes |
| --- | --- |
| `ProductionChain_Reclamation` (`chain_reclamation`, `card_reclaimer_rig`) "Reclamation Line" / "Rückgewinnungslinie" | `node_reclaim_kill` EnemyKilled, Burn\|Poison\|Bleed, base 2, +1 per extra, max 4, tier 0; `node_reclaim_works` same filter, base 1, max 2, tier 2 |
| `ProductionChain_Pressure` (`chain_pressure`, `card_pressure_manifold`) "Pressure Line" / "Drucklinie" | `node_pressure_levels` TowerPulse, countsTowerLevels, base 1, 10 s, max 8, tier 0; `node_pressure_surge` same, 20 s, max 4, tier 2 |
| `ProductionChain_Precision` (`chain_precision`, `card_precision_assay`) "Precision Line" / "Präzisionslinie" | `node_precision_crits` CriticalHit, every 10th, base 3, tier 0; `node_precision_elite` EnemyKilled, requiresCriticalEliteKill, base 8, tier 0; `node_precision_focus` CriticalHit, every 10th, base 2, tier 2 |

| Card | Rarity | `_unique` | Tags | Installs |
| --- | --- | --- | --- | --- |
| `Card_ReclaimerRig` | Rare | 1 | 3, 5, 8 | Reclamation Line / Rückgewinnungslinie |
| `Card_PressureManifold` | Rare | 1 | 3, 2 | Pressure Line / Drucklinie |
| `Card_PrecisionAssay` | Rare | 1 | 3, 7 | Precision Line / Präzisionslinie |

`_effects: []`, prose with real numbers (en + de). Append the 3 card GUIDs to `CardPool_Default._cards`, the 3 chain GUIDs to `SampleScene.unity` `&100002023 _chains:` (scene closed, or via Inspector). Node `_displayNameDe` in YAML.
- Tests: `run CardFace`, `run CardDistinct`, `run FactoryChain`.
- Autopilot one run per card (`grant Card_ReclaimerRig class catalyst god 1`, `grant Card_PressureManifold towers god 1`, `grant Card_PrecisionAssay god 1`; token order from P1), new line `FACTORY <state>: wave=N waveScrap=X stage=Y run=Z nodes[id=amt …]`. Target 10-15 % of stage Scrap for a leaning build; log the share, adjust bases if far off.

### P4 — Factory counter and Factory page (pause + run end)
- `FactoryChainIndicatorPresenter`: third text `_scrapText` "+46" in the Scrap colour (root ~230 wide); visible when `tier > 0 || hasBonus || RunFactoryLedger.WaveTotal > 0`; resets at the next WaveStarted, so it still shows in the Intermission. No "⚙" unless the font has it. Hidden for an online follower.
- `FactoryService.CollectRows(List<FactoryRow>)`: one row per node of every chain: label (+ chain name for non-default), rate ("2 / kill" / "2 / Kill", "4 / 8 s", "12", "3 / 10 crits" / "3 / 10 Krits", amplifier "+40 %"), stage and run amounts, dormant reason ("needs tier 2" / "braucht Stufe 2", "needs a Mortar" via tower name, uninstalled chain: one row "needs the Reclaimer Rig card" / "braucht die Karte Reclaimer Rig").
- `RunOverlayView` → `partial`; new `Assets/Scripts/UI/Gameplay/RunOverlayView.Factory.cs` with `BuildFactoryPage(parent)` (Source | Rate | This stage | Run, dormant rows `MenuKit.Secondary`). One builder, two hosts: pause tab `PauseTab.Factory` before Settings (`_tabs` 5, `% 4` → `% TabCount` at `WaveStatePresenter.cs:982`, name "Factory" / "Fabrik"); run end: `ToggleDamagePage` → `CycleSummaryPage()` over [summary, damage, factory], rename both callers (`:775`, `:1104`), keep `IsDamagePageOpen` users compiling; the button names the next page. `Summary.Factory` filled in both summary builders.
- Autopilot: `SUMMARY` `factory[node=amt …] factoryTotal=N walletGain=M` (`#if UNITY_EDITOR` `ResourceWalletService.DebugRewardTotal`); shots `pause_factory`, `run_summary_factory`. Runs `grant Card_PressureManifold towers god 1` (factoryTotal ≤ walletGain), `small god 1`, `wide god 1` (5 tabs fit).

### P5 — Five status cards
- `WeaponModifierState`: `FreezeChance` (Add, Clamp01, reset, RuleSignature).
- `PlayerCombatController.CreateDamageContext`: no status rolled and `FreezeChance` rolls → `Freeze`.
- `RunCombatEffects.SetStatusCards(frozenCritBonus, thermalShock, plagueConductor, haemorrhageRate, cascadeRadius)`, published from `PublishTeamStatics`.
- `CombatHitReceiver`: Thermal Shock in `ApplyStatusAmplifiers` (frozen + Burn hit → × (1 + bonus), Freeze removed; check the slow ends); Brittle Frost (frozen crit × (1 + bonus)); Plague Conductor in `ChainShock` (each struck receiver also gets Poison); Haemorrhage in `UpdateStatuses` (Bleed on a burning enemy advances `dt × rate`); Cascade: generalise `SpreadContagionOnDeath` → `SpreadStatusesOnDeath(radius, minStatuses)`, called for the Catalyst (2) and the card (3) + `SpawnSplashBurst`, no extra damage. `#if UNITY_EDITOR` counters `DebugThermalShocks`, `DebugPlagueArcs`, `DebugCascades` on the `CARDS` line. Pure math as `RunCombatEffects` statics.
- Describer `ReleaseSentence` 55-59, `FreezeChance` weapon line in both describers.

| Card | Rarity | Tags | Effects |
| --- | --- | --- | --- |
| `Card_BrittleFrost` | Common | 6, 4 | `WeaponModifier_BrittleFrost` (FreezeChance 0.12) + `CardEffect_BrittleFrost` (55, Add, 0.15) |
| `Card_ThermalShock` | Rare | 5, 6 | 56, Add, 0.6 |
| `Card_PlagueConductor` | Rare | 9, 8 | 57, Add, 1 |
| `Card_Haemorrhage` | Rare | 12, 5 | 58, Add, 2 (unique, or define stacking) |
| `Card_CascadeFailure` | Legendary | 4 | 59, Add, 2.5 |

- Tests `StatusPairRuleTests.cs`: Thermal Shock math only when frozen; Haemorrhage halves time to burst; Cascade threshold 2 vs 3; FreezeChance via `Rebuild`.
- Autopilot `grant <the five> loadout class catalyst god 2`: counters > 0, `GRANT … held` ×5.

### P6 — Economy: War Chest, Salvage Rights, Reinvestment
- New `Assets/Scripts/Gameplay/Cards/EconomyCardDriver.cs`, added by `WaveManager.Awake` via `GetOrAdd`. War Chest: on WaveStarted `PrimaryHand.WarChestBonus = EconomyCardRules.WarChest(wallet, total(60), cap)`, added in `CardService.WeaponDamageMultiplier`. Salvage Rights: elite death → `wallet.AddReward(total(61))`, host/solo only (pattern `TeamCardDriver.OnCombatantDied`). Reinvestment: `TowerService.TryCommitPurchase` adds to `EconomyCardRules.TowerSpendSinceRefund`; on WaveCompleted `wallet.AddFlat(round(spent × total(62)))`, reset; `// shortcut: a pending refund is lost on Continue`.
- Describer cases 60-62. Assets `Card_WarChest` (Rare, 3+0, 60), `Card_SalvageRights` (Common, 3, 61 = 25), `Card_Reinvestment` (Rare, 3+2, 62 = 0.2). War Chest numbers: see §4.
- Tests `EconomyCardTests`: War Chest at 0/99/100/1499/99999, Reinvestment rounding.
- Autopilot `grant Card_WarChest,Card_SalvageRights,Card_Reinvestment towers god 2`.

### P7 — Market Insider (fourth shop slot; touches a scene)
- `ShopPresenter`: 4 slots, slot 3 optional. `CardScreenLayoutTool`: create `ShopSlot3` if missing, lay out 4 centred to fit 1920 × 1080 (e.g. 4 × 360 + 3 × 60); keep centring with 3 offers via a `ShopSlotRow` with `HorizontalLayoutGroup` (inactive children skipped); presenter finds `ShopSlotRow/ShopSlot{i}` with fallback. Never move slots from the presenter. `apply` in `CardLayoutRequest.txt` → `[CardLayout] … ShopCanvas.unity: saved, 4 card faces`.
- `ShopService.BuildOffers`: `MaxOfferCount + round(PrimaryHand.Total(ShopExtraOffers))`, cap 4.
- `Card_MarketInsider` (Common, 3, unique, 63 = 1), describer case 63.
- Test `EconomyCardTests.ShopOfferCount`. Autopilot `grant Card_MarketInsider god 1` (4 faces), `small grant Card_MarketInsider god 1`, a run without (3 faces, centred), `pad` navigation over 4.

### P8 — Five weapon-modifier cards + M1 test
- Ring Discharge: `WeaponModifierState.FullRingEveryNth` (value ≥ 2; smallest wins; value in (0,2) keeps the bool; in `RuleSignature`); `PlayerCombatController.cs:602-607` ring = `FullRing || (EveryNth > 0 && VolleyCount % EveryNth == 0)`; describer "every 6th volley fires a full ring" / "jede 6. Salve feuert einen vollen Ring" in both describers; `CardEffectLine.cs:145` combine like `CriticalEveryNthShot` (min).
- Heat Sink cap: see §4 owner decision.

| Card | Rarity | Tags | Modifiers |
| --- | --- | --- | --- |
| `Card_RailAccelerator` | Rare | 1 | ProjectileSpeed ×1.35, AdditionalPierce +1 |
| `Card_Choke` | Common | 1 | SpreadAngle ×0.6 |
| `Card_HeatSink` | Rare | 0 | HeldDamageRamp +0.06 |
| `Card_FusedRounds` | Common | 1 | ExplodeOnExpire 1 |
| `Card_RingDischarge` | Rare | 1 | FullRing 6 |

- Tests `WeaponModifierCardTests`: `_requiredWeaponId` changes only its weapon (M1); ring at 1 vs 6; ramp cap.
- Autopilot `grant <the five> arsenal god 1`; then `arsenal god 1` without (Nova still rings every volley).

### P9 — R1: RunNews survives Continue
- `RunSaveData` append: `_newsRunTicks`, `_newsWeapons`, `_newsAchievements`, `_newsQuests`, `_newsNewCards`, `_newsClassesAtStart`, `_newsLogsAtStart`, `_newsSlotAtStart`, `_newsHasSnapshot` (`??=` style).
- `RunNews.Begin(..., ISaveManager)`: ticks match `RunStartedUtcTicks` → restore lists + snapshot; else snapshot and write. Every add writes the save. Remove the shortcut comment. Verify `_runStartedUtcTicks` survives Continue (else a GUID string). Caller `WaveManager.cs:266`.
- Tests: extend `RunNewsTests` (round-trip, restore vs fresh). Autopilot `resume` variant if ≤ ~80 lines, else owner check.

### P10 — R2: reward-source page
- `MetaRewardLedger`: `enum RewardSource { Kills, Waves, Bosses, Elites, Quests, Levels, Heat, Endless }`, per-source XP/Alloy/SP; `GrantExperience` gets a `source` parameter (`WaveManager.cs:1006` Waves, `:1089`/`:1768` Endless); Heat share = `scaled − raw` in `ScaleExperience` (not Endless); level SP from `SkillPointsGranted`; quests from `NoteQuest*`. Persist sources **and** run totals in RunSaveData under P9's ticks key.
- Page `RunOverlayView.Rewards.cs` (Source | XP | Alloy | SP, sorted by XP) in P4's `CycleSummaryPage`; localised source names.
- Tests `RewardSourceTests` (raw + heat = scaled; sources sum to `RunExperience`). Autopilot `heat3 lose 1` → `SUMMARY rewards[...]`, shot `run_summary_rewards`.

### P11 — R3: next-goal line
- New static `Assets/Scripts/MetaProgression/NextGoalRules.cs` `Resolve(save, definitions, collectedCardIds)`: cheapest affordable Unlock with its requirement met ("Next: … – 120 Alloy" / "Als Nächstes: …"), else unspent Skill Points, else nearest quest ≥ 75 % ("Quest: … 8 / 10"); null otherwise.
- `Summary.NextGoal` under `_xpGroup`, filled in `AddExperienceBar`; `#if UNITY_EDITOR` `[RunEnd] next goal: …`.
- Tests `NextGoalRulesTests`. Autopilot `lose 1`.

### P12 — Saboteur, Splitter, Mortar-shell wiring (needs the art on disk + mirror)
- `EnemyRuntimeController`: `SaboteurSpritePath`, `SplitterSpritePath` for every stage (`:1702-1705`); match the scaling of the 911 × 911 Relay Warden / Zone Denier sprites.
- `Enemy_Saboteur.asset`, `Enemy_Splitter.asset`: `_spriteTint` white.
- Mortar: in `PlaceShells` one `SpriteRenderer` per spot named `BossMarkShell` under `EnemyMarks.Root`, sprite via `LoadProjectSprite`, above the disc; `FadeShells` scales 1.6× → 1× of ~40 px at 1080p; removed with the discs. Check `LoadProjectSprite` registers `PathBySprite` (then `NetBossMarks` syncs it unchanged).
- `sync` + `validate` in `ArtPipelineRequest.txt`. Autopilot `steam strong3 mortal boss 3`, `steam strong3 mortal 3`. Register Assets 150-152 → "placed and wired".

### P13 — Docs, version, build, patch notes
- Backlog §5/§6/§9/Meta; OPEN_TOPICS / CLOSED_TOPICS; Status lines of the nine proposals; both asset registers match the disk.
- CLAUDE.md autopilot additions (solo `grant`, `resume`, `FACTORY`, `factory[...]`, `rewards[...]`, `[RunEnd] next goal`) drafted in the hand-back for the owner.
- `graphify update .`; `windows 0.3.0` in `BuildRequest.txt` (focus the window; `[Build] version set` → `[Build] Succeeded`), then revert `UnityConnectSettings.asset` `m_Enabled`.
- `Docs/Steam/patch_notes/0.3.0.txt`: BBCode, EN + DE, `personal-voice` then `anti-ai`, covering 0.2.14 → 0.3.0 incl. weapon feel, tiles, slot rarity. No commit, no upload.

---

## 3. Dependencies and shared files

Order P1 → P13. P1 feeds P3, P5-P8; P2 feeds P3, P4; P4's page cycle feeds P10; P9's ticks key feeds P10; P12 needs only the art.

| Shared file | Packages | Rule |
| --- | --- | --- |
| `CardEffectTarget.cs` | P1 | indices 55-63 fixed in P1 |
| `CardEffectDescriber.cs` + `FrozenCardEffectDescriber.cs` | P1, P5-P8 | add cases, never reword; `run CardFace` after each |
| `CardService.cs` | P1, P6 | keep `AnyHandHolds` |
| `CardPool_Default.asset` | P3, P5-P8 | append GUIDs only |
| `CombatHitReceiver.cs` | P2, P5 | |
| `PlayerCombatController.cs` | P5, P8 | different methods |
| `WeaponModifierState.cs` | P5, P8 | both extend `Apply`, reset, `RuleSignature` |
| `TowerService.cs` | P2, P6 | |
| `FactoryService.cs` | P2, P4 | |
| `RunOverlayView.cs` (+ partials) | P4, P10, P11 | P4 introduces `CycleSummaryPage`; no second toggle |
| `WaveStatePresenter.cs` | P4, P10, P11 | add, do not restructure |
| `RunSaveData.cs` | P9, P10 | append; one ticks key |
| `WaveManager.cs` | P2, P6, P9 | one line each in `Awake` |
| `DebugAutopilot.cs` | P1, P3-P10, P12 | add lines only |
| `SampleScene.unity` | P3 | scene closed before a YAML edit |
| `ShopCanvas.unity` | P7 | through the layout tool only |

### P8b — Online: a new card works whoever holds it (owner 2026-12-08)
Owner: "fix it so it does not matter who holds them". Every card added in 0.3.0 must take effect online
when a friend (client) holds it, not only the host.
- Chain cards: `CardService.AnyHandHolds` (P1, its `shortcut:` comment) must also see online friends' hands.
- Status cards (targets 55-59): `RunCombatEffects` statics on the host must include friends' totals
  (`PublishTeamStatics`); find how friends' hands reach the host today (`NetTeamHands`, which syncs only
  `Team*` targets) and extend that path to targets 55-63 and the unique/chain card ids, rather than
  renaming targets to `Team*`.
- Economy: a friend's Salvage Rights / Reinvestment pay into the shared host-side Scrap; War Chest reads
  the holder's own wallet view.
- Remove the `shortcut:` comments this resolves.
- Test: Edit Mode where possible; play check `online god 1` + a player build started with
  `-netgrant Card_ReclaimerRig,Card_ThermalShock` (`[Net]` / `FACTORY` / `CARDS` lines on the host show
  the effect). Both PCs need 0.3.0.

## 3b. Owner decisions 2026-12-08 and parser facts from P1

- **War Chest:** at wave start, **+2 % weapon damage per 100 unspent Scrap, max +20 %**, fixed for the wave
  (P6: `WarChestPerHundred` value 0.02, cap 0.20). Distinct from Hoarder's Edge (live, uncapped).
- **Heat Sink:** only the card's own share stops rising after **8 s** of held fire; Beam Perfected and any
  other ramp stay uncapped (P8: split the card's ramp from the set-bonus ramp, do not cap
  `_fireHeldSeconds` globally).
- **Online:** new cards must work whoever holds them → package P8b.
- **Saboteur art:** wire it, drawn larger than the Zone Denier scale, with a rotation offset if its
  diagonal facing reads wrong; prove with an autopilot shot (P12).
- **`grant` token order** (P1, verified in the parser): `steam|trailer` → `small` → `wide` → `spendtest` →
  `tutorial` → `hints` → `layoutN` → `towers` → `heatN` → `coopmenuN` → `onlineN` → `coopN` →
  `grant <ids>` → `mortarfriend` → `notowers` → `endless` → `class <id>` → `node` → `pad` →
  `arsenal|loadout` → `records` → `progression` → `core` → `lose` → `cards` → `strongN` → `tough` →
  `legacyhit` → `mortal` → `boss` → `god` → `ascension` → stage. Ids comma-separated, no spaces.
  Corrected lines: P3/P4 `towers grant Card_PressureManifold god 1`; P5
  `grant <five> class catalyst loadout god 2`; P6 `towers grant Card_WarChest,Card_SalvageRights,Card_Reinvestment god 2`.
- **P1 as built:** `CardEffectDescriber.ReleaseSentence` (cases added by P5-P7) and a private `ReleaseStat`
  icon map; the frozen describer picks new sentences up through `?? ReleaseSentence`. The Installs line comes
  last on a card. `AnyHandHolds` cannot be unit-tested (`PrimaryHand` set in `Awake`): P2 tests
  `IsInstalled` through a pure overload. `ReleaseCardTests` reuses `TowerUpgradeSaveTests.FakeSaveManager`
  (now `internal`).

- **P2 as built (2026-12-08):** `ProductionRules` (`IsInstalled(id, Func<string,bool>)`,
  `MatchingStatusCount`, `KillAmount`, `IsDue`, `LevelWeight`); `RunFactoryLedger` (`BeginRun/Stage/Wave`,
  `Record`, `WaveTotal/StageTotal/RunTotal`, `RunAmount`, `StageAmount`, `Rows()` → `Row{ChainId, NodeId,
  Wave, Stage, Run}` sorted by Run). The `FACTORY <state>: wave= waveScrap= stage= run= tier= nodes[...]`
  autopilot line already exists (P3 need not add it). Flags serialize as ints: Burn|Poison|Bleed =
  `_requiresTargetStatus: 7`. `CountsTowerLevels` sums every built tower (ignores `_requiredTowerId`). A
  chain's first pulse comes one interval after its card is picked. **Pre-existing bug found:** a New Run's
  stage 1 wave 1 `WaveStarted` never reaches `FactoryService` (so the wave-start tier check skips it) →
  OPEN_TOPICS in P13.

- **P3 as built (2026-12-08):** chains `ProductionChain_Reclamation` / `_Pressure` / `_Precision`, seven
  `ProductionNode_*` assets, cards `Card_ReclaimerRig` / `Card_PressureManifold` / `Card_PrecisionAssay`
  (German names Rückgewinnungsanlage / Druckverteiler / Präzisionsprobe), pool and SampleScene `_chains`
  (4 entries). Editor-only `ResourceWalletService.DebugRewardTotal` and `walletGain=` on the `FACTORY` line
  exist already (P4 reuses them). First-round shares (god runs): Reclamation 27.5 % of the run, Pressure
  19.7 %, Precision 3.7 % without crit build / 9.2 % stage 2 with one. Retuned (unplayed): ReclaimKill 1 /
  +1 / max 3, ReclaimWorks max 1, Pressure 12 s / 24 s, PrecisionCrits 4, PrecisionFocus 3. The Default
  chain alone is ~40-50 % of Scrap income in god runs; Beam hits produce almost no crits.
  **Owner 2026-12-08:** Reclamation pays on every **2nd** status kill: honour `_triggerEveryNth` on
  EnemyKilled nodes (same per-node counter as CriticalHit) → P3b.
- **P3b as built (2026-12-08):** `FactoryService._nthCounters` + private `IsDue(node)` serve both
  CriticalHit and EnemyKilled nodes (only kills that pass the filters advance it). ReclaimKill every 2nd,
  base 1, +1 per extra, max 3; ReclaimWorks every 2nd, base 1, max 1; card prose updated en/de. Played
  shares: Pressure 14.6 % of the run (unchanged values), Precision 11.0 % with a crit build, Reclamation
  13.1 % stage 1 at the final values (stage 2 weak build 4.1 %; no status-heavy build played at base 1).
  P4: rate text for every-Nth kill nodes, e.g. "1 / 2 kills" / "1 / 2 Kills".
- **P5 as built (2026-12-08):** `RunCombatEffects.SetStatusCards(frozenCritBonus, thermalShockBonus,
  plagueConductor, haemorrhageRate, cascadeRadius)` called once at the end of `PublishTeamStatics` (P1 +
  local guests: first three summed, Haemorrhage/Cascade max) — P8b feeds friends' totals there and removes
  the `shortcut:` above `CascadeMinStatuses`. `SpreadStatusesOnDeath(radius, min)` (Catalyst 2, card 3),
  non-allocating. Cards Spröder Frost / Thermoschock / Seuchenleiter / Blutsturz / Kaskadenversagen;
  Plague Conductor and Haemorrhage unique. `WeaponModifierState.FreezeChance` uses ×31 in `RuleSignature`
  (P8 picks other primes). Brittle Frost and Thermal Shock also apply to tower hits. CARDS line counters
  `brittleCrits thermalShocks plagueArcs haemorrhageTicks cascades contagionSpreads`, all > 0 in play.
  The Editor hung on a D3D12 fence error during P3's 4th run (driver, not game code); the owner restarted it.

- **P4 as built (2026-12-08):** `FactoryRow` + pure `FactoryRowText` (`Rate`, `DormantReason`, `NeedsTier`,
  `NeedsCard`; tested in `FactoryChainTests`), `FactoryService.CollectRows`, `CardService.FindPoolCard`.
  `RunOverlayView` is `partial`; `RunOverlayView.Factory.cs` holds `BuildFactoryPage(parent, top, rowHeight)`
  (pause tab and run-end page). Run-end pages: `AddSummaryPage(root, en, de, hasContent, fill)` in the
  constructor, one line per page (P10: `AddSummaryPage(BuildRewardsPage(), "Rewards", "Belohnungen", s => …, ShowRewardsPage)`);
  `CycleSummaryPage()` skips pages whose `hasContent` is false; each page gets its own button naming the next
  page; `ShowSummary`'s last argument is now only the View / I glyph; `Hit.Damage` is `Hit.NextPage`.
  `RunOverlayView.TabCount` = 5. **Found:** the tier-pip indicator was built only on the procedural fallback HUD,
  whose canvas the authored HUD disables, so it never showed; it now also sits under the Economy group's Scrap
  feed (`WaveStatePresenter.EnsureFactoryIndicator`). Wave Completed rate reads "12 / wave" (not a bare "12").
  Autopilot: `SUMMARY factory[...] factoryTotal= walletGain=`, pause shot `stageN_pause_factory`, and after a
  loss (`lose`) two View presses and `run_summary_factory`.

- **P6 as built (2026-12-08):** `EconomyCardDriver.cs` holds the pure `EconomyCardRules` (`WarChest(held,
  perHundred)` with `WarChestCap` 0.20, `Refund(spent, share)` = `RoundToInt`, static `TowerSpendSinceRefund`) and the
  driver (`WaveManager.Awake` → `GetOrAdd`). War Chest: on `WaveStarted` every local hand's
  `CardService.WarChestBonus` is set from the one wallet, added in `WeaponDamageMultiplier` (Hoarder's Edge
  untouched); a card taken mid-run counts from the next wave start, the cap holds for any number of copies.
  Salvage Rights (`AddReward`, so Scrap gain scales it) and Reinvestment (`AddFlat` at `WaveCompleted`, spend
  reset every wave end, refunded upgrades subtracted in `TowerService.RefundPurchase`) read
  `CardService.TeamSum(61/62)`, so P8b only has to add targets 60-63 to `NetTeamHands.Targets`; both pay only
  when `!NetSession.IsRunning || NetSession.IsHost` (`shortcut:` on `PaysHere`). A follower's tower spend is
  counted on its own copy (its own wallet) and never refunded. Cards Kriegskasse / Bergungsrecht /
  Reinvestition, stackable. CARDS line adds `warChest= eliteCaches= refunds= refundScrap= towerSpend=`.

- **P7 as built (2026-12-08, paused by the owner before the last look):** `ShopService.MaxShopSlots = 4`,
  `OfferCount(table, extra)` with `CardService.TeamSum(ShopExtraOffers)`; `ShopPresenter` 4 slots (slot 3
  optional, looked up as `ShopSlotRow/ShopSlot{i}` then `ShopSlot{i}`); `CardScreenLayoutTool.LayoutShopRow`
  (`HorizontalLayoutGroup`, gap 110 → 3 offers sit exactly where they did); `ShopCanvas.unity` rewritten by
  `apply` (RewardCanvas unchanged); `Card_MarketInsider` "Marktkenner" `94a1f7737d634cb4b279064723c4f7ae`;
  autopilot `TickShopNavigationProbe` → `SHOP NAV pad= offers= path=` (document in P13). Token order:
  `grant Card_X pad god 1` (not `pad grant`). Shots in `Temp/AutopilotShots/P7/`. **To finish P7:** view
  `p7_pad_shop_slot3_1080.png` (slot 3 selected?); optional: why the pad path starts at 1; a valid 1080p
  slot-3 shot. P8b: add target 63 to `NetTeamHands.Targets`. **Done 2026-12-08:** the pad shot shows slot 3
  (Beam Weapon) selected with its footer. Owner check: the "Core untouched ×3 · +6 Scrap" notification
  sits over the shop's card titles (pre-existing, `notification strip` placement) → OPEN_TOPICS in P13.

- **P8 as built (2026-12-08):** `WeaponModifierState.FullRingEveryNth` (FullRing value ≥ 2, smallest wins; < 2
  keeps the bool) + `FiresFullRing(volley)`; `CardHeldDamageRampPerSecond` (every `WeaponModifierData` ramp, i.e.
  cards and relics; set bonuses / innate effects stay in the uncapped `HeldDamageRampPerSecond`) +
  `HeldDamageRampFactor(held)` with `CardRampCapSeconds` 8; `RuleSignature` ×37 / ×41. A card's ramp line reads
  "(up to 8 s)" / "(bis 8 s)". Cards Schienenbeschleuniger / Würgebohrung / Kühlkörper / Zündermunition /
  Ringentladung, stackable, six `WeaponModifier_*` assets. Autopilot: `CARDS` line adds `expiryBursts=` and
  `slotMods[weapon:vVolleys/rRings spd p spr ramp<set>+<card> ring<All|N> exp]`. P8b: weapon modifiers likely need
  no work (reasoned, not played online: each copy resolves its own cards' modifiers and `NetShots` forwards every
  shot's speed, pierce, expire flag and damage).

- **P8b as built (2026-12-08):** `NetTeamHands.Targets` = every `Team*` target + `Shared` (55-59 and 61), and
  `TeamTotalsRpc(float[], FixedString512Bytes)` also carries the ids of the sender's unique cards
  (`NetTeamHands.UniqueCards`; non-finite totals are refused). `CardService.AnyHandHolds` falls back to
  `NetTeamHands.RemoteHolds`, so a chain card installs its chain on every copy; a chain card someone already
  holds is no longer offered (`CanOfferCard`). `PublishTeamStatics` adds friends' 55-57 and takes the max of
  58/59; `NetTeamHands.Store/Forget/Clear` republish (`CardService.RepublishTeamStatics`). Economy, because
  Scrap and the shop are each player's own online: Salvage Rights is paid by the host (it alone sees an elite
  die) - `CardService.LocalSum` into its wallet, each friend's share through `GrantScrapRpc` (`[Net] Salvage
  Rights:` line); Reinvestment refunds on the copy that spent (`LocalSum`, no host guard), a build the host
  refuses comes back through the new `TowerRefundRpc` → `TowerService.RefundFromHost` and leaves the count
  (clamped at 0); War Chest and Market Insider (60, 62, 63 deliberately not synced) already acted on the
  holder's own copy (each copy raises `WaveStarted`/`WaveCompleted` and builds its own shop). Weapon
  modifiers: P8's claim checked in `NetShots`/`CombatProjectile` (speed, pierce, expire flag, damage, crit,
  status forwarded; Explode uses constants and the forwarded context). Thermal Shock's Freeze removal is
  not sent to clients (`shortcut:` in `CombatHitReceiver`). `FactoryService` caches its `AnyHandHolds`
  delegate. **Owner question:** Reclamation and Precision pay only on the host (kill and crit events exist
  only there, as the Default chain's kill trickle always did), so a friend's Reclaimer Rig / Precision Assay
  pays the host's wallet; Pressure (tower pulses) pays every copy its own wallet. Both PCs need this build.

- **Owner 2026-12-08 (after P8b):** online, Reclamation and Precision Scrap goes to **the player holding the
  card** (the host forwards each such payout, like Salvage Rights' `GrantScrapRpc`) → P8c.
- **P9 as built (2026-12-08):** `RunSaveData._runId` (GUID, `EnsureRunId()` idempotent, set first in
  `RunNews.Begin` in `WaveManager.Awake`, kept on Continue, cleared by `SetInactive`) and nested
  `_news` (`NewsData` with its own `RunId` stamp). `_runStartedUtcTicks` is **not** stable from Awake. P10:
  own nested class with a `RunId` stamp, call `run.EnsureRunId()` yourself, restore only on match, write via
  `SaveRunSaveData` guarded by `ReferenceEquals(LoadRunSaveData(), _run)`; `MetaRewardLedger.ResetRunTotals()`
  runs before `RunNews.Begin`. `RunNews.End()` from `WaveManager.OnDestroy`. Autopilot `resume` (token just
  before `lose`, e.g. `resume god 1`) → `NEWS before quit` / `NEWS after resume: N (… kept|LOST)`; document
  in P13. Owner check: quit after a quest/first card, Continue, lose → the entry is listed.

- **P8c as built (2026-12-08, owner decision on the P8b question):** online, a kill or crit node of a card's
  chain (Reclamation, Precision) pays the card's holder: `FactoryService.TryPayFriend` on the host, unless
  `CardService.LocalHolds` (the host's own hands keep it), sends the node's amount through `GrantScrapRpc` to
  `NetTeamHands.RemoteHolder` - of several friends holding it, the lowest client id. The host's ledger and tier
  count the forwarded amount (raw, before the friend's Scrap gain), the host's notice and sound do not fire; the
  friend's own Factory page shows the chain installed but 0 for those nodes (its copy sees no kills or crits).
  Pulse and wave-end nodes stay per copy. Host log `[Net] Factory <chain>/<node>: N Scrap to client C (payout K)`
  (first and every 10th). Played: `online god 1` + client `-netgrant Card_ReclaimerRig`, 30 payouts forwarded.
- **P11 as built (2026-12-08):** `NextGoalRules.Resolve(save, definition, collectedCardIds)` builds option lists
  from the save and hands them to the pure `Pick(alloy, skillPoints, unlocks, quests)`: cheapest Unlock not owned,
  requirement met, cost ≤ balance ("Next: Nova Pulse License  ·  35 Alloy, ready to buy" / "Als Nächstes: …
  Legierung, jetzt kaufbar") → unspent Skill Points of the selected class ("Next: spend N Skill Points" / "Als
  Nächstes: N Skillpunkte vergeben") → the open quest with the highest share at ≥ 75 % (integer test, mastery uses
  its real rank target; "Next quest: …  ·  8 / 10" / "Nächste Quest: …") → null. Alloy upgrades are not counted
  (`shortcut:`). Line in `_xpGroup` at x 965, top 598, 670 × 28, size 17 best-fit down to 13; `[RunEnd] next goal:`
  (Editor). Profile 2 always shows the Unlock line (Nova and Launcher unowned, 7715 Alloy).

- **Owner 2026-12-08 (after P10):** boss XP outside Endless goes through the same Heat scaling as wave XP
  (`GrantBossDefeat` skipped `ScaleExperience`; HEAT_LEVELS promises +5 % on everything a run pays). Built
  with P12 as a side item; the rewards page then shows a Heat share for bosses.

- **P12 paused (2026-12-08, owner):** code in and compiling, nothing run. `EnemyRuntimeController`: both
  sprites for every stage; `SaboteurDrawScale` 1.4 via `DrawScale(id)`; `HitboxFactor(id)` keeps the old
  hitbox size; no rotation offset yet (if the facing reads wrong: −45° for the Saboteur only);
  `BossMarkShell` under `EnemyMarks.Root`, 1 unit at landing, 1.6× → 1× in `FadeShells`, removed in
  `ClearShells` (NetBossMarks sync checked in code only). Tints white. Boss XP Heat-scaled in
  `GrantBossDefeat` (raw → Bosses, difference → Heat); new test `BossXp_TakesTheHeatBonus_AsItsOwnShare`
  not yet run. **To resume:** full `run` (expect 187 passed, 1 skipped); `sync` + `validate`; autopilot
  `steam strong3 mortal boss 3` → judge Saboteur size/facing, Splitter, shell in the shots, adjust once;
  `heat3 boss 1` → Heat share after the boss in SUMMARY `rewards[...]`; `disable`; Status lines of
  Assets 150-152 and of the art proposal.

## 4. Risks and owner checks

- **Owner check (P4, 2026-12-08):** the HUD Factory counter "+N" under the Scrap feed is tiny at 2560 × 1080
  and the tier pips are barely visible (`wide/stage1_pause_factory.png`); the pre-existing pips had never
  shown on the real HUD before P4. Look in play → OPEN_TOPICS in P13.

- **Save:** all enums appended (`CardEffectTarget` 55-63, `WeaponModifierTarget` 21, `ProductionTriggerType` 3); RunSaveData appended (old saves load empty); new card ids dropped by older builds; Factory state not saved (as today).
- **Collection quest:** 12+ more cards raise the "collect every card" target; check an already-completed quest stays completed (owner's Profile 3).
- **Balance (starting values):** chain shares 10-15 %; War Chest vs Hoarder's Edge; Thermal Shock +60 % on the Scorcher; Cascade 2.5 m overlaps the Catalyst's contagion; Heat Sink cap vs Beam Perfected.
- **Online:** resolved by P8b (see its as-built note): friends' status, chain and economy cards count. Left: Reclamation/Precision pay the host's wallet (owner question), Factory counter hidden on a follower. Both PCs need 0.3.0 (`NetTeamHands` length, `TeamTotalsRpc` signature).
- **Single-frame consumption:** P4 tab change and page cycle reuse `_overlayInputFrame` guards; P7's 4th slot changes shop navigation (test `pad`).
- **Canvas rule:** only P7 touches a canvas scene, only via `CardScreenLayoutTool apply`; no unsaved changes in Reward/Shop canvases.
- **Not verified:** `grant` token order; `_runStartedUtcTicks` across Continue; `LoadProjectSprite` → `PathBySprite`; 911 × 911 enemy scaling; whether `QuestLedger` pays XP; the Skill-Point accessor; Freeze slow ending on Thermal Shock; `FrozenCardEffectDescriber.Append` with null; `HorizontalLayoutGroup` order on toggling; a follower's `FactoryService`.
