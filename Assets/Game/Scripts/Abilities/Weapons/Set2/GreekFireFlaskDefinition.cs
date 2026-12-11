using System;
using System.Collections.Generic;
using AshenOath.Data;
using AshenOath.Enemies;
using AshenOath.Projectiles;
using UnityEngine;

namespace AshenOath.Abilities.Weapons.Set2
{
    /// <summary>
    /// Greek Fire Flask (reference Molotov): lobs flasks at enemies; each leaves a burning area on
    /// the ground that damages every enemy inside once per tick. Fire is a player hazard in the
    /// HazardSystem, which only damages living enemies, and DamageService only reports applied
    /// damage - so dying enemies give no statistics or lifesteal (fixes reference bug 5).
    /// </summary>
    [CreateAssetMenu(menuName = "Ashen Oath/Abilities/Greek Fire Flask")]
    public sealed class GreekFireFlaskDefinition : AbilityDefinition
    {
        [Header("Per level")]
        public LeveledFloat damagePerTick = new LeveledFloat(3f, 6f, 12f, 24f, 48f);
        public LeveledInt flasks = new LeveledInt(1, 2, 3, 4, 5);
        [Tooltip("Fire radius in units, scaled by Area.")]
        public LeveledFloat radius = new LeveledFloat(1.245f, 1.494f, 1.793f, 2.062f, 2.371f);
        [Tooltip("Seconds the fire burns.")]
        public LeveledFloat duration = new LeveledFloat(3f, 3.6f, 4.32f, 5.184f, 6.2208f);
        [Tooltip("Seconds between damage ticks.")]
        public LeveledFloat tickInterval = new LeveledFloat(0.3333f, 0.3030f, 0.2755f, 0.2504f, 0.2277f);
        public LeveledFloat cooldown = new LeveledFloat(2f);

        [Header("Throw")]
        public float throwInterval = 0.25f;
        public float throwRadius = 5f;
        public float maxThrowDistance = 7.5f;
        public float targetScatter = 0.3f;
        [Tooltip("Exact seconds from release to landing.")]
        public float flightTime = 0.9f;
        public float arcHeight = 1.4f;
        public float releaseHeight = 0.7f;
        public float flaskWidth = 0.45f;
        public float flaskSpinDegreesPerSecond = 600f;
        public Sprite flaskSprite;

        [Header("Fire")]
        public Sprite fireSprite;
        [Tooltip("Seconds over which the fire grows after landing. 0 = full size on the first tick, like the reference.")]
        public float growTime;
        public float fireSpinDegreesPerSecond = 25f;

        public override AbilityInstance CreateInstance() => new GreekFireFlaskInstance();

        public override void DescribeLevel(int level, List<StatLine> lines)
        {
            lines.Add(new StatLine(StatKeys.BurnDamage, damagePerTick.At(level), StatFormat.Number));
            lines.Add(new StatLine(StatKeys.Interval, tickInterval.At(level), StatFormat.Seconds));
            lines.Add(new StatLine(StatKeys.Amount, flasks.At(level), StatFormat.Count));
            lines.Add(new StatLine(StatKeys.Radius, radius.At(level), StatFormat.Units));
            lines.Add(new StatLine(StatKeys.Duration, duration.At(level), StatFormat.Seconds));
            lines.Add(new StatLine(StatKeys.Cooldown, cooldown.At(level), StatFormat.Seconds));
        }
    }

    public sealed class GreekFireFlaskInstance : BurstWeaponInstance
    {
        readonly List<EnemyUnit> _scratch = new List<EnemyUnit>(32);
        readonly List<HazardHandle> _fires = new List<HazardHandle>(16);
        Action<ThrownLandingInfo> _onLand;

        GreekFireFlaskDefinition Def => (GreekFireFlaskDefinition)Definition;

        protected override int VolleySize => ProjectileCount(Def.flasks.At(Level));
        protected override float BaseCooldown => Def.cooldown.At(Level);
        protected override float ShotInterval => Def.throwInterval;

        protected override void OnAcquired() { _onLand = OnFlaskLanded; }

        protected override void OnTick(float dt)
        {
            for (int i = _fires.Count - 1; i >= 0; i--)
                if (!_fires[i].IsValid) _fires.RemoveAt(i);
        }

        protected override void FireShot(int index, int count)
        {
            var thrown = Ctx.Get<ThrownSystem>();
            if (thrown == null) return;
            var p = Ctx.Player;
            Vector2 to = Set2Targeting.ThrowPoint(Ctx, p.Position, Def.throwRadius, Def.maxThrowDistance, Def.targetScatter, _scratch);

            // Values are captured at release, so an upgrade mid-flight applies from the next flask.
            var hazard = new HazardParams
            {
                Team = Team.Player,
                Center = to,
                Radius = Area(Def.radius.At(Level)),
                Duration = Def.duration.At(Level),
                TickInterval = Def.tickInterval.At(Level),
                DamagePerTick = Damage(Def.damagePerTick.At(Level)),
                PullStrength = 0f,
                PullsEnemies = false,
                PullsPlayer = false,
                ArmDelay = 0f,
                GrowTime = Mathf.Max(0f, Def.growTime),
                Sprite = Def.fireSprite,
                SpinDegreesPerSecond = Def.fireSpinDegreesPerSecond,
                Owner = this,
            };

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
                SpinDegreesPerSecond = Def.flaskSpinDegreesPerSecond,
                SpawnHazard = true,
                Hazard = hazard,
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
            if (Removed)
            {
                // removed while the flask was in the air: put the fire out at once
                if (CanCancelLiveObjects) Ctx.Get<HazardSystem>()?.Cancel(info.Hazard);
                return;
            }
            if (info.Hazard.IsValid) _fires.Add(info.Hazard);
        }

        protected override void Release()
        {
            if (CanCancelLiveObjects)
            {
                var hazards = Ctx.Get<HazardSystem>();
                if (hazards != null)
                    for (int i = 0; i < _fires.Count; i++) hazards.Cancel(_fires[i]);
            }
            _fires.Clear();
        }
    }
}
