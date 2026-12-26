using System;
using System.Collections;
using System.Collections.Generic;
using Heartforge.Audio;
using Heartforge.Gameplay.Shared;
using Heartforge.Input;
using Heartforge.UI;
using Heartforge.UI.Cards;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Heartforge.Story
{
    // Owner 2026-11-30: after every won run the credits roll with the credits music - not only text,
    // pictures too: moments of the run just won (RunMoments); the shipped screenshots only when the
    // run has none (0.4.2 R3.3: before, they filled up to six around the run's own). Holding any
    // confirm/cancel key or button for a second skips it, from the start.
    // Its own overlay canvas (like BossIntroDirector), unscaled time, no time freeze - the music
    // override fades on scaled time and the run summary takes the freeze afterwards.
    public sealed class CreditsRoll : MonoBehaviour
    {
        private const int CanvasOrder = 280;
        private const float ScrollSpeed = 52f;
        private const float FadeSeconds = 1f;
        private const float SlideSeconds = 5.5f;
        private const float SlideFadeSeconds = 1.2f;
        private const float HoldToSkipSeconds = 1f;
        private const float EndPause = 2f;
        private const float SlideLeft = 110f;
        private const float SlideTop = 250f;
        private const float SlideWidth = 1000f;
        private const float SlideHeight = 562f;
        private const float TextLeft = 1210f;
        private const float TextWidth = 600f;
        private const float TextViewTop = 120f;
        private const float TextViewHeight = 840f;

        private static readonly string[] FallbackSlides =
        {
            "Assets/Art/UI/Credits/credits_01.jpg", "Assets/Art/UI/Credits/credits_02.jpg", "Assets/Art/UI/Credits/credits_03.jpg",
            "Assets/Art/UI/Credits/credits_04.jpg", "Assets/Art/UI/Credits/credits_05.jpg", "Assets/Art/UI/Credits/credits_06.jpg",
        };

        private static CreditsRoll s_active;

        private readonly List<Texture> _slides = new List<Texture>();
        private CanvasGroup _group;
        private RawImage _slideA;
        private RawImage _slideB;
        private RectTransform _textRect;
        private Image _skipFill;
        private float _textHeight;
        private float _time;
        private float _hold;
        private float _endTime = -1f;
        private int _slideIndex;
        private bool _showingA = true;
        private bool _gameplayWasLocked;

        public static bool IsPlaying => s_active != null;

        public static void Play(StoryData story, UnityEngine.SceneManagement.Scene scene)
        {
            if (s_active != null || story == null)
            {
                return;
            }

            var root = new GameObject("CreditsRoll", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            s_active = root.AddComponent<CreditsRoll>();
            s_active.Build(story);
        }

        private void Build(StoryData story)
        {
            var canvas = GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = CanvasOrder;
            var scaler = GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _group = GetComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = true;

            var root = (RectTransform)transform;
            MenuKit.Stretch(MenuKit.AddImage(root, null, Color.black).rectTransform);

            // A 1920 x 1080 stage in the middle; wider screens get black sides.
            var stage = MenuKit.AddGroup(root, "Stage");
            stage.anchorMin = stage.anchorMax = new Vector2(0.5f, 0.5f);
            stage.sizeDelta = new Vector2(1920f, 1080f);
            var font = UIFontResolver.Resolve();

            CollectSlides();
            MenuKit.AddWell(stage, SlideLeft - 6f, SlideTop - 6f, SlideWidth + 12f, SlideHeight + 12f, out _);
            _slideA = Slide(stage);
            _slideB = Slide(stage);
            _slideB.color = new Color(1f, 1f, 1f, 0f);
            ShowSlide(_slideA, _slides.Count > 0 ? _slides[0] : null);

            var view = MenuKit.AddGroup(stage, "CreditsView");
            MenuKit.Place(view, TextLeft, TextViewTop, TextWidth, TextViewHeight);
            view.gameObject.AddComponent<RectMask2D>();
            var text = MenuKit.AddText(view, font, 26, FontStyle.Normal, TextAnchor.UpperCenter, MenuKit.Secondary, 0f, 0f, TextWidth, 10f);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.lineSpacing = 1.15f;
            text.text = BuildText(story);
            _textHeight = text.preferredHeight;
            _textRect = text.rectTransform;
            _textRect.sizeDelta = new Vector2(TextWidth, _textHeight);
            _textRect.anchoredPosition = new Vector2(0f, -TextViewHeight);

            var hint = MenuKit.AddText(stage, font, 20, FontStyle.Normal, TextAnchor.MiddleRight, MenuKit.Dim, 1310f, 1000f, 500f, 30f);
            hint.text = LocalizationService.Resolve("Hold ", "Halte ") + CardScreenGlyphs.Paint("A") + " / " + CardScreenGlyphs.Paint("Enter")
                + LocalizationService.Resolve(" to skip", " zum Überspringen");
            _skipFill = MenuKit.AddImage(stage, null, MenuKit.Accent);
            MenuKit.Place(_skipFill.rectTransform, 1310f, 1034f, 0f, 3f);

            _gameplayWasLocked = InputHold.GameplayLocked;
            InputHold.GameplayLocked = true;

            if (story.CreditsLoop != null)
            {
                MusicStateController.PlayOverride(story.CreditsLoop, story.CreditsVolume);
            }
        }

        private static RawImage Slide(RectTransform parent)
        {
            var slideObject = new GameObject("Slide", typeof(RectTransform), typeof(RawImage));
            slideObject.transform.SetParent(parent, false);
            var image = slideObject.GetComponent<RawImage>();
            image.raycastTarget = false;
            MenuKit.Place(image.rectTransform, SlideLeft, SlideTop, SlideWidth, SlideHeight);
            return image;
        }

        // A 21:9 capture is cropped to the 16:9 frame, not squeezed into it.
        private static void ShowSlide(RawImage image, Texture texture)
        {
            image.texture = texture;

            if (texture == null)
            {
                return;
            }

            var aspect = (float)texture.width / Mathf.Max(1, texture.height);
            var frame = SlideWidth / SlideHeight;
            image.uvRect = aspect > frame
                ? new Rect((1f - frame / aspect) * 0.5f, 0f, frame / aspect, 1f)
                : new Rect(0f, (1f - aspect / frame) * 0.5f, 1f, aspect / frame);
        }

        private void CollectSlides()
        {
            foreach (var shot in RunMoments.Shots)
            {
                if (shot != null)
                {
                    _slides.Add(shot);
                }
            }

            var own = _slides.Count;

            for (var index = 0; own == 0 && index < FallbackSlides.Length; index++)
            {
                var sprite = DebugSpriteFactory.LoadProjectSprite(FallbackSlides[index]);

                if (sprite != null)
                {
                    _slides.Add(sprite.texture);
                }
            }

            Debug.Log("[Story] CREDITS slides own=" + own + " shipped=" + (_slides.Count - own));
        }

        private static string BuildText(StoryData story)
        {
            var builder = new System.Text.StringBuilder();
            var credits = story.Credits;

            for (var index = 0; credits != null && index < credits.Length; index++)
            {
                var line = credits[index] != null ? credits[index].Text : string.Empty;

                // The first line is the game's name, the title of the roll.
                builder.Append(index == 0
                    ? "<size=60><b><color=#FFC759>" + line + "</color></b></size>\n"
                    : line + "\n\n");
            }

            return builder.ToString();
        }

        private void Update()
        {
            var delta = Time.unscaledDeltaTime;
            _time += delta;

            if (_endTime < 0f)
            {
                _group.alpha = Mathf.Clamp01(_time / FadeSeconds);
                _textRect.anchoredPosition = new Vector2(0f, -TextViewHeight + _time * ScrollSpeed);
                TickSlides();
                TickSkip(delta);

                if (_textRect.anchoredPosition.y > _textHeight)
                {
                    _endTime = _time + EndPause;
                }

                return;
            }

            _group.alpha = Mathf.Clamp01((_endTime + FadeSeconds - _time) / FadeSeconds);

            if (_time >= _endTime + FadeSeconds)
            {
                Destroy(gameObject);
            }
        }

        private void TickSlides()
        {
            if (_slides.Count < 2)
            {
                return;
            }

            var index = Mathf.FloorToInt(_time / SlideSeconds) % _slides.Count;

            if (index != _slideIndex)
            {
                _slideIndex = index;
                _showingA = !_showingA;
                ShowSlide(_showingA ? _slideA : _slideB, _slides[index]);
            }

            var fade = Mathf.Clamp01((_time % SlideSeconds) / SlideFadeSeconds);
            _slideA.color = new Color(1f, 1f, 1f, _showingA ? fade : 1f - fade);
            _slideB.color = new Color(1f, 1f, 1f, _showingA ? 1f - fade : fade);
        }

        private void TickSkip(float delta)
        {
            _hold = SkipHeld() ? _hold + delta : 0f;
            _skipFill.rectTransform.sizeDelta = new Vector2(500f * Mathf.Clamp01(_hold / HoldToSkipSeconds), 3f);

            if (_hold >= HoldToSkipSeconds)
            {
                _endTime = _time;
            }
        }

        private static bool SkipHeld()
        {
            var keyboard = Keyboard.current;
            var gamepad = Gamepad.current;
            var mouse = Mouse.current;
            return (keyboard != null && (keyboard.enterKey.isPressed || keyboard.spaceKey.isPressed || keyboard.escapeKey.isPressed))
                || (gamepad != null && (gamepad.buttonSouth.isPressed || gamepad.buttonEast.isPressed || gamepad.startButton.isPressed))
                || (mouse != null && mouse.leftButton.isPressed);
        }

        private void OnDestroy()
        {
            if (s_active == this)
            {
                s_active = null;
                InputHold.GameplayLocked = _gameplayWasLocked;
                MusicStateController.ClearOverride();
            }
        }
    }

    // Pictures of the run for the credits: two combat waves of every stage and every boss fight,
    // held in memory at 640 px wide (about 0.7 MB each) and dropped when the next run starts. Never
    // written to disk, so a run continued after a quit only has the pictures since the Continue.
    public static class RunMoments
    {
        private const int MaxShots = 15; // five stages: two waves and the boss each
        private const int ShotWidth = 640;

        private static readonly List<Texture2D> s_shots = new List<Texture2D>();
        private static readonly Dictionary<int, int> s_stageShots = new Dictionary<int, int>();

        public static IReadOnlyList<Texture2D> Shots => s_shots;

        // Wave pictures taken in this stage (the boss's is not counted).
        public static int CountFor(int stage)
        {
            return s_stageShots.TryGetValue(stage, out var count) ? count : 0;
        }

        public static void Clear()
        {
            foreach (var shot in s_shots)
            {
                if (shot != null)
                {
                    UnityEngine.Object.Destroy(shot);
                }
            }

            s_shots.Clear();
            s_stageShots.Clear();
        }

        // Game time, so a pause or a menu does not use up the delay and a sped-up test run waits as long in play.
        public static IEnumerator Capture(float delay, Func<bool> stillWanted, int stage = -1)
        {
            if (delay > 0f)
            {
                yield return new WaitForSeconds(delay);
            }

            if (s_shots.Count >= MaxShots || (stillWanted != null && !stillWanted()))
            {
                yield break;
            }

            yield return new WaitForEndOfFrame();
            var full = ScreenCapture.CaptureScreenshotAsTexture();

            if (full == null)
            {
                yield break;
            }

            var height = Mathf.Max(1, Mathf.RoundToInt(ShotWidth * (float)full.height / Mathf.Max(1, full.width)));
            var target = RenderTexture.GetTemporary(ShotWidth, height, 0);
            Graphics.Blit(full, target);
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var shot = new Texture2D(ShotWidth, height, TextureFormat.RGB24, false);
            shot.ReadPixels(new Rect(0f, 0f, ShotWidth, height), 0, 0);
            shot.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.Destroy(full);
            s_shots.Add(shot);

            if (stage >= 0)
            {
                s_stageShots[stage] = CountFor(stage) + 1;
            }
        }
    }
}
