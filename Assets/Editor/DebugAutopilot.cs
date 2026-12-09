using System.Text;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Enemies;
using Heartforge.Gameplay.Shared;
using Heartforge.Gameplay.Shop;
using Heartforge.Gameplay.Towers;
using Heartforge.Gameplay.Waves;
using Heartforge.Input;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.EditorTools
{
    // Plays a real run without a human at the keyboard.
    //
    // Synthetic OS input (SendInput/keybd_event) never reaches Unity's Input System, and
    // InputTestFixture needs its own assembly this asmdef-less project cannot provide. The way
    // through is to write the same state the InputAction callbacks write, on the one
    // HeartforgeInputReader instance every system is already wired to and subscribed on. So this is
    // not a simulation of the game: it is the game, driven from the same seam a controller drives.
    //
    // Off by default, and the toggle lives in EditorPrefs rather than SessionState so it cannot
    // quietly turn itself back on after a domain reload.
    [InitializeOnLoad]
    public static class DebugAutopilot
    {
        public const string EnabledKey = "Heartforge.DebugAutopilot.Enabled";
        public const string StageKey = "Heartforge.DebugAutopilot.Stage";
        public const string MaxRunSecondsKey = "Heartforge.DebugAutopilot.MaxRunSeconds";

        internal const string LogPrefix = "[Autopilot]";
        internal const string ActiveSessionKey = "Heartforge.DebugAutopilot.ActiveSession";

        // Project root, beside Assets/ and Library/. Temp/ was the original home and was a bad
        // choice: Unity owns it, wipes it, and it is hidden from the Project window, so the one
        // file a human needs in order to drive this was the one file they could not find.
        public const string RequestFilePath = "AutopilotRequest.txt";

        // Bumped whenever the default needs to be re-asserted on machines where EditorPrefs
        // already holds a stale value. EditorPrefs persist per user per Unity version, so a single
        // "enable" written months ago would otherwise keep the autopilot on forever and make it
        // look like it defaults to on - which is exactly what happened.
        private const int SettingsVersion = 2;
        private const string SettingsVersionKey = "Heartforge.DebugAutopilot.SettingsVersion";

        private static double _nextRequestPoll;

        public static bool Enabled
        {
            get => EditorPrefs.GetBool(EnabledKey, false);
            set => EditorPrefs.SetBool(EnabledKey, value);
        }

        public static int TargetStage
        {
            get => Mathf.Clamp(EditorPrefs.GetInt(StageKey, 1), 1, 5);
            set => EditorPrefs.SetInt(StageKey, Mathf.Clamp(value, 1, 5));
        }

        public static float MaxRunSeconds
        {
            get => Mathf.Clamp(EditorPrefs.GetFloat(MaxRunSecondsKey, 420f), 30f, 3600f);
            set => EditorPrefs.SetFloat(MaxRunSecondsKey, Mathf.Clamp(value, 30f, 3600f));
        }

        static DebugAutopilot()
        {
            ResetToDefaultsIfStale();
            EnsureRequestFileExists();
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            EditorApplication.update += PollRequestFile;
        }

        private static void ResetToDefaultsIfStale()
        {
            if (EditorPrefs.GetInt(SettingsVersionKey, 0) == SettingsVersion)
            {
                return;
            }

            EditorPrefs.SetInt(SettingsVersionKey, SettingsVersion);
            EditorPrefs.SetBool(EnabledKey, false);
            Debug.Log(LogPrefix + " reset to its default: disabled. Enable it under Heartforge > Autopilot, "
                + "or write 'enable' into " + RequestFilePath + ".");
        }

        // The file has to *exist* to be discoverable - a trigger you have to know about in order to
        // create is not a trigger, it is a secret. Previous versions deleted it on read, so it was
        // only ever on disk for the second between writing and consuming it, and the one person who
        // needed to find it never could. It is now created on load, left in place, and reset to
        // "command: none" after each command so it is always there to edit.
        private static void EnsureRequestFileExists()
        {
            if (System.IO.File.Exists(RequestFilePath))
            {
                return;
            }

            WriteIdleRequestFile();
        }

        private static void WriteIdleRequestFile()
        {
            try
            {
                System.IO.File.WriteAllText(RequestFilePath, IdleRequestFileContents);
            }
            catch (System.IO.IOException exception)
            {
                Debug.LogWarning(LogPrefix + " could not write " + RequestFilePath + ": " + exception.Message);
            }
        }

        private const string IdleRequestFileContents =
            "# Heartforge Autopilot control file.\n"
            + "#\n"
            + "# Edit the command line below and save. The Editor picks it up within a second while\n"
            + "# it is NOT in Play Mode, runs the command, then resets this line to 'none'.\n"
            + "#\n"
            + "# Commands:\n"
            + "#   enable     turn the autopilot on (it is off by default)\n"
            + "#   disable    turn it off again\n"
            + "#   1..5       enable if needed, then play a run starting on that stage\n"
            + "#   none       do nothing\n"
            + "#\n"
            + "# The same controls live under Heartforge > Autopilot in the menu bar.\n"
            + "# Progress is logged to the Console behind [Autopilot].\n"
            + "\n"
            + "command: none\n";

        [MenuItem("Heartforge/Autopilot/Enabled", priority = 200)]
        private static void ToggleEnabled()
        {
            Enabled = !Enabled;
            Debug.Log(LogPrefix + (Enabled ? " enabled" : " disabled"));
        }

        [MenuItem("Heartforge/Autopilot/Enabled", true)]
        private static bool ToggleEnabledValidate()
        {
            Menu.SetChecked("Heartforge/Autopilot/Enabled", Enabled);
            return true;
        }

        [MenuItem("Heartforge/Autopilot/Run Now", priority = 202)]
        private static void RunNow()
        {
            StartAutopilot(TargetStage);
        }

        [MenuItem("Heartforge/Autopilot/Stop", priority = 203)]
        private static void StopAutopilot()
        {
            SessionState.SetBool(ActiveSessionKey, false);

            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
            }

            Debug.Log(LogPrefix + " stopped");
        }

        [MenuItem("Heartforge/Autopilot/Settings...", priority = 220)]
        private static void OpenSettings()
        {
            DebugAutopilotWindow.Open();
        }

        internal static void StartAutopilot(int stageIndex)
        {
            if (!Enabled)
            {
                Debug.LogWarning(LogPrefix + " is disabled. Turn it on under Heartforge > Autopilot > Enabled.");
                return;
            }

            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
                Debug.LogWarning(LogPrefix + " the Editor was already playing. Stopped it; start the autopilot again.");
                return;
            }

            SessionState.SetBool(ActiveSessionKey, true);
            TargetStage = stageIndex;
            SwitchToTestProfile();

            // Always from MainMenu: opening SampleScene directly pre-loads the additive canvas
            // scenes and hides a whole class of binding bug (see CLAUDE.md).
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
            EditorApplication.isPlaying = true;
        }

        // EditorApplication.update runs in Edit Mode without focus, which makes a request file a
        // dependable trigger for an agent that cannot reliably click a menu (Windows foreground
        // lock, moving menu coordinates). Writing a stage index into AutopilotRequest.txt in the
        // project root starts a run within a second.
        private static void PollRequestFile()
        {
            if (EditorApplication.timeSinceStartup < _nextRequestPoll)
            {
                return;
            }

            // "rollcheck" (Edit Mode): the weapon-rarity thresholds against 200,000 rolls of the same
            // Random.value the game uses, plus the exact boundaries - proof that Legendary can come up.
            if (!EditorApplication.isPlaying && System.IO.File.Exists(RequestFilePath))
            {
                var pending = ReadCommand();

                if (pending != null && pending.Equals("rollcheck", System.StringComparison.OrdinalIgnoreCase))
                {
                    WriteIdleRequestFile();
                    RunRarityRollCheck();
                    _nextRequestPoll = EditorApplication.timeSinceStartup + 1.0;
                    return;
                }
            }

            // "stop" is the one command read during Play: it ends a probe that has already seen
            // what it came for, instead of waiting out the whole run.
            if (EditorApplication.isPlaying)
            {
                _nextRequestPoll = EditorApplication.timeSinceStartup + 1.0;
                var playing = System.IO.File.Exists(RequestFilePath) ? ReadCommand() : null;

                if (playing != null && playing.Equals("stop", System.StringComparison.OrdinalIgnoreCase))
                {
                    WriteIdleRequestFile();
                    StopAutopilot();
                }

                return;
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            _nextRequestPoll = EditorApplication.timeSinceStartup + 1.0;

            if (!System.IO.File.Exists(RequestFilePath))
            {
                WriteIdleRequestFile();
                return;
            }

            var contents = ReadCommand();

            if (string.IsNullOrEmpty(contents) || contents.Equals("none", System.StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            WriteIdleRequestFile();

            // "disable" / "enable" set the same toggle the menu item sets. The toggle exists so
            // the autopilot never fires unexpectedly, not to stop automation using it, so writing
            // the word is as explicit an opt-in as ticking the menu box - and it leaves a line in
            // the Console either way.
            if (contents.StartsWith("disable", System.StringComparison.OrdinalIgnoreCase))
            {
                Enabled = false;
                Debug.Log(LogPrefix + " disabled via " + RequestFilePath);
                return;
            }

            if (contents.StartsWith("enable", System.StringComparison.OrdinalIgnoreCase))
            {
                Enabled = true;
                contents = contents.Substring("enable".Length).Trim();
                Debug.Log(LogPrefix + " enabled via " + RequestFilePath);

                if (contents.Length == 0)
                {
                    return;
                }
            }

            // "campaign5" (Open Topics 3.1): five real runs back to back from Stage 1, no god mode, on
            // Profile 2 wiped clean before the first. Each run ends with a CAMPAIGN line (outcome,
            // stage, time, XP, Alloy, SP, boss fight times, weapon rarities offered) and the next one
            // is queued through this file as "campaign-next". Back up Profile_02 first if it matters.
            if (contents.StartsWith("campaign-next", System.StringComparison.OrdinalIgnoreCase))
            {
                Debug.Log(LogPrefix + " CAMPAIGN continuing with run " + (SessionState.GetInt(CampaignIndexSessionKey, 0) + 1)
                    + " of " + SessionState.GetInt(CampaignRunsSessionKey, 0));
                ClearVariantKeys();
                SessionState.SetBool(GodModeSessionKey, SessionState.GetBool(CampaignGodSessionKey, false));
                Enabled = true;
                StartAutopilot(1);
                return;
            }

            if (contents.StartsWith("campaign", System.StringComparison.OrdinalIgnoreCase))
            {
                var argument = contents.Substring("campaign".Length).Trim();
                var god = argument.EndsWith("god", System.StringComparison.OrdinalIgnoreCase);
                argument = god ? argument.Substring(0, argument.Length - 3).Trim() : argument;
                var runs = int.TryParse(argument, out var parsedRuns) ? Mathf.Clamp(parsedRuns, 1, 20) : 5;
                SessionState.SetBool(CampaignGodSessionKey, god);
                SessionState.SetInt(CampaignRunsSessionKey, runs);
                SessionState.SetInt(CampaignIndexSessionKey, 0);
                SessionState.SetString(CampaignResultsSessionKey, string.Empty);
                Debug.Log(LogPrefix + " CAMPAIGN of " + runs + " runs" + (god ? " in god mode" : string.Empty) + " requested; Profile 2 will be wiped first.");
                ClearVariantKeys();
                SessionState.SetBool(GodModeSessionKey, god);
                Enabled = true;
                StartAutopilot(1);
                return;
            }

            SessionState.SetInt(CampaignRunsSessionKey, 0);

            // "steam 3": captures for the Steam page - the Game view fixed at 1920 x 1080, debug
            // overlays hidden, extra combat shots named steam_*. "trailer 3": the same setup, and
            // 30 fps JPEG frame sequences of combat and boss moments under Temp/Trailer/ for the
            // trailer cut (Docs/STEAM_PAGE.md). "spendtest": the campaign's between-run spending
            // on granted currency, then stop.
            var steamShots = contents.StartsWith("steam", System.StringComparison.OrdinalIgnoreCase);
            var trailer = contents.StartsWith("trailer", System.StringComparison.OrdinalIgnoreCase);
            SessionState.SetBool(SteamShotsSessionKey, steamShots);
            SessionState.SetBool(TrailerSessionKey, trailer);

            if (steamShots || trailer)
            {
                contents = contents.Substring(steamShots ? "steam".Length : "trailer".Length).Trim();
                GameViewSizeUtility.TrySetFixedResolution(1920, 1080, "Steam 1080p");
            }

            // "small 1": an ordinary run with the Game view fixed at 1280 x 720, to see that screens
            // laid out for the 1920 x 1080 reference still fit a small window (restored on Play end).
            var smallView = contents.StartsWith("small", System.StringComparison.OrdinalIgnoreCase);
            SessionState.SetBool(SmallViewSessionKey, smallView);

            if (smallView)
            {
                contents = contents.Substring("small".Length).Trim();
                GameViewSizeUtility.TrySetFixedResolution(1280, 720, "Check 720p");
            }

            // "wide 1" (playtest 2026-11-17, Q7/Q33): the Game view at 2560 x 1080 (21:9), restored on
            // Play end like "small", to see the HUD at the edges and the arena whole.
            var wideView = contents.StartsWith("wide", System.StringComparison.OrdinalIgnoreCase);

            if (wideView)
            {
                contents = contents.Substring("wide".Length).Trim();
                SessionState.SetBool(SmallViewSessionKey, true);
                GameViewSizeUtility.TrySetFixedResolution(2560, 1080, "Check 21:9");
            }

            var spendTest = contents.StartsWith("spendtest", System.StringComparison.OrdinalIgnoreCase);
            SessionState.SetBool(SpendTestSessionKey, spendTest);

            if (spendTest)
            {
                contents = "1";
            }

            // "tutorial": the guided run from the New Run panel's tutorial row, with a screenshot
            // of the first beat (Open Topics 2.1: beats have their own panel since 2026-10-01).
            var tutorialTest = contents.StartsWith("tutorial", System.StringComparison.OrdinalIgnoreCase);
            SessionState.SetBool(TutorialTestSessionKey, tutorialTest);

            if (tutorialTest)
            {
                contents = contents.Substring("tutorial".Length).Trim();

                if (contents.Length == 0)
                {
                    contents = "1";
                }
            }

            // "hints records 1" (playtest 2026-11-18, Q21): the first-open screen cards, which every
            // other autopilot run keeps off, stay on; the autopilot's Confirm closes each one. Goes first.
            var hintsTest = contents.StartsWith("hints", System.StringComparison.OrdinalIgnoreCase);
            SessionState.SetBool(Heartforge.UI.ScreenHints.DebugHintsSessionKey, hintsTest);

            if (hintsTest)
            {
                contents = contents.Substring("hints".Length).Trim();
            }

            // "layout2 god 1" (TOWERS_AND_MAP, reworked 2026-11-22): play layout 2 of every stage instead of
            // rolling one; after `steam` and `hints`, before the rest.
            var layout = 0;

            if (contents.Length > 6 && contents.StartsWith("layout", System.StringComparison.OrdinalIgnoreCase) && char.IsDigit(contents[6]))
            {
                layout = contents[6] - '0';
                contents = contents.Substring(7).Trim();
            }

            SessionState.SetInt(Heartforge.Gameplay.Shared.ArenaLayoutRuntime.DebugLayoutSessionKey, layout);

            // "layout1 towers god 1" (2026-12-05): once a run, the tower just built is raised to MAX with
            // granted Scrap (net zero); shots of the first unaffordable level and of MAX. After `layoutN`.
            var towersTest = contents.StartsWith("towers", System.StringComparison.OrdinalIgnoreCase);
            SessionState.SetBool(TowerMaxSessionKey, towersTest);

            if (towersTest)
            {
                contents = contents.Substring("towers".Length).Trim();
            }

            // "heat10 boss 1" (HEAT_LEVELS_2026-11-22): the run starts on that Heat level, whatever the
            // ladder says; a HEAT line per stage shows the rules at work. After `layoutN`.
            var heatMatch = System.Text.RegularExpressions.Regex.Match(contents, @"^heat(\d+)\s+", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            SessionState.SetInt(HeatSessionKey, heatMatch.Success ? int.Parse(heatMatch.Groups[1].Value) : -1);

            if (heatMatch.Success)
            {
                contents = contents.Substring(heatMatch.Length).Trim();
            }

            // "coop3 god 1" (MULTIPLAYER, build step 1): two or three players, the guests on virtual
            // gamepads driven like P1; a COOP line per wave state. After `heatN`.
            // "coopmenu3 god 1": the same, but through the real lobby - every seat a virtual pad that
            // presses A to join and Start to be ready.
            var coopMenuMatch = System.Text.RegularExpressions.Regex.Match(contents, @"^coopmenu([23])\s+", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            SessionState.SetInt(CoopMenuSessionKey, coopMenuMatch.Success ? int.Parse(coopMenuMatch.Groups[1].Value) : 0);

            if (coopMenuMatch.Success)
            {
                contents = contents.Substring(coopMenuMatch.Length).Trim();
            }

            // "online god 1" (COOP_ONLINE steps 2-3): the lobby hosts online (development host, port
            // 7777) and waits for a client - a player build started with -netjoin 127.0.0.1
            // -netautoready - then starts; an ONLINE line every 5 s of the run.
            // "online3" waits for two clients (COOP_ONLINE step 8: the two-friends test).
            var onlineMatch = System.Text.RegularExpressions.Regex.Match(contents, @"^online([23])?\s+", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            SessionState.SetBool(OnlineSessionKey, onlineMatch.Success);
            SessionState.SetInt(OnlinePlayersSessionKey, onlineMatch.Success && onlineMatch.Groups[1].Success ? int.Parse(onlineMatch.Groups[1].Value) : 2);

            if (onlineMatch.Success)
            {
                contents = contents.Substring(onlineMatch.Length).Trim();
            }

            var coopMatch = System.Text.RegularExpressions.Regex.Match(contents, @"^coop([23])\s+", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            SessionState.SetInt(CoopSessionKey, coopMatch.Success ? int.Parse(coopMatch.Groups[1].Value) : 0);

            if (coopMatch.Success)
            {
                contents = contents.Substring(coopMatch.Length).Trim();
            }

            // "coop3 grant Card_TeamTether,Card_TeamRelayAmmo god 1" (2026-12-01): every guest holds those
            // cards from the run's start (online, where the friends use -netgrant, P1 does); a TEAM line per
            // wave state counts what each team effect did, and a holder of Swap Step presses Interact in fights.
            var grantMatch = System.Text.RegularExpressions.Regex.Match(contents, @"^grant\s+(\S+)\s+", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            SessionState.SetString(GrantSessionKey, grantMatch.Success ? grantMatch.Groups[1].Value : string.Empty);

            if (grantMatch.Success)
            {
                contents = contents.Substring(grantMatch.Length).Trim();
            }

            // "online mortarfriend god 2" (2026-12-06): while a Mortar (Zone Denier) lives, P1 stands 2 m behind the
            // friend, so the Mortar - which walks to P1 - finds the friend nearer and aims its shells there.
            var mortarFriend = contents.StartsWith("mortarfriend", System.StringComparison.OrdinalIgnoreCase);
            SessionState.SetBool(MortarFriendSessionKey, mortarFriend);

            if (mortarFriend)
            {
                contents = contents.Substring("mortarfriend".Length).Trim();
            }

            // "endless boss 1" (ENDLESS_RUN_2026-11-17): start through the Endless menu row instead of
            // New Run, log a ROUND line per round, and end the run with a hit on the Core once round
            // 3 has begun, so the Endless summary, history and leaderboard upload run too. Goes first.
            // "notowers endless mortal 1" (2026-12-07): towers deal no damage (DebugGodMode.TowersSilenced) and the
            // build probe builds none beyond the gate's, so enemies reach the Core and the player and Endless's
            // per-round damage factor shows in SUMMARY endlessHits. Before `endless`.
            var noTowers = contents.StartsWith("notowers", System.StringComparison.OrdinalIgnoreCase);
            SessionState.SetBool(Heartforge.Gameplay.Combat.DebugGodMode.NoTowersSessionKey, noTowers);

            if (noTowers)
            {
                contents = contents.Substring("notowers".Length).Trim();
            }

            var endlessTest = contents.StartsWith("endless", System.StringComparison.OrdinalIgnoreCase);
            SessionState.SetBool(EndlessTestSessionKey, endlessTest);

            if (endlessTest)
            {
                contents = contents.Substring("endless".Length).Trim();
            }

            // "class engineer 1" (CHARACTER_CLASSES_2026-09-30): play as that class, unlocked or not;
            // combines with every other variant ("class custodian god 2"). The Engineer walks to a
            // tower every twelve seconds and holds Interact to overcharge it, and every wave change
            // logs a CLASS line with what the signature did.
            var classId = string.Empty;

            if (contents.StartsWith("class ", System.StringComparison.OrdinalIgnoreCase))
            {
                var rest = contents.Substring("class ".Length).Trim();
                var space = rest.IndexOf(' ');
                classId = (space > 0 ? rest.Substring(0, space) : rest).ToLowerInvariant();
                contents = space > 0 ? rest.Substring(space + 1).Trim() : string.Empty;
            }

            SessionState.SetString(ClassTestSessionKey, classId);

            // "class engineer node god 1" (owner 2026-12-06): the class's big end node is bought through
            // SkillTreeRules before the run (granted SP, the branch filled up to it), and CLASS NODE lines
            // show it working - the Engineer's extra pad filled, the Salvager's paid reroll, the
            // Catalyst's arcs to poisoned enemies (with `cards` for Arc Coil).
            var classNode = classId.Length > 0 && contents.StartsWith("node", System.StringComparison.OrdinalIgnoreCase);
            SessionState.SetBool(ClassNodeSessionKey, classNode);

            if (classNode)
            {
                contents = contents.Substring("node".Length).Trim();
            }

            // "loadout3": stage 3 with all six slots filled (3 Rapid, 2 Spread, 1 Beam), so Set
            // Bonuses, the projectile budget and the loadout HUD can be exercised without first
            // earning slot unlocks.
            // "arsenal3": the same, with the six weapons added 2026-09-22 - one of each, so Full
            // Arsenal is active and every new archetype fires in one run.
            // "pad3": drive movement, aim and fire through a virtual Gamepad device instead of the
            // reader's debug surface, so a run also proves the bindings and the device detection.
            var padTest = contents.StartsWith("pad", System.StringComparison.OrdinalIgnoreCase);
            SessionState.SetBool(PadTestSessionKey, padTest);

            if (padTest)
            {
                contents = contents.Substring("pad".Length).Trim();
            }

            var arsenalTest = contents.StartsWith("arsenal", System.StringComparison.OrdinalIgnoreCase);
            var loadoutTest = arsenalTest || contents.StartsWith("loadout", System.StringComparison.OrdinalIgnoreCase);
            SessionState.SetBool(LoadoutTestSessionKey, loadoutTest);
            SessionState.SetBool(ArsenalTestSessionKey, arsenalTest);

            if (loadoutTest)
            {
                contents = contents.Substring(arsenalTest ? "arsenal".Length : "loadout".Length).Trim();
            }

            // "progression1": grant test currency in the main menu, buy a scripted set of skill
            // nodes, upgrades and a slot unlock through the Progression screen, photograph every
            // tab, then start the run. Writes to the real profile save - back it up first.
            var recordsTest = contents.StartsWith("records", System.StringComparison.OrdinalIgnoreCase);
            SessionState.SetBool(RecordsTestSessionKey, recordsTest);

            if (recordsTest)
            {
                contents = contents.Substring("records".Length).Trim();
            }

            var progressionTest = contents.StartsWith("progression", System.StringComparison.OrdinalIgnoreCase);
            SessionState.SetBool(ProgressionTestSessionKey, progressionTest);

            if (progressionTest)
            {
                contents = contents.Substring("progression".Length).Trim();
            }

            // "ascension1": fill the whole tree through SkillTreeRules, buy one Ascension rank on
            // the Progression screen, photograph it and the main-menu badge, then start the run.
            // "god3": stage 3 with the debug god mode on, so the run reaches the boss (boss
            // rewards, telegraph art, the guaranteed boss weapon offer).
            // "cards2": stage 2 with the ten NEW_CARD_MECHANICS cards (2026-09-29) applied at the
            // start of the run, and a per-wave line of what they did: poison, shock and drone
            // damage, shield blocks, heals. Combine with god for a run that reaches the boss.
            // "core1" (CORE_PROTECTION_FEEL_2026-10-07): a CORE line at every wave state with what the
            // protection layer did - hits, hit sounds, edge pulses, threat lines, danger states, the
            // Core's hurt lines, guard charges and pulses, intercepts, untouched-wave bonuses - and a
            // screenshot of each first. The Guard is held up in waves 2 and 3 so it charges. With god
            // the Core is never hit, every wave is untouched, and the Stage 1 boss sets the Core to
            // 74% so the next stage's banner shows what it carried.
            var coreTest = contents.StartsWith("core", System.StringComparison.OrdinalIgnoreCase);
            SessionState.SetBool(CoreTestSessionKey, coreTest);

            if (coreTest)
            {
                contents = contents.Substring("core".Length).Trim();
            }

            // "resume1" (0.3.0 R1), before "lose": after Stage 1's first reward the run is left for the
            // main menu and continued there; the "New this run" list must come back whole.
            var resumeTest = contents.StartsWith("resume", System.StringComparison.OrdinalIgnoreCase);
            SessionState.SetBool(ResumeTestSessionKey, resumeTest);

            if (resumeTest)
            {
                contents = contents.Substring("resume".Length).Trim();
            }

            // "lose1" (OTHER_MENUS 2026-11-04): one overwhelming hit on the Core at the start of
            // wave 2, so the run's lost summary can be photographed without waiting for a real loss.
            var loseTest = contents.StartsWith("lose", System.StringComparison.OrdinalIgnoreCase);
            SessionState.SetBool(LoseTestSessionKey, loseTest);

            if (loseTest)
            {
                contents = contents.Substring("lose".Length).Trim();
            }

            var cardsTest = contents.StartsWith("cards", System.StringComparison.OrdinalIgnoreCase);
            SessionState.SetBool(CardsTestSessionKey, cardsTest);

            if (cardsTest)
            {
                contents = contents.Substring("cards".Length).Trim();
            }

            // "boss2": god mode, and every stage from 2 on skips straight to its boss. Each phase
            // change is logged, and when a fight ends the phases reached are compared with the
            // phases the boss has (Open Topics 4, owner decision (a), 2026-09-29).
            // "tough" (BOSS_ATTACKS, 2026-11-12): bosses get four times their health, so a god-mode
            // fight lasts long enough for every phase's signature attack to come round. Reset when
            // Play ends, so a manual session afterwards meets the real bosses.
            // "strongN" (owner 2026-11-25), before "tough": the player's and the towers' hits on enemies
            // and bosses count N times (default 3), so a mortal boss test ends in reasonable time.
            var strongMatch = System.Text.RegularExpressions.Regex.Match(contents, @"^strong(\d*)\s*", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            var strongFactor = strongMatch.Success ? (strongMatch.Groups[1].Value.Length > 0 ? int.Parse(strongMatch.Groups[1].Value) : 3) : 1;
            SessionState.SetFloat(Heartforge.Gameplay.Combat.DebugGodMode.StrongSessionKey, Mathf.Max(1, strongFactor));

            if (strongMatch.Success)
            {
                contents = contents.Substring(strongMatch.Length).Trim();
                Debug.Log("[Autopilot] strong: player and tower damage x" + strongFactor);
            }

            var toughTest = contents.StartsWith("tough", System.StringComparison.OrdinalIgnoreCase);
            SessionState.SetBool(ToughBossSessionKey, toughTest);

            if (toughTest)
            {
                contents = contents.Substring("tough".Length).Trim();
            }

            // "mortal" (2026-11-12): with "boss", god mode stays off, so the bosses' damage and
            // statuses reach the player; the autopilot tops the player and the Core up below 35 %
            // instead, and walks to a tower the Tower Surge shut down to restart it.
            // "legacyhit" (2026-11-17, Q44): the pre-Q28 hitboxes, for a before/after damage count.
            var legacyHit = contents.StartsWith("legacyhit", System.StringComparison.OrdinalIgnoreCase);
            SessionState.SetBool(Heartforge.Gameplay.Combat.CombatProjectile.DebugLegacyHitboxSessionKey, legacyHit);

            if (legacyHit)
            {
                contents = contents.Substring("legacyhit".Length).Trim();
            }

            var mortalTest = contents.StartsWith("mortal", System.StringComparison.OrdinalIgnoreCase);
            SessionState.SetBool(MortalSessionKey, mortalTest);

            if (mortalTest)
            {
                contents = contents.Substring("mortal".Length).Trim();
            }

            var bossTest = contents.StartsWith("boss", System.StringComparison.OrdinalIgnoreCase);
            SessionState.SetBool(BossTestSessionKey, bossTest);

            if (bossTest)
            {
                contents = contents.Substring("boss".Length).Trim();
            }

            var godMode = (bossTest && !mortalTest) || contents.StartsWith("god", System.StringComparison.OrdinalIgnoreCase);
            SessionState.SetBool(GodModeSessionKey, godMode);

            if (godMode && contents.StartsWith("god", System.StringComparison.OrdinalIgnoreCase))
            {
                contents = contents.Substring("god".Length).Trim();
            }

            var ascensionTest = contents.StartsWith("ascension", System.StringComparison.OrdinalIgnoreCase);
            SessionState.SetBool(AscensionTestSessionKey, ascensionTest);

            if (ascensionTest)
            {
                contents = contents.Substring("ascension".Length).Trim();
            }

            if (!int.TryParse(contents, out var requestedStage))
            {
                Debug.LogWarning(LogPrefix + " did not understand '" + contents + "' in " + RequestFilePath
                    + ". Use enable, disable, a stage number 1-5, or none.");
                return;
            }

            // Writing a stage number is itself an explicit request to run, so it implies enable -
            // which is what the help text in the file promises. Requiring two edits to start one
            // run would make the control file more annoying than the menu it exists to bypass.
            if (!Enabled)
            {
                Enabled = true;
                Debug.Log(LogPrefix + " enabled by a stage request in " + RequestFilePath);
            }

            Debug.Log(LogPrefix + " request file picked up, stage " + requestedStage);
            StartAutopilot(requestedStage);
        }

        // Accepts either a bare command on its own line (so "1" in an otherwise empty file still
        // works) or the "command: x" form the generated file uses. Lines starting with # are help
        // text, not input.
        public const string LoadoutTestSessionKey = "Heartforge.Autopilot.LoadoutTest";
        public const string ArsenalTestSessionKey = "Heartforge.Autopilot.ArsenalTest";
        public const string TowerMaxSessionKey = "Heartforge.Autopilot.TowerMax";
        public const string PadTestSessionKey = "Heartforge.Autopilot.PadTest";
        public const string ProgressionTestSessionKey = "Heartforge.Autopilot.ProgressionTest";
        public const string AscensionTestSessionKey = "Heartforge.Autopilot.AscensionTest";
        public const string GodModeSessionKey = "Heartforge.Autopilot.GodMode";
        public const string ToughBossSessionKey = Heartforge.Gameplay.Bosses.BossRuntimeController.DebugToughSessionKey;
        public const string MortalSessionKey = "Heartforge.Autopilot.Mortal";
        public const string CardsTestSessionKey = "Heartforge.Autopilot.CardsTest";
        public const string BossTestSessionKey = "Heartforge.Autopilot.BossTest";
        public const string RecordsTestSessionKey = "Heartforge.Autopilot.RecordsTest";
        public const string ClassTestSessionKey = "Heartforge.Autopilot.ClassTest";
        public const string ClassNodeSessionKey = "Heartforge.Autopilot.ClassNode";
        public const string CampaignRunsSessionKey = "Heartforge.Autopilot.CampaignRuns";
        public const string CampaignIndexSessionKey = "Heartforge.Autopilot.CampaignIndex";
        public const string CampaignResultsSessionKey = "Heartforge.Autopilot.CampaignResults";
        public const string CampaignGodSessionKey = "Heartforge.Autopilot.CampaignGod";
        public const string TutorialTestSessionKey = "Heartforge.Autopilot.TutorialTest";
        public const string SteamShotsSessionKey = "Heartforge.Autopilot.SteamShots";
        public const string SmallViewSessionKey = "Heartforge.Autopilot.SmallView";
        public const string TrailerSessionKey = "Heartforge.Autopilot.Trailer";
        public const string SpendTestSessionKey = "Heartforge.Autopilot.SpendTest";
        public const string CoreTestSessionKey = "Heartforge.Autopilot.CoreTest";
        public const string LoseTestSessionKey = "Heartforge.Autopilot.LoseTest";
        public const string ResumeTestSessionKey = "Heartforge.Autopilot.ResumeTest";
        public const string EndlessTestSessionKey = "Heartforge.Autopilot.EndlessTest";

        public static bool IsCaptureSession => SessionState.GetBool(SteamShotsSessionKey, false) || SessionState.GetBool(TrailerSessionKey, false);

        private static void RunRarityRollCheck()
        {
            const int Samples = 200000;
            var counts = new int[4];

            for (var index = 0; index < Samples; index++)
            {
                counts[(int)CardService.WeaponRarityForRoll(Random.value)]++;
            }

            Debug.Log(LogPrefix + " ROLLCHECK " + Samples + " rolls: Common " + (counts[0] * 100f / Samples).ToString("0.00") + "%, Rare "
                + (counts[1] * 100f / Samples).ToString("0.00") + "%, Epic " + (counts[2] * 100f / Samples).ToString("0.00") + "%, Legendary "
                + (counts[3] * 100f / Samples).ToString("0.00") + "% (configured 62/26/10/2). Boundaries: 0.9799 -> "
                + CardService.WeaponRarityForRoll(0.9799f) + ", 0.98 -> " + CardService.WeaponRarityForRoll(0.98f) + ", 0.9999 -> "
                + CardService.WeaponRarityForRoll(0.9999f));
        }

        public static bool IsCampaign => SessionState.GetInt(CampaignRunsSessionKey, 0) > 0;

        // A campaign run is a plain run: every variant flag from an earlier request is cleared.
        private static void ClearVariantKeys()
        {
            SessionState.SetBool(PadTestSessionKey, false);
            SessionState.SetBool(LoadoutTestSessionKey, false);
            SessionState.SetBool(ArsenalTestSessionKey, false);
            SessionState.SetBool(TowerMaxSessionKey, false);
            SessionState.SetBool(RecordsTestSessionKey, false);
            SessionState.SetBool(ProgressionTestSessionKey, false);
            SessionState.SetBool(CardsTestSessionKey, false);
            SessionState.SetBool(CoreTestSessionKey, false);
            SessionState.SetBool(BossTestSessionKey, false);
            SessionState.SetBool(ToughBossSessionKey, false);
            SessionState.SetBool(MortalSessionKey, false);
            SessionState.SetBool(GodModeSessionKey, false);
            SessionState.SetBool(AscensionTestSessionKey, false);
            SessionState.SetBool(EndlessTestSessionKey, false);
            SessionState.SetBool(Heartforge.UI.ScreenHints.DebugHintsSessionKey, false);
            SessionState.SetInt(Heartforge.Gameplay.Shared.ArenaLayoutRuntime.DebugLayoutSessionKey, 0);
            SessionState.SetInt(HeatSessionKey, -1);
            SessionState.SetInt(CoopSessionKey, 0);
            SessionState.SetInt(CoopMenuSessionKey, 0);
            SessionState.SetBool(OnlineSessionKey, false);
            SessionState.SetString(GrantSessionKey, string.Empty);
            SessionState.SetBool(MortarFriendSessionKey, false);
            Heartforge.UI.MainMenu.MainMenuRouteTargetController.DebugNewRunHeat = -1;
            SessionState.SetString(ClassTestSessionKey, string.Empty);
            SessionState.SetBool(ClassNodeSessionKey, false);
        }

        internal const string HeatSessionKey = "Heartforge.Autopilot.Heat";
        internal const string CoopSessionKey = "Heartforge.Autopilot.Coop";
        internal const string CoopMenuSessionKey = "Heartforge.Autopilot.CoopMenu";
        internal const string OnlineSessionKey = "Heartforge.Autopilot.Online";
        internal const string OnlinePlayersSessionKey = "Heartforge.Autopilot.OnlinePlayers";
        internal const string GrantSessionKey = "Heartforge.Autopilot.Grant";
        internal const string MortarFriendSessionKey = "Heartforge.Autopilot.MortarFriend";

        public static void QueueRequest(string command)
        {
            try
            {
                var text = System.IO.File.Exists(RequestFilePath) ? System.IO.File.ReadAllText(RequestFilePath) : string.Empty;
                text = System.Text.RegularExpressions.Regex.Replace(text, "(?m)^command: .*$", "command: " + command);

                if (!text.Contains("command: " + command))
                {
                    text += System.Environment.NewLine + "command: " + command + System.Environment.NewLine;
                }

                System.IO.File.WriteAllText(RequestFilePath, text);
            }
            catch (System.IO.IOException exception)
            {
                Debug.LogWarning(LogPrefix + " could not queue '" + command + "': " + exception.Message);
            }
        }

        private static string ReadCommand()
        {
            string[] lines;

            try
            {
                lines = System.IO.File.ReadAllLines(RequestFilePath);
            }
            catch (System.IO.IOException)
            {
                // A save in progress; try again on the next poll rather than reporting an error.
                return null;
            }

            for (var index = 0; index < lines.Length; index++)
            {
                var line = lines[index].Trim();

                if (line.Length == 0 || line.StartsWith("#"))
                {
                    continue;
                }

                var colonIndex = line.IndexOf(':');

                if (colonIndex >= 0 && line.Substring(0, colonIndex).Trim().Equals("command", System.StringComparison.OrdinalIgnoreCase))
                {
                    return line.Substring(colonIndex + 1).Trim();
                }

                return line;
            }

            return null;
        }

        // Owner 2026-09-29: "For all of your testing you can take profile 2." On 2026-09-30 a run
        // still played on the owner's Profile 3, because the active profile had been switched
        // back for them and nothing switched it again before the next run - and a god-mode boss
        // run paid 1,101 Alloy, 19 SP and ten quests into a real save. The autopilot now always
        // plays on the test profile and puts the owner's choice back when it returns to Edit Mode.
        public const int TestProfileIndex = 2;
        private const string RestoreProfileSessionKey = "Heartforge.Autopilot.RestoreProfile";

        private static void SwitchToTestProfile()
        {
            var previous = Heartforge.SaveSystem.ProfileSelection.ActiveIndex;

            if (previous == TestProfileIndex)
            {
                return;
            }

            // Only the first switch of a series remembers the owner's profile.
            if (SessionState.GetInt(RestoreProfileSessionKey, 0) == 0)
            {
                SessionState.SetInt(RestoreProfileSessionKey, previous);
            }

            Heartforge.SaveSystem.ProfileSelection.SetActive(TestProfileIndex);
            Debug.Log(LogPrefix + " switched to test Profile " + TestProfileIndex + " for the run (was " + previous + ")");
        }

        private static void RestoreOwnerProfile()
        {
            var restore = SessionState.GetInt(RestoreProfileSessionKey, 0);

            if (restore <= 0)
            {
                return;
            }

            SessionState.SetInt(RestoreProfileSessionKey, 0);
            Heartforge.SaveSystem.ProfileSelection.SetActive(restore);
            Debug.Log(LogPrefix + " restored the active profile to " + restore);
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode && (IsCaptureSession || SessionState.GetBool(SmallViewSessionKey, false)) && SessionState.GetInt(CampaignRunsSessionKey, 0) == 0)
            {
                GameViewSizeUtility.RestorePrevious();
            }

            if (change == PlayModeStateChange.EnteredEditMode)
            {
                RestoreOwnerProfile();
                SessionState.SetBool(ToughBossSessionKey, false);
                SessionState.SetFloat(Heartforge.Gameplay.Combat.DebugGodMode.StrongSessionKey, 1f);
                SessionState.SetBool(Heartforge.Gameplay.Combat.DebugGodMode.NoTowersSessionKey, false);
                SessionState.SetBool(MortalSessionKey, false);
                SessionState.SetBool(Heartforge.Gameplay.Combat.CombatProjectile.DebugLegacyHitboxSessionKey, false);
                return;
            }

            if (change != PlayModeStateChange.EnteredPlayMode
                || !Enabled
                || !SessionState.GetBool(ActiveSessionKey, false))
            {
                return;
            }

            var host = new GameObject("DebugAutopilotRuntime");
            Object.DontDestroyOnLoad(host);
            var runtime = host.AddComponent<DebugAutopilotRuntime>();
            // Captures need the whole run: the first Steam session stopped 55 s into Stage 5.
            runtime.Configure(TargetStage, IsCampaign || IsCaptureSession || SessionState.GetBool(EndlessTestSessionKey, false) ? 3600f : MaxRunSeconds, SessionState.GetBool(LoadoutTestSessionKey, false));
            runtime.ConfigureProgressionTest(SessionState.GetBool(ProgressionTestSessionKey, false), SessionState.GetBool(AscensionTestSessionKey, false), SessionState.GetBool(RecordsTestSessionKey, false));

            Heartforge.DebugOverlay.Hidden = IsCaptureSession;

            // Explicit both ways: the switch is static and survives Play sessions without a
            // domain reload, so a `mortal` run after a god run would otherwise stay invulnerable.
            Heartforge.Gameplay.Combat.DebugGodMode.SetEnabled(SessionState.GetBool(GodModeSessionKey, false));

            if (SessionState.GetBool(GodModeSessionKey, false))
            {
                Debug.Log(LogPrefix + " god mode on for this run");
            }
        }
    }

    public sealed class DebugAutopilotWindow : EditorWindow
    {
        public static void Open()
        {
            GetWindow<DebugAutopilotWindow>(false, "Autopilot", true).minSize = new Vector2(320f, 220f);
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Heartforge Autopilot", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Plays a real run from MainMenu with no keyboard input. Progress is logged to the "
                + "Console behind " + DebugAutopilot.LogPrefix + ".\n\nAgents can also start a run by writing a "
                + "stage number into " + DebugAutopilot.RequestFilePath + " in the project root.",
                MessageType.Info);

            EditorGUI.BeginChangeCheck();
            var enabled = EditorGUILayout.ToggleLeft("Enabled", DebugAutopilot.Enabled);
            var stage = EditorGUILayout.IntSlider("Target stage", DebugAutopilot.TargetStage, 1, 5);
            var maxSeconds = EditorGUILayout.Slider("Max run seconds", DebugAutopilot.MaxRunSeconds, 30f, 1800f);

            if (EditorGUI.EndChangeCheck())
            {
                DebugAutopilot.Enabled = enabled;
                DebugAutopilot.TargetStage = stage;
                DebugAutopilot.MaxRunSeconds = maxSeconds;
            }

            EditorGUILayout.Space();

            using (new EditorGUI.DisabledScope(!DebugAutopilot.Enabled || EditorApplication.isPlaying))
            {
                if (GUILayout.Button("Run now"))
                {
                    DebugAutopilot.StartAutopilot(DebugAutopilot.TargetStage);
                }
            }

            using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
            {
                if (GUILayout.Button("Stop"))
                {
                    SessionState.SetBool(DebugAutopilot.ActiveSessionKey, false);
                    EditorApplication.isPlaying = false;
                }
            }
        }
    }

    public sealed class DebugAutopilotRuntime : MonoBehaviour
    {
        private enum Step
        {
            WaitForMainMenu,
            ConfirmNewRun,
            WaitForCombat,
            PlayRun,
            AfterRun,
            Done
        }

        private const float PreferredCombatDistance = 5.5f;

        // 2026-09-30: a profile whose start weapon is the Scorcher (reach 7.5 * 0.36 = 2.7 units)
        // kited at 5.5 and never landed a shot - 13 damage in 38 s, and the Core fell in wave 1.
        // The working distance is now inside the primary weapon's reach.
        private float ResolvePreferredCombatDistance()
        {
            var projectile = _playerCombat != null && _playerCombat.ActiveWeapon != null ? _playerCombat.ActiveWeapon.Projectile : null;

            if (projectile == null)
            {
                return PreferredCombatDistance;
            }

            return Mathf.Clamp(projectile.Speed * projectile.LifetimeSeconds * 0.7f, 1.4f, PreferredCombatDistance);
        }

        // A run that has not changed its wave, its alive count or any enemy position for this long
        // is not slow, it is stuck. Reporting that as a finding is the whole point of the harness;
        // hanging silently is what the first version did and it taught us nothing.
        private const float StallSeconds = 12f;

        private int _targetStageIndex = 1;
        private float _maxRunSeconds = 420f;

        private Step _step = Step.WaitForMainMenu;
        private float _elapsed;
        private float _stepTimer;
        private float _reportTimer;
        private float _confirmTimer;
        private int _routePanelConfirms;
        private bool _stageSelected;

        private HeartforgeInputReader _inputReader;
        private WaveManager _waveManager;
        private ShopService _shopService;
        private CardRewardController _rewardController;
        private TowerService _towerService;
        private PlayerCombatController _playerCombat;
        private Transform _playerTransform;

        private string _lastReport = string.Empty;
        private string _lastStallSignature = string.Empty;
        private float _stallTimer;
        private bool _stallReported;

        private float _strafeSign = 1f;
        private float _strafeFlipTimer;
        private Vector2 _lastPlayerPosition;
        private float _playerStuckTimer;

        private bool _sawShopOpen;
        private WaveState _lastLoggedState = (WaveState)(-1);

        // Visual probes (2026-09-22). Several features are only verifiable by looking at them -
        // lit spawn gates, the build browser, tag icons, the shop layout, boss telegraphs - and the
        // states they live in are too short for a manual PrintWindow. Game-view screenshots are
        // written to <project>/Temp/AutopilotShots at the moment each state is reached.
        private int _lastWaveShot = -1;
        private float _waveShotTimer = -1f;
        private bool _rewardShotTaken;
        private int _enrageStage = -1;
        private float _enrageShotTimer = -1f;
        private float _rewardShotTimer = -1f;
        private bool _shopShotTaken;
        private float _shopShotTimer = -1f;
        private int _telegraphShots;
        private int _telegraphStage = -1;
        private readonly System.Collections.Generic.HashSet<string> _signatureShots = new System.Collections.Generic.HashSet<string>();
        private bool _browserProbed;
        private float _browserTimer;
        private float _browserHoldTimer;
        // S<suffix> photographs, N is Next (tab), C is Cancel, K is Confirm, D moves the stat cards' window a
        // row down (pad runs: the D-pad; otherwise a wheel notch of a virtual mouse), R removes that mouse.
        private static readonly string[] PauseProbeSteps =
        {
            "S", "N", "S_player", "D", "S_player_more", "R", "N", "S_towers", "N", "S_factory", "N", "S_settings", "C", "K", "S_leave", "C",
        };

        // 0.3 s + one step per 0.35 s, with room after the last (Slice 17 P4 added the Factory tab's two steps).
        private const float PauseProbeSeconds = 6.3f;
        private bool _pauseProbed;
        private int _pauseProbeStage;
        private float _pauseUnscaledTimer = -1f;
        private bool _pauseShotTaken;
        private int _pauseTabShots;
        private int _shopUnchangedConfirms;
        private int _lastShopOfferCount = -1;

        private readonly StringBuilder _reportBuilder = new StringBuilder(384);
        private readonly StringBuilder _stallBuilder = new StringBuilder(192);

        private bool _loadoutTest;
        private bool _loadoutTestApplied;
        private int _loadoutProbeStage = -1;
        private float _loadoutProbeTimer = -1f;
        private bool _pendingPanelShot;
        private float _pendingPanelHold;

        public void Configure(int targetStageIndex, float maxRunSeconds, bool loadoutTest = false)
        {
            _targetStageIndex = Mathf.Max(1, targetStageIndex);
            _maxRunSeconds = maxRunSeconds;
            _loadoutTest = loadoutTest;

            if (loadoutTest)
            {
                Debug.Log(DebugAutopilot.LogPrefix + " loadout test requested: six slots, " + (SessionState.GetBool(DebugAutopilot.ArsenalTestSessionKey, false) ? "one of each new weapon" : "3 Rapid + 2 Spread + 1 Beam"));
            }

            Debug.Log(DebugAutopilot.LogPrefix + " started, target stage " + _targetStageIndex);
            HookRunSummary();
        }

        private void OnDestroy()
        {
            UnhookRunSummary();
        }

        private void Update()
        {
            // Unscaled: every blocking overlay in the game holds Time.timeScale at 0 (see
            // WaveStatePresenter.OpenOverlay), so a scaled clock stops exactly when the autopilot
            // most needs to act - and the time cap that is supposed to rescue a wedged run stops
            // with it. This is what left the 2026-09-25 run frozen in front of the "Collect
            // Resources" beat with the dismissal code right there and never reaching 0.6s.
            _elapsed += Time.unscaledDeltaTime;
            TickRunSummary();

            if (_barricadeShotAt > 0f && Time.unscaledTime >= _barricadeShotAt && _waveManager != null)
            {
                _barricadeShotAt = -1f;
                Shot("stage" + _waveManager.StageIndex + "_barricade");
            }

            // A tutorial beat blocks everything until it is confirmed. It can appear in Combat,
            // where DriveNonCombat never runs, so it is handled before the step machine - without
            // this the run sat in front of the first beat until the time cap (2026-09-23).
            var beatShowing = Heartforge.Gameplay.Tutorial.TutorialService.IsBeatShowing;

            if (beatShowing && !_beatWasShowing)
            {
                _beatShotTaken = false;
                _beatIndex++;
            }

            _beatWasShowing = beatShowing;

            if (beatShowing && _inputReader != null)
            {
                if (!_beatShotTaken)
                {
                    _beatShotTaken = true;
                    _confirmTimer = -1.5f;
                    var beatRoot = AdditiveCanvasSceneLoader.FindRoot(AdditiveCanvasSceneLoader.OverlayCanvasSceneName, "TutorialBeatCanvas");
                    var beatPanel = beatRoot != null ? beatRoot.transform.Find("TutorialBeatPanel") : null;
                    Debug.Log(DebugAutopilot.LogPrefix + " TUTORIAL beat " + _beatIndex + " panel active=" + (beatPanel != null && beatPanel.gameObject.activeInHierarchy)
                        + " pausePanelShown=" + (GameObject.Find("PausePanel") != null)
                        + " state=" + (_waveManager != null ? _waveManager.State.ToString() : "?"));
                    Shot("tutorial_beat_" + _beatIndex);
                }

                _confirmTimer += Time.unscaledDeltaTime;

                if (_confirmTimer >= 0.6f)
                {
                    _confirmTimer = 0f;
                    _inputReader.DebugRaiseConfirm();
                }

                return;
            }
            _stepTimer += Time.deltaTime;
            _confirmTimer += Time.deltaTime;

            if (_elapsed > _maxRunSeconds)
            {
                var capBoss = _waveManager != null ? _waveManager.DebugBoss : null;
                Debug.LogWarning(DebugAutopilot.LogPrefix + " hit the time cap at step " + _step + ". timeScale=" + Time.timeScale
                    + " freezeHolder=" + Heartforge.Gameplay.Waves.GameplayTimeScaleGuard.HolderName
                    + " introPlaying=" + Heartforge.Gameplay.Bosses.BossIntroDirector.IsAnyPlaying
                    + " loadoutPanel=" + Heartforge.UI.Gameplay.WeaponLoadoutPanelPresenter.IsOpen
                    + " boss=" + (capBoss != null ? capBoss.transform.position + " active=" + capBoss.isActiveAndEnabled : "none")
                    + " player=" + (_playerTransform != null ? _playerTransform.position.ToString() : "none"));
                Finish();
                return;
            }

            switch (_step)
            {
                case Step.WaitForMainMenu:
                    TickWaitForMainMenu();
                    break;
                case Step.ConfirmNewRun:
                    TickConfirmNewRun();
                    break;
                case Step.WaitForCombat:
                    TickWaitForCombat();
                    break;
                case Step.AfterRun:
                    TickAfterRun();
                    break;
                case Step.PlayRun:
                    TickPlayRun();
                    break;
            }
        }

        private bool _progressionTest;
        private int _progressionStep = -1;
        private float _progressionTimer;
        private Heartforge.MetaProgression.MetaProgressionRouteTargetController _progressionRoute;
        private Heartforge.UI.MainMenu.MainMenuRouteTargetController _menuRoute;

        private bool _ascensionTest;
        private bool _recordsTest;
        private string[] _script = ProgressionScript;

        // "records2": photograph the attract screen, the main menu and every route it opens (profile, settings, New
        // Run, quit - the main-menu mockups of 2026-10-26 were drawn over these), then every
        // Records tab (runs, cards, Core Logs, credits - STORY_2026-09-30), and stop without
        // starting a run.
        private static readonly string[] RecordsScript =
        {
            "Smenu_attract", "I", "Smenu_main", "G", "Smenu_whatsnew", "G", "OProfile", "Smenu_profile", "K", "OSettings", "Smenu_settings", "T", "Smenu_settings_graphics", "T", "Vu", "Smenu_settings_access", "K",
            "ONewRun", "Smenu_newrun", "K", "OQuit", "Smenu_quit", "K",
            "Orecords", "Srecords_runs", "T", "Srecords_cards", "T", "Vd", "Vd", "Srecords_logs", "T", "Srecords_credits",
            "T", "Srecords_endless", "Vr", "Srecords_endless_global", "Vr", "Srecords_endless_friends", "K", "Q",
        };

        public void ConfigureProgressionTest(bool enabled, bool ascension = false, bool records = false)
        {
            _progressionTest = enabled || ascension || records;
            _ascensionTest = ascension;
            _recordsTest = records;
            _script = records ? RecordsScript : ProgressionScript;

            if (enabled)
            {
                Debug.Log(DebugAutopilot.LogPrefix + " progression test requested");
            }
        }

        // One scripted action per beat, so each purchase and each tab gets its own frame and its
        // own screenshot. Returns true while the script is still running.
        private bool TickProgressionTest()
        {
            if (!_progressionTest || _progressionStep >= _script.Length)
            {
                return false;
            }

            if (!_ascensionTest && _progressionStep > 0 && _script[_progressionStep - 1] == "X")
            {
                _progressionStep = _script.Length;
                return false;
            }

            _progressionTimer += Time.unscaledDeltaTime;

            if (_progressionTimer < 0.35f)
            {
                return true;
            }

            _progressionTimer = 0f;

            if (_progressionStep < 0 && _recordsTest)
            {
                _progressionStep = 0;
                return true;
            }

            if (_progressionStep < 0)
            {
                var service = FindFirstObjectByType<Heartforge.MetaProgression.MetaProgressionService>();
                _progressionRoute = FindFirstObjectByType<Heartforge.MetaProgression.MetaProgressionRouteTargetController>();

                if (service == null || _progressionRoute == null)
                {
                    Debug.LogWarning(DebugAutopilot.LogPrefix + " progression test: no MetaProgressionService/route in the main menu");
                    _progressionStep = _script.Length;
                    return false;
                }

                if (_ascensionTest)
                {
                    service.DebugGrant(260, 0);
                    var tree = service.ActiveSkillTree;
                    var save = service.SaveData;
                    var bought = 0;

                    // Buy everything, repeatedly, until nothing more can be bought - the rules
                    // themselves enforce prerequisites and branch spend, so this also exercises them.
                    for (var pass = 0; pass < 12; pass++)
                    {
                        foreach (var branch in tree.Branches)
                        {
                            foreach (var keyNode in branch.KeyNodes)
                            {
                                bought += Heartforge.MetaProgression.SkillTreeRules.TryPurchaseKeyNode(save, tree, branch, keyNode) ? 1 : 0;

                                foreach (var subNode in keyNode.SubNodes)
                                {
                                    while (Heartforge.MetaProgression.SkillTreeRules.TryPurchaseSubNode(save, tree, keyNode, subNode))
                                    {
                                        bought++;
                                    }
                                }
                            }
                        }
                    }

                    service.Commit();

                    // Levelling v3: Ascension opens at the level cap and a Keystone needs ten
                    // Paragon levels: the road to level 70, then ten Paragon levels on top.
                    service.DebugGrantExperience(Heartforge.SaveSystem.MetaProgressionSaveData.ExperienceToReachLevel(Heartforge.SaveSystem.MetaProgressionSaveData.MaxLevel)
                        + 10 * Heartforge.SaveSystem.MetaProgressionSaveData.ParagonLevelCost);
                    Debug.Log(DebugAutopilot.LogPrefix + " ASCENSION tree filled: " + bought + " purchases, complete="
                        + Heartforge.MetaProgression.SkillTreeRules.IsTreeComplete(save, tree) + " SP left=" + save.SkillPointsAvailable
                        + " level=" + save.Level + " paragon=" + save.ParagonLevel + " AP=" + save.AscensionPointsAvailable + " keystones=" + save.KeystonesAvailable);
                    _progressionRoute.Open();
                    _progressionStep = System.Array.IndexOf(_script, "ASC");
                    return true;
                }

                service.DebugGrant(60, 400);
                _progressionRoute.Open();
                Debug.Log(DebugAutopilot.LogPrefix + " PROGRESSION granted 60 SP + 400 Alloy, route open=" + _progressionRoute.IsOpen + " " + _progressionRoute.CurrencyLabel);
                _progressionStep = 0;
                return true;
            }

            var action = _script[_progressionStep++];

            switch (action[0])
            {
                case 'R':
                    // The shoulder-button path: on the Map it steps to the next region first and
                    // only past the last one to the next tab (2026-11-30).
                    _progressionRoute.SwitchTab(1);
                    Debug.Log(DebugAutopilot.LogPrefix + " PROGRESSION tab=" + _progressionRoute.TabNames[_progressionRoute.ActiveTabIndex]
                        + " region=" + _progressionRoute.ActiveBranchIndex + " on '" + _progressionRoute.SelectedLabel + "' buyable="
                        + _progressionRoute.BuyableCount(_progressionRoute.ActiveTabIndex));
                    break;
                case 'D':
                    _progressionRoute.TryHandleNavigation(Vector2.down);
                    break;
                case 'N':
                    // "N<key>,<sub>": select a node of the current Map region directly, as a mouse
                    // hover does; "N<branch>,<key>,<sub>" one of any region.
                    var parts = action.Substring(1).Split(',');
                    var row = parts.Length == 3
                        ? _progressionRoute.FindGraphRow(int.Parse(parts[0]), int.Parse(parts[1]), int.Parse(parts[2]))
                        : _progressionRoute.FindGraphRow(int.Parse(parts[0]), int.Parse(parts[1]));
                    _progressionRoute.TrySelectRow(row);
                    Debug.Log(DebugAutopilot.LogPrefix + " PROGRESSION node " + action + " row=" + row + " on '" + _progressionRoute.SelectedLabel + "'");
                    break;
                case 'P':
                    // "P<zoom>": the Map's zoom, as the mouse wheel sets it.
                    var mapPresenter = FindFirstObjectByType<Heartforge.MetaProgression.MetaProgressionRouteTargetPresenter>();
                    mapPresenter?.DebugSetMapZoom(float.Parse(action.Substring(1), System.Globalization.CultureInfo.InvariantCulture));
                    Debug.Log(DebugAutopilot.LogPrefix + " PROGRESSION map zoom=" + (mapPresenter != null ? mapPresenter.DebugMapZoom : -1f).ToString("0.00"));
                    break;
                case 'M':
                    // "M<u|d|l|r>": push the stick, and log where the selection landed.
                    var direction = action[1] == 'u' ? Vector2.up : action[1] == 'd' ? Vector2.down : action[1] == 'l' ? Vector2.left : Vector2.right;
                    var moved = _progressionRoute.TryHandleNavigation(direction);
                    Debug.Log(DebugAutopilot.LogPrefix + " PROGRESSION stick " + action[1] + " moved=" + moved + " now on '" + _progressionRoute.SelectedLabel + "'");
                    break;
                case 'C':
                    var bought = _progressionRoute.TryHandleConfirm();
                    Debug.Log(DebugAutopilot.LogPrefix + " PROGRESSION confirm bought=" + bought + " " + _progressionRoute.CurrencyLabel);
                    break;
                case 'S':
                    Shot("progression_" + action.Substring(1));
                    break;
                case 'X':
                    _progressionRoute.Close();
                    Debug.Log(DebugAutopilot.LogPrefix + " PROGRESSION done: " + _progressionRoute.CurrencyLabel);
                    break;
                case 'A':
                    // "ASC" is a marker, not an action.
                    break;
                case 'I':
                    // Past "Press Start" to the menu itself, as the first input does.
                    FindFirstObjectByType<Heartforge.UI.MainMenu.MainMenuController>()?.AcknowledgeIntro();
                    break;
                case 'O':
                    // "O<route>": open that main-menu route ("Orecords", "OSettings", "ONewRun").
                    _menuRoute = _menuRoute != null ? _menuRoute : FindFirstObjectByType<Heartforge.UI.MainMenu.MainMenuRouteTargetController>();

                    if (System.Enum.TryParse<Heartforge.UI.MainMenu.MainMenuRoute>(action.Substring(1), true, out var menuRoute))
                    {
                        _menuRoute?.DebugOpenRoute(menuRoute);
                    }

                    Debug.Log(DebugAutopilot.LogPrefix + " RECORDS opened=" + (_menuRoute != null && _menuRoute.ActivePanelRoute == Heartforge.UI.MainMenu.MainMenuRoute.Records)
                        + " cards=" + (_menuRoute != null ? _menuRoute.RecordsCards.Count : 0)
                        + " collected=" + (_menuRoute != null ? _menuRoute.RecordsCollectedCount : 0));
                    break;
                case 'T':
                    _menuRoute?.TryHandleTabSwitch(1);
                    break;
                case 'G':
                    // What's new (playtest 2026-11-18, Q7), opened and closed as View / I does.
                    Heartforge.UI.MainMenu.ReleaseNotes.Toggle();
                    break;
                case 'Q':
                    Debug.Log(DebugAutopilot.LogPrefix + " menu script done");
                    Finish();
                    return false;
                case 'V':
                    // "V<u|d|l|r>": navigate inside a route panel.
                    var push = action[1] == 'u' ? Vector2.up : action[1] == 'd' ? Vector2.down : action[1] == 'l' ? Vector2.left : Vector2.right;
                    _menuRoute?.TryHandleNavigation(push);
                    break;
                case 'K':
                    _menuRoute?.TryHandleCancel();
                    break;
                case 'W':
                    // "W<notches>": a mouse-wheel scroll on the Progression list, negative is down.
                    var presenter = FindFirstObjectByType<Heartforge.MetaProgression.MetaProgressionRouteTargetPresenter>();
                    presenter?.DebugScrollWheel(120f * float.Parse(action.Substring(1), System.Globalization.CultureInfo.InvariantCulture));
                    break;
                case 'Z':
                    // Close Progression without ending the script ('X' ends it).
                    _progressionRoute.Close();
                    break;
            }

            return true;
        }

        // Tab order since 2026-11-30: Unlocks, Upgrades, Map, Ascension, Quests. Unlocks and
        // Upgrades are card shelves: Confirm buys the first card (buyable unlocks sort first; the
        // first upgrade card is Rapid Damage - two ranks), and the stick walks the grid. On the Map
        // each R is the next region (Combat, Construction, Industry, Command): the root key node,
        // three ranks of its first sub node, one of its second. On Combat the stick walks across
        // the map - into other regions too - so the log shows where each push lands; the zoom is
        // photographed at both ends. R past Command reaches Ascension. The ascension part buys
        // the Vanguard's Combat ring, one past its five key nodes ("N5,0").
        private static readonly string[] ProgressionScript =
        {
            "Sunlocks_before", "C", "Sunlocks_after", "Mr", "Mr", "Md", "Sunlocks_moved",
            "R", "Supgrades_before", "C", "C", "Supgrades_after", "Mr", "Md", "Md", "Supgrades_moved", "W-6", "Supgrades_wheel",
            "R", "Smap", "C", "N0,0", "C", "C", "C", "N0,1", "C", "Scombat", "N0,5,-1", "Scombat_end",
            "N0,-1", "Mu", "Mu", "Ml", "Ml", "Mr", "Mr", "Mr", "Md", "Md", "Md", "Md", "Md", "Scombat_stick",
            "P0.6", "Smap_zoom_out", "P1.6", "Smap_zoom_in", "P0.85", "N0,0,-1",
            "R", "C", "N0,0", "C", "C", "C", "N0,1", "C", "Sconstruction",
            "R", "C", "N0,0", "C", "C", "C", "N0,1", "C", "Sindustry",
            "R", "C", "N0,0", "C", "C", "C", "N0,1", "C", "Scommand",
            "R", "Sascension", "R", "Squests_tab",
            "Z", "Osettings", "Ssettings", "K", "Orecords", "Srecords_runs", "T", "Vr", "Vr", "Vd", "Srecords_cards", "T", "Vd", "Srecords_logs", "T", "Srecords_credits", "T", "Srecords_endless", "K",
            "X",
            "ASC", "R", "R", "N5,0", "C", "Scombat_ring", "R", "R", "R", "R", "Sascension_before", "D", "C", "Sascension_after", "R", "Squests", "D", "D", "D", "D", "D", "D", "D", "D", "D", "D", "D", "D", "D", "D", "D", "Squests_down15",
            "D", "D", "D", "D", "D", "D", "D", "D", "D", "D", "D", "D", "D", "D", "D", "Squests_down30", "W4", "Squests_wheel_up4",
            "W-8", "Squests_wheel_down8", "X", "Smenu_badge",
        };

        private void TickWaitForMainMenu()
        {
            _inputReader = Heartforge.Input.HeartforgeInputReader.FindPrimary();

            // Only `hints` lets the logo intro play; photograph it during the crystal's flare (0.6-1.6 s).
            if (!_logoShotTaken && _stepTimer >= 1f && Heartforge.UI.MainMenu.MainMenuLogoIntro.IsPlaying)
            {
                _logoShotTaken = true;
                Shot("logo_intro");
            }

            if (_inputReader == null || _stepTimer < 1.5f)
            {
                return;
            }

            if (SessionState.GetBool(DebugAutopilot.SpendTestSessionKey, false))
            {
                var spendService = FindFirstObjectByType<Heartforge.MetaProgression.MetaProgressionService>();

                if (spendService != null)
                {
                    spendService.DebugGrant(30, 400);
                    Debug.Log(DebugAutopilot.LogPrefix + " SPENDTEST granted 30 SP + 400 Alloy: sp=" + spendService.SaveData.SkillPointsAvailable + " alloy=" + spendService.SaveData.AlloyBalance);
                    CampaignSpend(spendService);
                }

                SessionState.SetBool(DebugAutopilot.SpendTestSessionKey, false);
                Finish();
                return;
            }

            if (DebugAutopilot.IsCampaign && !_campaignPrepared)
            {
                _campaignPrepared = true;
                PrepareCampaignRun();
                _stepTimer = 0f;
                return;
            }

            if (SessionState.GetBool(DebugAutopilot.TutorialTestSessionKey, false) && !_tutorialOffered)
            {
                _tutorialOffered = true;
                FindFirstObjectByType<Heartforge.MetaProgression.MetaProgressionService>()?.SetHasSeenTutorial(false);
            }

            // The class first, so a progression probe buys into that class's tree.
            if (!_classSelected)
            {
                _classSelected = true;
                ApplyClassTest();
            }

            if (TickProgressionTest())
            {
                return;
            }

            Heartforge.UI.MainMenu.MainMenuRouteTargetController.DebugNewRunHeat = SessionState.GetInt(DebugAutopilot.HeatSessionKey, -1);
            SetUpCoop();

            // Before the lobbies: a run they start reads the stage select too (online: `online god 3`).
            if (!_stageSelected)
            {
                Heartforge.UI.MainMenu.MainMenuRouteTargetController.DebugSelectStartStageIndex(_targetStageIndex);
                _stageSelected = true;
                Debug.Log(DebugAutopilot.LogPrefix + " stage select set to "
                    + Heartforge.UI.MainMenu.MainMenuRouteTargetController.DebugStartStageIndex);
            }

            if (TickCoopMenu() || TickOnlineMenu())
            {
                return;
            }

            Advance(Step.ConfirmNewRun);
        }

        // Blind navigate-and-confirm is dangerous: the entry list is dynamic and one of the entries
        // is Quit, which would end Play Mode. Select New Run by route instead.
        private void TickConfirmNewRun()
        {
            if (_stepTimer < 0.5f)
            {
                return;
            }

            var menuController = FindFirstObjectByType<Heartforge.UI.MainMenu.MainMenuController>();

            if (menuController == null)
            {
                Debug.LogWarning(DebugAutopilot.LogPrefix + " no MainMenuController found.");
                Finish();
                return;
            }

            if (menuController.IsIntroVisible)
            {
                if (DebugAutopilot.IsCaptureSession && !_titleShotTaken)
                {
                    _titleShotTaken = true;
                    Shot("steam_title");
                    _stepTimer = -1f;
                    return;
                }

                menuController.AcknowledgeIntro();
                Debug.Log(DebugAutopilot.LogPrefix + " acknowledged intro");
                _stepTimer = 0f;
                return;
            }

            // ◄ ► on the main menu switches the profile since 2026-11-03, and the virtual pad keeps
            // its last stick position between runs: never start a run anywhere but Profile 2.
            if (Heartforge.SaveSystem.ProfileSelection.ActiveIndex != DebugAutopilot.TestProfileIndex)
            {
                Debug.LogWarning(DebugAutopilot.LogPrefix + " the main menu was on Profile " + Heartforge.SaveSystem.ProfileSelection.ActiveIndex
                    + " - back to test Profile " + DebugAutopilot.TestProfileIndex + " before the run");
                Heartforge.SaveSystem.ProfileSelection.SetActive(DebugAutopilot.TestProfileIndex);
                _stepTimer = 0f;
                return;
            }

            var entries = menuController.VisibleEntries;

            // Round 4 (2026-11-30): the menu's rows (the Tutorial row, New Run's "New class" hint) once,
            // in `pad` runs and capture sessions - no shot showed the list itself before.
            if (!_menuShotTaken && (UsePad || DebugAutopilot.IsCaptureSession))
            {
                if (_stepTimer < 1f)
                {
                    return;
                }

                _menuShotTaken = true;
                var routes = new System.Collections.Generic.List<string>();

                for (var index = 0; index < entries.Count; index++)
                {
                    routes.Add(entries[index] != null ? entries[index].Route.ToString() : "-");
                }

                Debug.Log(DebugAutopilot.LogPrefix + " MENU rows: " + string.Join(", ", routes));
                Shot("main_menu");
                _stepTimer = 0f;
                return;
            }

            var startRoute = _resumeLeft ? Heartforge.UI.MainMenu.MainMenuRoute.Continue
                : SessionState.GetBool(DebugAutopilot.EndlessTestSessionKey, false)
                ? Heartforge.UI.MainMenu.MainMenuRoute.Endless
                : Heartforge.UI.MainMenu.MainMenuRoute.NewRun;

            for (var index = 0; index < entries.Count; index++)
            {
                if (entries[index] == null || entries[index].Route != startRoute)
                {
                    continue;
                }

                menuController.SelectIndex(index);
                _inputReader.DebugRaiseConfirm();
                Debug.Log(DebugAutopilot.LogPrefix + " confirmed " + startRoute + " at index " + index);
                Advance(Step.WaitForCombat);
                return;
            }

            Debug.LogWarning(DebugAutopilot.LogPrefix + " no " + startRoute + " entry among " + entries.Count + " entries.");
            Finish();
        }

        private bool _premiseShotTaken;
        private float _completedTimer;
        private bool _completedShotTaken;
        private float _completedShotAt;
        private float _wonSummaryAt = -1f;

        // A won run: confirm the ending card, wait out the credits, then photograph the summary once its XP bar has filled.
        private void TickWonSummary()
        {
            // Not in the frame of the run_completed shot: DismissEnding hides the card at once (first try, 2026-12-05).
            if (Heartforge.Story.StoryDirector.IsEndingShowing && _completedTimer - _completedShotAt > 1f && _inputReader != null)
            {
                _completedShotAt = _completedTimer;
                _inputReader.DebugRaiseConfirm();
                Debug.Log(DebugAutopilot.LogPrefix + " ENDING confirmed, showing=" + Heartforge.Story.StoryDirector.IsEndingShowing);
            }

            if (Heartforge.Story.StoryDirector.IsEndingShowing || Heartforge.Story.StoryDirector.CreditsHolding)
            {
                return;
            }

            if (_wonSummaryAt < 0f)
            {
                _wonSummaryAt = _completedTimer;
                Debug.Log(DebugAutopilot.LogPrefix + " RUN END credits over after " + _completedTimer.ToString("0.0") + " s");
            }

            if (_completedTimer - _wonSummaryAt < 2.5f)
            {
                return;
            }

            Shot("run_summary_won");
            Finish();
        }

        private void TickWaitForCombat()
        {
            _waveManager = FindFirstObjectByType<WaveManager>();

            if (_waveManager == null)
            {
                // STORY_2026-09-30: a profile's first New Run opens on the premise page.
                if (!_premiseShotTaken)
                {
                    var route = FindFirstObjectByType<Heartforge.UI.MainMenu.MainMenuRouteTargetController>();

                    if (route != null && route.ActivePanelTitleOverride != null)
                    {
                        _premiseShotTaken = true;
                        Debug.Log(DebugAutopilot.LogPrefix + (route.IsEndlessSelected ? " ENDLESS page: " : " PREMISE page: ") + route.ActivePanelTitleOverride);
                        Shot(route.IsEndlessSelected ? "endless_newrun" : "premise");
                        _stepTimer = 0f;
                        return;
                    }
                }

                // The class line on the New Run panel, once, before it is confirmed away.
                if (!_classShotTaken && ClassTestId.Length > 0 && _stepTimer > 0.6f)
                {
                    var routePanel = FindFirstObjectByType<Heartforge.UI.MainMenu.MainMenuRouteTargetController>();

                    if (routePanel != null && routePanel.ActivePanelSubtitleOverride != null && routePanel.ActivePanelTitleOverride == null)
                    {
                        _classShotTaken = true;
                        Debug.Log(DebugAutopilot.LogPrefix + " CLASS select: " + routePanel.ActivePanelSubtitleOverride);
                        Shot("class_select_" + ClassTestId);
                        _stepTimer = 0f;
                        return;
                    }
                }

                // Playtest 2026-11-17 (Q16): the Sets view, photographed once per run and closed again
                // with the same key before the run is confirmed.
                if (_setsShotStep < 3 && _stepTimer > 0.5f)
                {
                    var setsPanel = FindFirstObjectByType<Heartforge.UI.MainMenu.MainMenuRouteTargetController>();

                    if (setsPanel != null && setsPanel.NewRunShowsCards)
                    {
                        if (_setsShotStep == 0)
                        {
                            _inputReader.DebugRaiseLoadout();
                        }
                        else if (_setsShotStep == 1)
                        {
                            Debug.Log(DebugAutopilot.LogPrefix + " NEWRUN sets view=" + setsPanel.NewRunShowsSets + " weapons=" + setsPanel.NewRunSetWeapons.Count);
                            Shot("newrun_sets");
                        }
                        else
                        {
                            _inputReader.DebugRaiseLoadout();
                        }

                        _setsShotStep++;
                        _stepTimer = 0f;
                        return;
                    }
                }

                // The tutorial variant takes the panel's first row, the guided run.
                if (SessionState.GetBool(DebugAutopilot.TutorialTestSessionKey, false) && !_tutorialRowPicked)
                {
                    var newRunPanel = FindFirstObjectByType<Heartforge.UI.MainMenu.MainMenuRouteTargetController>();

                    if (newRunPanel != null && newRunPanel.ActivePanelSelectedIndex >= 0)
                    {
                        _tutorialRowPicked = true;
                        newRunPanel.TrySelectPanelRow(0);
                        Debug.Log(DebugAutopilot.LogPrefix + " TUTORIAL row picked on the New Run panel");
                    }
                }

                // Confirming New Run opens a route panel that needs its own confirm.
                if (_stepTimer > 1f)
                {
                    _inputReader.DebugRaiseConfirm();
                    _stepTimer = 0f;
                    _routePanelConfirms++;

                    if (_routePanelConfirms > 10)
                    {
                        Debug.LogWarning(DebugAutopilot.LogPrefix + " the route panel never started a run.");
                        Finish();
                    }
                }

                return;
            }

            ResolveRuntimeReferences();
            SnapshotQuests();
            ReportOnce("combat scene loaded");
            Advance(Step.PlayRun);
        }

        private void TickPlayRun()
        {
            if (_waveManager == null)
            {
                Debug.LogWarning(DebugAutopilot.LogPrefix + " lost the WaveManager.");
                Finish();
                return;
            }

            ResolveRuntimeReferences();

            if (TickResumeTest())
            {
                return;
            }

            TickCaptureSession();
            TickCoreProbe();
            ApplyLoadoutTestOnce();
            ApplyCardsTestOnce();
            TickShieldHintShot();
            ApplyGrantOnce();
            NoteShopVisibility();
            NoteStateTransition();
            TickBossTest();
            TickEndlessTest();
            TickHeatLog();
            TickOnlineLog();
            TickVisualProbes();
            TickStuckProbe();

            _reportTimer += Time.deltaTime;

            if (_reportTimer >= 2f)
            {
                _reportTimer = 0f;
                ReportState();
                LogFire("sample");
            }

            DetectStall();
            TickMortalTopUp();

            switch (_waveManager.State)
            {
                case WaveState.Combat:
                case WaveState.BossCombat:
                    if (TickTowerRestartProbe())
                    {
                        return;
                    }

                    DriveCoopGuests();
                    DriveCombat();
                    PressSwapSteps();
                    TickMortarFriend();
                    DownGuestsForLastLight();
                    return;
                case WaveState.Failed:
                    Debug.LogWarning(DebugAutopilot.LogPrefix + " run failed at wave " + _waveManager.CurrentWaveNumber);
                    CaptureCampaignRun("lost");
                    Advance(Step.AfterRun);
                    return;
                case WaveState.Completed:
                    // Two seconds for the ending card (STORY_2026-09-30) to fade in before the shot.
                    _completedTimer += Time.unscaledDeltaTime;

                    if (_completedTimer < 2f)
                    {
                        return;
                    }

                    if (_completedShotTaken)
                    {
                        TickWonSummary();
                        return;
                    }

                    var endingRoot = AdditiveCanvasSceneLoader.FindRoot(AdditiveCanvasSceneLoader.OverlayCanvasSceneName, "EndingCanvas");
                    var endingPanel = endingRoot != null ? endingRoot.transform.Find("EndingPanel") : null;
                    var endingGroup = endingPanel != null ? endingPanel.GetComponent<CanvasGroup>() : null;
                    Debug.Log(DebugAutopilot.LogPrefix + " ENDING alpha=" + (endingGroup != null ? endingGroup.alpha.ToString("0.00") : "none") + " timeScale=" + Time.timeScale);
                    Shot("run_completed");
                    Debug.Log(DebugAutopilot.LogPrefix + " run completed");
                    CaptureCampaignRun("won");

                    if (DebugAutopilot.IsCampaign)
                    {
                        Finish();
                        return;
                    }

                    // Agents item 14 (2026-12-05): Confirm moves past the first win's ending; the credits
                    // roll; then the summary is photographed (TickWonSummary).
                    _completedShotTaken = true;
                    _completedShotAt = _completedTimer;
                    return;
                default:
                    // Guests follow P1 between waves too: undriven, they stood where the Reward found them
                    // and the COOP lines read as "P3 never moved" (OPEN_TOPICS 2026-11-30).
                    if (_waveManager.State == WaveState.Intermission)
                    {
                        DriveCoopGuests();
                    }

                    // A press the fight's end cut off would otherwise stay held into the build phase.
                    PressSwapSteps(false);
                    DriveNonCombat();
                    return;
            }
        }

        private int _bossSkipStage = -1;
        private int _loggedBossPhase = -1;
        private int _bossStage = -1;
        private int _bossPhaseCount;
        private float _bossStartTime;
        private readonly StringBuilder _bossSequence = new StringBuilder(32);

        private int _introShotStage = -1;
        private int _introShots;

        private bool _loseApplied;
        private int _relicShotStage = -1;
        private int _endlessLoggedRound;

        // ---- Co-op (`coopN`, MULTIPLAYER build step 1) ---------------------------------------------
        private static readonly System.Collections.Generic.List<UnityEngine.InputSystem.Gamepad> _coopPads = new System.Collections.Generic.List<UnityEngine.InputSystem.Gamepad>();
        private readonly System.Collections.Generic.Dictionary<string, float> _coopDamage = new System.Collections.Generic.Dictionary<string, float>();
        private bool _coopSetUp;

        private void SetUpCoop()
        {
            var players = SessionState.GetInt(DebugAutopilot.CoopSessionKey, 0);

            // The autopilot plays Profile 2 only: its guests never take a profile of their own.
            Heartforge.Gameplay.Coop.CoopSession.GuestProfilesBlocked = true;

            if (_coopSetUp || players < 2)
            {
                return;
            }

            _coopSetUp = true;
            RemoveCoopPads();
            var meta = FindFirstObjectByType<Heartforge.MetaProgression.MetaProgressionService>();
            var definition = meta != null ? meta.DefinitionData : null;
            var firstClass = meta != null ? meta.SaveData.SelectedCharacterId : "vanguard";
            var seats = new System.Collections.Generic.List<Heartforge.Gameplay.Coop.CoopSession.Seat>
            {
                new Heartforge.Gameplay.Coop.CoopSession.Seat(0, new UnityEngine.InputSystem.InputDevice[] { UnityEngine.InputSystem.Keyboard.current, UnityEngine.InputSystem.Mouse.current }, firstClass),
            };

            for (var index = 1; index < players; index++)
            {
                var pad = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>("CoopPad_P" + (index + 1));
                _coopPads.Add(pad);
                var classId = definition != null && definition.Characters != null && definition.Characters.Length > index && definition.Characters[index] != null
                    ? definition.Characters[index].CharacterId
                    : firstClass;
                seats.Add(new Heartforge.Gameplay.Coop.CoopSession.Seat(index, new UnityEngine.InputSystem.InputDevice[] { pad }, classId));
            }

            Heartforge.Gameplay.Coop.CoopSession.Begin(seats);
            Debug.Log(DebugAutopilot.LogPrefix + " COOP set up: " + players + " players, guests on virtual pads");
        }

        // `coopmenuN`: P1 and every guest on a virtual pad; each step presses a button for one tick
        // and lets go on the next, the way a real press reaches wasPressedThisFrame.
        private int _coopMenuStep = -1;
        private float _coopMenuTimer;
        private UnityEngine.InputSystem.Gamepad _coopMenuHeld;

        private int _onlineStep = -1;
        private float _onlineTimer;
        private float _onlineWait;
        private float _nextOnlineLog;
        private UnityEngine.InputSystem.Gamepad _onlinePad;

        private bool TickOnlineMenu()
        {
            if (!SessionState.GetBool(DebugAutopilot.OnlineSessionKey, false))
            {
                return false;
            }

            if (_onlineStep >= 3)
            {
                return false;
            }

            var route = _menuRoute != null ? _menuRoute : _menuRoute = FindFirstObjectByType<Heartforge.UI.MainMenu.MainMenuRouteTargetController>();
            _onlineTimer += Time.unscaledDeltaTime;

            if (_onlinePad != null)
            {
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(_onlinePad, new UnityEngine.InputSystem.LowLevel.GamepadState());
            }

            if (_onlineStep < 0)
            {
                _onlinePad = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>("OnlinePad_P1");
                _onlinePad.MakeCurrent();
                _inputReader?.DebugSetUsingGamepad(true);
                route?.DebugOpenCoopLobby();
                _onlineStep = 0;
                _onlineTimer = 0f;
                Debug.Log(DebugAutopilot.LogPrefix + " ONLINE lobby opened: " + Heartforge.UI.MainMenu.CoopLobby.IsOpen);
                return true;
            }

            if (_onlineTimer < 0.5f)
            {
                return true;
            }

            _onlineTimer = 0f;

            switch (_onlineStep)
            {
                case 0:
                    // "online endless": the right shoulder turns the lobby to Endless before hosting.
                    if (SessionState.GetBool(DebugAutopilot.EndlessTestSessionKey, false) && !_onlineEndlessSet)
                    {
                        _onlineEndlessSet = true;
                        Press(_onlinePad, UnityEngine.InputSystem.LowLevel.GamepadButton.RightShoulder);
                        Debug.Log(DebugAutopilot.LogPrefix + " ONLINE lobby set to Endless");
                        break;
                    }

                    Press(_onlinePad, UnityEngine.InputSystem.LowLevel.GamepadButton.West);
                    _onlineStep = 1;
                    _onlineWait = 0f;
                    Debug.Log(DebugAutopilot.LogPrefix + " ONLINE host requested");
                    break;
                case 1:
                    _onlineWait += 0.5f;
                    var avatars = Heartforge.Gameplay.Coop.Online.NetAvatar.All;
                    var clientReady = avatars.Count >= SessionState.GetInt(DebugAutopilot.OnlinePlayersSessionKey, 2) && avatars.TrueForAll(avatar => avatar.IsOwner || avatar.IsReady);

                    if (clientReady || _onlineWait > 120f)
                    {
                        Debug.Log(DebugAutopilot.LogPrefix + " ONLINE " + (clientReady ? "client ready" : "no client after 120 s") + " - " + Heartforge.Gameplay.Coop.Online.NetSession.Describe());
                        Press(_onlinePad, UnityEngine.InputSystem.LowLevel.GamepadButton.South);
                        _onlineStep = 2;
                    }

                    break;
                case 2:
                    // The lobby launches 1.2 s after everyone is ready; the run then plays as usual.
                    if (!Heartforge.UI.MainMenu.CoopLobby.IsOpen)
                    {
                        _onlineStep = 3;
                        UnityEngine.InputSystem.InputSystem.RemoveDevice(_onlinePad);
                        _onlinePad = null;
                        Debug.Log(DebugAutopilot.LogPrefix + " ONLINE lobby started the run");
                        Advance(Step.WaitForCombat);
                    }

                    break;
            }

            return true;
        }

        private static void Press(UnityEngine.InputSystem.Gamepad pad, UnityEngine.InputSystem.LowLevel.GamepadButton button)
        {
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad, new UnityEngine.InputSystem.LowLevel.GamepadState().WithButton(button));
        }

        // In the run: what the session sees, every five seconds.
        private void TickOnlineLog()
        {
            if (!Heartforge.Gameplay.Coop.Online.NetSession.IsRunning || Time.unscaledTime < _nextOnlineLog)
            {
                return;
            }

            _nextOnlineLog = Time.unscaledTime + 5f;
            var remote = string.Empty;

            foreach (var avatar in Heartforge.Gameplay.Coop.Online.NetAvatar.All)
            {
                if (!avatar.IsOwner)
                {
                    remote += " " + avatar.DisplayNameOrSeat() + (avatar.InRun ? " in run at " + avatar.Position.ToString("0.0") + " hp=" + avatar.Health.ToString("0.00") : " in menu");
                }
            }

            Debug.Log(DebugAutopilot.LogPrefix + " ONLINE " + Heartforge.Gameplay.Coop.Online.NetSession.Describe()
                + " proxies=" + FindObjectsByType<Heartforge.Gameplay.Coop.Online.NetEnemy>(FindObjectsSortMode.None).Length
                + " enemies=" + FindObjectsByType<Heartforge.Gameplay.Enemies.EnemyRuntimeController>(FindObjectsSortMode.None).Length
                + " state=" + (_waveManager != null ? _waveManager.State.ToString() : "?") + remote
                + " " + Heartforge.Gameplay.Coop.Online.NetShots.Describe() + " " + Heartforge.Gameplay.Coop.Online.NetSession.DescribeArena());
        }

        private bool _onlineEndlessSet;

        private bool TickCoopMenu()
        {
            var players = SessionState.GetInt(DebugAutopilot.CoopMenuSessionKey, 0);

            // The autopilot plays Profile 2 only: its guests never take a profile of their own.
            Heartforge.Gameplay.Coop.CoopSession.GuestProfilesBlocked = true;

            if (players < 2)
            {
                return false;
            }

            var route = _menuRoute != null ? _menuRoute : _menuRoute = FindFirstObjectByType<Heartforge.UI.MainMenu.MainMenuRouteTargetController>();

            if (_coopMenuStep < 0)
            {
                RemoveCoopPads();

                for (var index = 0; index < players; index++)
                {
                    _coopPads.Add(UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>("CoopPad_P" + (index + 1)));
                }

                _coopPads[0].MakeCurrent();
                _inputReader?.DebugSetUsingGamepad(true);
                route?.DebugOpenCoopLobby();
                _coopMenuStep = 0;
                _coopMenuTimer = 0f;
                Debug.Log(DebugAutopilot.LogPrefix + " COOP lobby opened: " + Heartforge.UI.MainMenu.CoopLobby.IsOpen);
                return true;
            }

            _coopMenuTimer += Time.unscaledDeltaTime;

            if (_coopMenuTimer < 0.35f)
            {
                return true;
            }

            _coopMenuTimer = 0f;

            if (_coopMenuHeld != null)
            {
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(_coopMenuHeld, new UnityEngine.InputSystem.LowLevel.GamepadState());
                _coopMenuHeld = null;
                return true;
            }

            var lobby = route != null ? route.GetComponent<Heartforge.UI.MainMenu.CoopLobby>() : null;
            var script = new System.Collections.Generic.List<(int Pad, UnityEngine.InputSystem.LowLevel.GamepadButton Button, string Shot)>
            {
                (-1, default, "coop_lobby_open"),
            };

            for (var index = 1; index < players; index++)
            {
                script.Add((index, UnityEngine.InputSystem.LowLevel.GamepadButton.South, null));
            }

            // The lobby moves a class marker with Left/Right since playtest 0.2.0 (mockup A).
            script.Add((players - 1, UnityEngine.InputSystem.LowLevel.GamepadButton.DpadRight, null));
            script.Add((-1, default, "coop_lobby_joined"));

            for (var index = 0; index < players; index++)
            {
                script.Add((index, UnityEngine.InputSystem.LowLevel.GamepadButton.Start, null));
            }

            script.Add((-1, default, "coop_lobby_ready"));

            if (_coopMenuStep < script.Count)
            {
                var step = script[_coopMenuStep++];

                if (step.Pad < 0)
                {
                    Shot(step.Shot);
                    Debug.Log(DebugAutopilot.LogPrefix + " COOP lobby " + step.Shot + ": " + Heartforge.UI.MainMenu.CoopLobby.DebugDescribe(lobby));
                }
                else
                {
                    _coopMenuHeld = _coopPads[step.Pad];
                    UnityEngine.InputSystem.InputSystem.QueueStateEvent(_coopMenuHeld, new UnityEngine.InputSystem.LowLevel.GamepadState().WithButton(step.Button));
                }

                return true;
            }

            // The lobby starts the run itself once everyone is ready.
            if (!Heartforge.UI.MainMenu.CoopLobby.IsOpen)
            {
                Debug.Log(DebugAutopilot.LogPrefix + " COOP lobby started the run with " + Heartforge.Gameplay.Coop.CoopSession.PlayerCount + " players");
                Advance(Step.WaitForCombat);
            }

            return true;
        }

        private static void RemoveCoopPads()
        {
            foreach (var pad in _coopPads)
            {
                if (pad != null && pad.added)
                {
                    UnityEngine.InputSystem.InputSystem.RemoveDevice(pad);
                }
            }

            _coopPads.Clear();
        }

        // Each guest holds a place beside P1 and shoots the enemy nearest to itself.
        // shortcut: it walks straight at its spot, so a guest with the landmark between it and P1 leans on
        // it until the spot comes round (a `COOP STUCK` line); steer along the lane nodes if that ever holds a whole wave.
        private void DriveCoopGuests()
        {
            var director = Heartforge.Gameplay.Coop.CoopDirector.Instance;

            if (director == null || _playerTransform == null)
            {
                return;
            }

            foreach (var guest in director.Guests)
            {
                var reader = guest != null && guest.Seat != null ? guest.Seat.Reader : null;

                if (reader == null)
                {
                    continue;
                }

                var position = (Vector2)guest.transform.position;
                var angle = Mathf.PI * 0.5f + guest.Seat.Index * Mathf.PI * 2f / 3f + Time.time * 0.3f;
                var spot = (Vector2)_playerTransform.position + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 2f;

                // No early stand-up any more (2026-11-29): a downed teammate waits for the wave's end.
                var toSpot = spot - position;
                reader.DebugSetUsingGamepad(true);
                reader.DebugSetMove(toSpot.sqrMagnitude > 0.09f ? toSpot.normalized : Vector2.zero);
                var target = FindNearestEnemy(position);
                var aim = target != null ? (Vector2)target.position - position : Vector2.zero;
                reader.DebugSetAim(aim.sqrMagnitude > 0.0001f ? aim.normalized : Vector2.right);
                reader.DebugSetPrimaryFireHeld(target != null);
                LogGuestStuck(guest, reader, position, spot);
            }
        }

        // Once a stage: a notice fired while the tower upgrade card shows must wait until it closes
        // (OPEN_TOPICS 2026-11-30, the strip covered the card's Range and Shots rows). `NOTICE` lines
        // give the strip's alpha with the card up (expect 0) and after it closes (expect > 0).
        private int _noticeProbeStage;
        private float _noticeProbeTimer = -1f;
        private float _noticeCardUpFor;
        private float _noticeClosedFor;
        private bool _noticeShotTaken;

        private void TickUpgradeNoticeProbe()
        {
            var cardUp = TowerUpgradePanel.AnyShowing;
            var delta = Time.unscaledDeltaTime;

            if (_noticeProbeTimer < 0f)
            {
                // The card flicks up for a frame or two as the player walks past a tower; wait for one it stands at.
                _noticeCardUpFor = cardUp ? _noticeCardUpFor + delta : 0f;

                if (_noticeCardUpFor >= 0.5f && _noticeProbeStage != _waveManager.StageIndex)
                {
                    _noticeProbeStage = _waveManager.StageIndex;
                    _noticeProbeTimer = 0f;
                    _noticeClosedFor = 0f;
                    _noticeShotTaken = false;
                    Heartforge.UI.NotificationPresenter.Show("Autopilot notice probe");
                }

                return;
            }

            _noticeProbeTimer += delta;
            var panel = GameObject.Find("NotificationPanel");
            var group = panel != null ? panel.GetComponent<CanvasGroup>() : null;
            var alpha = group != null ? group.alpha.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) : "?";

            if (!_noticeShotTaken && _noticeProbeTimer >= 0.3f)
            {
                _noticeShotTaken = true;
                Debug.Log(DebugAutopilot.LogPrefix + " NOTICE with the upgrade card up=" + cardUp + " stripAlpha=" + alpha);
                Shot("stage" + _waveManager.StageIndex + "_upgrade_notice");
                return;
            }

            // The strip fades in over a few frames; read it a moment after the card went.
            _noticeClosedFor = _noticeShotTaken && !cardUp ? _noticeClosedFor + delta : 0f;

            if (_noticeClosedFor >= 0.4f || _noticeProbeTimer > 60f)
            {
                Debug.Log(DebugAutopilot.LogPrefix + (_noticeClosedFor >= 0.4f ? " NOTICE after the upgrade card closed stripAlpha=" + alpha : " NOTICE probe: the card stayed up 60 s"));
                _noticeProbeTimer = -1f;
            }
        }

        // A guest that should walk but has not moved for 3 s: one `COOP STUCK` line with what its
        // body is being told and what it does (OPEN_TOPICS 2026-11-30: P3 stood still a whole run).
        private readonly System.Collections.Generic.Dictionary<PlayerCombatController, (Vector2 at, float since, bool logged)> _guestStill
            = new System.Collections.Generic.Dictionary<PlayerCombatController, (Vector2, float, bool)>();

        private void LogGuestStuck(PlayerCombatController guest, HeartforgeInputReader reader, Vector2 position, Vector2 spot)
        {
            // The boss's arrival scene locks every player's input (InputHold.GameplayLocked); not a stuck guest.
            if (!_guestStill.TryGetValue(guest, out var still) || (position - still.at).sqrMagnitude > 0.01f || (spot - position).sqrMagnitude < 1f
                || InputHold.GameplayLocked)
            {
                _guestStill[guest] = (position, Time.time, false);
                return;
            }

            if (still.logged || Time.time - still.since < 3f)
            {
                return;
            }

            _guestStill[guest] = (still.at, still.since, true);
            var body = guest.GetComponent<Rigidbody2D>();
            var controller = guest.GetComponent<Heartforge.Gameplay.Player.PlayerController>();
            var invariant = System.Globalization.CultureInfo.InvariantCulture;
            Debug.Log(DebugAutopilot.LogPrefix + " COOP STUCK " + guest.Seat.Label + " at(" + position.x.ToString("0.0", invariant) + ',' + position.y.ToString("0.0", invariant)
                + ") spot(" + spot.x.ToString("0.0", invariant) + ',' + spot.y.ToString("0.0", invariant) + ") move=" + reader.Move.ToString("0.00")
                + " vel=" + (body != null ? body.linearVelocity.ToString("0.00") + " " + body.bodyType + " " + body.constraints + " sim=" + body.simulated : "none")
                + " speedx=" + guest.MovementSpeedMultiplier.ToString("0.00", invariant) + " alive=" + guest.IsAlive
                + " controller=" + (controller != null ? controller.enabled + "/" + controller.isActiveAndEnabled : "none")
                + " openFloor=" + Heartforge.Gameplay.Shared.ArenaLayoutRuntime.IsOpenFloor(position, 0f)
                + " overlaps=" + Physics2D.OverlapCircleAll(position, 0.3f).Length);
        }

        private void LogCoop(WaveState state)
        {
            if (!Heartforge.Gameplay.Coop.CoopSession.IsActive)
            {
                return;
            }

            var builder = new System.Text.StringBuilder(DebugAutopilot.LogPrefix + " COOP " + state
                + " arena x" + Heartforge.Gameplay.Coop.CoopRules.ArenaScale.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                + " enemies x" + Heartforge.Gameplay.Coop.CoopRules.CountMultiplier.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                + " standUps=" + Heartforge.Gameplay.Coop.CoopDirector.DebugRevivesAtWave);
            var invariant = System.Globalization.CultureInfo.InvariantCulture;

            foreach (var player in Heartforge.Gameplay.Coop.CoopPlayers.All)
            {
                if (player == null)
                {
                    continue;
                }

                _coopDamage.TryGetValue(player.name, out var taken);
                var label = player.Seat != null ? player.Seat.Label : "P1";
                builder.Append("  ").Append(label).Append(" hp=").Append(player.CurrentHealthNormalized.ToString("0.00", invariant))
                    .Append(" at(").Append(player.transform.position.x.ToString("0.0", invariant)).Append(',').Append(player.transform.position.y.ToString("0.0", invariant))
                    .Append(") taken=").Append(taken.ToString("0", invariant))
                    .Append(" weapon=").Append(player.Loadout != null && player.Loadout.GetSlot(0) != null && !player.Loadout.GetSlot(0).IsEmpty ? player.Loadout.GetSlot(0).Weapon.WeaponId : "-")
                    // Its low-health edge in its own colour (LowHealthVignette), as of the last frame.
                    .Append(" edge=").Append(Heartforge.UI.Gameplay.LowHealthVignette.DebugSeatShown[player.Seat != null ? player.Seat.Index : 0] ? "on" : "off");
            }

            Debug.Log(builder.ToString());

            if (state == WaveState.Combat || state == WaveState.BossCombat)
            {
                Shot("coop_" + state.ToString().ToLowerInvariant() + "_stage" + _waveManager.StageIndex + "_wave" + _waveManager.CurrentWaveNumber);
            }
        }

        // `grant`: what every team effect did so far this run (TeamCardDriver.Counts), one line per wave state.
        private static void LogTeamEffects(WaveState state)
        {
            if (!Heartforge.Gameplay.Coop.TeamPlay.Active)
            {
                return;
            }

            var builder = new System.Text.StringBuilder(DebugAutopilot.LogPrefix + " TEAM " + state + ":");

            foreach (var pair in Heartforge.Gameplay.Coop.TeamCardDriver.Counts)
            {
                builder.Append(' ').Append(pair.Key).Append('=').Append(pair.Value).Append(';');
            }

            Debug.Log(Heartforge.Gameplay.Coop.TeamCardDriver.Counts.Count > 0 ? builder.ToString() : builder.Append(" none").ToString());
        }

        private bool _grantApplied;

        private void ApplyGrantOnce()
        {
            var grant = SessionState.GetString(DebugAutopilot.GrantSessionKey, string.Empty);

            if (_grantApplied || grant.Length == 0 || _playerCombat == null)
            {
                return;
            }

            var director = Heartforge.Gameplay.Coop.CoopDirector.Instance;
            var holders = new System.Collections.Generic.List<PlayerCombatController>();

            if (Heartforge.Gameplay.Coop.CoopSession.IsActive)
            {
                if (director == null || director.Guests.Count < Heartforge.Gameplay.Coop.CoopSession.PlayerCount - 1)
                {
                    return;
                }

                holders.AddRange(director.Guests);

                // Last Light acts only for the living holder, and DownGuestsForLastLight leaves P1 standing.
                if (grant.Contains("Card_TeamLastLight"))
                {
                    holders.Add(_playerCombat);
                }
            }
            else
            {
                // Online P1, and since Slice 17 (0.3.0) a solo run too: "grant Card_HoardersEdge god 1".
                holders.Add(_playerCombat);
            }

            _grantApplied = true;

            foreach (var holder in holders)
            {
                foreach (var id in grant.Split(','))
                {
                    var card = UnityEditor.AssetDatabase.LoadAssetAtPath<CardData>("Assets/ScriptableObjects/Gameplay/Cards/" + id.Trim() + ".asset");
                    var held = card != null && holder != null && holder.Cards != null && holder.Cards.TryApplyCard(card);
                    Debug.Log(DebugAutopilot.LogPrefix + " GRANT " + (holder != null && holder.Seat != null ? holder.Seat.Label : "P1") + " " + id.Trim() + ": " + (held ? "held" : "not found or refused"));
                }
            }
        }

        // `grant`: a driven player holding Swap Step presses Interact for a moment every ten seconds of a fight
        // (the card's cooldown is eight); the swap itself still needs a teammate within reach.
        private const float SwapPressSeconds = 10f;

        private void PressSwapSteps(bool inFight = true)
        {
            var pressed = inFight && Time.time % SwapPressSeconds < 0.2f;

            if (HoldsSwapStep(_playerCombat) && _inputReader != null && ClassTestId != "engineer")
            {
                _inputReader.DebugSetInteractHeld(pressed);
            }

            var director = Heartforge.Gameplay.Coop.CoopDirector.Instance;

            for (var index = 0; director != null && index < director.Guests.Count; index++)
            {
                var guest = director.Guests[index];

                if (HoldsSwapStep(guest) && guest.Seat != null && guest.Seat.Reader != null)
                {
                    guest.Seat.Reader.DebugSetInteractHeld(pressed);
                }
            }
        }

        private static bool HoldsSwapStep(PlayerCombatController player) =>
            player != null && player.Cards != null && player.Cards.Total(Heartforge.Gameplay.Cards.CardEffectTarget.TeamSwapStep) > 0f;

        // `mortarfriend` (online): a Mortar walks to P1 and aims at the nearest player within 11 m, so P1 is kept
        // 2 m behind the friend, on the side away from the Mortar nearest to the friend.
        private int _mortarFriendStage = -1;

        private void TickMortarFriend()
        {
            if (!SessionState.GetBool(DebugAutopilot.MortarFriendSessionKey, false) || _playerCombat == null)
            {
                return;
            }

            var friend = Heartforge.Gameplay.Coop.Online.NetAvatar.All.Find(avatar => avatar != null && !avatar.IsOwner && avatar.InRun && avatar.IsAlive);

            if (friend == null)
            {
                return;
            }

            Vector2 friendAt = friend.transform.position;
            EnemyRuntimeController mortar = null;
            var best = float.MaxValue;

            foreach (var enemy in Object.FindObjectsByType<EnemyRuntimeController>(FindObjectsSortMode.None))
            {
                var distance = ((Vector2)enemy.transform.position - friendAt).sqrMagnitude;

                if (enemy.IsAlive && enemy.Data != null && enemy.Data.BehaviourData != null
                    && enemy.Data.BehaviourData.Role == EnemyRoleType.AreaControl && distance < best)
                {
                    best = distance;
                    mortar = enemy;
                }
            }

            if (mortar == null)
            {
                return;
            }

            var away = friendAt - (Vector2)mortar.transform.position;
            _playerCombat.Teleport(friendAt + (away.sqrMagnitude > 0.01f ? away.normalized : Vector2.down) * 2f);

            if (_mortarFriendStage != _waveManager.StageIndex)
            {
                _mortarFriendStage = _waveManager.StageIndex;
                Debug.Log(DebugAutopilot.LogPrefix + " MORTARFRIEND P1 behind the friend at " + friendAt + ", Mortar " + Mathf.Sqrt(best).ToString("0.0") + " m from it, stage " + _waveManager.StageIndex);
            }
        }

        // `grant Card_TeamLastLight` in local co-op: once a stage, 4 s into a fight, both guests go down at once, so
        // P1 (granted the card too) is the last one standing; the shot 0.6 s later catches the "Last Light!" notice.
        private int _guestsDownedStage = -1;
        private float _lastLightFightSeconds;
        private float _lastLightShotAt = -1f;

        private void DownGuestsForLastLight()
        {
            if (_lastLightShotAt > 0f && Time.time >= _lastLightShotAt)
            {
                _lastLightShotAt = -1f;
                Shot("coop_lastlight_stage" + _waveManager.StageIndex);
            }

            var director = Heartforge.Gameplay.Coop.CoopDirector.Instance;

            if (director == null || !Heartforge.Gameplay.Coop.CoopSession.IsActive || _guestsDownedStage == _waveManager.StageIndex
                || !SessionState.GetString(DebugAutopilot.GrantSessionKey, string.Empty).Contains("Card_TeamLastLight"))
            {
                return;
            }

            _lastLightFightSeconds += Time.deltaTime;

            if (_lastLightFightSeconds < 4f)
            {
                return;
            }

            _lastLightFightSeconds = 0f;
            _guestsDownedStage = _waveManager.StageIndex;

            foreach (var guest in director.Guests)
            {
                guest?.TakeSharedDamage(guest.MaxHealth * 10f);
            }

            _lastLightShotAt = Time.time + 0.6f;
            Debug.Log(DebugAutopilot.LogPrefix + " LAST LIGHT both guests put down, stage " + _waveManager.StageIndex + " wave " + _waveManager.CurrentWaveNumber
                + ", living " + Heartforge.Gameplay.Coop.CoopPlayers.LivingCount);
        }
        private int _heatLoggedStage;

        // `heatN`: one HEAT line a stage with every dial the level turns.
        private void TickHeatLog()
        {
            var level = Heartforge.Gameplay.Waves.HeatRules.ActiveLevel;

            if (level <= 0 || _waveManager.StageIndex == _heatLoggedStage
                || (_waveManager.State != WaveState.Combat && _waveManager.State != WaveState.BossCombat))
            {
                return;
            }

            _heatLoggedStage = _waveManager.StageIndex;
            var core = GameObject.Find(Heartforge.Gameplay.Combat.CombatHitReceiver.CoreAnchorObjectName)?.GetComponent<Heartforge.Gameplay.Combat.CombatHitReceiver>();
            var invariant = System.Globalization.CultureInfo.InvariantCulture;
            Debug.Log(DebugAutopilot.LogPrefix + " HEAT level=" + level + " stage=" + _waveManager.StageIndex
                + " core=" + (core != null ? core.CurrentHealthNormalized.ToString("0.00", invariant) : "?")
                + " enemyHealth x" + Heartforge.Gameplay.Waves.HeatRules.EnemyHealthMultiplier.ToString("0.00", invariant)
                + " enemyDamage x" + Heartforge.Gameplay.Waves.HeatRules.EnemyDamageMultiplier.ToString("0.00", invariant)
                + " prices x" + Heartforge.Gameplay.Waves.HeatRules.PriceMultiplier.ToString("0.00", invariant)
                + " bossHealth x" + Heartforge.Gameplay.Waves.HeatRules.BossHealthMultiplier.ToString("0.00", invariant)
                + " cards=" + Heartforge.Gameplay.Waves.HeatRules.CardChoices(3)
                + " extraBursts=" + Heartforge.Gameplay.Waves.HeatRules.ExtraBursts(_waveManager.StageIndex)
                + " healing x" + Heartforge.Gameplay.Waves.HeatRules.HealingMultiplier.ToString("0.00", invariant)
                + " xp x" + Heartforge.Gameplay.Waves.HeatRules.ExperienceMultiplier.ToString("0.00", invariant)
                + " bossStartPhase=" + Heartforge.Gameplay.Waves.HeatRules.BossStartPhase(_waveManager.StageIndex, 0));
            Shot("heat_stage" + _waveManager.StageIndex);
        }
        private int? _marketShotFrame;
        private int _roundShotFrame;
        private bool _endlessEnded;
        private int _endlessWaveKey;
        private const int EndlessStopRound = 3;

        // OPEN_TOPICS "Overclock" (2026-12-05): what the market's Overclock did to the top-level tower it went to.
        private void LogOverclock(TowerRuntimeController[] towers, int[] stepsBefore, float[] damageBefore)
        {
            var topLevel = 0;
            var bought = false;

            for (var index = 0; index < towers.Length; index++)
            {
                var tower = towers[index];

                if (tower == null || tower.Data == null || tower.CanUpgrade || tower.BuiltIndex < 0)
                {
                    continue;
                }

                topLevel++;
                var steps = EndlessMarket.OverclockSteps(tower.BuiltIndex, tower.Data.TowerId);

                if (steps == stepsBefore[index])
                {
                    continue;
                }

                bought = true;
                Debug.Log(DebugAutopilot.LogPrefix + " OVERCLOCK round=" + _waveManager.EndlessRound + " " + tower.Data.TowerId + " built=" + tower.BuiltIndex
                    + " lv=" + (tower.CurrentUpgradeLevel + 1) + " steps " + stepsBefore[index] + " -> " + steps
                    + " damage/shot " + damageBefore[index].ToString("0.00") + " -> " + tower.DamageAtLevel(tower.CurrentUpgradeLevel).ToString("0.00")
                    + " (x" + EndlessMarket.OverclockMultiplier(tower.BuiltIndex, tower.Data.TowerId).ToString("0.00") + ")");
            }

            if (!bought)
            {
                Debug.Log(DebugAutopilot.LogPrefix + " OVERCLOCK not bought: towers at top level=" + topLevel);
            }
        }

        // One ROUND line per round with what grew (EndlessRules), and the run ended on round 3.
        private void TickEndlessTest()
        {
            if (!_waveManager.IsEndless)
            {
                return;
            }

            // ENDLESS_SCRAP: the round market waits for a choice; photograph it, buy, go on.
            var market = Heartforge.UI.Gameplay.EndlessMarketPresenter.Instance;

            // Not in the frame of the round's own shot: ScreenCapture keeps the last capture of a frame.
            if (Heartforge.UI.Gameplay.EndlessMarketPresenter.IsOpen && market != null && !_marketShotFrame.HasValue
                && _endlessLoggedRound == _waveManager.EndlessRound && Time.frameCount > _roundShotFrame)
            {
                _marketShotFrame = Time.frameCount;
                Shot("endless_market_round" + _waveManager.EndlessRound);
            }
            else if (Heartforge.UI.Gameplay.EndlessMarketPresenter.IsOpen && market != null && Time.frameCount > _marketShotFrame + 1)
            {
                var wallet = FindFirstObjectByType<Heartforge.Gameplay.Resources.ResourceWalletService>();
                var before = wallet != null ? wallet.CurrentAmount : 0;
                var towers = FindObjectsByType<TowerRuntimeController>(FindObjectsSortMode.None);
                var stepsBefore = System.Array.ConvertAll(towers, tower => tower.Data != null ? EndlessMarket.OverclockSteps(tower.BuiltIndex, tower.Data.TowerId) : 0);
                var damageBefore = System.Array.ConvertAll(towers, tower => tower.DamageAtLevel(tower.CurrentUpgradeLevel));
                market.DebugBuyAndClose();
                Debug.Log(DebugAutopilot.LogPrefix + " MARKET round=" + _waveManager.EndlessRound + " scrap " + before + " -> " + (wallet != null ? wallet.CurrentAmount : 0)
                    + " fortify=" + Heartforge.Gameplay.Waves.EndlessMarket.FortifySteps);
                LogOverclock(towers, stepsBefore, damageBefore);
                _marketShotFrame = null;
            }

            if (_waveManager.EndlessRound != _endlessLoggedRound)
            {
                _endlessLoggedRound = _waveManager.EndlessRound;
                var round = _endlessLoggedRound;
                Debug.Log(DebugAutopilot.LogPrefix + " ROUND " + round + " stage=" + _waveManager.StageIndex
                    + " health x" + Heartforge.Gameplay.Waves.EndlessRules.HealthMultiplier(round).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                    + " damage x" + Heartforge.Gameplay.Waves.EndlessRules.DamageMultiplier(round).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                    + " extraBursts=" + Heartforge.Gameplay.Waves.EndlessRules.ExtraBursts(round)
                    + " active=" + Heartforge.Gameplay.Waves.EndlessRules.ActiveRound
                    + " bosses=" + _waveManager.EndlessBossesBeaten
                    + " xp=" + Heartforge.MetaProgression.MetaRewardLedger.RunExperience
                    + " t=" + _waveManager.RunElapsedActiveSeconds.ToString("0", System.Globalization.CultureInfo.InvariantCulture));
                Shot("endless_round" + round);
                _roundShotFrame = Time.frameCount;
            }

            // Agents item 13 (2026-12-05): what a played wave brings - its bursts and the enemy damage factor.
            var waveKey = _waveManager.EndlessRound * 100 + _waveManager.StageIndex * 10 + _waveManager.CurrentWaveNumber;

            if (_waveManager.State == WaveState.Combat && waveKey != _endlessWaveKey)
            {
                _endlessWaveKey = waveKey;
                Debug.Log(DebugAutopilot.LogPrefix + " ENDLESS WAVE round=" + _waveManager.EndlessRound + " stage=" + _waveManager.StageIndex
                    + " wave=" + _waveManager.CurrentWaveNumber + " bursts=" + _waveManager.BurstCount
                    + " (stage " + WaveManager.ResolveBurstCount(_waveManager.StageIndex, _waveManager.CurrentWaveNumber, _waveManager.TotalWaveCount)
                    + " + endless " + Heartforge.Gameplay.Waves.EndlessRules.CurrentExtraBursts + " + heat " + Heartforge.Gameplay.Waves.HeatRules.ExtraBursts(_waveManager.StageIndex) + ")"
                    + " enemyDamage x" + Heartforge.Gameplay.Waves.EndlessRules.CurrentDamageMultiplier.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                    + " enemies=" + _waveManager.WaveEnemyTotal);
            }

            // Round 3's first wave is played out (its extra burst), then the run ends.
            if (!_endlessEnded && SessionState.GetBool(DebugAutopilot.EndlessTestSessionKey, false)
                && _waveManager.EndlessRound >= EndlessStopRound
                && ((_waveManager.State == WaveState.Combat && _waveManager.CurrentWaveNumber >= 2) || _waveManager.State == WaveState.BossCombat))
            {
                var core = Heartforge.Gameplay.Combat.CoreController.Active;

                if (core != null && core.HitReceiver != null)
                {
                    _endlessEnded = true;
                    DebugGodMode.SetEnabled(false);
                    core.HitReceiver.ReceiveHit(null, new Heartforge.Gameplay.Combat.DamageContext(
                        Heartforge.Gameplay.Combat.DamageSourceType.Enemy, default, 99999f, core.transform.position, Vector2.down, null));
                    Debug.Log(DebugAutopilot.LogPrefix + " ENDLESS round " + EndlessStopRound + " reached - the Core takes an overwhelming hit to end the run");
                }
            }
        }

        private bool _resumeLeft;
        private int _newsBeforeQuit = -1;
        private string _rewardsBeforeQuit;

        private static string DescribeRewardTotals()
        {
            return "xp=" + Heartforge.MetaProgression.MetaRewardLedger.RunExperience + " alloy=" + Heartforge.MetaProgression.MetaRewardLedger.RunAlloy
                + " sp=" + Heartforge.MetaProgression.MetaRewardLedger.RunSkillPoints + " levels=" + Heartforge.MetaProgression.MetaRewardLedger.RunLevelsGained
                + " sources=" + Heartforge.MetaProgression.MetaRewardLedger.SourceRows().Count;
        }

        // `resume`: one probe entry is noted, the run is left the way the game leaves it, and the main
        // menu's Continue row resumes it; the first frame back compares the news count.
        private bool TickResumeTest()
        {
            if (!SessionState.GetBool(DebugAutopilot.ResumeTestSessionKey, false))
            {
                return false;
            }

            if (_resumeLeft)
            {
                var after = Heartforge.MetaProgression.RunNews.Collect(null, null, null).Count;
                Debug.Log(DebugAutopilot.LogPrefix + " NEWS after resume: " + after + " (before quit " + _newsBeforeQuit + ", "
                    + (after == _newsBeforeQuit ? "kept" : "LOST") + ") stage=" + _waveManager.StageIndex + " wave=" + _waveManager.CurrentWaveNumber);
                var rewardsAfter = DescribeRewardTotals();
                Debug.Log(DebugAutopilot.LogPrefix + " REWARDS after resume: " + rewardsAfter + " (before quit " + _rewardsBeforeQuit + ", "
                    + (rewardsAfter == _rewardsBeforeQuit ? "kept" : "LOST") + ")");
                Finish();
                return true;
            }

            if (_waveManager.StageIndex != 1 || _waveManager.CurrentWaveNumber < 2 || _waveManager.State != WaveState.Combat)
            {
                return false;
            }

            Heartforge.MetaProgression.RunNews.NoteWeaponDiscovered("Autopilot resume probe");
            _newsBeforeQuit = Heartforge.MetaProgression.RunNews.Collect(null, null, null).Count;
            Debug.Log(DebugAutopilot.LogPrefix + " NEWS before quit: " + _newsBeforeQuit + " wave=" + _waveManager.CurrentWaveNumber);
            _rewardsBeforeQuit = DescribeRewardTotals();
            Debug.Log(DebugAutopilot.LogPrefix + " REWARDS before quit: " + _rewardsBeforeQuit);
            _resumeLeft = true;
            WaveStatePresenter.LeaveRunToMainMenu();
            Advance(Step.WaitForMainMenu);
            return true;
        }

        private void TickBossTest()
        {
            var state = _waveManager.State;
            TickBossIntroShots();
            TickRelicShot();
            TickRelicChoice();

            if (!_loseApplied && SessionState.GetBool(DebugAutopilot.LoseTestSessionKey, false) && state == WaveState.Combat && _waveManager.CurrentWaveNumber >= 2)
            {
                var core = Heartforge.Gameplay.Combat.CoreController.Active;

                if (core != null && core.HitReceiver != null)
                {
                    _loseApplied = true;

                    // `hints lose`: Profile 2 has unlocked nearly everything, so the run-end "New this
                    // run" row (Q22) gets nine in-memory samples to show its chips and "+N more".
                    if (SessionState.GetBool(Heartforge.UI.ScreenHints.DebugHintsSessionKey, false))
                    {
                        for (var sample = 1; sample <= 9; sample++)
                        {
                            Heartforge.MetaProgression.RunNews.NoteWeaponDiscovered("Autopilot sample " + sample);
                        }

                        Debug.Log(DebugAutopilot.LogPrefix + " NEWS nine sample entries for the run-end row");
                    }

                    core.HitReceiver.ReceiveHit(null, new Heartforge.Gameplay.Combat.DamageContext(
                        Heartforge.Gameplay.Combat.DamageSourceType.Enemy, default, 99999f, core.transform.position, Vector2.down, null));
                    Debug.Log(DebugAutopilot.LogPrefix + " LOSE dealt the Core an overwhelming hit at wave " + _waveManager.CurrentWaveNumber);
                }
            }

            if (SessionState.GetBool(DebugAutopilot.BossTestSessionKey, false)
                && state == WaveState.Combat
                && _bossSkipStage != _waveManager.StageIndex
                && _waveManager.DebugSkipToBoss())
            {
                _bossSkipStage = _waveManager.StageIndex;
                Debug.Log(DebugAutopilot.LogPrefix + " BOSS skip: stage " + _waveManager.StageIndex + " straight to its boss");
                return;
            }

            // Logged for every run, not only bossN: a phase change is as short-lived as a Reward
            // state and just as easy to miss between samples.
            var boss = _waveManager.DebugBoss;
            var inFight = state == WaveState.BossCombat && boss != null && boss.isActiveAndEnabled;
            var phase = inFight ? boss.CurrentPhaseIndex : -1;

            if (phase == _loggedBossPhase)
            {
                return;
            }

            if (phase >= 0)
            {
                if (_loggedBossPhase < 0)
                {
                    _bossStage = _waveManager.StageIndex;
                    _bossPhaseCount = boss.PhaseCount;
                    _bossStartTime = Time.time;
                    _bossSequence.Length = 0;
                }

                _bossSequence.Append(_bossSequence.Length > 0 ? ">" : string.Empty).Append(phase);
                Debug.Log(DebugAutopilot.LogPrefix + " BOSS PHASE stage=" + _waveManager.StageIndex + " phase=" + phase
                    + " '" + boss.CurrentPhaseLabel + "' hp=" + boss.CurrentHealthNormalized.ToString("0.00")
                    + " t=" + (Time.time - _bossStartTime).ToString("0.0") + "s");
            }
            else if (_loggedBossPhase >= 0)
            {
                var reached = _bossSequence.ToString().Split('>').Length;
                var defeated = state != WaveState.Failed;
                _campaignBossTimes.Append(_campaignBossTimes.Length > 0 ? " " : string.Empty)
                    .Append('S').Append(_bossStage).Append('=').Append((Time.time - _bossStartTime).ToString("0")).Append("s").Append(defeated ? string.Empty : "(lost)");
                Debug.Log(DebugAutopilot.LogPrefix + " BOSS END stage=" + _bossStage + " phases=" + _bossSequence
                    + " reached " + reached + "/" + _bossPhaseCount + " outcome=" + state + " enraged=" + (_enrageStage == _bossStage)
                    + " in " + (Time.time - _bossStartTime).ToString("0.0") + "s"
                    + (defeated && reached < _bossPhaseCount ? "  <-- UNEXPECTED: defeated before its last phase" : string.Empty));
            }

            _loggedBossPhase = phase;
        }

        // The relic as a card face (OTHER_MENUS P3-1), once per stage, when it has faded fully in.
        private void TickRelicShot()
        {
            if (_relicShotStage == _waveManager.StageIndex)
            {
                return;
            }

            var slot = GameObject.Find("RelicCardSlot");
            var group = slot != null ? slot.GetComponentInParent<CanvasGroup>() : null;

            if (slot != null && slot.activeInHierarchy && group != null && group.alpha > 0.95f)
            {
                _relicShotStage = _waveManager.StageIndex;
                Shot("stage" + _waveManager.StageIndex + "_relic");
            }
        }

        // RELIC_CHOICE (2026-12-05): every run takes the first of the boss's relics, or it stalls after the
        // first boss. The shot waits for the cards' reveal (~0.75 s); the pick waits two frames after the
        // shot, since a capture lands at the end of its frame.
        private int? _relicChoiceShotFrame;

        private void TickRelicChoice()
        {
            var choice = Heartforge.Gameplay.Relics.RelicChoicePresenter.Instance;

            if (!Heartforge.Gameplay.Relics.RelicChoicePresenter.IsOpen || choice == null)
            {
                _relicChoiceShotFrame = null;
                return;
            }

            if (!_relicChoiceShotFrame.HasValue)
            {
                if (Time.unscaledTime - choice.OpenedAt >= 1f)
                {
                    _relicChoiceShotFrame = Time.frameCount;
                    Shot("relic_choice_stage" + _waveManager.StageIndex);
                }

                return;
            }

            if (Time.frameCount <= _relicChoiceShotFrame.Value + 1)
            {
                return;
            }

            var offered = choice.DescribeOffer();
            var picked = choice.Take(0);
            Debug.Log(DebugAutopilot.LogPrefix + " RELIC CHOICE offered=[" + offered + "] picked=" + (picked != null ? picked.RelicId : "none") + " stage=" + _waveManager.StageIndex);
            _relicChoiceShotFrame = null;
        }

        // The boss's arrival scene: the title card over the boss, the landing, the camera back.
        private void TickBossIntroShots()
        {
            var intro = _waveManager.GetComponent<Heartforge.Gameplay.Bosses.BossIntroDirector>();

            if (intro == null || !intro.IsPlaying)
            {
                return;
            }

            if (_introShotStage != _waveManager.StageIndex)
            {
                _introShotStage = _waveManager.StageIndex;
                _introShots = 0;
            }

            if (_introShots == 0 && intro.Elapsed >= 2.4f)
            {
                _introShots = 1;
                Shot("stage" + _waveManager.StageIndex + "_boss_intro");
            }
            else if (_introShots == 1 && intro.Elapsed >= 3.55f)
            {
                _introShots = 2;
                Shot("stage" + _waveManager.StageIndex + "_boss_landing");
            }
            else if (_introShots == 2 && intro.Elapsed >= 4.8f)
            {
                _introShots = 3;
                Shot("stage" + _waveManager.StageIndex + "_boss_return");
            }
        }

        // The shop is open for a fraction of a run, so a two-second sample can miss it entirely.
        // Latching the first sighting is what turns "I never saw the shop" into a fact either way.
        private void NoteShopVisibility()
        {
            if (_sawShopOpen || _shopService == null || !_shopService.IsOpen)
            {
                return;
            }

            _sawShopOpen = true;
            Debug.Log(DebugAutopilot.LogPrefix + " SHOP OPENED at wave " + _waveManager.CurrentWaveNumber
                + " with " + _shopService.CurrentOffers.Count + " offers, canvas=" + DescribePanel("ShopCanvas", "ShopScreen"));
        }

        // Periodic sampling misses anything shorter than the sample interval, and Reward and
        // Intermission are both routinely shorter than two seconds. Logging the transition itself
        // is the only way to prove which states a run actually passed through - without it, "the
        // shop never opened" and "the shop opened between two samples" look identical.
        private void NoteStateTransition()
        {
            var state = _waveManager.State;

            // Playtest 2026-11-17: a boss weapon with six full slots holds the stage for the swap.
            var holding = _waveManager.IsHoldingForLoadout;

            if (holding != _loggedLoadoutHold)
            {
                _loggedLoadoutHold = holding;
                Debug.Log(DebugAutopilot.LogPrefix + " LOADOUT HOLD " + (holding ? "start" : "end") + " stage=" + _waveManager.StageIndex
                    + " pending=" + (_playerCombat != null && _playerCombat.Loadout.HasPendingWeapon ? _playerCombat.Loadout.PendingWeapon.WeaponId : "-")
                    + " panelOpen=" + Heartforge.UI.Gameplay.WeaponLoadoutPanelPresenter.IsOpen);
            }

            if (state == _lastLoggedState)
            {
                return;
            }

            if (_lastLoggedState == WaveState.Reward && _playerCombat != null)
            {
                var cards = FindFirstObjectByType<Heartforge.Gameplay.Cards.CardService>();
                var picked = cards != null && cards.SelectedCards.Count > 0 ? cards.SelectedCards[cards.SelectedCards.Count - 1] : null;
                Debug.Log(DebugAutopilot.LogPrefix + " REWARD left: last card=" + (picked != null ? picked.CardId : "-")
                    + " pending=" + (_playerCombat.Loadout.HasPendingWeapon ? _playerCombat.Loadout.PendingWeapon.WeaponId : "-")
                    + " slots=" + DescribeSlots());
            }

            _lastLoggedState = state;
            LogFire("->" + state);
            LogCoop(state);
            LogTeamEffects(state);
            LogCardsWave(state.ToString());
            LogClassState(state.ToString());
            LogCoreWave(state.ToString());
            LogFactory(state.ToString());

            // Not with `node`: the reroll price follows the Scrap held, and the grant would fake a hoard.
            if (ClassTestId == "salvager" && state == WaveState.Intermission && !_hoardScrapGranted
                && !SessionState.GetBool(DebugAutopilot.ClassNodeSessionKey, false))
            {
                var wallet = FindFirstObjectByType<Heartforge.Gameplay.Resources.ResourceWalletService>();

                if (wallet != null)
                {
                    _hoardScrapGranted = true;
                    wallet.AddFlat(200);
                    Debug.Log(DebugAutopilot.LogPrefix + " CLASS granted 200 Scrap for the hoard probe, now " + wallet.CurrentAmount);
                }
            }
            ProbeBarricades(state);
            LogStuck(state);
            Debug.Log(DebugAutopilot.LogPrefix + " -> " + state
                + " wave=" + _waveManager.CurrentWaveNumber
                + " gates[shop=" + _waveManager.RequiresIntermissionShopAction
                + " tower=" + _waveManager.RequiresIntermissionTowerAction + "]"
                + " shopOpen=" + (_shopService != null && _shopService.IsOpen)
                + " shopOffers=" + (_shopService != null ? _shopService.CurrentOffers.Count : -1));
        }

        private bool _loggedLoadoutHold;
        private bool _barricadeProbed;

        // The barricade shot waits for the next wave's Combat (+10 s): at the intermission the pause and
        // weapon-menu probes covered it (2026-11-30), and in Combat the enemies walk around it.
        private const float BarricadeShotPending = -2f;
        private float _barricadeShotAt = -1f;

        // `layoutN` (TOWERS_AND_MAP, reworked 2026-11-22): at the first intermission, the gate plan,
        // each gate's lane before and after raising the first socket that may rise, and a second
        // raise that the stage's limit or a cut gate must refuse. The barricade stays for the next
        // wave, whose enemies walk around it. Through ArenaLayoutRuntime directly: the autopilot
        // cannot walk to a socket and press Interact.
        private void ProbeBarricades(WaveState state)
        {
            if (state == WaveState.Combat && _barricadeShotAt == BarricadeShotPending)
            {
                // 10 s, not 4: at 4 s no enemy had left its gate in any of five shots (2026-12-05).
                _barricadeShotAt = Time.unscaledTime + 10f;
            }

            if (_barricadeProbed || state != WaveState.Intermission || !Heartforge.Gameplay.Shared.ArenaLayoutRuntime.BarricadesAvailable
                || SessionState.GetInt(Heartforge.Gameplay.Shared.ArenaLayoutRuntime.DebugLayoutSessionKey, 0) <= 0)
            {
                return;
            }

            _barricadeProbed = true;
            var variant = Heartforge.Gameplay.Shared.ArenaLayoutRuntime.Variant;
            Debug.Log(DebugAutopilot.LogPrefix + " LAYOUT '" + variant.Name + "' next wave opens "
                + Heartforge.Gameplay.Shared.ArenaLayoutRuntime.DescribeGates(Heartforge.Gameplay.Shared.ArenaLayoutRuntime.OpenGates(_waveManager.CurrentWaveNumber + 1))
                + " lanes " + DescribeLanes());

            for (var socket = 0; socket < variant.SocketCount; socket++)
            {
                if (Heartforge.Gameplay.Shared.ArenaLayoutRuntime.CanRaise(socket) != Heartforge.Gameplay.Shared.ArenaLayoutRuntime.RaiseRefusal.None)
                {
                    continue;
                }

                Heartforge.Gameplay.Shared.ArenaLayoutRuntime.Raise(socket, true);
                Debug.Log(DebugAutopilot.LogPrefix + " BARRICADE raised socket " + socket + ", lanes now " + DescribeLanes());

                for (var other = 0; other < variant.SocketCount; other++)
                {
                    if (other != socket)
                    {
                        Debug.Log(DebugAutopilot.LogPrefix + " BARRICADE second raise on socket " + other + ": "
                            + Heartforge.Gameplay.Shared.ArenaLayoutRuntime.CanRaise(other));
                    }
                }

                _barricadeShotAt = BarricadeShotPending;
                return;
            }

            Debug.Log(DebugAutopilot.LogPrefix + " BARRICADE no socket may rise");
        }

        private static string DescribeLanes()
        {
            var variant = Heartforge.Gameplay.Shared.ArenaLayoutRuntime.Variant;
            var parts = new System.Collections.Generic.List<string>();

            for (var gate = 0; gate < variant.GateCount; gate++)
            {
                var path = Heartforge.Gameplay.Shared.ArenaLayoutRuntime.GatePath(gate);
                var length = 0f;
                var from = variant.GatePosition(gate);

                foreach (var point in path)
                {
                    length += Vector2.Distance(from, point);
                    from = point;
                }

                length += Vector2.Distance(from, variant.CorePosition);
                parts.Add(Heartforge.Gameplay.Shared.ArenaLayoutVariant.DirectionName(variant.GatePosition(gate)) + "=" + length.ToString("0.0"));
            }

            return string.Join(" ", parts);
        }

        private string DescribeSlots()
        {
            var builder = new System.Text.StringBuilder();

            for (var index = 0; index < Heartforge.Gameplay.Weapons.WeaponLoadoutRuntime.Capacity; index++)
            {
                var slot = _playerCombat.Loadout.GetSlot(index);
                builder.Append(index > 0 ? "," : string.Empty).Append(slot == null || slot.IsEmpty ? "-" : slot.Weapon.WeaponId);
            }

            return builder.ToString();
        }

        private void ResolveRuntimeReferences()
        {
            if (_playerTransform == null)
            {
                _playerCombat = Heartforge.Gameplay.Combat.PlayerCombatController.FindPrimary();
                _playerTransform = _playerCombat != null ? _playerCombat.transform : null;
                RebindInputReaderToPlayerScene();
            }

            if (_shopService == null)
            {
                _shopService = FindFirstObjectByType<ShopService>();
            }

            if (_rewardController == null)
            {
                _rewardController = FindFirstObjectByType<CardRewardController>();
            }

            if (_towerService == null)
            {
                _towerService = FindFirstObjectByType<TowerService>();
            }
        }

        // MainMenu.unity and SampleScene.unity each carry their own HeartforgeInputReader, and both
        // are loaded at once. FindFirstObjectByType can return either, so the menu's reader was
        // being driven while the gameplay systems listened to the scene's own - the player stood
        // still and never fired. Bind to the one in the same scene as the player.
        private void RebindInputReaderToPlayerScene()
        {
            if (_playerTransform == null)
            {
                return;
            }

            var readers = FindObjectsByType<HeartforgeInputReader>(FindObjectsSortMode.None);
            var playerScene = _playerTransform.gameObject.scene;

            for (var index = 0; index < readers.Length; index++)
            {
                // A co-op guest's reader lives in that scene too; P1's is the one to drive.
                if (readers[index] == null || readers[index].gameObject.scene != playerScene || readers[index].IsGuest)
                {
                    continue;
                }

                if (_inputReader != readers[index])
                {
                    Debug.Log(DebugAutopilot.LogPrefix + " rebound input reader to the one in " + playerScene.name);
                }

                _inputReader = readers[index];
                return;
            }
        }

        // `mortal`: the player and the Core are restored below 35 % (a restore, not a heal event),
        // and every restore is logged with the health it was taken at.
        // A Stage 5 echo slam is 6.4 of the player's 8 health, so the floor sits high enough that
        // no single hit from it is lethal; the Core loses health only slowly.
        private const float MortalFloor = 0.85f;
        private const float MortalCoreFloor = 0.5f;

        // Round 4 (2026-11-30): once per run, the first hit under the floor drops the player to 22 %
        // for 0.8 s instead, so `low_health_edge` shows LowHealthVignette (below 25 %), then the top-up.
        private const float LowHealthProbeShare = 0.22f;
        private float _lowHealthShotAt = -1f;
        private bool _lowHealthShotTaken;

        private void TickMortalTopUp()
        {
            if (!SessionState.GetBool(DebugAutopilot.MortalSessionKey, false) || _playerCombat == null)
            {
                return;
            }

            var playerHealth = _playerCombat.CurrentHealthNormalized;

            if (!_lowHealthShotTaken && playerHealth > 0f && playerHealth < MortalFloor)
            {
                if (_lowHealthShotAt < 0f)
                {
                    _playerCombat.SetHealthNormalized(LowHealthProbeShare);
                    _lowHealthShotAt = Time.unscaledTime + 0.8f;
                    Debug.Log(DebugAutopilot.LogPrefix + " MORTAL low-health probe: player set to " + LowHealthProbeShare.ToString("0.00"));
                    return;
                }

                // At the pulse's peak (LowHealthVignette beats at 1 Hz, brightest a quarter into each second).
                var beatPhase = Time.unscaledTime % 1f;

                if (Time.unscaledTime < _lowHealthShotAt || beatPhase < 0.2f || beatPhase > 0.3f)
                {
                    return;
                }

                _lowHealthShotTaken = true;
                Debug.Log(DebugAutopilot.LogPrefix + " MORTAL low-health edge shown for "
                    + Heartforge.UI.Gameplay.LowHealthVignette.DebugShownSeconds.ToString("0.00") + " s");
                Shot("low_health_edge");
                return;
            }

            if (playerHealth > 0f && playerHealth < MortalFloor && _playerCombat.TryRestoreHealthFraction(1f))
            {
                Debug.Log(DebugAutopilot.LogPrefix + " MORTAL topped the player up from " + playerHealth.ToString("0.00"));
            }

            var core = Heartforge.Gameplay.Combat.CoreController.Active;
            var coreHealth = core != null && core.HitReceiver != null ? core.HitReceiver.CurrentHealthNormalized : 1f;

            if (coreHealth > 0f && coreHealth < MortalCoreFloor)
            {
                core.HitReceiver.RestoreHealthNormalized(1f);
                Debug.Log(DebugAutopilot.LogPrefix + " MORTAL topped the Core up from " + coreHealth.ToString("0.00"));
            }
        }

        // Tower Surge: walk to a tower the boss shut down and press Interact next to it - the only
        // way the autopilot has to prove the restart. Logs whether it worked and how long it took.
        private TowerRuntimeController _restartTarget;
        private float _restartStartedAt;

        private bool TickTowerRestartProbe()
        {
            if (_waveManager.State != WaveState.BossCombat || _inputReader == null || _playerTransform == null)
            {
                return false;
            }

            if (_restartTarget != null && !_restartTarget.IsOffline)
            {
                Debug.Log(DebugAutopilot.LogPrefix + " TOWER RESTART not reached before the outage ended ("
                    + (Time.time - _restartStartedAt).ToString("0.0") + "s)");
                _restartTarget = null;
            }

            if (_restartTarget == null)
            {
                var towers = FindObjectsByType<TowerRuntimeController>(FindObjectsSortMode.None);

                for (var index = 0; index < towers.Length && _restartTarget == null; index++)
                {
                    if (towers[index] != null && towers[index].IsOffline)
                    {
                        _restartTarget = towers[index];
                        _restartStartedAt = Time.time;
                        Debug.Log(DebugAutopilot.LogPrefix + " TOWER OFFLINE at " + (Vector2)towers[index].transform.position + " - walking to it");
                    }
                }

                if (_restartTarget == null)
                {
                    return false;
                }
            }

            var offset = (Vector2)_restartTarget.transform.position - (Vector2)_playerTransform.position;

            if (offset.magnitude > 1.2f)
            {
                _inputReader.DebugSetMove(offset.normalized);
                return true;
            }

            _inputReader.DebugSetMove(Vector2.zero);
            _inputReader.DebugRaiseInteract();
            Debug.Log(DebugAutopilot.LogPrefix + " TOWER RESTART pressed Interact after " + (Time.time - _restartStartedAt).ToString("0.0")
                + "s -> offline=" + _restartTarget.IsOffline);
            Shot("stage" + _waveManager.StageIndex + "_tower_restart");
            _restartTarget = null;
            return true;
        }

        private void DriveCombat()
        {
            if (_inputReader == null || _playerTransform == null)
            {
                return;
            }

            var target = FindNearestEnemy();

            if (target == null)
            {
                // A pad run drives the pad only: writing the reader here while the trigger stays down left
                // fire off for good, since a held trigger never performs again (2026-12-06, padfire).
                if (UsePad)
                {
                    _padMove = Vector2.zero;
                    PushPadState();
                    return;
                }

                _inputReader.DebugSetMove(Vector2.zero);
                _inputReader.DebugSetPrimaryFireHeld(false);
                return;
            }

            var playerPosition = (Vector2)_playerTransform.position;
            var offset = (Vector2)target.position - playerPosition;
            var distance = offset.magnitude;
            var direction = distance > 0.01f ? offset / distance : Vector2.right;

            // PlayerAimResolver reads Aim as a screen position in mouse mode and as a stick
            // direction in gamepad mode. A driven test has no real mouse, so it must announce
            // itself as a gamepad or every shot is aimed at whatever screen corner the fed vector
            // maps to - which looks exactly like "projectiles do no damage".
            if (UsePad)
            {
                _padAim = direction;
                _padFire = true;
                PushPadState();
            }
            else
            {
                _inputReader.DebugSetUsingGamepad(true);
                _inputReader.DebugSetAim(direction);
                _inputReader.DebugSetPrimaryFireHeld(true);
            }

            // Kite rather than charge: hold a working distance, circle so chasers never line up a
            // straight run, and bias back toward the middle so it cannot be pinned against a wall.
            var radial = (distance - ResolvePreferredCombatDistance()) * 0.6f;
            var tangent = new Vector2(-direction.y, direction.x) * _strafeSign;
            var move = direction * Mathf.Clamp(radial, -1f, 1f) + tangent * 0.85f;

            var arena = FindFirstObjectByType<StageArenaArtPresenter>();

            if (arena != null)
            {
                // Away from the walls, but never away from a target that is itself against the
                // wall: a Relay Warden parked in a corner sat 4 units off, out of the Scorcher's
                // reach, and wedged the fifth run of the first campaign (2026-10-01).
                var halfExtents = arena.ArenaSize * 0.5f - new Vector2(1.5f, 1.5f);
                var targetPosition = (Vector2)target.position;
                var push = Vector2.zero;

                if (Mathf.Abs(playerPosition.x) > halfExtents.x && Mathf.Abs(targetPosition.x) < Mathf.Abs(playerPosition.x))
                {
                    push.x = -Mathf.Sign(playerPosition.x);
                }

                if (Mathf.Abs(playerPosition.y) > halfExtents.y && Mathf.Abs(targetPosition.y) < Mathf.Abs(playerPosition.y))
                {
                    push.y = -Mathf.Sign(playerPosition.y);
                }

                move += push * 2f;
            }

            // Wedged against geometry: reverse the orbit and push hard toward the middle instead of
            // grinding into the same wall for the rest of the run.
            if ((playerPosition - _lastPlayerPosition).sqrMagnitude < 0.0004f)
            {
                _playerStuckTimer += Time.deltaTime;

                if (_playerStuckTimer > 1.5f)
                {
                    _playerStuckTimer = 0f;
                    _strafeSign = -_strafeSign;
                    move = -playerPosition.normalized * 1.5f + tangent;
                }
            }
            else
            {
                _playerStuckTimer = 0f;
            }

            _lastPlayerPosition = playerPosition;
            _strafeFlipTimer += Time.deltaTime;

            if (_strafeFlipTimer > 2.5f)
            {
                _strafeFlipTimer = 0f;
                _strafeSign = -_strafeSign;
            }

            TickClassShot();
            TickCardsShots();
            TickEngineerOvercharge(playerPosition, ref move);
            var clampedMove = move.sqrMagnitude > 1f ? move.normalized : move;

            if (UsePad)
            {
                _padMove = clampedMove;
                PushPadState();
            }
            else
            {
                _inputReader.DebugSetMove(clampedMove);
            }
        }

        // Reward screen, shop and intermission all resolve on Confirm, but at a human pace rather
        // than machine-gunned: a confirm fired into a panel that opened this frame is swallowed,
        // and spamming it also made the shop impossible to observe.
        private void DriveNonCombat()
        {
            if (_inputReader == null)
            {
                return;
            }

            // A pad run keeps the trigger down through every menu, like a player who never lets go: it
            // proves fire comes back once the menu hands the Gameplay map back (PrimaryFire's initial
            // state check). Pressing it here would also step Build's NextTowerType (also RT).
            if (UsePad)
            {
                if (_padMove != Vector2.zero)
                {
                    _padMove = Vector2.zero;
                    PushPadState();
                }
            }
            else
            {
                _inputReader.DebugSetPrimaryFireHeld(false);
                _inputReader.DebugSetMove(Vector2.zero);
            }

            TickClassNodeProbe();

            if (TickIntermissionProbes() || TickShopNavigationProbe())
            {
                return;
            }

            // Hold Confirm while a screenshot of the open panel is pending, or it photographs
            // whatever replaced the panel.
            if (_confirmTimer < 1.25f || _rewardShotTimer >= 0f || _shopShotTimer >= 0f)
            {
                if (_rewardShotTimer >= 0f || _shopShotTimer >= 0f)
                {
                    _confirmTimer = 0f;
                }

                return;
            }

            _confirmTimer = 0f;

            // A shop with nothing affordable can only be left with Cancel (skip). Confirm on an
            // unaffordable offer is declined, so pressing only Confirm wedged every such shop.
            // An offer can also be affordable yet declined (a tower upgrade with no tower built),
            // so two Confirms that change nothing count as "nothing buyable" too.
            if (_shopService != null && _shopService.IsOpen)
            {
                var offerCount = _shopService.CurrentOffers.Count;
                _shopUnchangedConfirms = offerCount == _lastShopOfferCount ? _shopUnchangedConfirms + 1 : 0;
                _lastShopOfferCount = offerCount;
            }
            else
            {
                _shopUnchangedConfirms = 0;
                _lastShopOfferCount = -1;
            }

            if (_shopService != null && _shopService.IsOpen && (!CanAffordAnyShopOffer() || _shopUnchangedConfirms >= 2))
            {
                _inputReader.DebugRaiseCancel();
                Debug.Log(DebugAutopilot.LogPrefix + " SHOP skipped (nothing affordable)");
                return;
            }

            // Build a tower when the intermission is gating on one, otherwise Confirm alone can
            // never clear the gate and the run sits in Intermission until the time cap.
            if (_waveManager.State == WaveState.Intermission
                && _waveManager.RequiresIntermissionTowerAction
                && _towerService != null
                && (_shopService == null || !_shopService.IsOpen))
            {
                // Alternate Interact and Confirm: Interact satisfies the mandatory build gate, and
                // Confirm is what actually ends the intermission once the gate is clear.
                _inputReader.DebugRaiseInteract();
                _inputReader.DebugRaiseConfirm();
                return;
            }

            // Co-op cards (COOP_CARDS C1): the guests pick too, the first card each.
            var coopPicks = Heartforge.Gameplay.Coop.CoopRewardRows.DebugPickAll();

            if (coopPicks != null)
            {
                Debug.Log(DebugAutopilot.LogPrefix + " COOP CARD " + coopPicks);
            }

            _inputReader.DebugRaiseConfirm();
        }

        // Slice 17 P7: with Market Insider the shop shows four offers. Once per run, after the shop
        // shot, step right five times (a pad run flicks the virtual stick, so the real Navigate
        // binding moves it) and log the path: 0>1>2>3>0 proves the fourth slot is reachable and wraps.
        private bool _shopNavDone;
        private int _shopNavSteps;
        private float _shopNavTimer;
        private string _shopNavPath;
        private bool _shopNavSlot3Shot;

        private bool TickShopNavigationProbe()
        {
            if (_shopNavDone || _shopService == null || !_shopService.IsOpen || _shopService.CurrentOffers.Count < 4 || !_shopShotTaken || _shopShotTimer >= 0f)
            {
                return false;
            }

            _shopNavTimer += Time.unscaledDeltaTime;

            if (_shopNavTimer < 0.4f)
            {
                return true;
            }

            var selected = _shopService.SelectedIndex;

            // The shot is taken at the end of the frame, so the next step waits a frame: stepping in
            // the same frame photographed the wrapped-around selection.
            if (selected == 3 && !_shopNavSlot3Shot)
            {
                _shopNavSlot3Shot = true;
                Shot("stage" + _waveManager.StageIndex + "_shop_slot3");
                return true;
            }

            _shopNavTimer = 0f;
            _shopNavPath = _shopNavPath == null ? selected.ToString() : _shopNavPath + ">" + selected;

            if (_shopNavSteps == 5)
            {
                Debug.Log(DebugAutopilot.LogPrefix + " SHOP NAV pad=" + UsePad + " offers=" + _shopService.CurrentOffers.Count + " path=" + _shopNavPath);
                _shopNavDone = true;
                return false;
            }

            _shopNavSteps++;

            if (UsePad)
            {
                _padMove = Vector2.right;
                PushPadState();
            }
            else
            {
                _inputReader.DebugRaiseNavigate(Vector2.right);
            }

            return true;
        }

        private bool CanAffordAnyShopOffer()
        {
            var offers = _shopService.CurrentOffers;

            for (var index = 0; index < offers.Count; index++)
            {
                if (offers[index] != null && _shopService.CanAffordOffer(offers[index]))
                {
                    return true;
                }
            }

            return false;
        }

        // The reward and shop cards land one after another (CardFaceView.RevealDelay, up to
        // ~1.05 s for a Legendary in the third slot); the shot waits until all three are in.
        private const float CardRevealShotDelay = 1.1f;

        // Playtest 0.2.4: "a white square in the middle of the map". Once per run, in combat: every
        // visible picture without a sprite (Unity draws those white) and every sprite drawn at the
        // centre of the screen, with its path in the hierarchy.
        private bool _whiteProbed;
        private float _whiteProbeTimer;

        private void ProbeWhiteSquares()
        {
            if (_whiteProbed || _waveManager.State != WaveState.Combat || Camera.main == null)
            {
                return;
            }

            // Eight seconds into the fight: the square was not there on the first frame.
            _whiteProbeTimer += Time.unscaledDeltaTime;

            if (_whiteProbeTimer < 8f)
            {
                return;
            }

            _whiteProbed = true;
            var camera = Camera.main;
            var centre = (Vector2)camera.transform.position;

            foreach (var image in FindObjectsByType<UnityEngine.UI.Image>(FindObjectsSortMode.None))
            {
                if (image.isActiveAndEnabled && image.sprite == null && image.color.a > 0.5f && image.color.r > 0.85f && image.color.g > 0.85f && image.color.b > 0.85f)
                {
                    Debug.Log(DebugAutopilot.LogPrefix + " WHITE image " + PathOf(image.transform) + " size=" + image.rectTransform.rect.size + " screen=" + image.rectTransform.position);
                }
            }

            foreach (var renderer in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                var bounds = renderer.bounds;

                if (renderer.enabled && renderer.gameObject.activeInHierarchy && bounds.size.x < 1.2f && bounds.size.y < 1.2f
                    && ((Vector2)bounds.center - centre).sqrMagnitude < 1.5f * 1.5f)
                {
                    var sprite = renderer as SpriteRenderer;
                    Debug.Log(DebugAutopilot.LogPrefix + " WHITE centre " + renderer.GetType().Name + " " + PathOf(renderer.transform)
                        + " sprite=" + (sprite != null && sprite.sprite != null ? sprite.sprite.name : "-") + " colour=" + (sprite != null ? sprite.color.ToString() : "-")
                        + " at=" + (Vector2)bounds.center + " size=" + (Vector2)bounds.size + " layer=" + renderer.sortingLayerName + "/" + renderer.sortingOrder);
                }
            }

            var screenCentre = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

            Shot("white_probe");

            foreach (var graphic in FindObjectsByType<UnityEngine.UI.Graphic>(FindObjectsSortMode.None))
            {
                if (graphic.canvas != null && graphic.canvas.name.Contains("Reward") || graphic.canvas != null && graphic.canvas.name.Contains("Shop") || graphic.canvas != null && graphic.canvas.name.Contains("Relic"))
                {
                    continue;
                }

                var corners = new Vector3[4];
                graphic.rectTransform.GetWorldCorners(corners);
                var size = (Vector2)(corners[2] - corners[0]);
                var middle = (Vector2)(corners[0] + corners[2]) * 0.5f;

                if (graphic.isActiveAndEnabled && graphic.color.a > 0.3f && size.x < 80f && size.y < 80f && (middle - screenCentre).sqrMagnitude < 160f * 160f)
                {
                    var canvas = graphic.canvas;
                    Debug.Log(DebugAutopilot.LogPrefix + " WHITE ui " + graphic.GetType().Name + " " + PathOf(graphic.transform) + " colour=" + graphic.color
                        + " at=" + middle + " size=" + size + " canvas=" + (canvas != null ? canvas.renderMode + "/" + canvas.sortingOrder : "-"));
                }
            }

            foreach (var raw in FindObjectsByType<UnityEngine.UI.RawImage>(FindObjectsSortMode.None))
            {
                if (raw.isActiveAndEnabled && raw.texture == null)
                {
                    Debug.Log(DebugAutopilot.LogPrefix + " WHITE rawimage " + PathOf(raw.transform) + " size=" + raw.rectTransform.rect.size);
                }
            }
        }

        private static string PathOf(Transform transform)
        {
            var path = transform.name;

            for (var parent = transform.parent; parent != null; parent = parent.parent)
            {
                path = parent.name + "/" + path;
            }

            return path;
        }

        private int _stuckLogged;
        private int _stuckShotWave = -1;

        // Stuck enemies (OPEN_TOPICS, Stage 3 layout 1, 2026-12-06): per wave state, how many stuck
        // bursts began and where (2 x 2 cells, busiest first); one shot per wave of the first knot - six
        // bursts begun within 3 s - with each burst's place in world and screen space.
        private void LogStuck(WaveState state)
        {
            var spots = EnemyMarks.DebugStuckSpots;

            if (spots.Count <= _stuckLogged || _waveManager == null)
            {
                return;
            }

            var cells = new System.Collections.Generic.Dictionary<Vector2Int, int>();

            for (var index = _stuckLogged; index < spots.Count; index++)
            {
                var cell = new Vector2Int(Mathf.RoundToInt(spots[index].x / 2f) * 2, Mathf.RoundToInt(spots[index].y / 2f) * 2);
                cells[cell] = cells.TryGetValue(cell, out var count) ? count + 1 : 1;
            }

            var sorted = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<Vector2Int, int>>(cells);
            sorted.Sort((a, b) => b.Value.CompareTo(a.Value));
            var builder = new StringBuilder();

            for (var index = 0; index < sorted.Count && index < 8; index++)
            {
                builder.Append(' ').Append('(').Append(sorted[index].Key.x).Append(',').Append(sorted[index].Key.y).Append(")=").Append(sorted[index].Value);
            }

            Debug.Log(DebugAutopilot.LogPrefix + " STUCK before " + state + " stage=" + _waveManager.StageIndex + " wave=" + _waveManager.CurrentWaveNumber
                + " bursts=" + (spots.Count - _stuckLogged) + " total=" + spots.Count + " onLaneTotal=" + EnemyMarks.DebugStuckOnLane + " cells[" + builder + " ]");
            _stuckLogged = spots.Count;
        }

        private void TickStuckProbe()
        {
            var spots = EnemyMarks.DebugStuckSpots;

            if (_waveManager == null || spots.Count < 6 || _stuckShotWave == _waveManager.StageIndex * 100 + _waveManager.CurrentWaveNumber)
            {
                return;
            }

            var recent = 0;

            for (var index = spots.Count - 1; index >= 0 && spots[index].z > Time.time - 3f; index--)
            {
                recent++;
            }

            // Or a long one: twenty bursts in this wave state, e.g. two enemies stuck for minutes.
            if (recent < 6 && spots.Count - _stuckLogged < 20)
            {
                return;
            }

            recent = Mathf.Max(recent, 1);

            _stuckShotWave = _waveManager.StageIndex * 100 + _waveManager.CurrentWaveNumber;
            var camera = Camera.main;
            var builder = new StringBuilder();

            for (var index = spots.Count - recent; index < spots.Count; index++)
            {
                builder.Append(" (").Append(spots[index].x.ToString("0.0")).Append(',').Append(spots[index].y.ToString("0.0")).Append(')');

                if (camera != null)
                {
                    var screen = camera.WorldToScreenPoint(new Vector3(spots[index].x, spots[index].y, 0f));
                    builder.Append("@").Append(Mathf.RoundToInt(screen.x)).Append(',').Append(Mathf.RoundToInt(Screen.height - screen.y));
                }
            }

            Debug.Log(DebugAutopilot.LogPrefix + " STUCK knot stage=" + _waveManager.StageIndex + " wave=" + _waveManager.CurrentWaveNumber
                + " " + recent + " bursts in 3 s:" + builder + " last: " + EnemyMarks.DebugLastStuck);
            Shot("stage" + _waveManager.StageIndex + "_wave" + _waveManager.CurrentWaveNumber + "_stuck");
        }

        private void TickVisualProbes()
        {
            var state = _waveManager.State;
            var wave = _waveManager.CurrentWaveNumber;
            ProbeWhiteSquares();
            TickUpgradeNoticeProbe();

            if (state != WaveState.Intermission)
            {
                _browserProbed = false;
                _browserTimer = 0f;
                _browserHoldTimer = 0f;
            }

            // Spawn gates pulse during the wave-start delay, so the shot is taken inside it.
            if ((state == WaveState.Combat || state == WaveState.BossCombat) && wave != _lastWaveShot)
            {
                _lastWaveShot = wave;
                _waveShotTimer = 0.8f;
                var arena = FindFirstObjectByType<StageArenaArtPresenter>();
                Debug.Log(DebugAutopilot.LogPrefix + " GATES wave " + wave + ": " + (arena != null ? arena.SpawnGateCount : -1) + " gate(s)");
            }

            if (TickShotTimer(ref _waveShotTimer))
            {
                Shot("stage" + _waveManager.StageIndex + "_wave" + wave + "_gates");
            }

            // Keyed on the Reward state, not IsOpen: the confirm that closes the screen can land in
            // the same frame IsOpen first reports true.
            var rewardOpen = state == WaveState.Reward;

            if (rewardOpen && !_rewardShotTaken)
            {
                _rewardShotTaken = true;
                _rewardShotTimer = CardRevealShotDelay;
            }
            else if (!rewardOpen)
            {
                _rewardShotTaken = false;
            }

            if (TickShotTimer(ref _rewardShotTimer))
            {
                LogRewardOffer();
                Shot("stage" + _waveManager.StageIndex + "_wave" + wave + "_reward");
            }

            var shopOpen = _shopService != null && _shopService.IsOpen;

            if (shopOpen && !_shopShotTaken)
            {
                _shopShotTaken = true;
                _shopShotTimer = CardRevealShotDelay;
            }
            else if (!shopOpen)
            {
                _shopShotTaken = false;
            }

            if (TickShotTimer(ref _shopShotTimer))
            {
                Shot("stage" + _waveManager.StageIndex + "_wave" + wave + "_shop");
            }

            if (_telegraphStage != _waveManager.StageIndex)
            {
                _telegraphStage = _waveManager.StageIndex;
                _telegraphShots = 0;
            }

            // BOSS_ATTACKS 8 (owner 2026-12-06): the enrage, once per stage, with its banner up.
            var enrageBoss = _waveManager.DebugBoss;

            if (state == WaveState.BossCombat && enrageBoss != null && enrageBoss.IsEnraged && _enrageStage != _waveManager.StageIndex)
            {
                _enrageStage = _waveManager.StageIndex;
                _enrageShotTimer = 0.8f;
                Debug.Log(DebugAutopilot.LogPrefix + " ENRAGE stage=" + _waveManager.StageIndex + " fight=" + enrageBoss.FightSeconds.ToString("0.0") + "s hp="
                    + enrageBoss.CurrentHealthNormalized.ToString("0.00") + " t=" + (Time.time - _bossStartTime).ToString("0.0") + "s");
            }

            if (TickShotTimer(ref _enrageShotTimer))
            {
                Shot("stage" + _waveManager.StageIndex + "_enraged");
                return;
            }

            // BOSS_ATTACKS: each signature attack once per stage, mid-telegraph. Before the shape
            // telegraph's shot and instead of it on that frame - ScreenCapture keeps one per frame.
            var signature = Heartforge.Gameplay.Bosses.BossSignatureRunner.DebugCurrentSignature;

            // Frost Lanes' lanes come with the next volley, Core Siphon's tether after a 1 s flicker and
            // Flash Freeze's freeze (its adds frozen) after the 2 s veil; everything else is mid-telegraph at 0.75 s.
            var signatureShotDelay = signature == "FrostLanes" ? 1.9f : signature == "CoreSiphon" ? 1.6f : signature == "FlashFreeze" ? 2.3f : 0.75f;

            if (state == WaveState.BossCombat && !string.IsNullOrEmpty(signature)
                && Time.time - Heartforge.Gameplay.Bosses.BossSignatureRunner.DebugSignatureStartedAt > signatureShotDelay
                && _signatureShots.Add(_waveManager.StageIndex + ":" + signature))
            {
                Debug.Log(DebugAutopilot.LogPrefix + " BOSS SIGNATURE stage=" + _waveManager.StageIndex + " " + signature);
                Shot("stage" + _waveManager.StageIndex + "_signature_" + signature);
                return;
            }

            if (state == WaveState.BossCombat && _telegraphShots < 2)
            {
                var telegraph = GameObject.Find("BossShapeTelegraph");

                if (telegraph != null && telegraph.activeInHierarchy)
                {
                    var renderer = telegraph.GetComponent<SpriteRenderer>();

                    // Late in the wind-up, so the art is at full size and opacity.
                    if (renderer != null && renderer.color.a > 0.7f)
                    {
                        _telegraphShots++;
                        Debug.Log(DebugAutopilot.LogPrefix + " BOSS TELEGRAPH " + (renderer.sprite != null ? renderer.sprite.name : "null") + " scale=" + telegraph.transform.localScale.x.ToString("0.00"));
                        Shot("stage" + _waveManager.StageIndex + "_boss_telegraph" + _telegraphShots);
                    }
                }
            }
        }

        // Once per Intermission: walk to the nearest empty tower slot, hold still while the build
        // browser is up, photograph it, build. Once per stage: open and photograph the pause menu.
        // Returns true while a probe owns the input.
        private bool TickIntermissionProbes()
        {
            if (_waveManager.State != WaveState.Intermission || _towerService == null || _playerTransform == null)
            {
                return false;
            }

            if (_shopService != null && _shopService.IsOpen)
            {
                return false;
            }

            // WEAPON_MENU P4-1: the replace view, held for a moment and photographed the first time
            // a weapon waits for a slot in a run (needs every slot full: the loadout variant).
            if (!_pendingPanelShot && _playerCombat != null && _playerCombat.HasPendingWeapon
                && Heartforge.UI.Gameplay.WeaponLoadoutPanelPresenter.IsOpen)
            {
                _pendingPanelHold += Time.unscaledDeltaTime;

                if (_pendingPanelHold >= 0.6f)
                {
                    _pendingPanelShot = true;
                    Shot("stage" + _waveManager.StageIndex + "_loadout_pending");
                }

                return true;
            }

            if (_pauseUnscaledTimer >= 0f)
            {
                _pauseUnscaledTimer -= Time.unscaledDeltaTime;

                // CaptureScreenshot renders at the end of the frame, so a step that changes the screen
                // waits a beat after the shot of the one before. OTHER_MENUS (2026-11-04): Perks,
                // Player, Towers, the Settings screen (closed with Cancel, which returns to Perks),
                // then "Leave the run?" (closed with Cancel) - Confirm alone no longer leaves.
                var elapsed = PauseProbeSeconds - _pauseUnscaledTimer;
                var step = Mathf.FloorToInt((elapsed - 0.3f) / 0.35f);

                while (_pauseTabShots < PauseProbeSteps.Length && _pauseTabShots <= step)
                {
                    var action = PauseProbeSteps[_pauseTabShots++];

                    switch (action[0])
                    {
                        case 'S':
                            Shot("stage" + _waveManager.StageIndex + "_pause" + action.Substring(1));
                            break;
                        case 'N':
                            _inputReader.DebugRaiseNext();
                            break;
                        case 'C':
                            _inputReader.DebugRaiseCancel();
                            break;
                        case 'K':
                            _inputReader.DebugRaiseConfirm();
                            break;
                        case 'D':
                            ScrollPauseDown();
                            break;
                        case 'R':
                            RemoveVirtualMouse();
                            break;
                    }

                    // One action per frame: two shots in one frame keep only the last.
                    break;
                }

                if (_pauseUnscaledTimer < 0f)
                {
                    RemoveVirtualMouse();
                    _inputReader.DebugRaisePause();
                    Debug.Log(DebugAutopilot.LogPrefix + " PAUSE closed");
                }

                return true;
            }

            // Pause is ignored while the weapon menu is open (a pending weapon opens it at the first
            // intermission); a press then left the probe one step behind and the pause open for good
            // (online test, 2026-11-24).
            if ((!_pauseProbed || _pauseProbeStage != _waveManager.StageIndex) && !Heartforge.UI.Gameplay.WeaponLoadoutPanelPresenter.IsOpen)
            {
                _pauseProbed = true;
                _pauseProbeStage = _waveManager.StageIndex;
                _inputReader.DebugRaisePause();
                _pauseUnscaledTimer = PauseProbeSeconds;
                _pauseShotTaken = false;
                _pauseTabShots = 0;
                Debug.Log(DebugAutopilot.LogPrefix + " PAUSE opened, timeScale=" + Time.timeScale);
                return true;
            }

            // Once per stage: open the loadout panel, photograph it, close it.
            if (_loadoutProbeTimer >= 0f)
            {
                _loadoutProbeTimer -= Time.unscaledDeltaTime;

                if (_loadoutProbeTimer < 0.4f && _loadoutProbeTimer + Time.unscaledDeltaTime >= 0.4f)
                {
                    Shot("stage" + _waveManager.StageIndex + "_loadout_panel");
                }

                if (_loadoutProbeTimer < 0f)
                {
                    if (Heartforge.UI.Gameplay.WeaponLoadoutPanelPresenter.IsOpen)
                    {
                        _inputReader.DebugRaiseLoadout();
                    }

                    Debug.Log(DebugAutopilot.LogPrefix + " LOADOUT PANEL closed");
                }

                return true;
            }

            // The panel also opens by itself when a weapon arrives with every slot full. Confirm
            // places the weapon; after that the panel stays open and would swallow every further
            // Confirm (buying tier upgrades), and since 2026-09-22 the Intermission countdown
            // pauses while it is open - so leave it the way a player would, with the Loadout key.
            if (Heartforge.UI.Gameplay.WeaponLoadoutPanelPresenter.IsOpen
                && _playerCombat != null
                && !_playerCombat.HasPendingWeapon
                && Time.frameCount != Heartforge.UI.Gameplay.WeaponLoadoutPanelPresenter.LastToggleFrame)
            {
                _inputReader.DebugRaiseLoadout();
                Debug.Log(DebugAutopilot.LogPrefix + " LOADOUT PANEL closed after placing a pending weapon");
                return true;
            }

            if (_loadoutProbeStage != _waveManager.StageIndex && !Heartforge.UI.Gameplay.WeaponLoadoutPanelPresenter.IsOpen)
            {
                _loadoutProbeStage = _waveManager.StageIndex;
                _inputReader.DebugRaiseLoadout();
                _loadoutProbeTimer = 1.2f;
                Debug.Log(DebugAutopilot.LogPrefix + " LOADOUT PANEL opened=" + Heartforge.UI.Gameplay.WeaponLoadoutPanelPresenter.IsOpen);
                return true;
            }

            if (_browserProbed || Heartforge.Gameplay.Combat.DebugGodMode.TowersSilenced)
            {
                return TickTowerMaxProbe();
            }

            _browserTimer += Time.deltaTime;

            if (_browserTimer > 7f)
            {
                _browserProbed = true;
                Debug.LogWarning(DebugAutopilot.LogPrefix + " BUILD BROWSER never became active this intermission");
                return false;
            }

            if (_towerService.IsBuildBrowserActive)
            {
                _inputReader.DebugSetMove(Vector2.zero);
                _browserHoldTimer += Time.deltaTime;

                // The shot a beat before the build: built in the shot's frame, the capture (end of
                // frame) showed the new tower's upgrade card instead of the build card (2026-12-05).
                if (_browserHoldTimer > 1f && _browserHoldTimer - Time.deltaTime <= 1f)
                {
                    var selected = _towerService.SelectedBuildTower;
                    Debug.Log(DebugAutopilot.LogPrefix + " BUILD BROWSER active, selected=" + (selected != null ? selected.TowerId : "none")
                        + " slot=" + _towerService.SelectedSlotIndex + " trait=" + _towerService.GetSlotTrait(_towerService.SelectedSlotIndex));
                    Shot("stage" + _waveManager.StageIndex + "_wave" + _waveManager.CurrentWaveNumber + "_browser");
                }
                else if (_browserHoldTimer > 1.3f)
                {
                    _browserProbed = true;
                    _inputReader.DebugRaiseInteract();
                }

                return true;
            }

            var target = -1;
            var bestDistance = float.MaxValue;

            // Round 4 (2026-11-30): build beside the stage's feature when the layout has one, so the
            // [Feature] line shows it acting (Forge burns, vents, crane Scrap, conduits, power lines).
            var features = Heartforge.Gameplay.Shared.ArenaLayoutRuntime.IsActive
                ? Heartforge.Gameplay.Shared.ArenaLayoutRuntime.Variant.FeaturePositions
                : System.Array.Empty<Vector2>();

            for (var index = 0; index < _towerService.SlotCount; index++)
            {
                if (_towerService.IsSlotOccupied(index))
                {
                    continue;
                }

                var slotPosition = (Vector2)_towerService.GetSlotPosition(index);
                var distance = features.Length > 0 ? float.MaxValue : (slotPosition - (Vector2)_playerTransform.position).sqrMagnitude;

                foreach (var feature in features)
                {
                    distance = Mathf.Min(distance, (slotPosition - feature).sqrMagnitude);
                }

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    target = index;
                }
            }

            if (target < 0)
            {
                _browserProbed = true;
                return false;
            }

            var offset = (Vector2)_towerService.GetSlotPosition(target) - (Vector2)_playerTransform.position;
            _inputReader.DebugSetMove(offset.sqrMagnitude > 0.04f ? offset.normalized : Vector2.zero);
            return true;
        }

        // `towers` (2026-12-05, OPEN_TOPICS "Towers and weapon menu, screenshots"): once a run, standing at
        // the tower the browser probe just built, one step every 0.6 s (the card refreshes every 0.25 s):
        // the first level the run's own Scrap cannot pay is photographed (`_upgrade_unaffordable`, the red
        // chip), every level is bought with exactly its granted cost (net zero), and MAX is photographed
        // (`_tower_max`). A later intermission picks it up again if the wave starts first.
        private bool _towerMaxDone;
        private bool _towerUnaffordableShot;
        private float _towerMaxHold;
        private int _towerScrapHeld;

        private bool TickTowerMaxProbe()
        {
            var tower = _towerService.UpgradeCandidate;

            if (_towerMaxDone || tower == null || !SessionState.GetBool(DebugAutopilot.TowerMaxSessionKey, false))
            {
                return false;
            }

            _inputReader.DebugSetMove(Vector2.zero);
            _towerMaxHold += Time.unscaledDeltaTime;

            if (_towerMaxHold < 0.6f)
            {
                return true;
            }

            _towerMaxHold = 0f;
            var wallet = FindFirstObjectByType<Heartforge.Gameplay.Resources.ResourceWalletService>();

            // The Scrap held back for the red-chip shot goes back the step after the shot.
            // shortcut: if the wave starts in between, it comes back only at a later intermission; fine for a test variant.
            if (_towerScrapHeld > 0 && _towerUnaffordableShot && wallet != null)
            {
                wallet.AddFlat(_towerScrapHeld);
                Debug.Log(DebugAutopilot.LogPrefix + " TOWER MAX returned " + _towerScrapHeld + " held Scrap");
                _towerScrapHeld = 0;
            }

            var prefix = DebugAutopilot.LogPrefix + " TOWER MAX " + tower.Data.TowerId + " lv=" + (tower.CurrentUpgradeLevel + 1)
                + " scrap=" + (wallet != null ? wallet.CurrentAmount : -1);

            if (!tower.CanUpgrade)
            {
                _towerMaxDone = true;
                Debug.Log(prefix + " MAX, red chip seen=" + _towerUnaffordableShot);
                Shot("stage" + _waveManager.StageIndex + "_tower_max");
                return true;
            }

            var cost = _towerService.ResolveUpgradeCost(tower);

            // A Stage 1 run's Scrap pays every level (184 against 172 at most, 2026-12-05): before the
            // last one, hold back all but half its cost so the card shows the red chip, then return it.
            var held = wallet != null ? wallet.CurrentAmount - cost / 2 : 0;

            if (!_towerUnaffordableShot && tower.CurrentUpgradeLevel == tower.Data.UpgradeLevels.Length - 1
                && _towerService.CanAffordUpgrade(tower) && held > 0 && wallet.TrySpend(held))
            {
                _towerScrapHeld = held;
                Debug.Log(prefix + " held back " + held + " Scrap so the last level is unaffordable");
                return true;
            }

            if (!_towerUnaffordableShot && !_towerService.CanAffordUpgrade(tower))
            {
                _towerUnaffordableShot = true;
                Debug.Log(prefix + " cost=" + cost + " unaffordable");
                Shot("stage" + _waveManager.StageIndex + "_upgrade_unaffordable");
                return true;
            }

            if (wallet == null)
            {
                _towerMaxDone = true;
                return false;
            }

            var level = tower.CurrentUpgradeLevel;
            wallet.AddFlat(cost);
            _towerService.HandleInteract();
            Debug.Log(prefix + " cost=" + cost + " upgraded to lv=" + (tower.CurrentUpgradeLevel + 1));

            // A refused upgrade would otherwise grant Scrap every step for the rest of the run.
            _towerMaxDone = tower.CurrentUpgradeLevel == level;
            return true;
        }

        private bool _cardsTestApplied;

        private static readonly string[] NewMechanicCards =
        {
            "Card_OverchargedRounds", "Card_ScrapMagnet", "Card_TwinBarrel", "Card_AssemblyLine", "Card_RelayOverclock",
            "Card_FortifiedRelay", "Card_StatusArchive", "Card_BulkSalvage", "Card_SiegeBattery", "Card_ReactorBleed",
            // STATUS_EFFECTS 2026-11-12: the Bleed source.
            "Card_SerratedRounds"
        };

        private void ApplyCardsTestOnce()
        {
            if (_cardsTestApplied || _playerCombat == null || !SessionState.GetBool(DebugAutopilot.CardsTestSessionKey, false))
            {
                return;
            }

            var cardService = FindFirstObjectByType<CardService>();

            if (cardService == null)
            {
                return;
            }

            _cardsTestApplied = true;
            // Playtest 2026-11-22: Hoarder's Edge into the first reward's first slot (the autopilot takes slot 0), for its face and effect.
            CardService.DebugNextOfferCard = UnityEditor.AssetDatabase.LoadAssetAtPath<CardData>("Assets/ScriptableObjects/Gameplay/Cards/Card_HoardersEdge.asset");

            for (var index = 0; index < NewMechanicCards.Length; index++)
            {
                var card = UnityEditor.AssetDatabase.LoadAssetAtPath<CardData>("Assets/ScriptableObjects/Gameplay/Cards/" + NewMechanicCards[index] + ".asset");
                var applied = card != null && cardService.TryApplyCard(card);
                Debug.Log(DebugAutopilot.LogPrefix + " CARD " + (card != null ? card.DisplayName : NewMechanicCards[index] + " (missing)")
                    + " applied=" + applied + " text=\"" + (card != null ? CardEffectDescriber.Describe(card) : string.Empty) + "\"");
            }

            // A second Target Painter: its mark bonus is per copy (15% each), which is the stacking
            // Open Topics 4 asked to see.
            var painter = UnityEditor.AssetDatabase.LoadAssetAtPath<CardData>("Assets/ScriptableObjects/Gameplay/Cards/Card_AssemblyLine.asset");
            Debug.Log(DebugAutopilot.LogPrefix + " CARD Target Painter (second copy) applied=" + (painter != null && cardService.TryApplyCard(painter))
                + " markBonus=" + Heartforge.Gameplay.Combat.RunCombatEffects.VulnerableDamageBonus.ToString("0.00"));
            Debug.Log(DebugAutopilot.LogPrefix + " CARDS state: shieldStacks=" + cardService.ShieldStacks + " drones=" + cardService.SentryDrones
                + " healWave=" + cardService.HealOnWaveClear + " healKill=" + cardService.HealPerKill + " aura=" + cardService.TowerAuraFireRate
                + " coreRegen=" + cardService.CoreIntermissionRegen + " spread=" + Heartforge.Gameplay.Combat.RunCombatEffects.PoisonSpreadRadius
                + " coreTaken=" + Heartforge.Gameplay.Combat.RunCombatEffects.CoreDamageTakenMultiplier
                + " poisonChance=" + _playerCombat.WeaponModifierState.PoisonChance + " shockChance=" + _playerCombat.WeaponModifierState.ShockChance
                + " mark=" + _playerCombat.WeaponModifierState.VulnerableOnHit);
        }

        private float _poisonDamage;
        private float _bleedDamage;
        private float _shockDamage;
        private float _droneDamage;
        private int _poisonApplied;

        private void OnCardsStatus(Heartforge.Gameplay.Combat.StatusAppliedEventArgs args)
        {
            if (args.EffectType == Heartforge.Gameplay.Combat.StatusEffectType.Poison)
            {
                _poisonApplied++;

                // A moment later, so the tint has been applied and the enemy is still alive.
                if (_poisonShotAt < 0f && !_poisonShotTaken && SessionState.GetBool(DebugAutopilot.CardsTestSessionKey, false))
                {
                    _poisonShotAt = Time.unscaledTime + 0.15f;
                }
            }
        }

        // Slice 17 P2: what each Factory node paid (RunFactoryLedger), on every wave state change.
        private void LogFactory(string label)
        {
            var rows = new System.Text.StringBuilder();

            foreach (var row in Heartforge.Gameplay.Factory.RunFactoryLedger.Rows())
            {
                rows.Append(rows.Length > 0 ? " " : string.Empty).Append(row.NodeId).Append('=').Append(row.Run);
            }

            var factory = FindFirstObjectByType<Heartforge.Gameplay.Factory.FactoryService>();
            Debug.Log(DebugAutopilot.LogPrefix + " FACTORY " + label + ": wave=" + _waveManager.CurrentWaveNumber
                + " waveScrap=" + Heartforge.Gameplay.Factory.RunFactoryLedger.WaveTotal
                + " stage=" + Heartforge.Gameplay.Factory.RunFactoryLedger.StageTotal
                + " run=" + Heartforge.Gameplay.Factory.RunFactoryLedger.RunTotal
                + " tier=" + (factory != null ? factory.HighestChainTier.ToString() : "?")
                + " walletGain=" + Heartforge.Gameplay.Resources.ResourceWalletService.DebugRewardTotal
                + " nodes[" + rows + "]");
        }

        private void LogCardsWave(string label)
        {
            // Slice 17: a `grant` run logs the same line, so a granted card's effect shows per wave.
            if (!SessionState.GetBool(DebugAutopilot.CardsTestSessionKey, false)
                && SessionState.GetString(DebugAutopilot.GrantSessionKey, string.Empty).Length == 0)
            {
                return;
            }

            var wallet = FindFirstObjectByType<Heartforge.Gameplay.Resources.ResourceWalletService>();
            Debug.Log(DebugAutopilot.LogPrefix + " CARDS " + label + ": poisonApplied=" + _poisonApplied
                + " poisonDmg=" + _poisonDamage.ToString("0.0") + " shockDmg=" + _shockDamage.ToString("0.0") + " droneDmg=" + _droneDamage.ToString("0.0")
                + " shieldBlocks=" + Heartforge.Gameplay.Combat.PlayerSupportEffects.DebugShieldBlocks
                + " killHeals=" + Heartforge.Gameplay.Combat.PlayerSupportEffects.DebugKillHeals
                + " waveHeals=" + Heartforge.Gameplay.Combat.PlayerSupportEffects.DebugWaveHeals
                + " auraBoosts=" + Heartforge.Gameplay.Combat.RunCombatEffects.DebugTowerAuraBoosts
                + " markedHits=" + Heartforge.Gameplay.Combat.RunCombatEffects.DebugMarkedHits
                + " markBonus=" + Heartforge.Gameplay.Combat.RunCombatEffects.VulnerableDamageBonus.ToString("0.00")
                + " burnJumps=" + Heartforge.Gameplay.Combat.CombatHitReceiver.DebugBurnJumps
                + " poisonSteps=" + Heartforge.Gameplay.Combat.CombatHitReceiver.DebugPoisonSteps
                + " bleedBursts=" + Heartforge.Gameplay.Combat.CombatHitReceiver.DebugBleedBursts
                + " bleedDmg=" + _bleedDamage.ToString("0.0")
                + " brittleCrits=" + Heartforge.Gameplay.Combat.RunCombatEffects.DebugBrittleCrits
                + " thermalShocks=" + Heartforge.Gameplay.Combat.RunCombatEffects.DebugThermalShocks
                + " plagueArcs=" + Heartforge.Gameplay.Combat.RunCombatEffects.DebugPlagueArcs
                + " haemorrhageTicks=" + Heartforge.Gameplay.Combat.RunCombatEffects.DebugHaemorrhageTicks
                + " cascades=" + Heartforge.Gameplay.Combat.RunCombatEffects.DebugCascades
                + " contagionSpreads=" + Heartforge.Gameplay.Combat.CombatHitReceiver.DebugContagionSpreads
                + " fullStatusRows=" + Heartforge.Gameplay.Combat.StatusRowView.DebugFullRows
                + " coreRegen=" + Heartforge.Gameplay.Combat.RunCombatEffects.DebugCoreRegenFraction.ToString("0.000")
                + " coreHp=" + ResolveCoreHealth()
                + " playerHp=" + (_playerCombat != null ? _playerCombat.CurrentHealthNormalized.ToString("0.00") : "-")
                + " scrap=" + (wallet != null ? wallet.CurrentAmount.ToString() : "?")
                + " weaponDmg=" + (CardService.PrimaryHand != null ? CardService.PrimaryHand.WeaponDamageMultiplier.ToString("0.00") : "?")
                + " warChest=" + (CardService.PrimaryHand != null ? CardService.PrimaryHand.WarChestBonus.ToString("0.00") : "?")
                + " eliteCaches=" + EconomyCardDriver.DebugEliteCaches
                + " refunds=" + EconomyCardDriver.DebugRefunds + " refundScrap=" + EconomyCardDriver.DebugRefundScrap
                + " towerSpend=" + EconomyCardRules.TowerSpendSinceRefund
                + " expiryBursts=" + Heartforge.Gameplay.Combat.CombatProjectile.DebugExpiryBursts
                + " slotMods[" + DescribeSlotModifiers() + "]");
        }

        // Slice 17 P8: each copy's resolved weapon-modifier numbers and its volleys / ring volleys,
        // so a weapon-modifier card shows per slot (spd, pierce, spread, ramp set+card, ring every N).
        private string DescribeSlotModifiers()
        {
            if (_playerCombat == null)
            {
                return "-";
            }

            var builder = new StringBuilder(160);

            for (var index = 0; index < _playerCombat.Loadout.UnlockedSlotCount; index++)
            {
                var slot = _playerCombat.Loadout.GetSlot(index);

                if (slot.IsEmpty)
                {
                    continue;
                }

                var mods = slot.Modifiers;
                builder.Append(builder.Length > 0 ? " " : string.Empty)
                    .Append(slot.Weapon.WeaponId.Replace("weapon_", string.Empty))
                    .Append(":v").Append(slot.VolleyCount).Append("/r").Append(slot.DebugRingVolleys)
                    .Append(" spd").Append(mods.ProjectileSpeedMultiplier.ToString("0.00"))
                    .Append(" p").Append(mods.AdditionalPierce)
                    .Append(" spr").Append(mods.SpreadAngleMultiplier.ToString("0.00"))
                    .Append(" ramp").Append(mods.HeldDamageRampPerSecond.ToString("0.00")).Append('+').Append(mods.CardHeldDamageRampPerSecond.ToString("0.00"))
                    .Append(" ring").Append(mods.FullRing ? "All" : mods.FullRingEveryNth.ToString())
                    .Append(" exp").Append(mods.ExplodeOnExpire ? 1 : 0);
            }

            return builder.ToString();
        }

        // Every reward offer as the game built it: card, the rarity it is offered at (weapon
        // cards roll theirs), the weight it was drawn with and its tags. With cardsN the whole
        // pool's weights are listed once, which is what shows the tag affinity doing anything.
        private bool _poolWeightsLogged;

        private void LogRewardOffer()
        {
            var cardService = FindFirstObjectByType<CardService>();

            if (cardService == null)
            {
                return;
            }

            var builder = new StringBuilder(256);
            builder.Append(DebugAutopilot.LogPrefix).Append(" OFFER");

            for (var index = 0; index < cardService.CurrentOffer.Count; index++)
            {
                var card = cardService.CurrentOffer[index];

                if (card != null && card.IsWeaponCard)
                {
                    var rarity = (int)cardService.ResolveOfferedRarity(card);

                    if (rarity >= 0 && rarity < _weaponRaritiesOffered.Length)
                    {
                        _weaponRaritiesOffered[rarity]++;
                    }
                }

                if (card != null)
                {
                    builder.Append(" | ").Append(card.DisplayName).Append(' ').Append(cardService.ResolveOfferedRarity(card))
                        .Append(" w=").Append(cardService.ResolveOfferWeight(card).ToString("0.0"))
                        .Append(" [").Append(card.Tags != null ? string.Join(",", card.Tags) : string.Empty).Append(']')
                        .Append(cardService.IsInCollection(card.CardId) ? string.Empty : " FIRST-FIND");
                }
            }

            Debug.Log(builder.ToString());

            if (_poolWeightsLogged || !SessionState.GetBool(DebugAutopilot.CardsTestSessionKey, false))
            {
                return;
            }

            _poolWeightsLogged = true;
            var pool = UnityEditor.AssetDatabase.LoadAssetAtPath<CardPoolData>("Assets/ScriptableObjects/Gameplay/Cards/CardPool_Default.asset");

            if (pool == null || pool.Cards == null)
            {
                return;
            }

            var weights = new System.Collections.Generic.List<(float Weight, string Line)>();

            foreach (var card in pool.Cards)
            {
                if (card != null && !card.IsWeaponCard)
                {
                    var baseWeight = cardService.ResolveOfferWeight(card);
                    weights.Add((baseWeight, card.DisplayName + " " + card.Rarity + " " + baseWeight.ToString("0.0")
                        + " [" + (card.Tags != null ? string.Join(",", card.Tags) : string.Empty) + "]"));
                }
            }

            weights.Sort((a, b) => b.Weight.CompareTo(a.Weight));
            Debug.Log(DebugAutopilot.LogPrefix + " TAG WEIGHTS (rarity x tag affinity): " + string.Join(" | ", weights.ConvertAll(entry => entry.Line)));
        }

        private void ApplyLoadoutTestOnce()
        {
            if (!_loadoutTest || _loadoutTestApplied || _playerCombat == null)
            {
                return;
            }

            _loadoutTestApplied = true;
            if (SessionState.GetBool(DebugAutopilot.ArsenalTestSessionKey, false))
            {
                _playerCombat.DebugConfigureLoadout("weapon_scorcher", "weapon_cryo", "weapon_railgun", "weapon_nova", "weapon_launcher", "weapon_smg");
            }
            else
            {
                _playerCombat.DebugConfigureLoadout("weapon_rapid", "weapon_rapid", "weapon_rapid", "weapon_spread", "weapon_spread", "weapon_beam");

                // One Rapid copy at Legendary, so the weapon menu shows a Legendary copy beside two plain ones (2026-12-05).
                var first = _playerCombat.Loadout.GetSlot(0);
                _playerCombat.Loadout.SetSlot(0, first.Weapon, Heartforge.Gameplay.Weapons.WeaponTierRules.MaxTier, first.PurchasePrice);
            }
            Debug.Log(DebugAutopilot.LogPrefix + " loadout test applied: " + DescribeLoadout());
        }

        // B10 (spec review 2026-09-22): WeaponLoadout.md, Waves.md and SkillTree.md all state
        // balancing targets that nothing measured - run length, where the damage comes from, and
        // whether the projectile budget is ever reached. One summary per run makes them checkable.
        private readonly System.Collections.Generic.Dictionary<int, float> _stageSeconds = new System.Collections.Generic.Dictionary<int, float>();
        private int _summaryStageIndex = -1;
        private float _summaryStageStarted;
        private float _damageByPlayer;
        private float _damageByTower;
        private float _damageToPlayerAndCore;
        private int _peakLiveProjectiles;
        private int _enemiesKilled;

        private void HookRunSummary()
        {
            Heartforge.Gameplay.Combat.CombatEvents.DamageTaken += OnSummaryDamage;
            Heartforge.Gameplay.Combat.CombatEvents.StatusApplied += OnCardsStatus;
            CardService.WeaponRarityRolled += OnWeaponRarityRolled;
            Heartforge.Gameplay.Combat.CombatEvents.CombatantDied += OnSummaryDeath;
        }

        private void UnhookRunSummary()
        {
            Heartforge.Gameplay.Combat.CombatEvents.DamageTaken -= OnSummaryDamage;
            Heartforge.Gameplay.Combat.CombatEvents.CombatantDied -= OnSummaryDeath;
            CardService.WeaponRarityRolled -= OnWeaponRarityRolled;
            Heartforge.Gameplay.Combat.CombatEvents.StatusApplied -= OnCardsStatus;
        }

        // Open Topics 1.1 (2026-10-07): every weapon-rarity roll, so "no Legendary yet" can be read
        // as luck or as a bug. Legendary is a roll of 0.98 or more.
        private readonly int[] _rarityRolls = new int[4];
        private float _highestRarityRoll;

        private void OnWeaponRarityRolled(CardData card, float roll, CardRarity rarity)
        {
            _rarityRolls[Mathf.Clamp((int)rarity, 0, 3)]++;
            _highestRarityRoll = Mathf.Max(_highestRarityRoll, roll);
            Debug.Log(DebugAutopilot.LogPrefix + " ROLL " + (card != null ? card.CardId : "?") + " r=" + roll.ToString("0.0000") + " -> " + rarity
                + (rarity == CardRarity.Legendary ? "  <-- LEGENDARY" : string.Empty));
        }

        private string DescribeRarityRolls()
        {
            var total = _rarityRolls[0] + _rarityRolls[1] + _rarityRolls[2] + _rarityRolls[3];
            return "rolls[" + total + ": C" + _rarityRolls[0] + " R" + _rarityRolls[1] + " E" + _rarityRolls[2] + " L" + _rarityRolls[3]
                + (total > 0 ? " max r=" + _highestRarityRoll.ToString("0.000") : string.Empty) + "]";
        }

        private float _damageToPlayer;
        private readonly System.Collections.Generic.Dictionary<int, float> _playerDamageByStage = new System.Collections.Generic.Dictionary<int, float>();
        private readonly System.Collections.Generic.Dictionary<string, float> _playerDamageByEnemy = new System.Collections.Generic.Dictionary<string, float>();

        private void OnSummaryDamage(Heartforge.Gameplay.Combat.DamageEventArgs args)
        {
            if (_coopPads.Count > 0 && args.Target != null && args.Target.GetComponent<PlayerCombatController>() != null)
            {
                _coopDamage.TryGetValue(args.Target.name, out var taken);
                _coopDamage[args.Target.name] = taken + args.DamageContext.Amount;
            }

            if (args.DamageContext.DamageKind == Heartforge.Gameplay.Combat.DamageKind.Poison)
            {
                _poisonDamage += args.DamageContext.Amount;
            }
            else if (args.DamageContext.DamageKind == Heartforge.Gameplay.Combat.DamageKind.Shock)
            {
                _shockDamage += args.DamageContext.Amount;
            }
            else if (args.DamageContext.DamageKind == Heartforge.Gameplay.Combat.DamageKind.Bleed)
            {
                _bleedDamage += args.DamageContext.Amount;
            }

            if (args.DamageContext.SourceId == "sentry_drone")
            {
                _droneDamage += args.DamageContext.Amount;
            }

            switch (args.DamageContext.SourceType)
            {
                case Heartforge.Gameplay.Combat.DamageSourceType.Player:
                    _damageByPlayer += args.DamageContext.Amount;
                    return;
                case Heartforge.Gameplay.Combat.DamageSourceType.Tower:
                    _damageByTower += args.DamageContext.Amount;
                    return;
                default:
                    _damageToPlayerAndCore += args.DamageContext.Amount;
                    NoteEndlessHit(args);

                    // Q44: the player's share alone, per stage, for the hitbox before/after.
                    if (args.Target != null && args.Target.GetComponentInParent<PlayerCombatController>() != null)
                    {
                        _damageToPlayer += args.DamageContext.Amount;
                        var stage = _waveManager != null ? _waveManager.StageIndex : 0;
                        _playerDamageByStage[stage] = (_playerDamageByStage.TryGetValue(stage, out var sum) ? sum : 0f) + args.DamageContext.Amount;

                        // ENEMY_REWORK E7: who hurt the player, for the before/after.
                        var attacker = args.Source != null ? args.Source.GetComponent<Heartforge.Gameplay.Enemies.EnemyRuntimeController>() : null;
                        var key = attacker != null && attacker.Data != null ? attacker.Data.EnemyId.Replace("enemy_", string.Empty)
                            : args.Source != null && args.Source.GetComponentInParent<Heartforge.Gameplay.Bosses.BossRuntimeController>() != null ? "boss" : "other";
                        _playerDamageByEnemy[key] = (_playerDamageByEnemy.TryGetValue(key, out var byEnemy) ? byEnemy : 0f) + args.DamageContext.Amount;

                        // BOSS_ATTACKS 8: the enrage's x1.5 shows as the same attack's hit before and after ENRAGE.
                        var boss = key == "boss" ? args.Source.GetComponentInParent<Heartforge.Gameplay.Bosses.BossRuntimeController>() : null;

                        if (boss != null)
                        {
                            Debug.Log(DebugAutopilot.LogPrefix + " BOSS HIT player " + args.DamageContext.Amount.ToString("0.00")
                                + " enraged=" + boss.IsEnraged + " fight=" + boss.FightSeconds.ToString("0") + "s");
                        }
                    }

                    return;
            }
        }

        // Agents item 13 (2026-12-05): an enemy's mean hit on the Core and on the player per Endless round, so
        // the round's damage factor shows as the ratio of the same enemy's hits (x = sum, y = count).
        private readonly System.Collections.Generic.SortedDictionary<string, Vector2> _endlessHits = new System.Collections.Generic.SortedDictionary<string, Vector2>();

        private void NoteEndlessHit(Heartforge.Gameplay.Combat.DamageEventArgs args)
        {
            var attacker = args.Source != null ? args.Source.GetComponent<Heartforge.Gameplay.Enemies.EnemyRuntimeController>() : null;

            if (_waveManager == null || !_waveManager.IsEndless || args.Target == null || attacker == null || attacker.Data == null)
            {
                return;
            }

            var target = args.Target.name == Heartforge.Gameplay.Combat.CombatHitReceiver.CoreAnchorObjectName ? " core "
                : args.Target.GetComponentInParent<PlayerCombatController>() != null ? " you " : null;

            if (target == null)
            {
                return;
            }

            // The stage is in the key: enemy damage grows with the stage, so only the same stage compares across rounds.
            var key = "r" + _waveManager.EndlessRound + " s" + _waveManager.StageIndex + target + attacker.Data.EnemyId.Replace("enemy_", string.Empty);
            _endlessHits.TryGetValue(key, out var hit);
            _endlessHits[key] = new Vector2(hit.x + args.DamageContext.Amount, hit.y + 1f);
        }

        private void OnSummaryDeath(Heartforge.Gameplay.Combat.DeathEventArgs args)
        {
            _enemiesKilled++;
        }

        // Virtual-pad driving. The device is added once; every frame that changes an axis pushes a
        // full state, because a gamepad state event carries all controls at once.
        private bool UsePad => SessionState.GetBool(DebugAutopilot.PadTestSessionKey, false);

        // The pause probe's "D": through a real device path, the pad's D-pad or a wheel notch of a virtual
        // mouse (synthetic OS input never reaches the Input System; an added device does).
        private UnityEngine.InputSystem.Mouse _virtualMouse;
        private UnityEngine.InputSystem.Mouse _realMouse;

        private void ScrollPauseDown()
        {
            if (UsePad)
            {
                Heartforge.EditorTools.VirtualGamepadDriver.Tap(UnityEngine.InputSystem.LowLevel.GamepadButton.DpadDown);
                Debug.Log(DebugAutopilot.LogPrefix + " PAUSE pad D-pad down");
                return;
            }

            _realMouse = UnityEngine.InputSystem.Mouse.current;
            _virtualMouse = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>("HeartforgeVirtualMouse");
            _virtualMouse.MakeCurrent();
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(_virtualMouse, new UnityEngine.InputSystem.LowLevel.MouseState { scroll = new Vector2(0f, -120f) });
            Debug.Log(DebugAutopilot.LogPrefix + " PAUSE mouse wheel down (virtual mouse)");
        }

        private void RemoveVirtualMouse()
        {
            if (_virtualMouse == null)
            {
                return;
            }

            UnityEngine.InputSystem.InputSystem.RemoveDevice(_virtualMouse);
            _virtualMouse = null;

            if (_realMouse != null && _realMouse.added)
            {
                _realMouse.MakeCurrent();
            }
        }

        private Vector2 _padMove;
        private Vector2 _padAim;
        private bool _padFire;

        private void PushPadState()
        {
            Heartforge.EditorTools.VirtualGamepadDriver.Hold(_padMove, _padAim, _padFire);
        }

        // `pad` runs lost their fire (twelfth round): the pad's trigger, what the driver holds, what the
        // reader and its PrimaryFire action see, and each slot's cooldown/ammo - one line per sample.
        private void LogFire(string when)
        {
            if (!UsePad || _inputReader == null)
            {
                return;
            }

            var pad = Heartforge.EditorTools.VirtualGamepadDriver.Pad;
            var phase = "disabled";
            var actions = UnityEngine.InputSystem.InputSystem.ListEnabledActions();

            for (var index = 0; index < actions.Count; index++)
            {
                if (actions[index].name == "PrimaryFire")
                {
                    phase = actions[index].phase.ToString();
                    break;
                }
            }

            var slots = new StringBuilder(64);

            if (_playerCombat != null)
            {
                for (var index = 0; index < _playerCombat.Loadout.UnlockedSlotCount; index++)
                {
                    var slot = _playerCombat.Loadout.GetSlot(index);

                    if (!slot.IsEmpty)
                    {
                        slots.Append(' ').Append(slot.Cooldown.ToString("0.00")).Append('/').Append(slot.Ammo == int.MaxValue ? -1 : slot.Ammo)
                            .Append(slot.IsReloading ? "R" : string.Empty);
                    }
                }
            }

            Debug.Log(DebugAutopilot.LogPrefix + " FIRE " + when + " state=" + _waveManager.State
                + " trigger=" + (pad != null ? pad.rightTrigger.ReadValue().ToString("0.00") : "nopad")
                + " padEnabled=" + (pad != null && pad.enabled) + " padFire=" + _padFire
                + " readerFire=" + _inputReader.IsPrimaryFireHeld + " gamepad=" + _inputReader.IsUsingGamepad
                + " action=" + phase + " focused=" + Application.isFocused
                + " locks=" + InputHold.GameplayLocked + "/" + InputHold.ActionsLocked
                + " cd/ammo[" + slots + " ]");
        }

        private void TickRunSummary()
        {
            _peakLiveProjectiles = Mathf.Max(_peakLiveProjectiles, Heartforge.Gameplay.Combat.CombatProjectile.ActivePlayerProjectileCount);

            if (_waveManager == null)
            {
                return;
            }

            var stage = _waveManager.StageIndex;

            if (stage == _summaryStageIndex)
            {
                return;
            }

            if (_summaryStageIndex > 0)
            {
                _stageSeconds[_summaryStageIndex] = _elapsed - _summaryStageStarted;
            }

            _summaryStageIndex = stage;
            _summaryStageStarted = _elapsed;
        }

        private void LogRunSummary()
        {
            if (_summaryStageIndex > 0)
            {
                _stageSeconds[_summaryStageIndex] = _elapsed - _summaryStageStarted;
            }

            var builder = new System.Text.StringBuilder(256);
            builder.Append(DebugAutopilot.LogPrefix).Append(" SUMMARY ");
            builder.Append("total=").Append(_elapsed.ToString("0.0")).Append("s");

            foreach (var pair in _stageSeconds)
            {
                builder.Append("  stage").Append(pair.Key).Append('=').Append(pair.Value.ToString("0.0")).Append('s');
            }

            var totalDamage = Mathf.Max(0.01f, _damageByPlayer + _damageByTower);
            builder.Append("  damage[weapons=").Append(_damageByPlayer.ToString("0"))
                .Append(" (").Append((100f * _damageByPlayer / totalDamage).ToString("0")).Append("%)")
                .Append(" towers=").Append(_damageByTower.ToString("0"))
                .Append(" (").Append((100f * _damageByTower / totalDamage).ToString("0")).Append("%)")
                .Append(" taken=").Append(_damageToPlayerAndCore.ToString("0"))
                .Append(" player=").Append(_damageToPlayer.ToString("0")).Append(']');

            foreach (var pair in _playerDamageByStage)
            {
                builder.Append("  playerHit").Append(pair.Key).Append('=').Append(pair.Value.ToString("0"));
            }

            builder.Append("  byEnemy[");

            foreach (var pair in _playerDamageByEnemy)
            {
                builder.Append(pair.Key).Append('=').Append(pair.Value.ToString("0.0")).Append(' ');
            }

            builder.Append(']');
            builder.Append("  rework[").Append(Heartforge.Gameplay.Enemies.EnemyMarks.DebugDescribe()).Append(']');

            // Round 4: the run-end damage page's lines (status effects and chains have their own), as shares.
            var ledgerTotal = Mathf.Max(0.01f, Heartforge.Gameplay.Combat.RunDamageLedger.Total);
            builder.Append("  ledger[");

            foreach (var line in Heartforge.Gameplay.Combat.RunDamageLedger.Lines(null))
            {
                builder.Append(line.Label).Append('=').Append((100f * line.Amount / ledgerTotal).ToString("0")).Append("% ");
            }

            builder.Append(']');
            builder.Append("  intercepted=").Append(Heartforge.Gameplay.Combat.CombatProjectile.DebugInterceptedShots)
                .Append(" legacyHit=").Append(Heartforge.Gameplay.Combat.CombatProjectile.DebugLegacyHitboxes);
            if (_endlessHits.Count > 0)
            {
                builder.Append("  endlessHits[");

                foreach (var pair in _endlessHits)
                {
                    builder.Append(pair.Key).Append('=').Append((pair.Value.x / pair.Value.y).ToString("0.00")).Append('x').Append(pair.Value.y.ToString("0")).Append("; ");
                }

                builder.Append(']');
            }

            // Slice 17 P4: the Factory page's run column against every Scrap reward the wallet took (factoryTotal <= walletGain).
            builder.Append("  factory[");

            foreach (var row in Heartforge.Gameplay.Factory.RunFactoryLedger.Rows())
            {
                builder.Append(row.NodeId).Append('=').Append(row.Run).Append(' ');
            }

            builder.Append("] factoryTotal=").Append(Heartforge.Gameplay.Factory.RunFactoryLedger.RunTotal)
                .Append(" walletGain=").Append(Heartforge.Gameplay.Resources.ResourceWalletService.DebugRewardTotal);

            // Slice 17 P10: the Rewards page's rows as source=XP/Alloy/SP; rewardXp must equal runXp.
            builder.Append("  rewards[");
            var rewardXp = 0;

            foreach (var row in Heartforge.MetaProgression.MetaRewardLedger.SourceRows())
            {
                rewardXp += row.Experience;
                builder.Append(row.Source).Append('=').Append(row.Experience).Append('/').Append(row.Alloy).Append('/').Append(row.SkillPoints).Append(' ');
            }

            builder.Append("] rewardXp=").Append(rewardXp).Append(" runXp=").Append(Heartforge.MetaProgression.MetaRewardLedger.RunExperience)
                .Append(" alloy=").Append(Heartforge.MetaProgression.MetaRewardLedger.RunAlloy)
                .Append(" sp=").Append(Heartforge.MetaProgression.MetaRewardLedger.RunSkillPoints)
                .Append(" levels=").Append(Heartforge.MetaProgression.MetaRewardLedger.RunLevelsGained);
            builder.Append("  kills=").Append(_enemiesKilled);
            builder.Append("  ").Append(DescribeRarityRolls());
            builder.Append("  peakProjectiles=").Append(_peakLiveProjectiles);

            if (_playerCombat != null)
            {
                builder.Append('/').Append(_playerCombat.ProjectileBudget);
            }

            Debug.Log(builder.ToString());
        }

        private string DescribeLoadout()
        {
            if (_playerCombat == null)
            {
                return "no player";
            }

            var loadout = _playerCombat.Loadout;
            var builder = new StringBuilder(160);
            builder.Append("slots=").Append(loadout.UnlockedSlotCount).Append(" [");

            for (var index = 0; index < loadout.UnlockedSlotCount; index++)
            {
                var slot = loadout.GetSlot(index);

                if (index > 0)
                {
                    builder.Append(' ');
                }

                if (slot.IsEmpty)
                {
                    builder.Append("-");
                    continue;
                }

                builder.Append(slot.Weapon.WeaponId.Replace("weapon_", string.Empty)).Append(":t").Append(slot.Tier)
                    .Append(":a").Append(slot.Ammo == int.MaxValue ? -1 : slot.Ammo).Append('/').Append(slot.MagazineSize);

                if (slot.IsReloading)
                {
                    builder.Append("R");
                }
            }

            builder.Append("] live=").Append(_playerCombat.LiveProjectileCount).Append('/').Append(_playerCombat.ProjectileBudget);
            builder.Append(" sets=");

            for (var index = 0; index < loadout.ActiveSetBonuses.Count; index++)
            {
                var bonus = loadout.ActiveSetBonuses[index];
                builder.Append(bonus.Weapon.WeaponId.Replace("weapon_", string.Empty)).Append('x').Append(bonus.EquippedCopies).Append(bonus.Copies > bonus.EquippedCopies ? "(+" + (bonus.Copies - bonus.EquippedCopies) + ")" : string.Empty)
                    .Append('=').Append(bonus.Tier != null ? bonus.Tier.DisplayName : "none").Append(' ');
            }

            if (loadout.HasPendingWeapon)
            {
                builder.Append(" pending=").Append(loadout.PendingWeapon.WeaponId);
            }

            var audio = FindFirstObjectByType<Heartforge.Gameplay.Weapons.WeaponAudioCuePlayer>();

            if (audio != null)
            {
                builder.Append(" cuesSuppressed=").Append(audio.SuppressedCueCount);
            }

            return builder.ToString();
        }

        private static bool TickShotTimer(ref float timer)
        {
            if (timer < 0f)
            {
                return false;
            }

            timer -= Time.unscaledDeltaTime;
            return timer < 0f;
        }

        private static void Shot(string name)
        {
            var directory = System.IO.Path.Combine(Application.dataPath, "..", "Temp", "AutopilotShots");
            System.IO.Directory.CreateDirectory(directory);
            var path = System.IO.Path.GetFullPath(System.IO.Path.Combine(directory, name + ".png"));
            ScreenCapture.CaptureScreenshot(path);

            // Where the player is in the picture (pixels from the top left), so a crop on the
            // player does not need guessing.
            var player = Heartforge.Gameplay.Combat.PlayerCombatController.FindPrimary();
            var camera = Camera.main;
            var where = string.Empty;

            if (player != null && camera != null)
            {
                var screen = camera.WorldToScreenPoint(player.transform.position);
                where = " player@(" + Mathf.RoundToInt(screen.x) + "," + Mathf.RoundToInt(Screen.height - screen.y) + ") of " + Screen.width + "x" + Screen.height;
            }

            Debug.Log(DebugAutopilot.LogPrefix + " SHOT " + path + where);
        }

        private Transform FindNearestEnemy(Vector2? from = null)
        {
            var enemies = FindObjectsByType<EnemyRuntimeController>(FindObjectsSortMode.None);
            Transform nearest = null;
            var nearestDistanceSquared = float.MaxValue;
            var origin = from ?? (Vector2)_playerTransform.position;

            for (var index = 0; index < enemies.Length; index++)
            {
                var enemy = enemies[index];

                if (enemy == null || !enemy.isActiveAndEnabled || !enemy.IsAlive)
                {
                    continue;
                }

                var distanceSquared = ((Vector2)enemy.transform.position - origin).sqrMagnitude;

                if (distanceSquared >= nearestDistanceSquared)
                {
                    continue;
                }

                nearestDistanceSquared = distanceSquared;
                nearest = enemy.transform;
            }

            // The boss is not an EnemyRuntimeController. Normal runs got away with that because a
            // boss fight always had adds to shoot at; the bossN skip arrives before any exist, and
            // the first run of it stood still for 420 s with the boss at full health.
            var boss = _waveManager != null ? _waveManager.DebugBoss : null;

            if (boss != null && boss.isActiveAndEnabled && _waveManager.State == WaveState.BossCombat)
            {
                var receiver = boss.GetComponent<Heartforge.Gameplay.Combat.CombatHitReceiver>();

                if (receiver != null && receiver.IsAlive
                    && ((Vector2)boss.transform.position - origin).sqrMagnitude < nearestDistanceSquared)
                {
                    nearest = boss.transform;
                }
            }

            return nearest;
        }

        // A stall is the single most useful thing this harness can find, because it is exactly the
        // class of bug a human reports as "I killed them and nothing happened". The signature
        // includes rounded enemy positions on purpose, so an enemy that is alive but frozen counts
        // as no progress even while the wave timer keeps ticking.
        private void DetectStall()
        {
            _stallBuilder.Length = 0;
            _stallBuilder.Append(_waveManager.State).Append('|')
                .Append(_waveManager.CurrentWaveNumber).Append('|')
                .Append(_waveManager.RemainingAliveEnemies).Append('|')
                .Append(_waveManager.RequiresIntermissionShopAction).Append('|')
                .Append(_waveManager.RequiresIntermissionTowerAction);

            var enemies = FindObjectsByType<EnemyRuntimeController>(FindObjectsSortMode.None);

            for (var index = 0; index < enemies.Length; index++)
            {
                var enemy = enemies[index];

                if (enemy == null || !enemy.isActiveAndEnabled || !enemy.IsAlive)
                {
                    continue;
                }

                var position = enemy.transform.position;
                _stallBuilder.Append('|').Append(Mathf.RoundToInt(position.x)).Append(',').Append(Mathf.RoundToInt(position.y));
            }

            // A boss fight without helpers changes nothing above for as long as it lasts; the boss's
            // health is what moves (a boss fight over 12 s used to report a false STALL).
            var boss = FindAnyObjectByType<Heartforge.Gameplay.Bosses.BossRuntimeController>();

            if (boss != null && boss.IsAlive)
            {
                _stallBuilder.Append("|boss").Append(Mathf.RoundToInt(boss.CurrentHealthNormalized * 100f));
            }

            var signature = _stallBuilder.ToString();

            if (signature != _lastStallSignature)
            {
                _lastStallSignature = signature;
                _stallTimer = 0f;
                _stallReported = false;
                return;
            }

            _stallTimer += Time.deltaTime;

            if (_stallTimer < StallSeconds || _stallReported)
            {
                return;
            }

            _stallReported = true;
            _lastReport = string.Empty;
            Debug.LogError(DebugAutopilot.LogPrefix + " STALL: nothing changed for " + StallSeconds.ToString("0")
                + "s. The state below is the evidence for whatever is wedged.");
            ReportState();
        }

        private void ReportState()
        {
            _reportBuilder.Length = 0;
            _reportBuilder.Append("stage=").Append(_waveManager.StageDataAsset != null ? _waveManager.StageDataAsset.name : "null");
            _reportBuilder.Append(" state=").Append(_waveManager.State);
            _reportBuilder.Append(" wave=").Append(_waveManager.CurrentWaveNumber).Append('/').Append(_waveManager.TotalWaveCount);
            _reportBuilder.Append(" alive=").Append(_waveManager.RemainingAliveEnemies);

            // The gates that decide whether an intermission can end at all.
            _reportBuilder.Append(" gates[shop=").Append(_waveManager.RequiresIntermissionShopAction);
            _reportBuilder.Append(" tower=").Append(_waveManager.RequiresIntermissionTowerAction).Append(']');

            _reportBuilder.Append(" loadout[").Append(DescribeLoadout()).Append(']');
            _reportBuilder.Append(" shopOpen=").Append(_shopService != null && _shopService.IsOpen);
            _reportBuilder.Append(" shopOffers=").Append(_shopService != null ? _shopService.CurrentOffers.Count : -1);
            _reportBuilder.Append(" shopCanvas=").Append(DescribePanel("ShopCanvas", "ShopScreen"));
            _reportBuilder.Append(" rewardOpen=").Append(_rewardController != null && _rewardController.IsOpen);
            _reportBuilder.Append(" towers=").Append(_towerService != null ? _towerService.BuiltTowerCount : -1);

            var arena = FindFirstObjectByType<StageArenaArtPresenter>();
            _reportBuilder.Append(" arenaSize=").Append(arena != null ? arena.ArenaSize.ToString("0.##") : "null");
            _reportBuilder.Append(" player=").Append(_playerTransform != null ? ((Vector2)_playerTransform.position).ToString("0.#") : "NULL");
            AppendEnemyPositions(_reportBuilder, arena);
            AppendHudState(_reportBuilder);

            var report = _reportBuilder.ToString();

            if (report == _lastReport)
            {
                return;
            }

            _lastReport = report;
            Debug.Log(DebugAutopilot.LogPrefix + " " + report);
        }

        private void ReportOnce(string message)
        {
            Debug.Log(DebugAutopilot.LogPrefix + " " + message);
            _lastReport = string.Empty;
            ReportState();
        }

        private static string DescribePanel(string canvasName, string rootName)
        {
            var canvas = GameObject.Find(canvasName);

            if (canvas == null)
            {
                return "NO_CANVAS";
            }

            var root = canvas.transform.Find(rootName);

            if (root == null)
            {
                return "NO_ROOT";
            }

            if (!root.gameObject.activeInHierarchy)
            {
                return "inactive";
            }

            // ShopPresenter and CardRewardPresenter hide themselves by setting CanvasGroup alpha to
            // 0, never by deactivating the object, so activeInHierarchy is true even when nothing is
            // on screen. The alpha is the only honest answer to "can the player see this".
            var canvasGroup = root.GetComponentInChildren<CanvasGroup>(true);

            if (canvasGroup == null)
            {
                return "VISIBLE(no-group)";
            }

            return canvasGroup.alpha > 0.01f ? "VISIBLE a=" + canvasGroup.alpha.ToString("0.##") : "hidden a=0";
        }

        // An enemy parked outside the boundary can never be reached or killed, which hangs the wave
        // forever on RemainingAliveEnemies. Flagging it inline is what caught that bug.
        private void AppendEnemyPositions(StringBuilder builder, StageArenaArtPresenter arena)
        {
            var enemies = FindObjectsByType<EnemyRuntimeController>(FindObjectsSortMode.None);
            var halfExtents = arena != null ? arena.ArenaSize * 0.5f : new Vector2(8f, 5f);

            builder.Append(" enemies[");

            for (var index = 0; index < enemies.Length; index++)
            {
                var enemy = enemies[index];

                if (enemy == null || !enemy.isActiveAndEnabled || !enemy.IsAlive)
                {
                    continue;
                }

                var position = (Vector2)enemy.transform.position;
                var isInside = Mathf.Abs(position.x) <= halfExtents.x && Mathf.Abs(position.y) <= halfExtents.y;
                builder.Append(enemy.name).Append('@').Append(position.ToString("0.#")).Append(isInside ? " IN" : " OUTSIDE");

                if (_playerTransform != null)
                {
                    builder.Append(" d=").Append(Vector2.Distance(position, _playerTransform.position).ToString("0.#"));
                }

                builder.Append("; ");
            }

            builder.Append(']');
        }

        // Reads the authored HUD texts straight out of the loaded HUDCanvas, which is the only way
        // to tell "the presenter never bound" apart from "the presenter bound and wrote nothing".
        private void AppendHudState(StringBuilder builder)
        {
            var hudCanvas = GameObject.Find("HUDCanvas");
            var hudRoot = hudCanvas != null ? hudCanvas.transform.Find("HUD") : null;

            if (hudRoot == null)
            {
                builder.Append(" hud=NOT_FOUND");
                return;
            }

            // "The text is right" and "the player can see it" are different claims. The shop bug
            // was a CanvasGroup at alpha 0 while every value underneath was correct, so the HUD
            // probe now reports what actually reaches the screen: canvas sort order, group alpha,
            // and whether the label's rect is inside the screen at all.
            var canvas = hudRoot.GetComponentInParent<Canvas>();
            builder.Append(" hudCanvas[order=").Append(canvas != null ? canvas.rootCanvas.sortingOrder : -999);
            builder.Append(" enabled=").Append(canvas != null && canvas.rootCanvas.enabled);

            var group = hudRoot.GetComponentInParent<CanvasGroup>();
            builder.Append(" alpha=").Append(group != null ? group.alpha.ToString("0.##") : "none");
            builder.Append(" scale=").Append(hudRoot.lossyScale.x.ToString("0.##"));
            builder.Append(']');

            AppendScreenRect(builder, hudRoot);

            builder.Append(" hud[");
            AppendHudLabel(builder, hudRoot, "PlayerHealth");
            AppendHudLabel(builder, hudRoot, "CoreHealth");
            AppendHudLabel(builder, hudRoot, "Currency");
            AppendHudLabel(builder, hudRoot, "Wave");
            builder.Append(']');
        }

        // A rect that sits outside the screen explains an invisible HUD better than any amount of
        // guessing at canvas settings.
        private static void AppendScreenRect(StringBuilder builder, Transform hudRoot)
        {
            var rect = hudRoot as RectTransform;

            if (rect == null)
            {
                builder.Append(" hudRect=NOT_RECT");
                return;
            }

            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var canvas = rect.GetComponentInParent<Canvas>();
            var camera = canvas != null && canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null
                : Camera.main;

            var min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
            var max = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
            var onScreen = max.x > 0f && max.y > 0f && min.x < Screen.width && min.y < Screen.height;

            builder.Append(" hudRect=").Append(min.ToString("0")).Append("..").Append(max.ToString("0"));
            builder.Append(onScreen ? " ONSCREEN" : " OFFSCREEN");
            builder.Append(" screen=").Append(Screen.width).Append('x').Append(Screen.height);
        }

        private static void AppendHudLabel(StringBuilder builder, Transform hudRoot, string childName)
        {
            var child = hudRoot.Find(childName);
            var text = child != null ? child.GetComponent<Text>() : null;

            builder.Append(childName).Append('=');

            if (child == null)
            {
                builder.Append("MISSING ");
                return;
            }

            if (text == null)
            {
                builder.Append("NO_TEXT ");
                return;
            }

            builder.Append('"').Append(text.text).Append("\" ");
        }

        private void Advance(Step next)
        {
            _step = next;
            _stepTimer = 0f;
        }

        // After a failed run: photograph the Run Failed overlay, confirm back to the main menu and
        // stay there long enough for [AudioProbe] to report what is still playing (playtest
        // 2026-09-22: two sounds keep playing in the menu after a death).
        private bool _afterRunShot;
        private bool _afterRunConfirmed;
        private int _afterRunPages;
        private bool _afterRunFactoryShot;
        private bool _afterRunRewardsPressed;
        private bool _afterRunRewardsShot;

        private float _afterRunTimer;

        private void TickAfterRun()
        {
            // The Run Failed overlay pauses time; this step must not.
            _afterRunTimer += Time.unscaledDeltaTime;

            if (!_afterRunShot && _afterRunTimer > 1.2f)
            {
                _afterRunShot = true;
                Shot("run_failed");
            }

            // Slice 17 P4: View / I turns to the damage split, then the Factory page, which is photographed.
            if (_afterRunPages < 2 && _afterRunTimer > 1.6f + 0.4f * _afterRunPages && _inputReader != null)
            {
                _afterRunPages++;
                _inputReader.DebugRaiseLoadout();
            }

            if (!_afterRunFactoryShot && _afterRunTimer > 2.6f)
            {
                _afterRunFactoryShot = true;
                Shot("run_summary_factory");
            }

            // Slice 17 P10: one more View / I turns to the Rewards page (the last one).
            if (!_afterRunRewardsPressed && _afterRunTimer > 2.9f && _inputReader != null)
            {
                _afterRunRewardsPressed = true;
                _inputReader.DebugRaiseLoadout();
            }

            if (!_afterRunRewardsShot && _afterRunTimer > 3.3f)
            {
                _afterRunRewardsShot = true;
                Shot("run_summary_rewards");
            }

            if (!_afterRunConfirmed && _afterRunTimer > 3.7f && _inputReader != null)
            {
                _afterRunConfirmed = true;
                // Confirm is "Try again" since 0.2.5; Cancel is "Main Menu".
                _inputReader.DebugRaiseCancel();
                Debug.Log(DebugAutopilot.LogPrefix + " left Run Failed for the main menu");
            }

            if (_afterRunTimer > 16f)
            {
                Debug.Log(DebugAutopilot.LogPrefix + " after-run observation done");
                Finish();
            }
        }

        // ---- Quest deltas (Open Topics 4) ------------------------------------------------------------
        // Every quest's progress when the run starts, compared with the end of the run: the Alloy
        // quests, the arsenal and collection quests and the stage quests count in real runs only,
        // and this is the line that shows whether they do.

        private readonly System.Collections.Generic.Dictionary<string, (int Progress, bool Done)> _questsBefore =
            new System.Collections.Generic.Dictionary<string, (int, bool)>();

        private System.Collections.Generic.IReadOnlyList<Heartforge.MetaProgression.QuestDefinition> _questCatalog;

        private Heartforge.SaveSystem.MetaProgressionSaveData ReadMetaSave()
        {
            var manager = Heartforge.SaveSystem.LocalProfileSaveManager.Instance;
            var definition = UnityEditor.AssetDatabase.LoadAssetAtPath<Heartforge.MetaProgression.MetaProgressionDefinitionData>(
                "Assets/ScriptableObjects/MetaProgression/MetaProgressionDefinition_Default.asset");

            if (manager == null || definition == null)
            {
                return null;
            }

            _questCatalog ??= Heartforge.MetaProgression.QuestLedger.BuildCatalog(definition);
            return manager.LoadMetaProgressionSaveData(definition.CreateDefaultSaveData());
        }

        private void SnapshotQuests()
        {
            _questsBefore.Clear();
            var save = ReadMetaSave();

            if (save == null || _questCatalog == null)
            {
                return;
            }

            var owner = Heartforge.MetaProgression.QuestLedger.QuestOwnerId;

            foreach (var quest in _questCatalog)
            {
                _questsBefore[quest.QuestId] = (save.GetQuestProgress(owner, quest.QuestId), save.IsQuestCompleted(owner, quest.QuestId));
            }
        }

        private void LogQuestDeltas()
        {
            var save = _questsBefore.Count > 0 ? ReadMetaSave() : null;

            if (save == null)
            {
                return;
            }

            var owner = Heartforge.MetaProgression.QuestLedger.QuestOwnerId;
            var builder = new StringBuilder(256);
            var changed = 0;

            foreach (var quest in _questCatalog)
            {
                if (!_questsBefore.TryGetValue(quest.QuestId, out var before))
                {
                    continue;
                }

                var progress = save.GetQuestProgress(owner, quest.QuestId);
                var done = save.IsQuestCompleted(owner, quest.QuestId);

                if (progress == before.Progress && done == before.Done)
                {
                    continue;
                }

                changed++;
                builder.Append(changed > 1 ? ", " : string.Empty).Append(quest.QuestId).Append(' ')
                    .Append(before.Progress).Append("->").Append(progress).Append('/').Append(quest.Target)
                    .Append(done && !before.Done ? " DONE" : string.Empty);
            }

            Debug.Log(DebugAutopilot.LogPrefix + " QUESTS " + changed + " changed of " + _questCatalog.Count + (changed > 0 ? ": " + builder : string.Empty));
        }

        // ---- Core protection probe (CORE_PROTECTION_FEEL_2026-10-07) --------------------------------

        private bool _coreProbeStarted;
        private readonly System.Collections.Generic.HashSet<string> _coreShotsTaken = new System.Collections.Generic.HashSet<string>();
        private readonly System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, float>> _coreShotQueue
            = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<string, float>>();
        private int _coreSeenEdgePulses;
        private int _coreSeenGuardPulses;
        private int _coreSeenIntercepts;
        private int _coreSeenHurtLines;
        private bool _coreCarrySet;
        private int _coreLoweredForWave;
        private bool _corePulseChecked;

        private static bool IsCoreProbe => SessionState.GetBool(DebugAutopilot.CoreTestSessionKey, false);

        private void TickCoreProbe()
        {
            if (!IsCoreProbe || _waveManager == null)
            {
                // Statics: never let a probe's raised Guard or pretended camera leak into a later run.
                Heartforge.Gameplay.Combat.CoreGuardController.DebugForceGuard = false;
                Heartforge.UI.Gameplay.CoreThreatPresenter.DebugForceOffscreen = false;
                return;
            }

            if (!_coreProbeStarted)
            {
                _coreProbeStarted = true;
                Heartforge.Gameplay.Waves.CoreDefenseDirector.DebugCoreHits = 0;
                Heartforge.Gameplay.Waves.CoreDefenseDirector.DebugHitCues = 0;
                Heartforge.Gameplay.Waves.CoreDefenseDirector.DebugIntercepts = 0;
                Heartforge.Gameplay.Waves.CoreDefenseDirector.DebugInterceptScrap = 0;
                Heartforge.Gameplay.Waves.CoreDefenseDirector.DebugUntouchedWaves = 0;
                Heartforge.Gameplay.Waves.CoreDefenseDirector.DebugUntouchedScrap = 0;
                Heartforge.UI.Gameplay.CoreThreatPresenter.DebugLineActivations = 0;
                Heartforge.UI.Gameplay.CoreThreatPresenter.DebugMaxLinesAtOnce = 0;
                Heartforge.UI.Gameplay.CoreThreatPresenter.DebugEdgePulses = 0;
                Heartforge.UI.Gameplay.CoreThreatPresenter.DebugAlertSeconds = 0f;
                Heartforge.UI.Gameplay.CoreThreatPresenter.DebugCoreOffscreenSeconds = 0f;
                Heartforge.UI.Gameplay.CoreThreatPresenter.DebugMaxDangerState = 0;
                Heartforge.Story.StoryDirector.DebugHurtLines = 0;
                Heartforge.Gameplay.Combat.CoreGuardController.DebugBlockedHits = 0;
                Heartforge.Gameplay.Combat.CoreGuardController.DebugPulses = 0;
                Heartforge.Gameplay.Combat.CoreGuardController.DebugPulseEnemiesReached = 0;
                Debug.Log(DebugAutopilot.LogPrefix + " CORE probe started");
            }

            var state = _waveManager.State;
            var fighting = state == WaveState.Combat || state == WaveState.BossCombat;
            var wave = _waveManager.CurrentWaveNumber;

            // The Guard held up in waves 2 to 4 of the first stage, so blocked hits charge it.
            Heartforge.Gameplay.Combat.CoreGuardController.DebugForceGuard = fighting && _waveManager.StageIndex == 1 && wave >= 2 && wave <= 4;

            // The edge alert in waves 3 and 4: the camera never loses the Core, so the probe pretends it did.
            Heartforge.UI.Gameplay.CoreThreatPresenter.DebugForceOffscreen = fighting && _waveManager.StageIndex == 1 && (wave == 3 || wave == 4);

            if (Heartforge.UI.Gameplay.CoreThreatPresenter.DebugAlertSeconds > 0.3f)
            {
                QueueCoreShot("core_edge_alert", 0f);
            }

            // A strong profile keeps the Core near full, so the probe lowers it - a restore, not a
            // hit - at the start of waves 4 and 5; the next real hit then speaks the hurt lines and
            // the glow shows amber and red.
            if (!SessionState.GetBool(DebugAutopilot.GodModeSessionKey, false) && state == WaveState.Combat && _waveManager.StageIndex == 1
                && (wave == 4 || wave == 5) && _coreLoweredForWave != wave)
            {
                _coreLoweredForWave = wave;
                var lowered = Heartforge.Gameplay.Combat.CoreController.Active;

                if (lowered != null && lowered.HitReceiver != null)
                {
                    lowered.HitReceiver.RestoreHealthNormalized(wave == 4 ? 0.48f : 0.27f);
                    Debug.Log(DebugAutopilot.LogPrefix + " CORE set the Core to " + (wave == 4 ? "48%" : "27%") + " for the danger glow and hurt lines");
                }
            }

            // God mode never lets the Core be hit; to see the carried integrity, the Stage 1 boss
            // sets it to 74% once (a restore, not damage, so no hit fires).
            if (SessionState.GetBool(DebugAutopilot.GodModeSessionKey, false) && !_coreCarrySet && state == WaveState.BossCombat && _waveManager.StageIndex == 1)
            {
                _coreCarrySet = true;
                var core = Heartforge.Gameplay.Combat.CoreController.Active;

                if (core != null && core.HitReceiver != null)
                {
                    core.HitReceiver.RestoreHealthNormalized(0.74f);
                    Debug.Log(DebugAutopilot.LogPrefix + " CORE set the Core to 74% for the carry banner");
                }
            }

            // The first real guard pulse fired into empty air (ranged enemies hit from outside its 4
            // units), so the overlap is checked on its own: the same Release, no damage, no shove,
            // the first time an enemy stands within 3.5 units of the Core.
            if (!_corePulseChecked && state == WaveState.Combat && Heartforge.Gameplay.Combat.CoreController.Active != null)
            {
                var coreAt = (Vector2)Heartforge.Gameplay.Combat.CoreController.Active.transform.position;

                foreach (var enemy in FindObjectsByType<Heartforge.Gameplay.Enemies.EnemyRuntimeController>(FindObjectsSortMode.None))
                {
                    if (enemy != null && enemy.IsAlive && ((Vector2)enemy.transform.position - coreAt).sqrMagnitude <= 3.5f * 3.5f)
                    {
                        _corePulseChecked = true;
                        var reached = Heartforge.Gameplay.Combat.CoreShockwave.Release(gameObject, coreAt, 4f, 0f, 0f, "probe_pulse_check");
                        Debug.Log(DebugAutopilot.LogPrefix + " CORE pulse check: an enemy " + Vector2.Distance(enemy.transform.position, coreAt).ToString("0.0")
                            + " from the Core, the pulse reached " + reached);
                        break;
                    }
                }
            }

            if (Heartforge.UI.Gameplay.CoreThreatPresenter.LiveLineCount >= 2)
            {
                QueueCoreShot("core_threat_lines", 0f);
            }

            if (Heartforge.UI.Gameplay.CoreThreatPresenter.DebugEdgePulses > _coreSeenEdgePulses)
            {
                _coreSeenEdgePulses = Heartforge.UI.Gameplay.CoreThreatPresenter.DebugEdgePulses;
                QueueCoreShot("core_edge_pulse", 0.05f);
            }

            if (Heartforge.UI.Gameplay.CoreThreatPresenter.DebugDangerState == 1)
            {
                QueueCoreShot("core_danger_amber", 0.4f);
            }
            else if (Heartforge.UI.Gameplay.CoreThreatPresenter.DebugDangerState == 2)
            {
                QueueCoreShot("core_danger_red", 0.4f);
            }

            if (Heartforge.Gameplay.Combat.CoreGuardController.DebugPulses > _coreSeenGuardPulses)
            {
                _coreSeenGuardPulses = Heartforge.Gameplay.Combat.CoreGuardController.DebugPulses;
                Debug.Log(DebugAutopilot.LogPrefix + " CORE guard pulse " + _coreSeenGuardPulses + " reached "
                    + Heartforge.Gameplay.Combat.CoreGuardController.DebugPulseEnemiesReached + " enemies so far");
                QueueCoreShot("core_guard_pulse", 0.06f);
            }

            if (Heartforge.Gameplay.Waves.CoreDefenseDirector.DebugIntercepts > _coreSeenIntercepts)
            {
                _coreSeenIntercepts = Heartforge.Gameplay.Waves.CoreDefenseDirector.DebugIntercepts;
                QueueCoreShot("core_intercept", 0.08f);
            }

            if (Heartforge.Story.StoryDirector.DebugHurtLines > _coreSeenHurtLines)
            {
                _coreSeenHurtLines = Heartforge.Story.StoryDirector.DebugHurtLines;
                Debug.Log(DebugAutopilot.LogPrefix + " CORE hurt line " + _coreSeenHurtLines + " at Core " + ResolveCoreHealth());
                QueueCoreShot("core_hurt_line_" + _coreSeenHurtLines, 0.9f);
            }

            // One capture per frame: ScreenCapture keeps only the last of a frame.
            for (var index = 0; index < _coreShotQueue.Count; index++)
            {
                if (Time.unscaledTime >= _coreShotQueue[index].Value)
                {
                    var name = _coreShotQueue[index].Key;
                    _coreShotQueue.RemoveAt(index);
                    Shot(name);
                    break;
                }
            }
        }

        private void QueueCoreShot(string name, float delay)
        {
            if (_coreShotsTaken.Add(name))
            {
                _coreShotQueue.Add(new System.Collections.Generic.KeyValuePair<string, float>(name, Time.unscaledTime + delay));
            }
        }

        private void LogCoreWave(string label)
        {
            if (!IsCoreProbe || _waveManager == null)
            {
                return;
            }

            var defense = _waveManager.CoreDefense;
            var clear = defense != null ? defense.LastWaveClear : default;

            // The wave banner after an untouched wave, and the first banner of a new stage.
            if (label == "Reward" && clear.Untouched)
            {
                QueueCoreShot("core_untouched_banner", 0.15f);
            }

            if (label == "Combat" && _waveManager.StageIndex > 1 && _waveManager.CurrentWaveNumber == 1)
            {
                QueueCoreShot("core_stage_carry", 0.1f);
            }

            var guard = FindFirstObjectByType<Heartforge.Gameplay.Combat.CoreGuardController>();
            Debug.Log(DebugAutopilot.LogPrefix + " CORE " + label + " stage=" + _waveManager.StageIndex + " wave=" + _waveManager.CurrentWaveNumber
                + " coreHp=" + ResolveCoreHealth()
                + " hits=" + Heartforge.Gameplay.Waves.CoreDefenseDirector.DebugCoreHits
                + " hitCues=" + Heartforge.Gameplay.Waves.CoreDefenseDirector.DebugHitCues
                + " edgePulses=" + Heartforge.UI.Gameplay.CoreThreatPresenter.DebugEdgePulses
                + " lines=" + Heartforge.UI.Gameplay.CoreThreatPresenter.DebugLineActivations
                + " maxLines=" + Heartforge.UI.Gameplay.CoreThreatPresenter.DebugMaxLinesAtOnce
                + " danger=" + Heartforge.UI.Gameplay.CoreThreatPresenter.DebugDangerState
                + "/" + Heartforge.UI.Gameplay.CoreThreatPresenter.DebugMaxDangerState
                + " hurtLines=" + Heartforge.Story.StoryDirector.DebugHurtLines
                + " blocked=" + Heartforge.Gameplay.Combat.CoreGuardController.DebugBlockedHits
                + " charge=" + (guard != null ? guard.Charge : -1)
                + " guardPulses=" + Heartforge.Gameplay.Combat.CoreGuardController.DebugPulses
                + " intercepts=" + Heartforge.Gameplay.Waves.CoreDefenseDirector.DebugIntercepts
                + "/" + Heartforge.Gameplay.Waves.CoreDefenseDirector.DebugInterceptScrap + "s"
                + " untouched=" + Heartforge.Gameplay.Waves.CoreDefenseDirector.DebugUntouchedWaves
                + "/" + Heartforge.Gameplay.Waves.CoreDefenseDirector.DebugUntouchedScrap + "s"
                + " streak=" + (defense != null ? defense.UntouchedStreak : -1)
                + " lastClear=" + (clear.Untouched ? "untouched x" + clear.Streak + " +" + clear.Scrap : "hit")
                + " offscreen=" + Heartforge.UI.Gameplay.CoreThreatPresenter.DebugCoreOffscreenSeconds.ToString("0.0") + "s"
                + " alert=" + Heartforge.UI.Gameplay.CoreThreatPresenter.DebugAlertSeconds.ToString("0.0") + "s"
                + " scrap=" + (FindFirstObjectByType<Heartforge.Gameplay.Resources.ResourceWalletService>() is Heartforge.Gameplay.Resources.ResourceWalletService wallet ? wallet.CurrentAmount : -1));
        }

        // ---- Steam screenshots and trailer frames (2026-10-07) ---------------------------------------

        private bool _titleShotTaken;
        private bool _menuShotTaken;
        private bool _logoShotTaken;
        private float _nextSteamShot = 8f;
        private readonly System.Collections.Generic.Dictionary<int, int> _steamShotsPerStage = new System.Collections.Generic.Dictionary<int, int>();
        private readonly System.Collections.Generic.Dictionary<int, int> _trailerSegmentsPerStage = new System.Collections.Generic.Dictionary<int, int>();
        private bool _recording;
        private int _segmentIndex;
        private int _lastBossClipStage = -1;
        private string _trailerFolder;

        private readonly System.Collections.Generic.HashSet<string> _artShots = new System.Collections.Generic.HashSet<string>();

        // The first Saboteur, Splitter and Mortar shell (past a third of its windup) well inside the
        // view, each stage: an ART line with its place in the picture, its turn, its heading and drawn width.
        private bool TryArtShot(int stage)
        {
            var camera = Camera.main;

            if (camera == null)
            {
                return false;
            }

            foreach (var enemy in FindObjectsByType<EnemyRuntimeController>(FindObjectsSortMode.None))
            {
                var id = enemy != null && enemy.IsAlive && enemy.Data != null ? enemy.Data.EnemyId : null;

                if ((id == "enemy_saboteur" || id == "enemy_splitter") && ArtShot(stage, id.Substring(6), enemy.transform, camera))
                {
                    return true;
                }
            }

            var root = Heartforge.Gameplay.Enemies.EnemyMarks.ExistingRoot;

            for (var index = 0; root != null && index < root.childCount; index++)
            {
                var shell = root.GetChild(index);

                if (shell.name == "BossMarkShell" && shell.gameObject.activeInHierarchy && DrawnWidth(shell) < 1.45f && ArtShot(stage, "shell", shell, camera))
                {
                    return true;
                }
            }

            return false;
        }

        private bool ArtShot(int stage, string kind, Transform target, Camera camera)
        {
            var viewport = camera.WorldToViewportPoint(target.position);

            if (viewport.x < 0.15f || viewport.x > 0.85f || viewport.y < 0.15f || viewport.y > 0.85f || !_artShots.Add(stage + kind))
            {
                return false;
            }

            var body = target.GetComponent<Rigidbody2D>();
            var heading = body != null && body.linearVelocity.sqrMagnitude > 0.01f ? Vector2.SignedAngle(Vector2.right, body.linearVelocity).ToString("0") : "-";
            Debug.Log(DebugAutopilot.LogPrefix + " ART " + kind + " stage" + stage + " at (" + Mathf.RoundToInt(viewport.x * Screen.width) + ","
                + Mathf.RoundToInt((1f - viewport.y) * Screen.height) + ") rot=" + target.eulerAngles.z.ToString("0") + " heading=" + heading
                + " drawn=" + DrawnWidth(target).ToString("0.00"));
            Shot("p12_s" + stage + "_" + kind);
            return true;
        }

        private static float DrawnWidth(Transform target)
        {
            var renderer = target.GetComponent<SpriteRenderer>();
            return renderer != null && renderer.sprite != null ? renderer.sprite.bounds.size.x * Mathf.Abs(target.lossyScale.x) : 0f;
        }

        private void TickCaptureSession()
        {
            if (!DebugAutopilot.IsCaptureSession || _waveManager == null)
            {
                return;
            }

            var stage = _waveManager.StageIndex;
            var alive = FindObjectsByType<Heartforge.Gameplay.Enemies.EnemyRuntimeController>(FindObjectsSortMode.None).Length;
            var inCombat = _waveManager.State == WaveState.Combat;

            // Slice 17 P12: one shot a stage of each new enemy sprite, taken alone in its frame.
            if (SessionState.GetBool(DebugAutopilot.SteamShotsSessionKey, false) && inCombat && TryArtShot(stage))
            {
                return;
            }

            // A busy moment of every stage: at least six enemies on screen, three shots a stage.
            if (SessionState.GetBool(DebugAutopilot.SteamShotsSessionKey, false) && inCombat && alive >= 6 && _elapsed >= _nextSteamShot)
            {
                _steamShotsPerStage.TryGetValue(stage, out var taken);

                if (taken < 3)
                {
                    _steamShotsPerStage[stage] = taken + 1;
                    _nextSteamShot = _elapsed + 9f;
                    Shot("steam_s" + stage + "_combat" + (taken + 1));
                }
            }

            if (!SessionState.GetBool(DebugAutopilot.TrailerSessionKey, false) || _recording)
            {
                return;
            }

            // Two five-second combat clips a stage, and the first seven seconds of every boss.
            if (_waveManager.State == WaveState.BossCombat && _lastBossClipStage != stage)
            {
                _lastBossClipStage = stage;
                StartCoroutine(RecordSegment("s" + stage + "_boss", 7f));
                return;
            }

            _trailerSegmentsPerStage.TryGetValue(stage, out var segments);

            if (inCombat && alive >= 5 && segments < 2 && _elapsed >= _nextSteamShot)
            {
                _trailerSegmentsPerStage[stage] = segments + 1;
                _nextSteamShot = _elapsed + 20f;
                StartCoroutine(RecordSegment("s" + stage + "_combat" + (segments + 1), 5f));
            }
        }

        // 30 fps whatever the editor manages in real time: captureFramerate steps game time by a
        // fixed 1/30 s per frame, so a slow JPEG encode stretches the wall clock, not the clip.
        private System.Collections.IEnumerator RecordSegment(string tag, float seconds)
        {
            _recording = true;
            _trailerFolder ??= System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "Temp", "Trailer",
                System.DateTime.Now.ToString("yyyyMMdd_HHmmss")));
            var folder = System.IO.Path.Combine(_trailerFolder, (++_segmentIndex).ToString("00") + "_" + tag);
            System.IO.Directory.CreateDirectory(folder);
            var frames = Mathf.RoundToInt(seconds * 30f);
            Time.captureFramerate = 30;
            Debug.Log(DebugAutopilot.LogPrefix + " TRAILER recording " + tag + " (" + frames + " frames) to " + folder);

            for (var frame = 0; frame < frames; frame++)
            {
                yield return new WaitForEndOfFrame();
                var texture = ScreenCapture.CaptureScreenshotAsTexture();
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, "f" + frame.ToString("00000") + ".jpg"), texture.EncodeToJPG(90));
                Destroy(texture);
            }

            Time.captureFramerate = 0;
            _recording = false;
            Debug.Log(DebugAutopilot.LogPrefix + " TRAILER done " + tag);
        }

        // ---- Campaign (Open Topics 3.1) -------------------------------------------------------------

        private bool _campaignPrepared;
        private int _setsShotStep;
        private bool _tutorialOffered;
        private bool _tutorialRowPicked;
        private bool _beatShotTaken;
        private bool _beatWasShowing;
        private int _beatIndex;
        private bool _campaignCaptured;
        private readonly StringBuilder _campaignBossTimes = new StringBuilder(64);
        private readonly int[] _weaponRaritiesOffered = new int[4];

        // Run 1 wipes Profile 2 so the numbers are a new player's; every run marks the tutorial
        // seen, because a fresh profile's New Run panel offers the tutorial as its first row and
        // the campaign measures real runs.
        private void PrepareCampaignRun()
        {
            var index = SessionState.GetInt(DebugAutopilot.CampaignIndexSessionKey, 0);

            if (index == 0)
            {
                Heartforge.SaveSystem.ProfileSelection.DeleteProfile(Heartforge.SaveSystem.ProfileSelection.ActiveIndex);
                Debug.Log(DebugAutopilot.LogPrefix + " CAMPAIGN wiped profile " + Heartforge.SaveSystem.ProfileSelection.ActiveIndex + " for a fresh start");
            }

            var service = FindFirstObjectByType<Heartforge.MetaProgression.MetaProgressionService>();

            if (service != null)
            {
                service.SetHasSeenTutorial(true);

                if (index > 0)
                {
                    CampaignSpend(service);
                }

                var save = service.SaveData;
                Debug.Log(DebugAutopilot.LogPrefix + " CAMPAIGN run " + (index + 1) + " starts at level " + save.Level + " (" + save.Experience + " xp)"
                    + " paragon=" + save.ParagonLevel + " alloy=" + save.AlloyBalance + " sp=" + save.SkillPointsAvailable);
            }
        }

        // Open Topics 5 (a), 2026-10-07: between runs the campaign spends what it earned, as a player
        // would - every Skill Point on the cheapest node it can buy, every Alloy on the cheapest
        // upgrade of its start weapon and then of the towers. A fixed, simple policy: the point is a
        // profile that grows from run to run, not an optimal one.
        private static void CampaignSpend(Heartforge.MetaProgression.MetaProgressionService service)
        {
            var save = service.SaveData;
            var definition = service.DefinitionData;
            var tree = definition != null ? definition.FindSkillTree(save.SelectedCharacterId) : null;
            var nodes = 0;
            var upgrades = 0;

            while (tree != null && tree.Branches != null)
            {
                var bestCost = int.MaxValue;
                System.Func<bool> bestPurchase = null;

                foreach (var branch in tree.Branches)
                {
                    foreach (var key in branch.KeyNodes)
                    {
                        if (Heartforge.MetaProgression.SkillTreeRules.ResolveKeyNodeState(save, tree, branch, key) == Heartforge.MetaProgression.SkillNodeState.Available && key.Cost < bestCost)
                        {
                            var b = branch;
                            var k = key;
                            bestCost = key.Cost;
                            bestPurchase = () => Heartforge.MetaProgression.SkillTreeRules.TryPurchaseKeyNode(save, tree, b, k);
                        }

                        foreach (var sub in key.SubNodes)
                        {
                            if (Heartforge.MetaProgression.SkillTreeRules.ResolveSubNodeState(save, tree, key, sub) == Heartforge.MetaProgression.SkillNodeState.Available && sub.CostPerRank < bestCost)
                            {
                                var k = key;
                                var n = sub;
                                bestCost = sub.CostPerRank;
                                bestPurchase = () => Heartforge.MetaProgression.SkillTreeRules.TryPurchaseSubNode(save, tree, k, n);
                            }
                        }
                    }
                }

                if (bestPurchase == null || bestCost > save.SkillPointsAvailable || !bestPurchase())
                {
                    break;
                }

                nodes++;
            }

            var tracks = definition != null && definition.UpgradeCatalog != null ? definition.UpgradeCatalog.Tracks : null;
            var weaponId = string.IsNullOrEmpty(save.PreferredStartWeaponId) ? "weapon_rapid" : save.PreferredStartWeaponId;
            var weapon = definition != null && definition.UpgradeWeapons != null ? definition.UpgradeWeapons.FindById(weaponId) : null;

            while (tracks != null)
            {
                var bestCost = int.MaxValue;
                Heartforge.MetaProgression.UpgradeTrackData bestTrack = null;
                var bestItem = string.Empty;

                foreach (var track in tracks)
                {
                    if (track == null)
                    {
                        continue;
                    }

                    if (track.AppliesTo == Heartforge.MetaProgression.UpgradeTargetKind.Weapon && weapon != null
                        && Heartforge.MetaProgression.UpgradeRules.IsTrackApplicable(track, weapon)
                        && Heartforge.MetaProgression.UpgradeRules.Evaluate(save, track, weapon.WeaponId, true) == Heartforge.MetaProgression.UpgradePurchaseResult.Purchased)
                    {
                        var cost = track.CostForRank(save.GetUpgradeRank(weapon.WeaponId, (int)track.Stat) + 1);

                        if (cost < bestCost)
                        {
                            bestCost = cost;
                            bestTrack = track;
                            bestItem = weapon.WeaponId;
                        }
                    }

                    if (track.AppliesTo == Heartforge.MetaProgression.UpgradeTargetKind.Tower && definition.UpgradeTowers != null)
                    {
                        foreach (var tower in definition.UpgradeTowers.Towers)
                        {
                            if (tower != null && Heartforge.MetaProgression.UpgradeRules.Evaluate(save, track, tower.TowerId, service.IsTowerUnlocked(tower)) == Heartforge.MetaProgression.UpgradePurchaseResult.Purchased)
                            {
                                var cost = track.CostForRank(save.GetUpgradeRank(tower.TowerId, (int)track.Stat) + 1);

                                if (cost < bestCost)
                                {
                                    bestCost = cost;
                                    bestTrack = track;
                                    bestItem = tower.TowerId;
                                }
                            }
                        }
                    }
                }

                if (bestTrack == null || Heartforge.MetaProgression.UpgradeRules.TryPurchase(save, bestTrack, bestItem, true) != Heartforge.MetaProgression.UpgradePurchaseResult.Purchased)
                {
                    break;
                }

                upgrades++;
            }

            service.Commit();
            Debug.Log(DebugAutopilot.LogPrefix + " CAMPAIGN spent between runs: " + nodes + " node rank(s), " + upgrades + " upgrade(s); left sp="
                + save.SkillPointsAvailable + " alloy=" + save.AlloyBalance);
        }

        private void CaptureCampaignRun(string outcome)
        {
            if (!DebugAutopilot.IsCampaign || _campaignCaptured || _waveManager == null)
            {
                return;
            }

            _campaignCaptured = true;
            var index = SessionState.GetInt(DebugAutopilot.CampaignIndexSessionKey, 0);
            var line = "run " + (index + 1) + ": " + outcome
                + " stage " + _waveManager.StageIndex + " wave " + _waveManager.CurrentWaveNumber
                + " time " + _elapsed.ToString("0") + "s"
                + " xp +" + Heartforge.MetaProgression.MetaRewardLedger.RunExperience
                + " levels +" + Heartforge.MetaProgression.MetaRewardLedger.RunLevelsGained
                + " sp +" + Heartforge.MetaProgression.MetaRewardLedger.RunSkillPoints
                + " alloy +" + Heartforge.MetaProgression.MetaRewardLedger.RunAlloy
                + " bosses[" + _campaignBossTimes + "]"
                + " weaponOffers[C" + _weaponRaritiesOffered[0] + " R" + _weaponRaritiesOffered[1] + " E" + _weaponRaritiesOffered[2] + " L" + _weaponRaritiesOffered[3] + "] " + DescribeRarityRolls()
                + " loadout " + DescribeLoadout();
            Debug.Log(DebugAutopilot.LogPrefix + " CAMPAIGN " + line);
            var results = SessionState.GetString(DebugAutopilot.CampaignResultsSessionKey, string.Empty);
            SessionState.SetString(DebugAutopilot.CampaignResultsSessionKey, results + (results.Length > 0 ? "\n" : string.Empty) + line);
        }

        private void QueueNextCampaignRun()
        {
            if (!DebugAutopilot.IsCampaign)
            {
                return;
            }

            if (!_campaignCaptured)
            {
                CaptureCampaignRun("unfinished (" + _step + ")");
            }

            var index = SessionState.GetInt(DebugAutopilot.CampaignIndexSessionKey, 0) + 1;
            var total = SessionState.GetInt(DebugAutopilot.CampaignRunsSessionKey, 0);
            SessionState.SetInt(DebugAutopilot.CampaignIndexSessionKey, index);

            if (index < total)
            {
                DebugAutopilot.QueueRequest("campaign-next");
                return;
            }

            Debug.Log(DebugAutopilot.LogPrefix + " CAMPAIGN DONE (" + total + " runs)\n" + SessionState.GetString(DebugAutopilot.CampaignResultsSessionKey, string.Empty));
            SessionState.SetInt(DebugAutopilot.CampaignRunsSessionKey, 0);
        }

        // ---- Class variant (CHARACTER_CLASSES_2026-09-30) ------------------------------------------

        private bool _classSelected;
        private bool _classShotTaken;
        private float _overchargeCooldown = 4f;
        private float _overchargeAttempt;
        private int _overchargeSeen;
        private int _shockwaveSeen;
        private bool _classShotInRun;

        private static string ClassTestId => SessionState.GetString(DebugAutopilot.ClassTestSessionKey, string.Empty);

        // Selects the class on the test profile before New Run is confirmed. The unlock rules are
        // bypassed for the session, so a fresh profile can play a late class.
        private void ApplyClassTest()
        {
            var classId = ClassTestId;
            Heartforge.MetaProgression.CharacterUnlockRules.DebugUnlockAll = classId.Length > 0;

            // No class asked for: the Vanguard, so a plain run measures the same class every time
            // instead of whichever one the last class probe left selected on the test profile.
            if (classId.Length == 0)
            {
                classId = Heartforge.SaveSystem.MetaProgressionSaveData.DefaultCharacterId;
            }

            var service = FindFirstObjectByType<Heartforge.MetaProgression.MetaProgressionService>();
            var definition = service != null ? service.DefinitionData : null;

            if (service == null || definition == null || definition.FindCharacter(classId) == null || definition.FindCharacter(classId).CharacterId != classId)
            {
                Debug.LogWarning(DebugAutopilot.LogPrefix + " CLASS '" + classId + "' is not in the class catalogue.");
                return;
            }

            service.SaveData.SetSelectedCharacterId(classId);

            if (SessionState.GetBool(DebugAutopilot.ClassNodeSessionKey, false))
            {
                BuyClassEndNode(service, definition.FindSkillTree(classId));
            }

            service.Commit();
            Debug.Log(DebugAutopilot.LogPrefix + " CLASS selected: " + classId);
        }

        // The end node of the class's own heavy branch: the branch's last key node. Bought the way a
        // player would - key nodes in order, sub-nodes where the branch spend is short - so the rules'
        // prerequisites and the 26 SP requirement are exercised too.
        private static void BuyClassEndNode(Heartforge.MetaProgression.MetaProgressionService service, Heartforge.MetaProgression.SkillTreeDefinitionData tree)
        {
            var save = service.SaveData;
            Heartforge.MetaProgression.SkillBranchData branch = null;
            Heartforge.MetaProgression.SkillKeyNodeData endNode = null;

            foreach (var candidate in tree != null ? tree.Branches : System.Array.Empty<Heartforge.MetaProgression.SkillBranchData>())
            {
                var last = candidate.KeyNodes.Length > 0 ? candidate.KeyNodes[candidate.KeyNodes.Length - 1] : null;

                if (last != null && last.Effects.Length > 0 && last.Effects[0].Target >= Heartforge.MetaProgression.SkillEffectTarget.ClassTowerPads)
                {
                    branch = candidate;
                    endNode = last;
                }
            }

            if (endNode == null)
            {
                Debug.LogWarning(DebugAutopilot.LogPrefix + " CLASS NODE: this class has no end node");
                return;
            }

            service.DebugGrant(80, 0);
            var bought = 0;

            for (var step = 0; step < 200 && save.GetSkillNodeRank(tree.CharacterId, endNode.NodeId) == 0; step++)
            {
                var progress = false;

                foreach (var keyNode in branch.KeyNodes)
                {
                    if (Heartforge.MetaProgression.SkillTreeRules.TryPurchaseKeyNode(save, tree, branch, keyNode))
                    {
                        progress = true;
                        break;
                    }
                }

                for (var key = 0; !progress && key < branch.KeyNodes.Length; key++)
                {
                    foreach (var subNode in branch.KeyNodes[key].SubNodes)
                    {
                        if (Heartforge.MetaProgression.SkillTreeRules.TryPurchaseSubNode(save, tree, branch.KeyNodes[key], subNode))
                        {
                            progress = true;
                            break;
                        }
                    }
                }

                if (!progress)
                {
                    break;
                }

                bought++;
            }

            Debug.Log(DebugAutopilot.LogPrefix + " CLASS NODE bought " + endNode.NodeId + " rank=" + save.GetSkillNodeRank(tree.CharacterId, endNode.NodeId)
                + " after " + bought + " purchases, branch " + branch.BranchId + " spend=" + Heartforge.MetaProgression.SkillTreeRules.ResolveBranchSpend(save, tree, branch)
                + " SP left=" + save.SkillPointsAvailable);
        }

        private void LogClassState(string state)
        {
            if (ClassTestId.Length == 0)
            {
                return;
            }

            var character = CharacterEffects.Character;
            var snapshot = Heartforge.MetaProgression.RunProgressionSnapshot.Current;
            var player = _playerCombat;
            var body = player != null ? player.GetComponent<SpriteRenderer>() : null;
            Debug.Log(DebugAutopilot.LogPrefix + " CLASS " + state
                + " class=" + (character != null ? character.CharacterId : "none")
                + " snapshot=" + snapshot.CharacterId
                + " power=" + CharacterEffects.SignaturePower.ToString("0.00")
                + " setDiscount=" + CharacterEffects.SetBonusCopyDiscount
                + " setTiers=" + (player != null ? player.Loadout.ActiveSetBonusTierCount : -1)
                + " aura=" + CharacterEffects.TowerAuraRate.ToString("0.00")
                + " overcharges=" + CharacterSignatureRuntime.DebugOverchargeCount
                + " scrapX=" + CharacterEffects.ScrapDropMultiplier.ToString("0.0")
                + " hoard=" + CharacterEffects.HoardDamageMultiplier.ToString("0.00")
                + " magnet=" + (FindFirstObjectByType<Heartforge.Gameplay.Resources.ResourceWalletService>() != null
                    ? FindFirstObjectByType<Heartforge.Gameplay.Resources.ResourceWalletService>().AutoPickupRange.ToString("0.0") : "?")
                + " chainTier=" + (FindFirstObjectByType<Heartforge.Gameplay.Factory.FactoryService>() != null
                    ? FindFirstObjectByType<Heartforge.Gameplay.Factory.FactoryService>().HighestChainTier.ToString() : "?")
                + " tethered=" + CharacterEffects.IsTethered
                + " shockwaves=" + CharacterSignatureRuntime.DebugShockwaveCount
                + " statusX=" + CharacterEffects.StatusDurationMultiplier.ToString("0.00")
                + " contagion=" + CharacterEffects.ContagionRadius.ToString("0.0") + " spreads=" + CombatHitReceiver.DebugContagionSpreads + " poisonDmg=" + _poisonDamage.ToString("0.0")
                + " extraPads=" + CharacterEffects.ExtraTowerPads + " rerollInterest=" + CharacterEffects.HasRerollInterest
                + " arcsPoisonFirst=" + CharacterEffects.ShockSeeksPoison + " poisonFirstArcs=" + CombatHitReceiver.DebugPoisonFirstArcs + " reordered=" + CombatHitReceiver.DebugPoisonReorders
                + " health=" + (player != null ? player.MaxHealth.ToString("0.0") : "?")
                + " tint=" + (body != null ? ColorUtility.ToHtmlStringRGB(body.color) : "?"));

            // Not now: the gates shot is taken on this same frame, and ScreenCapture keeps only the
            // last capture of a frame.
            if (!_classShotInRun && state == WaveState.Combat.ToString())
            {
                _classShotInRun = true;
                _classShotAt = Time.time + 3f;
            }
        }

        private float _classShotAt = -1f;

        // ---- Class end nodes (owner 2026-12-06, `class <id> node`) --------------------------------

        private int _nodePadStage = -1;
        private bool _nodeRewardSeen;
        private bool _nodeRerolled;
        private float _nodeShotTimer = -1f;
        private string _nodeShotName;

        private void TickClassNodeProbe()
        {
            if (!SessionState.GetBool(DebugAutopilot.ClassNodeSessionKey, false) || _waveManager == null)
            {
                return;
            }

            if (TickShotTimer(ref _nodeShotTimer))
            {
                Shot(_nodeShotName);
                return;
            }

            var state = _waveManager.State;

            // Engineer: at the first intermission of each stage, every free pad gets a free kit tower,
            // then one more is tried - it must fail, since every pad is taken.
            if (CharacterEffects.ExtraTowerPads > 0 && state == WaveState.Intermission && _nodePadStage != _waveManager.StageIndex && _towerService != null)
            {
                _nodePadStage = _waveManager.StageIndex;
                var towerId = CharacterEffects.Character != null ? CharacterEffects.Character.StartingTowerId : string.Empty;
                var placed = 0;

                for (var guard = 0; guard < 16 && _towerService.TryPlaceKitTower(towerId, _playerTransform != null ? _playerTransform.position : Vector3.zero); guard++)
                {
                    placed++;
                }

                Debug.Log(DebugAutopilot.LogPrefix + " CLASS NODE engineer stage=" + _waveManager.StageIndex + " pads=" + _towerService.SlotCount
                    + " normalPads=" + Heartforge.Gameplay.Shared.ArenaLayoutRuntime.ActivePadCount + " placed=" + placed
                    + " built=" + _towerService.BuiltTowerCount + " oneMore=" + _towerService.TryPlaceKitTower(towerId, Vector3.zero));
                _nodeShotName = "stage" + _waveManager.StageIndex + "_class_node_engineer";
                _nodeShotTimer = 0.4f;
                return;
            }

            if (state != WaveState.Reward || _rewardController == null || _rewardController.Cards == null || !CharacterEffects.HasRerollInterest)
            {
                _nodeRewardSeen = false;
                _nodeRerolled = false;
                return;
            }

            var cards = _rewardController.Cards;
            var wallet = FindFirstObjectByType<Heartforge.Gameplay.Resources.ResourceWalletService>();

            // Salvager, first frame of a reward: the free rerolls used up (through LB, as a player
            // would), so the reward shot shows the price.
            if (!_nodeRewardSeen)
            {
                _nodeRewardSeen = true;

                for (var guard = 0; guard < 8 && cards.RemainingRerolls > 0; guard++)
                {
                    _inputReader.DebugRaisePrevious();
                }

                return;
            }

            // After the reward shot (the confirm waits 1.25 s after it): one paid reroll.
            if (!_nodeRerolled && _rewardShotTimer < 0f && _rewardShotTaken && wallet != null)
            {
                _nodeRerolled = true;
                var before = wallet.CurrentAmount;
                var price = cards.PaidRerollPrice;
                var paidBefore = CardService.DebugPaidRerolls;
                _inputReader.DebugRaisePrevious();
                var rerolled = CardService.DebugPaidRerolls > paidBefore;
                Debug.Log(DebugAutopilot.LogPrefix + " CLASS NODE salvager stage=" + _waveManager.StageIndex + " wave=" + _waveManager.CurrentWaveNumber
                    + " price=" + price + " (expected " + CharacterEffects.RerollPrice(before) + ") scrap " + before + " -> " + wallet.CurrentAmount
                    + " rerolled=" + rerolled + " nextPrice=" + cards.PaidRerollPrice + " paidTotal=" + CardService.DebugPaidRerolls);
                _nodeShotName = "stage" + _waveManager.StageIndex + "_wave" + _waveManager.CurrentWaveNumber + "_class_node_salvager";
                _nodeShotTimer = 0.4f;
                _confirmTimer = 0f;
            }
        }

        private float _lastHoard = 1f;
        private bool _hoardScrapGranted;

        private float _poisonShotAt = -1f;
        private bool _poisonShotTaken;
        private bool _markShotTaken;
        private float _nextMarkCheck;

        // The poison tint and the Target Painter ring are only provable on screen.
        private static string ResolveCoreHealth()
        {
            var core = GameObject.Find(CombatHitReceiver.CoreAnchorObjectName);
            var receiver = core != null ? core.GetComponent<CombatHitReceiver>() : null;
            return receiver != null ? receiver.CurrentHealthNormalized.ToString("0.000") : "?";
        }

        private int _probeHits;
        private float _nextProbeHit;

        // Two hits of 30% max health in the second combat wave - the first is often spent by the
        // Reactive Plating shield - so the heals have something to heal.
        private float _barsShotAt = -1f;

        private void TickHealProbe()
        {
            if (_barsShotAt > 0f && Time.unscaledTime >= _barsShotAt)
            {
                _barsShotAt = -1f;
                Shot("health_bars_after_hit");
            }

            if (_probeHits >= 2 || _playerCombat == null || _waveManager == null || _waveManager.CurrentWaveNumber < 2
                || _waveManager.State != WaveState.Combat || Time.unscaledTime < _nextProbeHit)
            {
                return;
            }

            _nextProbeHit = Time.unscaledTime + 0.8f;
            _probeHits++;
            _playerCombat.ReceiveHit(null, new DamageContext(DamageSourceType.Enemy, DamageKind.Direct, _playerCombat.MaxHealth * 0.3f,
                _playerTransform.position, Vector2.zero, null, false, "autopilot_heal_probe"));

            if (_probeHits == 2)
            {
                var core = GameObject.Find(CombatHitReceiver.CoreAnchorObjectName);
                var coreReceiver = core != null ? core.GetComponent<CombatHitReceiver>() : null;

                if (coreReceiver != null)
                {
                    coreReceiver.ReceiveHit(null, new DamageContext(DamageSourceType.Enemy, DamageKind.Direct, 8f,
                        core.transform.position, Vector2.zero, null, false, "autopilot_core_probe"));
                    Debug.Log(DebugAutopilot.LogPrefix + " CARDS probe hit the Core: coreHp now " + ResolveCoreHealth());
                }
            }
            Debug.Log(DebugAutopilot.LogPrefix + " CARDS probe hit " + _probeHits + ": playerHp now " + _playerCombat.CurrentHealthNormalized.ToString("0.00"));

            if (_probeHits == 2)
            {
                _barsShotAt = Time.unscaledTime + 0.12f;
            }
        }

        // STATUS_EFFECTS 2026-11-12: one shot at the first of each rule, while its cue is on screen.
        private int _seenBurnJumps = -1;
        private int _seenPoisonSteps = -1;
        private int _seenBleedBursts = -1;
        private int _seenFullRows = -1;

        private bool TickStatusRuleShots()
        {
            if (_seenBurnJumps < 0)
            {
                _seenBurnJumps = CombatHitReceiver.DebugBurnJumps;
                _seenPoisonSteps = CombatHitReceiver.DebugPoisonSteps;
                _seenBleedBursts = CombatHitReceiver.DebugBleedBursts;
                return false;
            }

            string shot = null;

            if (_seenFullRows < 0)
            {
                _seenFullRows = StatusRowView.DebugFullRows;
            }

            // OPEN_TOPICS "Status effects, the rest" (2026-12-05): Burn, Poison and Bleed on one enemy - are the three icons readable?
            if (_seenFullRows != int.MaxValue && StatusRowView.DebugFullRows > _seenFullRows)
            {
                _seenFullRows = int.MaxValue;
                var enemy = StatusRowView.DebugLastFullRow;
                var camera = Camera.main;
                Debug.Log(DebugAutopilot.LogPrefix + " STATUS three on one enemy: " + (enemy != null ? enemy.name : "?")
                    + " frozen=" + (enemy != null && enemy.TryGetStatus(StatusEffectType.Freeze, out _))
                    + " screen=" + (enemy != null && camera != null ? ((Vector2)camera.WorldToScreenPoint(enemy.transform.position)).ToString("0") : "?")
                    + " - screenshot");
                Shot("status_three");
                return true;
            }

            if (_seenBurnJumps != int.MaxValue && CombatHitReceiver.DebugBurnJumps > _seenBurnJumps)
            {
                _seenBurnJumps = int.MaxValue;
                shot = "status_burn_jump";
            }
            else if (_seenBleedBursts != int.MaxValue && CombatHitReceiver.DebugBleedBursts > _seenBleedBursts)
            {
                _seenBleedBursts = int.MaxValue;
                shot = "status_bleed_burst";
            }
            else if (_seenPoisonSteps != int.MaxValue && CombatHitReceiver.DebugPoisonSteps > _seenPoisonSteps)
            {
                _seenPoisonSteps = int.MaxValue;
                shot = "status_poison_step";
            }

            if (shot == null)
            {
                return false;
            }

            Debug.Log(DebugAutopilot.LogPrefix + " STATUS first " + shot + " - screenshot");
            Shot(shot);
            return true;
        }

        private bool _shieldHintShotTaken;

        // `hints cards`: the once-per-profile shield hint (Q27) on the notification strip, photographed once fully faded in.
        private void TickShieldHintShot()
        {
            if (_shieldHintShotTaken || !SessionState.GetBool(Heartforge.UI.ScreenHints.DebugHintsSessionKey, false)
                || !SessionState.GetBool(DebugAutopilot.CardsTestSessionKey, false))
            {
                return;
            }

            var panel = GameObject.Find("NotificationPanel");
            var group = panel != null ? panel.GetComponent<CanvasGroup>() : null;
            var text = panel != null ? panel.GetComponentInChildren<Text>() : null;

            if (group == null || text == null || group.alpha < 0.95f || !(text.text.Contains("Shield:") || text.text.Contains("Schild:")))
            {
                return;
            }

            _shieldHintShotTaken = true;
            Debug.Log(DebugAutopilot.LogPrefix + " SHIELD HINT shown: \"" + text.text + "\"");
            Shot("cards_shield_hint");
        }

        private void TickCardsShots()
        {
            if (!SessionState.GetBool(DebugAutopilot.CardsTestSessionKey, false))
            {
                return;
            }

            TickHealProbe();

            if (TickStatusRuleShots())
            {
                return;
            }

            if (_poisonShotAt > 0f && Time.unscaledTime >= _poisonShotAt)
            {
                _poisonShotAt = -1f;
                _poisonShotTaken = true;
                Debug.Log(DebugAutopilot.LogPrefix + " CARDS first poisoned enemy - screenshot");
                Shot("cards_poisoned");
                return;
            }

            if (_markShotTaken || Time.unscaledTime < _nextMarkCheck)
            {
                return;
            }

            _nextMarkCheck = Time.unscaledTime + 0.25f;

            foreach (var renderer in FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
            {
                if (renderer != null && renderer.name == "VulnerableMark" && renderer.enabled && renderer.gameObject.activeInHierarchy)
                {
                    _markShotTaken = true;
                    Debug.Log(DebugAutopilot.LogPrefix + " CARDS first marked enemy at " + (Vector2)renderer.transform.position + " - screenshot");
                    Shot("cards_marked");
                    return;
                }
            }
        }

        private void TickClassShot()
        {
            // Salvager: the hoard only pays out above 150 Scrap at a wave start, which the autopilot
            // never holds because it spends at every intermission - so the probe hands it the Scrap.
            if (!Mathf.Approximately(CharacterEffects.HoardDamageMultiplier, _lastHoard))
            {
                _lastHoard = CharacterEffects.HoardDamageMultiplier;
                Debug.Log(DebugAutopilot.LogPrefix + " CLASS hoard multiplier now " + _lastHoard.ToString("0.00"));
            }
            if (_classShotAt > 0f && Time.time >= _classShotAt)
            {
                _classShotAt = -1f;
                Shot("class_run_" + ClassTestId);
            }
        }

        // The Engineer's verb: every twelve seconds walk to the nearest tower and hold Interact
        // until the overcharge lands, still shooting at the nearest enemy on the way.
        private void TickEngineerOvercharge(Vector2 playerPosition, ref Vector2 move)
        {
            if (ClassTestId != "engineer" || _inputReader == null)
            {
                return;
            }

            if (CharacterSignatureRuntime.DebugOverchargeCount != _overchargeSeen)
            {
                _overchargeSeen = CharacterSignatureRuntime.DebugOverchargeCount;
                Debug.Log(DebugAutopilot.LogPrefix + " CLASS overcharge landed (#" + _overchargeSeen + ") after " + _overchargeAttempt.ToString("0.0") + "s");
                Shot("class_overcharge");
                EndOvercharge(12f);
                return;
            }

            _overchargeCooldown -= Time.deltaTime;

            if (_overchargeCooldown > 0f)
            {
                return;
            }

            Transform nearest = null;
            var best = float.MaxValue;

            foreach (var tower in FindObjectsByType<TowerRuntimeController>(FindObjectsSortMode.None))
            {
                var distance = ((Vector2)tower.transform.position - playerPosition).sqrMagnitude;

                if (tower.isActiveAndEnabled && distance < best)
                {
                    best = distance;
                    nearest = tower.transform;
                }
            }

            if (nearest == null)
            {
                EndOvercharge(5f);
                return;
            }

            _overchargeAttempt += Time.deltaTime;

            if (_overchargeAttempt > 10f)
            {
                Debug.LogWarning(DebugAutopilot.LogPrefix + " CLASS overcharge did not land within 10s (distance " + Mathf.Sqrt(best).ToString("0.00") + ", interactHeld=" + _inputReader.IsInteractHeld + ").");
                EndOvercharge(12f);
                return;
            }

            var offset = (Vector2)nearest.position - playerPosition;
            // The tower's collider keeps the player about 1.3 units from its centre, so aim for just inside the reach.
            var holding = offset.magnitude <= CharacterEffects.OverchargeReach - 0.15f;
            move = holding ? Vector2.zero : offset.normalized;
            _inputReader.DebugSetInteractHeld(holding);
        }

        private void EndOvercharge(float cooldown)
        {
            _overchargeCooldown = cooldown;
            _overchargeAttempt = 0f;

            if (_inputReader != null)
            {
                _inputReader.DebugSetInteractHeld(false);
            }
        }

        private void Finish()
        {
            RemoveCoopPads();
            LogQuestDeltas();
            QueueNextCampaignRun();
            _step = Step.Done;
            Heartforge.MetaProgression.CharacterUnlockRules.DebugUnlockAll = false;
            Debug.Log(DebugAutopilot.LogPrefix + " finished after " + _elapsed.ToString("0.0") + "s. sawShop=" + _sawShopOpen);
            LogRunSummary();
            SessionState.SetBool(DebugAutopilot.ActiveSessionKey, false);
            EditorApplication.isPlaying = false;
        }
    }
}

