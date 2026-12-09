using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Heartforge.Gameplay.Weapons;
using Heartforge.UI;
using UnityEngine;

namespace Heartforge.Gameplay.Cards
{
    // Docs/AI/Reward_Screen.md: the reward footer is "Explanation of the Card with % values". Card
    // descriptions are authored prose ("a solid Tower damage increase"), so the numbers are built
    // from the effect data itself - which also means they can never disagree with what the card
    // actually does.
    //
    // REWARD_SHOP_READABILITY_2026-10-19, build step 1: each effect is now a CardEffectLine, so the
    // card face can show "+15%" over "weapon damage" from the same data. Describe() joins the
    // lines' sentences exactly as it always joined its parts, so the footer, Records and the
    // autopilot's card log read the same as before.
    public static class CardEffectDescriber
    {
        private const string Separator = "  ·  ";

        public static string Describe(CardData card)
        {
            return Join(DescribeLines(card));
        }

        public static string DescribeWeapon(WeaponData weapon)
        {
            return Join(DescribeWeaponLines(weapon, 0));
        }

        public static List<CardEffectLine> DescribeLines(CardData card)
        {
            return DescribeLines(card, 0);
        }

        // weaponTier only matters for a weapon card: the tier its copy arrives at (the offered
        // rarity), which scales damage and fire interval (WeaponTierRules).
        public static List<CardEffectLine> DescribeLines(CardData card, int weaponTier)
        {
            var lines = new List<CardEffectLine>(4);

            if (card == null)
            {
                return lines;
            }

            if (card.IsWeaponCard)
            {
                return DescribeWeaponLines(card.GrantedWeapon, weaponTier);
            }

            var effectLines = DescribeEffectLines(card.Effects, card.WeaponModifiers);
            var installs = card.InstallsLine;

            // Slice 17: a Factory chain card names the chain it installs.
            if (!string.IsNullOrEmpty(installs))
            {
                effectLines.Add(TextLine(CardStat.Scrap, LocalizationService.Resolve("Installs: ", "Installiert: ") + installs, CardEffectKey.None, 0f));
            }

            return effectLines;
        }

        // A card's effects, or a relic's - the pause menu and the relic reveal describe relics
        // with the card face's lines (OTHER_MENUS P1-1, P3-1).
        public static List<CardEffectLine> DescribeEffectLines(CardEffectData[] effects, Heartforge.Gameplay.Weapons.WeaponModifierData[] modifiers)
        {
            var lines = new List<CardEffectLine>(4);

            if (effects != null)
            {
                for (var index = 0; index < effects.Length; index++)
                {
                    if (effects[index] != null)
                    {
                        lines.Add(DescribeCardEffect(effects[index]));
                    }
                }
            }

            if (modifiers != null)
            {
                for (var index = 0; index < modifiers.Length; index++)
                {
                    if (modifiers[index] != null)
                    {
                        AddIfDescribed(lines, DescribeWeaponModifier(modifiers[index]));
                    }
                }
            }

            return lines;
        }

        public static List<CardEffectLine> DescribeWeaponLines(WeaponData weapon, int tier)
        {
            var lines = new List<CardEffectLine>(5);

            if (weapon == null)
            {
                return lines;
            }

            var damage = (weapon.DamageProfile != null ? weapon.DamageProfile.BaseDamage : 1f) * WeaponTierRules.DamageMultiplier(tier);
            var pattern = weapon.AttackPattern;
            var count = pattern != null ? pattern.ProjectileCount : 1;
            lines.Add(new CardEffectLine(
                CardStat.Damage,
                Number(damage) + (count > 1 ? " ×" + count : string.Empty),
                LocalizationService.Resolve("Damage", "Schaden"),
                CardEffectPolarity.Neutral,
                LocalizationService.Resolve("Damage ", "Schaden ") + Number(damage),
                CardEffectKey.None,
                damage));

            if (pattern != null)
            {
                var interval = pattern.FireIntervalSeconds * WeaponTierRules.FireIntervalMultiplier(tier);
                lines.Add(new CardEffectLine(
                    CardStat.FireRate,
                    Number(interval) + " s",
                    LocalizationService.Resolve("Fire interval", "Feuerintervall"),
                    CardEffectPolarity.Neutral,
                    (count > 1 ? count + "x " : string.Empty) + LocalizationService.Resolve("every ", "alle ") + Number(interval) + " s",
                    CardEffectKey.None,
                    interval));

                if (pattern.MagazineSize > 0)
                {
                    lines.Add(new CardEffectLine(
                        CardStat.Reload,
                        pattern.MagazineSize + " / " + Number(pattern.ReloadSeconds) + " s",
                        LocalizationService.Resolve("Magazine / reload", "Magazin / Nachladen"),
                        CardEffectPolarity.Neutral,
                        pattern.MagazineSize + LocalizationService.Resolve(" rounds, ", " Schuss, ") + Number(pattern.ReloadSeconds) + LocalizationService.Resolve(" s reload", " s Nachladen"),
                        CardEffectKey.None,
                        pattern.MagazineSize));
                }
            }

            if (weapon.Projectile != null && weapon.Projectile.PierceCount > 0)
            {
                lines.Add(new CardEffectLine(
                    CardStat.Pierce,
                    weapon.Projectile.PierceCount.ToString(CultureInfo.InvariantCulture),
                    LocalizationService.Resolve("Pierce", "Durchschlag"),
                    CardEffectPolarity.Neutral,
                    LocalizationService.Resolve("pierces ", "durchdringt ") + weapon.Projectile.PierceCount,
                    CardEffectKey.None,
                    weapon.Projectile.PierceCount));
            }

            if (weapon.DamageProfile != null && weapon.DamageProfile.ApplyStatusEffect)
            {
                var freezes = weapon.DamageProfile.StatusEffectType == Combat.StatusEffectType.Freeze;
                lines.Add(new CardEffectLine(
                    freezes ? CardStat.Freeze : CardStat.Burn,
                    LocalizationService.Resolve("yes", "ja"),
                    freezes ? LocalizationService.Resolve("Freeze on hit", "Friert bei Treffer") : LocalizationService.Resolve("Burn on hit", "Brennt bei Treffer"),
                    CardEffectPolarity.Neutral,
                    freezes ? LocalizationService.Resolve("freezes (frozen enemies are crit twice as often)", "friert ein (eingefrorene Gegner werden doppelt so oft kritisch getroffen)") : LocalizationService.Resolve("burns (burning enemies take +15 % damage)", "verbrennt (brennende Gegner nehmen +15 % Schaden)"),
                    CardEffectKey.None,
                    1f));
            }

            var innate = weapon.InnateEffects;

            if (innate != null)
            {
                for (var index = 0; index < innate.Length; index++)
                {
                    AddIfDescribed(lines, DescribeWeaponTargetLine(innate[index].Target, innate[index].Value, string.Empty));
                }
            }

            return lines;
        }

        // The same line for a total instead of one card's amount - "+24%" for two +12% crit cards -
        // so a before/after preview reads in exactly the card's own units (CardBuildPreview).
        public static CardEffectLine DescribeTotal(CardEffectKey key, float total)
        {
            switch (key.Kind)
            {
                case CardEffectKey.CardEffectKind:
                    // A multiplier target's total is a multiplier even when single cards add to it.
                    var target = (CardEffectTarget)key.Target;
                    var multiplier = key.Combine == CardEffectCombine.Multiply || key.Combine == CardEffectCombine.Pool || CardEffectKey.IsMultiplierTarget(target);
                    return DescribeCardEffect(target, multiplier ? CardEffectOperation.Multiply : CardEffectOperation.Add, total);
                case CardEffectKey.WeaponModifierKind:
                    return DescribeCardWeaponLine((WeaponModifierTarget)key.Target, total, key.RequiredWeaponId);
                default:
                    return default;
            }
        }

        private static CardEffectLine DescribeCardEffect(CardEffectData effect)
        {
            return DescribeCardEffect(effect.Target, effect.Operation, effect.Value);
        }

        private static CardEffectLine DescribeCardEffect(CardEffectTarget target, CardEffectOperation operation, float amount)
        {
            var key = CardEffectKey.ForCardEffect(target, operation);

            // The NEW_CARD_MECHANICS targets are mechanics, not stat multipliers, so "+0.5 HealPerKill"
            // would be the honest-but-useless fallback; each gets a sentence with its real numbers.
            if (TryDescribeMechanic(target, amount, key, out var mechanic))
            {
                return mechanic;
            }

            var label = CardTargetLabel(target);
            var value = operation == CardEffectOperation.Add ? Signed(amount) : Percent(amount);
            var polarity = operation == CardEffectOperation.Add
                ? SignPolarity(amount, false)
                : MultiplierPolarity(amount, LowerIsBetter(target));
            return new CardEffectLine(CardTargetStat(target), value, label, polarity, value + " " + label, key, amount);
        }

        private static bool TryDescribeMechanic(CardEffectTarget target, float value, CardEffectKey key, out CardEffectLine line)
        {

            switch (target)
            {
                case CardEffectTarget.PoisonSpreadRadius:
                    line = new CardEffectLine(CardStat.Poison, Number(value), LocalizationService.Resolve("poison spread on death", "Giftsprung beim Tod"), CardEffectPolarity.Gain,
                        LocalizationService.Resolve("Poison spreads on death (", "Gift springt beim Tod über (") + Number(value) + LocalizationService.Resolve(" units)", " Einheiten)"), key, value);
                    return true;
                case CardEffectTarget.HealOnWaveClear:
                    line = new CardEffectLine(CardStat.Health, Signed(value * 100f) + "%", LocalizationService.Resolve("health per wave clear", "Leben pro Welle"), SignPolarity(value, false),
                        Signed(value * 100f) + LocalizationService.Resolve("% health per wave clear", " % Leben pro geschaffter Welle"), key, value);
                    return true;
                case CardEffectTarget.HealPerKill:
                    line = new CardEffectLine(CardStat.Health, Signed(value), LocalizationService.Resolve("health per kill", "Leben pro Kill"), SignPolarity(value, false),
                        Signed(value) + LocalizationService.Resolve(" health per kill (", " Leben pro Kill (") + Combat.PlayerSupportRules.HealPerKillCapPerWave + LocalizationService.Resolve(" per wave)", " pro Welle)"), key, value);
                    return true;
                case CardEffectTarget.ShieldStacks:
                    line = new CardEffectLine(CardStat.Shield, Signed(value), LocalizationService.Resolve("shield charge", "Schildladung"), SignPolarity(value, false),
                        LocalizationService.Resolve("shield blocks one hit (", "Schild blockt einen Treffer (") + Number(Combat.PlayerSupportRules.ShieldRechargeSeconds) + LocalizationService.Resolve(" s recharge)", " s Aufladung)"), key, value);
                    return true;
                case CardEffectTarget.TowerAuraFireRate:
                    line = new CardEffectLine(CardStat.TowerFireRate, Signed(value * 100f) + "%", LocalizationService.Resolve("fire rate, towers near you", "Feuerrate naher Türme"), SignPolarity(value, false),
                        Signed(value * 100f) + LocalizationService.Resolve("% fire rate for towers within ", " % Feuerrate für Türme im Umkreis von ") + Number(Combat.PlayerSupportRules.TowerAuraRadius), key, value);
                    return true;
                case CardEffectTarget.CoreIntermissionRegen:
                    line = new CardEffectLine(CardStat.Core, Number(value * 100f) + "%/s", LocalizationService.Resolve("Core regen between waves", "Kernregeneration in Pausen"), CardEffectPolarity.Gain,
                        LocalizationService.Resolve("Core regenerates ", "Kern regeneriert ") + Number(value * 100f) + LocalizationService.Resolve("%/s in an intermission", " %/s in der Zwischenphase"), key, value);
                    return true;
                case CardEffectTarget.CoreDamageTakenMultiplier:
                    line = new CardEffectLine(CardStat.Core, Percent(value), LocalizationService.Resolve("Core damage taken", "erlittener Kernschaden"), MultiplierPolarity(value, true),
                        Percent(value) + LocalizationService.Resolve(" Core damage taken", " erlittener Kernschaden"), key, value);
                    return true;
                case CardEffectTarget.SentryDrones:
                    line = new CardEffectLine(CardStat.Drone, Signed(value), LocalizationService.Resolve("sentry drone", "Wächterdrohne"), SignPolarity(value, false),
                        Signed(value) + LocalizationService.Resolve(" sentry drone (", " Wächterdrohne (") + Number(Combat.PlayerSupportRules.DroneDamageFraction * 100f) + LocalizationService.Resolve("% of primary damage)", " % des Primärschadens)"), key, value);
                    return true;

                // The class cards (CHARACTER_CLASSES_2026-09-30) push the class's own signature.
                case CardEffectTarget.ClassSignaturePower:
                    line = new CardEffectLine(CardStat.Signature, Signed(value * 100f) + "%", LocalizationService.Resolve("signature strength", "Signaturstärke"), SignPolarity(value, false),
                        Signed(value * 100f) + LocalizationService.Resolve("% signature strength", " % Signaturstärke"), key, value);
                    return true;
                case CardEffectTarget.ClassOverchargeCharges:
                    line = new CardEffectLine(CardStat.Signature, Signed(value), LocalizationService.Resolve("overcharge per tower", "Überladung pro Turm"), SignPolarity(value, false),
                        Signed(value) + LocalizationService.Resolve(" overcharge per tower per wave", " Überladung pro Turm und Welle"), key, value);
                    return true;
                case CardEffectTarget.ClassHoardThresholdReduction:
                    line = new CardEffectLine(CardStat.Scrap, "-" + Number(value), LocalizationService.Resolve("Scrap until hoard", "Schrott bis zum Hort"), CardEffectPolarity.Gain,
                        LocalizationService.Resolve("hoard starts ", "Hort beginnt ") + Number(value) + LocalizationService.Resolve(" Scrap earlier", " Schrott früher"), key, value);
                    return true;
                case CardEffectTarget.ClassTetherRadius:
                    line = new CardEffectLine(CardStat.Signature, Signed(value), LocalizationService.Resolve("tether range", "Reichweite der Fessel"), SignPolarity(value, false),
                        Signed(value) + LocalizationService.Resolve(" tether range", " Reichweite der Fessel"), key, value);
                    return true;
                case CardEffectTarget.ClassContagionRadius:
                    line = new CardEffectLine(CardStat.Signature, Signed(value), LocalizationService.Resolve("contagion range", "Reichweite der Ansteckung"), SignPolarity(value, false),
                        Signed(value) + LocalizationService.Resolve(" contagion range", " Reichweite der Ansteckung"), key, value);
                    return true;
                case CardEffectTarget.ClassSetBonusFocus:
                    line = new CardEffectLine(CardStat.Signature, Signed(value), LocalizationService.Resolve("copy for your largest stack", "Kopie für deinen größten Stapel"), SignPolarity(value, false),
                        Signed(value) + LocalizationService.Resolve(" copy counted for your largest stack", " gezählte Kopie für deinen größten Stapel"), key, value);
                    return true;
                case CardEffectTarget.WeaponDamagePerHundredScrap:
                    line = new CardEffectLine(CardStat.Scrap, Signed(value * 100f) + "%", LocalizationService.Resolve("damage per 100 Scrap held", "Schaden pro 100 Schrott im Besitz"), SignPolarity(value, false),
                        Signed(value * 100f) + LocalizationService.Resolve("% weapon damage for every 100 Scrap you hold", " % Waffenschaden für je 100 Schrott in deinem Besitz"), key, value);
                    return true;
                default:
                    var release = ReleaseSentence(target, value);

                    if (release != null)
                    {
                        line = TextLine(ReleaseStat(target), release, key, value);
                        return true;
                    }

                    var team = TeamSentence(target, value);

                    if (team != null)
                    {
                        line = new CardEffectLine(TeamStat(target), Signed(value * 100f) + "%", LocalizationService.Resolve("team", "Team"), CardEffectPolarity.Gain, team, key, value);
                        return true;
                    }

                    line = default;
                    return false;
            }
        }

        // The team cards (COOP_CARDS_2026-11-23 section 3); also read by the frozen test copy, so the
        // freeze covers what existed before them.
        public static string TeamSentence(CardEffectTarget target, float value)
        {
            var percent = Number(value * 100f);
            var radius = Number(Heartforge.Gameplay.Coop.CoopRules.TeamCardRadius);

            switch (target)
            {
                case CardEffectTarget.TeamReviveSpeed:
                    return LocalizationService.Resolve("whoever fell stands up after the wave with ", "wer gefallen ist, steht nach der Welle mit ") + "+" + percent
                        + LocalizationService.Resolve("% more health", " % mehr Leben auf");
                case CardEffectTarget.TeamCoveringFire:
                    return "+" + percent + LocalizationService.Resolve("% damage to enemies a teammate hit in the last ", " % Schaden gegen Gegner, die ein Mitspieler in den letzten ")
                        + Number(Heartforge.Gameplay.Coop.CoopRules.CoveringFireWindow) + LocalizationService.Resolve(" s", " s traf");
                case CardEffectTarget.TeamScrapTithe:
                    return "+" + percent + LocalizationService.Resolve("% Scrap for the whole team", " % Schrott für das ganze Team");
                case CardEffectTarget.TeamLinkedBarrels:
                    return "+" + percent + LocalizationService.Resolve("% weapon damage per living teammate within ", " % Waffenschaden je lebendem Mitspieler im Umkreis von ") + radius + " m";
                case CardEffectTarget.TeamSecondWind:
                    return LocalizationService.Resolve("down at a wave's end: you stand up with ", "am Boden bei Wellenende: du stehst mit ") + "+" + percent
                        + LocalizationService.Resolve("% more health", " % mehr Leben auf");
                case CardEffectTarget.TeamCoreBond:
                    return LocalizationService.Resolve("the Core takes ", "der Kern nimmt ") + percent + LocalizationService.Resolve("% less damage while you stand", " % weniger Schaden, solange du stehst");
                case CardEffectTarget.TeamSharedPlating:
                    return LocalizationService.Resolve("you take ", "du nimmst ") + percent + LocalizationService.Resolve("% of the hits on teammates within ", " % der Treffer auf Mitspieler im Umkreis von ")
                        + radius + LocalizationService.Resolve(" m", " m auf dich");
                case CardEffectTarget.TeamRally:
                    return LocalizationService.Resolve("after a wave in which someone fell, the team fires ", "nach einer Welle, in der jemand gefallen ist, feuert das Team ") + percent
                        + LocalizationService.Resolve("% faster for the first ", " % schneller in den ersten ") + Number(Heartforge.Gameplay.Coop.CoopRules.RallySeconds)
                        + LocalizationService.Resolve(" s of the next wave", " s der nächsten Welle");
                case CardEffectTarget.TeamLastStand:
                    return LocalizationService.Resolve("last one standing: ", "als Letzter stehend: ") + "+" + percent + LocalizationService.Resolve("% damage and ", " % Schaden und ")
                        + "+" + Number(value * 100f * Heartforge.Gameplay.Coop.CoopRules.LastStandSpeedShare) + LocalizationService.Resolve("% speed", " % Tempo");

                // COOP_TEAM_CARDS_2026-11-23.
                case CardEffectTarget.TeamBuddySystem:
                    return "+" + percent + LocalizationService.Resolve("% weapon damage while a teammate is within ", " % Waffenschaden, solange ein Mitspieler im Umkreis von ")
                        + Number(Heartforge.Gameplay.Coop.CoopRules.BuddyRadius) + LocalizationService.Resolve(" m", " m ist");
                case CardEffectTarget.TeamQuickHands:
                    return LocalizationService.Resolve("whoever fell is untouchable for the first ", "wer gefallen ist, ist in den ersten ") + Number(value)
                        + LocalizationService.Resolve(" s of the next wave", " s der nächsten Welle unverwundbar");
                case CardEffectTarget.TeamSpotter:
                    return LocalizationService.Resolve("enemies you hit take ", "von dir getroffene Gegner nehmen ") + "+" + percent + LocalizationService.Resolve("% from your teammates for ", " % von deinen Mitspielern für ")
                        + Number(Heartforge.Gameplay.Coop.CoopRules.SpotterWindow) + " s";
                case CardEffectTarget.TeamSupplyDrop:
                    return LocalizationService.Resolve("at every wave start each teammate gets a shield of ", "zu jedem Wellenstart bekommt jeder Mitspieler einen Schild von ") + percent
                        + LocalizationService.Resolve("% of their health for 10 s", " % seines Lebens für 10 s");
                case CardEffectTarget.TeamRelayAmmo:
                    return LocalizationService.Resolve("starting a reload refills ", "ein Nachladen füllt ") + percent + LocalizationService.Resolve("% of the magazines of teammates within 6 m", " % der Magazine von Mitspielern im Umkreis von 6 m");
                case CardEffectTarget.TeamCheer:
                    return LocalizationService.Resolve("when an elite dies you heal ", "stirbt ein Elitegegner, heilst du ") + percent + "%";
                case CardEffectTarget.TeamTether:
                    return LocalizationService.Resolve("a beam to your nearest teammate deals ", "ein Strahl zu deinem nächsten Mitspieler macht ") + Number(value)
                        + LocalizationService.Resolve(" damage per second and Burn", " Schaden pro Sekunde und Brand");
                case CardEffectTarget.TeamSwapStep:
                    return LocalizationService.Resolve("Interact in a fight swaps places with a teammate within 8 m (8 s cooldown)", "Interagieren im Kampf tauscht den Platz mit einem Mitspieler im Umkreis von 8 m (8 s Abklingzeit)");
                case CardEffectTarget.TeamBountySplit:
                    return LocalizationService.Resolve("elites drop ", "Elitegegner lassen ") + "+" + percent + LocalizationService.Resolve("% of their Scrap per teammate", " % ihres Schrotts pro Mitspieler fallen");
                case CardEffectTarget.TeamOverwatch:
                    return "+" + percent + LocalizationService.Resolve("% fire rate while a teammate is down", " % Feuerrate, solange ein Mitspieler am Boden ist");
                case CardEffectTarget.TeamPactOfSignatures:
                    return "+" + percent + LocalizationService.Resolve("% signature strength per teammate in the run", " % Signaturstärke pro Mitspieler im Run");
                case CardEffectTarget.TeamGuardianAngel:
                    return LocalizationService.Resolve("once per stage you take ", "einmal pro Stufe nimmst du ") + percent
                        + LocalizationService.Resolve("% of a lethal hit on a teammate within 6 m instead", " % eines tödlichen Treffers auf einen Mitspieler im Umkreis von 6 m");
                case CardEffectTarget.TeamCrossfire:
                    return "+" + percent + LocalizationService.Resolve("% when two players hit the same enemy within 1 s", " %, wenn zwei Spieler denselben Gegner binnen 1 s treffen");
                case CardEffectTarget.TeamPackTactics:
                    return "+" + Number(value) + LocalizationService.Resolve(" pierce per living teammate", " Durchschlag pro lebendem Mitspieler");
                case CardEffectTarget.TeamPhoenixLink:
                    return LocalizationService.Resolve("going down heals your nearest teammate ", "fällst du, heilt dein nächster Mitspieler ") + percent
                        + LocalizationService.Resolve("%; you stand up with 50 %", " %; du stehst mit 50 % auf");
                case CardEffectTarget.TeamRallyBanner:
                    return LocalizationService.Resolve("every wave you plant a banner: ", "jede Welle pflanzt du ein Banner: ") + "+" + percent
                        + LocalizationService.Resolve("% damage and speed within 5 m for 10 s", " % Schaden und Tempo im Umkreis von 5 m für 10 s");
                case CardEffectTarget.TeamCorePact:
                    return LocalizationService.Resolve("the Core takes ", "der Kern nimmt ") + percent + LocalizationService.Resolve("% less damage while every player is within 8 m of it", " % weniger Schaden, solange jeder Spieler im Umkreis von 8 m ist");
                case CardEffectTarget.TeamEchoFire:
                    return percent + LocalizationService.Resolve("% of your teammates' volleys are copied from you", " % der Salven deiner Mitspieler feuern auch von dir");
                case CardEffectTarget.TeamScrapBond:
                    return "+" + percent + LocalizationService.Resolve("% Scrap per teammate on every pickup", " % Schrott pro Mitspieler bei jeder Beute");
                case CardEffectTarget.TeamOneHeart:
                    return LocalizationService.Resolve("the team shares one health pool; nobody goes down until it is empty", "das Team teilt einen Lebenspool; keiner fällt, bis er leer ist");
                case CardEffectTarget.TeamLockstep:
                    return "+" + percent + LocalizationService.Resolve("% team damage while everyone moves the same way", " % Teamschaden, solange alle in dieselbe Richtung laufen");
                case CardEffectTarget.TeamLastLight:
                    return LocalizationService.Resolve("last one standing: enemies slow to 70 % for 6 s once per wave; the team stands up with full health", "als Letzter stehend: Gegner einmal pro Welle 6 s auf 70 % verlangsamt; das Team steht mit vollem Leben auf");
                case CardEffectTarget.TeamConvergence:
                    return LocalizationService.Resolve("every 20 s your next volley also fires from every teammate", "alle 20 s feuert deine nächste Salve auch von jedem Mitspieler");
                default:
                    return null;
            }
        }

        // The release 0.3.0 card targets (Slice 17, 55-63); also read by the frozen test copy. Null for
        // any other target. The sentences are added with their cards (P5-P7).
        public static string ReleaseSentence(CardEffectTarget target, float value)
        {
            switch (target)
            {
                // P5, the status cards.
                case CardEffectTarget.FrozenCritDamageBonus:
                    return LocalizationService.Resolve("frozen enemies take ", "eingefrorene Gegner nehmen ") + Signed(value * 100f)
                        + LocalizationService.Resolve("% crit damage", " % Kritschaden");
                case CardEffectTarget.ThermalShockBonus:
                    return LocalizationService.Resolve("a Burn hit on a frozen enemy deals ", "ein Brandtreffer auf einen eingefrorenen Gegner macht ") + Signed(value * 100f)
                        + LocalizationService.Resolve("% and ends the Freeze", " % und beendet das Einfrieren");
                case CardEffectTarget.PlagueConductor:
                    return LocalizationService.Resolve("shock arcs poison every enemy they jump to", "Schockbögen vergiften jeden Gegner, auf den sie überspringen");
                case CardEffectTarget.HaemorrhageTickRate:
                    return LocalizationService.Resolve("Bleed runs ", "Blutung läuft auf brennenden Gegnern ") + Number(value)
                        + LocalizationService.Resolve("x as fast on burning enemies", "x so schnell");
                case CardEffectTarget.CascadeRadius:
                    return LocalizationService.Resolve("an enemy dying with ", "ein Gegner, der mit ") + Combat.RunCombatEffects.CascadeMinStatuses
                        + LocalizationService.Resolve("+ statuses spreads them within ", "+ Status stirbt, verteilt sie im Umkreis von ") + Number(value) + " m";

                // P6, the economy cards.
                case CardEffectTarget.WarChestPerHundred:
                    return LocalizationService.Resolve("at wave start: ", "zum Wellenstart: ") + Signed(value * 100f)
                        + LocalizationService.Resolve("% weapon damage per 100 Scrap held, up to +", " % Waffenschaden je 100 Schrott im Besitz, höchstens +")
                        + Number(EconomyCardRules.WarChestCap * 100f) + LocalizationService.Resolve("%", " %");
                case CardEffectTarget.EliteScrapCache:
                    return LocalizationService.Resolve("every elite that dies pays ", "jeder besiegte Elitegegner bringt ") + Signed(value)
                        + LocalizationService.Resolve(" Scrap", " Schrott");
                case CardEffectTarget.TowerSpendRefund:
                    return Number(value * 100f) + LocalizationService.Resolve("% of your tower spending comes back at wave end", " % deiner Turmausgaben kommen zum Wellenende zurück");

                // P7, Market Insider.
                case CardEffectTarget.ShopExtraOffers:
                    return LocalizationService.Resolve("the shop shows ", "der Shop zeigt ") + Signed(value)
                        + LocalizationService.Resolve(" offer", " Angebot");
                default:
                    return null;
            }
        }

        private static CardStat ReleaseStat(CardEffectTarget target)
        {
            switch (target)
            {
                case CardEffectTarget.FrozenCritDamageBonus:
                    return CardStat.CritDamage;
                case CardEffectTarget.ThermalShockBonus:
                    return CardStat.Burn;
                case CardEffectTarget.PlagueConductor:
                    return CardStat.Poison;
                case CardEffectTarget.WarChestPerHundred:
                case CardEffectTarget.EliteScrapCache:
                case CardEffectTarget.TowerSpendRefund:
                    return CardStat.Scrap;
                case CardEffectTarget.ShopExtraOffers:
                    return CardStat.ShopCost;
                default:
                    return CardStat.Status;
            }
        }

        private static CardStat TeamStat(CardEffectTarget target)
        {
            switch (target)
            {
                case CardEffectTarget.TeamScrapTithe:
                    return CardStat.Scrap;
                case CardEffectTarget.TeamCoreBond:
                    return CardStat.Core;
                case CardEffectTarget.TeamSharedPlating:
                    return CardStat.Shield;
                case CardEffectTarget.TeamReviveSpeed:
                case CardEffectTarget.TeamSecondWind:
                    return CardStat.Health;
                case CardEffectTarget.TeamRally:
                case CardEffectTarget.TeamOverwatch:
                    return CardStat.FireRate;
                case CardEffectTarget.TeamScrapBond:
                case CardEffectTarget.TeamBountySplit:
                    return CardStat.Scrap;
                case CardEffectTarget.TeamCorePact:
                    return CardStat.Core;
                case CardEffectTarget.TeamSupplyDrop:
                case CardEffectTarget.TeamGuardianAngel:
                case CardEffectTarget.TeamOneHeart:
                    return CardStat.Shield;
                case CardEffectTarget.TeamQuickHands:
                case CardEffectTarget.TeamCheer:
                case CardEffectTarget.TeamPhoenixLink:
                    return CardStat.Health;
                case CardEffectTarget.TeamPackTactics:
                    return CardStat.Pierce;
                case CardEffectTarget.TeamSwapStep:
                case CardEffectTarget.TeamLockstep:
                case CardEffectTarget.TeamRallyBanner:
                    return CardStat.Speed;
                case CardEffectTarget.TeamTether:
                    return CardStat.Burn;
                case CardEffectTarget.TeamPactOfSignatures:
                    return CardStat.Signature;
                default:
                    return CardStat.Damage;
            }
        }

        private static CardEffectLine DescribeWeaponModifier(WeaponModifierData modifier)
        {
            return DescribeCardWeaponLine(modifier.Target, modifier.Value, modifier.RequiredWeaponId);
        }

        // A card's (WeaponModifierData's) line: its held-fire ramp is capped (Heat Sink, Slice 17 P8),
        // a set bonus's is not, so only this path names the cap.
        private static CardEffectLine DescribeCardWeaponLine(WeaponModifierTarget target, float value, string requiredWeaponId)
        {
            var line = DescribeWeaponTargetLine(target, value, requiredWeaponId);

            if (target != WeaponModifierTarget.HeldDamageRamp || line.Sentence.Length == 0)
            {
                return line;
            }

            var cap = LocalizationService.Resolve(" (up to ", " (bis ") + Number(WeaponModifierState.CardRampCapSeconds) + " s)";
            return new CardEffectLine(line.Stat, line.Value, line.Label + cap, line.Polarity, line.Sentence + cap, line.Key, line.Amount);
        }

        public static string DescribeWeaponTarget(WeaponModifierTarget target, float value)
        {
            return DescribeWeaponTargetLine(target, value, string.Empty).Sentence;
        }

        private static CardEffectLine DescribeWeaponTargetLine(WeaponModifierTarget target, float value, string requiredWeaponId)
        {
            var line = DescribeWeaponTargetCore(target, value, CardEffectKey.ForWeaponModifier(target, requiredWeaponId));

            if (line.Sentence.Length == 0 || string.IsNullOrWhiteSpace(requiredWeaponId))
            {
                return line;
            }

            var only = " (" + requiredWeaponId.Replace("weapon_", string.Empty) + LocalizationService.Resolve(" only)", " nur)");
            return new CardEffectLine(line.Stat, line.Value, line.Label + only, line.Polarity, line.Sentence + only, line.Key, line.Amount);
        }

        private static CardEffectLine DescribeWeaponTargetCore(WeaponModifierTarget target, float value, CardEffectKey key)
        {
            switch (target)
            {
                case WeaponModifierTarget.DamageMultiplier:
                    return PercentLine(CardStat.Damage, value, LocalizationService.Resolve("weapon damage", "Waffenschaden"), false, key);
                case WeaponModifierTarget.FireIntervalMultiplier:
                    return PercentLine(CardStat.FireRate, value, LocalizationService.Resolve("fire interval", "Feuerintervall"), true, key);
                case WeaponModifierTarget.ProjectileSpeedMultiplier:
                    return PercentLine(CardStat.Projectiles, value, LocalizationService.Resolve("projectile speed", "Projektiltempo"), false, key);
                case WeaponModifierTarget.CriticalChance:
                    return new CardEffectLine(CardStat.CritChance, Signed(value * 100f) + "%", LocalizationService.Resolve("crit chance", "Kritchance"), SignPolarity(value, false),
                        Signed(value * 100f) + LocalizationService.Resolve("% crit chance", " % Kritchance"), key, value);
                case WeaponModifierTarget.CriticalDamageMultiplier:
                    return PercentLine(CardStat.CritDamage, value, LocalizationService.Resolve("crit damage", "Kritschaden"), false, key);
                case WeaponModifierTarget.AdditionalProjectiles:
                    return SignedLine(CardStat.Projectiles, value, LocalizationService.Resolve("projectiles", "Projektile"), key);
                case WeaponModifierTarget.StatusEffectChance:
                    return new CardEffectLine(CardStat.Status, Signed(value * 100f) + "%", LocalizationService.Resolve("status chance", "Statuschance"), SignPolarity(value, false),
                        Signed(value * 100f) + LocalizationService.Resolve("% status chance", " % Statuschance"), key, value);
                case WeaponModifierTarget.AdditionalPierce:
                    return SignedLine(CardStat.Pierce, value, LocalizationService.Resolve("pierce", "Durchschlag"), key);
                case WeaponModifierTarget.CriticalEveryNthShot:
                    var nth = Mathf.RoundToInt(value);
                    return new CardEffectLine(CardStat.CritChance, nth + LocalizationService.Resolve("th", "."), LocalizationService.Resolve("shot always crits", "Schuss immer kritisch"), CardEffectPolarity.Gain,
                        LocalizationService.Resolve("every ", "jeder ") + nth + LocalizationService.Resolve("th shot crits", ". Schuss kritisch"), key, value);
                case WeaponModifierTarget.FullRing:
                    // Slice 17 P8: 2 or more means "every Nth volley" (Ring Discharge).
                    return value >= 2f
                        ? TextLine(CardStat.Projectiles, LocalizationService.Resolve("every ", "jede ") + Mathf.RoundToInt(value)
                            + LocalizationService.Resolve("th volley fires a full ring", ". Salve feuert einen vollen Ring"), key, value)
                        : TextLine(CardStat.Projectiles, LocalizationService.Resolve("fires a full ring", "feuert einen vollen Ring"), key, value);
                case WeaponModifierTarget.ExplodeOnExpire:
                    return TextLine(CardStat.Damage, LocalizationService.Resolve("misses explode", "Fehlschüsse explodieren"), key, value);
                case WeaponModifierTarget.ExplodeOnImpact:
                    return TextLine(CardStat.Damage, LocalizationService.Resolve("hits burst for splash", "Treffer zerplatzen mit Flächenschaden"), key, value);
                case WeaponModifierTarget.SlowOnHit:
                    return TextLine(CardStat.Freeze, LocalizationService.Resolve("slows on hit (frozen enemies are crit twice as often)", "verlangsamt bei Treffer (eingefrorene Gegner werden doppelt so oft kritisch getroffen)"), key, value);
                case WeaponModifierTarget.HeldDamageRamp:
                    return new CardEffectLine(CardStat.Damage, Signed(value * 100f) + "%", LocalizationService.Resolve("damage per second held", "Schaden pro Sekunde Dauerfeuer"), SignPolarity(value, false),
                        Signed(value * 100f) + LocalizationService.Resolve("% damage per second held", " % Schaden pro Sekunde Dauerfeuer"), key, value);
                case WeaponModifierTarget.SpreadAngleMultiplier:
                    // Wider spread is neither better nor worse - it trades focus for coverage - so
                    // the face says which way it goes instead of a coloured percentage.
                    return new CardEffectLine(CardStat.Projectiles,
                        value >= 1f ? LocalizationService.Resolve("wider", "breiter") : LocalizationService.Resolve("narrower", "enger"),
                        LocalizationService.Resolve("spread", "Streuung"), CardEffectPolarity.Neutral,
                        Percent(value) + LocalizationService.Resolve(" spread", " Streuung"), key, value);
                case WeaponModifierTarget.MagazineBonus:
                    return SignedLine(CardStat.Reload, value, LocalizationService.Resolve("magazine", "Magazin"), key);
                case WeaponModifierTarget.ReloadTimeMultiplier:
                    return PercentLine(CardStat.Reload, value, LocalizationService.Resolve("reload time", "Nachladezeit"), true, key);
                case WeaponModifierTarget.PoisonChance:
                    return new CardEffectLine(CardStat.Poison, Signed(value * 100f) + "%", LocalizationService.Resolve("poison chance", "Giftchance"), SignPolarity(value, false),
                        Signed(value * 100f) + LocalizationService.Resolve("% poison chance (poisoned enemies cannot heal)", " % Giftchance (vergiftete Gegner heilen nicht)"), key, value);
                case WeaponModifierTarget.ShockChance:
                    return new CardEffectLine(CardStat.Shock, Signed(value * 100f) + "%", LocalizationService.Resolve("chance to arc", "Chance überzuspringen"), SignPolarity(value, false),
                        Signed(value * 100f) + LocalizationService.Resolve("% chance to arc to ", " % Chance, auf ")
                        + Combat.RunCombatEffects.ShockTargets + LocalizationService.Resolve(" enemies", " Gegner überzuspringen"), key, value);
                case WeaponModifierTarget.BleedChance:
                    return new CardEffectLine(CardStat.Status, Signed(value * 100f) + "%", LocalizationService.Resolve("bleed chance", "Blutungschance"), SignPolarity(value, false),
                        Signed(value * 100f) + LocalizationService.Resolve("% bleed chance (its closing hit takes 2 % of max health)", " % Blutungschance (ihr Schlusstreffer nimmt 2 % des max. Lebens)"), key, value);
                case WeaponModifierTarget.FreezeChance:
                    return new CardEffectLine(CardStat.Freeze, Signed(value * 100f) + "%", LocalizationService.Resolve("freeze chance", "Einfrierchance"), SignPolarity(value, false),
                        Signed(value * 100f) + LocalizationService.Resolve("% freeze chance", " % Einfrierchance"), key, value);
                case WeaponModifierTarget.VulnerableOnHit:
                    // Every copy adds the same bonus (CombatHitEffects: per copy x copies), so a
                    // total of two copies reads +30%, not the per-copy constant again.
                    var bonus = Number(Combat.RunCombatEffects.VulnerableBonusPerCopy * 100f);
                    var total = Number(Combat.RunCombatEffects.VulnerableBonusPerCopy * 100f * Mathf.Max(0f, value));
                    return new CardEffectLine(CardStat.CritDamage, "+" + total + "%", LocalizationService.Resolve("damage to marked", "Schaden an Markierten"), CardEffectPolarity.Gain,
                        LocalizationService.Resolve("hits mark: +", "Treffer markieren: +") + bonus
                        + LocalizationService.Resolve("% damage taken for ", " % erlittener Schaden für ") + Number(Combat.RunCombatEffects.VulnerableSeconds) + " s", key, value);
                default:
                    return default;
            }
        }

        private static CardEffectLine PercentLine(CardStat stat, float multiplier, string label, bool lowerIsBetter, CardEffectKey key)
        {
            var value = Percent(multiplier);
            return new CardEffectLine(stat, value, label, MultiplierPolarity(multiplier, lowerIsBetter), value + " " + label, key, multiplier);
        }

        private static CardEffectLine SignedLine(CardStat stat, float amount, string label, CardEffectKey key)
        {
            var value = Signed(amount);
            return new CardEffectLine(stat, value, label, SignPolarity(amount, false), value + " " + label, key, amount);
        }

        private static CardEffectLine TextLine(CardStat stat, string sentence, CardEffectKey key, float amount)
        {
            return new CardEffectLine(stat, string.Empty, sentence, CardEffectPolarity.Gain, sentence, key, amount);
        }

        private static string CardTargetLabel(CardEffectTarget target)
        {
            switch (target)
            {
                case CardEffectTarget.WeaponDamageMultiplier:
                    return LocalizationService.Resolve("weapon damage", "Waffenschaden");
                case CardEffectTarget.WeaponFireIntervalMultiplier:
                    return LocalizationService.Resolve("fire interval", "Feuerintervall");
                case CardEffectTarget.ResourceGainMultiplier:
                    return LocalizationService.Resolve("Scrap gained", "erhaltener Schrott");
                case CardEffectTarget.TowerDamageMultiplier:
                    return LocalizationService.Resolve("tower damage", "Turmschaden");
                case CardEffectTarget.IncomingDamageTakenMultiplier:
                    return LocalizationService.Resolve("damage taken", "erlittener Schaden");
                case CardEffectTarget.ProjectileSpeedMultiplier:
                    return LocalizationService.Resolve("projectile speed", "Projektiltempo");
                case CardEffectTarget.PlayerMovementSpeedMultiplier:
                    return LocalizationService.Resolve("move speed", "Bewegungstempo");
                case CardEffectTarget.PurchaseCostMultiplier:
                    return LocalizationService.Resolve("prices", "Preise");
                default:
                    return target.ToString();
            }
        }

        private static CardStat CardTargetStat(CardEffectTarget target)
        {
            switch (target)
            {
                case CardEffectTarget.WeaponFireIntervalMultiplier:
                    return CardStat.FireRate;
                case CardEffectTarget.ResourceGainMultiplier:
                    return CardStat.Scrap;
                case CardEffectTarget.TowerDamageMultiplier:
                    return CardStat.TowerDamage;
                case CardEffectTarget.IncomingDamageTakenMultiplier:
                    return CardStat.Health;
                case CardEffectTarget.ProjectileSpeedMultiplier:
                    return CardStat.Projectiles;
                case CardEffectTarget.PlayerMovementSpeedMultiplier:
                    return CardStat.Speed;
                case CardEffectTarget.PurchaseCostMultiplier:
                    return CardStat.ShopCost;
                default:
                    return CardStat.Damage;
            }
        }

        // For these a smaller number is the better one, so x0.93 is a gain and x1.1 a cost.
        private static bool LowerIsBetter(CardEffectTarget target)
        {
            return target == CardEffectTarget.WeaponFireIntervalMultiplier
                || target == CardEffectTarget.IncomingDamageTakenMultiplier
                || target == CardEffectTarget.PurchaseCostMultiplier
                || target == CardEffectTarget.CoreDamageTakenMultiplier;
        }

        private static CardEffectPolarity MultiplierPolarity(float multiplier, bool lowerIsBetter)
        {
            return SignPolarity(multiplier - 1f, lowerIsBetter);
        }

        private static CardEffectPolarity SignPolarity(float change, bool lowerIsBetter)
        {
            if (Mathf.Abs(change) < 0.0001f)
            {
                return CardEffectPolarity.Neutral;
            }

            return (change > 0f) != lowerIsBetter ? CardEffectPolarity.Gain : CardEffectPolarity.Cost;
        }

        // x1.15 -> "+15%", x0.85 -> "-15%". Whether lower is better (interval, damage taken, prices)
        // is left to the label; the sign is the literal change to the number.
        public static string Percent(float multiplier)
        {
            return Signed((multiplier - 1f) * 100f) + "%";
        }

        public static string Signed(float value)
        {
            var rounded = Mathf.Round(value * 10f) / 10f;
            return (rounded >= 0f ? "+" : "-") + Mathf.Abs(rounded).ToString("0.#", CultureInfo.InvariantCulture);
        }

        public static string Number(float value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private static void AddIfDescribed(List<CardEffectLine> lines, CardEffectLine line)
        {
            if (line.Sentence.Length > 0)
            {
                lines.Add(line);
            }
        }

        private static string Join(List<CardEffectLine> lines)
        {
            var builder = new StringBuilder(96);

            for (var index = 0; index < lines.Count; index++)
            {
                if (builder.Length > 0)
                {
                    builder.Append(Separator);
                }

                builder.Append(lines[index].Sentence);
            }

            return builder.ToString();
        }
    }
}
