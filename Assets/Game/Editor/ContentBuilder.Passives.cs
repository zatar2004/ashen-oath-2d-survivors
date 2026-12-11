using AshenOath.Data;

namespace AshenOath.EditorTools
{
    /// <summary>
    /// The eight global passives. PassiveDefinition.value is the TOTAL bonus at each level; the
    /// reference compounded its per-pick multipliers, so the totals below are the reference's
    /// cumulative products (Docs/Reference/abilities.md 5.1) minus one. PlayerStats rebuilds every
    /// stat from all sources, so the bonus reaches current and future weapons exactly once.
    /// </summary>
    public static partial class ContentBuilder
    {
        static partial void BuildPassives()
        {
            // Damage+ [0.1, 0.1, 0.1, 0.1, 0.15] -> x1.1, 1.21, 1.331, 1.4641, 1.683715
            BuildPassiveAsset("whetstone", StatType.Damage, ModifierMode.Percent, Rarity.Common,
                              0.1f, 0.21f, 0.331f, 0.4641f, 0.683715f);
            // Cooldown+ [-0.15, -0.15, -0.15, -0.1, -0.15] -> x0.85, 0.7225, 0.614125, 0.5527125, 0.469806
            // stored as reductions (PlayerStats applies 1 - value; global floor x0.35)
            BuildPassiveAsset("enchanted_hourglass", StatType.Cooldown, ModifierMode.Percent, Rarity.Common,
                              0.15f, 0.2775f, 0.385875f, 0.4472875f, 0.5301944f);
            // AOE+ [0.15 x5] -> x1.15, 1.3225, 1.520875, 1.749006, 2.011357
            BuildPassiveAsset("ritual_lens", StatType.Area, ModifierMode.Percent, Rarity.Common,
                              0.15f, 0.3225f, 0.520875f, 0.7490063f, 1.0113572f);
            // Armor+ +1 per pick
            BuildPassiveAsset("steel_plating", StatType.Armor, ModifierMode.Additive, Rarity.Common,
                              1f, 2f, 3f, 4f, 5f);
            // Speed+ [0.1 x5] compounding on the reference movespeed field: x1.1 .. x1.61051.
            // (The reference's drag model squared it for top speed; our speed is direct, so the
            // field multiplier is used - squaring would reach x2.59 and break the pacing.)
            BuildPassiveAsset("wayfarer_boots", StatType.MoveSpeed, ModifierMode.Percent, Rarity.Common,
                              0.1f, 0.21f, 0.331f, 0.4641f, 0.61051f);
            // Knockback+ [0.1, 0.1, 0.1, 0.1, 0.15]
            BuildPassiveAsset("giants_gauntlets", StatType.Knockback, ModifierMode.Percent, Rarity.Common,
                              0.1f, 0.21f, 0.331f, 0.4641f, 0.683715f);
            // Projectiles+ +1 per pick
            BuildPassiveAsset("endless_quiver", StatType.ProjectileCount, ModifierMode.Additive, Rarity.Common,
                              1f, 2f, 3f, 4f, 5f);
            // Projectile Speed+ [0.1, 0.1, 0.1, 0.1, 0.15], rarity 25 in the reference
            BuildPassiveAsset("falcon_fletching", StatType.ProjectileSpeed, ModifierMode.Percent, Rarity.Uncommon,
                              0.1f, 0.21f, 0.331f, 0.4641f, 0.683715f);
        }

        static void BuildPassiveAsset(string id, StatType stat, ModifierMode mode, Rarity rarity, params float[] totals)
        {
            var d = GetOrCreate<PassiveDefinition>(AbilitiesRoot + "/" + id + ".asset");
            d.id = id;
            d.nameKey = $"ability.{id}.name";
            d.descriptionKey = $"ability.{id}.desc";
            d.icon = Sprite($"icon_ability_{id}", required: false);
            d.kind = AbilityKind.Passive;
            d.rarity = rarity;
            d.weightOverride = 0f;
            d.maxLevel = totals.Length;
            d.inStagePool = true;
            d.stat = stat;
            d.mode = mode;
            d.value = new LeveledFloat(totals);
            Save(d);
        }
    }
}
