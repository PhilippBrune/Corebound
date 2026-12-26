using Heartforge.MetaProgression;

namespace Heartforge.Gameplay.Combat
{
    // PLAYTEST_2026-12-22 U3 (0.4.2 B4): a status weapon's Status Power and Status Duration upgrades, read by
    // the receiver from the weapon that started the status, through the profile of the player whose slot
    // fired it (a local guest plays from their own).
    public static class StatusUpgrades
    {
        // The Arc Caster's shock has no clock: Duration widens its arcs instead, 1 m per bonus second
        // (0.25 m per rank), and Power multiplies the arcs' damage.
        public const float ArcReachPerBonusSecond = 1f;

        public static float Power(DamageContext? source) => Get(source, UpgradableStat.StatusPower);

        public static float BonusSeconds(DamageContext? source) => Get(source, UpgradableStat.StatusDuration);

        private static float Get(DamageContext? source, UpgradableStat stat)
        {
            // shortcut: an online friend's hit (RemoteOwner != 0) gets no ranks, the host does not know the
            // friend's profile; send them with the NetShot when online status upgrades matter.
            if (!source.HasValue || source.Value.SourceType != DamageSourceType.Player || source.Value.SourceId == null
                || source.Value.RemoteOwner != 0)
            {
                return 0f;
            }

            return UpgradesOfSeat(source.Value.SourceSeat).Get(source.Value.SourceId, stat);
        }

        private static UpgradeSnapshot UpgradesOfSeat(int seat)
        {
            var players = Heartforge.Gameplay.Coop.CoopPlayers.All;

            for (var index = 0; index < players.Count; index++)
            {
                var player = players[index];

                if (player != null && (player.Seat != null ? player.Seat.Index : 0) == seat)
                {
                    return player.Upgrades;
                }
            }

            return RunProgressionSnapshot.Current.Upgrades;
        }
    }
}
