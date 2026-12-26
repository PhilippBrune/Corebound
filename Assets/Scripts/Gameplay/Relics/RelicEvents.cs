using System;

namespace Heartforge.Gameplay.Relics
{
    // Cards_and_Relics.md's Technical Design names OnRelicOffered/OnRelicSelected/OnRelicApplied as the
    // intended event surface; RelicGranted covers OnRelicApplied: a relic taken on the boss's choice
    // (RelicChoicePresenter, since 2026-12-05) or a random start relic (CardService.TryGrantRandomRelic).
    // Offered/Selected have no listener and stay unraised.
    public static class RelicEvents
    {
        public static event Action<RelicGrantedEventArgs> RelicGranted;

        public static void RaiseRelicGranted(RelicGrantedEventArgs eventArgs)
        {
            RelicGranted?.Invoke(eventArgs);
        }
    }
}
