using System.Collections.Generic;

namespace Heartforge.Audio
{
    // STAGE_AUDIO §3.2: a cue may skip a play so seven enemy types dying at once do not stack into noise.
    // Keyed by the cue, on the caller's clock (AudioManager passes Time.unscaledTime).
    // shortcut: per-cue throttling on one AudioSource, upgrade to a mixer with voice groups in the 0.8 audio pass.
    public static class AudioThrottle
    {
        private struct Window
        {
            public float LastPlay;
            public float Start;
            public int Count;
        }

        private static readonly Dictionary<object, Window> s_windows = new Dictionary<object, Window>();

        // True when the cue may play now; a play it allows is counted. 0 for both limits = every play.
        public static bool Allow(object cue, float now, float minIntervalSeconds, int maxPerSecond)
        {
            if (cue == null || (minIntervalSeconds <= 0f && maxPerSecond <= 0))
            {
                return true;
            }

            if (!s_windows.TryGetValue(cue, out var window))
            {
                window = new Window { LastPlay = float.NegativeInfinity, Start = now };
            }

            if (now - window.LastPlay < minIntervalSeconds)
            {
                return false;
            }

            if (now - window.Start >= 1f)
            {
                window.Start = now;
                window.Count = 0;
            }

            if (maxPerSecond > 0 && window.Count >= maxPerSecond)
            {
                return false;
            }

            window.LastPlay = now;
            window.Count++;
            s_windows[cue] = window;
            return true;
        }
    }

    // 0.4.2 A5 (R2.2): a cap over every SFX one-shot, whatever the cue. At most PerFrame start in one frame (in-phase
    // starts summed into the "crack") and at most MaxLive sound at once, so the 32 real voices keep room for the music
    // and the boss and Core cues. Times are the caller's clock; a one-shot cannot be stopped, so its length counts.
    public sealed class OneShotBudget
    {
        private readonly int _perFrame;
        private readonly int _maxLive;
        private readonly List<float> _ends = new List<float>();
        private int _frame = -1;
        private int _startedInFrame;

        public OneShotBudget(int perFrame, int maxLive)
        {
            _perFrame = perFrame;
            _maxLive = maxLive;
        }

        public int Live => _ends.Count;

        // True when a one-shot of this many seconds may start now; a start it allows is counted.
        public bool TryTake(int frame, float now, float seconds)
        {
            if (frame != _frame)
            {
                _frame = frame;
                _startedInFrame = 0;
            }

            for (var index = _ends.Count - 1; index >= 0; index--)
            {
                if (_ends[index] <= now)
                {
                    _ends.RemoveAt(index);
                }
            }

            if (_startedInFrame >= _perFrame || _ends.Count >= _maxLive)
            {
                return false;
            }

            _startedInFrame++;
            _ends.Add(now + seconds);
            return true;
        }
    }
}
