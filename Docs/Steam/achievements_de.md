# Steam achievements in German

Source: `Tools/achievements.json` (the game reads its names from `AchievementNames.cs`, generated from it). Owner
decision 2026-12-05: the German text goes into Steamworks too (Stats & Achievements > each achievement > language
*German*, name and description). The boss names are German since the same day, so `ACH_BOSS_1` to `ACH_BOSS_5`
carry the new names in their German descriptions. Two German names were corrected the same day:
`ACH_ENDING` (was "Was der Kern erinnert") and `ACH_CLEAR_CUSTODIAN` (was "Hüter: Nie von seiner Seite").

## In Steamworks now (40)

| API name | English name | English description | German name | German description | Hidden |
| --- | --- | --- | --- | --- | --- |
| `ACH_TUTORIAL` | Power-On Self Test | Finish the guided first run. | Selbsttest bestanden | Schließe den geführten ersten Run ab. |  |
| `ACH_BOSS_1` | Foundry Fire | Defeat the Corebreaker Warden. | Feuer in der Gießerei | Besiege den Kernbrecher-Wächter. |  |
| `ACH_BOSS_2` | Meltdown Averted | Defeat the Reactor Sentinel. | Kernschmelze verhindert | Besiege die Reaktorwache. |  |
| `ACH_BOSS_3` | Scrap the Overseer | Defeat the Salvage Overseer. | Aufseher verschrottet | Besiege den Schrottaufseher. |  |
| `ACH_BOSS_4` | Thaw | Defeat the Cryo Warden. | Tauwetter | Besiege den Kryo-Wächter. |  |
| `ACH_BOSS_5` | Heartforge | Defeat the Core Nexus Warden and finish a run. | Heartforge | Besiege den Nexus-Wächter und beende einen Run. |  |
| `ACH_ENDING` | What the Core Remembers | See the ending through to the credits. | Woran der Kern sich erinnert | Sieh dir das Ende bis zum Abspann an. | yes |
| `ACH_LOGS_ALL` | Black Box | Unlock all 13 Core Logs. | Flugschreiber | Schalte alle 13 Kern-Logs frei. |  |
| `ACH_FIRST_RELIC` | Spoils of War | Take a boss relic. | Kriegsbeute | Erhalte ein Boss-Relikt. |  |
| `ACH_UNLOCK_ENGINEER` | Torque Spec | Unlock the Engineer: bring a tower to its highest level. | Drehmoment nach Vorschrift | Schalte den Ingenieur frei: Bring einen Turm auf seine höchste Stufe. |  |
| `ACH_UNLOCK_SALVAGER` | One Man's Trash | Unlock the Salvager: reach Factory chain tier 3 in a run. | Des einen Schrott | Schalte den Verwerter frei: Erreiche in einem Run Fabrik-Kettenstufe 3. |  |
| `ACH_UNLOCK_CUSTODIAN` | Not a Scratch | Unlock the Custodian: clear a stage with the Core untouched. | Kein Kratzer | Schalte den Hüter frei: Schließe eine Stage ab, ohne dass der Kern Schaden nimmt. |  |
| `ACH_UNLOCK_CATALYST` | Reaction Started | Unlock the Catalyst: defeat the Stage 3 boss. | Reaktion eingeleitet | Schalte den Katalysator frei: Besiege den Boss von Stage 3. |  |
| `ACH_CLEAR_VANGUARD` | Vanguard: Held the Line | Finish a run as the Vanguard. | Vorhut: Linie gehalten | Beende einen Run mit der Vorhut. |  |
| `ACH_CLEAR_ENGINEER` | Engineer: Built to Last | Finish a run as the Engineer. | Ingenieur: Für die Ewigkeit gebaut | Beende einen Run mit dem Ingenieur. |  |
| `ACH_CLEAR_SALVAGER` | Salvager: Nothing Wasted | Finish a run as the Salvager. | Verwerter: Nichts verschwendet | Beende einen Run mit dem Verwerter. |  |
| `ACH_CLEAR_CUSTODIAN` | Custodian: Never Left Its Side | Finish a run as the Custodian. | Hüter: Nie von seiner Seite gewichen | Beende einen Run mit dem Hüter. |  |
| `ACH_CLEAR_CATALYST` | Catalyst: Chain Reaction | Finish a run as the Catalyst. | Katalysator: Kettenreaktion | Beende einen Run mit dem Katalysator. |  |
| `ACH_CLASS_CARDS` | Signature Moves | Collect all ten class cards. | Markenzeichen | Sammle alle zehn Klassenkarten. |  |
| `ACH_FULL_ARSENAL` | Full Arsenal | Have six different weapons equipped at once. | Volles Arsenal | Führe sechs verschiedene Waffen gleichzeitig. |  |
| `ACH_SET_TIER3` | Matched Set | Reach the highest tier of any Set Bonus. | Komplettes Set | Erreiche die höchste Stufe eines Setbonus. |  |
| `ACH_LEGENDARY_WEAPON` | Legend in Hand | Hold a Legendary weapon. | Legende in der Hand | Führe eine legendäre Waffe. |  |
| `ACH_CHAIN_TIER4` | Assembly Line | Reach Factory chain tier 4 in a run. | Fließband | Erreiche in einem Run Fabrik-Kettenstufe 4. |  |
| `ACH_FOUR_TOWER_TYPES` | Mixed Defence | Build all four tower types in one run. | Gemischte Verteidigung | Baue alle vier Turmtypen in einem Run. |  |
| `ACH_TOWER_MAX_ALL` | Chief Engineer | Bring every tower type to its highest level (over any runs). | Chefingenieur | Bring jeden Turmtyp auf seine höchste Stufe (über beliebige Runs). |  |
| `ACH_STATUS_TRIO` | Bad Day | Poison, Shock and a Mark on one enemy at the same time. | Schlechter Tag | Gift, Schock und Markierung gleichzeitig auf einem Gegner. |  |
| `ACH_SCRAP_HOARD` | Scrap Baron | Hold 500 Scrap at once. | Schrottbaron | Besitze 500 Schrott auf einmal. |  |
| `ACH_RELICS_FIVE` | Trophy Wall | Hold five relics in one run. | Trophäenwand | Besitze fünf Relikte in einem Run. |  |
| `ACH_WEAPON_1000` | Trusted Tool | Defeat 1,000 enemies with one weapon. | Bewährtes Werkzeug | Besiege 1.000 Gegner mit einer Waffe. |  |
| `ACH_ALL_CARDS` | Full Deck | Collect every card. | Volles Deck | Sammle jede Karte. |  |
| `ACH_KILLS_10K` | Exterminator | Defeat 10,000 enemies. | Kammerjäger | Besiege 10.000 Gegner. |  |
| `ACH_ELITE_50` | Elite Hunter | Defeat 50 elites with the same affix. | Elitejäger | Besiege 50 Elitegegner mit demselben Affix. |  |
| `ACH_LEVEL_70` | Fully Calibrated | Reach account level 70. | Voll kalibriert | Erreiche Kontostufe 70. |  |
| `ACH_TREE_FULL` | Every Branch | Fill one class's skill tree. | Jeder Zweig | Fülle den Fertigkeitsbaum einer Klasse vollständig. |  |
| `ACH_ASCENSION_1` | Beyond the Limit | Buy the first Ascension rank. | Über die Grenze | Kaufe den ersten Aufstiegsrang. |  |
| `ACH_UNTOUCHED_ALL` | Flawless Guardian | Clear every stage with the Core untouched (over any runs). | Makelloser Wächter | Schließe jede Stage ab, ohne dass der Kern Schaden nimmt (über beliebige Runs). |  |
| `ACH_ONE_WEAPON_ALL` | Specialist | Clear every stage with a single weapon type (over any runs). | Spezialist | Schließe jede Stage mit nur einem Waffentyp ab (über beliebige Runs). |  |
| `ACH_NO_TOWERS` | Hands-On | Clear a stage without building a tower. | Selbst ist der Kern | Schließe eine Stage ab, ohne einen Turm zu bauen. |  |
| `ACH_CORE_CLOSE` | Hairline Crack | Defeat a boss with the Core below 5% health. | Haarriss | Besiege einen Boss, während der Kern unter 5 % Leben hat. | yes |
| `ACH_FAST_CLEAR` | Overclocked | Finish a run in under 20 minutes of active time. | Übertaktet | Beende einen Run in unter 20 Minuten aktiver Spielzeit. | yes |

## Not yet in Steamworks (15)

Endless and Heat: built in the game, not created in Steamworks yet. Create them with these texts when they go in.

| API name | English name | English description | German name | German description | Hidden |
| --- | --- | --- | --- | --- | --- |
| `ACH_ENDLESS_5` | Overtime | Reach round 5 in an Endless Run. | Überstunden | Erreiche Runde 5 in einem Endless Run. |  |
| `ACH_ENDLESS_10` | Night Shift | Reach round 10 in an Endless Run. | Nachtschicht | Erreiche Runde 10 in einem Endless Run. |  |
| `ACH_ENDLESS_20` | Perpetual Motion | Reach round 20 in an Endless Run. | Perpetuum mobile | Erreiche Runde 20 in einem Endless Run. |  |
| `ACH_ENDLESS_50` | The Forge Never Cools | Reach round 50 in an Endless Run. | Die Esse wird nie kalt | Erreiche Runde 50 in einem Endless Run. |  |
| `ACH_ENDLESS_100` | Eternal Flame | Reach round 100 in an Endless Run. | Ewige Flamme | Erreiche Runde 100 in einem Endless Run. |  |
| `ACH_HEAT_1` | Heat I | Win a run on Heat I with every class. | Hitze I | Gewinne einen Run auf Hitze I mit jeder Klasse. |  |
| `ACH_HEAT_2` | Heat II | Win a run on Heat II with every class. | Hitze II | Gewinne einen Run auf Hitze II mit jeder Klasse. |  |
| `ACH_HEAT_3` | Heat III | Win a run on Heat III with every class. | Hitze III | Gewinne einen Run auf Hitze III mit jeder Klasse. |  |
| `ACH_HEAT_4` | Heat IV | Win a run on Heat IV with every class. | Hitze IV | Gewinne einen Run auf Hitze IV mit jeder Klasse. |  |
| `ACH_HEAT_5` | Heat V | Win a run on Heat V with every class. | Hitze V | Gewinne einen Run auf Hitze V mit jeder Klasse. |  |
| `ACH_HEAT_6` | Heat VI | Win a run on Heat VI with every class. | Hitze VI | Gewinne einen Run auf Hitze VI mit jeder Klasse. |  |
| `ACH_HEAT_7` | Heat VII | Win a run on Heat VII with every class. | Hitze VII | Gewinne einen Run auf Hitze VII mit jeder Klasse. |  |
| `ACH_HEAT_8` | Heat VIII | Win a run on Heat VIII with every class. | Hitze VIII | Gewinne einen Run auf Hitze VIII mit jeder Klasse. |  |
| `ACH_HEAT_9` | Heat IX | Win a run on Heat IX with every class. | Hitze IX | Gewinne einen Run auf Hitze IX mit jeder Klasse. |  |
| `ACH_HEAT_10` | Heat X | Win a run on Heat X with every class. | Hitze X | Gewinne einen Run auf Hitze X mit jeder Klasse. |  |
