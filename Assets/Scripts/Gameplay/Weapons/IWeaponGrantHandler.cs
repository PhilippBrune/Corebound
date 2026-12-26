namespace Heartforge.Gameplay.Weapons
{
    // Implemented by whoever owns the loadout (PlayerCombatController). CardService calls it when a
    // weapon card is picked, from the shop or the reward screen, without knowing about the player.
    public interface IWeaponGrantHandler
    {
        // purchasePrice is what was paid (0 for a reward), the basis of the copy's sell value and
        // of the refund if the player declines a weapon that did not fit.
        bool TryGrantWeapon(WeaponData weapon, int tier, int purchasePrice);

        // True while an acquired weapon is waiting for a slot. Only one can wait, so no further
        // weapon may be offered until it is placed or declined.
        bool HasPendingWeapon { get; }

        // R2.3 (PLAYTEST_2026-12-22): a weapon in one of the slots is offered more often.
        bool HoldsWeapon(WeaponData weapon);

        // U4 (PLAYTEST_2026-12-22): a crit card is offered only while a weapon that can crit is equipped.
        bool HoldsCritCapableWeapon { get; }

        // R1.4 (PLAYTEST_2026-12-22): the statuses this hand can apply; a status card is offered only with its source.
        Heartforge.Gameplay.Cards.StatusSourceFlags HeldStatusSources { get; }
    }
}
