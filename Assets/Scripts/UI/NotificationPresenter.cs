using System.Collections.Generic;
using Heartforge.SaveSystem;
using UnityEngine;
using UnityEngine.UI;

namespace Heartforge.UI
{
    // The "system notices/errors" UI surface Menus_and_HUD.md's minimum UI structures call for - previously
    // entirely absent despite NotificationStyleData already modelling exactly this. Exposes a
    // static Show(...) any system can call, and wires itself to ISaveManager's SaveFailed/
    // LoadFailed events (added alongside SaveSystem's atomic-write hardening) so a save/load
    // problem is now something the player can actually see, not only a Debug.LogError.
    public sealed class NotificationPresenter : MonoBehaviour
    {
        private static NotificationPresenter _instance;

        [SerializeField] private NotificationStyleData _styleData;
        [SerializeField] private UnityEngine.Object _saveManagerSource;

        private readonly Queue<string> _pendingMessages = new Queue<string>();
        private Text _messageText;
        private RectTransform _panel;
        private float _panelHeight;
        private CanvasGroup _canvasGroup;

        // Set while something holds the strip with messages waiting; they then come as one list.
        private bool _heldWithMessages;
        private const int MergedLineLimit = 4;
        private const float MergedDisplaySeconds = 4f;
        private float _currentDisplaySeconds;
        private float _timer;
        private bool _isShowing;
        private Heartforge.Gameplay.Shop.ShopService _shop;

        private ISaveManager SaveManager => SaveManagerResolver.Resolve(_saveManagerSource);

        public static void Show(string message)
        {
            if (_instance != null)
            {
                _instance.Enqueue(message);
            }
        }

        private void Awake()
        {
            _instance = this;
            TryBind();
        }

        private void OnEnable()
        {
            Heartforge.Gameplay.Shared.AdditiveCanvasSceneLoader.CanvasSceneReady += OnCanvasSceneReady;
            var saveManager = SaveManager;

            if (saveManager != null)
            {
                saveManager.SaveFailed += OnSaveFailed;
                saveManager.LoadFailed += OnLoadFailed;
            }
        }

        private void OnDisable()
        {
            Heartforge.Gameplay.Shared.AdditiveCanvasSceneLoader.CanvasSceneReady -= OnCanvasSceneReady;
            var saveManager = SaveManager;

            if (saveManager != null)
            {
                saveManager.SaveFailed -= OnSaveFailed;
                saveManager.LoadFailed -= OnLoadFailed;
            }

            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void OnSaveFailed(string path, string message)
        {
            Enqueue(_styleData != null ? _styleData.SaveFailedText : "Could not save your progress. Check available disk space and try again.");
        }

        private void OnLoadFailed(string path, string message)
        {
            Enqueue(_styleData != null ? _styleData.LoadFailedText : "A save file could not be read and was skipped.");
        }

        private void Enqueue(string message)
        {
            if (!string.IsNullOrWhiteSpace(message))
            {
                _pendingMessages.Enqueue(message);
            }
        }

        private void Update()
        {
            // Messages queue until the overlay scene has loaded, then play in order.
            if (_canvasGroup == null || _messageText == null)
            {
                return;
            }

            // The weapon menu owns the screen while it is open (WEAPON_MENU P5-1), the boss's
            // arrival while it plays, the pause menu and the run's summary (OTHER_MENUS): messages
            // wait, the current one included, and play on after.
            // Playtest 2026-11-17 (Q36): the card reward holds them too - a boss kill's Alloy,
            // level, quest and weapon messages then come as one list instead of 3 s each after it.
            // The tower upgrade card holds them as well: it covered the strip's spot (2026-11-30).
            // So does the Endless round market (PLAYTEST_2026-12-09 round 3).
            if (Heartforge.UI.Gameplay.WeaponLoadoutPanelPresenter.IsOpen || Heartforge.UI.Gameplay.EndlessMarketPresenter.IsOpen
                || Heartforge.Gameplay.Bosses.BossIntroDirector.IsAnyPlaying
                || Heartforge.Gameplay.Waves.WaveStatePresenter.HoldsScreen || Heartforge.Gameplay.Relics.RelicRevealPresenter.IsShowing
                || Heartforge.Gameplay.Cards.CardRewardController.AnyOpen || Heartforge.Gameplay.Towers.TowerUpgradePanel.AnyShowing
                || Heartforge.Gameplay.Relics.RelicChoicePresenter.IsOpen || Heartforge.Gameplay.Towers.TowerBuildBrowserPresenter.AnyOpen
                || ((_isShowing || _pendingMessages.Count > 0) && IsShopOpen()))
            {
                _canvasGroup.alpha = 0f;
                _heldWithMessages |= _pendingMessages.Count > 0;
                return;
            }

            if (!_isShowing)
            {
                if (_pendingMessages.Count == 0)
                {
                    _heldWithMessages = false;
                    return;
                }

                var merge = _heldWithMessages && _pendingMessages.Count > 1;
                _messageText.text = merge ? DequeueMerged() : _pendingMessages.Dequeue();
                _currentDisplaySeconds = merge ? MergedDisplaySeconds : (_styleData != null ? _styleData.DisplayDurationSeconds : 2.25f);
                _heldWithMessages = false;
                UIPanelFit.GrowToText(_panel, _messageText, _panelHeight, MergedLineLimit + 1);
                _isShowing = true;
                _timer = 0f;
            }

            _timer += Time.deltaTime;
            var displaySeconds = _currentDisplaySeconds;
            var fadeIn = _styleData != null ? _styleData.FadeInSeconds : 0.12f;
            var fadeOut = _styleData != null ? _styleData.FadeOutSeconds : 0.16f;

            if (_timer < fadeIn)
            {
                _canvasGroup.alpha = Mathf.Clamp01(_timer / Mathf.Max(0.01f, fadeIn));
            }
            else if (_timer < displaySeconds - fadeOut)
            {
                _canvasGroup.alpha = 1f;
            }
            else if (_timer < displaySeconds)
            {
                _canvasGroup.alpha = Mathf.Clamp01((displaySeconds - _timer) / Mathf.Max(0.01f, fadeOut));
            }
            else
            {
                _canvasGroup.alpha = 0f;
                _isShowing = false;
            }
        }

        // Playtest 2026-12-09 round 2 (R1): "Core untouched" lands as the shop opens and sat over its
        // card titles. The shop has no static flag, so its service is found once a run (and only while
        // a message wants the strip, so an idle menu never searches).
        private bool IsShopOpen()
        {
            if (_shop == null)
            {
                _shop = FindFirstObjectByType<Heartforge.Gameplay.Shop.ShopService>();
            }

            return _shop != null && _shop.IsOpen;
        }

        // Up to four waiting messages, one per line; more are counted on a last line.
        private string DequeueMerged()
        {
            var builder = new System.Text.StringBuilder();

            for (var line = 0; line < MergedLineLimit && _pendingMessages.Count > 0; line++)
            {
                if (line > 0)
                {
                    builder.Append('\n');
                }

                builder.Append(_pendingMessages.Dequeue());
            }

            if (_pendingMessages.Count > 0)
            {
                builder.Append('\n').Append(LocalizationService.Resolve("+" + _pendingMessages.Count + " more", "+" + _pendingMessages.Count + " weitere"));
                _pendingMessages.Clear();
            }

            return builder.ToString();
        }

        // Open Topics 4 (b), 2026-09-30: the panel lives in OverlayCanvas.unity. Only the style
        // asset's colours are applied here - those are data, not layout.
        private void TryBind()
        {
            if (_canvasGroup != null)
            {
                return;
            }

            var root = Heartforge.Gameplay.Shared.AdditiveCanvasSceneLoader.FindRoot(
                Heartforge.Gameplay.Shared.AdditiveCanvasSceneLoader.OverlayCanvasSceneName, "NotificationCanvas");
            var panel = root != null ? root.transform.Find("NotificationPanel") as RectTransform : null;

            if (panel == null)
            {
                return;
            }

            _canvasGroup = panel.GetComponent<CanvasGroup>();
            _panel = panel;
            _panelHeight = panel.rect.height;
            var textTransform = panel.Find("NotificationText");
            _messageText = textTransform != null ? textTransform.GetComponent<Text>() : null;
            var background = panel.GetComponent<Image>();

            if (_styleData != null)
            {
                if (background != null)
                {
                    background.color = _styleData.BackgroundColor;
                }

                if (_messageText != null)
                {
                    _messageText.color = _styleData.ForegroundColor;
                }
            }

            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 0f;
                UIManager.RegisterPanel(panel, "system_notice", UIPanelLayer.System, false, false, _canvasGroup);
            }
        }

        private void OnCanvasSceneReady(string sceneName)
        {
            if (sceneName == Heartforge.Gameplay.Shared.AdditiveCanvasSceneLoader.OverlayCanvasSceneName)
            {
                TryBind();
            }
        }
    }
}
