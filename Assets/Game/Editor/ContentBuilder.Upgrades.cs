using AshenOath.Data;

namespace AshenOath.EditorTools
{
    public static partial class ContentBuilder
    {
        const string PermanentUpgradesFolder = DataRoot + "/Upgrades";

        /// <summary>
        /// Permanent upgrades bought with coins in the main menu. Ranks are explicit: rank N costs
        /// prices[N-1] and grants totals[N-1] in total (PermanentUpgradeDefinition.ValueAtRank), and
        /// RunController reads them once when a run starts. Percent values are fractions (0.05 = +5%).
        /// Names/descriptions: Localization/en.menu.json (upgrade.&lt;id&gt;.name / .desc).
        /// </summary>
        static partial void BuildPermanentUpgrades()
        {
            BuildPermanentUpgradeAsset("max_health", StatType.MaxHealth, ModifierMode.Additive,
                         new[] { 100, 200, 350, 550, 800 },
                         new[] { 10f, 20f, 30f, 40f, 50f });
            BuildPermanentUpgradeAsset("damage", StatType.Damage, ModifierMode.Percent,
                         new[] { 150, 300, 500, 750, 1100 },
                         new[] { 0.05f, 0.10f, 0.15f, 0.20f, 0.25f });
            BuildPermanentUpgradeAsset("armor", StatType.Armor, ModifierMode.Additive,
                         new[] { 250, 550, 900 },
                         new[] { 1f, 2f, 3f });
            BuildPermanentUpgradeAsset("move_speed", StatType.MoveSpeed, ModifierMode.Percent,
                         new[] { 100, 200, 350, 550, 800 },
                         new[] { 0.03f, 0.06f, 0.09f, 0.12f, 0.15f });
            BuildPermanentUpgradeAsset("pickup_range", StatType.PickupRange, ModifierMode.Additive,
                         new[] { 80, 160, 280, 440, 640 },
                         new[] { 0.3f, 0.6f, 0.9f, 1.2f, 1.5f });
            BuildPermanentUpgradeAsset("luck", StatType.Luck, ModifierMode.Additive,
                         new[] { 200, 400, 650, 950, 1300 },
                         new[] { 0.1f, 0.2f, 0.3f, 0.4f, 0.5f });
        }

        static void BuildPermanentUpgradeAsset(string id, StatType stat, ModifierMode mode, int[] prices, float[] totals)
        {
            if (prices.Length != totals.Length)
            {
                Warn($"Upgrade {id}: {prices.Length} prices but {totals.Length} values; skipped.");
                return;
            }
            var up = GetOrCreate<PermanentUpgradeDefinition>($"{PermanentUpgradesFolder}/{id}.asset");
            up.id = id;
            up.nameKey = $"upgrade.{id}.name";
            up.descriptionKey = $"upgrade.{id}.desc";
            up.icon = Sprite("icon_stat_" + id, required: false);
            up.stat = stat;
            up.mode = mode;
            up.ranks = new PermanentUpgradeDefinition.Rank[prices.Length];
            for (int i = 0; i < prices.Length; i++)
                up.ranks[i] = new PermanentUpgradeDefinition.Rank { price = prices[i], totalValue = totals[i] };
            Save(up);
        }
    }
}
