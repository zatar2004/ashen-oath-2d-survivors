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
    /// Iron War Mace (reference "Bat" / SlashAbility): a heavy sweep through a 120° arc in front of
    /// the hero with strong radial knockback. Each enemy is hit at most once per swing.
    /// <para>Design decisions:</para>
    /// <list type="bullet">
    /// <item>The swing aims at the nearest enemy within reach; with nothing in reach it alternates
    /// between the facing side and the back side, and the sweep direction alternates every swing
    /// (forehand / backhand), so consecutive swings visibly come from alternating sides.</item>
    /// <item>The sweep is tested incrementally: each step covers the sector between the previous and the
    /// current swing angle (plus each target's hurt radius), so nothing is skipped at low frame rates.</item>
    /// <item>Knockback: the reference's 2 × 1.1^n converted with 7·k would exceed the global knockback
    /// cap (CombatSettings.maxKnockbackSpeed 14) at every level, making the upgrades invisible. It is
    /// rescaled to 10 → 14 so every level pushes harder. The reference never raises damage; we add a
    /// modest damage curve so upgrades matter against tougher late enemies.</item>
    /// <item>Period = cooldown + swing time (reference timing model); the cooldown passive shrinks the first term.</item>
    /// </list>
    /// </summary>
    [CreateAssetMenu(menuName = "Ashen Oath/Abilities/Iron War Mace")]
    public sealed class IronWarMaceDefinition : AbilityDefinition
    {
        public LeveledFloat damage = new LeveledFloat(10f, 12f, 14f, 17f, 20f);
        [Tooltip("Rest between swings (the swing itself adds swingTime).")]
        public LeveledFloat cooldown = new LeveledFloat(1.5f);
        [Tooltip("Duration of the sweep in seconds.")]
        public LeveledFloat swingTime = new LeveledFloat(0.6f, 0.6f, 0.55f, 0.55f, 0.5f);
        [Tooltip("Outer radius of the sweep in units (reference 1.417 × 2.49).")]
        public LeveledFloat reach = new LeveledFloat(3.5f, 3.5f, 3.7f, 3.7f, 3.9f);
        public LeveledFloat knockback = new LeveledFloat(10f, 11f, 12f, 13f, 14f);
        [Tooltip("Total sweep angle in degrees.")]
        public float arcDegrees = 120f;
        [Tooltip("Enemies closer than this to the hero's centre are behind the mace head and not hit.")]
        public float innerRadius = 0.3f;
        [Tooltip("Search radius for aiming, as a multiple of the reach.")]
        public float targetRangeFactor = 1.3f;

        [Header("Presentation")]
        [Tooltip("180° arc opening right with a centred pivot. Falls back to ArtCatalog.slashArc.")]
        public Sprite effectSprite;
        public Color effectTint = new Color(0.78f, 0.84f, 0.92f, 1f);
        public float heightOffset = 0.55f;

        public override AbilityInstance CreateInstance() => new IronWarMaceInstance();

        public override void DescribeLevel(int level, List<StatLine> lines)
        {
            lines.Add(new StatLine(StatKeys.Damage, damage.At(level), StatFormat.Number));
            lines.Add(new StatLine(StatKeys.Cooldown, cooldown.At(level) + swingTime.At(level), StatFormat.Seconds));
            lines.Add(new StatLine(StatKeys.Range, reach.At(level), StatFormat.Units));
            lines.Add(new StatLine(StatKeys.Knockback, knockback.At(level), StatFormat.Number));
        }
    }

    public sealed class IronWarMaceInstance : AbilityInstance
    {
        readonly List<EnemyUnit> _query = new List<EnemyUnit>(48);
        readonly List<PoolHandle<EnemyUnit>> _hits = new List<PoolHandle<EnemyUnit>>(32);

        float _timer = 0.1f;
        bool _swinging;
        float _swingAge;
        float _swingDuration;
        float _aimAngle;
        float _sweepSign = 1f;     // +1: from +arc/2 down to -arc/2 (clockwise, like the reference)
        float _prevAngle;
        float _sparkTimer;
        int _swingIndex;
        SpriteRenderer _arc;

        IronWarMaceDefinition Def => (IronWarMaceDefinition)Definition;

        public override void Tick(float dt)
        {
            if (_swinging)
            {
                AdvanceSwing(dt);
                return;
            }
            _timer -= dt;
            if (_timer <= 0f) StartSwing();
        }

        void StartSwing()
        {
            var p = Ctx.Player;
            float reach = Area(Def.reach.At(Level));
            Vector2 dir = Set1Fx.AimDirection(Ctx, p.Position, reach * Def.targetRangeFactor, out var target);
            if (target == null && (_swingIndex & 1) == 1) dir = -dir;   // no target: alternate front / back
            _swingIndex++;
            _sweepSign = -_sweepSign;

            _aimAngle = CombatMath.Angle(dir);
            _swingDuration = Mathf.Max(0.1f, Def.swingTime.At(Level));
            _swingAge = 0f;
            _prevAngle = SwingAngle(0f);
            _sparkTimer = 0f;
            _hits.Clear();
            _swinging = true;

            p.TriggerAttackAnimation(Mathf.Min(0.5f, _swingDuration));
            PlayActivate();
            AdvanceSwing(0f);
        }

        float SwingAngle(float f) => _aimAngle + _sweepSign * Def.arcDegrees * (0.5f - f);

        void AdvanceSwing(float dt)
        {
            _swingAge += dt;
            float f = Mathf.Clamp01(_swingAge / _swingDuration);
            float angle = SwingAngle(f);
            var p = Ctx.Player;
            Vector2 origin = p.Position;
            float reach = Area(Def.reach.At(Level));
            float inner = Def.innerRadius;
            float dmg = Damage(Def.damage.At(Level));
            float kb = Def.knockback.At(Level);

            float mid = (angle + _prevAngle) * 0.5f;
            float halfSpan = Mathf.Abs(angle - _prevAngle) * 0.5f;

            _query.Clear();
            Ctx.Enemies.QueryCircle(origin, reach + Set1Fx.QueryMargin, _query);
            for (int i = 0; i < _query.Count; i++)
            {
                var e = _query[i];
                if (!e.Alive || Set1Fx.Contains(_hits, e)) continue;
                Vector2 d = e.Position - origin;
                float dist = d.magnitude;
                float r = e.HurtRadius;
                if (dist - r > reach || dist + r < inner) continue;
                float tolerance = dist > r ? Mathf.Asin(r / dist) * Mathf.Rad2Deg : 180f;
                float enemyAngle = CombatMath.Angle(d);
                if (Mathf.Abs(Mathf.DeltaAngle(enemyAngle, mid)) > halfSpan + tolerance) continue;

                _hits.Add(new PoolHandle<EnemyUnit>(e));
                Vector2 push = dist > 1e-3f ? d / dist : CombatMath.FromAngle(angle);
                Hit(e, dmg, push, kb);
            }
            _prevAngle = angle;

            UpdateVisual(origin, reach, angle, f, dt);

            if (f >= 1f)
            {
                _swinging = false;
                if (_arc != null) _arc.gameObject.SetActive(false);
                _timer = Cooldown(Def.cooldown.At(Level));
            }
        }

        void UpdateVisual(Vector2 origin, float reach, float angle, float f, float dt)
        {
            var art = Set1Fx.Art(Ctx);
            Sprite sprite = Def.effectSprite != null ? Def.effectSprite : art?.slashArc;
            sprite = FallbackSprites.Resolve(sprite, FallbackShape.Crescent, "iron war mace arc");
            Vector2 center = origin + new Vector2(0f, Def.heightOffset);

            if (_arc == null) _arc = Set1Fx.CreateRenderer(Ctx, "IronWarMaceArc", 2);
            _arc.sprite = sprite;
            _arc.gameObject.SetActive(true);
            // The 180° arc sprite trails the mace head: rotate it so most of it lies behind the head.
            float visualAngle = angle + _sweepSign * 35f;
            float radiusAtScale1 = Mathf.Max(0.05f, sprite.bounds.extents.x);
            float s = reach / radiusAtScale1 * Mathf.Lerp(0.8f, 1f, CombatMath.EaseOutQuad(f * 2f));
            var t = _arc.transform;
            t.SetPositionAndRotation(center, Quaternion.Euler(0f, 0f, visualAngle));
            t.localScale = new Vector3(s, _sweepSign > 0f ? s : -s, 1f);   // mirror for backhand sweeps
            var c = Def.effectTint;
            c.a *= Mathf.Sin(f * Mathf.PI) * 0.9f + 0.1f;
            _arc.color = c;

            // Steel sparks trace the mace head.
            _sparkTimer -= dt;
            var vfx = Ctx.Get<VfxService>();
            if (_sparkTimer <= 0f && vfx != null && art?.impactSpark != null)
            {
                _sparkTimer = 0.05f;
                Vector2 head = center + CombatMath.FromAngle(angle) * reach * 0.92f;
                vfx.Spawn(art.impactSpark, head, angle - _sweepSign * 90f, 0.45f, 0.15f, 0.18f, Def.effectTint);
            }
        }

        public override void OnRemoved()
        {
            Set1Fx.Destroy(_arc);
            _arc = null;
            _hits.Clear();
            _swinging = false;
        }
    }
}
