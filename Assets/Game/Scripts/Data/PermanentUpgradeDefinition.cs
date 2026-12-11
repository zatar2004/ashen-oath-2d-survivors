using System;
using UnityEngine;

namespace AshenOath.Data
{
    /// <summary>
    /// Meta-progression upgrade bought with coins between runs. Ranks are explicit: rank N costs
    /// ranks[N-1].price and grants ranks[N-1].totalValue in total (not per rank), so the effect of
    /// owning N ranks is unambiguous and can never be applied twice.
    /// </summary>
    [CreateAssetMenu(menuName = "Ashen Oath/Permanent Upgrade")]
    public sealed class PermanentUpgradeDefinition : ScriptableObject
    {
        public string id;
        public string nameKey;
        public string descriptionKey;
        public Sprite icon;
        public StatType stat;
        public ModifierMode mode;
        public Rank[] ranks = Array.Empty<Rank>();

        [Serializable]
        public struct Rank
        {
            public int price;
            [Tooltip("Total bonus while this many ranks are owned.")]
            public float totalValue;
        }

        public int MaxRank => ranks.Length;

        public float ValueAtRank(int rank)
        {
            if (rank <= 0 || ranks.Length == 0) return 0f;
            return ranks[Mathf.Min(rank, ranks.Length) - 1].totalValue;
        }

        /// <summary>Price of the next rank, or -1 when maxed.</summary>
        public int PriceOfNext(int ownedRank) => ownedRank >= ranks.Length ? -1 : ranks[ownedRank].price;
    }
}
