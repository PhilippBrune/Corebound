using Heartforge.Audio;
using Heartforge.Gameplay.Shared;
using Heartforge.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Heartforge.UI.MainMenu
{
    // Specs/DIY/LOGO_INTRO_2026-11-22.md (playtest 2026-11-18, Q4 B, Q14): about 2.5 s before the
    // title screen - black, the logo fades in, the Core crystal in its O flares once with a low hum,
    // then the logo fades as the title comes up. Only at game start, not on a return from a run; any
    // key, button or click skips it, and that press does not also count as "Press Start".
    public sealed class MainMenuLogoIntro
    {
        private const float FadeInEnd = 0.6f;
        private const float FlareEnd = 1.6f;
        private const float End = 2.5f;
        private const float SkippableAfter = 0.15f;
        private const float MaxFrameStep = 0.05f;
        private const float LogoWidth = 900f;
        private const float GlowSize = 300f;
        private const float HumFrequency = 110f;
        private const float HumSeconds = 1.1f;
        private const float HumVolume = 0.16f;

        // Where the crystal sits in heartforge_logo.png, as a share of its width and height from the
        // top left (measured on the mockup, 2026-11-22).
        private static readonly Vector2 CrystalShare = new Vector2(0.362f, 0.545f);

        private static bool s_played;
        private static int s_skippedFrame = -1;

        private readonly RectTransform _root;
        private readonly CanvasGroup _group;
        private readonly Image _black;
        private readonly Image _logo;
        private readonly Image _glow;
        private readonly AudioSource _audio;
        private readonly AudioClip _humClip;
        private readonly bool _ownsClip;
        private float _time;
        private bool _hummed;

        // The title screen's mouse handling skips its first click while this is true.
        public static bool BlocksInput => IsPlaying || s_skippedFrame == Time.frameCount;

        public static bool IsPlaying { get; private set; }

        public static bool ShouldPlay(bool titleVisible)
        {
            if (s_played || !titleVisible)
            {
                return false;
            }
#if UNITY_EDITOR
            // The autopilot photographs the title screen at once; the intro would be in the shot -
            // except in its `hints` variant, which is there to photograph first-time screens.
            if (UnityEditor.SessionState.GetBool("Heartforge.DebugAutopilot.ActiveSession", false)
                && !UnityEditor.SessionState.GetBool(ScreenHints.DebugHintsSessionKey, false))
            {
                return false;
            }
#endif
            return true;
        }

        public MainMenuLogoIntro(RectTransform parent, Sprite logo, GameObject audioHost, AudioClip humClip)
        {
            s_played = true;
            IsPlaying = true;
            _root = MenuKit.AddGroup(parent, "LogoIntro");
            MenuKit.Stretch(_root);
            _root.SetAsLastSibling();
            _group = _root.gameObject.AddComponent<CanvasGroup>();
            _black = MenuKit.AddImage(_root, null, Color.black);
            MenuKit.Stretch(_black.rectTransform);

            _logo = MenuKit.AddImage(_root, logo, Color.white);
            _logo.preserveAspect = true;
            var aspect = logo != null ? logo.rect.height / Mathf.Max(1f, logo.rect.width) : 0.36f;
            var logoRect = _logo.rectTransform;
            logoRect.anchorMin = logoRect.anchorMax = logoRect.pivot = new Vector2(0.5f, 0.5f);
            logoRect.sizeDelta = new Vector2(LogoWidth, LogoWidth * aspect);
            logoRect.anchoredPosition = Vector2.zero;

            _glow = MenuKit.AddImage(_root, DebugSpriteFactory.ResolveSoftShadowSprite(), new Color(1f, 0.72f, 0.32f, 0f));
            var glowRect = _glow.rectTransform;
            glowRect.anchorMin = glowRect.anchorMax = glowRect.pivot = new Vector2(0.5f, 0.5f);
            glowRect.sizeDelta = new Vector2(GlowSize, GlowSize);
            glowRect.anchoredPosition = new Vector2((CrystalShare.x - 0.5f) * LogoWidth, (0.5f - CrystalShare.y) * LogoWidth * aspect);

            _audio = audioHost != null ? audioHost.AddComponent<AudioSource>() : null;

            if (_audio != null)
            {
                _audio.playOnAwake = false;
                _audio.spatialBlend = 0f;
            }

            _ownsClip = humClip == null;
            _humClip = humClip != null ? humClip : ProceduralToneFactory.BuildToneClip("LogoIntroHum", HumFrequency, HumSeconds);

            // Confirm, Cancel and Pause skip it rather than reach the title screen.
            InputHold.Holder = Skip;
            Apply();
        }

        // Returns false once the intro is over and the presenter can drop it.
        public bool Tick()
        {
            if (!IsPlaying)
            {
                return false;
            }

            // Capped: unscaled time is not clamped, and the frames right after the menu loads can
            // last a second or more - the whole intro would pass unseen in two frames.
            _time += Mathf.Min(Time.unscaledDeltaTime, MaxFrameStep);

            if (_time > SkippableAfter && AnyPressed())
            {
                Skip();
                return false;
            }

            if (!_hummed && _time >= FadeInEnd)
            {
                _hummed = true;
                var manager = Object.FindFirstObjectByType<AudioManager>();

                if (_audio != null && _humClip != null)
                {
                    _audio.PlayOneShot(_humClip, HumVolume * (manager != null ? manager.UiVolume : 1f));
                }
            }

            if (_time >= End)
            {
                Finish();
                return false;
            }

            Apply();
            return true;
        }

        private void Apply()
        {
            var fadeIn = Mathf.Clamp01(_time / FadeInEnd);
            var fadeOut = Mathf.Clamp01((_time - FlareEnd) / (End - FlareEnd));
            _logo.color = new Color(1f, 1f, 1f, fadeIn);
            _group.alpha = 1f - fadeOut;
            var flare = _time > FadeInEnd && _time < FlareEnd ? Mathf.Sin(Mathf.PI * (_time - FadeInEnd) / (FlareEnd - FadeInEnd)) : 0f;
            var glowColor = _glow.color;
            glowColor.a = 0.9f * flare;
            _glow.color = glowColor;
            _glow.rectTransform.localScale = Vector3.one * (0.8f + 0.4f * flare);
        }

        private void Skip()
        {
            s_skippedFrame = Time.frameCount;
            Finish();
        }

        private void Finish()
        {
            IsPlaying = false;

            if (InputHold.Holder == (System.Action)Skip)
            {
                InputHold.Holder = null;
            }

            if (_root != null)
            {
                Object.Destroy(_root.gameObject);
            }

            if (_ownsClip)
            {
                ProceduralToneFactory.DestroyClip(_humClip);
            }
        }

        private static bool AnyPressed()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            var gamepad = Gamepad.current;
            return (keyboard != null && keyboard.anyKey.wasPressedThisFrame)
                || (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))
                || (gamepad != null && (gamepad.buttonSouth.wasPressedThisFrame || gamepad.buttonEast.wasPressedThisFrame
                    || gamepad.buttonNorth.wasPressedThisFrame || gamepad.buttonWest.wasPressedThisFrame || gamepad.startButton.wasPressedThisFrame));
        }
    }
}
