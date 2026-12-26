namespace Heartforge.Gameplay.Cards
{
    // What a line is about, for its icon. The first sixteen are the cells of the card stat icon
    // sheet (Asset 118) in sheet order; the rest borrow a tag icon (CardStatIconAtlas).
    public enum CardStat
    {
        Damage,
        FireRate,
        CritChance,
        CritDamage,
        Projectiles,
        Pierce,
        Reload,
        TowerDamage,
        TowerFireRate,
        Scrap,
        ShopCost,
        Core,
        Health,
        Shield,
        Speed,
        Drone,
        Status,
        Poison,
        Shock,
        Burn,
        Freeze,
        Signature
    }

    public enum CardEffectPolarity
    {
        Neutral,
        Gain,
        Cost
    }

    // One effect of a card, in two forms: the sentence the footer and Records have always shown
    // ("+15% weapon damage"), and a short value/label pair for the card face ("+15%" over "weapon
    // damage"). Both come from the same effect data in CardEffectDescriber, so the card can never
    // say something different from the footer (REWARD_SHOP_READABILITY_2026-10-19, build step 1).
    public readonly struct CardEffectLine
    {
        public CardEffectLine(CardStat stat, string value, string label, CardEffectPolarity polarity, string sentence, CardEffectKey key, float amount)
        {
            Stat = stat;
            Value = value ?? string.Empty;
            Label = label ?? string.Empty;
            Polarity = polarity;
            Sentence = sentence ?? string.Empty;
            Key = key;
            Amount = amount;
        }

        public CardStat Stat { get; }

        // Empty for effects with no number ("fires a full ring"); the label then carries it alone.
        public string Value { get; }

        public string Label { get; }

        public CardEffectPolarity Polarity { get; }

        public string Sentence { get; }

        // Which modifier this line changes, so the build preview can total it (CardBuildPreview).
        public CardEffectKey Key { get; }

        // The raw effect value (a multiplier, or an amount to add), for the same purpose.
        public float Amount { get; }

        public bool HasValue => Value.Length > 0;
    }

    // How copies of one modifier add up - the same rule CardModifierSnapshot and the weapon
    // modifier state apply, so a preview total is the total combat will use.
    public enum CardEffectCombine
    {
        Multiply,
        Add,
        Max,

        // "Every Nth shot crits": the smallest N wins and 0 means off (WeaponModifierState).
        Min,

        // Playtest 2026-11-17 (Q12): "+X % damage" - every copy adds its bonus to one pool
        // (x1.15 and x1.4 make x1.55, not x1.61), the pool every other damage bonus shares.
        Pool
    }

    // The modifier a line changes: either a card effect target or a weapon modifier target. A
    // weapon card's own stats (damage, interval) have no key; they are not modifiers.
    public readonly struct CardEffectKey
    {
        private CardEffectKey(int kind, int target, string requiredWeaponId, CardEffectCombine combine, float identity)
        {
            Kind = kind;
            Target = target;
            RequiredWeaponId = requiredWeaponId ?? string.Empty;
            Combine = combine;
            Identity = identity;
        }

        public const int NoneKind = 0;
        public const int CardEffectKind = 1;
        public const int WeaponModifierKind = 2;

        public int Kind { get; }

        public int Target { get; }

        public string RequiredWeaponId { get; }

        public CardEffectCombine Combine { get; }

        public bool IsNone => Kind == NoneKind;

        public static CardEffectKey None => default;

        public static CardEffectKey ForCardEffect(CardEffectTarget target, CardEffectOperation operation)
        {
            // PoisonSpreadRadius is a reach, not a sum (CardModifierSnapshot.Apply).
            var combine = target == CardEffectTarget.PoisonSpreadRadius
                ? CardEffectCombine.Max
                : operation == CardEffectOperation.Add ? CardEffectCombine.Add
                : IsDamagePool(target) ? CardEffectCombine.Pool : CardEffectCombine.Multiply;
            return new CardEffectKey(CardEffectKind, (int)target, string.Empty, combine, IsMultiplierTarget(target) ? 1f : 0f);
        }

        // The "+X %" targets that add up instead of multiplying: damage (Q12), Scrap gained (PLAYTEST_2026-12-17 D2b).
        public static bool IsDamagePool(CardEffectTarget target)
        {
            return target == CardEffectTarget.WeaponDamageMultiplier || target == CardEffectTarget.TowerDamageMultiplier
                || target == CardEffectTarget.ResourceGainMultiplier;
        }

        // The targets CardModifierSnapshot starts at x1. Their totals read as a percentage change
        // whichever operation a single card uses on them.
        public static bool IsMultiplierTarget(CardEffectTarget target)
        {
            return target <= CardEffectTarget.PurchaseCostMultiplier || target == CardEffectTarget.CoreDamageTakenMultiplier;
        }

        public static CardEffectKey ForWeaponModifier(Weapons.WeaponModifierTarget target, string requiredWeaponId)
        {
            // Every-Nth targets: the smallest N wins (a FullRing of 1, every volley, beats 6).
            var combine = target == Weapons.WeaponModifierTarget.CriticalEveryNthShot || target == Weapons.WeaponModifierTarget.FullRing
                ? CardEffectCombine.Min
                : target == Weapons.WeaponModifierTarget.DamageMultiplier ? CardEffectCombine.Pool
                : Weapons.WeaponModifierTargetExtensions.IsMultiplicative(target) ? CardEffectCombine.Multiply : CardEffectCombine.Add;
            var identity = combine == CardEffectCombine.Multiply || combine == CardEffectCombine.Pool ? 1f : 0f;
            return new CardEffectKey(WeaponModifierKind, (int)target, requiredWeaponId, combine, identity);
        }

        public bool Matches(CardEffectKey other)
        {
            return Kind == other.Kind && Target == other.Target && RequiredWeaponId == other.RequiredWeaponId;
        }

        // The value with no copy owned: x1 for a multiplier, 0 for an amount (and for "off").
        public float Identity { get; }

        public float Apply(float current, float amount)
        {
            switch (Combine)
            {
                case CardEffectCombine.Add:
                    return current + amount;
                case CardEffectCombine.Max:
                    return amount > current ? amount : current;
                case CardEffectCombine.Min:
                    // R2.7: each further Ring Discharge rings one volley sooner, as WeaponModifierState counts it.
                    if (current >= 2f && amount >= 2f && Kind == WeaponModifierKind && Target == (int)Weapons.WeaponModifierTarget.FullRing)
                    {
                        return System.Math.Max(Weapons.WeaponModifierState.MinFullRingEveryNth, System.Math.Min(current, amount) - 1f);
                    }

                    return current <= 0f ? amount : amount < current ? amount : current;
                case CardEffectCombine.Pool:
                    return current + amount - 1f;
                default:
                    return current * amount;
            }
        }
    }
}
