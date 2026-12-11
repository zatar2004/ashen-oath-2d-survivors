using System.Collections.Generic;
using AshenOath.Data;
using AshenOath.Utilities;
using AshenOath.World;
using UnityEngine;

namespace AshenOath.Enemies
{
    /// <summary>
    /// Simulation state of one enemy or boss. Pooled: ResetForSpawn clears every field that a
    /// previous life could have left behind (AI state, timers, statuses, velocity, view).
    /// </summary>
    public sealed class EnemyUnit : IPoolable, ISpatialEntity
    {
        public bool InUse { get; set; }
        public int Generation { get; set; }

        public EnemyDefinition Definition;
        public BossDefinition BossDefinition;
        public bool IsBoss => BossDefinition != null;

        public Vector2 Position;
        /// <summary>Velocity chosen by the brain this step.</summary>
        public Vector2 MoveVelocity;
        public Vector2 Knockback;
        public float Health;
        public float MaxHealth;
        public bool Alive;
        public bool Dying;
        public float DeathTimer;
        public bool KilledByPlayer;

        public float MoveSpeed;
        public float BodyRadius;
        public float HurtRadius;
        public float AimHeight;
        public float KnockbackResistance;
        public float ContactDamage;
        public float ContactCooldown;
        public float ContactRange;

        public float ContactTimer;
        public float AttackTimer;
        public float StateTimer;
        public int State;
        public Vector2 LockedDirection;
        public Vector2 TargetPoint;
        public int Counter;
        public float FacingSign = 1f;

        public float FlashTimer;
        public float HitReactTimer;
        public float AttackAnimTimer;
        public float AttackAnimDuration;
        public float SlowFactor = 1f;

        public readonly List<StatusEffect> Statuses = new List<StatusEffect>(4);
        public EnemyView View;

        public Vector2 AimPoint => Position + new Vector2(0f, AimHeight);
        Vector2 ISpatialEntity.Position => Position;
        float ISpatialEntity.QueryRadius => HurtRadius;
        public float HealthFraction => MaxHealth <= 0f ? 0f : Mathf.Clamp01(Health / MaxHealth);

        public void ResetForSpawn(EnemyDefinition def, Vector2 position, float maxHealth)
        {
            Definition = def;
            BossDefinition = null;
            ResetCommon(position, maxHealth);
            MoveSpeed = def.moveSpeed;
            BodyRadius = def.bodyRadius;
            HurtRadius = def.hurtRadius;
            AimHeight = def.aimHeight;
            KnockbackResistance = def.knockbackResistance;
            ContactDamage = def.contactDamage;
            ContactCooldown = def.contactCooldown;
            ContactRange = def.contactRange;
        }

        public void ResetForBoss(BossDefinition def, Vector2 position, float maxHealth)
        {
            Definition = null;
            BossDefinition = def;
            ResetCommon(position, maxHealth);
            MoveSpeed = def.moveSpeed;
            BodyRadius = def.bodyRadius;
            HurtRadius = def.hurtRadius;
            AimHeight = def.aimHeight;
            KnockbackResistance = def.knockbackResistance;
            ContactDamage = def.contactDamage;
            ContactCooldown = def.contactCooldown;
            ContactRange = 0.25f;
        }

        void ResetCommon(Vector2 position, float maxHealth)
        {
            Position = position;
            MoveVelocity = Vector2.zero;
            Knockback = Vector2.zero;
            MaxHealth = Mathf.Max(1f, maxHealth);
            Health = MaxHealth;
            Alive = true;
            Dying = false;
            DeathTimer = 0f;
            KilledByPlayer = false;
            ContactTimer = 0f;
            AttackTimer = 0f;
            StateTimer = 0f;
            State = 0;
            LockedDirection = Vector2.zero;
            TargetPoint = Vector2.zero;
            Counter = 0;
            FacingSign = 1f;
            FlashTimer = -1f;
            HitReactTimer = 0f;
            AttackAnimTimer = 0f;
            AttackAnimDuration = 0f;
            SlowFactor = 1f;
            Statuses.Clear();
        }

        public void TriggerAttackAnimation(float duration)
        {
            AttackAnimDuration = Mathf.Max(0.05f, duration);
            AttackAnimTimer = AttackAnimDuration;
        }
    }

    /// <summary>A damage-over-time effect (bleed, burn). Ticks on simulation time.</summary>
    public struct StatusEffect
    {
        public StatusKind Kind;
        public float DamagePerTick;
        public float TickInterval;
        public float TickTimer;
        public float Remaining;
        public Abilities.AbilityInstance Source;
    }

    public enum StatusKind { Bleed, Burn }
}
