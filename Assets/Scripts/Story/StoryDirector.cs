using System.Collections.Generic;
using Heartforge.Audio;
using Heartforge.Gameplay.Bosses;
using Heartforge.Gameplay.Shared;
using Heartforge.Gameplay.Waves;
using Heartforge.MetaProgression;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.Story
{
    // The in-run half of STORY_2026-09-30 (S1-2, S2-1, S4-1). The Core speaks one line at a time,
    // and only at moments the run already gives the player room: arriving in a stage (the
    // five-second spawn delay), a boss arriving (its two-second hold), a boss falling, the run
    // ending. Never during a wave. At the first full clear the ending card is shown once.
    //
    // Attached by WaveManager like GameplayQuestTracker, so no scene edit is needed. Its two
    // panels live in the authored OverlayCanvas scene; this only finds them and sets text and
    // alpha, never layout.
    public sealed class StoryDirector : MonoBehaviour
    {
        private const float FadeInSeconds = 0.35f;
        private const float FadeOutSeconds = 0.6f;
        private const float MinHoldSeconds = 3.2f;
        private const float HoldSecondsPerCharacter = 0.045f;
        private const float MaxHoldSeconds = 7f;
        private const float EndingFadeSeconds = 1.2f;

        private WaveManager _waveManager;
        private StoryData _story;
        private readonly Queue<string> _voiceQueue = new Queue<string>();

        private CanvasGroup _voiceGroup;
        private Text _voiceText;
        private float _voicePanelHeight;

        // Playtest 2026-12-09 B2: the line that waits for Confirm read as one more passive line. While it
        // waits the plate turns opaque with a pulsing amber edge (an Outline added here, so the baked
        // scene needs no new element); spoken lines keep the scene's look.
        private static readonly Color WaitingPlateColor = new Color(0.03f, 0.05f, 0.08f, 0.96f);
        private static readonly Color WaitingEdgeColor = new Color(1f, 0.7f, 0.28f, 1f);
        private const float WaitingPulsePerSecond = 0.8f;
        private Image _voicePlate;
        private Color _voicePlateColor;
        private Outline _voiceEdge;
        private CanvasGroup _endingGroup;
        private Text _endingTitle;
        private Text _endingText;

        private float _voiceTimer = -1f;
        private float _voiceHold;

        // Playtest 2026-11-17 (Q14, Q35): when the lines are spoken.
        // - A stage's arrival line holds the stage's first spawn until it has been spoken.
        // - A boss's arrival line holds the boss's landing (BossRuntimeController).
        // - "Boss defeated" waits for the card, the relic and the loadout, then stays as a panel
        //   until Confirm (at least 2 s); the stage waits for it (WaveManager.TryLeaveReward).
        // Confirm skips the two arrival lines. The Core's hurt lines stay in combat.
        private const float PanelMinSeconds = 2f;
        private const int ArrivalKind = 1;
        private const int BossArrivalKind = 2;
        private readonly Queue<int> _voiceKinds = new Queue<int>();
        private int _currentKind;
        private string _panelLine;
        private bool _panelShowing;
        private float _panelShownAt;
        private Heartforge.Input.IInputReader _input;

        // Without the voice panel (overlay scene not loaded) nothing may wait on a line that can
        // never be shown.
        public static bool HoldsStage => _active != null && _active._voiceGroup != null && (_active._panelLine != null || _active._panelShowing);

        public static bool HoldsFirstSpawn => _active != null && _active.IsKindPending(ArrivalKind);

        public static bool HoldsBossArrival => _active != null && _active.IsKindPending(BossArrivalKind);

        private bool IsKindPending(int kind)
        {
            return _voiceGroup != null && _voiceText != null && ((_voiceTimer >= 0f && _currentKind == kind) || _voiceKinds.Contains(kind));
        }
        private float _endingTimer = -1f;
        private Text _endingContinue;
        private static StoryDirector _active;

        // The run's summary waits while the first win's ending is up; Confirm dismisses it
        // (WaveStatePresenter). Before, the ending stayed until the player found Pause.
        public static bool IsEndingShowing => _active != null && _active._endingTimer >= 0f;

        // Owner 2026-11-30: every won run rolls the credits (after the first win's ending card);
        // the run's summary waits for them as it waits for the card.
        private bool _creditsPending;

        public static bool CreditsHolding => (_active != null && _active._creditsPending) || CreditsRoll.IsPlaying;

        // What the Core says when the run ends - the run's summary quotes it (OTHER_MENUS P2-1),
        // since its own panel waits while a run screen is up.
        public static string RunEndLine { get; private set; } = string.Empty;

        // The online test client (-netautoready) moves past "boss defeated" without hands.
        public static void ContinuePanel()
        {
            if (_active != null)
            {
                _active.OnConfirmPressed();
            }
        }

        public static void DismissEnding()
        {
            if (_active == null || _active._endingTimer < EndingFadeSeconds)
            {
                return;
            }

            _active._endingTimer = -1f;

            if (_active._endingGroup != null)
            {
                _active._endingGroup.alpha = 0f;
            }
        }
        private int _announcedStage;
        private WaveState _lastState = (WaveState)(-1);
        private int _hurtStage = -1;
        private bool _saidHurtFirst;
        private bool _saidHurtSecond;

#if UNITY_EDITOR
        // Autopilot "core" probe.
        public static int DebugHurtLines;
#endif

        public void Bind(WaveManager waveManager)
        {
            _waveManager = waveManager;

            if (_input != null)
            {
                _input.ConfirmPressed -= OnConfirmPressed;
            }

            _input = waveManager != null ? waveManager.InputReader : null;

            if (_input != null && isActiveAndEnabled)
            {
                _input.ConfirmPressed += OnConfirmPressed;
            }
            var definition = waveManager != null ? waveManager.MetaProgressionDefinition : null;
            _story = definition != null ? definition.Story : null;
            TryBindOverlay();
        }

        private void OnEnable()
        {
            _active = this;
            RunEndLine = string.Empty;
            RunMoments.Clear();
            AdditiveCanvasSceneLoader.CanvasSceneReady += OnCanvasSceneReady;
            BossEvents.OnBossSpawned += OnBossSpawned;
            BossEvents.OnBossDefeated += OnBossDefeated;

            if (_input != null)
            {
                _input.ConfirmPressed += OnConfirmPressed;
            }
            Heartforge.Gameplay.Combat.CoreController.CoreHit += OnCoreHit;
        }

        private void OnDisable()
        {
            if (_active == this)
            {
                _active = null;
            }

            Heartforge.Gameplay.Relics.RelicRevealPresenter.Suppressed = false;
            AdditiveCanvasSceneLoader.CanvasSceneReady -= OnCanvasSceneReady;
            BossEvents.OnBossSpawned -= OnBossSpawned;
            BossEvents.OnBossDefeated -= OnBossDefeated;

            if (_input != null)
            {
                _input.ConfirmPressed -= OnConfirmPressed;
            }
            Heartforge.Gameplay.Combat.CoreController.CoreHit -= OnCoreHit;
        }

        // CORE_PROTECTION_FEEL B6 (owner decision P2-1): the one exception to "never during a wave".
        // The story made the Core a character; when it is hurt it says so - once below half and
        // once below a quarter, each at most once per stage, so a long fight does not become a
        // monologue. A line spoken while the Core is still falling is the point, so it does not wait.
        private void OnCoreHit(Heartforge.Gameplay.Combat.CoreHitInfo hit)
        {
            if (IsSilent)
            {
                return;
            }

            var stage = _waveManager.StageIndex;

            if (stage != _hurtStage)
            {
                _hurtStage = stage;
                _saidHurtFirst = false;
                _saidHurtSecond = false;
            }

            var tuning = Heartforge.Gameplay.Combat.CoreController.Tuning;

            if (!_saidHurtSecond && hit.HealthNormalized <= tuning.HurtLineSecondThreshold)
            {
                // Falling past both at once speaks the worse line only.
                _saidHurtSecond = true;
                _saidHurtFirst = true;
                SayHurt(_story.CoreHurtSecond);
            }
            else if (!_saidHurtFirst && hit.HealthNormalized <= tuning.HurtLineFirstThreshold)
            {
                _saidHurtFirst = true;
                SayHurt(_story.CoreHurtFirst);
            }
        }

        private void SayHurt(StoryLine line)
        {
            if (line == null || line.IsEmpty)
            {
                return;
            }

            Say(line);
#if UNITY_EDITOR
            DebugHurtLines++;
#endif
        }

        private void OnCanvasSceneReady(string sceneName)
        {
            if (sceneName == AdditiveCanvasSceneLoader.OverlayCanvasSceneName)
            {
                TryBindOverlay();
            }
        }

        private void TryBindOverlay()
        {
            if (_voiceGroup == null)
            {
                var voiceRoot = AdditiveCanvasSceneLoader.FindRoot(AdditiveCanvasSceneLoader.OverlayCanvasSceneName, "CoreVoiceCanvas");
                var panel = voiceRoot != null ? voiceRoot.transform.Find("CoreVoicePanel") : null;
                _voiceGroup = panel != null ? panel.GetComponent<CanvasGroup>() : null;
                var text = panel != null ? panel.Find("CoreVoiceText") : null;
                _voiceText = text != null ? text.GetComponent<Text>() : null;
                _voicePanelHeight = panel is RectTransform voicePanel ? voicePanel.rect.height : 0f;
                _voicePlate = panel != null ? panel.GetComponent<Image>() : null;
                _voicePlateColor = _voicePlate != null ? _voicePlate.color : Color.clear;

                if (_voiceGroup != null)
                {
                    _voiceGroup.alpha = 0f;
                }
            }

            if (_endingGroup == null)
            {
                var endingRoot = AdditiveCanvasSceneLoader.FindRoot(AdditiveCanvasSceneLoader.OverlayCanvasSceneName, "EndingCanvas");
                var panel = endingRoot != null ? endingRoot.transform.Find("EndingPanel") : null;
                _endingGroup = panel != null ? panel.GetComponent<CanvasGroup>() : null;
                var title = panel != null ? panel.Find("EndingTitle") : null;
                var text = panel != null ? panel.Find("EndingText") : null;
                _endingTitle = title != null ? title.GetComponent<Text>() : null;
                _endingText = text != null ? text.GetComponent<Text>() : null;

                if (_endingGroup != null)
                {
                    _endingGroup.alpha = 0f;
                }
            }
        }

        // Endless has no story lines (Q46).
        private bool IsSilent => _story == null || _waveManager == null || _waveManager.IsTutorialRun || _waveManager.IsEndless;

        private void Update()
        {
            if (IsSilent)
            {
                return;
            }

            WatchStage();
            WatchMoments();
            WatchRunEnd();
            TickVoice();
            TickEnding();

            if (_creditsPending && !IsEndingShowing)
            {
                _creditsPending = false;
                CreditsRoll.Play(_story, gameObject.scene);
            }

            // The Core's last line sits on a canvas above the credits; the summary quotes it anyway.
            if (CreditsRoll.IsPlaying && _voiceGroup != null)
            {
                _voiceGroup.alpha = 0f;
            }
        }

        // Arrival: at the start of every stage, whether the session began there or the Works
        // just rearranged itself around the Core. Watching the index covers both without caring
        // which path changed it.
        private void WatchStage()
        {
            var stage = _waveManager.StageIndex;
            var state = _waveManager.State;

            if (stage == _announcedStage || (state != WaveState.Combat && state != WaveState.Intermission))
            {
                return;
            }

            _announcedStage = stage;
            Say(_story.FindStage(stage)?.Arrival, ArrivalKind);
        }

        // Pictures of this stage's fights for the credits (0.4.2 R3.3): every combat wave tries once,
        // a while in, until the stage has two. Before, one try 25 s into the stage's first wave, which
        // a short wave never reached.
        private const float MomentDelaySeconds = 12f;
        private const int MomentsPerStage = 2;
        private int _momentWave = -1;

        private void WatchMoments()
        {
            var stage = _waveManager.StageIndex;
            var wave = stage * 1000 + _waveManager.CurrentWaveNumber;

            if (_waveManager.State != WaveState.Combat || wave == _momentWave || RunMoments.CountFor(stage) >= MomentsPerStage)
            {
                return;
            }

            _momentWave = wave;
            StartCoroutine(RunMoments.Capture(MomentDelaySeconds,
                () => _waveManager != null && _waveManager.State == WaveState.Combat
                    && _waveManager.StageIndex * 1000 + _waveManager.CurrentWaveNumber == wave, stage));
        }

        private void WatchRunEnd()
        {
            var state = _waveManager.State;

            if (state == _lastState)
            {
                return;
            }

            _lastState = state;

            if (state == WaveState.Failed)
            {
                var lines = _story.RunLostLines;

                if (lines != null && lines.Length > 0)
                {
                    var line = lines[Random.Range(0, lines.Length)];
                    RunEndLine = line != null && !line.IsEmpty ? line.Text : string.Empty;
                    Say(line);
                }
            }
            else if (state == WaveState.Completed)
            {
                OnRunCompleted();
            }
        }

        // State Completed is only ever observed on the final stage: an earlier stage's completion
        // advances to the next stage inside the same call.
        private void OnRunCompleted()
        {
            _creditsPending = true;

            if (_story.VictorySting != null)
            {
                AudioManager.PlayCueStatic(_story.VictorySting);
            }

            var saveManager = _waveManager.SaveManagerSource;
            var definition = _waveManager.MetaProgressionDefinition;
            var save = saveManager != null && definition != null ? saveManager.LoadMetaProgressionSaveData(definition.CreateDefaultSaveData()) : null;

            if (save == null || save.HasSeenEnding)
            {
                RunEndLine = _story.RunWonLine != null && !_story.RunWonLine.IsEmpty ? _story.RunWonLine.Text : string.Empty;
                Say(_story.RunWonLine);
                return;
            }

            save.MarkEndingSeen();
            saveManager.SaveMetaProgressionSaveData(save);
            ShowEnding();
        }

        private void OnBossSpawned(BossEventArgs eventArgs)
        {
            if (!IsSilent)
            {
                Say(_story.FindStage(_waveManager.StageIndex)?.BossArrival, BossArrivalKind);

                // The boss fight for the credits, mid-fight: at the boss's fall the card reward is
                // already on screen (first test, 2026-11-30).
                StartCoroutine(RunMoments.Capture(BossMomentDelaySeconds, () => _waveManager != null && _waveManager.State == WaveState.BossCombat));
            }
        }

        private const float BossMomentDelaySeconds = 12f;

        private void OnBossDefeated(BossEventArgs eventArgs)
        {
            if (IsSilent)
            {
                return;
            }


            var line = _story.FindStage(_waveManager.StageIndex)?.BossDefeat;
            var finalStage = _waveManager.StageDataAsset == null || _waveManager.StageDataAsset.IsFinalStage;

            // On the last stage the run ends and its summary has the word; elsewhere the line
            // waits for the card and the relic and holds the stage until it is read.
            if (!finalStage && line != null && !line.IsEmpty)
            {
                _panelLine = line.Text;
                return;
            }

            Say(line);
        }

        private void Say(StoryLine line, int kind = 0)
        {
            if (line == null || line.IsEmpty)
            {
                return;
            }

            // At most one line waits. A run moves on faster than a line is read - a boss can fall
            // before the line about its arrival has faded - and an old line spoken late is worse
            // than one never spoken, so the newest replaces whatever was still waiting.
            _voiceQueue.Clear();
            _voiceKinds.Clear();
            _voiceQueue.Enqueue(line.Text);
            _voiceKinds.Enqueue(kind);

            // A line that holds the game (an arrival) fades out whatever is still being spoken, so
            // the stage or the boss never waits for two lines in a row.
            if (kind != 0 && !_panelShowing && _voiceTimer >= 0f && _voiceTimer < FadeInSeconds + _voiceHold)
            {
                _voiceTimer = FadeInSeconds + _voiceHold;
            }
        }

        private void OnConfirmPressed()
        {
            if (_panelShowing)
            {
                if (Time.unscaledTime - _panelShownAt >= PanelMinSeconds)
                {
                    _panelShowing = false;
                    _voiceTimer = FadeInSeconds + _voiceHold;
                }

                return;
            }

            // The arrival lines hold the game; Confirm moves on.
            if (_voiceTimer >= 0f && _voiceTimer < FadeInSeconds + _voiceHold && (_currentKind == ArrivalKind || _currentKind == BossArrivalKind))
            {
                _voiceTimer = FadeInSeconds + _voiceHold;
            }
        }

        // After the boss: the card chosen, the relic shown, the loadout settled.
        private static bool PanelMomentReady =>
            !Heartforge.Gameplay.Waves.WaveManager.ClearBeatPlaying
            && !Heartforge.Gameplay.Cards.CardRewardController.AnyOpen
            && !Heartforge.Gameplay.Relics.RelicRevealPresenter.IsPendingOrShowing
            && !Heartforge.Gameplay.Relics.RelicChoicePresenter.IsPendingOrOpen
            && !Heartforge.UI.Gameplay.WeaponLoadoutPanelPresenter.IsOpen;

        private void ShowPanelLine()
        {
            _voiceQueue.Clear();
            _voiceKinds.Clear();
            _currentKind = 0;
            _panelShowing = true;
            _panelShownAt = Time.unscaledTime;
            _voiceText.text = "“" + _panelLine + "”\n<size=22>"
                + Heartforge.UI.Cards.CardScreenGlyphs.Key(_input, "Confirm", "A", "Enter") + "  <color=#F2E6CC>"
                + Heartforge.UI.LocalizationService.Resolve("continue", "weiter") + "</color></size>";
            SetWaitingLook(true);
            Heartforge.UI.UIPanelFit.GrowToText(_voiceText.rectTransform.parent as RectTransform, _voiceText, _voicePanelHeight, 4);
            _panelLine = null;
            _voiceHold = 0f;
            _voiceTimer = 0f;
        }

        // Kept after Confirm until the next spoken line, so the waiting panel fades out as it looked.
        private void SetWaitingLook(bool waiting)
        {
            if (_voicePlate == null)
            {
                return;
            }

            _voicePlate.color = waiting ? WaitingPlateColor : _voicePlateColor;

            if (waiting && _voiceEdge == null)
            {
                _voiceEdge = _voicePlate.gameObject.GetOrAdd<Outline>();
                _voiceEdge.effectDistance = new Vector2(3f, -3f);
                _voiceEdge.effectColor = WaitingEdgeColor;
            }

            if (_voiceEdge != null)
            {
                _voiceEdge.enabled = waiting;
            }
        }

        // Unscaled: the boss's defeat line is spoken while the reward screen may have paused time.
        private void TickVoice()
        {
            if (_voiceGroup == null || _voiceText == null)
            {
                return;
            }

            // The pause menu and the run's summary own the screen; a line waits (or, at the end of
            // the run, is quoted by the summary).
            if (Heartforge.Gameplay.Waves.WaveStatePresenter.HoldsScreen)
            {
                _voiceGroup.alpha = 0f;
                return;
            }

            if (_panelLine != null && !_panelShowing && PanelMomentReady)
            {
                ShowPanelLine();
            }

            if (_panelShowing)
            {
                _voiceTimer += Time.unscaledDeltaTime;
                _voiceGroup.alpha = Mathf.Clamp01(_voiceTimer / FadeInSeconds);

                if (_voiceEdge != null)
                {
                    var pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * WaitingPulsePerSecond * 2f * Mathf.PI);
                    _voiceEdge.effectColor = new Color(WaitingEdgeColor.r, WaitingEdgeColor.g, WaitingEdgeColor.b, Mathf.Lerp(0.45f, 1f, pulse));
                }

                return;
            }

            if (_voiceTimer < 0f)
            {
                // A new line waits while a card is being chosen - the panel sits over the cards.
                if (_voiceQueue.Count == 0 || Heartforge.Gameplay.Cards.CardRewardController.AnyOpen || Heartforge.Gameplay.Relics.RelicChoicePresenter.IsOpen)
                {
                    return;
                }

                _currentKind = _voiceKinds.Count > 0 ? _voiceKinds.Dequeue() : 0;
                var text = _voiceQueue.Dequeue();
                SetWaitingLook(false);
                _voiceText.text = "“" + text + "”";
                Heartforge.UI.UIPanelFit.GrowToText(_voiceText.rectTransform.parent as RectTransform, _voiceText, _voicePanelHeight, 3);
                _voiceHold = Mathf.Clamp(MinHoldSeconds + text.Length * HoldSecondsPerCharacter, MinHoldSeconds, MaxHoldSeconds);
                _voiceTimer = 0f;
            }

            _voiceTimer += Time.unscaledDeltaTime;
            var fadeOutStart = FadeInSeconds + _voiceHold;

            if (_voiceTimer < FadeInSeconds)
            {
                _voiceGroup.alpha = _voiceTimer / FadeInSeconds;
            }
            else if (_voiceTimer < fadeOutStart)
            {
                _voiceGroup.alpha = 1f;
            }
            else if (_voiceTimer < fadeOutStart + FadeOutSeconds)
            {
                _voiceGroup.alpha = 1f - (_voiceTimer - fadeOutStart) / FadeOutSeconds;
            }
            else
            {
                _voiceGroup.alpha = 0f;
                _voiceTimer = -1f;
                _currentKind = 0;
            }
        }

        private void ShowEnding()
        {
            if (_endingGroup == null)
            {
                return;
            }

            // The ending has the screen to itself: no Core line under it, and the final boss's
            // relic reveal - held back until "Boss Defeated" faded - does not land on top of it.
            _voiceQueue.Clear();
            _voiceTimer = -1f;

            if (_voiceGroup != null)
            {
                _voiceGroup.alpha = 0f;
            }

            Heartforge.Gameplay.Relics.RelicRevealPresenter.Suppressed = true;

            if (_endingTitle != null)
            {
                _endingTitle.text = _story.EndingTitle != null ? _story.EndingTitle.Text : string.Empty;
            }

            if (_endingText != null)
            {
                var builder = new System.Text.StringBuilder();

                foreach (var line in _story.Ending)
                {
                    if (line != null && !line.IsEmpty)
                    {
                        builder.AppendLine(line.Text);
                    }
                }

                _endingText.text = builder.ToString().TrimEnd();
            }

            // Added at runtime under the scene's ending panel: the one line saying how to go on.
            if (_endingContinue == null && _endingGroup != null)
            {
                _endingContinue = Heartforge.UI.MenuKit.AddText((RectTransform)_endingGroup.transform, Heartforge.UI.UIFontResolver.Resolve(), 22,
                    FontStyle.Normal, TextAnchor.MiddleCenter, Heartforge.UI.MenuKit.Ink, 0f, 0f, 10f, 10f);
                var rect = _endingContinue.rectTransform;
                rect.anchorMin = new Vector2(0f, 0f);
                rect.anchorMax = new Vector2(1f, 0f);
                rect.pivot = new Vector2(0.5f, 0f);
                rect.anchoredPosition = new Vector2(0f, 40f);
                rect.sizeDelta = new Vector2(0f, 40f);
            }

            if (_endingContinue != null)
            {
                _endingContinue.text = Heartforge.UI.Cards.CardScreenGlyphs.Key(Heartforge.Input.HeartforgeInputReader.FindPrimary(), "Confirm", "A", "Enter") + "  "
                    + Heartforge.UI.LocalizationService.Resolve("Continue", "Weiter");
            }

            _endingTimer = 0f;
        }

        private void TickEnding()
        {
            if (_endingTimer < 0f || _endingGroup == null)
            {
                return;
            }

            _endingTimer += Time.unscaledDeltaTime;
            _endingGroup.alpha = Mathf.Clamp01(_endingTimer / EndingFadeSeconds);
        }
    }
}
