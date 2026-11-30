using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Coop.Online;

namespace Heartforge.Gameplay.Coop
{
    // Team cards online (0.2.8): a run has teammates in local co-op (CoopSession) or online, where the
    // friends are avatars on this PC. Only the team cards ask this; enemy scaling, the lobby and the
    // fallen rule keep asking CoopSession / NetSession as before.
    public static class TeamPlay
    {
        public static bool Active => CoopSession.IsActive || NetSession.RemotePlayerCount > 0;

        public static int PlayerCount => CoopSession.PlayerCount + NetSession.RemotePlayerCount;

        public static bool IsOnline => NetSession.RemotePlayerCount > 0;

        // One Heart stays local-only (owner, 2026-11-29): one health pool across PCs is a lot of netcode
        // for one card. Swap Step and Echo Fire went online in 0.2.10; Field Medic and Quick Hands act at
        // the stand-up after the wave, which online has too.
        public static bool OfferedOnline(CardData card)
        {
            if (card == null || card.Effects == null)
            {
                return true;
            }

            foreach (var effect in card.Effects)
            {
                if (effect == null)
                {
                    continue;
                }

                switch (effect.Target)
                {
                    case CardEffectTarget.TeamOneHeart:
                        return false;
                }
            }

            return true;
        }
    }
}
