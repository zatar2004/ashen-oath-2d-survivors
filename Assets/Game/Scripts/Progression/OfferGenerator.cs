using System.Collections.Generic;
using AshenOath.Core;
using UnityEngine;

namespace AshenOath.Progression
{
    /// <summary>One ability that could appear on an upgrade card.</summary>
    public struct OfferCandidate
    {
        /// <summary>The offered thing (an AbilityDefinition at runtime; any object in tests).</summary>
        public object Item;
        /// <summary>0 = not owned.</summary>
        public int OwnedLevel;
        public int MaxLevel;
        public float Weight;
        /// <summary>Offered as a new ability only when it belongs to the stage pool.</summary>
        public bool InStagePool;

        public bool IsOwned => OwnedLevel > 0;
        /// <summary>Owned and below its max level (offered even when not in the stage pool).</summary>
        public bool CanUpgrade => OwnedLevel > 0 && OwnedLevel < MaxLevel;
        /// <summary>Not owned, in the stage pool, and has at least one level.</summary>
        public bool CanAcquire => OwnedLevel <= 0 && InStagePool && MaxLevel > 0;
        public bool IsEligible => CanUpgrade || CanAcquire;
    }

    /// <summary>
    /// Builds level-up offers with the reference rules:
    /// <list type="bullet">
    /// <item>3 distinct cards, plus a 4th with chance clamp01(1 − 1/Luck);</item>
    /// <item>for up to two owned upgradable abilities, a roll with chance
    /// clamp01(1 + 0.3·parity − 1/Luck) (parity 2 on even player levels, 1 on odd; the level is the
    /// one just reached) puts one of them on a card;</item>
    /// <item>the remaining slots are filled with new abilities weighted by selection weight, then with
    /// other eligible owned abilities;</item>
    /// <item>no duplicates, maxed abilities excluded, fewer eligible abilities give fewer cards.</item>
    /// </list>
    /// Display order: owned-preference picks, new picks, owned fillers. Pure and deterministic for a seed.
    /// </summary>
    public sealed class OfferGenerator
    {
        public const int BaseCards = 3;
        public const int OwnedPreferenceRolls = 2;
        public const float ParityBonus = 0.3f;

        readonly List<int> _owned = new List<int>(16);
        readonly List<int> _new = new List<int>(32);
        readonly HashSet<object> _seen = new HashSet<object>();

        public static float FourthCardChance(float luck) => Mathf.Clamp01(1f - 1f / SafeLuck(luck));

        public static float OwnedPreferenceChance(float luck, int playerLevel)
        {
            int parity = playerLevel % 2 == 0 ? 2 : 1;
            return Mathf.Clamp01(1f + ParityBonus * parity - 1f / SafeLuck(luck));
        }

        static float SafeLuck(float luck) => luck > 0.01f ? luck : 0.01f;

        /// <summary>Number of distinct candidates that could appear on a card.</summary>
        public int CountEligible(IReadOnlyList<OfferCandidate> candidates)
        {
            _seen.Clear();
            int n = 0;
            for (int i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                if (c.Item == null || !c.IsEligible || !_seen.Add(c.Item)) continue;
                n++;
            }
            _seen.Clear();
            return n;
        }

        /// <summary>
        /// Fills <paramref name="result"/> with indices into <paramref name="candidates"/> and returns the card count.
        /// <paramref name="fixedCount"/> &gt; 0 replaces the 3-or-4 rule (ability chests offer a fixed number).
        /// </summary>
        public int Generate(IReadOnlyList<OfferCandidate> candidates, float luck, int playerLevel, Rng rng,
                            List<int> result, int fixedCount = 0)
        {
            result.Clear();
            _owned.Clear();
            _new.Clear();
            _seen.Clear();
            for (int i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                if (c.Item == null || !c.IsEligible || !_seen.Add(c.Item)) continue;
                if (c.CanUpgrade) _owned.Add(i);
                else _new.Add(i);
            }
            _seen.Clear();

            int total = fixedCount > 0 ? fixedCount : BaseCards + (rng.Value < FourthCardChance(luck) ? 1 : 0);

            float ownedChance = OwnedPreferenceChance(luck, playerLevel);
            int ownedRolls = Mathf.Min(_owned.Count, OwnedPreferenceRolls);
            for (int r = 0; r < ownedRolls && result.Count < total; r++)
                if (rng.Value < ownedChance) result.Add(Pull(_owned, candidates, rng));

            int newPicks = Mathf.Min(total - result.Count, _new.Count);
            for (int n = 0; n < newPicks; n++) result.Add(Pull(_new, candidates, rng));

            while (result.Count < total && _owned.Count > 0) result.Add(Pull(_owned, candidates, rng));
            return result.Count;
        }

        /// <summary>Weighted draw without replacement (uniform when every weight is zero).</summary>
        static int Pull(List<int> pool, IReadOnlyList<OfferCandidate> candidates, Rng rng)
        {
            float total = 0f;
            for (int i = 0; i < pool.Count; i++) total += Mathf.Max(0f, candidates[pool[i]].Weight);
            int pick = pool.Count - 1;
            if (total > 0f)
            {
                float roll = rng.Value * total;
                for (int i = 0; i < pool.Count; i++)
                {
                    float w = Mathf.Max(0f, candidates[pool[i]].Weight);
                    if (w <= 0f) continue;
                    if (roll < w) { pick = i; break; }
                    roll -= w;
                }
                // Float rounding can leave the roll past the end: take the last positive weight.
                if (pick == pool.Count - 1 && Mathf.Max(0f, candidates[pool[pick]].Weight) <= 0f)
                    for (int i = pool.Count - 1; i >= 0; i--)
                        if (candidates[pool[i]].Weight > 0f) { pick = i; break; }
            }
            else
            {
                pick = rng.Range(0, pool.Count);
            }
            int index = pool[pick];
            pool.RemoveAt(pick);
            return index;
        }
    }
}
