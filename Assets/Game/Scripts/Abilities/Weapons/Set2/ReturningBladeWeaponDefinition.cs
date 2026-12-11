using System.Collections.Generic;
using AshenOath.Data;
using AshenOath.Enemies;
using AshenOath.Projectiles;
using AshenOath.VFX;
using UnityEngine;

namespace AshenOath.Abilities.Weapons.Set2
{
    /// <summary>
    /// Returning blade weapons (reference Boomerang / Machete / Lightsword family): Returning
    /// Hatchet, Crescent Falchion and Sunforged Blade are three assets of this definition with
    /// their own numbers and presentation. Each blade flies out the full range toward a random
    /// enemy in range (or a random direction), then back to the hero; pierce is unlimited and a
    /// target can be hit again after the re-hit interval. Knockback applies on the outbound leg.
    ///
    /// Global stats: Damage, Cooldown and extra projectiles as usual; Area scales the hit radius
    /// and the blade's size; Projectile speed shortens the flight time (same range, faster blade).
    /// </summary>
    [CreateAssetMenu(menuName = "Ashen Oath/Abilities/Returning Blade Weapon")]
    public sealed class ReturningBladeWeaponDefinition : AbilityDefinition
    {
        [Header("Per level")]
        public LeveledFloat damage = new LeveledFloat(10f, 20f, 40f, 80f, 160f);
        public LeveledFloat cooldown = new LeveledFloat(2f);
        [Tooltip("Outward distance in units; also the radius in which targets are chosen.")]
        public LeveledFloat range = new LeveledFloat(6.2f);
        [Tooltip("Seconds for the full out-and-back flight.")]
        public LeveledFloat flightTime = new LeveledFloat(2f);
        public LeveledInt blades = new LeveledInt(1);
        public LeveledFloat knockback = new LeveledFloat(0f);

        [Header("Volley")]
        [Tooltip("Fanned: all blades leave together, spread across fanSpreadDegrees. Otherwise one after another.")]
        public bool fanned;
        public float fanSpreadDegrees = 36f;
        [Tooltip("Seconds between blades (sequential) or after the fan (fanned).")]
        public float throwInterval = 0.5f;

        [Header("Blade")]
        public float rehitInterval = 0.2f;
        public float hitRadius = 0.35f;
        public float visualWidth = 0.7f;
        public float spinDegreesPerSecond = 720f;
        public float height = 0.55f;
        public Sprite bladeSprite;
        [Tooltip("Sprite tint; alpha 0 keeps the default (white, or the team colour for the placeholder).")]
        public Color tint = new Color(0f, 0f, 0f, 0f);

        [Header("Glow trail (additive)")]
        public bool glowTrail;
        [Tooltip("Trail sprite; falls back to the shared glow sprite.")]
        public Sprite trailSprite;
        public Color trailColor = new Color(1f, 0.78f, 0.35f, 0.8f);
        public float trailInterval = 0.035f;
        public float trailLife = 0.22f;
        public float trailWidth = 0.7f;

        public override AbilityInstance CreateInstance() => new ReturningBladeWeaponInstance();

        public override void DescribeLevel(int level, List<StatLine> lines)
        {
            lines.Add(new StatLine(StatKeys.Damage, damage.At(level), StatFormat.Number));
            lines.Add(new StatLine(StatKeys.Cooldown, cooldown.At(level), StatFormat.Seconds));
            lines.Add(new StatLine(StatKeys.Range, range.At(level), StatFormat.Units));
            lines.Add(new StatLine(StatKeys.Amount, blades.At(level), StatFormat.Count));
            if (knockback.At(level) > 0f) lines.Add(new StatLine(StatKeys.Knockback, knockback.At(level), StatFormat.Number));
        }
    }

    public sealed class ReturningBladeWeaponInstance : BurstWeaponInstance
    {
        readonly List<EnemyUnit> _scratch = new List<EnemyUnit>(32);
        readonly List<ReturningHandle> _live = new List<ReturningHandle>(8);
        readonly List<float> _trailTimers = new List<float>(8);

        ReturningBladeWeaponDefinition Def => (ReturningBladeWeaponDefinition)Definition;

        int BladeCount => ProjectileCount(Def.blades.At(Level));

        protected override int VolleySize => Def.fanned ? 1 : BladeCount;
        protected override float BaseCooldown => Def.cooldown.At(Level);
        protected override float ShotInterval => Def.throwInterval;

        protected override void FireShot(int index, int count)
        {
            var system = Ctx.Get<ReturningSystem>();
            if (system == null) return;
            var p = Ctx.Player;
            float range = Def.range.At(Level);
            Vector2 aim = Set2Targeting.AimDirection(Ctx, p.Position, range, _scratch);

            var prm = new ReturningBladeParams
            {
                Team = Team.Player,
                ReturnToPlayer = true,
                Origin = p.Position,
                Direction = aim,
                OutwardDistance = range,
                FlightTime = Def.flightTime.At(Level) / Mathf.Max(0.1f, Ctx.PlayerStats.ProjectileSpeedMultiplier),
                Damage = Damage(Def.damage.At(Level)),
                Radius = Area(Def.hitRadius),
                RehitInterval = Def.rehitInterval,
                Knockback = Def.knockback.At(Level),
                SpinDegreesPerSecond = Def.spinDegreesPerSecond * (p.FacingSign < 0f ? 1f : -1f),
                Sprite = Def.bladeSprite,
                VisualScale = Set2Targeting.ScaleFor(Def.bladeSprite, FallbackShape.Crescent, Area(Def.visualWidth)),
                Tint = Def.tint,
                Height = Def.height,
                Owner = this,
                HitSound = Definition.impactSound,
            };

            if (Def.fanned)
            {
                int blades = BladeCount;
                for (int i = 0; i < blades; i++)
                {
                    float angle = blades == 1 ? 0f : -Def.fanSpreadDegrees * 0.5f + Def.fanSpreadDegrees * i / (blades - 1);
                    prm.Direction = CombatMath.Rotate(aim, angle);
                    Track(system.Throw(prm));
                }
            }
            else
            {
                Track(system.Throw(prm));
            }

            if (index == 0)
            {
                p.TriggerAttackAnimation(0.32f);
                PlayActivate();
            }
        }

        void Track(ReturningHandle handle)
        {
            if (!handle.IsValid) return;
            _live.Add(handle);
            _trailTimers.Add(0f);
        }

        protected override void OnTick(float dt)
        {
            var vfx = Def.glowTrail ? Ctx.Get<VfxService>() : null;
            Sprite trail = null;
            if (vfx != null) trail = Def.trailSprite != null ? Def.trailSprite : Ctx.Config.art.glow;

            for (int i = _live.Count - 1; i >= 0; i--)
            {
                var blade = _live[i].Target;
                if (blade == null)
                {
                    _live.RemoveAt(i);
                    _trailTimers.RemoveAt(i);
                    continue;
                }
                if (trail == null) continue;
                float t = _trailTimers[i] - dt;
                if (t <= 0f)
                {
                    t += Mathf.Max(0.01f, Def.trailInterval);
                    if (t < 0f) t = 0f;
                    float presence = Mathf.Max(0.2f, blade.VisualPresence);
                    float s = CombatRender.ScaleForWidth(trail, Area(Def.trailWidth) * presence);
                    Vector2 at = blade.Position + new Vector2(0f, blade.Params.Height);
                    vfx.Spawn(trail, at, blade.Angle, s, s * 0.35f, Def.trailLife, Def.trailColor,
                              SortingLayers.AirFX, additive: true, fade: VfxService.FadeCurve.Linear);
                }
                _trailTimers[i] = t;
            }
        }

        protected override void Release()
        {
            if (CanCancelLiveObjects)
            {
                var system = Ctx.Get<ReturningSystem>();
                if (system != null)
                    for (int i = 0; i < _live.Count; i++) system.Cancel(_live[i]);
            }
            _live.Clear();
            _trailTimers.Clear();
        }
    }
}
