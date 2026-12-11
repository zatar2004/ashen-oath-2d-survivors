using System;
using System.Collections.Generic;
using AshenOath.Data;
using AshenOath.Enemies;
using AshenOath.Projectiles;
using UnityEngine;

namespace AshenOath.Abilities.Weapons.Set2
{
    /// <summary>
    /// Alchemical Shatterflask (reference Grenade): lobs flasks at spots near enemies; each lands
    /// after exactly <see cref="flightTime"/> seconds and bursts into a ring of fragments that stop
    /// at the first enemy they hit. Extra projectiles add one flask AND one fragment per flask,
    /// like the reference (both counts were projectile counts there).
    /// </summary>
    [CreateAssetMenu(menuName = "Ashen Oath/Abilities/Shatterflask")]
    public sealed class ShatterflaskDefinition : AbilityDefinition
    {
        [Header("Per level")]
        [Tooltip("Damage of each fragment.")]
        public LeveledFloat damage = new LeveledFloat(10f, 15f, 22.5f, 33.75f, 50.625f);
        public LeveledInt flasks = new LeveledInt(1, 2, 3, 4, 5);
        public LeveledInt fragments = new LeveledInt(6, 7, 8, 9, 10);
        public LeveledFloat cooldown = new LeveledFloat(3f);
        public LeveledFloat knockback = new LeveledFloat(3.5f);

        [Header("Throw")]
        [Tooltip("Seconds between flasks of one volley.")]
        public float throwInterval = 0.25f;
        [Tooltip("Enemies within this distance of the hero are targeted; otherwise a random spot in it.")]
        public float throwRadius = 7.5f;
        public float maxThrowDistance = 9f;
        [Tooltip("Random scatter around the targeted enemy.")]
        public float targetScatter = 0.6f;
        [Tooltip("Exact seconds from release to landing.")]
        public float flightTime = 1.1f;
        public float arcHeight = 1.8f;
        public float releaseHeight = 0.7f;
        public float flaskWidth = 0.5f;
        public float flaskSpinDegreesPerSecond = 540f;
        public Sprite flaskSprite;

        [Header("Fragments")]
        public float fragmentSpeed = 5f;
        [Tooltip("Travel distance of a fragment before it fades (scaled by Area).")]
        public float fragmentRange = 4f;
        public float fragmentRadius = 0.2f;
        public float fragmentWidth = 0.35f;
        public float fragmentHeight = 0.35f;
        public Sprite fragmentSprite;

        public override AbilityInstance CreateInstance() => new ShatterflaskInstance();

        public override void DescribeLevel(int level, List<StatLine> lines)
        {
            lines.Add(new StatLine(StatKeys.Damage, damage.At(level), StatFormat.Number));
            lines.Add(new StatLine(StatKeys.Amount, flasks.At(level), StatFormat.Count));
            lines.Add(new StatLine(StatKeys.Fragments, fragments.At(level), StatFormat.Count));
            lines.Add(new StatLine(StatKeys.Cooldown, cooldown.At(level), StatFormat.Seconds));
            lines.Add(new StatLine(StatKeys.Knockback, knockback.At(level), StatFormat.Number));
        }
    }

    public sealed class ShatterflaskInstance : BurstWeaponInstance
    {
        readonly List<EnemyUnit> _scratch = new List<EnemyUnit>(32);
        Action<ThrownLandingInfo> _onLand;

        ShatterflaskDefinition Def => (ShatterflaskDefinition)Definition;

        protected override int VolleySize => ProjectileCount(Def.flasks.At(Level));
        protected override float BaseCooldown => Def.cooldown.At(Level);
        protected override float ShotInterval => Def.throwInterval;

        protected override void OnAcquired() { _onLand = OnFlaskLanded; }

        protected override void FireShot(int index, int count)
        {
            var thrown = Ctx.Get<ThrownSystem>();
            if (thrown == null) return;
            var p = Ctx.Player;
            Vector2 to = Set2Targeting.ThrowPoint(Ctx, p.Position, Def.throwRadius, Def.maxThrowDistance, Def.targetScatter, _scratch);
            thrown.Throw(new ThrownParams
            {
                Team = Team.Player,
                From = p.Position,
                To = to,
                StartHeight = Def.releaseHeight,
                FlightTime = Def.flightTime,
                ArcHeight = Def.arcHeight,
                Sprite = Def.flaskSprite,
                VisualScale = Set2Targeting.ScaleFor(Def.flaskSprite, FallbackShape.Disc, Def.flaskWidth),
                SpinDegreesPerSecond = Def.flaskSpinDegreesPerSecond * (Ctx.Rng.Chance(0.5f) ? 1f : -1f),
                Owner = this,
                LandSound = Definition.impactSound,
                OnLand = _onLand,
            });
            if (index == 0)
            {
                p.TriggerAttackAnimation(0.3f);
                PlayActivate();
            }
        }

        void OnFlaskLanded(ThrownLandingInfo info)
        {
            if (Removed) return;
            var projectiles = Ctx.Get<ProjectileSystem>();
            if (projectiles == null) return;

            int count = ProjectileCount(Def.fragments.At(Level));
            float speed = Mathf.Max(0.1f, ProjectileSpeed(Def.fragmentSpeed));
            float range = Mathf.Max(0.2f, Area(Def.fragmentRange));
            var prm = new ProjectileParams
            {
                Team = Team.Player,
                Origin = info.Position,
                Direction = Vector2.up,
                Speed = speed,
                Damage = Damage(Def.damage.At(Level)),
                Knockback = Def.knockback.At(Level),
                MaxDistance = range,
                Lifetime = range / speed + 0.25f,
                Radius = Def.fragmentRadius,
                Pierce = 0,
                AlignToVelocity = true,
                Sprite = Def.fragmentSprite,
                VisualScale = Set2Targeting.ScaleFor(Def.fragmentSprite, FallbackShape.Bolt, Def.fragmentWidth),
                StartHeight = Def.fragmentHeight,
                EndHeight = Def.fragmentHeight,
                Owner = this,
                HitSound = Definition.impactSound,
            };
            // first fragment straight up, like the reference ring
            projectiles.SpawnRing(prm, count, 90f);
        }

        protected override void Release()
        {
            // Flasks still in the air resolve through OnFlaskLanded, which now returns early;
            // fragments are owned and pooled by the ProjectileSystem.
            _onLand = null;
        }
    }
}
