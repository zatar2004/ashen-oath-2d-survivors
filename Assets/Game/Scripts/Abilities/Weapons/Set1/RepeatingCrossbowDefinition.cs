using System.Collections.Generic;
using AshenOath.Data;
using AshenOath.Enemies;
using AshenOath.Projectiles;
using UnityEngine;

namespace AshenOath.Abilities.Weapons
{
    /// <summary>
    /// Repeating Crossbow (reference "AK-47" / MachineGunAbility): a floating crossbow slowly orbits
    /// the hero, turns toward the nearest enemy and empties its magazine as a stream of bolts, then reloads.
    /// <para>Design decisions (differences from the reference):</para>
    /// <list type="bullet">
    /// <item>The reference gun never aimed and sprayed bullets around the orbit. Ours turns at a limited
    /// rate toward its target and only releases a bolt when roughly on target, so the rotation is visible
    /// and bolts are not wasted. With no enemy in range the magazine is held (not emptied into nothing).</item>
    /// <item>Magazines are smaller than the reference's 20–40 bullets (a crossbow, not a rifle) but fire
    /// rate and magazine both grow, keeping damage per second close to the reference curve.</item>
    /// <item>Each extra projectile (Quiver) adds <see cref="boltsPerExtraProjectile"/> bolts per magazine
    /// (the reference added 5 bullets per pick).</item>
    /// <item>Period = reload + magazine / fire rate (reference timing); the cooldown passive shrinks the reload.</item>
    /// </list>
    /// </summary>
    [CreateAssetMenu(menuName = "Ashen Oath/Abilities/Repeating Crossbow")]
    public sealed class RepeatingCrossbowDefinition : AbilityDefinition
    {
        public LeveledFloat damage = new LeveledFloat(5f, 10f, 12.5f, 25f, 50f);
        [Tooltip("Reload time after a magazine is empty.")]
        public LeveledFloat cooldown = new LeveledFloat(2f, 1.8f, 1.62f, 1.458f, 1.312f);
        [Tooltip("Bolts per magazine (before extra projectiles).")]
        public LeveledInt magazine = new LeveledInt(16, 20, 24, 28, 32);
        [Tooltip("Bolts per second while firing.")]
        public LeveledFloat fireRate = new LeveledFloat(6f, 6.5f, 7f, 8f, 9f);
        [Tooltip("Bolt speed in units per second (reference 5 × 2.49).")]
        public LeveledFloat speed = new LeveledFloat(12.45f);
        public LeveledFloat knockback = new LeveledFloat(1.05f);
        public int boltsPerExtraProjectile = 3;
        [Tooltip("Travel limit in units (reference 10 × 2.49).")]
        public float maxDistance = 24.9f;
        public float hitRadius = 0.15f;
        [Tooltip("The crossbow looks for targets within this distance of itself.")]
        public float targetRange = 11f;
        [Tooltip("A bolt is released only when the crossbow points within this many degrees of its target.")]
        public float fireConeDegrees = 25f;

        [Header("Turret motion")]
        [Tooltip("Orbit radius around the hero (reference 0.7 × 2.49).")]
        public float orbitRadius = 1.74f;
        [Tooltip("Orbit speed in radians per second.")]
        public float orbitSpeed = 1f;
        [Tooltip("Turn rate while aiming, degrees per second.")]
        public float turnSpeed = 540f;
        public float hoverHeight = 0.95f;
        public float bobAmplitude = 0.08f;

        [Header("Presentation")]
        public Sprite turretSprite;
        public Sprite boltSprite;
        [Tooltip("Drawn width of the crossbow in units.")]
        public float turretWidth = 0.95f;
        [Tooltip("Muzzle distance from the crossbow pivot, as a fraction of its drawn width.")]
        public float muzzleFraction = 0.55f;
        public float boltScale = 1.3f;

        public override AbilityInstance CreateInstance() => new RepeatingCrossbowInstance();

        public override void DescribeLevel(int level, List<StatLine> lines)
        {
            lines.Add(new StatLine(StatKeys.Damage, damage.At(level), StatFormat.Number));
            lines.Add(new StatLine(StatKeys.Magazine, magazine.At(level), StatFormat.Count));
            lines.Add(new StatLine(Set1StatKeys.FireRate, fireRate.At(level), StatFormat.PerSecond));
            lines.Add(new StatLine(StatKeys.Cooldown, cooldown.At(level), StatFormat.Seconds));
            lines.Add(new StatLine(StatKeys.ProjectileSpeed, speed.At(level), StatFormat.Number));
            lines.Add(new StatLine(StatKeys.Knockback, knockback.At(level), StatFormat.Number));
        }
    }

    public sealed class RepeatingCrossbowInstance : AbilityInstance
    {
        float _reload = 0.3f;
        int _shotsLeft;
        float _shotTimer;
        float _orbitAngle;      // radians
        float _aimAngle;        // degrees
        float _time;
        SpriteRenderer _turret;

        RepeatingCrossbowDefinition Def => (RepeatingCrossbowDefinition)Definition;

        protected override void OnAcquired()
        {
            _aimAngle = Ctx.Player.FacingSign >= 0f ? 0f : 180f;
        }

        public override void Tick(float dt)
        {
            var p = Ctx.Player;
            _time += dt;
            _orbitAngle += Def.orbitSpeed * dt;
            Vector2 ground = p.Position + new Vector2(Mathf.Cos(_orbitAngle), Mathf.Sin(_orbitAngle)) * Def.orbitRadius;

            var target = Ctx.Enemies.Nearest(ground, Def.targetRange);
            float desired = target != null
                ? CombatMath.Angle(target.Position - ground)
                : CombatMath.Angle(ground - p.Position);   // idle: point outward along the orbit
            _aimAngle = Mathf.MoveTowardsAngle(_aimAngle, desired, Def.turnSpeed * dt);

            if (_shotsLeft <= 0)
            {
                _reload -= dt;
                if (_reload <= 0f)
                {
                    int extra = Mathf.Max(0, Ctx.PlayerStats.ExtraProjectiles) * Mathf.Max(0, Def.boltsPerExtraProjectile);
                    _shotsLeft = Mathf.Max(1, Def.magazine.At(Level) + extra);
                    _shotTimer = 0f;
                }
            }
            else
            {
                _shotTimer -= dt;
                float interval = 1f / Mathf.Max(0.1f, Def.fireRate.At(Level));
                // Hold the magazine while nothing is in range or the crossbow is still turning.
                bool onTarget = target != null && Mathf.Abs(Mathf.DeltaAngle(_aimAngle, desired)) <= Def.fireConeDegrees;
                if (!onTarget && _shotTimer < 0f) _shotTimer = 0f;
                while (onTarget && _shotsLeft > 0 && _shotTimer <= 0f)
                {
                    Fire(ground);
                    _shotsLeft--;
                    _shotTimer += interval;
                }
                if (_shotsLeft <= 0) _reload = Cooldown(Def.cooldown.At(Level));
            }

            UpdateVisual(ground);
        }

        void Fire(Vector2 ground)
        {
            var projectiles = Ctx.Get<ProjectileSystem>();
            if (projectiles == null) return;
            Vector2 dir = CombatMath.FromAngle(_aimAngle);
            float muzzle = Def.turretWidth * Def.muzzleFraction;
            float height = Def.hoverHeight + Mathf.Sin(_time * 5f) * Def.bobAmplitude;
            projectiles.Spawn(new ProjectileParams
            {
                Team = Team.Player,
                Owner = this,
                Origin = ground + dir * muzzle,
                Direction = dir,
                Speed = ProjectileSpeed(Def.speed.At(Level)),
                Damage = Damage(Def.damage.At(Level)),
                Knockback = Def.knockback.At(Level),
                MaxDistance = Def.maxDistance,
                Lifetime = 5f,
                Radius = Def.hitRadius,
                AlignToVelocity = true,
                Sprite = Def.boltSprite,
                VisualScale = Def.boltScale,
                StartHeight = height,
                EndHeight = height,
                HitSound = Definition.impactSound,
            });
            PlayActivate();
        }

        void UpdateVisual(Vector2 ground)
        {
            if (_turret == null)
            {
                _turret = Set1Fx.CreateRenderer(Ctx, "RepeatingCrossbow", 1);
                _turret.sprite = FallbackSprites.Resolve(Def.turretSprite, FallbackShape.Bolt, "repeating crossbow turret");
                _turret.color = Def.turretSprite != null ? Color.white : new Color(0.62f, 0.48f, 0.32f, 1f);
                _turret.gameObject.SetActive(true);
            }
            float s = CombatRender.ScaleForWidth(_turret.sprite, Def.turretWidth);
            bool pointsLeft = Mathf.Abs(Mathf.DeltaAngle(_aimAngle, 0f)) > 90f;
            float height = Def.hoverHeight + Mathf.Sin(_time * 5f) * Def.bobAmplitude;
            var t = _turret.transform;
            t.SetPositionAndRotation(ground + new Vector2(0f, height), Quaternion.Euler(0f, 0f, _aimAngle));
            t.localScale = new Vector3(s, pointsLeft ? -s : s, 1f);   // keep the stock below the rail when aiming left
        }

        public override void OnRemoved()
        {
            Set1Fx.Destroy(_turret);
            _turret = null;
            _shotsLeft = 0;
        }
    }
}
