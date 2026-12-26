namespace Heartforge.Gameplay.Cards
{
    public enum CardEffectTarget
    {
        WeaponDamageMultiplier,
        WeaponFireIntervalMultiplier,
        ResourceGainMultiplier,
        TowerDamageMultiplier,

        // Appended, not inserted, so existing serialized assets (which store this enum by
        // index) keep resolving to the same target. The first negative-effect axis: scales
        // damage the Player and Core receive, read live at hit-time by PlayerCombatController
        // and CombatHitReceiver's optional CardService source.
        IncomingDamageTakenMultiplier,

        // Scales the Player's own weapon projectile speed (CombatProjectile.Launch's optional
        // speedMultiplier parameter). Tower/Enemy/Boss projectiles are unaffected - only
        // PlayerCombatController.FireProjectile reads this.
        ProjectileSpeedMultiplier,

        // Scales the Player's own movement speed, composed multiplicatively with the existing
        // status-effect (Freeze/slow) multiplier in PlayerCombatController.MovementSpeedMultiplier.
        PlayerMovementSpeedMultiplier,

        // Economy.md's documented "standardisierte Preis-Modifikatoren aus Cards, Unlocks oder
        // Events": scales the cost EconomyService.TryPurchase charges for Shop offers and Tower
        // builds/upgrades. Read live (pull-model, same as every other multiplier here) so a
        // mid-run relic grant discounts the very next purchase.
        PurchaseCostMultiplier,

        // Appended 2026-09-29 (NEW_CARD_MECHANICS). All Add, starting at 0, unless noted.
        PoisonSpreadRadius,             // Virulent Strain: a poisoned enemy's death passes Poison on within this radius
        HealOnWaveClear,                // Field Dressing: fraction of max health healed at each wave clear
        HealPerKill,                    // Leech Rounds: health per kill, capped per wave
        ShieldStacks,                   // Reactive Plating: > 0 grants the recharging shield; more stacks recharge faster
        TowerAuraFireRate,              // Overclock Beacon: towers near the player fire this much faster
        CoreIntermissionRegen,          // Core Aegis: fraction of Core max health regenerated per second in an Intermission
        CoreDamageTakenMultiplier,      // Core Aegis: Multiply, starts at 1
        SentryDrones,                   // Sentry Drone: drones orbiting the player

        // Appended 2026-09-30: the class cards (CHARACTER_CLASSES_2026-09-30), Add.
        ClassSignaturePower,
        ClassOverchargeCharges,
        ClassHoardThresholdReduction,
        ClassTetherRadius,
        ClassContagionRadius,
        ClassSetBonusFocus,

        // Appended 2026-11-22 (playtest): Hoarder's Edge - weapon damage per full 100 Scrap held, Add,
        // read live by CardService.WeaponDamageMultiplier so spending Scrap lowers it.
        WeaponDamagePerHundredScrap,

        // Appended 2026-11-23: the team cards (COOP_CARDS_2026-11-23 section 3), Add, from 0. Kept in
        // CardModifierSnapshot's open table, read by CoopDirector / PlayerCombatController / the wallet.
        TeamReviveSpeed,                // Field Medic: whoever fell stands up after the wave with this much more health
        TeamCoveringFire,               // Covering Fire: damage bonus on enemies a teammate hit within 2 s
        TeamScrapTithe,                 // Scrap Tithe: the team's Scrap gain (one wallet until MULTIPLAYER step 3)
        TeamLinkedBarrels,              // Linked Barrels: weapon damage per living teammate within 4 m
        TeamSecondWind,                 // Second Wind Protocol: extra health when standing up at the next wave
        TeamCoreBond,                   // Core Bond: Core damage taken reduced while this player stands
        TeamSharedPlating,              // Shared Plating: share of a near teammate's damage taken instead
        TeamRally,                      // Rally: the team's fire rate after anyone is revived
        TeamLastStand,                  // Last Stand: damage while the only one standing (speed is 0.75 of it)

        // Appended 2026-11-23: COOP_TEAM_CARDS_2026-11-23 (Shared Spoils reuses TeamScrapTithe). Add, from 0.
        TeamBuddySystem,                // damage while a teammate is within 5 m
        TeamQuickHands,                 // Quick Hands: whoever fell is untouchable this many seconds into the next wave
        TeamSpotter,                    // teammates' damage on enemies you hit within 3 s
        TeamSupplyDrop,                 // shield for each teammate at a wave's start, share of their health
        TeamRelayAmmo,                  // share of teammates' magazines refilled when you start a reload
        TeamCheer,                      // healed share of your health when an elite dies
        TeamTether,                     // damage per second along the beam to the nearest teammate
        TeamSwapStep,                   // 1: Interact swaps places with a teammate in a fight
        TeamBountySplit,                // an elite's Scrap again, per teammate
        TeamOverwatch,                  // fire rate while a teammate is down
        TeamPactOfSignatures,           // class signature strength per teammate (P1's class)
        TeamGuardianAngel,              // share of a teammate's lethal hit you take instead, once per stage
        TeamCrossfire,                  // damage when two players hit the same enemy within 1 s
        TeamPackTactics,                // pierce per living teammate
        TeamPhoenixLink,                // healed share for the nearest teammate when you go down; and stand-up
        TeamRallyBanner,                // damage and speed in the banner planted at a wave's start
        TeamCorePact,                   // Core damage reduction while every player is near it
        TeamEchoFire,                   // chance a teammate's volley is copied from you
        TeamScrapBond,                  // Scrap per teammate on every pickup (one wallet until step 3)
        TeamOneHeart,                   // 1: one health pool for the team
        TeamLockstep,                   // team damage while everyone moves the same way
        TeamLastLight,                  // 1: the last one standing slows the enemies; stand up full
        TeamConvergence,                // 1: every 20 s a volley also leaves from every teammate

        // Appended 2026-12-07 (Slice 17, release 0.3.0). Indices fixed; Add, from 0. None may start
        // with "Team": NetTeamHands syncs every Team* target as a team effect.
        FrozenCritDamageBonus = 55,     // Brittle Frost: crit damage bonus on a frozen enemy
        ThermalShockBonus = 56,         // Thermal Shock: Burn hit on a frozen enemy, damage bonus
        PlagueConductor = 57,           // 1: every enemy a Shock arc strikes also gets Poison
        HaemorrhageTickRate = 58,       // Bleed on a burning enemy advances this much faster
        CascadeRadius = 59,             // Cascade Failure: radius (m) a 3-status death spreads in
        WarChestPerHundred = 60,        // War Chest: weapon damage per 100 Scrap held
        EliteScrapCache = 61,           // Salvage Rights: Scrap when an elite dies
        TowerSpendRefund = 62,          // Reinvestment: share of tower spending refunded at wave end
        ShopExtraOffers = 63,           // Market Insider: extra shop offers

        // Appended 2026-12-25 (PLAYTEST_2026-12-22 U7, 0.4.2 D1): the status relics. Indices fixed; Add, from 0.
        // They act on the enemy like the status cards above, so every hand in the run counts (NetTeamHands.Shared).
        BurnPower = 64,                 // Ember Heart: Burn ticks this share stronger
        BurnBonusSeconds = 65,          // Ember Heart: a Burn lasts this much longer
        FreezePower = 66,               // Glacier Core: Freeze's slow share this much stronger (Status Power's rule)
        FreezeBonusSeconds = 67,        // Glacier Core: a Freeze lasts this much longer
        BleedBurstBonus = 68,           // Bloodletter's Reliquary: Bleed's closing hit this share stronger
        ShockExtraTargets = 69,         // Storm Lattice: a Shock arc strikes this many enemies more
        StatusTickPower = 70,           // Contagion Engine: Burn, Poison and Bleed ticks this share stronger
        StatusDurationBonus = 71,       // Contagion Engine: every status with a clock lasts this share longer
        StatusContagionRadius = 72      // Contagion Engine: a death with 2 statuses spreads them this far (m)
    }
}