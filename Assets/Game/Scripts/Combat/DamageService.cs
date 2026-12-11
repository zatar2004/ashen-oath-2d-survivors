using AshenOath.Abilities;
using AshenOath.Enemies;
using AshenOath.Gameplay;
using UnityEngine;

namespace AshenOath.Combat
{
    /// <summary>Outcome of one hit on an enemy. Applied never exceeds the health the target had.</summary>
    public readonly struct DamageResult
    {
        public readonly EnemyUnit Target;
        public readonly AbilityInstance Source;
        public readonly float Requested;
        public readonly float Applied;
        public readonly bool Killed;

        public DamageResult(EnemyUnit target, AbilityInstance source, float requested, float applied, bool killed)
        {
            Target = target;
            Source = source;
            Requested = requested;
            Applied = applied;
            Killed = killed;
        }

        public bool IsValid => Applied > 0f;
    }

    public static class DamageMath
    {
        /// <summary>
        /// Flat armour reduction. When armour meets or exceeds the hit, at most 1 damage still gets
        /// through (reference rule), so armour can soften but never cancel or heal.
        /// </summary>
        public static float MitigateByArmor(float raw, float armor)
        {
            if (raw <= 0f || float.IsNaN(raw)) return 0f;
            armor = Mathf.Max(0f, armor);
            if (armor >= raw) return Mathf.Min(raw, 1f);
            return raw - armor;
        }
    }

    /// <summary>
    /// The only path by which health changes. Damage to enemies counts toward statistics and
    /// lifesteal only when it is applied to a living target, capped at its remaining health.
    /// </summary>
    public sealed class DamageService
    {
        readonly RunContext _ctx;

        public DamageService(RunContext ctx) { _ctx = ctx; }

        public DamageResult DamageEnemy(EnemyUnit target, float amount, AbilityInstance source,
                                        Vector2 knockbackDirection, float knockback, bool showNumber = true)
        {
            if (target == null || !target.Alive || amount <= 0f || float.IsNaN(amount))
                return new DamageResult(target, source, amount, 0f, false);

            float applied = Mathf.Min(amount, target.Health);
            target.Health -= amount;
            bool killed = target.Health <= 0f;
            if (killed) target.Health = 0f;

            _ctx.Stats.DamageDealt += applied;
            if (source != null) _ctx.Stats.AddAbilityDamage(source.Definition.id, applied);

            if (knockback > 0f && knockbackDirection.sqrMagnitude > 1e-6f)
            {
                float k = knockback * _ctx.PlayerStats.KnockbackMultiplier * (1f - target.KnockbackResistance);
                target.Knockback += knockbackDirection.normalized * k;
                float max = _ctx.Combat.maxKnockbackSpeed;
                if (target.Knockback.sqrMagnitude > max * max) target.Knockback = target.Knockback.normalized * max;
            }

            // Flash at most every ~0.25 s so damage-over-time ticks don't keep enemies white.
            if (target.FlashTimer < -0.18f) target.FlashTimer = _ctx.Combat.hitFlashSeconds;
            target.HitReactTimer = 0.18f;
            var feedback = _ctx.Get<IHitFeedback>();
            feedback?.OnEnemyHit(target, amount, killed, showNumber);

            var result = new DamageResult(target, source, amount, applied, killed);
            _ctx.RaiseDamageDealt(result);
            if (killed) _ctx.Enemies.Kill(target, killedByPlayer: true);
            return result;
        }

        /// <summary>Damage to the player after armour and hit grace. Returns the health removed.</summary>
        public float DamagePlayer(float rawAmount, Vector2 sourcePosition)
        {
            var p = _ctx.Player;
            if (p == null || !p.Alive || rawAmount <= 0f) return 0f;
            if (p.GraceTimer > 0f) return 0f;
            float dmg = DamageMath.MitigateByArmor(rawAmount, _ctx.PlayerStats.Armor);
            if (dmg <= 0f) return 0f;

            float before = p.Health;
            p.Health = Mathf.Max(0f, p.Health - dmg);
            float applied = before - p.Health;
            p.GraceTimer = _ctx.Combat.playerHitGrace;
            p.HitReactTimer = 0.2f;
            _ctx.Stats.DamageTaken += applied;
            _ctx.RaisePlayerDamaged(applied);
            _ctx.Get<IHitFeedback>()?.OnPlayerHit(applied, sourcePosition);

            if (p.Health <= 0f)
            {
                p.Alive = false;
                _ctx.RaisePlayerDied();
            }
            return applied;
        }

        public float HealPlayer(float amount)
        {
            var p = _ctx.Player;
            if (p == null || !p.Alive || amount <= 0f) return 0f;
            float before = p.Health;
            p.Health = Mathf.Min(_ctx.PlayerStats.MaxHealth, p.Health + amount);
            float healed = p.Health - before;
            if (healed > 0f) _ctx.Get<IHitFeedback>()?.OnPlayerHealed(healed);
            return healed;
        }
    }

    /// <summary>Presentation hooks for hits (flashes, numbers, sounds, shake). Optional.</summary>
    public interface IHitFeedback
    {
        void OnEnemyHit(EnemyUnit target, float amount, bool killed, bool showNumber);
        void OnPlayerHit(float amount, Vector2 sourcePosition);
        void OnPlayerHealed(float amount);
    }
}
