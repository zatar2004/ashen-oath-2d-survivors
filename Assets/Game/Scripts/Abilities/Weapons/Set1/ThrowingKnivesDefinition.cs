using System.Collections.Generic;
using AshenOath.Data;
using AshenOath.Projectiles;
using UnityEngine;

namespace AshenOath.Abilities.Weapons
{
    /// <summary>
    /// Throwing Knives (reference "Shuriken", a GunAbility): bursts of knives thrown one after another
    /// at the nearest enemy (re-aimed for every knife), or along the facing when nothing is in range.
    /// <para>Design decisions:</para>
    /// <list type="bullet">
    /// <item>Reference timing: period = cooldown + count × interval; the cooldown passive shrinks the
    /// rest between bursts only, so extra knives always lengthen the burst like in the reference.</item>
    /// <item>The reference fired along the look direction only; knives here prefer the nearest enemy
    /// within <see cref="targetRange"/> (more useful, same projectile behaviour).</item>
    /// <item>Knives fly point-first (aligned to velocity) rather than spinning: they are knives, not stars.</item>
    /// <item>PlayerStats.ExtraProjectiles adds knives to every burst.</item>
    /// </list>
    /// </summary>
    [CreateAssetMenu(menuName = "Ashen Oath/Abilities/Throwing Knives")]
    public sealed class ThrowingKnivesDefinition : AbilityDefinition
    {
        public LeveledFloat damage = new LeveledFloat(5f, 10f, 20f, 40f, 80f);
        [Tooltip("Rest between bursts in seconds.")]
        public LeveledFloat cooldown = new LeveledFloat(0.5f);
        [Tooltip("Knives per burst (before extra projectiles).")]
        public LeveledInt count = new LeveledInt(2, 3, 4, 5, 6);
        [Tooltip("Seconds between knives inside a burst (reference fire rate 4/s).")]
        public LeveledFloat throwInterval = new LeveledFloat(0.25f);
        [Tooltip("Units per second (reference 3.5 × 2.49).")]
        public LeveledFloat speed = new LeveledFloat(8.7f);
        public LeveledFloat knockback = new LeveledFloat(1.75f);
        [Tooltip("Extra enemies a knife passes through.")]
        public LeveledInt pierce = new LeveledInt(0);
        [Tooltip("Travel limit in units (reference 10 × 2.49).")]
        public float maxDistance = 24.9f;
        public float hitRadius = 0.3f;
        public float targetRange = 12f;

        [Header("Presentation")]
        public Sprite projectileSprite;
        public float visualScale = 1.5f;
        public float throwHeight = 0.6f;

        public override AbilityInstance CreateInstance() => new ThrowingKnivesInstance();

        public override void DescribeLevel(int level, List<StatLine> lines)
        {
            lines.Add(new StatLine(StatKeys.Damage, damage.At(level), StatFormat.Number));
            lines.Add(new StatLine(StatKeys.Amount, count.At(level), StatFormat.Count));
            lines.Add(new StatLine(StatKeys.Cooldown, cooldown.At(level), StatFormat.Seconds));
            lines.Add(new StatLine(StatKeys.ProjectileSpeed, speed.At(level), StatFormat.Number));
            lines.Add(new StatLine(StatKeys.Knockback, knockback.At(level), StatFormat.Number));
            if (pierce.At(level) > 0) lines.Add(new StatLine(StatKeys.Pierce, pierce.At(level), StatFormat.Count));
        }
    }

    public sealed class ThrowingKnivesInstance : AbilityInstance
    {
        float _timer = 0.1f;
        int _pending;
        float _throwTimer;

        ThrowingKnivesDefinition Def => (ThrowingKnivesDefinition)Definition;

        public override void Tick(float dt)
        {
            if (_pending > 0)
            {
                _throwTimer -= dt;
                while (_pending > 0 && _throwTimer <= 0f)
                {
                    Throw();
                    _pending--;
                    _throwTimer += Mathf.Max(0.02f, Def.throwInterval.At(Level));
                }
                if (_pending == 0) _timer = Cooldown(Def.cooldown.At(Level));
                return;
            }
            _timer -= dt;
            if (_timer <= 0f)
            {
                _pending = ProjectileCount(Def.count.At(Level));
                _throwTimer = 0f;
            }
        }

        void Throw()
        {
            var p = Ctx.Player;
            var projectiles = Ctx.Get<ProjectileSystem>();
            if (projectiles == null) return;
            Vector2 dir = Set1Fx.AimDirection(Ctx, p.Position, Def.targetRange, out _);

            var prm = new ProjectileParams
            {
                Team = Team.Player,
                Owner = this,
                Origin = p.Position,
                Direction = dir,
                Speed = ProjectileSpeed(Def.speed.At(Level)),
                Damage = Damage(Def.damage.At(Level)),
                Knockback = Def.knockback.At(Level),
                MaxDistance = Def.maxDistance,
                Lifetime = 6f,
                Radius = Def.hitRadius,
                Pierce = Def.pierce.At(Level),
                AlignToVelocity = true,
                Sprite = Def.projectileSprite,
                VisualScale = Def.visualScale,
                StartHeight = Def.throwHeight,
                EndHeight = Def.throwHeight * 0.75f,
                HitSound = Definition.impactSound,
            };
            projectiles.Spawn(prm);
            p.TriggerAttackAnimation(0.22f);
            PlayActivate();
        }

        public override void OnRemoved() { _pending = 0; }
    }
}
