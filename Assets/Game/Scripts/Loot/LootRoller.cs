using System.Collections.Generic;
using AshenOath.Core;
using AshenOath.Data;
using UnityEngine;

namespace AshenOath.Loot
{
    /// <summary>
    /// Pure helpers for loot tables and denominations. A table makes <c>rolls</c> independent
    /// weighted draws; an entry of type <see cref="LootType.None"/> is a valid outcome meaning
    /// "nothing", so its weight is the chance of an empty roll.
    /// </summary>
    public static class LootRoller
    {
        /// <summary>Experience gem denominations, largest first (sprites: ArtCatalog.gemSprites[0..3] = 1, 2, 10, 50).</summary>
        public static readonly int[] GemDenominations = { 50, 10, 2, 1 };
        /// <summary>Coin denominations, largest first (sprites: ArtCatalog.coinSprites[0..4] = 1, 2, 5, 30, 50).</summary>
        public static readonly int[] CoinDenominations = { 50, 30, 5, 2, 1 };

        /// <summary>Appends one entry per successful roll (None outcomes add nothing). Returns how many were added.</summary>
        public static int Roll(LootTable table, Rng rng, List<LootEntry> results)
        {
            if (table == null || table.entries == null || table.entries.Length == 0 || rng == null) return 0;
            var entries = table.entries;
            float total = 0f;
            int lastPositive = -1;
            for (int i = 0; i < entries.Length; i++)
            {
                if (entries[i].weight <= 0f) continue;
                total += entries[i].weight;
                lastPositive = i;
            }
            if (total <= 0f) return 0;

            int added = 0;
            int rolls = Mathf.Max(0, table.rolls);
            for (int r = 0; r < rolls; r++)
            {
                float roll = rng.Value * total;
                int picked = lastPositive;
                for (int i = 0; i < entries.Length; i++)
                {
                    float w = entries[i].weight;
                    if (w <= 0f) continue;
                    if (roll < w) { picked = i; break; }
                    roll -= w;
                }
                var e = entries[picked];
                if (e.type == LootType.None) continue;
                if (e.type == LootType.Consumable && e.consumable == null) continue;
                if (e.type == LootType.Chest && e.chest == null) continue;
                if ((e.type == LootType.ExperienceGem || e.type == LootType.Coin) && e.value <= 0) continue;
                results.Add(e);
                added++;
            }
            return added;
        }

        /// <summary>Sprite index for a gem worth <paramref name="value"/> (merged gems use the highest tier they reach).</summary>
        public static int GemTier(int value)
        {
            if (value >= 50) return 3;
            if (value >= 10) return 2;
            if (value >= 2) return 1;
            return 0;
        }

        /// <summary>Sprite index for a coin worth <paramref name="value"/>.</summary>
        public static int CoinTier(int value)
        {
            if (value >= 50) return 4;
            if (value >= 30) return 3;
            if (value >= 5) return 2;
            if (value >= 2) return 1;
            return 0;
        }

        /// <summary>
        /// Splits an amount into denominations (largest first). When more than <paramref name="maxPieces"/>
        /// pieces would be needed, the remainder is folded into the last piece so the total is always preserved.
        /// </summary>
        public static void Split(int amount, int[] denominations, List<int> pieces, int maxPieces = 12)
        {
            pieces.Clear();
            if (amount <= 0) return;
            maxPieces = Mathf.Max(1, maxPieces);
            int remaining = amount;
            for (int d = 0; d < denominations.Length && remaining > 0; d++)
            {
                int value = denominations[d];
                if (value <= 0) continue;
                while (remaining >= value)
                {
                    if (pieces.Count == maxPieces)
                    {
                        pieces[pieces.Count - 1] += remaining;
                        return;
                    }
                    pieces.Add(value);
                    remaining -= value;
                }
            }
            if (remaining > 0)
            {
                if (pieces.Count == 0) pieces.Add(remaining);
                else pieces[pieces.Count - 1] += remaining;
            }
        }
    }
}
