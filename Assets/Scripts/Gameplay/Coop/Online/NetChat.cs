using System.Collections.Generic;
using System.Text;
using Heartforge.Input;
using Heartforge.UI;
using Heartforge.UI.Cards;
using Unity.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Heartforge.Gameplay.Coop.Online
{
    // COOP_ONLINE: a small chat (owner 2026-11-23: quick lines and typing). Keyboard: T types, Enter
    // sends, Esc cancels. Gamepad: the right stick's click opens eight quick lines (Up/Down, A sends,
    // B closes); its last line opens Steam's on-screen keyboard in Big Picture. Lines stay eight
    // seconds in a box at the bottom left, in the lobby and in a run. Gameplay input is held while
    // typing or choosing.
    public sealed class NetChat : MonoBehaviour
    {
        private const int MaxLines = 6;
        private const float LineSeconds = 8f;
        private const int MaxBytes = 120;

        private static readonly string[] QuickEn = { "Help!", "Cover me!", "On my way", "Ready", "Go!", "Wait", "Defend the Core!", "Nice!" };
        private static readonly string[] QuickDe = { "Hilfe!", "Deck mich!", "Bin unterwegs", "Bereit", "Los!", "Warte", "Verteidigt den Kern!", "Stark!" };

        private static NetChat s_instance;
        private readonly List<(string Text, float Until)> _lines = new List<(string, float)>();
        private readonly StringBuilder _typed = new StringBuilder();
        private Text _box;
        private Text _input;
        private Text _banner;
        private bool _typing;
        private bool _quick;
        private int _quickIndex;
        private bool _heldInput;

        public static bool IsCapturingInput => s_instance != null && (s_instance._typing || s_instance._quick);

        public static void Ensure(Transform parent)
        {
            if (s_instance != null)
            {
                return;
            }

            var root = new GameObject("NetChat");
            root.transform.SetParent(parent, false);
            s_instance = root.AddComponent<NetChat>();
            s_instance.Build();
        }

        // A line for the box: a player's own words, or (from == null) a system line in English/German.
        public static void Post(NetAvatar from, string text, string german)
        {
            if (s_instance == null)
            {
                return;
            }

            var line = from != null
                ? "<color=#" + ColorUtility.ToHtmlStringRGB(from.Colour) + ">" + Escape(from.DisplayNameOrSeat()) + ":</color> " + Escape(text)
                : "<color=#9AA6B8>" + LocalizationService.Resolve(text, german ?? text) + "</color>";
            s_instance._lines.Add((line, Time.unscaledTime + LineSeconds));

            while (s_instance._lines.Count > MaxLines)
            {
                s_instance._lines.RemoveAt(0);
            }
        }

        public static void Send(string text)
        {
            text = (text ?? string.Empty).Trim();

            if (text.Length == 0 || NetAvatar.Local == null)
            {
                return;
            }

            // FixedString128Bytes holds 125 UTF-8 bytes; cut on a character, not inside one.
            while (Encoding.UTF8.GetByteCount(text) > MaxBytes)
            {
                text = text.Substring(0, text.Length - 1);
            }

            NetAvatar.Local.ChatRpc(new FixedString128Bytes(text));
        }

        // Rich text in a player's words would let them colour or size the box.
        internal static string Escape(string text) => (text ?? string.Empty).Replace("<", "‹").Replace(">", "›");

        private void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5200;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var root = GetComponent<RectTransform>();
            var font = UIFontResolver.Resolve();
            _box = MenuKit.AddText(root, font, 19, FontStyle.Normal, TextAnchor.LowerLeft, MenuKit.Ink, 0f, 0f, 620f, 190f);
            _box.supportRichText = true;
            _box.horizontalOverflow = HorizontalWrapMode.Wrap;
            Anchor(_box.rectTransform, 24f, 150f);
            _input = MenuKit.AddText(root, font, 20, FontStyle.Bold, TextAnchor.MiddleLeft, MenuKit.Accent, 0f, 0f, 620f, 30f);
            _input.supportRichText = true;
            Anchor(_input.rectTransform, 24f, 116f);
            _banner = MenuKit.AddText(root, font, 30, FontStyle.Bold, TextAnchor.MiddleCenter, MenuKit.Accent, 0f, 0f, 1100f, 48f);
            // Bottom centre, above the boss bar: "Watching P1" stays up for a whole wave, so not over the arena.
            _banner.rectTransform.anchorMin = _banner.rectTransform.anchorMax = _banner.rectTransform.pivot = new Vector2(0.5f, 0f);
            _banner.rectTransform.anchoredPosition = new Vector2(0f, 150f);
        }

        public const float NoticeSeconds = 6f;
        private static string s_notice;
        private static float s_noticeUntil;

        // A line in the banner for a few seconds ("P2 left the run"); it outlives scene loads.
        public static void Notice(string text, float seconds)
        {
            s_notice = text;
            s_noticeUntil = Time.unscaledTime + seconds;
            Post(null, text, text);
        }

        // "Waiting for P2 ..." while another copy holds the freeze; null hides it. A notice comes first.
        public static void SetBanner(string text)
        {
            text = Time.unscaledTime < s_noticeUntil ? s_notice : text ?? string.Empty;

            if (s_instance != null && s_instance._banner != null && s_instance._banner.text != text)
            {
                s_instance._banner.text = text;
            }
        }

        private static void Anchor(RectTransform rect, float left, float bottom)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(left, bottom);
        }

        private void OnDestroy()
        {
            ReleaseInput();
            StopTyping();

            if (s_instance == this)
            {
                s_instance = null;
            }
        }

        private void Update()
        {
            if (!NetSession.IsRunning)
            {
                ReleaseInput();
                _box.text = string.Empty;
                _input.text = string.Empty;
                return;
            }

            ReadInput();
            var text = new StringBuilder();

            for (var index = _lines.Count - 1; index >= 0; index--)
            {
                if (Time.unscaledTime >= _lines[index].Until && !_typing && !_quick)
                {
                    _lines.RemoveAt(index);
                }
            }

            foreach (var line in _lines)
            {
                text.Append(line.Text).Append('\n');
            }

            _box.text = text.ToString();
            _input.text = _typing ? "> " + Escape(_typed.ToString()) + "_"
                : _quick ? QuickMenu()
                : string.Empty;
        }

        private string QuickMenu()
        {
            var lines = new StringBuilder(CardScreenGlyphs.Paint("A") + LocalizationService.Resolve(" send  ", " senden  ") + CardScreenGlyphs.Paint("B") + LocalizationService.Resolve(" close:  ", " schließen:  "));
            var count = QuickEn.Length + 1;
            lines.Append(_quickIndex < QuickEn.Length ? LocalizationService.Resolve(QuickEn[_quickIndex], QuickDe[_quickIndex]) : LocalizationService.Resolve("Type...", "Tippen..."));
            lines.Append("   (").Append(_quickIndex + 1).Append(" / ").Append(count).Append(')');
            return lines.ToString();
        }

        private void ReadInput()
        {
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;

            if (_typing)
            {
                if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                {
                    StopTyping();
                }
                else if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
                {
                    Send(_typed.ToString());
                    StopTyping();
                }
                else if (keyboard != null && keyboard.backspaceKey.wasPressedThisFrame && _typed.Length > 0)
                {
                    _typed.Length--;
                }

                return;
            }

            if (_quick)
            {
                if (pad == null || pad.buttonEast.wasPressedThisFrame)
                {
                    _quick = false;
                    ReleaseInput();
                    return;
                }

                var count = QuickEn.Length + 1;

                if (pad.dpad.up.wasPressedThisFrame)
                {
                    _quickIndex = (_quickIndex - 1 + count) % count;
                }
                else if (pad.dpad.down.wasPressedThisFrame)
                {
                    _quickIndex = (_quickIndex + 1) % count;
                }
                else if (pad.buttonSouth.wasPressedThisFrame)
                {
                    _quick = false;
                    ReleaseInput();

                    if (_quickIndex < QuickEn.Length)
                    {
                        Send(LocalizationService.Resolve(QuickEn[_quickIndex], QuickDe[_quickIndex]));
                    }
                    else
                    {
                        Heartforge.Platform.SteamPlatform.TryShowTextInput(LocalizationService.Resolve("Chat", "Chat"), string.Empty, MaxBytes, Send);
                    }
                }

                return;
            }

            // The lobby holds gameplay input while open; the chat works there too.
            var free = !InputHold.GameplayLocked || Heartforge.UI.MainMenu.CoopLobby.IsOpen;

            if (keyboard != null && keyboard.tKey.wasPressedThisFrame && free)
            {
                StartTyping();
            }
            else if (pad != null && pad.rightStickButton.wasPressedThisFrame && free)
            {
                _quick = true;
                _quickIndex = 0;
                HoldInput();
            }
        }

        private void StartTyping()
        {
            _typing = true;
            _typed.Clear();
            HoldInput();

            // The T that opened the line arrives as text too; the listener starts a frame later.
            Invoke(nameof(ListenToText), 0f);
        }

        private void ListenToText()
        {
            if (_typing && Keyboard.current != null)
            {
                Keyboard.current.onTextInput += OnText;
            }
        }

        private void StopTyping()
        {
            if (Keyboard.current != null)
            {
                Keyboard.current.onTextInput -= OnText;
            }

            _typing = false;
            ReleaseInput();
        }

        private void OnText(char character)
        {
            if (_typing && !char.IsControl(character) && Encoding.UTF8.GetByteCount(_typed.ToString() + character) <= MaxBytes)
            {
                _typed.Append(character);
            }
        }

        private void HoldInput()
        {
            if (!_heldInput && !InputHold.GameplayLocked)
            {
                _heldInput = true;
                InputHold.GameplayLocked = true;
            }
        }

        private void ReleaseInput()
        {
            if (_heldInput)
            {
                _heldInput = false;
                InputHold.GameplayLocked = false;
            }
        }
    }
}
