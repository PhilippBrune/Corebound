using System;
using System.Collections.Generic;

namespace Heartforge.Gameplay.Relics
{
    // RELIC_CHOICE (Specs/DIY/RELIC_CHOICE_2026-12-05.md): what a boss offers - pure, so the Edit Mode
    // tests can check it without a run.
    public static class RelicOfferRules
    {
        public const int OfferSize = 3;

        // Up to count distinct entries of pool that pass isEligible, in random order; fewer when fewer
        // qualify. randomBelow(n) returns an index in [0, n).
        public static List<T> Roll<T>(IList<T> pool, Func<T, bool> isEligible, int count, Func<int, int> randomBelow) where T : class
        {
            var eligible = new List<T>();

            for (var index = 0; pool != null && index < pool.Count; index++)
            {
                var item = pool[index];

                if (item != null && isEligible(item) && !eligible.Contains(item))
                {
                    eligible.Add(item);
                }
            }

            var offer = new List<T>();

            while (offer.Count < count && eligible.Count > 0)
            {
                var pick = randomBelow(eligible.Count);
                offer.Add(eligible[pick]);
                eligible.RemoveAt(pick);
            }

            return offer;
        }
    }
}
