using System.Collections.Generic;
using UnityEngine;

namespace AshenOath.Core
{
    /// <summary>
    /// Small deterministic random source (xorshift64*). Gameplay never uses UnityEngine.Random,
    /// so tests can reproduce a run from a seed.
    /// </summary>
    public sealed class Rng
    {
        ulong _state;

        public Rng(ulong seed)
        {
            _state = seed == 0 ? 0x9E3779B97F4A7C15UL : seed;
        }

        public static ulong SeedFromTime() => (ulong)System.DateTime.UtcNow.Ticks ^ 0xA5A5A5A5DEADBEEFUL;

        public ulong NextULong()
        {
            ulong x = _state;
            x ^= x >> 12;
            x ^= x << 25;
            x ^= x >> 27;
            _state = x;
            return x * 0x2545F4914F6CDD1DUL;
        }

        /// <summary>Uniform float in [0, 1).</summary>
        public float Value => (NextULong() >> 40) * (1f / (1UL << 24));

        public float Range(float min, float max) => min + (max - min) * Value;

        /// <summary>Uniform int in [min, maxExclusive).</summary>
        public int Range(int min, int maxExclusive)
        {
            if (maxExclusive <= min) return min;
            return min + (int)(NextULong() % (ulong)(maxExclusive - min));
        }

        public bool Chance(float probability) => Value < probability;

        public Vector2 OnUnitCircle()
        {
            float a = Value * Mathf.PI * 2f;
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        }

        public Vector2 InsideUnitCircle()
        {
            float r = Mathf.Sqrt(Value);
            return OnUnitCircle() * r;
        }

        /// <summary>Index chosen proportionally to the (non-negative) weights; -1 when all weights are zero.</summary>
        public int WeightedIndex(IReadOnlyList<float> weights)
        {
            float total = 0f;
            for (int i = 0; i < weights.Count; i++) total += Mathf.Max(0f, weights[i]);
            if (total <= 0f) return -1;
            float roll = Value * total;
            for (int i = 0; i < weights.Count; i++)
            {
                float w = Mathf.Max(0f, weights[i]);
                if (roll < w) return i;
                roll -= w;
            }
            for (int i = weights.Count - 1; i >= 0; i--) if (weights[i] > 0f) return i;
            return -1;
        }

        public void Shuffle<T>(IList<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
