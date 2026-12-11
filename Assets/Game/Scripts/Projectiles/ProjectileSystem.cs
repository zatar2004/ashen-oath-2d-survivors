using System;
using System.Collections.Generic;
using AshenOath.Abilities;
using AshenOath.Combat;
using AshenOath.Data;
using AshenOath.Enemies;
using AshenOath.Gameplay;
using AshenOath.Utilities;
using AshenOath.VFX;
using UnityEngine;

namespace AshenOath.Projectiles
{
    /// <summary>Which side an attack belongs to: enemy attacks hurt the player, player attacks hurt enemies.</summary>
    public enum Team { Enemy, Player }

    public enum ProjectileEndReason { Hit, Expired, Cancelled }

    /// <summary>Passed to <see cref="ProjectileParams.OnHit"/> for every target a projectile damages.</summary>
    public struct ProjectileHitInfo
    {
        public ProjectileHandle Projectile;
        public Vector2 Position;
        public Vector2 Direction;
        /// <summary>The enemy hit (player projectiles); null when the player was hit.</summary>
        public EnemyUnit Enemy;
        public bool HitPlayer;
        /// <summary>Health removed from the player (enemy projectiles).</summary>
        public float PlayerDamage;
        /// <summary>Result of the enemy hit (player projectiles).</summary>
        public DamageResult Result;
        public AbilityInstance Owner;
    }

    /// <summary>Passed to <see cref="ProjectileParams.OnEnd"/> exactly once, when the projectile leaves play.</summary>
    public struct ProjectileEndInfo
    {
        public ProjectileHandle Projectile;
        public Vector2 Position;
        public ProjectileEndReason Reason;
        public int Hits;
        public AbilityInstance Owner;
    }

    /// <summary>
    /// Everything needed to launch one straight projectile. Positions are on the ground plane (the
    /// same plane as unit feet, where all hit tests happen); the sprite is drawn
    /// <see cref="StartHeight"/> above it, blending to <see cref="EndHeight"/> over the first units of flight.
    /// </summary>
    public struct ProjectileParams
    {
        public Team Team;
        public Vector2 Origin;
        public Vector2 Direction;
        public float Speed;
        public float Damage;
        public float Knockback;
        /// <summary>Seconds before the projectile expires (default 4).</summary>
        public float Lifetime;
        /// <summary>Optional travel limit in units (0 = lifetime only).</summary>
        public float MaxDistance;
        public float Radius;
        /// <summary>Extra targets it may pass through (0 = stops at the first hit). Each target is hit at most once.</summary>
        public int Pierce;
        public float SpinDegreesPerSecond;
        public bool AlignToVelocity;
        public Sprite Sprite;
        public float VisualScale;
        /// <summary>Sprite tint; leave default (transparent black) for white, or the placeholder tint without a sprite.</summary>
        public Color Tint;
        public float StartHeight;
        public float EndHeight;
        /// <summary>Owning ability for damage statistics (player projectiles); null for enemies.</summary>
        public AbilityInstance Owner;
        public AudioCue HitSound;
        public Action<ProjectileHitInfo> OnHit;
        public Action<ProjectileEndInfo> OnEnd;

        public static ProjectileParams FromSpec(ProjectileSpec spec, Team team, Vector2 origin, Vector2 direction)
        {
            var p = new ProjectileParams
            {
                Team = team,
                Origin = origin,
                Direction = direction,
                Speed = 6f,
                Damage = 5f,
                Lifetime = 4f,
                Radius = 0.18f,
                AlignToVelocity = true,
                VisualScale = 1f,
                StartHeight = 0.6f,
                EndHeight = 0.6f,
            };
            if (spec != null)
            {
                p.Speed = spec.speed;
                p.Damage = spec.damage;
                p.Lifetime = spec.lifetime;
                p.Radius = spec.radius;
                p.Pierce = spec.pierce;
                p.SpinDegreesPerSecond = spec.spinDegreesPerSecond;
                p.AlignToVelocity = spec.alignToVelocity;
                p.Sprite = spec.sprite;
                p.VisualScale = spec.visualScale;
                p.HitSound = spec.hitSound;
            }
            return p;
        }
    }

    /// <summary>
    /// Weak reference to a live projectile. It becomes invalid as soon as the projectile hits its
    /// last target, expires or is cancelled, even before the object goes back to its pool.
    /// </summary>
    public readonly struct ProjectileHandle
    {
        readonly Projectile _projectile;
        readonly int _generation;

        internal ProjectileHandle(Projectile projectile)
        {
            _projectile = projectile;
            _generation = projectile?.Generation ?? 0;
        }

        public bool IsValid => _projectile != null && _projectile.InUse && _projectile.Generation == _generation && !_projectile.Consumed;
        /// <summary>The live projectile (for steering, e.g. homing weapons), or null.</summary>
        public Projectile Target => IsValid ? _projectile : null;
        public Vector2 Position => IsValid ? _projectile.Position : Vector2.zero;
    }

    /// <summary>Simulation state of one projectile. Pooled; every field is reset on spawn.</summary>
    public sealed class Projectile : IPoolable
    {
        public bool InUse { get; set; }
        public int Generation { get; set; }

        public ProjectileParams Params;
        public Vector2 Position;
        public Vector2 Velocity;
        public float Age;
        public float Travelled;
        public float Angle;
        public int PierceLeft;
        public int Hits;
        /// <summary>Set the moment the projectile reaches its terminal state; it can never deal damage afterwards.</summary>
        public bool Consumed { get; internal set; }

        internal readonly List<PoolHandle<EnemyUnit>> HitTargets = new List<PoolHandle<EnemyUnit>>(4);
        internal SpriteRenderer Renderer;

        public const float HeightBlendDistance = 2.5f;

        public float Height => Mathf.Lerp(Params.StartHeight, Params.EndHeight, Mathf.Clamp01(Travelled / HeightBlendDistance));
        public Vector2 VisualPosition => Position + new Vector2(0f, Height);

        internal bool AlreadyHit(EnemyUnit e)
        {
            for (int i = 0; i < HitTargets.Count; i++)
            {
                var h = HitTargets[i];
                if (h.Target == e && h.Generation == e.Generation) return true;
            }
            return false;
        }
    }

    /// <summary>
    /// Pooled straight projectiles for both teams. Enemy projectiles hit the player through
    /// DamageService.DamagePlayer; player projectiles hit enemies found through the spatial hash
    /// and DamageService.DamageEnemy, each target at most once per projectile (pierce counts extra
    /// targets). Collision is swept along each step so fast projectiles cannot tunnel. A projectile
    /// has exactly one terminal transition (hit / expired / cancelled): it stops dealing damage
    /// at that moment and is returned to the pool exactly once at the end of the step.
    /// </summary>
    public sealed class ProjectileSystem : IRunSystem, IRunView, IRunDisposable
    {
        /// <summary>Projectiles this far from the player are removed (they can no longer matter).</summary>
        public const float CullDistance = 40f;
        /// <summary>Drawn above actors in the Actors layer so attacks are never hidden behind bodies.</summary>
        public const int SortingOrder = 40;

        readonly RunContext _ctx;
        readonly Transform _root;
        readonly ObjectPool<Projectile> _pool;
        readonly List<Projectile> _active = new List<Projectile>(256);
        readonly List<SpriteRenderer> _renderers = new List<SpriteRenderer>(256);
        readonly List<EnemyUnit> _query = new List<EnemyUnit>(32);
        readonly List<EnemyUnit> _candidates = new List<EnemyUnit>(16);
        readonly List<float> _candidateKeys = new List<float>(16);
        int _consumedPending;

        public int Order => SystemOrder.Projectiles;
        public int ActiveCount => _active.Count - _consumedPending;
        public int PoolCreated => _pool.Created;
        public int DoubleReleaseCount => _pool.DoubleReleaseCount;

        public ProjectileSystem(RunContext ctx, Transform worldRoot)
        {
            _ctx = ctx;
            _root = new GameObject("Projectiles").transform;
            _root.SetParent(worldRoot, false);
            _pool = new ObjectPool<Projectile>(() => new Projectile());
        }

        // Spawning -----------------------------------------------------------------------------

        public ProjectileHandle Spawn(in ProjectileParams prm)
        {
            var p = _pool.Get();
            p.Params = prm;
            Vector2 dir = CombatMath.Direction(prm.Direction, Vector2.right);
            p.Params.Direction = dir;
            p.Params.Speed = Mathf.Max(0f, prm.Speed);
            p.Params.Lifetime = prm.Lifetime > 0f ? prm.Lifetime : 4f;
            p.Params.Radius = Mathf.Max(0.01f, prm.Radius);
            p.Params.VisualScale = prm.VisualScale > 0f ? prm.VisualScale : 1f;
            p.Position = prm.Origin;
            p.Velocity = dir * p.Params.Speed;
            p.Age = 0f;
            p.Travelled = 0f;
            p.Angle = prm.AlignToVelocity ? CombatMath.Angle(dir) : 0f;
            p.PierceLeft = Mathf.Max(0, prm.Pierce);
            p.Hits = 0;
            p.Consumed = false;
            p.HitTargets.Clear();

            if (p.Renderer == null)
            {
                p.Renderer = CombatRender.Create(_root, "Projectile", SortingLayers.Actors, SortingOrder, _ctx.Config.art.spriteMaterial);
                _renderers.Add(p.Renderer);
            }
            var sr = p.Renderer;
            sr.sprite = FallbackSprites.Resolve(prm.Sprite, FallbackShape.Bolt, prm.Team == Team.Enemy ? "enemy projectile" : "player projectile");
            Color tint = prm.Tint.a > 0f ? prm.Tint : (prm.Sprite != null ? Color.white : CombatColors.ProjectileFallback(prm.Team));
            p.Params.Tint = tint;
            sr.color = tint;
            Place(p);
            sr.gameObject.SetActive(true);
            _active.Add(p);
            return new ProjectileHandle(p);
        }

        public ProjectileHandle SpawnFromSpec(ProjectileSpec spec, Team team, Vector2 origin, Vector2 direction,
                                              float startHeight = 0.6f, float endHeight = 0.6f, AbilityInstance owner = null)
        {
            var prm = ProjectileParams.FromSpec(spec, team, origin, direction);
            prm.StartHeight = startHeight;
            prm.EndHeight = endHeight;
            prm.Owner = owner;
            return Spawn(prm);
        }

        /// <summary>
        /// Symmetric fan of <paramref name="count"/> projectiles across <paramref name="spreadDegrees"/>
        /// centred on the template's direction (the reference's skewed fan is fixed: angles are
        /// -spread/2 … +spread/2 in count-1 equal steps). All start from the template's origin.
        /// </summary>
        public int SpawnFan(in ProjectileParams template, int count, float spreadDegrees)
        {
            count = Mathf.Max(1, count);
            Vector2 dir = CombatMath.Direction(template.Direction, Vector2.right);
            var prm = template;
            for (int i = 0; i < count; i++)
            {
                float angle = count == 1 ? 0f : -spreadDegrees * 0.5f + spreadDegrees * i / (count - 1);
                prm.Direction = CombatMath.Rotate(dir, angle);
                Spawn(prm);
            }
            return count;
        }

        /// <summary>Full ring of <paramref name="count"/> projectiles, the first at <paramref name="startAngle"/> degrees.</summary>
        public int SpawnRing(in ProjectileParams template, int count, float startAngle)
        {
            count = Mathf.Max(1, count);
            var prm = template;
            for (int i = 0; i < count; i++)
            {
                prm.Direction = CombatMath.FromAngle(startAngle + 360f * i / count);
                Spawn(prm);
            }
            return count;
        }

        /// <summary>Removes a projectile without a hit. Returns false if the handle was already invalid.</summary>
        public bool Cancel(ProjectileHandle handle)
        {
            var p = handle.Target;
            if (p == null) return false;
            Consume(p, ProjectileEndReason.Cancelled);
            return true;
        }

        // Simulation ---------------------------------------------------------------------------

        public void Tick(float dt)
        {
            var player = _ctx.Player;
            int count = _active.Count;   // projectiles spawned by hit callbacks start next step
            for (int i = 0; i < count; i++)
            {
                var p = _active[i];
                if (p.Consumed) continue;

                p.Age += dt;
                Vector2 from = p.Position;
                Vector2 step = p.Velocity * dt;
                Vector2 to = from + step;
                p.Position = to;
                p.Travelled += step.magnitude;
                if (p.Params.AlignToVelocity)
                {
                    if (p.Velocity.sqrMagnitude > 1e-6f) p.Angle = CombatMath.Angle(p.Velocity);
                }
                else p.Angle += p.Params.SpinDegreesPerSecond * dt;

                if (p.Params.Team == Team.Enemy) TryHitPlayer(p, from, to);
                else HitEnemies(p, from, to);
                if (p.Consumed) continue;

                bool expired = p.Age >= p.Params.Lifetime
                               || (p.Params.MaxDistance > 0f && p.Travelled >= p.Params.MaxDistance)
                               || (p.Position - player.Position).sqrMagnitude > CullDistance * CullDistance;
                if (expired) Consume(p, ProjectileEndReason.Expired);
            }
            Compact();
        }

        void TryHitPlayer(Projectile p, Vector2 from, Vector2 to)
        {
            var pl = _ctx.Player;
            if (pl == null || !pl.Alive) return;
            float r = p.Params.Radius + pl.HurtRadius;
            if (CombatMath.SegmentPointDistanceSq(from, to, pl.Position) > r * r) return;

            float applied = _ctx.Damage.DamagePlayer(p.Params.Damage, p.Position);
            p.Hits++;
            if (p.Params.HitSound != null) _ctx.Get<IRunAudio>()?.Play(p.Params.HitSound, pl.Position);
            p.Params.OnHit?.Invoke(new ProjectileHitInfo
            {
                Projectile = new ProjectileHandle(p),
                Position = p.Position,
                Direction = p.Params.Direction,
                HitPlayer = true,
                PlayerDamage = applied,
                Owner = p.Params.Owner,
            });
            Consume(p, ProjectileEndReason.Hit);
        }

        void HitEnemies(Projectile p, Vector2 from, Vector2 to)
        {
            Vector2 mid = (from + to) * 0.5f;
            float half = (to - from).magnitude * 0.5f;
            _query.Clear();
            _ctx.Enemies.QueryCircle(mid, half + p.Params.Radius, _query);
            if (_query.Count == 0) return;

            // Precise swept test, then order by distance along the sweep so pierce spends itself on
            // the nearest targets first.
            _candidates.Clear();
            _candidateKeys.Clear();
            for (int i = 0; i < _query.Count; i++)
            {
                var e = _query[i];
                if (!e.Alive || p.AlreadyHit(e)) continue;
                float r = p.Params.Radius + e.HurtRadius;
                if (CombatMath.SegmentPointDistanceSq(from, to, e.Position) > r * r) continue;
                float key = CombatMath.SegmentParam(from, to, e.Position);
                int at = _candidateKeys.Count;
                while (at > 0 && _candidateKeys[at - 1] > key) at--;
                _candidates.Insert(at, e);
                _candidateKeys.Insert(at, key);
            }

            Vector2 dir = p.Params.Direction;
            for (int i = 0; i < _candidates.Count && !p.Consumed; i++)
            {
                var e = _candidates[i];
                if (!e.Alive) continue;
                p.HitTargets.Add(new PoolHandle<EnemyUnit>(e));
                var result = _ctx.Damage.DamageEnemy(e, p.Params.Damage, p.Params.Owner, dir, p.Params.Knockback);
                p.Hits++;
                if (p.Params.HitSound != null) _ctx.Get<IRunAudio>()?.Play(p.Params.HitSound, e.Position);
                p.Params.OnHit?.Invoke(new ProjectileHitInfo
                {
                    Projectile = new ProjectileHandle(p),
                    Position = e.Position,
                    Direction = dir,
                    Enemy = e,
                    Result = result,
                    Owner = p.Params.Owner,
                });
                if (p.Consumed) break;   // the callback may cancel it
                if (p.PierceLeft <= 0) Consume(p, ProjectileEndReason.Hit);
                else p.PierceLeft--;
            }
        }

        /// <summary>The single terminal transition. Idempotent; the pool release happens in Compact.</summary>
        void Consume(Projectile p, ProjectileEndReason reason)
        {
            if (p.Consumed) return;
            p.Consumed = true;
            _consumedPending++;
            if (p.Renderer != null) p.Renderer.gameObject.SetActive(false);

            var vfx = _ctx.Get<VfxService>();
            if (vfx != null)
            {
                Vector2 at = p.VisualPosition;
                if (reason == ProjectileEndReason.Hit)
                    vfx.Burst(at, CombatColors.Impact(p.Params.Team), 4, 2.5f, 0.18f, 0.22f);
                else if (reason == ProjectileEndReason.Expired && p.Renderer != null && p.Renderer.sprite != null &&
                         (p.Position - _ctx.Player.Position).sqrMagnitude < CullDistance * CullDistance)
                    vfx.Spawn(p.Renderer.sprite, at, p.Angle, p.Params.VisualScale, p.Params.VisualScale * 0.5f, 0.12f,
                              p.Params.Tint, SortingLayers.Actors);
            }

            var onEnd = p.Params.OnEnd;
            onEnd?.Invoke(new ProjectileEndInfo
            {
                Projectile = new ProjectileHandle(p),   // already invalid: identifies, never resurrects
                Position = p.Position,
                Reason = reason,
                Hits = p.Hits,
                Owner = p.Params.Owner,
            });
        }

        void Compact()
        {
            if (_consumedPending == 0) return;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var p = _active[i];
                if (!p.Consumed) continue;
                int last = _active.Count - 1;
                _active[i] = _active[last];
                _active.RemoveAt(last);
                p.Params = default;         // drop callbacks, sprites and owner references
                p.HitTargets.Clear();
                _pool.Release(p);
            }
            _consumedPending = 0;
        }

        // Views --------------------------------------------------------------------------------

        void Place(Projectile p)
        {
            var t = p.Renderer.transform;
            t.SetPositionAndRotation(p.VisualPosition, Quaternion.Euler(0f, 0f, p.Angle));
            float s = p.Params.VisualScale;
            t.localScale = new Vector3(s, s, 1f);
        }

        public void SyncViews(float frameDelta)
        {
            for (int i = 0; i < _active.Count; i++)
            {
                var p = _active[i];
                if (!p.Consumed) Place(p);
            }
        }

        public void DisposeRun()
        {
            for (int i = 0; i < _active.Count; i++)
            {
                var p = _active[i];
                p.Consumed = true;
                p.Params = default;
            }
            _active.Clear();
            _consumedPending = 0;
            foreach (var r in _renderers) if (r != null) UnityEngine.Object.Destroy(r.gameObject);
            _renderers.Clear();
            if (_root != null) UnityEngine.Object.Destroy(_root.gameObject);
        }
    }
}
