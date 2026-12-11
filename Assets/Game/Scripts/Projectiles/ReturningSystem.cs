using System.Collections.Generic;
using AshenOath.Abilities;
using AshenOath.Data;
using AshenOath.Enemies;
using AshenOath.Gameplay;
using AshenOath.Utilities;
using UnityEngine;

namespace AshenOath.Projectiles
{
    /// <summary>
    /// A blade that flies out to <see cref="OutwardDistance"/> and back to its thrower in exactly
    /// <see cref="FlightTime"/> seconds (half out, half back - the parameter is honoured, reference
    /// defect 8). It damages on contact and may hit the same target again after
    /// <see cref="RehitInterval"/>.
    /// </summary>
    public struct ReturningBladeParams
    {
        public Team Team;
        /// <summary>Enemy thrower to return to; if it dies the blade returns to where it last stood.</summary>
        public EnemyUnit Thrower;
        /// <summary>Player weapons: return to the hero instead of an enemy thrower.</summary>
        public bool ReturnToPlayer;
        public Vector2 Origin;
        public Vector2 Direction;
        public float OutwardDistance;
        public float FlightTime;
        public float Damage;
        public float Radius;
        public float RehitInterval;
        public float Knockback;
        public float SpinDegreesPerSecond;
        public Sprite Sprite;
        public float VisualScale;
        public Color Tint;
        public float Height;
        public AbilityInstance Owner;
        public AudioCue HitSound;
    }

    public readonly struct ReturningHandle
    {
        readonly ReturningBlade _blade;
        readonly int _generation;

        internal ReturningHandle(ReturningBlade b)
        {
            _blade = b;
            _generation = b?.Generation ?? 0;
        }

        public bool IsValid => _blade != null && _blade.InUse && _blade.Generation == _generation && !_blade.Consumed;
        public ReturningBlade Target => IsValid ? _blade : null;
    }

    /// <summary>Simulation state of one returning blade. Pooled; every field is reset on throw.</summary>
    public sealed class ReturningBlade : IPoolable
    {
        public bool InUse { get; set; }
        public int Generation { get; set; }

        public ReturningBladeParams Params;
        public PoolHandle<EnemyUnit> Thrower;
        public Vector2 Position;
        public Vector2 Apex;
        public Vector2 LastReturnPoint;
        public float Age;
        public float Angle;
        public float PlayerRehitTimer;
        public bool Consumed { get; internal set; }

        internal readonly List<PoolHandle<EnemyUnit>> HitTargets = new List<PoolHandle<EnemyUnit>>(8);
        internal readonly List<float> HitTimes = new List<float>(8);
        internal SpriteRenderer Renderer;

        public bool Returning => Age >= Params.FlightTime * 0.5f;

        /// <summary>Scale 0 → 1 over the first 20 % of the outbound leg and 1 → 0 over the last 20 % of the return.</summary>
        public float VisualPresence
        {
            get
            {
                float t = Params.FlightTime > 0f ? Mathf.Clamp01(Age / Params.FlightTime) : 1f;
                return Mathf.Clamp01(Mathf.Min(t / 0.1f, (1f - t) / 0.1f));
            }
        }
    }

    /// <summary>
    /// Returning blades for both teams (Crescent Reavers now, the player's returning weapons later).
    /// Outbound: ease-out from the release point to the apex; return: ease-in from the apex to the
    /// thrower's live position. Collision is swept per step; each target can be hit again only after
    /// the re-hit interval.
    /// </summary>
    public sealed class ReturningSystem : IRunSystem, IRunView, IRunDisposable
    {
        public const int SortingOrder = 42;

        readonly RunContext _ctx;
        readonly Transform _root;
        readonly ObjectPool<ReturningBlade> _pool;
        readonly List<ReturningBlade> _active = new List<ReturningBlade>(32);
        readonly List<SpriteRenderer> _renderers = new List<SpriteRenderer>(32);
        readonly List<EnemyUnit> _query = new List<EnemyUnit>(32);
        int _consumedPending;

        public int Order => SystemOrder.Projectiles + 10;
        public int ActiveCount => _active.Count - _consumedPending;

        public ReturningSystem(RunContext ctx, Transform worldRoot)
        {
            _ctx = ctx;
            _root = new GameObject("ReturningBlades").transform;
            _root.SetParent(worldRoot, false);
            _pool = new ObjectPool<ReturningBlade>(() => new ReturningBlade());
        }

        public ReturningHandle Throw(in ReturningBladeParams prm)
        {
            var b = _pool.Get();
            b.Params = prm;
            Vector2 dir = CombatMath.Direction(prm.Direction, Vector2.right);
            b.Params.Direction = dir;
            b.Params.FlightTime = Mathf.Max(0.1f, prm.FlightTime);
            b.Params.Radius = Mathf.Max(0.05f, prm.Radius);
            b.Params.RehitInterval = Mathf.Max(0.05f, prm.RehitInterval);
            b.Params.VisualScale = prm.VisualScale > 0f ? prm.VisualScale : 1f;
            b.Params.Thrower = null;   // never keep a raw reference to a pooled enemy
            b.Thrower = prm.Thrower != null ? new PoolHandle<EnemyUnit>(prm.Thrower) : default;
            b.Position = prm.Origin;
            b.Apex = prm.Origin + dir * Mathf.Max(0f, prm.OutwardDistance);
            b.LastReturnPoint = prm.Thrower != null ? prm.Thrower.Position : prm.Origin;
            b.Age = 0f;
            b.Angle = 0f;
            b.PlayerRehitTimer = 0f;
            b.Consumed = false;
            b.HitTargets.Clear();
            b.HitTimes.Clear();

            if (b.Renderer == null)
            {
                b.Renderer = CombatRender.Create(_root, "ReturningBlade", SortingLayers.Actors, SortingOrder, _ctx.Config.art.spriteMaterial);
                _renderers.Add(b.Renderer);
            }
            b.Renderer.sprite = FallbackSprites.Resolve(prm.Sprite, FallbackShape.Crescent, prm.Team == Team.Enemy ? "enemy returning blade" : "player returning blade");
            Color tint = prm.Tint.a > 0f ? prm.Tint : (prm.Sprite != null ? Color.white : CombatColors.ProjectileFallback(prm.Team));
            b.Params.Tint = tint;
            b.Renderer.color = tint;
            b.Renderer.gameObject.SetActive(true);
            _active.Add(b);
            Place(b);
            return new ReturningHandle(b);
        }

        public bool Cancel(ReturningHandle handle)
        {
            var b = handle.Target;
            if (b == null) return false;
            Consume(b);
            return true;
        }

        Vector2 ReturnPoint(ReturningBlade b)
        {
            if (b.Params.ReturnToPlayer) b.LastReturnPoint = _ctx.Player.Position;
            else if (b.Thrower.IsValid && b.Thrower.Target.Alive) b.LastReturnPoint = b.Thrower.Target.Position;
            return b.LastReturnPoint;
        }

        public void Tick(float dt)
        {
            int count = _active.Count;
            for (int i = 0; i < count; i++)
            {
                var b = _active[i];
                if (b.Consumed) continue;

                b.Age += dt;
                b.Angle += b.Params.SpinDegreesPerSecond * dt;
                if (b.PlayerRehitTimer > 0f) b.PlayerRehitTimer -= dt;

                float half = b.Params.FlightTime * 0.5f;
                Vector2 from = b.Position;
                Vector2 to;
                bool done = false;
                if (b.Age < half)
                {
                    to = Vector2.Lerp(b.Params.Origin, b.Apex, CombatMath.EaseOutQuad(b.Age / half));
                }
                else
                {
                    float t = (b.Age - half) / half;
                    to = Vector2.Lerp(b.Apex, ReturnPoint(b), CombatMath.EaseInQuad(t));
                    done = t >= 1f;
                }
                b.Position = to;

                if (b.Params.Team == Team.Enemy) TryHitPlayer(b, from, to);
                else HitEnemies(b, from, to);

                if (done) Consume(b);
            }
            Compact();
        }

        void TryHitPlayer(ReturningBlade b, Vector2 from, Vector2 to)
        {
            var pl = _ctx.Player;
            if (pl == null || !pl.Alive || b.PlayerRehitTimer > 0f || b.Params.Damage <= 0f) return;
            float r = b.Params.Radius + pl.HurtRadius;
            if (CombatMath.SegmentPointDistanceSq(from, to, pl.Position) > r * r) return;
            _ctx.Damage.DamagePlayer(b.Params.Damage, b.Position);
            b.PlayerRehitTimer = b.Params.RehitInterval;
            if (b.Params.HitSound != null) _ctx.Get<IRunAudio>()?.Play(b.Params.HitSound, pl.Position);
        }

        void HitEnemies(ReturningBlade b, Vector2 from, Vector2 to)
        {
            if (b.Params.Damage <= 0f) return;
            float now = b.Age;
            Vector2 mid = (from + to) * 0.5f;
            float half = (to - from).magnitude * 0.5f;
            _query.Clear();
            _ctx.Enemies.QueryCircle(mid, half + b.Params.Radius, _query);
            Vector2 dir = CombatMath.Direction(to - from, b.Params.Direction);
            for (int i = 0; i < _query.Count; i++)
            {
                var e = _query[i];
                if (!e.Alive) continue;
                float r = b.Params.Radius + e.HurtRadius;
                if (CombatMath.SegmentPointDistanceSq(from, to, e.Position) > r * r) continue;
                int slot = FindHit(b, e);
                if (slot >= 0 && now < b.HitTimes[slot]) continue;
                if (slot >= 0) b.HitTimes[slot] = now + b.Params.RehitInterval;
                else
                {
                    b.HitTargets.Add(new PoolHandle<EnemyUnit>(e));
                    b.HitTimes.Add(now + b.Params.RehitInterval);
                }
                // knockback only on the outbound leg (reference behaviour)
                float kb = b.Returning ? 0f : b.Params.Knockback;
                _ctx.Damage.DamageEnemy(e, b.Params.Damage, b.Params.Owner, dir, kb);
                if (b.Params.HitSound != null) _ctx.Get<IRunAudio>()?.Play(b.Params.HitSound, e.Position);
            }
        }

        static int FindHit(ReturningBlade b, EnemyUnit e)
        {
            for (int i = 0; i < b.HitTargets.Count; i++)
            {
                var h = b.HitTargets[i];
                if (h.Target == e && h.Generation == e.Generation) return i;
            }
            return -1;
        }

        void Consume(ReturningBlade b)
        {
            if (b.Consumed) return;
            b.Consumed = true;
            _consumedPending++;
            if (b.Renderer != null) b.Renderer.gameObject.SetActive(false);
        }

        void Compact()
        {
            if (_consumedPending == 0) return;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var b = _active[i];
                if (!b.Consumed) continue;
                int last = _active.Count - 1;
                _active[i] = _active[last];
                _active.RemoveAt(last);
                b.Params = default;
                b.Thrower = default;
                b.HitTargets.Clear();
                b.HitTimes.Clear();
                _pool.Release(b);
            }
            _consumedPending = 0;
        }

        void Place(ReturningBlade b)
        {
            var tr = b.Renderer.transform;
            tr.SetPositionAndRotation(b.Position + new Vector2(0f, b.Params.Height), Quaternion.Euler(0f, 0f, b.Angle));
            float s = b.Params.VisualScale * Mathf.Max(0.05f, b.VisualPresence);
            tr.localScale = new Vector3(s, s, 1f);
        }

        public void SyncViews(float frameDelta)
        {
            for (int i = 0; i < _active.Count; i++)
            {
                var b = _active[i];
                if (!b.Consumed) Place(b);
            }
        }

        public void DisposeRun()
        {
            _active.Clear();
            _consumedPending = 0;
            foreach (var r in _renderers) if (r != null) Object.Destroy(r.gameObject);
            _renderers.Clear();
            if (_root != null) Object.Destroy(_root.gameObject);
        }
    }
}
