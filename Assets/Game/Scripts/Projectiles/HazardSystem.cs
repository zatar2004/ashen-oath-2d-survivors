using System.Collections.Generic;
using AshenOath.Abilities;
using AshenOath.Bosses;
using AshenOath.Data;
using AshenOath.Enemies;
using AshenOath.Gameplay;
using AshenOath.Utilities;
using UnityEngine;

namespace AshenOath.Projectiles
{
    /// <summary>Parameters of one lingering ground area (plague puddle, gravity well, Greek fire...).</summary>
    public struct HazardParams
    {
        public Team Team;
        public Vector2 Center;
        public float Radius;
        /// <summary>Seconds the area stays harmful after arming.</summary>
        public float Duration;
        public float TickInterval;
        public float DamagePerTick;
        /// <summary>Units per second pulling targets toward the centre (0 = no pull).</summary>
        public float PullStrength;
        /// <summary>Targets closer than this to the centre are no longer pulled (prevents jitter).</summary>
        public float PullCutoff;
        /// <summary>Pull the player (default for enemy hazards).</summary>
        public bool PullsPlayer;
        /// <summary>Pull regular enemies (default for player hazards; the reference gravity well pulls monsters too). Bosses are never pulled.</summary>
        public bool PullsEnemies;
        /// <summary>Seconds shown as a telegraph before the area becomes harmful.</summary>
        public float ArmDelay;
        /// <summary>Seconds over which the area grows to full radius after arming.</summary>
        public float GrowTime;
        public Sprite Sprite;
        /// <summary>Sprite tint (default white; the placeholder uses the team colour).</summary>
        public Color Tint;
        public float SpinDegreesPerSecond;
        /// <summary>Owning ability for damage statistics (player hazards).</summary>
        public AbilityInstance Owner;

        public static HazardParams FromSpec(HazardSpec spec, Team team, Vector2 center)
        {
            var p = new HazardParams
            {
                Team = team,
                Center = center,
                Radius = 1.2f,
                Duration = 3f,
                TickInterval = 0.5f,
                DamagePerTick = 3f,
                PullCutoff = 0.35f,
                PullsPlayer = team == Team.Enemy,
                PullsEnemies = team == Team.Player,
                GrowTime = 0.33f,
                SpinDegreesPerSecond = 40f,
            };
            if (spec != null)
            {
                p.Radius = spec.radius;
                p.Duration = spec.duration;
                p.TickInterval = spec.tickInterval;
                p.DamagePerTick = spec.damagePerTick;
                p.PullStrength = spec.pullStrength;
                p.ArmDelay = spec.armDelay;
                p.Sprite = spec.sprite;
            }
            return p;
        }
    }

    public readonly struct HazardHandle
    {
        readonly Hazard _hazard;
        readonly int _generation;

        internal HazardHandle(Hazard h)
        {
            _hazard = h;
            _generation = h?.Generation ?? 0;
        }

        public bool IsValid => _hazard != null && _hazard.InUse && _hazard.Generation == _generation && !_hazard.Consumed;
        public Hazard Target => IsValid ? _hazard : null;
    }

    /// <summary>Simulation state of one ground hazard. Pooled; every field is reset on spawn.</summary>
    public sealed class Hazard : IPoolable
    {
        public bool InUse { get; set; }
        public int Generation { get; set; }

        public HazardParams Params;
        public float ArmLeft;
        public bool Armed;
        /// <summary>Seconds since arming.</summary>
        public float ActiveAge;
        public float TickTimer;
        public float Angle;
        public bool Consumed { get; internal set; }

        internal SpriteRenderer Renderer;
        internal TelegraphHandle Telegraph;

        /// <summary>Current effective radius (grows over GrowTime after arming).</summary>
        public float CurrentRadius
        {
            get
            {
                if (!Armed) return 0f;
                float grow = Params.GrowTime > 0f ? Mathf.Clamp01(ActiveAge / Params.GrowTime) : 1f;
                return Params.Radius * grow;
            }
        }
    }

    /// <summary>
    /// Lingering ground areas for both teams: optional arm delay shown as a telegraph, then damage
    /// ticks on simulation time (each target at most once per tick) and an optional pull toward
    /// the centre. Enemy hazards hurt and pull the player; player hazards hurt enemies found through
    /// the spatial hash. Areas never damage before arming or after they end.
    /// </summary>
    public sealed class HazardSystem : IRunSystem, IRunView, IRunDisposable
    {
        const float FadeOutSeconds = 0.35f;

        readonly RunContext _ctx;
        readonly Transform _root;
        readonly ObjectPool<Hazard> _pool;
        readonly List<Hazard> _active = new List<Hazard>(32);
        readonly List<SpriteRenderer> _renderers = new List<SpriteRenderer>(32);
        readonly List<EnemyUnit> _query = new List<EnemyUnit>(64);
        int _consumedPending;

        public int Order => SystemOrder.Hazards;
        public int ActiveCount => _active.Count - _consumedPending;

        public HazardSystem(RunContext ctx, Transform worldRoot)
        {
            _ctx = ctx;
            _root = new GameObject("Hazards").transform;
            _root.SetParent(worldRoot, false);
            _pool = new ObjectPool<Hazard>(() => new Hazard());
        }

        public HazardHandle Spawn(in HazardParams prm)
        {
            var h = _pool.Get();
            h.Params = prm;
            h.Params.Radius = Mathf.Max(0.05f, prm.Radius);
            h.Params.Duration = Mathf.Max(0.05f, prm.Duration);
            h.Params.TickInterval = Mathf.Max(0.05f, prm.TickInterval);
            h.Params.PullCutoff = Mathf.Max(0f, prm.PullCutoff);
            h.ArmLeft = Mathf.Max(0f, prm.ArmDelay);
            h.Armed = false;
            h.ActiveAge = 0f;
            h.TickTimer = 0f;
            h.Angle = 0f;
            h.Consumed = false;
            h.Telegraph = default;

            if (h.Renderer == null)
            {
                h.Renderer = CombatRender.Create(_root, "Hazard", SortingLayers.GroundFX, 0, _ctx.Config.art.spriteMaterial);
                _renderers.Add(h.Renderer);
            }
            h.Renderer.sprite = FallbackSprites.Resolve(prm.Sprite, FallbackShape.Disc, prm.Team == Team.Enemy ? "enemy hazard" : "player hazard");
            h.Params.Tint = prm.Tint.a > 0f ? prm.Tint : (prm.Sprite != null ? Color.white : CombatColors.HazardFallback(prm.Team));
            h.Renderer.gameObject.SetActive(false);   // shown once armed

            if (h.ArmLeft > 0f)
                h.Telegraph = _ctx.Get<TelegraphSystem>()?.ShowCircle(prm.Center, h.Params.Radius, h.ArmLeft, prm.Team) ?? default;
            else Arm(h);

            _active.Add(h);
            return new HazardHandle(h);
        }

        public bool Cancel(HazardHandle handle)
        {
            var h = handle.Target;
            if (h == null) return false;
            Consume(h);
            return true;
        }

        void Arm(Hazard h)
        {
            h.Armed = true;
            h.ActiveAge = 0f;
            h.TickTimer = 0f;   // first damage tick on arming
            _ctx.Get<TelegraphSystem>()?.Hide(h.Telegraph, flash: true);
            h.Telegraph = default;
            h.Renderer.gameObject.SetActive(true);
        }

        public void Tick(float dt)
        {
            int count = _active.Count;
            for (int i = 0; i < count; i++)
            {
                var h = _active[i];
                if (h.Consumed) continue;

                if (!h.Armed)
                {
                    h.ArmLeft -= dt;
                    if (h.ArmLeft > 0f) continue;
                    Arm(h);
                }

                h.ActiveAge += dt;
                h.Angle += h.Params.SpinDegreesPerSecond * dt;
                float radius = h.CurrentRadius;

                h.TickTimer -= dt;
                int guard = 0;
                while (h.TickTimer <= 0f && guard++ < 4 && !h.Consumed)
                {
                    h.TickTimer += h.Params.TickInterval;
                    DamageTick(h, radius);
                }
                if (h.Params.PullStrength > 0f) Pull(h, radius, dt);

                if (h.ActiveAge >= h.Params.Duration) Consume(h);
            }
            Compact();
        }

        void DamageTick(Hazard h, float radius)
        {
            float dmg = h.Params.DamagePerTick;
            if (dmg <= 0f) return;
            if (h.Params.Team == Team.Enemy)
            {
                var pl = _ctx.Player;
                if (pl == null || !pl.Alive) return;
                float r = radius + pl.HurtRadius * 0.5f;
                if ((pl.Position - h.Params.Center).sqrMagnitude <= r * r)
                    _ctx.Damage.DamagePlayer(dmg, h.Params.Center);
            }
            else
            {
                _query.Clear();
                _ctx.Enemies.QueryCircle(h.Params.Center, radius, _query);
                for (int i = 0; i < _query.Count; i++)
                {
                    var e = _query[i];
                    if (e.Alive) _ctx.Damage.DamageEnemy(e, dmg, h.Params.Owner, Vector2.zero, 0f);
                }
            }
        }

        void Pull(Hazard h, float radius, float dt)
        {
            Vector2 c = h.Params.Center;
            float strength = h.Params.PullStrength * dt;
            float cutoff = h.Params.PullCutoff;

            if (h.Params.PullsPlayer && h.Params.Team == Team.Enemy)
            {
                var pl = _ctx.Player;
                if (pl != null && pl.Alive)
                {
                    Vector2 d = c - pl.Position;
                    float dist = d.magnitude;
                    float r = radius + pl.HurtRadius * 0.5f;
                    if (dist <= r && dist > cutoff) pl.Position += d / dist * Mathf.Min(strength, dist - cutoff);
                }
            }

            if (h.Params.PullsEnemies)
            {
                _query.Clear();
                _ctx.Enemies.QueryCircle(c, radius, _query);
                for (int i = 0; i < _query.Count; i++)
                {
                    var e = _query[i];
                    if (!e.Alive || e.IsBoss) continue;
                    Vector2 d = c - e.Position;
                    float dist = d.magnitude;
                    if (dist <= cutoff) continue;
                    float k = strength * (1f - e.KnockbackResistance);
                    e.Position += d / dist * Mathf.Min(k, dist - cutoff);
                }
            }
        }

        void Consume(Hazard h)
        {
            if (h.Consumed) return;
            h.Consumed = true;
            _consumedPending++;
            _ctx.Get<TelegraphSystem>()?.Hide(h.Telegraph);
            h.Telegraph = default;
            if (h.Renderer != null) h.Renderer.gameObject.SetActive(false);
        }

        void Compact()
        {
            if (_consumedPending == 0) return;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var h = _active[i];
                if (!h.Consumed) continue;
                int last = _active.Count - 1;
                _active[i] = _active[last];
                _active.RemoveAt(last);
                h.Params = default;
                _pool.Release(h);
            }
            _consumedPending = 0;
        }

        public void SyncViews(float frameDelta)
        {
            for (int i = 0; i < _active.Count; i++)
            {
                var h = _active[i];
                if (h.Consumed || !h.Armed) continue;
                float grow = h.Params.GrowTime > 0f ? Mathf.Clamp01(h.ActiveAge / h.Params.GrowTime) : 1f;
                float remaining = h.Params.Duration - h.ActiveAge;
                float fadeOut = Mathf.Clamp01(remaining / FadeOutSeconds);
                // the visual shrinks during the last moments, as the area closes
                float visualRadius = h.Params.Radius * grow * Mathf.Lerp(0.6f, 1f, fadeOut);
                CombatRender.PlaceCircle(h.Renderer.transform, h.Renderer.sprite, h.Params.Center, visualRadius * 2f, h.Angle);
                var c = h.Params.Tint;
                c.a *= Mathf.Min(grow, fadeOut);
                h.Renderer.color = c;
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
