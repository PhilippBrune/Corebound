using System;
using System.Collections.Generic;

namespace Heartforge.UI.Gameplay
{
    // What the Scrap cards pay, as a quiet feed under the Scrap counter (COMBAT_HUD_READABILITY P3-1): a toast
    // every few seconds would cover the wave banner. ScrapCardDriver reports here; CombatHudPresenter listens.
    public static class HudPayoutFeed
    {
        public static event Action<string, int> Reported;

        public static void Report(string source, int amount)
        {
            Reported?.Invoke(source, amount);
        }
    }

    // The feed's lines, decided in plain C# so the merge rule is testable: the same source within
    // the merge window adds to its line ("+12  Precision Assay  ·  3 payouts") instead of pushing
    // the previous one off; a line fades out over the last second of its life.
    public sealed class PayoutFeedModel
    {
        public const int MaxLines = 2;
        public const float MergeWindowSeconds = 2f;
        public const float LineLifetimeSeconds = 4f;
        private const float FadeSeconds = 1f;

        private readonly List<Entry> _entries = new List<Entry>(MaxLines + 1);

        public int Count => _entries.Count;

        public void Report(string source, int amount, float now)
        {
            if (amount <= 0)
            {
                return;
            }

            source = source ?? string.Empty;

            if (_entries.Count > 0 && _entries[0].Source == source && now - _entries[0].LastTime <= MergeWindowSeconds)
            {
                var merged = _entries[0];
                merged.Amount += amount;
                merged.Payouts++;
                merged.LastTime = now;
                _entries[0] = merged;
                return;
            }

            _entries.Insert(0, new Entry { Source = source, Amount = amount, Payouts = 1, LastTime = now });

            if (_entries.Count > MaxLines)
            {
                _entries.RemoveAt(_entries.Count - 1);
            }
        }

        // Drops lines that have faded completely.
        public void Expire(float now)
        {
            for (var index = _entries.Count - 1; index >= 0; index--)
            {
                if (now - _entries[index].LastTime > LineLifetimeSeconds)
                {
                    _entries.RemoveAt(index);
                }
            }
        }

        public string LineText(int index)
        {
            if (index < 0 || index >= _entries.Count)
            {
                return string.Empty;
            }

            var entry = _entries[index];
            var text = "+" + entry.Amount + "  " + entry.Source;

            if (entry.Payouts > 1)
            {
                text += LocalizationService.Resolve("  ·  " + entry.Payouts + " payouts", "  ·  " + entry.Payouts + " Auszahlungen");
            }

            return text;
        }

        public float LineAlpha(int index, float now)
        {
            if (index < 0 || index >= _entries.Count)
            {
                return 0f;
            }

            var age = now - _entries[index].LastTime;
            var fade = (LineLifetimeSeconds - age) / FadeSeconds;
            return fade >= 1f ? 1f : fade <= 0f ? 0f : (float)fade;
        }

        private struct Entry
        {
            public string Source;
            public int Amount;
            public int Payouts;
            public float LastTime;
        }
    }
}
