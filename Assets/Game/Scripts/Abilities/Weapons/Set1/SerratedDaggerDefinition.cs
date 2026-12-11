using System.Collections.Generic;
using AshenOath.Data;
using AshenOath.Enemies;
using AshenOath.Projectiles;
using AshenOath.VFX;
using UnityEngine;

namespace AshenOath.Abilities.Weapons
{
    /// <summary>
    /// Serrated Dagger (reference "Dagger"): a quick short stab toward the nearest enemy (or the
    /// facing direction) that hits every enemy in a narrow strip once and makes them bleed.
    /// <para>Design decisions (differences from the reference):</para>
    /// <list type="bullet">
    /// <item>Bleed uses the shared status system: one bleed per enemy from this weapon, refreshed
    /// (longest remaining time, strongest tick) by every stab instead of stacking without limit.
    /// The reference's unlimited stacking and per-hit death listeners (bugs 6, 7) are gone; the
    /// enemy system clears statuses on death, so a dead enemy never takes or reports bleed damage.</item>
    /// <item>The global damage multiplier also scales bleed (in the reference Damage+ skipped it),
    /// so the Whetstone helps every part of the weapon. Toggle with <see cref="bleedUsesDamageMultiplier"/>.</item>
    /// <item>Tick count = RoundToInt(duration × rate) as in the reference, stored directly as
    /// <see cref="bleedTicks"/>; the status lasts exactly that many intervals.</item>
    /// </list>
    /// </summary>
    [CreateAssetMenu(menuName = "Ashen Oath/Abilities/Serrated Dagger")]
    public sealed class SerratedDaggerDefinition : AbilityDefinition
    {
        [Header("Stab")]
        public LeveledFloat damage = new LeveledFloat(10f);
        [Tooltip("Seconds between stabs (reference cooldown 0.5 + stab 0.25).")]
        public LeveledFloat cooldown = new LeveledFloat(0.75f);
        [Tooltip("Reach of the stab from the hero's feet, in units.")]
        public LeveledFloat reach = new LeveledFloat(3.5f);
        [Tooltip("Width of the stab strip in units.")]
        public LeveledFloat width = new LeveledFloat(0.62f);
        public LeveledFloat knockback = new LeveledFloat(2.1f);
        [Tooltip("The strip starts this far from the hero (reference stabOffset 0.3 × 2.49).")]
        public float startOffset = 0.75f;
        [Tooltip("Enemies farther than this are not used for aiming (the stab then follows the facing).")]
        public float targetRange = 6f;

        [Header("Bleed")]
        [Tooltip("Damage per bleed tick.")]
        public LeveledFloat bleedDamage = new LeveledFloat(5f, 10f, 20f, 40f, 80f);
        [Tooltip("Seconds between bleed ticks (1 / reference bleedRate).")]
        public LeveledFloat bleedInterval = new LeveledFloat(0.667f, 0.533f, 0.427f, 0.341f, 0.273f);
        [Tooltip("Number of bleed ticks per stab (reference RoundToInt(duration × rate)).")]
        public LeveledInt bleedTicks = new LeveledInt(4, 7, 10, 15, 23);
        public bool bleedUsesDamageMultiplier = true;

        [Header("Presentation")]
        public Sprite effectSprite;
        public Color effectTint = Color.white;
        public float heightOffset = 0.55f;
        public float attackAnimation = 0.3f;

        public override AbilityInstance CreateInstance() => new SerratedDaggerInstance();

        public float BleedDurationAt(int level) => bleedTicks.At(level) * bleedInterval.At(level);

        public override void DescribeLevel(int level, List<StatLine> lines)
        {
            lines.Add(new StatLine(StatKeys.Damage, damage.At(level), StatFormat.Number));
            lines.Add(new StatLine(StatKeys.Cooldown, cooldown.At(level), StatFormat.Seconds));
            lines.Add(new StatLine(StatKeys.Range, reach.At(level), StatFormat.Units));
            lines.Add(new StatLine(StatKeys.Knockback, knockback.At(level), StatFormat.Number));
            lines.Add(new StatLine(StatKeys.BleedDamage, bleedDamage.At(level), StatFormat.Number));
            lines.Add(new StatLine(Set1StatKeys.BleedInterval, bleedInterval.At(level), StatFormat.Seconds));
            lines.Add(new StatLine(Set1StatKeys.BleedDuration, BleedDurationAt(level), StatFormat.Seconds));
        }
    }

    public sealed class SerratedDaggerInstance : AbilityInstance
    {
        readonly List<EnemyUnit> _query = new List<EnemyUnit>(32);
        float _timer = 0.1f;   // the reference attacks on the first frame after acquisition

        SerratedDaggerDefinition Def => (SerratedDaggerDefinition)Definition;

        public override void Tick(float dt)
        {
            _timer -= dt;
            if (_timer > 0f) return;
            Stab();
            _timer += Cooldown(Def.cooldown.At(Level));
            if (_timer < 0f) _timer = 0f;
        }

        void Stab()
        {
            var p = Ctx.Player;
            Vector2 origin = p.Position;
            float reach = Area(Def.reach.At(Level));
            float halfWidth = Area(Def.width.At(Level)) * 0.5f;
            float start = Mathf.Min(Def.startOffset, reach * 0.5f);
            Vector2 dir = Set1Fx.AimDirection(Ctx, origin, Mathf.Max(Def.targetRange, reach + 1f), out _);

            float dmg = Damage(Def.damage.At(Level));
            float kb = Def.knockback.At(Level);
            float bleedPerTick = Def.bleedDamage.At(Level);
            if (Def.bleedUsesDamageMultiplier) bleedPerTick = Damage(bleedPerTick);
            float interval = Mathf.Max(0.05f, Def.bleedInterval.At(Level));
            int ticks = Mathf.Max(0, Def.bleedTicks.At(Level));

            _query.Clear();
            Vector2 mid = origin + dir * ((start + reach) * 0.5f);
            Ctx.Enemies.QueryCircle(mid, (reach - start) * 0.5f + halfWidth + Set1Fx.QueryMargin, _query);
            for (int i = 0; i < _query.Count; i++)
            {
                var e = _query[i];
                if (!e.Alive) continue;
                Vector2 d = e.Position - origin;
                float along = Vector2.Dot(d, dir);
                float across = Mathf.Abs(d.x * dir.y - d.y * dir.x);
                float r = e.HurtRadius;
                if (along < start - r || along > reach + r || across > halfWidth + r) continue;

                Hit(e, dmg, dir, kb);
                if (!e.Alive || ticks <= 0 || bleedPerTick <= 0f) continue;   // killed by the stab: no bleed
                Ctx.Enemies.ApplyStatus(e, new StatusEffect
                {
                    Kind = StatusKind.Bleed,
                    DamagePerTick = bleedPerTick,
                    TickInterval = interval,
                    TickTimer = interval,
                    // A hair over ticks × interval so the last tick lands before the status expires.
                    Remaining = interval * (ticks + 0.05f),
                    Source = this,
                });
            }

            p.TriggerAttackAnimation(Def.attackAnimation);
            PlayActivate();

            var vfx = Ctx.Get<VfxService>();
            if (vfx != null)
            {
                var sprite = FallbackSprites.Resolve(Def.effectSprite, FallbackShape.Bolt, "serrated dagger stab");
                Color tint = Def.effectSprite != null ? Def.effectTint : new Color(0.85f, 0.88f, 0.95f, 1f);
                Vector2 visualOrigin = origin + new Vector2(0f, Def.heightOffset) + dir * (start * 0.5f);
                Set1Fx.SpawnAlong(vfx, sprite, visualOrigin, dir, reach - start * 0.5f, 0.16f, tint);
            }
        }
    }
}
