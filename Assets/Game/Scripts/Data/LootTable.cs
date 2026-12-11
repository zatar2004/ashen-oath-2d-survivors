using System;
using UnityEngine;

namespace AshenOath.Data
{
    public enum LootType
    {
        None,
        ExperienceGem,  // value = experience (1, 2, 10, 50)
        Coin,           // value = coins (1, 2, 5, 30, 50)
        Consumable,     // consumable = which item
        Chest,          // chest = which chest
    }

    [Serializable]
    public struct LootEntry
    {
        public LootType type;
        public int value;
        public ConsumableDefinition consumable;
        public ChestDefinition chest;
        public float weight;
    }

    /// <summary>Weighted table: one entry is rolled per roll; LootType.None entries mean "nothing".</summary>
    [Serializable]
    public sealed class LootTable
    {
        public LootEntry[] entries = Array.Empty<LootEntry>();
        [Tooltip("How many independent rolls are made.")]
        public int rolls = 1;

        public float TotalWeight
        {
            get
            {
                float t = 0f;
                foreach (var e in entries) t += Mathf.Max(0f, e.weight);
                return t;
            }
        }
    }
}
