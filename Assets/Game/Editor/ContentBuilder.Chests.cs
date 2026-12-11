using AshenOath.Data;
using UnityEditor;

namespace AshenOath.EditorTools
{
    public static partial class ContentBuilder
    {
        const string ChestsFolder = DataRoot + "/Chests";

        /// <summary>
        /// Chests (Docs/Reference/loot_progression.md §2.5): the reference Default Chest gives one item
        /// (25% 50-coin bag, 12% red potion, 11% magnet, 52% health; its bomb entry was unreachable).
        /// Ours rolls three times so a chest pops out a small spread of coins, gems and, about three
        /// times in four, at least one consumable; the bomb is reachable. The ability chest (boss
        /// reward) falls back to the reference Boss Chest table; the fallback chest mirrors the
        /// reference Failsafe Chest (25% each).
        /// </summary>
        static partial void BuildChests()
        {
            var draught = LoadConsumableAsset("healing_draught");
            var elixir = LoadConsumableAsset("crimson_elixir");
            var charm = LoadConsumableAsset("lodestone_charm");
            var bomb = LoadConsumableAsset("alchemists_bomb");

            var treasure = GetOrCreate<ChestDefinition>(ChestsFolder + "/treasure_chest.asset");
            treasure.id = "treasure_chest";
            treasure.nameKey = "chest.treasure_chest.name";
            treasure.kind = ChestKind.Treasure;
            treasure.closedSprite = Sprite("chest_treasure_closed", required: false);
            treasure.openSprite = Sprite("chest_treasure_open", required: false);
            treasure.abilityChoices = 0;
            treasure.interactRadius = 0.9f;
            treasure.loot = new LootTable
            {
                rolls = 3,
                entries = new[]
                {
                    ChestLootCoin(5, 30f),
                    ChestLootCoin(30, 6f),
                    ChestLootCoin(50, 4f),
                    ChestLootGem(10, 22f),
                    ChestLootGem(50, 3f),
                    ChestLootItem(draught, 14f),
                    ChestLootItem(elixir, 8f),
                    ChestLootItem(charm, 6f),
                    ChestLootItem(bomb, 7f),
                },
            };
            Save(treasure);

            var ability = GetOrCreate<ChestDefinition>(ChestsFolder + "/ability_chest.asset");
            ability.id = "ability_chest";
            ability.nameKey = "chest.ability_chest.name";
            ability.kind = ChestKind.Ability;
            ability.closedSprite = Sprite("chest_ability_closed", required: false);
            ability.openSprite = Sprite("chest_ability_open", required: false);
            ability.abilityChoices = 3;
            ability.interactRadius = 1f;
            // Used only when every ability is maxed (reference Boss Chest: 50% coin bag, 50% health).
            ability.loot = new LootTable
            {
                rolls = 2,
                entries = new[]
                {
                    ChestLootCoin(50, 50f),
                    ChestLootItem(draught, 30f),
                    ChestLootGem(50, 20f),
                },
            };
            Save(ability);

            var fallback = GetOrCreate<ChestDefinition>(ChestsFolder + "/fallback_chest.asset");
            fallback.id = "fallback_chest";
            fallback.nameKey = "chest.fallback_chest.name";
            fallback.kind = ChestKind.Treasure;
            fallback.closedSprite = treasure.closedSprite;
            fallback.openSprite = treasure.openSprite;
            fallback.abilityChoices = 0;
            fallback.interactRadius = 0.9f;
            fallback.loot = new LootTable
            {
                rolls = 1,
                entries = new[]
                {
                    ChestLootCoin(50, 25f),
                    ChestLootItem(charm, 25f),
                    ChestLootItem(draught, 25f),
                    ChestLootItem(bomb, 25f),
                },
            };
            Save(fallback);
        }

        static ConsumableDefinition LoadConsumableAsset(string id)
        {
            var c = AssetDatabase.LoadAssetAtPath<ConsumableDefinition>($"{ConsumablesFolder}/{id}.asset");
            if (c == null) Warn($"Consumable '{id}' missing while building chests");
            return c;
        }

        static LootEntry ChestLootCoin(int value, float weight) =>
            new LootEntry { type = LootType.Coin, value = value, weight = weight };

        static LootEntry ChestLootGem(int value, float weight) =>
            new LootEntry { type = LootType.ExperienceGem, value = value, weight = weight };

        /// <summary>A consumable entry; becomes "nothing" when the consumable asset is missing.</summary>
        static LootEntry ChestLootItem(ConsumableDefinition item, float weight) =>
            item != null
                ? new LootEntry { type = LootType.Consumable, consumable = item, weight = weight }
                : new LootEntry { type = LootType.None, weight = weight };
    }
}
