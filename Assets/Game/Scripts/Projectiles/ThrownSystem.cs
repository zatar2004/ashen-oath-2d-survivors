using System;
using System.Collections.Generic;
using AshenOath.Abilities;
using AshenOath.Bosses;
using AshenOath.Data;
using AshenOath.Enemies;
using AshenOath.Gameplay;
using AshenOath.Utilities;
using AshenOath.VFX;
using UnityEngine;

namespace AshenOath.Projectiles
{
    /// <summary>Passed to <see cref="ThrownParams.OnLand"/> when a thrown object lands.</summary>
    public struct ThrownLandingInfo
    {
        public Vector2 Position;
        public Team Team;
        public AbilityInstance Owner;
        public HazardHandle Hazard;
    }

    /// <summary>
    /// An object lobbed from <see cref="From"/> to <see cref="To"/> in exactly <see cref="FlightTime"/>
    /// seconds (the requested time is honoured - reference defect 8). It cannot be intercepted in
    /// the air; on landing it can deal burst damage, leave a hazard and/or burst into fragments.
    /// </summary>
    public struct ThrownParams
    {
        public Team Team;
        public Vector2 From;
        public Vector2 To;
        /// <summary>Visual height above the ground at release (hand height).</summary>
        public float StartHeight;
        public float FlightTime;
        /// <summary>Peak of the visual arc above the straight line.</summary>
        public float ArcHeight;
        public Sprite Sprite;
        public float VisualScale;
        public float SpinDegreesPerSecond;
        public Color Tint;

        /// <summary>Show a landing marker (danger telegraph) that fills over the whole flight.</summary>
        public bool ShowMarker;
        public float MarkerRadius;

        public float ImpactDamage;
        public float ImpactRadius;
        public float ImpactKnockback;

        public bool SpawnHazard;
        /// <summary>Hazard left on landing; its centre is set to the landing point.</summary>
        public HazardParams Hazard;

        public int FragmentCount;
        public ProjectileSpec FragmentSpec;
        public float FragmentAngleOffset;
        public float FragmentHeight;

        public AbilityInstance Owner;
        public AudioCue LandSound;
        public Action<ThrownLandingInfo> OnLand;
    }

    /// <summary>Simulation state of one thrown object. Pooled; every field is reset on throw.</summary>
    public sealed class ThrownObject : IPoolable
    {
        public bool InUse { get; set; }
        public int Generation { get; set; }

        public ThrownParams Params;
        public float Age;
        public float Angle;
        public bool Consumed { get; internal set; }

        internal SpriteRenderer Renderer;
        internal SpriteRenderer Shadow;
        internal TelegraphHandle Marker;

        public float Progress => Params.FlightTime > 0f ? Mathf.Clamp01(Age / Params.FlightTime) : 1f;
        public Vector2 GroundPosition => Vector2.Lerp(Params.From, Params.To, Progress);
    }

    /// <summary>
    /// Lobbed objects for both teams (plague vessels, boss flasks, later the player's grenades):
    /// a parabolic arc over a fixed flight time with a landing marker, then impact damage, a hazard
    /// and/or a ring of fragments. Landing resolves exactly once.
    /// </summary>
    public sealed class ThrownSystem : IRunSystem, IRunView, IRunDisposable
    {
        public const int SortingOrder = 45;

        readonly RunContext _ctx;
        readonly Transform _root;
        readonly ObjectPool<ThrownObject> _pool;
        readonly List<ThrownObject> _active = new List<ThrownObject>(32);
        readonly List<SpriteRenderer> _renderers = new List<SpriteRenderer>(64);
        readonly List<EnemyUnit> _query = new List<EnemyUnit>(32);
        readonly ProjectileSystem _projectiles;
        readonly HazardSystem _hazards;
        int _consumedPending;

        public int Order => SystemOrder.Projectiles + 20;
        public int ActiveCount => _active.Count - _consumedPending;

        public ThrownSystem(RunContext ctx, Transform worldRoot, ProjectileSystem projectiles, HazardSystem hazards)
        {
            _ctx = ctx;
            _projectiles = projectiles;
            _hazards = hazards;
            _root = new GameObject("Thrown").transform;
            _root.SetParent(worldRoot, false);
            _pool = new ObjectPool<ThrownObject>(() => new ThrownObject());
        }

        public void Throw(in ThrownParams prm)
        {
            var o = _pool.Get();
            o.Params = prm;
            o.Params.FlightTime = Mathf.Max(0.05f, prm.FlightTime);
            o.Params.VisualScale = prm.VisualScale > 0f ? prm.VisualScale : 1f;
            o.Age = 0f;
            o.Angle = 0f;
            o.Consumed = false;
            o.Marker = default;

            var art = _ctx.Config.art;
            if (o.Renderer == null)
            {
                o.Renderer = CombatRender.Create(_root, "Thrown", SortingLayers.Actors, SortingOrder, art.spriteMaterial);
                o.Shadow = CombatRender.Create(_root, "ThrownShadow", SortingLayers.Shadow, 0, art.spriteMaterial);
                _renderers.Add(o.Renderer);
                _renderers.Add(o.Shadow);
            }
            o.Renderer.sprite = FallbackSprites.Resolve(prm.Sprite, FallbackShape.Disc, prm.Team == Team.Enemy ? "enemy thrown object" : "player thrown object");
            Color tint = prm.Tint.a > 0f ? prm.Tint : (prm.Sprite != null ? Color.white : (prm.Team == Team.Enemy ? CombatColors.EnemyThrown : CombatColors.PlayerProjectile));
            o.Params.Tint = tint;
            o.Renderer.color = tint;
            o.Shadow.sprite = art.shadow;
            o.Renderer.gameObject.SetActive(true);
            o.Shadow.gameObject.SetActive(art.shadow != null);

            if (prm.ShowMarker)
            {
                float r = prm.MarkerRadius > 0f ? prm.MarkerRadius
                    : Mathf.Max(Mathf.Max(prm.ImpactRadius, prm.SpawnHazard ? prm.Hazard.Radius : 0f), 0.5f);
                o.Marker = _ctx.Get<TelegraphSystem>()?.ShowCircle(prm.To, r, 0f, prm.Team) ?? default;
            }

            _active.Add(o);
            Place(o);
        }

        public void Tick(float dt)
        {
            var telegraphs = _ctx.Get<TelegraphSystem>();
            int count = _active.Count;
            for (int i = 0; i < count; i++)
            {
                var o = _active[i];
                if (o.Consumed) continue;
                o.Age += dt;
                o.Angle += o.Params.SpinDegreesPerSecond * dt;
                telegraphs?.SetProgress(o.Marker, o.Progress);
                if (o.Age >= o.Params.FlightTime) Land(o, telegraphs);
            }
            Compact();
        }

        void Land(ThrownObject o, TelegraphSystem telegraphs)
        {
            if (o.Consumed) return;
            o.Consumed = true;     // resolve once, even if a callback throws again
            _consumedPending++;
            o.Renderer.gameObject.SetActive(false);
            o.Shadow.gameObject.SetActive(false);
            telegraphs?.Hide(o.Marker, flash: true);
            o.Marker = default;

            var prm = o.Params;
            Vector2 at = prm.To;

            if (prm.ImpactDamage > 0f && prm.ImpactRadius > 0f)
            {
                if (prm.Team == Team.Enemy)
                {
                    var pl = _ctx.Player;
                    float r = prm.ImpactRadius + pl.HurtRadius * 0.5f;
                    if (pl.Alive && (pl.Position - at).sqrMagnitude <= r * r) _ctx.Damage.DamagePlayer(prm.ImpactDamage, at);
                }
                else
                {
                    _query.Clear();
                    _ctx.Enemies.QueryCircle(at, prm.ImpactRadius, _query);
                    for (int i = 0; i < _query.Count; i++)
                    {
                        var e = _query[i];
                        if (!e.Alive) continue;
                        _ctx.Damage.DamageEnemy(e, prm.ImpactDamage, prm.Owner, e.Position - at, prm.ImpactKnockback);
                    }
                }
            }

            HazardHandle hazard = default;
            if (prm.SpawnHazard && _hazards != null)
            {
                var hp = prm.Hazard;
                hp.Center = at;
                hp.Team = prm.Team;
                if (hp.Owner == null) hp.Owner = prm.Owner;
                hazard = _hazards.Spawn(hp);
            }

            if (prm.FragmentCount > 0 && prm.FragmentSpec != null && _projectiles != null)
            {
                var fp = ProjectileParams.FromSpec(prm.FragmentSpec, prm.Team, at, Vector2.right);
                fp.StartHeight = fp.EndHeight = prm.FragmentHeight > 0f ? prm.FragmentHeight : 0.35f;
                fp.Owner = prm.Owner;
                _projectiles.SpawnRing(fp, prm.FragmentCount, prm.FragmentAngleOffset);
            }

            var vfx = _ctx.Get<VfxService>();
            if (vfx != null)
            {
                float radius = Mathf.Max(prm.ImpactRadius, 0.6f);
                var ring = _ctx.Config.art.explosionRing;
                if (ring != null)
                {
                    float s = CombatRender.ScaleForWidth(ring, radius * 2f);
                    vfx.Spawn(ring, at, 0f, s * 0.4f, s, 0.3f, CombatColors.Impact(prm.Team), SortingLayers.AirFX);
                }
                vfx.Burst(at + new Vector2(0f, 0.2f), CombatColors.Impact(prm.Team), 6, 3.5f, 0.25f, 0.3f);
            }
            if (prm.ImpactDamage > 0f && _ctx.Camera != null) _ctx.Camera.AddShake(0.08f);
            if (prm.LandSound != null) _ctx.Get<IRunAudio>()?.Play(prm.LandSound, at);

            prm.OnLand?.Invoke(new ThrownLandingInfo { Position = at, Team = prm.Team, Owner = prm.Owner, Hazard = hazard });
        }

        void Compact()
        {
            if (_consumedPending == 0) return;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var o = _active[i];
                if (!o.Consumed) continue;
                int last = _active.Count - 1;
                _active[i] = _active[last];
                _active.RemoveAt(last);
                o.Params = default;
                _pool.Release(o);
            }
            _consumedPending = 0;
        }

        void Place(ThrownObject o)
        {
            float t = o.Progress;
            Vector2 ground = o.GroundPosition;
            float height = Mathf.Lerp(o.Params.StartHeight, 0f, t) + 4f * o.Params.ArcHeight * t * (1f - t);
            var tr = o.Renderer.transform;
            tr.SetPositionAndRotation(ground + new Vector2(0f, height), Quaternion.Euler(0f, 0f, o.Angle));
            float s = o.Params.VisualScale;
            tr.localScale = new Vector3(s, s, 1f);

            if (o.Shadow.sprite != null)
            {
                // the shadow tightens as the object comes down
                float lift = Mathf.Clamp01(height / Mathf.Max(0.5f, o.Params.ArcHeight + o.Params.StartHeight));
                float shadowScale = CombatRender.ScaleForWidth(o.Shadow.sprite, 0.45f * s) * Mathf.Lerp(1f, 0.6f, lift);
                o.Shadow.transform.SetPositionAndRotation(ground, Quaternion.identity);
                o.Shadow.transform.localScale = new Vector3(shadowScale, shadowScale, 1f);
                o.Shadow.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.8f, 0.35f, lift));
            }
        }

        public void SyncViews(float frameDelta)
        {
            for (int i = 0; i < _active.Count; i++)
            {
                var o = _active[i];
                if (!o.Consumed) Place(o);
            }
        }

        public void DisposeRun()
        {
            _active.Clear();
            _consumedPending = 0;
            foreach (var r in _renderers) if (r != null) UnityEngine.Object.Destroy(r.gameObject);
            _renderers.Clear();
            if (_root != null) UnityEngine.Object.Destroy(_root.gameObject);
        }
    }
}
