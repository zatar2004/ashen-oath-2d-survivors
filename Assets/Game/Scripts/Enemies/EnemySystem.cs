using System;
using System.Collections.Generic;
using AshenOath.Data;
using AshenOath.Gameplay;
using AshenOath.Utilities;
using AshenOath.World;
using UnityEngine;

namespace AshenOath.Enemies
{
    /// <summary>Decides how one enemy family moves and attacks. Stateless: all state lives on EnemyUnit.</summary>
    public interface IEnemyBrain
    {
        void OnSpawn(EnemyUnit e, RunContext ctx);
        void Tick(EnemyUnit e, float dt, RunContext ctx);
    }

    /// <summary>
    /// Owns every enemy and boss: pooling, brains, movement with knockback, separation, contact
    /// damage (for every family, including returning-weapon enemies), damage-over-time statuses,
    /// death and recycling. The spatial hash is rebuilt each step from current positions.
    /// </summary>
    public sealed class EnemySystem : IRunSystem, IRunView, IRunDisposable
    {
        public const float DeathDuration = 0.6f;
        public const float BossDeathDuration = 1.6f;

        readonly RunContext _ctx;
        readonly ObjectPool<EnemyUnit> _pool;
        readonly List<EnemyUnit> _active = new List<EnemyUnit>(512);
        readonly List<EnemyUnit> _query = new List<EnemyUnit>(64);
        readonly Dictionary<EnemyFamily, IEnemyBrain> _brains = new Dictionary<EnemyFamily, IEnemyBrain>();
        readonly EnemyViewFactory _views;

        public readonly SpatialHash<EnemyUnit> Spatial = new SpatialHash<EnemyUnit>(2f);
        /// <summary>Brain used for bosses (installed by the boss director).</summary>
        public IEnemyBrain BossBrain;
        /// <summary>Provides a fresh off-screen position for enemies left far behind (installed by the wave director).</summary>
        public Func<Vector2> RelocationPoint;
        public float RelocateDistance = 24f;

        public int Order => SystemOrder.Enemies;
        public IReadOnlyList<EnemyUnit> Active => _active;
        public int AliveCount { get; private set; }
        public int TotalSpawned { get; private set; }
        public int PoolCreated => _pool.Created;

        public EnemySystem(RunContext ctx, EnemyViewFactory views)
        {
            _ctx = ctx;
            _views = views;
            _pool = new ObjectPool<EnemyUnit>(() => new EnemyUnit(), prewarm: 64);
            _brains[EnemyFamily.Melee] = new MeleeBrain();
        }

        public void RegisterBrain(EnemyFamily family, IEnemyBrain brain) => _brains[family] = brain;

        public EnemyUnit Spawn(EnemyDefinition def, Vector2 position, float maxHealth)
        {
            var e = _pool.Get();
            e.ResetForSpawn(def, position, maxHealth);
            e.View = _views?.Acquire(def.rig, def.visualScale, def.strideScale, def.moveSpeed);
            e.View?.Bind(e);
            _active.Add(e);
            AliveCount++;
            TotalSpawned++;
            if (_brains.TryGetValue(def.family, out var brain)) brain.OnSpawn(e, _ctx);
            return e;
        }

        public EnemyUnit SpawnBoss(BossDefinition def, Vector2 position, float maxHealth)
        {
            var e = _pool.Get();
            e.ResetForBoss(def, position, maxHealth);
            e.View = _views?.Acquire(def.rig, def.visualScale, 1f, def.moveSpeed);
            e.View?.Bind(e);
            _active.Add(e);
            AliveCount++;
            BossBrain?.OnSpawn(e, _ctx);
            _ctx.RaiseBossSpawned(def, e);
            return e;
        }

        /// <summary>
        /// Starts the death of an enemy. Kill statistics and loot happen only for kills by the player;
        /// cleanup (end of run, relocation) never counts as a kill.
        /// </summary>
        public void Kill(EnemyUnit e, bool killedByPlayer)
        {
            if (e == null || !e.Alive) return;
            e.Alive = false;
            e.Dying = true;
            e.KilledByPlayer = killedByPlayer;
            e.DeathTimer = e.IsBoss ? BossDeathDuration : DeathDuration;
            e.Statuses.Clear();
            e.AttackAnimTimer = 0f;     // never blend a cut-off attack pose into the death animation
            e.Knockback *= 0.35f;
            AliveCount--;
            if (killedByPlayer)
            {
                _ctx.Stats.Kills++;
                _ctx.RaiseEnemyKilled(e);
                if (e.IsBoss)
                {
                    _ctx.Stats.BossesDefeated++;
                    _ctx.RaiseBossKilled(e.BossDefinition, e);
                }
            }
        }

        public void Tick(float dt)
        {
            var player = _ctx.Player;

            Spatial.Clear();
            for (int i = 0; i < _active.Count; i++)
                if (_active[i].Alive) Spatial.Insert(_active[i]);

            for (int i = 0; i < _active.Count; i++)
            {
                var e = _active[i];
                if (!e.Alive) continue;

                if (e.FlashTimer > -1f) e.FlashTimer -= dt;
                if (e.HitReactTimer > 0f) e.HitReactTimer -= dt;
                if (e.AttackAnimTimer > 0f) e.AttackAnimTimer -= dt;
                if (e.ContactTimer > 0f) e.ContactTimer -= dt;

                TickStatuses(e, dt);
                if (!e.Alive) continue;

                if (e.IsBoss) BossBrain?.Tick(e, dt, _ctx);
                else if (_brains.TryGetValue(e.Definition.family, out var brain)) brain.Tick(e, dt, _ctx);
                if (!e.Alive) continue;

                e.Position += (e.MoveVelocity + e.Knockback) * dt;
                e.Knockback *= Mathf.Exp(-_ctx.Combat.knockbackDecay * dt);
                if (e.Knockback.sqrMagnitude < 0.0004f) e.Knockback = Vector2.zero;
                if (Mathf.Abs(e.MoveVelocity.x) > 0.05f) e.FacingSign = Mathf.Sign(e.MoveVelocity.x);

                // Contact damage: every family, per-attacker cooldown, simulation time.
                if (player.Alive && e.ContactDamage > 0f)
                {
                    float reach = e.BodyRadius + player.HurtRadius + e.ContactRange;
                    if ((player.Position - e.Position).sqrMagnitude <= reach * reach && e.ContactTimer <= 0f)
                    {
                        _ctx.Damage.DamagePlayer(e.ContactDamage, e.Position);
                        e.ContactTimer = e.ContactCooldown;
                        if (e.AttackAnimTimer <= 0f) e.TriggerAttackAnimation(0.35f);
                    }
                }

                if (!e.IsBoss && RelocationPoint != null &&
                    (e.Position - player.Position).sqrMagnitude > RelocateDistance * RelocateDistance)
                {
                    e.Position = RelocationPoint();
                    e.Knockback = Vector2.zero;
                }
            }

            Separate();

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var e = _active[i];
                if (!e.Dying) continue;
                e.Position += e.Knockback * dt;
                e.Knockback *= Mathf.Exp(-_ctx.Combat.knockbackDecay * dt);
                e.DeathTimer -= dt;
                if (e.DeathTimer <= 0f) Recycle(i);
            }
        }

        void TickStatuses(EnemyUnit e, float dt)
        {
            for (int s = e.Statuses.Count - 1; s >= 0 && e.Alive; s--)
            {
                var st = e.Statuses[s];
                st.Remaining -= dt;
                st.TickTimer -= dt;
                bool expired = false;
                while (st.TickTimer <= 0f && e.Alive)
                {
                    st.TickTimer += Mathf.Max(0.05f, st.TickInterval);
                    _ctx.Damage.DamageEnemy(e, st.DamagePerTick, st.Source, Vector2.zero, 0f);
                    if (st.Remaining <= 0f) { expired = true; break; }
                }
                if (!e.Alive) return;     // the kill cleared the list
                if (expired || st.Remaining <= 0f) e.Statuses.RemoveAt(s);
                else e.Statuses[s] = st;
            }
        }

        /// <summary>Applies or refreshes a damage-over-time status (one per kind and source ability).</summary>
        public void ApplyStatus(EnemyUnit e, StatusEffect effect)
        {
            if (e == null || !e.Alive) return;
            for (int i = 0; i < e.Statuses.Count; i++)
            {
                var s = e.Statuses[i];
                if (s.Kind == effect.Kind && s.Source == effect.Source)
                {
                    s.Remaining = Mathf.Max(s.Remaining, effect.Remaining);
                    s.DamagePerTick = Mathf.Max(s.DamagePerTick, effect.DamagePerTick);
                    e.Statuses[i] = s;
                    return;
                }
            }
            if (effect.TickTimer <= 0f) effect.TickTimer = effect.TickInterval;
            e.Statuses.Add(effect);
        }

        void Separate()
        {
            for (int i = 0; i < _active.Count; i++)
            {
                var a = _active[i];
                if (!a.Alive) continue;
                _query.Clear();
                Spatial.QueryCircle(a.Position, a.BodyRadius, _query);
                Vector2 push = Vector2.zero;
                for (int j = 0; j < _query.Count; j++)
                {
                    var b = _query[j];
                    if (b == a) continue;
                    Vector2 d = a.Position - b.Position;
                    float minDist = a.BodyRadius + b.BodyRadius;
                    float sq = d.sqrMagnitude;
                    if (sq >= minDist * minDist) continue;
                    float dist = Mathf.Sqrt(sq);
                    Vector2 n = dist > 1e-4f ? d / dist : new Vector2((i & 1) == 0 ? 1f : -1f, 0.3f);
                    float weight = b.IsBoss && !a.IsBoss ? 1f : (a.IsBoss ? 0.1f : 0.5f);
                    push += n * (minDist - dist) * weight;
                }
                if (push.sqrMagnitude > 0f)
                {
                    float max = a.BodyRadius * 0.5f;
                    if (push.sqrMagnitude > max * max) push = push.normalized * max;
                    a.Position += push;
                }
            }
        }

        void Recycle(int index)
        {
            var e = _active[index];
            int last = _active.Count - 1;
            _active[index] = _active[last];
            _active.RemoveAt(last);
            if (e.View != null) _views.Release(e.View);
            e.View = null;
            e.Dying = false;
            _pool.Release(e);
        }

        public void QueryCircle(Vector2 center, float radius, List<EnemyUnit> results) => Spatial.QueryCircle(center, radius, results);

        public EnemyUnit Nearest(Vector2 center, float maxDistance) => Spatial.Nearest(center, maxDistance, e => e.Alive);

        /// <summary>Living enemies inside the camera view (for the bomb consumable).</summary>
        public void CollectVisible(Rect viewRect, List<EnemyUnit> results)
        {
            for (int i = 0; i < _active.Count; i++)
            {
                var e = _active[i];
                if (e.Alive && viewRect.Contains(e.Position)) results.Add(e);
            }
        }

        public void SyncViews(float frameDelta)
        {
            for (int i = 0; i < _active.Count; i++) _active[i].View?.Sync(frameDelta);
        }

        public void DisposeRun()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var e = _active[i];
                if (e.Alive) Kill(e, killedByPlayer: false);
                Recycle(i);
            }
            _views?.DestroyAll();
        }
    }

    /// <summary>Melee family: walk straight at the player; contact damage is handled by the system.</summary>
    public sealed class MeleeBrain : IEnemyBrain
    {
        public void OnSpawn(EnemyUnit e, RunContext ctx) { }

        public void Tick(EnemyUnit e, float dt, RunContext ctx)
        {
            Vector2 to = ctx.Player.Position - e.Position;
            float dist = to.magnitude;
            float stop = e.BodyRadius + ctx.Player.BodyRadius * 0.5f;
            if (dist <= stop || dist < 1e-4f) { e.MoveVelocity = Vector2.zero; return; }
            e.MoveVelocity = to / dist * (e.MoveSpeed * e.SlowFactor);
        }
    }
}
