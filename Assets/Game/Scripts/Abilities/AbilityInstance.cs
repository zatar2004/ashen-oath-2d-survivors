using AshenOath.Combat;
using AshenOath.Data;
using AshenOath.Gameplay;
using UnityEngine;

namespace AshenOath.Abilities
{
    /// <summary>
    /// Runtime state of one owned ability. Created by its definition, owned by the AbilitySystem,
    /// ticked on simulation time. Effective values always combine the definition's value at the
    /// current level with the player's global multipliers at the moment of use.
    /// </summary>
    public abstract class AbilityInstance
    {
        public AbilityDefinition Definition { get; private set; }
        public int Level { get; private set; }
        protected RunContext Ctx { get; private set; }

        public bool IsMaxLevel => Level >= Definition.maxLevel;

        public void Bind(AbilityDefinition definition, RunContext ctx, int level)
        {
            Definition = definition;
            Ctx = ctx;
            Level = Mathf.Clamp(level, 1, Mathf.Max(1, definition.maxLevel));
            OnAcquired();
        }

        public void SetLevel(int level)
        {
            int clamped = Mathf.Clamp(level, 1, Mathf.Max(1, Definition.maxLevel));
            if (clamped == Level) return;
            Level = clamped;
            OnLevelChanged();
        }

        public virtual void Tick(float dt) { }
        protected virtual void OnAcquired() { }
        protected virtual void OnLevelChanged() { }
        /// <summary>Called when the run ends: release pooled objects and subscriptions.</summary>
        public virtual void OnRemoved() { }

        // Helpers shared by weapons ------------------------------------------------------------

        protected float Damage(float baseDamage) => baseDamage * Ctx.PlayerStats.DamageMultiplier;
        protected float Area(float baseArea) => baseArea * Ctx.PlayerStats.AreaMultiplier;
        protected float Cooldown(float baseCooldown) => Ctx.PlayerStats.ApplyCooldown(baseCooldown);
        protected float ProjectileSpeed(float baseSpeed) => baseSpeed * Ctx.PlayerStats.ProjectileSpeedMultiplier;
        protected int ProjectileCount(int baseCount) => Mathf.Max(1, baseCount + Ctx.PlayerStats.ExtraProjectiles);

        protected DamageResult Hit(Enemies.EnemyUnit target, float damage, Vector2 knockbackDirection, float knockback)
        {
            return Ctx.Damage.DamageEnemy(target, damage, this, knockbackDirection, knockback);
        }

        protected void PlayActivate()
        {
            if (Definition.activateSound != null) Ctx.Get<IRunAudio>()?.Play(Definition.activateSound, Ctx.Player.Position);
        }
    }

    /// <summary>Passive abilities change PlayerStats only; the system recomputes stats on level change.</summary>
    public sealed class PassiveInstance : AbilityInstance
    {
        public PassiveDefinition Passive => (PassiveDefinition)Definition;
        public float CurrentValue => Passive.value.At(Level);
    }

    /// <summary>Audio hook available to gameplay code without depending on the audio service type.</summary>
    public interface IRunAudio
    {
        void Play(AudioCue cue, Vector2 worldPosition);
    }
}
