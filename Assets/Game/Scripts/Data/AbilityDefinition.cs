using System;
using System.Collections.Generic;
using AshenOath.Abilities;
using UnityEngine;

namespace AshenOath.Data
{
    public enum AbilityKind { Weapon, Recovery, Passive }

    /// <summary>Selection weight classes for level-up offers (weights 50 / 25 / 15 / 9 / 1).</summary>
    public enum Rarity { Common, Uncommon, Rare, Legendary, Exotic }

    public enum StatFormat { Number, Percent, Seconds, Units, Count, PerSecond }

    /// <summary>One displayed statistic of an ability at a level ("Damage 12").</summary>
    [Serializable]
    public struct StatLine
    {
        public string key;      // localization key, e.g. "stat.damage"
        public float value;
        public StatFormat format;

        public StatLine(string key, float value, StatFormat format)
        {
            this.key = key;
            this.value = value;
            this.format = format;
        }
    }

    /// <summary>A statistic that differs between two levels, for upgrade cards ("Damage 12 → 15").</summary>
    public struct StatChange
    {
        public string key;
        public float from;
        public float to;
        public StatFormat format;
        public bool isNew;
    }

    /// <summary>
    /// Immutable design data for one ability. Runtime state lives in the AbilityInstance it creates,
    /// so ScriptableObjects are never mutated during play.
    /// </summary>
    public abstract class AbilityDefinition : ScriptableObject
    {
        [Tooltip("Stable id used by saves, heroes and tests.")]
        public string id;
        public string nameKey;
        public string descriptionKey;
        public Sprite icon;
        public AbilityKind kind = AbilityKind.Weapon;
        public Rarity rarity = Rarity.Common;
        [Tooltip("Overrides the rarity weight when > 0.")]
        public float weightOverride;
        public int maxLevel = 5;
        [Tooltip("Offered by level-ups and ability chests in the standard stage.")]
        public bool inStagePool = true;
        public AudioCue activateSound;
        public AudioCue impactSound;

        public float SelectionWeight
        {
            get
            {
                if (weightOverride > 0f) return weightOverride;
                switch (rarity)
                {
                    case Rarity.Uncommon: return 25f;
                    case Rarity.Rare: return 15f;
                    case Rarity.Legendary: return 9f;
                    case Rarity.Exotic: return 1f;
                    default: return 50f;
                }
            }
        }

        public abstract AbilityInstance CreateInstance();

        /// <summary>Every displayed statistic at the given level.</summary>
        public abstract void DescribeLevel(int level, List<StatLine> lines);

        /// <summary>Statistics that change from one level to the next (all of them when fromLevel is 0).</summary>
        public void DescribeUpgrade(int fromLevel, int toLevel, List<StatChange> changes)
        {
            var before = new List<StatLine>();
            var after = new List<StatLine>();
            if (fromLevel > 0) DescribeLevel(fromLevel, before);
            DescribeLevel(toLevel, after);
            foreach (var line in after)
            {
                int i = before.FindIndex(b => b.key == line.key);
                if (i < 0)
                {
                    changes.Add(new StatChange { key = line.key, from = 0f, to = line.value, format = line.format, isNew = true });
                }
                else if (!Mathf.Approximately(before[i].value, line.value))
                {
                    changes.Add(new StatChange { key = line.key, from = before[i].value, to = line.value, format = line.format });
                }
            }
        }
    }
}
