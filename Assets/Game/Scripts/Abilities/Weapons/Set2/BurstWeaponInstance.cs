using System.Collections.Generic;
using AshenOath.Enemies;
using AshenOath.Gameplay;
using AshenOath.Projectiles;
using UnityEngine;

namespace AshenOath.Abilities.Weapons.Set2
{
    /// <summary>
    /// Reference timing model shared by the Set 2 weapons: a volley of <see cref="VolleySize"/> shots
    /// spaced <see cref="ShotInterval"/> apart, then the (global-multiplier) cooldown. The period is
    /// cooldown + volley duration, like the reference, and the first volley fires on the first step
    /// after acquisition.
    /// </summary>
    public abstract class BurstWeaponInstance : AbilityInstance
    {
        float _cooldownTimer;
        int _pending;
        int _volleyCount;
        float _shotTimer;

        /// <summary>True once OnRemoved ran: late callbacks (landings) must do nothing.</summary>
        protected bool Removed { get; private set; }

        /// <summary>Shots in the next volley, including global extra projectiles where they apply.</summary>
        protected abstract int VolleySize { get; }
        /// <summary>Cooldown at the current level, before the global multiplier.</summary>
        protected abstract float BaseCooldown { get; }
        protected abstract float ShotInterval { get; }
        protected abstract void FireShot(int index, int count);

        public override void Tick(float dt)
        {
            if (Removed) return;
            OnTick(dt);

            _cooldownTimer -= dt;
            if (_cooldownTimer <= 0f && _pending == 0)
            {
                _volleyCount = Mathf.Max(1, VolleySize);
                _pending = _volleyCount;
                _shotTimer = 0f;
                float interval = Mathf.Max(0f, ShotInterval);
                _cooldownTimer += Cooldown(BaseCooldown) + interval * _volleyCount;
                if (_cooldownTimer < 0f) _cooldownTimer = 0f;
            }

            if (_pending > 0)
            {
                _shotTimer -= dt;
                int guard = 0;
                while (_pending > 0 && _shotTimer <= 0f && guard++ < 64)
                {
                    int index = _volleyCount - _pending;
                    _pending--;
                    FireShot(index, _volleyCount);
                    _shotTimer += Mathf.Max(0.0001f, ShotInterval);
                    if (ShotInterval <= 0f) _shotTimer = 0f;   // zero interval: whole volley this step
                }
            }
        }

        /// <summary>Per-step work independent of firing (trails, handle pruning).</summary>
        protected virtual void OnTick(float dt) { }

        public sealed override void OnRemoved()
        {
            if (Removed) return;
            Removed = true;
            _pending = 0;
            Release();
        }

        /// <summary>Releases anything this weapon spawned that the owning systems would not.</summary>
        protected virtual void Release() { }

        /// <summary>
        /// Mid-run removal cancels live objects; at run end the owning systems are already tearing
        /// themselves down, so handles are only dropped.
        /// </summary>
        protected bool CanCancelLiveObjects => Ctx != null && Ctx.State == RunState.Playing;
    }

    /// <summary>Target selection shared by the Set 2 weapons.</summary>
    public static class Set2Targeting
    {
        /// <summary>A uniformly random living enemy whose feet are within <paramref name="radius"/>, or null.</summary>
        public static EnemyUnit RandomEnemyInRange(RunContext ctx, Vector2 center, float radius, List<EnemyUnit> scratch)
        {
            if (ctx?.Enemies == null || radius <= 0f) return null;
            scratch.Clear();
            ctx.Enemies.QueryCircle(center, radius, scratch);
            EnemyUnit chosen = null;
            int seen = 0;
            float r2 = radius * radius;
            for (int i = 0; i < scratch.Count; i++)
            {
                var e = scratch[i];
                if (e == null || !e.Alive) continue;
                if ((e.Position - center).sqrMagnitude > r2) continue;
                seen++;
                if (ctx.Rng.Range(0, seen) == 0) chosen = e;   // reservoir sampling
            }
            scratch.Clear();
            return chosen;
        }

        /// <summary>Direction toward a random enemy in range, or a random direction.</summary>
        public static Vector2 AimDirection(RunContext ctx, Vector2 origin, float radius, List<EnemyUnit> scratch)
        {
            var target = RandomEnemyInRange(ctx, origin, radius, scratch);
            if (target != null)
            {
                Vector2 d = target.Position - origin;
                if (d.sqrMagnitude > 1e-4f) return d.normalized;
            }
            return ctx.Rng.OnUnitCircle();
        }

        /// <summary>
        /// Landing point for a lobbed flask: a random enemy in range (with a little scatter), else a
        /// random point in the disc. Clamped to <paramref name="maxDistance"/> from the thrower.
        /// </summary>
        public static Vector2 ThrowPoint(RunContext ctx, Vector2 origin, float searchRadius, float maxDistance,
                                         float scatter, List<EnemyUnit> scratch)
        {
            var target = RandomEnemyInRange(ctx, origin, searchRadius, scratch);
            Vector2 point = target != null
                ? target.Position + ctx.Rng.InsideUnitCircle() * Mathf.Max(0f, scatter)
                : origin + ctx.Rng.InsideUnitCircle() * searchRadius;
            Vector2 d = point - origin;
            if (maxDistance > 0f && d.sqrMagnitude > maxDistance * maxDistance) point = origin + d.normalized * maxDistance;
            return point;
        }

        /// <summary>Uniform scale so the sprite (or the placeholder for the shape) is <paramref name="width"/> wide.</summary>
        public static float ScaleFor(Sprite sprite, FallbackShape fallback, float width)
        {
            var s = sprite != null ? sprite : FallbackSprites.Get(fallback);
            return CombatRender.ScaleForWidth(s, Mathf.Max(0.01f, width));
        }
    }
}
