using System.Collections.Generic;
using AshenOath.Abilities;
using UnityEngine;

namespace AshenOath.Data
{
    /// <summary>
    /// Global passive upgrade (Whetstone, Hourglass, Lens, Plating, Boots, Gauntlets, Quiver,
    /// Fletching). It owns no behaviour: PlayerStats is recomputed from all owned passives whenever
    /// one changes, so the bonus applies to current and future weapons exactly once.
    /// </summary>
    [CreateAssetMenu(menuName = "Ashen Oath/Abilities/Passive")]
    public sealed class PassiveDefinition : AbilityDefinition
    {
        public StatType stat;
        public ModifierMode mode = ModifierMode.Percent;
        [Tooltip("Total bonus at each level (not per level).")]
        public LeveledFloat value = new LeveledFloat(0.1f, 0.2f, 0.3f, 0.4f, 0.5f);

        void Reset() { kind = AbilityKind.Passive; }

        public override AbilityInstance CreateInstance() => new PassiveInstance();

        public override void DescribeLevel(int level, List<StatLine> lines)
        {
            var format = mode == ModifierMode.Percent ? StatFormat.Percent : StatFormat.Number;
            if (stat == StatType.ProjectileCount) format = StatFormat.Count;
            if (stat == StatType.Recovery) format = StatFormat.PerSecond;
            lines.Add(new StatLine(StatKeys.ForStat(stat), value.At(level), format));
        }
    }

    public static class StatKeys
    {
        public const string Damage = "stat.damage";
        public const string Cooldown = "stat.cooldown";
        public const string Area = "stat.area";
        public const string Range = "stat.range";
        public const string Amount = "stat.amount";
        public const string ProjectileSpeed = "stat.projectile_speed";
        public const string Duration = "stat.duration";
        public const string Knockback = "stat.knockback";
        public const string Pierce = "stat.pierce";
        public const string Radius = "stat.radius";
        public const string Heal = "stat.heal";
        public const string Chance = "stat.chance";
        public const string Interval = "stat.interval";
        public const string BleedDamage = "stat.bleed_damage";
        public const string BurnDamage = "stat.burn_damage";
        public const string Fragments = "stat.fragments";
        public const string Orbit = "stat.orbit";
        public const string Speed = "stat.speed";
        public const string Magazine = "stat.magazine";

        public static string ForStat(StatType stat)
        {
            switch (stat)
            {
                case StatType.MaxHealth: return "stat.max_health";
                case StatType.Armor: return "stat.armor";
                case StatType.MoveSpeed: return "stat.move_speed";
                case StatType.Luck: return "stat.luck";
                case StatType.Damage: return "stat.global_damage";
                case StatType.Cooldown: return "stat.global_cooldown";
                case StatType.Area: return "stat.global_area";
                case StatType.ProjectileSpeed: return "stat.global_projectile_speed";
                case StatType.Knockback: return "stat.global_knockback";
                case StatType.ProjectileCount: return "stat.global_projectiles";
                case StatType.PickupRange: return "stat.pickup_range";
                case StatType.Recovery: return "stat.recovery";
                default: return "stat.unknown";
            }
        }
    }
}
