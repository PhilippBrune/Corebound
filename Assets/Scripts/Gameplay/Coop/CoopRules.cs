using UnityEngine;

namespace Heartforge.Gameplay.Coop
{
    // Specs/DIY/MULTIPLAYER_2026-11-22.md section 2, the scaling table, and the way back (build step 2).
    // Every number is x1 in a solo run.
    public static class CoopRules
    {
        // Team cards (COOP_CARDS_2026-11-23 section 3): first values, measured with coopN runs.
        public const float TeamCardRadius = 4f;
        public const float CoveringFireWindow = 2f;
        // Rally runs from the start of the wave after a fall (2026-11-29), when few enemies are out yet.
        public const float RallySeconds = 8f;
        public const float LastStandSpeedShare = 0.75f;
        public const float MaxPlatingShare = 0.6f;
        public const float MinCoreBondFactor = 0.4f;
        public const float BuddyRadius = 5f;
        public const float SpotterWindow = 3f;
        public const float CrossfireWindow = 1f;
        public const float GuardianRadius = 6f;
        public const float CorePactRadius = 8f;
        public const float PhoenixStandUpBonus = 0.4f;

        public const float NextWaveHealth = 0.1f;

        // One Heart: what every living player shows once `damage` came out of their joined health; 0 = all fall.
        public static float OneHeartShare(float teamHealth, float teamMaxHealth, float damage)
        {
            return teamMaxHealth > 0f ? Mathf.Clamp01((teamHealth - damage) / teamMaxHealth) : 0f;
        }

        // Playtest 2026-12-17 T9 / D4: one shared camera, and testers walked out of it. The camera frames every
        // living player, up to the whole arena; a player is held inside that picture. The margins keep the drawn
        // figure (0.5 m) and its "P2" tag (top 1.01 m above the feet's centre, 0.8 m wide health bar) in view.
        public const float ViewHoldSide = 0.45f;
        public const float ViewHoldBottom = 0.3f;
        public const float ViewHoldTop = 1.05f;
        // Room the framing keeps beyond the outermost players, so the zoom moves before the hold bites.
        public const float ViewFrameSlack = 1f;

        // The co-op zoom cap: the whole arena, with a tag's room above the top wall. Never further.
        public static float ZoomCap(Vector2 arenaSize, float aspect, float wallAllowance)
        {
            return Mathf.Max(arenaSize.y * 0.5f + ViewHoldTop, (arenaSize.x * 0.5f + wallAllowance) / Mathf.Max(0.1f, aspect));
        }

        // The orthographic size that frames the players' box (min/max of their positions), margins included.
        public static float PlayersFrameSize(Vector2 min, Vector2 max, float aspect)
        {
            var halfHeight = (max.y - min.y + ViewHoldBottom + ViewHoldTop) * 0.5f + ViewFrameSlack;
            var halfWidth = (max.x - min.x) * 0.5f + ViewHoldSide + ViewFrameSlack;
            return Mathf.Max(halfHeight, halfWidth / Mathf.Max(0.1f, aspect));
        }

        // The middle of that box, margins included (the tag sits above the player).
        public static Vector2 PlayersFrameCentre(Vector2 min, Vector2 max)
        {
            return new Vector2((min.x + max.x) * 0.5f, (min.y + max.y + ViewHoldTop - ViewHoldBottom) * 0.5f);
        }

        // The camera's zoom target before a boss focus. Solo (and online, one player per machine) keeps the old
        // rule: the arena, capped at maxSize x ArenaScale. Local co-op zooms out further to frame the players, up to
        // coopCap at most.
        public static float ZoomTarget(float arenaFrame, float playersFrame, float coopCap, float minSize, float maxSize, float arenaScale, bool localCoop)
        {
            var size = Mathf.Clamp(arenaFrame, minSize, maxSize * arenaScale);
            return localCoop ? Mathf.Max(size, Mathf.Min(playersFrame, coopCap)) : size;
        }

        // Where a player may stand inside the picture `view` (world rect): the nearest point with the margins kept.
        public static Vector2 HeldInView(Vector2 position, Rect view)
        {
            return new Vector2(
                Mathf.Clamp(position.x, view.xMin + ViewHoldSide, Mathf.Max(view.xMin + ViewHoldSide, view.xMax - ViewHoldSide)),
                Mathf.Clamp(position.y, view.yMin + ViewHoldBottom, Mathf.Max(view.yMin + ViewHoldBottom, view.yMax - ViewHoldTop)));
        }

        private static readonly float[] ArenaScales = { 1f, 1f, 1.25f, 1.4f };
        private static readonly float[] CountMultipliers = { 1f, 1f, 1.7f, 2.3f };
        private static readonly float[] HealthMultipliers = { 1f, 1f, 1.4f, 1.7f };
        private static readonly float[] DamageMultipliers = { 1f, 1f, 1.15f, 1.25f };
        private static readonly float[] SecondBossHealth = { 0f, 0f, 0.6f, 0.8f };

        // PLAYTEST_2026-12-17 D2 (owner 2026-12-21): local co-op's share on top of the stage's Scrap factor, by player
        // count and stage. One wallet feeds everyone, so it pays more early, and less late, where the bigger waves overpay.
        private static readonly float[][] ScrapMultipliers =
        {
            new[] { 1f, 1f, 1f, 1f, 1f },
            new[] { 1f, 1f, 1f, 1f, 1f },
            new[] { 1.25f, 1.12f, 0.9f, 0.82f, 0.8f },
            new[] { 1.5f, 1.25f, 0.8f, 0.65f, 0.6f },
        };

        // Online (COOP_ONLINE step 3), the host's run counts the players on the other PCs too.
        private static int Players => Mathf.Clamp((CoopSession.IsActive ? CoopSession.PlayerCount : 1) + Heartforge.Gameplay.Coop.Online.NetSession.RemotePlayerCount, 1, CoopSession.MaxPlayers);

        public static float ArenaScale => ArenaScales[Players];

        public static float CountMultiplier => CountMultipliers[Players];

        public static float EnemyHealthMultiplier => HealthMultipliers[Players];

        public static float EnemyDamageMultiplier => DamageMultipliers[Players];

        // The second boss's share of its own health; 0 = no second boss (solo).
        public static float SecondBossHealthShare => SecondBossHealth[Players];

        // For tests: the table by player count.
        public static float ArenaScaleFor(int players) => ArenaScales[Mathf.Clamp(players, 1, CoopSession.MaxPlayers)];

        public static float ScrapMultiplierFor(int players, int stageIndex)
        {
            var row = ScrapMultipliers[Mathf.Clamp(players, 1, CoopSession.MaxPlayers)];
            return row[Mathf.Clamp(stageIndex, 1, row.Length) - 1];
        }

        public static float CountMultiplierFor(int players) => CountMultipliers[Mathf.Clamp(players, 1, CoopSession.MaxPlayers)];
    }
}
