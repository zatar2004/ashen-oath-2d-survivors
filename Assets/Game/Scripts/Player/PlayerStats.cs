using System.Collections.Generic;
using AshenOath.Data;
using UnityEngine;

namespace AshenOath.Player
{
    /// <summary>
    /// Final player statistics, rebuilt from scratch from (hero base, permanent ranks, owned passives)
    /// every time one of them changes. Because nothing is applied incrementally, an upgrade can
    /// never be counted twice and global bonuses reach weapons acquired later automatically.
    ///
    /// Percentage sources combine multiplicatively between sources (run passive × permanent rank);
    /// integer counts and flat values add.
    /// </summary>
    public sealed class PlayerStats
    {
        public const float MinCooldownMultiplier = 0.35f;
        public const float MinMoveSpeedMultiplier = 0.4f;

        public float MaxHealth { get; private set; } = 100f;
        public float Armor { get; private set; }
        public float MoveSpeed { get; private set; } = 4f;
        public float MoveSpeedMultiplier { get; private set; } = 1f;
        public float Luck { get; private set; } = 1f;
        public float DamageMultiplier { get; private set; } = 1f;
        public float CooldownMultiplier { get; private set; } = 1f;
        public float AreaMultiplier { get; private set; } = 1f;
        public float ProjectileSpeedMultiplier { get; private set; } = 1f;
        public float KnockbackMultiplier { get; private set; } = 1f;
        public int ExtraProjectiles { get; private set; }
        public float PickupRange { get; private set; } = 1.4f;
        public float Recovery { get; private set; }

        public event System.Action Changed;

        /// <summary>Sum of one stat from every source in a list of (stat, mode, value) contributions.</summary>
        public struct Contribution
        {
            public StatType stat;
            public ModifierMode mode;
            public float value;
        }

        readonly List<Contribution> _passive = new List<Contribution>();
        readonly List<Contribution> _permanent = new List<Contribution>();

        public void Recalculate(HeroDefinition hero, CombatSettings combat,
                                IReadOnlyList<Contribution> permanent, IReadOnlyList<Contribution> passives)
        {
            _permanent.Clear();
            if (permanent != null) _permanent.AddRange(permanent);
            _passive.Clear();
            if (passives != null) _passive.AddRange(passives);

            MaxHealth = Mathf.Max(1f, hero.maxHealth + Sum(StatType.MaxHealth, ModifierMode.Additive))
                        * Mul(StatType.MaxHealth);
            Armor = Mathf.Max(0f, hero.armor + Sum(StatType.Armor, ModifierMode.Additive));
            MoveSpeedMultiplier = Mathf.Max(MinMoveSpeedMultiplier, hero.moveSpeedMultiplier * Mul(StatType.MoveSpeed));
            MoveSpeed = combat.playerBaseMoveSpeed * MoveSpeedMultiplier;
            Luck = Mathf.Max(0.01f, hero.luck + Sum(StatType.Luck, ModifierMode.Additive));
            DamageMultiplier = Mul(StatType.Damage);
            CooldownMultiplier = Mathf.Max(MinCooldownMultiplier, Reduction(StatType.Cooldown));
            AreaMultiplier = Mul(StatType.Area);
            ProjectileSpeedMultiplier = Mul(StatType.ProjectileSpeed);
            KnockbackMultiplier = Mul(StatType.Knockback);
            ExtraProjectiles = Mathf.Max(0, Mathf.RoundToInt(Sum(StatType.ProjectileCount, ModifierMode.Additive)));
            PickupRange = Mathf.Max(0.5f, combat.basePickupRange + Sum(StatType.PickupRange, ModifierMode.Additive)) * Mul(StatType.PickupRange);
            Recovery = Mathf.Max(0f, Sum(StatType.Recovery, ModifierMode.Additive));
            Changed?.Invoke();
        }

        float Sum(StatType stat, ModifierMode mode)
        {
            float total = 0f;
            foreach (var c in _permanent) if (c.stat == stat && c.mode == mode) total += c.value;
            foreach (var c in _passive) if (c.stat == stat && c.mode == mode) total += c.value;
            return total;
        }

        /// <summary>(1 + permanent%) × (1 + passive%), each source's percentages summed inside.</summary>
        float Mul(StatType stat)
        {
            float perm = 0f, pass = 0f;
            foreach (var c in _permanent) if (c.stat == stat && c.mode == ModifierMode.Percent) perm += c.value;
            foreach (var c in _passive) if (c.stat == stat && c.mode == ModifierMode.Percent) pass += c.value;
            return Mathf.Max(0f, 1f + perm) * Mathf.Max(0f, 1f + pass);
        }

        /// <summary>(1 - permanent%) × (1 - passive%) for reductions such as cooldown.</summary>
        float Reduction(StatType stat)
        {
            float perm = 0f, pass = 0f;
            foreach (var c in _permanent) if (c.stat == stat && c.mode == ModifierMode.Percent) perm += c.value;
            foreach (var c in _passive) if (c.stat == stat && c.mode == ModifierMode.Percent) pass += c.value;
            return Mathf.Clamp01(1f - perm) * Mathf.Clamp01(1f - pass);
        }

        /// <summary>Cooldown after the global multiplier, never below a safe floor.</summary>
        public float ApplyCooldown(float baseCooldown, float floor = 0.05f) => Mathf.Max(floor, baseCooldown * CooldownMultiplier);
    }
}
