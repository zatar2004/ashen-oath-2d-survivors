using System.Collections.Generic;
using AshenOath.Data;
using AshenOath.Enemies;
using AshenOath.Gameplay;
using AshenOath.VFX;
using UnityEngine;

namespace AshenOath.Abilities.Weapons
{
    /// <summary>
    /// Oathsteel Thrust: a repeating horizontal melee thrust in the hero's facing direction
    /// (left or right). Every enemy inside the thrust rectangle is hit once per thrust.
    /// </summary>
    [CreateAssetMenu(menuName = "Ashen Oath/Abilities/Thrust Weapon")]
    public sealed class ThrustWeaponDefinition : AbilityDefinition
    {
        public LeveledFloat damage = new LeveledFloat(10f);
        public LeveledFloat cooldown = new LeveledFloat(1.3f);
        [Tooltip("Reach of the thrust in units, from the hero's centre.")]
        public LeveledFloat length = new LeveledFloat(2.6f);
        public LeveledFloat width = new LeveledFloat(0.7f);
        public LeveledFloat knockback = new LeveledFloat(3f);
        [Tooltip("Thrusts per attack sequence; the second and later alternate sides.")]
        public LeveledInt thrusts = new LeveledInt(1);
        public float sequenceInterval = 0.12f;
        public float heightOffset = 0.55f;
        public Sprite effectSprite;
        [Tooltip("Native length of the effect sprite in units at scale 1.")]
        public float effectNativeLength = 2.5f;

        public override AbilityInstance CreateInstance() => new ThrustWeaponInstance();

        public override void DescribeLevel(int level, List<StatLine> lines)
        {
            lines.Add(new StatLine(StatKeys.Damage, damage.At(level), StatFormat.Number));
            lines.Add(new StatLine(StatKeys.Cooldown, cooldown.At(level), StatFormat.Seconds));
            lines.Add(new StatLine(StatKeys.Range, length.At(level), StatFormat.Units));
            if (thrusts.At(level) > 1) lines.Add(new StatLine(StatKeys.Amount, thrusts.At(level), StatFormat.Count));
            lines.Add(new StatLine(StatKeys.Knockback, knockback.At(level), StatFormat.Number));
        }
    }

    public sealed class ThrustWeaponInstance : AbilityInstance
    {
        readonly List<EnemyUnit> _hits = new List<EnemyUnit>(32);
        float _timer = 0.4f;
        int _pending;
        float _sequenceTimer;
        float _sequenceSide;

        ThrustWeaponDefinition Def => (ThrustWeaponDefinition)Definition;

        public override void Tick(float dt)
        {
            _timer -= dt;
            if (_timer <= 0f && _pending == 0)
            {
                _pending = Mathf.Max(1, Def.thrusts.At(Level));
                _sequenceTimer = 0f;
                _sequenceSide = Ctx.Player.FacingSign;
                _timer += Cooldown(Def.cooldown.At(Level));
                if (_timer < 0f) _timer = 0f;
            }
            if (_pending > 0)
            {
                _sequenceTimer -= dt;
                if (_sequenceTimer <= 0f)
                {
                    int index = Mathf.Max(1, Def.thrusts.At(Level)) - _pending;
                    float side = index == 0 ? Ctx.Player.FacingSign : (index % 2 == 1 ? -_sequenceSide : _sequenceSide);
                    PerformThrust(side);
                    _pending--;
                    _sequenceTimer = Def.sequenceInterval;
                }
            }
        }

        void PerformThrust(float side)
        {
            var p = Ctx.Player;
            float len = Area(Def.length.At(Level));
            float wid = Area(Def.width.At(Level));
            Vector2 dir = new Vector2(side, 0f);
            Vector2 origin = p.Position + new Vector2(0f, Def.heightOffset);
            Vector2 center = origin + dir * (len * 0.5f);

            _hits.Clear();
            float queryRadius = Mathf.Sqrt(len * len + wid * wid) * 0.5f;
            Ctx.Enemies.QueryCircle(center, queryRadius, _hits);
            float dmg = Damage(Def.damage.At(Level));
            float kb = Def.knockback.At(Level);
            Vector2 half = new Vector2(len * 0.5f, wid * 0.5f);
            for (int i = 0; i < _hits.Count; i++)
            {
                var e = _hits[i];
                if (!e.Alive) continue;
                Vector2 aim = e.Position + new Vector2(0f, e.AimHeight * 0.5f);
                if (!CircleOverlapsBox(aim, e.HurtRadius, center, half)) continue;
                Hit(e, dmg, dir, kb);
            }

            p.TriggerAttackAnimation(0.38f);
            PlayActivate();
            var vfx = Ctx.Get<VfxService>();
            if (vfx != null && Def.effectSprite != null)
            {
                float scaleX = len / Mathf.Max(0.1f, Def.effectNativeLength);
                vfx.SpawnStretch(Def.effectSprite, origin, side, scaleX, Mathf.Max(0.6f, wid / 0.7f), 0.18f);
            }
        }

        static bool CircleOverlapsBox(Vector2 c, float r, Vector2 boxCenter, Vector2 half)
        {
            Vector2 d = c - boxCenter;
            Vector2 closest = new Vector2(Mathf.Clamp(d.x, -half.x, half.x), Mathf.Clamp(d.y, -half.y, half.y));
            return (d - closest).sqrMagnitude <= r * r;
        }
    }
}
