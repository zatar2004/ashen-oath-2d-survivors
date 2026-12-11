using System;
using System.Collections.Generic;
using AshenOath.Data;
using AshenOath.Enemies;
using AshenOath.Projectiles;
using AshenOath.Utilities;
using AshenOath.VFX;
using UnityEngine;

namespace AshenOath.Abilities.Weapons
{
    /// <summary>
    /// Runic Siege Arbalest (reference "Bazooka"): fires heavy rune-bolts at nearby enemies. A bolt
    /// starts slow and accelerates; it detonates on its first contact or at the end of its range. The
    /// blast grows to its full radius over a short time and hits each enemy inside once with radial knockback.
    /// Starting weapon of the Court Alchemist; not offered in the stage pool.
    /// <para>Design decisions (differences from the reference):</para>
    /// <list type="bullet">
    /// <item>Reference bug fixed: its fire-rate upgrades were -25 % per level, so every level fired slower
    /// (rocket spacing 1 s → 3.16 s). Here the rate rises +25 % per level, so upgrades always fire faster.</item>
    /// <item>No separate impact damage (as in the reference): the contact only triggers the blast. Chests are
    /// not in the enemy hash, so they no longer absorb shots (reference bug 13).</item>
    /// <item>With no enemy within <see cref="targetRange"/> the arbalest waits instead of firing at random.</item>
    /// <item>The global area multiplier scales the blast radius; projectile speed scales launch speed and
    /// acceleration (so bolts arrive sooner) but not the range.</item>
    /// <item>Period = cooldown + bolts / fire rate (reference timing); the cooldown passive shrinks the first term.</item>
    /// </list>
    /// </summary>
    [CreateAssetMenu(menuName = "Ashen Oath/Abilities/Runic Siege Arbalest")]
    public sealed class RunicSiegeArbalestDefinition : AbilityDefinition
    {
        [Tooltip("Blast damage to every enemy inside the explosion.")]
        public LeveledFloat damage = new LeveledFloat(20f, 40f, 80f, 160f, 320f);
        [Tooltip("Rest between volleys in seconds.")]
        public LeveledFloat cooldown = new LeveledFloat(3f, 2.7f, 2.43f, 2.187f, 1.968f);
        [Tooltip("Bolts per volley (before extra projectiles).")]
        public LeveledInt bolts = new LeveledInt(1, 2, 3, 4, 5);
        [Tooltip("Bolts per second inside a volley (reference 1/s; increases here, see the class notes).")]
        public LeveledFloat fireRate = new LeveledFloat(1f, 1.25f, 1.5625f, 1.953f, 2.441f);
        [Tooltip("Blast radius in units (reference 0.5 × 1.2^n × 2.49).")]
        public LeveledFloat explosionRadius = new LeveledFloat(1.245f, 1.494f, 1.793f, 2.151f, 2.582f);
        public LeveledFloat knockback = new LeveledFloat(14f);
        [Tooltip("Launch speed in units per second (reference 0.5 × 2.49).")]
        public float launchSpeed = 1.245f;
        [Tooltip("Acceleration in units per second squared (reference air resistance -5 × 2.49).")]
        public float acceleration = 12.45f;
        [Tooltip("Travel limit in units; the bolt explodes there (reference 5 × 2.49).")]
        public float maxDistance = 12.45f;
        [Tooltip("Enemies within this distance of the hero are targeted (reference 5 × 2.49).")]
        public float targetRange = 12.45f;
        [Tooltip("Seconds for the blast to grow to full radius (each enemy is hit once).")]
        public float explosionDuration = 0.5f;
        public float hitRadius = 0.18f;

        [Header("Presentation")]
        public Sprite projectileSprite;
        [Tooltip("Blast ring sprite; falls back to ArtCatalog.explosionRing.")]
        public Sprite explosionSprite;
        public Color explosionTint = new Color(1f, 0.78f, 0.5f, 1f);
        public float visualScale = 1.2f;
        public float launchHeight = 0.65f;

        public override AbilityInstance CreateInstance() => new RunicSiegeArbalestInstance();

        public override void DescribeLevel(int level, List<StatLine> lines)
        {
            lines.Add(new StatLine(StatKeys.Damage, damage.At(level), StatFormat.Number));
            lines.Add(new StatLine(StatKeys.Amount, bolts.At(level), StatFormat.Count));
            lines.Add(new StatLine(Set1StatKeys.FireRate, fireRate.At(level), StatFormat.PerSecond));
            lines.Add(new StatLine(StatKeys.Cooldown, cooldown.At(level), StatFormat.Seconds));
            lines.Add(new StatLine(Set1StatKeys.ExplosionRadius, explosionRadius.At(level), StatFormat.Units));
            lines.Add(new StatLine(StatKeys.Knockback, knockback.At(level), StatFormat.Number));
        }
    }

    public sealed class RunicSiegeArbalestInstance : AbilityInstance
    {
        sealed class Blast
        {
            public Vector2 Center;
            public float Radius;
            public float Damage;
            public float Knockback;
            public float Age;
            public readonly List<PoolHandle<EnemyUnit>> Hits = new List<PoolHandle<EnemyUnit>>(16);
        }

        readonly List<ProjectileHandle> _flying = new List<ProjectileHandle>(8);
        readonly List<Blast> _blasts = new List<Blast>(8);
        readonly Stack<Blast> _freeBlasts = new Stack<Blast>();
        readonly List<EnemyUnit> _query = new List<EnemyUnit>(48);
        Action<ProjectileEndInfo> _onBoltEnd;

        float _timer = 0.2f;
        int _pending;
        float _shotTimer;
        bool _removed;

        RunicSiegeArbalestDefinition Def => (RunicSiegeArbalestDefinition)Definition;

        protected override void OnAcquired()
        {
            _onBoltEnd = OnBoltEnd;
        }

        public override void Tick(float dt)
        {
            Accelerate(dt);
            TickBlasts(dt);

            if (_pending > 0)
            {
                _shotTimer -= dt;
                if (_shotTimer <= 0f)
                {
                    if (TryFire())
                    {
                        _pending--;
                        _shotTimer += 1f / Mathf.Max(0.05f, Def.fireRate.At(Level));
                        if (_pending == 0) _timer = Cooldown(Def.cooldown.At(Level));
                    }
                    else _shotTimer = 0.2f;   // nothing in range: look again shortly
                }
                return;
            }
            _timer -= dt;
            if (_timer <= 0f)
            {
                _pending = ProjectileCount(Def.bolts.At(Level));
                _shotTimer = 0f;
            }
        }

        bool TryFire()
        {
            var projectiles = Ctx.Get<ProjectileSystem>();
            if (projectiles == null) return false;
            var p = Ctx.Player;
            var target = Ctx.Enemies.Nearest(p.Position, Def.targetRange);
            if (target == null) return false;
            Vector2 dir = CombatMath.Direction(target.Position - p.Position, new Vector2(p.FacingSign, 0f));

            var handle = projectiles.Spawn(new ProjectileParams
            {
                Team = Team.Player,
                Owner = this,
                Origin = p.Position,
                Direction = dir,
                Speed = ProjectileSpeed(Def.launchSpeed),
                Damage = 0f,            // contact only triggers the blast; no impact damage
                Knockback = 0f,
                MaxDistance = Def.maxDistance,
                Lifetime = 6f,
                Radius = Def.hitRadius,
                AlignToVelocity = true,
                Sprite = Def.projectileSprite,
                VisualScale = Def.visualScale,
                Tint = Def.projectileSprite != null ? Color.white : new Color(0.55f, 0.8f, 1f, 1f),
                StartHeight = Def.launchHeight,
                EndHeight = Def.launchHeight * 0.6f,
                OnEnd = _onBoltEnd,
            });
            _flying.Add(handle);
            p.TriggerAttackAnimation(0.4f);
            PlayActivate();
            return true;
        }

        /// <summary>Reference rocket flight: slow launch, constant acceleration along the flight direction.</summary>
        void Accelerate(float dt)
        {
            float accel = ProjectileSpeed(Def.acceleration);
            for (int i = _flying.Count - 1; i >= 0; i--)
            {
                var pr = _flying[i].Target;
                if (pr == null) { _flying.RemoveAt(i); continue; }
                float speed = pr.Velocity.magnitude + accel * dt;
                pr.Velocity = pr.Params.Direction * speed;
            }
        }

        void OnBoltEnd(ProjectileEndInfo info)
        {
            if (_removed || info.Reason == ProjectileEndReason.Cancelled) return;
            var b = _freeBlasts.Count > 0 ? _freeBlasts.Pop() : new Blast();
            b.Center = info.Position;
            b.Radius = Area(Def.explosionRadius.At(Level));
            b.Damage = Damage(Def.damage.At(Level));
            b.Knockback = Def.knockback.At(Level);
            b.Age = 0f;
            b.Hits.Clear();
            _blasts.Add(b);

            var vfx = Ctx.Get<VfxService>();
            if (vfx != null)
            {
                var art = Set1Fx.Art(Ctx);
                Sprite ring = Def.explosionSprite != null ? Def.explosionSprite : art?.explosionRing;
                ring = FallbackSprites.Resolve(ring, FallbackShape.DashedRing, "runic siege arbalest blast");
                float full = 2f * b.Radius / Mathf.Max(0.01f, ring.bounds.size.x);
                Vector2 at = b.Center + new Vector2(0f, 0.2f);
                vfx.Spawn(ring, at, 0f, full * 0.15f, full, Def.explosionDuration + 0.15f, Def.explosionTint,
                          SortingLayers.AirFX, true, VfxService.FadeCurve.LateFade);
                if (art?.glow != null)
                {
                    float g = 2.2f * b.Radius / Mathf.Max(0.01f, art.glow.bounds.size.x);
                    vfx.Spawn(art.glow, at, 0f, g * 0.5f, g, Def.explosionDuration, Def.explosionTint,
                              SortingLayers.AirFX, true, VfxService.FadeCurve.Pulse);
                }
                vfx.Burst(at, Def.explosionTint, 8, 5f, 0.3f, 0.4f);
            }
            if (Definition.impactSound != null) Ctx.Get<IRunAudio>()?.Play(Definition.impactSound, b.Center);
        }

        void TickBlasts(float dt)
        {
            float duration = Mathf.Max(0.01f, Def.explosionDuration);
            for (int i = _blasts.Count - 1; i >= 0; i--)
            {
                var b = _blasts[i];
                b.Age += dt;
                float radius = b.Radius * Mathf.Clamp01(b.Age / duration);
                _query.Clear();
                Ctx.Enemies.QueryCircle(b.Center, radius + Set1Fx.QueryMargin, _query);
                for (int k = 0; k < _query.Count; k++)
                {
                    var e = _query[k];
                    if (!e.Alive || Set1Fx.Contains(b.Hits, e)) continue;
                    Vector2 d = e.Position - b.Center;
                    float reach = radius + e.HurtRadius;
                    if (d.sqrMagnitude > reach * reach) continue;
                    b.Hits.Add(new PoolHandle<EnemyUnit>(e));
                    Hit(e, b.Damage, d.sqrMagnitude > 1e-6f ? d : Vector2.up, b.Knockback);
                }
                if (b.Age >= duration)
                {
                    b.Hits.Clear();
                    _blasts.RemoveAt(i);
                    _freeBlasts.Push(b);
                }
            }
        }

        public override void OnRemoved()
        {
            _removed = true;
            _flying.Clear();
            _blasts.Clear();
            _freeBlasts.Clear();
            _pending = 0;
        }
    }
}
